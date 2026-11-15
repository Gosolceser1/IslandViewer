using System;

namespace IslandEditor.Formats.Archive;

[Flags]
public enum RdaBlockFlags
{
	None = 0,
	Compressed = 1,
	Encrypted = 2,
	MemoryResident = 4,
	Deleted = 8
}
