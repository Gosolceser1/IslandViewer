using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using IslandEditor.Formats.Archive;

namespace DdsAudit;

// Enumerates every .dds the game ships, reads its header through the editor's own index/reader,
// and reports the real format mix. This is the data the texture loader has to support; nothing
// here is a guess about which formats Anno uses.
internal static class Program
{
	private static readonly Dictionary<uint, string> Dxgi = new()
	{
		[0] = "UNKNOWN",
		[2] = "R32G32B32A32_FLOAT",
		[10] = "R16G16B16A16_FLOAT",
		[11] = "R16G16B16A16_UNORM",
		[16] = "R32G32_FLOAT",
		[28] = "R8G8B8A8_UNORM",
		[29] = "R8G8B8A8_UNORM_SRGB",
		[31] = "R8G8B8A8_SNORM",
		[49] = "R8G8_UNORM",
		[54] = "R16_FLOAT",
		[61] = "R8_UNORM",
		[65] = "A8_UNORM",
		[71] = "BC1_UNORM",
		[72] = "BC1_UNORM_SRGB",
		[74] = "BC2_UNORM",
		[75] = "BC2_UNORM_SRGB",
		[77] = "BC3_UNORM",
		[78] = "BC3_UNORM_SRGB",
		[80] = "BC4_UNORM",
		[83] = "BC5_UNORM",
		[87] = "B8G8R8A8_UNORM",
		[88] = "B8G8R8X8_UNORM",
		[91] = "B8G8R8A8_UNORM_SRGB",
		[95] = "BC6H_UF16",
		[96] = "BC6H_SF16",
		[98] = "BC7_UNORM",
		[99] = "BC7_UNORM_SRGB",
	};

	private static int Main(string[] args)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		if (args.Length < 1)
		{
			Console.WriteLine("usage: DdsAudit <gameFolder> [--out report.md] [--csv report.csv]");
			return 2;
		}
		string gameFolder = Path.GetFullPath(args[0]);
		string maindata;
		try
		{
			maindata = MaindataFolder(gameFolder);
		}
		catch (DirectoryNotFoundException ex)
		{
			Console.Error.WriteLine("error: " + ex.Message);
			return 2;
		}
		string? outPath = null;
		string? csvPath = null;
		string? listFormat = null;
		bool odd = false;
		for (int i = 1; i < args.Length; i++)
		{
			if (args[i] == "--out" && i + 1 < args.Length) { outPath = args[++i]; }
			else if (args[i] == "--csv" && i + 1 < args.Length) { csvPath = args[++i]; }
			else if (args[i] == "--odd") { odd = true; }
			else if (args[i] == "--list-format" && i + 1 < args.Length) { listFormat = args[++i]; }
		}

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		Console.WriteLine($"file.db v{database.Version}: {database.Files.Count:N0} live files, {database.Archives.Count} archives");

		Dictionary<string, FormatStat> stats = new(StringComparer.OrdinalIgnoreCase);
		List<string> failures = new();
		byte[] header = new byte[160];
		long total = 0;
		long bytes = 0;

		using (RdaFileSystemReader reader = index.OpenReader())
		{
			foreach (RdaFileSystemEntry entry in index.Files)
			{
				if (!entry.Path.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				total++;
				bytes += entry.Entry.Size;
				int read;
				try
				{
					read = reader.ReadPrefix(entry, header);
				}
				catch (Exception ex) when (ex is IOException || ex is InvalidDataException)
				{
					failures.Add($"{entry.Path}: {ex.GetType().Name}: {ex.Message}");
					continue;
				}
				if (read < 128)
				{
					failures.Add($"{entry.Path}: short header ({read} bytes)");
					continue;
				}
				DdsHeader info = Parse(header, read);
				if (odd && (info.Format.StartsWith("q") || info.Format.StartsWith("t") || info.Format.Contains('#')))
				{
					Console.WriteLine($"ODD {info.Format,-12} {info.Width}x{info.Height} mips={info.Mips} {entry.Path}");
					Console.WriteLine("    " + Convert.ToHexString(header, 0, 128));
				}
				string key = info.Format + (info.Mips > 1 ? " +mips" : " +1 mip");
				if (listFormat != null && info.Format.Contains(listFormat, StringComparison.OrdinalIgnoreCase))
				{
					Console.WriteLine($"LIST {info.Format,-20} {info.Width}x{info.Height} mips={info.Mips} {entry.Path}");
				}
				if (!stats.TryGetValue(key, out FormatStat? stat))
				{
					stat = new FormatStat(key);
					stats[key] = stat;
				}
				stat.Add(info, entry.Entry.Size);
			}
		}

		Console.WriteLine($".dds files: {total:N0}, {bytes:N0} bytes, {failures.Count} unreadable");
		foreach (FormatStat stat in stats.Values.OrderByDescending(s => s.Count))
		{
			Console.WriteLine($"  {stat.Key,-28} {stat.Count,7:N0}  {stat.Bytes,14:N0} B  {stat.WidthMin}..{stat.WidthMax}  {stat.HeightMin}..{stat.HeightMax}");
		}

		if (outPath != null)
		{
			File.WriteAllText(outPath, Report(gameFolder, database, total, bytes, stats, failures), Encoding.UTF8);
			Console.WriteLine("written: " + outPath);
		}
		if (csvPath != null)
		{
			StringBuilder csv = new StringBuilder("format,count,bytes,widthMin,widthMax,heightMin,heightMax,mipsMin,mipsMax\n");
			foreach (FormatStat stat in stats.Values.OrderByDescending(s => s.Count))
			{
				csv.AppendLine($"{stat.Key},{stat.Count},{stat.Bytes},{stat.WidthMin},{stat.WidthMax},{stat.HeightMin},{stat.HeightMax},{stat.MipsMin},{stat.MipsMax}");
			}
			File.WriteAllText(csvPath, csv.ToString(), Encoding.UTF8);
			Console.WriteLine("written: " + csvPath);
		}
		return 0;
	}

