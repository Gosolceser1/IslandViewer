using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Games;

public sealed record GameInstall(GameProfile Profile, string ArchiveFolder, string? Executable)
{
	private const int MaximumSearchDepth = 4;

	public IReadOnlyList<string> Archives()
	{
		IReadOnlyList<string> readOnlyList = Profile.ArchiveSet.Order(Directory.GetFiles(ArchiveFolder, "*.rda"));
		if (readOnlyList.Count == 0)
		{
			throw new IOException(TextCatalog.F($"{Profile.DisplayName} : aucune archive de données dans {ArchiveFolder}."));
		}
		return readOnlyList;
	}

	public static GameInstall Detect(string folder)
	{
		if (!TryDetect(folder, out GameInstall install, out string problem))
		{
			throw new IOException(problem);
		}
		return install;
	}

	public static bool TryDetect(string folder, [NotNullWhen(true)] out GameInstall? install, out string problem)
	{
		install = null;
		problem = TextCatalog.F($"This folder does not hold the archives of any supported game ({string.Join(", ", GameProfiles.All.Select((GameProfile profile) => profile.DisplayName))}).");
		if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
		{
			return false;
		}
		List<(GameProfile, string)> list = DirectMatches(Path.GetFullPath(folder));
		if (list.Count == 0)
		{
			list = SearchedMatches(Path.GetFullPath(folder));
		}
		if (list.Count == 0)
		{
			return false;
		}
		GameProfile[] array = list.Select<(GameProfile, string), GameProfile>(((GameProfile Profile, string ArchiveFolder) match) => match.Profile).Distinct().ToArray();
		if (array.Length > 1)
		{
			problem = TextCatalog.F(FormattableStringFactory.Create("Ce dossier contient plusieurs jeux ({0}) : choisissez le dossier d’un seul jeu.", string.Join(", ", array.Select((GameProfile game) => game.DisplayName))));
			return false;
		}
		string item = list[0].Item2;
		GameProfile gameProfile = array[0];
		string directoryName = Path.GetDirectoryName(item);
		if (directoryName != null)
		{
			GameProfile gameProfile2 = OtherExecutable(gameProfile, directoryName);
			if (gameProfile2 != null)
			{
				problem = TextCatalog.F($"Les archives de ce dossier sont celles de {gameProfile.DisplayName}, mais l’exécutable est celui de {gameProfile2.DisplayName}.");
				return false;
			}
		}
		string text = ((directoryName == null) ? null : gameProfile.Install.ExecutableUnder(directoryName));
		install = new GameInstall(gameProfile, item, (text != null && File.Exists(text)) ? text : null);
		return true;
	}

	private static List<(GameProfile Profile, string ArchiveFolder)> DirectMatches(string folder)
	{
		List<(GameProfile, string)> list = new List<(GameProfile, string)>();
		foreach (GameProfile item in GameProfiles.All)
		{
			string[] array = new string[2]
			{
				Path.Combine(folder, item.Install.ArchiveFolder),
				folder
			};
			foreach (string text in array)
			{
				if (Confirms(item, text))
				{
					list.Add((item, text));
					break;
				}
			}
		}
		return list;
	}

	private static List<(GameProfile Profile, string ArchiveFolder)> SearchedMatches(string folder)
	{
		Dictionary<GameProfile, (string Folder, int Archives, int Depth)> best = new Dictionary<GameProfile, (string, int, int)>();
		Walk(folder, 0);
		List<(GameProfile Profile, string ArchiveFolder)> matches = new List<(GameProfile, string)>();
		foreach (KeyValuePair<GameProfile, (string Folder, int Archives, int Depth)> pair in best)
		{
			matches.Add((pair.Key, pair.Value.Folder));
		}
		return matches;
		void Walk(string directory, int depth)
		{
			string[] archives = ArchiveNames(directory);
			foreach (GameProfile item in GameProfiles.All.Where((GameProfile profile) => profile.Install.IsConfirmedBy(archives)))
			{
				if (!best.TryGetValue(item, out (string, int, int) value) || archives.Length > value.Item2 || (archives.Length == value.Item2 && depth < value.Item3))
				{
					best[item] = (directory, archives.Length, depth);
				}
			}
			if (depth >= MaximumSearchDepth)
			{
				return;
			}
			foreach (string item2 in Subdirectories(directory))
			{
				Walk(item2, depth + 1);
			}
		}
	}

	private static bool Confirms(GameProfile profile, string archiveFolder)
	{
		return Directory.Exists(archiveFolder) && profile.Install.IsConfirmedBy(ArchiveNames(archiveFolder));
	}

	private static GameProfile? OtherExecutable(GameProfile profile, string installRoot)
	{
		return GameProfiles.All.FirstOrDefault((GameProfile other) => other != profile && File.Exists(other.Install.ExecutableUnder(installRoot)));
	}

	private static string[] ArchiveNames(string directory)
	{
		try
		{
			return (from path in Directory.GetFiles(directory, "*.rda")
				select Path.GetFileName(path)).ToArray();
		}
		catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException)
		{
			return Array.Empty<string>();
		}
	}

	private static IEnumerable<string> Subdirectories(string directory)
	{
		string[] directories;
		try
		{
			directories = Directory.GetDirectories(directory);
		}
		catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException)
		{
			return Array.Empty<string>();
		}
		return directories.Where(delegate(string path)
		{
			string fileName = Path.GetFileName(path);
			return !fileName.StartsWith('$') && !fileName.Equals("System32", StringComparison.OrdinalIgnoreCase);
		});
	}
}
