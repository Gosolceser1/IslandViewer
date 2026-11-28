using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// Source-style ratchets: rules the codebase already follows, asserted so a new file cannot silently
/// reintroduce the old style. They are cheap (one pass over the sources) and need no analyzer package.
/// </summary>
public sealed class SourceStyleTests
{
	private static readonly Regex FileScopedNamespace = new(@"^\s*namespace\s+[\w\.]+\s*;\s*$", RegexOptions.Compiled);
	private static readonly Regex NamespaceLine = new(@"^\s*namespace\s+[\w\.]+\s*(?<end>[;{]?)\s*$", RegexOptions.Compiled);

	[Fact]
	public void EverySourceFileUsesAFileScopedNamespace()
	{
		string root = RepositoryRoot();
		Assert.True(Directory.Exists(root), root);
		List<string> offenders = [];
		foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
		{
			if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
				|| file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
			{
				continue;
			}

			string[] lines = File.ReadAllLines(file);
			bool blockScoped = false;
			for (int i = 0; i < lines.Length; i++)
			{
				Match match = NamespaceLine.Match(lines[i]);
				if (!match.Success)
				{
					continue;
				}
				if (FileScopedNamespace.IsMatch(lines[i]))
				{
					continue;
				}
				// `namespace X` followed by `{` on the next non-empty line is the old block style.
				string terminator = match.Groups["end"].Value;
				if (terminator == "{")
				{
					blockScoped = true;
					break;
				}
				int next = i + 1;
				while (next < lines.Length && lines[next].Trim().Length == 0)
				{
					next++;
				}
				if (next < lines.Length && lines[next].TrimStart().StartsWith('{'))
				{
					blockScoped = true;
					break;
				}
			}
			if (blockScoped)
			{
				offenders.Add($"{file}: block-scoped namespace");
			}
		}
		Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders.Take(20)));
	}

	private static string RepositoryRoot([System.Runtime.CompilerServices.CallerFilePath] string path = "")
	{
		string? dir = Path.GetDirectoryName(path);
		while (dir != null && !(Directory.Exists(Path.Combine(dir, "src")) && Directory.Exists(Path.Combine(dir, "tests"))))
		{
			dir = Path.GetDirectoryName(dir);
		}
		return dir ?? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));
	}
	[Fact]
	public void NoSourceFileSuppressesAWarning()
	{
		List<string> offenders = [];
		Func<string, bool> suppress = line =>
			line.Contains("#pragma warning disable", StringComparison.Ordinal)
			|| line.Contains("SuppressMessage", StringComparison.Ordinal);
		offenders.AddRange(ScanSources("src", suppress));
		// The ratchet covers the tool sources too: a suppression there hides the same warning from the
		// build and the analyzer, and the review found the old scan stopped at src/.
		offenders.AddRange(ScanSources("tools", suppress));
		offenders.AddRange(ScanProjectFiles("*.csproj", line => line.Contains("<NoWarn>", StringComparison.Ordinal)));
		offenders.AddRange(ScanProjectFiles(".editorconfig", line => Regex.IsMatch(line, @"severity\s*=\s*none", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)));
		Assert.True(offenders.Count == 0,
			"a warning must be fixed, not silenced (the build is warning-free):" + Environment.NewLine
			+ string.Join(Environment.NewLine, offenders.Take(20)));
	}

	[Fact]
	public void NoSourceFileThrowsNotImplementedException()
	{
		List<string> offenders = ScanSources("src", line => line.Contains("NotImplementedException", StringComparison.Ordinal));
		Assert.True(offenders.Count == 0,
			"no placeholder implementations: print NOT FOUND + RenderOmission instead:" + Environment.NewLine
			+ string.Join(Environment.NewLine, offenders.Take(20)));
	}

	private static List<string> ScanProjectFiles(string pattern, Func<string, bool> isOffender)
	{
		string root = RepositoryRoot();
		List<string> offenders = [];
		foreach (string file in Directory.EnumerateFiles(root, pattern, SearchOption.AllDirectories))
		{
			if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
				|| file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
			{
				continue;
			}
			string[] lines = File.ReadAllLines(file);
			for (int i = 0; i < lines.Length; i++)
			{
				if (isOffender(lines[i]))
				{
					offenders.Add($"{file}:{i + 1}: {lines[i].Trim()}");
				}
			}
		}
		return offenders;
	}

	private static List<string> ScanSources(string folder, Func<string, bool> isOffender)
	{
		string root = RepositoryRoot();
		List<string> offenders = [];
		foreach (string file in Directory.EnumerateFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
		{
			if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
				|| file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
			{
				continue;
			}
			string[] lines = File.ReadAllLines(file);
			for (int i = 0; i < lines.Length; i++)
			{
				if (isOffender(lines[i]))
				{
					offenders.Add($"{file}:{i + 1}: {lines[i].Trim()}");
				}
			}
		}
		return offenders;
	}
}