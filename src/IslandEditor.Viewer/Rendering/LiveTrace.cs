using System.Globalization;
using System.Text.RegularExpressions;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The LIVE TRACE section of a click report: for every game file the report names, this run's recorded operations on
/// it (find / probe / read / resolve / decode / upload), with result, loading stage, status, size, time and caller, from
/// the trace writer's per-file index (<see cref="Log.TraceFor"/>). It replaces the load-time log text a click used to
/// list: nothing here is a canned sentence - every row is an operation that happened.
/// </summary>
internal static partial class LiveTrace
{
	[GeneratedRegex(@"data/[\w./\-]+?\.(dds|tmc|ctt|xml|cfg|prp|brp|rdm|psd|png|tga|a7m|a7minfo|fxo|rdp|ifo|fc|cdf|rd3d\.data)(\|rd3d\.data)?", RegexOptions.IgnoreCase)]
	private static partial Regex GamePath();

	[GeneratedRegex(@"data[\\/][\w./\\\-]+?\.(dds|xml|cfg|prp|brp|rdm|psd|png|tga|rdp|ifo|fc|cdf|anm|rdl|rdx|fxo|txt)\b", RegexOptions.IgnoreCase)]
	private static partial Regex DeclaredPath();

	private static readonly string[] Followed = [".cfg", ".prp", ".fc", ".cdf"];

