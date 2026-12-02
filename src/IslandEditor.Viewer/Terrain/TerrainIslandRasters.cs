using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800: the whole-island BC1 rasters the engine reads from <c>rd3d.data</c> next to the streamed pages, each a
/// <c>{width, height, map}</c> node of <c>width x height</c> blocks of 8 bytes (format 0x21 = BC1_UNORM in the page-set
/// descriptor, <c>sub_14f991d50</c> / <c>sub_14f9930f0</c>):
/// <list type="bullet">
/// <item><c>Terrain/TintsMap</c> - read by <c>rd3d::CTerrainIsland::SerializeBinary</c> (<c>sub_141dd6890</c>) into island
/// +0x1f8/+0x208 and uploaded whole by <c>sub_141ddac20</c> (blocks per row = TintMapWidth &gt;&gt; 2) as the island's tint
/// texture - the "color texture across the whole terrain" of <c>cTerrainTintTex</c> (constants.fxh:319). INFERRED: the
/// global-table writer that binds it as t12 is not traced.</item>
/// <item><c>Terrain/TintMapLevels/BaseTextureData</c> and <c>Terrain/AllNormalMapLevels/BaseTextureData</c> - read by the
/// page-set reader <c>sub_141dd0700</c> into set +0x90; the page lookup <c>sub_141dcfe00</c> falls back to the set's
/// +0xd0 texture (<c>sub_141dcf890</c>) when no page level serves a node. INFERRED: +0xd0 is built from +0x90.</item>
/// </list>
/// </summary>
public sealed class TerrainIslandRasters
{
	public sealed record Raster(string Path, int BlocksWide, int BlocksHigh, DdsImage Image, int DistinctBlocks, bool AllZero);

	public Raster? TintsMap { get; private init; }
	public Raster? TintBase { get; private init; }
	public Raster? NormalBase { get; private init; }

	public static TerrainIslandRasters Read(GameIsland island, IGameDataSource source, GameProfile profile)
	{
		string path = island.BundlePath + "|rd3d.data";
		if (!source.TryFind(path, out _))
		{
			Log.NotFound("NF-TERRAIN-RASTER", "terrain.rasters", $"terrain rasters: {path} is not in the archive");
			return new TerrainIslandRasters();
		}
		FileDbDocument document = FileDbDocument.Read(source.Read(path), profile.FileDb, path);
		TerrainIslandRasters rasters = new()
		{
			TintsMap = ReadRaster(document, "Terrain/TintsMap"),
			TintBase = ReadRaster(document, "Terrain/TintMapLevels/BaseTextureData"),
			NormalBase = ReadRaster(document, "Terrain/AllNormalMapLevels/BaseTextureData"),
		};
		foreach (Raster? raster in new[] { rasters.TintsMap, rasters.TintBase, rasters.NormalBase })
		{
			if (raster != null)
			{
				Console.WriteLine($"terrain  raster {raster.Path}: {raster.BlocksWide}x{raster.BlocksHigh} BC1 block(s) -> {raster.Image.Width}x{raster.Image.Height}, {raster.DistinctBlocks:N0} distinct block(s){(raster.AllZero ? ", every byte 0 (shipped empty)" : "")}, read in full");
			}
		}
		return rasters;
	}

	private static Raster? ReadRaster(FileDbDocument document, string node)
	{
		byte[]? width = document.Attributes(node + "/width").Select(attribute => attribute.Content.ToArray()).FirstOrDefault();
		byte[]? height = document.Attributes(node + "/height").Select(attribute => attribute.Content.ToArray()).FirstOrDefault();
		byte[]? map = document.Attributes(node + "/map").Select(attribute => attribute.Content.ToArray()).FirstOrDefault();
		if (width is not { Length: >= 4 } || height is not { Length: >= 4 } || map == null)
		{
			Log.NotFound("NF-TERRAIN-RASTER", "terrain.raster." + node, $"terrain raster {node}: the node or its width/height/map is absent in rd3d.data");
			return null;
		}
		int blocksWide = BitConverter.ToInt32(width, 0), blocksHigh = BitConverter.ToInt32(height, 0);
		if ((long)blocksWide * blocksHigh * 8 != map.Length)
		{
			Log.NotFound("NF-TERRAIN-RASTER", "terrain.raster." + node, $"terrain raster {node}: {blocksWide}x{blocksHigh} blocks x 8 B = {(long)blocksWide * blocksHigh * 8:N0} B, but map is {map.Length:N0} B; not decoded");
			return null;
		}
		DdsImage? image = DdsTexture.DecodeBc1Blocks(map, blocksWide, blocksHigh);
		if (image == null)
		{
			Log.NotFound("NF-TERRAIN-RASTER", "terrain.raster." + node, $"terrain raster {node}: the BC1 blocks did not decode");
			return null;
		}
		HashSet<ulong> distinct = [];
		bool allZero = true;
		for (int at = 0; at + 8 <= map.Length; at += 8)
		{
			ulong block = BitConverter.ToUInt64(map, at);
			distinct.Add(block);
			allZero &= block == 0;
		}
		return new Raster(node, blocksWide, blocksHigh, image, distinct.Count, allZero);
	}
}
