using IslandEditor.Core.Games;
using Microsoft.Win32;

namespace IslandEditor.Viewer;

/// <summary>The folder dialog behind File &gt; Open Game Folder, the game picker's Locate… and the first launch when no install is found.</summary>
internal static class GameFolderPicker
{
	/// <summary>
	/// Asks for a game folder until the user picks a real install or cancels; a valid choice is remembered.
	/// <paramref name="isInstall"/> decides which game counts. The default accepts <b>either</b> supported
	/// game — File &gt; Open Game Folder must be able to open an Anno 117 install on a machine that only
	/// has 117 — while the picker's Locate… passes its own card's predicate so a card cannot be located
	/// with the other game's folder.
	/// </summary>
	public static string? Ask(Action<string> reject, Func<string, bool>? isInstall = null)
	{
		isInstall ??= AnyInstall;
		while (true)
		{
			OpenFolderDialog dialog = new() { Title = "Select the game folder (the one that contains maindata and Bin)" };
			if (dialog.ShowDialog() != true)
			{
				return null;
			}
			if (!isInstall(dialog.FolderName))
			{
				reject($"'{dialog.FolderName}' is not an install of that game. Choose the folder that contains maindata and Bin.");
				continue;
			}
			// Save and return the INSTALL ROOT: the user may have picked <root>\maindata, and a relaunch
			// passes the value back as the game folder, where only the root is right for both games.
			string root = GameInstallLocator.InstallRootOf(dialog.FolderName) ?? dialog.FolderName;
			GameInstallLocator.Save(root);
			return root;
		}
	}

	/// <summary>True for an install of any supported game (Anno 1800 or Anno 117).</summary>
	private static bool AnyInstall(string folder) => GameInstallLocator.InstallRootOf(folder) != null;
}
