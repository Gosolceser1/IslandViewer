using System.Globalization;
using IslandEditor.Sequence;
using IslandEditor.Formats.Effects;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's water-effects pass (<c>data/shaders/fx/water_effects.fx</c>, pass 0x03 "Render Water Effects",
/// <c>FUN_141d1ba30</c>, docs/anno1800/water/ANNO1800-WATER.md:195/211): the coast spray particles.
/// <list type="bullet">
/// <item><c>WaterEffectsUpdate</c> (:879): one full-screen strip into the three particle-state targets
/// (<c>RTT_WATER_PARTICLES</c>, R32G32B32A32_FLOAT, captured 100367, ANNO1800-WATER.md:6564), reading the previous
/// set (<c>cParticlesMap0/1/2</c>, :87-89) - two sets, ping-ponged (<c>RT_WATER_PARTICLES_MAP_{0,1}_*</c>,
/// ANNO1800-16-RENDERER-CORE.md:1625-1630).</item>
/// <item><c>WaterEffectsRender/1/2</c> (:893-933): one quad strip instanced once per state texel into the scene
/// colour, billboards in the Y, X and Z planes (vsWaterEffectsRender mode 0/1/2, :327-345).</item>
/// </list>
/// The map edge is the variant's own local define <c>PARTICLE_MAP_SIZE</c> (96 in every water_effects variant; the
/// exe pool <c>0x14550DDE0</c> = 96, <c>0x14550D4C0</c> = 1/96, block <c>0x14550F130</c>; capture 100367
/// cParticleMapSettings (96, 96, 9216, 1/96) and 9,216 instances per render draw - docs/anno1800/readers/
/// ENGINE-READERS-CATALOG.md §23). The pass runs after the water draws (it reads the depth and stencil the water
/// wrote, :112-124) and before the decals.
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The per-frame slot binds below report each missing source once per viewer.</summary>
	private bool _wfxVisibilityReported;

	private readonly HashSet<string> _wfxPhysicalReported = [];

	private static readonly string[] WaterEffectsRenderTechniques = ["WaterEffectsRender", "WaterEffectsRender1", "WaterEffectsRender2"];

	/// <summary>The three state targets' format: what capture 100367 binds for the update (ANNO1800-WATER.md:6564).</summary>
	private const Format WaterParticleFormat = Format.R32G32B32A32_Float;

	private InlandPass? _wfxUpdate;
	private readonly List<InlandPass> _wfxRender = [];
	private readonly ID3D12Resource?[,] _wfxMaps = new ID3D12Resource?[2, 3];
	private ID3D12DescriptorHeap? _wfxRtvHeap;
	private ID3D12Resource? _wfxConstants;
	private ID3D12Resource? _wfxQuad;
	private ID3D12Resource? _wfxSpray;
	private ID3D12Resource? _wfxZero;
	private int _wfxSize;
	private int _wfxParity;
	private bool _wfxCleared;
	private bool _wfxReported;
	private InlandPass? _allocatingPass;
	private const int WaterEffectsBlockBytes = 256;

	private bool WaterEffectsActive => _wfxUpdate != null && _wfxRender.Count == WaterEffectsRenderTechniques.Length;

	/// <summary>Builds the pass from the one water_effects variant for this device's globals.</summary>
	private void CreateShippedWaterEffects(ArchiveGameDataSource source, Dictionary<string, DxbcShader.ConstantBuffer> buffers)
	{
		if (ShippedDiag("nowatereffects"))
		{
			Console.WriteLine("DIAG     water effects: skipped (ISLAND_SHIPPED_DIAG nowatereffects)");
			return;
		}

		(FxoDocument Document, FxoEffectFile Effect, string Path)? variant = LoadSingleVariant(source, EngineShaderPath(0x1452004d0, "WaterEffectsEffectPath"));
		if (variant == null)
		{
			return;
		}
		FxoDocument document = variant.Value.Document;
		string? sizeDefine = document.LocalDefines.Concat(document.GlobalDefines).FirstOrDefault(define => define.StartsWith("PARTICLE_MAP_SIZE=", StringComparison.Ordinal));
		if (sizeDefine == null || !float.TryParse(sizeDefine["PARTICLE_MAP_SIZE=".Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out float size) || size < 1f)
		{
			Log.NotFound("NF-WATER-EFFECTS", "water.effects.size", $"water effects: {Path.GetFileName(variant.Value.Path)} declares no PARTICLE_MAP_SIZE local define; the particle maps cannot be sized, the pass is not built");
			return;
		}
		_wfxSize = (int)size;
		// WaterParticleVertex is one float2 position (VSInputWaterEffectsUpdate / VSInputWaterEffectsRender, water_effects.fx:56-59, 274-277).
		_wfxUpdate = CreateInlandPass(document, variant.Value.Effect, "WaterEffectsUpdate", 0, [WaterParticleFormat, WaterParticleFormat, WaterParticleFormat], Format.Unknown, 1, buffers, "P2f");
		_wfxUpdate = WithTableSets(_wfxUpdate);
		foreach (string technique in WaterEffectsRenderTechniques)
		{
			// No depth target: psWaterEffectsRender tests depth in software against cDepthBuffer (clip, water_effects.fx:424-428)
			// and sbWaterEffectsRender writes none (:862). Binding the depth as a DSV while the same pass reads it as an SRV
			// would need a read-only DSV view the viewer does not create; a viewer rendering rule.
			_wfxRender.Add(WithTableSets(CreateInlandPass(document, variant.Value.Effect, technique, 0, [Format.R16G16B16A16_Float], Format.Unknown, _msaaSamples, buffers, "P2f")));
		}
		foreach (string techniqueName in WaterEffectsRenderTechniques)
		{
			FxoTechnique technique = document.Techniques.First(item => item.Name == techniqueName);
			FxoShader? ps = variant.Value.Effect.Find(technique.Passes[0].PixelShader);
			IReadOnlyList<DxbcShader.OutputElement> outputs = ps?.Dxbc is { } dxbc ? DxbcShader.ReadOutputs(dxbc) : [];
			Console.WriteLine($"water    effects {techniqueName}: PS {ps?.EntryPoint ?? "NOT FOUND"} outputs " +
				string.Join(", ", outputs.Select(output => $"{output.Semantic}{output.Index}[{output.Components}]")) +
				$"; target {Format.R16G16B16A16_Float}");
		}
		for (int set = 0; set < 2; set++)
		{
			for (int map = 0; map < 3; map++)
			{
				ID3D12Resource target = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
					ResourceDescription.Texture2D(WaterParticleFormat, (uint)_wfxSize, (uint)_wfxSize, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget),
					ResourceStates.PixelShaderResource | ResourceStates.NonPixelShaderResource, new ClearValue(WaterParticleFormat, new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f)));
				target.Name = $"water.effects RT_WATER_PARTICLES_MAP_{set}_{map}";
				_wfxMaps[set, map] = target;
			}
		}
		_wfxRtvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.RenderTargetView, 6, DescriptorHeapFlags.None);
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		for (int i = 0; i < 6; i++)
		{
			CpuDescriptorHandle handle = _wfxRtvHeap.GetCPUDescriptorHandleForHeapStart();
			handle.Ptr += (nuint)(rtvIncrement * i);
			_device.CreateRenderTargetView(_wfxMaps[i / 3, i % 3], null, handle);
		}
		_wfxConstants = CreateUploadBuffer((ulong)(WaterEffectsBlockBytes * FrameCount));
		// The one quad both techniques draw: positions in [-1, 1] (the update maps them to the full target, :79-81;
		// the render turns them into billboard corners and TexCoords = (pos + 1) * (0.5, -0.5), :371).
		float[] quad = [-1f, 1f, 1f, 1f, -1f, -1f, 1f, -1f];
		_wfxQuad = CreateUploadBuffer((ulong)(quad.Length * 4));
		quad.CopyTo(_wfxQuad.Map<float>(0, quad.Length));
		_wfxQuad.Unmap(0, null);
		// Diagnostic only (wfxzero): a one-texel zero map for the render pass, to tell a wrong
		// descriptor set apart from wrong geometry/constants when the update state is empty.
		_wfxZero = Placeholder2D("wfx.zero", "water-effects render diagnostic: a cleared particle map", new byte[16], 1, 1, WaterParticleFormat, false, 16, ResourceStates.AllShaderResource);
		// cDiffuseMap0: the spray atlas psWaterEffectsRender samples as 9 columns x 2 rows (:412-415). The engine loads
		// data/graphics/effects/water/particles_spray2.psd at 0x141ec3a9b and stores it at water manager +0x1d8 (0x141ec3af8;
		// loader sub_141ec3510 called by sub_141ec2550 on the manager). PROVEN binding (BN, Anno1800.exe): the water-effects
		// loaded callback sub_141d1bc80 stores the "cDiffuseMap0" handle at +0x1b8, and sub_141d1ba30 sets that handle to
		// [[0x1462bc748]+0x1d8] (0x141d1babb, 0x141d1bc14).
		_wfxSpray = UploadEngineTexture(EngineWaterTextures.SprayParticles);
		if (_wfxSpray == null)
		{
			Log.NotFound("NF-WATER-EFFECTS-SPRAY", "water.effects.spray", $"water effects: {EngineWaterTextures.SprayParticles.Path} did not load; cDiffuseMap0 (engine: [[0x1462bc748]+0x1d8], sub_141d1ba30) gets a null view");
		}
		else
		{
			Console.WriteLine($"water    effects: cDiffuseMap0 <- {EngineWaterTextures.SprayParticles.Path} ({_wfxSpray.Description.Width}x{_wfxSpray.Description.Height}); engine: loaded at 0x141ec3a9b into water manager +0x1d8, bound by sub_141d1ba30 to handle +0x1b8 = cDiffuseMap0 (sub_141d1bc80) - PROVEN");
		}
		Console.WriteLine($"water    effects: {Path.GetFileName(variant.Value.Path)} ({sizeDefine}), {_wfxSize}x{_wfxSize} particle maps x 3 x 2 sets {WaterParticleFormat}, update + {WaterEffectsRenderTechniques.Length} render technique(s), {_wfxSize * _wfxSize} instance(s) per render draw (water_effects.fx:879-933; ENGINE-READERS-CATALOG.md §23)");
	}

	/// <summary>The pass's tables exist per ping-pong parity, not per flow cluster.</summary>
	private static InlandPass WithTableSets(InlandPass pass) => new()
	{
		Root = pass.Root, Pipeline = pass.Pipeline, Technique = pass.Technique, StencilRef = pass.StencilRef, Names = pass.Names, TableSets = 2,
	};

	private IEnumerable<InlandPass> WaterEffectsPasses()
	{
		if (_wfxUpdate != null)
		{
			yield return _wfxUpdate;
		}
		foreach (InlandPass pass in _wfxRender)
		{
			yield return pass;
		}
	}

	/// <summary>
	/// The descriptors only this pass names. <paramref name="parity"/> is the table set: the update with parity p reads
	/// set p and writes set 1 - p; the render with parity p reads the set the update just wrote (1 - p).
	/// </summary>
	private bool WriteWaterEffectsDescriptor(CpuDescriptorHandle handle, string name, int parity, int frame)
	{
		if (_allocatingPass == null || !WaterEffectsPasses().Contains(_allocatingPass))
		{
			return false;
		}
		bool update = ReferenceEquals(_allocatingPass, _wfxUpdate);
		int set = update ? parity : 1 - parity;
		switch (name)
		{
			case "cParticlesMap0":
			case "cParticlesMap1":
			case "cParticlesMap2":
				if (!update && _wfxZero != null
					&& (ShippedDiag("wfxzero") || ShippedDiag("wfxzero" + (name[^1] - '0'))))
				{
					ShippedSrv(handle, _wfxZero);
					return true;
				}
				_device.CreateShaderResourceView(_wfxMaps[set, name[^1] - '0'], new ShaderResourceViewDescription
				{
					Format = WaterParticleFormat,
					ViewDimension = ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = ShaderComponentMapping.Default,
					Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
				}, handle);
				return true;
			case "cDiffuseMap0":
				ShippedSrv(handle, _wfxSpray);
				return true;
			case "cDepthBuffer":
			case "cStencilBuffer":
				// The frame depth with the water written (water_effects.fx:24-28 "Depth/Stencil of the scene with water"):
				// the depth plane as R32, the stencil plane as G8 uint (D32_FLOAT_S8X24_UINT planes).
				bool stencil = name == "cStencilBuffer";
				Format format = stencil ? Format.X32_Typeless_G8X24_UInt : FrameDepthSrvFormat;
				_device.CreateShaderResourceView(_depth, _msaaSamples > 1
					? new ShaderResourceViewDescription { Format = format, ViewDimension = ShaderResourceViewDimension.Texture2DMultisampled, Shader4ComponentMapping = ShaderComponentMapping.Default }
					: new ShaderResourceViewDescription { Format = format, ViewDimension = ShaderResourceViewDimension.Texture2D, Shader4ComponentMapping = ShaderComponentMapping.Default, Texture2D = new Texture2DShaderResourceView { MipLevels = 1, PlaneSlice = stencil ? 1u : 0u } }, handle);
				return true;
			case "cLargeWaveGradientMap":
				return RecreateWaterSlot(handle, name, WaterPass.LargeWaveGradientSrvSlot);
			case "cWaterFlowMap":
				return RecreateWaterSlot(handle, name, WaterPass.FlowSrvSlot);
			case "cPhysicalWavesMap0":
			case "cPhysicalWavesMap1":
				// The engine ocean runs the shipped csPhysicalWaves (Dx12Viewer.EngineOceanSurf, window per sub_141ec5e50); its
				// state/normal pair is the engine's effect input. Bound by frame slot exactly as the ocean binds it: frame f
				// samples the parity the step of frame f wrote (1 - f).
				ID3D12Resource? physical = name == "cPhysicalWavesMap0"
					? (frame == 0 ? _oceanSurfState1 : _oceanSurfState0)
					: (frame == 0 ? _oceanSurfNormal1 : _oceanSurfNormal0);
				if (physical != null)
				{
					ShippedSrv(handle, physical);
					return true;
				}
				if (!_wfxPhysicalReported.Contains(name))
				{
					_wfxPhysicalReported.Add(name);
					Log.Omission("RO-WATER-EFFECTS-PHYS", "water.effects.physical", $"water effects: {name} is a null view - the engine ocean's csPhysicalWaves pass did not build in this run (see NF-OCEAN-SURF)");
				}
				WriteNullTexture2DSrv(handle);
				return true;
			case "cPropBlurredVisibilityTex":
				if (_propVisibilityTexture == null)
				{
					if (!_wfxVisibilityReported)
					{
						_wfxVisibilityReported = true;
						Log.NotFound("NF-WATER-PROPVIS", "water.effects.visibility", "water effects: cPropBlurredVisibilityTex has no uploaded grid; bound as a null view and the spray is not damped");
					}
					WriteNullTexture2DSrv(handle);
				}
				else
				{
					ShippedSrv(handle, _propVisibilityTexture);
				}
				return true;
			default:
				return false;
		}
	}

	private readonly Dictionary<string, ID3D12Resource?> _wfxSources = [];

	private bool RecreateWaterSlot(CpuDescriptorHandle handle, string name, int slot)
	{
		ID3D12Resource? source = _water?.ViewResource(slot);
		_inlandSlotSources[name] = (slot, source);
		if (_water == null || !_water.RecreateSrv(slot, handle))
		{
			ReportInlandUnbound(name, $"the water pass holds no view at slot {slot}");
			WriteNullTexture2DSrv(handle);
		}
		return true;
	}

	/// <summary>True when the surf step swapped its state map since the tables were written (it ping-pongs per step).</summary>
	private bool WaterEffectsSourceChanged()
	{
		foreach ((string name, ID3D12Resource? written) in _wfxSources)
		{
			ID3D12Resource? now = null;
			if (!ReferenceEquals(now, written))
			{
				return true;
			}
		}
		return false;
	}

	private void WriteWaterEffectsBlock()
	{
		Span<byte> block = _wfxConstants!.Map<byte>(0, WaterEffectsBlockBytes * FrameCount).Slice((int)_frameIndex * WaterEffectsBlockBytes, WaterEffectsBlockBytes);
		block.Clear();
		IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> layout = _inlandBuffers!;
		float edge = _wfxSize;
		// cParticleMapSettings = (edge, edge, edge^2, 1/edge): the exe block 0x14550F130 and capture 100367 (96, 96, 9216, 1/96).
		Set(layout, "cbWaterEffects", block, "cParticleMapSettings", edge, edge, edge * edge, 1f / edge);
		// cDepthBufferSize: the depth target's size (capture 100367: 3840 x 2160 = its frame), read by LOADDEPTHMS (:119-123).
		Set(layout, "cbWaterEffects", block, "cDepthBufferSize", _width, _height);
		// cTexelSize: no line of water_effects.fx reads it (grep of the shipped source); capture 100367 binds 0. Left 0.
		_wfxConstants.Unmap(0, null);
	}

	/// <summary>
	/// Runs after the inland draws with the frame depth in DEPTH_WRITE: update the particle state, then the three
	/// billboard draws into <paramref name="rtv"/>. Leaves the depth in DEPTH_WRITE and the DSV bound.
	/// </summary>
	private System.Numerics.Matrix4x4 _wfxViewProjection;

	/// <summary>
	/// Rebinds the render passes' <c>cParticlesMap0/1/2</c> table to the set the update just wrote.
	/// The table allocation maps parity to the opposite set; doing this from the frame's actual read/write
	/// indices removes any dependence on that allocation order (and is what the shipped pass requires:
	/// render reads the maps just written, update reads the previous pair).
	/// </summary>
	private void RebindWaterEffectsParticleMaps(int frame, int read, int write)
	{
		if (_inlandHeap == null || _wfxSize <= 0)
		{
			return;
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle heapStart = _inlandHeap.GetCPUDescriptorHandleForHeapStart();
		foreach (InlandPass pass in _wfxRender)
		{
			for (int p = 0; p < pass.Technique.Parameters.Count; p++)
			{
				FxoRootParameter parameter = pass.Technique.Parameters[p];
				if (parameter.Type != 0 || parameter.Ranges.Count == 0 || parameter.Ranges.Any(range => range.Space == 1))
				{
					continue;
				}
				if (!pass.Tables.TryGetValue((frame, read, p), out int first))
				{
					continue;
				}
				int offset = 0;
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint i = 0; i < range.Count; i++)
					{
						string? name = NameFor(pass.Names, parameter.Visibility, RangeClass(range.Type), range.Space, range.BaseRegister + i);
						if (name is "cParticlesMap0" or "cParticlesMap1" or "cParticlesMap2")
						{
							int map = name[^1] - '0';
							CpuDescriptorHandle handle = heapStart;
							handle.Ptr += (nuint)(increment * (uint)(first + offset + (int)i));
							_device.CreateShaderResourceView(_wfxMaps[write, map], new ShaderResourceViewDescription
							{
								Format = WaterParticleFormat,
								ViewDimension = ShaderResourceViewDimension.Texture2D,
								Shader4ComponentMapping = ShaderComponentMapping.Default,
								Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
							}, handle);
						}
					}
					offset += (int)range.Count;
				}
			}
		}
	}

	private void DrawShippedWaterEffects(CpuDescriptorHandle rtv, CpuDescriptorHandle dsv, System.Numerics.Matrix4x4 viewProjection)
	{
		_wfxViewProjection = viewProjection;
		if (!WaterEffectsActive || _inlandHeap == null)
		{
			return;
		}
		int frame = (int)_frameIndex;
		WriteWaterEffectsBlock();
		ulong block = _wfxConstants!.GPUVirtualAddress + (ulong)(frame * WaterEffectsBlockBytes);
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		CpuDescriptorHandle RtvOf(int set, int map)
		{
			CpuDescriptorHandle handle = _wfxRtvHeap!.GetCPUDescriptorHandleForHeapStart();
			handle.Ptr += (nuint)(rtvIncrement * ((set * 3) + map));
			return handle;
		}
		int read = _wfxParity, write = 1 - _wfxParity;
		ResourceStates readable = ResourceStates.PixelShaderResource | ResourceStates.NonPixelShaderResource;
		_commandList.ResourceBarrierTransition(_depth, ResourceStates.DepthWrite, ResourceStates.PixelShaderResource);
		for (int map = 0; map < 3; map++)
		{
			_commandList.ResourceBarrierTransition(_wfxMaps[write, map]!, readable, ResourceStates.RenderTarget);
		}
		if (!_wfxCleared)
		{
			// Every particle starts dead (age 0, :174): both sets are cleared once.
			_wfxCleared = true;
			for (int map = 0; map < 3; map++)
			{
				_commandList.ClearRenderTargetView(RtvOf(write, map), new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f));
				_commandList.ResourceBarrierTransition(_wfxMaps[read, map]!, readable, ResourceStates.RenderTarget);
				_commandList.ClearRenderTargetView(RtvOf(read, map), new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f));
				_commandList.ResourceBarrierTransition(_wfxMaps[read, map]!, ResourceStates.RenderTarget, readable);
			}
		}
		_commandList.SetDescriptorHeaps(_inlandHeap);
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_wfxQuad!.GPUVirtualAddress, 32, 8));
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleStrip);

		_commandList.OMSetRenderTargets([RtvOf(write, 0), RtvOf(write, 1), RtvOf(write, 2)]);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _wfxSize, _wfxSize));
		_commandList.RSSetScissorRect(_wfxSize, _wfxSize);
		_commandList.SetGraphicsRootSignature(_wfxUpdate!.Root);
		_commandList.SetPipelineState(_wfxUpdate.Pipeline);
		BindInlandRoot(_wfxUpdate, frame, read, -1, 0, "cbWaterEffects", block);
		_commandList.DrawInstanced(4, 1, 0, 0);
		for (int map = 0; map < 3; map++)
		{
			_commandList.ResourceBarrierTransition(_wfxMaps[write, map]!, ResourceStates.RenderTarget, readable);
		}

		_commandList.OMSetRenderTargets(rtv);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
		_commandList.RSSetScissorRect(_width, _height);
		uint instances = (uint)(_wfxSize * _wfxSize);
		RebindWaterEffectsParticleMaps(frame, read, write);
		foreach (InlandPass pass in _wfxRender)
		{
			if (ShippedDiag("wfxnorender"))
			{
				break;
			}
			_commandList.SetGraphicsRootSignature(pass.Root);
			_commandList.SetPipelineState(pass.Pipeline);
			// Parity "read" selects the render tables that read set 1 - read = the set just written.
			BindInlandRoot(pass, frame, read, -1, 0, "cbWaterEffects", block);
			_commandList.DrawInstanced(4, instances, 0, 0);
		}
		_wfxParity = write;
		_commandList.ResourceBarrierTransition(_depth, ResourceStates.PixelShaderResource, ResourceStates.DepthWrite);
		_commandList.OMSetRenderTargets(rtv, dsv);
		RestoreViewerRoot();
		if (!_wfxReported)
		{
			_wfxReported = true;
			Console.WriteLine($"water    effects: drawn after the water - WaterEffectsUpdate into set {write} ({_wfxSize}x{_wfxSize} viewport), then {_wfxRender.Count} x DrawInstanced(4, {instances}) billboards (Y/X/Z planes) into the scene colour, no depth target (software depth test, water_effects.fx:424-428)");
		}
	}

	private void DisposeShippedWaterEffects()
	{
		foreach (ID3D12Resource? map in _wfxMaps)
		{
			map?.Dispose();
		}
		_wfxRtvHeap?.Dispose();
		_wfxConstants?.Dispose();
		_wfxQuad?.Dispose();
		_wfxSpray?.Dispose();
		_wfxZero?.Dispose();
		foreach (InlandPass pass in WaterEffectsPasses())
		{
			pass.Pipeline.Dispose();
			pass.Root.Dispose();
		}
	}

	/// <summary>
	/// Diagnostic (<c>ISLAND_SHIPPED_DIAG=wfxcount</c>), after the captured frame: reads the particle state the last
	/// update wrote and prints how many particles are alive (age &gt; 0, water_effects.fx:174) and their size/age range.
	/// </summary>
	internal void DumpWaterEffectsState()
	{
		if (!ShippedDiag("wfxcount") || !WaterEffectsActive)
		{
			return;
		}
		for (int set = 0; set < 2; set++)
		{
			float[][] maps = ReadParticleSet(set);
			int alive = 0;
			float maxAge = 0f, maxSize = 0f, minY = float.MaxValue, maxY = float.MinValue;
			for (int i = 0; i < _wfxSize * _wfxSize; i++)
			{
				float age = maps[1][(i * 4) + 3];
				if (age <= 0f)
				{
					continue;
				}
				alive++;
				maxAge = MathF.Max(maxAge, age);
				maxSize = MathF.Max(maxSize, maps[0][(i * 4) + 3]);
				minY = MathF.Min(minY, maps[0][(i * 4) + 1]);
				maxY = MathF.Max(maxY, maps[0][(i * 4) + 1]);
			}
			Console.WriteLine(FormattableString.Invariant($"DIAG     water effects state (set {set}): {alive} of {_wfxSize * _wfxSize} particle(s) alive; max age {maxAge:0.###}, max size {maxSize:0.###}, y {(alive > 0 ? $"{minY:0.##}..{maxY:0.##}" : "-")}"));
		}

		float[][] ReadParticleSet(int set)
		{
			float[][] maps = new float[2][];
			for (int map = 0; map < 2; map++)
			{
				ID3D12Resource source = _wfxMaps[set, map]!;
				PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
				uint[] rows = new uint[1];
				ulong[] rowSizes = new ulong[1];
				_device.GetCopyableFootprints(source.Description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
				using ID3D12Resource readback = _device.CreateCommittedResource(new HeapProperties(HeapType.Readback), HeapFlags.None,
					ResourceDescription.Buffer(totalBytes, ResourceFlags.None, 0), ResourceStates.CopyDest, null);
				ResourceStates readable = ResourceStates.PixelShaderResource | ResourceStates.NonPixelShaderResource;
				_allocators[0].Reset();
				_commandList.Reset(_allocators[0], null);
				_commandList.ResourceBarrierTransition(source, readable, ResourceStates.CopySource);
				_commandList.CopyTextureRegion(new TextureCopyLocation(readback, footprints[0]), 0, 0, 0, new TextureCopyLocation(source, 0), null);
				_commandList.ResourceBarrierTransition(source, ResourceStates.CopySource, readable);
				_commandList.Close();
				_queue.ExecuteCommandLists([_commandList]);
				WaitForFenceValue(_gpuFence.Signal(_queue));
				uint pitch = footprints[0].Footprint.RowPitch;
				Span<byte> mapped = readback.Map<byte>(0, (int)totalBytes);
				maps[map] = new float[_wfxSize * _wfxSize * 4];
				for (int y = 0; y < _wfxSize; y++)
				{
					System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(mapped.Slice((int)(y * pitch), _wfxSize * 16)).CopyTo(maps[map].AsSpan(y * _wfxSize * 4));
				}
				readback.Unmap(0, null);
			}
			return maps;
		}
	}

	private byte[] ReadBackSubresource(ID3D12Resource source, uint subresource, ResourceStates state, out uint pitch)
	{
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(source.Description, subresource, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		footprints[0].Offset = 0;
		using ID3D12Resource readback = _device.CreateCommittedResource(new HeapProperties(HeapType.Readback), HeapFlags.None,
			ResourceDescription.Buffer(totalBytes, ResourceFlags.None, 0), ResourceStates.CopyDest, null);
		_allocators[0].Reset();
		_commandList.Reset(_allocators[0], null);
		_commandList.ResourceBarrierTransition(source, state, ResourceStates.CopySource);
		_commandList.CopyTextureRegion(new TextureCopyLocation(readback, footprints[0]), 0, 0, 0, new TextureCopyLocation(source, subresource), null);
		_commandList.ResourceBarrierTransition(source, ResourceStates.CopySource, state);
		_commandList.Close();
		_queue.ExecuteCommandLists([_commandList]);
		WaitForFenceValue(_gpuFence.Signal(_queue));
		pitch = footprints[0].Footprint.RowPitch;
		byte[] bytes = readback.Map<byte>(0, (int)totalBytes).ToArray();
		readback.Unmap(0, null);
		return bytes;
	}

	/// <summary>
	/// Diagnostic (<c>ISLAND_SHIPPED_DIAG=wfxgate</c>, single-sample runs only): evaluates the spray spawn gate of
	/// psWaterEffectsUpdate (water_effects.fx:96-210) on the CPU at every particle texel's centre, from the captured
	/// frame's depth (with water, plane 0), stencil (plane 1), cDepthBufferCopy (without water) and the island's
	/// WaterInfos, and prints how many cells each term rejects in the shader's order. The wave-crest term (gradient .a,
	/// surf height) is not evaluated: the cells that pass every other term are printed as the crest candidates.
	/// </summary>
	private void DumpWaterEffectsGate()
	{
		if (!ShippedDiag("wfxgate") || !WaterEffectsActive || _depthCopy == null)
		{
			return;
		}
		if (_msaaSamples > 1)
		{
			Console.WriteLine("DIAG     water effects gate: needs --msaa Off (a multisampled depth cannot be read back)");
			return;
		}
		byte[] depth1 = ReadBackSubresource(_depth, 0, ResourceStates.DepthWrite, out uint pitch1);
		byte[] stencilBytes = ReadBackSubresource(_depth, 1, ResourceStates.DepthWrite, out uint pitchS);
		byte[] depth0 = ReadBackSubresource(_depthCopy, 0, ResourceStates.PixelShaderResource, out uint pitch0);
		System.Numerics.Matrix4x4.Invert(_wfxViewProjection, out System.Numerics.Matrix4x4 inverse);
		System.Numerics.Vector3 eye = _camera.Position;
		WaterGridView? infos = _terrain?.WaterInfos is { Width: > 0 } grid ? new WaterGridView(grid.Data, grid.Width, grid.Height) : null;
		float fovZ = MathF.Tan(_camera.FieldOfView * 0.5f);
		int edge = _wfxSize;
		int[] rejected = new int[6];
		int candidates = 0;
		List<float> thickness = [];
		List<float> waterlineR = [];
		int waterlineInWindow = 0;
		for (int ty = 0; ty < edge; ty++)
		{
			for (int tx = 0; tx < edge; tx++)
			{
				float u = (tx + 0.5f) / edge, v = (ty + 0.5f) / edge;
				int px = Math.Clamp((int)(u * _width), 0, _width - 1), py = Math.Clamp((int)(v * _height), 0, _height - 1);
				float d0 = BitConverter.ToSingle(depth0, (int)(py * pitch0) + (px * 4));
				float d1 = BitConverter.ToSingle(depth1, (int)(py * pitch1) + (px * 4));
				byte stencil = stencilBytes[(int)(py * pitchS) + px];
				float ndcX = (u * 2f) - 1f, ndcY = 1f - (v * 2f);
				System.Numerics.Vector3 World(float depth)
				{
					System.Numerics.Vector4 h = System.Numerics.Vector4.Transform(new System.Numerics.Vector4(ndcX, ndcY, depth, 1f), inverse);
					return new System.Numerics.Vector3(h.X, h.Y, h.Z) / h.W;
				}
				System.Numerics.Vector3 w0 = World(d0), w1 = World(d1);
				float l = (w0 - eye).Length() - (w1 - eye).Length();
				float viewZ = System.Numerics.Vector3.Dot(w1 - eye, _camera.Forward);
				uint particleId = (uint)(u * edge) + (uint)(v * edge * (edge + 1));
				uint camDistFac = Math.Max(1u, (uint)(MathF.Pow(1f - Math.Clamp(fovZ * viewZ / 30f, 0f, 1f), 3f) * edge * 0.5f));
				float infoB = 0f, infoR = 1f;   // past the grid: the engine's fill 0x0000ffff = (1,1,0,0) (0x141d18dd4)
				if (infos is { } g && _terrain is { GridWorldX: > 0f, GridWorldZ: > 0f } t
					&& w1.X >= 0f && w1.Z >= 0f && w1.X < t.GridWorldX && w1.Z < t.GridWorldZ)
				{
					int ix = Math.Clamp((int)(w1.X / (t.GridWorldX / g.Width)), 0, g.Width - 1), iz = Math.Clamp((int)(w1.Z / (t.GridWorldZ / g.Height)), 0, g.Height - 1);
					infoR = g.Data[(((iz * g.Width) + ix) * 4) + 0] / 255f;
					infoB = g.Data[(((iz * g.Width) + ix) * 4) + 2] / 255f;
				}
				// The crest terms of :186/:210 at waterline cells (stencil set, 0 < l < 1 m, not sky):
				// foamCrestsLarge = cLargeWaveGradientMap.a * waterInfos.r, so r <= 0.33 makes the FFT arm
				// unreachable whenever .a <= 1; the surf arm needs the cell inside the physical-wave window.
				if ((stencil & 0x04) != 0 && l > 0f && l < 1f && d1 < 0.9999999f)
				{
					waterlineR.Add(infoR);
				}
				if ((stencil & 0x04) != 0)
				{
					thickness.Add(l);
				}
				int term = particleId % camDistFac != 0 ? 0
					: (stencil & 0x04) == 0 ? 1
					: !(l > 0.15f) ? 2
					: !(l < 0.2f) ? 3
					: !(d1 < 0.9999999f) ? 4
					: !(infoB < 0.3f) ? 5
					: -1;
				if (term < 0)
				{
					candidates++;
				}
				else
				{
					rejected[term]++;
				}
			}
		}
		thickness.Sort();
		string Pct(float q) => thickness.Count == 0 ? "-" : thickness[Math.Clamp((int)(q * (thickness.Count - 1)), 0, thickness.Count - 1)].ToString("0.###", CultureInfo.InvariantCulture);
		Console.WriteLine($"DIAG     water effects gate over {edge * edge} cell centres (shader order, first failing term): visible {rejected[0]}, waterStencil(0x04) {rejected[1]}, l>0.15 {rejected[2]}, l<0.2 {rejected[3]}, depth1<0.9999999 {rejected[4]}, waterInfos.b*sprayOnBeach<0.3 {rejected[5]}; pass all but the crest term: {candidates}");
		waterlineR.Sort();
		string PctR(float q) => waterlineR.Count == 0 ? "-" : waterlineR[Math.Clamp((int)(q * (waterlineR.Count - 1)), 0, waterlineR.Count - 1)].ToString("0.###", CultureInfo.InvariantCulture);
		int lowR = waterlineR.Count(r => r <= 0.33f);
		Console.WriteLine($"DIAG     water effects gate: {waterlineR.Count} waterline cell(s) (stencil, 0<l<1 m): waterInfos.r p10 {PctR(0.1f)} p50 {PctR(0.5f)} p90 {PctR(0.9f)}; r<=0.33 (FFT crest arm unreachable if .a<=1, water_effects.fx:186) {lowR}; inside the physical-wave window (surf arm possible) {waterlineInWindow}; cLargeWaveGradientMap.a not read back");
		Console.WriteLine($"DIAG     water effects gate: water thickness l on {thickness.Count} stencil cell(s): p10 {Pct(0.1f)} p50 {Pct(0.5f)} p90 {Pct(0.9f)} m; in (0.15, 0.2): {thickness.Count(x => x > 0.15f && x < 0.2f)}");
	}

	private readonly record struct WaterGridView(byte[] Data, int Width, int Height);
}
