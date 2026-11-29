namespace IslandEditor.Viewer;

/// <summary>
/// Per-process .rdm decode accounting. Every rejection path in Read goes through Reject, which
/// prints one labelled 'rdm skip' line per path+kind (repeats of the same failure are counted,
/// not re-printed) and tallies the kind; ReportSkipSummary prints the aggregate once at the end
/// of asset loading (PropScene.Load) with its scan basis.
/// </summary>
public sealed partial class RdmMesh
{
	private static readonly object SkipLock = new();
	private static int ReadAttempts;
	private static int ReadFailures;
	private static bool SummaryReported;
	private static readonly HashSet<string> AttemptedPaths = new(StringComparer.OrdinalIgnoreCase);
	private static readonly Dictionary<string, int> FailureKinds = new(StringComparer.Ordinal);
	private static readonly HashSet<string> ReportedSkinned = new(StringComparer.OrdinalIgnoreCase);
	private static int SkinnedMeshes;
	private static string? SkinnedExample;
	private static readonly HashSet<string> ReportedU32 = new(StringComparer.Ordinal);

	private static void RecordAttempt(string path)
	{
		lock (SkipLock)
		{
			ReadAttempts++;
			AttemptedPaths.Add(path);
		}
	}

	/// <summary>
	/// Records one failed decode: sets <paramref name="error"/> for the caller, counts the kind for
	/// the process summary, and prints the labelled line once per path+kind.
	/// </summary>
	private static RdmMesh? Reject(string path, string kind, string message, out string error)
	{
		error = message;
		lock (SkipLock)
		{
			ReadFailures++;
			FailureKinds[kind] = FailureKinds.TryGetValue(kind, out int count) ? count + 1 : 1;
			Console.WriteLine($"rdm skip  {path}: {message}");
		}
		return null;
	}

	/// <summary>
	/// The per-process aggregate of every <see cref="Read"/> call: how many .rdm files were
	/// attempted, over how many distinct paths, how many failed, and the failure count per reason
	/// kind. Printed once, at the end of asset loading.
	/// </summary>
	public static void ReportSkipSummary()
	{
		lock (SkipLock)
		{
			if (SummaryReported)
			{
				return;
			}
			SummaryReported = true;
			if (ReadAttempts == 0)
			{
				return;
			}
			string kinds = FailureKinds.Count == 0
				? "no failures"
				: string.Join(", ", FailureKinds
					.OrderByDescending(pair => pair.Value)
					.ThenBy(pair => pair.Key, StringComparer.Ordinal)
					.Select(pair => $"{pair.Value} {pair.Key}"));
			Console.WriteLine($"rdm      {ReadAttempts} .rdm decode attempt(s) over {AttemptedPaths.Count} distinct path(s) this process (PropGrid .prp meshes + placement .cfg/.prp chains), {ReadFailures} failed - {kinds}; each failure printed as 'rdm skip'");
			if (SkinnedMeshes > 0)
			{
				Console.WriteLine($"RenderOmission  placement skinned meshes: {SkinnedMeshes} mesh(es) carry a skin payload (bone indices/weights) and are drawn in bind pose; no skeleton evaluation or animation is applied (docs/anno1800/island/PROP-MODELS.md section 4.2). Example: {SkinnedExample}");
			}
		}
	}

	/// <summary>
	/// A skinned draw mesh is decoded (bind pose) rather than rejected — the towers, quays and
	/// boats of this island ship skinned and must keep drawing — but what the viewer does not do
	/// with the skeleton is reported once per path: fishing_boat_lod0.rdm carries root+0x0C skin
	/// payload 0xF38B (block count 1, stride 32, whose record points at a 15-record × 84-byte
	/// block whose layout is not established — inferred bone records from the matrix-shaped
	/// payload), meta+0x18 skeletonIndex 0 (not -1) and an I-semantic (bone index) descriptor
	/// with count 1, i.e. one bone index per vertex.
	/// </summary>
	private static void RecordSkinned(string path, int skeletonIndex)
	{
		// meta+0x18 skeletonIndex is read into RdmMesh.SkeletonIndex (2026-11-29); the skin block header
		// and the W/I descriptor summary are still not stored (no side effect).
		lock (SkipLock)
		{
			if (ReportedSkinned.Add(path))
			{
				SkinnedMeshes++;
				SkinnedExample ??= $"{path} (skeletonIndex {skeletonIndex})";
			}
		}
	}

	/// <summary>
	/// Reports once per process what a u32 index block means for this mesh: the shipped element type 5
	/// carries indices above the u16 range whenever the vertex count exceeds 65 535, which is exactly
	/// the class of mesh (monuments, hangars, detail decals) the old u16-only gate rejected.
	/// </summary>
	private static void ReportU32IndicesOnce(string path, uint[] indices)
	{
		uint max = 0;
		foreach (uint index in indices)
		{
			max = Math.Max(max, index);
		}
		if (max > ushort.MaxValue && ReportedU32.Add(path))
		{
			Console.WriteLine($"rdm      {path}: index elementType 5 (u32), max index {max:N0} exceeds the u16 range; uploaded as R32_UINT");
		}
	}
}
