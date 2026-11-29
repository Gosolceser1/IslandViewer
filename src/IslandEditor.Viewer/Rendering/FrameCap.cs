using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace IslandEditor.Viewer;

/// <summary>
/// Frame-rate cap. The coast surf (<c>csPhysicalWaves</c>) steps once per rendered frame with a
/// constant dt (<c>water_physical_waves.fx:91</c>), exactly as the engine does, so an uncapped viewer
/// at 160 fps runs the surf about 2.7x faster than the game at 60.
///
/// <para>
/// Default: off. This is a <b>tool</b>, not a viewer rule: the engine has no frame-rate-limit setting
/// (its only pacing is <c>Present(SyncInterval = settings+0x70)</c>, 0 or 1 — ANNO1800-19 C17), so the
/// default path must be uncapped. The cap exists to reproduce the game's present cadence on a faster
/// display and to hold a fixed cadence while inspecting; it must never be on in a frame-rate
/// measurement. The monitor refresh rate is read from the window's monitor
/// (<c>EnumDisplaySettingsW</c>), never typed. The cap waits on a high-resolution waitable timer; it
/// never spins.
/// </para>
/// </summary>
internal sealed class FrameCap : IDisposable
{
	/// <summary>Cap value meaning "the monitor's refresh rate".</summary>
	public const int Monitor = -1;

	/// <summary>The Rendering &gt; Frame rate cap choices: 0 = off, N fps, or <see cref="Monitor"/>.</summary>
	public static readonly int[] Choices = [0, 30, 60, 120, Monitor];

	/// <summary>Set by <c>--fps-cap off|monitor|N</c>; null keeps the default (off: the engine has no frame-rate limit, only its VSYNC row).</summary>
	internal static int? AtStart;

	private readonly Func<nint> _hwnd;
	private readonly Action<string> _toast;
	private int _cap = AtStart ?? 0;
	private nint _capTimer;
	private long _capDeadlineTicks;
	private double _capLogStart = -1.0;
	private int _capLogFrames;
	private int _surfSteps;
	private int _surfLastParity = -1;

	public FrameCap(Func<nint> hwnd, Action<string> toast)
	{
		_hwnd = hwnd;
		_toast = toast;
	}

	/// <summary>Active cap choice (0 off, N, or <see cref="Monitor"/>).</summary>
	public int Cap => _cap;

	/// <summary>Status text of the active cap (WPF status bar).</summary>
	public string Text => Label();

