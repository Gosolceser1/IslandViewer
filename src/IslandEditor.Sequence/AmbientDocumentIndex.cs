using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;

namespace IslandEditor.Sequence;

/// <summary>
/// How the engine finds an ambient document by name.
///
/// <para><b>Anno 1800</b> (PROVEN, Anno1800.exe): the ambient manager is given <c>data/config/engine/ambientsettings/</c>
/// (UTF-16, referenced at 0x14031d96a / 0x1403c052f) and <c>sub_141dfc590</c> enumerates <c>%ls/global/*.xml</c> (each loaded
/// by <c>sub_141dfcc80</c>, root <c>GlobalAmbientInfo</c> or <c>AmbientArea</c>) and <c>%ls/local/*.xml</c> (each loaded by
/// <c>sub_141dfdb50</c>, root <c>AmbientArea</c>). Both loaders key the document by its root's <c>Name</c> element, not by
/// the file name. A session then names its document (<c>GlobalAmbientName</c>, string 0x141171990). 5 of the 89 shipped
/// local documents have a Name that differs from the file stem by more than letter case (e.g. <c>portrait_light_.xml</c> is
/// <c>Portrait Light </c>), so the file-stem rule is not the engine's.</para>
///
/// <para>INFERRED: the patterns are not recursive (no <c>**</c>), so only direct children are indexed; the name comparison is
/// ordinal (the map's comparer is not traced); duplicate names are counted and printed, the first in path order kept (the
/// engine's insert-or-replace behaviour is not traced).</para>
///
/// <para><b>Other games</b>: the ambient loader is not traced; the profile's file-stem rule is used and labelled.</para>
/// </summary>
public static class AmbientDocumentIndex
{
	private sealed record Index(Dictionary<string, string> Local, Dictionary<string, string> Global, List<string> Problems);

	// One index per game for the process, as the engine builds it once at startup (sub_141dfc590). A source that lists only
	// an island's own files (the GPU-side resolvers' view) cannot enumerate the folder; it reuses the index built from the
	// first source that could, since both read the same archive.
	private static readonly ConcurrentDictionary<GamePathTable, Index> Indices = new();
	private static readonly ConcurrentDictionary<string, byte> Reported = new();
	private static readonly Regex RootName = new(@"<(?:AmbientArea|GlobalAmbientInfo)>\s*(?:<[^>]+>[^<]*</[^>]*>\s*)*?<Name>([^<]*)<", RegexOptions.Compiled);

	/// <summary>True when this game's ambient lookup is the traced engine rule (Anno 1800).</summary>
	public static bool EngineKeyedByName(GamePathTable paths) => ReferenceEquals(paths, GameProfiles.Anno1800.Paths);

	/// <summary>The archive path of the local ambient document the engine selects for <paramref name="name"/>, or null.</summary>
	public static string? LocalPath(IGameDataSource source, GamePathTable paths, string name) =>
		Resolve(source.Paths, p => source.Read(p), p => source.TryFind(p, out _), paths, name, global: false);

	/// <summary>The same lookup for a caller that holds an archive listing and a reader instead of an <see cref="IGameDataSource"/>.</summary>
	public static string? LocalPath(IEnumerable<string> archivePaths, Func<string, byte[]?> read, GamePathTable paths, string name) =>
		Resolve(archivePaths, read, p => read(p) != null, paths, name, global: false);

	/// <summary>The same lookup for a caller that holds an archive listing and a reader instead of an <see cref="IGameDataSource"/>.</summary>
	public static string? GlobalPath(IEnumerable<string> archivePaths, Func<string, byte[]?> read, GamePathTable paths, string name) =>
		Resolve(archivePaths, read, p => read(p) != null, paths, name, global: true);

