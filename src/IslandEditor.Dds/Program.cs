using System.Globalization;
using System.Text;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Dds;

// Reads the DDS headers the game ships, straight out of the live index, and names each one from the
// format vocabulary the header itself uses. The point of the tool is the classification: a DDS can
// state its format in four different ways and the game uses all four.
internal static class Program
{
	// 148 bytes = the 128-byte DDS_HEADER (magic + 124) + the 20-byte DDS_HEADER_DXT10, both
	// sizeof() from dds.h. This is the same constant DdsHeader parses with; it is not a texture
	// size and no file is truncated to it (only the header prefix is read).
	internal const int ProbeLength = DdsHeader.ProbeLength;

	// The engine's install layout: boot_load_filedb_and_config 0x1400e0db0 builds the index path
	// from the wide string "maindata/file.db" (0x1450551f8, docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md §1.2).
	private const string MainDataFolder = "maindata";

	// Console progress interval: a tool output rule, not a game value.
	private const int ProgressEvery = 20000;

	private static int Main(string[] args)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		if (args.Length < 1)
		{
			Usage();
			return 2;
		}
		string gameFolder = Path.GetFullPath(args[0]);
		string? outPath = null;
		string? baselinePath = null;
		string? oraclePath = null;
		string? samplesPath = null;
		string? dumpPath = null;
		int limit = 0;
		bool showDepth = false;
		for (int i = 1; i < args.Length; i++)
		{
			switch (args[i])
			{
				case "--out" when i + 1 < args.Length: outPath = args[++i]; break;
				case "--baseline" when i + 1 < args.Length: baselinePath = args[++i]; break;
				case "--oracle" when i + 1 < args.Length: oraclePath = args[++i]; break;
				case "--samples" when i + 1 < args.Length: samplesPath = args[++i]; break;
				case "--dump" when i + 1 < args.Length: dumpPath = args[++i]; break;
				case "--limit" when i + 1 < args.Length: limit = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
				case "--depth": showDepth = true; break;
				default:
					Console.Error.WriteLine("unknown argument: " + args[i]);
					Usage();
					return 2;
			}
		}

		string maindata = Path.Combine(gameFolder, MainDataFolder);
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		Console.WriteLine($"file.db v{database.Version}: {database.Files.Count:N0} live files, {database.Archives.Count} archives");

		if (dumpPath != null)
		{
			return Dump(index, dumpPath);
		}

