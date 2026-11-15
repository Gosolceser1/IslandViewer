using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Pulls island pages one at a time. A request either hits the residency cache or causes exactly
/// one archive read and one decode; there is no enumeration that reads ahead, so the caller decides
/// the working set.
/// </summary>
public sealed class IslandPageStreamer(
	RdaFileSystem index,
	RdaFileSystemReader reader,
	GameFileDbFormat format,
	PageResidency cache,
	StreamMeter meter)
{
	public byte[] Get(GameIslandPage page)
	{
		if (cache.TryGet(page.Path, out byte[] cached))
		{
			return cached;
		}
		byte[] stored = ReadStored(page, out RdaFileSystemEntry entry);
		meter.RecordArchiveRead(entry.Entry.StoredSize);
		byte[] document = Decode(page, stored);
		meter.RecordDecoded(document.Length);
		cache.Add(page.Path, document);
		return document;
	}

	/// <summary>Reads and decodes without touching the cache, for the determinism check.</summary>
	public byte[] ReadDirect(GameIslandPage page)
	{
		byte[] stored = ReadStored(page, out _);
		return Decode(page, stored);
	}

	private byte[] ReadStored(GameIslandPage page, out RdaFileSystemEntry entry)
	{
		if (!index.TryFind(page.Path, out entry))
		{
			throw new InvalidDataException($"page not found: {page.Path}");
		}
		return reader.Read(entry);
	}

	private byte[] Decode(GameIslandPage page, byte[] stored)
	{
		return page.Kind == GameIslandPageKind.Mesh
			? MeshPageReader.Decode(page, stored, format).Document
			: HeightPageReader.Decode(page, stored, format).Document;
	}
}
