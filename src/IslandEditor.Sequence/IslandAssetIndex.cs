using System.Globalization;
using System.Xml;
using IslandEditor.Core.Localization;

namespace IslandEditor.Sequence;

/// <summary>Reads GUID-to-config variation vectors from the shipped <c>assets.xml</c> index.</summary>
/// <remarks>
/// The shipped document has exactly one place that names a graphic: a <c>&lt;Filename&gt;</c> element
/// under <c>Asset/Values/Object/Variations/Item</c> (8,802 occurrences in the shipped
/// <c>data/config/export/main/asset/assets.xml</c>, seven nesting depths, no other parent path). The
/// asset's own <c>&lt;Template&gt;</c> and the element names directly under <c>&lt;Values&gt;</c> are
/// kept so a record that names no graphic at all can be reported as such instead of as a failure.
/// </remarks>
public sealed class IslandAssetIndex
{
	public sealed record AssetRecord(
		string? Template,
		string? Name,
		IReadOnlyList<string> ValuesSections,
		IReadOnlyList<string> ConfigFiles)
	{
		/// <summary><c>Values/Mesh/OnlyVisibleInEditor</c> as the asset states it; null when it does not (see <see cref="AssetMeshVisibility"/>).</summary>
		public bool? OnlyVisibleInEditor { get; init; }

		/// <summary><c>Values/Mesh/InitialVisibility</c> as the asset states it; null when it does not.</summary>
		public bool? InitialVisibility { get; init; }

		/// <summary><c>Values/Object/Skins/SkinList/Item/SkinAssetGuid</c> in order: the Object property's skin list (+0x48).</summary>
		public IReadOnlyList<string> SkinList { get; init; } = [];

		/// <summary>A <c>Skin</c> asset's <c>Values/Skin/SkinVariations/Item/FileName</c> in order (the skin's graphic vector).</summary>
		public IReadOnlyList<string> SkinFiles { get; init; } = [];

		/// <summary>
		/// Every leaf under the asset's own <c>&lt;Values&gt;</c> as (path below Values, text), in document order, with
		/// no selection of fields. Only kept by <see cref="Read"/> (the GUIDs an island places); empty otherwise.
		/// Nested reference <c>Asset</c> elements are skipped, as for every other field.
		/// </summary>
		public IReadOnlyList<(string Path, string Value)> ValueFields { get; init; } = [];
	}

	private readonly Dictionary<string, List<AssetRecord>> _records;

	private IslandAssetIndex(Dictionary<string, List<AssetRecord>> records)
	{
		_records = records;
	}

	/// <summary>
	/// The template/property defaults the asset's own Mesh visibility fields fall back to. Without it only
	/// the values the asset states are used, and an asset that states none is shown.
	/// </summary>
	public AssetMeshVisibility? Visibility { get; init; }

	/// <summary>Every retained record with the GUID it was found under, in document order.</summary>
	public IEnumerable<(string Guid, AssetRecord Record)> Records =>
		_records.SelectMany(pair => pair.Value.Select(record => (pair.Key, record)));

	/// <summary>
	/// Streams the shipped asset document and retains only the requested GUID records. The GUID path
	/// is <c>Asset/Values/Standard/GUID</c>; the ordered config vector is
	/// <c>Asset/Values/Object/Variations/Item/Filename</c>.
	/// </summary>
	public static IslandAssetIndex Read(Stream assetsXml, IEnumerable<string> guids, AssetMeshVisibility? visibility = null)
	{
		HashSet<string> wanted = guids.ToHashSet(StringComparer.Ordinal);
		return new IslandAssetIndex(wanted.Count == 0
			? new Dictionary<string, List<AssetRecord>>(StringComparer.Ordinal)
			: Parse(assetsXml, (guid, _) => guid != null && wanted.Contains(guid), keepValues: true)) { Visibility = visibility };
	}

	/// <summary>Reads every record of the asset document that carries a GUID.</summary>
	public static IslandAssetIndex ReadAll(Stream assetsXml)
	{
		return new IslandAssetIndex(Parse(assetsXml, (guid, _) => guid != null));
	}

