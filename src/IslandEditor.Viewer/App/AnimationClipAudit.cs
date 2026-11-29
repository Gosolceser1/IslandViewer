using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Viewer;

/// <summary>
/// <c>IslandViewer --animation-audit &lt;game&gt; [tsv]</c>: reads every shipped <c>.rdm</c> through the
/// clip reader (<see cref="RdmAnimation.Read"/>) and reports the whole clip population, plus the mesh /
/// clip split the viewer's own classifier makes.
///
/// <para>The scan is over the archive index, not over the clips a config names, so a clip nobody
/// references is still counted. The format is <c>docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md</c>
/// §7.4a (root <c>+0x10</c> <c>metaAnim</c>, 48-byte record, 24-byte track, 32-byte key); this audit is
/// the evidence that the reader accepts every shipped production of it, and it names every file it
/// rejects with the reader's own reason.</para>
///
/// <para>Two cross-checks are reported, not enforced: the record's duration in ms against the last key
/// time (they agree to within one authored frame on a well-formed clip) and the authoring frame rate
/// (15 on every measured clip). A mismatch is printed as a warning row, never repaired.</para>
/// </summary>
public static class AnimationClipAudit
{
	public static int Run(string gameFolder, string? tsvPath)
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

		List<RdaFileSystemEntry> files = index.Files
			.Where(file => file.Path.EndsWith(".rdm", StringComparison.OrdinalIgnoreCase))
			.OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
			.ToList();
		Console.WriteLine($"animation: {files.Count:N0} shipped .rdm file(s)");

