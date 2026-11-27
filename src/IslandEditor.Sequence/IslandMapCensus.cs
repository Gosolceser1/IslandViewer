using System.Globalization;
using System.Text;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Anno 1800: over every shipped island, whether the rd3d/gamedata sections the viewer does not consume carry
/// per-island content or one repeated value. For each raster (<c>Terrain/TintsMap</c>, <c>Terrain/SlushMap</c>,
/// <c>Terrain/ActiveMap</c>) it reads the raw attribute bytes and counts distinct texels, the texel stride being
/// the payload size over <c>width·height</c> as the document states them (nothing assumed). For gamedata it counts
/// distinct <c>SessionCameraManager/EditorSavedCameraStates</c> entries and the element totals of the other
/// unconsumed managers. Usage: <c>--map-census &lt;gameFolder&gt; &lt;csv&gt; [islandFilter]</c>.
/// </summary>
public static class IslandMapCensus
{
	private static readonly string[] Rasters = ["TintsMap", "SlushMap", "ActiveMap"];

	private static readonly string[] Managers = ["CameraSequenceManager", "AnimalManager", "SpawnAreaPoints", "RegrowManager", "SessionSoundManager"];

	public static int Run(string gameFolder, string outPath, string? islandFilter)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(gameFolder);
		ArchiveGameDataSource source = new(index, reader);
		List<string> islands = IslandContainers.Find(source)
			.Where(path => islandFilter == null || path.Contains(islandFilter, StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();

		StringBuilder csv = new();
		csv.Append("island");
		foreach (string raster in Rasters)
		{
			csv.Append($",{raster}_size,{raster}_stride,{raster}_distinct,{raster}_top");
		}
		csv.Append(",camera_slots,camera_distinct");
		foreach (string manager in Managers)
		{
			csv.Append(',').Append(manager).Append("_elements");
		}
		csv.AppendLine();

		Dictionary<string, int> varying = Rasters.ToDictionary(r => r, _ => 0), present = Rasters.ToDictionary(r => r, _ => 0);
		Dictionary<string, int> topValues = new(StringComparer.Ordinal);
		int cameraVarying = 0, failed = 0, done = 0;
		foreach (string island in islands)
		{
			try
			{
				FileDbDocument rd3d = FileDbDocument.Read(source.Read(island + "|rd3d.data"), install.Profile.FileDb, island + "|rd3d.data");
				csv.Append(island);
				foreach (string raster in Rasters)
				{
					(string size, int stride, int distinct, string top) = Raster(rd3d, raster);
					if (stride > 0)
					{
						present[raster]++;
						if (distinct > 1)
						{
							varying[raster]++;
						}
						string key = raster + " " + top;
						topValues[key] = topValues.GetValueOrDefault(key) + 1;
					}
					csv.Append($",{size},{stride},{distinct},{top}");
				}
				GameDataTree tree = GameDataTree.Read(
					FileDbDocument.Read(source.Read(island + "|gamedata.data"), install.Profile.FileDb, island + "|gamedata.data"), install.Profile.FileDb);
				XElement? root = tree.Xml?.Root;
				XElement? manager = root == null ? null : root.Name.LocalName == "GameSessionManager" ? root : root.Element("GameSessionManager");
				XElement[] slots = manager?.Element("SessionCameraManager")?.Element("EditorSavedCameraStates")?.Elements().ToArray() ?? [];
				int cameraDistinct = slots.Select(slot => slot.ToString(SaveOptions.DisableFormatting)).Distinct(StringComparer.Ordinal).Count();
				if (cameraDistinct > 1)
				{
					cameraVarying++;
				}
				csv.Append($",{slots.Length},{cameraDistinct}");
				foreach (string name in Managers)
				{
					csv.Append(',').Append(manager?.Element(name)?.Descendants().Count() ?? 0);
				}
				csv.AppendLine();
				done++;
			}
			catch (Exception ex)
			{
				failed++;
				Console.WriteLine($"FAIL  {island}: {ex.GetType().Name}: {ex.Message}");
			}
		}
		File.WriteAllText(outPath, csv.ToString());
		Console.WriteLine($"islands {islands.Count}  read {done}  failed {failed}  -> {outPath}");
		foreach (string raster in Rasters)
		{
			Console.WriteLine($"{raster,-10} present {present[raster]}/{done}, more than one distinct texel on {varying[raster]}");
		}
		Console.WriteLine($"EditorSavedCameraStates: slots differ from each other on {cameraVarying}/{done}");
		foreach ((string key, int count) in topValues.OrderByDescending(pair => pair.Value).Take(12))
		{
			Console.WriteLine($"  most common texel  {key}  on {count} island(s)");
		}
		return failed == 0 ? 0 : 1;
	}

	/// <summary>Raw payload of <c>Terrain/&lt;name&gt;</c>: size from its width/height (or x/y), the texel stride, distinct texels.</summary>
	private static (string Size, int Stride, int Distinct, string Top) Raster(FileDbDocument rd3d, string name)
	{
		string basePath = "Terrain/" + name + "/";
		FileDbAttribute[] found = rd3d.Attributes(basePath + "map").Concat(rd3d.Attributes(basePath + "bits")).Take(1).ToArray();
		int width = Int(rd3d, basePath + "width") ?? Int(rd3d, basePath + "x") ?? 0;
		int height = Int(rd3d, basePath + "height") ?? Int(rd3d, basePath + "y") ?? 0;
		if (found.Length == 0 || width <= 0 || height <= 0)
		{
			return ("NOT FOUND", 0, 0, "");
		}
		byte[] bytes = found[0].Content.ToArray();
		int texels = width * height;
		if (bytes.Length % texels != 0)
		{
			// Not a whole number of bytes per texel (a bit mask): count distinct bytes instead.
			return ($"{width}x{height}/{bytes.Length}B", -1, bytes.Distinct().Count(), "bytes");
		}
		int stride = bytes.Length / texels;
		Dictionary<string, int> counts = new(StringComparer.Ordinal);
		for (int i = 0; i < bytes.Length; i += stride)
		{
			string texel = Convert.ToHexString(bytes, i, stride);
			counts[texel] = counts.GetValueOrDefault(texel) + 1;
		}
		string top = counts.OrderByDescending(pair => pair.Value).First().Key;
		return ($"{width}x{height}", stride, counts.Count, top);
	}

	private static int? Int(FileDbDocument document, string path)
	{
		FileDbAttribute[] attributes = document.Attributes(path).Take(1).ToArray();
		if (attributes.Length == 0)
		{
			return null;
		}
		ReadOnlySpan<byte> content = attributes[0].Content;
		return content.Length >= 4 ? BitConverter.ToInt32(content) : content.Length == 2 ? BitConverter.ToInt16(content) : content.Length == 1 ? content[0] : null;
	}
}
