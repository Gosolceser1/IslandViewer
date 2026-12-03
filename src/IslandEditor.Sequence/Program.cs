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
		if (string.Equals(args[0], "--engine-ini", StringComparison.OrdinalIgnoreCase))
		{
			return EngineIniCommand.Run(args);
		}
		if (string.Equals(args[0], "--save", StringComparison.OrdinalIgnoreCase))
		{
			return SavegameCommand.Run(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--linkage", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.Linkage(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--managers", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.Managers(args);
		}
		if (args.Length >= 4 && string.Equals(args[0], "--dump-island", StringComparison.OrdinalIgnoreCase))
		{
			return IslandDump.Run(Path.GetFullPath(args[1]), args[2], Path.GetFullPath(args[3]));
		}
		if (args.Length >= 3 && string.Equals(args[0], "--map-census", StringComparison.OrdinalIgnoreCase))
		{
			return IslandMapCensus.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]), args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--decode-xml", StringComparison.OrdinalIgnoreCase))
		{
			return SessionXmlDecode.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
		}
		if (args.Length >= 2 && string.Equals(args[0], "--corpus", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.Corpus(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--island-audit", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.IslandAudit(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--island-data-audit", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.IslandData(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--resource", StringComparison.OrdinalIgnoreCase))
		{
			return Discovery.ResourceQuery.Run(Path.GetFullPath(args[1]), args[2], args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--resolve", StringComparison.OrdinalIgnoreCase))
		{
			return Discovery.ResolveCommand.Run(Path.GetFullPath(args[1]), args[2], args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--inventory", StringComparison.OrdinalIgnoreCase))
		{
			return Discovery.AssetInventory.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--water-read", StringComparison.OrdinalIgnoreCase))
		{
			return WaterCommands.FullRead(args);
		}

		if (args.Length >= 2 && string.Equals(args[0], "--water-audit", StringComparison.OrdinalIgnoreCase))
		{
			return WaterCommands.Audit(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--waterfalls", StringComparison.OrdinalIgnoreCase))
		{
			return WaterCommands.Waterfalls(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--placement-fields", StringComparison.OrdinalIgnoreCase))
		{
			return PlacementFieldAudit.Run(Path.GetFullPath(args[1]), args[2]);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--river-load", StringComparison.OrdinalIgnoreCase))
		{
			return RiverLoadAudit.Run(Path.GetFullPath(args[1]), args[2], args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--feedback-population", StringComparison.OrdinalIgnoreCase))
		{
			return FeedbackPopulationAudit.Run(Path.GetFullPath(args[1]), args[2], args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--placed-models", StringComparison.OrdinalIgnoreCase))
		{
			return PlacedModelAudit.Run(Path.GetFullPath(args[1]), args[2], args.Length > 3 ? args[3] : null);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--particle-population", StringComparison.OrdinalIgnoreCase))
		{
			return ParticlePopulationAudit.Run(Path.GetFullPath(args[1]), args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--water-splines", StringComparison.OrdinalIgnoreCase))
		{
			return WaterCommands.Splines(args);
		}
		if (args.Length >= 4 && string.Equals(args[0], "--scene-capture", StringComparison.OrdinalIgnoreCase))
		{
			return SceneCommands.Capture(args[1], args[2], args[3]);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--dump-settings", StringComparison.OrdinalIgnoreCase))
		{
			return SceneCommands.Settings(args[1]);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--dump-camera", StringComparison.OrdinalIgnoreCase))
		{
			return SceneCommands.Camera(args[1]);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--fxo-audit", StringComparison.OrdinalIgnoreCase))
		{
			return FxoDocumentAudit.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
		}
		if (args.Length >= 3 && string.Equals(args[0], "--fxo-identity", StringComparison.OrdinalIgnoreCase))
		{
			return FxoIdentity117.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
		}
		if (args.Length >= 3 && string.Equals(args[0], "--fxo-family117", StringComparison.OrdinalIgnoreCase))
		{
			return FxoFamily117Command.Run(Path.GetFullPath(args[1]), args[2]);
		}
		if (args.Length >= 1 && string.Equals(args[0], "--xml-census", StringComparison.OrdinalIgnoreCase))
		{
			return XmlCensus.Run(args);
		}
		if (args.Length >= 1 && string.Equals(args[0], "--read-all", StringComparison.OrdinalIgnoreCase))
		{
			return ReadAllCommand.Run(args);
		}
		if (args.Length >= 1 && string.Equals(args[0], "--load", StringComparison.OrdinalIgnoreCase))
		{
			return LoadCommand.Run(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--shader-audit", StringComparison.OrdinalIgnoreCase))		{
			return ShaderAuditCommand.Run(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--scale-audit", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.ScaleAudit(args);
		}
		if (string.Equals(args[0], "--island-files", StringComparison.OrdinalIgnoreCase))
		{
			return IslandFileCommands.Run(args);
		}
		if (string.Equals(args[0], "--archive-files", StringComparison.OrdinalIgnoreCase))
		{
			return IslandFileCommands.RunByArchive(args);
		}
		if (string.Equals(args[0], "--xml-audit", StringComparison.OrdinalIgnoreCase))
		{
			return XmlAuditCommand.Run(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--editor-level-audit", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.EditorLevel(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--island-refs", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.IslandRefs(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--validate-island", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.ValidateIsland(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--sessions", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.Sessions(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--names", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.Names(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--verify-all", StringComparison.OrdinalIgnoreCase))
		{
			return AuditCommands.VerifyAll(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--island-origin", StringComparison.OrdinalIgnoreCase))
		{
			return IslandOriginCommand.Run(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--latest-audit", StringComparison.OrdinalIgnoreCase))
		{
			return LatestAuditCommand.Run(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--archive-audit", StringComparison.OrdinalIgnoreCase))
		{
			return ArchiveAuditCommand.Run(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--db-info", StringComparison.OrdinalIgnoreCase))
		{
			return ArchiveProbeCommands.DbInfo(args);
		}
		if (args.Length >= 4 && string.Equals(args[0], "--extract", StringComparison.OrdinalIgnoreCase))
		{
			return ArchiveProbeCommands.Extract(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--prp-type-census", StringComparison.OrdinalIgnoreCase))
		{
			return ArchiveProbeCommands.PrpTypeCensus(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--fxo-family", StringComparison.OrdinalIgnoreCase))
		{
			return ArchiveProbeCommands.FxoFamily(args);
		}
		if (args.Length >= 4 && string.Equals(args[0], "--archive-grep", StringComparison.OrdinalIgnoreCase))
		{
			return ArchiveProbeCommands.ArchiveGrep(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--decal-census", StringComparison.OrdinalIgnoreCase))
		{
			return DecalCensusCommand.Run(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--find", StringComparison.OrdinalIgnoreCase))
		{
			return ArchiveProbeCommands.Find(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--archive-cat", StringComparison.OrdinalIgnoreCase))
		{
			return ArchiveProbeCommands.ArchiveCat(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--archive", StringComparison.OrdinalIgnoreCase))
		{
			return ArchiveProbeCommands.Archive(args);
		}
		// The --doc* probes decode one file the user names and have no install to detect a profile
		// from, so they use the only profile this build ships (GameProfiles.Anno1800). The full-game
		// walks (SessionAudit, NameCatalog) use GameInstall.Detect instead.
		if (args.Length >= 2 && string.Equals(args[0], "--doc", StringComparison.OrdinalIgnoreCase))
		{
			return FileDbDocCommands.Doc(args);
		}
		if (args.Length >= 5 && string.Equals(args[0], "--doc-save", StringComparison.OrdinalIgnoreCase))
		{
			return FileDbDocCommands.DocSave(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--height-mesh", StringComparison.OrdinalIgnoreCase))
		{
			return HeightMeshCommands.HeightMesh(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--height-field", StringComparison.OrdinalIgnoreCase))
		{
			return HeightMeshCommands.HeightField(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--height-page", StringComparison.OrdinalIgnoreCase))
		{
			return HeightMeshCommands.HeightPage(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--mesh-stats", StringComparison.OrdinalIgnoreCase))
		{
			return HeightMeshCommands.MeshStats(args);
		}
		if (args.Length >= 4 && string.Equals(args[0], "--doc-save-all", StringComparison.OrdinalIgnoreCase))
		{
			return FileDbDocCommands.DocSaveAll(args);
		}
		if (args.Length >= 2 && string.Equals(args[0], "--doc-tree", StringComparison.OrdinalIgnoreCase))
		{
			return FileDbDocCommands.DocTree(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--doc-text", StringComparison.OrdinalIgnoreCase))
		{
			return FileDbDocCommands.DocText(args);
		}
		if (args.Length >= 3 && string.Equals(args[0], "--doc-attrs", StringComparison.OrdinalIgnoreCase))
		{
			return FileDbDocCommands.DocAttrs(args);
		}
		return DefaultSequence.Run(args);
	}

	/// <summary>The commands this build accepts. Printed on no arguments and on invalid input.</summary>
	private static void PrintUsage()
	{
		Console.WriteLine("usage: SequenceCore <gameFolder> [islandName]");
		Console.WriteLine("       SequenceCore --boot <gameFolder> [report.md]");
		Console.WriteLine("       SequenceCore --stream <gameFolder> [islandName]");
		Console.WriteLine("       SequenceCore --island-files <gameFolder> [csv]");
		Console.WriteLine("       SequenceCore --archive-files <gameFolder> [csv]");
		Console.WriteLine("       SequenceCore --resolve     <gameFolder> <texturePath> [Texture 0-2]   texture resolver trace (engine rules, slices, fallback)");
		Console.WriteLine("       SequenceCore --inventory   <gameFolder> [tsv]         discovery: engine index vs archive directories vs loose files, formats, unreachable/multi-copy members");
		Console.WriteLine("       SequenceCore --resource <gameFolder> <path> [runFolder]  loading debugger: archive entry + engine execution graph + viewer trace for one resource");
		Console.WriteLine("       SequenceCore --water-read  <gameFolder> [json]        full water reader: ambient water, island grids, underwater.xml, textures, shaders, cache families");
		Console.WriteLine("       SequenceCore --water-audit <gameFolder> [csv] [filter]");
		Console.WriteLine("       SequenceCore --waterfalls <gameFolder> [csv]");
		Console.WriteLine("       SequenceCore --xml-audit <gameFolder> [csv] [archiveIndex]");
		Console.WriteLine("       SequenceCore --shader-audit <gameFolder> [entryPoint ...] [--csv <path>]");
	}
}
