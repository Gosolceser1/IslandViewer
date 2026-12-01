using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// Real terrain albedo, built only from shipped data:
/// <list type="bullet">
/// <item><c>rd3d.data</c> <c>Terrain/MaterialIDs2</c> (six 5-bit ids per block) and
///   <c>Terrain/MaterialAlphas2</c> (six 5-bit weights per texel) give the material blend at every
///   terrain texel;</item>
/// <item><c>Terrain/MaterialSetFileName</c> resolves the material set, each material names a
///   <c>DiffuseFileName</c> <c>.psd</c>, and the shipped texture is <c>&lt;stem&gt;_0.dds</c>;</item>
/// <item>the 1024-square DX12 albedo bake samples each material's diffuse at its authored repetition;
///   average diffuse colours are retained only for the vertex-colour/software fallback;</item>
/// <item><c>rd3d.data</c> <c>Terrain/GritMap2</c> — decoded by <see cref="TerrainGritMap"/> — supplies
///   the grit (<c>.r</c>) and cliff (<c>.g</c>) <i>coverage</i> masks the surface shader blends the
///   set's <c>GritDiffuseTexture</c> / <c>CliffDiffuseTexture</c> through.</item>
/// </list>
///
/// <para>
/// What this is <b>not</b>: the engine samples the diffuse textures per pixel through the terrain
/// shader, with per-material UV scaling and the height/normal/spec slots. This class collapses each
/// material to one average colour only for the vertex-colour/software fallback. The DX12 atlas is a
/// CPU-side XZ composite, not the engine's triplanar GPU splat bake. Those bake-stage differences are
/// reported as <c>RenderOmission</c>.
/// </para>
///
/// <para>
/// A texel whose six weights are all zero, or whose ids resolve to no decoded diffuse, returns
/// <c>null</c> so the caller can fall back rather than substitute a colour.
/// </para>
/// </summary>
public sealed partial class TerrainMaterialColors
{
	/// <summary>The material document slot that names the diffuse texture.</summary>
	public const string DiffuseSlot = "DiffuseFileName";

	/// <summary>
	/// Which level of the shipped texture-pool ladder to load: 0 = the finest file (for
	/// <c>d_grass_08_diff</c> that is 2048²), 4 = the 128² file. The ladder is the shipped set
	/// <c>&lt;stem&gt;_0.dds .. &lt;stem&gt;_4.dds</c> that <see cref="IslandSceneLoader.ReadTextures"/>
	/// collects; a chain shorter than the requested level uses its last entry, the nearest finer
	/// level. <see cref="TextureQuality.Apply"/> sets this from the Texture Quality tier.
	/// </summary>
	public static int TextureLevel { get; set; }

	private static string Level(IslandTextureMipChain chain)
	{
		return chain.Files[Math.Clamp(TextureLevel, 0, chain.Files.Count - 1)];
	}

	/// <summary>One material map: the decoded surface, or why it could not be decoded.</summary>
	private readonly record struct MapDecode(DdsImage? Image, string Error, bool UsedGpu);

	/// <summary>Reads and decodes one material map through the path-keyed cache.</summary>
	private static MapDecode DecodeMaterialMap(string path, IGameDataSource source)
	{
		if (!source.TryFind(path, out _))
		{
			return new MapDecode(null, "not in the index", false);
		}
		byte[] bytes = source.Read(path);
		DdsImage? image = TextureDecodeCache.Decode(path, bytes, out string error, out bool usedGpu);
		return new MapDecode(image, error, usedGpu);
	}

	/// <summary>
	/// Decodes every diffuse/normal/specular/height map the set names, once each, on all cores. The
	/// same surface named by several materials is decoded once because the cache is keyed by path.
	/// </summary>
	private static Dictionary<string, MapDecode> PrefetchMaterialMaps(IslandMaterialSet set, IGameDataSource source)
	{
		HashSet<string> paths = new(StringComparer.Ordinal);
		void Want(IslandMaterial material, string slot)
		{
			if (material.Textures.FirstOrDefault(t => string.Equals(t.Slot, slot, StringComparison.Ordinal)) is not { Files.Count: > 0 } chain)
			{
				return;
			}
			string path = Level(chain);
			if (source.TryFind(path, out _))
			{
				lock (paths)
				{
					paths.Add(path);
				}
			}
		}
		foreach (IslandMaterial material in set.Materials)
		{
			if (material.TerrainFile == null)
			{
				continue;
			}
			Want(material, DiffuseSlot);
			Want(material, NormalSlot);
			Want(material, SpecSlot);
			Want(material, HeightSlot);
		}
		// A concurrent map, because the decode of two materials that name the same surface races.
		System.Collections.Concurrent.ConcurrentDictionary<string, MapDecode> decoded = new(StringComparer.Ordinal);
		string[] work = [.. paths];
		System.Threading.Tasks.Parallel.For(0, work.Length, index => decoded[work[index]] = DecodeMaterialMap(work[index], source));
		return new Dictionary<string, MapDecode>(decoded, StringComparer.Ordinal);
	}

