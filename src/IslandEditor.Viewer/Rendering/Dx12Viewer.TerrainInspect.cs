using System.Globalization;
using System.Numerics;
using IslandEditor.Core.Data;
using IslandEditor.Core.Logging;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// Object Info for a terrain click: what the island's own data holds at the clicked point, read from the same
/// structures the renderer built - no position-only stub and no typed default.
/// <list type="bullet">
/// <item>GRID: the terrain grid cell (unit scale, grid size from the island's rd3d Terrain header).</item>
/// <item>MATERIAL: the MaterialIDs2 cell under the point (ids + alpha weights), each id joined to its material-set entry
/// (FileName / ObjectFileName / GroundType / shipped textures) and to whether the renderer decoded its surface.</item>
/// <item>COVERAGE: the grit / cliff coverage map sample (Terrain coverage map) when the island ships one.</item>
/// <item>WATER INFOS: the WaterInfos / WaterFlow cells (shared with the water inspector).</item>
/// <item>TERRAIN LOG: this run's Terrain-group omissions.</item>
/// </list>
/// Every row is a delivery check (Ok / Warn / Error) or a field taken from loaded data; a source that is absent says so.
/// </summary>
public sealed partial class Dx12Viewer
{
	private IReadOnlyList<InfoEntry> DescribeTerrainPoint(Vector3 point)
	{
		List<InfoEntry> entries = [.. ObjectInspector.DescribeTerrainEntries(point)];
		TerrainMesh? terrain = _terrain;
		if (terrain == null)
		{
			entries.Add(new InfoEntry(InfoLineKind.Error, "terrain", "no terrain build is loaded in this viewer", "load"));
			return ObjectInspector.WithTerrainLog(entries, DebugLog.Snapshot());
		}

		entries.Add(InfoEntry.Section("GRID"));
		float unit = terrain.UnitScale;
		bool inside = point.X >= 0f && point.Z >= 0f && point.X < terrain.GridWorldX && point.Z < terrain.GridWorldZ;
		entries.Add(InfoEntry.Field("island footprint", F($"0, 0 .. {terrain.GridWorldX:0.###}, {terrain.GridWorldZ:0.###} m ({terrain.CellsX}x{terrain.CellsZ} cells)")));
		entries.Add(InfoEntry.Field("unit scale", F($"{unit:0.#####} m per grid unit")));
		if (unit > 0f)
		{
			entries.Add(InfoEntry.Field("grid unit", F($"{MathF.Floor(point.X / unit):0}, {MathF.Floor(point.Z / unit):0}")));
		}
		entries.Add(new InfoEntry(inside ? InfoLineKind.Ok : InfoLineKind.Warn, "inside footprint",
			inside ? "the point lies on the island's terrain grid" : "outside the island grid: no material, coverage or info cell exists here", "grid"));
		entries.Add(InfoEntry.Field("mesh level", F($"finest built level {terrain.Level} (finest page level {terrain.FinestLevel}, page span {terrain.FinestPageSpan:0.###} m, min mesh level {terrain.MinMeshLevel})")));
		if (terrain.HeightPages is { } pages)
		{
			entries.Add(new InfoEntry(pages.MissingPageCount == 0 ? InfoLineKind.Ok : InfoLineKind.Warn, "height pages",
				F($"{pages.TexelCount:N0} texel(s), finest level {pages.FinestLevel}, {pages.FinestTexelsPerWorldUnit:0.##} texel(s)/m, {pages.MissingPageCount} declared page(s) not shipped"), "decode"));
		}
		else
		{
			entries.Add(new InfoEntry(InfoLineKind.Warn, "height pages", "no .ctt height pages were loaded for this island", "read"));
		}

		AppendTerrainMaterial(entries, terrain, point, inside);
		AppendTerrainCoverage(entries, terrain, point, inside);
		AppendWaterInfos(entries, point);
		return ObjectInspector.WithTerrainLog(entries, DebugLog.Snapshot());
	}

