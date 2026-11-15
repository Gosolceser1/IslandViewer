using System.Numerics;
using System.Text;

namespace IslandEditor.Sequence;

public static partial class IslandScaleAudit
{
	// --- report -----------------------------------------------------------

	private static string Report(
		List<ScaleRow> rows,
		List<string> failures,
		Population population,
		Dictionary<string, PropAggregate> aggregates,
		List<OversizedProp> oversized,
		int islandCount)
	{
		StringBuilder report = new();
		report.AppendLine("# Scale cross-reference — every shipped island");
		report.AppendLine();
		report.AppendLine($"- islands in the index: {islandCount:N0}; audited: {rows.Count:N0}; failed to load: {failures.Count:N0}");
		report.AppendLine($"- prop instances: {population.PropInstances:N0}; finite scale components: {population.PropFiniteComponents:N0}; non-finite instances (excluded from ranges): {population.PropNonFinite:N0}");
		report.AppendLine($"- placement objects: {population.Placements:N0}; with a shipped scale: {population.PlacementScaled:N0}; without: {population.PlacementMissingScale:N0}; unparsable: {population.PlacementMalformedScale:N0}");
		report.AppendLine();
		report.AppendLine("Sources: `rd3d.data` `Terrain/GridWidth`·`Terrain/UnitScale` and `PropGrid/Instances/None/Scale`;");
		report.AppendLine("`gamedata.data` `AreaObjectManager/*/objects/*/Mesh/Scale` (or `Prop/Scale`); mesh extents from");
		report.AppendLine("`.rdm` `meta+0x1C`/`meta+0x28` (`docs/anno1800/island/PROP-MODELS.md` §4.3). No value is typed in.");
		report.AppendLine();

		report.AppendLine("## Prop-scale distribution (all three axes of every finite instance)");
		report.AppendLine();
		report.AppendLine("| bucket | prop components | placement components |");
		report.AppendLine("|---|---:|---:|");
		for (int i = 0; i < HistogramLabels.Length; i++)
		{
			report.AppendLine($"| {HistogramLabels[i]} | {population.PropHistogram[i]:N0} | {population.PlacementHistogram[i]:N0} |");
		}
		report.AppendLine();

		report.AppendLine("## Per-island ranges");
		report.AppendLine();
		report.AppendLine($"- prop scale range over the whole population: {N(Min(rows.SelectMany(row => row.PropComponents).ToList()))} .. {N(Max(rows.SelectMany(row => row.PropComponents).ToList()))}");
		report.AppendLine($"- prop scale mean over the whole population: {N(Mean(rows.SelectMany(row => row.PropComponents).ToList()))}");
		report.AppendLine($"- islands with every prop instance at unit scale: {rows.Count(row => row.PropInstances > 0 && row.PropNonUnit == 0):N0} of {rows.Count(row => row.PropInstances > 0):N0} islands that carry props");
		report.AppendLine($"- islands with any prop scale outside [0.5, 2.0]: {population.PropOutsideIslands.Count:N0}");
		report.AppendLine();

		report.AppendLine("## Scale against the island frame");
		report.AppendLine();
		report.AppendLine("`ws = GridWidth · UnitScale`. Pearson r is over islands, using the island's mean prop scale.");
		report.AppendLine();
		report.AppendLine("| pair | r | n |");
		report.AppendLine("|---|---:|---:|");
		AddCorrelation(report, "prop mean ~ ws", rows.Where(row => row.PropInstances > 0 && row.WorldSize != null).Select(row => ((double)row.WorldSize!.Value, (double)Mean(row.PropComponents)!.Value)));
		AddCorrelation(report, "prop mean ~ unitScale", rows.Where(row => row.PropInstances > 0 && row.UnitScale != null).Select(row => ((double)row.UnitScale!.Value, (double)Mean(row.PropComponents)!.Value)));
		AddCorrelation(report, "prop mean ~ gridWidth", rows.Where(row => row.PropInstances > 0 && row.GridWidth != null).Select(row => ((double)row.GridWidth!.Value, (double)Mean(row.PropComponents)!.Value)));
		AddCorrelation(report, "placement mean ~ ws", rows.Where(row => row.PlacementComponents.Count > 0 && row.WorldSize != null).Select(row => ((double)row.WorldSize!.Value, (double)Mean(row.PlacementComponents)!.Value)));
		AddCorrelation(report, "placement mean ~ unitScale", rows.Where(row => row.PlacementComponents.Count > 0 && row.UnitScale != null).Select(row => ((double)row.UnitScale!.Value, (double)Mean(row.PlacementComponents)!.Value)));
		report.AppendLine();

		report.AppendLine("### By world size");
		report.AppendLine();
		report.AppendLine("| ws | islands | prop instances | prop min | prop max | prop mean | placement mean |");
		report.AppendLine("|---:|---:|---:|---:|---:|---:|---:|");
		foreach (IGrouping<float, ScaleRow> group in rows.Where(row => row.WorldSize != null).GroupBy(row => row.WorldSize!.Value).OrderBy(group => group.Key))
		{
			List<float> components = group.SelectMany(row => row.PropComponents).ToList();
			List<float> placement = group.SelectMany(row => row.PlacementComponents).ToList();
			report.AppendLine($"| {N(group.Key)} | {group.Count()} | {group.Sum(row => row.PropInstances):N0} | {N(Min(components))} | {N(Max(components))} | {N(Mean(components))} | {N(Mean(placement))} |");
		}
		report.AppendLine();

		report.AppendLine("### By unit scale");
		report.AppendLine();
		report.AppendLine("| unitScale | islands | ws values | prop mean | placement mean |");
		report.AppendLine("|---:|---:|---|---:|---:|");
		foreach (IGrouping<float, ScaleRow> group in rows.Where(row => row.UnitScale != null).GroupBy(row => row.UnitScale!.Value).OrderBy(group => group.Key))
		{
			List<float> components = group.SelectMany(row => row.PropComponents).ToList();
			List<float> placement = group.SelectMany(row => row.PlacementComponents).ToList();
			string sizes = string.Join(", ", group.Select(row => row.WorldSize).Where(value => value != null).Distinct().Order().Select(value => N(value)));
			report.AppendLine($"| {N(group.Key)} | {group.Count()} | {sizes} | {N(Mean(components))} | {N(Mean(placement))} |");
		}
		report.AppendLine();

		report.AppendLine("## Islands with a prop scale outside [0.5, 2.0]");
		report.AppendLine();
		if (population.PropOutsideIslands.Count == 0)
		{
			report.AppendLine("None.");
		}
		else
		{
			report.AppendLine("| island | ws | prop instances | prop min | prop max | prop non-unit | distinct values |");
			report.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
			foreach (ScaleRow row in rows.Where(row => population.PropOutsideIslands.Contains(row.Path)).OrderBy(row => row.Path))
			{
				report.AppendLine($"| `{row.Path}` | {N(row.WorldSize)} | {row.PropInstances:N0} | {N(Min(row.PropComponents))} | {N(Max(row.PropComponents))} | {row.PropNonUnit:N0} | {row.PropDistinct:N0} |");
			}
		}
		report.AppendLine();

		report.AppendLine("## Prop world size — bounds × instance scale");
		report.AppendLine();
		report.AppendLine($"The {oversized.Count} prop file(s) that occur on the most islands, selected by measured occurrence.");
		report.AppendLine("`height` = `(boundsMax.y − boundsMin.y) · |scale.y|`; `footprint` = the larger of the X and Z extents.");
		report.AppendLine();
		foreach (OversizedProp prop in oversized)
		{
			report.AppendLine($"### `{prop.PropFile}`");
			report.AppendLine();
			report.AppendLine($"- islands: {prop.Aggregate.Islands.Count:N0}; instances: {prop.Aggregate.Instances:N0}; distinct scale values: {prop.Aggregate.Scales.Count:N0}");
			report.AppendLine($"- mesh: `{prop.Mesh ?? "NOT FOUND"}`");
			Vector3? extent = prop.Extent;
			if (extent is { } box)
			{
				report.AppendLine($"- mesh extent (`meta+0x1C`/`+0x28`): ({N(box.X)}, {N(box.Y)}, {N(box.Z)}) WS");
			}
			if (prop.Problem != null || prop.World == null)
			{
				report.AppendLine($"- {prop.Problem ?? "NOT FOUND: no instance was measured"}");
				report.AppendLine();
				continue;
			}
			PropWorld world = prop.World;
			Weighted height = world.Heights;
			Weighted footprint = world.Footprints;
			report.AppendLine($"- height WS: min {N(height.Min)} p25 {N(height.Quantile(0.25f))} median {N(height.Median)} p75 {N(height.Quantile(0.75f))} mean {N(height.Mean)} max {N(height.Max)}");
			report.AppendLine($"- footprint WS: min {N(footprint.Min)} median {N(footprint.Median)} mean {N(footprint.Mean)} max {N(footprint.Max)}");
			report.AppendLine($"- height / ws: min {N(world.MinFraction)} mean {N(world.MeanFraction)} max {N(world.MaxFraction)}");
			report.AppendLine($"- distinct world heights: {world.Heights.Distinct:N0} across {world.Count:N0} instance(s) — the world size is {(world.Heights.Distinct == 1 ? "constant, so the scale normalises this prop" : "not constant, so the per-instance scale changes the world size")}");
			if (height.Min is { } low && height.Max is { } high && low > 0f)
			{
				report.AppendLine($"- max/min height ratio: {N(high / low)}");
			}
			report.AppendLine();
			report.AppendLine("Most frequent scales for this prop:");
			report.AppendLine();
			report.AppendLine("| scale | instances | height WS | footprint WS |");
			report.AppendLine("|---|---:|---:|---:|");
			foreach (KeyValuePair<(float X, float Y, float Z), int> entry in prop.Aggregate.Scales
				.OrderByDescending(entry => entry.Value)
				.ThenBy(entry => entry.Key)
				.Take(8))
			{
				float scaleHeight = extent is { } size ? size.Y * MathF.Abs(entry.Key.Y) : float.NaN;
				float scaleFootprint = extent is { } size2 ? MathF.Max(size2.X * MathF.Abs(entry.Key.X), size2.Z * MathF.Abs(entry.Key.Z)) : float.NaN;
				report.AppendLine($"| {Triple(entry.Key)} | {entry.Value:N0} | {N(scaleHeight)} | {N(scaleFootprint)} |");
			}
			report.AppendLine();
			report.AppendLine("World-height distribution (equal-width buckets over the measured min..max):");
			report.AppendLine();
			report.AppendLine("| height WS from | to | instances |");
			report.AppendLine("|---:|---:|---:|");
			foreach ((float From, float To, long Count) bucket in world.Heights.Histogram())
			{
				report.AppendLine($"| {N(bucket.From)} | {N(bucket.To)} | {bucket.Count:N0} |");
			}
			report.AppendLine();
			report.AppendLine("The same prop against each island frame it occurs in:");
			report.AppendLine();
			report.AppendLine("| ws | instances | mean height WS | mean height / ws |");
			report.AppendLine("|---:|---:|---:|---:|");
			foreach (KeyValuePair<float, (double HeightSum, long Count)> entry in world.ByWorldSize.OrderBy(entry => entry.Key))
			{
				double meanHeight = entry.Value.HeightSum / entry.Value.Count;
				report.AppendLine($"| {N(entry.Key)} | {entry.Value.Count:N0} | {N((float)meanHeight)} | {N((float)(meanHeight / entry.Key))} |");
			}
			report.AppendLine();
		}

		report.AppendLine("## Scale values the gamedata carries");
		report.AppendLine();
		report.AppendLine("| scale | islands carrying it |");
		report.AppendLine("|---|---:|");
		Dictionary<(float, float, float), int> placementScales = new();
		foreach (ScaleRow row in rows)
		{
			foreach ((float, float, float) scale in row.PlacementDistinct)
			{
				placementScales[scale] = placementScales.GetValueOrDefault(scale) + 1;
			}
		}
		const int ScaleTableBudget = 25;
		foreach (KeyValuePair<(float, float, float), int> entry in placementScales
			.OrderByDescending(entry => entry.Value)
			.ThenBy(entry => entry.Key)
			.Take(ScaleTableBudget))
		{
			report.AppendLine($"| {Triple(entry.Key)} | {entry.Value:N0} |");
		}
		if (placementScales.Count > ScaleTableBudget)
		{
			report.AppendLine();
			report.AppendLine($"{placementScales.Count - ScaleTableBudget:N0} further distinct scale value(s) are not listed here; the CSV's `gamedataScaleValues` column carries the full set per island.");
		}
		report.AppendLine();
		report.AppendLine("`placementInstances` in the CSV counts every object the island's `gamedata.data` carries; the range and");
		report.AppendLine("`placementNonUnit` cover only the objects that actually ship a `<Mesh><Scale>` or `<Prop><Scale>`. An");
		report.AppendLine("object without one uses the engine's own `Vector3.One` (`IslandGameObject.Read`, `Floats.Scale ?? 1`) and");
		report.AppendLine($"is counted separately: {population.PlacementMissingScale:N0} object(s) on this population.");

		if (population.MalformedSamples.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("### Unparsable placement scales");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string sample in population.MalformedSamples)
			{
				report.AppendLine(sample);
			}
			report.AppendLine("```");
		}

