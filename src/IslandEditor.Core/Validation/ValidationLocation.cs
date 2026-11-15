using System;

namespace IslandEditor.Core.Validation;

public sealed record ValidationLocation(float MinX, float MinZ, float MaxX, float MaxZ)
{
	public float CentreX => (MinX + MaxX) * 0.5f;

	public float CentreZ => (MinZ + MaxZ) * 0.5f;

	public float Extent => MathF.Max(MathF.Abs(MaxX - MinX), MathF.Abs(MaxZ - MinZ));

	public static ValidationLocation At(float x, float z)
	{
		return new ValidationLocation(x, z, x, z);
	}
}
