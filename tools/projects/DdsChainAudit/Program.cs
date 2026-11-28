using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using IslandEditor.Formats.Archive;

namespace DdsChainAudit;

// Measures the whole shipped .dds population *structurally*, not just by format name:
// for every file it computes the mip chain the header declares (levels x slices) from the
// format's own block/texel size and compares it with the bytes the archive entry actually holds.
// That is the only way to tell "mips are shipped" from "mips are declared but absent".
//
// Nothing here is a game value: block/texel sizes come from the DDS format the header names
// (BC1/BC4 = 8 B per 4x4 block, BC2/3/5/6H/7 = 16 B, uncompressed = dwRGBBitCount/8 per texel).
internal static class Program
{
	private static readonly Dictionary<uint, string> Dxgi = new()
	{
		[0] = "UNKNOWN", [2] = "R32G32B32A32_FLOAT", [3] = "R32G32B32A32_UINT",
		[6] = "R32G32B32_FLOAT", [7] = "R32G32B32_UINT", [10] = "R16G16B16A16_FLOAT",
		[12] = "R16G16B16A16_UINT", [16] = "R32G32_FLOAT", [17] = "R32G32_UINT",
		[20] = "D32_FLOAT_S8X24_UINT", [24] = "R10G10B10A2_UNORM", [26] = "R11G11B10_FLOAT",
		[28] = "R8G8B8A8_UNORM", [29] = "R8G8B8A8_UNORM_SRGB", [34] = "R16G16_FLOAT",
		[40] = "D32_FLOAT", [41] = "R32_FLOAT", [42] = "R32_UINT", [45] = "D24_UNORM_S8_UINT",
		[46] = "R24_UNORM_X8_TYPELESS", [49] = "R8G8_UNORM", [54] = "R16_FLOAT",
		[55] = "D16_UNORM", [56] = "R16_UNORM", [57] = "R16_UINT", [61] = "R8_UNORM",
		[65] = "A8_UNORM", [71] = "BC1_UNORM", [72] = "BC1_UNORM_SRGB", [74] = "BC2_UNORM",
		[75] = "BC2_UNORM_SRGB", [77] = "BC3_UNORM", [78] = "BC3_UNORM_SRGB",
		[80] = "BC4_UNORM", [83] = "BC5_UNORM", [85] = "B5G6R5_UNORM",
		[87] = "B8G8R8A8_UNORM", [88] = "B8G8R8X8_UNORM", [95] = "BC6H_UF16",
		[96] = "BC6H_SF16", [98] = "BC7_UNORM", [99] = "BC7_UNORM_SRGB",
	};

	private static readonly Dictionary<uint, string> D3dNumbers = new()
	{
		[28] = "D3DFMT_A8", [50] = "D3DFMT_L8", [51] = "D3DFMT_A8L8", [60] = "D3DFMT_V8U8",
		[64] = "D3DFMT_V16U16", [80] = "D3DFMT_D16", [81] = "D3DFMT_L16",
		[111] = "D3DFMT_R16F", [112] = "D3DFMT_G16R16F", [113] = "D3DFMT_A16B16G16R16F",
		[114] = "D3DFMT_R32F", [115] = "D3DFMT_G32R32F", [116] = "D3DFMT_A32B32G32R32F",
	};

	private static int Main(string[] args)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		if (args.Length < 2)
		{
			Console.WriteLine("usage: DdsChainAudit <gameFolder> <csvOut> [--filter <substring>] [--list <substring>]");
			return 2;
		}
		string gameFolder = Path.GetFullPath(args[0]);
		string csvPath = Path.GetFullPath(args[1]);
		string? filter = null;
		string? list = null;
		for (int i = 2; i < args.Length; i++)
		{
			if (args[i] == "--filter" && i + 1 < args.Length) { filter = args[++i]; }
			else if (args[i] == "--list" && i + 1 < args.Length) { list = args[++i]; }
		}
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		Console.WriteLine($"file.db v{database.Version}: {database.Files.Count:N0} live files, {database.Archives.Count} archives");

		Dictionary<string, long> byFormat = new(StringComparer.Ordinal);
		Dictionary<string, long> byStatus = new(StringComparer.Ordinal);
		Dictionary<string, long> bySlices = new(StringComparer.Ordinal);
		Dictionary<string, long> byMips = new(StringComparer.Ordinal);
		Dictionary<string, long> byFormatStatus = new(StringComparer.Ordinal);
		List<string> anomalies = new();
		long total = 0, bytes = 0, failures = 0;
		byte[] header = new byte[160];

		StringBuilder csv = new("path,format,dxgi,kind,w,h,mips,slicesText,depth,cube,volume,fileBytes,headerBytes,mip0Bytes,chainBytes,status\n");