		List<DdsFile> files = new();
		List<string> failures = new();
		using (RdaFileSystemReader reader = index.OpenReader())
		{
			byte[] buffer = new byte[ProbeLength];
			int seen = 0;
			foreach (RdaFileSystemEntry entry in index.Files)
			{
				if (!entry.Path.EndsWith(".dds", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				if (limit > 0 && seen >= limit)
				{
					break;
				}
				seen++;
				int read;
				try
				{
					read = reader.ReadPrefix(entry, buffer);
				}
				catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
				{
					failures.Add($"{entry.Path}: {ex.GetType().Name}: {ex.Message}");
					continue;
				}
				if (read < DdsHeader.BaseLength)
				{
					failures.Add($"{entry.Path}: only {read} bytes, need {DdsHeader.BaseLength}");
					continue;
				}
				DdsHeader header = DdsHeader.Parse(buffer.AsSpan(0, read));
				files.Add(new DdsFile(entry.Path, entry.Entry.Size, header, buffer.AsSpan(0, Math.Min(read, DdsHeader.BaseLength)).ToArray()));
				if (seen % ProgressEvery == 0)
				{
					Console.WriteLine($"  {seen:N0} headers read");
				}
			}
		}

		Report report = new(files, failures);
		Console.WriteLine($".dds files: {report.TotalFiles:N0}, {report.TotalBytes:N0} bytes, {failures.Count} unreadable, {report.NotFoundFiles:N0} not found");
		foreach (Stat stat in report.ByFormat.Values.OrderByDescending(s => s.Count))
		{
			Console.WriteLine($"  {stat.Key,-40} {stat.Count,7:N0}  {stat.Bytes,14:N0} B");
		}

		if (samplesPath != null)
		{
			WriteSamples(samplesPath, report);
		}
		if (showDepth)
		{
			// dwDepth / resourceDimension are the fields a loader must not ignore: a 3D texture and a
			// 2D one with the same extent do not share a subresource layout.
			foreach (DdsFile file in report.Volumes)
			{
				Console.WriteLine($"  volume {file.Header.Width}x{file.Header.Height}x{file.Header.Depth} mips={file.Header.MipCount} {file.Header.Variant}  {file.Path}");
			}
			foreach (DdsFile file in report.Arrays)
			{
				Console.WriteLine($"  array  {file.Header.Width}x{file.Header.Height} x{file.Header.ArraySize} mips={file.Header.MipCount} {file.Header.Variant}  {file.Path}");
			}
			Console.WriteLine($"volumes: {report.Volumes.Count:N0}, arrays: {report.ArrayFiles:N0}");
		}
		if (outPath != null)
		{
			string markdown = report.Markdown(gameFolder, database, baselinePath, oraclePath);
			Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
			File.WriteAllText(outPath, markdown, new UTF8Encoding(false));
			Console.WriteLine("written: " + outPath);
		}
		return report.NotFoundFiles == 0 && failures.Count == 0 ? 0 : 1;
	}

	private static void Usage()
	{
		Console.WriteLine("usage: DdsReader <gameFolder> [--out <report.md>] [--baseline <csv>] [--oracle <tsv>] [--samples <tsv>] [--limit N] [--depth]");
		Console.WriteLine("       DdsReader <gameFolder> --dump <path-in-index>   print one header field by field");
		Console.WriteLine("  --samples   one smallest file per variant, tab separated (variant, path, bytes)");
		Console.WriteLine("  --oracle    texconv observations, tab separated (variant, path, texconv format, verdict, note)");
		Console.WriteLine("  --depth     list every 3D texture and texture array in the index");
	}

	// One header, every field, so a classification can be checked against the bytes it came from.
	private static int Dump(RdaFileSystem index, string path)
	{
		if (!index.TryFind(path, out RdaFileSystemEntry entry))
		{
			Console.WriteLine($"{path}: NOT FOUND in the index");
			return 1;
		}
		byte[] buffer = new byte[ProbeLength];
		using RdaFileSystemReader reader = index.OpenReader();
		int read = reader.ReadPrefix(entry, buffer);
		DdsHeader header = DdsHeader.Parse(buffer.AsSpan(0, read));
		Console.WriteLine($"{path}  ({entry.Entry.Size:N0} bytes, archive {entry.Archive})");
		Console.WriteLine(header.Describe());
		Console.WriteLine("first 128 bytes:");
		Console.WriteLine(DdsHeader.HexDump(buffer, DdsHeader.BaseLength));
		return header.IsKnown ? 0 : 1;
	}

	private static void WriteSamples(string path, Report report)
	{
		StringBuilder sb = new("variant\tpath\tbytes\twidth\theight\tmips\n");
		foreach (Stat stat in report.ByFormat.Values.OrderByDescending(s => s.Count))
		{
			sb.AppendLine($"{stat.Key}\t{stat.SamplePath}\t{stat.SampleSize}\t{stat.SampleWidth}\t{stat.SampleHeight}\t{stat.SampleMips}");
		}
		File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
		Console.WriteLine("written: " + path);
	}
}

// One `.dds` from the live index: where it lives, how many bytes it stores, its parsed header, and
// the raw 128 header bytes kept for the NOT FOUND evidence.
internal sealed record DdsFile(string Path, long Size, DdsHeader Header, byte[] HeaderBytes);

internal sealed class Stat(string key)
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
	public int DepthMax { get; private set; } = 1;
	public int ArrayMin { get; private set; } = int.MaxValue;
	public int ArrayMax { get; private set; }
	public string? SamplePath { get; private set; }
	public long SampleSize { get; private set; } = long.MaxValue;
	public int SampleWidth { get; private set; }
	public int SampleHeight { get; private set; }
	public int SampleMips { get; private set; }
	public DdsHeader? SampleHeader { get; private set; }
	public byte[]? SampleHeaderBytes { get; private set; }

	public void Add(DdsHeader header, string path, long size, byte[] headerBytes)
	{
		Count++;
		Bytes += size;
		WidthMin = Math.Min(WidthMin, header.Width);
		WidthMax = Math.Max(WidthMax, header.Width);
		HeightMin = Math.Min(HeightMin, header.Height);
		HeightMax = Math.Max(HeightMax, header.Height);
		MipsMin = Math.Min(MipsMin, header.MipCount);
		MipsMax = Math.Max(MipsMax, header.MipCount);
		DepthMax = Math.Max(DepthMax, header.Depth);
		ArrayMin = Math.Min(ArrayMin, header.ArraySize);
		ArrayMax = Math.Max(ArrayMax, header.ArraySize);
		if (size < SampleSize)
		{
			SampleSize = size;
			SamplePath = path;
			SampleWidth = header.Width;
			SampleHeight = header.Height;
			SampleMips = header.MipCount;
			SampleHeader = header;
			SampleHeaderBytes = headerBytes;
		}
	}
}

internal sealed class NotFoundCase(string signature, string reason)
{
	public string Signature { get; } = signature;
	public string Reason { get; } = reason;
	public long Count { get; set; }
	public string? Path { get; set; }
	public string? Hex { get; set; }
}

