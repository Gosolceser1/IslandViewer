using IslandEditor.Core.Games;
using IslandEditor.Sequence;
using StbImageSharp;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped colour-grading LUT. The engine's PNG decoder is stb_image (proven by the
/// <c>"bad png sig"</c> / <c>"bad IHDR len"</c> / <c>"outofmem"</c> strings and the contiguous
/// <c>0x141f8…–0x141f9…</c> block), so this uses the same library rather than a hand-written
/// decoder.
///
/// <para>
/// The PNG is a graded screenshot whose actual 32³ table is the chart in the top-left
/// <c>(0,0)-(1024,32)</c> rect: 32 slices of 32×32 laid out left-to-right
/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §4.3).
/// </para>
/// </summary>
public sealed class ColorGradingLut
{
	public const int Size = 32;

	/// <summary>32³ RGBA8, indexed <c>((b*Size + g)*Size + r)*4</c> to match a Texture3D sample.</summary>
	public byte[] Rgba { get; } = new byte[Size * Size * Size * 4];

	public static ColorGradingLut? Load(IGameDataSource source, string? path, out string error)
	{
		error = "";
		if (string.IsNullOrWhiteSpace(path))
		{
			error = "no LUT path";
			return null;
		}
		string gamePath = path.Replace('\\', '/');
		if (!source.TryFind(gamePath, out _))
		{
			error = $"LUT {gamePath} NOT FOUND";
			return null;
		}
		ImageResult image;
		try
		{
			image = ImageResult.FromMemory(source.Read(gamePath), ColorComponents.RedGreenBlueAlpha);
		}
		catch (Exception ex)
		{
			error = $"{gamePath}: {ex.Message}";
			return null;
		}
		if (image.Width < Size * Size || image.Height < Size)
		{
			error = $"LUT chart {image.Width}x{image.Height} is smaller than {Size * Size}x{Size}";
			return null;
		}
		ColorGradingLut lut = new();
		for (int b = 0; b < Size; b++)
		{
			for (int g = 0; g < Size; g++)
			{
				for (int r = 0; r < Size; r++)
				{
					int sx = b * Size + r;
					int sy = g;
					int sourceIndex = (sy * image.Width + sx) * 4;
					int destination = ((b * Size + g) * Size + r) * 4;
					lut.Rgba[destination] = image.Data[sourceIndex];
					lut.Rgba[destination + 1] = image.Data[sourceIndex + 1];
					lut.Rgba[destination + 2] = image.Data[sourceIndex + 2];
					lut.Rgba[destination + 3] = 255;
				}
			}
		}
		return lut;
	}
}
