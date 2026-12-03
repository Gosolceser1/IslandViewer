using System.Text.RegularExpressions;

namespace IslandEditor.Tests;

/// <summary>
/// Project rule: nothing engine-side is typed into the viewer - every value is read from the exe or the game data at run
/// time (EngineConstant.*, GameExecutable reads), and anything unreadable is NOT FOUND. This test fails the build when a
/// source line ADDS one of the typical hardcode shapes. Lines that existed when the guard was introduced are listed in
/// <c>HardcodeBaseline.txt</c> (to be removed as they are replaced by engine reads; the list may only shrink).
///
/// Shapes caught (comment lines are ignored):
///   - numeric constants:        const float/double/int/uint/long/short/byte ... =
///   - decimal float literals:   0.2f, 1.5f, 0.25 ...      (engine values belong in .rdata / instruction immediates)
///   - typed game-data paths:    "data/..."                 (paths come from the exe's strings or the game's documents)
///
/// To record the current state (only when told to, after review): set ISLAND_HARDCODE_BASELINE_WRITE=1 and run this test.
/// </summary>
public class HardcodeGuardTests
{
	private static readonly Regex[] Shapes =
	[
		new(@"\bconst\s+(float|double|int|uint|long|ulong|short|ushort|byte|sbyte)\s+\w+\s*=", RegexOptions.Compiled),
		new(@"(?<![\w.])\d+\.\d+(?:[eE][-+]?\d+)?[fFdDmM]?(?![\w.])", RegexOptions.Compiled),
		new("\"data/", RegexOptions.Compiled),
	];

	private static readonly Regex StringLiteral = new(@"\$?@?""(?:[^""\\]|\\.)*""", RegexOptions.Compiled);

	private static readonly Regex ExeAddressConstant = new(@"\bconst\s+(ulong|long)\s+\w+\s*=\s*0x1[45][0-9a-fA-F]{7}\b", RegexOptions.Compiled);

	private static readonly string[] SourceFolders = ["src/IslandEditor.Viewer", "src/IslandEditor.Rendering"];

	private static string RepoRoot()
	{
		for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
		{
			if (Directory.Exists(Path.Combine(dir.FullName, "src")) && Directory.Exists(Path.Combine(dir.FullName, "tests")))
			{
				return dir.FullName;
			}
		}
		throw new InvalidOperationException("repository root not found from " + AppContext.BaseDirectory);
	}

	/// <summary>One finding per (file, trimmed line) - line numbers are not part of the key, so edits elsewhere do not churn it.</summary>
	private static SortedSet<string> Scan(string root)
	{
		SortedSet<string> found = new(StringComparer.Ordinal);
		foreach (string folder in SourceFolders)
		{
			string full = Path.Combine(root, folder);
			if (!Directory.Exists(full))
			{
				continue;
			}
			foreach (string file in Directory.EnumerateFiles(full, "*.cs", SearchOption.AllDirectories))
			{
				string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
				if (relative.Contains("/obj/", StringComparison.Ordinal) || relative.Contains("/bin/", StringComparison.Ordinal))
				{
					continue;
				}
				foreach (string raw in File.ReadLines(file))
				{
					string line = raw.Trim();
					if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("*", StringComparison.Ordinal))
					{
						continue;
					}
					// Numbers inside string literals are log/report text (formats such as {x:0.0##}), not values; paths are
					// checked on the raw line because a typed "data/..." literal IS the hardcode. Exe addresses kept as
					// constants (0x14xxxxxxx) are where values are read from, not values.
					string code = StringLiteral.Replace(line, "\"\"");
					bool hit = Shapes[0].IsMatch(code) && !ExeAddressConstant.IsMatch(code)
						|| Shapes[1].IsMatch(code)
						|| Shapes[2].IsMatch(line);
					if (hit)
					{
						found.Add(relative + " | " + line);
					}
				}
			}
		}
		return found;
	}

	[Fact]
	public void NoNewHardcodedEngineValues()
	{
		string root = RepoRoot();
		string baselinePath = Path.Combine(root, "tests", "IslandEditor.Tests", "HardcodeBaseline.txt");
		SortedSet<string> current = Scan(root);
		if (Environment.GetEnvironmentVariable("ISLAND_HARDCODE_BASELINE_WRITE") == "1")
		{
			File.WriteAllLines(baselinePath, current);
			return;
		}
		HashSet<string> baseline = File.Exists(baselinePath)
			? new(File.ReadAllLines(baselinePath), StringComparer.Ordinal)
			: new(StringComparer.Ordinal);
		List<string> added = current.Where(item => !baseline.Contains(item)).ToList();
		Assert.True(added.Count == 0,
			$"{added.Count} new hardcoded value(s) - read them from Anno1800.exe / game data (EngineConstant.*) or report NOT FOUND; do not add them to the baseline:\n"
			+ string.Join("\n", added.Take(60)));
	}
}
