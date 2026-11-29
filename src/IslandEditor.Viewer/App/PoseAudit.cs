using System.Globalization;
using System.Numerics;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Viewer;

/// <summary>
/// <c>IslandViewer --pose-audit &lt;game&gt; &lt;mesh.rdm&gt; &lt;clip.rdm&gt;</c>: the pose pipeline's
/// data check, on real shipped files. It builds the joint palettes (<see cref="RdmPose"/>) for the clip's
/// first frame and its midpoint, and prints the palette's deviation from the identity per joint.
///
/// <para>Why the first frame is the check: a shipped clip's first frame is authored at the mesh's bind
/// pose, so a correct convention makes the palette the identity there (measured 0.0° on
/// <c>fishing_boat_lod0 + fishing_boat_walk_01</c> and <c>heavy_10_module_drill_lod0 +
/// heavy_10_module_work01</c>, docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §7.4c). The midpoint is
/// printed beside it so a clip that does not actually move is visible as such.</para>
/// </summary>
public static class PoseAudit
{
	public static int Run(string gameFolder, string meshPath, string clipPath)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		Dictionary<string, RdaFileSystemEntry> byPath = index.Files.ToDictionary(entry => entry.Path, StringComparer.OrdinalIgnoreCase);
		if (!byPath.TryGetValue(meshPath.Replace('\\', '/'), out RdaFileSystemEntry meshEntry))
		{
			Console.WriteLine($"FAILED  pose: {meshPath} is not in the archive");
			return 1;
		}
		if (!byPath.TryGetValue(clipPath.Replace('\\', '/'), out RdaFileSystemEntry clipEntry))
		{
			Console.WriteLine($"FAILED  pose: {clipPath} is not in the archive");
			return 1;
		}
		byte[] meshBytes = reader.Read(meshEntry);
		RdmSkeleton? skeleton = RdmSkeleton.Read(meshBytes, out string meshError);
		if (skeleton == null)
		{
			Console.WriteLine($"FAILED  pose: {meshPath}: {meshError}");
			return 1;
		}
		RdmAnimation? clip = RdmAnimation.Read(reader.Read(clipEntry), clipPath, out string clipError);
		if (clip == null)
		{
			Console.WriteLine($"FAILED  pose: {clipPath}: {clipError}");
			return 1;
		}
		Console.WriteLine($"pose: {meshPath} ({skeleton.Joints.Count} joint(s)) + {clipPath} ({clip.Objects.Count} object(s), {clip.Joints.Count} track(s) on the first, {clip.Duration:0.###} s at {clip.FramesPerSecond} fps)");
		int matched = skeleton.Joints.Count(joint => clip.Objects.Count > 0 && clip.Objects[0].Joints.Any(track => string.Equals(track.Name, joint.Name, StringComparison.Ordinal)));
		Console.WriteLine($"pose: {matched}/{skeleton.Joints.Count} joint(s) are named by a track");
		if (clip.Objects.Count == 0)
		{
			return 1;
		}
		Dictionary<string, RdmAnimationJoint> tracks = clip.Objects[0].Joints.ToDictionary(track => track.Name, StringComparer.Ordinal);
		Report("first frame", 0f, skeleton, tracks, clip);
		Report("midpoint", clip.Duration * 0.5f, skeleton, tracks, clip);
		return 0;
	}

	private static void Report(string label, float time, RdmSkeleton skeleton, IReadOnlyDictionary<string, RdmAnimationJoint> tracks, RdmAnimation clip)
	{
		Matrix4x4[] palette = RdmPose.Palettes(skeleton, tracks, time);
		double sum = 0;
		double max = 0;
		double maxTranslation = 0;
		string worst = "";
		for (int i = 0; i < palette.Length; i++)
		{
			Matrix4x4 matrix = palette[i];
			float trace = matrix.M11 + matrix.M22 + matrix.M33;
			double angle = Math.Acos(Math.Clamp((trace - 1f) * 0.5f, -1.0, 1.0)) * 180.0 / Math.PI;
			double translation = matrix.Translation.Length();
			sum += angle;
			if (angle > max)
			{
				max = angle;
				worst = skeleton.Joints[i].Name;
			}
			maxTranslation = Math.Max(maxTranslation, translation);
		}
		Console.WriteLine($"pose: {label} t={time:0.###} s at {clip.Duration:0.###} s of the first object: palette deviation mean {(sum / palette.Length):0.00}°, max {max:0.00}° (joint '{worst}'), max translation {maxTranslation:0.000}");
		if (time == 0f)
		{
			// The angle is informational. A shipped clip's first frame is a POSE (a resident's idle is
			// ~100° from the T-pose bind), so it cannot be the acceptance test — the playback gate in
			// ShippedModelAnimation uses the joint displacement against the mesh's own bounds instead.
			Console.WriteLine("pose: (the first-frame angle is informational: an idle pose legitimately differs from the bind; the playback gate is the joint displacement against the mesh bounds, ANNO1800-04 §7.4f)");
		}
	}
}