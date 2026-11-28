using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>One text-overlay vertex: position, atlas UV and colour.</summary>
internal struct TextVertex
{
	public Vector2 Position;
	public Vector2 Uv;
	public Vector3 Color;
}
