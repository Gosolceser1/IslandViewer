using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using IslandEditor.Formats.Effects;
using Vortice.Mathematics;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer.Passes;

/// <summary>
/// The planar water reflection: <c>RT_REFLECTION_MAP_COLOR</c> (774), <c>RT_REFLECTION_MAP_DEPTH</c>
/// (775) and <c>RT_REFLECTION_MAP_TEMP</c> (776), the two <c>psWaterReflection</c> draws that fill
/// the colour map's mip chain, and the two region copies that land those results in mips 1 and 2.
///
/// <para>
/// Measured facts this class builds (docs/anno1800/water/ANNO1800-WATER.md #7/#8,
/// docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.5)-§5.6.6, docs/anno1800/water/ANNO1800-WATER.md (old REFLECTION-DESIGN §1)):
/// </para>
/// <list type="bullet">
/// <item>colour: <c>R16G16B16A16_FLOAT</c> at the <b>back-buffer</b> size with <b>3 mips</b>
/// (creation <c>0x141ec3d44</c>/<c>0x141ec3d73</c> write mip count 3, format id <c>0x1b</c>);
/// <c>cScreenReflectResFactor</c> 0.5 sizes the SSR chain, not this map;</item>
/// <item>depth: a separate 32-bit-float depth target at the same size. The engine's is
/// <c>D32S8_TYPELESS</c>; the viewer's terrain PSO already declares <c>D32_Float</c> and the
/// reflection technique tests no stencil (<c>terrain.fxh:2026/2034</c>: <c>ZEnable</c>/<c>ZFunc</c>/
/// <c>ZWriteEnable</c> only), so <c>D32_Float</c> is behaviourally identical - printed below;</item>
/// <item>temp: the same description as the colour map; it is the blur's output and the copies'
/// source, never a sampled input of the water (<c>docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)</c> §5.6.6);</item>
/// <item>two blur draws with <c>cMipMapLevel</c> 0.0 then 1.0, each rendered into a <b>mip-sized</b>
/// viewport and <c>CopyTextureRegion</c>'d into colour mips 1 and 2 - the copy does not resample, so
/// the mip-sized viewport is the only reading that fits (<c>docs/anno1800/water/ANNO1800-WATER.md (old REFLECTION-DESIGN)</c> §1.3, INFERRED;
/// the recorded blocks carry <c>cMipMapLevel</c>, not the viewport).</item>
/// </list>
/// </summary>
internal sealed class ReflectionPass : IDisposable
{
	/// <summary>
	/// The engine's mip count for the colour and temp maps, read from Anno1800.exe: the imm32 of
	/// <c>mov dword [rsp+0x50], imm32</c> at <c>0x141ec3d44</c> in sub_141ec3b70 (the RT_REFLECTION_MAP_COLOR descriptor).
	/// 0 when it cannot be read; the targets are then not created.
	/// </summary>
	public static int MipCount => (int)(IslandEditor.Core.Games.EngineConstant.Immediate(0x141ec3d44, "C7442450", 4, "ReflectionMipCount") ?? 0);

	/// <summary>
	/// The reflection depth target's DSV format. This target is <b>its own</b> depth buffer, not the
	/// frame depth: it carries no stencil (the reflection terrain technique tests none,
	/// <c>terrain.fxh:2026/2034</c>), so every PSO that draws into the reflection map - including the
	/// mirrored terrain and the sky's <c>DrawReflection</c> - must declare this value and not the
	/// frame depth's <c>D32_Float_S8X24_UInt</c>.
	/// </summary>
	public const Format DepthFormat = Format.D32_Float;

	/// <summary>Heap slot of <c>cReflectionColorMap</c>: the water samples it at <c>t9</c> (measured: ocean ps t9 = 774).</summary>
	public const int ColorSrvSlot = 185;

	/// <summary>
	/// Heap slot of <c>cReflectionDepthMap</c> at <c>t10</c>. The depth map's engine register was not
	/// measured (only the colour map's t9 is), so t10 is this port's choice and the run prints it.
	/// </summary>
	public const int DepthSrvSlot = 186;

	/// <summary>The clear the engine's empty region must have: the shipped blur tests <c>step(0.001, s.a)</c>.</summary>
	private static readonly Color4 Empty = new(0f, 0f, 0f, 0f);