	/// <summary>
	/// The per-material normal map that <c>SampleTextures</c> reads as <c>cNormalTexture</c>
	/// (<c>terrain_baking.fx:104-108</c>). It is sampled with the same <c>texCoord</c> and bias as
	/// the diffuse (<c>:327</c>), so it shares the material's <c>Repetition</c>.
	/// </summary>
	public const string NormalSlot = "NormalFileName";

	/// <summary>
	/// The per-material specular map that <c>SampleTextures</c> reads as <c>cSpecTexture</c>
	/// (<c>GroundBake.hlsl:47,166-168</c>). The shipped bake writes its red channel into the
	/// gloss target (<c>output.GlossHeight = float4(gloss.r, height, 0, finalAlpha)</c>, :260), so
	/// the terrain surface gets its roughness from this map, not from a viewer constant.
	/// </summary>
	public const string SpecSlot = "SpecFileName";

	/// <summary>
	/// The per-material height map <c>SampleTextures</c> reads as <c>cHeightTexture</c>
	/// (<c>terrain_baking.fx:57,94-96</c>), same texCoord and bias as the diffuse.
	/// </summary>
	public const string HeightSlot = "HeightFileName";

	/// <summary>
	/// Viewer sampling budget, not an engine value: the fallback mean below never needs more than
	/// 65,536 texels. The engine itself samples the texture per texel (terrain_baking.fx:317-320)
	/// and never averages.
	/// </summary>
	private const int MaxSamplesPerTexture = 1 << 16;

	private readonly Dictionary<int, Vector3> _colors = new();
	private readonly Dictionary<int, MaterialSurface> _surfaces = new();
	/// <summary>Descriptor-order ids of the materials the set draws in its <b>first</b> splat loop (<c>GritEnabled == 0</c>).</summary>
	private readonly List<int> _orderNoGrit = new();
	/// <summary>Descriptor-order ids of the materials the set draws in its <b>second</b> splat loop (<c>GritEnabled == 1</c>).</summary>
	private readonly List<int> _orderGrit = new();
	private readonly TerrainMaterialMap _map;
	private readonly float _unitScale;
	private readonly int _gridWidth;
	private readonly int _gridHeight;

	private TerrainMaterialColors(TerrainMaterialMap map, float unitScale, int gridWidth, int gridHeight)
	{
		_map = map;
		_unitScale = unitScale;
		_gridWidth = gridWidth;
		_gridHeight = gridHeight;
	}

	/// <summary>Material id to the average diffuse colour (8-bit sRGB channels, 0..1).</summary>
	public IReadOnlyDictionary<int, Vector3> Colors => _colors;

	public TerrainMaterialMap Map => _map;

	/// <summary>
	/// The decoded per-material splat inputs, keyed by the shipped <c>&lt;ID&gt;</c>. The renderer
	/// samples these per pixel (terrain_baking.fx <c>SampleTextures</c>) instead of compositing a
	/// whole-island CPU atlas, which is what the game does per node.
	/// </summary>
	public IReadOnlyDictionary<int, MaterialSurface> Surfaces => _surfaces;

	/// <summary>
	/// The material ids in the order the engine draws their splats: every <c>GritEnabled=0</c>
	/// material first, then every <c>GritEnabled=1</c> material (the two descriptor walks at
	/// <c>0x141de6f50</c> and <c>0x141de70be</c>). The bake is a sequential "over", so this order
	/// decides the composite; the renderer uses it to sort the six material-map slots per pixel.
	/// </summary>
	public IReadOnlyList<int> SplatOrder { get; private set; } = Array.Empty<int>();

	public string SetPath { get; private init; } = "";

	/// <summary>The resolved material set (id -> FileName / ObjectFileName / textures), for the inspector.</summary>
	public IslandMaterialSet? Set { get; private init; }

