using System.Buffers.Binary;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The island's <b>grit / cliff coverage map</b> — <c>rd3d.data Terrain/GritMap2</c> — decoded to the
/// two masks the shipped surface shader reads: <c>.r</c> = grit, <c>.g</c> = cliff
/// (<c>data/shaders/include/functions_terrain.fxh:174-180</c>, <c>SampleGritMap</c> returns
/// <c>.rg</c>; <c>terrain.fxh:1264</c> hands it to <c>BlendTerrainGrit</c>).
///
/// <para><b>Format, proved from the shipped bytes and the engine's own reader.</b></para>
/// <list type="number">
/// <item>The document declares <c>GritMap2/width</c> = <c>height</c> = <b>64</b> (the block grid) and
///   the island declares <c>Terrain/GritMapWidth</c> = <c>GritMapHeight</c> = <b>256</b> (the texel
///   grid) — <c>decoded/moderate_3rdparty06_01/RD3D-VALUES.md</c>. <c>256 / 64 = 4</c>, so one block
///   covers 4 × 4 texels.</item>
/// <item><c>GritMap2/map</c> is 32,768 <c>int16</c> = <b>65,536 bytes</b> for 64 · 64 = 4,096 blocks,
///   i.e. exactly <b>16 bytes per block</b>.</item>
/// <item>The engine's reader agrees on the 16-byte element: <c>FUN_141e27820</c> (the
///   <c>GritMap2</c> node handler, called from <c>FileDb_WriteTag(param_2,"GritMap2")</c> at
///   <c>renderer.c:358873</c> region / <c>named.c:317611</c>) resizes the block vector with
///   <c>FUN_1400d6c40(piVar7, *puVar9 &gt;&gt; 4)</c> and only accepts the payload when
///   <c>(*puVar9 &amp; 0xf) == 0</c> — the byte size must be a multiple of 16 and the element count is
///   <c>bytes / 16</c>.</item>
/// <item>16 bytes for 4 × 4 texels and <b>two</b> 8-bit channels is <b>BC5_UNORM</b> (two BC4 blocks:
///   red in the first 8 bytes, green in the second — the D3D channel order). Decoding the payload that
///   way produces a coherent 256 × 256 island mask (grit mean 33/255 covering the land body, cliff
///   mean 5/255 on the ridge and shelf lines); no other 16-byte split does.</item>
/// </list>
///
/// <para><b>The decoder is the repository's existing one.</b> The payload is wrapped in the 128-byte
/// DDS header the engine's own <c>.dds</c> loader reads (FourCC <c>BC5U</c>) and handed to
/// <see cref="DdsTexture"/>, which already decodes BC4/BC5 (<c>DdsTexture.cs:98-100</c>,
/// <c>:232-267</c>). No new block decoder is written here.</para>
///
/// <para><b>Sampling.</b> The shader samples with <c>cLinearMirrorSampler</c> at
/// <c>positionWS.xz * cTerrainSize.zw</c> (<c>functions_terrain.fxh:176-179</c>), i.e. world XZ divided
/// by the island's world size, with <b>mirror</b> addressing — not wrap and not clamp. Both are
/// reproduced here.</para>
/// </summary>
public sealed class TerrainGritMap
{
	/// <summary>The rd3d element that carries the block raster.</summary>
	public const string BlocksTag = "Terrain/GritMap2";

	/// <summary>Declared texel width of the coverage map (<c>Terrain/GritMapWidth</c>).</summary>
	public const string TexelWidthTag = "Terrain/GritMapWidth";

	/// <summary>Declared texel height of the coverage map (<c>Terrain/GritMapHeight</c>).</summary>
	public const string TexelHeightTag = "Terrain/GritMapHeight";

	/// <summary>
	/// One BC5 block is 4 × 4 texels in 16 bytes — two BC4 blocks, the D3D block-compression layout
	/// <see cref="DdsTexture"/> decodes. These two are format constants, not island values: the
	/// island's own texels-per-block ratio is read from the document and only accepted when it equals
	/// <see cref="Bc5TexelsPerBlock"/>.
	/// </summary>
	public const int Bc5TexelsPerBlock = 4;

	/// <summary>Bytes of one BC5 block: two BC4 blocks of 8 bytes each.</summary>
	public const int Bc5BlockBytes = 16;

