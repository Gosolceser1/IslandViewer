using IslandEditor.Core.Terrain;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// The post values the combine and the bloom passes read that the viewer owns (see
/// <see cref="PostChain.BuildConstants"/> for where each one comes from).
/// </summary>
internal readonly record struct PostTailInputs(
	float Exposure,
	float ToneMapMaxLinear,
	float ToneMapWhite,
	float ToneMappingEnabled,
	float DarkeningFactor,
	float GammaAdjust,
	float LutEnabled,
	float BlueNoiseEnabled,
	bool EyeAdaptation);

/// <summary>
/// Bloom chain (data/config/engine/posteffects/post/default.pfx:1-41,
/// data/shaders/fx/posteffect_aa_bloom.fx techniques Bright/Blur*/BloomCombineAA). Three half-res
/// R11G11B10F targets are ping-ponged; there is no mip chain. This class owns the bright targets, the
/// post RTV heap (whose slots 0 and 4 hold the viewer's scene colour and MSAA colour RTVs), the six
/// SRV windows, the post root signature, the six PSOs and the bloom/combine draw. The scene colour
/// target itself, the exposure buffer, the LUT, the blue noise and the back buffer stay with the
/// viewer and are passed in.
/// </summary>
internal sealed class PostChain : IDisposable
{
	/// <summary>
	/// Six techniques, six descriptors each (see <see cref="PostPassSrvWindow"/>): the five pfx
	/// textures plus <c>cExposureBuffer</c> at t5 (constants_posteffect.fxh:75).
	/// </summary>
	private const int PostSrvDescriptorCount = 6 * 6;

	/// <summary>Descriptors per technique window: <c>window * 6</c>.</summary>
	private const int PostSrvWindowSize = 6;

	/// <summary>Descriptor window of one post technique: <c>window * 6</c> descriptors.</summary>
	private enum PostPassSrvWindow
	{
		Bright = 0,
		BlurHorizontal = 1,
		BlurVertical = 2,
		BlurHorizontalWide = 3,
		BlurVerticalWide = 4,
		Combine = 5,
	}

	private ID3D12Resource? _bright0;
	private ID3D12Resource? _bright1;
	private ID3D12Resource? _bright2;
	public ID3D12DescriptorHeap? RtvHeap { get; private set; }
	public ID3D12DescriptorHeap? SrvHeap { get; private set; }
	private int _brightWidth;
	private int _brightHeight;
	// cbPostEffect's bloom fields (constants_posteffect.fxh:12-17, written by 0x141ee6030 from
	// CAmbientSettings+0xc0c/+0xc20/+0xc24). Read from the session's shipped ambient document; the
	// neutral values (0, 1, 0) are used only when the document does not carry them, and that is
	// printed as a RenderOmission.
	private float _postBlur;
	private float _bloomBias;
	private float _bloomBrightness = 1f;

	/// <summary>
	/// Resolves the three <c>cbPostEffect</c> bloom fields from the session's shipped ambient
	/// document (<see cref="BloomSettings"/>).
	/// </summary>
	/// <summary>The ambient document's raw bloom values (CAmbientSettings +0xc0c / +0xc20 / +0xc24).</summary>
	public float PostBlur => _postBlur;
	public float BloomBias => _bloomBias;
	public float BloomBrightness => _bloomBrightness;

	/// <summary>The ambient document's raw &lt;GlowBrightness&gt; / &lt;NightGlowBrightness&gt; (CAmbientSettings +0xc28 / +0xc2c); null when absent.</summary>
	public float? GlowBrightness { get; private set; }
	public float? NightGlowBrightness { get; private set; }

	public void LoadSettings(Func<string, byte[]?>? textureReader, TerrainMesh terrain)
	{
		// cbPostEffect's bloom fields, from the shipped ambient document. A document that does
		// not carry a tag gets the engine's neutral value and a RenderOmission, never a
		// plausible number.
		if (textureReader == null)
		{
			Console.WriteLine("RenderOmission  bloom: this session has no texture reader, so <BloomBias>/<BloomBrightness>/<PostBlur> (data/config/engine/ambientsettings/local/*.xml, constants_posteffect.fxh:12-17) cannot be read; using the neutral 0 / 1 / 0");
		}
		else
		{
			BloomSettings? bloom = BloomSettings.Load(textureReader, terrain.UsedPages, out string error, terrain.SessionClockTime);
			if (bloom == null)
			{
				Console.WriteLine($"RenderOmission  bloom: the ambient document did not resolve ({error}); <BloomBias>/<BloomBrightness>/<PostBlur> (constants_posteffect.fxh:12-17) are unknown, using the neutral 0 / 1 / 0");
			}
			else
			{
				GlowBrightness = bloom.GlowBrightness;
				NightGlowBrightness = bloom.NightGlowBrightness;
				if (bloom.Bias is { } bias)
				{
					_bloomBias = bias;
				}
				else
				{
					Console.WriteLine($"RenderOmission  bloom: <BloomBias> is not in {bloom.DocumentPath} (CAmbientSettings+0xc20, constants_posteffect.fxh:16); using the neutral 0");
				}
				if (bloom.Brightness is { } brightness)
				{
					_bloomBrightness = brightness;
				}
				else
				{
					Console.WriteLine($"RenderOmission  bloom: <BloomBrightness> is not in {bloom.DocumentPath} (CAmbientSettings+0xc24, constants_posteffect.fxh:17); using the neutral 1");
				}
				if (bloom.PostBlur is { } postBlur)
				{
					_postBlur = postBlur;
				}
				else
				{
					Console.WriteLine($"RenderOmission  bloom: <PostBlur> is not in {bloom.DocumentPath} (CAmbientSettings+0xc0c, constants_posteffect.fxh:15); using the neutral 0, which is the pure bloom branch of posteffect_aa_bloom.fx:431-434");
				}
				Console.WriteLine($"bloom    cBloomBias {_bloomBias:0.####}  cBloomBrightness {_bloomBrightness:0.####}  cPostBlur {_postBlur:0.####}  from {bloom.DocumentPath}");
			}
		}
	}