	private static void AppendTerrainMaterial(List<InfoEntry> entries, TerrainMesh terrain, Vector3 point, bool inside)
	{
		entries.Add(InfoEntry.Section("MATERIAL"));
		if (terrain.Materials is not { } colors)
		{
			entries.Add(new InfoEntry(InfoLineKind.Error, "material map", "the island's MaterialIDs2 map / material set did not load (see the material lines in the log)", "read"));
			return;
		}
		TerrainMaterialMap map = colors.Map;
		entries.Add(InfoEntry.Field("material set", colors.SetPath));
		float worldX = colors.GridWidth * colors.UnitScale, worldZ = colors.GridHeight * colors.UnitScale;
		if (!inside || worldX <= 0f || worldZ <= 0f || map.Width <= 0 || map.Height <= 0)
		{
			entries.Add(new InfoEntry(InfoLineKind.Note, "material cell", "no material cell at this point (outside the map)", "grid"));
			return;
		}
		int cx = Math.Clamp((int)(point.X / worldX * map.Width), 0, map.Width - 1);
		int cz = Math.Clamp((int)(point.Z / worldZ * map.Height), 0, map.Height - 1);
		TerrainMaterialCell cell = map.GetCell(cx, cz);
		entries.Add(InfoEntry.Field("material cell", F($"({cx}, {cz}) of {map.Width}x{map.Height}, {worldX / map.Width:0.###} m per cell, id block {map.MaterialIdBlockSize}")));
		int total = 0;
		for (int i = 0; i < cell.AlphaWeights.Length; i++)
		{
			total += cell.AlphaWeights[i];
		}
		int dominant = map.GetDominantMaterialId(cx, cz);
		entries.Add(InfoEntry.Field("dominant id", dominant.ToString(CultureInfo.InvariantCulture)));
		for (int slot = 0; slot < cell.MaterialIds.Length && slot < cell.AlphaWeights.Length; slot++)
		{
			int id = cell.MaterialIds[slot];
			int weight = cell.AlphaWeights[slot];
			if (weight <= 0)
			{
				continue;
			}
			IslandMaterial? material = colors.Set?.Materials.FirstOrDefault(m => m.Id == id);
			string share = total > 0 ? F($"{100.0 * weight / total:0.#}%") : "-";
			string term = F($"id {id} (slot {slot}, weight {weight}, {share})");
			if (material == null)
			{
				entries.Add(new InfoEntry(InfoLineKind.Error, term, "the material set has no <Material> with this id", "resolve"));
				continue;
			}
			bool decoded = colors.Surfaces.ContainsKey(id);
			string files = string.Join("; ", material.Textures.Select(t => $"{t.Slot}: {(t.Files.Count > 0 ? t.Files[0] : t.SourceFile + " (no shipped .dds)")}"));
			entries.Add(new InfoEntry(decoded ? InfoLineKind.Ok : InfoLineKind.Warn, term,
				$"{material.TerrainFile ?? "(no FileName)"}{(material.GroundType != null ? $", ground {material.GroundType}" : "")}{(material.ObjectFile != null ? $", object {material.ObjectFile}" : "")} | "
				+ (decoded ? "surface decoded for the bake" : "no decoded surface: this id paints nothing in the bake")
				+ (files.Length > 0 ? " | " + files : ""), decoded ? "decode" : "resolve"));
		}
	}

	private static void AppendTerrainCoverage(List<InfoEntry> entries, TerrainMesh terrain, Vector3 point, bool inside)
	{
		entries.Add(InfoEntry.Section("COVERAGE"));
		if (terrain.MaterialCoverage is not { } coverage)
		{
			entries.Add(new InfoEntry(InfoLineKind.Note, "grit / cliff map", "this island ships no coverage map (Terrain coverage), so BlendTerrainGrit reads the slope rule only", "read"));
			return;
		}
		if (!inside)
		{
			entries.Add(new InfoEntry(InfoLineKind.Note, "grit / cliff", "outside the island grid", "grid"));
			return;
		}
		coverage.Sample(point.X, point.Z, out float grit, out float cliff);
		entries.Add(new InfoEntry(InfoLineKind.Ok, "grit / cliff", F($"grit {grit:0.###}, cliff {cliff:0.###} ({coverage.Width}x{coverage.Height}, {coverage.Source})"), "decode"));
	}

	private static string F(FormattableString value) => FormattableString.Invariant(value);
}
