using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace IslandEditor.Formats.FileDb;

/// <summary>
/// One quantised delta level of a height page (<c>HeightMap/Deltas/None</c>).
///
/// The stored sample is an unsigned quantised value in the low <see cref="QuantBits"/> bits.
/// The real offset it contributes is
/// <code>(sample - 2^(QuantBits-1)) * ScaleFactor / 2^QuantBits</code>
/// in 1/256 world units. Both the centre and the step come from the shipped document; the
/// centre is <c>2^(QuantBits-1)</c> because the shipped levels are zero-mean at exactly that
/// value (measured: 32.00 / 64.01 / 128.02 for the three levels of
/// <c>moderate_3rdparty06_01/pages/normalmaps/0/0x3.ctt</c>).
/// </summary>
public sealed record HeightPageLevel(int Width, int Height, float ScaleFactor, int QuantBits, byte[] Data)
{
	public int SampleCount => Width * Height;

	/// <summary>Zero point of the quantised range: <c>2^(QuantBits-1)</c>.</summary>
	public int Centre => 1 << (QuantBits - 1);

	/// <summary>Value of one quantised step in 1/256 world units: <c>ScaleFactor / 2^QuantBits</c>.</summary>
	public double Step => (double)ScaleFactor / (1 << QuantBits);
}

/// <summary>
/// A decoded height page: the <c>Downsampled</c> grid plus the three <c>Deltas</c> elements.
///
/// **The <c>Deltas</c> elements are mip levels, not a delta pyramid.** Recovered from
/// <c>CHeightPage::DeserializeCTT</c> <c>0x141dd11e0</c>: <c>Pages[k].w == w0 &gt;&gt; k</c> and
/// <c>Pages[k].data[i] = (uint16)delta[k].map[i] &lt;&lt; 8</c>. The engine uploads them as a mip
/// chain (<c>UploadPages</c> <c>0x141dd41c0</c>) and frees them (<c>Materialize</c>
/// <c>0x141dd1b30</c>); it never reconstructs a field from them on the CPU.
/// <c>ScaleFactor</c>/<c>QuantBits</c> are read only by <c>CompressPages</c> <c>0x141dd3ae0</c>,
/// which writes them into <c>cbTerrainCompress</c> for the GPU.
///
/// Shipped page layout (verified against
/// <c>reference/decoded/moderate_3rdparty06_01/pages/normalmaps/0/0x3.ctt</c>):
/// <code>
///   HeightMap
///     Downsampled   width, height, map   uint16[w*h]     (unsigned, 1/256 world unit)
///     Deltas
///       None        Data{width,height,map} uint8[w*h]   (finest mip first)
///                   ScaleFactor float
///                   QuantBits  int                      (absent → 8)
///       None        …                                   (w/2)
///       None        …                                   (w/4)
/// </code>
/// The chain is 528 → 264 → 132 → 66 for the shipped page.
/// </summary>
public sealed class HeightPageTerrain
{
	/// <summary>Raw value of world height zero in a height page: <c>uint16</c> 32768 = 0.0.</summary>
	/// <summary>Signed 16-bit page sample with world 0 at 32768; the same zero <c>NuggetVertexCodec</c> applies (<c>UNPACK_POSITION</c> -128 raw). docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md.</summary>
	public const int PageRawZero = 32768;

	/// <summary>Raw units per world unit: 1/256 of a world unit per raw step.</summary>
	/// <summary>1/256 world unit per raw step: <c>DAT_14550d480</c> = 0x3b800000, the same step the shipped <c>UNPACK_POSITION</c> uses.</summary>
	public const float RawUnitsPerWorldUnit = 256f;

	public int Width { get; init; }

	public int Height { get; init; }

	public int DownsampledWidth { get; init; }

	public int DownsampledHeight { get; init; }

	/// <summary>The <c>Downsampled</c> grid exactly as stored. <b>Unsigned</b> uint16: the FileDBReader
	/// schema <c>ctt.xml</c> declares <c>//Downsampled/map</c> as <c>UInt16</c>, and shipped pages
	/// contain values above 32767 (e.g. 37,847), so an int16 read corrupts them.</summary>
	public ushort[] Downsampled { get; init; } = Array.Empty<ushort>();

	/// <summary>Delta levels in stored order: finest first, coarsest last.</summary>
	public IReadOnlyList<HeightPageLevel> Levels { get; init; } = Array.Empty<HeightPageLevel>();

	/// <summary>Reconstructed finest field, signed, 1/256 world unit.</summary>
	public short[] FineSamples { get; init; } = Array.Empty<short>();

