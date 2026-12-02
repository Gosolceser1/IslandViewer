using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Runtime.InteropServices;
using IslandEditor.Core.Common;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;
// Core.Terrain also declares a MeshPage; the terrain chunk-mesh page used here is the Sequence reader.
using MeshPage = IslandEditor.Sequence.MeshPage;

namespace IslandEditor.Viewer;

/// <summary>Everything the renderer needs, in one vertex buffer and one index buffer.</summary>
public sealed class TerrainMesh
{
	/// <summary>rd3d header fields the document does not carry (the reader substituted 0).</summary>
	public string[] MissingHeaderFields = [];
	public TerrainVertex[] Vertices = [];
	public uint[] Indices = [];
	/// <summary>The material map and decoded material textures the ground splat consumes.</summary>
	public TerrainMaterialColors? Materials;
	/// <summary>
	/// The island's <c>WaterInfos</c> grid as shipped (<c>rd3d.data</c>, 4 raw bytes per cell): the
	/// water pass samples it as <c>cWaterInfoMap</c> (r = depth, g = coast waves, b = beach vs cliffs,
	/// a = static foam, <c>functions_water.fxh:45-63</c>). Null when the island ships no grid.
	/// </summary>
	public WaterGrid? WaterInfos;

	/// <summary>
	/// The island's <c>WaterFlow</c> grid (<c>rd3d.data</c>, 4 bytes per cell): flow direction X/Z in
	/// .rg, distance from the coast in .b, unused in .a (<c>functions_water.fxh:56-63</c>). Sampled as
	/// <c>cWaterFlowMap</c>; null when the island ships no grid.
	/// </summary>
	public WaterGrid? WaterFlow;

	/// <summary>
	/// The island's <c>GameSessionManager/WorldManager/Water</c> mask: 1 bit per world unit, LSB-first
	/// within each byte, bit index <c>z * width + x</c>. <b>1 = land, 0 = water</b> — measured on
	/// <c>moderate_l_01</c>: all four corners of the island rect read 0 (sea), the centre reads 1, and
	/// 34.23 % of the 384x384 cells are set. The ocean patch cascade reads it for the engine's dry-patch
	/// cull (patches entirely over land are not drawn); null when the island ships no mask.
	/// </summary>
	public WaterGrid? WorldWater;

	/// <summary>
	/// The placed water splines (<c>River</c>/<c>Lake</c>/<c>CoastLine</c>). The renderer builds the
	/// river ribbons from them; lakes and coastlines are not built yet.
	/// </summary>
	public IReadOnlyList<WaterSpline> WaterSplines = [];
	/// <summary>Spatial chunks for camera-driven residency (empty when partitioning was skipped).</summary>
	public List<TerrainChunk> Chunks = [];
	/// <summary>Bounds of <b>every</b> built vertex — the whole island, never the resident subset.</summary>
	public Vector3 Min;
	public Vector3 Max;
	public int Level;
	public int PageCount;
	public int ChunkCount;
	public long SourceVertices;
	public long SourceIndices;
	public List<PageInfo> Pages = [];
	/// <summary>
	/// The <c>.tmc</c> page's <c>GroundObjects</c>: the terrain's grass/vegetation instances. They are
	/// read here because the pages are decoded here; the prop scene appends them as instances.
	/// </summary>
	public List<GroundObjectPlacement> GroundObjects = [];

	/// <summary>
	/// Orbit centre for <see cref="OrbitCamera.Frame"/>: the middle of the whole island's built
	/// geometry. Written once at the end of <see cref="TerrainBuilder.Build"/> and never recomputed, so
	/// it cannot follow the camera.
	/// </summary>
	public Vector3 Center;

	/// <summary>
	/// Orbit radius for <see cref="OrbitCamera.Frame"/>: half the diagonal of the whole island's built
	/// geometry (the AABB's circumscribed sphere). Written once at the end of
	/// <see cref="TerrainBuilder.Build"/>, from <see cref="Min"/>/<see cref="Max"/>, which cover every
	/// built vertex. Residency lives entirely in the renderer and never feeds back into it.
	/// </summary>
	public float Radius;

