namespace IslandEditor.Viewer;

/// <summary>
/// Frame pacing lives in <see cref="FrameCap"/> (Rendering/FrameCap.cs). These members keep the
/// viewer's public surface and the existing call sites unchanged while the domain owns the state.
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>Cap value meaning "the monitor's refresh rate".</summary>
	public const int FpsCapMonitor = FrameCap.Monitor;

	/// <summary>The Rendering &gt; Frame rate cap choices: 0 = off, N fps, or <see cref="FpsCapMonitor"/>.</summary>
	public static readonly int[] FpsCapChoices = FrameCap.Choices;

	/// <summary>Set by <c>--fps-cap off|monitor|N</c>; null keeps the default (monitor, viewer rule).</summary>
	internal static int? FpsCapAtStart
	{
		get => FrameCap.AtStart;
		set => FrameCap.AtStart = value;
	}

	private FrameCap? _frameCap;

	private FrameCap Pacing => _frameCap ??= new FrameCap(() => _hwnd, text => ShowToastQuiet(text, ToastKind.Info));

	/// <summary>Active cap choice (0 off, N, or <see cref="FpsCapMonitor"/>).</summary>
	public int FpsCap => Pacing.Cap;

	/// <summary>Status text of the active cap (WPF status bar).</summary>
	public string FpsCapText => Pacing.Text;

	/// <summary>Parses a <c>--fps-cap</c> value; null when it is not off, monitor or a positive integer.</summary>
	public static int? ParseFpsCap(string text) => FrameCap.Parse(text);

	public void SetFpsCap(int cap) => Pacing.Set(cap);

	private void LogFpsCapDefault() => Pacing.LogDefault();

	private string FpsCapLabel() => Pacing.Text;

	private void CountSurfStep(int parity) => Pacing.CountSurfStep(parity);

	private void PaceFrame() => Pacing.Pace();

	private void DisposeFrameCap() => _frameCap?.Dispose();
}
