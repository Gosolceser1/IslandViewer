using IslandEditor.Core.Games;

namespace IslandEditor.Tests;

/// <summary>Model-document request rules (EngineModelResolver; Anno1800.exe 0x141e91ed0 / 0x141e59210) on synthetic file sets.</summary>
public sealed class EngineModelResolverTests
{
	private static Func<string, bool> Ships(params string[] files)
	{
		HashSet<string> set = new(files, StringComparer.OrdinalIgnoreCase);
		return set.Contains;
	}

	[Fact]
	public void PrpRequestsTheBrpCompanionToo()
	{
		ModelResolution r = EngineModelResolver.Resolve(GameId.Anno1800, "data/p/a.prp", Ships("data/p/a.prp"));
		Assert.Equal(ModelResolutionStatus.Primary, r.Status);
		Assert.Equal("data/p/a.prp", r.Path);
		Assert.Equal("data/p/a.brp", r.Companion);
		Assert.False(r.CompanionShips);
	}

	[Fact]
	public void OnlyTheCompanionShips()
	{
		ModelResolution r = EngineModelResolver.Resolve(GameId.Anno1800, "data/p/a.prp", Ships("data/p/a.brp"));
		Assert.Equal(ModelResolutionStatus.CompanionOnly, r.Status);
		Assert.Equal("data/p/a.brp", r.Path);
	}

	[Fact]
	public void CfgRequestsBfg()
	{
		ModelResolution r = EngineModelResolver.Resolve(GameId.Anno1800, "data/x.cfg/m.cfg", Ships("data/x.cfg/m.cfg", "data/x.bfg/m.bfg"));
		Assert.Equal("data/x.bfg/m.bfg", r.Companion); // every occurrence is replaced, as the exe loop does
		Assert.True(r.CompanionShips);
	}

	[Fact]
	public void NoStemSubstitution()
	{
		ModelResolution r = EngineModelResolver.Resolve(GameId.Anno1800, "data/p/a.brp", Ships("data/p/a.prp"));
		Assert.Equal(ModelResolutionStatus.Missing, r.Status);
		Assert.Null(r.Path);
	}

	[Fact]
	public void Anno117HasNoCompanion()
	{
		ModelResolution r = EngineModelResolver.Resolve(GameId.Anno117, "data/p/a.cfg", Ships("data/p/a.cfg", "data/p/a.bfg"));
		Assert.Equal(ModelResolutionStatus.NotTraced, r.Status);
		Assert.Null(r.Companion);
	}

	[Fact]
	public void DeclaredBrpRequestsItselfAndHasNoDisplayDocument()
	{
		ModelResolution r = EngineModelResolver.Resolve(GameId.Anno1800, "data/p/a.brp", Ships("data/p/a.brp", "data/p/a.prp"));
		Assert.Equal(ModelResolutionStatus.CompanionOnly, r.Status);
		Assert.Equal("data/p/a.brp", r.Companion);
		Assert.Contains("0x141f04220", r.Trace);
	}
}
