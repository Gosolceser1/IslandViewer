using System;
using System.Collections.Generic;

namespace IslandEditor.Core.Common;

public sealed class TexelTiles
{
	private readonly bool[] _tiles;

	public int Width { get; }

	public int Height { get; }

	public int TileSize { get; }

	public int TilesX { get; }

	public int TilesY { get; }

	public TexelTiles(int width, int height, int tileSize = 16)
	{
		Width = Math.Max(0, width);
		Height = Math.Max(0, height);
		TileSize = Math.Max(1, tileSize);
		TilesX = (Width + TileSize - 1) / TileSize;
		TilesY = (Height + TileSize - 1) / TileSize;
		_tiles = new bool[TilesX * TilesY];
	}

	public bool IsMarked(int tileX, int tileY)
	{
		return _tiles[tileY * TilesX + tileX];
	}

	public void MarkTile(int tileX, int tileY)
	{
		_tiles[tileY * TilesX + tileX] = true;
	}

	public void Mark(RectI texels)
	{
		int num = Math.Max(0, texels.Left);
		int num2 = Math.Max(0, texels.Top);
		int num3 = Math.Min(Width - 1, texels.Right);
		int num4 = Math.Min(Height - 1, texels.Bottom);
		if (num > num3 || num2 > num4)
		{
			return;
		}
		for (int i = num2 / TileSize; i <= num4 / TileSize; i++)
		{
			for (int j = num / TileSize; j <= num3 / TileSize; j++)
			{
				MarkTile(j, i);
			}
		}
	}

	public IReadOnlyList<RectI> Rectangles()
	{
		List<RectI> list = new List<RectI>();
		for (int i = 0; i < TilesY; i++)
		{
			for (int j = 0; j < TilesX; j++)
			{
				if (IsMarked(j, i))
				{
					int num = j;
					for (; j + 1 < TilesX && IsMarked(j + 1, i); j++)
					{
					}
					list.Add(new RectI(num * TileSize, i * TileSize, Math.Min(Width - 1, j * TileSize + TileSize - 1), Math.Min(Height - 1, i * TileSize + TileSize - 1)));
				}
			}
		}
		return list;
	}

	public RectI? Bounds()
	{
		RectI? rectI = null;
		foreach (RectI item in Rectangles())
		{
			rectI = rectI?.Union(item) ?? item;
		}
		return rectI;
	}
}