	/// <summary>
	/// The whole island's footprint in world units, from the shipped <c>rd3d</c> header
	/// (<c>GridWidth · UnitScale</c> × <c>GridHeight · UnitScale</c>). Used to report whether the built
	/// geometry covers the island, so a partial build cannot silently shrink the framing.
	/// </summary>
	public Vector3 IslandMin;
	public Vector3 IslandMax;

	/// <summary>True when the built geometry reaches the shipped footprint on X and Z.</summary>
	public bool CoversIslandFootprint;

	/// <summary>Baked material albedo (RGBA8, square). Null when the material map did not resolve.</summary>
	public byte[]? AlbedoRgba;
	public int AlbedoSize;

	/// <summary>Direction toward the light, from the session's ambient document. Zero when unknown.</summary>
	public Vector3 LightDirection;
	/// <summary>Shipped exposure, applied before the gamma conversion (Moderate_01: 0.63).</summary>
	public float Exposure = 1f;
	/// <summary>Shipped ToneMappingLite parameters (Moderate_01: max linear 0.8, white 1.3).</summary>
	public float ToneMapMaxLinear;
	public float ToneMapWhite = 1f;
	/// <summary>Shipped &lt;ToneMappingEnabled&gt;; 0 when the document does not provide it.</summary>
	public float ToneMappingEnabled;
	/// <summary>Per-channel ambient share; zero until the sky-cube derivation exists.</summary>
	public Vector3 AmbientShare = Vector3.Zero;
	public Vector3 DiffuseShare = Vector3.One;
	/// <summary>Atmospheric fog from the ambient document; zero density means no fog.</summary>
	public Vector3 FogColor = Vector3.Zero;
	public float FogDensity;
	/// <summary>Slope-driven cliff layer from the material set (null when it did not resolve).</summary>
	public TerrainMaterialColors.SlopeLayer? Cliff;
	/// <summary>The set's <c>CliffNormalTexture</c>, the rock normal the shipped surface composites on the cliff texels.</summary>
	public TerrainMaterialColors.SlopeLayer? CliffNormal;
	/// <summary>
	/// Baked world-space terrain normals, RGBA8: rgb is the final normal (the material
	/// <c>NormalFileName</c> triplanar blend with the cliff normal composited on top where its coverage
	/// reaches), and alpha 255 marks a texel that carries one, so the pixel shader replaces the
	/// geometric normal there. Null when neither a material normal map nor a cliff normal resolved.
	/// </summary>
	public byte[]? CliffNormalRgba;

	/// <summary>
	/// Baked gloss, R8, the shipped <c>GlossHeight</c> target's red channel
	/// (<c>GroundBake.hlsl:204,260</c>) sampled from each material's <c>SpecFileName</c> map with the
	/// same triplanar weights as the diffuse. The surface uses <c>roughness = 1 - gloss</c>.
	/// Null when no material specular map resolved.
	/// </summary>
	public byte[]? GlossRgba;

	/// <summary>
	/// The two prefiltered diffuse cubes <c>EnvIrradiance</c> samples, already selected from the
	/// ambient's <c>DiffuseCubePath0/1/2</c> by <see cref="PrefilteredCubeSelection"/> and the
	/// document's <c>&lt;Time&gt;</c> (functions_pbr_lighting.fxh:21-36). <see cref="IrradianceLerp"/>
	/// is the engine's <c>cPrefilteredCubeMapLerpFac</c>.
	/// </summary>
	public string? DiffuseCubePath0;
	public string? DiffuseCubePath1;
	public float IrradianceLerp;
	public string? SpecularCubePath0;
	public string? SpecularCubePath1;
	public float SpecularLerp;
	public float? EnvironmentRotation;

	/// <summary>
	/// cbPerFrame <c>cWindDirection</c> (XZ) and <c>cWindStrength</c> (constants.fxh:109-110), the wind
	/// <c>ComputeWind</c> swings every shipped plant with (functions.fxh:739-756), from the ambient
	/// document's <c>&lt;WindDirection&gt;</c>/<c>&lt;WindStrength&gt;</c>. Resolved once by
	/// <see cref="AmbientSettings.ResolveWind"/>, which prints where each value came from.
	/// <see cref="WindDirectionShipped"/>/<see cref="WindStrengthShipped"/> say whether the document
	/// carried the field or the labelled neutral is in use; <see cref="AmbientPath"/> names the
	/// document for the consumer's log lines.
	/// </summary>
	public Vector2 WindDirection = OceanFftConstants.ViewerWindDirection;
	public float WindStrength;
	public bool WindDirectionShipped;
	public bool WindStrengthShipped;
	public string? AmbientPath;