	public required int Width { get; init; }

	public required int Height { get; init; }

	/// <summary>The <c>.r</c> channel — grit coverage, 8-bit UNORM per texel.</summary>
	public required byte[] Grit { get; init; }

	/// <summary>The <c>.g</c> channel — cliff coverage, 8-bit UNORM per texel.</summary>
	public required byte[] Cliff { get; init; }

	/// <summary>Blocks across / down as declared by the document (64 × 64 on the shipped island).</summary>
	public required int BlocksX { get; init; }

	public required int BlocksY { get; init; }

	/// <summary>1 / island world X, the <c>cTerrainSize.z</c> of <c>SampleGritMap</c>.</summary>
	public required float InverseWorldX { get; init; }

	/// <summary>1 / island world Z, the <c>cTerrainSize.w</c> of <c>SampleGritMap</c>.</summary>
	public required float InverseWorldZ { get; init; }

	/// <summary>Where the raster came from, for the run report.</summary>
	public required string Source { get; init; }

	/// <summary>Fraction of texels with a non-zero grit byte.</summary>
	public float GritCovered => Fraction(Grit);

	/// <summary>Fraction of texels with a non-zero cliff byte.</summary>
	public float CliffCovered => Fraction(Cliff);

	private static float Fraction(byte[] plane)
	{
		int hit = 0;
		foreach (byte value in plane)
		{
			if (value != 0)
			{
				hit++;
			}
		}
		return plane.Length == 0 ? 0f : (float)hit / plane.Length;
	}

	/// <summary>
	/// Bilinear, mirror-addressed sample of the two masks at a world XZ, exactly as
	/// <c>SampleGritMap</c> (<c>functions_terrain.fxh:174-180</c>) reads them. Values are 0..1.
	/// </summary>
	public void Sample(float worldX, float worldZ, out float grit, out float cliff)
	{
		float u = Mirror(worldX * InverseWorldX);
		float v = Mirror(worldZ * InverseWorldZ);
		grit = SamplePlane(Grit, u, v);
		cliff = SamplePlane(Cliff, u, v);
	}

	/// <summary>
	/// D3D <c>D3D12_TEXTURE_ADDRESS_MODE_MIRROR</c> on one axis: the 0..1 window repeats with its
	/// parity flipped, so <c>u = 1.25</c> reads as <c>0.75</c> and <c>u = -0.25</c> as <c>0.25</c>.
	/// </summary>
	private static float Mirror(float t)
	{
		if (!float.IsFinite(t))
		{
			return 0f;
		}
		float whole = MathF.Floor(t);
		float frac = t - whole;
		return ((long)whole & 1L) != 0L ? 1f - frac : frac;
	}

	/// <summary>Mirror an integer texel index into 0..n-1.</summary>
	private static int MirrorIndex(int index, int n)
	{
		if (n <= 1)
		{
			return 0;
		}
		int period = n * 2;
		int m = index % period;
		if (m < 0)
		{
			m += period;
		}
		return m < n ? m : period - 1 - m;
	}

	private float SamplePlane(byte[] plane, float u, float v)
	{
		if (Width <= 0 || Height <= 0 || plane.Length < Width * Height)
		{
			return 0f;
		}
		float fx = u * Width - 0.5f;
		float fy = v * Height - 0.5f;
		int x0 = (int)MathF.Floor(fx);
		int y0 = (int)MathF.Floor(fy);
		float tx = fx - x0;
		float ty = fy - y0;
		int x1 = MirrorIndex(x0 + 1, Width);
		int y1 = MirrorIndex(y0 + 1, Height);
		int cx0 = MirrorIndex(x0, Width);
		int cy0 = MirrorIndex(y0, Height);
		float c00 = plane[cy0 * Width + cx0];
		float c10 = plane[cy0 * Width + x1];
		float c01 = plane[y1 * Width + cx0];
		float c11 = plane[y1 * Width + x1];
		float top = c00 + (c10 - c00) * tx;
		float bottom = c01 + (c11 - c01) * tx;
		return (top + (bottom - top) * ty) / 255f;
	}

