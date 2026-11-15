using IslandEditor.Core.Games;
using Microsoft.Win32;

namespace IslandEditor.Viewer;

/// <summary>The folder dialog behind File &gt; Open Game Folder, the game picker's Locate… and the first launch when no install is found.</summary>
internal static class GameFolderPicker
{
	/// <summary>
	/// Asks for a game folder until the user picks a real install or cancels; a valid choice is remembered.
	/// <paramref name="isInstall"/> decides which game counts (default: Anno 1800), so the picker's Locate…
	/// on the Anno 117 card accepts only an Anno 117 install.
	/// </summary>
	public static string? Ask(Action<string> reject, Func<string, bool>? isInstall = null)
	{
		isInstall ??= GameInstallLocator.IsAnno1800;
		while (true)
		{
			OpenFolderDialog dialog = new() { Title = "Select the game folder (the one that contains maindata and Bin)" };
			if (dialog.ShowDialog() != true)
			{
				return null;
			}
			if (isInstall(dialog.FolderName))
			{
				GameInstallLocator.Save(dialog.FolderName);
				return dialog.FolderName;
			}
			reject($"'{dialog.FolderName}' is not an install of that game. Choose the folder that contains maindata and Bin.");
		}
	}
}
