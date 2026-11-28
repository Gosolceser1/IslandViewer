// Investigation-only audit: finds values that can silently replace or clamp source data.
// Emits docs/anno1800/audit/HARDCODE-AUDIT.md. Changes nothing in src/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

internal static class Program
{
	private sealed record Finding(
		string File,
		int Line,
		string Kind,
		string Code,
		string Category,
		bool DataPath,
		string Severity);

	private static readonly Regex Cited = new(
		@"0x[0-9A-Fa-f]{4,}|DAT_|\.fx\b|\.fxh\b|\.xml\b|\.dds\b|\.prp\b|\.rdm\b|\.ctt\b|\.tmc\b|\.cfg\b|docs/|renderer\.c|functions_|constants_|terrain\.|sky\.fx|water_ocean|posteffect_|model_common|defines\.fxh|code shape",
		RegexOptions.Compiled);

	private static readonly Regex Shape = new(
		@"(?:Bytes|Size|Offset|Position|Stride|Count|Capacity|Timeout|Milliseconds|Retention|Attempts|MaxLines|Scroll|Index|Mask|Bits|Slot|Chunk|Buffer|Length|Interval|Seed|Multiplier|Increment|Frames?|Depth|Level|Steps|Port|Handle|Width|Height|Line|Column|Page|Rows?|Columns?|Device|Hung|Reset|Error|Live|Requested|Released|Tag|Attribute|Enabled|Tolerance|Overlap|Salt|Malformed|Drag|Log|Marker|Brush|Verification|Since|Record|Dictionary|Keep|Listed|Block|Element|Reported|Section|Flag|Id|State|Budget|Fence|Cursor|Panel|Menu|Key|Button|Weight|Semantic|Attach|RootConstant|NextBlock|MaxBlocks|ElementChars|MaximumSalt|KeepSessions|MaxListed|MaxRecords|MaxQueued|MaxDictionary|Version|FirstChar|LastChar)",
		RegexOptions.Compiled);

	// A value that replaces missing source data.
	private static readonly Regex Coalesce = new(@"\?\?\s*(?<v>-?\d+(?:\.\d+)?f?|""[^""]*""|Vector[234]\.\w+|default)", RegexOptions.Compiled);
	// A ternary whose false branch is a literal default.
	private static readonly Regex TernaryDefault = new(@"\?\s*[^:;]{1,60}:\s*(?<v>-?\d+(?:\.\d+)?f?)\s*[;,)\.]", RegexOptions.Compiled);
	// A clamp with at least one literal bound.
	private static readonly Regex Clamp = new(@"Math(?:F)?\.Clamp\((?<args>[^;]{0,120})\)", RegexOptions.Compiled);
	// A guard that assigns a literal when a source value is missing/zero.
	private static readonly Regex Guard = new(@"if\s*\((?<cond>[^)]{0,120}(?:<=|==|<)\s*0[^)]{0,40})\)", RegexOptions.Compiled);
	// switch case literals
	private static readonly Regex CaseLiteral = new(@"case\s+(?<v>-?\d+)\s*:", RegexOptions.Compiled);
	// lookup tables initialised with literals
	private static readonly Regex Table = new(@"new\s+(?:Dictionary<[^>]+>|\[\])\s*(?:\(\))?\s*\{", RegexOptions.Compiled);

	private static readonly string[] DataPath =
	{
		"IslandEditor.Sequence/IslandSceneLoader.cs",
		"IslandEditor.Sequence/GameIsland.cs",
		"IslandEditor.Sequence/IslandPages.cs",
		"IslandEditor.Sequence/IslandCatalog.cs",
		"IslandEditor.Core/Data/TerrainMaterialMap.cs",
		"IslandEditor.Core/Data/CoarseHeightSampler.cs",
		"IslandEditor.Formats/FileDb/HeightPageTerrain.cs",
		"IslandEditor.Viewer/Terrain.cs",
		"IslandEditor.Viewer/TerrainMaterialColors.cs",
		"IslandEditor.Viewer/TerrainHeightPages.cs",
		"IslandEditor.Viewer/TerrainNormals.cs",
		"IslandEditor.Viewer/TerrainGritMap.cs",
		"IslandEditor.Viewer/PropModels.cs",
		"IslandEditor.Viewer/PropTerrainHeight.cs",
		"IslandEditor.Viewer/Water.cs",
		"IslandEditor.Viewer/TintAtlas.cs",
		"IslandEditor.Viewer/AmbientSettings.cs",
		"IslandEditor.Viewer/RdmMesh.cs",
	};

	/// <summary>
	/// A listed data-path file matches wherever it lives inside its project (files are grouped into
	/// subfolders) and so do its partial-class parts ("Terrain.cs" also matches "Terrain.Something.cs").
	/// </summary>
	private static bool IsDataPathFile(string file, string listed)
	{
		string project = listed[..listed.IndexOf('/')];
		string stem = Path.GetFileNameWithoutExtension(listed);
		string name = Path.GetFileName(file);
		return file.Contains("/" + project + "/", StringComparison.Ordinal)
			&& (name == stem + ".cs" || name.StartsWith(stem + ".", StringComparison.Ordinal));
	}

