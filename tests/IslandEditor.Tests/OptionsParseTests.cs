using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>Command-line parsing into <see cref="Options"/>: defaults, positionals and flag values.</summary>
public class OptionsParseTests
{
	[Fact]
	public void NoArgumentsKeepsDefaults()
	{
		Options options = Options.Parse([]);
		Assert.Null(options.GameFolder);
		Assert.Equal("", options.Island);
		Assert.Equal(3840, options.Width);
		Assert.Equal(2160, options.Height);
		Assert.False(options.ExplicitSize);
		Assert.Equal(0, options.StreamWalkSteps);
		Assert.Null(options.Level);
	}

	[Fact]
	public void GameClockOptionsParse()
	{
		Options normal = Options.Parse([]);
		Assert.Null(normal.GameSpeedLevel);
		Assert.False(normal.StartPaused);

		Options fast = Options.Parse(["--game-speed", "3"]);
		Assert.Equal(3, fast.GameSpeedLevel);
		Options paused = Options.Parse(["--paused"]);
		Assert.True(paused.StartPaused);

		// The level is the shipped asset GUID 140416 vocabulary (2 Normal 1, 3 Fast 2, 4 Fastest 5).
		Assert.Throws<InvalidDataException>(() => Options.Parse(["--game-speed", "5"]));
		Assert.Throws<InvalidDataException>(() => Options.Parse(["--game-speed", "0"]));
	}

	[Fact]
	public void IslandStageParses()
	{
		// Default: every object except editor-only ones (the shipped placeholder cubes of build blockers etc.).
		Assert.Equal(IslandEditor.Sequence.IslandStageKind.QuestObjects, Options.Parse([]).Stage);
		Assert.Equal(IslandEditor.Sequence.IslandStageKind.Everything, Options.Parse(["--stage", "everything"]).Stage);
		Assert.Equal(IslandEditor.Sequence.IslandStageKind.QuestObjects, Options.Parse(["--stage", "quest"]).Stage);
		Assert.Equal(IslandEditor.Sequence.IslandStageKind.GameStart, Options.Parse(["--stage", "START"]).Stage);
		Assert.Throws<InvalidDataException>(() => Options.Parse(["--stage", "prewar"]));
	}

	[Fact]
	public void PositionalsAreGameThenIsland()
	{
		Options options = Options.Parse(["game", "moderate_l_01"]);
		Assert.Equal(Path.GetFullPath("game"), options.GameFolder);
		Assert.Equal("moderate_l_01", options.Island);
	}

	[Fact]
	public void NamedGameLeavesFirstPositionalAsIsland()
	{
		Options options = Options.Parse(["--game", "game", "moderate_l_01"]);
		Assert.Equal(Path.GetFullPath("game"), options.GameFolder);
		Assert.Equal("moderate_l_01", options.Island);
	}

	[Fact]
	public void SizeSetsWidthHeightAndExplicit()
	{
		Options options = Options.Parse(["--size", "640x360"]);
		Assert.Equal(640, options.Width);
		Assert.Equal(360, options.Height);
		Assert.True(options.ExplicitSize);
	}

	[Fact]
	public void StreamBudgetIsMebibytes()
	{
		Options options = Options.Parse(["--stream-budget", "1.5"]);
		Assert.Equal((long)(1.5 * 1024d * 1024d), options.StreamBudgetBytes);
	}

	[Fact]
	public void GpuValidationImpliesDebugDevice()
	{
		Options options = Options.Parse(["--gpu-validation"]);
		Assert.True(options.GpuValidation);
		Assert.True(options.DebugDevice);
	}

	[Fact]
	public void ValueFlagsAreRead()
	{
		Options options = Options.Parse(["--screenshot", "a.png", "--yaw", "10", "--pitch", "20", "--distance", "30", "--level", "2", "--bake-edge", "1024", "--dump-props", "--no-water"]);
		Assert.Equal("a.png", options.Screenshot);
		Assert.Equal(10f, options.Yaw);
		Assert.Equal(20f, options.Pitch);
		Assert.Equal(30f, options.Distance);
		Assert.Equal(2, options.Level);
		Assert.Equal(1024, options.BakeEdge);
		Assert.True(options.DumpProps);
		Assert.True(options.NoWater);
	}

	[Fact]
	public void PackageIsRefused()
	{
		Assert.Throws<InvalidDataException>(() => Options.Parse(["--package", "x"]));
	}

	[Theory]
	[InlineData("0x360")]
	[InlineData("640x0")]
	[InlineData("-1x360")]
	public void NonPositiveSizeIsRefused(string size)
	{
		Assert.Throws<InvalidDataException>(() => Options.Parse(["--size", size]));
	}

	[Fact]
	public void SoftwareFrameIsSuccessOnlyWhenRequested()
	{
		Assert.Equal(0, ViewerApp.SoftwareRunExit(requested: true));
		Assert.Equal(ViewerApp.SoftwareFallbackExit, ViewerApp.SoftwareRunExit(requested: false));
	}

	[Fact]
	public void Dx12UnavailableExitsNonZeroAndLeavesNoScreenshot()
	{
		string png = Path.Combine(Path.GetTempPath(), $"dx12-unavailable-{Guid.NewGuid():N}.png");
		File.WriteAllBytes(png, [1, 2, 3]); // a stale frame from an earlier run
		int exit = ViewerApp.DeviceUnavailableExit(png);
		Assert.NotEqual(0, exit);
		Assert.False(File.Exists(png));
		Assert.NotEqual(0, ViewerApp.DeviceUnavailableExit(null));
	}

	[Fact]
	public void UnknownFlagIsRefusedInsteadOfBecomingTheGameFolder()
	{
		InvalidDataException error = Assert.Throws<InvalidDataException>(() => Options.Parse(["--isalnd", "moderate_l_01"]));
		Assert.Contains("--isalnd", error.Message);
	}

	[Theory]
	[InlineData("1,2")]
	[InlineData("1,2,x")]
	[InlineData("1,2,3,4")]
	public void MalformedTargetIsRefused(string target)
	{
		Assert.Throws<InvalidDataException>(() => Options.Parse(["--target", target]));
	}

	[Fact]
	public void WellFormedTargetIsKept()
	{
		Assert.Equal("1.5,-2,3", Options.Parse(["--target", "1.5,-2,3"]).Target);
	}

	[Fact]
	public void MissingFlagValueThrows()
	{
		Assert.ThrowsAny<IndexOutOfRangeException>(() => Options.Parse(["--screenshot"]));
	}
}
