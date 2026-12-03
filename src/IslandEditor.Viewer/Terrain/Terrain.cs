using System.Buffers.Binary;
using System.Numerics;
using System.Runtime;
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

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Decodes the <c>.tmc</c> pages of the island into one world-space mesh with per-tile LOD
/// fallback.
///
/// The 16-byte vertex is decoded by <see cref="NuggetVertexCodec"/>: <c>x</c> and <c>z</c> are
/// island-grid coordinates, <c>heightRaw</c> is the world height, and the two packed colours carry
/// the normal and tangent. The shipped pages store island-absolute coordinates (page 1x0 of a 3x3
/// grid starts at nugget 4096, not 0), so no page translation is added.
///
/// The shipped pages are nested LODs of the same island. The builder uses the finest populated
/// level as the tile grid and fills each tile with the finest level that actually has a page
/// there: chunks from a coarser level are added only for tiles the finer levels did not cover.
/// This removes the page-shaped holes without stacking the LOD shells. No level number is
/// hardcoded; the start level comes from <c>MinMeshLevel</c> + <c>HasMeshArray</c>.
///
/// <para>
/// <b>Height and colour are resolved per page, not for the whole island.</b> Every decoded mesh page
/// resolves its own vertices against the height pages that cover it, assigns <c>Position.Y</c>, the
/// <c>csComputeNormalMap</c> normal and the material colour, and then drops that synthesized field
/// (<see cref="ResolvePageVertices"/>). There is no whole-island <c>heightsources</c> pass: the
/// merged <c>s.vertices/indices</c> and the <c>Partition</c> are byte-for-byte the mesh the old
/// whole-island pass produced, so the frame is unchanged.
/// </para>
/// </summary>
public static partial class TerrainBuilder
{
	/// <summary>
	/// Quality preset from <c>engine.ini</c> <c>RenderEngine.QualitySetting</c> — the game's own
	/// main-menu setting. Null means the ini was not found, in which case the finest shipped tier is
	/// used and the absence is reported rather than silently assumed.
	/// </summary>
	public static string? QualityTier { get; set; }

	/// <summary>
	/// Overrides the albedo/normal atlas edge. Unset means the edge is derived from this island's own
	/// density (<c>TERRAIN_BAKED_TEX_SIZE / NodeSizeWS</c>) and the adapter's video-memory budget, so no
	/// fixed size decides the resolution.
	/// </summary>
	public static int? BakeEdgeOverride { get; set; }

	/// <summary>
	/// The adapter's own <c>DXGI_QUERY_VIDEO_MEMORY_INFO.Budget</c> for local memory, set by the
	/// renderer. <c>null</c> means the adapter did not report one, in which case the island's density
	/// is used unclamped.
	/// </summary>
	public static long? AtlasBudgetBytes { get; set; }

	/// <summary>
	/// The shipped <c>enginesettings/default.xml</c> document, parsed. Set while the terrain is built
	/// because that is where it is loaded, and read afterwards by the renderer for the per-tier cull
	/// fields (<c>ObjectViewDistance</c>, <c>PropFadeDistanceMultiplier</c>,
	/// <c>MinimumObjectSizeInPixels</c>). Null when the document was not found, in which case the
	/// renderer applies no distance cull and says so.
	/// </summary>
	public static EngineQualitySettings? Quality { get; set; }

	/// <summary>
	/// Runs the diagnostic <c>.ctt</c> page vs <c>CoarseHeightMap</c> agreement report
	/// (<c>--height-agreement</c>). It pre-synthesizes every page, which is the whole-island work the
	/// per-page pass exists to remove, so it is off by default; the report itself is how the shipped
	/// height quantisation was validated and must stay reachable.
	/// </summary>
	public static bool HeightAgreementReport { get; set; }

