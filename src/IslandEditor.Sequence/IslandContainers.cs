using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Which files are islands, decided from the data and the engine's own names - never from an extension
/// or a folder list (a typed rule silently drops whatever it does not anticipate: DLC and scenario island
/// roots were missed that way, 2026-11-24).
///
/// <para>An island is an RDA container (header "Resource File V", ASCII or UTF-16 - the archive format's
/// magic) whose members include the two documents the Anno 1800 engine opens from an island by name:
/// <c>rd3d.data</c> (UTF-16 string 0x1450763e0, opened at 0x1411764b6 inside <c>FUN_1411763e0</c>, the island
/// document list) and <c>gamedata.data</c> (0x1450dda78, opened at 0x14072f29a). Over the installed game this
/// finds 301 containers (`SequenceCore --load --islands`), the same population the island catalogue lists.</para>
///
/// <para>Pairing a container with its <c>.a7minfo</c> stays a name rule because the engine's is one:
/// <c>FUN_1411710e0</c> swaps the UTF-16 <c>".a7m"</c> (0x145150d18) for <c>".a7minfo"</c> (0x145150d28).</para>
/// </summary>
public static class IslandContainers
{
	public const string TerrainMember = "rd3d.data";
	public const string GameDataMember = "gamedata.data";

	private static readonly byte[] MagicAscii = "Resource File V"u8.ToArray();
	private static readonly byte[] MagicUtf16 = Encoding.Unicode.GetBytes("Resource File V");

	private static readonly ConditionalWeakTable<IGameDataSource, IReadOnlyList<string>> Cache = new();

	/// <summary>Every island container in <paramref name="source"/>, sorted; computed once per source.</summary>
	public static IReadOnlyList<string> Find(IGameDataSource source)
	{
		return Cache.GetValue(source, Scan);
	}

	/// <summary>The same set, for membership tests.</summary>
	public static IReadOnlySet<string> Set(IGameDataSource source)
	{
		return Find(source).ToHashSet(StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>Every island container of an archive index (opens it as an <see cref="ArchiveGameDataSource"/>).</summary>
	public static IReadOnlyList<string> Find(RdaFileSystem index, RdaFileSystemReader reader)
	{
		return Find(new ArchiveGameDataSource(index, reader));
	}

	/// <summary>True when <paramref name="bytes"/> are an RDA container holding both island members.</summary>
	public static bool IsIslandContainer(string path, byte[] bytes)
	{
		if (!HasRdaMagic(bytes))
		{
			return false;
		}
		try
		{
			using RdaArchive archive = RdaArchive.FromBytes(path, bytes);
			bool terrain = false;
			bool game = false;
			foreach (RdaEntry entry in archive.Files)
			{
				terrain |= string.Equals(entry.Path, TerrainMember, StringComparison.OrdinalIgnoreCase);
				game |= string.Equals(entry.Path, GameDataMember, StringComparison.OrdinalIgnoreCase);
			}
			return terrain && game;
		}
		catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException)
		{
			Console.WriteLine($"NOT FOUND  container {path} has the RDA header but did not open: {ex.Message}");
			return false;
		}
	}

	private static bool HasRdaMagic(ReadOnlySpan<byte> head) =>
		head.StartsWith(MagicAscii) || head.StartsWith(MagicUtf16);

	private static IReadOnlyList<string> Scan(IGameDataSource source)
	{
		ConcurrentBag<string> islands = [];
		Parallel.ForEach(source.Paths, path =>
		{
			if (!HasRdaMagic(source.ReadPrefix(path, MagicUtf16.Length)))
			{
				return;
			}
			if (IsIslandContainer(path, source.Read(path)))
			{
				islands.Add(path);
			}
		});
		return islands.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
	}
}
