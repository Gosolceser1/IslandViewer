using System.Globalization;
using System.IO;
using System.Numerics;
using IslandEditor.Core.Logging;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped per-model bounding info, read and reported once per island load. The format is
/// <c>&lt;model&gt;.ifo</c> (see <see cref="ModelInfoBounds"/>): every <c>.prp</c>/<c>.cfg</c> model
/// ships a same-stem companion carrying a <c>BoundingBox</c> with Position, Rotation and Extents.
///
/// <para>
/// The viewer currently derives its culling bounds from the mesh vertices
/// (<see cref="RdmMesh.BoundsMin"/>/<see cref="RdmMesh.BoundsMax"/>). Whether the engine uses the
/// <c>.ifo</c> extents for that purpose (or for selection / placement footprint) is NOT traced, so this
/// report reads the companions, counts them and compares the two sources — it does not substitute them.
/// That keeps the codebase honest about which bounds are the engine's and which are ours.
/// </para>
/// </summary>
public sealed partial class PropScene
{
	/// <summary>Reads the <c>.ifo</c> companion of every distinct model descriptor and reports the coverage.</summary>
	internal static void ReportModelInfo(IGameDataSource source, List<PropModel> models)
	{
		HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
		int parsed = 0, empty = 0, missing = 0, compared = 0, differHalf = 0, differFull = 0;
		List<string> examples = [];
		foreach (PropModel model in models)
		{
			if (string.IsNullOrEmpty(model.DescriptorPath) || !seen.Add(model.DescriptorPath))
			{
				continue;
			}
			ModelInfoBounds? info = ModelInfoBounds.Read(source, model.DescriptorPath, out string status);
			if (info == null)
			{
				if (status.StartsWith("no .ifo", StringComparison.Ordinal))
				{
					missing++;
				}
				else
				{
					empty++;
				}
				continue;
			}
			parsed++;
			Vector3 half = (model.Mesh.BoundsMax - model.Mesh.BoundsMin) * 0.5f;
			if (half.LengthSquared() <= 0f || info.Extents.LengthSquared() <= 0f)
			{
				continue;
			}
			compared++;
			float toHalf = Vector3.Distance(half, info.Extents) / MathF.Max(half.Length(), 1e-6f);
			float toFull = Vector3.Distance(half, info.Extents * 0.5f) / MathF.Max(half.Length(), 1e-6f);
			if (toHalf > 0.05f)
			{
				differHalf++;
				if (examples.Count < 3)
				{
					examples.Add($"{Path.GetFileName(info.Path)}: .ifo extents {Fmt(info.Extents)} vs mesh half-extents {Fmt(half)}");
				}
			}
			if (toFull > 0.05f)
			{
				differFull++;
			}
		}
		Log.Omission("RO-MODEL-INFO", "prop.model-info",
			$"model bounds: {parsed:N0} shipped .ifo companion(s) parsed, {empty:N0} empty/unreadable, {missing:N0} model(s) without one; of {compared:N0} compared, the .ifo Extents match the mesh half-extents in {compared - differHalf:N0} and differ in {differHalf:N0} (as full extents: {compared - differFull:N0} match). Which engine consumer reads the .ifo bounds (culling, selection or placement) is UNKNOWN, so the viewer keeps its vertex-derived bounds and this stage stays APPROXIMATE{(examples.Count > 0 ? "; e.g. " + string.Join("; ", examples) : "")}");
	}

	private static string Fmt(Vector3 value) =>
		string.Create(CultureInfo.InvariantCulture, $"({value.X:0.###}, {value.Y:0.###}, {value.Z:0.###})");
}