	/// <summary>
	/// Reads the asset document and retains every record whose template, name or config-file list
	/// contains <paramref name="token"/> (case-insensitive). This is how a content family is found
	/// without typing its GUID: the shipped document is the source of both the match and the GUID.
	/// </summary>
	public static IslandAssetIndex ReadMatching(Stream assetsXml, string token)
	{
		return new IslandAssetIndex(Parse(assetsXml, (_, record) =>
			ContainsToken(record.Template) || ContainsToken(record.Name) || record.ConfigFiles.Any(ContainsToken)));

		bool ContainsToken(string? text) =>
			text != null && text.Contains(token, StringComparison.OrdinalIgnoreCase);
	}

	private static Dictionary<string, List<AssetRecord>> Parse(Stream assetsXml, Func<string?, AssetRecord, bool> accept, bool keepValues = false)
	{
		Dictionary<string, List<AssetRecord>> records = new(StringComparer.Ordinal);
		XmlReaderSettings settings = new()
		{
			DtdProcessing = DtdProcessing.Prohibit,
			IgnoreComments = true,
			IgnoreWhitespace = true,
			XmlResolver = null,
		};
		using XmlReader reader = XmlReader.Create(assetsXml, settings);
		int assetDepth = -1;
		int leafDepth = -1;
		string leafName = string.Empty;
		string? guid = null;
		string? template = null;
		string? name = null;
		bool? onlyVisibleInEditor = null;
		bool? initialVisibility = null;
		List<string> valuesSections = new();
		List<string> configFiles = new();
		List<string> skinList = new();
		List<string> skinFiles = new();
		// Element names by depth below the asset (index 0 = the asset's direct child), for ValueFields paths.
		List<string> path = new();
		List<(string, string)> valueFields = new();
		// Shipped assets.xml nests Asset elements inside Asset (8,088 nested elements inside 1,601
		// of 104,190 records in the 1800 document), e.g.
		// Asset/Values/ConstructionAI/UnlockReferenceAssets/Item/Asset. Those are references to other
		// records, not definitions, so their contents are skipped rather than replacing the outer
		// record's GUID, template and filename vector.
		Stack<int> nestedAssets = new();
		while (reader.Read())
		{
			if (reader.NodeType == XmlNodeType.Element)
			{
				if (reader.LocalName == "Asset")
				{
					if (assetDepth >= 0)
					{
						if (!reader.IsEmptyElement)
						{
							nestedAssets.Push(reader.Depth);
						}
						continue;
					}
					assetDepth = reader.IsEmptyElement ? -1 : reader.Depth;
					guid = null;
					template = null;
					name = null;
					onlyVisibleInEditor = null;
					initialVisibility = null;
					valuesSections = new List<string>();
					configFiles = new List<string>();
					skinList = new List<string>();
					skinFiles = new List<string>();
					valueFields = new List<(string, string)>();
					continue;
				}
				if (assetDepth < 0 || nestedAssets.Count > 0)
				{
					continue;
				}
				int depth = reader.Depth;
				if (keepValues)
				{
					int slot = depth - assetDepth - 1;
					while (path.Count > slot)
					{
						path.RemoveAt(path.Count - 1);
					}
					path.Add(reader.LocalName);
				}
				if (depth == assetDepth + 2)
				{
					// Direct children of <Values>: the asset's own record of which subsystems it carries.
					valuesSections.Add(reader.LocalName);
					continue;
				}
				if (depth == assetDepth + 1 || depth == assetDepth + 3 || depth == assetDepth + 5
					|| (depth == assetDepth + 6 && reader.LocalName == "SkinAssetGuid"))
				{
					// Leaf text of interest: Template, then Standard/Name, Standard/GUID and the
					// variation Item/Filename. The text node is read on the next iteration.
					leafName = reader.LocalName;
					leafDepth = depth;
				}
				continue;
			}
			if (reader.NodeType != XmlNodeType.Text && reader.NodeType != XmlNodeType.CDATA)
			{
				if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "Asset")
				{
					if (nestedAssets.Count > 0)
					{
						if (reader.Depth == nestedAssets.Peek())
						{
							nestedAssets.Pop();
						}
						continue;
					}
					if (reader.Depth == assetDepth)
					{
						AssetRecord record = new(template, name, valuesSections.ToArray(), configFiles.ToArray()) { OnlyVisibleInEditor = onlyVisibleInEditor, InitialVisibility = initialVisibility, ValueFields = valueFields.ToArray(), SkinList = skinList.ToArray(), SkinFiles = skinFiles.ToArray() };
						if (guid != null && accept(guid, record))
						{
							if (!records.TryGetValue(guid, out List<AssetRecord>? matches))
							{
								matches = new List<AssetRecord>();
								records.Add(guid, matches);
							}
							matches.Add(record);
						}
						assetDepth = -1;
					}
				}
				continue;
			}
			if (keepValues && assetDepth >= 0 && nestedAssets.Count == 0)
			{
				// Leaf text under Values: the element path from Values' child down to the text's parent.
				int leaf = reader.Depth - assetDepth - 1;
				if (leaf >= 2 && leaf <= path.Count && path[0] == "Values")
				{
					valueFields.Add((string.Join("/", path.Take(leaf).Skip(1)), reader.Value.Trim()));
				}
			}
			if (assetDepth < 0 || nestedAssets.Count > 0 || reader.Depth != leafDepth + 1)
			{
				continue;
			}
			string text = reader.Value.Trim();
			if (leafName == "Template" && leafDepth == assetDepth + 1)
			{
				template = text;
			}
			else if (leafName == "GUID" && leafDepth == assetDepth + 3)
			{
				guid = text;
			}
			else if (leafName == "OnlyVisibleInEditor" && leafDepth == assetDepth + 3 && valuesSections.Count > 0 && valuesSections[^1] == "Mesh")
			{
				onlyVisibleInEditor = text == "1";
			}
			else if (leafName == "InitialVisibility" && leafDepth == assetDepth + 3 && valuesSections.Count > 0 && valuesSections[^1] == "Mesh")
			{
				initialVisibility = text == "1";
			}
			else if (leafName == "Name" && leafDepth == assetDepth + 3)
			{
				name = text;
			}
			else if (leafName == "FileName" && leafDepth == assetDepth + 5 && valuesSections.Count > 0 && valuesSections[^1] == "Skin")
			{
				// Skin asset: Values/Skin/SkinVariations/Item/FileName.
				string filename = text.Replace("\\", "/");
				if (filename.Length > 0)
				{
					skinFiles.Add(filename);
				}
			}
			else if (leafName == "SkinAssetGuid" && leafDepth == assetDepth + 6 && valuesSections.Count > 0 && valuesSections[^1] == "Object")
			{
				// Values/Object/Skins/SkinList/Item/SkinAssetGuid.
				skinList.Add(text);
			}
			else if (leafName == "Filename" && leafDepth == assetDepth + 5)
			{
				string filename = text.Replace('\\', '/');
				if (filename.Length > 0)
				{
					configFiles.Add(filename);
				}
			}
		}
		return records;
	}

	/// <summary>
	/// Resolves the base asset's ordered filename vector using the serialized Variation value. A
	/// SkinGuid requires the separate skin-GUID branch and is deliberately left unresolved.
	/// </summary>
	public IslandAssetResolution Resolve(AreaObjectPlacement placement)
	{
		if (string.IsNullOrWhiteSpace(placement.Guid))
		{
			return new IslandAssetResolution(placement.Guid, placement.Variation, null, "placement has no GUID");
		}
		if (!_records.TryGetValue(placement.Guid, out List<AssetRecord>? matches))
		{
			return new IslandAssetResolution(placement.Guid, placement.Variation, null, "GUID not found in assets.xml (runtime marker; no direct ConfigFilename)", NonGraphic: true);
		}
		if (matches.Count != 1)
		{
			return new IslandAssetResolution(placement.Guid, placement.Variation, null, $"assets.xml has {matches.Count} Asset records for this GUID");
		}
		AssetRecord record = matches[0];
		string? hidden = Visibility != null
			? Visibility.HiddenReason(record)
			: record.OnlyVisibleInEditor == true ? $"Mesh/OnlyVisibleInEditor = 1 (asset; template {record.Template ?? "(none)"}, name '{record.Name}')"
			: record.InitialVisibility == false ? $"Mesh/InitialVisibility = 0, invisible on map load (asset; template {record.Template ?? "(none)"}, name '{record.Name}')"
			: null;
		if (hidden != null && IslandStage.Draws(hidden.StartsWith("Mesh/OnlyVisibleInEditor", StringComparison.Ordinal)))
		{
			// The active island stage draws what the game hides here: resolve the graphic as for any object and
			// carry the game's reason, so the ledger and the stage summary can say what was added.
			IslandAssetResolution drawn = ResolveGraphic(placement, record);
			return drawn with { HiddenInGame = hidden, Collectable = HasCollectable(record) };
		}
		if (hidden != null)
		{
			return new IslandAssetResolution(
				placement.Guid,
				placement.Variation,
				null,
				$"asset mesh is not shown in a loaded session: {hidden}; island stage '{IslandStage.CurrentLabel}' hides it",
				NonGraphic: true,
				Template: record.Template,
				AssetName: record.Name,
				ValuesSections: record.ValuesSections);
		}
		return ResolveGraphic(placement, record) with { Collectable = HasCollectable(record) };
	}

	/// <summary>
	/// Whether the asset carries the Collectable property (id 0x17b, getter sub_142011d90; its reader loads DestroyOnCollect,
	/// CollectOnSelection, CollectableType ...): on island load the engine snaps such an object's x and z to the tile centre
	/// (sub_140c102a0, see <see cref="IslandAssetResolution.Collectable"/>). Own Values child or the template's Properties.
	/// </summary>
	private bool HasCollectable(AssetRecord record) =>
		Visibility?.HasProperty(record.Template, record.ValuesSections, "Collectable")
		?? record.ValuesSections.Contains("Collectable", StringComparer.Ordinal);

	/// <summary>The graphic of a shipped record for one placement: Object/Variations entry Variation mod count.</summary>
	/// <summary>
	/// The graphic file the engine picks for a placement (<c>sub_140ca60e0</c>, PROVEN; called with the object GUID and a packed
	/// skin index / variation pair):
	/// <list type="bullet">
	/// <item>skin index: the placement's SkinGuid as its 1-based position in the asset's <c>Object/Skins/SkinList</c>
	/// (<c>sub_140ab30a0</c>); 0 when it is absent, is the asset's own GUID, or is not in the list;</item>
	/// <item>skin index &gt; 0: the skin asset's <c>Skin/SkinVariations</c> entry at the variation, and nothing when the variation
	/// is not below their count (no modulo on this branch);</item>
	/// <item>skin index 0: <c>Object/Variations</c>; the entry at the variation when it is below the count, else at
	/// variation % count, the variation read as an unsigned 32-bit value (so -1 is 0xFFFFFFFF).</item>
	/// </list>
	/// </summary>
	private IslandAssetResolution ResolveGraphic(AreaObjectPlacement placement, AssetRecord record)
	{
		uint variation = 0;
		if (placement.Variation != null)
		{
			if (!int.TryParse(placement.Variation, NumberStyles.Integer, CultureInfo.InvariantCulture, out int stated))
			{
				return new IslandAssetResolution(placement.Guid, placement.Variation, null, "Variation is not an integer");
			}
			variation = unchecked((uint)stated);
		}
		string? skinGuid = placement.SkinGuids.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
		int skinIndex = 0;
		if (skinGuid != null && !string.Equals(skinGuid, placement.Guid, StringComparison.Ordinal))
		{
			for (int i = 0; i < record.SkinList.Count; i++)
			{
				if (string.Equals(record.SkinList[i], skinGuid, StringComparison.Ordinal))
				{
					skinIndex = i + 1;
					break;
				}
			}
		}
		if (skinIndex > 0)
		{
			if (!_records.TryGetValue(skinGuid!, out List<AssetRecord>? skins) || skins.Count != 1)
			{
				return new IslandAssetResolution(placement.Guid, placement.Variation, null,
					$"skin asset {skinGuid} (Skins/SkinList entry {skinIndex}) NOT FOUND in assets.xml; the engine resolves no file (sub_140ca60e0 skin branch)",
					Template: record.Template, AssetName: record.Name, ValuesSections: record.ValuesSections);
			}
			IReadOnlyList<string> skinFiles = skins[0].SkinFiles;
			if (variation >= (uint)skinFiles.Count)
			{
				return new IslandAssetResolution(placement.Guid, placement.Variation, null,
					$"variation {variation} is not below skin {skinGuid}'s {skinFiles.Count} SkinVariations: the engine resolves no file (sub_140ca60e0 skin branch, no modulo)",
					NonGraphic: true, Template: record.Template, AssetName: record.Name, ValuesSections: record.ValuesSections);
			}
			string skinConfig = skinFiles[(int)variation];
			return new IslandAssetResolution(
				placement.Guid,
				placement.Variation,
				skinConfig,
				$"skin {skinGuid} (Skins/SkinList entry {skinIndex}) SkinVariations entry {variation}/{skinFiles.Count} (sub_140ca60e0)",
				Template: record.Template,
				AssetName: record.Name,
				ValuesSections: record.ValuesSections)
			{
				VariationCount = skinFiles.Count,
			};
		}
		string skinNote = skinGuid != null && !string.Equals(skinGuid, placement.Guid, StringComparison.Ordinal)
			? $"; SkinGuid {skinGuid} is not in the asset's Skins/SkinList, so the default Variations apply (sub_140ab30a0)"
			: "";
		IReadOnlyList<string> files = record.ConfigFiles;
		if (files.Count == 0)
		{
			// The shipped record names no file at all, so there is no graphic to resolve. The template
			// and the <Values> children are reported verbatim: the record itself is the evidence.
			string template = record.Template is { Length: > 0 } value ? value : "(none)";
			string sections = record.ValuesSections.Count == 0 ? "(none)" : string.Join(", ", record.ValuesSections);
			return new IslandAssetResolution(
				placement.Guid,
				placement.Variation,
				null,
				$"asset declares no graphic (template {template}, name '{record.Name}', <Values> children: {sections})",
				NonGraphic: true,
				Template: record.Template,
				AssetName: record.Name,
				ValuesSections: record.ValuesSections);
		}

		// sub_140ca60e0: below the count the variation itself, else variation % count (unsigned 32-bit).
		int selected = (int)(variation < (uint)files.Count ? variation : variation % (uint)files.Count);
		string config = files[selected];
		// A placement variation may name a .cfg object config or a .prp prop descriptor; both are
		// graphic resources the engine loads for that GUID (e.g. lamps and props select .prp).
		if (!config.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)
			&& !config.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
		{
			return new IslandAssetResolution(placement.Guid, placement.Variation, null, $"variation filename is neither .cfg nor .prp: {config}");
		}
		return new IslandAssetResolution(
			placement.Guid,
			placement.Variation,
			config,
			$"variation {variation} selects entry {selected}/{files.Count} (sub_140ca60e0){skinNote}",
			Template: record.Template,
			AssetName: record.Name,
			ValuesSections: record.ValuesSections)
		{
			VariationCount = files.Count,
		};
	}
}