	/// <summary>
	/// OBJECT DEPENDENCIES: every file the object's own documents declare (read from the archive at the click, nested
	/// .cfg / .prp / .fc / .cdf followed), each judged by this run's trace: loaded (OK), requested but missed or found
	/// but never read (ERROR), or never requested at all (WARN). Nothing the object comes with is skipped.
	/// </summary>
	public static List<InfoEntry> AppendDependencies(IReadOnlyList<InfoEntry> entries, string rootDocument, Func<string, byte[]?>? read)
	{
		List<InfoEntry> result = [.. entries, InfoEntry.Section("OBJECT DEPENDENCIES (declared by its own files, checked against this run)")];
		if (read == null)
		{
			result.Add(new InfoEntry(InfoLineKind.Error, rootDocument, "no archive reader in this run, so the object's documents cannot be read", "read"));
			return result;
		}
		SortedDictionary<string, string> declared = new(StringComparer.OrdinalIgnoreCase);
		Queue<(string Path, int Depth)> documents = new([(rootDocument.Replace('\\', '/'), 0)]);
		HashSet<string> opened = new(StringComparer.OrdinalIgnoreCase);
		while (documents.TryDequeue(out (string Path, int Depth) doc))
		{
			if (!opened.Add(doc.Path) || read(doc.Path) is not { } bytes)
			{
				continue;
			}
			string text = System.Text.Encoding.UTF8.GetString(bytes);
			foreach (Match match in DeclaredPath().Matches(text))
			{
				string path = match.Value.Replace('\\', '/');
				declared.TryAdd(path, doc.Path);
				if (doc.Depth < 3 && Followed.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
				{
					documents.Enqueue((path, doc.Depth + 1));
				}
			}
		}
		int ok = 0, missing = 0, never = 0;
		foreach ((string path, string from) in declared)
		{
			(InfoLineKind kind, string verdict) = Judge(path);
			ok += kind == InfoLineKind.Ok ? 1 : 0;
			missing += kind == InfoLineKind.Error ? 1 : 0;
			never += kind == InfoLineKind.Warn ? 1 : 0;
			result.Add(new InfoEntry(kind, path, $"{verdict} | declared in {from} [TRACE]", "dependency"));
		}
		result.Add(new InfoEntry(missing > 0 ? InfoLineKind.Error : never > 0 ? InfoLineKind.Warn : InfoLineKind.Ok, "dependencies",
			$"{declared.Count} file(s) declared by {opened.Count} document(s): {ok} loaded, {missing} missed or never read, {never} never requested by the viewer [TRACE]", "dependency"));
		return result;
	}

	/// <summary>
	/// The same check for every object root of the scene, at the end of the session: writes dependencies.tsv (root,
	/// declaring document, file, verdict, detail) to the run folder and logs one summary per verdict and file type.
	/// </summary>
	public static void AuditScene(IEnumerable<string> roots, Func<string, byte[]?>? read)
	{
		if (read == null || Log.RunDirectory is not { } folder)
		{
			return;
		}
		Dictionary<string, (InfoLineKind Kind, string Verdict, string From)> files = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, HashSet<string>> rootsOf = new(StringComparer.OrdinalIgnoreCase);
		int rootCount = 0;
		foreach (string root in roots.Where(r => !string.IsNullOrEmpty(r)).Distinct(StringComparer.OrdinalIgnoreCase))
		{
			rootCount++;
			foreach (InfoEntry entry in AppendDependencies([], root, read))
			{
				if (entry.Stage != "dependency" || entry.Term == "dependencies")
				{
					continue;
				}
				string from = entry.Value.Contains("| declared in ", StringComparison.Ordinal) ? entry.Value[(entry.Value.IndexOf("| declared in ", StringComparison.Ordinal) + 14)..].Replace(" [TRACE]", "") : "";
				files.TryAdd(entry.Term, (entry.Kind, entry.Value.Split(" | ")[0], from));
				(rootsOf.TryGetValue(entry.Term, out HashSet<string>? set) ? set : rootsOf[entry.Term] = new(StringComparer.OrdinalIgnoreCase)).Add(root);
			}
		}
		string tsv = Path.Combine(folder, "dependencies.tsv");
		using (StreamWriter writer = new(tsv))
		{
			writer.WriteLine("verdict\tfile\textension\tobjects\tfirst_object\tdeclared_in\tdetail");
			foreach ((string file, (InfoLineKind kind, string verdict, string from)) in files.OrderBy(pair => pair.Value.Kind).ThenBy(pair => pair.Key, StringComparer.Ordinal))
			{
				string word = verdict.Split(':')[0];
				writer.WriteLine(string.Join('\t', word, file, Path.GetExtension(file).ToLowerInvariant(), rootsOf[file].Count, rootsOf[file].First(), from, verdict.Replace('\t', ' ')));
			}
		}
		var groups = files.GroupBy(pair => (Verdict: pair.Value.Verdict.Split(':')[0], Ext: Path.GetExtension(pair.Key).ToLowerInvariant()))
			.OrderBy(group => group.Key.Verdict).ThenByDescending(group => group.Count());
		string summary = string.Join("; ", groups.Select(group => $"{group.Key.Verdict} {group.Key.Ext} {group.Count()}"));
		int bad = files.Count(pair => pair.Value.Kind != InfoLineKind.Ok);
		string text = $"object dependencies: {rootCount} object root(s) declare {files.Count:N0} distinct file(s), {bad:N0} not loaded by this run - {summary} -> {tsv}";
		if (bad > 0)
		{
			Log.NotFound("NF-OBJECT-DEPENDENCY", "dependencies.scene", text);
		}
		else
		{
			Log.Info("dependencies.scene", text);
		}
	}

	/// <summary>The trace's verdict on one declared file (an authoring .psd / .png / .tga is judged by its shipped &lt;stem&gt;_N.dds).</summary>
	private static (InfoLineKind Kind, string Verdict) Judge(string path)
	{
		string extension = Path.GetExtension(path);
		// Reads made by the inspectors themselves (this audit, the click inspectors) are not the viewer loading the file.
		static IReadOnlyList<Log.TraceRecord> Viewer(IReadOnlyList<Log.TraceRecord> records) =>
			records.Where(r => !r.Caller.Contains("LiveTrace", StringComparison.Ordinal) && !r.Caller.Contains("Inspect", StringComparison.Ordinal)).ToList();
		List<(string File, IReadOnlyList<Log.TraceRecord> Records)> files = [(path, Viewer(Log.TraceFor(path)))];
		if (extension is ".psd" or ".png" or ".tga")
		{
			string stem = path[..^extension.Length];
			for (int level = 0; level < 8; level++)
			{
				files.Add(($"{stem}_{level}.dds", Viewer(Log.TraceFor($"{stem}_{level}.dds"))));
			}
		}
		Log.TraceRecord? failure = files.SelectMany(f => f.Records).FirstOrDefault(r => Log.IsTraceFailure(r.Result));
		(string File, Log.TraceRecord Record)? loaded = files.SelectMany(f => f.Records.Select(r => (f.File, Record: r)))
			.Where(x => x.Record.Category is "data" && x.Record.Op == "read" && x.Record.Result == "ok" || x.Record.Category == "texture" && x.Record.Op.StartsWith("decode", StringComparison.Ordinal))
			.Select(x => ((string File, Log.TraceRecord Record)?)x).FirstOrDefault();
		bool touched = files.Any(f => f.Records.Count > 0);
		if (loaded is { } hit)
		{
			return (InfoLineKind.Ok, string.Create(CultureInfo.InvariantCulture, $"LOADED: {hit.File} {hit.Record.Category}/{hit.Record.Op} at {hit.Record.AtMs:0} ms{(hit.Record.Bytes > 0 ? $", {hit.Record.Bytes:N0} B" : "")}{(hit.Record.Caller.Length > 0 ? " by " + hit.Record.Caller : "")}"));
		}
		if (failure != null)
		{
			return (InfoLineKind.Error, $"FAILED: {failure.Category}/{failure.Op} {failure.Result}{(failure.Detail.Length > 0 ? " - " + failure.Detail : "")}");
		}
		if (touched)
		{
			Log.TraceRecord last = files.SelectMany(f => f.Records).Last();
			return (InfoLineKind.Error, $"NOT LOADED: found ({last.Category}/{last.Op} {last.Result}) but never read in full - the object draws without it");
		}
		return (InfoLineKind.Warn, "NEVER REQUESTED: the object declares it, the viewer never asked for it");
	}

	public static List<InfoEntry> Append(IReadOnlyList<InfoEntry> entries)
	{
		List<InfoEntry> result = [.. entries, InfoEntry.Section("LIVE TRACE (this run's operations on the files above)")];
		SortedSet<string> paths = new(StringComparer.OrdinalIgnoreCase);
		foreach (InfoEntry entry in entries)
		{
			foreach (Match match in GamePath().Matches(entry.Term + " " + entry.Value))
			{
				paths.Add(match.Value.Replace('\\', '/'));
			}
		}
		int traced = 0;
		foreach (string path in paths)
		{
			IReadOnlyList<Log.TraceRecord> records = Log.TraceFor(path);
			if (records.Count == 0)
			{
				// A .psd / .png name is an authoring name the resolver maps to <stem>_N.dds; its own trace is the resolve row.
				result.Add(new InfoEntry(InfoLineKind.Note, path, "no operation of this run on this exact path", "trace"));
				continue;
			}
			traced++;
			foreach (Log.TraceRecord r in records)
			{
				string text = string.Create(CultureInfo.InvariantCulture,
					$"{r.Category}/{r.Op} {r.Result} -> {r.Status} [{r.Stage}] at {r.AtMs:0} ms{(r.Bytes >= 0 ? $", {r.Bytes:N0} B" : "")}{(r.Ms > 0 ? $", {r.Ms:0.##} ms" : "")}{(r.Caller.Length > 0 ? $", by {r.Caller}" : "")}{(r.Detail.Length > 0 ? " | " + r.Detail : "")} [TRACE]");
				InfoLineKind kind = Log.IsTraceFailure(r.Result) ? InfoLineKind.Error : r.Result is "ok" or "absent" or "to-gpu" or "Split" or "AsNamed" or "Primary" or "CompanionOnly" or "fixed" or "adapt" ? InfoLineKind.Ok : InfoLineKind.Note;
				result.Add(new InfoEntry(kind, path, text, r.Stage));
			}
		}
		if (paths.Count == 0)
		{
			result.Add(new InfoEntry(InfoLineKind.Note, "files", "the report names no game file path", "trace"));
		}
		else
		{
			result.Add(new InfoEntry(InfoLineKind.Note, "files", $"{paths.Count} file(s) named, {traced} with recorded operations in this run", "trace"));
		}
		return result;
	}
}
