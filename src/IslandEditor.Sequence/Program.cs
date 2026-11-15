using System.Globalization;
using System.Text;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

// Sequence core: reads the game only in the engine's order and prints what it resolved.
// No island list, no ambient table, no material-set table: every path comes from file.db,
// every name comes from the island document, every type comes from the shipped schema.
internal static class Program
{
	private static int Main(string[] args)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		// The command handlers below dereference args[0], so the guard has to be the first statement:
		// without it a zero-argument run threw IndexOutOfRange instead of printing usage.
		if (args.Length == 0)
		{
			PrintUsage();
			return 2;
		}
		if (args.Length >= 2 && string.Equals(args[0], "--stream", StringComparison.OrdinalIgnoreCase))
		{
			return StreamingSequence.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--boot", StringComparison.OrdinalIgnoreCase))
		{
			return GameBootSequence.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 1 && string.Equals(args[0], "--engine-ini", StringComparison.OrdinalIgnoreCase))
		{
			return DumpEngineIni(args.Length > 1 ? args[1] : EngineIni.DefaultPath);
		}
		if (args.Length >= 1 && string.Equals(args[0], "--save", StringComparison.OrdinalIgnoreCase))
		{
			if (args.Length < 2)
			{
				Console.WriteLine("usage: SequenceCore --save <path to .a7s>");
				return 2;
			}
			return DumpSavegame(Path.GetFullPath(args[1]));
		}
		if (args.Length >= 2 && string.Equals(args[0], "--linkage", StringComparison.OrdinalIgnoreCase))
		{
			return LinkageAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--managers", StringComparison.OrdinalIgnoreCase))
		{
			return ManagerCatalog.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 4 && string.Equals(args[0], "--dump-island", StringComparison.OrdinalIgnoreCase))
		{
			return IslandDump.Run(Path.GetFullPath(args[1]), args[2], Path.GetFullPath(args[3]));
		}
		if (args.Length >= 3 && string.Equals(args[0], "--decode-xml", StringComparison.OrdinalIgnoreCase))
		{
			return SessionXmlDecode.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
		}
		if (args.Length >= 2 && string.Equals(args[0], "--corpus", StringComparison.OrdinalIgnoreCase))
		{
			return IslandCorpus.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--island-audit", StringComparison.OrdinalIgnoreCase))
		{
			return IslandGeometryAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--island-data-audit", StringComparison.OrdinalIgnoreCase))
		{
			return IslandDataAudit.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--water-audit", StringComparison.OrdinalIgnoreCase))
		{
			return IslandWaterAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--waterfalls", StringComparison.OrdinalIgnoreCase))
		{
			// The shipped waterfall effect data: every *waterfall* .cfg, the .rdp documents it names,
			// their decoded streams, and how many islands place one.
			return WaterfallEffectAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--water-splines", StringComparison.OrdinalIgnoreCase))
		{
			return IslandWaterSplines.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 4 && string.Equals(args[0], "--scene-capture", StringComparison.OrdinalIgnoreCase))
		{
			return SceneCapture.Run(Path.GetFullPath(args[1]), args[2], Path.GetFullPath(args[3]));
		}
		if (args.Length >= 2 && string.Equals(args[0], "--dump-settings", StringComparison.OrdinalIgnoreCase))
		{
			return SettingsDump.Settings(Path.GetFullPath(args[1]));
		}
		if (args.Length >= 2 && string.Equals(args[0], "--dump-camera", StringComparison.OrdinalIgnoreCase))
		{
			return SettingsDump.Camera(Path.GetFullPath(args[1]));
		}
		if (args.Length >= 3 && string.Equals(args[0], "--fxo-audit", StringComparison.OrdinalIgnoreCase))
		{
			return FxoDocumentAudit.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
		}
		if (args.Length >= 2 && string.Equals(args[0], "--shader-audit", StringComparison.OrdinalIgnoreCase))		{
			string? csv = null;
			List<string> entries = new();
			for (int i = 2; i < args.Length; i++)
			{
				if (string.Equals(args[i], "--csv", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
				{
					csv = args[++i];
				}
				else
				{
					entries.Add(args[i]);
				}
			}
			if (entries.Count == 0)
			{
				entries.Add("vsWaterFFT");
				entries.Add("psWaterFFT");
			}
			return ShaderAudit.Run(Path.GetFullPath(args[1]), csv, entries);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--scale-audit", StringComparison.OrdinalIgnoreCase))
		{
			return IslandScaleAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
		}
		if (string.Equals(args[0], "--island-files", StringComparison.OrdinalIgnoreCase))
		{
			if (args.Length < 2)
			{
				Console.WriteLine("usage: SequenceCore --island-files <gameFolder> [csv]");
				return 2;
			}
			return IslandFileAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (string.Equals(args[0], "--archive-files", StringComparison.OrdinalIgnoreCase))
		{
			if (args.Length < 2)
			{
				Console.WriteLine("usage: SequenceCore --archive-files <gameFolder> [csv]");
				return 2;
			}
			return IslandFileAudit.RunByArchive(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (string.Equals(args[0], "--xml-audit", StringComparison.OrdinalIgnoreCase))
		{
			if (args.Length < 2)
			{
				Console.WriteLine("usage: SequenceCore --xml-audit <gameFolder> [csv] [archiveIndex]");
				return 2;
			}
			int? archive = null;
			string? csv = args.Length > 2 ? args[2] : null;
			if (args.Length == 3 && int.TryParse(args[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int bareIndex))
			{
				// `--xml-audit <game> 5` reads naturally as the archive index; do not write a CSV
				// file literally named 5.
				archive = bareIndex;
				csv = null;
			}
			if (args.Length > 3)
			{
				// A mistyped filter must not silently run the whole install.
				if (!int.TryParse(args[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int archiveIndex))
				{
					Console.WriteLine($"invalid archive index '{args[3]}' — usage: SequenceCore --xml-audit <gameFolder> [csv] [archiveIndex]");
					return 2;
				}
				archive = archiveIndex;
			}
			return XmlAudit.Run(Path.GetFullPath(args[1]), csv, archive);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--editor-level-audit", StringComparison.OrdinalIgnoreCase))
		{
			return EditorLevelAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--island-refs", StringComparison.OrdinalIgnoreCase))
		{
			return IslandReferenceAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--validate-island", StringComparison.OrdinalIgnoreCase))
		{
			return IslandPortValidator.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--sessions", StringComparison.OrdinalIgnoreCase))
		{
			return SessionAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--names", StringComparison.OrdinalIgnoreCase))
		{
			return NameCatalog.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--verify-all", StringComparison.OrdinalIgnoreCase))
		{
			return IndexAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--island-origin", StringComparison.OrdinalIgnoreCase))
		{
			string originFolder = Path.GetFullPath(args[1]);
			string originMaindata = Path.Combine(originFolder, "maindata");
			if (!Directory.Exists(originMaindata))
			{
				originMaindata = originFolder;
			}
			using GameFileDatabase originDb = GameFileDatabase.Open(originMaindata);
			RdaFileSystem originIndex = RdaFileSystem.FromFileDatabase(originDb);
			string? originBundle = IslandSelection.Resolve(originIndex.Files.Select(file => file.Path), args[2], out string? originProblem);
			if (originBundle == null)
			{
				Console.WriteLine(originProblem);
				return 1;
			}
			GameIsland originIsland = GameIsland.Open(originIndex, originBundle);
			originIndex.TryFind(originBundle, out RdaFileSystemEntry bundleEntry);
			Console.WriteLine($"bundle  archive {bundleEntry.Archive,2} {Path.GetFileName(originDb.Archives[bundleEntry.Archive].Path),-12} off {bundleEntry.Entry.Offset,12:N0}  {originBundle}");
			foreach (IGrouping<int, GameIslandPage> group in originIsland.Pages.GroupBy(page => page.Archive).OrderBy(group => group.Key))
			{
				string name = group.Key >= 0 && group.Key < originDb.Archives.Count ? Path.GetFileName(originDb.Archives[group.Key].Path) : $"resident:{group.Key}";
				Console.WriteLine($"pages   archive {group.Key,2} {name,-12} {group.Count(),5:N0} page(s)  levels {string.Join(",", group.Select(page => page.Level).Distinct().Order())}");
			}
			// No shipped field marks an archive as base or patch: file.db lists them in ArchiveFiles
			// order and the engine trusts that order (docs/anno1800/engine/ARCHIVE-ORDER.md:26-28). The data-derived
			// statement is therefore only whether a page lives in an archive later than the one that
			// owns the bundle; the archive ordinals themselves are printed per group above.
			int laterPages = originIsland.Pages.Count(page => page.Archive > bundleEntry.Archive);
			Console.WriteLine($"pages in an archive later than the bundle: {laterPages:N0}/{originIsland.Pages.Count:N0}  (ArchiveFiles order; no shipped field marks base vs patch)");
			return 0;
		}
		if (args.Length >= 2 && string.Equals(args[0], "--latest-audit", StringComparison.OrdinalIgnoreCase))
		{
			string latestFolder = Path.GetFullPath(args[1]);
			string latestMaindata = Path.Combine(latestFolder, "maindata");
			if (!Directory.Exists(latestMaindata))
			{
				latestMaindata = latestFolder;
			}
			using GameFileDatabase latestDb = GameFileDatabase.Open(latestMaindata);
			RdaArchiveStamp[] stamps = latestDb.Archives.Select(stamp => RdaArchiveStamp.Of(stamp.Path)).ToArray();
			RdaDirectory[] directories = new RdaDirectory[stamps.Length];
			Parallel.For(0, stamps.Length, i =>
			{
				using RdaByteSource source = RdaByteSource.Map(stamps[i].Path);
				directories[i] = RdaDirectory.Read(source);
			});

			Dictionary<string, List<int>> occurrences = new(StringComparer.OrdinalIgnoreCase);
			for (int i = 0; i < directories.Length; i++)
			{
				foreach (RdaEntry entry in directories[i].Entries)
				{
					if (entry.IsDeleted)
					{
						occurrences.Remove(entry.Path);
						continue;
					}
					if (!occurrences.TryGetValue(entry.Path, out List<int>? list))
					{
						list = new List<int>();
						occurrences[entry.Path] = list;
					}
					list.Add(i);
				}
			}

			int checkedFiles = 0;
			int stale = 0;
			int missing = 0;
			int residentSkipped = 0;
			List<string> staleExamples = new();
			foreach (RdaFileSystemEntry file in latestDb.Files)
			{
				if (file.Archive < 0)
				{
					residentSkipped++;
					continue;
				}
				string lookup = file.Path;
				int bar = lookup.LastIndexOf('|');
				if (bar > 0)
				{
					lookup = lookup[..bar];
				}
				checkedFiles++;
				if (!occurrences.TryGetValue(lookup, out List<int>? archives))
				{
					missing++;
					if (staleExamples.Count < 30) staleExamples.Add($"missing-in-archives  {file.Path}");
					continue;
				}
				int newest = archives.Max();
				if (file.Archive != newest)
				{
					stale++;
					if (staleExamples.Count < 30)
					{
						string dbName = file.Archive < stamps.Length ? Path.GetFileName(stamps[file.Archive].Path) : $"resident:{file.Archive}";
						string newestName = Path.GetFileName(stamps[newest].Path);
						staleExamples.Add($"stale  {file.Path}  file.db {dbName}  newest {newestName}  archives [{string.Join(",", archives)}]");
					}
				}
			}

			Console.WriteLine($"archives {stamps.Length:N0}  checked {checkedFiles:N0}  resident skipped {residentSkipped:N0}");
			Console.WriteLine($"stale {stale:N0}  missing {missing:N0}");
			foreach (string example in staleExamples)
			{
				Console.WriteLine($"  {example}");
			}

			int[] bundlesByArchive = new int[stamps.Length];
			int[] pagesByArchive = new int[stamps.Length];
			// No shipped field marks an archive as base or patch; file.db only gives ArchiveFiles
			// order (docs/anno1800/engine/ARCHIVE-ORDER.md:26-28). So the derived relation is "a page in an archive
			// later than the one that owns its bundle", never a literal archive ordinal.
			Dictionary<string, int> bundleArchiveOf = new(StringComparer.OrdinalIgnoreCase);
			foreach (RdaFileSystemEntry file in latestDb.Files)
			{
				if (file.Archive < 0 || !file.Path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				bundlesByArchive[file.Archive]++;
				bundleArchiveOf[Path.GetFileNameWithoutExtension(file.Path)] = file.Archive;
			}
			HashSet<string> laterIslands = new(StringComparer.OrdinalIgnoreCase);
			foreach (RdaFileSystemEntry file in latestDb.Files)
			{
				if (file.Archive < 0 || !file.Path.Contains("/_gamedata/", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				pagesByArchive[file.Archive]++;
				int at = file.Path.IndexOf("/_gamedata/", StringComparison.OrdinalIgnoreCase) + "/_gamedata/".Length;
				int end = file.Path.IndexOf('/', at);
				if (end > at && bundleArchiveOf.TryGetValue(file.Path[at..end], out int bundleArchive) && file.Archive > bundleArchive)
				{
					laterIslands.Add(file.Path[at..end]);
				}
			}
			Console.WriteLine();
			Console.WriteLine("island bundles and pages by archive:");
			for (int i = 0; i < stamps.Length; i++)
			{
				if (bundlesByArchive[i] != 0 || pagesByArchive[i] != 0)
				{
					Console.WriteLine($"  {i,2}  {Path.GetFileName(stamps[i].Path),-14}  {bundlesByArchive[i],5:N0} bundle(s)  {pagesByArchive[i],8:N0} gamedata page(s)");
				}
			}
			Console.WriteLine($"islands with pages in an archive later than their bundle: {laterIslands.Count:N0}  (ArchiveFiles order; no shipped field marks base vs patch)");
			foreach (string laterName in laterIslands.Order(StringComparer.OrdinalIgnoreCase).Take(20))
			{
				Console.WriteLine($"  {laterName}");
			}
			return stale == 0 && missing == 0 ? 0 : 1;
		}
		if (args.Length >= 2 && string.Equals(args[0], "--archive-audit", StringComparison.OrdinalIgnoreCase))
		{
			string auditFolder = Path.GetFullPath(args[1]);
			string auditMaindata = Path.Combine(auditFolder, "maindata");
			if (!Directory.Exists(auditMaindata))
			{
				auditMaindata = auditFolder;
			}
			using GameFileDatabase auditDb = GameFileDatabase.Open(auditMaindata);
			RdaFileSystem dbIndex = RdaFileSystem.FromFileDatabase(auditDb);
			Console.WriteLine($"file.db {dbIndex.Files.Count:N0} live record(s)");
			RdaFileSystem merged = RdaFileSystem.Build(auditDb.Archives.Select(stamp => stamp.Path).ToArray());
			Console.WriteLine($"merged  {merged.Files.Count:N0} live record(s)");
			int missingInMerge = 0;
			int virtualMembers = 0;
			int extraInMerge = 0;
			int mismatched = 0;
			int resident = 0;
			List<string> examples = new();
			foreach (RdaFileSystemEntry file in dbIndex.Files)
			{
				if (file.Archive < 0)
				{
					resident++;
					continue;
				}
				if (!merged.TryFind(file.Path, out RdaFileSystemEntry other))
				{
					// .a7m|member is a virtual record inside the bundle archive; the merge only
					// lists the bundle file, so the member is expected to be absent there.
					int bar = file.Path.LastIndexOf('|');
					if (bar > 0 && merged.TryFind(file.Path[..bar], out _))
					{
						virtualMembers++;
						continue;
					}
					missingInMerge++;
					if (examples.Count < 30) examples.Add($"missing-in-merge  {file.Path}");
					continue;
				}
				if (file.Archive != other.Archive || file.Entry.Offset != other.Entry.Offset || file.Entry.Size != other.Entry.Size || file.Entry.StoredSize != other.Entry.StoredSize || file.Entry.Flags != other.Entry.Flags)
				{
					mismatched++;
					if (examples.Count < 30)
					{
						string dbArchive = file.Archive < auditDb.Archives.Count ? Path.GetFileName(auditDb.Archives[file.Archive].Path) : $"resident:{file.Archive}";
						string mergeArchive = other.Archive >= 0 && other.Archive < auditDb.Archives.Count ? Path.GetFileName(auditDb.Archives[other.Archive].Path) : $"resident:{other.Archive}";
						examples.Add($"different  {file.Path}  file.db {dbArchive} off {file.Entry.Offset:N0} size {file.Entry.Size:N0}  merge {mergeArchive} off {other.Entry.Offset:N0} size {other.Entry.Size:N0}");
					}
				}
			}
			foreach (RdaFileSystemEntry file in merged.Files)
			{
				if (!dbIndex.TryFind(file.Path, out _))
				{
					extraInMerge++;
					if (examples.Count < 30) examples.Add($"extra-in-merge  {file.Path}");
				}
			}
			Console.WriteLine($"missing in merge {missingInMerge:N0}  virtual .a7m member {virtualMembers:N0}  extra in merge {extraInMerge:N0}  different location {mismatched:N0}  resident skipped {resident:N0}");
			foreach (string example in examples)
			{
				Console.WriteLine($"  {example}");
			}
			return 0;
		}
		if (args.Length >= 2 && string.Equals(args[0], "--db-info", StringComparison.OrdinalIgnoreCase))
		{			string dbFolder = Path.GetFullPath(args[1]);
			string dbMaindata = Path.Combine(dbFolder, "maindata");
			if (!Directory.Exists(dbMaindata))
			{
				dbMaindata = dbFolder;
			}
			using GameFileDatabase db = GameFileDatabase.Open(dbMaindata);
			Console.WriteLine($"file.db  version {db.Version}  md5 {db.Md5Hex}");
			Console.WriteLine($"archives {db.Archives.Count:N0}  last '{db.LastArchiveFile}'");
			for (int i = 0; i < db.Archives.Count; i++)
			{
				RdaArchiveStamp stamp = db.Archives[i];
				int live = db.Files.Count(file => file.Archive == i);
				Console.WriteLine($"  {i,2}  {Path.GetFileName(stamp.Path),-14}  {stamp.Length,14:N0} B  {live,8:N0} live record(s)");
			}
			Console.WriteLine($"files {db.Files.Count:N0}  deleted {db.DeletedRecords:N0}  resident {db.ResidentRecords:N0}");
			Dictionary<string, int> duplicates = db.Files
				.GroupBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
				.Where(group => group.Count() > 1)
				.ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
			Console.WriteLine($"distinct paths {db.Files.Select(file => file.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count():N0}  duplicate paths {duplicates.Count:N0}");
			bool sorted = true;
			for (int i = 1; i < db.Files.Count; i++)
			{
				if (RdaFileSystem.PathComparer.Compare(db.Files[i - 1].Path, db.Files[i].Path) > 0)
				{
					sorted = false;
					break;
				}
			}
			Console.WriteLine($"sorted by path {sorted}");
			foreach ((string path, int count) in duplicates.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Take(20))
			{
				Console.WriteLine($"  x{count}  {path}");
			}
			return 0;
		}
		if (args.Length >= 4 && string.Equals(args[0], "--extract", StringComparison.OrdinalIgnoreCase))
		{
			string extractFolder = Path.GetFullPath(args[1]);
			string extractMaindata = Path.Combine(extractFolder, "maindata");
			if (!Directory.Exists(extractMaindata))
			{
				extractMaindata = extractFolder;
			}
			using GameFileDatabase extractDb = GameFileDatabase.Open(extractMaindata);
			RdaFileSystem extractIndex = RdaFileSystem.FromFileDatabase(extractDb);
			using RdaFileSystemReader extractReader = extractIndex.OpenReader();
			if (!extractIndex.TryFind(args[2], out RdaFileSystemEntry extractEntry))
			{
				Console.WriteLine($"NOT FOUND  {args[2]}");
				return 1;
			}
			byte[] bytes = extractReader.Read(extractEntry);
			File.WriteAllBytes(Path.GetFullPath(args[3]), bytes);
			Console.WriteLine($"{bytes.Length:N0} B  {args[2]}  ->  {args[3]}");
			return 0;
		}
		if (args.Length >= 3 && string.Equals(args[0], "--find", StringComparison.OrdinalIgnoreCase))
		{
			string folder = Path.GetFullPath(args[1]);
			string findData = Path.Combine(folder, "maindata");
			if (!Directory.Exists(findData))
			{
				findData = folder;
			}
			using GameFileDatabase findDatabase = GameFileDatabase.Open(findData);
			RdaFileSystem findIndex = RdaFileSystem.FromFileDatabase(findDatabase);
			foreach (RdaFileSystemEntry file in findIndex.Files.Where(entry => entry.Path.Contains(args[2], StringComparison.OrdinalIgnoreCase)))
			{
				Console.WriteLine($"{file.Entry.Size,12:N0}  {file.Path}");
			}
			return 0;
		}
		if (args.Length >= 2 && string.Equals(args[0], "--archive", StringComparison.OrdinalIgnoreCase))
		{
			using RdaArchive archive = RdaArchive.Open(Path.GetFullPath(args[1]));
			if (args.Length >= 3)
			{
				RdaEntry found = archive.Files.FirstOrDefault(e => e.Path.Equals(args[2], StringComparison.OrdinalIgnoreCase));
				if (found.Path == null)
				{
					Console.WriteLine($"NOT FOUND  {args[2]}");
					return 1;
				}
				byte[] bytes = archive.Read(found);
				if (args.Length >= 4)
				{
					File.WriteAllBytes(args[3], bytes);
					Console.WriteLine($"{bytes.Length:N0} B  ->  {args[3]}");
				}
				else
				{
					Console.WriteLine($"{bytes.Length:N0} B  {found.Path}");
				}
				return 0;
			}
			foreach (RdaEntry entry in archive.Files.OrderBy(e => e.Path, StringComparer.OrdinalIgnoreCase))
			{
				Console.WriteLine($"{entry.Size,12:N0}  stored {entry.StoredSize,12:N0}  {entry.Flags,-10}  off {entry.Offset,12:N0}  {entry.Path}");
			}
			return 0;
		}
		// The --doc* probes decode one file the user names and have no install to detect a profile
		// from, so they use the only profile this build ships (GameProfiles.Anno1800). The full-game
		// walks (SessionAudit, NameCatalog) use GameInstall.Detect instead.
		if (args.Length >= 2 && string.Equals(args[0], "--doc", StringComparison.OrdinalIgnoreCase))
		{
			byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
			try
			{
				FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
				Console.WriteLine($"v{document.Version}  {document.Layout.Tags.Count} tag name(s)  {document.Layout.Attributes.Count} attribute name(s)  {bytes.Length:N0} B");
				foreach (FileDbName tag in document.Layout.Tags.OrderBy(t => t.Id))
				{
					Console.WriteLine($"  tag {tag.Id,5}  {tag.Name}");
				}
				foreach (FileDbName attribute in document.Layout.Attributes.OrderBy(a => a.Id))
				{
					Console.WriteLine($"  attr {attribute.Id,5}  {attribute.Name}");
				}
			}
			catch (Exception ex)
			{
				Console.WriteLine($"{ex.GetType().Name}: {ex.Message}");
				return 1;
			}
			return 0;
		}
		if (args.Length >= 5 && string.Equals(args[0], "--doc-save", StringComparison.OrdinalIgnoreCase))
		{
			byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
			FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
			FileDbAttribute[] matches = document.Attributes(args[2]).ToArray();
			int which = int.Parse(args[4], CultureInfo.InvariantCulture);
			if (which < 0 || which >= matches.Length)
			{
				Console.WriteLine($"{matches.Length} attribute(s) at '{args[2]}', index {which} out of range");
				return 1;
			}
			byte[] content = matches[which].Content.ToArray();
			File.WriteAllBytes(args[3], content);
			Console.WriteLine($"{content.Length:N0} B  [{which}/{matches.Length}]  ->  {args[3]}");
			return 0;
		}
		if (args.Length >= 3 && string.Equals(args[0], "--height-mesh", StringComparison.OrdinalIgnoreCase))
		{
			return HeightFieldCheck.Run(Path.GetFullPath(args[1]), args[2]);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--height-field", StringComparison.OrdinalIgnoreCase))
		{
			string path = Path.GetFullPath(args[1]);
			byte[] stored = File.ReadAllBytes(path);
			bool wrapped = stored.Length >= 8 && stored.AsSpan(0, 4).SequenceEqual(HeightPageReader.Magic);
			byte[] document = wrapped ? IslandPageBytes.DecompressCtt(args[1], stored, out _) : stored;
			FileDbDocument doc = FileDbDocument.Read(document, GameProfiles.Anno1800.FileDb, args[1]);
			HeightPageTerrain terrain = HeightPageTerrainDecoder.Decode(doc, args[1]);
			using (FileStream stream = File.Create(Path.GetFullPath(args[2])))
			using (BinaryWriter writer = new(stream))
			{
				writer.Write(terrain.Width);
				writer.Write(terrain.Height);
				writer.Write(terrain.DownsampledWidth);
				writer.Write(terrain.DownsampledHeight);
				foreach (short sample in terrain.FineSamples)
				{
					writer.Write(sample);
				}
			}
			Console.WriteLine($"{terrain.Width}x{terrain.Height} fine, {terrain.DownsampledWidth}x{terrain.DownsampledHeight} downsampled -> {args[2]} ({terrain.FineSamples.Length * 2 + 16:N0} B)");
			return 0;
		}
		if (args.Length >= 2 && string.Equals(args[0], "--height-page", StringComparison.OrdinalIgnoreCase))
		{
			string path = Path.GetFullPath(args[1]);
			byte[] stored = File.ReadAllBytes(path);
			bool wrapped = stored.Length >= 8 && stored.AsSpan(0, 4).SequenceEqual(HeightPageReader.Magic);
			byte[] document = wrapped
				? IslandPageBytes.DecompressCtt(args[1], stored, out _)
				: stored;
			FileDbDocument doc = FileDbDocument.Read(document, GameProfiles.Anno1800.FileDb, args[1]);
			HeightPageTerrain terrain = HeightPageTerrainDecoder.Decode(doc, args[1]);
			Console.WriteLine($"file        {args[1]}");
			Console.WriteLine($"container   {(wrapped ? "_CTT + zlib" : "plain FileDB")}  {stored.Length:N0} B -> {document.Length:N0} B");
			Console.WriteLine($"finest      {terrain.Width} x {terrain.Height} = {terrain.Width * terrain.Height:N0} samples");
			Console.WriteLine($"downsampled {terrain.DownsampledWidth} x {terrain.DownsampledHeight}");
			int dsMin = terrain.Downsampled.Length == 0 ? 0 : terrain.Downsampled.Min();
			int dsMax = terrain.Downsampled.Length == 0 ? 0 : terrain.Downsampled.Max();
			Console.WriteLine($"  raw int16 {dsMin}..{dsMax}  world {(dsMin - 32768) / 256f:F3}..{(dsMax - 32768) / 256f:F3}");
			for (int i = 0; i < terrain.Levels.Count; i++)
			{
				HeightPageLevel level = terrain.Levels[i];
				Console.WriteLine($"delta {i}     {level.Width} x {level.Height}  ScaleFactor {level.ScaleFactor:G9}  QuantBits {level.QuantBits}  centre {level.Centre}  step {level.Step:G9}");
				Console.WriteLine($"  byte {level.Data.Min()}..{level.Data.Max()}  contributes {(level.Data.Min() - level.Centre) * level.Step:F1}..{(level.Data.Max() - level.Centre) * level.Step:F1} raw");
			}
			int fineMin = terrain.FineSamples.Length == 0 ? 0 : terrain.FineSamples.Min();
			int fineMax = terrain.FineSamples.Length == 0 ? 0 : terrain.FineSamples.Max();
			Console.WriteLine($"reconstructed raw {fineMin}..{fineMax}  world {fineMin / 256f:F3}..{fineMax / 256f:F3}  meshRaw {fineMin + 32768}..{fineMax + 32768}");
			return 0;
		}
		if (args.Length >= 2 && string.Equals(args[0], "--mesh-stats", StringComparison.OrdinalIgnoreCase))
		{
			byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
			FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
			int chunks = 0;
			int maxIndexAll = -1;
			int minValidStride = int.MaxValue;
			int minBytesPerIndex = int.MaxValue;
			foreach (FileDbNode node in document.Nodes())
			{
				if (!string.Equals(node.Path, "Meshes/map/None", StringComparison.Ordinal))
				{
					continue;
				}
				FileDbAttribute? vertices = node.Attribute("Vertices");
				FileDbAttribute? indices = node.Attribute("Indices");
				if (vertices == null || indices == null)
				{
					continue;
				}
				int max = -1;
				foreach (short value in System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(indices.Value.Content))
				{
					if (value > max) max = value;
				}
				if (max > maxIndexAll) maxIndexAll = max;
				int need = max + 1;
				int valid = need <= 0 ? int.MaxValue : vertices.Value.Content.Length / need;
				if (valid < minValidStride) minValidStride = valid;
				if (need > 0)
				{
					int perIndex = vertices.Value.Content.Length / need;
					if (perIndex < minBytesPerIndex) minBytesPerIndex = perIndex;
				}
				chunks++;
			}
			Console.WriteLine($"chunks {chunks:N0}  max index {maxIndexAll}  max valid stride {minValidStride}  min vertex bytes per index {minBytesPerIndex}");
			return 0;
		}
		if (args.Length >= 4 && string.Equals(args[0], "--doc-save-all", StringComparison.OrdinalIgnoreCase))
		{
			byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
			FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
			using FileStream stream = File.Create(args[3]);
			int count = 0;
			foreach (FileDbAttribute attribute in document.Attributes(args[2]))
			{
				stream.Write(attribute.Content);
				count++;
			}
			Console.WriteLine($"{count} attribute(s), {stream.Length:N0} B  ->  {args[3]}");
			return 0;
		}
		if (args.Length >= 2 && string.Equals(args[0], "--doc-tree", StringComparison.OrdinalIgnoreCase))
		{
			byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
			FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
			foreach (string line in document.Describe())
			{
				Console.WriteLine(line);
			}
			return 0;
		}
		if (args.Length >= 3 && string.Equals(args[0], "--doc-text", StringComparison.OrdinalIgnoreCase))
		{
			byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
			FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
			foreach (FileDbAttribute attribute in document.Attributes(args[2]))
			{
				Console.WriteLine(DecodeText(attribute.Content));
			}
			return 0;
		}
		if (args.Length >= 3 && string.Equals(args[0], "--doc-attrs", StringComparison.OrdinalIgnoreCase))
		{
			byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
			FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
			int count = 0;
			int nodeIndex = 0;
			// Walk Nodes(), not Attributes(path): documents repeat element names (every item is
			// "None"), and the path-keyed lookup cannot see those repeats.
			foreach (FileDbNode node in document.Nodes())
			{
				if (!string.Equals(node.Path, args[2], StringComparison.Ordinal))
				{
					continue;
				}
				Console.WriteLine($"-- node {nodeIndex}  {node.Path}  ({node.Attributes.Count} attribute(s))");
				foreach (FileDbAttribute attribute in node.Attributes)
				{
					ReadOnlySpan<byte> content = attribute.Content;
					string text = Encoding.ASCII.GetString(content).Replace('\0', '.');
					string numbers = content.Length switch
					{
						1 => content[0].ToString(CultureInfo.InvariantCulture),
						2 => BitConverter.ToInt16(content).ToString(CultureInfo.InvariantCulture),
						4 => $"{BitConverter.ToInt32(content):N0} / {BitConverter.ToSingle(content):0.######}",
						8 => $"{BitConverter.ToInt64(content):N0} / {BitConverter.ToDouble(content):0.######}",
						_ => ""
					};
					Console.WriteLine($"   {attribute.Name,-22} len {content.Length,-4} {numbers,-28} {(text.Length > 48 ? text[..48] : text)}");
					count++;
				}
				nodeIndex++;
			}
			Console.WriteLine($"{count} attribute(s) at '{args[2]}'");
			return 0;
		}
		string gameFolder = Path.GetFullPath(args[0]);
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		Console.WriteLine($"[1] file.db      v{database.Version}  {database.Files.Count:N0} live  {database.DeletedRecords:N0} deleted  {database.ResidentRecords:N0} resident  {database.Archives.Count} archives  {database.ParseMilliseconds} ms");
		Console.WriteLine($"    md5          {database.Md5Hex}");

		// The executable is the profile's install evidence (GameInstallEvidence.ExecutablePath),
		// not a literal here. Verify() reports ExecutableMissing when the file is absent, so the
		// former Directory.Exists probe is unnecessary.
		GameInstall install = GameInstall.Detect(gameFolder);
		string executable = install.Profile.Install.ExecutableUnder(gameFolder);
		GameChecksumResult checksum = GameFileChecksum.Verify(maindata, executable, database.Md5Hex);
		Console.WriteLine($"[2] checksum.db  {checksum.Status}  {checksum.Actual}");

		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();

		GamePathTable paths = install.Profile.Paths;

		Console.WriteLine("[3] archives     " + string.Join(", ", database.ArchiveNames.Select(Path.GetFileName)));

		foreach ((string label, string path) in new[]
		{
			("assets.xml", paths.AssetsFile),
			("properties.xml", paths.AssetPropertiesFile),
			("templates.xml", paths.AssetTemplatesFile),
		})
		{
			Report(index, label, paths.GamePath(path));
		}

		string? island = args.Length > 1
			? index.Files.Select(f => f.Path).FirstOrDefault(p => p.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase) && p.Contains(args[1], StringComparison.OrdinalIgnoreCase))
			: index.Files.Select(f => f.Path).FirstOrDefault(p => p.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase));
		if (island == null)
		{
			Console.WriteLine("[4] island       NOT FOUND");
			return 0;
		}
		Console.WriteLine($"[4] island       {island}");

		string gamedata = island + "|gamedata.data";
		string rd3d = island + "|rd3d.data";
		Report(index, "gamedata.data", gamedata);
		Report(index, "rd3d.data", rd3d);

		byte[]? rd3dBytes = TryRead(index, reader, rd3d);
		if (rd3dBytes != null)
		{
			Console.WriteLine("[5] rd3d header (typed by the shipped schema)");
			foreach (KeyValuePair<string, string> pair in TypedDocument.Read(rd3dBytes, install, FileDbDocumentKind.Rd3d, rd3d, name => name is "MaterialMapWidth" or "MaterialMapHeight" or "MaterialIDBlockSize" or "GridWidth" or "GridHeight" or "NodeSize" or "PageSize" or "TintMapWidth" or "TintMapHeight" or "MinMeshLevel" or "NodesPerMeshCluster" or "UnitScale" or "HeightPageBorderTexels" or "UsingSplitImageHeightMaps"))
			{
				Console.WriteLine($"    {pair.Key,-28} {pair.Value}");
			}
		}

		byte[]? gamedataBytes = TryRead(index, reader, gamedata);
		if (gamedataBytes != null)
		{
			Console.WriteLine("[6] island names (from gamedata.data)");
			foreach (KeyValuePair<string, string> pair in TypedDocument.Read(gamedataBytes, install, FileDbDocumentKind.GameData, gamedata, name => name.Contains("Ambient", StringComparison.OrdinalIgnoreCase) || name.Contains("MaterialSet", StringComparison.OrdinalIgnoreCase) || name.Contains("Vegetation", StringComparison.OrdinalIgnoreCase)))
			{
				Console.WriteLine($"    {pair.Key,-28} {pair.Value}");
			}
		}

		// [7] The island bundle is a nested RDA 2.2: the pages live inside the .a7m, not in file.db.
		// This is the engine's nested mount (CArchive_Mount recursion), done in memory.
		byte[]? bundle = TryRead(index, reader, island);
		if (bundle != null)
		{
			using RdaArchive archive = RdaArchive.FromBytes(island, bundle);
			Console.WriteLine($"[7] island bundle: {archive.Files.Count:N0} entries inside {Path.GetFileName(island)} ({bundle.Length:N0} B)");
			foreach (IGrouping<string, RdaEntry> group in archive.Files.GroupBy(f => Path.GetExtension(f.Path).ToLowerInvariant()).OrderByDescending(g => g.Sum(f => f.Size)))
			{
				Console.WriteLine($"    {group.Key,-12} {group.Count(),6:N0}  {group.Sum(f => f.Size),14:N0} B");
			}
		}

		// [7b] Where the island's pages actually live in the live index (the _gamedata copies are
		// tombstones; the shipped pages must be somewhere else).
		string islandName = Path.GetFileNameWithoutExtension(island);
		List<RdaFileSystemEntry> related = index.Files.Where(f => f.Path.Contains(islandName, StringComparison.OrdinalIgnoreCase)).ToList();
		Console.WriteLine($"[7b] live files containing '{islandName}': {related.Count:N0}");
		foreach (IGrouping<string, RdaFileSystemEntry> group in related.GroupBy(f => Path.GetExtension(f.Path).ToLowerInvariant()).OrderByDescending(g => g.Sum(f => f.Entry.Size)).Take(8))
		{
			Console.WriteLine($"    {group.Key,-12} {group.Count(),6:N0}  {group.Sum(f => f.Entry.Size),14:N0} B   e.g. {group.First().Path}");
		}
		// [8] The island as a page set: the reader the renderer will pull from.
		GameIsland gameIsland = GameIsland.Open(index, island);
		Console.WriteLine($"[8] GameIsland  '{gameIsland.Name}'  {gameIsland.Meshes.Count:N0} mesh page(s), {gameIsland.Heights.Count:N0} height page(s)");
		foreach (IGrouping<int, GameIslandPage> group in gameIsland.Meshes.GroupBy(p => p.Level).OrderBy(g => g.Key))
		{
			Console.WriteLine($"    meshes  level {group.Key}: {group.Count(),3:N0}  {group.Sum(p => p.Size),12:N0} B");
		}
		foreach (IGrouping<int, GameIslandPage> group in gameIsland.Heights.GroupBy(p => p.Level).OrderBy(g => g.Key))
		{
			Console.WriteLine($"    heights level {group.Key}: {group.Count(),3:N0}  {group.Sum(p => p.Size),12:N0} B");
		}
		// [9] The first height page: _CTT + u32 uncompressed size + zlib(FileDB document).
		GameIslandPage? heightPage = gameIsland.Heights.FirstOrDefault();
		if (heightPage == null)
		{
			Console.WriteLine("[9] height page  NOT FOUND");
		}
		else
		{
			HeightPage page = new HeightPageReader(index, reader, install.Profile.FileDb).Read(heightPage);
			Console.WriteLine($"[9] height page  level {page.Header.Level}  {page.Header.X}x{page.Header.Y}  {page.Header.Path}");
			Console.WriteLine($"    magic          {page.Header.Magic} ({IslandPageBytes.Hex(HeightPageReader.Magic)})  header {page.Header.HeaderHex}");
			Console.WriteLine($"    zlib           {page.Header.ZlibHeader}");
			Console.WriteLine($"    compressed     {page.Header.StoredSize,12:N0} B");
			Console.WriteLine($"    uncompressed   {page.Header.DocumentSize,12:N0} B");
			WriteDocumentInfo(page.Info);
		}

		// [10] The first mesh page: a plain FileDB document (chunk mesh).
		GameIslandPage? meshPage = gameIsland.Meshes.FirstOrDefault();
		if (meshPage == null)
		{
			Console.WriteLine("[10] mesh page  NOT FOUND");
		}
		else
		{
			MeshPage page = new MeshPageReader(index, reader, install.Profile.FileDb).Read(meshPage);
			Console.WriteLine($"[10] mesh page  level {page.Header.Level}  {page.Header.X}x{page.Header.Y}  {page.Header.Path}");
			Console.WriteLine($"    magic          {(page.Header.Magic == "none" ? "none (plain FileDB document)" : page.Header.Magic)}  head {page.Header.HeaderHex}");
			Console.WriteLine($"    compressed     {page.Header.StoredSize,12:N0} B");
			Console.WriteLine($"    uncompressed   {page.Header.DocumentSize,12:N0} B");
			WriteDocumentInfo(page.Info);
			WriteBuffers(page.Buffers);
		}

		// [10b] The first mesh page is an empty chunk grid; the largest page shows the buffers.
		GameIslandPage? largestMesh = gameIsland.Meshes.OrderByDescending(p => p.Size).FirstOrDefault();
		if (largestMesh != null && largestMesh != meshPage)
		{
			MeshPage page = new MeshPageReader(index, reader, install.Profile.FileDb).Read(largestMesh);
			Console.WriteLine($"[10b] largest mesh page  level {page.Header.Level}  {page.Header.X}x{page.Header.Y}  {page.Header.Path}");
			WriteBuffers(page.Buffers);
		}
		// [11] The chain check: each step's result is what the next step needs.
		Console.WriteLine("[11] sequence verification");
		IReadOnlyList<SequenceCheck> checks = SequenceVerification.Run(install, database, checksum, index, reader, island);
		foreach (SequenceCheck check in checks)
		{
			Console.WriteLine($"    {(check.Passed ? "PASS" : "FAIL")}  {check.Step,-46} {check.Detail}");
		}
		Console.WriteLine($"    {checks.Count(c => c.Passed)}/{checks.Count} steps passed");
		return 0;
	}

	private static int DumpSavegame(string path)
	{
		if (!File.Exists(path))
		{
			Console.WriteLine($"NOT FOUND  {path}");
			return 2;
		}
		IslandEditor.Formats.Savegame.SavegameContainer container = IslandEditor.Formats.Savegame.SavegameContainer.Open(path);
		Console.WriteLine($"savegame  {Path.GetFileName(path)}  {container.Blocks.Count} block(s)");
		foreach (IslandEditor.Formats.Savegame.SavegameBlock block in container.Blocks)
		{
			string head = block.Payload is { Length: >= 16 } p
				? string.Join(' ', Array.ConvertAll(p[..16], b => b.ToString("x2")))
				: "(none)";
			Console.WriteLine(
				$"  block {block.Index,2}  header {block.HeaderOffset,10:N0}  data {block.DataOffset,10:N0}  "
				+ $"payload {block.PayloadBytes,10:N0} B  document {block.LooksLikeDocument}  head {head}");
		}
		return 0;
	}

	private static int DumpEngineIni(string path)
	{
		string full = Path.GetFullPath(path);
		EngineIni? ini = EngineIni.Load(full);
		if (ini == null)
		{
			Console.WriteLine($"NOT FOUND  engine.ini  {full}");
			return 2;
		}
		foreach (string line in ini.Describe())
		{
			Console.WriteLine(line);
		}
		return 0;
	}

	private static void WriteDocumentInfo(FileDbPageInfo info)
	{
		Console.WriteLine($"    filedb         version {info.Version}  {info.DocumentBytes:N0} B  {info.TopLevelTags:N0} top-level tag(s)  {info.TagNames:N0} tag name(s)  {info.AttributeNames:N0} attribute name(s)");
	}

	private static void WriteBuffers(MeshBuffers buffers)
	{
		Console.WriteLine($"    buffers        {buffers.Chunks,6:N0} chunk(s)  vertices {buffers.VertexBytes,10:N0} B / {buffers.VertexCount,9:N0} value(s)  indices {buffers.IndexBytes,10:N0} B / {buffers.IndexCount,9:N0} value(s)");
	}

	private static void Report(RdaFileSystem index, string label, string path)
	{
		if (!index.TryFind(path, out RdaFileSystemEntry entry))
		{
			Console.WriteLine($"    {label,-16} NOT FOUND  {path}");
			return;
		}
		Console.WriteLine($"    {label,-16} archive {entry.Archive,2}  offset {entry.Entry.Offset,12:N0}  stored {entry.Entry.StoredSize,12:N0}  size {entry.Entry.Size,12:N0}  flags {entry.Entry.Flags}");
	}

	private static byte[]? TryRead(RdaFileSystem index, RdaFileSystemReader reader, string path)
	{
		if (!index.TryFind(path, out RdaFileSystemEntry entry))
		{
			return null;
		}
		return reader.Read(entry);
	}

	private static string DecodeText(ReadOnlySpan<byte> bytes)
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
				return Encoding.Unicode.GetString(bytes).TrimEnd('\0');
			}
		}
		return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
	}

	/// <summary>The commands this build accepts. Printed on no arguments and on invalid input.</summary>
	private static void PrintUsage()
	{
		Console.WriteLine("usage: SequenceCore <gameFolder> [islandName]");
		Console.WriteLine("       SequenceCore --boot <gameFolder> [report.md]");
		Console.WriteLine("       SequenceCore --stream <gameFolder> [islandName]");
		Console.WriteLine("       SequenceCore --island-files <gameFolder> [csv]");
		Console.WriteLine("       SequenceCore --archive-files <gameFolder> [csv]");
		Console.WriteLine("       SequenceCore --water-audit <gameFolder> [csv] [filter]");
		Console.WriteLine("       SequenceCore --waterfalls <gameFolder> [csv]");
		Console.WriteLine("       SequenceCore --xml-audit <gameFolder> [csv] [archiveIndex]");
		Console.WriteLine("       SequenceCore --shader-audit <gameFolder> [entryPoint ...] [--csv <path>]");
	}
}