internal sealed class Report
{
	// Report cap: a tool output rule, not a game value. The count of failures is always printed;
	// only the per-file lines are sampled.
	private const int FailureSampleLimit = 50;

	private readonly List<DdsFile> _files;
	private readonly List<string> _failures;
	private readonly Dictionary<string, Stat> _byFormat = new(StringComparer.Ordinal);
	private readonly Dictionary<string, Stat> _byVariant = new(StringComparer.Ordinal);
	private readonly Dictionary<string, NotFoundCase> _notFound = new(StringComparer.Ordinal);
	private readonly Dictionary<DdsFormatFamily, long> _byFamily = new();
	private readonly List<DdsFile> _volumes = new();
	private readonly List<DdsFile> _arrays = new();

	public Report(List<DdsFile> files, List<string> failures)
	{
		_files = files;
		_failures = failures;
		foreach (DdsFile file in files)
		{
			DdsHeader header = file.Header;
			string variantKey = header.Variant;
			string mipKey = variantKey + (header.MipCount > 1 ? " +mips" : " +1 mip");
			Get(_byFormat, variantKey).Add(header, file.Path, file.Size, file.HeaderBytes);
			Get(_byVariant, mipKey).Add(header, file.Path, file.Size, file.HeaderBytes);
			_byFamily[header.Family] = _byFamily.GetValueOrDefault(header.Family) + 1;
			if (header.Depth > 1)
			{
				_volumes.Add(file);
			}
			if (header.ArraySize > 1)
			{
				ArrayFiles++;
				_arrays.Add(file);
			}
			if (!header.IsKnown)
			{
				string signature = $"{header.PixelFlags:X8}|{header.FourCc:X8}|{header.BitCount}|{header.RMask:X8}|{header.GMask:X8}|{header.BMask:X8}|{header.AMask:X8}|{header.Caps2:X8}|{header.DxgiFormat}";
				if (!_notFound.TryGetValue(signature, out NotFoundCase? found))
				{
					found = new NotFoundCase(signature, header.NotFoundReason ?? "unclassified");
					_notFound[signature] = found;
				}
				found.Count++;
				found.Path ??= file.Path;
				found.Hex ??= DdsHeader.HexDump(file.HeaderBytes);
			}
		}
	}

	public long TotalFiles => _files.Count;
	public long TotalBytes => _files.Sum(f => f.Size);
	public long NotFoundFiles => _files.Count(f => !f.Header.IsKnown);
	public long ArrayFiles { get; private set; }
	public IReadOnlyList<DdsFile> Volumes => _volumes;
	public IReadOnlyList<DdsFile> Arrays => _arrays;
	public IReadOnlyDictionary<string, Stat> ByFormat => _byFormat;

	private static Stat Get(Dictionary<string, Stat> map, string key)
	{
		if (!map.TryGetValue(key, out Stat? stat))
		{
			stat = new Stat(key);
			map[key] = stat;
		}
		return stat;
	}

	public string Markdown(string gameFolder, GameFileDatabase database, string? baselinePath, string? oraclePath)
	{
		StringBuilder sb = new();
		sb.AppendLine("# DDS reader: every texture the game ships, classified");
		sb.AppendLine();
		sb.AppendLine($"Game: `{gameFolder}`");
		sb.AppendLine();
		sb.AppendLine($"Index: file.db v{database.Version}, {database.Files.Count:N0} live files, {database.Archives.Count} archives, md5 `{database.Md5Hex}`.");
		sb.AppendLine();
		sb.AppendLine($"`.dds` files: **{TotalFiles:N0}**, **{TotalBytes:N0} bytes** ({TotalBytes / (1024.0 * 1024 * 1024):N2} GiB). Unreadable: **{_failures.Count}**. Not found: **{NotFoundFiles:N0}**.");
		sb.AppendLine();
		sb.AppendLine("Produced by `src\\IslandEditor.Dds` (`DdsReader <gameFolder> --out docs/anno1800/readers/DDS-READER.md`), which reads");
		sb.AppendLine($"the first {Program.ProbeLength} bytes of every `.dds` in the live index through `GameFileDatabase` +");
		sb.AppendLine("`RdaFileSystem.ReadPrefix`. Nothing is extracted to disk and nothing is cached.");
		sb.AppendLine();

		SectionHeaderLayout(sb);
		SectionRules(sb);
		SectionTotals(sb);
		SectionSummary(sb);
		SectionByFormat(sb);
		SectionByVariant(sb, baselinePath);
		SectionNotFound(sb);
		SectionFailures(sb);
		SectionOracle(sb, oraclePath);
		SectionInferred(sb);
		SectionReproduce(sb, gameFolder);
		return sb.ToString();
	}

