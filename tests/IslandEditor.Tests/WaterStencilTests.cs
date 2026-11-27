using IslandEditor.Core.Games;
using IslandEditor.Viewer;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;

namespace IslandEditor.Tests;

/// <summary>
/// The two games' water stencil schemes. The values are not interchangeable: 1800 uses
/// <c>WATER_STENCIL_REF</c> 4 and <c>WATER_CUTOUT_STENCIL_REF</c> 1, 117 uses 8 and 1 with an inland
/// cut-out bit 2. The 117 numbers come from the shipped <c>water_inland_water.fx</c> state blocks
/// (<c>ZFunc ALWAYS</c>, <c>StencilFunc EQUAL</c>/<c>NOT_EQUAL</c>) and frame f12088's captured PSOs
/// (3897/3900 ocean, 4033 cut-out, 4030/4071 surface); these tests pin them so a later edit cannot
/// quietly test the wrong bit on one game.
/// </summary>
public sealed class WaterStencilTests
{
	[Fact]
	public void GamesUseTheirOwnWaterBit()
	{
		Assert.Equal(4, WaterStencil.Anno1800.WaterRef);
		Assert.Equal(8, WaterStencil.Anno117.WaterRef);
		Assert.Same(WaterStencil.Anno1800, WaterStencil.For(GameId.Anno1800));
		Assert.Same(WaterStencil.Anno117, WaterStencil.For(GameId.Anno117));
	}

	/// <summary>
	/// 117 captured states: ocean ref 9 read 1 write 8 NOT_EQUAL; surface ref 10 read 2 write 8
	/// NOT_EQUAL. The captures say ZFunc GREATER because the 117 engine is reversed-Z (trunk
	/// docs/anno117/ENGINE.md:591); this viewer's frame depth is standard-Z (cleared to 1.0, the 1800
	/// path uses LESS), so the equivalent depth test here is LESS and the sea is behind the island.
	/// </summary>
	[Fact]
	public void Anno117SchemeMatchesTheCaptureAndShippedStateBlocks()
	{
		WaterStencil w = WaterStencil.Anno117;
		Assert.Equal(1, w.OceanCutoutRef);
		Assert.Equal(9, w.OceanRef);
		Assert.Equal(10, w.SurfaceRef);
		Assert.Equal(2, w.SurfaceReadMask);
		Assert.Equal(8, w.SurfaceWriteMask);
		Assert.Equal(ComparisonFunction.NotEqual, w.SurfaceFunc);
		Assert.Equal(ComparisonFunction.Less, w.SurfaceDepthFunc);
		Assert.Equal(ComparisonFunction.NotEqual, w.OceanFunc);
		Assert.Equal(ComparisonFunction.Less, w.OceanDepthFunc);
	}

	/// <summary>1800 is what the pass has always used: ocean ref 5, surface ALWAYS ref 4 mask 0xFF, ZFunc LESS.</summary>
	[Fact]
	public void Anno1800SchemeIsUnchanged()
	{
		WaterStencil w = WaterStencil.Anno1800;
		Assert.Equal(5, w.OceanRef);
		Assert.Equal(4, w.SurfaceRef);
		Assert.Equal(0xFF, w.SurfaceReadMask);
		Assert.Equal(4, w.SurfaceWriteMask);
		Assert.Equal(ComparisonFunction.Always, w.SurfaceFunc);
		Assert.Equal(ComparisonFunction.Less, w.SurfaceDepthFunc);
		Assert.Equal(ComparisonFunction.NotEqual, w.OceanFunc);
		Assert.Equal(ComparisonFunction.Less, w.OceanDepthFunc);
	}

	[Theory]
	[InlineData(GameId.Anno1800)]
	[InlineData(GameId.Anno117)]
	public void RiverSurfaceStateUsesTheScheme(GameId game)
	{
		WaterStencil w = WaterStencil.For(game);
		DepthStencilDescription state = WaterPass.RiverDepthStencilState(w);

		Assert.True(state.DepthEnable);
		Assert.Equal(DepthWriteMask.All, state.DepthWriteMask);
		Assert.Equal(w.SurfaceDepthFunc, state.DepthFunc);
		Assert.Equal((byte)w.SurfaceReadMask, state.StencilReadMask);
		Assert.Equal((byte)w.SurfaceWriteMask, state.StencilWriteMask);
		Assert.Equal(w.SurfaceFunc, state.FrontFace.StencilFunc);
		Assert.Equal(StencilOperation.Replace, state.FrontFace.StencilPassOp);
		Assert.Equal(StencilOperation.Keep, state.FrontFace.StencilFailOp);
		Assert.Equal(StencilOperation.Keep, state.FrontFace.StencilDepthFailOp);
	}
}