/// <summary>
/// The asset records of the GUIDs the loaded island places (filled by the placement resolve, read-only for the
/// viewer's inspector). Only those GUIDs are kept, so the 289 MB document is never held.
/// </summary>
public static class PlacedAssetRecords
{
	private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, IslandAssetIndex.AssetRecord> Records = new(StringComparer.Ordinal);

	public static void Add(string guid, IslandAssetIndex.AssetRecord record) => Records.TryAdd(guid, record);

	public static IslandAssetIndex.AssetRecord? Find(string? guid) => guid != null && Records.TryGetValue(guid, out IslandAssetIndex.AssetRecord? record) ? record : null;

	public static void Clear() => Records.Clear();
}

/// <summary>
/// One placement's <c>assets.xml</c> outcome. <c>NonGraphic</c> marks a shipped asset record that
/// names no file at all (an audio spot, for example): that is not a failure, it is an asset with
/// nothing to draw. <c>Template</c>, <c>AssetName</c> and <c>ValuesSections</c> carry the shipped
/// fields the decision was read from; the section names are what the content census counts, so a
/// family the viewer does not consume (audio, particles) is reported instead of being absent.
/// </summary>
public sealed record IslandAssetResolution(
	string? Guid,
	string? Variation,
	string? ConfigPath,
	string Reason,
	bool NonGraphic = false,
	string? Template = null,
	string? AssetName = null,
	IReadOnlyList<string>? ValuesSections = null)
{
	public bool Resolved => ConfigPath != null;

	/// <summary>
	/// The game's reason for hiding this object in a running session (<c>Mesh/InitialVisibility 0</c> or
	/// <c>Mesh/OnlyVisibleInEditor 1</c>) when the active <see cref="IslandStage"/> draws it anyway; null otherwise.
	/// </summary>
	public string? HiddenInGame { get; init; }

	/// <summary>
	/// The asset has the Collectable property: the engine's object reader (<c>sub_140c102a0</c>, island load branch) sets the
	/// read Position's x and z to <c>floorf(v) + [0x14550d700]</c> (0.5, <c>addss</c> at 0x140c10c16 / 0x140c10c2f) before
	/// the island transform.
	/// </summary>
	public bool Collectable { get; init; }

	/// <summary>How many <c>Object/Variations</c> files the asset record names (0 when the record was not reached).</summary>
	public int VariationCount { get; init; }
}