	private static void SectionHeaderLayout(StringBuilder sb)
	{
		sb.AppendLine("## 1. What the reader reads");
		sb.AppendLine();
		sb.AppendLine("The layout is `dds.h`'s `DDS_HEADER` (the 124 bytes after the magic) followed by");
		sb.AppendLine("`DDS_HEADER_DXT10` when `dwFourCC == 'DX10'`. Offsets are from the start of the file.");
		sb.AppendLine();
		sb.AppendLine("| offset | field | read as | used for |");
		sb.AppendLine("|---:|---|---|---|");
		sb.AppendLine("| 0 | `dwMagic` | `'DDS '` (0x20534444) | validity: anything else is NOT FOUND |");
		sb.AppendLine("| 4 | `dwSize` | 124 | validity: anything else is NOT FOUND |");
		sb.AppendLine("| 8 | `dwFlags` | `DDSD_*` | `DDSD_DEPTH` (0x00800000) makes `dwDepth` meaningful |");
		sb.AppendLine("| 12 | `dwHeight` | u32 | reported extent |");
		sb.AppendLine("| 16 | `dwWidth` | u32 | reported extent |");
		sb.AppendLine("| 20 | `dwPitchOrLinearSize` | u32 | reported, not interpreted (pitch for uncompressed, top-level block bytes for BC) |");
		sb.AppendLine("| 24 | `dwDepth` | u32 | 1 unless `DDSD_DEPTH` and non-zero |");
		sb.AppendLine("| 28 | `dwMipMapCount` | u32 | 0 means one surface |");
		sb.AppendLine("| 76 | `ddspf.dwSize` | 32 | validity: anything else is NOT FOUND |");
		sb.AppendLine("| 80 | `ddspf.dwFlags` | `DDPF_*` | which of the four format vocabularies applies |");
		sb.AppendLine("| 84 | `ddspf.dwFourCC` | u32 | `'DX10'`, a FourCC string, or a D3DFORMAT number |");
		sb.AppendLine("| 88 | `ddspf.dwRGBBitCount` | u32 | total bits per pixel for uncompressed |");
		sb.AppendLine("| 92 | `ddspf.dwRBitMask` | u32 | channel layout for uncompressed |");
		sb.AppendLine("| 96 | `ddspf.dwGBitMask` | u32 | channel layout for uncompressed |");
		sb.AppendLine("| 100 | `ddspf.dwBBitMask` | u32 | channel layout for uncompressed |");
		sb.AppendLine("| 104 | `ddspf.dwABitMask` | u32 | channel layout for uncompressed |");
		sb.AppendLine("| 108 | `dwCaps` | `DDSCAPS_*` | reported |");
		sb.AppendLine("| 112 | `dwCaps2` | `DDSCAPS2_*` | `DDSCAPS2_CUBEMAP` (0x200) marks a legacy cube |");
		sb.AppendLine("| 128 | `dxgiFormat` | DXGI_FORMAT | only when `dwFourCC == 'DX10'` |");
		sb.AppendLine("| 132 | `resourceDimension` | D3D10_RESOURCE_DIMENSION | `TEXTURE1D` / `TEXTURE2D` / `TEXTURE3D` |");
		sb.AppendLine("| 136 | `miscFlag` | u32 | `D3D10_RESOURCE_MISC_TEXTURECUBE` (0x4) marks a DX10 cube |");
		sb.AppendLine("| 140 | `arraySize` | u32 | 6 for a cube, 6N for a cube array; 0 means 1 |");
		sb.AppendLine();
	}

