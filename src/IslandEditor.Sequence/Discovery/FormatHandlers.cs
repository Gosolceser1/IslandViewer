using IslandEditor.Core.Games;

namespace IslandEditor.Sequence.Discovery;

/// <summary>How far our code reads a format (a statement about this codebase, not about the game).</summary>
public enum ReadDepth
{
	/// <summary>No reader in this codebase.</summary>
	None,
	/// <summary>Only listed, counted or referenced by audits; never parsed for use.</summary>
	AuditOnly,
	/// <summary>Only the header / bounds are read.</summary>
	Header,
	/// <summary>Opened as a container; members are read by their own handlers.</summary>
	Container,
	/// <summary>Parsed for a subset of its content or of its uses (the scope says which).</summary>
	Partial,
	/// <summary>Parsed completely for the uses this codebase has.</summary>
	Full,
}

/// <summary>One reader of this codebase: which content it accepts, how deep it reads, and the class that does it.</summary>
public sealed record FormatHandler(string Format, string[] Extensions, string? ContentKind, ReadDepth Depth, string Reader, string Scope, GameId[] Games);

/// <summary>
/// The format table of this codebase — which reader handles which content, per game. This is a capability
/// declaration of OUR code (each row names the class that does the reading), not a list of game content: the
/// registry matches every discovered file against it and reports every format no row covers, so an unsupported
/// format shows up without anyone adding its name. Depths come from the 2026-11-30 audit
/// (docs/engine/ANNO1800-ANNO117-VIEWER-HARDCODE-AUDIT-2026-11-30.md table D, part B) and the classes listed; a row is only as good as
/// that reader — upgrade the depth when a reader grows, never to make a report look complete.
/// </summary>
public static class FormatHandlers
{
	private static readonly GameId[] Both = [GameId.Anno1800, GameId.Anno117];
	private static readonly GameId[] Only1800 = [GameId.Anno1800];
	private static readonly GameId[] Only117 = [GameId.Anno117];

