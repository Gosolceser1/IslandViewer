using System.Numerics;
using IslandEditor.Core.Common;

namespace IslandEditor.Sequence;

/// <summary>
/// One <c>PropGrid/Instances/None</c> entry, unpacked from the parallel arrays the island
/// document carries (B14): <c>Position</c> (3 floats), <c>Rotation</c> (4 floats, quaternion),
/// <c>Scale</c> (3 floats), <c>Color</c> (4 floats, per-instance multiplier) and <c>Index</c>
/// (int32 into <c>PropGrid/FileNames</c>). The values are exposed verbatim. The renderer still
/// rejects non-finite scales, but that is a guard, not an observed case: the 2026-11-07 all-island
/// audit measured 0 non-finite instances in 2,181,668 across all 301 shipped islands
/// (<c>docs/anno1800/audit/SCALE-CROSSREF-2026-11-07.csv</c>).
/// </summary>
public sealed record IslandPropInstance(
	int FileIndex,
	Float3 Position,
	Quaternion Rotation,
	Float3 Scale,
	Vector4 Color,
	bool AdaptTerrainHeight);