	private static void SectionRules(StringBuilder sb)
	{
		sb.AppendLine("## 2. Where the format name comes from");
		sb.AppendLine();
		sb.AppendLine("The four vocabularies are tried in this order, and the source is recorded with each name.");
		sb.AppendLine("A name is never guessed from the file size or the block size: when none of the four");
		sb.AppendLine("vocabularies names the format, the file is reported as **NOT FOUND** with its header bytes.");
		sb.AppendLine();
		sb.AppendLine("| order | condition | vocabulary | citation |");
		sb.AppendLine("|---:|---|---|---|");
		sb.AppendLine("| 1 | `dwFourCC == 'DX10'` | `DDS_HEADER_DXT10.dxgiFormat` → `DXGI_FORMAT` | `dxgiformat.h` |");
		sb.AppendLine("| 2 | `dwFourCC != 0` and value ≤ 0xFFFF | `D3DFORMAT` **number** | `d3d9types.h` |");
		sb.AppendLine("| 3 | `dwFourCC != 0` and value > 0xFFFF | FourCC string | `dds.h`, `D3DFORMAT` FourCC members |");
		sb.AppendLine("| 4 | `dwFourCC == 0`, `dwRGBBitCount != 0` | channel layout from the masks | `dds.h` |");
		sb.AppendLine();
		sb.AppendLine("Rule 2 exists because D3D9-era exporters wrote the numeric `D3DFORMAT` into `dwFourCC`.");
		sb.AppendLine("The two ranges cannot collide: every `MAKEFOURCC` value is four printable bytes, i.e.");
		sb.AppendLine("≥ 0x20202020, while `d3d9types.h` defines no member above 199. Without rule 2 the");
		sb.AppendLine("numeric values decode as the ASCII strings `q`, `t`, … — which is exactly what");
		sb.AppendLine("`docs/DDS-FORMATS.csv` — NOT FOUND (removed 2026-11-14) — recorded, and why its `q` and `t` rows are not formats.");
		sb.AppendLine();
		sb.AppendLine("Rule 4 names the layout in DXGI order: channels sorted by their lowest set bit, so");
		sb.AppendLine("`A8R8G8B8` (B in the low byte) is reported as `B8G8R8A8_UNORM` and `A8B8G8R8` as");
		sb.AppendLine("`R8G8B8A8_UNORM`. A non-contiguous mask, or a mask total above `dwRGBBitCount`, is");
		sb.AppendLine("NOT FOUND rather than a partially correct name.");
		sb.AppendLine();
		sb.AppendLine("Cube detection: `dwCaps2 & DDSCAPS2_CUBEMAP` (0x200) for rules 2–4,");
		sb.AppendLine("`miscFlag & D3D10_RESOURCE_MISC_TEXTURECUBE` (0x4) for rule 1.");
		sb.AppendLine();
		sb.AppendLine("FourCC strings this reader accepts, and what they mean:");
		sb.AppendLine();
		sb.AppendLine("| fourCC | meaning |");
		sb.AppendLine("|---|---|");
		foreach (KeyValuePair<string, string> pair in DdsFormatTables.FourCcMeaning.OrderBy(p => p.Key, StringComparer.Ordinal))
		{
			sb.AppendLine($"| `{pair.Key}` | {pair.Value} |");
		}
		sb.AppendLine();
	}

	private void SectionTotals(StringBuilder sb)
	{
		sb.AppendLine("## 3. Result");
		sb.AppendLine();
		sb.AppendLine("| format source | files | share |");
		sb.AppendLine("|---|---:|---:|");
		foreach ((DdsFormatFamily family, long count) in _byFamily.OrderByDescending(p => p.Value))
		{
			string label = family switch
			{
				DdsFormatFamily.Dx10 => "DX10 header → DXGI_FORMAT",
				DdsFormatFamily.D3dFormatNumber => "legacy dwFourCC → D3DFORMAT number",
				DdsFormatFamily.FourCc => "legacy dwFourCC → FourCC string",
				DdsFormatFamily.BitMasks => "uncompressed → channel masks",
				_ => "NOT FOUND",
			};
			sb.AppendLine($"| {label} | {count:N0} | {100.0 * count / Math.Max(1, TotalFiles):N2}% |");
		}
		sb.AppendLine();
	}

	private void SectionSummary(StringBuilder sb)
	{
		Stat[] ranked = _byFormat.Values.OrderByDescending(s => s.Bytes).ToArray();
		Stat top = ranked[0];
		Stat second = ranked.Length > 1 ? ranked[1] : top;
		long compressedFiles = _files.Count(f => f.Header.IsBlockCompressed);
		long compressedBytes = _files.Where(f => f.Header.IsBlockCompressed).Sum(f => f.Size);
		long cubes = _files.Count(f => f.Header.IsCube);
		sb.AppendLine("At a glance:");
		sb.AppendLine();
		sb.AppendLine($"- **{ranked.Length}** distinct format names cover the whole set; `{top.Key}` + `{second.Key}` alone are {top.Count + second.Count:N0} files ({100.0 * (top.Count + second.Count) / Math.Max(1, TotalFiles):N2}%) and {top.Bytes + second.Bytes:N0} bytes.");
		sb.AppendLine($"- Block-compressed: **{compressedFiles:N0}** files ({100.0 * compressedFiles / Math.Max(1, TotalFiles):N2}%), **{compressedBytes:N0}** bytes. Everything else is uncompressed or float.");
		sb.AppendLine($"- Cube maps: **{cubes:N0}** files (both `dwCaps2` and DX10 `miscFlag` are read). 3D textures: **{_volumes.Count:N0}**. Texture arrays: **{ArrayFiles:N0}**.");
		sb.AppendLine($"- Not found: **{NotFoundFiles:N0}**. Unreadable: **{_failures.Count}**.");
		sb.AppendLine();
	}

