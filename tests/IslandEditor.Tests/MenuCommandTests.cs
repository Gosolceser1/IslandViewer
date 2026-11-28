using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>Rendering &gt; Graphics Quality: the check mark and the click handler agree, and a preset relaunch drops the rows it supplies.</summary>
public class MenuCommandTests
{
	[Theory]
	[InlineData("High", "High", "High", true)]
	[InlineData("High", "High", null, true)] // no engine.ini: the cull tier alone is the state
	[InlineData("High", "High", "Custom", false)] // a Custom preset is no row
	[InlineData("Low", "High", "High", false)]
	public void ActivePresetMatchesRunningState(string row, string? tier, string? preset, bool active)
	{
		Assert.Equal(active, Win32Window.IsActiveQualityPreset(row, tier, preset));
	}

	[Fact]
	public void QualityRelaunchDropsPresetRows()
	{
		string[] argv = ["game", "--island", "x", "--texture", "Low", "--msaa", "2x", "--quality", "Low"];
		List<string> result = Win32Window.RelaunchArguments(argv, "--quality", "UltraHigh");
		Assert.Equal(["game", "--island", "x", "--quality", "UltraHigh"], result);
	}

	[Fact]
	public void OtherRelaunchKeepsRows()
	{
		string[] argv = ["game", "--texture", "Low"];
		Assert.Equal(["game", "--texture", "Low", "--msaa", "4x"], Win32Window.RelaunchArguments(argv, "--msaa", "4x"));
	}
}