	/// <summary>Values the decoder could not read and therefore did not invent. Each entry is a
	/// <c>RenderOmission</c> the caller should print; the level it belongs to was dropped.</summary>
	public IReadOnlyList<string> Omissions { get; init; } = Array.Empty<string>();

	public int LevelCount => Levels.Count;

	public float WorldHeightAt(int x, int y)
	{
		return FineSamples[y * Width + x] / RawUnitsPerWorldUnit;
	}

	/// <summary>The mesh-vertex raw value the game would store for this sample.</summary>
	public ushort MeshRawAt(int x, int y)
	{
		return (ushort)(FineSamples[y * Width + x] + PageRawZero);
	}

	/// <summary>
	/// Reconstructs a plausible finest field from the mip chain.
	///
	/// <para><b>This is not engine behaviour.</b> No recovered function performs it; it exists only
	/// so tooling can visualise a page and so structure checks have something to compare. The engine
	/// samples the int16 <c>CoarseHeightMap</c> through <c>CTerrainIsland::GetHeight</c>
	/// <c>0x141dd8730</c> (see <c>IslandEditor.Core.Terrain.CoarseHeightSampler</c>) and uploads the
	/// pages to the GPU as a mip chain.</para>
	///
	/// <para>Do not use this as a height source for rendering or editing.</para>
	/// </summary>
	public static short[] Reconstruct(int width, int height, ReadOnlySpan<ushort> downsampled, int downsampledWidth, int downsampledHeight, IReadOnlyList<HeightPageLevel> levels)
	{
		if (width <= 0 || height <= 0)
		{
			return Array.Empty<short>();
		}
		double[] accumulator = new double[width * height];
		if (downsampledWidth > 0 && downsampledHeight > 0 && downsampled.Length >= downsampledWidth * downsampledHeight)
		{
			for (int y = 0; y < height; y++)
			{
				int sourceY = Math.Min(downsampledHeight - 1, y * downsampledHeight / height);
				int sourceRow = sourceY * downsampledWidth;
				int row = y * width;
				for (int x = 0; x < width; x++)
				{
					int sourceX = Math.Min(downsampledWidth - 1, x * downsampledWidth / width);
					accumulator[row + x] = downsampled[sourceRow + sourceX];
				}
			}
		}
		// Stored finest-first; the coarse offsets must be applied before the fine ones.
		for (int levelIndex = levels.Count - 1; levelIndex >= 0; levelIndex--)
		{
			HeightPageLevel level = levels[levelIndex];
			if (level.Width <= 0 || level.Height <= 0 || level.Data.Length < level.SampleCount)
			{
				continue;
			}
			int centre = level.Centre;
			double step = level.Step;
			for (int y = 0; y < height; y++)
			{
				int sourceY = Math.Min(level.Height - 1, y * level.Height / height);
				int sourceRow = sourceY * level.Width;
				int row = y * width;
				for (int x = 0; x < width; x++)
				{
					int sourceX = Math.Min(level.Width - 1, x * level.Width / width);
					accumulator[row + x] += (level.Data[sourceRow + sourceX] - centre) * step;
				}
			}
		}
		short[] result = new short[width * height];
		for (int i = 0; i < result.Length; i++)
		{
			double raw = Math.Round(accumulator[i], MidpointRounding.AwayFromZero);
			// The page sample is uint16 (schema ctt.xml: //Downsampled/map UInt16), so 0..65535 is
			// the storable range, not a tuned bound.
			raw = Math.Clamp(raw, 0.0, 65535.0);
			result[i] = (short)((int)raw - PageRawZero);
		}
		return result;
	}
}

/// <summary>
/// Reads a height page document (<c>.ctt</c> payload) into a <see cref="HeightPageTerrain"/>.
/// Every number comes from the document. The only value used when a field is absent is the
/// engine's own per-band table (see <see cref="EngineScaleFactors"/> / <see cref="EngineQuantBits"/>),
/// never a viewer default.
/// </summary>
public static class HeightPageTerrainDecoder
{
	public const string Root = "HeightMap";

	/// <summary>
	/// The engine's per-band compression parameters: <c>ScaleFactor[3]</c> at <c>0x1451fd3b0</c> =
	/// {2048.0f, 1024.0f, 512.0f} and <c>QuantBits[3]</c> at <c>0x1451fd3c8</c> = {6, 7, 8}
	/// (docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md §3.4; both dumps re-checked in the shipped exe at file offsets
	/// <c>0x51FC9B0</c> and <c>0x51FC9C8</c>). They are what the engine uses for a band whose
	/// document field is missing — the shipped pages omit band 2's <c>QuantBits</c> (584/584 pages,
	/// READER-CTTPAGE §3.6). Order is the document's band order: finest first.
	/// </summary>
	public static readonly IReadOnlyList<float> EngineScaleFactors = new[] { 2048f, 1024f, 512f };