	/// <summary>
	/// The lookup for a caller that has only a reader (no listing): the engine index built by a full-archive caller. Before
	/// that index exists (or for a game whose loader is not traced) the file-stem path is returned and printed as NOT the
	/// engine's lookup.
	/// </summary>
	public static string? GlobalPathForReader(GamePathTable paths, string name)
	{
		if (EngineKeyedByName(paths) && Indices.TryGetValue(paths, out Index? index))
		{
			return index.Global.TryGetValue(name, out string? found) ? found : null;
		}
		Once($"reader.{name}", $"ambient   global '{name}': the engine index is not built in this process (reader-only caller), so the file-stem path <global>/<name>.xml is used - NOT the engine's lookup");
		return paths.AmbientGlobalFile(name) is { } relative ? paths.GamePath(relative) : null;
	}

	/// <summary>The archive path of the global ambient document the engine selects for <paramref name="name"/>, or null.</summary>
	public static string? GlobalPath(IGameDataSource source, GamePathTable paths, string name) =>
		Resolve(source.Paths, p => source.Read(p), p => source.TryFind(p, out _), paths, name, global: true);

	private static string? Resolve(IEnumerable<string> archivePaths, Func<string, byte[]?> read, Func<string, bool> exists, GamePathTable paths, string name, bool global)
	{
		if (!EngineKeyedByName(paths))
		{
			string? relative = global ? paths.AmbientGlobalFile(name) : paths.AmbientLocalFile(name);
			string? path = relative == null ? null : paths.GamePath(relative);
			Once($"stem.{global}", $"ambient   this game's ambient loader is not traced; {(global ? "global" : "local")} documents are found by the file-stem rule <folder>/<name>.xml (NOT the engine's lookup)");
			return path != null && exists(path) ? path : null;
		}
		if (!Indices.TryGetValue(paths, out Index? index))
		{
			Index built = Build(archivePaths, read, paths);
			if (built.Local.Count == 0 && built.Global.Count == 0)
			{
				Once($"empty.{name}", $"ambient   this data source enumerates no ambient document (it lists only part of the archive); '{name}' cannot be looked up until a full-archive source has built the engine index");
				return null;
			}
			index = Indices.GetOrAdd(paths, built);
		}
		Dictionary<string, string> map = global ? index.Global : index.Local;
		return map.TryGetValue(name, out string? found) ? found : null;
	}

	private static Index Build(IEnumerable<string> archivePaths, Func<string, byte[]?> read, GamePathTable paths)
	{
		List<string> problems = [];
		Dictionary<string, string> local = Scan(archivePaths, read, paths.GamePath(paths.AmbientLocalFolder) + "/", problems);
		Dictionary<string, string> global = paths.AmbientGlobalFolder == null ? new(StringComparer.Ordinal) : Scan(archivePaths, read, paths.GamePath(paths.AmbientGlobalFolder) + "/", problems);
		Console.WriteLine($"ambient   engine index (sub_141dfc590): {local.Count} local and {global.Count} global document(s) keyed by their root <Name> (sub_141dfdb50 / sub_141dfcc80){(problems.Count > 0 ? $"; {problems.Count} not indexed: " + string.Join("; ", problems) : "")}");
		return new Index(local, global, problems);
	}

	private static Dictionary<string, string> Scan(IEnumerable<string> archivePaths, Func<string, byte[]?> read, string folder, List<string> problems)
	{
		Dictionary<string, string> map = new(StringComparer.Ordinal);
		foreach (string path in archivePaths.Where(p => p.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
			&& p.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
			&& p.IndexOf('/', folder.Length) < 0).Order(StringComparer.Ordinal))
		{
			byte[]? bytes = read(path);
			if (bytes == null)
			{
				problems.Add($"{path}: listed but not readable");
				continue;
			}
			string text = Encoding.UTF8.GetString(bytes);
			Match match = RootName.Match(text);
			if (!match.Success)
			{
				problems.Add($"{path}: no AmbientArea/GlobalAmbientInfo root with a Name");
				continue;
			}
			string name = match.Groups[1].Value;
			if (!map.TryAdd(name, path))
			{
				problems.Add($"{path}: duplicate Name '{name}' (kept {map[name]})");
			}
		}
		return map;
	}

	private static void Once(string key, string line)
	{
		if (Reported.TryAdd(key, 0))
		{
			Console.WriteLine(line);
		}
	}
}