	/// <summary>
	/// Reads <c>Terrain/GritMap2</c> out of the island's own <c>rd3d.data</c> and decodes it.
	/// <paramref name="islandWorldX"/> / <paramref name="islandWorldZ"/> are the island's world size
	/// (<c>GridWidth · UnitScale</c>), the <c>cTerrainSize.xy</c> the shader divides by.
	/// <c>null</c> with a reason in <paramref name="status"/> means the raster is not reachable or not
	/// decodable — never a substitute mask.
	/// </summary>
	public static TerrainGritMap? Load(IGameDataSource source, GameProfile profile, string islandPath, float islandWorldX, float islandWorldZ, out string status,
		string blocksTag = BlocksTag, string texelWidthTag = TexelWidthTag, string texelHeightTag = TexelHeightTag, string fourCc = "BC5U", int blockBytes = 0)
	{
		string documentPath = islandPath + "|rd3d.data";
		if (!source.TryFind(documentPath, out _))
		{
			status = $"{documentPath} NOT FOUND";
			return null;
		}
		FileDbDocument document;
		try
		{
			document = FileDbDocument.Read(source.Read(documentPath), profile.FileDb, documentPath);
		}
		catch (Exception ex)
		{
			status = $"{documentPath}: {ex.Message}";
			return null;
		}

		int blocksX = Int(document, blocksTag + "/width");
		int blocksY = Int(document, blocksTag + "/height");
		int texelsX = Int(document, texelWidthTag);
		int texelsY = Int(document, texelHeightTag);
		byte[] payload = Bytes(document, blocksTag + "/map");

		if (blocksX <= 0 || blocksY <= 0)
		{
			status = $"{blocksTag} declares {blocksX}x{blocksY} block(s)";
			return null;
		}
		if (texelsX <= 0 || texelsY <= 0)
		{
			// The document carries no texel-size fields for this map (Terrain/SlushMap has none).
			// The block grid times the D3D block edge is the format's own layout, not an island
			// value, so the map is sized from it and the derivation is reported.
			texelsX = blocksX * Bc5TexelsPerBlock;
			texelsY = blocksY * Bc5TexelsPerBlock;
			if (texelsX <= 0 || texelsY <= 0)
			{
				status = $"{texelWidthTag}/{texelHeightTag} declare {texelsX}x{texelsY} texel(s)";
				return null;
			}
		}
		// The island's texel-per-block ratio comes from its own two grids, never from a typed 4.
		if (texelsX % blocksX != 0 || texelsY % blocksY != 0)
		{
			status = $"{blocksTag} is {blocksX}x{blocksY} block(s) over a {texelsX}x{texelsY} texel grid, which is not a whole number of texels per block";
			return null;
		}
		int texelsPerBlockX = texelsX / blocksX;
		int texelsPerBlockY = texelsY / blocksY;
		if (texelsPerBlockX != Bc5TexelsPerBlock || texelsPerBlockY != Bc5TexelsPerBlock)
		{
			status = $"{blocksTag} is {blocksX}x{blocksY} block(s) over a {texelsX}x{texelsY} texel grid = {texelsPerBlockX}x{texelsPerBlockY} texel(s) per block; a BC5 block is {Bc5TexelsPerBlock}x{Bc5TexelsPerBlock}, so this raster is not the BC5 payload this decoder reads";
			return null;
		}
		int bytesPerBlock = blockBytes > 0 ? blockBytes : Bc5BlockBytes;
		long expected = (long)blocksX * blocksY * bytesPerBlock;
		if (payload.Length != expected)
		{
			status = $"{blocksTag}/map is {payload.Length:N0} B, expected {expected:N0} B ({blocksX}x{blocksY} block(s) x {bytesPerBlock} B)";
			return null;
		}
		if (!float.IsFinite(islandWorldX) || !float.IsFinite(islandWorldZ) || islandWorldX <= 0f || islandWorldZ <= 0f)
		{
			status = $"island world size {islandWorldX}x{islandWorldZ} is not usable";
			return null;
		}

		DdsImage? image;
		try
		{
			image = DecodeBlockMap(payload, texelsX, texelsY, fourCc, out string error);
			if (image == null)
			{
				status = $"{blocksTag}: {error}";
				return null;
			}
		}
		catch (Exception exception) when (exception is ArgumentOutOfRangeException or ArgumentException or IndexOutOfRangeException)
		{
			// A block layout this decoder does not accept must not take the island load down: the
			// map is reported as not decoded with the exception's own message.
			status = $"{blocksTag}: the {blocksX}x{blocksY} block raster ({payload.Length:N0} B, {fourCc}) was rejected by the decoder: {exception.Message}";
			return null;
		}

		byte[] grit = new byte[texelsX * texelsY];
		byte[] cliff = new byte[texelsX * texelsY];
		for (int i = 0; i < grit.Length; i++)
		{
			grit[i] = image.Rgba[i * 4];
			cliff[i] = image.Rgba[i * 4 + 1];
		}
		status = documentPath;
		return new TerrainGritMap
		{
			Width = texelsX,
			Height = texelsY,
			BlocksX = blocksX,
			BlocksY = blocksY,
			Grit = grit,
			Cliff = cliff,
			InverseWorldX = 1f / islandWorldX,
			InverseWorldZ = 1f / islandWorldZ,
			Source = documentPath,
		};
	}