	private void SectionByFormat(StringBuilder sb)
	{
		sb.AppendLine("## 4. Classified formats");
		sb.AppendLine();
		sb.AppendLine("One row per distinct format (cube is part of the name), sizes are the stored file sizes.");
		sb.AppendLine("`depth` is `dwDepth` (a value above 1 is a 3D texture) and `array` is the DX10");
		sb.AppendLine("`arraySize` (a value above 1 is a texture array; a cube is 6).");
		sb.AppendLine();
		sb.AppendLine("| format | files | bytes | width | height | mips | depth | array |");
		sb.AppendLine("|---|---:|---:|---|---|---|---|---|");
		foreach (Stat stat in _byFormat.Values.OrderByDescending(s => s.Bytes))
		{
			sb.AppendLine($"| {stat.Key} | {stat.Count:N0} | {stat.Bytes:N0} | {Range(stat.WidthMin, stat.WidthMax)} | {Range(stat.HeightMin, stat.HeightMax)} | {Range(stat.MipsMin, stat.MipsMax)} | {stat.DepthMax} | {Range(stat.ArrayMin, stat.ArrayMax)} |");
		}
		sb.AppendLine();
		sb.AppendLine($"3D textures: **{_volumes.Count:N0}**. Texture arrays (`arraySize > 1`): **{ArrayFiles:N0}**.");
		sb.AppendLine();
		foreach (DdsFile volume in _volumes)
		{
			sb.AppendLine($"- 3D `{volume.Path}` — {volume.Header.Width}×{volume.Header.Height}×{volume.Header.Depth}, {volume.Header.MipCount} mip(s), {volume.Header.Variant}");
		}
		foreach (DdsFile array in _arrays)
		{
			sb.AppendLine($"- array `{array.Path}` — {array.Header.Width}×{array.Header.Height}×{array.Header.ArraySize} slices, {array.Header.MipCount} mip(s), {array.Header.Variant}");
		}
		if (_volumes.Count + _arrays.Count > 0)
		{
			sb.AppendLine();
		}
	}

	private void SectionByVariant(StringBuilder sb, string? baselinePath)
	{
		sb.AppendLine("## 5. Format + mip count, and the diff against `docs/DDS-FORMATS.csv` — NOT FOUND (removed 2026-11-14)");
		sb.AppendLine();
		sb.AppendLine("The baseline grouped by `format + \"+mips\"/\"+1 mip\"`, so the same key is used here for a");
		sb.AppendLine("row-by-row comparison. Counts and bytes must be identical for a row that did not change");
		sb.AppendLine("name; a row that only changed name is matched by its identical (count, bytes) pair.");
		sb.AppendLine();
		sb.AppendLine("Three things change by construction and account for every renamed or split row:");
		sb.AppendLine("cube maps are now part of the name, `D3DFORMAT` numbers are decoded instead of being read");
		sb.AppendLine("as ASCII, and uncompressed formats are named from their masks. A row can therefore split");
		sb.AppendLine("into a 2D row plus a `cube` row without a single file changing.");
		sb.AppendLine();
		sb.AppendLine("| format | files | bytes | width | height | mips |");
		sb.AppendLine("|---|---:|---:|---|---|---|");
		foreach (Stat stat in _byVariant.Values.OrderByDescending(s => s.Count))
		{
			sb.AppendLine($"| {stat.Key} | {stat.Count:N0} | {stat.Bytes:N0} | {Range(stat.WidthMin, stat.WidthMax)} | {Range(stat.HeightMin, stat.HeightMax)} | {Range(stat.MipsMin, stat.MipsMax)} |");
		}
		sb.AppendLine();

		if (baselinePath == null || !File.Exists(baselinePath))
		{
			sb.AppendLine($"_Baseline `{baselinePath ?? "(not given)"}` not read; no diff._");
			sb.AppendLine();
			return;
		}

		Dictionary<string, (long Count, long Bytes)> baseline = ReadBaseline(baselinePath);
		List<(string Key, long Count, long Bytes)> changed = new();
		List<(string Key, long Count, long Bytes)> renamed = new();
		List<(string Key, long Count, long Bytes)> missing = new();
		List<(string Key, long Count, long Bytes)> added = new();
		HashSet<string> matched = new(StringComparer.Ordinal);
		foreach ((string key, (long count, long bytes)) in baseline)
		{
			if (_byVariant.TryGetValue(key, out Stat? now))
			{
				matched.Add(key);
				if (now.Count != count || now.Bytes != bytes)
				{
					changed.Add((key, now.Count - count, now.Bytes - bytes));
				}
				continue;
			}
			// Same (count, bytes) under another name: a rename, not a change in the data.
			(string Key, long Count, long Bytes)? twin = _byVariant.Values
				.Where(s => !baseline.ContainsKey(s.Key) && s.Count == count && s.Bytes == bytes)
				.Select(s => ((string Key, long Count, long Bytes)?)(s.Key, s.Count, s.Bytes))
				.FirstOrDefault();
			if (twin is { } found)
			{
				renamed.Add((key, count, bytes));
				matched.Add(found.Key);
			}
			else
			{
				missing.Add((key, count, bytes));
			}
		}
		foreach ((string key, Stat stat) in _byVariant)
		{
			if (!baseline.ContainsKey(key) && !matched.Contains(key))
			{
				added.Add((key, stat.Count, stat.Bytes));
			}
		}

		sb.AppendLine("| baseline row | new row | verdict |");
		sb.AppendLine("|---|---|---|");
		int unchanged = baseline.Keys.Count(k => matched.Contains(k) && !changed.Any(c => c.Key == k));
		foreach ((string key, long count, long bytes) in renamed)
		{
			string twin = _byVariant.Values.First(s => s.Count == count && s.Bytes == bytes && !baseline.ContainsKey(s.Key)).Key;
			sb.AppendLine($"| `{key}` | `{twin}` | same files and bytes, name corrected |");
		}
		foreach ((string key, long count, long bytes) in changed)
		{
			sb.AppendLine($"| `{key}` | `{key}` | count {count:+#;-#;0}, bytes {bytes:+#;-#;0} |");
		}
		foreach ((string key, long count, long bytes) in missing)
		{
			sb.AppendLine($"| `{key}` | — | gone ({count:N0} file(s), {bytes:N0} B) |");
		}
		foreach ((string key, long count, long bytes) in added)
		{
			sb.AppendLine($"| — | `{key}` | new ({count:N0} file(s), {bytes:N0} B) |");
		}
		sb.AppendLine();
		sb.AppendLine($"Unchanged rows: **{unchanged}**. Baseline total {baseline.Values.Sum(v => v.Count):N0} files / {baseline.Values.Sum(v => v.Bytes):N0} B; this run {TotalFiles:N0} files / {TotalBytes:N0} B.");
		sb.AppendLine();
	}

