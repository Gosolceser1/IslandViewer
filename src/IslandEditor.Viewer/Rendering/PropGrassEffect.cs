using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Grass props on Anno 1800's own compiled <c>prop_grass</c> effect, the way
/// <c>Dx12Viewer.ShippedPlants.cs</c> draws Plant props on <c>prop_plant</c>.
///
/// <para>
/// <c>prop_grass.fx:1-29</c> is a define block over <c>include/prop_terrain_object.fxh</c>:
/// <c>ENABLE_PROP_Y_SCALING</c> (the vertex shader multiplies the mesh by the instance scale, whose
/// <c>y</c> the vegetation placement carries as the coverage), <c>ENABLE_PROP_WIND_MOVEMENT</c>
/// (<c>ComputeWind</c>/<c>ComputeFieldWind</c>), <c>ENABLE_PROP_VISIBILITY_TEST</c>,
/// <c>ENABLE_USE_ALPHA_DITHERING</c>, plus <c>DISABLE_GRASS_NORMAL_MAPPING</c>,
/// <c>BRDF_DISABLE_SPEC_LIGHTING</c> and no shadow casting. The pixel shader
/// (<c>prop_terrain_object.fxh:400-502</c>) builds the albedo as
/// <c>AirQualityAlbedoModify(diffuse) * ObjectColor.rgb * ColorBoost</c> — <b>no</b>
/// <c>cDiffuseColor</c> — clips with <c>min(cAlphaRef * NO_AA_ALPHA_REF_MULTIPLIER, 0.9)</c>
/// (<c>:37,419</c>) and lights with <c>PbrLighting</c> at gloss 0.
/// </para>
///
/// <para>
/// The variant is selected exactly like the Plant one: the shipped <c>.fxo</c> family is indexed by
/// the MD5 of <c>prop_grass.fx</c> and the variant is the one whose own <c>LocalDefines</c> equal the
/// define set the <c>.prp</c> document turns on (<see cref="FxoFamily.Find"/>). The technique is
/// <c>GrassDefault</c> and its second and third state blocks are the opaque and the premultiplied
/// alpha ones (<c>prop_terrain_object.fxh:935-953</c>). A mesh with no matching variant keeps the
/// model shader, and that count is reported.
/// </para>
///
/// <para>
/// The grass effect's constant blocks are its own: <c>cbMaterialPropTerrainObject</c>
/// (<c>cAlphaRef</c>, <c>cWindColorBoost</c>, <c>cTerrainTintIntensity</c>) is written from the
/// <c>.prp</c> by name, and the two <c>cbPerFrame</c> fields it reads — <c>cGrassTint</c>
/// (<c>constants.fxh:206</c>) and <c>cGrassViewDistance</c> (<c>constants.fxh:151</c>) — are written
/// from their shipped sources; where a source does not exist the omission is printed instead of a
/// plausible number (see <see cref="WriteGrassFrameValues"/>).
/// </para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The shipped effect this file wires; the family is keyed by its MD5 (FxoFamily.Load).</summary>
	private static string GrassEffectFile => Dx12Viewer.EngineShaderPath(0x1451fd5c0, "PropGrassEffectPath");

	/// <summary>The technique <c>prop_grass.fx</c> draws with (include/prop_terrain_object.fxh:935).</summary>
	private const string GrassTechniqueName = "GrassDefault";

	/// <summary>The material block <c>prop_terrain_object.fxh:157-170</c> declares for this effect.</summary>
	private const string GrassMaterialBuffer = "cbMaterialPropTerrainObject";

	/// <summary>Per-material constant block allocation, the same 256-byte stride the Plant path uses.</summary>
	private const int GrassMaterialBytes = 256;

	/// <summary><c>sbGrassWithoutZPrePass</c>, the pass's second state block (prop_terrain_object.fxh:942).</summary>
	private const int GrassOpaqueStateSlot = 1;

	/// <summary><c>sbGrassAlpha</c> (<c>PREMULT_ALPHA_BLEND_STATES</c>), the pass's third block (:943).</summary>
	private const int GrassAlphaStateSlot = 2;

	private FxoFamily? _grassFamily;
	private readonly Dictionary<(string Path, string Format), ShippedPlantVariant> _grassVariants = [];
	private readonly Dictionary<PropGpuMesh, ShippedPlantMesh> _grassMeshes = [];
	private readonly Dictionary<ShippedDraw, List<Vector4[]>> _grassBatches = [];
	private ID3D12DescriptorHeap? _grassHeap;
	private ID3D12Resource? _grassMaterials;
	private ID3D12Resource? _grassInstanceBuffer;
	private int _grassInstanceBytesPerFrame;
	private bool _grassGlobalsWritten;
	private bool _grassConstantsReported;
	private int _grassColorSamples;
	private bool _grassVariantReported;

	/// <summary>Grass instances whose <c>objectScale.y</c> came from the shipped <c>&lt;Coverages&gt;</c> byte.</summary>
	private int _grassCoverageInstances;
	private bool _grassDrawReported;
	private bool _grassCapacityReported;
	private bool _plantCapacityReported;
	private bool _noiseTex2Reported;

	/// <summary><c>cPropFadeType</c> byte offset in <c>cbProp</c>: 2048 float4 = <c>0x8000</c> (<c>constants_prop.fxh:11,17-24</c>; write <c>0x141f20845</c> at <c>+0x8020 - 0x20</c>).</summary>
	private const int PropFadeTypeOffset = 0x8000;
	private HashSet<(float X, float Z, float Coverage)>? _groundObjectKeys;

	/// <summary>
	/// Resolves and uploads the grass meshes that have a matching <c>prop_grass</c> variant. Called
	/// right after <see cref="CreateShippedPlants"/>, which owns the archive source and the shared
	/// per-frame resources this path reuses.
	/// </summary>
	private void CreateShippedGrass(PropScene props, IReadOnlyDictionary<string, ID3D12Resource> textures)
	{
		if (!ShippedPlantsRequested || !ShippedGrassRequested)
		{
			ReportGrassFallback(props, ShippedPlantsRequested
				? "ISLAND_SHIPPED_GRASS=0 disables the shipped prop_grass path (diagnostic)"
				: "ISLAND_SHIPPED_PLANTS=0 disables the shipped-effect prop path");
			return;
		}
		// The shipped-effect prop paths are an engine capability of the session (Rendering/RenderPath.cs),
		// not a property of the data: Anno 117 ships no .fx source at all.
		if (!_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths))
		{
			ReportGrassFallback(props, $"this session's render path carries no shipped .fx effect source ({_renderPath.DisplayNameSource})");
			return;
		}
		if (_shippedSource is not { } source)
		{
			ReportGrassFallback(props, "the shipped-effect prop path did not open the game's archive (see the prop_plant line above)");
			return;
		}
		// The family is keyed by the MD5 of the 1800 .fx SOURCE, which Anno 117 does not ship (it ships
		// compiled .fxo under data/shaders/cache). A missing source used to abort DX12 device init at
		// stage 'props'; it must instead leave grass on the model path, as a mesh with no variant does.
		if (!source.TryFind(GrassEffectFile, out _))
		{
			ReportGrassFallback(props, $"this data source ships no {GrassEffectFile}, so the shipped Grass effect cannot be identified here (the 1800 path hashes that source to pick its .fxo variant)");
			return;
		}
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(GrassEffectFile)));
		string indexPath = Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo-index-{hash2}.tsv");
		_grassFamily = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), indexPath, globals => ShippedGlobalsMatch(globals, _msaaSamples));
		Console.WriteLine($"shipped  prop_grass: {_grassFamily.Variants} variant(s) for this device, {_grassFamily.Vocabulary.Count} local define(s), index {indexPath}");

		List<(PropModel Model, PropGpuMesh Mesh, string Variant, string Document)> grass = [];
		int noRawBlock = 0, noDescriptor = 0, noVariant = 0;
		string? firstFallback = null;
		foreach ((int modelIndex, PropGpuMesh mesh) in _propMeshByModel)
		{
			PropModel model = props.Models[modelIndex];
			if (!string.Equals(model.Type, "Grass", StringComparison.Ordinal) || !model.TypeFromPropDocument)
			{
				continue;
			}
			// The shipped effect reads the vertex block as the .rdm stores it, so a mesh without one
			// cannot use it. (A .rdm decoded into the viewer's 56-byte layout always has the block;
			// this guard is for a derived/sliced mesh that does not.)
			if (model.Mesh.RawVertices == null)
			{
				noRawBlock++;
				firstFallback ??= $"{model.DescriptorPath} (no raw vertex block for {model.Mesh.Format})";
				continue;
			}
			// The document that authored this Grass part. A placement .cfg reaches a Grass through a
			// PROPCONTAINER/PROP, and then the .prp is the one with <Type>, the material keys and the
			// define switches; model.DescriptorPath only names the enclosing .cfg, which has none of
			// them (and is shared by every placement whose .cfg names the same .prp).
			string descriptor = model.PropDescriptorPath ?? model.DescriptorPath;
			if (!descriptor.EndsWith(".prp", StringComparison.OrdinalIgnoreCase) || !source.TryFind(descriptor, out _))
			{
				noDescriptor++;
				firstFallback ??= descriptor;
				continue;
			}
			byte[] document = source.Read(descriptor);
			HashSet<string> locals = GrassLocals(document);
			// ENABLE_PROP_SHADOW_GPU_CULLING is the engine's compile-time switch (functions_prop.fxh:6),
			// not a .prp key, so every shipped set carries it or none does: try both, like Plant.
			locals.Add("ENABLE_PROP_SHADOW_GPU_CULLING");
			string? path = _grassFamily.Find(locals);
			if (path == null)
			{
				locals.Remove("ENABLE_PROP_SHADOW_GPU_CULLING");
				path = _grassFamily.Find(locals);
			}
			if (path == null)
			{
				noVariant++;
				firstFallback ??= $"{descriptor} [{string.Join(' ', locals.Order(StringComparer.Ordinal))}]";
				continue;
			}
			grass.Add((model, mesh, path, descriptor));
			RecordShaderChoice(mesh, new ShaderChoice("grass (shipped prop_grass)", GrassEffectFile, path, GrassTechniqueName, locals.Order(StringComparer.Ordinal).ToList(), null));
		}
		int fallback = noRawBlock + noDescriptor + noVariant;
		if (fallback > 0)
		{
			Log.NotFound("NF-SHIPPED-GRASS-VARIANT", "shipped.grass.variant",
				$"shipped grass variant: {fallback} Grass mesh(es) keep the model shader ({noRawBlock} without a raw vertex block, {noDescriptor} without a shipped .prp, {noVariant} with no matching prop_grass .fxo); first: {firstFallback}");
		}
		if (grass.Count == 0)
		{
			ReportGrassFallback(props, "no Grass mesh found a matching prop_grass variant");
			return;
		}

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		int materialBase = (ShippedGlobalSlots * FrameCount) + 2;
		// Four descriptors per mesh is the widest material table a prop effect declares (cb + diffuse +
		// normal + tint); the grass variants in the shipped cache declare two (the log prints the
		// reflected ranges), and a table only reads as many descriptors as its own range count, so a
		// wider stride is harmless and a narrower one would corrupt the next mesh's table.
		_grassHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)(materialBase + (grass.Count * ShippedMaterialSlots) + ShadowGlobalTableSlots), DescriptorHeapFlags.ShaderVisible);
		CpuDescriptorHandle heapStart = _grassHeap.GetCPUDescriptorHandleForHeapStart();
		_grassMaterials = CreateUploadBuffer((ulong)(grass.Count * GrassMaterialBytes));
		Span<byte> materialData = _grassMaterials.Map<byte>(0, grass.Count * GrassMaterialBytes);
		int slot = 0;
		int instances = 0;
		float minCoverage = float.MaxValue, maxCoverage = float.MinValue, sumCoverage = 0f;
		foreach ((PropModel model, PropGpuMesh mesh, string path, string document) in grass)
		{
			ShippedPlantVariant variant;
			try
			{
				variant = GrassVariant(path, model);
			}
			catch (Exception exception) when (exception is InvalidDataException or SharpGen.Runtime.SharpGenException or InvalidOperationException or KeyNotFoundException)
			{
				// A variant whose pipeline cannot be created is a property of this shipped pair
				// (.fxo x vertex format), not of the island: the mesh keeps the model shader and the
				// reason is printed rather than the run failing.
				Log.NotFound("NF-SHIPPED-GRASS-PSO", "shipped.grass.pso",
					$"shipped grass: {Path.GetFileName(path)} for {document} ({model.Mesh.Format}) has no usable pipeline: {exception.GetType().Name}: {exception.Message}; the mesh keeps the model shader");
				continue;
			}
			if (!variant.Buffers.TryGetValue(GrassMaterialBuffer, out DxbcShader.ConstantBuffer? layout))
			{
				Log.NotFound("NF-SHIPPED-GRASS-MATERIAL", "shipped.grass.material",
					$"shipped grass: the compiled {Path.GetFileName(path)} declares no {GrassMaterialBuffer}; {document} keeps the model shader");
				continue;
			}
			Span<byte> block = materialData.Slice(slot * GrassMaterialBytes, GrassMaterialBytes);
			WriteGrassMaterial(block, layout, source.Read(document));
			int materialSlot = materialBase + (slot * ShippedMaterialSlots);
			_device.CreateConstantBufferView(new ConstantBufferViewDescription(_grassMaterials.GPUVirtualAddress + (ulong)(slot * GrassMaterialBytes), GrassMaterialBytes), Handle(heapStart, increment, materialSlot));
			ShippedSrv(Handle(heapStart, increment, materialSlot + 1), model.DiffusePath != null && textures.TryGetValue(model.DiffusePath, out ID3D12Resource? diffuse) ? diffuse : null);
			// prop_grass.fx defines DISABLE_GRASS_NORMAL_MAPPING, so cPropNormalTex is never sampled;
			// the slot exists only because the material table's range count decides the table width.
			ShippedSrv(Handle(heapStart, increment, materialSlot + 2), null);
			WriteNullTexture2DSrv(Handle(heapStart, increment, materialSlot + 3));
			ID3D12Resource?[] buffers = new ID3D12Resource?[PropLod.NotDrawn];
			buffers[0] = _staticUploads!.Create(model.Mesh.RawVertices);
			for (int level = 1; level < buffers.Length; level++)
			{
				if (model.LevelMeshes?[level]?.RawVertices is { } raw && model.LevelMeshes[level]!.RawStride == model.Mesh.RawStride)
				{
					buffers[level] = _staticUploads.Create(raw);
				}
			}
			ShippedPlantMesh shipped = new()
			{
				Variant = variant,
				MaterialSlot = materialSlot,
				VertexBuffers = buffers,
				Stride = (uint)model.Mesh.RawStride,
				IsTree = false,
				Palette = model.Colors,
			};
			mesh.Shipped = shipped;
			_grassMeshes[mesh] = shipped;
			slot++;
		}
		_grassMaterials.Unmap(0, null);
		if (_grassMeshes.Count == 0)
		{
			ReportGrassFallback(props, "every Grass mesh was rejected by the material-block check above");
			return;
		}

		// cPropInstanceData is bound as a root CBV per draw (functions_prop.fxh:15-18), so its frame
		// stride has to be 256-byte aligned; batch starts are aligned the same way. The + 32784 tail
		// is the cPropFadeType dword behind the 2048 instance vectors (constants_prop.fxh:15-23).
		int fromCoverage = 0;
		foreach (IslandPropInstance instance in props.Instances)
		{
			if (instance.FileIndex < 0 || !_propMeshByModel.TryGetValue(instance.FileIndex, out PropGpuMesh? candidate) || !_grassMeshes.ContainsKey(candidate))
			{
				continue;
			}
			// The scale the draw will upload: ENABLE_PROP_Y_SCALING multiplies the mesh by it
			// (prop_terrain_object.fxh:288-291), and GrassScaleAndColour puts the shipped
			// <Coverages> byte there for the .tmc instances that carry it.
			bool groundObject = IsGroundObject(instance);
			float coverage = groundObject ? instance.Color.W : instance.Scale.Y;
			if (!float.IsFinite(coverage))
			{
				continue;
			}
			fromCoverage += groundObject ? 1 : 0;
			minCoverage = MathF.Min(minCoverage, coverage);
			maxCoverage = MathF.Max(maxCoverage, coverage);
			sumCoverage += coverage;
			instances++;
		}
		if (instances > 0)
		{
			Console.WriteLine(
				$"shipped  prop_grass: objectScale.y (the coverage ENABLE_PROP_Y_SCALING multiplies the mesh by, prop_terrain_object.fxh:288) over {instances:N0} instance(s): " +
				$"min {minCoverage:0.####}  mean {sumCoverage / instances:0.####}  max {maxCoverage:0.####}; {fromCoverage:N0} take it from the .tmc <Coverages> byte (prop_pebble.fx:16-18 names that channel), the rest from the rd3d <Scale>");
		}
		// One whole cbProp per batch (the cPropFadeType tail is written per batch): at most one batch per
		// (mesh, level, fade) key plus one per ShippedInstancesPerBatch instances.
		int maxBatches = (_grassMeshes.Count * PropLod.NotDrawn * 2) + (instances / ShippedInstancesPerBatch) + 1;
		_grassInstanceBytesPerFrame = AlignRootCbv(maxBatches * (ShippedInstanceBufferBytes + 256));
		_grassInstanceBuffer = CreateUploadBuffer((ulong)(_grassInstanceBytesPerFrame * FrameCount * 2));
		EnsureShippedFrameResources(_grassMeshes.Values.First().Variant.Buffers);
		Console.WriteLine($"shipped  prop_grass: {_grassMeshes.Count} Grass mesh(es) on the game's own shader through {_grassVariants.Count} variant(s); {fallback} left on the model shader");
		Log.Info("shipped.grass",
			$"shipped grass: {_grassMeshes.Count} Grass mesh(es) draw with the shipped prop_grass effect (technique {GrassTechniqueName}), so the coverage Y scale, ComputeWind/ComputeFieldWind, the min(cAlphaRef*18, 0.9) clip and the ObjectColor-only albedo all run (prop_terrain_object.fxh:400-502)");
	}

	/// <summary>Every local define of the grass family that the material document turns on.</summary>
	private HashSet<string> GrassLocals(byte[] document)
	{
		string text = Encoding.Latin1.GetString(document);
		HashSet<string> locals = new(StringComparer.Ordinal);
		foreach (string name in _grassFamily!.Vocabulary)
		{
			Match match = Regex.Match(text, "<" + Regex.Escape(name) + @">([^<]*)<", RegexOptions.CultureInvariant);
			if (match.Success && match.Groups[1].Value.Trim() is { Length: > 0 } value && value != "0")
			{
				locals.Add(name);
			}
		}
		return locals;
	}

	/// <summary>
	/// The root signature and both pipeline states of one grass variant. Keyed by the <c>.fxo</c> path
	/// <b>and</b> the mesh's vertex format, because the input layout is fixed in the pipeline state.
	/// </summary>
	private ShippedPlantVariant GrassVariant(string path, PropModel model)
	{
		string format = model.Mesh.Format;
		var key = (Path: path, Format: format);
		if (_grassVariants.TryGetValue(key, out ShippedPlantVariant? existing))
		{
			return existing;
		}
		if (string.IsNullOrEmpty(format))
		{
			throw new InvalidDataException($"{model.DeclaredPath}: the .rdm declares no vertex format, so prop_grass has no input layout to bind");
		}
		byte[] bytes = _shippedSource!.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoTechnique technique = document.Techniques.FirstOrDefault(item => item.Name == GrassTechniqueName)
			?? throw new InvalidDataException($"{path} carries no {GrassTechniqueName} technique ({string.Join(", ", document.Techniques.Select(item => item.Name))})");
		FxoPass pass = technique.Passes[0];
		InputElementDescription[] layout = ShippedPipelines.InputLayout(format);
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		ID3D12PipelineState opaque = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, GrassOpaqueStateSlot, root, layout, Format.R16G16B16A16_Float, Dx12Viewer.FrameDepthFormat, _msaaSamples));
		ID3D12PipelineState fade = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, GrassAlphaStateSlot, root, layout, Format.R16G16B16A16_Float, Dx12Viewer.FrameDepthFormat, _msaaSamples));
		Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
		foreach (string stage in new[] { pass.VertexShader, pass.PixelShader })
		{
			foreach (DxbcShader.ConstantBuffer buffer in DxbcShader.ReadBindings(effect.Find(stage)!.Dxbc).Buffers)
			{
				buffers.TryAdd(buffer.Name, buffer);
			}
		}
		uint global = 0, material = 0, context = 0, instances = 0;
		int vertexTable = -1;
		List<uint> rootSrvs = [];
		for (uint i = 0; i < technique.Parameters.Count; i++)
		{
			FxoRootParameter parameter = technique.Parameters[(int)i];
			if (parameter.Type == 0 && parameter.Raw.TryGetValue("TableType", out byte[]? tableType))
			{
				if (tableType[0] == 0)
				{
					global = i;
				}
				else
				{
					material = i;
				}
			}
			else if (parameter.Type == 0)
			{
				vertexTable = (int)i;
			}
			else if (parameter.Type == 3)
			{
				rootSrvs.Add(i);
			}
			else if (parameter.Type == 2 && parameter.Visibility == 1)
			{
				instances = i;
			}
			else if (parameter.Type == 2)
			{
				context = i;
			}
		}
		ShippedPrePass? prePass = BuildPrePass(document, effect, "GrassNormalsDepth", layout);
		ShippedPlantVariant variant = new()
		{
			Root = root, Opaque = opaque, Fade = fade, GlobalTable = global, MaterialTable = material,
			PerContext = context, Instances = instances, VertexTable = vertexTable, Buffers = buffers, RootSrvs = rootSrvs,
			PrePass = prePass,
			Shadow = BuildShadowPass(document, effect, "GrassShadow", layout),
			// GrassDefault slot 0 = sbGrass (prop_terrain_object.fxh:944), the colour state behind the pre-pass.
			Equal = prePass == null ? null : _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, 0, root, layout, Format.R16G16B16A16_Float, Dx12Viewer.FrameDepthFormat, _msaaSamples)),
		};
		ReportPrePass("prop_grass", path, prePass, pass.StateBlocks[0]);
		_grassVariants[(path, format)] = variant;
		if (!_grassVariantReported)
		{
			// Evidence, once: the technique, the two state blocks and the material table's width, which
			// is what the per-draw descriptor slot arithmetic below relies on.
			_grassVariantReported = true;
			FxoRootParameter? table = material < technique.Parameters.Count ? technique.Parameters[(int)material] : null;
			string ranges = table == null ? "NOT FOUND" : string.Join(" + ", table.Ranges.Select(range => $"{range.Count} x type {range.Type} @{range.BaseRegister}"));
			Console.WriteLine($"shipped  prop_grass: {Path.GetFileName(path)} technique {GrassTechniqueName}, {pass.StateBlocks.Count} state block(s) (opaque slot {GrassOpaqueStateSlot}, alpha slot {GrassAlphaStateSlot}), material table {ranges}, vertex format {format}");
		}
		return variant;
	}

	/// <summary>
	/// <c>cbMaterialPropTerrainObject</c> from the <c>.prp</c> by name: <c>cAlphaRef</c>,
	/// <c>cWindColorBoost</c> (<c>#ifdef ENABLE_PROP_WIND_MOVEMENT</c>) and <c>cTerrainTintIntensity</c>.
	/// The effect declares no <c>cDiffuseColor</c>, which is the whole point of the family (the grass
	/// albedo is multiplied by the instance colour only, <c>prop_terrain_object.fxh:423</c>).
	/// </summary>
	private static void WriteGrassMaterial(Span<byte> block, DxbcShader.ConstantBuffer layout, byte[] document)
	{
		// The upload heap is not guaranteed zeroed; a variable the document does not carry must read 0
		// (the effect's own neutral for an absent scalar), not heap garbage.
		block.Clear();
		string text = Encoding.Latin1.GetString(document);
		foreach (DxbcShader.Variable variable in layout.Variables ?? [])
		{
			Match match = Regex.Match(text, "<" + Regex.Escape(variable.Name) + @">([^<]*)<", RegexOptions.CultureInvariant);
			if (variable.Size == 4 && match.Success
				&& float.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value))
			{
				SetFloats(block, variable.Offset, value);
			}
		}
	}

	/// <summary>
	/// <c>ISLAND_SHIPPED_GRASS=0</c> keeps this file's meshes on the model shader, the same diagnostic
	/// switch the Plant path has (<c>ISLAND_SHIPPED_PLANTS=0</c>). It prints that it is active, so a
	/// frame produced with it is never mistaken for the shipped-effect frame.
	/// </summary>
	private static bool ShippedGrassRequested => ViewerSwitches.ShippedGrass;

	/// <summary>
	/// Queues one grass instance for the shipped pass; false when this mesh has no grass variant, in
	/// which case the caller falls through to the model shader.
	/// </summary>
	private bool QueueShippedGrass(PropGpuMesh mesh, IslandPropInstance instance, int level, bool fading, float alpha)
	{
		if (!_grassMeshes.TryGetValue(mesh, out ShippedPlantMesh? shipped) || shipped.VertexBuffers[level] == null)
		{
			return false;
		}
		// --debug-veg needs a branch inside the pixel shader, which a compiled .fxo cannot carry.
		if (VegDiag.NeedsShaderBranch)
		{
			return false;
		}
		ShippedDraw key = new(mesh, level, fading);
		if (!_grassBatches.TryGetValue(key, out List<Vector4[]>? list))
		{
			list = [];
			_grassBatches[key] = list;
		}
		// prop_grass.fx has no shadow technique of its own (ENABLE_PROP_SHADOW_CASTING is commented
		// out at :11-14), so no culling flag is needed; ENABLE_PROP_VISIBILITY_TEST reads
		// PRPF_NO_VISIBILITY_CHECK (functions_prop.fxh:89-93), which the viewer sets because it has
		// no undiscovered mask producer, the same neutral the Plant path uses.
		int flags = PropFlagNoVisibilityCheck | (instance.AdaptTerrainHeight && _propHeightBound ? PropFlagAdaptTerrainHeight : 0);
		byte Channel(float value) => (byte)Math.Clamp((int)MathF.Round(value * 127.5f), 0, 255);
		if (ShippedDiag("neutral"))
		{
			instance = instance with { Color = new Vector4(1f, 1f, 1f, instance.Color.W) };
		}
		else if (shipped.Palette.Count > 0 && instance.Color.X == 1f && instance.Color.Y == 1f && instance.Color.Z == 1f)
		{
			// The .prp <Colors> palette: one authored entry per instance (functions_prop.fxh:101-110).
			// The pick is the viewer rule the Plant path already uses (PaletteColor).
			uint paletteHash = 2166136261u;
			paletteHash = (paletteHash ^ BitConverter.SingleToUInt32Bits(instance.Position.X)) * 16777619u;
			paletteHash = (paletteHash ^ BitConverter.SingleToUInt32Bits(instance.Position.Y)) * 16777619u;
			paletteHash = (paletteHash ^ BitConverter.SingleToUInt32Bits(instance.Position.Z)) * 16777619u;
			Vector3 chosen = shipped.Palette[(int)(paletteHash % (uint)shipped.Palette.Count)];
			instance = instance with { Color = new Vector4(chosen.X, chosen.Y, chosen.Z, instance.Color.W) };
		}
		if (_grassColorSamples++ < 4)
		{
			Console.WriteLine($"shipped  grass instance colour sample {instance.Color}  scale.y {instance.Scale.Y:0.####}");
		}
		(Vector3 objectScale, Vector4 objectColor) = GrassScaleAndColour(instance);
		// With the GrassNormalsDepth pre-pass the fade is FadeState = saturate(data0.w) (prop_terrain_object.fxh:706,775,805);
		// the colour alpha stays the instance's own (psGrass premultiplies by it, :474,499).
		bool prePass = shipped.Variant.PrePass != null;
		byte alphaByte = (byte)Math.Clamp((int)MathF.Round((fading && !prePass ? alpha : objectColor.W) * 255f), 0, 255);
		uint color = ((uint)alphaByte << 24) | ((uint)Channel(objectColor.X) << 16) | ((uint)Channel(objectColor.Y) << 8) | Channel(objectColor.Z);
		list.Add([
			new Vector4(instance.Position.X, instance.Position.Y, instance.Position.Z, prePass ? (fading ? alpha : 1f) : 0f),
			new Vector4(instance.Rotation.X, instance.Rotation.Y, instance.Rotation.Z, instance.Rotation.W),
			// objectScale.y is the coverage: ENABLE_PROP_Y_SCALING keeps it, and
			// #if !defined(ENABLE_PROP_Y_SCALING) objectScale.y = 1.0 would flatten it
			// (prop_terrain_object.fxh:288-291).
			new Vector4(objectScale.X, objectScale.Y, objectScale.Z, BitConverter.Int32BitsToSingle(flags)),
			new Vector4(BitConverter.UInt32BitsToSingle(color), 0f, 0f, 0f),
		]);
		return true;
	}

	/// <summary>
	/// The engine's per-instance coverage, in the channel the shipped effect reads.
	///
	/// <para>
	/// The island's <c>.tmc</c> <c>GroundObjects</c> record carries no scale: one
	/// <c>&lt;Coverages&gt;</c> byte per instance is the only per-instance scalar
	/// (<c>TerrainBuilder.MeshPages.cs:177-200</c>). The engine stores that byte in the instance
	/// scale's <b>y</b> — <c>prop_grass.fx:18</c> says the mesh is "scaled in Y direction, based on
	/// coverage", and <c>prop_pebble.fx:16-18</c> spells the channel out:
	/// <c>ENABLE_PROP_Y_POSITIONING_BY_SCALE</c> turns <c>scale.y</c> into the object's Y position
	/// "because scale.y holds the coverage". The viewer's ground-object path delivers the same byte in
	/// the instance colour's alpha instead (<c>Program.Viewer.cs AddGroundObjects</c>:
	/// <c>new Vector4(1, 1, 1, coverage)</c> with scale <c>(1,1,1)</c>), where this effect only uses it
	/// as the output alpha. So for an instance that came from a <c>.tmc</c> page the coverage moves
	/// onto <c>objectScale.y</c> and the packed colour alpha goes back to the placement colour's own
	/// (1 — every shipped vegetation instance carries <c>Color = (1,1,1,1)</c>,
	/// docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md:466). A PropGrid instance keeps its document scale.
	/// </para>
	/// </summary>
	private (Vector3 Scale, Vector4 Colour) GrassScaleAndColour(IslandPropInstance instance)
	{
		if (!IsGroundObject(instance))
		{
			return (new Vector3(instance.Scale.X, instance.Scale.Y, instance.Scale.Z), instance.Color);
		}
		_grassCoverageInstances++;
		return (new Vector3(instance.Scale.X, instance.Color.W, instance.Scale.Z), new Vector4(instance.Color.X, instance.Color.Y, instance.Color.Z, 1f));
	}

	/// <summary>True when this instance is one <see cref="TerrainMesh.GroundObjects"/> record of a <c>.tmc</c> page.</summary>
	private bool IsGroundObject(IslandPropInstance instance)
	{
		_groundObjectKeys ??= _terrain == null
			? []
			: _terrain.GroundObjects.Select(ground => (ground.X, ground.Z, ground.Coverage)).ToHashSet();
		return _groundObjectKeys.Contains((instance.Position.X, instance.Position.Z, instance.Color.W * 255f));
	}

	/// <summary>One dispatch for both shipped prop families: grass first, Plant as the fall-back.</summary>
	private bool QueueShippedProp(PropGpuMesh mesh, IslandPropInstance instance, int level, bool fading, float alpha) =>
		_grassMeshes.ContainsKey(mesh)
			? QueueShippedGrass(mesh, instance, level, fading, alpha)
			: QueueShippedFamilies(mesh, instance, level, fading, alpha, out bool owned) || (!owned && QueueShippedPlant(mesh, instance, level, fading, alpha));

	/// <summary>Writes this frame's constants and instance data, then records every queued grass batch.</summary>
	private void DrawShippedGrass(Matrix4x4 viewProjection, float aspect)
	{
		if (_grassBatches.Count == 0 || _grassHeap == null)
		{
			return;
		}
		if (!_grassGlobalsWritten)
		{
			// The grass heap carries its own copy of the per-frame global tables (b0..b7, t0..t27,
			// u0): a root table's descriptors live in exactly one bound heap, so sharing the Plant
			// heap's slots would work only while Plant is drawn in the same frame.
			_grassGlobalsWritten = true;
			WriteShippedGlobalTables(_grassHeap.GetCPUDescriptorHandleForHeapStart(), (ShippedGlobalSlots * FrameCount) + 2, terrain: false);
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		WriteGrassFrameValues();

		List<(ShippedDraw Key, ulong Address, uint Count)> draws = [];
		int frameOffset = ((int)_frameIndex + (_propShadowPass ? FrameCount : 0)) * _grassInstanceBytesPerFrame;
		Span<byte> instances = _grassInstanceBuffer!.Map<byte>(0, _grassInstanceBytesPerFrame * FrameCount * 2);
		int cursor = 0;
		foreach ((ShippedDraw key, List<Vector4[]> list) in _grassBatches)
		{
			for (int start = 0; start < list.Count; start += ShippedInstancesPerBatch)
			{
				int count = Math.Min(ShippedInstancesPerBatch, list.Count - start);
				int at = (cursor + 255) & ~255;
				// Each batch owns a whole cbProp (constants_prop.fxh:17-24): 2048 float4 then cPropFadeType at +0x8000,
				// which DitheredClip reads as invert (functions.fxh:630-640). The viewer draws one pass per level with
				// data0.w = the coverage it wants, so cPropFadeType = 1 (fade in, coverage = alpha, §6.8 pass 1).
				if (at + ShippedInstanceBufferBytes > _grassInstanceBytesPerFrame)
				{
					if (!_grassCapacityReported)
					{
						_grassCapacityReported = true;
						Log.Omission("RO-PROP-FADE", "shipped.grass.capacity", $"shipped  prop_grass: this frame's batches exceed the per-frame cbProp capacity ({_grassInstanceBytesPerFrame:N0} B); the remaining grass batches are not drawn");
					}
					break;
				}
				for (int i = 0; i < count; i++)
				{
					System.Runtime.InteropServices.MemoryMarshal.AsBytes(list[start + i].AsSpan()).CopyTo(instances[(frameOffset + at + (i * ShippedInstanceBytes))..]);
				}
				BitConverter.TryWriteBytes(instances[(frameOffset + at + PropFadeTypeOffset)..], 1f);
				draws.Add((key, _grassInstanceBuffer.GPUVirtualAddress + (ulong)(frameOffset + at), (uint)count));
				cursor = at + ShippedInstanceBufferBytes;
			}
		}
		_grassInstanceBuffer.Unmap(0, null);
		int queued = draws.Sum(draw => (int)draw.Count);
		int coverageInstances = _grassCoverageInstances;
		_grassCoverageInstances = 0;
		_grassBatches.Clear();
		if (!_grassDrawReported)
		{
			_grassDrawReported = true;
			Log.Omission("RO-PROP-FADE", "shipped.grass.dither", "shipped  prop_grass: data2.w bit 0x20 PRPF_USE_ALPHA_DITHERING (functions_prop.fxh:93-97; ApplyAlphaDithering :213-217 at prop_terrain_object.fxh:561,727) is not set - which instances the engine flags is not traced; it only changes FadeState in the shadow and normals-depth passes, which the viewer does not run for grass");
			Console.WriteLine($"shipped  prop_grass: drew {queued:N0} instance(s) in {draws.Count} batch(es), {coverageInstances:N0} with objectScale.y from the shipped .tmc <Coverages> byte");
		}

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _grassHeap.GetGPUDescriptorHandleForHeapStart();
		_commandList.SetDescriptorHeaps(_grassHeap);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		ulong contextAddress = _shippedFrameConstants!.GPUVirtualAddress + (ulong)((_frameIndex * _shippedFrameBytes) + 2816);
		DrawShippedBatches(draws, key => _grassMeshes[key.Mesh], heap, increment, contextAddress, PropShadowGlobalBase(_grassHeap, terrain: false));
	}

	/// <summary>
	/// The two <c>cbPerFrame</c> fields <c>prop_grass</c> reads. <see cref="WriteShippedFrame"/> (the
	/// Plant path) writes the shared block once per frame and clears it, so these are patched in after
	/// it; a frame with no Plant drawn still gets the whole block, because
	/// <see cref="WriteShippedFrameOnce"/> runs here too.
	///
	/// <list type="bullet">
	/// <item><c>cGrassTint</c> (<c>constants.fxh:206</c>) is the ambient document's
	/// <c>&lt;GrassTint&gt;</c>, read by <see cref="PropScene.GrassTint"/> from the island's own ambient
	/// file. Only 3 of the 116 shipped ambient documents carry the element, so the other islands print
	/// the omission and use the multiplicative identity (1,1,1): the only consumer is
	/// <c>lerp(cGrassTint * albedo, albedo, GetAirQuality())</c> (<c>prop_terrain_object.fxh:181-183</c>)
	/// and <c>GetAirQuality()</c> is <c>abs(cAirQuality)</c>, which the viewer writes as 1, so the lerp
	/// returns the albedo whatever the tint is.</item>
	/// <item><c>cGrassViewDistance</c> (<c>constants.fxh:151</c>) has <b>no shipped field</b>: the engine
	/// fills it from its terrain-scene object (<c>0x1462bc758+0x150</c>, cbPerFrame fill
	/// <c>141e68416</c>, docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md:33) and no shipped document
	/// carries it. Its only consumer, <c>GetDistanceAlpha</c> (<c>prop_terrain_object.fxh:219-233</c>),
	/// is called from code that is commented out in this effect version
	/// (<c>:487-497</c>, <c>:791-801</c>), so the field cannot change a pixel. It stays 0 and the gap is
	/// printed instead of a plausible distance.</item>
	/// </list>
	/// </summary>
	private void WriteGrassFrameValues()
	{
		if (_shippedFrameConstants == null || _shippedFrameLayout is not { } layout || _grassMeshes.Count == 0)
		{
			return;
		}
		int frameOffset = (int)_frameIndex * _shippedFrameBytes;
		Span<byte> frame = _shippedFrameConstants.Map<byte>(0, _shippedFrameBytes * FrameCount);
		Span<byte> perFrame = frame.Slice(frameOffset, 1024);
		Vector3 tint = _propScene?.GrassTint ?? Vector3.One;
		Set(layout, "cbPerFrame", perFrame, "cGrassTint", tint.X, tint.Y, tint.Z);
		Set(layout, "cbPerFrame", perFrame, "cGrassViewDistance", 0f);
		_shippedFrameConstants.Unmap(0, null);

		if (_grassConstantsReported)
		{
			return;
		}
		_grassConstantsReported = true;
		List<string> absent = [];
		foreach (string name in new[] { "cGrassTint", "cGrassViewDistance" })
		{
			if (!Declares(layout, "cbPerFrame", name))
			{
				absent.Add(name);
			}
		}
		if (absent.Count > 0)
		{
			Log.NotFound("NF-SHIPPED-GRASS-CONST", "shipped.grass.constants",
				$"shipped grass: the compiled prop_grass cbPerFrame does not declare {string.Join(", ", absent)}, so that term is absent from the effect");
		}
		if (_propScene?.GrassTint is { } shippedTint)
		{
			Log.Info("shipped.grass.tint",
				$"shipped grass: cbPerFrame cGrassTint ({shippedTint.X:0.####}, {shippedTint.Y:0.####}, {shippedTint.Z:0.####}) from {_propScene.GrassTintSource} <GrassTint> (constants.fxh:206, read at prop_terrain_object.fxh:181)");
		}
		else
		{
			Log.Omission("RO-PROP-GRASS-TINT", "shipped.grass.tint",
				$"shipped grass: {_propScene?.AmbientPath ?? "the island's ambient document"} carries no <GrassTint> (3 of the 116 shipped ambient documents do), so cbPerFrame cGrassTint is the multiplicative identity (1,1,1); the shader's only use is lerp(cGrassTint * albedo, albedo, abs(cAirQuality)) and cAirQuality is 1, so the term is provably neutral here (prop_terrain_object.fxh:181-183)");
		}
		Log.Omission("RO-PROP-GRASS-VIEWDISTANCE", "shipped.grass.viewdistance",
			"shipped grass: cbPerFrame cGrassViewDistance (constants.fxh:151) is filled by the engine from its terrain-scene object (0x1462bc758+0x150, fill 141e68416; docs/anno1800/engine/ANNO1800-CBPERFRAME-FILL.md:33) and no shipped document carries the value, so it is 0; its only consumer GetDistanceAlpha (prop_terrain_object.fxh:219-233) is called from commented-out code in this effect version, so the value cannot change a pixel");
	}

	private static bool Declares(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, string buffer, string name) =>
		buffers.TryGetValue(buffer, out DxbcShader.ConstantBuffer? layout) && layout.Variables?.Any(variable => variable.Name == name) == true;

	/// <summary>
	/// The narrower form of the old <c>RO-PROP-GRASS</c>: every <c>Type=Grass</c> prop that did not get
	/// a shipped variant, plus the <c>Type=Pebble</c> family, which is a <b>different</b> shipped effect
	/// (<c>prop_pebble.fx</c>: <c>ENABLE_PROP_Y_POSITIONING_BY_SCALE</c> uses <c>scale.y</c> as the Y
	/// position and <c>ENABLE_PROP_SHADOW_CASTING</c> needs a shadow pass that draws props) and is not
	/// wired by this change.
	/// </summary>
	private static void ReportGrassFallback(PropScene props, string reason)
	{
		int grass = props.Models.Count(model => string.Equals(model.Type, "Grass", StringComparison.Ordinal));
		int pebble = props.Models.Count(model => string.Equals(model.Type, "Pebble", StringComparison.Ordinal));
		if (grass > 0)
		{
			Log.Omission("RO-PROP-GRASS", "shipped.grass",
				$"{grass} Grass prop(s) draw with the model shader, not the shipped prop_grass.fx: {reason}; the grass effect scales the mesh in Y by the instance coverage (ENABLE_PROP_Y_SCALING), applies ComputeWind/ComputeFieldWind (ENABLE_PROP_WIND_MOVEMENT), clips at min(cAlphaRef*18, 0.9) and multiplies the albedo by the instance colour only, without cDiffuseColor (prop_grass.fx:1-29 -> prop_terrain_object.fxh:400-502)");
		}
		if (pebble > 0)
		{
			Log.Omission("RO-PROP-PEBBLE", "shipped.pebble",
				$"{pebble} Pebble prop(s) draw with the model shader: that family is the separate shipped prop_pebble.fx effect (ENABLE_PROP_Y_POSITIONING_BY_SCALE turns scale.y into the object's Y position and ENABLE_PROP_SHADOW_CASTING needs the shadow pass to draw the prop), which this build does not bind");
		}
	}
}
