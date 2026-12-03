using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;

namespace IslandEditor.Sequence.Discovery;

/// <summary>
/// <c>SequenceCore --resource &lt;gameFolder&gt; &lt;path&gt; [runFolder]</c> - the loading debugger's per-resource answer.
///
/// Joins three independent sources and never mixes them:
/// <list type="number">
/// <item>the install's archive index (<see cref="AssetRegistry"/>): does the file exist, where, how big;</item>
/// <item>the ENGINE execution graph (<c>docs/engine/ENGINE-EXECUTION-GRAPH.tsv</c>): which original functions handle this
/// resource kind at which stage, with PROVEN / INFERRED / UNKNOWN / NOT PRESENT - decoded facts only;</item>
/// <item>the VIEWER trace (<c>trace.tsv</c> of the newest run of this game, or the given run folder): what our viewer did.</item>
/// </list>
/// A stage the graph does not cover prints UNKNOWN; a viewer failure is never reported as an engine failure.
/// </summary>
public static class ResourceQuery
{
	private sealed record GraphRow(string Game, string Resource, string Match, string Stage, string Function, string Callers, string Inputs, string Outputs, string Condition, string CpuGpu, string Sync, string Evidence, string Source);

	public static int Run(string gameFolder, string path, string? runFolder)
	{
		GameInstall install = GameInstall.Detect(gameFolder);
		string game = install.Profile.Id.ToString();
		string normal = AssetRegistry.Normalize(path);
		using AssetRegistry registry = AssetRegistry.Open(install);

		Console.WriteLine($"resource  {normal}   game {game}");
		Console.WriteLine();
		Console.WriteLine("1. Does the file exist? (archive index)");
		if (registry.TryGet(normal, out AssetRecord record))
		{
			Console.WriteLine($"   YES  archive {record.Archive}, {record.Size.ToString("N0", CultureInfo.InvariantCulture)} B (stored {record.StoredSize.ToString("N0", CultureInfo.InvariantCulture)} B), flags {record.Flags}{(record.Container != null ? $", inside {record.Container}" : "")}");
		}
		else
		{
			Console.WriteLine("   NO   not in the archive index under this exact path (the engine may still resolve it to another member, see stage 'resolve')");
		}

		// The engine's own resolvers, run on this install (the same code the viewer uses; decoded rules, labelled per game).
		string extension = AssetRegistry.ExtensionOf(normal);
		if (extension is ".dds" or ".psd" or ".png" or ".tga")
		{
			TextureResolution t = EngineTextureResolver.Resolve(install.Profile.Id, normal, registry.Contains, 0);
			Console.WriteLine($"   texture resolver: {t.Status} -> {t.Path ?? "(nothing opened)"}  | {t.Trace}");
		}
		else if (extension is ".prp" or ".brp" or ".cfg")
		{
			ModelResolution m = EngineModelResolver.Resolve(install.Profile.Id, normal, registry.Contains);
			Console.WriteLine($"   model resolver: {m.Status} -> {m.Path ?? "(nothing)"}; companion {m.Companion ?? "-"} ({(m.CompanionShips ? "ships" : "absent")})  | {m.Trace}");
		}

		List<GraphRow> graph = LoadGraph();
		List<GraphRow> rows = graph.Where(r => r.Game == game && Matches(r.Match, normal)).ToList();
		Console.WriteLine();
		Console.WriteLine("2-5, 7. Original engine path (ENGINE-EXECUTION-GRAPH.tsv; decoded facts only)");
		if (rows.Count == 0)
		{
			Console.WriteLine($"   UNKNOWN  no decoded engine stage covers this resource for {game}: which function discovers, requests or parses it is not investigated yet");
		}
		foreach (GraphRow r in rows)
		{
			Console.WriteLine($"   [{r.Evidence}] {r.Stage,-16} {r.Function}");
			Console.WriteLine($"        resource {r.Resource}; callers {r.Callers}; in {r.Inputs}; out {r.Outputs}");
			Console.WriteLine($"        condition {r.Condition}; {r.CpuGpu}, {r.Sync}; source {r.Source}");
		}
		string[] stagesSeen = rows.Select(r => r.Stage).Distinct().ToArray();
		Console.WriteLine($"   stages with evidence: {(stagesSeen.Length == 0 ? "none" : string.Join(", ", stagesSeen))}; any other stage of this resource is UNKNOWN");

		Console.WriteLine();
		Console.WriteLine("2, 4, 7. Original engine runtime log (the game's own CLogger files; observations from those game sessions)");
		string logFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), install.Profile.Install.UserConfigFolder ?? "", "log");
		if (!Directory.Exists(logFolder))
		{
			Console.WriteLine($"   no game log folder at {logFolder}");
		}
		else
		{
			string slashed = normal.Replace('/', '\\');
			int logHits = 0;
			string[] logs = Directory.GetFiles(logFolder, "*_LOGFILE_*.log").OrderBy(f => f, StringComparer.Ordinal).ToArray();
			foreach (string log in logs)
			{
				foreach (string line in File.ReadLines(log))
				{
					if (line.Contains(normal, StringComparison.OrdinalIgnoreCase) || line.Contains(slashed, StringComparison.OrdinalIgnoreCase))
					{
						logHits++;
						Console.WriteLine($"   {Path.GetFileName(log)}: {line}");
					}
				}
			}
			Console.WriteLine(logHits == 0
				? $"   the game's {logs.Length} log file(s) never name this path (CLogger writes failed opens via rdsdk::CLogger::TraceLastError and island loads; a successful open of an ordinary file is not logged)"
				: $"   {logHits} line(s) in the game's {logs.Length} log file(s)");
		}

		Console.WriteLine();
		Console.WriteLine("6, 8. Viewer trace (what OUR viewer did; not engine evidence)");
		string? trace = runFolder != null ? Path.Combine(runFolder, "trace.tsv") : NewestTrace(game);
		if (trace == null || !File.Exists(trace))
		{
			Console.WriteLine($"   no viewer run of {game} with a trace.tsv found");
		}
		else
		{
			int hits = 0;
			foreach (string line in File.ReadLines(trace).Skip(1))
			{
				string[] f = line.Split('\t');
				if (f.Length < 11 || !f[8].Equals(normal, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				hits++;
				string stage = f.Length > 13 ? $"{f[12]}: {f[13]}" : "stage/status not recorded (older run)";
				Console.WriteLine($"   #{f[0]} [{stage}] {f[3]}/{f[4]} -> {f[5]}  {f[7]} B  thread {f[2]}  t {f[1]} ms  caller {f[10]}{(f[9].Length > 0 ? "  | " + f[9] : "")}");
			}
			Console.WriteLine(hits == 0
				? $"   the viewer never touched this path in {trace} (not discovered, not requested, or requested under another name)"
				: $"   {hits} viewer operation(s) in {trace}");
		}

		Console.WriteLine();
		Console.WriteLine("9. Evidence: the archive index (1), the decoded rows and their source documents (2-5), the run's trace.tsv (6, 8).");
		return 0;
	}

	private static bool Matches(string pattern, string path)
	{
		foreach (string part in pattern.Split('|'))
		{
			string p = part.Trim();
			if (p == "*")
			{
				return true;
			}
			string regex = "^" + Regex.Escape(p).Replace(@"\*", "[^/]*") + "$";
			if (!p.Contains('/'))
			{
				regex = "(^|/)" + Regex.Escape(p).Replace(@"\*", "[^/]*") + "$";
			}
			if (Regex.IsMatch(path, regex, RegexOptions.IgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private static List<GraphRow> LoadGraph()
	{
		string? file = FindUp("docs/engine/ENGINE-EXECUTION-GRAPH.tsv");
		if (file == null)
		{
			Console.WriteLine("   (docs/engine/ENGINE-EXECUTION-GRAPH.tsv not found above the working directory or the tool)");
			return [];
		}
		return File.ReadLines(file).Skip(1).Select(l => l.Split('\t')).Where(f => f.Length >= 13)
			.Select(f => new GraphRow(f[0], f[1], f[2], f[3], f[4], f[5], f[6], f[7], f[8], f[9], f[10], f[11], f[12])).ToList();
	}

	private static string? FindUp(string relative)
	{
		foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
		{
			for (DirectoryInfo? d = new(start); d != null; d = d.Parent)
			{
				string candidate = Path.Combine(d.FullName, relative);
				if (File.Exists(candidate))
				{
					return candidate;
				}
			}
		}
		return null;
	}

	private static string? NewestTrace(string game)
	{
		string runs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IslandEditor", "log", "runs");
		if (!Directory.Exists(runs))
		{
			return null;
		}
		foreach (DirectoryInfo run in new DirectoryInfo(runs).GetDirectories().OrderByDescending(d => d.LastWriteTimeUtc))
		{
			string trace = Path.Combine(run.FullName, "trace.tsv");
			if (!File.Exists(trace))
			{
				continue;
			}
			string[] first = (File.ReadLines(trace).Skip(1).FirstOrDefault() ?? "").Split('\t');
			if (first.Length > 11 && first[11] == game)
			{
				return trace;
			}
		}
		return null;
	}
}