		using (RdaFileSystemReader reader = index.OpenReader())
		{
			foreach (RdaFileSystemEntry entry in index.Files)
			{
				if (!entry.Path.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				if (filter != null && !entry.Path.Contains(filter, StringComparison.OrdinalIgnoreCase))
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
					failures++;
					continue;
				}
				if (read < 128)
				{
					failures++;
					continue;
				}
				Row row = Measure(header, read, entry.Entry.Size, entry.Path);
				byFormat[row.Family] = byFormat.GetValueOrDefault(row.Family) + 1;
				byStatus[row.Status] = byStatus.GetValueOrDefault(row.Status) + 1;
				bySlices[row.SlicesText] = bySlices.GetValueOrDefault(row.SlicesText) + 1;
				byMips[row.Mips.ToString(CultureInfo.InvariantCulture)] = byMips.GetValueOrDefault(row.Mips.ToString(CultureInfo.InvariantCulture)) + 1;
				string fs = row.Family + " | " + row.Status;
				byFormatStatus[fs] = byFormatStatus.GetValueOrDefault(fs) + 1;
				if (row.Status != "exact")
				{
					anomalies.Add(row.ToCsv());
				}
				if (list != null && entry.Path.Contains(list, StringComparison.OrdinalIgnoreCase))
				{
					Console.WriteLine("LIST  " + row.ToCsv());
				}
				csv.Append(row.ToCsv()).Append('\n');
			}
		}

		File.WriteAllText(csvPath, csv.ToString(), Encoding.UTF8);
		Console.WriteLine($"\n.dds files: {total:N0}, {bytes:N0} bytes, {failures} unreadable header(s)");
		Console.WriteLine($"written: {csvPath}");

