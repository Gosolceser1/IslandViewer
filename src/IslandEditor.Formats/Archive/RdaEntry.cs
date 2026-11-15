namespace IslandEditor.Formats.Archive;

public readonly record struct RdaEntry(string Path, long Offset, long StoredSize, long Size, long Timestamp, RdaBlockFlags Flags, int ResidentBuffer)
{
	public bool IsDeleted => (Flags & RdaBlockFlags.Deleted) != 0;
}
