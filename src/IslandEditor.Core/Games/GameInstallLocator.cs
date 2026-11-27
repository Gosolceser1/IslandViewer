using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Win32;

namespace IslandEditor.Core.Games;

/// <summary>
/// Finds the Anno 1800 install on whatever machine this runs on: what the launchers themselves recorded, never a
/// typed path. Every candidate must pass <see cref="GameInstall.TryDetect"/>, so a stale launcher entry is ignored.
/// </summary>
public static class GameInstallLocator
{
	/// <summary>The per-user file holding the folder chosen through File &gt; Open Game Folder.</summary>
	public static string SavedChoicePath { get; } = Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IslandEditor", "game-folder.txt");

	/// <summary>The install folder, or null when nothing on this machine is an Anno 1800 install.</summary>
	public static string? Find() => Find(GameProfiles.Anno1800);

	/// <summary>The install of one game. A new game only needs its profile in <see cref="GameProfiles"/>; the launcher lookups are shared.</summary>
	public static string? Find(GameProfile profile) => Candidates(profile).FirstOrDefault(folder => IsInstallOf(folder, profile));

	/// <summary>
	/// Every game this machine has, one entry per installed game in <see cref="GameProfiles.All"/> order
	/// (Anno 1800 first). This is what a launch picker lists: the install it can open now, not a guess.
	/// </summary>
	public static IReadOnlyList<GameInstall> Installed()
	{
		List<GameInstall> installs = [];
		foreach (GameProfile profile in GameProfiles.All)
		{
			if (Find(profile) is not { } folder || !GameInstall.TryDetect(folder, out GameInstall? install, out _))
			{
				continue;
			}
			if (!installs.Any(found => string.Equals(found.ArchiveFolder, install.ArchiveFolder, StringComparison.OrdinalIgnoreCase)))
			{
				installs.Add(install);
			}
		}
		return installs;
	}

	/// <summary>The folder the user chose last time, or null; not validated here.</summary>
	public static string? SavedFolder() => ReadSaved();

	/// <summary>True when <paramref name="folder"/> really is an Anno 1800 install.</summary>
	public static bool IsAnno1800(string folder) => IsInstallOf(folder, GameProfiles.Anno1800);

	/// <summary>True when <paramref name="folder"/> is an install of <paramref name="profile"/>'s game.</summary>
	public static bool IsInstallOf(string folder, GameProfile profile) =>
		!string.IsNullOrWhiteSpace(folder) && GameInstall.TryDetect(folder, out GameInstall? install, out _) && install.Profile == profile;

	/// <summary>
	/// The install root of <paramref name="folder"/> — the folder that holds <c>maindata</c> and
	/// <c>Bin</c> — whichever install folder was pointed at (the root itself, or <c>maindata</c> inside
	/// it). Null when the folder is not an install of any supported game. This is what a picker must
	/// remember: a folder handed back to a relaunch is opened as the game folder, and only the root
	/// works for both games' archive layout.
	/// </summary>
	public static string? InstallRootOf(string folder)
	{
		if (string.IsNullOrWhiteSpace(folder) || !GameInstall.TryDetect(folder, out GameInstall? install, out _))
		{
			return null;
		}
		return Path.GetDirectoryName(install.ArchiveFolder) is { Length: > 0 } parent ? parent : install.ArchiveFolder;
	}

	/// <summary>Remembers the user's choice for later launches.</summary>
	public static void Save(string folder)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(SavedChoicePath)!);
		File.WriteAllText(SavedChoicePath, folder);
	}

	/// <summary>The folder a game's own environment variable names, if any (one variable per game).</summary>
	private static string? EnvironmentFolder(GameProfile profile) => profile.Id switch
	{
		GameId.Anno1800 => Environment.GetEnvironmentVariable("ANNO1800_DIR"),
		GameId.Anno117 => Environment.GetEnvironmentVariable("ANNO117_DIR"),
		_ => null,
	};

	/// <summary>Explicit settings first, then each launcher's own records.</summary>
	private static IEnumerable<string> Candidates(GameProfile profile)
	{
		string? environment = EnvironmentFolder(profile);
		if (!string.IsNullOrWhiteSpace(environment))
		{
			yield return environment;
		}
		string? saved = ReadSaved();
		if (saved != null)
		{
			yield return saved;
		}
		if (!OperatingSystem.IsWindows())
		{
			yield break;
		}
		foreach (string folder in SteamFolders().Concat(UbisoftFolders()).Concat(EpicFolders()))
		{
			yield return folder;
		}
	}

	private static string? ReadSaved()
	{
		try
		{
			return File.Exists(SavedChoicePath) ? File.ReadAllText(SavedChoicePath).Trim() : null;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}

	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
	private static IEnumerable<string> SteamFolders()
	{
		string? root = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") as string
			?? Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam")?.GetValue("InstallPath") as string;
		return new SteamLibraryGames(root).Find().Select(game => game.Folder);
	}

	/// <summary>Ubisoft Connect lists every installed game under one key; each is checked rather than matched by id.</summary>
	[System.Runtime.Versioning.SupportedOSPlatform("windows")]
	private static IEnumerable<string> UbisoftFolders()
	{
		using RegistryKey? installs = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs");
		if (installs == null)
		{
			return [];
		}
		List<string> folders = [];
		foreach (string id in installs.GetSubKeyNames())
		{
			using RegistryKey? game = installs.OpenSubKey(id);
			if (game?.GetValue("InstallDir") is string folder)
			{
				folders.Add(folder.Replace('/', '\\').TrimEnd('\\'));
			}
		}
		return folders;
	}

	/// <summary>The Epic launcher keeps one JSON manifest per installed game.</summary>
	private static IEnumerable<string> EpicFolders()
	{
		string manifests = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests");
		if (!Directory.Exists(manifests))
		{
			return [];
		}
		List<string> folders = [];
		foreach (string file in Directory.EnumerateFiles(manifests, "*.item"))
		{
			try
			{
				using JsonDocument document = JsonDocument.Parse(File.ReadAllText(file));
				if (document.RootElement.TryGetProperty("InstallLocation", out JsonElement location) && location.GetString() is { } folder)
				{
					folders.Add(folder);
				}
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
			{
				continue;
			}
		}
		return folders;
	}
}
