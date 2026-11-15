using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using IslandEditor.Core.Common;

namespace IslandEditor.Core.Games;

public sealed class SteamLibraryGames(string? steamRoot) : IInstalledGames
{
	public IReadOnlyList<InstalledGame> Find()
	{
		List<InstalledGame> list = new List<InstalledGame>();
		if (string.IsNullOrWhiteSpace(steamRoot) || !Directory.Exists(steamRoot))
		{
			return list;
		}
		foreach (string item in Libraries(steamRoot))
		{
			foreach (GameProfile item2 in GameProfiles.All)
			{
				int? steamAppId = item2.Install.SteamAppId;
				if (!steamAppId.HasValue)
				{
					continue;
				}
				int valueOrDefault = steamAppId.GetValueOrDefault();
				string text = InstallFolder(item, valueOrDefault);
				if (text != null)
				{
					if (GameInstall.TryDetect(text, out GameInstall install, out string problem) && install.Profile == item2)
					{
						list.Add(new InstalledGame(text, install));
						continue;
					}
					DiagnosticsLog.Write(LogCategory.Files, $"Steam names '{text}' as app {valueOrDefault} ({item2.Id}), but it is not that game's install: {problem}", LogLevel.Warning);
				}
			}
		}
		return list;
	}

	private static IEnumerable<string> Libraries(string steamRoot)
	{
		List<string> list = new List<string> { Path.GetFullPath(steamRoot) };
		string file = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
		string text = ReadText(file);
		if (text != null)
		{
			foreach (Match item in PathEntry().Matches(text))
			{
				list.Add(Path.GetFullPath(Unescape(item.Groups[1].Value)));
			}
		}
		return list.Distinct<string>(StringComparer.OrdinalIgnoreCase);
	}

	private static string? InstallFolder(string library, int appId)
	{
		string file = Path.Combine(library, "steamapps", $"appmanifest_{appId}.acf");
		string text = ReadText(file);
		if (text != null)
		{
			Match match = InstallDirEntry().Match(text);
			if (match?.Success ?? false)
			{
				string text2 = Path.Combine(library, "steamapps", "common", Unescape(match.Groups[1].Value));
				return Directory.Exists(text2) ? text2 : null;
			}
		}
		return null;
	}

	private static string? ReadText(string file)
	{
		if (!File.Exists(file))
		{
			return null;
		}
		try
		{
			return File.ReadAllText(file);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			DiagnosticsLog.Write(LogCategory.Files, "Steam file unreadable: '" + file + "': " + ex.Message, LogLevel.Warning);
			return null;
		}
	}

	private static string Unescape(string value)
	{
		return value.Replace("\\\\", "\\").Replace("\\\"", "\"");
	}

	private static readonly Regex PathEntryRegex = new Regex("\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.CultureInvariant);

	private static readonly Regex InstallDirEntryRegex = new Regex("\"installdir\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.CultureInvariant);

	private static Regex PathEntry()
	{
		return PathEntryRegex;
	}

	private static Regex InstallDirEntry()
	{
		return InstallDirEntryRegex;
	}
}
