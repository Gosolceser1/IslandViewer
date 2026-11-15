namespace IslandEditor.Sequence;

/// <summary>
/// Counts what the streaming sequence actually pulls. One meter per run, so every check can state
/// how many bytes it caused instead of asserting a feeling.
/// </summary>
public sealed class StreamMeter
{
	/// <summary>Stored bytes handed to the reader, summed over every archive read.</summary>
	public long ArchiveBytes { get; private set; }

	/// <summary>Number of archive reads (one per entry, never per chunk).</summary>
	public int ArchiveReads { get; private set; }

	/// <summary>Largest single entry read, so a whole-archive load cannot hide in the average.</summary>
	public long LargestRead { get; private set; }

	/// <summary>Uncompressed bytes produced by the page decoders.</summary>
	public long DecodedBytes { get; private set; }

	/// <summary>Number of documents decoded (height + mesh).</summary>
	public int DecodedDocuments { get; private set; }

	public void RecordArchiveRead(long storedBytes)
	{
		ArchiveBytes += storedBytes;
		ArchiveReads++;
		if (storedBytes > LargestRead)
		{
			LargestRead = storedBytes;
		}
	}

	public void RecordDecoded(long bytes)
	{
		DecodedBytes += bytes;
		DecodedDocuments++;
	}
}
