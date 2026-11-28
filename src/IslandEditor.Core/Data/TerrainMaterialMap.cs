using System;
using System.Collections.Generic;
using System.Linq;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Terrain;

public sealed class TerrainMaterialMap
{
	/// <summary>
	/// Width of the <b>stored</b> <c>MaterialIDs2</c>/<c>MaterialAlphas2</c> arrays, not necessarily the
	/// header's <c>Terrain/MaterialMapWidth</c>. Anno 1800 ships them at the header grid (measured on
	/// 301/301 islands, no <c>NumMaterialCoverageLevels</c> field); Anno 117 stores them at the
	/// coarsest of <c>NumMaterialCoverageLevels</c> levels: <c>stored = header >> (levels - 1)</c>
	/// (measured on 145/145 islands — 144 with 4 levels, 1 with 3). The header value stays available as
	/// <see cref="HeaderWidth"/>; see <c>IslandSceneLoader.ReadMaterialMap</c> for the evidence.
	/// </summary>
	public int Width { get; set; }

	/// <summary>Height of the stored arrays; same rule as <see cref="Width"/>.</summary>
	public int Height { get; set; }

	// Shipped field (rd3d Terrain/MaterialIDBlockSize). 0 means NOT FOUND: the engine's own default
	// is 4 (docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md:154) and the measured islands carry 2
	// (docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md:31), so neither may be typed in as a fallback. The loader sets
	// this from the document (IslandSceneLoader.ReadMaterialMap); a missing value stays 0.
	public int MaterialIdBlockSize { get; set; }

	/// <summary>
	/// The header's <c>Terrain/MaterialMapWidth</c> as shipped, kept for the log only. 0 when the
	/// document does not carry it. Never used to index the arrays.
	/// </summary>
	public int HeaderWidth { get; set; }

	/// <summary>The header's <c>Terrain/MaterialMapHeight</c> as shipped; log only.</summary>
	public int HeaderHeight { get; set; }

	/// <summary>
	/// <c>Terrain/NumMaterialCoverageLevels</c> as shipped (1 byte). 0 means the field is absent, which
	/// is the Anno 1800 layout: the arrays then describe the header grid (301/301 measured islands).
	/// </summary>
	public int CoverageLevels { get; set; }

	/// <summary>Shift the loader applied to the header grid to reach the stored grid; 0 when none was needed.</summary>
	public int StoredGridShift => CoverageLevels > 1 ? CoverageLevels - 1 : 0;

	public uint[] PackedMaterialIds { get; set; } = Array.Empty<uint>();

	public uint[] PackedMaterialAlphas { get; set; } = Array.Empty<uint>();

	public bool HasAnyData => PackedMaterialIds.Length != 0 || PackedMaterialAlphas.Length != 0;

	public int BlockWidth => (Width > 0 && MaterialIdBlockSize > 0) ? ((Width + MaterialIdBlockSize - 1) / MaterialIdBlockSize) : 0;

	public int BlockHeight => (Height > 0 && MaterialIdBlockSize > 0) ? ((Height + MaterialIdBlockSize - 1) / MaterialIdBlockSize) : 0;

	public int ExpectedPackedMaterialIdCount => BlockWidth * BlockHeight;

	public int ExpectedPackedAlphaCount => (Width > 0 && Height > 0) ? (Width * Height) : 0;

	public TerrainMaterialCell GetCell(int x, int y)
	{
		EnsureCoordinates(x, y);
		int[] ids = ((PackedMaterialIds.Length == 0) ? new int[6] : TerrainMaterialPackEncoding.DecodeMaterialIds(PackedMaterialIds[GetMaterialIdBlockIndex(x, y)]));
		int[] alphas = ((PackedMaterialAlphas.Length == 0) ? new int[6] : TerrainMaterialPackEncoding.DecodeAlphaWeights(PackedMaterialAlphas[GetAlphaIndex(x, y)]));
		return new TerrainMaterialCell(x, y, ids, alphas);
	}

	public void SetCell(int x, int y, IReadOnlyList<int> materialIds, IReadOnlyList<int> alphaWeights)
	{
		EnsureCoordinates(x, y);
		EnsureBackingArrays();
		PackedMaterialIds[GetMaterialIdBlockIndex(x, y)] = TerrainMaterialPackEncoding.EncodeMaterialIds(materialIds);
		PackedMaterialAlphas[GetAlphaIndex(x, y)] = TerrainMaterialPackEncoding.EncodeAlphaWeights(alphaWeights);
	}

	public int[] GetMaterialIdBlock(int blockX, int blockY)
	{
		EnsureBlockCoordinates(blockX, blockY);
		if (PackedMaterialIds.Length == 0)
		{
			return new int[6];
		}
		return TerrainMaterialPackEncoding.DecodeMaterialIds(PackedMaterialIds[blockY * BlockWidth + blockX]);
	}

