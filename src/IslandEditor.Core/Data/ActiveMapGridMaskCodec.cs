using System;
using System.Collections.Generic;
using System.Linq;
using IslandEditor.Core.Common;

namespace IslandEditor.Core.Terrain;

public static class ActiveMapGridMaskCodec
{
	/// <summary>
	/// World units per <c>Terrain/ActiveMap</c> cell. INFERRED but corroborated: a shipped island is
	/// <c>GridWidth 4096</c> steps × <c>UnitScale 0.03125</c> = 128 world units, and its
	/// <c>ActiveMap</c> is 16 × 16 cells, so 128 / 16 = 8 (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §3.2). The
	/// class has no header access, so the derived value is named here; every caller must pass world
	/// units, not grid steps (0…4096), or the mask silently clamps into the last cell.
	/// </summary>
	public const int RootUnitsPerCell = 8;

	public static int WordsPerRow(Int2 grid)
	{
		return (grid.X > 0) ? ((grid.X + 31) / 32) : 0;
	}

	public static int ExpectedWordCount(Int2 grid)
	{
		return Math.Max(0, grid.Y) * WordsPerRow(grid);
	}

	public static bool HasAnyActiveCell(IReadOnlyList<bool>? mask)
	{
		return (mask is bool[] array) ? (Array.IndexOf(array, value: true) >= 0) : (mask?.Any((bool v) => v) ?? false);
	}

	public static int CountActiveCells(IReadOnlyList<bool>? mask)
	{
		return mask?.Count((bool v) => v) ?? 0;
	}

	public static bool IsCellActive(IReadOnlyList<bool>? mask, Int2 grid, int x, int y)
	{
		int num = Math.Max(0, grid.X);
		int num2 = Math.Max(0, grid.Y);
		if (mask == null || num <= 0 || num2 <= 0 || x < 0 || y < 0 || x >= num || y >= num2)
		{
			return false;
		}
		int num3 = y * num + x;
		return num3 >= 0 && num3 < mask.Count && mask[num3];
	}

	public static bool IsRootPointActive(IReadOnlyList<bool>? mask, Int2 grid, double rootX, double rootY)
	{
		int num = Math.Max(0, grid.X);
		int num2 = Math.Max(0, grid.Y);
		if (mask == null || num <= 0 || num2 <= 0 || !HasAnyActiveCell(mask))
		{
			return true;
		}
		int x = Math.Clamp((int)Math.Floor(rootX / RootUnitsPerCell), 0, num - 1);
		int y = Math.Clamp((int)Math.Floor(rootY / RootUnitsPerCell), 0, num2 - 1);
		return IsCellActive(mask, grid, x, y);
	}

	public static Float2 FindNearestActiveRootPoint(IReadOnlyList<bool> activeMask, Int2 grid, double rootX, double rootY)
	{
		double num = double.PositiveInfinity;
		float x = (float)Math.Clamp(rootX, 0.0, grid.X * RootUnitsPerCell);
		float y = (float)Math.Clamp(rootY, 0.0, grid.Y * RootUnitsPerCell);
		for (int i = 0; i < grid.Y; i++)
		{
			for (int j = 0; j < grid.X; j++)
			{
				if (IsCellActive(activeMask, grid, j, i))
				{
					double num2 = ((double)j + 0.5) * RootUnitsPerCell;
					double num3 = ((double)i + 0.5) * RootUnitsPerCell;
					double num4 = num2 - rootX;
					double num5 = num3 - rootY;
					double num6 = num4 * num4 + num5 * num5;
					if (num6 < num)
					{
						num = num6;
						x = (float)num2;
						y = (float)num3;
					}
				}
			}
		}
		return new Float2(x, y);
	}

	public static bool IsMaterialTexelActive(IReadOnlyList<bool> mask, Int2 grid, double rootWidth, double rootHeight, int materialWidth, int materialHeight, int x, int y)
	{
		double rootX = ((double)x + 0.5) / Math.Max(1.0, materialWidth) * rootWidth;
		double rootY = ((double)y + 0.5) / Math.Max(1.0, materialHeight) * rootHeight;
		return IsRootPointActive(mask, grid, rootX, rootY);
	}

