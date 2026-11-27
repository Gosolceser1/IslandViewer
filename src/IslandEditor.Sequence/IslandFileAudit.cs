using System.Buffers.Binary;
using System.Globalization;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// Every file family the archive ships, whether the viewer reads it, and — for the ones we do not
/// know — the bytes that identify them.
///
/// <para><b>Why this exists.</b> A list of "formats we read" cannot show a format we have never heard
/// of: the unknown is invisible by construction. This audit therefore enumerates the archive, not a
/// table: every family is reported with its file count, its total bytes, a sample path and the magic
/// of a real file, and the reader column is filled from a table that is allowed to say
/// <c>UNKNOWN</c>. A family is an extension, or — for a suffix-less file — the directory that names
/// it. Anything nobody has classified prints as <c>UNKNOWN</c> with its magic, which is the evidence
/// needed to turn it into a known one — content first, name second.</para>
///
/// <para>Read policy (2026-11-07), each entry citing the reader: <c>.a7m</c> container (its
/// <c>|rd3d.data</c> and <c>|gamedata.data</c> members are read), <c>.a7minfo</c> (world size),
/// <c>.tmc</c> mesh pages, <c>.ctt</c> height pages, <c>.dds</c>/<c>.png</c> textures and map images,
/// <c>.data</c> document members, <c>.rdm</c> meshes, <c>.prp</c>/<c>.cfg</c> prop and object
/// documents, <c>.xml</c> config. Everything else is <c>NOT READ</c> or <c>UNKNOWN</c>, never omitted.
/// </para>
/// </summary>
public static class IslandFileAudit
{
	/// <summary>
	/// The directory that owns a file, normalised to forward slashes. The archive index may use
	/// <c>|</c> as a member separator and a source may use <c>\</c>; both are folded here so the
	/// directory rules see one form.
	/// </summary>
	private static string Normalise(string path) => path.Replace('\\', '/').Replace('|', '/');

	/// <summary>
	/// The directories that name a file the extension table cannot. A suffix-less file is not
	/// anonymous: its directory is the subsystem (<c>data/ui/studio/generated/&lt;guid&gt;</c> is a
	/// UI Studio asset). This is a classification rule, never a game value — it says what a file is
	/// <b>not</b> used for, and a directory outside this table stays <c>UNKNOWN</c>.
	/// </summary>
	private static readonly (string Prefix, string Label, string Reason)[] DirectoryClasses =
	{
		("data/ui/", "ui", "UI Studio / CEF page asset, no render input"),
		("data/script/", "script", "Python runtime script/data, no render input"),
		("data/sound/", "sound", "audio data, no audio path"),
		("data/config/http/", "http", "CEF web asset, no render input"),
		("data/config/defaultstamp/", "defaultstamp", "default stamp document, no render input"),
	};

	/// <summary>The extension a path belongs to, lower-cased, or <c>(none)</c> when it has none.</summary>
	private static string ExtensionOf(string path)
	{
		string extension = Path.GetExtension(Normalise(path));
		return extension.Length == 0 ? "(none)" : extension.ToLowerInvariant();
	}

	/// <summary>The directory class of a path, or null when no listed directory names it.</summary>
	private static (string Label, string Reason)? DirectoryClass(string path)
	{
		string normalised = Normalise(path);
		foreach ((string prefix, string label, string reason) in DirectoryClasses)
		{
			if (normalised.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				return (label, reason);
			}
		}
		return null;
	}

	/// <summary>
	/// The census row a path belongs to: its extension, plus the directory class when the extension
	/// table has no entry. Grouping by extension alone let one sample decide a whole bucket — the
	/// 6,439 suffix-less files live in five directories and were reported under the first sample's
	/// reason. With the class in the key, every row is uniform and its sample is representative.
	/// </summary>
	private static (string Extension, string PathClass) FamilyKey(string path)
	{
		string extension = ExtensionOf(path);
		if (Readers.ContainsKey(extension) || NotRender.ContainsKey(extension))
		{
			return (extension, "");
		}
		return (extension, DirectoryClass(path)?.Label ?? "");
	}

	/// <summary>How a family is printed: the extension, or <c>(none):ui</c> when a directory names it.</summary>
	private static string FamilyLabel(string extension, string pathClass) =>
		pathClass.Length == 0 ? extension : $"{extension}:{pathClass}";

