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
		Assert.False(ViewerSwitches.NoWaterReflection);
		Assert.False(ViewerSwitches.NoWaterCaustics);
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
		Assert.False(ViewerSwitches.ShippedInlandSsr, "SSR is opt-in: the capture 1/0.5 setting has no decoded writer");
		Assert.True(ViewerSwitches.ShippedModelPbr);
		Assert.True(ViewerSwitches.ShippedPlants);
		Assert.True(ViewerSwitches.ShippedGrass);
		Assert.True(ViewerSwitches.ShippedTerrain, "the shipped TerrainDefault pass is the default; the viewer Terrain.hlsl is the A/B arm");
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

	[Fact]
	public void An_empty_environment_reports_no_switch()
	{
		// The 2026-11-28 review bug: the report compared the raw "== 1" with DefaultOn, so every one of the
		// eight default-on switches printed as non-default on a plain run.
		Assert.Empty(ViewerSwitches.NonDefaultSwitches(_ => null));
	}

	[Fact]
	public void A_default_on_switch_is_reported_only_when_it_is_turned_off()
	{
		IReadOnlyList<(string Name, bool Effective)> off = ViewerSwitches.NonDefaultSwitches(name =>
			name == "ISLAND_SHIPPED_INLAND" ? "0" : null);
		Assert.Single(off);
		Assert.Equal("ISLAND_SHIPPED_INLAND", off[0].Name);
		Assert.False(off[0].Effective);
	}

	[Fact]
	public void A_negative_switch_is_reported_when_it_is_turned_on()
	{
		// ISLAND_WATERFALL_NODEPTH is off by default (the depth test is on); setting it is a frame change
		// the report must carry — with the inverted comparison it was suppressed instead.
		IReadOnlyList<(string Name, bool Effective)> on = ViewerSwitches.NonDefaultSwitches(name =>
			name == "ISLAND_WATERFALL_NODEPTH" ? "1" : null);
		Assert.Single(on);
		Assert.Equal("ISLAND_WATERFALL_NODEPTH", on[0].Name);
		Assert.True(on[0].Effective);
	}

	[Fact]
	public void A_family_code_that_collides_with_a_fixed_switch_fails()
	{
		// ISLAND_SHIPPED_TERRAIN is a fixed boolean and ISLAND_SHIPPED_PSO a fixed text switch; a family
		// code "TERRAIN"/"PSO" would silently take over their values, so Family() must fail instead.
		Assert.Throws<InvalidOperationException>(() => ViewerSwitches.ShippedFamilyOnByDefault("TERRAIN"));
		Assert.Throws<InvalidOperationException>(() => ViewerSwitches.ShippedFamilyOnlyWhenOne("PSO"));
	}
}
