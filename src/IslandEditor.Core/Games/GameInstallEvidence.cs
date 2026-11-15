using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace IslandEditor.Core.Games;

public sealed record GameInstallEvidence(string ExecutablePath, string ArchiveFolder, IReadOnlyList<string> ConfirmingArchivePatterns, int? SteamAppId = null, string? UserConfigFolder = null)
{
	public bool IsConfirmedBy(IReadOnlyCollection<string> archiveFileNames)
	{
		return ConfirmingArchivePatterns.All((string pattern) => archiveFileNames.Any((string name) => Regex.IsMatch(name, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)));
	}

	public string ExecutableUnder(string installRoot)
	{
		return Path.Combine(installRoot, ExecutablePath.Replace('/', Path.DirectorySeparatorChar));
	}
}