	/// <summary>
	/// The island folder of a path: the deepest ancestor directory that holds an <c>.a7minfo</c>.
	///
	/// <para><b>Why not a regex.</b> A hand-written pattern only matched
	/// <c>sessions/islands/pool/&lt;world&gt;/&lt;island&gt;</c>, which covered 243 of the shipped
	/// islands: the DLC scenario pools put the island directly under <c>pool/</c>
	/// (<c>dlc11/scenario03</c>), the campaign chapters put two levels under <c>islands/</c>
	/// (<c>campaign/moderate/chapter01</c>), and <c>dlc12/scenario04</c> uses <c>islands/colony01</c>.
	/// Deriving the folder from the shipped <c>.a7minfo</c> covers every island by construction, so a
	/// family that lives only in an unlisted layout cannot drop out of the census.</para>
	/// </summary>
	internal static string? IslandOwner(string path, HashSet<string> islandFolders)
	{
		string current = Normalise(path);
		int slash = current.LastIndexOf('/');
		while (slash > 0)
		{
			current = current[..slash];
			if (islandFolders.Contains(current))
			{
				return current;
			}
			slash = current.LastIndexOf('/');
		}
		return null;
	}

	/// <summary>Extension → the reader that consumes it.</summary>
	private static readonly Dictionary<string, string> Readers = new(StringComparer.OrdinalIgnoreCase)
	{
		[".a7m"] = "container: |rd3d.data + |gamedata.data members",
		[".a7minfo"] = "IslandCatalog / IslandSceneLoader (active grid, map source, editor version; MapSize is absent in the shipped islands)",
		[".a7me"] = "EditorLevelFile (editor level definition; extent cross-check)",
		[".data"] = "FileDbDocument (rd3d.data / gamedata.data members)",
		[".tmc"] = "Terrain mesh pages",
		[".ctt"] = "CHeightPage::DeserializeCTT (height pages)",
		[".dds"] = "IslandEditor.Dds",
		[".png"] = "PNG decode (map images, LUT)",
		[".rdm"] = "RdmMesh.Read",
		[".prp"] = "PropDescriptor / PropModels",
		[".cfg"] = "ObjectConfig",
		[".xml"] = "config readers (material set, ambient, enginesettings, assets)",
		[".fx"] = "shipped shader source (the viewer ports its rules to its own HLSL; it does not compile this file)",
		[".fxh"] = "shipped shader include",
		[".pfx"] = "post-effect chain (default.pfx)",
	};