	/// <summary>Parses a <c>--fps-cap</c> value; null when it is not off, monitor or a positive integer.</summary>
	public static int? Parse(string text)
	{
		if (string.Equals(text, "off", StringComparison.OrdinalIgnoreCase) || text == "0")
		{
			return 0;
		}
		if (string.Equals(text, "monitor", StringComparison.OrdinalIgnoreCase))
		{
			return Monitor;
		}
		return int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n) && n > 0 ? n : null;
	}

	public void Set(int cap)
	{
		if (cap == _cap)
		{
			return;
		}
		_cap = cap;
		_capDeadlineTicks = 0;
		_capLogStart = -1.0; // the next measured window belongs to the new cap only
		string text = Label();
		Console.WriteLine($"frame-cap set to {text}");
		_toast($"Frame rate cap: {text}");
	}

	/// <summary>Status-bar text: "cap off", "cap 60", "cap 144 (monitor)".</summary>
	private string Label()
	{
		return _cap switch
		{
			0 => "off",
			Monitor => MonitorRefreshHz() is { } hz ? $"{hz} (monitor)" : "monitor (refresh NOT FOUND, uncapped)",
			_ => _cap.ToString(System.Globalization.CultureInfo.InvariantCulture),
		};
	}

	private int? EffectiveCap() => _cap switch
	{
		0 => null,
		Monitor => MonitorRefreshHz(),
		_ => _cap,
	};

	public void LogDefault()
	{
		if (AtStart is not null)
		{
			Console.WriteLine($"viewer-tool frame.cap {Label()} (--fps-cap; the game has no frame-rate limiter, ANNO1800-19 C17; off in every fps/gate run)");
			return;
		}
		Console.WriteLine("frame-cap off (engine rule: no frame-rate limit in CRenderEngine BeginFrame/EndFrame (ANNO1800-19 §3.3/§8.3); pacing comes only from the engine.ini VSYNC row); high-resolution waitable timer, no busy-wait");
	}

	/// <summary>Counts surf steps: the pass flips its ping-pong parity once per step it records.</summary>
	public void CountSurfStep(int parity)
	{
		if (parity != _surfLastParity)
		{
			_surfLastParity = parity;
			_surfSteps++;
		}
	}

	/// <summary>
	/// Waits until the next frame deadline of the active cap. Deadlines advance by one period, so the
	/// average rate is the cap; a frame that overran by more than a period restarts the schedule
	/// instead of bursting to catch up.
	/// </summary>
	public void Pace()
	{
		long now = Stopwatch.GetTimestamp();
		if (EffectiveCap() is { } cap && cap > 0)
		{
			long period = Stopwatch.Frequency / cap;
			if (_capDeadlineTicks == 0 || now - _capDeadlineTicks > period)
			{
				_capDeadlineTicks = now;
			}
			_capDeadlineTicks += period;
			long wait = _capDeadlineTicks - now;
			if (wait > 0)
			{
				WaitTicks(wait);
			}
		}
		else
		{
			_capDeadlineTicks = 0;
		}
		LogPacing();
	}

	private void WaitTicks(long ticks)
	{
		if (_capTimer == nint.Zero)
		{
			_capTimer = CreateWaitableTimerExW(nint.Zero, null, CreateWaitableTimerHighResolution, TimerAllAccess);
			if (_capTimer == nint.Zero)
			{
				Console.WriteLine($"RenderOmission  frame-cap: no high-resolution waitable timer (error {Marshal.GetLastWin32Error()}); using a standard waitable timer (~1 ms granularity)");
				_capTimer = CreateWaitableTimerExW(nint.Zero, null, 0, TimerAllAccess);
				if (_capTimer == nint.Zero)
				{
					Console.WriteLine($"NOT FOUND  frame-cap: CreateWaitableTimerExW failed (error {Marshal.GetLastWin32Error()}); frame cap inactive");
					_cap = 0;
					return;
				}
			}
		}
		// Relative due time in 100 ns units (negative = relative).
		long due = -(long)(ticks * (10_000_000.0 / Stopwatch.Frequency));
		if (due < 0 && SetWaitableTimer(_capTimer, ref due, 0, nint.Zero, nint.Zero, false))
		{
			_ = WaitForSingleObject(_capTimer, 0xFFFFFFFF);
		}
	}

	/// <summary>Every 1 s: measured fps and surf steps per second against the active cap (the proof line).</summary>
	private void LogPacing()
	{
		double t = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
		if (_capLogStart < 0)
		{
			_capLogStart = t;
			_capLogFrames = 0;
			_surfSteps = 0;
			return;
		}
		_capLogFrames++;
		double span = t - _capLogStart;
		if (span >= 1.0)
		{
			Console.WriteLine($"viewer-tool frame.cap {Label()}: {_capLogFrames / span:0.0} fps, surf {_surfSteps / span:0.0} steps/s over {span:0.00} s");
			_capLogStart = t;
			_capLogFrames = 0;
			_surfSteps = 0;
		}
	}

	public void Dispose()
	{
		if (_capTimer != nint.Zero)
		{
			CloseHandle(_capTimer);
			_capTimer = nint.Zero;
		}
	}

	/// <summary>The refresh rate of the monitor holding the window (primary when there is no window), or null.</summary>
	private int? MonitorRefreshHz()
	{
		nint monitor = MonitorFromWindow(_hwnd(), MonitorDefaultToPrimary);
		if (monitor == nint.Zero)
		{
			return null;
		}
		nint info = Marshal.AllocHGlobal(MonitorInfoExSize);
		nint mode = Marshal.AllocHGlobal(DevModeSize);
		try
		{
			for (int i = 0; i < MonitorInfoExSize; i++)
			{
				Marshal.WriteByte(info, i, 0);
			}
			Marshal.WriteInt32(info, 0, MonitorInfoExSize);
			if (!GetMonitorInfoW(monitor, info))
			{
				return null;
			}
			string device = Marshal.PtrToStringUni(info + 40) ?? "";
			for (int i = 0; i < DevModeSize; i++)
			{
				Marshal.WriteByte(mode, i, 0);
			}
			Marshal.WriteInt16(mode, 68, (short)DevModeSize); // dmSize
			if (!EnumDisplaySettingsW(device, EnumCurrentSettings, mode))
			{
				return null;
			}
			int hz = Marshal.ReadInt32(mode, 184); // dmDisplayFrequency
			return hz > 1 ? hz : null; // 0/1 = "hardware default", not a rate
		}
		finally
		{
			Marshal.FreeHGlobal(info);
			Marshal.FreeHGlobal(mode);
		}
	}

	// Win32 struct sizes/offsets (winuser.h / wingdi.h): MONITORINFOEXW 104 B, szDevice at 40;
	// DEVMODEW 220 B, dmSize at 68, dmDisplayFrequency at 184.
	private const int MonitorInfoExSize = 104;
	private const int DevModeSize = 220;
	private const int EnumCurrentSettings = -1;
	private const uint MonitorDefaultToPrimary = 1;
	private const uint CreateWaitableTimerHighResolution = 0x2;
	private const uint TimerAllAccess = 0x1F0003;

	[DllImport("user32.dll")]
	private static extern nint MonitorFromWindow(nint hwnd, uint flags);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GetMonitorInfoW(nint monitor, nint info);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool EnumDisplaySettingsW(string device, int mode, nint devMode);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint CreateWaitableTimerExW(nint attributes, string? name, uint flags, uint access);

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool SetWaitableTimer(nint timer, ref long dueTime, int period, nint completion, nint arg, [MarshalAs(UnmanagedType.Bool)] bool resume);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern uint WaitForSingleObject(nint handle, uint milliseconds);

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool CloseHandle(nint handle);
}
