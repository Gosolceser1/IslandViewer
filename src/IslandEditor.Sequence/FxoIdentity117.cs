using System.Globalization;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --fxo-identity &lt;gameFolder&gt; &lt;csv&gt;</c>: resolves every Anno 117 compiled-effect group to the
/// shipped effect it compiles from, and writes the table as a dated evidence file.
///
/// <para>
/// The work is <see cref="FxoIndex117.BuildOrLoad"/> — the same index the viewer reads at run time — so this command
/// cannot report a mapping the viewer would not see. It prints every group that could not be resolved with its
/// candidates; those stay unresolved rather than being assigned by a tie-break.
/// </para>
/// </summary>
public static class FxoIdentity117
{
	/// <summary>Where the index is cached; the install's own index hash is the key, so a patched game rebuilds it.</summary>
	public static string IndexPath(string key) =>
		Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo117-index-{key}.tsv");

	public static int Run(string gameFolder, string csvPath)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		using GameFileDatabase database = GameFileDatabase.Open(Directory.Exists(maindata) ? maindata : gameFolder);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		FxoIndex117 fxo = FxoIndex117.BuildOrLoad(
			database.Md5Hex,
			source.Paths,
			source.Read,
			GameProfiles.Anno117.FileDb,
			IndexPath(database.Md5Hex),
			Console.WriteLine);

		using StreamWriter csv = new(csvPath);
		csv.WriteLine("group,files,techniques,matched_effect,score,candidates,locals,shaders");
		int resolved = 0, ambiguous = 0, unmatched = 0, descriptionOnly = 0;
		foreach (FxoGroup117 group in fxo.Groups.OrderBy(group => group.Id, StringComparer.Ordinal))
		{
			IdentityMatch match = group.Match;
			string verdict;
			if (group.Techniques.Count == 0)
			{
				descriptionOnly++;
				verdict = string.Empty;
			}
			else if (match.Verdict == IdentityVerdict.Resolved && match.Effect != null)
			{
				resolved++;
				verdict = match.Effect;
			}
			else
			{
				if (match.Verdict == IdentityVerdict.Ambiguous)
				{
					ambiguous++;
				}
				else
				{
					unmatched++;
				}
				verdict = match.Verdict.ToString().ToUpperInvariant();
			}
			string candidates = match.Effect == null ? match.Candidates : $"{match.Effect}:{match.Exclusive}+{match.Shared}";
			csv.WriteLine($"{group.Id},{group.Files},\"{string.Join(';', group.Techniques)}\",{verdict},{match.Exclusive + match.Shared},{candidates},\"{string.Join(';', group.Locals)}\",\"{string.Join(';', group.Shaders)}\"");
			if (group.Techniques.Count > 0 && match.Verdict == IdentityVerdict.Resolved)
			{
				continue;
			}
			if (group.Techniques.Count == 0)
			{
				continue;
			}
			Console.WriteLine($"  {verdict,-9} {group.Id}  {group.Files:N0} file(s)  techniques {string.Join(',', group.Techniques)}");
			Console.WriteLine($"            candidates: {match.Candidates}");
		}
		Console.WriteLine($"identity {resolved} group(s) resolved, {ambiguous} ambiguous, {unmatched} unmatched, {descriptionOnly} description-only");
		Console.WriteLine($"csv      {csvPath}");
		return 0;
	}
}
