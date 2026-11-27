using System.Diagnostics;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 117's <c>rdgs::CGameClock</c> (global <c>g_14735a948</c> in Anno117.exe), transcribed from the
/// decoded main loop (<c>FUN_14046f130</c>) and <c>CGameClock::NextGameTick</c> (<c>FUN_142faed00</c>) —
/// trunk <c>docs/anno117/ENGINE.md</c> §"Game clock, game tick and game speed", 2026-11-16.
///
/// <para>
/// The clock keeps <b>two times</b>: the speed-scaled game time (<c>clock+0x68</c>, int64 ms) and the
/// unscaled/real time (<c>clock+0x70</c>). The game time advances by
/// <c>clamp(realDelta · speed · catchUp, 0, tickBoundary − gameTime + 100)</c>: while no game tick runs
/// (pause) the tickboundary stops moving and the game time stalls within 100 ms of it. The game tick
/// period is <b>100 ms</b> (literal in <c>NextGameTick</c>).
/// </para>
///
/// <para>
/// <b>What the renderer reads is NOT settled.</b> The members of <c>cbPerFrame</c> (<c>cTimer</c>,
/// <c>cRealTimer</c>, <c>cShaderClockToMuS</c>, <c>cLavaTimer</c>, <c>cSnowTimer</c>, <c>cWaveTime</c>,
/// <c>cTimeOfDay</c>, <c>cAccumulatedWind</c> …) are filled by offset, not by name, and no writer was
/// found for that buffer (three methods tried; see the same section). This class therefore exposes both
/// times and the raw fields; a consumer must state which one it takes, and the mapping stays an
/// omission until the normal-vs-paused capture A/B decides it.
/// </para>
///
/// <para>
/// The speed factors are game data (asset <b>GUID 140416</b>, template <c>GameSpeedFeature</c>:
/// <c>NormalGameSpeedFactor</c> / <c>FastGameSpeedFactor</c> / <c>FastestGameSpeedFactor</c>, shipped as
/// 1 / 2 / 5). <see cref="GameSpeedFactor"/> clamps a chosen factor to
/// <c>[0.1, FastestGameSpeedFactor]</c> and the one-tick factor is 0.5.
/// </para>
/// </summary>
internal sealed class GameClock117
{
	/// <summary>The game tick period in milliseconds (literal in <c>CGameClock::NextGameTick</c>).</summary>
	public const double TickMilliseconds = 100.0;

	/// <summary>The engine's lower clamp on a speed factor (<c>0x14638c10c</c>).</summary>
	public const float MinSpeedFactor = 0.1f;

	/// <summary>The factor <c>clock+0x1f8</c> selects instead of a level (<c>0x14638c308</c>).</summary>
	public const float OneTickSpeedFactor = 0.5f;

	// The clock's own fields, named after the decoded offsets.
	private double _real;                    // +0x40
	private double _realDelta;               // +0x48
	private double _speedScaledStep;         // +0x50
	private double _gameStep;                // +0x58
	private double _game;                    // +0x68
	private double _unscaledStep;            // +0x60
	private double _unscaled;                // +0x70
	private double _gameTickBoundary;        // +0x98
	private double _unscaledBoundary;        // +0x88
	private double _lastTickReal;            // +0x80
	private double _pauseTickTarget;         // +0x1c0
	private double _pauseTickBoundary;       // +0x1c8
	private double _kind3Boundary;           // +0x1d0
	private float _speedFactor = 1f;         // +0xb0
	private float _catchUpFactor = 1f;       // +0xb4: NOT FOUND (1800 analogy: multiplayer catch-up)

	/// <summary>Starts a clock at the given game time (the screenshot freeze / <c>--scene-time</c>).</summary>
	public GameClock117(double startGameMilliseconds = 0.0)
	{
		_game = startGameMilliseconds;
		_gameTickBoundary = Math.Ceiling(startGameMilliseconds / TickMilliseconds) * TickMilliseconds;
		_unscaledBoundary = _gameTickBoundary;
	}

	/// <summary><c>clock+0x40</c>: real time, milliseconds since the clock started.</summary>
	public double RealMilliseconds => _real;

	/// <summary><c>clock+0x48</c>: the last real frame delta, ms.</summary>
	public double RealDeltaMilliseconds => _realDelta;

	/// <summary><c>clock+0x50</c>: the speed-scaled step before the tick clamp, ms.</summary>
	public double SpeedScaledStepMilliseconds => _speedScaledStep;

	/// <summary><c>clock+0x58</c>: the game-time step actually taken, ms.</summary>
	public double GameStepMilliseconds => _gameStep;

	/// <summary><c>clock+0x68</c>: game time, ms. The rendered clock's candidate.</summary>
	public double GameMilliseconds => _game;

	/// <summary><c>clock+0x60</c>: the unscaled step actually taken, ms.</summary>
	public double UnscaledStepMilliseconds => _unscaledStep;

	/// <summary><c>clock+0x70</c>: unscaled (real-time-clamped) time, ms. The other candidate.</summary>
	public double UnscaledMilliseconds => _unscaled;

	/// <summary><c>clock+0x98</c>: the next game-tick boundary, ms of game time.</summary>
	public double GameTickBoundaryMilliseconds => _gameTickBoundary;

	/// <summary><c>clock+0xa8</c>: game ticks run.</summary>
	public long TickCount { get; private set; }

