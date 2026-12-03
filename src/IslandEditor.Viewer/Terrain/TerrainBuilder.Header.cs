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
using IslandEditor.Core.Logging;
using IslandEditor.Rendering;
// Core.Terrain also declares a MeshPage; the terrain chunk-mesh page used here is the Sequence reader.
using MeshPage = IslandEditor.Sequence.MeshPage;

namespace IslandEditor.Viewer;
public static partial class TerrainBuilder
{
	/// <summary>Reads the rd3d terrain header and prints it; null (already reported) when Build cannot place the mesh.</summary>
	private static TerrainHeader? ReadTerrainHeader(GameIsland island, IGameDataSource source, GameProfile profile)
	{
		FileDbDocument? rd3d = ReadRd3d(island, source, profile);
		if (rd3d == null)
		{
			Console.WriteLine("NOT FOUND  rd3d.data (terrain header)");
			return null;
		}

		string headerDocument = island.BundlePath + "|rd3d.data";
		TerrainHeader header = TerrainHeader.Read(rd3d, headerDocument);
		Console.WriteLine($"terrain  grid {header.GridWidth}x{header.GridHeight}  node {header.NodeSize}  page {header.PageSize}  cluster {header.NodesPerMeshCluster}  unit {header.UnitScale}  levels {header.Levels.Count}  minMeshLevel {header.MinMeshLevel}  tintPage {header.TintPageSize}");
		if (header.MissingFields.Count > 0)
		{
			// The reader substitutes 0 for a field the document does not carry. Saying which fields
			// those are keeps a substituted 0 from looking like a shipped value.
			Console.WriteLine(
				$"RenderOmission  rd3d terrain header: {header.MissingFields.Count} field(s) are not in {headerDocument} " +
				$"({string.Join(", ", header.MissingFields)}); the reader used 0 for them");
		}
		if (header.Version != TerrainHeader.RequiredVersion)
		{
			Console.WriteLine($"NOT FOUND  rd3d Terrain/Version is {header.Version} in {headerDocument}; the engine refuses an island unless it is {TerrainHeader.RequiredVersion} (0x141dd6f79)");
			return null;
		}
		if (header.NodesPerMeshCluster <= 0 || header.UnitScale <= 0f || header.Levels.Count == 0)
		{
			Console.WriteLine($"NOT FOUND  rd3d terrain placement (cluster {header.NodesPerMeshCluster}, unit {header.UnitScale}, levels {header.Levels.Count})");
			return null;
		}
		return header;
	}