	/// <summary>
	/// <c>Terrain/CoarseHeightMap</c> as signed raw samples (world height = raw / 256). The prop
	/// vertex shader samples this at each vertex XZ. Null when the map did not resolve.
	/// </summary>
	public float[]? CoarseHeights;
	public int CoarseWidth;
	public int CoarseHeightSamples;

	/// <summary>
	/// Centres of the node tiles the mesh pages left without chunk bounds, in world XZ. Classified
	/// against the island's height field once it is available (water/shoreline vs missing ground).
	/// </summary>
	public List<(float X, float Z)> UncoveredTileCentres = new();

	/// <summary>The material-ID/alpha map the per-pixel terrain path samples; kept for debug views.</summary>
	public TerrainMaterialMap? MaterialMap;

	/// <summary>The GritMap2 coverage (grit .r / cliff .g); kept for debug views.</summary>
	public TerrainGritMap? MaterialCoverage;

	// Per-tile LOD bookkeeping and the tint atlas layout, all derived from rd3d.
	public int FinestLevel;
	public float FinestPageSpan;
	public int CellsX;
	public int CellsZ;
	public float AtlasWorldX;
	public float AtlasWorldZ;
	public int TintPageSize;

	/// <summary>
	/// The tint atlas of every shipped tint level coarser than the default atlas (<see cref="TintAtlas.Build"/> with that
	/// level): each is the level's pages plus coarser fill and the base-texture fallback, the set a node mapped to that
	/// level by <see cref="EngineTintPageLevel.ForNode"/> samples.
	/// </summary>
	public SortedDictionary<int, TintAtlas> TintLevelAtlases = [];

	/// <summary>The whole-island rd3d rasters (<c>Terrain/TintsMap</c>, the two page-set <c>BaseTextureData</c>), read in full.</summary>
	public TerrainIslandRasters? Rasters;
	/// <summary>The decoded height pages (shipped csSynthesize), for the per-pixel normal pages. Null when none decoded.</summary>
	public TerrainHeightPages? HeightPages;
	/// <summary>Profile <c>TerrainNormalMapIntensity</c> (cTrnRenderParams.x, measured live) and <c>TERRAIN_BAKED_TEX_SIZE</c>; 0 = not known, bump off.</summary>
	public float NormalMapIntensity;
	/// <summary>
	/// Profile <c>TerrainParallaxIntensity</c> / <c>TerrainSelfShadowIntensity</c> /
	/// <c>TerrainSelfShadowLength</c> — <c>cTrnRenderParams.y/.z/.w</c> (<c>constants_terrain.fxh:24</c>,
	/// declared at <c>terrain.fxh:894-897</c>), measured live as 7 / 3 / 1.5. 0 = NOT FOUND, effect off.
	/// </summary>
	public float ParallaxIntensity;
	public float SelfShadowIntensity;
	public float SelfShadowLength;
	public int BakedTexSize;
	/// <summary>Profile <c>GlowBrightness</c> (cbPerFrame cGlowBrightness, measured live); 0 = NOT FOUND, glow off.</summary>
	public float GlowBrightness;
	/// <summary>Profile cSunAO / cAOIntensity / cSOIntensity (cbPerFrame +0xE0, measured live); 0 when NOT FOUND.</summary>
	public float SunAO;
	public float AOIntensity;
	public float SOIntensity;
	/// <summary>
	/// cbShadow <c>cCloudShadows</c> (x scale, y speed, z density, w intensity) and
	/// <c>cInvertCloudShadows</c> from the ambient document's <c>&lt;CloudShadowParams&gt;</c> /
	/// <c>&lt;InvertCloudShadows&gt;</c> (constants_shadow.fxh:28-30). Zero means the document did not
	/// carry them, which is reported: the shipped sun term is
	/// <c>1 + CalculateCloudShadow * (1 - invert) * (2 + intensity)</c> (functions_shadow.fxh:184), so a
	/// zeroed block triples it.
	/// </summary>
	public Vector4 CloudShadowParams;
	public float InvertCloudShadows;

