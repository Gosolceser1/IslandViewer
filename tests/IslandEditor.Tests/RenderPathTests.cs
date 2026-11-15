using IslandEditor.Core.Games;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The one place that answers "which render path does this session run", and the guard that stops a
/// 117-only capability in an 1800 session (and the reverse) - the defect class that produced the black
/// sea and the frame-colour feedback streak.
/// </summary>
public sealed class RenderPathTests
{
	[Fact]
	public void Anno1800RunsTheScatteringAndShippedChainPath()
	{
		RenderPath path = RenderPath.For(GameProfiles.Anno1800);
		Assert.Equal(GameId.Anno1800, path.Game);
		Assert.Equal(GameRendererKind.Forward1800, path.Renderer);
		Assert.Equal(SkyModel.ScatteringGraphs, path.Sky);
		Assert.Equal(HazeModel.CbScattering, path.Haze);
		Assert.Equal(WaterSkySource.CbScattering, path.WaterSky);
		Assert.Equal(OceanSpectrumModel.ShippedDxbcChain, path.Spectrum);
		Assert.True(path.Has(RenderPathCapability.ShippedEffectPropPaths));
		Assert.False(path.Has(RenderPathCapability.PhysicalAtmosphereSky));
		Assert.False(path.Has(RenderPathCapability.FrameWaterSky));
		Assert.False(path.Has(RenderPathCapability.Spectrum117));
		Assert.StartsWith("render path  Anno 1800 (forward): sky = SkyPass scattering graphs, haze = cbScattering, water sky = cbScattering, spectrum = shipped DXBC chain, shipped prop effects = on", path.Banner);
	}

	[Fact]
	public void Anno117RunsThePhysicalAtmosphereAndCpuSpectrumPath()
	{
		RenderPath path = RenderPath.For(GameProfiles.Anno117);
		Assert.Equal(GameId.Anno117, path.Game);
		Assert.Equal(GameRendererKind.Deferred117, path.Renderer);
		Assert.Equal(SkyModel.PhysicalAtmosphere, path.Sky);
		Assert.Equal(HazeModel.AerialPerspective, path.Haze);
		Assert.Equal(WaterSkySource.FrameSky, path.WaterSky);
		Assert.Equal(OceanSpectrumModel.Spectrum117, path.Spectrum);
		Assert.False(path.Has(RenderPathCapability.ScatteringGraphSky));
		Assert.False(path.Has(RenderPathCapability.ShippedOceanSpectrum));
		Assert.False(path.Has(RenderPathCapability.ShippedEffectPropPaths));
		Assert.StartsWith("render path  Anno 117 - Pax Romana (deferred): sky = PhysicalSkyPass <PhysicalAtmosphere>", path.Banner);
	}

	[Fact]
	public void An1800SessionRefusesThe117CapabilitiesByName()
	{
		RenderPath path = RenderPath.For(GameProfiles.Anno1800);
		foreach (RenderPathCapability capability in new[]
		{
			RenderPathCapability.PhysicalAtmosphereSky,
			RenderPathCapability.AerialPerspectiveHaze,
			RenderPathCapability.FrameWaterSky,
			RenderPathCapability.Spectrum117,
			RenderPathCapability.TerrainRefinement117,
		})
		{
			RenderPathMismatchException error = Assert.Throws<RenderPathMismatchException>(() => path.Require(capability));
			Assert.Equal(capability, error.Capability);
			Assert.Equal(GameId.Anno1800, error.Game);
			Assert.Equal(GameId.Anno117, RenderPath.OwnerOf(capability));
			Assert.Contains(capability.ToString(), error.Message);
		}
	}

	[Fact]
	public void An117SessionRefusesThe1800CapabilitiesByName()
	{
		RenderPath path = RenderPath.For(GameProfiles.Anno117);
		foreach (RenderPathCapability capability in new[]
		{
			RenderPathCapability.ScatteringGraphSky,
			RenderPathCapability.CbScatteringHaze,
			RenderPathCapability.CbScatteringWaterSky,
			RenderPathCapability.ShippedOceanSpectrum,
			RenderPathCapability.ShippedEffectPropPaths,
			RenderPathCapability.TerrainQuadTree1800,
		})
		{
			RenderPathMismatchException error = Assert.Throws<RenderPathMismatchException>(() => path.Require(capability));
			Assert.Equal(capability, error.Capability);
			Assert.Equal(GameId.Anno1800, RenderPath.OwnerOf(capability));
			Assert.Contains(capability.ToString(), error.Message);
		}
	}

	[Fact]
	public void EveryOneOfASessionsOwnCapabilitiesIsPresent()
	{
		foreach (GameProfile profile in GameProfiles.All)
		{
			RenderPath path = RenderPath.For(profile);
			Assert.True(path.Has(RenderPathCapability.ScatteringGraphSky) || path.Has(RenderPathCapability.PhysicalAtmosphereSky));
			Assert.True(path.Has(RenderPathCapability.CbScatteringHaze) || path.Has(RenderPathCapability.AerialPerspectiveHaze));
			Assert.True(path.Has(RenderPathCapability.CbScatteringWaterSky) || path.Has(RenderPathCapability.FrameWaterSky));
			Assert.True(path.Has(RenderPathCapability.ShippedOceanSpectrum) || path.Has(RenderPathCapability.Spectrum117));
			// A session never carries a capability owned by the other game.
			foreach (RenderPathCapability capability in Enum.GetValues<RenderPathCapability>())
			{
				if (capability == RenderPathCapability.None)
				{
					continue;
				}
				Assert.Equal(path.Has(capability), RenderPath.OwnerOf(capability) == path.Game);
			}
		}
	}

	[Fact]
	public void AProfileWhoseRendererDisagreesWithItsGameIsRefused()
	{
		GameProfile profile = GameProfiles.Anno1800;
		GameProfile mismatched = new(
			profile.Id,
			profile.DisplayNameSource,
			profile.Install,
			profile.FileDb,
			profile.IslandValidation,
			profile.ArchiveSet,
			profile.Paths,
			profile.IslandFormats,
			profile.MaterialMapStorage,
			profile.Engine,
			GameRendererKind.Deferred117);
		InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => RenderPath.For(mismatched));
		Assert.Contains("Forward1800", error.Message);
	}
}
