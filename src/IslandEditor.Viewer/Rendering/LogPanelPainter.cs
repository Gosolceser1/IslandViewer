using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>Where the panel sits: floating at the top left, or docked along the left or bottom edge.</summary>
public enum LogDock
{
	Float,
	Left,
	Bottom,
}

/// <summary>A filled, optionally rounded rectangle: colour 0xRRGGBB and opacity.</summary>
public readonly record struct PanelRect(float X0, float Y0, float X1, float Y1, uint Rgb, float Alpha, float Radius);

/// <summary>A run of text at a pixel position, drawn at <see cref="LogPanelPaint.Scale"/> times the atlas cell.</summary>
public readonly record struct PanelText(float X, float Y, string Text, uint Rgb, int MaxChars);

/// <summary>The panel in pixels: backgrounds, text, and the line positions for hit testing.</summary>
public sealed class LogPanelPaint
{
	public List<PanelRect> Rects { get; } = [];

	public List<PanelText> Texts { get; } = [];

	/// <summary>Top pixel of every drawn frame line; a line is <see cref="LineHeight"/> tall.</summary>
	public List<float> LineTops { get; } = [];

	public float LineHeight { get; init; }

	public float Scale { get; init; }

	public float TextLeft { get; init; }

	public float CellWidth { get; init; }

	public float Bottom { get; set; }

	/// <summary>Scrollbar track; null when every row fits.</summary>
	public PanelRect? Track { get; set; }

	/// <summary>The frame line under a pixel row, or -1.</summary>
	public int LineAt(float y)
	{
		for (int i = 0; i < LineTops.Count; i++)
		{
			if (y >= LineTops[i] && y < LineTops[i] + LineHeight)
			{
				return i;
			}
		}
		return -1;
	}

	public int ColumnAt(float x) => (int)MathF.Floor((x - TextLeft) / CellWidth);
}

/// <summary>
/// Turns a <see cref="LogPanelFrame"/> into pixels: a rounded translucent card in the viewer theme
/// (<c>ViewerTheme.Surface</c> 0x1E1E1E), a header band, severity chips drawn as toggles, a highlight on
/// selected rows, gaps between sections and a scrollbar. Viewer UI rules, not game data; every size is
/// a multiple of the scale, which follows the window height (DPI and window size). Pure, so the image
/// harness and the tests draw exactly what the viewer draws.
/// </summary>
public static class LogPanelPainter
{
	public const uint Surface = 0x1E1E1E;
	public const uint Band = 0x2B2B2B;
	public const float Padding = 14f;
	public const float LineGap = 5f;
	public const float SectionGap = 8f;
	public const float ScrollWidth = 6f;

	/// <summary>Text scale for a window: the 12x22 atlas cell reads well up to about 1600 pixels of height. Quarter steps, 1..3.</summary>
	public static float ScaleFor(int windowHeight) => Math.Clamp(MathF.Round(windowHeight / 1600f * 4f) / 4f, 1f, 3f);

	/// <summary>Text columns that fit a panel <paramref name="width"/> pixels wide (padding and scrollbar excluded).</summary>
	public static int Columns(float width, float scale, int cellWidth) =>
		Math.Max(20, (int)((width - 2 * Padding * scale - 3 * ScrollWidth * scale) / (cellWidth * scale)));

	/// <summary>Frame lines that fit a panel <paramref name="height"/> pixels tall (padding and section gaps included).</summary>
	public static int Lines(float height, float scale, int cellHeight) =>
		Math.Max(LogPanelLayout.ChromeLines + 1, (int)((height - 2 * Padding * scale - 4 * SectionGap * scale) / ((cellHeight + LineGap) * scale)));

