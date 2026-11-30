using System.Numerics;
using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Effects;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;
using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800's open sea, drawn with the shipped <c>water_ocean.fx</c> bytecode (technique <c>WaterFFT_TriList</c>,
/// <c>vsWaterFFT</c>/<c>psWaterFFT</c>, state block <c>sbWaterFFTNoCull</c>).
///
/// <para><b>Variant</b>: the engine loads the effect in <c>sub_141daa620</c> with the local defines
/// <c>PHYSICAL_WAVES_ENABLED</c> (string 0x145200b78, loaded at 0x141daa9ef) and <c>FFT_GRADIENTS_THREAD_GROUPS=16</c>
/// (0x141daa9a4); the file is found among the shipped variants whose globals pass <see cref="ShippedGlobalsMatch"/>.</para>
///
/// <para><b>Grid</b>: <c>sub_141ec29b0</c> rebuilds a <c>(cells+1)^2</c> vertex buffer of <c>float2</c> grid indices;
/// <c>cells</c> is the Water quality setting <c>settings+0xfc</c> (<see cref="WaterQuality.GridCells"/>). The engine's
/// index packing, its patch cascade and seam draws are NOT recovered: the index list here is the viewer's (a plain
/// triangle list, which is why the list technique with CullMode NONE is drawn), and one world-anchored grid covers a
/// viewer budget of 2 x far plane around the eye. Both are printed.</para>
///
/// <para><b>Inputs</b>: every register is bound by the name the compiled shader reflects. A map with no producer in
/// this build is a registered 1x1 neutral (<c>RO-PLACEHOLDER-BOUND</c>) and one <c>NOT FOUND</c> line.</para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The technique drawn: same vs/ps as WaterFFT_TriStrip, CullMode NONE (sbWaterFFTNoCull), no winding assumption.</summary>
	private const string EngineOceanTechnique = "WaterFFT_TriList";

	// cbOceanFFT at +0, cbWater at +256 of each frame's 512 bytes (a CBV is 256-aligned).
	private const int EngineOceanWaterBlockBytes = 512;
	// cbOceanFFTPerCall is 160 bytes (RDEF); a root CBV address must be 256-aligned.
	private const int EngineOceanPerCallBytes = 256;

	private InlandPass? _oceanPass;
	private ID3D12DescriptorHeap? _oceanHeap;
	private ID3D12Resource? _oceanVertices;
	private ID3D12Resource? _oceanIndices;
	private ID3D12Resource? _oceanWaterBlocks;
	private ID3D12Resource? _oceanPerCall;
	private ID3D12Resource? _oceanPerlin;
	private Dictionary<string, DxbcShader.ConstantBuffer>? _oceanBuffers;
	private readonly Dictionary<string, ID3D12Resource> _oceanNeutrals = new(StringComparer.Ordinal);
	private readonly Dictionary<string, (int Slot, ID3D12Resource? Resource)> _oceanSlotSources = new(StringComparer.Ordinal);
	private readonly HashSet<string> _oceanReported = new(StringComparer.Ordinal);
	private int _oceanCells;
	private int _oceanVertexCount;
	private int _oceanIndexCount;
	private int _oceanTableSlots;
	private bool _oceanTablesStale = true;
	private bool _oceanGlobalsWritten;
	private bool _oceanDrawReported;

	private bool EngineOceanActive => _oceanPass != null && _oceanHeap != null;

	/// <summary>Builds the pass once the water inputs exist (called from <see cref="CreateWater"/>).</summary>
	private void CreateEngineOcean()
	{
		if (_water == null)
		{
			return;
		}
		if ((ShippedArchive ?? _shippedSource) is not { } source)
		{
			Log.NotFound("NF-OCEAN", "ocean.source", "engine ocean: not created - no archive data source; no sea is drawn");
			return;
		}
		const string fx = "data/shaders/fx/water_ocean.fx";
		if (!source.TryFind(fx, out _))
		{
			Log.NotFound("NF-OCEAN", "ocean.effect", $"engine ocean: the data source ships no {fx}; its compiled variants cannot be identified; no sea is drawn");
			return;
		}
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(fx)));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(ReadVariant(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		// The engine's local define set (sub_141daa620: 0x141daa9ef PHYSICAL_WAVES_ENABLED, 0x141daa9a4 FFT_GRADIENTS_THREAD_GROUPS = 16).
		string[] locals = ["PHYSICAL_WAVES_ENABLED", "FFT_GRADIENTS_THREAD_GROUPS=16"];
		// Each variant's locals also carry the effect's own fixed defines (CS_BLOCK_SIZE_X, PATCH_BLEND_*, ...), so the
		// variant is the one kept set that contains both engine defines; anything but exactly one is NOT FOUND.
		var matches = family.LocalSets.Where(set => locals.All(set.Locals.Contains)).ToArray();
		if (matches.Length != 1)
		{
			Log.NotFound("NF-OCEAN", "ocean.variant", $"engine ocean: {matches.Length} shipped water_ocean.fx variant(s) for this device's globals contain [{string.Join(";", locals)}] (need exactly 1); kept sets: {string.Join(" | ", family.LocalSets.Select(set => string.Join(";", set.Locals)))}; no sea is drawn");
			return;
		}
		string path = matches[0].Path;
		byte[] bytes = ReadVariant(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		Console.WriteLine($"engine ocean: {Path.GetFileName(path)} locals={string.Join(";", document.LocalDefines)} (globals filtered for {_msaaSamples}x MSAA)");

		Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
		FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == EngineOceanTechnique);
		if (technique == null || technique.Passes.Count == 0)
		{
			Log.NotFound("NF-OCEAN", "ocean.technique", $"engine ocean: {Path.GetFileName(path)} has no technique {EngineOceanTechnique}; no sea is drawn");
			return;
		}
		FxoPass pass = technique.Passes[0];
		InputElementDescription[] layout = ShippedPipelines.InputLayoutFromShader(document, pass);
		if (layout.Length == 0)
		{
			Log.NotFound("NF-OCEAN", "ocean.layout", $"engine ocean: {pass.VertexShader} declares no readable input signature; no sea is drawn");
			return;
		}
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		ID3D12PipelineState pipeline = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, 0, root, layout, Format.R16G16B16A16_Float, FrameDepthFormat, _msaaSamples));
		ShippedPipelines.PipelineState state = ShippedPipelines.ApplyStates(document.RenderStates[pass.StateBlocks[0]]);
		Dictionary<(char, string, uint, uint), string> names = [];
		foreach ((char stage, string entry) in new[] { ('v', pass.VertexShader), ('p', pass.PixelShader) })
		{
			if (string.IsNullOrEmpty(entry) || effect.Find(entry)?.Dxbc is not { } dxbc)
			{
				continue;
			}
			(IReadOnlyList<DxbcShader.ConstantBuffer> stageBuffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(dxbc);
			foreach (DxbcShader.ConstantBuffer buffer in stageBuffers)
			{
				buffers.TryAdd(buffer.Name, buffer);
			}
			foreach (DxbcShader.Binding binding in bindings)
			{
				for (int i = 0; i < Math.Max(1, binding.BindCount); i++)
				{
					names[(stage, KindClass(binding.Kind), (uint)binding.Space, (uint)(binding.BindPoint + i))] = binding.Name;
				}
			}
		}
		_oceanPass = new InlandPass { Root = root, Pipeline = pipeline, Technique = technique, StencilRef = state.StencilRef ?? 0, Names = names };
		_oceanBuffers = buffers;
		EnsureShippedFrameResources(buffers);
		Console.WriteLine($"engine ocean: PSO {EngineOceanTechnique} pass 0 ({pass.VertexShader}/{pass.PixelShader}, state block {pass.StateBlocks[0]}, input {string.Join(", ", layout.Select(element => $"{element.SemanticName}{element.SemanticIndex} {element.Format} @{element.AlignedByteOffset}"))}, target R16G16B16A16_Float, depth {FrameDepthFormat}, {_msaaSamples}x) created; stencil ref {_oceanPass.StencilRef} from the block (WaterStencil.Anno1800.OceanRef {_water.Stencil.OceanRef})");

		BuildOceanGrid();
		_oceanPerlin = UploadEngineTexture(EngineWaterTextures.PerlinNoise);

		// Heap: the global tables, then every non-global table of the technique, per frame.
		_oceanTableSlots = technique.Parameters.Where(parameter => parameter.Type == 0 && parameter.Ranges.Count > 0 && !parameter.Ranges.Any(range => range.Space == 1))
			.Sum(parameter => parameter.Ranges.Sum(range => (int)range.Count));
		_oceanHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)((ShippedGlobalSlots + _oceanTableSlots) * FrameCount), DescriptorHeapFlags.ShaderVisible);
		_oceanWaterBlocks = CreateUploadBuffer((ulong)(EngineOceanWaterBlockBytes * FrameCount));
		_oceanPerCall = CreateUploadBuffer((ulong)(EngineOceanPerCallBytes * FrameCount));
		Console.WriteLine($"engine ocean: heap {ShippedGlobalSlots} global + {_oceanTableSlots} table slot(s) per frame x {FrameCount}");
		ReportOceanMissingProducers();
		// The neutrals are uploaded here, not at table-write time (an upload inside the frame's recording fails).
		foreach ((string name, string why) in new[]
		{
			("cLargeWaveDisplacementMap", "the FFT chain is not run"),
			("cLargeWaveGradientMap", "OceanGradients is not run"),
			("cSmallWaveGradientMap", "OceanGradients2 is not run"),
			("cPhysicalWavesMap0", "csPhysicalWaves is not dispatched"),
			("cPhysicalWavesMap1", "csPhysicalWaves is not dispatched"),
			("cUnderwaterHeightMap", "the underwater builder has no dispatch"),
		})
		{
			_oceanNeutrals[name] = PlaceholderFlat("ocean." + name, $"engine ocean: {name} - {why}", Format.R16G16B16A16_Float, 8);
		}

		byte[] ReadVariant(string variant) => File.Exists(variant) ? File.ReadAllBytes(variant) : source.Read(variant);
	}

	/// <summary>(cells+1)^2 float2 grid indices (sub_141ec29b0); the viewer's triangle-list index packing.</summary>
	private void BuildOceanGrid()
	{
		_oceanCells = WaterQuality.GridCells(WaterQuality.Tier);
		int side = _oceanCells + 1;
		_oceanVertexCount = side * side;
		float[] vertices = new float[_oceanVertexCount * 2];
		for (int z = 0; z < side; z++)
		{
			for (int x = 0; x < side; x++)
			{
				vertices[((z * side) + x) * 2] = x;
				vertices[(((z * side) + x) * 2) + 1] = z;
			}
		}
		uint[] indices = new uint[_oceanCells * _oceanCells * 6];
		int n = 0;
		for (int z = 0; z < _oceanCells; z++)
		{
			for (int x = 0; x < _oceanCells; x++)
			{
				uint a = (uint)((z * side) + x), b = a + 1, c = a + (uint)side, d = c + 1;
				indices[n++] = a; indices[n++] = c; indices[n++] = b;
				indices[n++] = b; indices[n++] = c; indices[n++] = d;
			}
		}
		_oceanIndexCount = indices.Length;
		_oceanVertices = CreateUploadBuffer((ulong)(vertices.Length * 4));
		vertices.CopyTo(_oceanVertices.Map<float>(0, vertices.Length));
		_oceanVertices.Unmap(0, null);
		_oceanIndices = CreateUploadBuffer((ulong)(indices.Length * 4));
		indices.CopyTo(_oceanIndices.Map<uint>(0, indices.Length));
		_oceanIndices.Unmap(0, null);
		Console.WriteLine($"engine ocean: grid {_oceanCells}x{_oceanCells}, {_oceanVertexCount} vertices, {_oceanIndexCount} indices, 1 draw(s) " +
			$"(cells = settings+0xfc via WaterQuality tier {WaterQuality.Tier?.ToString() ?? "none"}; vertex {{x, y}} = grid indices as sub_141ec29b0; " +
			"index list and single-grid coverage = viewer budget 2 x far plane around the eye - the engine's patch cascade, extent rule and 15 seam draws are NOT recovered)");
	}

	/// <summary>The producers this build does not have; one NOT FOUND each, with the shading term it costs.</summary>
	private static void ReportOceanMissingProducers()
	{
		Log.NotFound("NF-OCEAN-FFT", "ocean.cLargeWaveDisplacementMap", "engine ocean: cLargeWaveDisplacementMap (VS t0) - the FFT chain (UpdateWaveSpectrumCS/FftCS1/FftCS2/OceanFFTWrapUp) is not run; no large-wave displacement");
		Log.NotFound("NF-OCEAN-FFT", "ocean.cLargeWaveGradientMap", "engine ocean: cLargeWaveGradientMap (PS t4) - OceanGradients is not run; no large-wave normals/folding");
		Log.NotFound("NF-OCEAN-FFT", "ocean.cSmallWaveGradientMap", "engine ocean: cSmallWaveGradientMap (PS t13) - OceanGradients2 is not run; no small-wave normals");
		Log.NotFound("NF-OCEAN-PHYS", "ocean.cPhysicalWavesMap", "engine ocean: cPhysicalWavesMap0/1 (VS t2/t3, PS t7/t8) - csPhysicalWaves is not dispatched; no physical foam/turbulence");
		Log.NotFound("NF-OCEAN-UNDERWATER", "ocean.cUnderwaterHeightMap", "engine ocean: cUnderwaterHeightMap (VS t7) - the underwater builder has no dispatch; no underwater depth correction");
		Log.NotFound("NF-OCEAN-UNDISCOVERED", "ocean.cUndiscoveredMask", "engine ocean: cUndiscoveredMask (space1 t15) - no producer; the global table leaves it null; no undiscovered fade");
		Log.NotFound("NF-OCEAN-PERLINMOVE", "ocean.cPerlinMovement.y", "engine ocean: cPerlinMovement.y - writer 0x141d1af67 multiplies by xmm15, whose source is not traced; written 0 (.x = -0.3 x cWaveTime per 0x141d1af5f)");
	}

	/// <summary>Fills the per-frame tables (p3..p6) by reflected name. Written at the first draw: the sky boxes load after create.</summary>
	private void WriteOceanTables()
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle start = _oceanHeap!.GetCPUDescriptorHandleForHeapStart();
		InlandPass pass = _oceanPass!;
		pass.Tables.Clear();
		_oceanSlotSources.Clear();
		int cursor = ShippedGlobalSlots * FrameCount;
		for (int p = 0; p < pass.Technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = pass.Technique.Parameters[p];
			if (parameter.Type != 0 || parameter.Ranges.Count == 0 || parameter.Ranges.Any(range => range.Space == 1))
			{
				continue;
			}
			for (int frame = 0; frame < FrameCount; frame++)
			{
				pass.Tables[(frame, 0, p)] = cursor;
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint i = 0; i < range.Count; i++)
					{
						string kind = RangeClass(range.Type);
						string? name = NameFor(pass.Names, parameter.Visibility, kind, range.Space, range.BaseRegister + i);
						WriteOceanDescriptor(Handle(start, increment, cursor++), kind, name, frame);
					}
				}
			}
		}
	}

	private void WriteOceanDescriptor(CpuDescriptorHandle handle, string kind, string? name, int frame)
	{
		if (kind == "cbv")
		{
			ulong blocks = _oceanWaterBlocks!.GPUVirtualAddress + (ulong)(frame * EngineOceanWaterBlockBytes);
			ulong address = name switch
			{
				"cbOceanFFT" => blocks,
				"cbWater" => blocks + 256,
				_ => 0,
			};
			if (address == 0)
			{
				if (name != null)
				{
					OceanReport(name, "no viewer block carries it");
				}
				address = blocks; // a valid block for a register no stage reads
			}
			_device.CreateConstantBufferView(new ConstantBufferViewDescription(address, 256), handle);
			return;
		}
		switch (name)
		{
			case null:
				WriteNullTexture2DSrv(handle); // no stage reads this register
				return;
			case "cWaterInfoMap": Recreate(WaterPass.InfoSrvSlot); return;
			case "cWaterFlowMap": Recreate(WaterPass.FlowSrvSlot); return;
			case "cWaterFoamMap": Recreate(WaterPass.FoamSrvSlot); return;
			case "cNoiseTex3D": Recreate(WaterPass.NoiseSrvSlot); return;
			case "cSmallWaveDisplacementMapXZ": Recreate(WaterPass.WaveXZSrvSlot); return;
			case "cSmallWaveDisplacementMapY": Recreate(WaterPass.WaveYSrvSlot); return;
			case "cColorBufferCopy": Recreate(WaterPass.SceneColourSrvSlot); return;
			case "cReflectionColorMap": Recreate(WaterPass.ReflectionColorSrvSlot); return;
			case "cReflectionDepthMap": Recreate(WaterPass.ReflectionDepthSrvSlot); return;
			case "cDepthBufferCopy" when _depthSampleZero?.Target != null:
				_device.CreateShaderResourceView(_depthSampleZero.Target, new ShaderResourceViewDescription
				{
					Format = Format.R32_Float,
					ViewDimension = ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = 5768,
					Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
				}, handle);
				return;
			case "cDepthBufferCopy":
				_device.CreateShaderResourceView(_depthCopy, new ShaderResourceViewDescription
				{
					Format = FrameDepthSrvFormat,
					ViewDimension = ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = 5768,
					Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
				}, handle);
				return;
			case "cPerlinNoiseTex" when _oceanPerlin != null:
				ShippedSrv(handle, _oceanPerlin);
				return;
			case "cPropBlurredVisibilityTex" when _propVisibilityTexture != null:
				ShippedSrv(handle, _propVisibilityTexture);
				return;
			case "cSkyRenderTarget" when _skyCube != null:
				WriteCubeSrv(handle, 0, _skyCube, SkyCubeFormat, SkyCubeMips);
				return;
			case "cCloudBoxSparse" when _skyPass?.CloudBoxSparseTexture is { } sparse:
				WriteCubeSrv(handle, 0, sparse, sparse.Description.Format, (int)sparse.Description.MipLevels);
				return;
			case "cCloudBoxDense" when _skyPass?.CloudBoxDenseTexture is { } dense:
				WriteCubeSrv(handle, 0, dense, dense.Description.Format, (int)dense.Description.MipLevels);
				return;
			case "cSkyBoxNight" when _skyPass?.NightSkyBoxTexture is { } night:
				WriteCubeSrv(handle, 0, night, night.Description.Format, (int)night.Description.MipLevels);
				return;
		}
		string reason = name switch
		{
			"cLargeWaveDisplacementMap" or "cLargeWaveGradientMap" or "cSmallWaveGradientMap" => "the FFT chain is not run",
			"cPhysicalWavesMap0" or "cPhysicalWavesMap1" => "csPhysicalWaves is not dispatched",
			"cUnderwaterHeightMap" => "the underwater builder has no dispatch",
			"cPerlinNoiseTex" => "perlin_noise.dds did not upload",
			"cPropBlurredVisibilityTex" => "the PropVisibilityGrid was not uploaded",
			"cSkyRenderTarget" => "the shipped sky cube was not created",
			"cSkyBoxNight" or "cCloudBoxDense" or "cCloudBoxSparse" => "the ambient preset's sky box did not resolve",
			_ => "no viewer resource is wired to this name",
		};
		if (name is "cSkyRenderTarget" or "cSkyBoxNight" or "cCloudBoxDense" or "cCloudBoxSparse")
		{
			OceanReport(name, reason + "; bound as a null cube view");
			_device.CreateShaderResourceView(null, new ShaderResourceViewDescription
			{
				Format = Format.R16G16B16A16_Float,
				ViewDimension = ShaderResourceViewDimension.TextureCube,
				Shader4ComponentMapping = ShaderComponentMapping.Default,
				TextureCube = new TextureCubeShaderResourceView { MipLevels = 1 },
			}, handle);
			return;
		}
		BindNeutral(name, reason);

		void Recreate(int slot)
		{
			_oceanSlotSources[name!] = (slot, _water!.ViewResource(slot));
			if (!_water.RecreateSrv(slot, handle))
			{
				BindNeutral(name!, $"the water pass holds no view at slot {slot}");
			}
		}

		void BindNeutral(string key, string why)
		{
			if (_oceanNeutrals.TryGetValue(key, out ID3D12Resource? neutral))
			{
				OceanReport(key, why + "; bound as a labelled 1x1 neutral");
				ShippedSrv(handle, neutral);
				return;
			}
			OceanReport(key, why + "; bound as a null view (reads 0)");
			WriteNullTexture2DSrv(handle);
		}
	}

	private void OceanReport(string name, string reason)
	{
		if (_oceanReported.Add(name))
		{
			Log.Omission("RO-OCEAN", "ocean.unbound." + name, $"engine ocean: {name} - {reason}");
		}
	}

	private bool OceanSourceChanged() =>
		_oceanSlotSources.Any(pair => !ReferenceEquals(pair.Value.Resource, _water!.ViewResource(pair.Value.Slot)));

	/// <summary>cbOceanFFT/cbWater (WriteShippedWaterBlocks) and cbOceanFFTPerCall for this frame.</summary>
	private void WriteOceanConstants()
	{
		IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> layout = _oceanBuffers!;
		byte[] fft = new byte[256], waterBlock = new byte[256];
		Vector2 info = _waterPlane?.InfoReciprocal ?? Vector2.Zero;
		_water!.WriteShippedWaterBlocks((buffer, name, values) => Set(layout, buffer, buffer == "cbOceanFFT" ? fft : waterBlock, name, values), SceneSeconds, info);
		Span<byte> blocks = _oceanWaterBlocks!.Map<byte>(0, EngineOceanWaterBlockBytes * FrameCount).Slice(_frameIndex * EngineOceanWaterBlockBytes, EngineOceanWaterBlockBytes);
		fft.CopyTo(blocks);
		waterBlock.CopyTo(blocks[256..]);
		_oceanWaterBlocks.Unmap(0, null);

		// Single world-anchored grid: extent 2 x far plane (viewer budget), snapped to the cell size.
		Vector3 eye = _camera.Position;
		float extent = 2f * _camera.FarPlane;
		float cell = extent / _oceanCells;
		float sea = GameProfiles.Anno1800.Engine.SeaLevelWorldMetres;
		Vector3 origin = new(MathF.Floor((eye.X - (extent * 0.5f)) / cell) * cell, sea, MathF.Floor((eye.Z - (extent * 0.5f)) / cell) * cell);
		float uvScale = _waterPlane?.Fft?.UVScale ?? 0f, perlinSize = _waterPlane?.Fft?.PerlinSize ?? 0f;
		float waveTime = (float)(SceneSeconds * OceanFftConstants.WaveTimeScale);
		Span<byte> perCall = _oceanPerCall!.Map<byte>(0, EngineOceanPerCallBytes * FrameCount).Slice(_frameIndex * EngineOceanPerCallBytes, EngineOceanPerCallBytes);
		perCall.Clear();
		SetMatrix(layout, "cbOceanFFTPerCall", perCall, "cMtxOceanLocal", Matrix4x4.CreateScale(cell, 0f, cell));
		SetMatrix(layout, "cbOceanFFTPerCall", perCall, "cMtxOceanWorld", Matrix4x4.CreateTranslation(origin));
		Set(layout, "cbOceanFFTPerCall", perCall, "cUVBase", origin.X * uvScale * perlinSize, origin.Z * uvScale * perlinSize);
		// 0x141d1af5f: x = cWaveTime * data_14550e1b0 (-0.3, measured 159.0618 -> -47.7233); y NOT FOUND (see NF-OCEAN-PERLINMOVE).
		Set(layout, "cbOceanFFTPerCall", perCall, "cPerlinMovement", -0.3f * waveTime, 0f);
		Set(layout, "cbOceanFFTPerCall", perCall, "cLocalEye", eye.X - origin.X, eye.Y - origin.Y, eye.Z - origin.Z);
		_oceanPerCall.Unmap(0, null);
		if (!_oceanDrawReported)
		{
			Console.WriteLine(FormattableString.Invariant($"engine ocean: grid origin ({origin.X:0.##}, {origin.Y:0.##}, {origin.Z:0.##}), {cell:0.###} m/cell, extent {extent:0.#} m (viewer budget 2 x far plane {_camera.FarPlane:0.#}); sea level {sea} from GameEngineConstants.SeaLevelWorldMetres (INFERRED); cUVScale {uvScale}, cPerlinSize {perlinSize} from the ambient Water document"));
		}
	}

	/// <summary>Draws the sea at GpuMark.WaterOcean: frame depth in DEPTH_WRITE, scene target and DSV bound by the caller.</summary>
	private void DrawEngineOcean(float aspect, Matrix4x4 viewProjection, CpuDescriptorHandle rtv, CpuDescriptorHandle dsv)
	{
		if (!EngineOceanActive)
		{
			return;
		}
		if (!_oceanTablesStale && OceanSourceChanged())
		{
			WaitForGpuIdle();
		_oceanTablesStale = true;
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		if (!_oceanGlobalsWritten)
		{
			_oceanGlobalsWritten = true;
			WriteShippedGlobalTables(_oceanHeap!.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: false);
		}
		if (_oceanTablesStale)
		{
			_oceanTablesStale = false;
			WriteOceanTables();
		}
		WriteOceanConstants();
		InlandPass pass = _oceanPass!;
		int frame = _frameIndex;
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _oceanHeap!.GetGPUDescriptorHandleForHeapStart();
		_commandList.SetDescriptorHeaps(_oceanHeap);
		_commandList.OMSetRenderTargets(rtv, dsv);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _width, _height));
		_commandList.SetGraphicsRootSignature(pass.Root);
		for (int p = 0; p < pass.Technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = pass.Technique.Parameters[p];
			if (parameter.Type == 0)
			{
				if (parameter.Ranges.Any(range => range.Space == 1))
				{
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(heap, increment, frame * ShippedGlobalSlots));
				}
				else if (pass.Tables.TryGetValue((frame, 0, p), out int first))
				{
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(heap, increment, first));
				}
				continue;
			}
			if (parameter.Type != 2)
			{
				continue;
			}
			uint register = parameter.Raw.TryGetValue("Register", out byte[]? raw) && raw.Length > 0 ? raw[0] : 0u;
			uint space = parameter.Raw.TryGetValue("Space", out byte[]? rawSpace) && rawSpace.Length > 0 ? rawSpace[0] : 0u;
			string? name = NameFor(pass.Names, parameter.Visibility, "cbv", space, register);
			ulong address = name switch
			{
				"cbOceanFFTPerCall" => _oceanPerCall!.GPUVirtualAddress + (ulong)(frame * EngineOceanPerCallBytes),
				"cbPerContext" => _shippedFrameConstants!.GPUVirtualAddress + (ulong)((frame * _shippedFrameBytes) + 2816),
				_ => 0,
			};
			if (address == 0)
			{
				if (name != null)
				{
					OceanReport(name, "no viewer block carries this root CBV");
				}
				address = _oceanWaterBlocks!.GPUVirtualAddress;
			}
			_commandList.SetGraphicsRootConstantBufferView((uint)p, address);
		}
		_commandList.SetPipelineState(pass.Pipeline);
		_commandList.OMSetStencilRef(pass.StencilRef);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_oceanVertices!.GPUVirtualAddress, (uint)(_oceanVertexCount * 8), 8));
		_commandList.IASetIndexBuffer(_oceanIndices!.GPUVirtualAddress, (uint)(_oceanIndexCount * 4), Format.R32_UInt);
		_commandList.DrawIndexedInstanced((uint)_oceanIndexCount, 1, 0, 0, 0);
		RestoreViewerRoot();
		if (!_oceanDrawReported)
		{
			_oceanDrawReported = true;
			Console.WriteLine($"engine ocean: drawn - 1 DrawIndexed of {_oceanIndexCount} indices, stencil ref {pass.StencilRef}, frame {frame}");
		}
	}

	private void DisposeEngineOcean()
	{
		_oceanPass?.Pipeline.Dispose();
		_oceanPass?.Root.Dispose();
		_oceanHeap?.Dispose();
		_oceanVertices?.Dispose();
		_oceanIndices?.Dispose();
		_oceanWaterBlocks?.Dispose();
		_oceanPerCall?.Dispose();
		_oceanPerlin?.Dispose();
		foreach (ID3D12Resource neutral in _oceanNeutrals.Values)
		{
			neutral.Dispose();
		}
	}
}
