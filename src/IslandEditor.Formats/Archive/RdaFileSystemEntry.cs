namespace IslandEditor.Formats.Archive;

public readonly record struct RdaFileSystemEntry(int Archive, RdaEntry Entry)
{
	public string Path => Entry.Path;
}
