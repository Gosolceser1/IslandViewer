using System.Buffers.Binary;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The island's own coarse terrain height field — <c>rd3d.data Terrain/CoarseHeightMap</c> — plus the
/// sampler that matches what the shipped prop vertex shader does on the GPU.
///
/// <para><b>Which field the engine samples.</b> An <c>AdaptTerrainHeight</c> instance is snapped in the
/// vertex shader: <c>data/shaders/fx/prop_simple_pbr.fx:118-152</c> calls
/// <c>AdaptPropToTerrainHeight</c>, which calls <c>AdjustToTerrainHeight</c>
/// (<c>data/shaders/include/functions_terrain.fxh:295-303</c>) and that samples
/// <c>cTerrainHeightTex</c>. That texture is the <i>coarse</i> height map, not the fine
/// <c>.ctt</c> pages: <c>functions_terrain.fxh:20</c> declares
/// <c>COARSE_HEIGHT_MAP_RESOLUTION 2</c> (two texels per world unit) and <c>:207-211</c> unpacks a
/// texel as <c>h * 256 - 128</c>, i.e. a 16-bit sample over −128 … +128 world units. The CPU copy of
/// the same field is <c>rd3d.data Terrain/CoarseHeightMap</c> (declared <c>Int16</c>, <c>List</c> in
/// <c>IslandEditor.Formats.FileDb.Schemas.Anno1800Island.Rd3d.xml:22-24</c>), which
/// <c>CTerrainIsland</c> keeps at <c>+0x270/+0x274/+0x280</c> and samples in <c>GetHeight</c>
/// <c>0x141dd8730</c> / <c>GetHeightEx</c> <c>0x141dd87c0</c>. Both ports already live in
/// <see cref="CoarseHeightSampler"/>; nothing is re-derived here.</para>
///
/// <para><b>Why the bilinear variant.</b> The shader samples with <c>cLinearClampSampler</c>
/// (<c>functions_terrain.fxh:223</c>) at <c>(positionWS.xz + 0.25) * recTerrainSize</c> (<c>:221</c>).
/// At two texels per world unit that coordinate is texel <c>2 · position + 0.5</c>, and a linear
/// sampler reads texel centres at half-texel offsets, so the value it returns is the bilinear field
/// evaluated at texel coordinate <c>2 · position</c> — exactly
/// <see cref="CoarseHeightSampler.GetHeightBilinear"/>. The nearest-neighbour
/// <see cref="CoarseHeightSampler.GetHeight"/> would step at texel edges the GPU does not have.</para>
///
/// <para><b>Unit scale.</b> <see cref="CoarseHeightSampler.WorldUnitsPerRawStep"/> = 1/256 world units
/// per raw step — the shipped constant <c>DAT_14550d480</c> = <c>0x3b800000</c> recovered from
/// <c>GetHeight</c>, and the same 1/256 that <c>UnpackTerrainHeightSample</c>'s <c>256</c> implies. No
/// viewer constant scales the samples: the map is signed int16 and <c>raw * 1/256</c> is the world
/// height.</para>
///
/// <para><b>Encoding.</b> The samples are signed int16 (<c>0</c> is world height 0), so
/// <see cref="CoarseHeightMap.SampleEncoding"/> is deliberately left at its default: the
/// <c>MeshOrNormalRawUInt16</c> interpretation adds the +128 that a mesh vertex's <c>uint16</c> carries
/// and would be wrong for this field. The sampler reads the raw value directly.</para>
/// </summary>
public sealed class PropTerrainHeightField
{
	/// <summary>The tag the engine's <c>SerializeBinary</c> (<c>0x141dd6890</c>) writes the map under.</summary>
	public const string MapTag = "Terrain/CoarseHeightMap";

	public required CoarseHeightMap Map { get; init; }

	/// <summary>World X covered by the map: <c>(width − 1) / 2</c> for the shipped 2 texels per unit.</summary>
	public float WorldExtentX => (Map.Width - 1) / CoarseHeightSampler.TexelsPerWorldUnit;

	/// <summary>World Z covered by the map: <c>(height − 1) / 2</c>.</summary>
	public float WorldExtentZ => (Map.Height - 1) / CoarseHeightSampler.TexelsPerWorldUnit;

	/// <summary>
	/// Samples the world height at a world XZ. Returns <c>false</c> — and no height — when the origin
	/// is outside the map (the sampler would otherwise clamp and report an edge texel as if it were
	/// the height there) or when the map cannot be read at all. Callers must leave such an instance
	/// untouched rather than substitute a value.
	/// </summary>
	public bool TrySample(float x, float z, out float height)
	{
		height = 0f;
		if (!float.IsFinite(x) || !float.IsFinite(z))
		{
			return false;
		}
		if (x < 0f || z < 0f || x > WorldExtentX || z > WorldExtentZ)
		{
			return false;
		}
		if (Map.Width <= 0 || Map.Height <= 0 || Map.Samples.Length < Map.Width * Map.Height)
		{
			return false;
		}
		float sampled = CoarseHeightSampler.GetHeightBilinear(Map, x, z);
		if (!float.IsFinite(sampled))
		{
			return false;
		}
		height = sampled;
		return true;
	}

	/// <summary>
	/// Reads <c>Terrain/CoarseHeightMap</c> out of the island's <c>rd3d.data</c>, the same document
	/// <c>IslandSceneLoader</c> reads the terrain header from. <c>null</c> with a reason in
	/// <paramref name="status"/> means the field is not reachable or not usable — never a default map.
	/// </summary>
	public static PropTerrainHeightField? Load(IGameDataSource source, GameProfile profile, string islandPath, out string status)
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

		int width = Int(document, MapTag + "/width");
		int height = Int(document, MapTag + "/height");
		float[] samples = Int16Samples(document, MapTag + "/map");
		if (width <= 0 || height <= 0 || samples.Length != width * height)
		{
			status = $"{MapTag} declares {width}x{height} = {(long)width * height:N0} sample(s) but stores {samples.Length:N0}";
			return null;
		}

		status = $"{documentPath}";
		return new PropTerrainHeightField
		{
			Map = new CoarseHeightMap
			{
				Width = width,
				Height = height,
				Samples = samples,
			},
		};
	}

	private static int Int(FileDbDocument document, string path)
	{
		byte[] bytes = document.Attributes(path).Select(attribute => attribute.Content.ToArray()).FirstOrDefault() ?? [];
		return bytes.Length == 4 ? BinaryPrimitives.ReadInt32LittleEndian(bytes) : 0;
	}

	/// <summary>
	/// <c>Terrain/CoarseHeightMap/map</c> is a packed <b>signed int16</b> array — the type the shipped
	/// schema declares and the type <c>CTerrainIsland+0x280</c> is read as. It is not the mesh
	/// vertex's unsigned <c>uint16</c>.
	/// </summary>
	private static float[] Int16Samples(FileDbDocument document, string path)
	{
		List<byte> bytes = new();
		foreach (FileDbAttribute attribute in document.Attributes(path))
		{
			bytes.AddRange(attribute.Content.ToArray());
		}
		byte[] raw = bytes.ToArray();
		if ((raw.Length & 1) != 0)
		{
			return [];
		}
		float[] values = new float[raw.Length / 2];
		for (int i = 0; i < values.Length; i++)
		{
			values[i] = BinaryPrimitives.ReadInt16LittleEndian(raw.AsSpan(i * 2, 2));
		}
		return values;
	}
}
