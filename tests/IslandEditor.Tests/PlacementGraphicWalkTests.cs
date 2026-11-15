using System.Text;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>A config chain longer than the walk guard must report what it did not read.</summary>
public class PlacementGraphicWalkTests
{
	private sealed class MemorySource(Dictionary<string, byte[]> files) : IGameDataSource
	{
		public IEnumerable<string> Paths => files.Keys;

		public bool TryFind(string path, out GameSourceEntry entry)
		{
			if (files.TryGetValue(path, out byte[]? bytes))
			{
				entry = new GameSourceEntry(path, bytes.Length, 0, -1);
				return true;
			}
			entry = default;
			return false;
		}

		public byte[] Read(string path) => files[path];
	}

	private static MemorySource Chain(int length)
	{
		Dictionary<string, byte[]> files = new(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < length; i++)
		{
			string next = i + 1 < length ? $"<FileName>data/c{i + 1}.cfg</FileName>" : "";
			files[$"data/c{i}.cfg"] = Encoding.UTF8.GetBytes(next);
		}
		return new MemorySource(files);
	}

	[Fact]
	public void Chain_past_the_guard_counts_unread_references()
	{
		var graphic = IslandPlacementAssets.ReadGraphic(Chain(IslandPlacementAssets.MaxChainFiles + 2), "data/c0.cfg");

		Assert.Equal(IslandPlacementAssets.MaxChainFiles, graphic.Files.Count);
		Assert.Equal(1, graphic.UnreadReferences);
	}

	[Fact]
	public void Chain_at_the_guard_reads_everything()
	{
		var graphic = IslandPlacementAssets.ReadGraphic(Chain(IslandPlacementAssets.MaxChainFiles), "data/c0.cfg");

		Assert.Equal(IslandPlacementAssets.MaxChainFiles, graphic.Files.Count);
		Assert.Equal(0, graphic.UnreadReferences);
	}
}
