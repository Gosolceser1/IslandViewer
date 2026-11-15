namespace IslandEditor.Sequence;

/// <summary>
/// One static object record under the island's schema-decoded
/// <c>AreaManagerData/AreaObjectManager/GameObject/objects</c> tree. Values remain the exact
/// text emitted by the shipped FileDB schema; variation and skin fields are not normalized into
/// guessed asset paths.
/// </summary>
public sealed record AreaObjectPlacement(
	string? Guid,
	string? ObjectFolderId,
	string? Position,
	string? Direction,
	string? Variation,
	IReadOnlyList<string> Variations,
	IReadOnlyList<string> SkinGuids,
	AreaObjectDataNode Data,
	string? Scale = null,
	string? Orientation = null,
	string? Color = null,
	string? DyeColorDetail = null,
	string? Container = null,
	string? ConfigFilename = null);

/// <summary>A schema-decoded gamedata subtree with repeated child elements preserved in order.</summary>
public sealed record AreaObjectDataNode(string Name, string? Value, IReadOnlyList<AreaObjectDataNode> Children);