	/// <summary>
	/// Extensions identified as <b>not a render input</b>, with the reason. This is a classification,
	/// not a dismissal: the file still appears in the CSV. Only what is in neither table is UNKNOWN.
	/// </summary>
	private static readonly Dictionary<string, string> NotRender = new(StringComparer.OrdinalIgnoreCase)
	{
		[".a7t"] = "RDA V2.2 session-world archive: one gamedata.data member, no rd3d.data (docs/anno1800/audit/SESSION-MAP-ARCHIVES-2026-11-07.md §1.1)",
		[".a7te"] = "session editor level, <AnnoEditorLevel> chunk-residency list (same doc §1.2)",
		[".a7tinfo"] = "session map template document, FileDB V2 root MapTemplate (same doc §1.3)",
		// Identified 2026-11-07 by dumping one shipped file of each family.
		[".rdp"] = "particle effect document: pseudo-XML header (<FrameCount>/<FrameTime>/<ParticleCount>/…) plus four CDATA tracks (P_Starts/P_Ends/P_Materials and T_Positions/T_Rotations/T_Scales/T_Colors); decoded by WaterfallParticleSystem, docs/anno1800/water/ANNO1800-WATER.md (old WATERFALL-EFFECT-DATA) (the viewer still has no particle pass)",
		[".a6cam"] = "camera sequence document; the one shipped file is the meta background camera (docs/anno1800/engine/CAMERA-SEQUENCES.md), not an island camera",
		[".g"] = "ANTLR grammar source for the UI script parser (data/config/gui/tcd.g begins \"grammar TCD;\"), a dev artifact",
		[".bin"] = "auxiliary data: street/decal blobs (512 B), the UI infotips FileDB export, and the speech-to-text language model (header \"Trie Language Model\")",
		[".wem"] = "Wwise audio sample",
		[".bnk"] = "Wwise sound bank",
		[".mem_bnk"] = "Wwise memory sound bank",
		[".bk2"] = "Bink video",
		[".bik"] = "Bink video",
		[".fxb"] = "precompiled DXBC compute shader (FSR EASU / RCAS, DX11+DX12, fp16/fp32) for data/shaders/binaries",
		[".fxo"] = "compiled effect container; only printable strings are harvested (NameCatalog), the pass table and bytecode inside are not parsed",
		// Readers decompiled 2026-11-07 (docs: %TEMP%\opencode\fmtreaders\FORMAT-READERS-REPORT.md).
		[".ifo"] = "text <Info> bounding boxes / blockers; reader FUN_141dff700 + FUN_140ca9660; no render input",
		[".bfg"] = "binary Config document: the model tree is read from the text .cfg sibling; the baked voxel GI it also carries has no consumer in the viewer (reader FUN_141e570d0)",
		[".brp"] = "binary Prop document: the display data is read from the text .prp sibling; a lone .brp (rock_coast_01 was dumped) is only Prop/ProbeGrid SH probes, no mesh",
		[".fc"] = "text <DummyRoot> feedback/spline dummies; reader FUN_140cab680; no render input",
		[".py"] = "Python runtime script",
		[".pyc"] = "Python bytecode",
		[".pyw"] = "Python runtime script",
		[".pypredef"] = "Python type stubs",
		[".ctypes"] = "Python ctypes data",
		[".types"] = "Python type data",
		[".whl"] = "Python wheel",
		[".zip"] = "Python package archive",
		[".tar"] = "archive",
		[".pickle"] = "Python pickle",
		[".fish"] = "shell data (Python distlib)",
		[".hcom"] = "legacy audio sample",
		[".lua"] = "Lua script (UI/scenario)",
		[".json"] = "UI/CEF data",
		[".js"] = "CEF JavaScript",
		[".css"] = "CEF stylesheet",
		[".less"] = "CEF stylesheet source",
		[".html"] = "CEF page",
		[".eot"] = "font",
		[".woff"] = "font",
		[".woff2"] = "font",
		[".ttf"] = "font",
		[".ico"] = "icon",
		[".gif"] = "image, UI only",
		[".jpg"] = "image, UI only",
		[".bmp"] = "image, UI only",
		[".tiff"] = "image, UI only",
		[".webp"] = "image, UI only",
		[".svg"] = "image, UI only",
		[".ani"] = "Windows animated cursor",
		[".portraitcam"] = "portrait camera definition (UI)",
		[".portraitcamleft"] = "portrait camera definition (UI)",
		[".portraitcamright"] = "portrait camera definition (UI)",
		[".portraitcamlef"] = "portrait camera definition (UI)",
		[".txt"] = "text/config data",
		[".md"] = "documentation",
		[".rst"] = "documentation",
		[".csv"] = "tabular data",
		[".ini"] = "configuration",
		[".yml"] = "configuration",
		[".dat"] = "data table (imageinfos)",
		[".db"] = "checksum database",
		[".checksum"] = "file integrity digest",
		[".crl"] = "certificate revocation list",
		[".pem"] = "certificate",
		[".exe"] = "shipped binary",
		[".dll"] = "shipped library",
		[".bat"] = "launcher script",
		[".eslintrc"] = "lint configuration",
		[".gitignore"] = "repository metadata",
		[".out"] = "build output",
		[".params"] = "build parameters",
		[".def"] = "module definition",
		[".dict"] = "dictionary data",
		[".sample"] = "sample data",
		[".tmpl"] = "template",
		[".dectest"] = "Python decimal test data",
		[".0"] = "certificate",
		[".wav"] = "audio",
		[".aif"] = "audio",
		[".aifc"] = "audio",
		[".aiff"] = "audio",
		[".au"] = "audio",
		[".voc"] = "audio",
		[".sndt"] = "audio",
		[".8svx"] = "audio",
		[".pck"] = "package data",
		// Python test-data and OS artefacts that ship inside data/script/lib.
		[".vbs"] = "Python distlib test script",
		[".ps1"] = "Python venv activation script",
		[".csh"] = "Python venv activation script",
		[".icns"] = "icon, UI only",
		[".ttc"] = "font collection",
		[".exr"] = "Python test image (imghdr data)",
		[".pbm"] = "Python test image (imghdr data)",
		[".pgm"] = "Python test image (imghdr data)",
		[".ppm"] = "Python test image (imghdr data)",
		[".ras"] = "Python test image (imghdr data)",
		[".sgi"] = "Python test image (imghdr data)",
		[".xbm"] = "Python test image (imghdr data)",
		[".1"] = "Python cfgparser test data",
		[".2"] = "Python cfgparser test data",
		[".3"] = "Python cfgparser test data",
	};


