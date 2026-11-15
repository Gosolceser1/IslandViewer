using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

internal static class PlacementCsv
{
	/// <summary>
	/// One row per resolved placement: the object group (the two folders after data/graphics, the
	/// grouping the reference editor's Object tree shows), the config, the GUID, the island position in
	/// world units, the yaw and the two tilts decoded from the shipped orientation quaternion, and the
	/// shipped scale. Diagnostic output for comparing placements against the reference, not a render.
	/// </summary>
	public static int ScanAll(string gameFolder, string filter, string exclude)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		GameInstall install = GameInstall.Detect(gameFolder);
		TextWriter stdout = Console.Out;
		// Per-island detail goes nowhere; only the one summary line per island is printed.
		Console.SetOut(TextWriter.Null);
		IslandCatalog.Catalog catalog = IslandCatalog.Read(source, install.Profile);
		var entries = catalog.Entries.Where(e =>
			(filter.Length == 0 || System.Text.RegularExpressions.Regex.IsMatch(e.Name, filter, System.Text.RegularExpressions.RegexOptions.IgnoreCase))
			&& (exclude.Length == 0 || !System.Text.RegularExpressions.Regex.IsMatch(e.Name, exclude, System.Text.RegularExpressions.RegexOptions.IgnoreCase))).ToList();
		string dir = Path.Combine(Path.GetTempPath(), "opencode", "placements-scan");
		Directory.CreateDirectory(dir);
		var rows = new List<(string Island, string Size, int Resolved, int NotDrawable, int Missing, int Unresolved, int Bad, int Tilted, string Error, List<string> MissingPaths)>();
		var groupTotals = new SortedDictionary<string, (int Placements, int Islands)>(StringComparer.OrdinalIgnoreCase);
		var clock = System.Diagnostics.Stopwatch.StartNew();
		int nameWidth = Math.Max(10, entries.Count == 0 ? 10 : entries.Max(e => e.Name.Length));
		stdout.WriteLine($"Placement scan: {entries.Count} island(s), one process, index opened once");
		stdout.WriteLine($"  {"#",7}  {"island".PadRight(nameWidth)}  {"size",7}  {"drawn",7}  {"no mesh",7}  {"missing",7}  {"unres.",6}  {"bad",4}  status");
		for (int i = 0; i < entries.Count; i++)
		{
			var entry = entries[i];
			string size = $"{entry.MapSizeX}x{entry.MapSizeY}";
			string status;
			try
			{
				GameIsland island = GameIsland.Open(source, entry.ContainerPath);
				IslandScene scene = IslandSceneLoader.Load(install.Profile, source, island.BundlePath);
				var r = Write(scene, source, install.Profile, entry.Name, dir);
				rows.Add((entry.Name, size, r.Resolved, r.NotDrawable, r.Missing, r.Unresolved, r.Bad, r.Tilted, "", r.MissingPaths));
				foreach (var kv in r.Groups)
				{
					groupTotals[kv.Key] = groupTotals.TryGetValue(kv.Key, out var t) ? (t.Placements + kv.Value, t.Islands + 1) : (kv.Value, 1);
				}
				status = r.Unresolved > 0 || r.Bad > 0 ? "CHECK" : r.Missing > 0 ? "ok (missing file)" : "ok";
				stdout.WriteLine($"  {i + 1,3}/{entries.Count,-3}  {entry.Name.PadRight(nameWidth)}  {size,7}  {r.Resolved,7:N0}  {r.NotDrawable,7:N0}  {r.Missing,7}  {r.Unresolved,6}  {r.Bad,4}  {status}");
			}
			catch (Exception ex)
			{
				rows.Add((entry.Name, size, 0, 0, 0, 0, 0, 0, $"{ex.GetType().Name}: {ex.Message}", new List<string>()));
				stdout.WriteLine($"  {i + 1,3}/{entries.Count,-3}  {entry.Name.PadRight(nameWidth)}  {size,7}  FAIL {ex.GetType().Name}: {ex.Message}");
			}
			stdout.Flush();
		}
		Console.SetOut(stdout);

		// The CSV for tools, the Markdown report for reading: problems first, then every island,
		// then what was placed across the population.
		var csv = new System.Text.StringBuilder("island,size,drawn,not_drawable,missing,unresolved,bad_values,tilted,error\n");
		foreach (var r in rows)
		{
			csv.Append($"{r.Island},{r.Size},{r.Resolved},{r.NotDrawable},{r.Missing},{r.Unresolved},{r.Bad},{r.Tilted},\"{r.Error.Replace("\"", "'")}\"\n");
		}
		File.WriteAllText(Path.Combine(dir, "summary.csv"), csv.ToString());

		var failedRows = rows.Where(r => r.Error.Length > 0).ToList();
		var checkRows = rows.Where(r => r.Error.Length == 0 && (r.Unresolved > 0 || r.Bad > 0)).ToList();
		var missingRows = rows.Where(r => r.Error.Length == 0 && r.Missing > 0).ToList();
		int clean = rows.Count - failedRows.Count - checkRows.Count;
		var md = new System.Text.StringBuilder();
		md.Append($"# Placement scan\n\n");
		md.Append($"{DateTime.Now:yyyy-MM-dd HH:mm}, {rows.Count} island(s) in {clock.Elapsed.TotalSeconds:F0} s. Filter `{(filter.Length == 0 ? "(all)" : filter)}`, exclude `{(exclude.Length == 0 ? "(none)" : exclude)}`.\n\n");
		md.Append("## Result\n\n| | islands |\n|---|---:|\n");
		md.Append($"| loaded, no unresolved reference, no bad value | **{clean}** |\n");
		md.Append($"| needs a look (unresolved reference or bad transform value) | **{checkRows.Count}** |\n");
		md.Append($"| failed to load | **{failedRows.Count}** |\n");
		md.Append($"| name a file the archives do not ship (reported, not a reader fault) | {missingRows.Count} |\n\n");
		md.Append($"Placements drawn: **{rows.Sum(r => r.Resolved):N0}**, without a mesh (lights, sounds, particles, sequences, cut-outs): {rows.Sum(r => r.NotDrawable):N0}.\n\n");
		md.Append("A *bad value* is a position or scale that is not a finite number, or a scale of zero or less.\n\n");
		if (failedRows.Count > 0)
		{
			md.Append("## Failed to load\n\n| island | error |\n|---|---|\n");
			foreach (var r in failedRows)
			{
				md.Append($"| `{r.Island}` | {r.Error.Replace("|", "/")} |\n");
			}
			md.Append('\n');
		}
		if (checkRows.Count > 0)
		{
			md.Append("## Needs a look\n\n| island | unresolved | bad values | paths |\n|---|---:|---:|---|\n");
			foreach (var r in checkRows)
			{
				md.Append($"| `{r.Island}` | {r.Unresolved} | {r.Bad} | {string.Join("<br>", r.MissingPaths.Take(5).Select(x => "`" + x + "`"))} |\n");
			}
			md.Append('\n');
		}
		if (missingRows.Count > 0)
		{
			// One row per missing FILE (not per placement): the file, who names it, the asset GUID, and
			// every island that places it. The raw lines repeat once per placement and buried the path.
			var missingFiles = new SortedDictionary<string, (string NamedBy, SortedSet<string> Guids, SortedSet<string> Islands, int Placements)>(StringComparer.OrdinalIgnoreCase);
			foreach (var r in missingRows)
			{
				foreach (string raw in r.MissingPaths)
				{
					var (file, namedBy, guid) = ParseMissing(raw);
					if (!missingFiles.TryGetValue(file, out var m))
					{
						m = (namedBy, new SortedSet<string>(), new SortedSet<string>(StringComparer.OrdinalIgnoreCase), 0);
					}
					if (guid.Length > 0)
					{
						m.Guids.Add(guid);
					}
					m.Islands.Add(r.Island);
					missingFiles[file] = (m.NamedBy, m.Guids, m.Islands, m.Placements + 1);
				}
			}
			md.Append($"## Files named by the data but not shipped ({missingFiles.Count} file(s), {missingRows.Count} island(s))\n\n");
			md.Append("Each file is named by a shipped document and absent from every archive. The viewer draws nothing for it and substitutes nothing.\n\n");
			md.Append("| missing file | named by | asset GUID | placements | islands |\n|---|---|---|---:|---|\n");
			var missingCsv = new System.Text.StringBuilder("missing_file,named_by,guids,placements,islands\n");
			foreach (var kv in missingFiles)
			{
				md.Append($"| `{kv.Key}` | {(kv.Value.NamedBy.Length > 0 ? "`" + kv.Value.NamedBy + "`" : "island data")} | {string.Join(", ", kv.Value.Guids)} | {kv.Value.Placements} | {string.Join(", ", kv.Value.Islands)} |\n");
				missingCsv.Append($"\"{kv.Key}\",\"{kv.Value.NamedBy}\",\"{string.Join(" ", kv.Value.Guids)}\",{kv.Value.Placements},\"{string.Join(" ", kv.Value.Islands)}\"\n");
			}
			File.WriteAllText(Path.Combine(dir, "missing-files.csv"), missingCsv.ToString());
			md.Append("\nFull list: `missing-files.csv` in this folder.\n\n");
		}
		md.Append("## Every island\n\n| island | world size | drawn | no mesh | missing | unresolved | bad | tilted |\n|---|---|---:|---:|---:|---:|---:|---:|\n");
		foreach (var r in rows.OrderBy(r => r.Island, StringComparer.OrdinalIgnoreCase))
		{
			md.Append(r.Error.Length > 0
				? $"| `{r.Island}` | {r.Size} | FAILED | | | | | |\n"
				: $"| `{r.Island}` | {r.Size} | {r.Resolved:N0} | {r.NotDrawable:N0} | {r.Missing} | {r.Unresolved} | {r.Bad} | {r.Tilted:N0} |\n");
		}
		md.Append("\n## Object groups across all scanned islands\n\nGroup = the two folders after `data/graphics` of the placed config, as the editor's Object tree shows them.\n\n| group | placements | islands |\n|---|---:|---:|\n");
		foreach (var kv in groupTotals.OrderByDescending(x => x.Value.Placements))
		{
			md.Append($"| {kv.Key} | {kv.Value.Placements:N0} | {kv.Value.Islands} |\n");
		}
		md.Append($"\nPer-island placement tables: `placements-<island>.csv` in this folder (guid, group, config, x, y, z, turn, tilt x, tilt z, scale x/y/z).\n");
		File.WriteAllText(Path.Combine(dir, "report.md"), md.ToString());

		int failed = failedRows.Count + checkRows.Count;
		Console.WriteLine();
		Console.WriteLine($"Done in {clock.Elapsed.TotalSeconds:F0} s: {clean} clean, {checkRows.Count} need a look, {failedRows.Count} failed, {missingRows.Count} name an unshipped file.");
		Console.WriteLine($"Report: {Path.Combine(dir, "report.md")}");
		return failed == 0 ? 0 : 1;
	}

	/// <summary>
	/// Splits a resolver line ("&lt;guid&gt;: &lt;cfg&gt; names &lt;file&gt; (named by …), which this data source does
	/// not hold" or "&lt;guid&gt;: &lt;file&gt; is named by the shipped documents and is not present …") into
	/// the missing file, the document that names it, and the asset GUID.
	/// </summary>
	private static (string File, string NamedBy, string Guid) ParseMissing(string raw)
	{
		var names = System.Text.RegularExpressions.Regex.Match(raw, @"^(?:(\d+):\s*)?(\S+?)\s+names\s+(\S+)");
		if (names.Success)
		{
			return (names.Groups[3].Value, names.Groups[2].Value, names.Groups[1].Value);
		}
		var named = System.Text.RegularExpressions.Regex.Match(raw, @"^(?:(\d+):\s*)?(.+?)\s+is named by");
		if (named.Success)
		{
			return (named.Groups[2].Value, "", named.Groups[1].Value);
		}
		return (raw, "", "");
	}

	/// <summary>CSV-quotes a shipped text value without changing it.</summary>
	private static string Quote(string? value)
	{
		return string.IsNullOrEmpty(value) ? "" : "\"" + value.Replace("\"", "'") + "\"";
	}

	public static (int Resolved, int NotDrawable, int Missing, int Unresolved, int Bad, int Tilted, SortedDictionary<string, int> Groups, List<string> MissingPaths) Write(IslandEditor.Sequence.IslandScene scene, IslandEditor.Sequence.IGameDataSource source, IslandEditor.Core.Games.GameProfile profile, string island, string? dir = null)
	{
		int bad = 0, tilted = 0;
		var (instances, notDrawable, missing, unresolved) = IslandEditor.Sequence.IslandPlacementAssets.ResolveInstances(scene, profile, source);
		string path = System.IO.Path.Combine(dir ?? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opencode"), $"placements-{island}.csv");
		System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
		var sb = new System.Text.StringBuilder("guid,group,config,x,y,z,turn_deg,tilt_x_deg,tilt_z_deg,scale_x,scale_y,scale_z,meshes\n");
		var ci = System.Globalization.CultureInfo.InvariantCulture;
		var groups = new SortedDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		foreach (var inst in instances)
		{
			string[] parts = inst.ConfigPath.Replace('\\', '/').Split('/');
			int g = Array.FindIndex(parts, x => x.Equals("graphics", StringComparison.OrdinalIgnoreCase));
			string group = g >= 0 && g + 2 < parts.Length ? parts[g + 1] + " / " + parts[g + 2] : string.Join("/", parts.Take(Math.Max(1, parts.Length - 1)));
			groups[group] = groups.TryGetValue(group, out int n) ? n + 1 : 1;
			System.Numerics.Quaternion q = inst.Rotation;
			// Euler (yaw about Y, then tilt about X and Z) from the shipped quaternion.
			double sinp = 2 * (q.W * q.X - q.Y * q.Z);
			double tiltX = Math.Abs(sinp) >= 1 ? Math.CopySign(Math.PI / 2, sinp) : Math.Asin(sinp);
			double turn = Math.Atan2(2 * (q.W * q.Y + q.X * q.Z), 1 - 2 * (q.X * q.X + q.Y * q.Y));
			double tiltZ = Math.Atan2(2 * (q.W * q.Z + q.X * q.Y), 1 - 2 * (q.X * q.X + q.Z * q.Z));
			const double deg = 180.0 / Math.PI;
			foreach (float v in new[] { inst.Position.X, inst.Position.Y, inst.Position.Z, inst.Scale.X, inst.Scale.Y, inst.Scale.Z })
			{
				bad += float.IsFinite(v) ? 0 : 1;
			}
			bad += inst.Scale.X <= 0 || inst.Scale.Y <= 0 || inst.Scale.Z <= 0 ? 1 : 0;
			tilted += Math.Abs(tiltX * deg) > 0.5 || Math.Abs(tiltZ * deg) > 0.5 ? 1 : 0;
			sb.Append(string.Join(",", new[]
			{
				inst.Guid ?? "", group, inst.ConfigPath,
				inst.Position.X.ToString("0.###", ci), inst.Position.Y.ToString("0.###", ci), inst.Position.Z.ToString("0.###", ci),
				(turn * deg).ToString("0.##", ci), (tiltX * deg).ToString("0.##", ci), (tiltZ * deg).ToString("0.##", ci),
				inst.Scale.X.ToString("0.####", ci), inst.Scale.Y.ToString("0.####", ci), inst.Scale.Z.ToString("0.####", ci),
				inst.Meshes.Count.ToString(ci),
			})).Append('\n');
		}
		System.IO.File.WriteAllText(path, sb.ToString());

		// The transform trace: the shipped text beside the value the renderer uses, so an overwrite
		// (absent -> 1, malformed -> 1, or a defaulted orientation) is visible per placement instead
		// of being inferred from a screenshot.
		string transformPath = System.IO.Path.Combine(dir ?? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opencode"), $"transforms-{island}.csv");
		var tx = new System.Text.StringBuilder("guid,config,source_position,source_direction,source_scale,source_orientation,scale_origin,scale_x,scale_y,scale_z,rot_x,rot_y,rot_z,rot_w,pos_x,pos_y,pos_z,meshes\n");
		int notShippedScale = 0;
		foreach (var inst in instances)
		{
			if (!string.Equals(inst.ScaleOrigin ?? "shipped", "shipped", StringComparison.Ordinal))
			{
				notShippedScale++;
			}
			tx.Append(string.Join(",", new[]
			{
				Quote(inst.Guid), Quote(inst.ConfigPath), Quote(inst.SourcePosition), Quote(inst.SourceDirection),
				Quote(inst.SourceScale), Quote(inst.SourceOrientation), Quote(inst.ScaleOrigin ?? "shipped"),
				inst.Scale.X.ToString("0.####", ci), inst.Scale.Y.ToString("0.####", ci), inst.Scale.Z.ToString("0.####", ci),
				inst.Rotation.X.ToString("0.####", ci), inst.Rotation.Y.ToString("0.####", ci), inst.Rotation.Z.ToString("0.####", ci), inst.Rotation.W.ToString("0.####", ci),
				inst.Position.X.ToString("0.###", ci), inst.Position.Y.ToString("0.###", ci), inst.Position.Z.ToString("0.###", ci),
				inst.Meshes.Count.ToString(ci),
			})).Append('\n');
		}
		System.IO.File.WriteAllText(transformPath, tx.ToString());
		Console.WriteLine($"transforms {instances.Count} row(s), {notShippedScale} scale value(s) not shipped -> {transformPath}");
		Console.WriteLine($"placements {instances.Count} resolved, {notDrawable.Count} not drawable, {missing.Count} missing, {unresolved.Count} unresolved -> {path}");
		foreach (var kv in groups)
		{
			Console.WriteLine($"placements group {kv.Key} ({kv.Value})");
		}
		return (instances.Count, notDrawable.Count, missing.Count, unresolved.Count, bad, tilted, groups, missing.Concat(unresolved).ToList());
	}
}