	/// <summary>QuantBits[3] at <c>0x1451fd3c8</c>; see <see cref="EngineScaleFactors"/>.</summary>
	public static readonly IReadOnlyList<int> EngineQuantBits = new[] { 6, 7, 8 };

	public static HeightPageTerrain Decode(FileDbDocument document, string source)
	{
		int downsampledWidth = ReadInt(document, Root + "/Downsampled/width", source);
		int downsampledHeight = ReadInt(document, Root + "/Downsampled/height", source);
		ushort[] downsampled = ReadUInt16(document, Root + "/Downsampled/map", source);
		if (downsampledWidth > 0 && downsampledHeight > 0 && downsampled.Length != downsampledWidth * downsampledHeight)
		{
			throw new InvalidOperationException($"{source}: Downsampled declares {downsampledWidth}x{downsampledHeight} = {downsampledWidth * downsampledHeight:N0} samples but stores {downsampled.Length:N0}");
		}

		List<HeightPageLevel> levels = new();
		List<string> omissions = new();
		List<FileDbNode> levelNodes = document.Nodes().Where(node => string.Equals(node.Path, Root + "/Deltas/None", StringComparison.Ordinal)).ToList();
		List<FileDbNode> dataNodes = document.Nodes().Where(node => string.Equals(node.Path, Root + "/Deltas/None/Data", StringComparison.Ordinal)).ToList();
		if (levelNodes.Count != dataNodes.Count)
		{
			throw new InvalidOperationException($"{source}: {levelNodes.Count:N0} <Deltas> element(s) but {dataNodes.Count:N0} <Data> element(s)");
		}
		for (int index = 0; index < dataNodes.Count; index++)
		{
			FileDbNode dataNode = dataNodes[index];
			FileDbNode levelNode = levelNodes[index];
			int width = IntOf(dataNode.Attribute("width"), 0);
			int height = IntOf(dataNode.Attribute("height"), 0);
			byte[] data = BytesOf(dataNode, "map");
			if (width <= 0 || height <= 0)
			{
				continue;
			}
			if (data.Length != width * height)
			{
				throw new InvalidOperationException($"{source}: Deltas element {index} declares {width}x{height} = {width * height:N0} samples but stores {data.Length:N0} bytes");
			}
			// Absent is not the same as unreadable: an absent field takes the engine's table value,
			// a present field that is not a number is damage and is reported as such.
			FileDbAttribute? scaleAttribute = levelNode.Attribute("ScaleFactor");
			FileDbAttribute? quantAttribute = levelNode.Attribute("QuantBits");
			float? declaredScaleFactor = scaleAttribute is null ? null : ReadScaleFactor(scaleAttribute.Value, source, index);
			int? declaredQuantBits = quantAttribute is null ? null : ReadQuantBits(quantAttribute.Value, source, index);
			if ((declaredScaleFactor is null || declaredQuantBits is null) && index >= EngineScaleFactors.Count)
			{
				// No document field and no engine entry for this band: the value is NOT FOUND.
				// Report it and drop the level rather than inventing a coefficient.
				omissions.Add($"{source}: Deltas element {index} has no ScaleFactor/QuantBits and band {index} is outside the engine table 0x1451fd3b0/0x1451fd3c8 ({EngineScaleFactors.Count} entries) — level omitted (RenderOmission)");
				continue;
			}
			float scaleFactor = declaredScaleFactor ?? EngineScaleFactors[index];
			int quantBits = declaredQuantBits ?? EngineQuantBits[index];
			// Validity bound, not content: the band sample is one byte, so a shift outside 1..16
			// cannot describe any shipped or representable band (2^(q-1) must fit the int centre).
			if (quantBits < 1 || quantBits > 16)
			{
				throw new InvalidOperationException($"{source}: Deltas element {index} QuantBits is {quantBits}, outside 1..16");
			}
			levels.Add(new HeightPageLevel(width, height, scaleFactor, quantBits, data));
		}

		int finestWidth = levels.Count > 0 ? levels[0].Width : downsampledWidth;
		int finestHeight = levels.Count > 0 ? levels[0].Height : downsampledHeight;
		short[] fine = HeightPageTerrain.Reconstruct(finestWidth, finestHeight, downsampled, downsampledWidth, downsampledHeight, levels);

		return new HeightPageTerrain
		{
			Width = finestWidth,
			Height = finestHeight,
			DownsampledWidth = downsampledWidth,
			DownsampledHeight = downsampledHeight,
			Downsampled = downsampled,
			Levels = levels,
			FineSamples = fine,
			Omissions = omissions
		};
	}

