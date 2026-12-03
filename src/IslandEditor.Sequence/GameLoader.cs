using System.Collections.Concurrent;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>How a reference found in a document was turned into a shipped file.</summary>
internal enum ReferenceRule
{
	/// <summary>The named path is itself a live file.</summary>
	Exact,
	/// <summary>
	/// Texture name rule of the Anno 1800 exe: <c>FUN_141ec11f0</c> cuts the name at its last '.'
	/// and formats <c>"%ls_%u.dds"</c> (0x14520d238); <c>FUN_141ebca50</c> calls it with index 0
	/// (<c>141ebd3c5 XOR R8D,R8D</c>) after its check of the authored name fails.
	/// </summary>
	TextureMip0,
	/// <summary>
	/// A file the engine opens by naming convention from an island container, not from a stored path
	/// (Anno 1800): <c>X.a7m</c> to <c>X.a7minfo</c> (<c>FUN_1411710e0</c>, UTF-16 <c>".a7m"</c> 0x145150d18 and
	/// <c>".a7minfo"</c> 0x145150d28), and <c>&lt;folder&gt;/_gamedata/&lt;name&gt;/gamemapimage.png</c>
	/// (<c>FUN_141177b00</c>, <c>"/_gamedata/"</c> 0x145150e20 and <c>"/gamemapimage.png"</c> 0x145150df8).
	/// </summary>
	Implicit,
	/// <summary>
	/// An object's <c>guid</c> field looked up in the shipped <c>assets.xml</c> documents
	/// (<c>Asset/Values/Standard/GUID</c> to <c>Asset/Values/Object/Variations/Item/Filename</c>);
	/// every variation's config is loaded, not only the one the object's <c>Variation</c> picks.
	/// </summary>
	AssetGuid,
	/// <summary>An object GUID whose shipped asset record names no config file (a non-graphic asset).</summary>
	AssetNoGraphic,
	/// <summary>An object GUID that no shipped asset record carries.</summary>
	GuidNotFound,
	/// <summary>
	/// A field whose value is an ambient <b>name</b>, not a path: <c>GlobalAmbientName</c> in the
	/// island's gamedata (<c>GameSessionManager/SessionSettings/GlobalAmbientName</c>) is
	/// <c>Moderate_01</c>, which the engine turns into
	/// <c>data/config/engine/ambientsettings/local/Moderate_01.xml</c> through the profile's path table
	/// (<see cref="GamePathTable.AmbientLocalFile"/>; the same resolution <see cref="IslandSceneLoader"/>
	/// and <see cref="AmbientSettings"/> use). A value-shape test cannot see this load, so the field is
	/// typed here; the file's own <c>data/...</c> references are then followed by the generic rule.
	/// </summary>
	AmbientName,
	/// <summary>
	/// The <c>&lt;GlobalName&gt;</c> inside a local ambient document, a name the engine maps to
	/// <c>data/config/engine/ambientsettings/global/&lt;name&gt;.xml</c>
	/// (<see cref="GamePathTable.AmbientGlobalFile"/>).
	/// </summary>
	AmbientGlobal,
	/// <summary>
	/// A material texture whose enable flag is absent or 0. <c>FUN_141cd6000(material, texture, flag)</c>
	/// returns an empty name in that case, but only on the path of <c>FUN_141cd5d10</c>; that path is not
	/// shown to be how the renderer loads textures, so this is an annotation: the texture is still
	/// followed and appears again under its own rule.
	/// </summary>
	DisabledByFlag,
	/// <summary>
	/// A terrain level whose <c>.tmc</c> pages the engine streams by camera instead of loading at island
	/// load (<c>FUN_141de252a</c>); recorded with its page count, not followed.
	/// </summary>
	StreamedTerrainLevel,
	/// <summary>
	/// A PHX template reference (<c>&lt;u8&gt;&lt;0x01&gt;&lt;u32 class id&gt;&lt;GUID&gt;</c>) to
	/// <c>data/ui/studio/generated/&lt;guid&gt;</c> (the exe's UTF-16 template at 0x1454cfbf8) that ships.
	/// </summary>
	PhxTemplate,
	/// <summary>A PHX template reference whose target's class id differs from the id it carries.</summary>
	PhxClassMismatch,
	/// <summary>
	/// A v4 GUID in a PHX file that names no shipped template: not a reference (the byte shape also
	/// occurs in other data), counted only.
	/// </summary>
	PhxNoTemplate,
	/// <summary>
	/// A <c>data/...</c> path found inside an <c>.rdm</c> mesh's bytes (ASCII or UTF-16) - exporter
	/// metadata that the viewer's prop audit also counts. That the engine loads it is not established,
	/// so it is recorded (resolved where it ships) and never followed.
	/// </summary>
	RdmEmbedded,
	/// <summary>Neither the name nor the rule above gives a live file.</summary>
	NotFound,
}

