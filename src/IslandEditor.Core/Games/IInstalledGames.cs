using System.Collections.Generic;

namespace IslandEditor.Core.Games;

public interface IInstalledGames
{
	IReadOnlyList<InstalledGame> Find();
}
