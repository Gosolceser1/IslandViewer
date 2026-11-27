using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>TEMPORARY probe: the 117 inland shader's depth/stencil state blocks.</summary>
public sealed class InlandStatesProbe
{
	[Fact]
	public void PrintInlandStateBlocks()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno117);
		Assert.False(string.IsNullOrEmpty(folder), "no 117 install");
		using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder!, "maindata"));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		string path = source.Paths.First(p => p.EndsWith("water_inland_water.fx", StringComparison.OrdinalIgnoreCase));
		string text = System.Text.Encoding.UTF8.GetString(source.Read(path));
		string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
		for (int i = 0; i < lines.Length; i++)
		{
			string line = lines[i];
			if (line.Contains("DepthStencilState", StringComparison.OrdinalIgnoreCase)
				|| line.Contains("StencilFunc", StringComparison.OrdinalIgnoreCase)
				|| line.Contains("StencilRef", StringComparison.OrdinalIgnoreCase)
				|| line.Contains("StencilMask", StringComparison.OrdinalIgnoreCase)
				|| line.Contains("StencilWriteMask", StringComparison.OrdinalIgnoreCase)
				|| line.Contains("StencilPass", StringComparison.OrdinalIgnoreCase)
				|| line.Contains("StencilFail", StringComparison.OrdinalIgnoreCase)
				|| line.Contains("ZFunc", StringComparison.OrdinalIgnoreCase)
				|| line.Contains("ZWriteEnable", StringComparison.OrdinalIgnoreCase)
				|| line.Contains("DepthFunc", StringComparison.OrdinalIgnoreCase)
				|| line.Contains("DepthWrite", StringComparison.OrdinalIgnoreCase))
			{
				System.Console.WriteLine($"{i + 1,5}: {line.Trim()}");
			}
		}
	}
}