	/// <summary>
	/// One RTV window (scene colour, bright0, bright1, bright2) and six SRV windows of six
	/// descriptors - one per technique - so no descriptor is rewritten while a frame that
	/// reads it is still in flight.
	/// </summary>
	public void CreateHeaps(ID3D12Device device)
	{
		RtvHeap = DescriptorHeapFactory.Create(device, DescriptorHeapType.RenderTargetView, 5, DescriptorHeapFlags.None); // 4 = MSAA scene colour
		SrvHeap = DescriptorHeapFactory.Create(device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, PostSrvDescriptorCount, DescriptorHeapFlags.ShaderVisible);
	}

	/// <summary>Disposes the three bright targets (the resize path recreates them).</summary>
	public void DisposeTargets()
	{
		foreach (ID3D12Resource? target in new[] { _bright0, _bright1, _bright2 })
		{
			target?.Dispose();
		}
	}

	/// <summary>Creates the three half-res bright targets and resets their tracked states.</summary>
	public void CreateTargets(ID3D12Device device, int width, int height)
	{
		// default.pfx:1-3 new(0.5, 0.5, RF_R11G11B10F): half the frame in each axis. Rounding for an
		// odd width/height is not stated by the pfx, so it rounds up.
		_brightWidth = Math.Max(1, (width + 1) / 2);
		_brightHeight = Math.Max(1, (height + 1) / 2);
		_bright0 = CreateBloomTarget(device);
		_bright1 = CreateBloomTarget(device);
		_bright2 = CreateBloomTarget(device);
	}