	private readonly ID3D12Device _device;
	private readonly ID3D12RootSignature? _blurRootSignature;
	private readonly ID3D12Resource _quad;
	private readonly int _constantsParameter = -1;
	private readonly int _tableParameter = -1;
	private CpuDescriptorHandle[] _rtvHeapRtv = [];
	private readonly ID3D12PipelineState? _blurPipeline;
	private ID3D12Resource? _color;
	private ID3D12Resource? _depth;
	private ID3D12Resource? _temp;
	private ID3D12DescriptorHeap? _rtvHeap;
	private ID3D12DescriptorHeap? _dsvHeap;
	private ResourceStates _colorState;
	private ResourceStates _tempState;
	private ResourceStates _depthState;

	public ReflectionPass(ID3D12Device device, int width, int height, IslandEditor.Formats.Effects.FxoDocument? document, IslandEditor.Formats.Effects.FxoEffectFile? effect)
	{
		_device = device;
		// The shipped technique tWaterReflection (water_reflection.fx:106-118): its compiled root signature (a root
		// 32-bit constant block cbWaterReflection { float cMipMapLevel; }, water_reflection.fx:9-12, and one SRV
		// table for cTexture0), its static samplers, its state block sbWaterReflection (:98-101, ZEnable FALSE) and
		// its compiled vsWaterReflection/psWaterReflection with the PostEffectVertex input (:110). Without the
		// compiled variant the pass is not created (Ready stays false) and the caller prints the omission.
		if (document != null && effect != null
			&& document.Techniques.FirstOrDefault(item => item.Name == "tWaterReflection") is { Passes.Count: > 0 } technique)
		{
			for (int p = 0; p < technique.Parameters.Count; p++)
			{
				if (technique.Parameters[p].Type == 1 && _constantsParameter < 0)
				{
					_constantsParameter = p;
				}
				else if (technique.Parameters[p].Type == 0 && _tableParameter < 0)
				{
					_tableParameter = p;
				}
			}
			if (_constantsParameter >= 0 && _tableParameter >= 0)
			{
				_blurRootSignature = device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
				FxoPass pass = technique.Passes[0];
				_blurPipeline = device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, 0, _blurRootSignature,
					ShippedPipelines.InputLayout("P3f_T2f"), [Format.R16G16B16A16_Float], Format.Unknown, 1));
			}
			else
			{
				Log.NotFound("NF-WATER", "water.reflection.root", $"planar reflection: tWaterReflection's compiled root has no root-constant parameter ({_constantsParameter}) or no table ({_tableParameter}); the blur is not created");
			}
		}
		// PostEffectVertex quad (float3 position, float2 render-target coordinate), the same full-screen quad the
		// bake mip pass uses: the screen, not game data.
		float[] quad =
		[
			-1f, 1f, 0f, 0f, 0f, 1f, 1f, 0f, 1f, 0f, -1f, -1f, 0f, 0f, 1f,
			-1f, -1f, 0f, 0f, 1f, 1f, 1f, 0f, 1f, 0f, 1f, -1f, 0f, 1f, 1f,
		];
		_quad = GpuUpload.CreateBuffer(device, (ulong)(quad.Length * sizeof(float)));
		quad.AsSpan().CopyTo(_quad.Map<float>(0, quad.Length));
		_quad.Unmap(0);
		CreateTargets(width, height);
	}

	/// <summary>The colour map (<c>RT_REFLECTION_MAP_COLOR</c>), 3 mips, mip 0 the terrain render.</summary>
	public ID3D12Resource? Color => _color;

	/// <summary>The depth map (<c>RT_REFLECTION_MAP_DEPTH</c>), read as R32_Float by the water.</summary>
	public ID3D12Resource? Depth => _depth;

	/// <summary>The colour map's mip-0 render target view (the terrain render).</summary>
	public CpuDescriptorHandle ColorRtv => _rtvHeapRtv[0];

	/// <summary>The reflection depth map's DSV.</summary>
	public CpuDescriptorHandle DepthDsv => _dsvHeap!.GetCPUDescriptorHandleForHeapStart();

	public bool Ready => _color != null && _depth != null && _temp != null && _blurPipeline != null;

	public int Width { get; private set; }

	public int Height { get; private set; }

	/// <summary>Mip <paramref name="mip"/>'s size, the viewport each blur draw covers.</summary>
	public static (int Width, int Height) MipSize(int width, int height, int mip) =>
		(Math.Max(1, width >> mip), Math.Max(1, height >> mip));

	/// <summary>Creates (or recreates) the three targets and their views, and reports the size and memory.</summary>
	public void CreateTargets(int width, int height)
	{
		// A minimized window reports a 1x1 (or 2x2) client area; a 3-mip target cannot exist there
		// (d3d12:722). Keep the previous targets until the window has a size that can carry the
		// engine's 3 mips; the next resize recreates them.
		if (MipCount <= 0)
		{
			Console.WriteLine("reflection targets: not created - the mip count could not be read from Anno1800.exe (NF-ENGINE-CONSTANT ReflectionMipCount)");
			return;
		}
		if (width < MipCount || height < MipCount)
		{
			Console.WriteLine($"reflection targets: skipped {width}x{height}; the engine target has {MipCount} mips, so a window smaller than {MipCount}x{MipCount} keeps the previous reflection targets");
			return;
		}
		DisposeTargets();
		Width = width;
		Height = height;
		uint w = (uint)Math.Max(1, width);
		uint h = (uint)Math.Max(1, height);
		_color = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			// Creation 0x141ec3d44: mip count 3; format id 0x1b = RGBA16F (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.6)).
			ResourceDescription.Texture2D(Format.R16G16B16A16_Float, w, h, 1, (ushort)MipCount, 1, 0, ResourceFlags.AllowRenderTarget),
			ResourceStates.PixelShaderResource,
			new ClearValue(Format.R16G16B16A16_Float, Empty));
		// R32_Typeless so the D32_Float DSV and the R32_Float SRV share one allocation (the same pair
		// the scene depth uses). The engine's target is D32S8_TYPELESS; the terrain reflection
		// technique reads no stencil, so D32 is the same behaviour - printed by the caller.
		_depth = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			ResourceDescription.Texture2D(Format.R32_Typeless, w, h, 1, 1, 1, 0, ResourceFlags.AllowDepthStencil),
			ResourceStates.DepthWrite,
			new ClearValue(DepthFormat, 1f, 0));
		_temp = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			ResourceDescription.Texture2D(Format.R16G16B16A16_Float, w, h, 1, (ushort)MipCount, 1, 0, ResourceFlags.AllowRenderTarget),
			ResourceStates.PixelShaderResource,
			new ClearValue(Format.R16G16B16A16_Float, Empty));
		_colorState = ResourceStates.PixelShaderResource;
		_tempState = ResourceStates.PixelShaderResource;
		_depthState = ResourceStates.DepthWrite;

		// Views: colour mip 0 (the terrain render), temp mips 1 and 2 (the two blur draws), one DSV.
		_rtvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.RenderTargetView, (uint)MipCount, DescriptorHeapFlags.None);
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		if (_rtvHeapRtv.Length != MipCount)
		{
			_rtvHeapRtv = new CpuDescriptorHandle[MipCount];
		}
		_rtvHeapRtv[0] = _rtvHeap.GetCPUDescriptorHandleForHeapStart();
		for (int i = 1; i < MipCount; i++)
		{
			_rtvHeapRtv[i] = _rtvHeapRtv[0];
			_rtvHeapRtv[i].Ptr += (nuint)(increment * (uint)i);
		}
		_device.CreateRenderTargetView(_color, new RenderTargetViewDescription
		{
			Format = Format.R16G16B16A16_Float,
			ViewDimension = RenderTargetViewDimension.Texture2D,
			Texture2D = new Texture2DRenderTargetView { MipSlice = 0 },
		}, _rtvHeapRtv[0]);
		for (int mip = 1; mip < MipCount; mip++)
		{
			_device.CreateRenderTargetView(_temp, new RenderTargetViewDescription
			{
				Format = Format.R16G16B16A16_Float,
				ViewDimension = RenderTargetViewDimension.Texture2D,
				// sub_141dac940 (PROVEN): both blur draws render into RT_REFLECTION_MAP_TEMP subresource 0, top-left
				// (W>>mip, H>>mip) viewport, not into temp mips 1/2.
				Texture2D = new Texture2DRenderTargetView { MipSlice = 0 },
			}, _rtvHeapRtv[mip]);
		}
		_dsvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.DepthStencilView, 1, DescriptorHeapFlags.None);
		_device.CreateDepthStencilView(_depth, new DepthStencilViewDescription
		{
			Format = DepthFormat,
			ViewDimension = DepthStencilViewDimension.Texture2D,
		}, _dsvHeap.GetCPUDescriptorHandleForHeapStart());
		Console.WriteLine(
			$"reflection targets: RT_REFLECTION_MAP_COLOR {w}x{h} RGBA16F {MipCount} mip(s) (x{ColorMiB(w, h):0.#} MiB), RT_REFLECTION_MAP_DEPTH {w}x{h} D32 (R32_Typeless: D32_Float DSV + R32_Float SRV; engine D32S8_TYPELESS, no stencil is read) (x{(double)w * h * 4 / (1024 * 1024):0.#} MiB), RT_REFLECTION_MAP_TEMP {w}x{h} RGBA16F {MipCount} mip(s) (x{ColorMiB(w, h):0.#} MiB); total {2 * ColorMiB(w, h) + ((double)w * h * 4 / (1024 * 1024)):0.#} MiB at this size (back buffer x settings+0xf0; 0x141ec3d44/0x141ec3d73/0x141ec3ef6)");
	}

	private static double ColorMiB(uint width, uint height)
	{
		// 8 bytes per texel, mip 0..2 = 4/3 of mip 0.
		double bytes = 0;
		for (int mip = 0; mip < MipCount; mip++)
		{
			double mw = Math.Max(1, width >> mip);
			double mh = Math.Max(1, height >> mip);
			bytes += mw * mh * 8.0;
		}
		return bytes / (1024 * 1024);
	}

	/// <summary>
	/// Begins the terrain render into the colour map: colour to RENDER_TARGET, depth to DEPTH_WRITE,
	/// both cleaned to the "nothing drawn here" state (<c>alpha 0</c> is what the shipped blur's
	/// <c>step(0.001, a)</c> reads as empty, so the water falls back to the sky there), the full
	/// back-buffer viewport and the full scissor.
	/// </summary>
	public void BeginTerrain(ID3D12GraphicsCommandList commandList)
	{
		if (!Ready)
		{
			return;
		}
		Transition(commandList, _color!, ref _colorState, ResourceStates.RenderTarget);
		Transition(commandList, _depth!, ref _depthState, ResourceStates.DepthWrite);
		commandList.OMSetRenderTargets(_rtvHeapRtv[0], _dsvHeap!.GetCPUDescriptorHandleForHeapStart());
		commandList.ClearRenderTargetView(_rtvHeapRtv[0], Empty);
		commandList.ClearDepthStencilView(_dsvHeap.GetCPUDescriptorHandleForHeapStart(), ClearFlags.Depth, 1f, 0);
		commandList.RSSetViewport(new Viewport(0, 0, Width, Height, 0f, 1f));
		commandList.RSSetScissorRects([new RawRect(0, 0, Width, Height)]);
	}

	/// <summary>
	/// Ends the terrain render: the colour map becomes a pixel-shader resource (the blur reads it) and
	/// the depth map becomes one too (the water reads it). The depth stays a plain depth target for
	/// the next frame, when <see cref="BeginTerrain"/> transitions it back.
	/// </summary>
	public void EndTerrain(ID3D12GraphicsCommandList commandList)
	{
		if (!Ready)
		{
			return;
		}
		Transition(commandList, _color!, ref _colorState, ResourceStates.PixelShaderResource);
		Transition(commandList, _depth!, ref _depthState, ResourceStates.PixelShaderResource);
	}

	/// <summary>
	/// The two <c>psWaterReflection</c> draws and the two copies (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.6)): draw with
	/// <c>cMipMapLevel</c> 0.0 into temp mip 1, copy it into colour mip 1; draw with 1.0 into temp
	/// mip 2, copy it into colour mip 2. The second draw therefore reads the colour map's mip 1 -
	/// the first result - which is what the captured order (draw, copy, draw, copy) does.
	/// <para>
	/// <paramref name="srvHeap"/> must hold the colour map's SRV at
	/// <see cref="ColorSrvSlot"/>; the blur's input is that map, over all three mips.
	/// </para>
	/// </summary>
	public void RecordBlurAndCopy(ID3D12GraphicsCommandList commandList, ID3D12DescriptorHeap srvHeap)
	{
		if (!Ready)
		{
			return;
		}
		Transition(commandList, _temp!, ref _tempState, ResourceStates.RenderTarget);
		commandList.SetGraphicsRootSignature(_blurRootSignature);
		commandList.SetDescriptorHeaps(srvHeap);
		commandList.SetGraphicsRootDescriptorTable((uint)_tableParameter, HeapSlot(srvHeap, ColorSrvSlot));
		commandList.SetPipelineState(_blurPipeline!);
		commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
		commandList.IASetVertexBuffers(0, new VertexBufferView(_quad.GPUVirtualAddress, 30 * sizeof(float), 5 * sizeof(float)));
		for (int mip = 1; mip < MipCount; mip++)
		{
			(int mipWidth, int mipHeight) = MipSize(Width, Height, mip);
			commandList.OMSetRenderTargets(_rtvHeapRtv[mip]);
			commandList.RSSetViewport(new Viewport(0, 0, mipWidth, mipHeight, 0f, 1f));
			commandList.RSSetScissorRects([new RawRect(0, 0, mipWidth, mipHeight)]);
			// cMipMapLevel: 0.0 for the first draw, 1.0 for the second (two distinct buffers of
			// ResourceId::1551 at offset 0 in the capture), the compiled root's 32-bit constant block.
			commandList.SetGraphicsRoot32BitConstants((uint)_constantsParameter, [(float)(mip - 1)], 0);
			commandList.DrawInstanced(6, 1, 0, 0);
			// The result goes into colour mip `mip` unchanged: CopyTextureRegion does not resample,
			// which is why the draw above covers exactly this mip's size.
			Transition(commandList, _temp!, ref _tempState, ResourceStates.CopySource);
			Transition(commandList, _color!, ref _colorState, ResourceStates.CopyDest);
			commandList.CopyTextureRegion(
				new TextureCopyLocation(_color!, (uint)mip),
				0,
				0,
				0,
				// sub_141dac940: the copy source is TEMP subresource 0, the region the draw covered.
				new TextureCopyLocation(_temp!, 0),
				new Box(0, 0, 0, mipWidth, mipHeight, 1));
			Transition(commandList, _color!, ref _colorState, ResourceStates.PixelShaderResource);
			Transition(commandList, _temp!, ref _tempState, ResourceStates.RenderTarget);
		}
		Transition(commandList, _temp!, ref _tempState, ResourceStates.PixelShaderResource);
	}

	private GpuDescriptorHandle HeapSlot(ID3D12DescriptorHeap heap, int slot)
	{
		GpuDescriptorHandle handle = heap.GetGPUDescriptorHandleForHeapStart();
		handle.Ptr += (ulong)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * (uint)slot);
		return handle;
	}

	/// <summary>
	/// Transitions <b>every</b> subresource. The colour and temp maps have three mips, and
	/// <c>ResourceBarrierTransition(resource, before, after)</c> takes subresource 0 — i.e. mip 0 only.
	/// With it the mip 1 and mip 2 render targets stayed in PIXEL_SHADER_RESOURCE and the two blur
	/// draws were dropped (colour mips 1/2 read back as zeros while the clears on the same RTVs worked).
	/// </summary>
	private static void Transition(ID3D12GraphicsCommandList commandList, ID3D12Resource resource, ref ResourceStates state, ResourceStates next)
	{
		if (state == next)
		{
			return;
		}
		commandList.ResourceBarrierTransition(resource, state, next, uint.MaxValue);
		state = next;
	}

	private void DisposeTargets()
	{
		_color?.Dispose();
		_color = null;
		_depth?.Dispose();
		_depth = null;
		_temp?.Dispose();
		_temp = null;
		_rtvHeap?.Dispose();
		_rtvHeap = null;
		_dsvHeap?.Dispose();
		_dsvHeap = null;
	}

	public void Dispose()
	{
		DisposeTargets();
		_blurPipeline?.Dispose();
		_blurRootSignature?.Dispose();
		_quad.Dispose();
	}
}
