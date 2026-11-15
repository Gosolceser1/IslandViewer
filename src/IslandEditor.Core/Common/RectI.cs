using System;

namespace IslandEditor.Core.Common;

public readonly record struct RectI(int Left, int Top, int Right, int Bottom)
{
	public bool Intersects(RectI other)
	{
		return Left <= other.Right && other.Left <= Right && Top <= other.Bottom && other.Top <= Bottom && Left <= Right && Top <= Bottom && other.Left <= other.Right && other.Top <= other.Bottom;
	}

	public RectI Union(RectI other)
	{
		if (other.Left > other.Right || other.Top > other.Bottom)
		{
			return this;
		}
		if (Left > Right || Top > Bottom)
		{
			return other;
		}
		return new RectI(Math.Min(Left, other.Left), Math.Min(Top, other.Top), Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));
	}

	public override string ToString()
	{
		return $"[{Left}, {Top}, {Right}, {Bottom}]";
	}
}
