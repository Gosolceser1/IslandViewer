using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// Draws Plant props with Anno 1800's own compiled <c>prop_plant</c> shaders. The variant, root signature, states,
/// samplers and constant layouts come from the shipped <c>.fxo</c>; the constants are written by the names the compiled
/// shader declares. <c>ISLAND_SHIPPED_PLANTS=0</c> keeps the older path.
/// </summary>
public sealed partial class Dx12Viewer
{
	private const int ShippedGlobalCbvs = 8, ShippedGlobalSrvs = 28, ShippedGlobalSlots = ShippedGlobalCbvs + ShippedGlobalSrvs + 1;
	private const int ShippedMaterialSlots = 4;

	/// <summary><c>float4 cPropInstanceData[2048]</c>, four vectors per instance (functions_prop.fxh:15-18).</summary>
	private const int ShippedInstancesPerBatch = 512;
	private const int ShippedInstanceBytes = 64;
	private const int ShippedInstanceBufferBytes = 32784;

	/// <summary>
	/// D3D12 requires a root CBV's location to be 256-byte aligned. The per-frame instance block is
	/// bound as a root CBV per draw, so its frame stride must be a multiple of 256: the raw
	/// sum (instances*64 + instances*256 + 32784, where 32784 % 256 = 16) misaligned every frame &gt; 0
	/// and produced 21,370 d3d12:710 errors in a 40 s session.
	/// </summary>
	private static int AlignRootCbv(int bytes) => (bytes + 255) & ~255;

	private const int PropFlagAdaptTerrainHeight = 0x01, PropFlagNoVisibilityCheck = 0x08, PropFlagIsTree = 0x40;

	/// <summary>Cascade radius kernel of <c>cShadowSampleOffsets</c> (<c>0x14550e0f8</c>, ENGINE-SHADOWS.md 6.8), each divided by 2048 by the engine.</summary>
	private static readonly float[] ShippedShadowOffsets =
	[
		-0.326212f, -0.405810f, -0.840144f, -0.073580f, -0.695914f, 0.457137f, -0.203345f, 0.620716f,
		0.962340f, -0.194983f, 0.473434f, -0.480026f, 0.519456f, 0.767022f, 0.185461f, -0.893124f,
		0.507431f, 0.064425f, 0.896420f, 0.412458f, -0.321940f, -0.932615f, -0.791559f, -0.597710f,
		-0.591559f, -0.397710f, -0.753430f, 0.597710f, 0.151559f, 0.297710f, -0.297710f, -0.297710f,
	];

	internal sealed class ShippedPlantVariant
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Opaque { get; init; }
		public required ID3D12PipelineState Fade { get; init; }
		public required uint GlobalTable { get; init; }
		public required uint MaterialTable { get; init; }
		public required uint PerContext { get; init; }
		public required uint Instances { get; init; }
		public required int VertexTable { get; init; }
		public required IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> Buffers { get; init; }

