using System.Numerics;

namespace IslandEditor.Sequence;

public static partial class IslandScaleAudit
{
	// --- records ----------------------------------------------------------

	private sealed record ScaleRow(
		string Path,
		float? WorldSize,
		float? UnitScale,
		int? GridWidth,
		int? GridHeight,
		int PropInstances,
		List<float> PropComponents,
		int PropNonUnit,
		int PropNonFinite,
		int PropDistinct,
		int Placements,
		List<float> PlacementComponents,
		int PlacementNonUnit,
		int PlacementMissing,
		int PlacementMalformed,
		HashSet<(float, float, float)> PlacementDistinct);

	private sealed record OversizedProp(
		string PropFile,
		PropAggregate Aggregate,
		string? Mesh,
		Vector3? Extent,
		PropWorld? World,
		string? Problem);
}
