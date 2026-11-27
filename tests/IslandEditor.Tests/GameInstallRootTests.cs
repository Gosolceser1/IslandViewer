using IslandEditor.Core.Games;

namespace IslandEditor.Tests;

/// <summary>
/// The install-root normalisation behind the folder pickers. A user may point at the game root (the
/// folder that holds <c>maindata</c> and <c>Bin</c>) or at <c>maindata</c> itself, and the value a
/// picker saves/returns is handed back to a relaunch as the game folder — so it must always be the
/// root, for both games. This is what made File &gt; Open Game Folder refuse a valid Anno 117 folder.
/// </summary>
public sealed class GameInstallRootTests
{
	[Fact]
	public void BothGamesResolveTheRootFromTheRootOrFromMaindata()
	{
		foreach (GameProfile profile in new[] { GameProfiles.Anno1800, GameProfiles.Anno117 })
		{
			string? root = GameInstallLocator.Find(profile);
			Assert.False(string.IsNullOrEmpty(root), $"{profile.DisplayName} install not found");
			Assert.Equal(root, GameInstallLocator.InstallRootOf(root!));
			string maindata = Path.Combine(root!, "maindata");
			Assert.Equal(root, GameInstallLocator.InstallRootOf(maindata));
			// The game predicates stay per game: the folder is an install of its own game only.
			Assert.True(GameInstallLocator.IsInstallOf(root!, profile));
			foreach (GameProfile other in new[] { GameProfiles.Anno1800, GameProfiles.Anno117 }.Where(candidate => candidate != profile))
			{
				Assert.False(GameInstallLocator.IsInstallOf(root!, other));
			}
		}
	}

	[Fact]
	public void ANonInstallFolderResolvesToNothing()
	{
		Assert.Null(GameInstallLocator.InstallRootOf(Path.GetTempPath()));
		Assert.Null(GameInstallLocator.InstallRootOf(""));
	}
}
