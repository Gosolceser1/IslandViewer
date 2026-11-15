using System.Globalization;
using System.Text;

namespace IslandEditor.Sequence;

public static partial class IslandScaleAudit
{
	// --- CSV --------------------------------------------------------------

	private static string Csv(List<ScaleRow> rows)
	{
		string[] columns =
		[
			"island", "ws", "unitScale", "gridWidth", "gridHeight",
			"propInstances", "propScaleMin", "propScaleMax", "propScaleMean",
			"propNonUnit", "propNonFinite", "propDistinctScaleValues",
			"placementInstances", "placementScaleMin", "placementScaleMax", "placementNonUnit",
			"gamedataScaleValues",
		];
		StringBuilder csv = new();
		csv.AppendLine(string.Join(',', columns));
		foreach (ScaleRow row in rows)
		{
			string[] values =
			[
				Quote(row.Path),
				N(row.WorldSize),
				N(row.UnitScale),
				row.GridWidth?.ToString(CultureInfo.InvariantCulture) ?? "NOT FOUND",
				row.GridHeight?.ToString(CultureInfo.InvariantCulture) ?? "NOT FOUND",
				row.PropInstances.ToString(CultureInfo.InvariantCulture),
				N(Min(row.PropComponents)),
				N(Max(row.PropComponents)),
				N(Mean(row.PropComponents)),
				row.PropNonUnit.ToString(CultureInfo.InvariantCulture),
				row.PropNonFinite.ToString(CultureInfo.InvariantCulture),
				row.PropDistinct.ToString(CultureInfo.InvariantCulture),
				row.Placements.ToString(CultureInfo.InvariantCulture),
				N(Min(row.PlacementComponents)),
				N(Max(row.PlacementComponents)),
				row.PlacementNonUnit.ToString(CultureInfo.InvariantCulture),
				Quote(row.PlacementDistinct.Count == 0 ? "NOT FOUND" : string.Join(';', row.PlacementDistinct.Order().Select(Triple))),
			];
			csv.AppendLine(string.Join(',', values));
		}
		return csv.ToString();
	}
}
