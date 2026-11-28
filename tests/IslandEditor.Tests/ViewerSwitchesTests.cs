using IslandEditor.Viewer;
using Xunit;

using IslandEditor.Rendering;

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

		// The shipped-effect families are on by default (except the two opt-in terrain arms), and a
		// family switch defaults to "released" / "not requested" when the environment says nothing.
		Assert.True(ViewerSwitches.ShippedInland);
		Assert.True(ViewerSwitches.ShippedInlandSsr);
		Assert.True(ViewerSwitches.ShippedModelPbr);
		Assert.True(ViewerSwitches.ShippedPlants);
		Assert.True(ViewerSwitches.ShippedGrass);
		Assert.False(ViewerSwitches.ShippedTerrain);
		Assert.False(ViewerSwitches.ShippedBake);
		Assert.True(ViewerSwitches.ShippedFamilyOnByDefault("MODELGLASS"));
		Assert.False(ViewerSwitches.ShippedFamilyOnlyWhenOne("MODELGLASS"));

		// The app/capture diagnostics are off by default; the GPU timers are the exception (on unless 0).
		Assert.False(ViewerSwitches.ScatteringBinaryColumns);
		Assert.False(ViewerSwitches.NoDecals);
		Assert.False(ViewerSwitches.PropDebug);
		Assert.False(ViewerSwitches.DistanceClusters);
		Assert.True(ViewerSwitches.GpuTimers);
		Assert.Null(ViewerSwitches.LightScale);
		Assert.Null(ViewerSwitches.UploadBatchMb);
	}
}
