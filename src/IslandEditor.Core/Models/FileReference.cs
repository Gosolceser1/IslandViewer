using IslandEditor.Core.Enums;

namespace IslandEditor.Core.Models;

public sealed class FileReference
{
	public required string RelativePath { get; init; }

	public FileKind Kind { get; init; } = FileKind.Unknown;

	public long SizeInBytes { get; init; }
}
