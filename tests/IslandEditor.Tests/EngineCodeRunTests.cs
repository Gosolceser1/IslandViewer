using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>Anno 1800 engine functions run from tools/Anno1800.exe by ExeX64Runner, checked against their decoded behaviour.</summary>
public class EngineCodeRunTests
{
	private static IslandEditor.Core.Games.GameExecutable? Exe()
	{
		for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
		{
			string path = Path.Combine(dir.FullName, "tools", "Anno1800.exe");
			if (File.Exists(path))
			{
				return IslandEditor.Core.Games.GameExecutable.Open(path);
			}
		}
		return null;
	}

	[Fact]
	public void OceanNodeGridLevelMatchesTheDecodedFormula()
	{
		if (Exe() is not { } exe)
		{
			return;
		}
		IslandEditor.Core.Games.GameExecutable.Anno1800 = exe;
		// Decoded in docs (sub_141e42170): c = size floored to a power of two, clamped 8..128; level = log2(c) - 3.
		foreach (int size in new[] { 1, 7, 8, 9, 15, 16, 33, 64, 100, 128, 129, 256, 4096 })
		{
			int c = 1;
			while (c * 2 <= size)
			{
				c *= 2;
			}
			c = Math.Clamp(c, 8, 128);
			int expected = (int)Math.Log2(c) - 3;
			Assert.Equal(expected, OceanNodeGridLevel.For(size));
		}
	}
}
