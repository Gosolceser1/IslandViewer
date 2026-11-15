using System.Buffers.Binary;
using System.Text;
using IslandEditor.Sequence;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The tint atlas's coverage bookkeeping. The atlas may have to be built at a coarser level than the
/// island's finest shipped tint page (a 768 WS island's level 0 is 24576², over the D3D12 16384 edge,
/// so its atlas is level 1). The mask that decides "a finer page already fills this ground" used to
/// be sized by the <b>atlas's</b> page, so one level-0 page claimed four times the ground it covers:
/// the level-1 pages that would have filled the rest were skipped and the uncovered ground kept the
/// fill. On <c>moderate_c_01</c> that drew 576 of 2189 level-0 pages and no coarser page at all, so
/// the island's ground past 384 WS was untinted with a straight axis-aligned edge.
///
/// <para>Each case below uses a 4x4 DXT1 page and a 64 WS island whose atlas must be built at level 1,
/// so it fails on the old mask and passes on the lattice-sized one.</para>
/// </summary>
public class TintAtlasCoverageTests
{
	private const string PageFolder = "data/test/_gamedata/test/";

	/// <summary>A shipped tint page: 4x4 DXT1, one block, one mip.</summary>
	private static byte[] Page(byte r, byte g, byte b)
	{
		byte[] bytes = new byte[128 + 8];
		BinaryPrimitives.WriteUInt32LittleEndian(bytes, 0x20534444u);   // "DDS "
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), 124);
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), 4);  // height
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 4);  // width
		BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), 1);  // mips
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(76), 32);
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80), 0x4);            // DDPF_FOURCC
		Encoding.ASCII.GetBytes("DXT1").CopyTo(bytes, 84);
		// One BC1 block: colour0 = colour1 = the requested rgb565, index 0 everywhere.
		ushort colour = (ushort)(((r >> 3) << 11) | ((g >> 2) << 5) | (b >> 3));
		BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(128), colour);
		BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(130), colour);
		return bytes;
	}

	private sealed class Source : IGameDataSource
	{
		private readonly Dictionary<string, byte[]> _files = new(StringComparer.OrdinalIgnoreCase);

		public void Add(string path, byte[] bytes) => _files[path] = bytes;

		public IEnumerable<string> Paths => _files.Keys;

		public bool TryFind(string path, out GameSourceEntry entry)
		{
			if (_files.TryGetValue(path, out byte[]? bytes))
			{
				entry = new GameSourceEntry(path, bytes.Length, 0, -1);
				return true;
			}
			entry = default;
			return false;
		}

		public byte[] Read(string path) => _files[path];
	}

	/// <summary>64 WS island (2 mesh pages of 32 WS), tint level 0 = 16 WS, level 1 = 32 WS.</summary>
	private static TerrainMesh Mesh()
	{
		TerrainMesh mesh = new()
		{
			FinestLevel = 0,
			FinestPageSpan = 32f,
			CellsX = 2,
			CellsZ = 2,
			AtlasWorldX = 64f,
			AtlasWorldZ = 64f,
			TintPageSize = 4,
			GridWorldX = 64f,
			GridWorldZ = 64f,
			Min = new(0f, 0f, 0f),
			Max = new(64f, 0f, 64f),
		};
		mesh.TintSpanByLevel[0] = 16f;
		mesh.TintSpanByLevel[1] = 32f;
		mesh.PageSpanByLevel[0] = 32f;
		mesh.PageSpanByLevel[1] = 64f;
		// The builder only runs for an island whose geometry used at least one mesh page.
		mesh.UsedPages.Add(new GameIslandPage(
			"data/test/_gamedata/test/meshes/0/0x0.tmc", GameIslandPageKind.Mesh, 0, 0, 0, 0, 0, -1));
		return mesh;
	}

	/// <summary>
	/// 16 level-0 pages (4x4 grid of 16 WS) and 4 level-1 pages. The atlas must be built at level 1
	/// because 4 pages of 4 px at level 0 is 16 px, over the 8 px edge passed in.
	/// </summary>
	private static (TintAtlas Atlas, Source Source) Build()
	{
		Source source = new();
		for (int z = 0; z < 4; z++)
		{
			for (int x = 0; x < 4; x++)
			{
				source.Add($"{PageFolder}tintmaps/0/{x}x{z}.dds", Page(128, (byte)(96 + x * 8), 128));
			}
		}
		for (int z = 0; z < 2; z++)
		{
			for (int x = 0; x < 2; x++)
			{
				source.Add($"{PageFolder}tintmaps/1/{x}x{z}.dds", Page(128, (byte)(96 + x * 8), 128));
			}
		}
		GameIsland island = GameIsland.Open(source, "data/test/test.a7m");
		TintAtlas? atlas = TintAtlas.Build(island, source, Mesh(), maxTextureEdge: 8);
		Assert.NotNull(atlas);
		return (atlas!, source);
	}

	[Fact]
	public void Atlas_uses_the_coarser_level_so_every_level_0_page_must_still_be_drawn()
	{
		(TintAtlas atlas, _) = Build();

		// Two atlas pages of 4 px each.
		Assert.Equal(8, atlas.Width);
		Assert.Equal(8, atlas.Height);
		// All 16 level-0 and all 4 level-1 pages resolve.
		Assert.Equal(20, atlas.PagesLoaded);
		// The invariant: every shipped page whose ground no finer page fills is drawn. All 16
		// level-0 pages are disjoint, so all 16 must be drawn; the level-1 pages are then covered.
		Assert.Equal(16, atlas.PagesDrawn);
	}

	[Fact]
	public void Every_texel_over_the_mesh_carries_a_page_and_nothing_claims_the_identity()
	{
		(TintAtlas atlas, _) = Build();

		// Every texel centre over the island must be covered: a hole here is the fill showing
		// through as an axis-aligned, hard-edged patch of untinted ground.
		for (int y = 0; y < atlas.Height; y++)
		{
			for (int x = 0; x < atlas.Width; x++)
			{
				float u = (x + 0.5f) / atlas.Width;
				float v = (y + 0.5f) / atlas.Height;
				atlas.Sample(u, v, out bool covered);
				Assert.True(covered, $"texel ({x},{y}) of {atlas.Width}x{atlas.Height} has no page");
			}
		}
	}

	[Fact]
	public void The_fill_is_the_exact_identity_which_8_bit_unorm_cannot_encode()
	{
		// What the shipped decode does to the encoded neutral: UncompressTintColor is
		// GammaToLinear(YCCtoRGB(ycc) * 2) and YCCtoRGB of a texel whose green is 128/255 gives
		// 0.50196 per channel, so the multiplier is pow(2 * 0.50196, 2.2) = 1.00867, not 1. The
		// atlas therefore marks "no page" in alpha and the shader uses 1 there.
		double encoded = 128.0 / 255.0;
		double neutral = Math.Pow(2.0 * encoded, 2.2);
		Assert.InRange(neutral, 1.008, 1.009);

		// Outside the mesh nothing was drawn, so the coverage bit is the only correct identity.
		Source source = new();
		source.Add($"{PageFolder}tintmaps/0/0x0.dds", Page(128, 128, 128));
		GameIsland island = GameIsland.Open(source, "data/test/test.a7m");
		TerrainMesh mesh = Mesh();
		mesh.Max = new(16f, 0f, 16f);   // one level-0 page's worth of ground only
		TintAtlas atlas = TintAtlas.Build(island, source, mesh, maxTextureEdge: 16384)!;
		atlas.Sample(0.05f, 0.05f, out bool inside);
		atlas.Sample(0.95f, 0.95f, out bool outside);
		Assert.True(inside);
		Assert.False(outside);
	}
}
