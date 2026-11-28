using System.Runtime.InteropServices;

namespace IslandEditor.Viewer;

/// <summary>
/// The Object Info window entry point. The body itself is WPF
/// (<see cref="ObjectInfoWindow"/>): the Win32 RichEdit this used to be could only carry one character
/// format for the whole buffer, so it could not show a delivery failure in red, a degraded resource in
/// amber and a reached one in green - the colour coding the inspector reports.
/// </summary>
public static partial class Win32Window
{
	[DllImport("user32.dll")]
	private static extern bool IsWindow(nint hwnd);

	internal const string InspectorTitle = "Object Info";

	/// <summary>Shows the body, creating the window on first use (or after the user closed it).</summary>
	private static void ShowInspector(IReadOnlyList<InfoEntry> entries) => ObjectInfoWindow.Show(entries);
}
