using IslandEditor.Sequence;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>The trace wrapper must not change what the game data source returns.</summary>
public class TracedGameDataSourceTests
{
	private sealed class Fake : IGameDataSource
	{
		public int PrefixCalls { get; private set; }

		public IEnumerable<string> Paths => ["a"];

		public bool TryFind(string path, out GameSourceEntry entry)
		{
			entry = path == "a" ? new GameSourceEntry("a", 3, 7, 1) : default;
			return path == "a";
		}

		public byte[] Read(string path) => path == "a" ? [1, 2, 3] : throw new FileNotFoundException(path);

		public byte[] ReadPrefix(string path, int count)
		{
			PrefixCalls++;
			return [1];
		}
	}

	[Fact]
	public void LookupsAndReadsPassThrough()
	{
		TracedGameDataSource source = new(new Fake());
		Assert.Equal(["a"], source.Paths);
		Assert.True(source.TryFind("a", out GameSourceEntry entry));
		Assert.Equal(7, entry.Offset);
		Assert.False(source.TryFind("missing", out _));
		Assert.Equal(new byte[] { 1, 2, 3 }, source.Read("a"));
	}

	[Fact]
	public void PrefixReadsUseTheInnerPrefixPath()
	{
		Fake fake = new();
		Assert.Equal(new byte[] { 1 }, new TracedGameDataSource(fake).ReadPrefix("a", 1));
		Assert.Equal(1, fake.PrefixCalls);
	}

	[Fact]
	public void ReadFailuresAreRethrown()
	{
		Assert.Throws<FileNotFoundException>(() => new TracedGameDataSource(new Fake()).Read("missing"));
	}
}
