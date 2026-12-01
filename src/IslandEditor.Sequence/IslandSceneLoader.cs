using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Core.Models;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Builds the CPU-side <see cref="IslandScene"/> from the same documents the bake reads. Every value
/// is taken from the island's own <c>rd3d.data</c> / <c>gamedata.data</c>, from the material set the
/// island names (or the profile fallback), or from the live index; no island, material, page
/// coordinate or ambient is known in advance. A field the document does not carry stays NOT FOUND
/// (<c>null</c>), it is never replaced by a default.
/// </summary>
public static class IslandSceneLoader
{
	/// <summary>Byte width of one <c>PropGrid/Instances/None/Index</c> cell: the shipped attribute is an Int32 per instance.</summary>
	private const int PropIndexSize = 4;

	/// <summary>Loads an island from the installed archives.</summary>
	public static IslandScene Load(GameInstall install, RdaFileSystem index, RdaFileSystemReader reader, string islandPath)
	{
		return Load(install.Profile, new ArchiveGameDataSource(index, reader), islandPath);
	}

	/// <summary>
	/// Loads an island from any source. The profile supplies only the game's path conventions and
	/// the FileDB format; every island value still comes from the island's own documents.
	/// </summary>
	/// <summary>
	/// Reads only an island's shipped water payload (<c>rd3d.data</c> + <c>gamedata.data</c>):
	/// WaterInfos, WaterFlow and the spline data. Used by the session WaterInfos/Flow composite for
	/// every island a .a7tinfo places, without building terrain, materials or props.
	/// </summary>
	public static IslandWater ReadWater(IGameDataSource source, GameProfile profile, string islandPath)
	{
		string rd3dPath = islandPath + "|rd3d.data";
		string gamedataPath = islandPath + "|gamedata.data";
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(rd3dPath), profile.FileDb, rd3dPath);
		FileDbDocument gamedata = FileDbDocument.Read(source.Read(gamedataPath), profile.FileDb, gamedataPath);
		return IslandWater.Read(rd3d, GameDataTree.Read(gamedata, profile.FileDb));
	}

	public static IslandScene Load(GameProfile profile, IGameDataSource source, string islandPath)
	{
		GamePathTable paths = profile.Paths;
		GameIsland island = GameIsland.Open(source, islandPath);
		FileDbDocument rd3d = ReadDocument(source, islandPath + "|rd3d.data", profile.FileDb);
		FileDbDocument gamedata = ReadDocument(source, islandPath + "|gamedata.data", profile.FileDb);

		IslandSceneHeader header = ReadHeader(rd3d);
		TerrainMaterialMap materialMap = ReadMaterialMap(rd3d, header);
		IslandTintPageSet tintPages = ReadTintPages(source, rd3d, island.PageFolder);
		IslandPageSet heightPages = new(
			FlagPages(rd3d, "Terrain/AllNormalMapLevels/Levels/None/Flags"),
			island.Heights);
		IslandPageSet meshPages = new(
			MeshPages(rd3d, header.NodesPerMeshCluster ?? 0),
			island.Meshes);
		(List<string> propFiles, List<IslandPropInstance> propInstances) = ReadPropGrid(rd3d);
		IslandMaterialSet materialSet = ReadMaterialSet(source, profile, header);
		IslandAmbient ambient = ReadAmbient(source, paths, gamedata);
		IslandVegetationPropSet vegetation = ReadVegetation(source, paths, gamedata);
		(List<string> propResources, List<string> propUnresolved) = ReadPropResources(source, profile, propFiles);
		IslandMapImages mapImages = ReadMapImages(source, island.PageFolder);
		Console.WriteLine($"mapimages  {mapImages.ResolvedCount}/{IslandPreviewAssets.Preference.Length} resolved: {IslandPreviewAssets.ActiveMapImagePng} {mapImages.ActiveMapPng ?? "NOT FOUND"}  {IslandPreviewAssets.GameMapImageDds} {mapImages.GameMapDds ?? "NOT FOUND"}  {IslandPreviewAssets.MapImageDds} {mapImages.MapDds ?? "NOT FOUND"}  {IslandPreviewAssets.MapImagePngPattern} {mapImages.MapPng ?? "NOT FOUND"}");
		// The editor level definition (.a7me) is the one shipped family inside an island folder the
		// viewer did not read. It is read and cross-checked against the rd3d header here, beside the
		// map images, so the family is accounted for on every island; nothing in the render path
		// consumes it (EditorLevel records why the engine does not either).
		EditorLevelFile.Report(profile, source, islandPath, header, Int(rd3d, "Terrain/Levels/None/NodeSizeWS"));
		// The island's own water payload: the two rd3d grids, the two gamedata bit grids, the placed
		// Bezier water splines (river/lake/coastline) and any object that names a waterfall. Read
		// here so the scene carries it; the pass that draws it is a renderer concern.
		GameDataTree gameData = GameDataTree.Read(gamedata, profile.FileDb);
		IslandWater water = IslandWater.Read(rd3d, gameData);

		return new IslandScene(
			islandPath,
			island.Name,
			island.PageFolder,
			header,
			materialMap,
			tintPages,
			heightPages,
			meshPages,
			propFiles,
			propInstances,
			materialSet,
			ambient,
			vegetation,
			gameData,
			propResources,
			propUnresolved,
			mapImages,
			water);
	}

	/// <summary>
	/// Reads the island's map-image files: <c>activemapimage.png</c>, <c>gamemapimage_0.dds</c>,
	/// <c>mapimage_0.dds</c> and the <c>mapimage*.png</c> fallback (the shipped names are
	/// <c>IslandPreviewAssets</c>). They are UI/map assets, not terrain pages; the 3D frame does not
	/// sample them, but the reader accounts for every file the island ships instead of silently
	/// ignoring three of them.
	/// </summary>
	private static IslandMapImages ReadMapImages(IGameDataSource source, string pageFolder)
	{
		string? Find(string name)
		{
			string path = pageFolder + name;
			return source.TryFind(path, out _) ? path : null;
		}

		// The four shipped names are the Core.Models IslandPreviewAssets declarations; the wildcard
		// stem is taken from its pattern so the fallback cannot drift from the declared name.
		string pngPrefix = IslandPreviewAssets.MapImagePngPattern[..IslandPreviewAssets.MapImagePngPattern.IndexOf('*')];
		string? mapPng = null;
		foreach (string path in source.Paths)
		{
			if (!path.StartsWith(pageFolder, StringComparison.OrdinalIgnoreCase)
				|| !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			string file = path[pageFolder.Length..];
			if (file.StartsWith(pngPrefix, StringComparison.OrdinalIgnoreCase) && source.TryFind(path, out _))
			{
				mapPng = path;
				break;
			}
		}
		return new IslandMapImages(
			Find(IslandPreviewAssets.ActiveMapImagePng),
			Find(IslandPreviewAssets.GameMapImageDds),
			Find(IslandPreviewAssets.MapImageDds),
			mapPng);
	}

	/// <summary>
	/// The two documents terrain shading needs — the packed material map and the resolved material
	/// set — without loading pages, props or vegetation. Same readers as <see cref="Load"/>, so the
	/// values cannot diverge from the full scene. <c>UnitScale</c> is the world size of one terrain
	/// texel, i.e. the divisor that turns a world position into a material-map coordinate.
	/// </summary>
	public static (TerrainMaterialMap Map, IslandMaterialSet Set, float UnitScale, int GridWidth, int GridHeight) LoadTerrainMaterials(GameProfile profile, IGameDataSource source, string islandPath)
	{
		FileDbDocument rd3d = ReadDocument(source, islandPath + "|rd3d.data", profile.FileDb);
		IslandSceneHeader header = ReadHeader(rd3d);
		return (
			ReadMaterialMap(rd3d, header),
			ReadMaterialSet(source, profile, header),
			OrNeutral(header.UnitScale, "Terrain/UnitScale"),
			OrNeutral(header.GridWidth, "Terrain/GridWidth"),
			OrNeutral(header.GridHeight, "Terrain/GridHeight"));
	}

	/// <summary>
	/// The typed <c>rd3d.data</c> terrain header (B1). Every member is nullable: <c>null</c> means the
	/// shipped document does not carry that field (NOT FOUND), never a substituted default. The field
	/// names and offsets are the ones the shipped schema declares, not editor guesses.
	/// <para>Public so <see cref="IslandGeometryAudit"/> reads the header through this same reader
	/// instead of parsing the document a second time.</para>
	/// </summary>
	public static IslandSceneHeader ReadHeader(FileDbDocument document)
	{
		return new IslandSceneHeader(
			Int(document, "Terrain/GridWidth"),
			Int(document, "Terrain/GridHeight"),
			Int(document, "Terrain/MaterialMapWidth"),
			Int(document, "Terrain/MaterialMapHeight"),
			Int(document, "Terrain/MaterialIDBlockSize"),
			Int(document, "Terrain/TintMapWidth"),
			Int(document, "Terrain/TintMapHeight"),
			Int(document, "Terrain/TintPageSize"),
			Int(document, "Terrain/NodeSize"),
			Int(document, "Terrain/PageSize"),
			Int(document, "Terrain/MinMeshLevel"),
			Int(document, "Terrain/NodesPerMeshCluster"),
			Single(document, "Terrain/UnitScale"),
			Bool(document, "Terrain/UsingSplitImageHeightMaps"),
			Int(document, "Terrain/HeightPageBorderTexels"),
			Text(document, "Terrain/MaterialSetFileName"));
	}

	/// <summary>Shipped <c>Terrain/MaterialIDBlockSize</c>, or the engine's own default when absent.</summary>
	private static int MaterialIdBlockSizeOrEngineDefault(int? shipped)
	{
		// ReadRd3dHeader 0x141c72ad3 mov r9d,4; the size check at 0x141dd7854 divides by it.
		const int EngineDefault = 4;
		if (shipped is { } size)
		{
			return size;
		}
		Console.WriteLine($"RenderOmission  material map Terrain/MaterialIDBlockSize: absent, engine default {EngineDefault} (0x141c72ad3)");
		return EngineDefault;
	}

	/// <summary>
	/// <c>Terrain/NumMaterialCoverageLevels</c>: a shipped byte in the Anno 117 header (schema field
	/// the 117 exe registers at header offset +0x40, 0x1422f565f). Returns 0 when the document does
	/// not carry the field (the Anno 1800 layout), never a substituted level count.
	/// </summary>
	private static int CoverageLevels(FileDbDocument document)
	{
		byte[] bytes = Content(document, "Terrain/NumMaterialCoverageLevels");
		return bytes.Length switch
		{
			0 => 0,
			1 => bytes[0],
			4 => BinaryPrimitives.ReadInt32LittleEndian(bytes),
			_ => throw new InvalidDataException($"Terrain/NumMaterialCoverageLevels: {bytes.Length} B is not a 1- or 4-byte integer"),
		};
	}

	/// <summary>
	/// Packs the two raster attributes into the same layout the bake uses: one u32 per ID block
	/// (six 5-bit ids) and one u32 per material-map texel (six 5-bit alphas). A byte length that is
	/// not a whole number of 32-bit cells is a read failure, not a missing value.
	/// <para>
	/// The two arrays are sized by the <b>stored</b> grid, which is not always the header grid.
	/// Measured on every shipped island of both games:
	/// <list type="bullet">
	/// <item>Anno 1800 (301/301): no <c>NumMaterialCoverageLevels</c> field; ids =
	/// <c>ceil(W/B)*ceil(H/B)</c> u32 and alphas = <c>W*H</c> u32 at the header's
	/// <c>MaterialMapWidth/Height</c>.</item>
	/// <item>Anno 117 (145/145): <c>NumMaterialCoverageLevels</c> is 4 on 144 islands and 3 on one
	/// (<c>celtic_island_deco_08</c>, whose payload then matches <c>W>>2</c>, not <c>W>>3</c>); the
	/// stored grid is <c>header >> (levels - 1)</c> with the element types and
	/// <c>MaterialIDBlockSize</c> unchanged. A fixed /8 and a "byte alphas, block 4" reading each
	/// fail on that one island, so the level count is what the data follows.</item>
	/// </list>
	/// <c>UsingSplitImageHeightMaps</c> is 1 on both games and does not explain the difference.
	/// A payload that matches neither grid keeps the header grid, so the access guard in
	/// <see cref="TerrainMaterialMap.GetMaterialIdBlockIndex"/> still reports the mismatch.
	/// </para>
	/// </summary>
	private static TerrainMaterialMap ReadMaterialMap(FileDbDocument document, IslandSceneHeader header)
	{
		int headerWidth = OrNeutral(header.MaterialMapWidth, "Terrain/MaterialMapWidth");
		int headerHeight = OrNeutral(header.MaterialMapHeight, "Terrain/MaterialMapHeight");
		int blockSize = MaterialIdBlockSizeOrEngineDefault(header.MaterialIDBlockSize);
		int levels = CoverageLevels(document);
		int shift = levels > 1 ? levels - 1 : 0;
		uint[] ids = UInt32s(Content(document, "Terrain/MaterialIDs2"), "Terrain/MaterialIDs2");
		uint[] alphas = UInt32s(Content(document, "Terrain/MaterialAlphas2"), "Terrain/MaterialAlphas2");

		// The two candidate grids, each with the word count its payload must have. The stored grid is
		// the header shifted by the shipped coverage level count; the header grid is the 1800 layout.
		int storedWidth = headerWidth >> shift;
		int storedHeight = headerHeight >> shift;
		long storedIds = blockSize > 0 ? (long)((storedWidth + blockSize - 1) / blockSize) * ((storedHeight + blockSize - 1) / blockSize) : -1;
		long storedAlphas = (long)storedWidth * storedHeight;
		long headerIds = blockSize > 0 ? (long)((headerWidth + blockSize - 1) / blockSize) * ((headerHeight + blockSize - 1) / blockSize) : -1;
		long headerAlphas = (long)headerWidth * headerHeight;

		bool arraysAbsent = ids.Length == 0 && alphas.Length == 0;
		bool matchesStored = ids.Length == storedIds && alphas.Length == storedAlphas;
		bool matchesHeader = ids.Length == headerIds && alphas.Length == headerAlphas;
		string rule;
		if (arraysAbsent)
		{
			rule = "no payload shipped";
		}
		else if (matchesStored)
		{
			rule = shift > 0
				? $"stored = header >> {shift} (NumMaterialCoverageLevels {levels})"
				: levels > 0
					? $"stored = header (NumMaterialCoverageLevels {levels} declares a single level)"
					: "stored = header (NumMaterialCoverageLevels absent, the 1800 layout)";
		}
		else if (matchesHeader)
		{
			// The header grid is what the payload holds even though the level count suggests otherwise.
			// Use it rather than cropping, and say the level count does not describe this island.
			storedWidth = headerWidth;
			storedHeight = headerHeight;
			rule = "stored = header (the payload matches the header grid, not the coverage level)";
			Console.WriteLine($"RenderOmission  material map Terrain/NumMaterialCoverageLevels {levels}: the arrays match the header grid {headerWidth}x{headerHeight}, not the {headerWidth >> shift}x{headerHeight >> shift} the level count implies; the header grid is used");
		}
		else
		{
			// Neither grid fits. Keep the header grid so TerrainMaterialMap's guard still throws with
			// the real counts; do not crop, pad or resample the shipped arrays.
			Console.WriteLine($"NOT FOUND  material map Terrain/MaterialIDs2 {ids.Length:N0} word(s) / MaterialAlphas2 {alphas.Length:N0} word(s) fit neither the header grid {headerWidth}x{headerHeight} (expects {headerIds:N0} / {headerAlphas:N0}) nor the stored grid {storedWidth}x{storedHeight} under NumMaterialCoverageLevels {levels} (expects {storedIds:N0} / {storedAlphas:N0}); the header grid is kept so the access guard reports it");
			storedWidth = headerWidth;
			storedHeight = headerHeight;
			rule = "payload matches neither grid (NOT FOUND)";
		}

		Console.WriteLine($"material map  header {headerWidth}x{headerHeight} block {blockSize}  NumMaterialCoverageLevels {(levels > 0 ? levels.ToString(CultureInfo.InvariantCulture) : "absent")}  ->  stored {storedWidth}x{storedHeight} block {blockSize}  ids {ids.Length * 4L:N0} B / {ids.Length:N0} block(s)  alphas {alphas.Length * 4L:N0} B / {alphas.Length:N0} texel(s)  rule: {rule}; u32 ids at ceil(storedW/block) x ceil(storedH/block), u32 alphas at storedW x storedH");

		return new TerrainMaterialMap
		{
			Width = storedWidth,
			Height = storedHeight,
			MaterialIdBlockSize = blockSize,
			HeaderWidth = headerWidth,
			HeaderHeight = headerHeight,
			CoverageLevels = levels,
			PackedMaterialIds = ids,
			PackedMaterialAlphas = alphas,
		};
	}

	private static IslandTintPageSet ReadTintPages(IGameDataSource source, FileDbDocument document, string pageFolder)
	{
		TerrainPageKey[] declared = FlagPages(document, "Terrain/TintMapLevels/Levels/None/Flags").ToArray();
		List<IslandTintPage> pages = new();
		string prefix = pageFolder + "tintmaps/";
		foreach (string path in source.Paths)
		{
			if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
				|| !path.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			if (!TryParsePage(path[prefix.Length..], ".dds", out TerrainPageKey key)
				|| !source.TryFind(path, out GameSourceEntry entry))
			{
				continue;
			}
			pages.Add(new IslandTintPage(key, path, entry.Size, entry.Offset, entry.Archive));
		}
		return new IslandTintPageSet(declared, pages);
	}

	/// <summary>
	/// The island's <c>PropGrid</c>: the prop file list and the per-instance transform arrays.
	/// <c>internal</c> so <see cref="IslandScaleAudit"/> reads the grid through this same reader
	/// instead of parsing the document a second time.
	/// </summary>
	private static bool IsTrue(byte[] bytes) =>
		bytes.Length == 1 ? bytes[0] != 0 : string.Equals(Decode(bytes), "True", StringComparison.OrdinalIgnoreCase);

	internal static (List<string> Files, List<IslandPropInstance> Instances) ReadPropGrid(FileDbDocument document)
	{
		List<string> files = Contents(document, "PropGrid/FileNames/None")
			.Select(Decode)
			.Where(text => text != null)
			.Select(text => text!.Replace('\\', '/'))
			.ToList();
		// Per record, as the engine's element reader 0x141f366e0 does: a field an instance omits takes
		// that field's own default, so flat per-field lists would shift values onto other instances.
		List<IslandPropInstance> instances = new();
		int noIndex = 0, noPosition = 0, noRotation = 0, noScale = 0, noColor = 0;
		foreach (FileDbNode node in document.Nodes())
		{
			if (!string.Equals(node.Path, "PropGrid/Instances/None", StringComparison.Ordinal))
			{
				continue;
			}
			int index = node.Attribute("Index") is { } indexField && indexField.Content.Length == PropIndexSize
				? BinaryPrimitives.ReadInt32LittleEndian(indexField.Content)
				: -1; // 0x141f366f7
			noIndex += index == -1 ? 1 : 0;
			float[]? position = FieldFloats(node, "Position", 3);
			float[]? rotation = FieldFloats(node, "Rotation", 4);
			float[]? scale = FieldFloats(node, "Scale", 3);
			float[]? color = FieldFloats(node, "Color", 4);
			noPosition += position == null ? 1 : 0;
			noRotation += rotation == null ? 1 : 0;
			noScale += scale == null ? 1 : 0;
			noColor += color == null ? 1 : 0;
			instances.Add(new IslandPropInstance(
				index,
				position is null ? new Float3(0f, 0f, 0f) : new Float3(position[0], position[1], position[2]),
				rotation is null ? Quaternion.Identity : new Quaternion(rotation[0], rotation[1], rotation[2], rotation[3]),
				scale is null ? new Float3(0f, 0f, 0f) : new Float3(scale[0], scale[1], scale[2]),
				color is null ? Vector4.One : new Vector4(color[0], color[1], color[2], color[3]),
				node.Attribute("AdaptTerrainHeight") is { } flag && IsTrue(flag.Content.ToArray())));
		}
		if (noIndex + noPosition + noRotation + noScale + noColor > 0)
		{
			Console.WriteLine(
				$"RenderOmission  placement PropGrid engine defaults (0x141f366e0): {noIndex} instance(s) without Index (-1, not drawn), {noPosition} without Position (0,0,0), " +
				$"{noRotation} without Rotation (identity), {noScale} without Scale (0,0,0), {noColor} without Color (white)");
		}
		return (files, instances);
	}

	/// <summary>A field's little-endian floats, or null when the record omits it or it has another length.</summary>
	private static float[]? FieldFloats(FileDbNode node, string name, int count)
	{
		if (node.Attribute(name) is not { } field || field.Content.Length != count * sizeof(float))
		{
			return null;
		}
		ReadOnlySpan<byte> content = field.Content;
		float[] values = new float[count];
		for (int i = 0; i < count; i++)
		{
			values[i] = BinaryPrimitives.ReadSingleLittleEndian(content[(i * sizeof(float))..]);
		}
		return values;
	}

	/// <summary>
	/// Follows every resource a prop names. Every prop document is the engine's pseudo-XML in both
	/// installs (Anno 1800 <c>.prp</c>, Anno 117 <c>.cfg</c>) except the shipped <c>.brp</c>
	/// representation, which is a FileDB document; the container is decided per document by
	/// <see cref="ObjectConfigFormat.Detect"/> and never by the extension, and the decision is
	/// counted and printed (<see cref="PropDocumentCensus"/>). A pseudo-XML prop names its resources
	/// in its leaves (<c>MeshFileName</c>/<c>FileName</c> → a <c>.rdm</c>, plus textures); a FileDB
	/// document names them in its text attributes. A <c>.psd</c> resolves to its shipped
	/// <c>&lt;stem&gt;_N.dds</c> mip chain, exactly as a terrain material does. A <c>.rdm</c> is
	/// scanned for the texture paths its exporter embedded.
	/// </summary>
	private static (List<string> Files, List<string> Unresolved) ReadPropResources(IGameDataSource source, GameProfile profile, IEnumerable<string> propFiles)
	{
		List<string> files = new();
		List<string> unresolved = new();
		HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> scanned = new(StringComparer.OrdinalIgnoreCase);
		// Paths found only by scanning an .rdm's bytes (EmbeddedPaths): exporter metadata no prop or
		// material document names. They are kept apart from the documents' own references, because that
		// the engine loads mesh-embedded paths is not established (all-island loader run 2026-11-24:
		// 13,142 such paths, the unshipped ones mostly developer workspace paths).
		List<string> meshUnresolved = new();
		PropDocumentCensus census = new();
		// A prop document names every resource it uses as a leaf, and the same engine default texture
		// appears in hundreds of materials; the memo keeps one lookup per path.
		Dictionary<string, string?> resolvedPaths = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, string?> mipStems = new(StringComparer.OrdinalIgnoreCase);
		ResolveStats.Reset();

		void Add(string value, string? region, bool fromMesh = false)
		{
			value = value.Replace('\\', '/').Trim();
			if (!value.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
			{
				return;
			}
			if (value.EndsWith(".psd", StringComparison.OrdinalIgnoreCase))
			{
				if (AddMipChainResolved(source, value[..^4], region, files, seen, mipStems) == 0 && seen.Add(value))
				{
					(fromMesh ? meshUnresolved : unresolved).Add(value);
				}
				return;
			}
			string key = region + "|" + value;
			if (!resolvedPaths.TryGetValue(key, out string? resolved))
			{
				resolved = ResolvePath(source, value, region);
				// Anno 117 names the authoring .fbx; the cooked mesh is the same-stem sibling .rdm
				// (LodSibling, measured 481/481 over the shipped archive). Resolving it here keeps this
				// audit and the renderer on the same rule: the .fbx is not a missing reference when its
				// cooked sibling ships. Anno 1800 names .rdm and never enters this branch.
				if (resolved == null && value.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
				{
					string? sibling = LodSibling.Resolve(source, value);
					if (string.Equals(sibling, value, StringComparison.OrdinalIgnoreCase))
					{
						sibling = ResolvePath(source, value[..^4] + ".rdm", region);
					}
					resolved = sibling != null && !string.Equals(sibling, value, StringComparison.OrdinalIgnoreCase) ? sibling : null;
				}
				resolvedPaths[key] = resolved;
			}
			if (resolved != null)
			{
				if (seen.Add(resolved))
				{
					files.Add(resolved);
					if (resolved.EndsWith(".rdm", StringComparison.OrdinalIgnoreCase) && scanned.Add(resolved))
					{
						foreach (string embedded in EmbeddedPaths(source.Read(resolved)))
						{
							Add(embedded, region, fromMesh: true);
						}
					}
				}
				return;
			}
			if (value.EndsWith(".dds", StringComparison.OrdinalIgnoreCase) || IsImage(value))
			{
				if (AddMipChainResolved(source, value[..^4], region, files, seen, mipStems) == 0 && seen.Add(value))
				{
					(fromMesh ? meshUnresolved : unresolved).Add(value);
				}
				return;
			}
			if (seen.Add(value))
			{
				(fromMesh ? meshUnresolved : unresolved).Add(value);
			}
		}

		void AddFrom(string text, string? region)
		{
			foreach (Match match in Regex.Matches(text, ">([^<>]+)<", RegexOptions.CultureInvariant))
			{
				Add(match.Groups[1].Value, region);
			}
		}

		foreach (string prop in propFiles.Distinct(StringComparer.OrdinalIgnoreCase))
		{
			string path = prop;
			if (!source.TryFind(path, out _) && path.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
			{
				path = path[..^4] + ".brp";
			}
			if (!source.TryFind(path, out _))
			{
				continue;
			}

			string? region = RegionOf(path);
			List<string> descriptors = [path];
			if (path.EndsWith(".brp", StringComparison.OrdinalIgnoreCase))
			{
				// The PropGrid can name a shipped .brp distance representation even when the game
				// also ships the same-stem .prp display descriptor. The viewer prefers .prp; include
				// and walk it as an independent resource rather than losing its RDM/material references.
				string prp = path[..^4] + ".prp";
				if (source.TryFind(prp, out _) && seen.Add(prp))
				{
					files.Add(prp);
					descriptors.Add(prp);
				}
			}

			foreach (string descriptor in descriptors)
			{
				if (!scanned.Add(descriptor))
				{
					continue;
				}
				byte[] bytes = source.Read(descriptor);
				ObjectConfigContainer container = ObjectConfigFormat.Detect(bytes, out string containerReason);
				if (container == ObjectConfigContainer.XmlText)
				{
					// Both installs' prop descriptors: Anno 1800 <stem>.prp, Anno 117 <stem>.cfg. Every
					// resource the document names is a leaf value in the same pseudo-XML grammar.
					census.Xml(descriptor);
					AddFrom(ObjectConfigFormat.DecodeXmlText(bytes), region);
					continue;
				}
				if (container == ObjectConfigContainer.Unknown)
				{
					// Neither container: no decode is attempted, so nothing is invented from the bytes.
					census.Unknown(descriptor, containerReason);
					if (seen.Add(descriptor + "#undecoded"))
					{
						unresolved.Add(descriptor);
					}
					continue;
				}

				census.FileDb();
				FileDbDocument document;
				try
				{
					document = FileDbDocument.Read(bytes, profile.FileDb, descriptor);
				}
				catch (Exception ex)
				{
					// The bake that used to report this was removed with the package path, so the
					// failure is reported here: the descriptor counts as an unresolved reference (the
					// --dump-props gate counts these) and the reason is printed. No file is invented.
					census.Failed(descriptor, ex.Message);
					Console.WriteLine($"NOT FOUND  prop document {descriptor} did not decode as FileDB: {ex.GetType().Name}: {ex.Message}");
					if (seen.Add(descriptor + "#undecoded"))
					{
						unresolved.Add(descriptor);
					}
					continue;
				}
				foreach (FileDbNode node in document.Nodes())
				{
					foreach (FileDbAttribute attribute in node.Attributes)
					{
						string? value = Decode(attribute.Content.ToArray());
						if (value != null)
						{
							Add(value, region);
						}
					}
				}
			}
		}
		census.Report(files, unresolved);
		Console.WriteLine(ResolveStats.Report());
		if (meshUnresolved.Count > 0)
		{
			Console.WriteLine($"RenderOmission  props    {meshUnresolved.Count:N0} path(s) embedded in .rdm meshes do not ship "
				+ "(exporter metadata in the mesh bytes; no prop or material document names them, and that the engine "
				+ "loads mesh-embedded paths is not established): " + string.Join(", ", meshUnresolved.Take(3)));
		}
		return (files, unresolved);
	}

	private static bool IsImage(string path)
	{
		string extension = Path.GetExtension(path);
		return extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
			|| extension.Equals(".tga", StringComparison.OrdinalIgnoreCase)
			|| extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase)
			|| extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>Text paths a binary resource embeds, in ASCII or UTF-16LE.</summary>
	private static IEnumerable<string> EmbeddedPaths(byte[] bytes)
	{
		HashSet<string> paths = new(StringComparer.OrdinalIgnoreCase);
		foreach (string text in new[] { Encoding.ASCII.GetString(bytes), Encoding.Unicode.GetString(bytes) })
		{
			foreach (Match match in Regex.Matches(text, @"data/[A-Za-z0-9_./\\-]+", RegexOptions.CultureInvariant))
			{
				paths.Add(match.Value);
			}
		}
		return paths;
	}

	/// <summary>
	/// The content region a document lives in (<c>dlc01</c>, <c>eoy21</c>, …), or <c>null</c> when it
	/// sits directly under <c>data/graphics</c>. Authoring props use region-less paths; the shipped
	/// files carry the region prefix, so this is the first candidate to try.
	/// </summary>
	private static string? RegionOf(string path)
	{
		string[] parts = path.Split('/');
		if (parts.Length > 2 && parts[0].Equals("data", StringComparison.OrdinalIgnoreCase)
			&& (parts[2].Equals("graphics", StringComparison.OrdinalIgnoreCase)
				|| parts[2].Equals("config", StringComparison.OrdinalIgnoreCase)
				|| parts[2].Equals("shaders", StringComparison.OrdinalIgnoreCase)
				|| parts[2].Equals("sessions", StringComparison.OrdinalIgnoreCase)))
		{
			return parts[1];
		}
		return null;
	}

	/// <summary>Exact lookup of the named path in the engine index; nothing else.</summary>
	/// <remarks>
	/// Step 4 (2026-11-30): the former regional-prefix and suffix-match fallbacks were viewer rules. Measured on
	/// moderate_3rdparty06_01 (1800: exact 87, regional 0, suffix 0, missing 4) and celtic_island_3rdparty_trader_01
	/// (117: exact 30, regional 0, suffix 0, missing 47) neither ever fired, and no DLC mount / search-root table
	/// was found in Anno1800.exe, so both were removed. Misses are counted in <see cref="ResolveStats"/> and listed
	/// as unresolved by the caller.
	/// </remarks>
	private static string? ResolvePath(IGameDataSource source, string value, string? region)
	{
		_ = region;
		if (source.TryFind(value, out _))
		{
			ResolveStats.Exact++;
			IslandEditor.Core.Logging.Log.Trace("data", "resolve", "ok", value, caller: "IslandSceneLoader.ResolvePath");
			return value;
		}
		ResolveStats.Missing++;
		IslandEditor.Core.Logging.Log.Trace("data", "resolve", "MISS", value, detail: "not in the engine index (exact lookup)", caller: "IslandSceneLoader.ResolvePath");
		return null;
	}

	/// <summary>Counts of <see cref="ResolvePath"/> answers for the last scene.</summary>
	internal static class ResolveStats
	{
		public static int Exact, Missing;

		public static void Reset() => Exact = Missing = 0;

		public static string Report() =>
			$"path resolution (IslandSceneLoader.ResolvePath, exact engine-index lookup): found {Exact:N0}, missing {Missing:N0} (missing paths are listed as unresolved)";
	}

	private static int AddMipChainResolved(IGameDataSource source, string stem, string? region, List<string> files, HashSet<string> seen, Dictionary<string, string?>? cachedCandidates = null)
	{
		int count = AddMipChain(source, stem, files, seen);
		if (count > 0)
		{
			return count;
		}
		if (region != null)
		{
			string regional = "data/" + region + "/" + stem["data/".Length..];
			count = AddMipChain(source, regional, files, seen);
			if (count > 0)
			{
				return count;
			}
		}
		// A texture may ship under a different folder than the config names. The viewer's material
		// resolver (PropModels ResolveTexture) accepts only a *unique* basename, so the scene loader
		// applies the same rule; a basename with several shipped copies stays unresolved in both
		// places instead of the audit claiming a file the renderer does not bind.
		string fileName = Path.GetFileName(stem) + "_0.dds";
		string key = region + "|" + fileName;
		string? candidate;
		if (cachedCandidates != null && cachedCandidates.TryGetValue(key, out string? cached))
		{
			candidate = cached;
		}
		else
		{
			List<string> candidates = source.Paths
				.Where(path => string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase))
				.ToList();
			candidate = candidates.Count == 1 && source.TryFind(candidates[0], out _) ? candidates[0] : null;
			if (cachedCandidates != null)
			{
				cachedCandidates[key] = candidate;
			}
		}
		if (candidate != null)
		{
			count = AddMipChain(source, candidate[..^6], files, seen);
			if (count > 0)
			{
				return count;
			}
		}
		return 0;
	}

	private static int AddMipChain(IGameDataSource source, string stem, List<string> files, HashSet<string> seen)
	{
		int count = 0;
		for (int mip = 0; ; mip++)
		{
			string path = $"{stem}_{mip}.dds";
			// The next level past the last shipped one is expected to be absent: a probe, not a request (GameDataProbe).
			if (!source.Probe(path))
			{
				return count;
			}
			if (seen.Add(path))
			{
				files.Add(path);
			}
			count++;
		}
	}

	private static IslandMaterialSet ReadMaterialSet(IGameDataSource source, GameProfile profile, IslandSceneHeader header)
	{
		GamePathTable paths = profile.Paths;
		string? named = header.MaterialSetFileName?.Replace('\\', '/');
		string? name = named != null ? Path.GetFileName(named) : profile.DefaultMaterialSetName;
		string? file = named != null
			? (paths.IsGamePath(named) ? named : paths.GamePath(named))
			: (name == null ? null : paths.GamePath(paths.MaterialSetFile(name)));
		string sourceText = named != null ? "rd3d Terrain/MaterialSetFileName" : (name != null ? "engine default (0x1451f5710)" : "NOT FOUND");
		if (file == null || !source.TryFind(file, out _))
		{
			return new IslandMaterialSet(name, null, sourceText, Array.Empty<IslandMaterial>());
		}

		string text = Encoding.UTF8.GetString(source.Read(file));
		List<IslandMaterial> materials = new();
		// The level list of each texture comes from the archive index itself (one set, built once), not from a lookup per
		// <stem>_N.dds until one fails: the engine opens one level per quality (texture resolver 0x141ebca50), so a probe
		// past the last shipped level is the viewer's listing, not an engine request, and must not trace as a MISS.
		HashSet<string> index = new(source.Paths, StringComparer.OrdinalIgnoreCase);
		foreach (string block in Regex.Split(text, "<Material>").Skip(1))
		{
			string? idText = Leaf(block, "ID");
			if (idText == null || !int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
			{
				continue;
			}
			string? terrainFile = NullIfEmpty(Leaf(block, "FileName")?.Replace('\\', '/'));
			string? objectFile = NullIfEmpty(Leaf(block, "ObjectFileName")?.Replace('\\', '/'));
			string? groundType = NullIfEmpty(Leaf(block, "GroundType"));
			materials.Add(new IslandMaterial(id, terrainFile, objectFile, ReadTextures(source, index, terrainFile), groundType));
		}
		return new IslandMaterialSet(name, file, sourceText, materials);
	}

	/// <summary>
	/// Follows the four texture slots of one terrain material. The material document names a
	/// <c>.psd</c>; the shipped file is <c>&lt;stem&gt;_N.dds</c>, numbered from zero without gaps
	/// (B5). The chain stops at the first level the index does not hold.
	/// </summary>
	private static string? NullIfEmpty(string? value)
	{
		return string.IsNullOrWhiteSpace(value) ? null : value;
	}

	private static List<IslandTextureMipChain> ReadTextures(IGameDataSource source, HashSet<string> index, string? materialFile)
	{
		List<IslandTextureMipChain> textures = new();
		if (materialFile == null || !source.TryFind(materialFile, out _))
		{
			return textures;
		}

		// The four slots the shipped terrain-material document declares, verbatim
		// (docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md:233-236: DiffuseFileName, HeightFileName, SpecFileName,
		// NormalFileName). A material that sets fewer of them is not a miss.
		string text = Encoding.UTF8.GetString(source.Read(materialFile));
		foreach (string slot in new[] { "DiffuseFileName", "HeightFileName", "SpecFileName", "NormalFileName" })
		{
			string? sourcePath = Leaf(text, slot)?.Replace('\\', '/');
			if (string.IsNullOrEmpty(sourcePath))
			{
				// The material does not set this slot; not a miss.
				continue;
			}
			string stem = sourcePath[..^Path.GetExtension(sourcePath).Length];
			List<string> files = new();
			while (index.Contains($"{stem}_{files.Count}.dds"))
			{
				files.Add($"{stem}_{files.Count}.dds");
			}
			textures.Add(new IslandTextureMipChain(slot, sourcePath, files));
		}
		return textures;
	}

	private static IslandAmbient ReadAmbient(IGameDataSource source, GamePathTable paths, FileDbDocument gamedata)
	{
		string? name = Text(gamedata, "GameSessionManager/SessionSettings/GlobalAmbientName")
			?? Text(gamedata, "GlobalAmbientName");
		string? file = name == null ? null : AmbientDocumentIndex.LocalPath(source, paths, name);
		if (file != null && !source.TryFind(file, out _))
		{
			file = null;
		}
		// Parse the document the name resolved to, with the water pass's one reader, so the loaded
		// scene carries the <Water> block field for field instead of only the file path. A document
		// with no <Water> block yields a record whose fields are null, never a default.
		AmbientWater? water = file == null ? null : AmbientWater.Parse(name, file, Encoding.UTF8.GetString(source.Read(file)));
		return new IslandAmbient(name, file, water);
	}

	private static IslandVegetationPropSet ReadVegetation(IGameDataSource source, GamePathTable paths, FileDbDocument gamedata)
	{
		string? name = Text(gamedata, "GameSessionManager/SessionSettings/VegetationPropSetName")
			?? Text(gamedata, "VegetationPropSetName");
		string propSets = paths.GamePath(paths.PropSetsFile);
		if (!source.TryFind(propSets, out _))
		{
			return new IslandVegetationPropSet(name, null, false);
		}
		if (name == null)
		{
			return new IslandVegetationPropSet(null, propSets, false);
		}
		string text = Encoding.UTF8.GetString(source.Read(propSets));
		// The set's contents, read with CPropSet::Load's element order (0x141e03c50 / 0x141e03a00 /
		// 0x141e03950): the three sections, their radii and threshold pairs, and every <Prop>.
		return new IslandVegetationPropSet(name, propSets, PropSetLists(text, name), PropSetDocument.Parse(text, name));
	}

	/// <summary>
	/// True when <paramref name="name"/> is a shipped <c>&lt;PropSet&gt;</c> name. Membership, not a
	/// substring of the whole document: <c>text.Contains(name)</c> was true for a GroundType, a
	/// <c>.prp</c> filename, a comment, or a prefix of another set (Colony / Colony02 both ship).
	/// </summary>
	internal static bool PropSetLists(string text, string name) =>
		Regex.Matches(text, @"<PropSet>\s*<Name>([^<]+)</>", RegexOptions.CultureInvariant)
			.Any(match => string.Equals(match.Groups[1].Value.Trim(), name, StringComparison.Ordinal));

	/// <summary>Reads one page-set bitmap: <c>Flags</c> tag with width, height and a byte per page.</summary>
	private static HashSet<TerrainPageKey> FlagPages(FileDbDocument document, string path)
	{
		List<byte[]> maps = Contents(document, path + "/map");
		List<byte[]> widths = Contents(document, path + "/width");
		List<byte[]> heights = Contents(document, path + "/height");
		HashSet<TerrainPageKey> pages = new();
		for (int level = 0; level < maps.Count && level < widths.Count && level < heights.Count; level++)
		{
			int width = BinaryPrimitives.ReadInt32LittleEndian(widths[level]);
			int height = BinaryPrimitives.ReadInt32LittleEndian(heights[level]);
			if (width <= 0 || height <= 0)
			{
				continue;
			}
			byte[] map = maps[level];
			for (int i = 0; i < map.Length && i < width * height; i++)
			{
				if (map[i] != 0)
				{
					pages.Add(new TerrainPageKey(level, i % width, i / width));
				}
			}
		}
		return pages;
	}

	/// <summary>Derives the mesh page set from the per-node <c>HasMeshArray</c> bitmaps (B9).</summary>
	private static HashSet<TerrainPageKey> MeshPages(FileDbDocument document, int nodesPerCluster)
	{
		HashSet<TerrainPageKey> pages = new();
		if (nodesPerCluster <= 0)
		{
			return pages;
		}
		List<byte[]> bits = Contents(document, "Terrain/Levels/None/HasMeshArray/bits");
		List<byte[]> xs = Contents(document, "Terrain/Levels/None/HasMeshArray/x");
		List<byte[]> ys = Contents(document, "Terrain/Levels/None/HasMeshArray/y");
		for (int level = 0; level < bits.Count && level < xs.Count && level < ys.Count; level++)
		{
			int width = BinaryPrimitives.ReadInt32LittleEndian(xs[level]);
			int height = BinaryPrimitives.ReadInt32LittleEndian(ys[level]);
			if (width <= 0 || height <= 0)
			{
				continue;
			}
			byte[] map = bits[level];
			for (int node = 0; node < width * height && node < map.Length * 8; node++)
			{
				if (((map[node >> 3] >> (node & 7)) & 1) == 0)
				{
					continue;
				}
				pages.Add(new TerrainPageKey(level, (node % width) / nodesPerCluster, (node / width) / nodesPerCluster));
			}
		}
		return pages;
	}

	private static bool TryParsePage(string relative, string extension, out TerrainPageKey key)
	{
		key = default;
		string[] parts = relative.Split('/');
		if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int lod))
		{
			return false;
		}
		string name = parts[1];
		if (!name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		string[] xy = name[..^extension.Length].Split('x');
		if (xy.Length != 2
			|| !int.TryParse(xy[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
			|| !int.TryParse(xy[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y))
		{
			return false;
		}
		key = new TerrainPageKey(lod, x, y);
		return true;
	}

	private static FileDbDocument ReadDocument(IGameDataSource source, string path, GameFileDbFormat format)
	{
		if (!source.TryFind(path, out _))
		{
			throw new InvalidDataException($"not found: {path}");
		}
		return FileDbDocument.Read(source.Read(path), format, path);
	}

	/// <summary>
	/// A header field the document does not carry is NOT FOUND, never a silent zero: print it and
	/// use the neutral identity (0). A consumer that divides by it then fails visibly instead of
	/// rendering a plausible wrong frame.
	/// </summary>
	private static T OrNeutral<T>(T? value, string field) where T : struct
	{
		if (value is { } present)
		{
			return present;
		}
		T neutral = default;
		Console.WriteLine($"NOT FOUND  {field}: the island document does not carry it; neutral {neutral}");
		return neutral;
	}

	private static uint[] UInt32s(byte[] bytes, string path)
	{
		if (bytes.Length == 0)
		{
			return [];
		}
		if (bytes.Length % 4 != 0)
		{
			throw new InvalidDataException($"{path}: {bytes.Length:N0} B is not a whole number of 32-bit cells");
		}
		uint[] values = new uint[bytes.Length / 4];
		for (int i = 0; i < values.Length; i++)
		{
			values[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i * 4, 4));
		}
		return values;
	}

	private static List<byte[]> Contents(FileDbDocument document, string path)
	{
		return document.Attributes(path).Select(attribute => attribute.Content.ToArray()).ToList();
	}

	private static byte[] Content(FileDbDocument document, string path)
	{
		return Contents(document, path).FirstOrDefault() ?? [];
	}

	private static int? Int(FileDbDocument document, string path)
	{
		byte[] bytes = Content(document, path);
		return bytes.Length == 4 ? BinaryPrimitives.ReadInt32LittleEndian(bytes) : null;
	}

	private static float? Single(FileDbDocument document, string path)
	{
		byte[] bytes = Content(document, path);
		return bytes.Length == 4 ? BinaryPrimitives.ReadSingleLittleEndian(bytes) : null;
	}

	private static bool? Bool(FileDbDocument document, string path)
	{
		byte[] bytes = Content(document, path);
		return bytes.Length == 1 ? bytes[0] != 0 : null;
	}

	private static string? Text(FileDbDocument document, string path)
	{
		return Decode(Content(document, path));
	}

	/// <summary>Text in a FileDB document is UTF-16LE when every second byte is zero, else UTF-8.</summary>
	private static string? Decode(byte[] bytes)
	{
		if (bytes.Length >= 2 && bytes.Length % 2 == 0)
		{
			bool wide = true;
			for (int i = 1; i < bytes.Length; i += 2)
			{
				if (bytes[i] != 0)
				{
					wide = false;
					break;
				}
			}
			if (wide)
			{
				string text = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
				return text.Length == 0 ? null : text;
			}
		}
		string narrow = Encoding.UTF8.GetString(bytes).TrimEnd('\0');
		return narrow.Length == 0 ? null : narrow;
	}

	/// <summary>
	/// Value of a leaf in the game's XML dialect. Anno 1800 and most Anno 117 documents write the
	/// empty end tag (<c>&lt;Name&gt;value&lt;/&gt;</c>), but Anno 117 also ships the full end tag
	/// (<c>&lt;DiffuseFileName&gt;…&lt;/DiffuseFileName&gt;</c>, e.g. materials/beach_01/beach_01.xml,
	/// gravel_round_01, cliff_sharp_01/02, celtic_cliffs_05/06, cliff_blocky_03 — the 11 of
	/// celtic_materialset_02's 24 entries that used to read as "no diffuse"). Both forms name the
	/// same field, so both are accepted; no other fallback is added.
	/// </summary>
	private static string? Leaf(string text, string name)
	{
		Match match = Regex.Match(text, $"<{name}>([^<]*)</(?:{name})?>", RegexOptions.CultureInvariant);
		return match.Success ? match.Groups[1].Value.Trim() : null;
	}
}