	public float GridWorldX;
	public float GridWorldZ;
	/// <summary>Shipped <c>Terrain/NodeSize</c>, <c>Terrain/PageSize</c> and <c>Terrain/NodesPerMeshCluster</c>, kept so the engine-side reader's header can be cross-checked against this build.</summary>
	public int NodeSize;
	public int PageSize;
	public int NodesPerMeshCluster;
	/// <summary>Shipped <c>Terrain/UnitScale</c> and <c>Terrain/MinMeshLevel</c>.</summary>
	public float UnitScale;
	public int MinMeshLevel;

	/// <summary><c>Terrain/UsingSplitImageHeightMaps</c> (island +0xe4); DrawTerrainNode puts it in bit 4 of cTrnChunkLevelParams.</summary>
	public bool UsingSplitImageHeightMaps;
	public int CoarseCellCount;
	public int CoarsePageCount;
	/// <summary>
	/// The shipped per-tier <c>&lt;TerrainCacheSizeFactor&gt;</c> (enginesettings/default.xml), read
	/// verbatim. The engine sizes its terrain cache relative to its own working set; whether the
	/// factor scales the hard residency budget immediate <c>0x5000000</c> was not traced
	/// (docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md §8), so the viewer does NOT derive a budget from this value — the
	/// applied budget is the engine's hard 80 MiB (see the <c>Partition</c> log line). The former
	/// <c>StreamBudgetBytes = factor × viewer chunk bytes</c> was a viewer formula over a byte count
	/// that is not the engine's (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md P1-8) and has been removed.
	/// </summary>
	public float StreamCacheFactor = 1f;
	public Dictionary<int, float> PageSpanByLevel = [];
	/// <summary>Shipped rd3d <c>Terrain/Levels</c> <c>NodeSizeWS</c> per level (one baked node texture spans one node).</summary>
	public Dictionary<int, int> NodeSpanByLevel = [];

	/// <summary>
	/// Every <c>.tmc</c> <c>Meshes/map/None</c> chunk as shipped, at every level: the shipped terrain effects
	/// (<c>vsBaking</c>, <c>vsTerrain</c>) read these 16-byte vertices unchanged (<c>NuggetVertexCodec</c>), so
	/// the bake draws them as they are instead of the merged, decoded <see cref="TerrainChunk"/> tiles.
	/// </summary>
	public List<RawTerrainChunk> RawChunks = [];

	/// <summary>Shipped per-node height bounds by level (rd3d MinYArray/MaxYArray); see <see cref="TerrainLevel.MinY"/>.</summary>
	public Dictionary<int, TerrainLevel> NodeHeightsByLevel = [];

	/// <summary>How the per-node height arrays were read (printed by the node selection).</summary>
	public string NodeHeightStatus = "not read";

	/// <summary>The session clock the terrain was lit with; null when the island has none. The sky uses the same one.</summary>
	public float? SessionClockTime;

	/// <summary>
	/// World span of one height/tint page at each LOD: <c>PageSize · 2^level · UnitScale</c>
	/// (<see cref="TerrainHeader.TintPageWorld"/>). The shipped <c>Terrain/TintMapLevels/Flags</c>
	/// and <c>Terrain/AllNormalMapLevels/Flags</c> bitmaps declare exactly
	/// <c>GridWidth / (PageSize · 2^level)</c> cells per axis on all 301 installed islands
	/// (<c>SequenceCore --island-audit</c>), so tint page <c>(level, x, y)</c> covers
	/// <c>[x·span, (x+1)·span)</c> and is **not** on the mesh page grid
	/// (<see cref="PageSpanByLevel"/>): the two differ by <c>NodesPerMeshCluster · NodeSizeWS /
	/// (PageSize · UnitScale)</c>, which is 2 on every installed island.
	/// </summary>
	public Dictionary<int, float> TintSpanByLevel = [];
	public Dictionary<(int X, int Z), GameIslandPage> CellPages = [];
	public List<GameIslandPage> UsedPages = [];
}

/// <summary>One shipped chunk node: its level, its world XZ extent and the raw <c>Vertices</c> (16-byte nuggets) and <c>Indices</c> (u16) attributes.</summary>
public sealed record RawTerrainChunk(int Level, float MinX, float MinZ, float MaxX, float MaxZ, byte[] Vertices, byte[] Indices);

public sealed record PageInfo(int Level, int X, int Y, int Chunks, int Vertices, int Indices, string Path);