		if (population.OutlierSamples.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("### Placement scales above the reporting threshold");
			report.AppendLine();
			report.AppendLine($"{population.OutlierScaled:N0} placement(s) parse to a component larger than {N(OutlierMagnitude)}. The raw shipped");
			report.AppendLine("text is printed so the parse can be judged; the values are not clamped and are still in the CSV.");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string sample in population.OutlierSamples)
			{
				report.AppendLine(sample);
			}
			report.AppendLine("```");
		}

		report.AppendLine();
		report.AppendLine("## The hex text form and the shipped reader");
		report.AppendLine();
		report.AppendLine($"{population.HexFormPlacements:N0} of {population.PlacementScaled:N0} scaled placement(s) ship their scale as a raw 24-hex-digit");
		report.AppendLine("FileDB float3 payload instead of decimal text. The XML converter writes those bytes in file");
		report.AppendLine("order (little-endian), so `0000803F0000803F0000803F` is `1.0 1.0 1.0`. The shipped");
		report.AppendLine("`IslandPlacementAssets.TryParseHexFloats` assembles each 8-digit group big-endian, so it reads");
		report.AppendLine($"that identity payload as `2.35e-41` (printed as `0` in a `0.######` format). {population.HexFormMisread:N0} of the");
		report.AppendLine("hex-form placements therefore decode differently from the bytes the game ships. The audit decodes");
		report.AppendLine("them little-endian for every number above; the shipped reader is unchanged.");
		if (population.HexFormSamples.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("```");
			foreach (string sample in population.HexFormSamples)
			{
				report.AppendLine(sample);
			}
			report.AppendLine("```");
		}

		if (failures.Count > 0)
		{
			report.AppendLine();
			report.AppendLine("## Load failures");
			report.AppendLine();
			report.AppendLine("```");
			foreach (string failure in failures)
			{
				report.AppendLine(failure);
			}
			report.AppendLine("```");
		}
		return report.ToString();
	}

	private static void AddCorrelation(StringBuilder report, string label, IEnumerable<(double X, double Y)> points)
	{
		(double R, int N)? correlation = Pearson(points);
		report.AppendLine(correlation is { } value ? $"| {label} | {Corr(value.R)} | {value.N:N0} |" : $"| {label} | n/a (constant or fewer than 3 islands) | — |");
	}
}