	public void SetMaterialIdBlock(int blockX, int blockY, IReadOnlyList<int> materialIds)
	{
		EnsureBlockCoordinates(blockX, blockY);
		EnsureBackingArrays();
		PackedMaterialIds[blockY * BlockWidth + blockX] = TerrainMaterialPackEncoding.EncodeMaterialIds(materialIds);
	}

	public int[] GetCellAlphaWeights(int x, int y)
	{
		EnsureCoordinates(x, y);
		if (PackedMaterialAlphas.Length == 0)
		{
			return new int[6];
		}
		return TerrainMaterialPackEncoding.DecodeMaterialAlphas(PackedMaterialAlphas[GetAlphaIndex(x, y)]);
	}

	public void SetCellAlphaWeights(int x, int y, IReadOnlyList<int> alphaWeights)
	{
		EnsureCoordinates(x, y);
		EnsureBackingArrays();
		PackedMaterialAlphas[GetAlphaIndex(x, y)] = TerrainMaterialPackEncoding.EncodeMaterialAlphas(alphaWeights);
	}

	public void SetDominantMaterial(int x, int y, int materialId, int dominantWeight = 31)
	{
		SetDominantMaterialSafe(x, y, materialId, dominantWeight);
	}

	public void SetDominantMaterialSafe(int x, int y, int materialId, int dominantWeight = 31)
	{
		EnsureCoordinates(x, y);
		EnsureBackingArrays();
		int num = EnsureMaterialInBlock(x, y, materialId, out var _, out var _);
		PackedMaterialAlphas[GetAlphaIndex(x, y)] = (uint)(TerrainMaterialPackEncoding.ClampSlot(dominantWeight) << num * 5);
	}

	public int EnsureMaterialInBlock(int x, int y, int materialId, out bool blockChanged, out int replacedMaterialId)
	{
		EnsureCoordinates(x, y);
		EnsureBackingArrays();
		int num = TerrainMaterialPackEncoding.ClampSlot(materialId);
		int materialIdBlockIndex = GetMaterialIdBlockIndex(x, y);
		int blockX = x / MaterialIdBlockSize;
		int blockY = y / MaterialIdBlockSize;
		uint num2 = PackedMaterialIds[materialIdBlockIndex];
		int num3 = -1;
		for (int i = 0; i < 6; i++)
		{
			if (((num2 >> i * 5) & 0x1F) == num)
			{
				num3 = i;
				break;
			}
		}
		if (num3 >= 0)
		{
			blockChanged = false;
			replacedMaterialId = num;
			return num3;
		}
		int[] array = TerrainMaterialPackEncoding.DecodeMaterialIds(num2);
		int num4 = FindUnusedOrLeastUsedSlot(blockX, blockY, array);
		replacedMaterialId = array[num4];
		array[num4] = num;
		PackedMaterialIds[materialIdBlockIndex] = TerrainMaterialPackEncoding.EncodeMaterialIds(array);
		ClearAlphaSlotInBlock(blockX, blockY, num4);
		blockChanged = true;
		return num4;
	}

	public int[] GetBlockAlphaUsage(int blockX, int blockY)
	{
		EnsureBlockCoordinates(blockX, blockY);
		int[] array = new int[6];
		int num = blockX * MaterialIdBlockSize;
		int num2 = blockY * MaterialIdBlockSize;
		int num3 = Math.Min(Width - 1, num + MaterialIdBlockSize - 1);
		int num4 = Math.Min(Height - 1, num2 + MaterialIdBlockSize - 1);
		for (int i = num2; i <= num4; i++)
		{
			for (int j = num; j <= num3; j++)
			{
				uint num5 = ((PackedMaterialAlphas.Length != 0) ? PackedMaterialAlphas[GetAlphaIndex(j, i)] : 0u);
				for (int k = 0; k < 6; k++)
				{
					array[k] += (int)((num5 >> k * 5) & 0x1F);
				}
			}
		}
		return array;
	}

	public TerrainMaterialMap Clone()
	{
		return new TerrainMaterialMap
		{
			Width = Width,
			Height = Height,
			MaterialIdBlockSize = MaterialIdBlockSize,
			HeaderWidth = HeaderWidth,
			HeaderHeight = HeaderHeight,
			CoverageLevels = CoverageLevels,
			PackedMaterialIds = PackedMaterialIds.ToArray(),
			PackedMaterialAlphas = PackedMaterialAlphas.ToArray()
		};
	}

	public int GetDominantMaterialId(int x, int y, IReadOnlyDictionary<int, int>? drawOrder = null)
	{
		EnsureCoordinates(x, y);
		uint num = ((PackedMaterialIds.Length != 0) ? PackedMaterialIds[GetMaterialIdBlockIndex(x, y)] : 0u);
		uint num2 = ((PackedMaterialAlphas.Length != 0) ? PackedMaterialAlphas[GetAlphaIndex(x, y)] : 0u);
		int num3 = 0;
		int num4 = (int)(num2 & 0x1F);
		for (int i = 1; i < 6; i++)
		{
			int num5 = (int)((num2 >> i * 5) & 0x1F);
			int key = (int)((num >> i * 5) & 0x1F);
			int key2 = (int)((num >> num3 * 5) & 0x1F);
			if (num5 > num4 || (num5 > 0 && num5 == num4 && drawOrder != null && drawOrder.GetValueOrDefault(key, -1) > drawOrder.GetValueOrDefault(key2, -1)))
			{
				num4 = num5;
				num3 = i;
			}
		}
		return (int)((num >> num3 * 5) & 0x1F);
	}

