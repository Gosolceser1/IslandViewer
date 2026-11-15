namespace IslandEditor.Core.Games;

public sealed record Rd3dBlockMapFormat(string Element, int WordsPerBlock)
{
	public long WordCount(int width, int height)
	{
		return (long)width * (long)height * WordsPerBlock;
	}
}