	/// <summary>World units per terrain grid unit and the grid size (material map spans GridWidth x GridHeight units).</summary>
	public float UnitScale => _unitScale;
	public int GridWidth => _gridWidth;
	public int GridHeight => _gridHeight;

	/// <summary>
	/// The set's <c>&lt;ShaderType&gt;</c>: the value the engine uses to index the terrain effect table
	/// at <c>0x1451f56f0</c> (<c>0 == terrain</c>, <c>1 == terrain_arctic</c>,
	/// <c>2 == terrain_africa</c>; <c>ANNO1800-SHIPPED-TERRAIN-EFFECT.md</c> "Which effect an island
	/// uses"). Null when the document does not carry the field — the engine's value for an absent field
	/// was not recovered, so the caller reports it instead of assuming a variant.
	/// </summary>
	public int? ShaderType { get; private init; }

	/// <summary>Slope-driven cliff layer: the set's CliffDiffuseTexture plus its tiling/sharpness/slope.</summary>
	public SlopeLayer? Cliff { get; private init; }

	/// <summary>
	/// The set's <c>CliffNormalTexture</c> — the rock normal map the shipped surface applies to the
	/// same texels the cliff layer covers (<c>data/shaders/include/terrain.fxh:1098-1167</c>). Null
	/// when the set declares none or the shipped <c>&lt;stem&gt;_0.dds</c> is missing; the cliff
	/// normal blend is then not drawn and that is reported as a <c>RenderOmission</c>.
	/// </summary>
	public SlopeLayer? CliffNormal { get; private init; }

	/// <summary>
	/// Whether the set declares a non-empty <c>CliffNormalTexture</c>, independent of whether the data
	/// source actually holds the texture. The two cases are different failures and are reported apart.
	/// </summary>
	public bool CliffNormalDeclared { get; private init; }

	/// <summary>
	/// Flat-ground grit layer: the set's <c>GritDiffuseTexture</c> plus its
	/// <c>GritTiling</c>/<c>GritAlphaSharpness</c>/<c>GritSlope</c>. Null when the set declares none.
	/// </summary>
	public SlopeLayer? Grit { get; private init; }

	/// <summary>
	/// The island's <c>GritMap2</c> coverage raster (grit <c>.r</c> / cliff <c>.g</c>). Null when the
	/// raster is not reachable or not decodable — in that case the grit/cliff layer is not drawn at
	/// all, because the slope factor alone would paint every steep texel with the layer texture.
	/// </summary>
	public TerrainGritMap? Coverage { get; private init; }

	/// <summary>
	/// The set's <c>SubSurfaceTexture</c> — the arctic ice look <c>AddArcticTerrainIceEffect</c>
	/// samples (<c>functions_terrain.fxh:684-714</c>; called at <c>terrain.fxh:1318</c> for the
	/// surface and <c>prop_terrain.fx:559</c> for props, both under <c>ENABLE_ARCTIC_SHADING</c>).
	/// Null when the set declares none, the <c>_0.dds</c> is missing, or <c>SubSurfaceTiling</c> is
	/// absent. Loaded here; the blend itself is not bound yet (see the printed omission).
	/// </summary>
	public SubSurfaceLayer? SubSurface { get; private init; }

	/// <summary>Materials the set declares.</summary>
	public int DeclaredMaterials { get; private init; }

	/// <summary>Materials whose diffuse <c>_0.dds</c> was found and decoded.</summary>
	public int DecodedMaterials { get; private set; }

	/// <summary>Materials whose <c>NormalFileName</c> map was found and decoded.</summary>
	public int DecodedNormals { get; private set; }

	/// <summary>Materials whose <c>HeightFileName</c> map was found and decoded.</summary>
	public int DecodedHeights { get; private set; }

	/// <summary>
	/// Materials the set marks <c>GritEnabled=1</c>. The engine draws those in a second splat loop
	/// (<c>0x141de70be CMP byte ptr [RBX+0xf0],0x1</c>, docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md §1.2) whose
	/// coverage is additionally masked by <c>GetGritCoverage</c>.
	/// </summary>
	public int GritEnabledMaterials { get; private set; }

	/// <summary>Every <c>(ID, GritDirection, GritSlopeThreshold)</c> the set marks <c>GritEnabled=1</c>.</summary>
	public IReadOnlyList<(int Id, float Direction, float Threshold)> GritMaterials { get; private set; } = Array.Empty<(int, float, float)>();