	public IReadOnlyDictionary<int, int> CountDominantMaterials(int maxSamples = 0, IReadOnlyDictionary<int, int>? drawOrder = null)
	{
		Dictionary<int, int> dictionary = new Dictionary<int, int>();
		if (Width <= 0 || Height <= 0 || !HasAnyData)
		{
			return dictionary;
		}
		int num = Width * Height;
		int num2 = ((maxSamples <= 0 || num <= maxSamples) ? 1 : Math.Max(1, (int)MathF.Sqrt((float)num / (float)maxSamples)));
		for (int i = 0; i < Height; i += num2)
		{
			for (int j = 0; j < Width; j += num2)
			{
				int dominantMaterialId = GetDominantMaterialId(j, i, drawOrder);
				dictionary[dominantMaterialId] = ((!dictionary.TryGetValue(dominantMaterialId, out var value)) ? 1 : (value + 1));
			}
		}
		return dictionary;
	}

	public int GetMaterialIdBlockIndex(int x, int y)
	{
		EnsureCoordinates(x, y);
		if (MaterialIdBlockSize <= 0)
		{
			throw new InvalidOperationException(TextCatalog.T("MaterialIdBlockSize must be greater than zero."));
		}
		int num = x / MaterialIdBlockSize;
		int num2 = y / MaterialIdBlockSize;
		int num3 = num2 * BlockWidth + num;
		if (PackedMaterialIds.Length != 0 && num3 >= PackedMaterialIds.Length)
		{
			throw new InvalidOperationException(TextCatalog.F($"Bloc MaterialIDs2 hors limites : {num3}, count {PackedMaterialIds.Length}."));
		}
		return num3;
	}

	public int GetAlphaIndex(int x, int y)
	{
		EnsureCoordinates(x, y);
		int num = y * Width + x;
		if (PackedMaterialAlphas.Length != 0 && num >= PackedMaterialAlphas.Length)
		{
			throw new InvalidOperationException(TextCatalog.F($"Texel MaterialAlphas2 hors limites : {num}, count {PackedMaterialAlphas.Length}."));
		}
		return num;
	}

	private int FindUnusedOrLeastUsedSlot(int blockX, int blockY, IReadOnlyList<int> ids)
	{
		int[] blockAlphaUsage = GetBlockAlphaUsage(blockX, blockY);
		for (int i = 0; i < ids.Count && i < 6; i++)
		{
			if (blockAlphaUsage[i] <= 0)
			{
				return i;
			}
		}
		int result = 0;
		int num = int.MaxValue;
		for (int j = 0; j < 6; j++)
		{
			if (blockAlphaUsage[j] < num)
			{
				num = blockAlphaUsage[j];
				result = j;
			}
		}
		return result;
	}

	private void ClearAlphaSlotInBlock(int blockX, int blockY, int slot)
	{
		int num = blockX * MaterialIdBlockSize;
		int num2 = blockY * MaterialIdBlockSize;
		int num3 = Math.Min(Width - 1, num + MaterialIdBlockSize - 1);
		int num4 = Math.Min(Height - 1, num2 + MaterialIdBlockSize - 1);
		for (int i = num2; i <= num4; i++)
		{
			for (int j = num; j <= num3; j++)
			{
				int[] cellAlphaWeights = GetCellAlphaWeights(j, i);
				cellAlphaWeights[slot] = 0;
				SetCellAlphaWeights(j, i, cellAlphaWeights);
			}
		}
	}

	private void EnsureCoordinates(int x, int y)
	{
		if (x < 0 || y < 0 || x >= Width || y >= Height)
		{
			throw new ArgumentOutOfRangeException(nameof(x), TextCatalog.F($"Coordonnées material map invalides : {x},{y} pour {Width}x{Height}."));
		}
	}

	private void EnsureBlockCoordinates(int blockX, int blockY)
	{
		if (blockX < 0 || blockY < 0 || blockX >= BlockWidth || blockY >= BlockHeight)
		{
			throw new ArgumentOutOfRangeException(nameof(blockX), TextCatalog.F($"Bloc MaterialIDs2 invalide : {blockX},{blockY} pour {BlockWidth}x{BlockHeight}."));
		}
	}

	private void EnsureBackingArrays()
	{
		if (PackedMaterialIds.Length == 0 && ExpectedPackedMaterialIdCount > 0)
		{
			PackedMaterialIds = new uint[ExpectedPackedMaterialIdCount];
		}
		if (PackedMaterialAlphas.Length == 0 && ExpectedPackedAlphaCount > 0)
		{
			PackedMaterialAlphas = new uint[ExpectedPackedAlphaCount];
		}
	}
}