	private static Dictionary<string, (long Count, long Bytes)> ReadBaseline(string path)
	{
		Dictionary<string, (long, long)> rows = new(StringComparer.Ordinal);
		string[] lines = File.ReadAllLines(path);
		for (int i = 1; i < lines.Length; i++)
		{
			string line = lines[i].Trim();
			if (line.Length == 0)
			{
				continue;
			}
			string[] cells = line.Split(',');
			if (cells.Length < 3)
			{
				continue;
			}
			rows[cells[0]] = (long.Parse(cells[1], CultureInfo.InvariantCulture), long.Parse(cells[2], CultureInfo.InvariantCulture));
		}
		return rows;
	}

	private void SectionNotFound(StringBuilder sb)
	{
		sb.AppendLine("## 6. Not found");
		sb.AppendLine();
		if (_notFound.Count == 0)
		{
			sb.AppendLine("None. Every `.dds` the game ships is named by one of the four vocabularies above.");
			sb.AppendLine();
			return;
		}
		sb.AppendLine("Grouped by the header fields that decide the format, with the first 128 bytes of one");
		sb.AppendLine("representative file so the missing vocabulary entry can be identified from the bytes.");
		sb.AppendLine();
		foreach (NotFoundCase found in _notFound.Values.OrderByDescending(c => c.Count))
		{
			sb.AppendLine($"### {found.Count:N0} file(s): {found.Reason}");
			sb.AppendLine();
			sb.AppendLine($"Representative: `{found.Path}`");
			sb.AppendLine();
			sb.AppendLine("```");
			sb.AppendLine(found.Hex);
			sb.AppendLine("```");
			sb.AppendLine();
		}
	}

	private void SectionFailures(StringBuilder sb)
	{
		sb.AppendLine("## 7. Unreadable");
		sb.AppendLine();
		if (_failures.Count == 0)
		{
			sb.AppendLine("None.");
			sb.AppendLine();
			return;
		}
		foreach (string failure in _failures.Take(FailureSampleLimit))
		{
			sb.AppendLine("- " + failure);
		}
		sb.AppendLine();
	}

