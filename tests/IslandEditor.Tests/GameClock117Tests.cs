using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// Anno 117's <c>rdgs::CGameClock</c> transcription. Every expectation below is the decoded behaviour
/// from trunk <c>docs/anno117/ENGINE.md</c> §"Game clock, game tick and game speed" (main loop
/// <c>FUN_14046f130</c>, <c>CGameClock::NextGameTick</c> <c>FUN_142faed00</c>): 100 ms game tick, the
/// game step clamp at <c>tickBoundary − gameTime + 100</c>, and the shipped speed table (asset GUID
/// 140416 = Normal 1 / Fast 2 / Fastest 5).
/// </summary>
public sealed class GameClock117Tests
{
	[Fact]
	public void TheGameTickIsOneHundredMilliseconds()
	{
		GameClock117 clock = new();
		Assert.Equal(100.0, GameClock117.TickMilliseconds);
		Assert.Equal(0.0, clock.GameTickBoundaryMilliseconds);
		clock.NextGameTick(1);
		Assert.Equal(100.0, clock.GameTickBoundaryMilliseconds);
		Assert.Equal(1, clock.TickCount);
		clock.NextGameTick(1);
		Assert.Equal(200.0, clock.GameTickBoundaryMilliseconds);
		Assert.Equal(2, clock.TickCount);
	}

	[Fact]
	public void AnUnpausedClockTicksOncePerHundredMillisecondsOfRealTime()
	{
		GameClock117 clock = new();
		for (int i = 0; i < 6; i++)
		{
			clock.AdvanceAndTick(50.0);   // 300 ms of real time
		}
		Assert.Equal(300.0, clock.RealMilliseconds, 6);
		Assert.Equal(3, clock.TickCount);  // the tick is due when real time reaches last + 100 ms: 100, 200, 300
		Assert.Equal(6, clock.FrameCount);
		// At speed 1 the game time tracks real time but is clamped by the tick boundary + 100.
		Assert.True(clock.GameMilliseconds <= clock.GameTickBoundaryMilliseconds + GameClock117.TickMilliseconds + 1e-6);
	}

	[Fact]
	public void GameTimeAdvancesAtTheSpeedFactor()
	{
		GameClock117 normal = new();
		GameClock117 fast = new();
		fast.SetSpeedLevel(3, normal: 1f, fast: 2f, fastest: 5f);
		normal.Advance(10.0);
		fast.Advance(10.0);
		Assert.Equal(10.0, normal.GameMilliseconds, 6);
		Assert.Equal(20.0, fast.GameMilliseconds, 6);
		Assert.Equal(2f, fast.SpeedFactor);
	}

	[Fact]
	public void APausedClockStallsAtTheTickBoundaryPlusOneHundredMilliseconds()
	{
		GameClock117 clock = new();
		clock.Pause();
		for (int i = 0; i < 10; i++)
		{
			clock.AdvanceAndTick(50.0);   // 500 ms of real time, no game tick runs
		}
		Assert.Equal(0.0, clock.GameTickBoundaryMilliseconds);
		Assert.Equal(0, clock.TickCount);
		// game step = clamp(50, 0, 0 - game + 100): after the second frame game = 100 and stops.
		Assert.Equal(100.0, clock.GameMilliseconds, 6);
		Assert.Equal(500.0, clock.RealMilliseconds, 6);
	}

	[Fact]
	public void AHugeFrameDeltaIsClampedToTheTickBoundaryPlusOneHundred()
	{
		GameClock117 clock = new();
		clock.Advance(5000.0);
		Assert.Equal(5000.0, clock.RealDeltaMilliseconds, 6);
		Assert.Equal(5000.0, clock.SpeedScaledStepMilliseconds, 6);
		Assert.Equal(100.0, clock.GameStepMilliseconds, 6);   // clamped: boundary 0 - game 0 + 100
		Assert.Equal(100.0, clock.UnscaledStepMilliseconds, 6);
	}

	[Fact]
	public void TheSpeedTableIsTheShippedGameSpeedFeature()
	{
		// assets.xml GUID 140416: NormalGameSpeedFactor 1, FastGameSpeedFactor 2, FastestGameSpeedFactor 5.
		Assert.Equal(1f, GameClock117.SpeedFactorForLevel(2, 1f, 2f, 5f, false));
		Assert.Equal(2f, GameClock117.SpeedFactorForLevel(3, 1f, 2f, 5f, false));
		Assert.Equal(5f, GameClock117.SpeedFactorForLevel(4, 1f, 2f, 5f, false));
		Assert.Equal(1f, GameClock117.SpeedFactorForLevel(0, 1f, 2f, 5f, false));
		Assert.Equal(1f, GameClock117.SpeedFactorForLevel(9, 1f, 2f, 5f, false));
		// clock+0x1f8 selects 0.5 instead of the level.
		Assert.Equal(0.5f, GameClock117.SpeedFactorForLevel(3, 1f, 2f, 5f, true));
		// The engine's clamp is [0.1, FastestGameSpeedFactor].
		GameClock117 clock = new();
		clock.SetSpeedFactor(10f, fastest: 5f);
		Assert.Equal(5f, clock.SpeedFactor);
		clock.SetSpeedFactor(0.01f, fastest: 5f);
		Assert.Equal(0.1f, clock.SpeedFactor);
	}

	[Fact]
	public void LeavingPauseRebasesTheWorldTimeOffset()
	{
		GameClock117 clock = new();
		clock.Advance(40.0);                  // game 40 while unpaused
		clock.Pause();
		Assert.True(clock.IsPaused);
		double offset = clock.Unpause(worldStartMilliseconds: 10.0);
		Assert.False(clock.IsPaused);
		Assert.Equal(30.0, offset, 6);        // worldOffset = game - worldStart = 40 - 10
	}

	[Fact]
	public void UnpauseForOneTickRunsOneTickAtTheHalfFactor()
	{
		GameClock117 clock = new();
		clock.SetSpeedLevel(2);
		float before = clock.SpeedFactor;
		clock.UnpauseForOneTick();
		Assert.Equal(before, clock.SpeedFactor);   // restored
		Assert.Equal(1, clock.TickCount);
		Assert.Equal(100.0, clock.GameTickBoundaryMilliseconds);
	}
}