	/// <summary><c>clock+0x78</c>: frames advanced.</summary>
	public long FrameCount { get; private set; }

	/// <summary><c>clock+0xb0</c>: the active speed factor (1, 2, 5 …).</summary>
	public float SpeedFactor => _speedFactor;

	/// <summary><c>clock+0xb4</c>: NOT FOUND. 1.0 is the neutral value (no catch-up), printed by the consumer.</summary>
	public float CatchUpFactor => _catchUpFactor;

	/// <summary>True while the game tick is not being run; the game time then stalls at the boundary + 100 ms.</summary>
	public bool IsPaused { get; private set; }

	/// <summary>The shipped speed table (asset GUID 140416) and the level → factor selection.</summary>
	public static float SpeedFactorForLevel(int level, float normal, float fast, float fastest, bool oneTickActive) =>
		oneTickActive
			? OneTickSpeedFactor
			: MathF.Min(level switch { 3 => fast, 4 => fastest, 2 => normal, _ => normal }, fastest) is var value && value < MinSpeedFactor
				? MinSpeedFactor
				: value;

	/// <summary>Sets the level the way <c>CPauseManager::ApplyGameSpeed</c> → <c>FUN_142faf430</c> does.</summary>
	public void SetSpeedLevel(int level, float normal = 1f, float fast = 2f, float fastest = 5f) =>
		_speedFactor = SpeedFactorForLevel(level, normal, fast, fastest, oneTickActive: false);

	/// <summary>Sets an explicit factor with the engine's clamp to <c>[0.1, fastest]</c> (<c>FUN_142faf550</c>).</summary>
	public void SetSpeedFactor(float factor, float fastest = 5f) =>
		_speedFactor = Math.Clamp(factor, MinSpeedFactor, fastest);

	/// <summary>
	/// One frame: <c>real = QPC − clock+8</c>; the game step is the speed-scaled delta clamped at the tick
	/// boundary, the unscaled step the same with the unscaled boundary. See the type remarks.
	/// </summary>
	public void Advance(double realDeltaMilliseconds)
	{
		double delta = Math.Max(0.0, realDeltaMilliseconds);
		_real += delta;
		_realDelta = delta;
		_speedScaledStep = delta * _speedFactor * _catchUpFactor;
		_gameStep = Math.Clamp(_speedScaledStep, 0.0, (_gameTickBoundary - _game) + TickMilliseconds);
		_game += _gameStep;
		_unscaledStep = Math.Clamp(delta, 0.0, (_unscaledBoundary - _unscaled) + TickMilliseconds);
		_unscaled += _unscaledStep;
		FrameCount++;
	}

	/// <summary>True when a game tick is due (real time has crossed the next 100 ms boundary).</summary>
	public bool GameTickDue => !IsPaused && (_real - _lastTickReal) >= TickMilliseconds;

	/// <summary>
	/// <c>CGameClock::NextGameTick</c>: kind 1 = game tick, 2 = "Do pause tick", 3 = the third boundary
	/// (<c>clock+0x1d0</c>). The writer of the tick schedule is not part of the decoded section, so the
	/// consumer decides when to call it — <see cref="AdvanceAndTick"/> uses the 100 ms real cadence.
	/// </summary>
	public void NextGameTick(int kind)
	{
		switch (kind)
		{
			case 1:
				_gameTickBoundary += TickMilliseconds;
				TickCount++;
				_unscaledBoundary += Math.Min(_real - _lastTickReal, TickMilliseconds);
				_lastTickReal = _real;
				break;
			case 2:
				_pauseTickTarget = _real + TickMilliseconds;
				_pauseTickBoundary += TickMilliseconds;
				break;
			case 3:
				_kind3Boundary += TickMilliseconds;
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(kind), kind, "CGameClock::NextGameTick takes 1..3");
		}
	}

	/// <summary>Advances one frame and runs every game tick the real clock has passed.</summary>
	public void AdvanceAndTick(double realDeltaMilliseconds)
	{
		Advance(realDeltaMilliseconds);
		while (!IsPaused && (_real - _lastTickReal) >= TickMilliseconds)
		{
			NextGameTick(1);
		}
		if (IsPaused)
		{
			while (_real >= _pauseTickTarget)
			{
				NextGameTick(2);
			}
		}
	}

	/// <summary>
	/// Sets the one-tick factor <c>clock+0x1f8</c> selects, runs exactly one game tick, and restores the
	/// level's factor (<c>CPauseManager::UnpauseForOneTick</c>, <c>FUN_142e27880</c>).
	/// </summary>
	public void UnpauseForOneTick()
	{
		float restore = _speedFactor;
		_speedFactor = OneTickSpeedFactor;
		NextGameTick(1);
		_speedFactor = restore;
	}

	/// <summary>
	/// Leaving pause re-bases the world time offset (<c>g_1474f5a10+0x78 = clock+0x68 − g_1474f5a10+0x6c</c>).
	/// Returns the offset the renderer applies to the world clock.
	/// </summary>
	public double Unpause(double worldStartMilliseconds)
	{
		IsPaused = false;
		return _game - worldStartMilliseconds;
	}

	/// <summary>Enters pause: the game tick stops and the game time stalls at the boundary + 100 ms.</summary>
	public void Pause()
	{
		IsPaused = true;
		_pauseTickTarget = _real + TickMilliseconds;
	}
}