	private static int Main(string[] args)
	{
		string root = args.Length > 0 ? args[0] : "src";
		string output = args.Length > 1 ? args[1] : "docs/anno1800/audit/HARDCODE-AUDIT.md";
		List<Finding> findings = new();
		foreach (string path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
		{
			string file = path.Replace('\\', '/');
			bool dataPath = DataPath.Any(p => IsDataPathFile(file, p));
			string[] lines = File.ReadAllLines(path);
			for (int i = 0; i < lines.Length; i++)
			{
				string raw = lines[i];
				string code = StripComment(raw);
				if (code.Length == 0
					|| code.Contains("throw ", StringComparison.Ordinal)
					|| code.Contains("if (1 == 0)", StringComparison.Ordinal)
					|| code.Contains("if (0 == 1)", StringComparison.Ordinal)
					|| code.Contains("EqualityComparer", StringComparison.Ordinal))
				{
					continue;
				}
				StringBuilder context = new();
				for (int j = Math.Max(0, i - 12); j <= i; j++)
				{
					context.Append(lines[j]).Append('\n');
				}
				bool cited = Cited.IsMatch(context.ToString());
				string category = cited ? "verified" : Shape.IsMatch(code) ? "shape" : "unverified";

				foreach (Match m in Coalesce.Matches(code))
				{
					Add(findings, file, i + 1, "coalesce fallback", raw, category, dataPath, m.Groups["v"].Value);
				}
				foreach (Match m in TernaryDefault.Matches(code))
				{
					Add(findings, file, i + 1, "ternary default", raw, category, dataPath, m.Groups["v"].Value);
				}
				foreach (Match m in Clamp.Matches(code))
				{
					string a = m.Groups["args"].Value;
					if (a.Count(char.IsDigit) > 0)
					{
						Add(findings, file, i + 1, "clamp bound", raw, category, dataPath, a);
					}
				}
				foreach (Match m in Guard.Matches(code))
				{
					Add(findings, file, i + 1, "zero guard", raw, category, dataPath, m.Groups["cond"].Value);
				}
				foreach (Match m in CaseLiteral.Matches(code))
				{
					Add(findings, file, i + 1, "switch case", raw, category, dataPath, m.Groups["v"].Value);
				}
				if (Table.IsMatch(code) && dataPath)
				{
					Add(findings, file, i + 1, "lookup table", raw, category, dataPath, "table");
				}
			}
		}

		// Severity: a fallback/guard/clamp that can replace source data is P0 when it sits on the data
		// path and is not a verified constant; P1 when verified but still able to clamp; P2 otherwise.
		List<Finding> ranked = findings
			.Select(f => f with
			{
				Severity = f.DataPath && f.Category == "unverified" && f.Kind is "coalesce fallback" or "ternary default" or "zero guard" ? "P0"
					: f.Category == "unverified" ? "P1"
					: f.Kind is "coalesce fallback" or "ternary default" or "zero guard" ? "P2"
					: "P3",
			})
			.OrderBy(f => f.Severity)
			.ThenBy(f => f.File)
			.ThenBy(f => f.Line)
			.ToList();

		StringBuilder r = new();
		r.AppendLine("# Hardcoded and predefined values — audit");
		r.AppendLine();
		r.AppendLine("Investigation only: generated by `tools/projects/HardcodeAudit/` over every `*.cs` under `src/`.");
		r.AppendLine("Nothing in `src/` was changed. Categories: **verified** (the line or the comment block above it");
		r.AppendLine("names a shipped file, a decompiled address, a `DAT_` symbol or a `docs/` page), **shape** (a");
		r.AppendLine("buffer, timeout, stride, state or format offset — implementation, not game data), **unverified**.");
		r.AppendLine();
		r.AppendLine("Kinds: **coalesce fallback** (`?? value`), **ternary default** (`cond ? x : literal`), **clamp bound**,");
		r.AppendLine("**zero guard** (`if (x <= 0)`), **switch case**, **lookup table**.");
		r.AppendLine();
		r.AppendLine("| severity | meaning |");
		r.AppendLine("|---|---|");
		r.AppendLine("| P0 | unverified fallback on the data path — can silently replace island data |");
		r.AppendLine("| P1 | unverified value elsewhere |");
		r.AppendLine("| P2 | verified constant that can still clamp or substitute |");
		r.AppendLine("| P3 | verified/shape value with no substitution risk |");
		r.AppendLine();
		r.AppendLine("| | |");
		r.AppendLine("|---|---:|");
		foreach (string severity in new[] { "P0", "P1", "P2", "P3" })
		{
			r.AppendLine($"| {severity} | {ranked.Count(f => f.Severity == severity):N0} |");
		}
		r.AppendLine($"| total | {ranked.Count:N0} |");
		r.AppendLine();
		foreach (string severity in new[] { "P0", "P1", "P2", "P3" })
		{
			List<Finding> group = ranked.Where(f => f.Severity == severity).ToList();
			if (group.Count == 0)
			{
				continue;
			}
			r.AppendLine($"## {severity} ({group.Count:N0})");
			r.AppendLine();
			r.AppendLine("| file:line | kind | category | code |");
			r.AppendLine("|---|---|---|---|");
			foreach (Finding f in group)
			{
				string code = f.Code.Trim().Replace("|", "\\|");
				if (code.Length > 140)
				{
					code = code[..140] + "…";
				}
				r.AppendLine($"| `{f.File}:{f.Line}` | {f.Kind} | {f.Category} | `{code}` |");
			}
			r.AppendLine();
		}
		Directory.CreateDirectory(Path.GetDirectoryName(output) ?? ".");
		File.WriteAllText(output, r.ToString());
		Console.WriteLine($"findings {ranked.Count:N0}  P0 {ranked.Count(f => f.Severity == "P0")}  P1 {ranked.Count(f => f.Severity == "P1")}  P2 {ranked.Count(f => f.Severity == "P2")}  P3 {ranked.Count(f => f.Severity == "P3")}  -> {output}");
		return 0;
	}

	private static void Add(List<Finding> findings, string file, int line, string kind, string code, string category, bool dataPath, string detail)
	{
		findings.Add(new Finding(file, line, kind, code, category, dataPath, "P3"));
	}

	private static string StripComment(string line)
	{
		int index = line.IndexOf("//", StringComparison.Ordinal);
		return index < 0 ? line : line[..index];
	}
}
