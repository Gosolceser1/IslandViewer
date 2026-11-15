namespace IslandEditor.Sequence;

/// <summary>
/// One top-level manager of an island's <c>gamedata.data</c> document, named by the document
/// itself. The attributes are the document's own names; their content stays in the document and is
/// read on demand, so a manager with megabytes of state costs only its name list here.
/// </summary>
public sealed record GameDataSection(string Path, string Name, IReadOnlyList<string> AttributeNames);