	public static LogPanelPaint Paint(LogPanelFrame frame, float left, float top, float width, float maxHeight, float scale, int cellWidth, int cellHeight, bool fitHeight)
	{
		float pad = Padding * scale;
		float lineHeight = (cellHeight + LineGap) * scale;
		LogPanelPaint paint = new() { LineHeight = lineHeight, Scale = scale, TextLeft = left + pad, CellWidth = cellWidth * scale };
		float y = top + pad;
		float limit = top + maxHeight - pad;
		for (int i = 0; i < frame.Lines.Count; i++)
		{
			if (frame.Lines[i].Section || i == 4)
			{
				y += SectionGap * scale;
			}
			if (y + lineHeight > limit)
			{
				break;
			}
			paint.LineTops.Add(y);
			y += lineHeight;
		}
		float height = fitHeight ? Math.Min(maxHeight, y - top + pad) : maxHeight;
		float bottom = top + height;
		paint.Bottom = bottom;
		float radius = 10f * scale;

		// drop shadow, card, then the header band behind title, chips, filter and summary
		paint.Rects.Add(new PanelRect(left + 3 * scale, top + 4 * scale, left + width + 3 * scale, bottom + 4 * scale, 0x000000, 0.28f, radius));
		paint.Rects.Add(new PanelRect(left, top, left + width, bottom, Surface, 0.86f, radius));
		if (paint.LineTops.Count > 4)
		{
			paint.Rects.Add(new PanelRect(left, top, left + width, paint.LineTops[3] + lineHeight + 3 * scale, Band, 0.6f, radius));
		}

		int columns = Columns(width, scale, cellWidth);
		float cell = cellWidth * scale;
		int firstRowLine = -1;
		int lastRowLine = -1;
		for (int i = 0; i < paint.LineTops.Count; i++)
		{
			float lineTop = paint.LineTops[i];
			LogPanelLine line = frame.Lines[i];
			if (line.Row >= 0)
			{
				firstRowLine = firstRowLine < 0 ? i : firstRowLine;
				lastRowLine = i;
			}
			if (line.Selected)
			{
				paint.Rects.Add(new PanelRect(left + pad * 0.5f, lineTop, left + width - pad * 0.5f, lineTop + lineHeight, LogView.Accent, 0.16f, 3 * scale));
			}
			foreach (LogPanelSpan span in line.Spans)
			{
				if (span.Column >= columns)
				{
					continue;
				}
				float x = paint.TextLeft + span.Column * cell;
				if (i == 1)
				{
					// severity chips: a toggle-shaped pill, filled when on, faint when off
					bool on = span.Rgb != LogView.TextTertiary;
					float w = Math.Min(span.Text.Length, columns - span.Column) * cell;
					paint.Rects.Add(new PanelRect(x - 6 * scale, lineTop, x + w + 6 * scale, lineTop + lineHeight - 1 * scale, on ? span.Rgb : LogView.TextTertiary, on ? 0.22f : 0.08f, 6 * scale));
				}
				paint.Texts.Add(new PanelText(x, lineTop + LineGap * scale / 2, span.Text, span.Rgb, columns - span.Column));
			}
		}

		if (frame.Total > frame.Rows.Count && firstRowLine >= 0)
		{
			float x1 = left + width - pad * 0.6f;
			float x0 = x1 - ScrollWidth * scale;
			float t0 = paint.LineTops[firstRowLine];
			float t1 = paint.LineTops[lastRowLine] + lineHeight;
			PanelRect track = new(x0, t0, x1, t1, LogView.TextTertiary, 0.25f, 3 * scale);
			paint.Track = track;
			paint.Rects.Add(track);
			float span = t1 - t0;
			float thumb = Math.Max(16 * scale, span * frame.Rows.Count / frame.Total);
			float at = t0 + (span - thumb) * frame.Start / Math.Max(1, frame.Total - frame.Rows.Count);
			paint.Rects.Add(new PanelRect(x0, Math.Min(at, t1 - thumb), x1, Math.Min(at, t1 - thumb) + thumb, LogView.TextSecondary, 0.75f, 3 * scale));
		}
		return paint;
	}

	/// <summary>
	/// A rounded rectangle as non-overlapping horizontal strips (the text pipeline draws quads only):
	/// the corner bands are inset along a quarter circle.
	/// </summary>
	public static IEnumerable<(float X0, float Y0, float X1, float Y1)> Strips(PanelRect r)
	{
		float radius = Math.Min(r.Radius, Math.Min(r.X1 - r.X0, r.Y1 - r.Y0) / 2);
		if (radius < 1f)
		{
			yield return (r.X0, r.Y0, r.X1, r.Y1);
			yield break;
		}
		int steps = Math.Max(3, (int)(radius / 1.5f));
		float h = radius / steps;
		for (int k = 0; k < steps; k++)
		{
			float dy = radius - (k + 0.5f) * h;
			float inset = radius - MathF.Sqrt(Math.Max(0, radius * radius - dy * dy));
			yield return (r.X0 + inset, r.Y0 + k * h, r.X1 - inset, r.Y0 + (k + 1) * h);
			yield return (r.X0 + inset, r.Y1 - (k + 1) * h, r.X1 - inset, r.Y1 - k * h);
		}
		yield return (r.X0, r.Y0 + radius, r.X1, r.Y1 - radius);
	}
}
