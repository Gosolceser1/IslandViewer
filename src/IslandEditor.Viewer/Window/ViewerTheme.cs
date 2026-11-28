namespace IslandEditor.Viewer;

/// <summary>
/// The viewer's window chrome palette. These are <b>viewer UI rules, not game data</b>: they colour the
/// editor's own panels (Object Info, and whatever adopts the theme next), never the rendered scene, so
/// nothing here describes an island, a material or a light. The values are the usual dark-editor greys
/// with one cool accent and readable warning/error tones, written as CSS-style 0xRRGGBB and converted for
/// GDI on use.
/// </summary>
internal static partial class ViewerTheme
{
	/// <summary>Window surface (#1E1E1E).</summary>
	public const int Surface = 0x1E1E1E;

	/// <summary>Raised surface: inputs, secondary buttons (#2A2A2A).</summary>
	public const int Raised = 0x2A2A2A;

	/// <summary>Body text (#D4D4D4).</summary>
	public const int Text = 0xD4D4D4;

	/// <summary>Secondary text: field names, separators (#A8A8A8, the shared grey).</summary>
	public const int Dim = 0xA8A8A8;

	/// <summary>Object name and section headings (#7FB8E8).</summary>
	public const int Accent = 0x7FB8E8;

	/// <summary>The problems block heading (#FFB900, the shared amber).</summary>
	public const int Warning = 0xFFB900;

	/// <summary>A resource that is reached and usable (#6CCB80, the shared green).</summary>
	public const int Ok = 0x6CCB80;

	/// <summary>A field that cannot be read or drawn (#FF99A4, the shared red).</summary>
	public const int Error = 0xFF99A4;

	/// <summary>
	/// GDI takes 0x00BBGGRR, so a CSS-ordered constant has to swap red and blue. Greys pass through
	/// unchanged, which is why the layout preview looks the same either way.
	/// </summary>
	public static int ColorRef(int rgb)
	{
		int r = (rgb >> 16) & 0xFF;
		int g = (rgb >> 8) & 0xFF;
		int b = rgb & 0xFF;
		return (b << 16) | (g << 8) | r;
	}
}
