namespace IslandEditor.Sequence;

/// <summary>
/// The material set the island resolves to. <c>Path</c> is the file the index actually holds;
/// <c>null</c> means the set named by the document (or the profile fallback) is NOT FOUND.
/// <c>Source</c> records which rule selected it: <c>rd3d Terrain/MaterialSetFileName</c> when the
/// island names a set, <c>profile default</c> when it does not, <c>NOT FOUND</c> when neither
/// yields a name.
/// </summary>
public sealed record IslandMaterialSet(
	string? Name,
	string? Path,
	string Source,
	IReadOnlyList<IslandMaterial> Materials);
