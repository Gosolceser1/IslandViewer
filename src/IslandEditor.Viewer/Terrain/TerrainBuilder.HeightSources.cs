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

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;
public static partial class TerrainBuilder
{
	/// <summary>Loads the .ctt height pages and the CoarseHeightMap, prints them, and builds the normal field from them.</summary>
	private static TerrainNormalField? LoadHeightSources(TerrainMesh mesh, GameIsland island, IGameDataSource source, GameProfile profile, TerrainHeader header,
		out PropTerrainHeightField? heightField, out TerrainHeightPages? heightPages)
	{
		// Two height sources, in the order the engine has them:
		//   1. the per-page .ctt height pages — the input of the shipped csComputeNormalMap pass, at
		//      page resolution (PageSize texels over PageSize·2^level·UnitScale world units);
		//   2. rd3d Terrain/CoarseHeightMap — 2 texels per world unit, the engine's only CPU height
		//      sampler (CTerrainIsland::GetHeight 0x141dd8730), kept as the fallback where no page covers
		//      a point.
		heightField = PropTerrainHeightField.Load(source, profile, island.BundlePath, out string heightStatus);
		if (heightField != null)
		{
			mesh.CoarseHeights = heightField.Map.Samples;
			mesh.CoarseWidth = heightField.Map.Width;
			mesh.CoarseHeightSamples = heightField.Map.Height;
		}
		heightPages = TerrainHeightPages.Load(island, source, profile, header, out string pageStatus);
		mesh.HeightPages = heightPages;
		TerrainNormalField? normals3d = null;
		if (heightPages != null)
		{
			Console.WriteLine($"normals  height pages {heightPages.Describe()}  from {pageStatus}  kernel = csComputeNormalMap forward difference (terrain_compress.fx:297-304)");
			if (heightPages.MissingPageCount > 0)
			{
				// Cap the path list: 366 missing cells print a line longer than the rest of the log.
				string samples = string.Join(", ", heightPages.MissingPages.Take(5));
				if (heightPages.MissingPages.Count > 5)
				{
					samples += $", ... ({heightPages.MissingPages.Count - 5} more)";
				}
				Console.WriteLine($"RenderOmission  terrain normals: {heightPages.MissingPageCount} declared height page cell(s) are not shipped ({samples}); those regions take the next coarser page, and only a point no page covers at all uses the coarse height field");
			}
			Console.WriteLine("normals  height pages decoded with the shipped GPU synthesis (terrain_compress.fx:214-222 csSynthesize, bicubic Hermite :78-105 + Dequantize :110-128), evaluated on the CPU and cached per page; heights and normals come from the pages, the CoarseHeightMap only where no page covers a point");
			if (heightPages.LoadErrors.Count > 0)
			{
				Console.WriteLine($"RenderOmission  terrain normals: {heightPages.LoadErrors.Count} shipped height page(s) did not decode against the rd3d grid and are not part of the field ({string.Join("; ", heightPages.LoadErrors)})");
			}
		}
		if (heightField != null)
		{
			Console.WriteLine($"normals  height field {heightField.Map.Width}x{heightField.Map.Height} from {heightStatus}  {CoarseHeightSampler.TexelsPerWorldUnit} texel(s) per world unit ({TerrainNormalField.TexelWorldSize:0.###} WS per texel)  kernel = csComputeNormalMap forward difference (terrain_compress.fx:297-304)");
			if (heightPages != null && HeightAgreementReport)
			{
				// Diagnostic only. Pre-synthesizing every page is exactly the whole-island work the
				// per-page pass removes from the load, so it runs only when explicitly asked for. The
				// report itself must not disappear: it is how the shipped height quantisation was
				// validated against the coarse field (sample count, mean/max delta printed below).
				Console.WriteLine("height   agreement report: --height-agreement pre-synthesizes every page and samples .ctt vs CoarseHeightMap; this is a diagnostic, not the load path");
				heightPages.SynthesizeAll();
				TerrainHeader.ReportHeightAgreement(heightPages, heightField, header);
			}
			else if (heightPages != null)
			{
				Console.WriteLine("height   agreement report skipped: pass --height-agreement to run the .ctt page vs CoarseHeightMap cross-check (it pre-synthesizes every page, which the per-page build no longer does)");
			}
		}
		else
		{
			Console.WriteLine($"NOT FOUND  height field ({heightStatus}); the vertex normals from the .tmc are used where no height page covers a point, and the grit/cliff slope factor cannot be evaluated");
		}
		if (heightPages != null || heightField != null)
		{
			// Same rule as the near-grid height: the shipped kernel runs over the coarse map, and the
			// page reconstruction is the source only when the island has no coarse map.
			normals3d = new TerrainNormalField(heightField, heightPages);
		}
		return normals3d;
	}