	/// <summary>
	/// Bytes read for content sniffing. The longest magic this checks is <c>Resource File V2.2</c>
	/// (18 bytes), so the window is 32 with headroom. It is a sniff window, not a cap on any shipped
	/// asset; the read is a prefix (<see cref="RdaFileSystemReader.ReadPrefix"/>), though a compressed
	/// member is decoded in full by that call.
	/// </summary>
	private const int MagicSniffBytes = 32;

	/// <summary>Content sniffing, so an unknown extension can be classified by its bytes, not its name.</summary>
	internal static string Magic(ReadOnlySpan<byte> head)
	{
		if (head.Length >= 4)
		{
			if (head[0] == 'D' && head[1] == 'D' && head[2] == 'S' && head[3] == ' ') return "DDS";
			if (head[0] == 0x89 && head[1] == 'P' && head[2] == 'N' && head[3] == 'G') return "PNG";
			// Wwise .wem is little-endian RIFF; the big-endian RIFX form also ships.
			if (head[0] == 'R' && head[1] == 'I' && head[2] == 'F' && head[3] == 'F') return "Wwise RIFF";
			if (head[0] == 'R' && head[1] == 'I' && head[2] == 'F' && head[3] == 'X') return "Wwise RIFX";
			if (head[0] == '_' && head[1] == 'C' && head[2] == 'T' && head[3] == 'T') return "CCTT page";
			if (head[0] == 'K' && head[1] == 'B' && head[2] == '2') return "Bink KB2";
			if (head[0] == 'B' && head[1] == 'I' && head[2] == 'K') return "Bink BIK";
			if (head[0] == 'P' && head[1] == 'K' && head[2] == 3 && head[3] == 4) return "zip";
			if (head[0] == 'M' && head[1] == 'Z') return "PE";
			if (head[0] == 0x78 && (head[1] == 0x9C || head[1] == 0xDA || head[1] == 0x01)) return "zlib";
			if (head[0] == '<' && (head[1] == '?' || head[1] == '!')) return "XML";
		}
		if (head.Length >= 18 && head[..18].SequenceEqual("Resource File V2.2"u8)) return "RDA V2.2";
		// FileDB documents start with a small version word and a tag count. Shipped documents use
		// V1 (.a6cam) and V2 (rd3d.data / gamedata.data), so the window is 1..4; the trailing '?'
		// says this is a sniff, not an identification.
		if (head.Length >= 8)
		{
			uint version = BinaryPrimitives.ReadUInt32LittleEndian(head[..4]);
			uint tags = BinaryPrimitives.ReadUInt32LittleEndian(head.Slice(4, 4));
			if (version is >= 1 and <= 4 && tags is > 0 and < 0x10000) return "FileDB?";
		}
		// "raw" is a category, not evidence: keep the bytes so an UNKNOWN can be identified from
		// the artifact alone.
		return "raw " + Convert.ToHexString(head).ToLowerInvariant();
	}

	/// <summary>
	/// Files this build has examined and cannot identify, with the evidence and the exact count.
	/// The entry is exact on purpose: a second file of the same extension is a new unknown and
	/// still fails the census, so the list cannot hide a regression.
	/// </summary>
	private static readonly (string Path, long Bytes, string Evidence)[] KnownUnknowns =
	{
		("data/config/game/2052503.sp", 409,
			"409 B length-prefixed opaque blob (8d 01 00 00 00 00 2f 73 57 2f …); no zlib/PNG/DDS/FileDB magic; no .sp string in Anno1800.exe"),
	};

	/// <summary>
	/// True when this family is the documented unknown. Path and byte length must both match, so a
	/// second file of the same extension, or a replaced file at the same path, still fails.
	/// </summary>
	internal static bool IsKnownUnknown(string? sample, long bytes) =>
		sample != null && KnownUnknowns.Any(k =>
			k.Bytes == bytes && string.Equals(Normalise(k.Path), Normalise(sample), StringComparison.OrdinalIgnoreCase));

	/// <summary>
	/// The container member names this build reads. A third name is a format nobody has identified:
	/// it fails the census instead of hiding behind the container's single <c>READ</c> row.
	/// </summary>
	private static readonly string[] KnownContainerMembers = { "rd3d.data", "gamedata.data" };

	/// <summary>Classifies one extension: READ (with the reader), NOT RENDER (with the reason) or UNKNOWN.</summary>
	internal static (string Status, string Detail) Classify(string extension) => Classify(extension, null);