	/// <summary>
	/// Enumerates the <c>Deltas/&lt;name&gt;</c> chunks in document order. The shipped documents
	/// name every element <c>None</c>, so the element name cannot be used as a key; the caller
	/// pairs the element nodes with their <c>Data</c> child nodes by index instead.
	/// </summary>
	public static IEnumerable<FileDbNode> LevelNodes(FileDbDocument document)
	{
		return document.Nodes().Where(node => string.Equals(node.Path, Root + "/Deltas/None", StringComparison.Ordinal));
	}

	private static int ReadInt(FileDbDocument document, string path, string source)
	{
		FileDbAttribute? attribute = document.Attributes(path).Cast<FileDbAttribute?>().FirstOrDefault();
		if (attribute is null)
		{
			return 0;
		}
		return IntOf(attribute, 0);
	}

	private static int IntOf(FileDbAttribute? attribute, int fallback)
	{
		return IntOfOrNull(attribute) ?? fallback;
	}

	/// <summary>Integer field by stored width, or null when the field is absent or its width is
	/// not one of the four integer widths the document format stores.</summary>
	private static int? IntOfOrNull(FileDbAttribute? attribute)
	{
		if (attribute is null)
		{
			return null;
		}
		ReadOnlySpan<byte> content = attribute.Value.Content;
		return content.Length switch
		{
			1 => content[0],
			2 => BitConverter.ToInt16(content),
			4 => BitConverter.ToInt32(content),
			8 => (int)BitConverter.ToInt64(content),
			_ => null
		};
	}

	/// <summary>
	/// Reads a present <c>ScaleFactor</c>. It is a <c>float</c> in the shipped <c>ctt</c> schema and
	/// in the engine's own reader (<c>CHeightPage::DeserializeCTT</c> <c>0x141dd11e0</c>), so a
	/// 4-byte field is read as <c>float</c> and an 8-byte field as <c>double</c>. No integer
	/// reinterpretation: deciding the type from the value ("looks like a small number, so it must
	/// be an int") is a guessed fallback, and a guessed coefficient silently corrupts the field.
	/// </summary>
	private static float ReadScaleFactor(FileDbAttribute attribute, string source, int index)
	{
		ReadOnlySpan<byte> content = attribute.Content;
		float? value = content.Length switch
		{
			4 => BitConverter.ToSingle(content),
			8 => (float)BitConverter.ToDouble(content),
			_ => null
		};
		if (value is not { } scale || !float.IsFinite(scale) || scale <= 0f)
		{
			throw new InvalidOperationException($"{source}: Deltas element {index} ScaleFactor is {content.Length} B and not a positive finite number");
		}
		return scale;
	}

	/// <summary>Reads a present <c>QuantBits</c>; the field width must be an integer width.</summary>
	private static int ReadQuantBits(FileDbAttribute attribute, string source, int index)
	{
		if (IntOfOrNull(attribute) is not { } bits)
		{
			throw new InvalidOperationException($"{source}: Deltas element {index} QuantBits is {attribute.Content.Length} B, not an integer width");
		}
		return bits;
	}

	private static byte[] BytesOf(FileDbNode node, string name)
	{
		List<byte> bytes = new();
		foreach (FileDbAttribute attribute in node.All(name))
		{
			bytes.AddRange(attribute.Content.ToArray());
		}
		return bytes.ToArray();
	}

	private static ushort[] ReadUInt16(FileDbDocument document, string path, string source)
	{
		List<byte> bytes = new();
		foreach (FileDbAttribute attribute in document.Attributes(path))
		{
			bytes.AddRange(attribute.Content.ToArray());
		}
		byte[] raw = bytes.ToArray();
		if ((raw.Length & 1) != 0)
		{
			throw new InvalidOperationException($"{source}: {path} is {raw.Length:N0} B, not a whole number of int16 samples");
		}
		ushort[] values = new ushort[raw.Length / 2];
		Buffer.BlockCopy(raw, 0, values, 0, raw.Length);
		return values;
	}

	public static string Describe(HeightPageTerrain terrain)
	{
		string text = string.Create(CultureInfo.InvariantCulture, $"height page {terrain.Width}x{terrain.Height}, downsampled {terrain.DownsampledWidth}x{terrain.DownsampledHeight}, {terrain.LevelCount} delta level(s)");
		return terrain.Omissions.Count == 0 ? text : text + "; RenderOmission: " + string.Join("; ", terrain.Omissions);
	}
}
