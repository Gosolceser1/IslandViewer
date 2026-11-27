using System.Collections.Generic;

namespace IslandEditor.Core.Games;

public sealed record GameEngineTextureSet(string WaterFoam, string Noise, string Noise2, string Noise3D)
{
	public string? BlueNoise { get; init; }

	/// <summary>
	/// <c>cSmallWaveDisplacementMapXZ</c> / <c>_Y</c> (water_ocean.fx), the shipped small-wave volumes:
	/// <c>512x512x48</c> BC6H, 1 level, 12,583,060 B. Values from docs/anno1800/water/ANNO1800-WATER.md §18.
	/// They are shipped data, not simulated - the FFT port cannot produce a correct surface without them.
	/// </summary>
	public string? WaveSmallXZ { get; init; }

	public string? WaveSmallY { get; init; }

	// The shader half of the old comment was right and is kept: water_ocean.fx:117-125 samples this
	// file's R (underwater height) and B (blurred island border mask) channels.
	//
	// The "data/config/engine/underwater/underwater.xml names this file" half was FALSE and is gone.
	// Measured: that XML names `data/graphics/effects/underwater/underwater_heightmap_quarter.png`
	// (a .png), the shipped archive contains only `…_quarter_0.dds`, and the `.png` and the un-suffixed
	// `.dds` are both NOT FOUND (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §2.1). The engine names no such
	// file at all: it builds the texture at run time (docs/anno1800/water/ANNO1800-WATER.md §R3), so the
	// Anno 1800 profile sets this to null (NOT FOUND) rather than a shipped file the engine never opens.
	public string? UnderwaterHeightMap { get; init; }

	public IReadOnlyList<string> Water
	{
		get
		{
			List<string> list = new List<string>(5) { WaterFoam, Noise, Noise2, Noise3D };
			if (!string.IsNullOrEmpty(UnderwaterHeightMap))
			{
				list.Add(UnderwaterHeightMap);
			}
			return list;
		}
	}

	public IReadOnlyList<string> All
	{
		get
		{
			string blueNoise = BlueNoise;
			if (blueNoise != null && blueNoise.Length > 0)
			{
				IReadOnlyList<string> water = Water;
				int num = 0;
				string[] array = new string[1 + water.Count];
				foreach (string item in water)
				{
					array[num] = item;
					num++;
				}
				array[num] = BlueNoise;
				return new ReadOnlyArray<string>(array);
			}
			return Water;
		}
	}
}