/// <summary>One reference: which document and node named which path, and what it resolved to.</summary>
internal sealed record GameReference(string Source, string NodePath, string Named, string? Resolved, ReferenceRule Rule);

/// <summary>
/// Engine step "follow references": starting from seed files, read each document, find every value
/// that names a shipped file, resolve it and load that file too, until nothing new is named.
///
/// <para>Which values are references: a value whose text starts with <c>data/</c> and whose last
/// segment has an extension. That is a value-shape test (a loader rule), not the engine's field
/// typing: the engine knows per field that it is a file name. It is replaced field by field as the
/// exe-confirmed field types land. Nothing is resolved by guessing: a name that is neither a live
/// file nor covered by <see cref="ReferenceRule.TextureMip0"/> is reported as NOT FOUND.</para>
/// </summary>
internal sealed class GameLoader
{
	private readonly MaindataReader _reader;
	private readonly RdaFileSystem _index;

	private readonly IReadOnlyDictionary<string, string[]>? _assetConfigs;

	/// <summary>
	/// The profile's path table, for the fields whose value is a game <b>name</b> and not a path
	/// (<c>GlobalAmbientName</c> → <c>ambientsettings/local/&lt;name&gt;.xml</c>). Null when the caller
	/// has no path table: those references are then simply not followed, as before.
	/// </summary>
	private readonly GamePathTable? _paths;

	private byte[]? ReadPath(string path) => _index.TryFind(path, out RdaFileSystemEntry entry) ? _reader.ReadBytes(entry) : null;

	public GameLoader(MaindataReader reader, RdaFileSystem index, IReadOnlyDictionary<string, string[]>? assetConfigs = null, GamePathTable? paths = null)
	{
		_reader = reader;
		_index = index;
		_assetConfigs = assetConfigs;
		_paths = paths;
	}

