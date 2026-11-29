namespace IslandEditor.Sequence;

/// <summary>
/// The island's ambient selection, read by the loader. <c>Name</c> is <c>GlobalAmbientName</c> from
/// <c>gamedata.data</c>; <c>Path</c> is the local ambient document it resolves to, or <c>null</c>
/// when the name or the file is NOT FOUND. <c>Water</c> is that document's <c>&lt;Water&gt;</c> block,
/// parsed by the same <see cref="AmbientWater"/> reader the water pass uses, so the loader carries the
/// values 1:1 instead of only the path (a field the document does not carry stays <c>null</c>).
/// </summary>
public sealed record IslandAmbient(string? Name, string? Path, AmbientWater? Water = null);
