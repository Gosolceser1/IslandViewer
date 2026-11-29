using System.Globalization;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --fxo-family117 &lt;gameFolder&gt; &lt;effectName&gt;</c>: what the viewer would see for one Anno 117
/// shipped effect — the group it resolves to, the global build the viewer's rule picks, and the variant count at each
/// MSAA sample count the device can be created with.
///
/// <para>
/// This is the acceptance probe for <see cref="FxoFamily117"/>: it prints the same numbers the viewer's shipped-effect
/// pass will use, so a family that resolves to nothing is visible before a frame is rendered.
/// </para>
/// </summary>
public static class FxoFamily117Command
{
	public static int Run(string gameFolder, string effectName)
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
			FxoIdentity117.IndexPath(database.Md5Hex),
			Console.WriteLine);

		Console.WriteLine($"effect   {effectName}");
		if (fxo.Effects.TryGetValue(effectName, out IdentityMatch? match))
		{
			Console.WriteLine($"match    {match.Verdict} group {match.Effect ?? "(none)"} evidence {match.Exclusive}+{match.Shared} candidates {match.Candidates}");
		}
		else
		{
			Console.WriteLine("match    no container group in this install");
			return 1;
		}
		if (match.Effect is { } group && fxo.Group(group) is { } record)
		{
			Console.WriteLine($"group    {record.Id}  {record.Files:N0} container(s)  {record.Techniques.Count} technique(s)  {record.Locals.Count} local name(s)");
			Console.WriteLine($"         techniques {string.Join(',', record.Techniques)}");
		}
		Console.WriteLine("globals");
		Console.WriteLine("    " + FxoFamily117.DescribeGlobals(fxo, effectName).Replace("\n", "\n    "));

		int ok = 0;
		foreach (int samples in new[] { 1, 2, 4 })
		{
			bool loaded = FxoFamily117.TryLoadForDevice(fxo, effectName, samples, out FxoFamily family, out string detail);
			Console.WriteLine($"samples={samples}  {(loaded ? "LOADED" : "EMPTY ")}  {detail}");
			if (!loaded)
			{
				continue;
			}
			ok++;
			Console.WriteLine($"         vocabulary {family.Vocabulary.Count} define(s); NUM_BONES_PER_VERTEX values: {string.Join(',', family.ValuesOf("NUM_BONES_PER_VERTEX"))}");
			// Two concrete lookups: the empty local set and one with a bone count, the shape a material produces.
			Console.WriteLine($"         Find([]) -> {family.Find(Array.Empty<string>()) ?? "no empty-local variant"}");
			string[] one = family.Vocabulary.Where(name => name.StartsWith("NUM_BONES_PER_VERTEX=", StringComparison.Ordinal)).Take(1).ToArray();
			if (one.Length > 0)
			{
				Console.WriteLine($"         Find([{one[0]}]) -> {family.Find(one) ?? "no variant"}");
			}
		}
		return ok > 0 ? 0 : 2;
	}
}
