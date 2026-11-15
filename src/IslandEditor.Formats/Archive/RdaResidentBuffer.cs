namespace IslandEditor.Formats.Archive;

public readonly record struct RdaResidentBuffer(long Offset, long StoredSize, long Size, RdaBlockFlags Flags);