	private static void SectionOracle(StringBuilder sb, string? oraclePath)
	{
		sb.AppendLine("## 8. texconv as the oracle");
		sb.AppendLine();
		sb.AppendLine("One file per distinct format was extracted and decoded by the shipped");
		sb.AppendLine("`tools\\RDA-Reader-Tools\\texconv.exe` (DirectXTex). The oracle statement is texconv's own");
		sb.AppendLine("`reading <file> (WxH,mips FORMAT DIM)` line: it is the format DirectXTex chose for the");
		sb.AppendLine("header, so a disagreement there is a reader bug, not a matter of taste.");
		sb.AppendLine();
		sb.AppendLine("```");
		sb.AppendLine("tools\\RdaConsole\\bin\\x64\\Debug\\net10.0\\RdaConsole.exe read <gameFolder> <path> <outFile>");
		sb.AppendLine("tools\\RDA-Reader-Tools\\texconv.exe -nologo -y -ft png --permissive -o <dir> <file>");
		sb.AppendLine("```");
		sb.AppendLine();
		sb.AppendLine("`read` is used because the checked-in `RdaConsole` build predates its `gameindex --out=`");
		sb.AppendLine("option; it reads the same index entry through the same `RdaFileSystemReader`. A PNG");
		sb.AppendLine("write that fails with `80070032` (R8G8, R16G16) is a WIC limitation on the *output*");
		sb.AppendLine("format — the decode had already succeeded, which is what the table records.");
		sb.AppendLine();
		if (oraclePath == null || !File.Exists(oraclePath))
		{
			sb.AppendLine($"_No oracle table supplied (`--oracle {oraclePath ?? "(not given)"}`)._");
			sb.AppendLine();
			return;
		}
		sb.AppendLine("| our name | file | texconv reports | agrees | note |");
		sb.AppendLine("|---|---|---|---|---|");
		foreach (string line in File.ReadAllLines(oraclePath))
		{
			if (line.Length == 0 || line.StartsWith("variant\t", StringComparison.Ordinal))
			{
				continue;
			}
			string[] cells = line.Split('\t');
			if (cells.Length < 4)
			{
				continue;
			}
			string note = cells.Length > 4 ? cells[4] : "";
			sb.AppendLine($"| `{cells[0]}` | `{Path.GetFileName(cells[1])}` | {cells[2]} | {cells[3]} | {note} |");
		}
		sb.AppendLine();
	}

	private void SectionInferred(StringBuilder sb)
	{
		sb.AppendLine("## 9. Headers behind the inferred names");
		sb.AppendLine();
		sb.AppendLine("Every name in sections 4–5 that did not come straight out of a DX10 or FourCC tag is");
		sb.AppendLine("an inference, so here is the header it came from: the smallest file of each format that");
		sb.AppendLine("was resolved through a `D3DFORMAT` number or through the channel masks. Field by field,");
		sb.AppendLine("then the first 128 bytes.");
		sb.AppendLine();
		foreach (Stat stat in _byFormat.Values
			.Where(s => s.SampleHeader is { Family: DdsFormatFamily.D3dFormatNumber or DdsFormatFamily.BitMasks })
			.OrderByDescending(s => s.Bytes))
		{
			sb.AppendLine($"### {stat.Key} — {stat.Count:N0} file(s), {stat.Bytes:N0} B");
			sb.AppendLine();
			sb.AppendLine($"`{stat.SamplePath}` ({stat.SampleSize:N0} B)");
			sb.AppendLine();
			sb.AppendLine("```");
			sb.Append(stat.SampleHeader!.Describe());
			sb.AppendLine("first 128 bytes:");
			sb.AppendLine(DdsHeader.HexDump(stat.SampleHeaderBytes!));
			sb.AppendLine("```");
			sb.AppendLine();
		}
	}

	private static void SectionReproduce(StringBuilder sb, string gameFolder)
	{
		sb.AppendLine("## 10. Reproducing this");
		sb.AppendLine();
		sb.AppendLine("```");
		sb.AppendLine("dotnet build src\\IslandEditor.Dds\\IslandEditor.Dds.csproj -c Debug -p:Platform=x64");
		sb.AppendLine($"DdsReader.exe \"{gameFolder}\" --out docs/anno1800/readers/DDS-READER.md --baseline <baseline.csv> --oracle <oracle.tsv>   (the former --baseline file docs/DDS-FORMATS.csv is NOT FOUND (removed 2026-11-14))");
		sb.AppendLine("```");
		sb.AppendLine();
		sb.AppendLine("`--dump <path>` prints one header field by field with the first 128 bytes, which is how");
		sb.AppendLine("each mapping in section 2 can be checked against the file it came from. `--samples <tsv>`");
		sb.AppendLine("writes the smallest file per format — the list the oracle run in section 8 used — and");
		sb.AppendLine("`--oracle <tsv>` is what turns those texconv observations into section 8's table.");
		sb.AppendLine("`--depth` lists every 3D texture and texture array the index contains.");
		sb.AppendLine();
	}

	private static string Range(int min, int max)
	{
		return min == max ? min.ToString(CultureInfo.InvariantCulture) : $"{min}..{max}";
	}
}
