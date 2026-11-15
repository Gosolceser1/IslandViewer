using System.Numerics;

namespace IslandEditor.Core.Data;

/// <summary>
/// One terrain vertex as the game stores it: 16 bytes, four little-endian uint16 and two packed
/// RGBA8 colours. The layout is proved by the data — decoding bytes 8..11 as a normal gives unit
/// vectors on every vertex of a 30,554-vertex page.
///
/// <code>
///  0  u16 x            island grid X
///  2  u16 heightRaw    world Y = heightRaw / 256 - 128
///  4  u16 z            island grid Z
///  6  u16 u            texture U = u / 65535
///  8  u32 normalRGBA8  XYZ = c/255*2-1, A = texture V low byte
/// 12  u32 tangentRGBA8 XYZ = c/255*2-1, A = texture V high byte
/// </code>
/// The sign of the unpacked normal Y is the skirt flag; the shader does <c>abs(normal.y)</c> after
/// reading it (terrain_baking.fx, vsBaking).
/// </summary>
public readonly record struct NuggetVertex(
	Vector3 Position,
	Vector3 Normal,
	Vector3 Tangent,
	Vector2 TexCoord,
	bool IsSkirt);
