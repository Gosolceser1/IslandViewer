using IslandEditor.Viewer;
using Xunit;

namespace IslandEditor.Tests;

public class ViewerSwitchesTests
{
	[Fact]
	public void DefaultsAreTheViewerRules()
	{
		// Every water switch is a diagnostic A/B arm and is off unless the environment sets it.
		Assert.False(ViewerSwitches.NoWaterFft);
		Assert.False(ViewerSwitches.NoWaterSurf);
		Assert.False(ViewerSwitches.NoWaterReflection);
		Assert.False(ViewerSwitches.NoWaterCaustics);
		Assert.False(ViewerSwitches.WaterQuad);
		Assert.False(ViewerSwitches.WaterGridStats);
		Assert.False(ViewerSwitches.Ocean117Cpu);
		Assert.False(ViewerSwitches.NoWaterfalls);

		// The exceptions are the two switches whose name says "no": both are on by default.
		Assert.True(ViewerSwitches.WaterfallDepth, "the waterfall depth test is on unless ISLAND_WATERFALL_NODEPTH=1");
		Assert.False(ViewerSwitches.Water117NoSmall, "the 117 small-wave block is bound unless ISLAND_WATER_117_NO_SMALL=1");

		// No surf A/B arm and no dump path unless the environment names one.
		Assert.Equal(0, ViewerSwitches.SurfFlags);
		Assert.Null(ViewerSwitches.SurfDumpPath);
		Assert.Null(ViewerSwitches.ReflectionDumpPath);
	}
}
