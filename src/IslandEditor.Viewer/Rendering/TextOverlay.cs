using System.Runtime.InteropServices;

namespace IslandEditor.Viewer;

/// <summary>
/// A monospaced ASCII atlas generated from the system font with GDI. This is engine/tooling code
/// (a debug HUD), not game data: no glyph bitmap is hardcoded, it is rasterised at run time.
/// </summary>
public sealed class TextAtlas
{
	public const int FirstChar = 32; // code shape
	public const int LastChar = 126; // code shape
	public const int Columns = 16;
	public const int CellWidth = 12;
	public const int CellHeight = 22;

	public int Width => Columns * CellWidth;

	public int Height => Rows * CellHeight;

	public int Rows => ((LastChar - FirstChar + 1) + Columns - 1) / Columns;

	public byte[] Rgba { get; }

	private TextAtlas(byte[] rgba)
	{
		Rgba = rgba;
	}

	public static TextAtlas Create()
	{
		int width = Columns * CellWidth;
		int height = ((LastChar - FirstChar + 1) + Columns - 1) / Columns * CellHeight;
		BitmapInfo info = new()
		{
			Header = new BitmapInfoHeader
			{
				Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
				Width = width,
				Height = -height,
				Planes = 1,
				BitCount = 32,
				Compression = 0,
			},
		};
		nint dc = CreateCompatibleDC(nint.Zero);
		nint bits;
		nint dib = CreateDIBSection(dc, ref info, 0, out bits, nint.Zero, 0);
		// The DIB is uninitialised; a white background would make every glyph quad opaque.
		byte[] zero = new byte[width * height * 4];
		Marshal.Copy(zero, 0, bits, zero.Length);
		nint oldBitmap = SelectObject(dc, dib);
		nint font = CreateFontW(-18, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 3, 0, "Consolas");
		nint oldFont = SelectObject(dc, font);
		SetBkMode(dc, 1); // TRANSPARENT
		SetTextColor(dc, 0x00FFFFFF);
		for (int c = FirstChar; c <= LastChar; c++)
		{
			int index = c - FirstChar;
			int column = index % Columns;
			int row = index / Columns;
			TextOutW(dc, column * CellWidth, row * CellHeight, ((char)c).ToString(), 1);
		}
		SelectObject(dc, oldFont);
		DeleteObject(font);
		SelectObject(dc, oldBitmap);

		byte[] bgra = new byte[width * height * 4];
		Marshal.Copy(bits, bgra, 0, bgra.Length);
		DeleteObject(dib);
		DeleteDC(dc);

		byte[] rgba = new byte[bgra.Length];
		for (int i = 0; i < bgra.Length; i += 4)
		{
			byte b = bgra[i];
			byte g = bgra[i + 1];
			byte r = bgra[i + 2];
			rgba[i] = r;
			rgba[i + 1] = g;
			rgba[i + 2] = b;
			rgba[i + 3] = Math.Max(r, Math.Max(g, b));
		}
		return new TextAtlas(rgba);
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct BitmapInfoHeader
	{
		public uint Size;
		public int Width;
		public int Height;
		public ushort Planes;
		public ushort BitCount;
		public uint Compression;
		public uint SizeImage;
		public int XPelsPerMeter;
		public int YPelsPerMeter;
		public uint ClrUsed;
		public uint ClrImportant;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct BitmapInfo
	{
		public BitmapInfoHeader Header;
	}

	[DllImport("gdi32.dll")]
	private static extern nint CreateCompatibleDC(nint hdc);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteDC(nint hdc);

	[DllImport("gdi32.dll")]
	private static extern nint CreateDIBSection(nint hdc, ref BitmapInfo info, uint usage, out nint bits, nint section, uint offset);

	[DllImport("gdi32.dll")]
	private static extern nint SelectObject(nint hdc, nint handle);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint handle);

	[DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
	private static extern nint CreateFontW(int height, int width, int escapement, int orientation, int weight, uint italic, uint underline, uint strikeOut, uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitchAndFamily, string faceName);

	[DllImport("gdi32.dll")]
	private static extern int SetBkMode(nint hdc, int mode);

	[DllImport("gdi32.dll")]
	private static extern uint SetTextColor(nint hdc, uint color);

	[DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
	private static extern bool TextOutW(nint hdc, int x, int y, string text, int length);
}