		Console.WriteLine("\n== family x chain status ==");
		foreach ((string key, long count) in byFormatStatus.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal))
		{
			Console.WriteLine($"  {key,-58} {count,7:N0}");
		}
		Console.WriteLine("\n== chain status totals ==");
		foreach ((string key, long count) in byStatus.OrderByDescending(p => p.Value))
		{
			Console.WriteLine($"  {key,-24} {count,7:N0}");
		}
		Console.WriteLine("\n== slices (array x depth) ==");
		foreach ((string key, long count) in bySlices.OrderByDescending(p => p.Value))
		{
			Console.WriteLine($"  {key,-24} {count,7:N0}");
		}
		Console.WriteLine("\n== declared mip count ==");
		foreach ((string key, long count) in byMips.OrderBy(p => int.Parse(p.Key, CultureInfo.InvariantCulture)))
		{
			Console.WriteLine($"  mips {key,-4} {count,7:N0}");
		}
		Console.WriteLine("\n== files whose declared chain does not match the stored bytes ==");
		foreach (string line in anomalies.Take(40))
		{
			Console.WriteLine("  " + line);
		}
		Console.WriteLine($"  ({anomalies.Count:N0} total)");
		return 0;
	}

	private static Row Measure(byte[] b, int read, long fileBytes, string path)
	{
		if (b[0] != 'D' || b[1] != 'D' || b[2] != 'S' || b[3] != ' ')
		{
			return Row.Error(path, fileBytes, "not DDS");
		}
		int height = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(12));
		int width = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(16));
		int depthField = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(24));
		int mips = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(28));
		uint flags = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(8));
		uint pfFlags = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(80));
		uint fourCc = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(84));
		uint bitCount = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(88));
		uint caps2 = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(112));
		bool dx10 = (pfFlags & 0x4u) != 0 && fourCc == 0x30315844u;
		int headerBytes = dx10 ? 148 : 128;
		uint dxgi = dx10 ? BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(128)) : 0u;
		uint dimension = dx10 ? BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(132)) : 0u;
		uint miscFlag = dx10 ? BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(136)) : 0u;
		int declaredArray = dx10 ? (int)BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(140)) : 0;

		string format;
		string family;
		int blockBytes;      // 0 = uncompressed
		int bytesPerTexel;   // 0 = uncompressed, not applicable
		if (dx10)
		{
			format = Dxgi.TryGetValue(dxgi, out string? n) ? n : $"DXGI#{dxgi}";
			family = "DX10 " + format;
			(blockBytes, bytesPerTexel) = DxgiFootprint(dxgi);
		}
		else if ((pfFlags & 0x4u) != 0)
		{
			string four = Encoding.ASCII.GetString(b, 84, 4).TrimEnd('\0');
			(format, blockBytes, bytesPerTexel) = fourCc switch
			{
				0x3154_5844u => ("DXT1", 8, 0),
				0x3254_5844u => ("DXT2", 16, 0),
				0x3354_5844u => ("DXT3", 16, 0),
				0x3454_5844u => ("DXT4", 16, 0),
				0x3554_5844u => ("DXT5", 16, 0),
				0x5534_4342u => ("BC4U", 8, 0),
				0x5535_4342u => ("BC5U", 16, 0),
				0x0000_0071u => ("D3DFMT_A16B16G16R16F", 0, 8),
				0x0000_0074u => ("D3DFMT_A32B32G32R32F", 0, 16),
				_ => (fourCc <= 0xFFFF && D3dNumbers.TryGetValue(fourCc, out string? d3) ? d3 : four, 0, 0),
			};
			family = fourCc <= 0xFFFF ? "D3DFORMAT " + format : format;
		}
		else
		{
			format = bitCount switch { 32 => "uncompressed 32bpp", 24 => "uncompressed 24bpp", 8 => "uncompressed 8bpp", _ => $"uncompressed {bitCount}bpp" };
			family = format;
			blockBytes = 0;
			bytesPerTexel = (int)bitCount / 8;
		}

		bool cube = dx10 ? (miscFlag & 0x4u) != 0 : (caps2 & 0x200u) != 0;
		bool volume = dx10 ? dimension == 4 : (caps2 & 0x200000u) != 0;
		int depth = volume ? Math.Max(1, depthField) : 1;
		int slices = cube ? 6 : Math.Max(1, declaredArray);
		string slicesText = cube ? "cube 6" : volume ? $"volume {depth}" : slices > 1 ? $"array {slices}" : "2D 1";

		if (mips <= 0)
		{
			mips = 1;
		}
		if (blockBytes == 0 && bytesPerTexel == 0)
		{
			return new Row(path, family, dxgi, "unknown", width, height, mips, depth, slices, cube, volume, fileBytes, headerBytes, 0, 0, "unknown-format", slicesText);
		}
		long chain = 0, mip0 = 0;
		for (int level = 0; level < mips; level++)
		{
			int w = Math.Max(1, width >> level), h = Math.Max(1, height >> level);
			long levelBytes = blockBytes > 0
				? (long)((w + 3) / 4) * ((h + 3) / 4) * blockBytes
				: (long)w * h * bytesPerTexel;
			if (volume)
			{
				levelBytes *= Math.Max(1, depth >> level);
			}
			if (level == 0)
			{
				mip0 = levelBytes;
			}
			chain += levelBytes;
		}
		if (!volume)
		{
			mip0 *= slices;
			chain *= slices;
		}
		long stored = fileBytes - headerBytes;
		string status;
		if (chain == stored)
		{
			status = "exact";
		}
		else if (chain < stored)
		{
			status = $"slack+{stored - chain}";
		}
		else if (mip0 == stored)
		{
			status = "mip0-only";
		}
		else if (mip0 < stored)
		{
			status = "chain-truncated";
		}
		else
		{
			status = "mip0-overrun";
		}
		return new Row(path, family, dxgi, volume ? "volume" : cube ? "cube" : slices > 1 ? "array" : "2D", width, height, mips, depth, slices, cube, volume, fileBytes, headerBytes, mip0, chain, status, slicesText);
	}

	private static (int BlockBytes, int BytesPerTexel) DxgiFootprint(uint dxgi) => dxgi switch
	{
		70 or 71 or 72 => (8, 0),
		73 or 74 or 75 => (16, 0),
		76 or 77 or 78 => (16, 0),
		79 or 80 or 81 => (8, 0),
		82 or 83 or 84 => (16, 0),
		94 or 95 or 96 => (16, 0),
		97 or 98 or 99 => (16, 0),
		28 or 29 or 87 or 88 => (0, 4),
		49 => (0, 2),
		34 => (0, 4),
		10 => (0, 8),
		2 or 3 => (0, 16),
		6 or 7 => (0, 12),
		16 or 17 => (0, 8),
		41 or 42 => (0, 4),
		54 => (0, 2),
		56 or 57 => (0, 2),
		61 or 65 => (0, 1),
		85 => (0, 2),
		24 => (0, 4),
		26 => (0, 4),
		_ => (0, 0),
	};

	private sealed record Row(
		string Path, string Family, uint Dxgi, string Kind, int Width, int Height, int Mips,
		int Depth, int Slices, bool Cube, bool Volume, long FileBytes, int HeaderBytes,
		long Mip0Bytes, long ChainBytes, string Status, string SlicesText)
	{
		public static Row Error(string path, long fileBytes, string status) =>
			new(path, "error", 0, "error", 0, 0, 0, 1, 1, false, false, fileBytes, 128, 0, 0, status, "error");

		public string ToCsv() =>
			string.Join(',', Path, Family, Dxgi, Kind, Width, Height, Mips, Mips, Slices + (Cube ? " (cube)" : ""), Depth,
				Cube ? "cube" : "", Volume ? "volume" : "", FileBytes, HeaderBytes, Mip0Bytes, ChainBytes, Status);
	}
}