	public static IReadOnlyList<FormatHandler> All { get; } =
	[
		new("RDA archive", [".rda"], "RDA container", ReadDepth.Container, "IslandEditor.Formats.Archive.RdaDirectory / RdaArchive", "member table, zlib, XOR key stream, resident buffers", Both),
		new("Nested RDA container", [".a7m", ".a7t", ".a8s"], "RDA container", ReadDepth.Container, "RdaArchive.FromBytes / RdaByteSource.FromBytes", "island / session-template containers; members by their handlers", Both),
		new("ZIP container", [".zip", ".whl"], "ZIP container", ReadDepth.Container, "IslandEditor.Formats.Archive.ZipArchiveReader / System.IO.Compression", "member list", Both),
		new("Engine file index", [".db"], null, ReadDepth.Full, "IslandEditor.Formats.Archive.GameFileDatabase / GameFileChecksum", "file.db / file_h.db + checksum.db", Both),
		new("FileDB document", [".data", ".a7minfo", ".a7tinfo", ".portraitcam", ".portraitcamleft", ".portraitcamright"], null, ReadDepth.Partial, "IslandEditor.Formats.FileDb.FileDbDocument (+ GameDataTree, IslandWater)", "tag tree; typed fields only where a schema exists (12 embedded schemas, 1800 field-type TSV)", Both),
		new("Compiled effect", [".fxo"], null, ReadDepth.Full, "IslandEditor.Formats.Effects.FxoDocument / FxoEffect / DxbcShader / DxilShader", "techniques, passes, states, RDEF, bytecode", Both),
		new("Effect source", [".fx", ".fxh"], "text", ReadDepth.Partial, "text reads (MD5 for variant families, define/include scans)", "hash + include detection, not compiled", Both),
		new("DDS texture", [".dds"], "DDS", ReadDepth.Full, "IslandEditor.Dds.DdsHeader + IslandEditor.Viewer.Assets.RawDds", "header + upload of the engine-accepted formats", Both),
		new("Terrain height pages", [".ctt"], null, ReadDepth.Full, "IslandEditor.Viewer.Terrain.TerrainHeightPages", "Laplacian page pyramid", Both),
		new("Terrain material tiles", [".tmc"], null, ReadDepth.Partial, "viewer terrain material path (Program.Viewer / PropModels)", "levels the viewer draws", Both),
		new("Model mesh", [".rdm"], "binary 52444D01", ReadDepth.Full, "IslandEditor.Viewer.Assets.RdmMesh (+ RdmSkeleton, RdmAnimation, RdmBounds)", "geometry, skeleton, animation", Both),
		new("Model config", [".cfg"], "XML/text", ReadDepth.Partial, "IslandEditor.Viewer.EngineConfig.EngineConfigLoader + ObjectConfig", "1800 schema (31 ConfigTypes); drawn node types only (audit App #2-#3)", Both),
		new("Prop descriptor", [".prp"], "XML/text", ReadDepth.Partial, "IslandEditor.Viewer.PropDescriptor", "material/LOD/colour fields the viewer uses", Only1800),
		new("Binary prop descriptor", [".brp"], null, ReadDepth.Partial, "occlusion volume / probe-grid path (Dx12Viewer.OcclusionVolume)", "probe grids only", Only1800),
		new("Binary config", [".bfg"], null, ReadDepth.Partial, "Dx12Viewer.Clusters", "cluster data only", Both),
		new("Feedback definition", [".fc"], "XML/text", ReadDepth.Partial, "IslandEditor.Sequence.FeedbackDocument / FeedbackActors", "actors and sequences the viewer animates", Both),
		new("Particle effect", [".rdp"], "XML/text", ReadDepth.Partial, "Water.WaterfallScene / WaterfallEffect", "waterfall emitters only", Both),
		new("PHX document", ["(none)"], "binary 50485843", ReadDepth.Partial, "IslandEditor.Sequence.PhxReader", "PHX templates (partial)", Both),
		new("XML document", [".xml", ".a7me", ".a7te"], "XML/text", ReadDepth.Partial, "per-document readers (assets, ambient, underwater, session, editor level)", "documents the viewer consumes; others unread", Both),
		new("Engine settings", [".ini"], "text", ReadDepth.Full, "IslandEditor.Core.Games.EngineIni", "engine.ini quality presets", Both),
		new("Info file", [".ifo"], "XML/text", ReadDepth.Header, "IslandEditor.Viewer.ModelInfoBounds (Anno 1800 only)", "Anno 1800: BoundingBox Position/Rotation/Extents parsed; the shipped Extents equal the mesh half-extents on 105/105 compared models (2026-11-30); which engine consumer reads them is NOT traced", Only1800),
		new("Info file (Anno 117)", [".ifo"], "XML/text", ReadDepth.AuditOnly, "IslandFileAudit / IslandReferenceAudit", "counted only; the Anno 117 content is not decoded (no 117 reader traced, and BN's string list does not index UTF-16, so absence is not established)", Only117),
		new("Audio", [".wem", ".bnk", ".mem_bnk"], null, ReadDepth.AuditOnly, "IslandFileAudit", "counted only", Both),
		new("Video", [".bk2"], null, ReadDepth.AuditOnly, "IslandFileAudit", "counted only", Both),
	];

	/// <summary>The handler for a file, by extension first and then by sampled content kind; null when none.</summary>
	public static FormatHandler? For(GameId game, string extension, string? contentKind) =>
		All.FirstOrDefault(handler => handler.Games.Contains(game) && handler.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase)
			&& (handler.ContentKind == null || contentKind == null || contentKind.Contains(handler.ContentKind, StringComparison.Ordinal)))
		?? All.FirstOrDefault(handler => handler.Games.Contains(game) && handler.ContentKind != null && contentKind != null
			&& contentKind.Contains(handler.ContentKind, StringComparison.Ordinal) && handler.Depth == ReadDepth.Container);
}
