namespace IslandEditor.Core.Common;

public readonly record struct Int2(int X, int Y)
{
	public override string ToString()
	{
		return $"{X} x {Y}";
	}
}
