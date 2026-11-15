namespace IslandEditor.Sequence;

/// <summary>
/// One texture slot of a terrain material: the source name the material document declares (a
/// <c>.psd</c>) and the shipped <c>&lt;stem&gt;_0.dds</c>, <c>_1.dds</c>, … files (B5). The list is
/// in index order and stops at the first missing level; it is never padded.
/// </summary>
public sealed record IslandTextureMipChain(
	string Slot,
	string? SourceFile,
	IReadOnlyList<string> Files);
