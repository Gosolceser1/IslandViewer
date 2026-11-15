namespace IslandEditor.Sequence;

/// <summary>
/// The island's ambient selection. <c>Name</c> is <c>GlobalAmbientName</c> from
/// <c>gamedata.data</c>; <c>Path</c> is the local ambient document it resolves to, or <c>null</c>
/// when the name or the file is NOT FOUND. The ambient document itself is not parsed here.
/// </summary>
public sealed record IslandAmbient(string? Name, string? Path);
