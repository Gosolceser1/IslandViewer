namespace IslandEditor.Sequence;

public sealed record GameIslandPage(
	string Path,
	GameIslandPageKind Kind,
	int Level,
	int X,
	int Y,
	long Size,
	long Offset,
	int Archive);