	public static bool IsWorldPointActive(IReadOnlyList<bool>? mask, Int2 grid, double worldX, double worldZ, int gridWidth, int gridHeight)
	{
		int num = Math.Max(0, grid.X);
		int num2 = Math.Max(0, grid.Y);
		if (mask == null || num <= 0 || num2 <= 0 || !HasAnyActiveCell(mask))
		{
			return true;
		}
		double num3 = Math.Clamp(worldX, 0.0, Math.Max(1.0, gridWidth));
		double num4 = Math.Clamp(worldZ, 0.0, Math.Max(1.0, gridHeight));
		int x = Math.Clamp((int)Math.Floor(num3 / Math.Max(1.0, gridWidth) * (double)num), 0, num - 1);
		int y = Math.Clamp((int)Math.Floor(num4 / Math.Max(1.0, gridHeight) * (double)num2), 0, num2 - 1);
		return IsCellActive(mask, grid, x, y);
	}

	public static bool IntersectsWorldBounds(IReadOnlyList<bool>? mask, Int2 grid, double minWorldX, double minWorldZ, double maxWorldX, double maxWorldZ, int gridWidth, int gridHeight)
	{
		int num = Math.Max(0, grid.X);
		int num2 = Math.Max(0, grid.Y);
		if (mask == null || num <= 0 || num2 <= 0 || !HasAnyActiveCell(mask))
		{
			return true;
		}
		int num3 = Math.Clamp((int)Math.Floor(Math.Min(minWorldX, maxWorldX) / Math.Max(1.0, gridWidth) * (double)num), 0, num - 1);
		int num4 = Math.Clamp((int)Math.Ceiling(Math.Max(minWorldX, maxWorldX) / Math.Max(1.0, gridWidth) * (double)num), 0, num - 1);
		int num5 = Math.Clamp((int)Math.Floor(Math.Min(minWorldZ, maxWorldZ) / Math.Max(1.0, gridHeight) * (double)num2), 0, num2 - 1);
		int num6 = Math.Clamp((int)Math.Ceiling(Math.Max(minWorldZ, maxWorldZ) / Math.Max(1.0, gridHeight) * (double)num2), 0, num2 - 1);
		for (int i = num5; i <= num6; i++)
		{
			for (int j = num3; j <= num4; j++)
			{
				if (IsCellActive(mask, grid, j, i))
				{
					return true;
				}
			}
		}
		return false;
	}

	public static bool[] ExpandDirectionalOuterEdges(IReadOnlyList<bool>? source, Int2 grid, int leftCells, int topCells, int rightCells, int bottomCells)
	{
		int num = Math.Max(0, grid.X);
		int num2 = Math.Max(0, grid.Y);
		bool[] array = new bool[num * num2];
		if (num <= 0 || num2 <= 0)
		{
			return array;
		}
		if (source != null)
		{
			for (int i = 0; i < Math.Min(array.Length, source.Count); i++)
			{
				array[i] = source[i];
			}
		}
		for (int j = 0; j < Math.Max(0, leftCells); j++)
		{
			ExpandOneCellLeft(array, num, num2);
		}
		for (int k = 0; k < Math.Max(0, rightCells); k++)
		{
			ExpandOneCellRight(array, num, num2);
		}
		for (int l = 0; l < Math.Max(0, topCells); l++)
		{
			ExpandOneCellTop(array, num, num2);
		}
		for (int m = 0; m < Math.Max(0, bottomCells); m++)
		{
			ExpandOneCellBottom(array, num, num2);
		}
		if (source != null)
		{
			bool[] array2 = ComputeEnclosedInactiveCells(source, num, num2);
			for (int n = 0; n < Math.Min(array.Length, array2.Length); n++)
			{
				if (array2[n])
				{
					array[n] = false;
				}
			}
		}
		return array;
	}

	private static bool[] ComputeEnclosedInactiveCells(IReadOnlyList<bool> source, int width, int height)
	{
		bool[] array = new bool[width * height];
		if (width <= 0 || height <= 0 || source.Count < width * height)
		{
			return array;
		}
		bool[] reachableInactive = new bool[width * height];
		Queue<int> queue = new Queue<int>();
		for (int i = 0; i < width; i++)
		{
			TrySeed(i, 0);
			TrySeed(i, height - 1);
		}
		for (int j = 1; j < height - 1; j++)
		{
			TrySeed(0, j);
			TrySeed(width - 1, j);
		}
		while (queue.Count > 0)
		{
			int num = queue.Dequeue();
			int num2 = num % width;
			int num3 = num / width;
			TrySeed(num2 - 1, num3);
			TrySeed(num2 + 1, num3);
			TrySeed(num2, num3 - 1);
			TrySeed(num2, num3 + 1);
		}
		for (int k = 0; k < array.Length; k++)
		{
			array[k] = !source[k] && !reachableInactive[k];
		}
		return array;
		void TrySeed(int x, int y)
		{
			if (x >= 0 && y >= 0 && x < width && y < height)
			{
				int num4 = y * width + x;
				if (!source[num4] && !reachableInactive[num4])
				{
					reachableInactive[num4] = true;
					queue.Enqueue(num4);
				}
			}
		}
	}