		List<string> rows = new()
		{
			"path,bytes,kind,objects,tracks,keys,duration_ms,fps,last_key_s,status"
		};
		Dictionary<int, int> frameRates = new();
		Dictionary<string, int> rejections = new(StringComparer.Ordinal);
		int meshes = 0;
		int clips = 0;
		int clipObjects = 0;
		int clipTracks = 0;
		int clipKeys = 0;
		int multiObject = 0;
		int durationMismatch = 0;
		int duplicates = 0;
		int unframed = 0;
		int failed = 0;
		int readErrors = 0;
		string? firstFailure = null;
		string? firstMismatch = null;
		long bytes = 0;
		HashSet<string> clipPaths = new(StringComparer.OrdinalIgnoreCase);
		foreach (RdaFileSystemEntry entry in files)
		{
			byte[] data;
			try
			{
				data = reader.Read(entry);
			}
			catch (Exception ex)
			{
				readErrors++;
				rows.Add($"{entry.Path},0,unreadable,0,0,0,0,0,0,{Csv(ex.Message)}");
				continue;
			}
			bytes += data.Length;
			RootRefs(data, out int meta, out int metaAnim);
			if (meta != 0)
			{
				meshes++;
				continue;
			}
			if (metaAnim == 0)
			{
				unframed++;
				rows.Add($"{entry.Path},{data.Length},no-meta-no-metaAnim,0,0,0,0,0,0,root has neither block");
				continue;
			}
			clips++;
			clipPaths.Add(entry.Path);
			RdmAnimation? clip = RdmAnimation.Read(data, entry.Path, out string error);
			if (clip == null)
			{
				failed++;
				firstFailure ??= $"{entry.Path}: {error}";
				string kind = error.Contains("string block", StringComparison.Ordinal) ? "string-block"
					: error.Contains("metaAnim", StringComparison.Ordinal) ? "metaAnim"
					: error.Contains("track block", StringComparison.Ordinal) ? "track-block"
					: error.Contains("key block", StringComparison.Ordinal) ? "key-block"
					: error.Contains("binary-searches", StringComparison.Ordinal) ? "unsorted-keys"
					: error.Contains("not finite", StringComparison.Ordinal) ? "not-finite"
					: "other";
				rejections[kind] = rejections.GetValueOrDefault(kind) + 1;
				rows.Add($"{entry.Path},{data.Length},REJECTED,0,0,0,0,0,0,{Csv(error)}");
				continue;
			}
			int objects = clip.Objects.Count;
			int tracks = clip.Objects.Sum(item => item.Joints.Count);
			int keys = clip.Objects.Sum(item => item.KeyCount);
			clipObjects += objects;
			clipTracks += tracks;
			clipKeys += keys;
			if (objects > 1)
			{
				multiObject++;
			}
			foreach (RdmAnimationObject item in clip.Objects)
			{
				frameRates[item.FramesPerSecond] = frameRates.GetValueOrDefault(item.FramesPerSecond) + 1;
				float lastKey = item.LastKeyTime;
				float tolerance = item.FramesPerSecond > 0 ? 2f / item.FramesPerSecond : 0.05f;
				if (MathF.Abs(item.Duration - lastKey) > tolerance)
				{
					durationMismatch++;
					firstMismatch ??= $"{entry.Path}: duration {item.Duration:0.###} s, last key {lastKey:0.###} s, {item.FramesPerSecond} fps";
				}
				if (item.Joints.Select(track => track.Name).Distinct(StringComparer.Ordinal).Count() != item.Joints.Count)
				{
					duplicates++;
				}
			}
			rows.Add($"{entry.Path},{data.Length},clip,{objects},{tracks},{keys},{clip.Objects[0].DurationMilliseconds},{clip.Objects[0].FramesPerSecond},{clip.Objects[0].LastKeyTime.ToString("0.####", CultureInfo.InvariantCulture)},ok");
		}

		if (tsvPath != null)
		{
			File.WriteAllLines(tsvPath, rows, new UTF8Encoding(false));
			Console.WriteLine($"animation: tsv -> {Path.GetFullPath(tsvPath)}");
		}
		CfgCensus(index, reader, clipPaths, out string cfgLine);
		Console.WriteLine(cfgLine);
		Console.WriteLine($"animation: {files.Count:N0} file(s), {bytes:N0} B; {meshes:N0} mesh(es), {clips:N0} clip(s), {unframed} with neither block, {readErrors} unreadable");
		Console.WriteLine($"animation: {clipObjects:N0} object record(s) ({multiObject:N0} clip(s) with >1), {clipTracks:N0} track(s), {clipKeys:N0} key(s)");
		Console.WriteLine($"animation: frame rates {string.Join(", ", frameRates.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} fps x{pair.Value}"))}; duration/last-key mismatches {durationMismatch}; duplicate track names {duplicates}");
		if (failed > 0)
		{
			Console.WriteLine($"FAILED  animation: {failed} clip(s) reject: {string.Join(", ", rejections.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} x{pair.Value}"))}");
			Console.WriteLine($"FAILED  animation: first reject {firstFailure}");
		}
		if (firstMismatch != null)
		{
			Console.WriteLine($"WARNING animation: first duration mismatch {firstMismatch}");
		}
		bool pass = failed == 0 && readErrors == 0;
		Console.WriteLine($"{(pass ? "PASS" : "FAIL")}    animation: {clips - failed:N0}/{clips:N0} clip(s) read");
		return pass ? 0 : 1;
	}

	/// <summary>
	/// The config side of the census: how many shipped <c>.cfg</c> carry <c>&lt;Animations&gt;</c>, how many
	/// MODEL entries they hold, whether each named clip resolves to a shipped clip file, and whether the
	/// mesh the same MODEL names carries a skin block (which decides whether playing the clip needs the
	/// skeleton pose or is a rigid-mesh clip).
	/// </summary>
	private static void CfgCensus(RdaFileSystem index, RdaFileSystemReader reader, HashSet<string> clipPaths, out string line)
	{
		Dictionary<string, RdaFileSystemEntry> byPath = index.Files.ToDictionary(entry => entry.Path, StringComparer.OrdinalIgnoreCase);
		Dictionary<string, bool?> skin = new(StringComparer.OrdinalIgnoreCase);
		int configs = 0;
		int withAnimations = 0;
		int models = 0;
		int entries = 0;
		int resolved = 0;
		int missing = 0;
		int skinned = 0;
		int rigid = 0;
		int unread = 0;
		string? firstMissing = null;
		foreach (RdaFileSystemEntry entry in index.Files.Where(entry => entry.Path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)))
		{
			byte[] data;
			try
			{
				data = reader.Read(entry);
			}
			catch (Exception)
			{
				unread++;
				continue;
			}
			ObjectConfig? config = ObjectConfig.Read(data, entry.Path, out _);
			if (config == null)
			{
				continue;
			}
			configs++;
			bool any = false;
			foreach (ObjectModel model in config.Models)
			{
				if (model.Animations.Count == 0)
				{
					continue;
				}
				any = true;
				models++;
				bool hasSkin = MeshHasSkin(model.FileName) == true;
				foreach (ObjectAnimation animation in model.Animations)
				{
					entries++;
					if (!clipPaths.Contains(animation.FileName))
					{
						missing++;
						firstMissing ??= $"{entry.Path} -> {animation.FileName}";
						continue;
					}
					resolved++;
					if (hasSkin)
					{
						skinned++;
					}
					else
					{
						rigid++;
					}
				}
			}
			if (any)
			{
				withAnimations++;
			}
		}
		line = $"animation: cfgs: {configs:N0} read, {withAnimations:N0} carry <Animations>; {models:N0} MODEL(s) name {entries:N0} clip entr(ies): {resolved:N0} resolve to a shipped clip, {missing:N0} missing; of the resolved, {skinned:N0} on a skinned mesh (needs the pose bind), {rigid:N0} on a rigid mesh; {unread} unreadable"
			+ (firstMissing == null ? "" : $"; first missing {firstMissing}");

		bool? MeshHasSkin(string path)
		{
			if (skin.TryGetValue(path, out bool? cached))
			{
				return cached;
			}
			bool? result = null;
			if (byPath.TryGetValue(path, out RdaFileSystemEntry meshEntry))
			{
				try
				{
					byte[] bytes = reader.Read(meshEntry);
					if (bytes.Length >= 0x20 && bytes[0] == (byte)'R' && bytes[1] == (byte)'D' && bytes[2] == (byte)'M')
					{
						int root = (int)BitConverter.ToUInt32(bytes, 0x10);
						if (root >= 0x1C && root + 0x10 <= bytes.Length)
						{
							result = BitConverter.ToUInt32(bytes, root + 0x0C) != 0;
						}
					}
				}
				catch (Exception)
				{
					result = null;
				}
			}
			skin[path] = result;
			return result;
		}
	}

	/// <summary>The root record's mesh block and clip block pointers (0 = absent).</summary>
	private static void RootRefs(byte[] data, out int meta, out int metaAnim)
	{
		meta = 0;
		metaAnim = 0;
		if (data.Length < 0x20 || data[0] != (byte)'R' || data[1] != (byte)'D' || data[2] != (byte)'M')
		{
			return;
		}
		int root = (int)BitConverter.ToUInt32(data, 0x10);
		if (root < 0x1C || root + 0x14 > data.Length)
		{
			return;
		}
		meta = (int)BitConverter.ToUInt32(data, root + 0x04);
		metaAnim = (int)BitConverter.ToUInt32(data, root + 0x10);
	}

	private static string Csv(string text) => '"' + text.Replace("\"", "\"\"", StringComparison.Ordinal) + '"';
}