	public static TerrainMesh Build(GameIsland island, IGameDataSource source, GameProfile profile, int? requestedLevel)
	{
		// Sub-steps of the terrain stage for the loading screen; the count is the number of stages below.
		const double TerrainSteps = 11;
		int step = 0;
		void Step() => LoadProgress.Fraction(++step / TerrainSteps);
		TerrainMesh mesh = new();
		TerrainHeader? header;
		using (Log.Time("terrain.header"))
		{
			header = ReadTerrainHeader(island, source, profile);
		}
		Step();
		if (header == null)
		{
			return mesh;
		}
		int finestLevel;
		float terrainCacheFactor;
		using (Log.Time("terrain.finestlevel"))
		{
			finestLevel = ChooseFinestLevel(island, source, profile, header, requestedLevel, out terrainCacheFactor);
		}
		Step();
		TerrainLevel? finestInfo = header.Levels.FirstOrDefault(l => l.Index == finestLevel);
		if (finestInfo == null || finestInfo.NodeSizeWS <= 0)
		{
			Console.WriteLine($"NOT FOUND  rd3d LevelSize/NodeSizeWS for level {finestLevel}");
			return mesh;
		}
		TerrainBuildState s;
		using (Log.Time("terrain.plangrid"))
		{
			s = PlanLevelGrid(mesh, header, finestLevel, finestInfo, requestedLevel);
		}		Step();

		AmbientSettings? ambient;
		Vector3? towardLight;
		using (Log.Time("terrain.ambient"))
		{
			ambient = LoadAndReportLight(island, source, profile, out towardLight);
		}
		Step();
		// Real material albedo: per-texel material IDs/alphas from rd3d.data, resolved by XML <ID>,
		// sampled from the resolved diffuse textures and composited into the viewer's XZ bake.
		TerrainMaterialColors? materials;
		using (Log.Time("terrain.materials"))
		{
			materials = TerrainMaterialColors.Load(island, source, profile);
		}
		Step();
		ApplyAmbient(mesh, ambient, towardLight);
		// The wind block cbPerFrame carries for every shipped plant (ComputeWind, functions.fxh:739-756).
		// Resolved here, once, from the same document the rest of the ambient comes from; the resolver
		// prints the shipped field or the labelled neutral it fell back to.
		(mesh.WindDirection, mesh.WindStrength, mesh.WindDirectionShipped, mesh.WindStrengthShipped) = AmbientSettings.ResolveWind(ambient);
		mesh.AmbientPath = ambient?.Path;
		mesh.Cliff = materials?.Cliff;

		// The height sources are loaded, not synthesized: the per-page pass below synthesizes exactly
		// the pages its own vertices fall on and drops each field as soon as it is done.
		TerrainNormalField? normals3d;
		PropTerrainHeightField? heightField;
		TerrainHeightPages? heightPages;
		using (Log.Time("terrain.heightsources"))
		{
			normals3d = LoadHeightSources(mesh, island, source, profile, header,
				out heightField, out heightPages);
		}
		Step();
		WireMaterials(mesh, materials, profile, source);
		ReportColorSources(materials, heightPages, heightField);
		s.heightPages = heightPages;
		s.heightField = heightField;
		s.normals3d = normals3d;
		s.materials = materials;

		// Decode every mesh page; each page resolves its own Y/normal/colour and drops its height field.
		using (Log.Time("terrain.meshpages"))
		{
			DecodeMeshLevels(s, island, source, profile);
			DecodeFinerMeshPages(s, island, source, profile);
		}
		Step();
		if (s.vertices.Count == 0)
		{
			Console.WriteLine($"NOT FOUND  no mesh geometry in levels {s.finestLevel}..{s.lastLevel}");
			return mesh;
		}
		using (Log.Time("terrain.coverage"))
		{
			ReportPlacementAndCoverage(s);
			DropIncompleteAndSkirtTriangles(s);
		}
		Step();
		using (Log.Time("terrain.colorize"))
		{
			// Only the vertices no page covered are left (coarse fallback / stored .tmc value); the
			// per-page pass resolved everything a shipped height page covers, skirts included.
			Colorize(s);
		}
		Step();
		if (heightPages != null)
		{
			using (Log.Time("terrain.nearpath"))
			{
				ReportTopologyAndCoverage(s, heightPages, heightField, profile);
			}
		}
		Step();
		// Every vertex is resolved: the synthesized fields are no longer needed by the build. The
		// renderer re-synthesizes a page when its own node-normal pass asks for one, from the same
		// shipped page data, so releasing here only changes residency, not values.
		heightPages?.ReleaseAll();
		if (heightPages != null)
		{
			Console.WriteLine(
				$"heights  per-page fields: {heightPages.Count} page(s) available, {heightPages.SynthesizedCount} synthesized, peak {heightPages.ResidentPeak} field(s) resident while resolving " +
				$"(load-path batch width {HeightFieldBatch}; each field is released as soon as its page's vertices are resolved, not held for the load). " +
				"--height-agreement raises this peak: it holds every page for the cross-check");
			// The fields are 0.5-1.1 MiB float[]s (large-object heap). Released but uncollected they
			// stay resident, which is the whole-island footprint this pass just removed. Measured on
			// moderate_l_01: peak working set 5.02 GiB with this collect against 6.22 GiB without it
			// (the fields are 411 MiB; the rest is LOH compaction). Viewer memory rule, not a game value.
			GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
			GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
		}
		using (Log.Time("terrain.finish"))
		{
			FinishMesh(s, terrainCacheFactor);
		}
		Step();
		return mesh;
	}
}
