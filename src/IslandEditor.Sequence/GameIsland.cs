using System.Globalization;
using System.Text.RegularExpressions;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// One island, addressed the way the engine addresses it: the bundle and the pages (mesh / height /
/// texture) are live entries in a <see cref="IGameDataSource"/>, so the same island opens from the
/// installed archives or from a self-contained package. Nothing is decoded to disk; a page is read
/// on demand through the source.
/// </summary>
public sealed class GameIsland
{
	private static readonly Regex PageName = new(@"^(?<kind>meshes|normalmaps)/(?<level>\d+)/(?<x>\d+)x(?<y>\d+)\.(?<ext>tmc|ctt)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private GameIsland(string bundlePath, string name, string pageFolder, IReadOnlyList<GameIslandPage> pages)
	{
		BundlePath = bundlePath;
		Name = name;
		PageFolder = pageFolder;
		Pages = pages;
		Meshes = pages.Where(p => p.Kind == GameIslandPageKind.Mesh).ToArray();
		Heights = pages.Where(p => p.Kind == GameIslandPageKind.Height).ToArray();
	}

	public string BundlePath { get; }

	public string Name { get; }

	/// <summary>Virtual folder that holds the island's pages, e.g. <c>…/&lt;island&gt;/_gamedata/&lt;island&gt;/</c>.</summary>
	public string PageFolder { get; }

	public IReadOnlyList<GameIslandPage> Pages { get; }

	public IReadOnlyList<GameIslandPage> Meshes { get; }

	public IReadOnlyList<GameIslandPage> Heights { get; }

	/// <summary>
	/// Resolves an island from the index. The page folder is the bundle's folder plus
	/// <c>_gamedata/&lt;name&gt;/</c>; if that yields nothing the pages are searched by name so a
	/// different layout still resolves.
	/// </summary>
	public static GameIsland Open(RdaFileSystem index, string bundlePath)
	{
		return OpenCore(
			bundlePath,
			index.Files.Select(file => file.Path),
			path => index.TryFind(path, out RdaFileSystemEntry file)
				? new GameSourceEntry(file.Path, file.Entry.Size, file.Entry.Offset, file.Archive)
				: null);
	}

	/// <summary>Resolves an island from any source: archives or an extracted package.</summary>
	public static GameIsland Open(IGameDataSource source, string bundlePath)
	{
		return OpenCore(
			bundlePath,
			source.Paths,
			path => source.TryFind(path, out GameSourceEntry entry) ? entry : null);
	}

	private static GameIsland OpenCore(string bundlePath, IEnumerable<string> paths, Func<string, GameSourceEntry?> find)
	{
		string name = Path.GetFileNameWithoutExtension(bundlePath);
		string directory = bundlePath[..bundlePath.LastIndexOf('/')];
		string folder = directory + "/_gamedata/" + name + "/";
		List<GameIslandPage> pages = Resolve(paths, find, folder);
		if (pages.Count == 0)
		{
			pages = ResolveBySuffix(paths, find, "/_gamedata/" + name + "/");
		}
		return new GameIsland(bundlePath, name, folder, pages);
	}

	private static List<GameIslandPage> Resolve(IEnumerable<string> paths, Func<string, GameSourceEntry?> find, string folder)
	{
		List<GameIslandPage> pages = new();
		foreach (string path in paths)
		{
			if (!path.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			GameSourceEntry? entry = find(path);
			if (entry != null)
			{
				Add(pages, entry.Value, path[folder.Length..]);
			}
		}
		return pages;
	}

	private static List<GameIslandPage> ResolveBySuffix(IEnumerable<string> paths, Func<string, GameSourceEntry?> find, string suffix)
	{
		List<GameIslandPage> pages = new();
		foreach (string path in paths)
		{
			int at = path.IndexOf(suffix, StringComparison.OrdinalIgnoreCase);
			if (at < 0)
			{
				continue;
			}
			GameSourceEntry? entry = find(path);
			if (entry != null)
			{
				Add(pages, entry.Value, path[(at + suffix.Length)..]);
			}
		}
		return pages;
	}

	private static void Add(List<GameIslandPage> pages, GameSourceEntry entry, string relative)
	{
		Match match = PageName.Match(relative);
		if (!match.Success)
		{
			return;
		}
		GameIslandPageKind kind = match.Groups["kind"].Value.Equals("meshes", StringComparison.OrdinalIgnoreCase)
			? GameIslandPageKind.Mesh
			: GameIslandPageKind.Height;
		pages.Add(new GameIslandPage(
			entry.Path,
			kind,
			int.Parse(match.Groups["level"].Value, CultureInfo.InvariantCulture),
			int.Parse(match.Groups["x"].Value, CultureInfo.InvariantCulture),
			int.Parse(match.Groups["y"].Value, CultureInfo.InvariantCulture),
			entry.Size,
			entry.Offset,
			entry.Archive));
	}

	public GameIslandPage? Mesh(int level, int x, int y)
	{
		return Meshes.FirstOrDefault(p => p.Level == level && p.X == x && p.Y == y);
	}

	public GameIslandPage? Height(int level, int x, int y)
	{
		return Heights.FirstOrDefault(p => p.Level == level && p.X == x && p.Y == y);
	}

	public byte[] Read(RdaFileSystem index, RdaFileSystemReader reader, GameIslandPage page)
	{
		return ReadPage(index, reader, page);
	}

	/// <summary>Reads one page's stored bytes; nothing else is touched, so a page stays lazy.</summary>
	public static byte[] ReadPage(RdaFileSystem index, RdaFileSystemReader reader, GameIslandPage page)
	{
		if (!index.TryFind(page.Path, out RdaFileSystemEntry entry))
		{
			throw new InvalidDataException($"page not found: {page.Path}");
		}
		return reader.Read(entry);
	}

	/// <summary>Reads one page from any source.</summary>
	public static byte[] ReadPage(IGameDataSource source, GameIslandPage page)
	{
		return source.Read(page.Path);
	}
}