	/// <summary>Decoded terrain diffuse maps with shipped Repetition/AlphaSharpness bake parameters.</summary>
	public int TexturedMaterials => _surfaces.Count;

	public bool HasData => _colors.Count > 0 && _map.Width > 0 && _map.Height > 0 && _unitScale > 0f && _gridWidth > 0 && _gridHeight > 0;

	/// <summary>Samples that returned null because all six weights were zero.</summary>
	public int ZeroWeightSamples { get; private set; }

	/// <summary>Samples that had weight but none of the ids resolved to a decoded diffuse.</summary>
	public int MissingColorSamples { get; private set; }

	/// <summary>
	/// Prints the material-map dimensions and the share of non-zero id blocks and alpha texels.
	/// </summary>
	private static void ReportMapStatistics(TerrainMaterialMap map, int gridWidth, int gridHeight, float unitScale)
	{
		Console.WriteLine($"material map  {map.Width}x{map.Height}  block {map.MaterialIdBlockSize}  ids {map.PackedMaterialIds.Length}/{map.ExpectedPackedMaterialIdCount}  alphas {map.PackedMaterialAlphas.Length}/{map.ExpectedPackedAlphaCount}  grid {gridWidth}x{gridHeight}  unit {unitScale.ToString("0.####", CultureInfo.InvariantCulture)}");
		int nonZeroAlphas = 0;
		foreach (uint word in map.PackedMaterialAlphas)
		{
			if (word != 0)
			{
				nonZeroAlphas++;
			}
		}
		int nonZeroIds = 0;
		foreach (uint word in map.PackedMaterialIds)
		{
			if (word != 0)
			{
				nonZeroIds++;
			}
		}
		Console.WriteLine($"material map  non-zero id blocks {nonZeroIds}/{map.PackedMaterialIds.Length}  non-zero alpha texels {nonZeroAlphas}/{map.PackedMaterialAlphas.Length}");
	}

	/// <summary>
	/// Selects the materials that declare GritEnabled=1 and print the two per-material grit lines:
	/// a GritEnabled material without its direction or threshold is reported NOT FOUND and left out,
	/// because GetGritCoverage cannot be evaluated for it.
	/// </summary>
	private static List<(int Id, float Direction, float Threshold)> SelectGritMaterials(Dictionary<int, MaterialParameters> parameters, IslandMaterialSet set)
	{
		List<(int Id, float Direction, float Threshold)> gritMaterials = new();
		foreach (KeyValuePair<int, MaterialParameters> entry in parameters.OrderBy(pair => pair.Key))
		{
			if (!entry.Value.GritEnabled)
			{
				continue;
			}
			if (entry.Value.GritDirection is not { } direction || entry.Value.GritSlopeThreshold is not { } threshold)
			{
				Console.WriteLine($"NOT FOUND  material {entry.Key}: GritEnabled=1 but {(entry.Value.GritDirection is null ? "GritDirection" : "GritSlopeThreshold")} is not in the document; GetGritCoverage cannot be evaluated for it and it is drawn without a grit mask");
				continue;
			}
			gritMaterials.Add((entry.Key, direction, threshold));
		}
		Console.WriteLine($"grit      per-material: {gritMaterials.Count}/{set.Materials.Count} material(s) declare GritEnabled=1 with both GritDirection and GritSlopeThreshold  {(gritMaterials.Count == 0 ? "" : "ids " + string.Join(", ", gritMaterials.Select(m => m.Id)))}");
		foreach ((int id, float direction, float threshold) in gritMaterials)
		{
			Console.WriteLine($"grit      material {id,2}: GritDirection {direction.ToString("0.###", CultureInfo.InvariantCulture)}  GritSlopeThreshold {threshold.ToString("0.###", CultureInfo.InvariantCulture)}  -> its splat alpha *= pow(saturate(1 - saturate(|GritDirection - N.y|) + GritSlopeThreshold), 16)");
		}
		return gritMaterials;
	}

	/// <summary>
	/// Loads the four set-level surface layers the terrain shaders sample. The evaluation order is
	/// the same as the inline calls had: Cliff, Grit, cliff normal, sub-surface.
	/// </summary>
	private static (SlopeLayer? Cliff, SlopeLayer? Grit, SlopeLayer? CliffNormal, SubSurfaceLayer? SubSurface) LoadSurfaceLayers(IGameDataSource source, string setText)
	{
		return (
			LoadSlopeLayer(source, setText, "Cliff"),
			LoadSlopeLayer(source, setText, "Grit"),
			LoadCliffNormalLayer(source, setText),
			LoadSubSurfaceLayer(source, setText));
	}

	/// <summary>
	/// Loads and prints the grit/cliff coverage map and the slush map. A missing one is printed as
	/// NOT FOUND and left null; nothing is substituted.
	/// </summary>
	private static (TerrainGritMap? Coverage, TerrainGritMap? Slush) LoadCoverageMaps(
		IGameDataSource source,
		GameProfile profile,
		GameIsland island,
		float islandWorldX,
		float islandWorldZ)
	{
		TerrainGritMap? coverage = TerrainGritMap.Load(source, profile, island.BundlePath, islandWorldX, islandWorldZ, out string coverageStatus);
		if (coverage == null)
		{
			Console.WriteLine($"NOT FOUND  grit/cliff coverage map: {coverageStatus}");
		}
		else
		{
			Console.WriteLine($"coverage grit/cliff {coverage.Width}x{coverage.Height} from {coverage.BlocksX}x{coverage.BlocksY} BC5 block(s) in {coverageStatus}  grit {coverage.GritCovered:P1} of texel(s) non-zero  cliff {coverage.CliffCovered:P1}  uv = worldXZ / ({islandWorldX:0.###}, {islandWorldZ:0.###}) mirror-sampled");
		}

		TerrainGritMap? slush = TerrainGritMap.LoadSlush(source, profile, island.BundlePath, islandWorldX, islandWorldZ, out string slushStatus);
		Console.WriteLine(slush != null
			? $"slush    coverage {slush.Width}x{slush.Height} from {slush.Width / 4}x{slush.Height / 4} BC4 block(s) in {slushStatus}  {slush.GritCovered:P1} of texel(s) non-zero  (Terrain/SlushMap read; no shader consumes it: BlendTerrainSlush has no call site)"
			: $"NOT FOUND  slush coverage (Terrain/SlushMap): {slushStatus}");
		return (coverage, slush);
	}

	public static TerrainMaterialColors? Load(GameIsland island, IGameDataSource source, GameProfile profile)
	{
		TerrainMaterialMap map;
		IslandMaterialSet set;
		float unitScale;
		int gridWidth;
		int gridHeight;
		try
		{
			(map, set, unitScale, gridWidth, gridHeight) = IslandSceneLoader.LoadTerrainMaterials(profile, source, island.BundlePath);
		}
		catch (Exception ex)
		{
			Console.WriteLine($"NOT FOUND  terrain material map: {ex.Message}");
			return null;
		}

		ReportMapStatistics(map, gridWidth, gridHeight, unitScale);
		if (set.Path == null)
		{
			Console.WriteLine($"NOT FOUND  material set '{set.Name ?? "(none)"}' ({set.Source})");
			return null;
		}
		Console.WriteLine($"material set  {set.Path}  {set.Materials.Count} material(s)  ({set.Source})");
		string setText = Encoding.UTF8.GetString(source.Read(set.Path));
		Dictionary<int, MaterialParameters> parameters = ParseMaterialParameters(setText);
		(SlopeLayer? cliff, SlopeLayer? grit, SlopeLayer? cliffNormal, SubSurfaceLayer? subSurface) = LoadSurfaceLayers(source, setText);
		float islandWorldX = gridWidth * unitScale;
		float islandWorldZ = gridHeight * unitScale;
		(TerrainGritMap? coverage, TerrainGritMap? slush) = LoadCoverageMaps(source, profile, island, islandWorldX, islandWorldZ);
		int terrainMaterials = set.Materials.Count(material => material.TerrainFile != null);
		int objectOnly = set.Materials.Count - terrainMaterials;
		int? shaderType = int.TryParse(Leaf(setText, "ShaderType"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int shaderTypeValue)
			? shaderTypeValue
			: null;
		TerrainMaterialColors result = new(map, unitScale, gridWidth, gridHeight)
		{
			SetPath = set.Path,
			Set = set,
			ShaderType = shaderType,
			Cliff = cliff,
			CliffNormal = cliffNormal,
			CliffNormalDeclared = !string.IsNullOrWhiteSpace(Leaf(setText, "CliffNormalTexture")),
			Grit = grit,
			Coverage = coverage,
			SubSurface = subSurface,
			DeclaredMaterials = terrainMaterials
		};
		// The set header's GritSlope/CliffSlope are the RUNTIME layer thresholds BlendTerrainGrit
		// applies (functions_terrain.fxh:387/:467) and are uploaded as cGritSlope/cCliffSlope. The
		// per-material GritSlopeThreshold below is a different field: it masks the material's own
		// splat in the bake (GetGritCoverage, functions_terrain_internal.fxh:183-190). Printing them
		// side by side keeps the two from being read as one number.
		Console.WriteLine($"grit      set header (runtime layers): GritSlope {Leaf(setText, "GritSlope") ?? "NOT FOUND"}  CliffSlope {Leaf(setText, "CliffSlope") ?? "NOT FOUND"}  -> cGritSlope / cCliffSlope, applied by BlendTerrainGrit");
		List<(int Id, float Direction, float Threshold)> gritMaterials = SelectGritMaterials(parameters, set);
		result.GritEnabledMaterials = gritMaterials.Count;
		result.GritMaterials = gritMaterials;
		int gritDisabled = parameters.Count(pair => !pair.Value.GritEnabled);
		Console.WriteLine($"grit      per-material: {gritDisabled}/{parameters.Count} parsed material(s) declare GritEnabled=0 and take no grit mask (the engine's first splat loop, 0x141de6f59); {parameters.Count - gritDisabled} take the second (0x141de70be)");
		ReportObjectFiles(source, set);
		List<string> unsupported = new();
		int gpuDecoded = 0;
		int decodedNormals = 0;
		int decodedHeights = 0;
		double arcticIceSum = 0;
		double arcticSnowSum = 0;
		long arcticIceTexels = 0;
		// Every material map is decoded up front, across all cores: the loop below decoded ~150
		// surfaces one after another, 1.9 s of the island load (stage terrain.materials). The maps a
		// set names are independent and the archive source is a memory-mapped positional read, so
		// decoding them concurrently changes nothing but the wall time. The loop still reads the
		// shipped bytes itself (it keeps them for the block-compressed upload path) and takes only
		// the decoded surface from here, so its order, prints and error text are unchanged.
		Dictionary<string, MapDecode> decodedMaps = PrefetchMaterialMaps(set, source);
		MapDecode Map(string mapPath) => decodedMaps.TryGetValue(mapPath, out MapDecode map)
			? map
			: DecodeMaterialMap(mapPath, source);
		// MaterialIDs2 stores the XML <ID>, compared directly by GetMaterialCoverage. The ID is
		// passed as cTrnBakeSplatData.x by BakeMaterialDiffuse (0x141de7470); it is not the XML-list
		// position. Keep a separate list below because the engine draws in descriptor/XML order.
		for (int materialIndex = 0; materialIndex < set.Materials.Count; materialIndex++)
		{
			IslandMaterial material = set.Materials[materialIndex];
			// A material set also carries object entries (ObjectFileName, no terrain FileName). Those
			// are not terrain layers and have no diffuse of their own, so reporting them as a missing
			// terrain material was wrong: on terra_01.xml that produced nine bogus NOT FOUND lines.
			if (material.TerrainFile == null)
			{
				continue;
			}
			IslandTextureMipChain? diffuse = material.Textures.FirstOrDefault(t => string.Equals(t.Slot, DiffuseSlot, StringComparison.Ordinal));
			if (diffuse == null || diffuse.Files.Count == 0)
			{
				Console.WriteLine($"NOT FOUND  material {material.Id}: no {DiffuseSlot} level 0");
				continue;
			}
			string path = Level(diffuse);
			if (!source.TryFind(path, out _))
			{
				Console.WriteLine($"NOT FOUND  material {material.Id}: {path}");
				continue;
			}
			byte[] bytes = source.Read(path);
			MapDecode diffuseMap = Map(path);
			DdsImage? image = diffuseMap.Image;
			string error = diffuseMap.Error;
			bool usedGpu = diffuseMap.UsedGpu;
			if (usedGpu && image != null)
			{
				gpuDecoded++;
			}
			if (image == null && !unsupported.Contains(error))
			{
				unsupported.Add(error);
			}
			if (image == null)
			{
				if (!error.StartsWith("unsupported format", StringComparison.Ordinal))
				{
					Console.WriteLine($"NOT FOUND  material {material.Id}: {path} ({error})");
				}
				continue;
			}
			Vector3? average = Average(image);
			if (average == null)
			{
				Console.WriteLine($"NOT FOUND  material {material.Id}: {path} has no texel");
				continue;
			}
			result._colors[material.Id] = average.Value;
			// The shipped bake also reads this material's normal map (cNormalTexture) and blends it
			// into the baked tangent-space normal (terrain_baking.fx:104-108,329-357,366-368).
			// Resolution uses the same <slot>FileName -> <stem>_<level>.dds rule as the diffuse; a missing
			// or undecodable map is left null and counted, never substituted.
			DdsImage? normalImage = null;
			byte[]? normalFile = null;
			if (material.Textures.FirstOrDefault(t => string.Equals(t.Slot, NormalSlot, StringComparison.Ordinal)) is { Files.Count: > 0 } normalChain
				&& source.TryFind(Level(normalChain), out _))
			{
				byte[] normalBytes = source.Read(Level(normalChain));
				normalFile = normalBytes;
				normalImage = Map(Level(normalChain)).Image;
			}
			if (normalImage != null)
			{
				decodedNormals++;
			}
			// The shipped bake also reads this material's specular map (cSpecTexture) and writes its
			// red channel into the gloss target (GroundBake.hlsl:47,156-190,260). Same resolution
			// rule as the diffuse; a missing map leaves gloss 0, which is what the shader's absent
			// cSpecTexture would sample.
			DdsImage? specImage = null;
			byte[]? specFile = null;
			if (material.Textures.FirstOrDefault(t => string.Equals(t.Slot, SpecSlot, StringComparison.Ordinal)) is { Files.Count: > 0 } specChain
				&& source.TryFind(Level(specChain), out _))
			{
				byte[] specBytes = source.Read(Level(specChain));
				specFile = specBytes;
				specImage = Map(Level(specChain)).Image;
			}
			DdsImage? heightImage = null;
			byte[]? heightFile = null;
			if (material.Textures.FirstOrDefault(t => string.Equals(t.Slot, HeightSlot, StringComparison.Ordinal)) is { Files.Count: > 0 } heightChain
				&& source.TryFind(Level(heightChain), out _))
			{
				byte[] heightBytes = source.Read(Level(heightChain));
				heightFile = heightBytes;
				heightImage = Map(Level(heightChain)).Image;
			}
			if (heightImage != null)
			{
				decodedHeights++;
			}
			// Arctic only: spec.r is "iciness" (terrain.fxh:1297-1300), and that is the input
			// AddArcticTerrainIceEffect blends by (functions_terrain.fxh:554, ice > 0.00001).
			// Measured here as an indicator of how much of the shipped spec data carries ice; the
			// exact per-texel coverage is the splat weighted by MaterialAlphas2, not this mean.
			if (specImage != null && shaderType == 1)
			{
				for (int texel = 0; texel + 3 < specImage.Rgba.Length; texel += 4)
				{
					arcticIceSum += specImage.Rgba[texel];
					arcticSnowSum += specImage.Rgba[texel + 1];
					arcticIceTexels++;
				}
			}
			if (parameters.TryGetValue(material.Id, out MaterialParameters p) && p.Repetition > 0f)
			{
				// MaterialIDs2 stores the XML <ID>, not the element's position in MaterialSet.Materials.
				// The shipped parser writes <ID> to the descriptor and BakeMaterialDiffuse passes that
				// field as cTrnBakeSplatData.x (see 0x141d0a770 and 0x141de7470).
				result._surfaces[material.Id] = new MaterialSurface(image, p.Repetition, p.AlphaSharpness, p.GritEnabled, p.GritDirection, p.GritSlopeThreshold, normalImage, specImage, heightImage)
				{
					// The shipped files as read (block-compressed), so the renderer can keep the blocks as the engine does.
					DiffuseFile = bytes, NormalFile = normalFile, SpecFile = specFile, HeightFile = heightFile,
				};
				// The engine walks the descriptor vector twice: once for GritEnabled == 0
				// (0x141de6f50 / 0x141de6f59) and once for GritEnabled == 1 (0x141de70be / 0x141de70ce).
				// The second loop is the grit splat, so its materials composite LAST. Keeping that
				// order matters because the composite is a sequential "over", not a weighted average.
				(p.GritEnabled ? result._orderGrit : result._orderNoGrit).Add(material.Id);
			}
		}
		// What the terrain albedo can resolve, in texels per world unit. The shipped <Repetition> is
		// the world size one tile of a material's diffuse map covers (terrain_baking.fx:317 divides
		// PositionWS by it), so the density is textureEdge / Repetition. Printed because a terrain
		// surface magnified N times "looks blurry" at every quality tier and the tier only changes
		// which <stem>_N.dds is opened - it never changes this ratio. Compare it with the frame's
		// pixels per world unit (a 2024 px frame at 30 WS is ~116 px/WS) to see the magnification.
		if (result._surfaces.Count > 0)
		{
			List<(int Id, float Density, int Edge, float Repetition)> densities = result._surfaces
				.Select(pair => (Id: pair.Key, Density: pair.Value.Image.Width / pair.Value.Repetition, Edge: pair.Value.Image.Width, Repetition: pair.Value.Repetition))
				.OrderBy(entry => entry.Density)
				.ToList();
			float median = densities[densities.Count / 2].Density;
			Console.WriteLine($"albedo   material texel density: {densities.Count} surface(s)  min {densities[0].Density:0.#} /WS (id {densities[0].Id}, {densities[0].Edge} px / Repetition {densities[0].Repetition:0.##})  median {median:0.#} /WS  max {densities[^1].Density:0.#} /WS (id {densities[^1].Id})  -- texture edge / shipped <Repetition>, no viewer value in it");
		}
		if (shaderType == 1 && arcticIceTexels > 0)
		{
			Console.WriteLine($"arctic   spec channels over {arcticIceTexels:N0} texel(s) of the set's spec maps: ice (r) mean {(arcticIceSum / arcticIceTexels / 255.0):0.###}, snow (g) mean {(arcticSnowSum / arcticIceTexels / 255.0):0.###}; AddArcticTerrainIceEffect blends by ice (functions_terrain.fxh:554) and GetArcticTerrainGloss by both (functions_terrain.fxh:662-667)");
		}
		HashSet<int> paintedWithoutSurface = new();
		for (int y = 0; y < map.Height; y++)		{
			for (int x = 0; x < map.Width; x++)
			{
				TerrainMaterialCell cell = map.GetCell(x, y);
				for (int slot = 0; slot < cell.MaterialIds.Length && slot < cell.AlphaWeights.Length; slot++)
				{
					if (cell.AlphaWeights[slot] > 0 && !result._surfaces.ContainsKey(cell.MaterialIds[slot]))
					{
						paintedWithoutSurface.Add(cell.MaterialIds[slot]);
					}
				}
			}
		}
		foreach (int id in paintedWithoutSurface.Order())
		{
			Console.WriteLine($"RenderOmission  terrain material ID {id}: MaterialIDs2 has alpha-positive coverage but no decoded diffuse/Repetition/AlphaSharpness surface resolves; no replacement colour is invented");
		}
		if (unsupported.Count > 0)
		{
			Console.WriteLine($"RenderOmission  terrain material albedo: {unsupported.Count} shipped format(s) could not be decoded ({string.Join(", ", unsupported)})");
		}
		if (gpuDecoded > 0)
		{
			Console.WriteLine($"albedo   {gpuDecoded} texture(s) decoded by D3D12 (the engine's own block decoder)");
		}
		if (objectOnly > 0)
		{
			Console.WriteLine($"material set  {terrainMaterials} terrain layer(s); {objectOnly} object entr(y/ies) in the same set are not terrain and were skipped");
		}
		result.DecodedMaterials = result._colors.Count;
		result.DecodedNormals = decodedNormals;
		result.DecodedHeights = decodedHeights;
		if (!result.HasData)
		{
			Console.WriteLine("NOT FOUND  terrain material albedo: no material id resolved to a decoded diffuse");
			return null;
		}
		result.SplatOrder = result._orderNoGrit.Concat(result._orderGrit).ToArray();
		// The material map's dominant ids and the mean diffuse colour of each, so a run can show
		// which shipped material actually covers the island (a white mountain is then a material id
		// or a tint question, not a guess). Counted at full material-map resolution: 589,824 texels.
		IReadOnlyDictionary<int, int> dominant = map.CountDominantMaterials();
		foreach (KeyValuePair<int, int> pair in dominant.OrderByDescending(pair => pair.Value))
		{
			string colour = result._colors.TryGetValue(pair.Key, out Vector3 mean)
				? $"({mean.X:0.###}, {mean.Y:0.###}, {mean.Z:0.###})"
				: "no decoded diffuse";
			Console.WriteLine($"material map dominant id {pair.Key}: {pair.Value:N0} texel(s)  mean diffuse {colour}");
		}
		return result;
	}
}