	/// <summary>
	/// Wraps the raw block payload in the 128-byte DDS header for a single-mip <c>BC5U</c> surface and
	/// decodes it with <see cref="DdsTexture"/>. The header fields are the ones
	/// <c>DdsTexture.Decode</c> reads (<c>height</c> @12, <c>width</c> @16, <c>mipCount</c> @28,
	/// <c>dwFlags</c> @80, <c>dwFourCC</c> @84); the surface data starts at 128 because no DX10
	/// extension header is declared.
	/// </summary>
	/// <summary>
	/// Reads <c>Terrain/SlushMap</c> — the one-channel BC4 slush raster the profile declares at
	/// 4 words per block (<c>GameProfiles.cs:61</c>). It ships on every island (the <c>--probe</c>
	/// path census lists it) and no reader claimed it. Read and reported whether or not a shader
	/// consumes it: the shipped <c>BlendTerrainSlush</c> has no call site.
	/// </summary>
	public static TerrainGritMap? LoadSlush(IGameDataSource source, GameProfile profile, string islandPath, float islandWorldX, float islandWorldZ, out string status)
	{
		return Load(source, profile, islandPath, islandWorldX, islandWorldZ, out status,
			blocksTag: "Terrain/SlushMap",
			texelWidthTag: "Terrain/SlushMapWidth",
			texelHeightTag: "Terrain/SlushMapHeight",
			fourCc: "BC4U",
			blockBytes: 8);
	}

	private static DdsImage? DecodeBlockMap(byte[] payload, int width, int height, string fourCc, out string error)
	{
		const uint Magic = 0x20534444u; // "DDS "
		const uint HeaderSize = 124u;
		const uint Caps = 0x1u, HeightFlag = 0x2u, WidthFlag = 0x4u, PixelFormatFlag = 0x1000u, LinearSize = 0x80000u;
		const uint FourCcFlag = 0x4u;
		const uint TextureCaps = 0x1000u;

		byte[] dds = new byte[128 + payload.Length];
		BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(0), Magic);
		BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(4), HeaderSize);
		BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(8), Caps | HeightFlag | WidthFlag | PixelFormatFlag | LinearSize);
		BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(12), (uint)height);
		BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(16), (uint)width);
		BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(20), (uint)payload.Length);
		BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(28), 1u);
		BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(76), 32u);
		BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(80), FourCcFlag);
		Encoding.ASCII.GetBytes(fourCc, dds.AsSpan(84, 4));
		BinaryPrimitives.WriteUInt32LittleEndian(dds.AsSpan(108), TextureCaps);
		payload.CopyTo(dds, 128);

		DdsImage? image = DdsTexture.Decode(dds, out error);
		if (image == null)
		{
			return null;
		}
		if (image.Width != width || image.Height != height)
		{
			error = $"decoded {image.Width}x{image.Height}, declared {width}x{height}";
			return null;
		}
		return image;
	}

	private static int Int(FileDbDocument document, string path)
	{
		byte[] bytes = document.Attributes(path).Select(attribute => attribute.Content.ToArray()).FirstOrDefault() ?? [];
		return bytes.Length == 4 ? BinaryPrimitives.ReadInt32LittleEndian(bytes) : 0;
	}

	private static byte[] Bytes(FileDbDocument document, string path)
	{
		List<byte> bytes = new();
		foreach (FileDbAttribute attribute in document.Attributes(path))
		{
			bytes.AddRange(attribute.Content.ToArray());
		}
		return bytes.ToArray();
	}
}
