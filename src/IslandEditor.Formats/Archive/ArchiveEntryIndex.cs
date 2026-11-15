using IslandEditor.Core.Enums;

namespace IslandEditor.Formats.Archive;

public sealed class ArchiveEntryIndex
{
	public string RelativePath { get; init; } = string.Empty;

	public long SizeInBytes { get; init; }

	public FileKind Kind { get; set; } = FileKind.Unknown;
}