	// Resolves <gameFolder>\maindata explicitly. The old code silently retried with the game folder
	// itself, so a mistyped path opened whatever file.db happened to sit there, or none. Both
	// candidates are named in the error, and the fallback is printed instead of being taken quietly.
	private static string MaindataFolder(string gameFolder)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (Directory.Exists(maindata))
		{
			return maindata;
		}
		string flat = Path.Combine(gameFolder, "file.db");
		if (File.Exists(flat))
		{
			Console.Error.WriteLine($"note: no maindata subfolder under '{gameFolder}'; using the folder itself as maindata");
			return gameFolder;
		}
		throw new DirectoryNotFoundException($"no maindata under '{gameFolder}': neither '{maindata}' nor '{flat}' exists");
	}

	private static DdsHeader Parse(byte[] b, int read)
	{
		if (b[0] != 'D' || b[1] != 'D' || b[2] != 'S' || b[3] != ' ')
		{
			return new DdsHeader("not DDS", 0, 0, 0, 0);
		}
		int height = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(12));
		int width = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(16));
		int mips = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(28));
		if (mips <= 0) { mips = 1; }
		uint fourCc = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(84));
		string four = Encoding.ASCII.GetString(b, 84, 4);
		string format;
		if (fourCc == 0x30315844u && read >= 128 + 20) // "DX10"
		{
			uint dxgi = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(128));
			format = Dxgi.TryGetValue(dxgi, out string? name) ? $"DX10 {name}" : $"DX10 #{dxgi}";
		}
		else if (fourCc != 0)
		{
			format = four.TrimEnd('\0');
		}
		else
		{
			uint bitCount = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(88));
			format = $"uncompressed {bitCount} bpp";
		}
		return new DdsHeader(format, width, height, mips, 0);
	}

	private static string Report(string gameFolder, GameFileDatabase database, long total, long bytes, Dictionary<string, FormatStat> stats, List<string> failures)
	{
		StringBuilder sb = new();
		sb.AppendLine("# DDS formats actually shipped");
		sb.AppendLine();
		sb.AppendLine($"Game: `{gameFolder}`");
		sb.AppendLine();
		sb.AppendLine($"Index: file.db v{database.Version}, {database.Files.Count:N0} live files, {database.Archives.Count} archives.");
		sb.AppendLine();
		sb.AppendLine($"`.dds` files: **{total:N0}**, **{bytes:N0} bytes**. Unreadable: **{failures.Count}**.");
		sb.AppendLine();
		sb.AppendLine("| format | files | bytes | width | height | mips |");
		sb.AppendLine("|---|---:|---:|---|---|---|");
		foreach (FormatStat stat in stats.Values.OrderByDescending(s => s.Count))
		{
			string mips = stat.MipsMin == stat.MipsMax ? stat.MipsMin.ToString(CultureInfo.InvariantCulture) : $"{stat.MipsMin}..{stat.MipsMax}";
			sb.AppendLine($"| {stat.Key} | {stat.Count:N0} | {stat.Bytes:N0} | {stat.WidthMin}..{stat.WidthMax} | {stat.HeightMin}..{stat.HeightMax} | {mips} |");
		}
		if (failures.Count > 0)
		{
			sb.AppendLine();
			sb.AppendLine("## Unreadable");
			sb.AppendLine();
			foreach (string failure in failures.Take(50))
			{
				sb.AppendLine("- " + failure);
			}
		}
		return sb.ToString();
	}

	private sealed record DdsHeader(string Format, int Width, int Height, int Mips, int Depth);

	private sealed class FormatStat(string key)
	{
		public string Key { get; } = key;
		public long Count { get; private set; }
		public long Bytes { get; private set; }
		public int WidthMin { get; private set; } = int.MaxValue;
		public int WidthMax { get; private set; }
		public int HeightMin { get; private set; } = int.MaxValue;
		public int HeightMax { get; private set; }
		public int MipsMin { get; private set; } = int.MaxValue;
		public int MipsMax { get; private set; }

		public void Add(DdsHeader header, long size)
		{
			Count++;
			Bytes += size;
			WidthMin = Math.Min(WidthMin, header.Width);
			WidthMax = Math.Max(WidthMax, header.Width);
			HeightMin = Math.Min(HeightMin, header.Height);
			HeightMax = Math.Max(HeightMax, header.Height);
			MipsMin = Math.Min(MipsMin, header.Mips);
			MipsMax = Math.Max(MipsMax, header.Mips);
		}
	}
}
