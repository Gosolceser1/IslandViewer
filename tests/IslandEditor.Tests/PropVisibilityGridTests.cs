using IslandEditor.Sequence;

namespace IslandEditor.Tests;

public sealed class PropVisibilityGridTests
{
	[Fact]
	public void SetAndClearAppendOnlyChangedCells()
	{
		PropVisibilityGrid grid = new(8, 4);
		Assert.False(grid[0, 0, 3]);
		grid.Apply(1, 1, 4, 3, null, 6);
		Assert.Equal(6, grid.Objects.Count);
		Assert.All(grid.Objects, item => Assert.Equal(6, item.Action));
		Assert.True(grid[2, 2, 3]);
		grid.Apply(2, 2, 3, 3, null, 7);
		Assert.Equal(7, grid.Objects.Count);
		Assert.Equal(7, grid.Objects[^1].Action);
		Assert.False(grid[2, 2, 3]);
	}

	[Fact]
	public void OnlyRedAndAlphaClipAProp()
	{
		PropVisibilityGrid grid = new(2, 1);
		Assert.False(grid.ShouldClip(0, 0));
		grid.Apply(0, 0, 1, 1, null, 2); // set G
		Assert.False(grid.ShouldClip(0, 0));
		grid.Apply(0, 0, 1, 1, null, 0); // set R
		Assert.True(grid.ShouldClip(0, 0));
		grid.Apply(1, 0, 2, 1, null, 6); // set A
		Assert.True(grid.ShouldClip(1, 0));
	}

	[Fact]
	public void FilterMaskRejectsCells()
	{
		PropVisibilityGrid grid = new(64, 2);
		uint[] filter = new uint[2 * 2];
		filter[0] = 0b1010;
		grid.Apply(0, 0, 4, 1, filter, 2);
		Assert.Equal(2, grid.Objects.Count);
		Assert.True(grid[1, 0, 1]);
		Assert.True(grid[3, 0, 1]);
		Assert.Equal(2, grid.Objects[0].Action);
	}

	[Fact]
	public void ObservedActionFourAndFiveMapping()
	{
		PropVisibilityGrid grid = new(4, 1);
		grid.Apply(0, 0, 1, 1, null, 2);            // set G -> record 2
		grid.Apply(0, 0, 1, 1, null, 4);            // input 4 -> record 3 (clear G)
		Assert.Equal(3, grid.Objects[^1].Action);
		Assert.False(grid[0, 0, 1]);
		grid.Apply(1, 0, 2, 1, null, 5);            // input 5 -> record 4 (set B)
		Assert.Equal(4, grid.Objects[^1].Action);
		Assert.True(grid[1, 0, 2]);
	}

	[Fact]
	public void BlurUsesTheShippedNineTapWeights()
	{
		PropVisibilityGrid grid = new(3, 3);
		grid.Apply(1, 1, 2, 2, null, 6);
		byte[] pixels = grid.BlurToRgba();
		Assert.Equal(4, pixels.Length / 9);
		// A at the centre = 0.22/0.86, orthogonal = 0.11/0.86, diagonal = 0.05/0.86.
		Assert.Equal(65, pixels[(((1 * 3) + 1) * 4) + 3]);
		Assert.Equal(33, pixels[(((1 * 3) + 0) * 4) + 3]);
		Assert.Equal(15, pixels[0 + 3]);
	}

	[Fact]
	public void RecordUploadCapsAtOneThousand()
	{
		PropVisibilityGrid grid = new(2000, 1);
		for (int x = 0; x < 1005; x++)
		{
			grid.Apply(x, 0, x + 1, 1, null, 6);
		}
		Assert.Equal(1005, grid.Objects.Count);
		Assert.Equal(PropVisibilityGrid.UploadRecordCap, grid.UploadObjects.Count);
	}

	[Fact]
	public void BlurFlipYMatchesTheEngineWriteOrientation()
	{
		PropVisibilityGrid grid = new(3, 3);
		grid.Apply(1, 0, 2, 1, null, 6);
		byte[] normal = grid.BlurToRgba();
		byte[] flipped = grid.BlurToRgba(flipY: true);
		Assert.Equal(normal[((0 * 3) + 1) * 4 + 3], flipped[((2 * 3) + 1) * 4 + 3]);
		Assert.NotEqual(normal[((0 * 3) + 1) * 4 + 3], normal[((2 * 3) + 1) * 4 + 3]);
	}
}