	/// <summary>Hands the per-pixel material path to the mesh and prints which parts of it resolved.</summary>
	private static void WireMaterials(TerrainMesh mesh, TerrainMaterialColors? materials, GameProfile profile, IGameDataSource source)
	{
		// A profile may carry a constant its own game does not state; the value is then a neutral
		// identity (0/1) that every consumer cannot tell from data, so it is named here once per island
		// with what it degrades. Anno 117 is the only profile with such a member today, so the Anno 1800
		// log is unchanged.
		if (profile.Engine.NeutralConstants is { Count: > 0 } neutralConstants)
		{
			foreach (string neutral in neutralConstants)
			{
				Log.Omission("RO-TERRAIN-ENGINE-CONSTANTS", "terrain.engine.constants", $"terrain engine constants ({profile.DisplayNameSource}): {neutral}");
			}
		}
		// The ground is NOT composited into a whole-island CPU atlas any more. The game bakes one
		// TERRAIN_BAKED_TEX_SIZE (512) slice per 4 WS node on the GPU and samples the material map +
		// material textures per texel (terrain_baking.fx:77-137,317-368). The viewer does the same
		// sampling per pixel in the terrain shader, so the launch pays no 268M-texel CPU pass and the
		// detail is the material textures' own (256^2 at Repetition 2..10 WS), not an atlas edge.
		mesh.Materials = materials;
		mesh.Cliff = materials?.Cliff;
		mesh.CliffNormal = materials?.CliffNormal;
		mesh.AlbedoRgba = null;
		mesh.AlbedoSize = 0;
		mesh.CliffNormalRgba = null;
		mesh.GlossRgba = null;
		if (materials is { HasData: true } materialData)
		{
			TerrainMaterialMap map = materialData.Map;
			mesh.MaterialMap = map;
			mesh.MaterialCoverage = materialData.Coverage;
			Console.WriteLine(
				$"albedo   per-pixel material path: {map.Width}x{map.Height} material map (block {map.MaterialIdBlockSize}), " +
				$"{materialData.TexturedMaterials} material diffuse map(s), {materialData.DecodedNormals} normal map(s) - " +
				"sampled in the terrain shader with the shipped SampleTextures/GetTriPlanarWeights (terrain_baking.fx:77-137) " +
				"instead of a whole-island CPU atlas");
			// Anno 1800: cTrnRenderParams from the exe (EngineTerrainSettings, sub_141da4cb0 / sub_141de4da0); other games: the profile.
			mesh.NormalMapIntensity = profile.Id == GameId.Anno1800 ? EngineTerrainSettings.NormalMapIntensity : profile.Engine.TerrainNormalMapIntensity ?? 0f;
		// cTrnRenderParams.y/.z/.w (constants_terrain.fxh:24, terrain.fxh:894-897): parallax
		// intensity, self-shadow intensity, self-shadow length. Measured live 7 / 3 / 1.5
		// (docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md); 0 = NOT FOUND and the effect stays off.
		bool engine1800 = profile.Id == GameId.Anno1800;
		mesh.ParallaxIntensity = engine1800 ? EngineTerrainSettings.ParallaxIntensity : profile.Engine.TerrainParallaxIntensity ?? 0f;
		mesh.SelfShadowIntensity = engine1800 ? EngineTerrainSettings.SelfShadowIntensity : profile.Engine.TerrainSelfShadowIntensity ?? 0f;
		mesh.SelfShadowLength = engine1800 ? EngineTerrainSettings.SelfShadowLength : profile.Engine.TerrainSelfShadowLength ?? 0f;
			// TERRAIN_BAKED_TEX_SIZE is read from the shipped variants of the island's own terrain effect
			// (ShippedTerrainDefines). A profile states it only where the viewer has no such data path
			// (Anno 117 ships no .fx, so its family cannot be identified; GameProfiles.Anno117 cites its .fxo).
			// --bake-edge is a viewer diagnostic that lets every power-of-two level 512..8192 be baked and
			// compared; it is not a game value and is printed whenever it is active.
			string bakeSource;
			if (profile.Engine.TerrainBakedTexSize > 0)
			{
				mesh.BakedTexSize = profile.Engine.TerrainBakedTexSize;
				bakeSource = $"profile {profile.DisplayNameSource}";
			}
			else
			{
				mesh.BakedTexSize = ShippedTerrainDefines.BakedTexSize(source, materials?.ShaderType, out bakeSource) ?? 0;
			}
			if (mesh.BakedTexSize > 0)
			{
				Console.WriteLine($"bake     {ShippedTerrainDefines.BakedTexSizeDefine} {mesh.BakedTexSize} from {bakeSource}");
			}
			if (BakeEdgeOverride is { } overrideEdge)
			{
				bool powerOfTwo = overrideEdge > 0 && (overrideEdge & (overrideEdge - 1)) == 0;
				if (powerOfTwo && overrideEdge >= 512 && overrideEdge <= 8192)
				{
					mesh.BakedTexSize = overrideEdge;
					Console.WriteLine($"bake     edge {overrideEdge}^2 from --bake-edge (viewer diagnostic; the shipped TERRAIN_BAKED_TEX_SIZE is {(bakeSource.Length > 0 ? bakeSource : "NOT FOUND")})");
				}
				else
				{
					Console.WriteLine($"NOT FOUND  --bake-edge {overrideEdge}: the bake edge must be a power of two from 512 to 8192; the shipped size is kept");
				}
			}
			mesh.GlowBrightness = profile.Engine.GlowBrightness ?? 0f;

			if (mesh.NormalMapIntensity <= 0f || mesh.BakedTexSize <= 0)
			{
				Console.WriteLine("RenderOmission  terrain height bump: NOT FOUND cTrnRenderParams.x or TERRAIN_BAKED_TEX_SIZE, so the BUMP_ENABLED path (terrain.fxh:1172-1187) is off");
			}
			else
			{
				// The citation is the profile's own: 1800 measured cTrnRenderParams.x live, 117 states
				// 64 * texSizeFactor in its own terrain shader (GameEngineConstants.TerrainConstantSources).
				string bumpSource = profile.Engine.TerrainConstantSources
					?? "cTrnRenderParams.x measured live, docs/anno1800/audit/LIVE-READ-2026-11-06.md; writer in the exe not recovered";
				Console.WriteLine(
					$"normal   height bump (BUMP_ENABLED, terrain.fxh:1172-1187): NORMAL_MAP_INTENSITY {mesh.NormalMapIntensity:0.###} ({bumpSource}), TERRAIN_BAKED_TEX_SIZE {mesh.BakedTexSize}; " +
					$"{materialData.DecodedHeights}/{materialData.TexturedMaterials} material HeightFileName map(s) decoded");
			}
		}
		else
		{
			Console.WriteLine("RenderOmission  terrain albedo: the material map/set did not resolve, so the shader keeps the vertex colours from the material map's dominant material");
		}
	}
}