	/// <summary>The finest LOD level to build: forced, else the engine LOD table, else the finest page level.</summary>
	private static int ChooseFinestLevel(GameIsland island, IGameDataSource source, GameProfile profile, TerrainHeader header, int? requestedLevel, out float terrainCacheFactor)
	{
		int finestLevel;
		terrainCacheFactor = 1f;
		if (requestedLevel is { } forced)
		{
			finestLevel = forced;
		}
		else
		{
			// Prefer the shipped LOD table over the MinMeshLevel heuristic: the engine picks a mesh
			// level per tile from these distances, so the level shown at distance 0 is the finest
			// one worth building. Fall back only if that level has no meshes.
			int heuristic = header.FinestPopulatedLevel();
			EngineQualitySettings? quality = EngineQualitySettings.Load(source, profile);
			Quality = quality;
			int? fromTable = null;
			if (quality != null)
			{
				for (int i = 0; i < quality.TierCount; i++)
				{
					Console.WriteLine($"quality  {quality.Describe(i)}");
				}
				// The preset comes from engine.ini RenderEngine.QualitySetting (the game's own main-menu
			// setting), not a hardcoded "UltraHigh".
			string wanted = QualityTier ?? EngineQualitySettings.TierOrder[^1];
			int? found = quality.IndexOfTier(wanted);
			if (found is null)
			{
				// Previously `?? 0` silently built the lowest tier; the line below only named the tier.
				Console.WriteLine($"NOT FOUND  quality tier '{wanted}' is not in the shipped tier table ({string.Join(", ", EngineQualitySettings.TierOrder)}); tier index 0 ({EngineQualitySettings.TierOrder[0]}) is used");
			}
			int tier = found ?? 0;
				fromTable = quality.FinestReachableLevel(tier);
				terrainCacheFactor = quality.TerrainCacheFactor(tier);
				Console.WriteLine($"quality  tier {EngineQualitySettings.TierOrder[tier]} -> finest reachable LOD = {fromTable?.ToString() ?? "UNKNOWN"}, MinMeshLevel heuristic = {heuristic}");
			}
			// The engine's LOD table may name a level the island has no pages for (the Moderate island
			// ships its finest pages at level 2, while the table's finest reachable LOD is 0). Prefer
			// the finest level that actually has a page, so the mesh is not built entirely from
			// coarser fallback levels.
			//
			// Answering that needs every mesh page decoded, and the two queries below used to decode
			// them twice, one at a time: 1.66 s of the island load (stage terrain.finestlevel). The
			// pages are independent, and the terrain height pages are already decoded in parallel
			// (TerrainHeightPages.Load), so decode each page once, across all cores, and answer both
			// queries from the same array.
			List<GameIslandPage> pages = [.. island.Meshes];
			bool[] geometry = new bool[pages.Count];
			System.Threading.Tasks.Parallel.For(0, pages.Count, index => geometry[index] = HasGeometry(pages[index], source, profile));
			int finestPageLevel = heuristic;
			bool anyGeometry = false;
			bool hasPage = false;
			for (int index = 0; index < pages.Count; index++)
			{
				if (!geometry[index])
				{
					continue;
				}
				if (!anyGeometry || pages[index].Level < finestPageLevel)
				{
					finestPageLevel = pages[index].Level;
					anyGeometry = true;
				}
				if (fromTable is { } tableLevel && pages[index].Level == tableLevel)
				{
					hasPage = true;
				}
			}
			finestLevel = hasPage ? fromTable!.Value : finestPageLevel;
			// CreateTerrainQuadNode (sub_141de21d0, 0x141de2237..0x141de2253): the floor is 0 when sub_141eb74d0() (CEngineSettings
			// +0x179, the top Terrain tier of applier 0x14f8dd560, and terrain-scene +0xb8 bit 2 clear) and the island's
			// UsingSplitImageHeightMaps (+0xe4) hold; otherwise MinMeshLevel (+0xd8). No node is built below the floor.
			bool topTier = EngineSettingsImage.For(WaterQuality.Tier, TerrainQuality.Tier) is { } settings && settings.Length > 0x179 && settings[0x179] != 0;
			int engineFloor = topTier && header.UsingSplitImageHeightMaps ? 0 : header.MinMeshLevel;
			Log.Omission(Placeholders.BoundCode, "terrain.floor.sceneflag", "terrain mesh floor: bit 2 of the terrain scene's +0xb8 ([0x1462bc758], read by sub_141eb74d0) has no traced writer; it is taken as clear (the shipped default state is not decoded)");
			Console.WriteLine(header.Flags is { } islandFlags && (islandFlags & 0xf) != 0
				? $"RenderOmission  terrain mirrored chunks: Terrain/Flags 0x{islandFlags:x} has a non-zero low nibble, so the engine runs a second DrawTerrainNode pass with the CW state blocks for chunks with flip bits 01/10; the viewer reads no chunk mirror bytes and draws one unmirrored pass"
				: $"terrain  mirrored chunks: Terrain/Flags {(header.Flags is { } f ? $"0x{f:x}" : "absent")} low nibble 0, so the engine draws only state block slot 0 (no CW pass), as the viewer does");
			Console.WriteLine($"lod      engine floor {engineFloor} (settings+0x179 {(topTier ? 1 : 0)}, UsingSplitImageHeightMaps {(header.UsingSplitImageHeightMaps ? 1 : 0)}, MinMeshLevel {header.MinMeshLevel}, MaxMeshLevel {header.MaxMeshLevel}); finest level with geometry {finestPageLevel}");
			finestLevel = Math.Max(finestLevel, engineFloor);
			Console.WriteLine($"lod      start level {finestLevel} ({(hasPage ? "from enginesettings LODDistances" : $"from the finest page level {finestPageLevel}; engine LOD {fromTable?.ToString() ?? "UNKNOWN"} has no mesh pages")})");
		}
		return finestLevel;
	}
}