	private ID3D12Resource CreateBloomTarget(ID3D12Device device)
	{
		return device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			ResourceDescription.Texture2D(Format.R11G11B10_Float, (uint)_brightWidth, (uint)_brightHeight, 1, 1, flags: ResourceFlags.AllowRenderTarget),
			ResourceStates.PixelShaderResource,
			null);
	}

	/// <summary>Writes the bright RTVs at slots 1..3 of <see cref="RtvHeap"/>.</summary>
	public void CreateTargetViews(ID3D12Device device, CpuDescriptorHandle rtv, uint rtvIncrement)
	{
		CpuDescriptorHandle bright0Rtv = rtv;
		bright0Rtv = DescriptorTable.At(rtv, rtvIncrement, 1);
		device.CreateRenderTargetView(_bright0, null, bright0Rtv);
		CpuDescriptorHandle bright1Rtv = rtv;
		bright1Rtv = DescriptorTable.At(rtv, rtvIncrement, 2);
		device.CreateRenderTargetView(_bright1, null, bright1Rtv);
		CpuDescriptorHandle bright2Rtv = rtv;
		bright2Rtv = DescriptorTable.At(rtv, rtvIncrement, 3);
		device.CreateRenderTargetView(_bright2, null, bright2Rtv);
	}

	/// <summary>
	/// Fills the six SRV windows (slots 0..4; slot 5 is <see cref="WriteExposureViews"/>):
	///
	/// <code>
	/// Bright             t0 = scene colour              (default.pfx:7  setTexture(2, g_ColorInput))
	/// BlurHorizontal     t0 = bright0                   (default.pfx:18 setTexture(0, bright0))
	/// BlurVertical       t0 = bright1                   (default.pfx:22)
	/// BlurHorizontalWide t0 = bright2                   (default.pfx:26)
	/// BlurVerticalWide   t0 = bright1                   (default.pfx:30)
	/// Combine            t0 = bright0, t1 = bright2, t2 = scene colour, t3 = LUT, t4 = blue noise
	///                                                    (default.pfx:37-39)
	/// </code>
	/// </summary>
	public void FillSrvWindows(ID3D12Device device, ID3D12Resource sceneColor, ID3D12Resource? colorGradingLut, ID3D12Resource? blueNoise)
	{
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle srvBase = SrvHeap!.GetCPUDescriptorHandleForHeapStart();
		// Every window starts fully populated with the scene colour so no slot is ever an undefined
		// descriptor; the passes that read a slot always overwrite it first.
		for (int i = 0; i < PostSrvDescriptorCount; i++)
		{
			CpuDescriptorHandle handle = srvBase;
			handle = DescriptorTable.At(srvBase, increment, (uint)i);
			device.CreateSrvNoted(sceneColor, null, handle);
		}
		CreatePostSrv(device, PostPassSrvWindow.BlurHorizontal, 0, _bright0!);
		CreatePostSrv(device, PostPassSrvWindow.BlurVertical, 0, _bright1!);
		CreatePostSrv(device, PostPassSrvWindow.BlurHorizontalWide, 0, _bright2!);
		CreatePostSrv(device, PostPassSrvWindow.BlurVerticalWide, 0, _bright1!);
		// default.pfx:37-39 setTexture(0, bright0), setTexture(1, bright2), setTexture(3, g_Stencil).
		// The viewer's frame depth carries a stencil plane, but no pass writes the combine's
		// CIRCLE_INTERSECTION_AREA_REF bit and the combine binds no stencil view: t3 is the
		// colour-grading LUT here and the combine's stencil gate is the always-true branch
		// (posteffect_aa_bloom.fx:458).
		CreatePostSrv(device, PostPassSrvWindow.Combine, 0, _bright0!);
		CreatePostSrv(device, PostPassSrvWindow.Combine, 1, _bright2!);
		CreatePostSrv(device, PostPassSrvWindow.Combine, 2, sceneColor);
		// t3 is declared Texture3D (cLUTTexture0). Without a shipped LUT a null 3D view keeps the
		// descriptor's dimension right; the scene colour (2D) here was a dimension mismatch
		// (d3d12:1023 on colony01_l_04_river_01). LutEnabled is 0 then, so it is not sampled.
		if (colorGradingLut != null)
		{
			CreatePostSrv(device, PostPassSrvWindow.Combine, 3, colorGradingLut);
		}
		else
		{
			CreateNullLutSrv(device, PostPassSrvWindow.Combine, 3);
		}
		CreatePostSrv(device, PostPassSrvWindow.Combine, 4, blueNoise ?? sceneColor);
	}

	/// <summary>Writes the structured <c>cExposureBuffer</c> SRV into slot 5 of every window.</summary>
	public void WriteExposureViews(ID3D12Device device, ID3D12Resource? exposureBuffer)
	{
		for (int window = 0; window < 6; window++)
		{
			uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			CpuDescriptorHandle handle = SrvHeap!.GetCPUDescriptorHandleForHeapStart();
			DescriptorTable.Advance(ref handle, increment, (uint)(window * PostSrvWindowSize + 5));
			device.CreateSrvNoted(exposureBuffer, EyeAdaptationPass.StructuredView(EyeAdaptationPass.ExposureBufferBytes / sizeof(float)), handle);
		}
	}

	/// <summary>Writes one SRV into a pass window: <c>window * 6 + slot</c>.</summary>
	private void CreatePostSrv(ID3D12Device device, PostPassSrvWindow window, int slot, ID3D12Resource resource)
	{
		if (SrvHeap == null)
		{
			return;
		}
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = SrvHeap.GetCPUDescriptorHandleForHeapStart();
		DescriptorTable.Advance(ref handle, increment, (uint)((int)window * PostSrvWindowSize + slot));
		device.CreateSrvNoted(resource, null, handle);
	}

	/// <summary>A null Texture3D view at <paramref name="slot"/> (the LUT slot when no LUT ships).</summary>
	private void CreateNullLutSrv(ID3D12Device device, PostPassSrvWindow window, int slot)
	{
		if (SrvHeap == null)
		{
			return;
		}
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = SrvHeap.GetCPUDescriptorHandleForHeapStart();
		DescriptorTable.Advance(ref handle, increment, (uint)((int)window * PostSrvWindowSize + slot));
		device.CreateSrvNoted(null, new ShaderResourceViewDescription
		{
			Format = Format.R8G8B8A8_UNorm,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture3D,
			Shader4ComponentMapping = 5768,
			Texture3D = new Texture3DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
		}, handle);
	}

	private GpuDescriptorHandle PostSrvWindow(ID3D12Device device, PostPassSrvWindow window)
	{
		GpuDescriptorHandle handle = SrvHeap!.GetGPUDescriptorHandleForHeapStart();
		uint increment = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		handle.Ptr += (ulong)(increment * (uint)((int)window * PostSrvWindowSize));
		return handle;
	}

	/// <summary>Barrier helper that keeps the tracked state of a resource honest (same rule as the viewer's).</summary>
	private static void Transition(ID3D12GraphicsCommandList commandList, ID3D12Resource resource, ref ResourceStates state, ResourceStates next)
	{
		if (state == next)
		{
			return;
		}
		commandList.ResourceBarrierTransition(resource, state, next);
		state = next;
	}

	/// <summary>Releases in the viewer's former order: bright0..2, PSOs, root signature, SRV heap, RTV heap.</summary>
	public void Dispose()
	{
		_bright0?.Dispose();
		_bright1?.Dispose();
		_bright2?.Dispose();
		SrvHeap?.Dispose();
		RtvHeap?.Dispose();
	}
}