	/// <summary>
	/// GUID to config files, from every shipped document named <c>assets.xml</c> (the same set the
	/// placement resolver reads). Records without a config file are kept with an empty list so a GUID
	/// that names a non-graphic asset is not reported as missing.
	/// </summary>
	public static Dictionary<string, string[]> ReadAssetConfigs(MaindataReader reader)
	{
		Dictionary<string, HashSet<string>> map = new(StringComparer.Ordinal);
		foreach (RdaFileSystemEntry entry in reader.Index.Files.Where(e => e.Path.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase)))
		{
			using MemoryStream stream = new(reader.ReadBytes(entry), writable: false);
			foreach ((string guid, IslandAssetIndex.AssetRecord record) in IslandAssetIndex.ReadAll(stream).Records)
			{
				if (!map.TryGetValue(guid, out HashSet<string>? files))
				{
					files = new HashSet<string>(RdaFileSystem.PathComparer);
					map[guid] = files;
				}
				foreach (string file in record.ConfigFiles)
				{
					files.Add(Normalize(file));
				}
			}
		}
		return map.ToDictionary(p => p.Key, p => p.Value.ToArray(), StringComparer.Ordinal);
	}

	public ConcurrentDictionary<string, GameDocument> Loaded { get; } = new(RdaFileSystem.PathComparer);

	public ConcurrentBag<GameReference> References { get; } = [];

	/// <summary>
	/// Values that end in an extension some shipped file has but do not start with data/ (the sound banks'
	/// relative SFX paths to .wem files, for example): the base folder they are relative to is not traced,
	/// so they are not followed - they are counted here instead of disappearing. Key: node path.
	/// </summary>
	public ConcurrentDictionary<string, (int Count, string Example)> RelativeNames { get; } = new(StringComparer.Ordinal);

	/// <summary>
	/// 4-byte FileDB fields NOT named "...guid..." whose int32 value is a GUID that assets.xml carries: the
	/// name rule may miss these references, so they are counted per node path instead of being ignored.
	/// </summary>
	public ConcurrentDictionary<string, (int Count, string Example)> GuidValuedFields { get; } = new(StringComparer.Ordinal);

	private readonly ConcurrentBag<(GameReference Reference, string ClassId)> _phxChecks = [];

	private static string AttributeOf(GameNode node, string key) =>
		node.Attributes.FirstOrDefault(a => a.Key == key).Value ?? "";

	/// <summary>
	/// After loading: a PHX reference is checked against the target's two ids (u32 at 0x11 and 0x65); when
	/// the id it carries is neither, a PhxClassMismatch is recorded.
	/// </summary>
	private void CheckPhxClassIds()
	{
		foreach ((GameReference reference, string classId) in _phxChecks)
		{
			if (reference.Resolved == null || !Loaded.TryGetValue(reference.Resolved, out GameDocument? target))
			{
				continue;
			}
			List<string> ids = target.Root.Children.Where(c => c.Name == "ClassId" && c.Text != null).Select(c => c.Text!).ToList();
			if (!ids.Contains(classId, StringComparer.OrdinalIgnoreCase))
			{
				References.Add(reference with { Named = reference.Named + " (target ids " + string.Join("/", ids) + ")", Rule = ReferenceRule.PhxClassMismatch });
			}
		}
	}

	/// <summary>Loads the seeds and everything they reference, one breadth-first level at a time.</summary>
	public void Load(IEnumerable<string> seeds, int workers, Action<int, int>? progress = null)
	{
		List<string> level = seeds.Distinct(RdaFileSystem.PathComparer).ToList();
		int depth = 0;
		while (level.Count > 0)
		{
			ConcurrentBag<string> next = [];
			Parallel.ForEach(level, new ParallelOptions { MaxDegreeOfParallelism = workers }, path =>
			{
				if (Loaded.ContainsKey(path) || !_index.TryFind(path, out RdaFileSystemEntry entry))
				{
					return;
				}
				GameDocument document = _reader.ReadOne(entry);
				if (!Loaded.TryAdd(path, document))
				{
					return;
				}
				foreach (GameReference reference in FindReferences(document))
				{
					References.Add(reference);
					if (reference.Resolved != null && !Loaded.ContainsKey(reference.Resolved))
					{
						next.Add(reference.Resolved);
					}
				}
				if (document.Format == "RDM")
				{
					foreach (string embedded in EmbeddedPaths(_reader.ReadBytes(entry)))
					{
						(string? hit, ReferenceRule found) = Resolve(embedded);
						References.Add(new GameReference(path, "(rdm embedded" + (found == ReferenceRule.NotFound ? ", not shipped)" : ")"), embedded, hit, ReferenceRule.RdmEmbedded));
					}
				}
			});
			depth++;
			progress?.Invoke(depth, Loaded.Count);
			level = next.Distinct(RdaFileSystem.PathComparer).Where(p => !Loaded.ContainsKey(p)).ToList();
		}
		CheckPhxClassIds();
	}

	private IEnumerable<GameReference> FindReferences(GameDocument document)
	{
		foreach (GameReference implicitLoad in ImplicitLoads(document))
		{
			yield return implicitLoad;
		}
		foreach (GameDocument doc in document.SelfAndMembers())
		{
			// A plain-text document (script, shader source) is code, not data: its strings are not
			// loads the engine performs from this file.
			if (doc.Format == GameDocumentReader.FormatText)
			{
				continue;
			}
			Dictionary<GameNode, GameNode> parents = new(ReferenceEqualityComparer.Instance);
			foreach (GameNode parentNode in doc.Root.DescendantsAndSelf())
			{
				foreach (GameNode child in parentNode.Children)
				{
					parents[child] = parentNode;
				}
			}
			foreach (GameNode node in doc.Root.DescendantsAndSelf())
			{
				if (TextureGates.TryGetValue(node.Name, out string? flagName) && !string.IsNullOrWhiteSpace(node.Text))
				{
					GameNode? flag = parents.TryGetValue(node, out GameNode? owner)
						? owner.Children.FirstOrDefault(c => string.Equals(c.Name, flagName, StringComparison.Ordinal))
						: null;
					if (flag == null || !IsTrue(flag.Text))
					{
						// Recorded, not skipped: the gate's caller (FUN_141cd9050, material lookup by owner index)
						// is not shown to be the render path, and 3,948 shipped .prp materials name a
						// cPropDiffuseTex without any DIFFUSE_ENABLED, so skipping would drop textures the game
						// draws. The texture is still followed below.
						yield return new GameReference(doc.SourcePath, node.Path, Normalize(node.Text) + " (" + flagName + " " + (flag?.Text?.Trim() ?? "absent") + ")", null, ReferenceRule.DisabledByFlag);
					}
				}
				if (doc.Format.StartsWith("PHX", StringComparison.Ordinal) && node.Name == "Template" && node.Text != null)
				{
					string target = PhxReader.Folder + node.Text;
					if (string.Equals(target, doc.SourcePath, StringComparison.OrdinalIgnoreCase))
					{
						continue; // the file's own GUID: its identity, not a load
					}
					bool ships = _index.TryFind(target, out _);
					GameReference phx = new(doc.SourcePath, node.Path, target + " id " + AttributeOf(node, "classId"),
						ships ? target : null, ships ? ReferenceRule.PhxTemplate : ReferenceRule.PhxNoTemplate);
					if (ships)
					{
						_phxChecks.Add((phx, AttributeOf(node, "classId")));
					}
					yield return phx;
					continue;
				}
				if (_assetConfigs != null && doc.Format == GameDocumentReader.FormatFileDb
					&& node.Name.Contains("guid", StringComparison.OrdinalIgnoreCase)
					&& node.Bytes.Length > 0 && node.Bytes.Length % 4 == 0)
				{
					// Every FileDB field the data names "...guid..." (guid, ObjectGuid, GUID, ProductGUID,
					// UpgradeGUIDs, ...), read as one or more int32. Objects/None/GUID is proven by instruction
					// (0x140ab2018 CALL 0x140099720, the 4-byte reader, default 0); the other names rest on the
					// island schema and the 4-byte census sizes. 0 and -1 are the data's empty values.
					ReadOnlySpan<byte> raw = node.Bytes.Span;
					List<int> values = [];
					for (int i = 0; i < raw.Length; i += 4)
					{
						values.Add(BitConverter.ToInt32(raw.Slice(i, 4)));
					}
					foreach (int number in values)
					{
						if (number is 0 or -1)
						{
							continue;
						}
						foreach (GameReference reference in ResolveGuid(doc.SourcePath, node.Path, number))
						{
							yield return reference;
						}
					}
					continue;
				}
				if (_assetConfigs != null && doc.Format == GameDocumentReader.FormatFileDb && node.Bytes.Length == 4)
				{
					int candidate = BitConverter.ToInt32(node.Bytes.Span);
					if (candidate is not (0 or -1)
						&& _assetConfigs.ContainsKey(candidate.ToString(System.Globalization.CultureInfo.InvariantCulture)))
					{
						GuidValuedFields.AddOrUpdate(node.Path, (1, candidate.ToString(System.Globalization.CultureInfo.InvariantCulture)), (_, old) => (old.Count + 1, old.Example));
					}
				}
				string? value = ValueText(node);
				if (value == null)
				{
					continue;
				}
				string named = Normalize(value);
				if (NamedReference(doc, node, named) is { } namedReference)
				{
					yield return namedReference;
					continue;
				}
				if (!LooksLikeDataPath(named))
				{
					if (NamesShippedExtension(named))
					{
						RelativeNames.AddOrUpdate(node.Path, (1, named), (_, old) => (old.Count + 1, old.Example));
					}
					continue;
				}
				(string? resolved, ReferenceRule rule) = Resolve(named);
				yield return new GameReference(doc.SourcePath, node.Path, named, resolved, rule);
			}
		}
	}

	/// <summary>
	/// A reference whose field holds a game <b>name</b> the engine resolves through the profile's path
	/// table, so the value-shape test (<c>data/...</c>) cannot see it. Two typed fields:
	/// <list type="bullet">
	/// <item><c>GameSessionManager/SessionSettings/GlobalAmbientName</c> (island gamedata) →
	/// <c>data/config/engine/ambientsettings/local/&lt;name&gt;.xml</c>; this is the document that
	/// carries the session's <c>&lt;Water&gt;</c> block, so without this the loader's graph never reaches
	/// the water data the island names (docs/anno1800/ANNO1800-13-WATER.md: the open
	/// "loader does not reach the ambient document" row);</item>
	/// <item><c>&lt;GlobalName&gt;</c> inside an ambient document →
	/// <c>data/config/engine/ambientsettings/global/&lt;name&gt;.xml</c> when the profile has a global
	/// folder (Anno 1800; the 117 table has none, so the field is not a load there).</item>
	/// </list>
	/// Returns null for every other node, leaving the generic path rule to handle it.
	/// </summary>
	private GameReference? NamedReference(GameDocument doc, GameNode node, string value)
	{
		if (_paths == null || value.Length == 0)
		{
			return null;
		}
		string? target;
		ReferenceRule rule;
		if (string.Equals(node.Name, "GlobalAmbientName", StringComparison.Ordinal))
		{
			// The engine's lookup: the local document whose AmbientArea/Name equals the value (AmbientDocumentIndex).
			target = AmbientDocumentIndex.LocalPath(_index.Files.Select(f => f.Path), ReadPath, _paths, value);
			rule = ReferenceRule.AmbientName;
			if (target == null)
			{
				// No local document carries this Name: the engine's lookup fails, recorded as such (not replaced by a file name).
				return new GameReference(doc.SourcePath, node.Path, $"ambient AmbientArea/Name '{value}'", null, ReferenceRule.NotFound);
			}
		}
		else if (string.Equals(node.Name, "GlobalName", StringComparison.Ordinal)
			&& doc.SourcePath.Contains("/ambientsettings/", StringComparison.OrdinalIgnoreCase))
		{
			string? global = AmbientDocumentIndex.GlobalPath(_index.Files.Select(f => f.Path), ReadPath, _paths, value);
			if (global == null)
			{
				return null;
			}
			target = global;
			rule = ReferenceRule.AmbientGlobal;
		}
		else
		{
			return null;
		}
		(string? resolved, _) = Resolve(target);
		return new GameReference(doc.SourcePath, node.Path, target, resolved, resolved == null ? ReferenceRule.NotFound : rule);
	}

	/// <summary>
	/// Island container conventions. The exe takes the folder and the island name from the island object
	/// (<c>FUN_141177b00</c> reads them through <c>+0x40</c>); here they are the container's folder and its
	/// file name without the extension, which matches the shipped <c>_gamedata/&lt;name&gt;/</c> folders of
	/// all 136 island containers (river variants included). Terrain <c>.tmc</c> pages are not followed until
	/// the rule that turns the terrain level data into page keys is traced.
	/// </summary>
	private IEnumerable<GameReference> ImplicitLoads(GameDocument document)
	{
		string path = document.SourcePath;
		// An island container by content: its members include the two documents the engine opens from it
		// by name, rd3d.data (0x1450763e0) and gamedata.data (0x1450dda78) - not by extension or folder.
		bool island = document.Format == GameDocumentReader.FormatRda
			&& document.Members.Any(m => m.SourcePath.EndsWith("|rd3d.data", StringComparison.OrdinalIgnoreCase))
			&& document.Members.Any(m => m.SourcePath.EndsWith("|gamedata.data", StringComparison.OrdinalIgnoreCase));
		if (!island)
		{
			yield break;
		}
		int slash = path.LastIndexOf('/');
		string folder = slash >= 0 ? path[..slash] : "";
		int dot = path.LastIndexOf('.');
		string name = dot > slash ? path[(slash + 1)..dot] : path[(slash + 1)..];
		// FUN_1411710e0 swaps the UTF-16 ".a7m" (0x145150d18) for ".a7minfo" (0x145150d28).
		if (path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
		{
			yield return Implicit(path, "a7minfo", path[..^".a7m".Length] + ".a7minfo");
		}
		else
		{
			yield return new GameReference(path, "(implicit a7minfo)", "island container without the engine's .a7m suffix: the .a7minfo name rule (FUN_1411710e0) does not apply", null, ReferenceRule.NotFound);
		}
		yield return Implicit(path, "gamemapimage", folder + "/_gamedata/" + name + "/gamemapimage.png");
		GameDocument? rd3d = document.Members.FirstOrDefault(m => m.SourcePath.EndsWith("|rd3d.data", StringComparison.OrdinalIgnoreCase));
		if (rd3d != null)
		{
			foreach (GameReference page in TerrainPages(rd3d, path, folder + "/_gamedata/" + name + "/meshes/"))
			{
				yield return page;
			}
		}
	}

	/// <summary>
	/// Terrain mesh pages requested at island load (Anno 1800). <c>FUN_141ddcd00</c> requests every page of
	/// level L through <c>FUN_141dde030(this, x, y, L, force=1)</c> when
	/// <c>(int)((NodeSize &lt;&lt; L) * UnitScale + 0.5) &gt;= 0x80</c> (<c>0x141ddcdf7</c>..<c>0x141ddce1f</c>; 0.5 is
	/// the float at 0x14550d700) or when L is the last level (<c>0x141ddce21</c>..<c>0x141ddce27</c>); the path is
	/// <c>"%ls%d/%d%s%d.tmc"</c> (0x145201d38) with the separator <c>"x"</c> (0x1452018e4). Other levels are
	/// streamed by camera (<c>FUN_141de252a</c>) and are only recorded. The page grid of a level,
	/// <c>ceil(LevelSizeX / NodesPerMeshCluster)</c> by <c>ceil(LevelSizeZ / NodesPerMeshCluster)</c>, matches the
	/// shipped pages of 6 islands; where the exe stores that count is not traced.
	/// </summary>
	private IEnumerable<GameReference> TerrainPages(GameDocument rd3d, string source, string meshes)
	{
		GameNode? terrain = rd3d.Root.Children.FirstOrDefault(c => c.Name == "Terrain");
		int? nodeSize = Int32Of(terrain, "NodeSize");
		int? cluster = Int32Of(terrain, "NodesPerMeshCluster");
		float? unitScale = terrain?.Children.FirstOrDefault(c => c.Name == "UnitScale") is { Bytes.Length: 4 } u ? BitConverter.ToSingle(u.Bytes.Span) : null;
		List<GameNode> levels = terrain?.Children.FirstOrDefault(c => c.Name == "Levels")?.Children.Where(c => c.Kind == GameNodeKind.Element).ToList() ?? [];
		if (nodeSize == null || cluster is null or <= 0 || unitScale == null || levels.Count == 0)
		{
			yield return new GameReference(source, "(implicit tmc)", "terrain header incomplete: NodeSize/NodesPerMeshCluster/UnitScale/Levels", null, ReferenceRule.NotFound);
			yield break;
		}
		for (int level = 0; level < levels.Count; level++)
		{
			int? sizeX = Int32Of(levels[level], "LevelSizeX");
			int? sizeZ = Int32Of(levels[level], "LevelSizeZ");
			if (sizeX == null || sizeZ == null)
			{
				yield return new GameReference(source, "(implicit tmc)", $"level {level}: LevelSizeX/LevelSizeZ missing", null, ReferenceRule.NotFound);
				continue;
			}
			int pagesX = (sizeX.Value + cluster.Value - 1) / cluster.Value;
			int pagesZ = (sizeZ.Value + cluster.Value - 1) / cluster.Value;
			int span = (int)((float)((long)nodeSize.Value << level) * unitScale.Value + 0.5f);
			if (span < 0x80 && level != levels.Count - 1)
			{
				yield return new GameReference(source, "(implicit tmc level " + level + ")", $"{pagesX * pagesZ} page(s) streamed by camera", null, ReferenceRule.StreamedTerrainLevel);
				continue;
			}
			for (int x = 0; x < pagesX; x++)
			{
				for (int y = 0; y < pagesZ; y++)
				{
					yield return Implicit(source, "tmc level " + level, $"{meshes}{level}/{x}x{y}.tmc");
				}
			}
		}
	}

	private static int? Int32Of(GameNode? parent, string name) =>
		parent?.Children.FirstOrDefault(c => c.Name == name) is { Bytes.Length: 4 } f ? BitConverter.ToInt32(f.Bytes.Span) : null;

	private GameReference Implicit(string source, string what, string named)
	{
		(string? resolved, ReferenceRule rule) = Resolve(named);
		return new GameReference(source, "(implicit " + what + ")", named, resolved,
			rule == ReferenceRule.NotFound ? ReferenceRule.NotFound : ReferenceRule.Implicit);
	}

	/// <summary>
	/// Texture fields and the flag that gates each, read on the instructions of <c>FUN_141cd5d10</c>
	/// (Anno 1800): each pair is loaded as names and passed to <c>FUN_141cd6000</c> -
	/// <c>DIFFUSE_ENABLED</c>/<c>cPropDiffuseTex</c> (0x141cd5d4a/0x141cd5d5b, call 0x141cd5d7b),
	/// <c>DIFFUSE_ENABLED</c>/<c>cModelDiffTex</c> (0x141cd5eb7/0x141cd5ec8, call 0x141cd5ee8),
	/// <c>NORMAL_ENABLED</c>/<c>cModelNormalTex</c> (0x141cd5f17/0x141cd5f28, call 0x141cd5f48),
	/// <c>METALLIC_TEX_ENABLED</c>/<c>cModelMetallicTex</c> (0x141cd5f78/0x141cd5f89, call 0x141cd5fa9).
	/// Other texture fields have no traced gate and are followed as named.
	/// </summary>
	private static readonly Dictionary<string, string> TextureGates = new(StringComparer.Ordinal)
	{
		["cPropDiffuseTex"] = "DIFFUSE_ENABLED",
		["cModelDiffTex"] = "DIFFUSE_ENABLED",
		["cModelNormalTex"] = "NORMAL_ENABLED",
		["cModelMetallicTex"] = "METALLIC_TEX_ENABLED",
	};

	private static bool IsTrue(string? text) =>
		long.TryParse(text?.Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out long value) && value != 0;

	private IEnumerable<GameReference> ResolveGuid(string source, string nodePath, int value)
	{
		string guid = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
		if (!_assetConfigs!.TryGetValue(guid, out string[]? configs))
		{
			yield return new GameReference(source, nodePath, "guid " + guid, null, ReferenceRule.GuidNotFound);
			yield break;
		}
		if (configs.Length == 0)
		{
			yield return new GameReference(source, nodePath, "guid " + guid, null, ReferenceRule.AssetNoGraphic);
			yield break;
		}
		foreach (string config in configs)
		{
			(string? hit, ReferenceRule found) = Resolve(config);
			yield return new GameReference(source, nodePath, "guid " + guid + " -> " + config, hit,
				found == ReferenceRule.NotFound ? ReferenceRule.NotFound : ReferenceRule.AssetGuid);
		}
	}

	public (string? Resolved, ReferenceRule Rule) Resolve(string named)
	{
		if (_index.TryFind(named, out _))
		{
			return (named, ReferenceRule.Exact);
		}
		int dot = named.LastIndexOf('.');
		int slash = named.LastIndexOf('/');
		if (dot > slash)
		{
			string mip0 = named[..dot] + "_0.dds";
			if (_index.TryFind(mip0, out _))
			{
				return (mip0, ReferenceRule.TextureMip0);
			}
		}
		return (null, ReferenceRule.NotFound);
	}

	/// <summary>
	/// <c>data/...</c> strings inside a binary file, ASCII and UTF-16LE: the same scan the viewer's prop
	/// audit runs over .rdm files (IslandSceneLoader.EmbeddedPaths), so the two can be compared.
	/// </summary>
	private static IEnumerable<string> EmbeddedPaths(byte[] bytes)
	{
		HashSet<string> paths = new(RdaFileSystem.PathComparer);
		foreach (string text in new[] { Encoding.ASCII.GetString(bytes), Encoding.Unicode.GetString(bytes) })
		{
			foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(text, @"data/[A-Za-z0-9_./\-]+"))
			{
				paths.Add(Normalize(match.Value));
			}
		}
		return paths;
	}

	private static string Normalize(string value) => value.Trim().Replace('\\', '/').TrimStart('/');

	private HashSet<string>? _extensions;

	/// <summary>True when the value ends in an extension that at least one shipped file has (from the index).</summary>
	private bool NamesShippedExtension(string value)
	{
		_extensions ??= _index.Files.Select(f => System.IO.Path.GetExtension(f.Path)).Where(e => e.Length > 1)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
		string ext = System.IO.Path.GetExtension(value);
		return ext.Length > 1 && _extensions.Contains(ext);
	}

	private static bool LooksLikeDataPath(string value)
	{
		if (!value.StartsWith("data/", StringComparison.OrdinalIgnoreCase) || value.IndexOfAny(['*', '?', '<', '>', '|', '"', '\n']) >= 0)
		{
			return false;
		}
		int slash = value.LastIndexOf('/');
		int dot = value.LastIndexOf('.');
		return dot > slash + 1 && dot < value.Length - 1;
	}

	/// <summary>
	/// The text of a node's value: its text, or its bytes read as UTF-16LE (FileDB string attributes)
	/// or as ASCII. Bytes that are neither are not a name.
	/// </summary>
	private static string? ValueText(GameNode node)
	{
		if (!string.IsNullOrEmpty(node.Text))
		{
			return node.Text;
		}
		ReadOnlySpan<byte> bytes = node.Bytes.Span;
		if (bytes.Length < 2)
		{
			return null; // one byte cannot hold a name in either encoding
		}
		if (bytes.Length % 2 == 0 && bytes[1] == 0 && bytes[0] != 0)
		{
			string utf16 = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
			return utf16.All(c => c >= ' ' && c < 0x7F) ? utf16 : null;
		}
		string ascii = Encoding.ASCII.GetString(bytes).TrimEnd('\0');
		return ascii.All(c => c >= ' ' && c < 0x7F) ? ascii : null;
	}
}