	public static RectI? ComputeDifferenceRect(Int2 grid, IReadOnlyList<bool>? before, IReadOnlyList<bool>? after)
	{
		int num = Math.Max(0, grid.X);
		int num2 = Math.Max(0, grid.Y);
		if (num <= 0 || num2 <= 0)
		{
			return null;
		}
		int num3 = int.MaxValue;
		int num4 = int.MaxValue;
		int num5 = int.MinValue;
		int num6 = int.MinValue;
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				int num7 = i * num + j;
				bool flag = before != null && num7 < before.Count && before[num7];
				bool flag2 = after != null && num7 < after.Count && after[num7];
				if (flag != flag2)
				{
					num3 = Math.Min(num3, j);
					num4 = Math.Min(num4, i);
					num5 = Math.Max(num5, j);
					num6 = Math.Max(num6, i);
				}
			}
		}
		if (num3 == int.MaxValue)
		{
			return null;
		}
		return new RectI(num3 * RootUnitsPerCell, num4 * RootUnitsPerCell, Math.Min(num * RootUnitsPerCell, (num5 + 1) * RootUnitsPerCell), Math.Min(num2 * RootUnitsPerCell, (num6 + 1) * RootUnitsPerCell));
	}

	private static void ExpandOneCellLeft(bool[] mask, int width, int height)
	{
		bool[] array = (bool[])mask.Clone();
		for (int i = 0; i < height; i++)
		{
			int num = i * width;
			for (int j = 1; j < width; j++)
			{
				if (array[num + j] && !array[num + j - 1])
				{
					mask[num + j - 1] = true;
				}
			}
		}
	}

	private static void ExpandOneCellRight(bool[] mask, int width, int height)
	{
		bool[] array = (bool[])mask.Clone();
		for (int i = 0; i < height; i++)
		{
			int num = i * width;
			for (int j = 0; j < width - 1; j++)
			{
				if (array[num + j] && !array[num + j + 1])
				{
					mask[num + j + 1] = true;
				}
			}
		}
	}

	private static void ExpandOneCellTop(bool[] mask, int width, int height)
	{
		bool[] array = (bool[])mask.Clone();
		for (int i = 1; i < height; i++)
		{
			int num = i * width;
			int num2 = (i - 1) * width;
			for (int j = 0; j < width; j++)
			{
				if (array[num + j] && !array[num2 + j])
				{
					mask[num2 + j] = true;
				}
			}
		}
	}

	private static void ExpandOneCellBottom(bool[] mask, int width, int height)
	{
		bool[] array = (bool[])mask.Clone();
		for (int i = 0; i < height - 1; i++)
		{
			int num = i * width;
			int num2 = (i + 1) * width;
			for (int j = 0; j < width; j++)
			{
				if (array[num + j] && !array[num2 + j])
				{
					mask[num2 + j] = true;
				}
			}
		}
	}

	public static bool[] Decode(Int2 grid, IReadOnlyList<uint>? packedBits, RectI fallbackActiveRect = default(RectI))
	{
		int num = Math.Max(0, grid.X);
		int num2 = Math.Max(0, grid.Y);
		bool[] array = new bool[num * num2];
		if (num <= 0 || num2 <= 0)
		{
			return array;
		}
		int num3 = WordsPerRow(grid);
		if (packedBits != null && packedBits.Count > 0)
		{
			for (int i = 0; i < num2; i++)
			{
				for (int j = 0; j < num3; j++)
				{
					int num4 = i * num3 + j;
					if (num4 < 0 || num4 >= packedBits.Count)
					{
						continue;
					}
					uint num5 = packedBits[num4];
					for (int k = 0; k < 32; k++)
					{
						int num6 = j * 32 + k;
						if (num6 >= num)
						{
							break;
						}
						array[i * num + num6] = ((num5 >> k) & 1) != 0;
					}
				}
			}
			if (array.Any((bool v) => v))
			{
				return array;
			}
		}
		ApplyRect(array, grid, fallbackActiveRect, value: true);
		return array;
	}

	public static List<uint> Encode(Int2 grid, IReadOnlyList<bool>? mask)
	{
		int num = Math.Max(0, grid.X);
		int num2 = Math.Max(0, grid.Y);
		int num3 = WordsPerRow(grid);
		List<uint> list = Enumerable.Repeat(0u, num2 * num3).ToList();
		if (num <= 0 || num2 <= 0 || num3 <= 0 || mask == null || mask.Count == 0)
		{
			return list;
		}
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				int num4 = i * num + j;
				if (num4 >= 0 && num4 < mask.Count && mask[num4])
				{
					list[i * num3 + j / 32] |= (uint)(1 << j % 32);
				}
			}
		}
		return list;
	}

	public static List<uint> EncodeRect(Int2 grid, RectI activeRect)
	{
		bool[] mask = new bool[Math.Max(0, grid.X) * Math.Max(0, grid.Y)];
		ApplyRect(mask, grid, activeRect, value: true);
		return Encode(grid, mask);
	}

	public static RectI ComputeActiveRect(Int2 grid, IReadOnlyList<bool>? mask, RectI fallback = default(RectI))
	{
		int num = Math.Max(0, grid.X);
		int num2 = Math.Max(0, grid.Y);
		if (num <= 0 || num2 <= 0 || mask == null || mask.Count == 0)
		{
			return fallback;
		}
		int num3 = int.MaxValue;
		int num4 = int.MaxValue;
		int num5 = int.MinValue;
		int num6 = int.MinValue;
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < num; j++)
			{
				int num7 = i * num + j;
				if (num7 < mask.Count && mask[num7])
				{
					num3 = Math.Min(num3, j);
					num4 = Math.Min(num4, i);
					num5 = Math.Max(num5, j);
					num6 = Math.Max(num6, i);
				}
			}
		}
		if (num3 == int.MaxValue)
		{
			return fallback;
		}
		return new RectI(num3 * RootUnitsPerCell, num4 * RootUnitsPerCell, Math.Min(num * RootUnitsPerCell, (num5 + 1) * RootUnitsPerCell), Math.Min(num2 * RootUnitsPerCell, (num6 + 1) * RootUnitsPerCell));
	}

	public static void ApplyRect(bool[] mask, Int2 grid, RectI activeRect, bool value)
	{
		int num = Math.Max(0, grid.X);
		int num2 = Math.Max(0, grid.Y);
		if (num <= 0 || num2 <= 0 || mask.Length < num * num2)
		{
			return;
		}
		int num3 = Math.Clamp((int)Math.Floor((double)activeRect.Left / RootUnitsPerCell), 0, num);
		int num4 = Math.Clamp((int)Math.Floor((double)activeRect.Top / RootUnitsPerCell), 0, num2);
		int num5 = Math.Clamp((int)Math.Ceiling((double)activeRect.Right / RootUnitsPerCell), 0, num);
		int num6 = Math.Clamp((int)Math.Ceiling((double)activeRect.Bottom / RootUnitsPerCell), 0, num2);
		if (num5 <= num3 || num6 <= num4)
		{
			return;
		}
		for (int i = num4; i < num6; i++)
		{
			for (int j = num3; j < num5; j++)
			{
				mask[i * num + j] = value;
			}
		}
	}

	public static void ApplyWorldBounds(bool[] mask, Int2 grid, double minWorldX, double minWorldZ, double maxWorldX, double maxWorldZ, int gridWidth, int gridHeight, bool value)
	{
		double max = Math.Max(1.0, (double)gridWidth / 32.0);
		double max2 = Math.Max(1.0, (double)gridHeight / 32.0);
		RectI activeRect = new RectI((int)Math.Floor(Math.Clamp(minWorldX / 32.0, 0.0, max)), (int)Math.Floor(Math.Clamp(minWorldZ / 32.0, 0.0, max2)), (int)Math.Ceiling(Math.Clamp(maxWorldX / 32.0, 0.0, max)), (int)Math.Ceiling(Math.Clamp(maxWorldZ / 32.0, 0.0, max2)));
		ApplyRect(mask, grid, activeRect, value);
	}
}