	/// <summary>
	/// Classifies one file family. The extension decides first; when it is not in either table the
	/// path decides, because a directory names its subsystem even when the file carries no suffix
	/// (<c>data/ui/studio/generated/&lt;guid&gt;</c>, <c>data/script/…</c>, <c>data/sound/…</c>).
	/// Only what neither the extension nor the path explains stays UNKNOWN.
	/// </summary>
	internal static (string Status, string Detail) Classify(string extension, string? samplePath)
	{
		if (Readers.TryGetValue(extension, out string? reader))
		{
			return ("READ", reader);
		}
		if (NotRender.TryGetValue(extension, out string? reason))
		{
			return ("NOT RENDER", reason);
		}
		if (samplePath != null && DirectoryClass(samplePath) is { } directory)
		{
			return ("NOT RENDER", directory.Reason);
		}
		return ("UNKNOWN", "");
	}

	/// <summary>
	/// The archive root. <c>&lt;game&gt;\maindata</c> is the shipped layout; a folder that already is
	/// the data root is accepted only when <c>maindata</c> is absent, and the choice is printed so a
	/// run cannot silently read a different source.
	/// </summary>
	private static string ArchiveRoot(string gameFolder)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (Directory.Exists(maindata))
		{
			return maindata;
		}
		Console.WriteLine($"NOT FOUND  {maindata} — reading {gameFolder} as the archive root");
		return gameFolder;
	}

	/// <summary>
	/// Archive index -1 marks a file stored inside file.db itself (resident, entry flag 4: 5,278 files in
	/// this install, the file.db header's own count), not in an .rda. It used to print as
	/// "archive -1", which made the headline read 39 archives when 38 ship.
	/// </summary>
	private const string ResidentArchiveLabel = "file.db (resident)";

	private static string ArchiveLabelOutsideList(int archive) =>
		archive == -1 ? ResidentArchiveLabel : $"archive {archive} (not in the archive list)";

	/// <summary>
	/// The same census, split by archive file, so a family that only appears in one <c>dataN.rda</c> or
	/// in a locale archive cannot hide inside the global totals.
	/// </summary>
	public static int RunByArchive(string gameFolder, string? outPath)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = ArchiveRoot(gameFolder);

		if (!GameFileDatabase.Exists(maindata))
		{
			Console.WriteLine($"NOT FOUND  {GameFileDatabase.PathOf(maindata)}");
			return 2;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);

		Dictionary<(string Archive, string Extension, string PathClass), (long Files, long Bytes, string Sample)> cells = new();
		Dictionary<string, (long Files, long Bytes)> totals = new(StringComparer.OrdinalIgnoreCase);
		foreach (RdaFileSystemEntry entry in index.Files)
		{
			string archive = entry.Archive >= 0 && entry.Archive < database.ArchiveNames.Count
				? database.ArchiveNames[entry.Archive]
				: ArchiveLabelOutsideList(entry.Archive);
			(string extension, string pathClass) = FamilyKey(entry.Path);
			(string, string, string) key = (archive, extension, pathClass);
			(long Files, long Bytes, string Sample) cell = cells.GetValueOrDefault(key);
			cells[key] = (cell.Files + 1, cell.Bytes + entry.Entry.Size, cell.Sample ?? entry.Path);
			(long Files, long Bytes) total = totals.GetValueOrDefault(archive);
			totals[archive] = (total.Files + 1, total.Bytes + entry.Entry.Size);
		}

		List<string> csv = new() { "archive,extension,pathClass,files,bytes,status,reader_or_reason,sample" };
		int unknown = 0;
		int knownUnknown = 0;
		foreach (KeyValuePair<(string Archive, string Extension, string PathClass), (long Files, long Bytes, string Sample)> cell in cells
			.OrderBy(c => c.Key.Archive, StringComparer.Ordinal)
			.ThenBy(c => c.Key.Extension, StringComparer.Ordinal)
			.ThenBy(c => c.Key.PathClass, StringComparer.Ordinal))
		{
			(string status, string detail) = Classify(cell.Key.Extension, cell.Value.Sample);
			if (status == "UNKNOWN")
			{
				unknown++;
				if (IsKnownUnknown(cell.Value.Sample, cell.Value.Bytes))
				{
					knownUnknown++;
				}
			}
			csv.Add(string.Join(",",
				cell.Key.Archive,
				cell.Key.Extension,
				cell.Key.PathClass,
				cell.Value.Files,
				cell.Value.Bytes,
				status,
				"\"" + detail.Replace("\"", "\"\"") + "\"",
				"\"" + (cell.Value.Sample ?? "").Replace("\"", "\"\"") + "\""));
		}

		int rdaArchives = totals.Keys.Count(a => a != ResidentArchiveLabel);
		long residentFiles = totals.TryGetValue(ResidentArchiveLabel, out (long Files, long Bytes) resident) ? resident.Files : 0;
		Console.WriteLine($"archives {rdaArchives} .rda + {residentFiles:N0} file(s) resident in file.db  files {totals.Values.Sum(t => t.Files):N0}  bytes {totals.Values.Sum(t => t.Bytes):N0}  UNKNOWN families {unknown}");
		foreach (KeyValuePair<string, (long Files, long Bytes)> archive in totals.OrderBy(a => a.Key, StringComparer.Ordinal))
		{
			List<string> archiveUnknown = cells
				.Where(c => c.Key.Archive == archive.Key && Classify(c.Key.Extension, c.Value.Sample).Status == "UNKNOWN")
				.Select(c => $"{FamilyLabel(c.Key.Extension, c.Key.PathClass)}:{c.Value.Files}")
				.OrderBy(s => s, StringComparer.Ordinal)
				.ToList();
			Console.WriteLine($"  {archive.Key,-16} {archive.Value.Files,8:N0} file(s)  {archive.Value.Bytes,14:N0} B  {(archiveUnknown.Count == 0 ? "no UNKNOWN family" : "UNKNOWN " + string.Join(" ", archiveUnknown))}");
		}

		// Duplicate paths across .rda files are a property of the archive directories, not of the
		// file index: index.Files holds one live record per path, so a shadowed copy is already
		// invisible here. `SequenceCore --latest-audit` is the command that reads every directory
		// and reports stale/missing occurrences; this census does not pretend to duplicate it.

		if (outPath != null)
		{
			File.WriteAllLines(outPath, csv);
			Console.WriteLine($"csv    -> {outPath}");
		}
		// A new UNKNOWN family fails the command; a documented one passes at its documented count.
		int unexpectedUnknown = unknown - knownUnknown;
		Console.WriteLine(unexpectedUnknown == 0
			? $"PASS  every family is classified ({knownUnknown} documented unknown)"
			: $"FAIL  {unexpectedUnknown} new UNKNOWN family(ies) — identify them or classify them with evidence");
		return unexpectedUnknown == 0 ? 0 : 1;
	}

	public static int Run(string gameFolder, string? outPath)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = ArchiveRoot(gameFolder);

		if (!GameFileDatabase.Exists(maindata))
		{
			Console.WriteLine($"NOT FOUND  {GameFileDatabase.PathOf(maindata)}");
			return 2;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();

		Dictionary<(string Extension, string PathClass), (long Files, long Bytes, string Sample)> byFamily = new();
		HashSet<string> extensions = new(StringComparer.OrdinalIgnoreCase);
		// The per-island table keeps a sample path too: a suffix-less file is classified by its
		// directory, so the island check has to apply the same rule as the global one.
		Dictionary<string, Dictionary<(string Extension, string PathClass), (int Files, string Sample)>> byIsland = new(StringComparer.OrdinalIgnoreCase);

		// An island folder is the directory that holds a shipped .a7minfo, whatever its layout.
		HashSet<string> islandFolders = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, int> islandFolderCounts = new(StringComparer.OrdinalIgnoreCase);
		int a7minfoCount = 0;
		foreach (RdaFileSystemEntry entry in index.Files)
		{
			string path = Normalise(entry.Path);
			if (path.EndsWith(".a7minfo", StringComparison.OrdinalIgnoreCase))
			{
				a7minfoCount++;
				int slash = path.LastIndexOf('/');
				if (slash > 0)
				{
					string folder = path[..slash];
					islandFolders.Add(folder);
					islandFolderCounts[folder] = islandFolderCounts.GetValueOrDefault(folder) + 1;
				}
			}
		}

		long totalFiles = 0;
		long totalBytes = 0;
		// A .a7m is a container: the render data lives in its members, not in the container bytes.
		// Count every member name so a member nobody reads cannot hide behind the container's
		// single READ row.
		Dictionary<string, (long Files, string Sample)> containerMembers = new(StringComparer.OrdinalIgnoreCase);
		// Owner lookup is per directory: 442k files share a few thousand directories, so the
		// ancestor walk runs once per directory, not once per file.
		Dictionary<string, string?> ownerByDirectory = new(StringComparer.OrdinalIgnoreCase);
		foreach (RdaFileSystemEntry entry in index.Files)
		{
			// The member separator is '|' in the index path, so read it from the raw path: Normalise
			// folds it to '/' for directory handling.
			int bar = entry.Path.LastIndexOf('|');
			if (bar >= 0 && bar + 1 < entry.Path.Length)
			{
				string member = entry.Path[(bar + 1)..];
				(long Files, string Sample) cell = containerMembers.GetValueOrDefault(member);
				containerMembers[member] = (cell.Files + 1, cell.Sample ?? entry.Path);
			}
			(string Extension, string PathClass) family = FamilyKey(entry.Path);
			extensions.Add(family.Extension);
			(long Files, long Bytes, string Sample) current = byFamily.GetValueOrDefault(family);
			byFamily[family] = (current.Files + 1, current.Bytes + entry.Entry.Size, current.Sample ?? entry.Path);
			totalFiles++;
			totalBytes += entry.Entry.Size;

			string directory = Path.GetDirectoryName(Normalise(entry.Path)) ?? "";
			if (!ownerByDirectory.TryGetValue(directory, out string? folder))
			{
				folder = IslandOwner(entry.Path, islandFolders);
				ownerByDirectory[directory] = folder;
			}
			if (folder != null)
			{
				if (!byIsland.TryGetValue(folder, out Dictionary<(string Extension, string PathClass), (int Files, string Sample)>? counts))
				{
					counts = new Dictionary<(string Extension, string PathClass), (int Files, string Sample)>();
					byIsland[folder] = counts;
				}
				(int Files, string Sample) islandCell = counts.GetValueOrDefault(family);
				counts[family] = (islandCell.Files + 1, islandCell.Sample ?? entry.Path);
			}
		}

		List<string> csv = new()
		{
			"extension,pathClass,files,bytes,status,reader_or_reason,magic,sample",
		};
		int unknown = 0;
		int knownUnknown = 0;
		int notRead = 0;
		int sampleFailures = 0;
		List<string> unknownLines = new();
		Span<byte> head = stackalloc byte[MagicSniffBytes];
		foreach (KeyValuePair<(string Extension, string PathClass), (long Files, long Bytes, string Sample)> pair in byFamily
			.OrderByDescending(p => p.Value.Files)
			.ThenBy(p => p.Key.Extension, StringComparer.Ordinal)
			.ThenBy(p => p.Key.PathClass, StringComparer.Ordinal))
		{
			string label = FamilyLabel(pair.Key.Extension, pair.Key.PathClass);
			(string status, string detail) = Classify(pair.Key.Extension, pair.Value.Sample);
			if (status == "UNKNOWN")
			{
				unknown++;
				if (IsKnownUnknown(pair.Value.Sample, pair.Value.Bytes))
				{
					knownUnknown++;
				}
			}
			else if (status == "NOT RENDER") notRead++;

			string magic = "";
			if (pair.Value.Sample == null)
			{
				sampleFailures++;
				magic = "no sample";
			}
			else if (!index.TryFind(pair.Value.Sample, out RdaFileSystemEntry sample))
			{
				sampleFailures++;
				magic = "sample not in index";
			}
			else
			{
				try
				{
					int count = reader.ReadPrefix(sample, head);
					magic = Magic(head[..count]);
				}
				catch (Exception ex)
				{
					// A sample that cannot be read is a finding, not a blank cell, and it fails the
					// command: the census cannot claim coverage it did not get.
					sampleFailures++;
					magic = "read failed: " + ex.GetType().Name + ": " + ex.Message.Replace(",", ";");
				}
			}
			if (status != "READ")
			{
				unknownLines.Add($"  {status,-11} {label,-20} {pair.Value.Files,7:N0} file(s)  {pair.Value.Bytes,14:N0} B  {magic,-40}  {pair.Value.Sample}");
			}
			csv.Add(string.Join(",",
				pair.Key.Extension,
				pair.Key.PathClass,
				pair.Value.Files,
				pair.Value.Bytes,
				status,
				"\"" + detail.Replace("\"", "\"\"") + "\"",
				"\"" + magic.Replace("\"", "\"\"") + "\"",
				"\"" + (pair.Value.Sample ?? "").Replace("\"", "\"\"") + "\""));
		}

		Console.WriteLine($"files {totalFiles:N0}  bytes {totalBytes:N0}  extensions {extensions.Count}  families {byFamily.Count}  READ {byFamily.Count - unknown - notRead}  NOT RENDER {notRead}  UNKNOWN {unknown} ({knownUnknown} documented, {unknown - knownUnknown} new)  sample failures {sampleFailures}");
		Console.WriteLine("every family that is not READ (magic is taken from a real file, so an UNKNOWN can be classified by content):");
		foreach (string line in unknownLines)
		{
			Console.WriteLine(line);
		}

		int unreadIslands = byIsland.Count(p => p.Value.Any(c => Classify(c.Key.Extension, c.Value.Sample).Status == "UNKNOWN"));
		int multiIslandFolders = islandFolderCounts.Count(pair => pair.Value > 1);
		Console.WriteLine($"island folders {byIsland.Count}  .a7minfo islands {a7minfoCount}  folders holding more than one .a7minfo {multiIslandFolders}  folders carrying an UNKNOWN family {unreadIslands}");

		// The global census can hide a family that only occurs inside an island folder. Aggregate the
		// per-island table and print every family that is not READ, with the islands that carry it:
		// that is the list of shipped island data this build does not consume.
		Dictionary<(string Extension, string PathClass), (HashSet<string> Islands, long Files, string Sample)> islandFamilies = new();
		foreach (KeyValuePair<string, Dictionary<(string Extension, string PathClass), (int Files, string Sample)>> island in byIsland)
		{
			foreach (KeyValuePair<(string Extension, string PathClass), (int Files, string Sample)> family in island.Value)
			{
				if (Classify(family.Key.Extension, family.Value.Sample).Status == "READ")
				{
					continue;
				}
				(HashSet<string> Islands, long Files, string Sample) cell = islandFamilies.GetValueOrDefault(family.Key);
				cell.Islands ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				cell.Islands.Add(island.Key);
				islandFamilies[family.Key] = (cell.Islands, cell.Files + family.Value.Files, cell.Sample ?? family.Value.Sample);
			}
		}
		Console.WriteLine($"families inside island folders that are not READ: {islandFamilies.Count}");
		foreach (KeyValuePair<(string Extension, string PathClass), (HashSet<string> Islands, long Files, string Sample)> family in islandFamilies.OrderByDescending(f => f.Value.Files))
		{
			(string status, string detail) = Classify(family.Key.Extension, family.Value.Sample);
			string label = FamilyLabel(family.Key.Extension, family.Key.PathClass);
			Console.WriteLine($"  {status,-11} {label,-20} {family.Value.Files,7:N0} file(s)  on {family.Value.Islands.Count,3} island folder(s)  {detail}  e.g. {family.Value.Sample}");
		}

		string[] unexpectedMembers = containerMembers.Keys
			.Where(member => !KnownContainerMembers.Contains(member, StringComparer.OrdinalIgnoreCase))
			.ToArray();
		Console.WriteLine($"container members: {containerMembers.Count} distinct name(s), {unexpectedMembers.Length} unexpected");
		foreach (KeyValuePair<string, (long Files, string Sample)> member in containerMembers.OrderByDescending(m => m.Value.Files))
		{
			Console.WriteLine($"  {member.Key,-24} {member.Value.Files,7:N0} member(s)  e.g. {member.Value.Sample}");
		}
		if (unexpectedMembers.Length > 0)
		{
			Console.WriteLine($"FAIL  container member(s) no reader covers: {string.Join(", ", unexpectedMembers)} — identify them or classify them with evidence");
		}

		if (outPath != null)
		{
			File.WriteAllLines(outPath, csv);
			Console.WriteLine($"csv    -> {outPath}");
		}
		// Same contract as the per-archive census: a new UNKNOWN family, an unreadable sample or a
		// container member no reader covers fails the command. A documented unknown passes, but only
		// at its documented file count.
		int unexpectedUnknown = unknown - knownUnknown;
		bool pass = unexpectedUnknown == 0 && sampleFailures == 0 && unexpectedMembers.Length == 0;
		Console.WriteLine(pass
			? $"PASS  every family is classified ({knownUnknown} documented unknown)"
			: $"FAIL  {unexpectedUnknown} new UNKNOWN family(ies), {sampleFailures} unreadable sample(s), {unexpectedMembers.Length} unexpected container member(s) — identify them or classify them with evidence");
		return pass ? 0 : 1;
	}
}




