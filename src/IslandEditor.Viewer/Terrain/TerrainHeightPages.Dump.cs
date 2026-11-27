using System.Globalization;

namespace IslandEditor.Viewer;

public sealed partial class TerrainHeightPages
{
	/// <summary>
	/// Diagnostic dump of every usable page for the comparison against the engine's own
	/// <c>cNodeHeightMap</c> (RenderDoc capture <c>anno1800_frame100367.rdc</c>):
	/// <c>&lt;level&gt;_&lt;x&gt;x&lt;y&gt;.r8</c> holds <c>Width × Height</c> bytes, and
	/// <c>pages.csv</c> holds each page's world placement and the field's statistics.
	///
	/// <para><b>Nothing is resampled.</b> The stored grid is <c>PageSize + 2·HeightPageBorderTexels</c>
	/// samples square (528 on a 512-page island), which is exactly the size the engine uploads as
	/// <c>cNodeHeightMap</c>, so texel <c>(i,j)</c> of a file is texel <c>(i,j)</c> of the engine page.</para>
	///
	/// <para><b>The encoding is the engine's, not a viewer choice.</b> <see cref="Page.Synthesize"/>
	/// returns the normalised (0,1) height of <c>csSynthesize</c> (<c>terrain_compress.fx:214-222</c>),
	/// which is what an <c>R8_UNORM</c> page stores, so the byte is <c>round(clamp01(h)·255)</c>. A
	/// sample outside [0,1] cannot be represented and is counted per page instead of being folded in
	/// silently — that count is the check that the convention matches.</para>
	/// </summary>
	public string SavePages(string directory)
	{
		Directory.CreateDirectory(directory);
		List<string> rows = new()
		{
			"level,x,y,width,height,border,originX,originZ,spacing,texelsPerWorldUnit,pageWorld,min,max,mean,outOfRange,zeroFraction,bands,baseWidth,baseHeight",
		};
		long totalOutOfRange = 0;
		foreach (Page page in _pages.OrderBy(p => p.Level).ThenBy(p => p.Y).ThenBy(p => p.X))
		{
			string stem = string.Create(CultureInfo.InvariantCulture, $"{page.Level}_{page.X}x{page.Y}");
			float[] field = page.Synthesize();
			byte[] bytes = new byte[field.Length];
			float min = float.MaxValue;
			float max = float.MinValue;
			double sum = 0;
			long outOfRange = 0;
			long zeros = 0;
			for (int i = 0; i < field.Length; i++)
			{
				float h = field[i];
				if (!(h >= 0f && h <= 1f))
				{
					outOfRange++;
				}
				min = MathF.Min(min, h);
				max = MathF.Max(max, h);
				sum += h;
				byte b = (byte)MathF.Round(Math.Clamp(h, 0f, 1f) * 255f);
				bytes[i] = b;
				if (b == 0)
				{
					zeros++;
				}
			}
			File.WriteAllBytes(Path.Combine(directory, stem + ".r8"), bytes);
			// The stored grids, verbatim: the three quantised Deltas bands (finest first) and the
			// Downsampled word grid. Their sizes are 528/264/132/66, which is the engine page's own mip
			// chain, so writing them is what lets the dump answer whether cNodeHeightMap's mips are these
			// shipped grids or a filtered height (docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md).
			for (int band = 0; band < page.Bands.Length; band++)
			{
				File.WriteAllBytes(Path.Combine(directory, string.Create(CultureInfo.InvariantCulture, $"{stem}.band{band}")), page.Bands[band].Samples);
			}
			byte[] words = new byte[page.Base.Samples.Length * 2];
			for (int i = 0; i < page.Base.Samples.Length; i++)
			{
				words[2 * i] = (byte)(page.Base.Samples[i] & 0xFF);
				words[2 * i + 1] = (byte)(page.Base.Samples[i] >> 8);
			}
			File.WriteAllBytes(Path.Combine(directory, stem + ".base.u16"), words);
			totalOutOfRange += outOfRange;
			rows.Add(string.Create(CultureInfo.InvariantCulture,
				$"{page.Level},{page.X},{page.Y},{page.Width},{page.Height},{page.Border},{page.OriginX},{page.OriginZ},{page.Spacing},{page.TexelsPerWorldUnit},{page.Spacing * (page.Width - 2 * page.Border)},{min},{max},{sum / field.Length},{outOfRange},{(double)zeros / field.Length},{page.Bands.Length},{page.Base.Width},{page.Base.Height}"));
		}
		File.WriteAllLines(Path.Combine(directory, "pages.csv"), rows);
		return string.Create(CultureInfo.InvariantCulture,
			$"height pages written {_pages.Count} page(s): <level>_<x>x<y>.r8 = round(clamp01(csSynthesize height) * 255), .band<n> = the stored Deltas bands verbatim, .base.u16 = the Downsampled grid verbatim, pages.csv = placement and field statistics; to {directory}. {totalOutOfRange:N0} sample(s) outside [0,1] and therefore not representable");
	}
}