		/// <summary>Root SRV parameters, e.g. <c>cLightClusterBuffer</c> (constants_light.fxh:45). A root descriptor has no bounds check and must never be left unset.</summary>
		public required IReadOnlyList<uint> RootSrvs { get; init; }
	}

	internal sealed class ShippedPlantMesh
	{
		public required ShippedPlantVariant Variant { get; init; }
		public required int MaterialSlot { get; init; }
		public required ID3D12Resource?[] VertexBuffers { get; init; }
		public required uint Stride { get; init; }
		public required bool IsTree { get; init; }

		/// <summary>The .prp <Colors> palette; empty when the prop carries none.</summary>
		public IReadOnlyList<Vector3> Palette { get; init; } = [];
	}

	private readonly record struct ShippedDraw(PropGpuMesh Mesh, int Level, bool Fade);

	private GameFileDatabase? _shippedDatabase;
	private RdaFileSystemReader? _shippedReader;
	private ArchiveGameDataSource? _shippedSource;
	private FxoFamily? _shippedFamily;
	private readonly Dictionary<string, ShippedPlantVariant> _shippedVariants = new(StringComparer.OrdinalIgnoreCase);
	private bool _dumpedPlantConstants;
	private ID3D12DescriptorHeap? _shippedHeap;
	private ID3D12Resource? _shippedMaterials;
	private ID3D12Resource? _shippedFrameConstants;
	private ID3D12Resource? _shippedInstanceBuffer;
	private ID3D12Resource? _shippedShadowInformation;
	private ID3D12Resource? _emptyLightClusters;
	private ID3D12Resource? _shippedHeightTexture;
	private int _shippedInstanceBytesPerFrame;
	private int _shippedFrameBytes;
	private bool _shippedGlobalsWritten;
	private ShippedPlantVariant? _shippedLayoutSource;
	private IReadOnlyDictionary<string, DxbcShader.ConstantBuffer>? _shippedFrameLayout;

	/// <summary>Incremented once per rendered frame; the shared blocks are written once per value.</summary>
	private long _shippedFrameSerial;
	private long _shippedFrameWrittenFor = -1;
	private readonly Dictionary<ShippedDraw, List<Vector4[]>> _shippedBatches = [];

	/// <summary>The game folder the shipped effects are read from; set by the application before the viewer starts.</summary>
	internal static string? ShippedGameFolder { get; set; }

	/// <summary>
	/// The archive source the session already opened, so the shipped prop-shader path reads the same
	/// index instead of building a second one. Null falls back to opening the folder itself.
	/// </summary>
	internal static ArchiveGameDataSource? ShippedArchive { get; set; }

	private int _shippedColorSamples;

	private static bool ShippedDiag(string name) => (Environment.GetEnvironmentVariable("ISLAND_SHIPPED_DIAG") ?? "").Contains(name, StringComparison.Ordinal);

	/// <summary>
	/// <c>ISLAND_CLOUD_SHADOW_OFF=1</c> zeroes the cbShadow cloud-shadow block, reproducing the state
	/// the viewer was in before the ambient document's <c>&lt;CloudShadowParams&gt;</c> were read. A
	/// diagnostic, not a rendering option: it prints that it is active.
	/// </summary>
	private static bool CloudShadowDiagnosticOff => Environment.GetEnvironmentVariable("ISLAND_CLOUD_SHADOW_OFF") == "1";

	private bool _cloudShadowDiagnosticLogged;
	private bool _shippedWindReported;

	private static bool ShippedPlantsRequested => Environment.GetEnvironmentVariable("ISLAND_SHIPPED_PLANTS") != "0";

	/// <summary>Set by <c>--shader</c>; without it engine.ini's preset chooses the SHADER_QUALITY build.</summary>
	internal static int? ShaderQualityOverride { get; set; }

	/// <summary>The SHADER_QUALITY value in use (settings+0x68, 0x141e98723); 2 is the build the viewer used before a preset was read.</summary>
	internal static int ActiveShaderQuality => ShaderQualityOverride ?? GameQualityPreset.Current?.Shader ?? 2;

	private static bool ShippedGlobalsMatch(IReadOnlySet<string> globals, int samples) =>
		globals.Contains("DIRECTX12=") && globals.Contains($"AA_SAMPLES={Math.Max(1, samples)}") && globals.Contains($"SHADER_QUALITY={ActiveShaderQuality}")
		// The game's own set (live list at 0x1462bc728): HDR_ENABLED, LSAO and clustered shading on (settings +0xe9, +0x194, +0xe8).
		// Global illumination is off here: its irradiance values are not in the .brp grids, so its probe build is NOT FOUND.
		&& globals.Contains("HDR_ENABLED=") && globals.Contains("DISABLE_GLOBAL_ILLUMINATION=")
		&& !globals.Contains("DISABLE_CLUSTERED_SHADING=") && !globals.Contains("DISABLE_LSAO_SAMPLING=");

	private void CreateShippedPlants(PropScene props, IReadOnlyDictionary<string, ID3D12Resource> textures, IReadOnlyDictionary<string, ID3D12Resource> normals)
	{
		if (!ShippedPlantsRequested || ShippedGameFolder is not { } folder)
		{
			return;
		}
		// The session already has the game's index open. Re-opening it here rebuilt the whole
		// 442k-file index a second time (1.6 s of the island load, stage init.shippedplants).
		ArchiveGameDataSource? source = ShippedArchive;
		if (source == null)
		{
			string maindata = Path.Combine(folder, "maindata");
			_shippedDatabase = GameFileDatabase.Open(Directory.Exists(maindata) ? maindata : folder);
			RdaFileSystem index = RdaFileSystem.FromFileDatabase(_shippedDatabase);
			_shippedReader = index.OpenReader();
			source = new ArchiveGameDataSource(index, _shippedReader);
		}
		// ShippedVariant reads the .fxo through this, whether it is the session's index or our own.
		_shippedSource = source;
		// Which engine this session runs decides whether the shipped-effect prop paths exist at all
		// (Rendering/RenderPath.cs). Anno 117 ships no .fx source, so the path is off there by profile,
		// not by a failed file lookup; the lookup below stays as the data check for an 1800 install that
		// is missing the file.
		if (!_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths))
		{
			Log.Omission("RO-SHIPPED-PLANT", "shipped.plant.source",
				$"shipped plants: this session's render path carries no shipped .fx effect source ({_renderPath.DisplayNameSource}) - Anno 117 ships compiled bytecode under data/shaders/cache and no .fx source - so the shipped Plant effect cannot be identified and every Plant mesh keeps the model path: no wind, no foliage mask, no Plant normal-map frame");
			return;
		}
		// The shipped-plant path identifies its effect by hashing the 1800 .fx SOURCE. Anno 117 ships
		// no .fx source at all - its effects are compiled .fxo under data/shaders/cache - so the source
		// is absent there. That miss used to abort DX12 device init at stage 'props' and drop the whole
		// viewer onto the software rasteriser; it must instead leave every Plant on the model path,
		// which is exactly what a mesh with no matching variant already does.
		if (!source.TryFind("data/shaders/fx/prop_plant.fx", out _))
		{
			Log.Omission("RO-SHIPPED-PLANT", "shipped.plant.source",
				"shipped plants: this data source ships no data/shaders/fx/prop_plant.fx, so the shipped Plant effect cannot be identified here (the 1800 path hashes that source to pick its .fxo variant; Anno 117 ships compiled bytecode under data/shaders/cache and no .fx source), and every Plant mesh keeps the model path - no wind, no foliage mask, no Plant normal-map frame");
			return;
		}
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read("data/shaders/fx/prop_plant.fx")));
		string indexPath = Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo-index-{hash2}.tsv");
		_shippedFamily = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), indexPath, globals => ShippedGlobalsMatch(globals, _msaaSamples));
		Console.WriteLine($"shipped  prop_plant: {_shippedFamily.Variants} variant(s) for this device, {_shippedFamily.Vocabulary.Count} local define(s), index {indexPath}");

		List<(PropModel Model, PropGpuMesh Mesh, string Variant)> plants = [];
		int unresolved = 0;
		string? firstUnresolved = null;
		foreach ((int modelIndex, PropGpuMesh mesh) in _propMeshByModel)
		{
			PropModel model = props.Models[modelIndex];
			if (!string.Equals(model.Type, "Plant", StringComparison.Ordinal) || !model.TypeFromPropDocument || model.Mesh.RawVertices == null)
			{
				continue;
			}
			if (!model.DescriptorPath.EndsWith(".prp", StringComparison.OrdinalIgnoreCase) || !source.TryFind(model.DescriptorPath, out _))
			{
				unresolved++;
				firstUnresolved ??= model.DescriptorPath;
				continue;
			}
			HashSet<string> locals = ShippedLocals(source.Read(model.DescriptorPath));
			// ENABLE_PROP_SHADOW_GPU_CULLING is the engine's setting, not a material key: every shipped set either has it or not.
			locals.Add("ENABLE_PROP_SHADOW_GPU_CULLING");
			string? path = _shippedFamily.Find(locals);
			if (path == null)
			{
				locals.Remove("ENABLE_PROP_SHADOW_GPU_CULLING");
				path = _shippedFamily.Find(locals);
			}
			if (path == null)
			{
				unresolved++;
				firstUnresolved ??= $"{model.DescriptorPath} [{string.Join(' ', locals.Order(StringComparer.Ordinal))}]";
				continue;
			}
			plants.Add((model, mesh, path));
		}
		if (unresolved > 0)
		{
			Log.NotFound("NF-SHIPPED-VARIANT", "shipped.plant.variant", $"shipped plant variant: {unresolved} Plant mesh(es) have no matching .fxo and keep the older path; first: {firstUnresolved}");
		}
		if (plants.Count == 0)
		{
			return;
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		int materialBase = (ShippedGlobalSlots * FrameCount) + 2;
		_shippedHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)(materialBase + (plants.Count * ShippedMaterialSlots)), DescriptorHeapFlags.ShaderVisible, 0));
		CpuDescriptorHandle heapStart = _shippedHeap.GetCPUDescriptorHandleForHeapStart();
		const int MaterialBytes = 256;
		_shippedMaterials = CreateUploadBuffer((ulong)(plants.Count * MaterialBytes));
		Span<byte> materialData = _shippedMaterials.Map<byte>(0, plants.Count * MaterialBytes);
		int slot = 0;
		foreach ((PropModel model, PropGpuMesh mesh, string path) in plants)
		{
			ShippedPlantVariant variant = ShippedVariant(path);
			DxbcShader.ConstantBuffer layout = variant.Buffers["cbMaterialPropPlant"];
			Span<byte> block = materialData.Slice(slot * MaterialBytes, MaterialBytes);
			WriteShippedMaterial(block, layout, source.Read(model.DescriptorPath), model);
			int materialSlot = materialBase + (slot * ShippedMaterialSlots);
			_device.CreateConstantBufferView(new ConstantBufferViewDescription(_shippedMaterials.GPUVirtualAddress + (ulong)(slot * MaterialBytes), MaterialBytes), Handle(heapStart, increment, materialSlot));
			ShippedSrv(Handle(heapStart, increment, materialSlot + 1), model.DiffusePath != null && textures.TryGetValue(model.DiffusePath, out ID3D12Resource? diffuse) ? diffuse : null);
			ShippedSrv(Handle(heapStart, increment, materialSlot + 2), model.NormalPath != null && normals.TryGetValue(model.NormalPath, out ID3D12Resource? normal) ? normal : null);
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
			mesh.Shipped = new ShippedPlantMesh
			{
				Variant = variant,
				MaterialSlot = materialSlot,
				VertexBuffers = buffers,
				Stride = (uint)model.Mesh.RawStride,
				IsTree = PropCuller.CategoryOf(model.DescriptorPath) == 2,
				Palette = model.Colors,
			};
			slot++;
		}
		_shippedMaterials.Unmap(0, null);
		_shippedLayoutSource = plants.Count > 0 ? _propMeshByModel.Values.First(mesh => mesh.Shipped != null).Shipped!.Variant : null;
		int instanceCount = props.Instances.Count;
		_shippedInstanceBytesPerFrame = AlignRootCbv((instanceCount * ShippedInstanceBytes) + (instanceCount * 256) + ShippedInstanceBufferBytes);
		_shippedInstanceBuffer = CreateUploadBuffer((ulong)(_shippedInstanceBytesPerFrame * FrameCount));
		EnsureShippedFrameResources(_shippedLayoutSource!.Buffers);
		CreateOcclusionVolume(props, source);
		Console.WriteLine($"shipped  prop_plant: {plants.Count} Plant mesh(es) on the game's own shaders through {_shippedVariants.Count} variant(s); {unresolved} left on the older path");
		// The wind sentence states what is written now, from which field, and what the direction is
		// when the document carries none - the ambient-field omission printed by
		// AmbientSettings.ResolveWind carries the document path and the reason in that case.
		Vector2 windDirection = _terrain?.WindDirection ?? OceanFftConstants.ViewerWindDirection;
		float windStrength = _terrain?.WindStrength ?? 0f;
		string windSource = _terrain?.WindDirectionShipped == true
			? $"{_terrain.AmbientPath} <WindDirection>"
			: "the labelled neutral unit vector because the ambient document carries no <WindDirection> (see the wind omission line)";
		string strengthSource = _terrain?.WindStrengthShipped == true
			? $"{_terrain.AmbientPath} <WindStrength>"
			: "0 because the document carries no <WindStrength> (see the wind omission line)";
		string wind =
			$"cbPerFrame cWindDirection ({windDirection.X:0.####}, {windDirection.Y:0.####}) from {windSource}, cWindStrength {windStrength:0.####} from {strengthSource}, and cAccumulatedWind as their integral over the scene clock (constants.fxh:107-110), so ComputeWind's gust, swing and lean terms run (functions.fxh:739-761)";
		Log.Omission("RO-SHIPPED-PLANT", "shipped.plant", $"shipped plants: {wind}; cCloudTex (t9, constants_shadow.fxh:314) has no recovered producer, so the cloud-shadow noise is 0 and the cloud term cannot darken (its constants are now the ambient document's, see the cloud-shadow line above); the undiscovered mask is neutral, the shadow map is the viewer's single partition, and drawing with the no-pre-pass state block is the viewer's frame layout");
	}

	/// <summary>Every local define of the family that the material document turns on.</summary>
	private HashSet<string> ShippedLocals(byte[] document)
	{
		string text = Encoding.Latin1.GetString(document);
		HashSet<string> locals = new(StringComparer.Ordinal);
		foreach (string name in _shippedFamily!.Vocabulary)
		{
			Match match = Regex.Match(text, "<" + Regex.Escape(name) + @">([^<]*)<", RegexOptions.CultureInvariant);
			if (match.Success && match.Groups[1].Value.Trim() is { Length: > 0 } value && value != "0")
			{
				locals.Add(name);
			}
		}
		return locals;
	}

	private void WriteShippedMaterial(Span<byte> block, DxbcShader.ConstantBuffer layout, byte[] document, PropModel model)
	{
		if (!_dumpedPlantConstants && Environment.GetEnvironmentVariable("ISLAND_PLANT_CONST_DUMP") is { Length: > 0 })
		{
			_dumpedPlantConstants = true;
			Console.WriteLine($"plant.const {model.DescriptorPath}");
			foreach (DxbcShader.Variable variable in layout.Variables ?? [])
			{
				Console.WriteLine($"plant.const   {variable.Name} @{variable.Offset} size {variable.Size}");
			}
		}
		// The upload heap is not guaranteed to be zeroed (CreateUploadBuffer only creates the
		// committed resource), and this writer fills only the variables the .prp names. Any
		// variable the effect declares and the document does not carry (cEmissiveColor,
		// cGlossinessFactor, ...) would otherwise start from whatever the heap held.
		block.Clear();
		string text = Encoding.Latin1.GetString(document);
		foreach (DxbcShader.Variable variable in layout.Variables ?? [])
		{
			if (variable.Name == "cDiffuseColor")
			{
				SetFloats(block, variable.Offset, model.Material.DiffuseColor.X, model.Material.DiffuseColor.Y, model.Material.DiffuseColor.Z);
			}
			else if (variable.Name == "cAlphaRef")
			{
				SetFloats(block, variable.Offset, model.Material.AlphaRef);
			}
			else if (variable.Name == "cTerrainTintIntensity")
			{
				SetFloats(block, variable.Offset, ShippedDiag("notint") ? 0f : model.TerrainTintIntensity);
			}
			else if (variable.Name == "cPropTintIntensity")
			{
				// prop_plant.fx:492-505 samples cPropTintTex and blends with lerp(1, tint, intensity).
				// The viewer binds no tint texture for any plant (the slot is a null SRV, ShippedPlants.cs),
				// and a null sample is 0, so a shipped intensity of 0.5 became a 50 % albedo cut on the two
				// bush meshes (302 instances, docs/anno1800/ANNO1800-12-PROPS-RENDER.md §2). Intensity 0 makes
				// the same expression return the identity 1. Replace this with the authored intensity in the
				// same change that binds cPropTintTex.
				SetFloats(block, variable.Offset, 0f);
			}
			else
			{
				Match match = Regex.Match(text, "<" + Regex.Escape(variable.Name) + @">([^<]*)<", RegexOptions.CultureInvariant);
				if (variable.Size == 4 && match.Success && float.TryParse(match.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value))
				{
					SetFloats(block, variable.Offset, value);
				}
			}
		}
	}

	private static void SetFloats(Span<byte> target, int offset, params ReadOnlySpan<float> values)
	{
		System.Runtime.InteropServices.MemoryMarshal.AsBytes(values).CopyTo(target[offset..]);
	}

	private static CpuDescriptorHandle Handle(CpuDescriptorHandle start, uint increment, int slot)
	{
		start.Ptr = UIntPtr.Add(start.Ptr, (int)(increment * (uint)slot));
		return start;
	}

	private void ShippedSrv(CpuDescriptorHandle handle, ID3D12Resource? resource)
	{
		if (resource != null)
		{
			_device.CreateShaderResourceView(resource, null, handle);
		}
		else
		{
			WriteNullTexture2DSrv(handle);
		}
	}

	private ShippedPlantVariant ShippedVariant(string path)
	{
		if (_shippedVariants.TryGetValue(path, out ShippedPlantVariant? existing))
		{
			return existing;
		}
		byte[] bytes = _shippedSource!.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoTechnique technique = document.Techniques.First(item => item.Name == "PlantDefault");
		FxoPass pass = technique.Passes[0];
		InputElementDescription[] layout = ShippedPipelines.InputLayout("P4h_N4b_G4b_B4b_T2h_C4b_C4b");
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		ID3D12PipelineState opaque = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, 1, root, layout, Format.R16G16B16A16_Float, FrameDepthFormat, _msaaSamples));
		ID3D12PipelineState fade = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, pass, 2, root, layout, Format.R16G16B16A16_Float, FrameDepthFormat, _msaaSamples));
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
		ShippedPlantVariant variant = new()
		{
			Root = root, Opaque = opaque, Fade = fade, GlobalTable = global, MaterialTable = material,
			PerContext = context, Instances = instances, VertexTable = vertexTable, Buffers = buffers, RootSrvs = rootSrvs,
		};
		_shippedVariants[path] = variant;
		return variant;
	}

	private void WriteShippedGlobals()
	{
		_shippedGlobalsWritten = true;
		WriteShippedGlobalTables(_shippedHeap!.GetCPUDescriptorHandleForHeapStart(), (ShippedGlobalSlots * FrameCount) + 2, terrain: false);
	}

	/// <summary>
	/// The per-frame global tables (b0..b7, t0..t27, u0 of space 1) at the start of a heap. <paramref name="terrain"/> adds
	/// the slots only the terrain effects read: t13 cTerrainGritTex, t14 cGritDiffuseTex, t17/t18 cPrefilteredSpecularCube0/1,
	/// t21 cPrefilteredBRDF (constants.fxh). The plant tables keep their earlier content.
	/// </summary>
	private void WriteShippedGlobalTables(CpuDescriptorHandle start, int clearSlots, bool terrain)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		for (int slot = 0; slot < clearSlots; slot++)
		{
			WriteNullTexture2DSrv(Handle(start, increment, slot));
		}
		for (int frame = 0; frame < FrameCount; frame++)
		{
			int baseSlot = frame * ShippedGlobalSlots;
			ulong address = _shippedFrameConstants!.GPUVirtualAddress + (ulong)(frame * _shippedFrameBytes);
			foreach ((int register, int offset, int size) in new[] { (0, 0, 1024), (1, 1024, 1024), (2, 2048, 256), (3, 2304, 512) })
			{
				_device.CreateConstantBufferView(new ConstantBufferViewDescription(address + (ulong)offset, (uint)size), Handle(start, increment, baseSlot + register));
			}
			int Srv(int register) => baseSlot + ShippedGlobalCbvs + register;
			if (_shadowPass is { Map: not null })
			{
				_device.CopyDescriptorsSimple(1, Handle(start, increment, Srv(0)), _shadowPass.SrvCpuHandle, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			}
			_device.CreateShaderResourceView(_shippedShadowInformation, new ShaderResourceViewDescription
			{
				Format = Format.Unknown,
				ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Buffer,
				Shader4ComponentMapping = ShaderComponentMapping.Default,
				Buffer = new BufferShaderResourceView { FirstElement = (ulong)frame, NumElements = 1, StructureByteStride = 128 },
			}, Handle(start, increment, Srv(1)));
			ShippedSrv(Handle(start, increment, Srv(8)), _blueNoise);
			// t7 cNoiseTex2 (constants.fxh): data/graphics/effects/noise/noise01.png, the engine's 0x14520ab00 loaded at
			// 0x141e6679a and registered as cNoiseTex2 at 0x141e66983; the water pass already uploads it.
			if (_water == null || !_water.RecreateSrv(WaterPass.Noise01SrvSlot, Handle(start, increment, Srv(7))))
			{
				WriteNullTexture2DSrv(Handle(start, increment, Srv(7)));
			}
			ShippedSrv(Handle(start, increment, Srv(11)), _shippedHeightTexture ?? _propHeightTexture);
			ShippedSrv(Handle(start, increment, Srv(12)), _tintTexture);
			// t22 cOcclusionProbeTex, constants.fxh:331. Without a volume cLSAOFactor stays 0 and the shader does not sample it.
			WriteOcclusionSrv(Handle(start, increment, Srv(22)));
			if (_irradiance0 != null && !(terrain && ShippedDiag("noirr")))
			{
				WriteCubeSrv(start, Srv(19), _irradiance0, _irradiance0Format, _irradiance0Mips);
			}
			if (_irradiance1 != null && !(terrain && ShippedDiag("noirr")))
			{
				WriteCubeSrv(start, Srv(20), _irradiance1, _irradiance1Format, _irradiance1Mips);
			}
			if (!terrain)
			{
				continue;
			}
			ShippedSrv(Handle(start, increment, Srv(13)), _gritMapTexture);
			ShippedSrv(Handle(start, increment, Srv(14)), _gritTexture);
			if (ShippedDiag("nospec"))
			{
				continue;
			}
			if (_spec0 != null)
			{
				WriteCubeSrv(start, Srv(17), _spec0, _spec0Format, _spec0Mips);
			}
			if (_spec1 != null)
			{
				WriteCubeSrv(start, Srv(18), _spec1, _spec1Format, _spec1Mips);
			}
			if (_brdf != null)
			{
				_device.CreateShaderResourceView(_brdf, new ShaderResourceViewDescription
				{
					Format = _brdfFormat,
					ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = ShaderComponentMapping.Default,
					Texture2D = new Texture2DShaderResourceView { MipLevels = (uint)Math.Max(1, _brdfMips) },
				}, Handle(start, increment, Srv(21)));
			}
		}
	}

	/// <summary>
	/// The per-frame blocks every shipped effect shares (cbPerFrame, cbCamera, cbScattering, cbShadow, cbPerContext), the
	/// shadow information element, the packed height texture and the light cluster buffer. Created once, by whichever
	/// shipped pass comes first; <paramref name="layout"/> is the reflected layout of those blocks (identical in every effect).
	/// </summary>
	private void EnsureShippedFrameResources(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> layout)
	{
		_shippedFrameLayout ??= layout;
		if (_shippedFrameConstants != null)
		{
			return;
		}
		_shippedFrameBytes = 3072;
		_shippedFrameConstants = CreateUploadBuffer((ulong)(_shippedFrameBytes * FrameCount));
		_shippedShadowInformation = CreateUploadBuffer((ulong)(128 * FrameCount));
		EnsureShippedHeightTexture();
		// 32 x 16 x 16 cells of uint2 (functions_light.fxh:13-15, constants_light.fxh:45). A zero cell holds no lights.
		const int LightClusterBytes = 32 * 16 * 16 * 8;
		_emptyLightClusters = CreateUploadBuffer(LightClusterBytes);
		_emptyLightClusters.Map<byte>(0, LightClusterBytes).Clear();
		_emptyLightClusters.Unmap(0, null);
		Log.Omission("RO-SHIPPED-CLUSTERS", "shipped.clusters", "shipped effects: the clustered-shading build runs with an empty light cluster buffer, so point and spot lights do not reach plants or terrain");
	}

	/// <summary>The packed session height map the shipped effects sample as <c>cTerrainHeightTex</c>; created once.</summary>
	private void EnsureShippedHeightTexture()
	{
		if (_shippedHeightTexture != null)
		{
			return;
		}
		EnsurePropHeightTexture();
		if (_propHeightWorld is { } worldHeights && _terrain is { } heightTerrain)
		{
			// UnpackTerrainHeightSample is h * 256 - 128 (functions_terrain.fxh:207-211); this is its inverse.
			_shippedHeightTexture = UploadR32(Array.ConvertAll(worldHeights, height => (height + 128f) / 256f), heightTerrain.CoarseWidth, heightTerrain.CoarseHeightSamples);
		}
	}

	private bool _waterQualityReported;

	/// <summary>Writes this frame's shared blocks once, whichever shipped pass draws first.</summary>
	private void WriteShippedFrameOnce(float aspect, Matrix4x4 viewProjection)
	{
		if (_shippedFrameConstants == null || _shippedFrameWrittenFor == _shippedFrameSerial)
		{
			return;
		}
		_shippedFrameWrittenFor = _shippedFrameSerial;
		Span<byte> frame = _shippedFrameConstants.Map<byte>(0, _shippedFrameBytes * FrameCount);
		WriteShippedFrame(frame.Slice((int)_frameIndex * _shippedFrameBytes, _shippedFrameBytes), aspect, viewProjection);
		_shippedFrameConstants.Unmap(0, null);
		Span<float> information = _shippedShadowInformation!.Map<float>(0, 32 * FrameCount);
		WriteShippedShadowInformation(information.Slice((int)_frameIndex * 32, 32));
		_shippedShadowInformation.Unmap(0, null);
	}

	private void WriteShippedFrame(Span<byte> frame, float aspect, Matrix4x4 viewProjection)
	{
		IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers = _shippedFrameLayout!;
		Span<byte> perFrame = frame[..1024];
		Span<byte> camera = frame.Slice(1024, 1024);
		Span<byte> scattering = frame.Slice(2048, 256);
		Span<byte> shadow = frame.Slice(2304, 512);
		Span<byte> perContext = frame.Slice(2816, 256);
		perFrame.Clear();
		camera.Clear();
		shadow.Clear();
		perContext.Clear();

		// The scene clock, not the process wall clock: cTimer feeds ComputeWind (functions.fxh:728-768)
		// and ComputeFieldWind, whose phase must not change between two runs of the same
		// --scene-time frame. The wall clock made every vegetation frame differ from the last (the
		// trunks sway: TRUNK_WIND_DEFLECTION * plantScale.y is non-zero even with cWindStrength 0).
		float seconds = (float)SceneSeconds;
		float worldX = _terrain?.GridWorldX ?? 0f, worldZ = _terrain?.GridWorldZ ?? 0f;
		float atlasX = _terrain?.AtlasWorldX ?? 0f, atlasZ = _terrain?.AtlasWorldZ ?? 0f;
		Set(buffers, "cbPerFrame", perFrame, "cTimer", seconds, 0f, 0f, 0f);
		// The wind block ComputeWind reads for every shipped plant (constants.fxh:107-110,
		// functions.fxh:739-761). One writer, resolved from the session's ambient document.
		WriteShippedWind(buffers, perFrame, seconds);
		Set(buffers, "cbPerFrame", perFrame, "cTimeOfDay", _timeOfDay.X, _timeOfDay.Y, _timeOfDay.Z, _timeOfDay.W);
		Set(buffers, "cbPerFrame", perFrame, "cDayNight", _dayNight.X, _dayNight.Y, _dayNight.Z, _dayNight.W);
		Set(buffers, "cbPerFrame", perFrame, "cLgtDirection", _cLgtDirection.X, _cLgtDirection.Y, _cLgtDirection.Z);
		Set(buffers, "cbPerFrame", perFrame, "cLgtDirectionUncapped", _cLgtDirection.X, _cLgtDirection.Y, _cLgtDirection.Z);
		Set(buffers, "cbPerFrame", perFrame, "cLgtDirectionInv", -_cLgtDirection.X, -_cLgtDirection.Y, -_cLgtDirection.Z);
		Set(buffers, "cbPerFrame", perFrame, "cLgtAmbient", _ambientShare.X, _ambientShare.Y, _ambientShare.Z);
		Set(buffers, "cbPerFrame", perFrame, "cLgtDiffuse", _diffuseShare.X, _diffuseShare.Y, _diffuseShare.Z);
		Set(buffers, "cbPerFrame", perFrame, "cPrefilteredCubeMapLerpFac", _irradianceLerp);
		Set(buffers, "cbPerFrame", perFrame, "cTerrainSize", worldX, worldZ, worldX > 0f ? 1f / worldX : 0f, worldZ > 0f ? 1f / worldZ : 0f);
		Set(buffers, "cbPerFrame", perFrame, "cTintUVScale", atlasX > 0f ? worldX / atlasX : 1f, atlasZ > 0f ? worldZ / atlasZ : 1f);
		Set(buffers, "cbPerFrame", perFrame, "cUndiscoveredMaxHeight", float.MaxValue);
		Set(buffers, "cbPerFrame", perFrame, "cAirQuality", 1f);
		// The viewer runs no SSAO pass, so cSSAOTex (t10) is unbound and reads 0. The engine's own off switch is
		// cSSAOOffset = 1: functions_lighting_base.fxh:834 saturate(cSSAOTex + cSSAOOffset) (ENGINE-AA-SSAO-BLOOM.md 2.7.8).
		Set(buffers, "cbPerFrame", perFrame, "cSSAOOffset", 1f);
		// The viewport block every shipped pass reads (none was written before 2026-11-26, so each pass read zeros:
		// psRiver divides by cViewport.zw in its refraction blur, water_inland_water.fx:946). Frame 100367 binds
		// cBackBufferSize = the target size and its reciprocal (fill 0x141e679de), cViewportCropFactor (1, 1) (no dynamic
		// resolution crop), and cbPerContext cViewport = (0, 0, width, height) per render context
		// (anno-editor-trunk FRAME.md:741-742,820,1188). The size is this frame's target: a viewer rendering rule.
		Set(buffers, "cbPerFrame", perFrame, "cBackBufferSize", _width, _height);
		Set(buffers, "cbPerFrame", perFrame, "cBackBufferSizeRec", 1f / Math.Max(1, _width), 1f / Math.Max(1, _height));
		Set(buffers, "cbPerFrame", perFrame, "cViewportCropFactor", 1f, 1f);
		Set(buffers, "cbPerContext", perContext, "cViewport", 0f, 0f, _width, _height);
		// cScreenReflectEnabled / ResFactor / FrameCounter (cbPerFrame +0x104/+0x108/+0x10c, 0x141e68100-0x141e6811b):
		// enabled 1 and factor 0.5 as frame 100367 binds them (the setting they come from is NOT FOUND, printed by the
		// inland SSR), the counter is this frame's serial.
		Set(buffers, "cbPerFrame", perFrame, "cScreenReflectEnabled", 1f);
		Set(buffers, "cbPerFrame", perFrame, "cScreenReflectResFactor", ScreenReflectResFactor);
		SetUInt(buffers, "cbPerFrame", perFrame, "cScreenReflectFrameCounter", (uint)_shippedFrameSerial);
		// The region's water values (cbPerFrame cAbsorption/cCausticsIntensity/cWaterLightDepth/cWaterViewDepth,
		// constants.fxh:170-173), read by the shipped psRiver/psLake (water_inland_water.fx:469-479). Until 2026-11-26 they
		// were never written, so every inland surface saw viewDepthRange 0 (fully deep) and the polluted colour - the
		// black rivers. Capture 100367 binds its region document's values 1:1 (WaterPass.FrameWaterValues).
		if (_water != null)
		{
			(float absorption, float caustics, float lightDepth, float viewDepth) = _water.FrameWaterValues;
			Set(buffers, "cbPerFrame", perFrame, "cAbsorption", absorption);
			Set(buffers, "cbPerFrame", perFrame, "cCausticsIntensity", caustics);
			Set(buffers, "cbPerFrame", perFrame, "cWaterLightDepth", lightDepth);
			Set(buffers, "cbPerFrame", perFrame, "cWaterViewDepth", viewDepth);
		}
		// cWaterQuality (constants.fxh:205) lerps POLLUTED_WATER_COLOR/ABSORPTION -> the region's water: 1 in every
		// Anno 1800 capture (anno-editor-trunk FRAME.md:822, "gameplay: 1 (clean)"); its writer is NOT FOUND, printed once.
		Set(buffers, "cbPerFrame", perFrame, "cWaterQuality", 1f);
		if (!_waterQualityReported)
		{
			_waterQualityReported = true;
			Log.Omission("RO-WATER", "water.quality", "cbPerFrame cWaterQuality = 1 (clean water): the value every Anno 1800 capture binds (anno-editor-trunk FRAME.md:822); the gameplay writer that would lower it is NOT FOUND");
		}
		// The set's grit/cliff layer values (cbPerFrame +0x1C4..+0x1D8, constants.fxh), read by the terrain effects.
		Set(buffers, "cbPerFrame", perFrame, "cGritTilingRec", _gritTilingRec);
		Set(buffers, "cbPerFrame", perFrame, "cGritAlphaSharpness", _gritSharpness);
		Set(buffers, "cbPerFrame", perFrame, "cGritSlope", _gritSlope);
		Set(buffers, "cbPerFrame", perFrame, "cCliffTilingRec", _cliffTilingRec);
		Set(buffers, "cbPerFrame", perFrame, "cCliffAlphaSharpness", _cliffSharpness);
		Set(buffers, "cbPerFrame", perFrame, "cCliffSlope", _cliffSlope);
		// Local ambient <SunAO>/<AOIntensity>/<SpecOcclusionIntensity>; cbPerFrame+0xE0 in the game (0x141e67dc8).
		Set(buffers, "cbPerFrame", perFrame, "cSunAO", _terrain?.SunAO ?? 0f);
		Set(buffers, "cbPerFrame", perFrame, "cAOIntensity", _terrain?.AOIntensity ?? 0f);
		Set(buffers, "cbPerFrame", perFrame, "cSOIntensity", _terrain?.SOIntensity ?? 0f);
		WriteOcclusionConstants(buffers, perFrame);
		Set(buffers, "cbPerFrame", perFrame, "cGammaAdjust", GammaAdjust);
		Set(buffers, "cbPerFrame", perFrame, "cInvGammaAdjusted", GammaAdjust / 2.2f);
		SetMatrix(buffers, "cbPerFrame", perFrame, "cMtxEnvironmentRotation", Matrix4x4.CreateRotationY(_environmentRotation));

		Vector3 eye = _camera.Position;
		Vector3 zAxis = Vector3.Normalize(_camera.Target - eye);
		Vector3 xAxis = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, zAxis));
		Vector3 yAxis = Vector3.Cross(zAxis, xAxis);
		Matrix4x4 view = new(
			xAxis.X, yAxis.X, zAxis.X, 0f,
			xAxis.Y, yAxis.Y, zAxis.Y, 0f,
			xAxis.Z, yAxis.Z, zAxis.Z, 0f,
			-Vector3.Dot(eye, xAxis), -Vector3.Dot(eye, yAxis), -Vector3.Dot(eye, zAxis), 1f);
		Set(buffers, "cbCamera", camera, "cCamPosition", eye.X, eye.Y, eye.Z, 1f);
		// The probe fade is measured from this point (functions_lighting_base.fxh:212).
		Set(buffers, "cbCamera", camera, "cCamLookAt", _camera.Target.X, _camera.Target.Y, _camera.Target.Z, 1f);
		SetMatrix(buffers, "cbCamera", camera, "cMtxView", view);
		SetMatrix(buffers, "cbCamera", camera, "cMtxViewProj", viewProjection);
		// The inverse view and the projection pair the volume-line VS (GetVertexDataForLineSegment,
		// functions_particle.fxh:724-760) and GetPositionVS (:582-589) read. The projection is the one
		// viewProjection implies for this view (proj = view^-1 * viewProjection), so the pair stays consistent.
		if (Matrix4x4.Invert(view, out Matrix4x4 viewInverse))
		{
			Matrix4x4 projection = viewInverse * viewProjection;
			SetMatrix(buffers, "cbCamera", camera, "cMtxViewInv", viewInverse);
			SetMatrix(buffers, "cbCamera", camera, "cMtxProj", projection);
			if (Matrix4x4.Invert(projection, out Matrix4x4 projectionInverse))
			{
				SetMatrix(buffers, "cbCamera", camera, "cMtxProjInv", projectionInverse);
			}
		}
		if (Matrix4x4.Invert(viewProjection, out Matrix4x4 viewProjectionInverse))
		{
			SetMatrix(buffers, "cbCamera", camera, "cMtxViewProjInv", viewProjectionInverse);
		}
		Set(buffers, "cbCamera", camera, "cCamDirection", zAxis.X, zAxis.Y, zAxis.Z, 0f);
		// x near, y far, z FOV, w aspect (constants.fxh:218): the viewer camera's own planes (Camera.NearPlane/FarPlane,
		// viewer projection rule). vsTerrain fades by cProjDesc.y (terrain.fxh:617-624), so it may not stay 0.
		Set(buffers, "cbCamera", camera, "cProjDesc", _camera.NearPlane, _camera.FarPlane, _camera.FieldOfView, aspect);
		Set(buffers, "cbCamera", camera, "cFOV", _camera.FieldOfView, 1f / _camera.FieldOfView, MathF.Tan(_camera.FieldOfView * 0.5f));

		// cbScattering is the first 25 dwords of the block the older passes already fill (constants_scattering.fxh:18-33).
		UploadScattering();
		System.Runtime.InteropServices.MemoryMarshal.AsBytes(_scattering.AsSpan(0, 25)).CopyTo(scattering);

		Set(buffers, "cbShadow", shadow, "cUsedShadowPartitions", BitConverter.Int32BitsToSingle(_shadowProjection != null && !ShippedDiag("noshadow") ? 1 : 0));
		if (buffers["cbShadow"].Variables?.FirstOrDefault(item => item.Name == "cShadowSampleOffsets") is { } offsets)
		{
			for (int i = 0; i < ShippedShadowOffsets.Length / 2; i++)
			{
				SetFloats(shadow, offsets.Offset + (i * 16), ShippedShadowOffsets[i * 2] / ShadowPass.MapSize, ShippedShadowOffsets[(i * 2) + 1] / ShadowPass.MapSize);
			}
		}
		Set(buffers, "cbShadow", shadow, "cShadowPartitionDivision", 0f, 0f, 1f, 1f);
		Set(buffers, "cbShadow", shadow, "cShadowMapSize", ShadowPass.MapSize, ShadowPass.MapSize);
		// cCloudShadows (x scale, y speed, z density, w intensity) and cInvertCloudShadows
		// (constants_shadow.fxh:28-30) from the ambient document. functions_shadow.fxh:174-184:
		//   cloudShadow  = saturate(AbsPow(invert - saturate(lerp(1, noise, 2.75*density)), (2+invert)*intensity))
		//   inverseFac   = 1 + cloudShadow * (1 - invert) * (2 + intensity)
		// and functions_lighting_base.fxh:251/283 multiply the sun by inverseFac. Left at zero the
		// factor is exactly 3 (cloudShadow evaluates to 1 at exp 0), which tripled the sun on every
		// shipped-effect prop draw. cCloudTex (t9) is not bound, so noise reads 0; with the shipped
		// density (1.025) the lerp saturates to 0 and the factor is 1, the neutral value the term is
		// meant to return where no cloud darkens the scene.
		Vector4 cloudShadows = _terrain?.CloudShadowParams ?? Vector4.Zero;
		float cloudInvert = _terrain?.InvertCloudShadows ?? 0f;
		// Diagnostic: reproduce the block the viewer wrote before the fields were read, so one run can
		// show what the missing constants did. Not a rendering option; it prints that it is active.
		if (!_cloudShadowDiagnosticLogged)
		{
			_cloudShadowDiagnosticLogged = true;
			if (CloudShadowDiagnosticOff)
			{
				Console.WriteLine(
					"debug    ISLAND_CLOUD_SHADOW_OFF=1: cbShadow cCloudShadows/cInvertCloudShadows are forced to 0, which is the state before the ambient document's " +
					"<CloudShadowParams>/<InvertCloudShadows> were read; functions_shadow.fxh:184 then multiplies the sun on every shipped-effect prop draw by 3");
			}
		}
		if (CloudShadowDiagnosticOff)
		{
			cloudShadows = Vector4.Zero;
			cloudInvert = 0f;
		}
		Set(buffers, "cbShadow", shadow, "cCloudShadows", cloudShadows.X, cloudShadows.Y, cloudShadows.Z, cloudShadows.W);
		Set(buffers, "cbShadow", shadow, "cInvertCloudShadows", cloudInvert);
		// cCloudShadowsDeltas is the CPU-animated scroll of the cloud lookups (ENGINE-SHADOWS.md 6.3).
		// It only offsets the cCloudTex sample, and that texture is unbound, so it cannot change a
		// pixel; the block stays zero and the unbound texture is reported once in the boot log.
		Set(buffers, "cbShadow", shadow, "cCloudShadowsDeltas", 0f, 0f, 0f, 0f);
	}

	/// <summary>
	/// cbPerFrame <c>cWindDirection</c>, <c>cWindStrength</c> and <c>cAccumulatedWind</c>
	/// (constants.fxh:107-110). These are exactly the terms <c>ComputeWind</c> reads:
	/// <c>localWindDirection = normalize(cWindDirection + jitter)</c>, the gust
	/// <c>cWindStrength + ... * 4</c>, the swing (amplitude <c>max(0.5, windStrength)</c>) and the lean
	/// (functions.fxh:739-756). With the block at zero the gust and the lean vanish and the swing drops
	/// to its 0.5 floor, so only the trunk deflection from the instance scale remained.
	///
	/// <para>
	/// Direction and strength come from <see cref="AmbientSettings.ResolveWind"/>, i.e. the ambient
	/// document's <c>&lt;WindDirection&gt;</c>/<c>&lt;WindStrength&gt;</c> or its labelled neutral;
	/// the accumulation is the shipped integral (constants.fxh:108) at the scene clock. The three
	/// offsets are the reflected layout of the compiled effect, so a variant that does not declare one
	/// of them is reported instead of silently dropping it.
	/// </para>
	/// </summary>
	private void WriteShippedWind(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, Span<byte> perFrame, float seconds)
	{
		Vector2 direction = _terrain?.WindDirection ?? OceanFftConstants.ViewerWindDirection;
		float strength = _terrain?.WindStrength ?? 0f;
		Vector2 accumulated = AmbientSettings.AccumulatedWind(direction, strength, seconds);
		Set(buffers, "cbPerFrame", perFrame, "cWindDirection", direction.X, direction.Y);
		Set(buffers, "cbPerFrame", perFrame, "cWindStrength", strength);
		Set(buffers, "cbPerFrame", perFrame, "cAccumulatedWind", accumulated.X, accumulated.Y);
		if (_shippedWindReported)
		{
			return;
		}
		_shippedWindReported = true;
		string[] names = ["cWindDirection", "cWindStrength", "cAccumulatedWind"];
		List<string> absent = [];
		foreach (string name in names)
		{
			if (!HasVariable(buffers, "cbPerFrame", name))
			{
				absent.Add(name);
			}
		}
		string source = _terrain?.AmbientPath ?? "the ambient document";
		if (absent.Count > 0)
		{
			Log.NotFound("NF-SHIPPED-WIND", "shipped.wind",
				$"shipped plants: the compiled prop_plant cbPerFrame does not declare {string.Join(", ", absent)}, so ComputeWind reads 0 for it (functions.fxh:739-756) and that term of the sway is absent");
			return;
		}
		string directionSource = _terrain?.WindDirectionShipped == true
			? $"{source} <WindDirection>"
			: "the labelled neutral unit vector (the document carries no <WindDirection>, see the wind omission line)";
		string strengthSource = _terrain?.WindStrengthShipped == true
			? $"{source} <WindStrength>"
			: "0, because the document carries no <WindStrength> (see the wind omission line)";
		Log.Info("shipped.wind",
			$"shipped plants: cbPerFrame cWindDirection ({direction.X:0.####}, {direction.Y:0.####})  cWindStrength {strength:0.####}  cAccumulatedWind ({accumulated.X:0.###}, {accumulated.Y:0.###}) at cTimer {seconds:0.###} s " +
			$"(= direction x strength x t, constants.fxh:108) - direction from {directionSource}, strength from {strengthSource}, so ComputeWind's gust, swing and lean all run (functions.fxh:739-761)");
	}

	private bool HasVariable(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, string buffer, string name) =>
		buffers.TryGetValue(buffer, out DxbcShader.ConstantBuffer? layout) && layout.Variables?.Any(item => item.Name == name) == true;

	/// <summary>
	/// The one element of <c>cShadowInformation</c>. <c>GetCascadedShadowTexCoord</c> compares
	/// <c>LinearStep(DepthRange, dot(DepthTransform, p)) - 0.0004 * cbrt(avgLength)</c> with the map (functions_shadow.fxh:303-314).
	/// This map stores the ortho depth, so range (0,1) with the ortho row is that depth, and the w offset converts the
	/// shader's bias into the bias <see cref="ShadowProjection.DepthBias"/> gives for this depth scale.
	/// </summary>
	private void WriteShippedShadowInformation(Span<float> element)
	{
		element.Clear();
		if (_shadowProjection is not { } shadow)
		{
			return;
		}
		Matrix4x4 m = Matrix4x4.Transpose(shadow.LightViewProjection);
		float avgLength = ((shadow.MaxLightSpace.X - shadow.MinLightSpace.X) + (shadow.MaxLightSpace.Y - shadow.MinLightSpace.Y)) * 0.5f;
		float shaderBias = ShadowPass.DepthBiasCoefficient * MathF.Pow(MathF.Abs(avgLength), 1f / 3f);
		float[] matrix = [m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44];
		matrix.CopyTo(element);
		element[16] = m.M31;
		element[17] = m.M32;
		element[18] = m.M33;
		element[19] = m.M34 + shaderBias - shadow.DepthBias;
		element[20] = shadow.MinLightSpace.X;
		element[21] = shadow.MinLightSpace.Y;
		element[22] = shadow.MinLightSpace.Z;
		element[23] = shadow.MaxLightSpace.X;
		element[24] = shadow.MaxLightSpace.Y;
		element[25] = shadow.MaxLightSpace.Z;
		element[26] = 0f;
		element[27] = 1f;
		element[28] = float.MaxValue;
	}

	private void Set(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, string buffer, Span<byte> target, string name, params ReadOnlySpan<float> values)
	{
		if (buffers.TryGetValue(buffer, out DxbcShader.ConstantBuffer? layout) && layout.Variables?.FirstOrDefault(item => item.Name == name) is { } variable)
		{
			SetFloats(target, variable.Offset, values);
			return;
		}
		// Never a silent no-op (ENGINEERING-STANDARDS "no silent fallback"): a constant the viewer computes but the
		// layout it writes through does not hold never reaches a shader. Printed once per buffer/name.
		ReportUnwrittenConstant(buffers, buffer, name);
	}

	private static readonly HashSet<string> UnwrittenConstants = new(StringComparer.Ordinal);

	private static void ReportUnwrittenConstant(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, string buffer, string name)
	{
		lock (UnwrittenConstants)
		{
			if (!UnwrittenConstants.Add(buffer + "." + name))
			{
				return;
			}
		}
		string reason = buffers.TryGetValue(buffer, out DxbcShader.ConstantBuffer? layout)
			? $"the reflected {buffer} layout ({layout.Variables?.Count ?? 0} variable(s)) has no '{name}'"
			: $"the layout has no buffer '{buffer}' (it holds {string.Join(", ", buffers.Keys.Order(StringComparer.Ordinal))})";
		Log.NotFound("NF-SHIPPED-CONSTANT", "shipped.constant." + buffer + "." + name, $"shipped constants: {buffer}.{name} is computed but NOT written - {reason}; every shipped pass reading it sees 0");
	}

	private void SetMatrix(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, string buffer, Span<byte> target, string name, Matrix4x4 matrix)
	{
		// The shaders use mul(vector, matrix) with column-major storage (defines.fxh:321), so a row-vector matrix goes in transposed.
		Matrix4x4 t = Matrix4x4.Transpose(matrix);
		Set(buffers, buffer, target, name, t.M11, t.M12, t.M13, t.M14, t.M21, t.M22, t.M23, t.M24, t.M31, t.M32, t.M33, t.M34, t.M41, t.M42, t.M43, t.M44);
	}

	/// <summary>Queues one instance for the shipped pass; returns false when this mesh is not on it.</summary>
	private bool QueueShippedPlant(PropGpuMesh mesh, IslandPropInstance instance, int level, bool fading, float alpha)
	{
		if (mesh.Shipped == null || mesh.Shipped.VertexBuffers[level] == null)
		{
			return false;
		}
		// --debug-veg needs a branch inside the pixel shader, which a compiled .fxo cannot carry, so the
		// diagnostic draws the Plant on the viewer's shader instead. Printed once by VegDiag.Set.
		if (VegDiag.NeedsShaderBranch)
		{
			return false;
		}
		ShippedDraw key = new(mesh, level, fading);
		if (!_shippedBatches.TryGetValue(key, out List<Vector4[]>? list))
		{
			list = [];
			_shippedBatches[key] = list;
		}
		int flags = PropFlagNoVisibilityCheck | (instance.AdaptTerrainHeight && _propHeightBound ? PropFlagAdaptTerrainHeight : 0) | (mesh.Shipped.IsTree ? PropFlagIsTree : 0);
		byte Channel(float value) => (byte)Math.Clamp((int)MathF.Round(value * 127.5f), 0, 255);
		if (ShippedDiag("neutral")) { instance = instance with { Color = new Vector4(1f, 1f, 1f, instance.Color.W) }; }
		else if (mesh.Shipped.Palette.Count > 0 && instance.Color.X == 1f && instance.Color.Y == 1f && instance.Color.Z == 1f)
		{
			// Placed vegetation carries no colour in the document; the engine fills the instance colour
			// from the prop's authored <Colors> palette. The pick is a viewer rule (see PaletteColor).
			uint paletteHash = 2166136261u;
			paletteHash = (paletteHash ^ BitConverter.SingleToUInt32Bits(instance.Position.X)) * 16777619u;
			paletteHash = (paletteHash ^ BitConverter.SingleToUInt32Bits(instance.Position.Y)) * 16777619u;
			paletteHash = (paletteHash ^ BitConverter.SingleToUInt32Bits(instance.Position.Z)) * 16777619u;
			Vector3 chosen = mesh.Shipped.Palette[(int)(paletteHash % (uint)mesh.Shipped.Palette.Count)];
			instance = instance with { Color = new Vector4(chosen.X, chosen.Y, chosen.Z, instance.Color.W) };
		}
		if (_shippedColorSamples++ < 6) { Console.WriteLine($"shipped  instance colour sample {instance.Color}"); }
		byte alphaByte = (byte)Math.Clamp((int)MathF.Round((fading ? alpha : instance.Color.W) * 255f), 0, 255);
		uint color = ((uint)alphaByte << 24) | ((uint)Channel(instance.Color.X) << 16) | ((uint)Channel(instance.Color.Y) << 8) | Channel(instance.Color.Z);
		list.Add([
			new Vector4(instance.Position.X, instance.Position.Y, instance.Position.Z, 0f),
			new Vector4(instance.Rotation.X, instance.Rotation.Y, instance.Rotation.Z, instance.Rotation.W),
			new Vector4(instance.Scale.X, instance.Scale.Y, instance.Scale.Z, BitConverter.Int32BitsToSingle(flags)),
			new Vector4(BitConverter.UInt32BitsToSingle(color), 0f, 0f, 0f),
		]);
		return true;
	}

	/// <summary>Writes this frame's constants and instance data, then records every queued batch.</summary>
	private void DrawShippedPlants(Matrix4x4 viewProjection, float aspect)
	{
		if (_shippedBatches.Count == 0 || _shippedHeap == null)
		{
			return;
		}
		if (!_shippedGlobalsWritten)
		{
			WriteShippedGlobals();
		}
		WriteShippedFrameOnce(aspect, viewProjection);

		List<(ShippedDraw Key, ulong Address, uint Count)> draws = [];
		int frameOffset = (int)_frameIndex * _shippedInstanceBytesPerFrame;
		Span<byte> instances = _shippedInstanceBuffer!.Map<byte>(0, _shippedInstanceBytesPerFrame * FrameCount);
		int cursor = 0;
		foreach ((ShippedDraw key, List<Vector4[]> list) in _shippedBatches)
		{
			for (int start = 0; start < list.Count; start += ShippedInstancesPerBatch)
			{
				int count = Math.Min(ShippedInstancesPerBatch, list.Count - start);
				int at = (cursor + 255) & ~255;
				for (int i = 0; i < count; i++)
				{
					System.Runtime.InteropServices.MemoryMarshal.AsBytes(list[start + i].AsSpan()).CopyTo(instances[(frameOffset + at + (i * ShippedInstanceBytes))..]);
				}
				draws.Add((key, _shippedInstanceBuffer.GPUVirtualAddress + (ulong)(frameOffset + at), (uint)count));
				cursor = at + (count * ShippedInstanceBytes);
			}
		}
		_shippedInstanceBuffer.Unmap(0, null);
		_shippedBatches.Clear();

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _shippedHeap.GetGPUDescriptorHandleForHeapStart();
		_commandList.SetDescriptorHeaps(_shippedHeap);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		ulong contextAddress = _shippedFrameConstants!.GPUVirtualAddress + (ulong)((_frameIndex * _shippedFrameBytes) + 2816);
		ShippedPlantVariant? boundVariant = null;
		ID3D12PipelineState? boundPipeline = null;
		foreach ((ShippedDraw key, ulong address, uint count) in draws)
		{
			ShippedPlantMesh shipped = key.Mesh.Shipped!;
			if (!ReferenceEquals(boundVariant, shipped.Variant))
			{
				boundVariant = shipped.Variant;
				_commandList.SetGraphicsRootSignature(boundVariant.Root);
				_commandList.SetGraphicsRootDescriptorTable(boundVariant.GlobalTable, Offset(heap, increment, (int)_frameIndex * ShippedGlobalSlots));
				_commandList.SetGraphicsRootConstantBufferView(boundVariant.PerContext, contextAddress);
				foreach (uint rootSrv in boundVariant.RootSrvs)
				{
					_commandList.SetGraphicsRootShaderResourceView(rootSrv, _emptyLightClusters!.GPUVirtualAddress);
				}
				if (boundVariant.VertexTable >= 0)
				{
					_commandList.SetGraphicsRootDescriptorTable((uint)boundVariant.VertexTable, Offset(heap, increment, ShippedGlobalSlots * FrameCount));
				}
			}
			ID3D12PipelineState pipeline = key.Fade ? boundVariant.Fade : boundVariant.Opaque;
			if (!ReferenceEquals(boundPipeline, pipeline))
			{
				boundPipeline = pipeline;
				_commandList.SetPipelineState(pipeline);
			}
			_commandList.SetGraphicsRootDescriptorTable(boundVariant.MaterialTable, Offset(heap, increment, shipped.MaterialSlot));
			_commandList.SetGraphicsRootConstantBufferView(boundVariant.Instances, address);
			ID3D12Resource vertices = shipped.VertexBuffers[key.Level]!;
			_commandList.IASetVertexBuffers(0, new VertexBufferView(vertices.GPUVirtualAddress, (uint)vertices.Description.Width, shipped.Stride));
			PropLevelBuffers? level = key.Level == 0 ? null : key.Mesh.Levels?[key.Level];
			ID3D12Resource indexBuffer = level?.IndexBuffer ?? key.Mesh.IndexBuffer;
			uint indexCount = level?.IndexCount ?? key.Mesh.IndexCount;
			_commandList.IASetIndexBuffer(indexBuffer.GPUVirtualAddress, indexCount * 4, Format.R32_UInt);
			FrameStats.CountIndexedDraw(indexCount, count);
			_commandList.DrawIndexedInstanced(indexCount, count, 0, 0, 0);
		}
	}
}
