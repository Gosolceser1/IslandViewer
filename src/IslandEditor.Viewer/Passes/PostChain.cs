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
	private ID3D12RootSignature? _postRootSignature;
	private ID3D12PipelineState? _brightPipeline;
	private ID3D12PipelineState? _blurHorizontalPipeline;
	private ID3D12PipelineState? _blurVerticalPipeline;
	private ID3D12PipelineState? _blurHorizontalWidePipeline;
	private ID3D12PipelineState? _blurVerticalWidePipeline;
	private ID3D12PipelineState? _combinePipeline;
	private ResourceStates _bright0State = ResourceStates.PixelShaderResource;
	private ResourceStates _bright1State = ResourceStates.PixelShaderResource;
	private ResourceStates _bright2State = ResourceStates.PixelShaderResource;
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
	/// Bloom chain (default.pfx:1-41). It gets its OWN root signature instead of extending the
	/// camera one: that one already costs 63 of the 64 DWORDs D3D12_MAX_ROOT_COST allows
	/// (60 root-constant dwords + 2 for the cbScattering root CBV + 1 for the SRV table), so the
	/// bloom constants cannot be root constants there. This signature costs 21:
	///   0: b0, 20 root-constant dwords (cbPostEffect's bloom fields + the tone-map tail)
	///   1: t0..t5 SRV table (scene/bright, bright, scene, LUT, blue noise, cExposureBuffer)
	/// Static samplers are free of root cost.
	/// </summary>
	public void CreateRootSignature(ID3D12Device device)
	{
		RootSignatureDescription1 postRootDescription = new(
			RootSignatureFlags.None,
			[
				new RootParameter1(new RootConstants(0, 0, 20), ShaderVisibility.All),
				new RootParameter1(new RootDescriptorTable1([new DescriptorRange1(DescriptorRangeType.ShaderResourceView, PostSrvWindowSize, 0, 0, 0, DescriptorRangeFlags.None)]), ShaderVisibility.Pixel),
			],
			[
				// s0: posteffect_aa_bloom.fx:321/427 cLinearClampSampler.
				new StaticSamplerDescription(
					0,
					Filter.MinMagMipLinear,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					0f,
					1,
					ComparisonFunction.None,
					StaticBorderColor.OpaqueBlack,
					0f,
					float.MaxValue, // MaxLOD: D3D12_FLOAT32_MAX, the default the shipped DEFINESAMPLER leaves (defines.fxh:236-243 sets no LOD range)
					ShaderVisibility.Pixel,
					0),
				// s1: posteffect_colorgrade.fx:48 cLinearClampSampler for the LUT volume.
				new StaticSamplerDescription(
					1,
					Filter.MinMagMipLinear,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					TextureAddressMode.Clamp,
					0f,
					1,
					ComparisonFunction.None,
					StaticBorderColor.OpaqueBlack,
					0f,
					float.MaxValue, // MaxLOD: D3D12_FLOAT32_MAX, the default the shipped DEFINESAMPLER leaves (defines.fxh:236-243 sets no LOD range)
					ShaderVisibility.Pixel,
					0),
			]);
		_postRootSignature = device.CreateRootSignature(postRootDescription);
	}

	public void CreatePipelines(ID3D12Device device)
	{
		byte[] postVs = Dx12Viewer.CompileShader(DxcShaderStage.Vertex, "PostVS", Dx12Viewer.PostShaderSource, "Post.hlsl");
		// sbBloomAA (posteffect_aa_bloom.fx:506-512): CullMode NONE, ZWriteEnable FALSE,
		// AlphaBlendEnable FALSE, ZEnable FALSE. No depth target is bound for these passes.
		GraphicsPipelineStateDescription postDescription = new()
		{
			RootSignature = _postRootSignature,
			VertexShader = postVs,
			BlendState = BlendDescription.Opaque,
			RasterizerState = RasterizerDescription.CullNone,
			DepthStencilState = DepthStencilDescription.None,
			InputLayout = new InputLayoutDescription([]),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			// technique Bright / Blur*: `RenderTarget = R11G11B10F` (:518/:532/:546/:560/:574).
			RenderTargetFormats = [Format.R11G11B10_Float],
			DepthStencilFormat = Format.Unknown,
			SampleDescription = new SampleDescription(1, 0),
			SampleMask = uint.MaxValue,
		};
		postDescription.PixelShader = Dx12Viewer.CompileShader(DxcShaderStage.Pixel, "PSBright", Dx12Viewer.PostShaderSource, "Post.hlsl");
		_brightPipeline = device.CreateGraphicsPipelineState(postDescription);
		postDescription.PixelShader = Dx12Viewer.CompileShader(DxcShaderStage.Pixel, "PSBlurHorizontal", Dx12Viewer.PostShaderSource, "Post.hlsl");
		_blurHorizontalPipeline = device.CreateGraphicsPipelineState(postDescription);
		postDescription.PixelShader = Dx12Viewer.CompileShader(DxcShaderStage.Pixel, "PSBlurVertical", Dx12Viewer.PostShaderSource, "Post.hlsl");
		_blurVerticalPipeline = device.CreateGraphicsPipelineState(postDescription);
		postDescription.PixelShader = Dx12Viewer.CompileShader(DxcShaderStage.Pixel, "PSBlurHorizontalWide", Dx12Viewer.PostShaderSource, "Post.hlsl");
		_blurHorizontalWidePipeline = device.CreateGraphicsPipelineState(postDescription);
		postDescription.PixelShader = Dx12Viewer.CompileShader(DxcShaderStage.Pixel, "PSBlurVerticalWide", Dx12Viewer.PostShaderSource, "Post.hlsl");
		_blurVerticalWidePipeline = device.CreateGraphicsPipelineState(postDescription);
		// technique BloomCombineAA (:587): `RenderTarget = RTT_POST_INTERMEDIATE`; the viewer writes
		// the final image straight to the back buffer, which is B8G8R8A8_UNORM and not a linear
		// format - which is why the shader does the sRGB conversion by hand (:464-465).
		postDescription.PixelShader = Dx12Viewer.CompileShader(DxcShaderStage.Pixel, "PSCombine", Dx12Viewer.PostShaderSource, "Post.hlsl");
		postDescription.RenderTargetFormats = [Format.B8G8R8A8_UNorm];
		_combinePipeline = device.CreateGraphicsPipelineState(postDescription);
	}

	/// <summary>
	/// Resolves the three <c>cbPostEffect</c> bloom fields from the session's shipped ambient
	/// document (<see cref="BloomSettings"/>).
	/// </summary>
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

	/// <summary>Resets the bright targets' tracked states to the state they were created in.</summary>
	public void ResetTargetStates()
	{
		_bright0State = ResourceStates.PixelShaderResource;
		_bright1State = ResourceStates.PixelShaderResource;
		_bright2State = ResourceStates.PixelShaderResource;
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

	/// <summary>
	/// The 20-dword <c>cbPostEffect</c> subset the six post passes read. Every value is either a
	/// shipped document value (the three bloom fields) or a proven engine constant already carried by
	/// the camera block (cExposure, ToneMappingLite's two inputs, cDarkeningFactor, cGammaAdjust).
	/// </summary>
	private float[] BuildConstants(in PostTailInputs tail, int outputWidth, int outputHeight)
	{
		return
		[
			_postBlur,            // post0.x cPostBlur        (constants_posteffect.fxh:15, CAmbientSettings+0xc0c)
			_bloomBias,           // post0.y cBloomBias       (:16, CAmbientSettings+0xc20)
			// Diagnostic A/B only (ISLAND_SHIPPED_DIAG=nobloom): zero bloom, to test whether the bloom spreads ground colour over the sea.
			ViewerSwitches.ShippedDiagnostics.Contains("nobloom", StringComparison.Ordinal) ? 0f : _bloomBrightness,     // post0.z cBloomBrightness (:17, CAmbientSettings+0xc24)
			// DecompressLDR is the identity under HDR_ENABLED (include/functions.fxh:90), the branch the game runs.
			1f,                   // post0.w
			tail.Exposure,            // post1.x cExposure        (constants.fxh, ambient <Exposure>)
			tail.ToneMapMaxLinear,    // post1.y cToneMappingMaxLinear  (<ToneMappingMaxLinear>)
			tail.ToneMapWhite,        // post1.z cToneMappingWhite      (<ToneMappingWhite>)
			tail.ToneMappingEnabled,  // post1.w cToneMappingEnabled    (<ToneMappingEnabled>)
			tail.DarkeningFactor,     // post2.x cDarkeningFactor (0x141ee6030, 1.0 with no build grid)
			tail.GammaAdjust,         // post2.y cGammaAdjust     (0x141e678a0, 1.0 in the render-target branch)
			tail.LutEnabled,          // post2.z LUT bound at t3
			tail.BlueNoiseEnabled,    // post2.w cBlueNoiseTex bound at t4
			tail.EyeAdaptation ? 1f : 0f, 0f, 0f, 0f,  // post3.x cUseEyeAdaptation (constants_posteffect.fxh:61); the shipped gate byte stays zero (see EyeAdaptationMultiply)
			outputWidth, outputHeight,   // post4.xy output size in pixels
			_brightWidth, _brightHeight, // post4.zw bright (half-res) size in pixels
		];
	}

	/// <summary>
	/// Runs the bloom chain and the combine, in the order <c>default.pfx:12-41</c> runs them, and
	/// leaves the finished image in the current back buffer. The engine places this immediately after
	/// the opaque/water passes and before every optional post effect and before ColorGrade
	/// (<c>default.pfx:34-42</c> vs <c>:130-137</c>); the viewer's optional passes are all
	/// unimplemented, so the combine is followed only by the debug text overlay.
	/// </summary>
	public void Record(
		ID3D12Device device,
		ID3D12GraphicsCommandList commandList,
		ID3D12Resource? sceneColor,
		ref ResourceStates sceneColorState,
		ID3D12Resource backBuffer,
		ID3D12DescriptorHeap backBufferRtvHeap,
		int frameIndex,
		int width,
		int height,
		in PostTailInputs tail)
	{
		if (sceneColor == null || _bright0 == null || _bright1 == null || _bright2 == null
			|| RtvHeap == null || SrvHeap == null || _postRootSignature == null
			|| _brightPipeline == null || _blurHorizontalPipeline == null || _blurVerticalPipeline == null
			|| _blurHorizontalWidePipeline == null || _blurVerticalWidePipeline == null || _combinePipeline == null)
		{
			throw new InvalidOperationException("the bloom chain was not created");
		}

		// The surfaces wrote linear HDR into the scene colour target; the combine reads it.
		Transition(commandList, sceneColor, ref sceneColorState, ResourceStates.PixelShaderResource);

		// default.pfx:12 bright0 = shade(..., 0)  -- the bright pass
		DrawPostPass(device, commandList, tail, PostPassSrvWindow.Bright, _brightPipeline!, _bright0);
		// default.pfx:19 bright1 = shade(..., 1)  -- BlurHorizontal, scale 1.0, reads bright0
		DrawPostPass(device, commandList, tail, PostPassSrvWindow.BlurHorizontal, _blurHorizontalPipeline!, _bright1);
		// default.pfx:23 bright2 = shade(..., 2)  -- BlurVertical, scale 1.0, reads bright1
		DrawPostPass(device, commandList, tail, PostPassSrvWindow.BlurVertical, _blurVerticalPipeline!, _bright2);
		// default.pfx:27 bright1 = shade(..., 3)  -- BlurHorizontalWide, scale 2.0, reads bright2
		DrawPostPass(device, commandList, tail, PostPassSrvWindow.BlurHorizontalWide, _blurHorizontalWidePipeline!, _bright1);
		// default.pfx:31 bright0 = shade(..., 4)  -- BlurVerticalWide, scale 2.0, reads bright1
		DrawPostPass(device, commandList, tail, PostPassSrvWindow.BlurVerticalWide, _blurVerticalWidePipeline!, _bright0);

		// default.pfx:41 g_Result = shade(..., 5) -- BloomCombineAA into the back buffer.
		Transition(commandList, _bright0, ref _bright0State, ResourceStates.PixelShaderResource);
		Transition(commandList, _bright2, ref _bright2State, ResourceStates.PixelShaderResource);
		commandList.ResourceBarrierTransition(backBuffer, ResourceStates.Present, ResourceStates.RenderTarget);
		CpuDescriptorHandle backBufferRtv = backBufferRtvHeap.GetCPUDescriptorHandleForHeapStart();
		DescriptorTable.Advance(ref backBufferRtv, device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView), (uint)frameIndex);
		// sbBloomAA has no depth target (posteffect_aa_bloom.fx:506-512), and a DSV may not be bound
		// while the render target is a different size, which the half-res passes would be.
		commandList.OMSetRenderTargets(backBufferRtv, null);
		commandList.RSSetViewport(new Viewport(0, 0, width, height, 0f, 1f));
		commandList.RSSetScissorRects([new RawRect(0, 0, width, height)]);
		commandList.SetGraphicsRootSignature(_postRootSignature);
		commandList.SetDescriptorHeaps(SrvHeap);
		commandList.SetGraphicsRootDescriptorTable(1, PostSrvWindow(device, PostPassSrvWindow.Combine));
		commandList.SetGraphicsRoot32BitConstants(0, BuildConstants(tail, width, height), 0);
		commandList.SetPipelineState(_combinePipeline);
		commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
		commandList.DrawInstanced(3, 1, 0, 0);
	}

	/// <summary>
	/// One bloom technique: transition the target in, bind its SRV window, draw a triangle. The RTV
	/// is derived from the resource itself (0 = scene colour, 1 = bright0, 2 = bright1, 3 = bright2),
	/// so a pass can never be pointed at the scene target or at the back buffer by accident - that
	/// mistake put a half-res bright image into the top-left quadrant of the frame once.
	/// </summary>
	private void DrawPostPass(ID3D12Device device, ID3D12GraphicsCommandList commandList, in PostTailInputs tail, PostPassSrvWindow window, ID3D12PipelineState pipeline, ID3D12Resource target)
	{
		int rtvIndex;
		ref ResourceStates state = ref _bright0State;
		if (ReferenceEquals(target, _bright0))
		{
			rtvIndex = 1;
			state = ref _bright0State;
		}
		else if (ReferenceEquals(target, _bright1))
		{
			rtvIndex = 2;
			state = ref _bright1State;
		}
		else if (ReferenceEquals(target, _bright2))
		{
			rtvIndex = 3;
			state = ref _bright2State;
		}
		else
		{
			throw new InvalidOperationException("a bloom pass may only target bright0/bright1/bright2");
		}

		Transition(commandList, target, ref state, ResourceStates.RenderTarget);
		CpuDescriptorHandle rtv = RtvHeap!.GetCPUDescriptorHandleForHeapStart();
		uint rtvIncrement = device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		DescriptorTable.Advance(ref rtv, rtvIncrement, (uint)rtvIndex);
		// Half resolution, matching the 0.5 x 0.5 targets of default.pfx:1-3.
		commandList.OMSetRenderTargets(rtv, null);
		commandList.RSSetViewport(new Viewport(0, 0, _brightWidth, _brightHeight, 0f, 1f));
		commandList.RSSetScissorRects([new RawRect(0, 0, _brightWidth, _brightHeight)]);
		commandList.SetGraphicsRootSignature(_postRootSignature!);
		commandList.SetDescriptorHeaps(SrvHeap!);
		commandList.SetGraphicsRootDescriptorTable(1, PostSrvWindow(device, window));
		commandList.SetGraphicsRoot32BitConstants(0, BuildConstants(tail, _brightWidth, _brightHeight), 0);
		commandList.SetPipelineState(pipeline);
		commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
		commandList.DrawInstanced(3, 1, 0, 0);
		Transition(commandList, target, ref state, ResourceStates.PixelShaderResource);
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
		_brightPipeline?.Dispose();
		_blurHorizontalPipeline?.Dispose();
		_blurVerticalPipeline?.Dispose();
		_blurHorizontalWidePipeline?.Dispose();
		_blurVerticalWidePipeline?.Dispose();
		_combinePipeline?.Dispose();
		_postRootSignature?.Dispose();
		SrvHeap?.Dispose();
		RtvHeap?.Dispose();
	}
}
