using IslandEditor.Core.Common;
using IslandEditor.Core.Enums;

namespace IslandEditor.Core.Terrain;

public sealed class GroundObjectInstance
{
	public int Id { get; set; }

	public string ObjectFileName { get; set; } = string.Empty;

	public GroundObjectKind Kind { get; set; } = GroundObjectKind.Unknown;

	public Float2 PositionXZ { get; set; }

	public float RotationY { get; set; }

	public float Coverage { get; set; }

	public GroundObjectInstance Clone()
	{
		return new GroundObjectInstance
		{
			Id = Id,
			ObjectFileName = ObjectFileName,
			Kind = Kind,
			PositionXZ = PositionXZ,
			RotationY = RotationY,
			Coverage = Coverage
		};
	}
}
