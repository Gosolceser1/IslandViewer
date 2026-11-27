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
	string? ConfigFilename = null)
{
	/// <summary>
	/// <c>Mesh/Conditions</c>: the render object's condition mask. The Mesh component serializer (<c>0x141067810</c>)
	/// reads it into component+0x14 with default 0 (<c>FUN_1400997c0(.., "Conditions", +0x14, 0)</c>), and the
	/// component posts it unchanged at creation (<c>0x141064f09</c>: <c>OBJECT_SET_CONDITIONS</c>, value
	/// <c>[comp+0x14]</c>, mask <c>0xffffffff</c>). Shipped islands: 29,124 placements carry it, all 134217728.
	/// </summary>
	public uint Conditions { get; init; }

	/// <summary>
	/// <c>Mesh/SequenceData/CurrentSequenceID</c>: the sequence the object runs, or -1 when absent (the SequenceData
	/// default <c>0xffffffff</c>, 0x141067810). 9,686 shipped placements carry one (39 distinct IDs).
	/// </summary>
	public int CurrentSequenceId { get; init; } = -1;
}

/// <summary>A schema-decoded gamedata subtree with repeated child elements preserved in order.</summary>
public sealed record AreaObjectDataNode(string Name, string? Value, IReadOnlyList<AreaObjectDataNode> Children);
