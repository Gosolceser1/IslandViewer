using System.Xml;

namespace IslandEditor.Sequence;

/// <summary>
/// Whether an Anno 1800 asset's mesh is shown in a loaded session, from the asset's own <c>Values/Mesh</c> fields
/// and the defaults the engine loads beside <c>assets.xml</c>. Not a folder or name rule.
///
/// <para>The fields: <c>Mesh/OnlyVisibleInEditor</c> and <c>Mesh/InitialVisibility</c>, read by one engine
/// function (<c>0x1422b25a0</c>): <c>0x1422b2831 LEA RDX,"OnlyVisibleInEditor"</c> (0x1452e68f0) and
/// <c>0x1422b2971 LEA RDX,"InitialVisibility"</c> (0x1452e6928), both through the field accessor
/// <c>0x140077d90</c> with the default argument <c>R9 = 0</c> (<c>XOR R9D,R9D</c> at 0x1422b282e / 0x1422b296e).
/// <c>properties-toolone.xml</c> describes <c>InitialVisibility</c> as "false = Object is set to invisible on
/// map load (first session enter)".</para>
///
/// <para>The defaults: the engine opens <c>assets.xml</c>, <c>properties.xml</c> and <c>templates.xml</c> from
/// <c>data/config/export/main/asset/</c> in one function (0x1400e0ea8 / 0x1400e0ecf / 0x1400e0ef6).
/// <c>properties.xml</c> <c>DefaultValues/Mesh</c> gives <c>InitialVisibility 1</c>; a template's
/// <c>Properties/Mesh</c> overrides it (<c>FishShoal</c>: <c>OnlyVisibleInEditor 1</c>). The order asset value,
/// then template value, then property default, then the reader's 0 is the asset system's merge order. It is
/// INFERRED, not read from the merge code; the reader's 0 alone would hide every object without the field.</para>
/// </summary>
public sealed class AssetMeshVisibility
{
	public const string AssetFolder = "data/config/export/main/asset/";
	public const string TemplatesFile = AssetFolder + "templates.xml";
	public const string PropertiesFile = AssetFolder + "properties.xml";

	private readonly Dictionary<string, (bool? EditorOnly, bool? Initial)> _templates;
	private readonly Dictionary<string, HashSet<string>> _templateProperties = new(StringComparer.Ordinal);
	private readonly bool? _defaultEditorOnly;
	private readonly bool? _defaultInitial;

	private AssetMeshVisibility(Dictionary<string, (bool?, bool?)> templates, bool? defaultEditorOnly, bool? defaultInitial)
	{
		_templates = templates;
		_defaultEditorOnly = defaultEditorOnly;
		_defaultInitial = defaultInitial;
	}

	/// <summary>Templates that state a Mesh visibility field.</summary>
	public int TemplatesWithMeshVisibility => _templates.Count;

	/// <summary>Reads the two default documents; a missing one is printed and contributes nothing.</summary>
	public static AssetMeshVisibility Read(IGameDataSource source)
	{
		Dictionary<string, (bool?, bool?)> templates = new(StringComparer.Ordinal);
		Dictionary<string, HashSet<string>> templateProperties = new(StringComparer.Ordinal);
		if (source.TryFind(TemplatesFile, out _))
		{
			using MemoryStream stream = new(source.Read(TemplatesFile), writable: false);
			ReadTemplates(stream, templates, templateProperties);
		}
		else
		{
			Console.WriteLine($"NOT FOUND  {TemplatesFile}: template Mesh visibility defaults are not applied");
		}
		bool? editorOnly = null;
		bool? initial = null;
		if (source.TryFind(PropertiesFile, out _))
		{
			using MemoryStream stream = new(source.Read(PropertiesFile), writable: false);
			(editorOnly, initial) = ReadPropertyDefaults(stream);
		}
		else
		{
			Console.WriteLine($"NOT FOUND  {PropertiesFile}: property Mesh visibility defaults are not applied");
		}
		AssetMeshVisibility result = new(templates, editorOnly, initial);
		foreach ((string template, HashSet<string> properties) in templateProperties)
		{
			result._templateProperties[template] = properties;
		}
		return result;
	}

	/// <summary>
	/// The effective visibility of <paramref name="record"/> and where each value came from; null when the
	/// mesh is shown, otherwise the reason it is not.
	/// </summary>
	public string? HiddenReason(IslandAssetIndex.AssetRecord record)
	{
		(bool? templateEditorOnly, bool? templateInitial) = record.Template != null && _templates.TryGetValue(record.Template, out var t) ? t : (null, null);
		(bool editorOnly, string editorSource) = Pick(record.OnlyVisibleInEditor, templateEditorOnly, _defaultEditorOnly, record.Template);
		(bool initial, string initialSource) = Pick(record.InitialVisibility, templateInitial, _defaultInitial, record.Template);
		if (editorOnly)
		{
			return $"Mesh/OnlyVisibleInEditor = 1 ({editorSource}; template {record.Template ?? "(none)"}, name '{record.Name}')";
		}
		if (!initial)
		{
			return $"Mesh/InitialVisibility = 0, invisible on map load ({initialSource}; template {record.Template ?? "(none)"}, name '{record.Name}')";
		}
		return null;
	}

	private static (bool Value, string Source) Pick(bool? asset, bool? template, bool? property, string? templateName) =>
		asset is { } a ? (a, "asset")
		: template is { } t ? (t, $"template {templateName}")
		: property is { } p ? (p, "properties.xml DefaultValues")
		: (false, "reader default 0 at 0x140077d90");

	private static XmlReader Open(Stream stream) => XmlReader.Create(stream, new XmlReaderSettings
	{
		DtdProcessing = DtdProcessing.Prohibit,
		IgnoreComments = true,
		IgnoreWhitespace = true,
		XmlResolver = null,
	});

	/// <summary><c>Template/Name</c> and <c>Template/Properties/Mesh/{OnlyVisibleInEditor,InitialVisibility}</c>.</summary>
	/// <summary>
	/// Whether an asset carries the property <paramref name="property"/>: its own <c>Values</c> child, or its template's
	/// <c>Properties</c> child in <c>templates.xml</c> (an asset has every property its template declares).
	/// </summary>
	public bool HasProperty(string? template, IReadOnlyList<string> assetSections, string property) =>
		assetSections.Contains(property, StringComparer.Ordinal)
		|| (template != null && _templateProperties.TryGetValue(template, out HashSet<string>? properties) && properties.Contains(property));

	private static void ReadTemplates(Stream stream, Dictionary<string, (bool?, bool?)> templates, Dictionary<string, HashSet<string>> templateProperties)
	{
		using XmlReader reader = Open(stream);
		List<string> path = [];
		HashSet<string> properties = new(StringComparer.Ordinal);
		string? name = null;
		bool? editorOnly = null;
		bool? initial = null;
		while (reader.Read())
		{
			if (reader.NodeType == XmlNodeType.Element)
			{
				if (reader.LocalName == "Template")
				{
					name = null;
					editorOnly = null;
					initial = null;
					properties = new HashSet<string>(StringComparer.Ordinal);
				}
				else if (path.Count >= 2 && path[^1] == "Properties" && path[^2] == "Template")
				{
					properties.Add(reader.LocalName);
				}
				if (!reader.IsEmptyElement)
				{
					path.Add(reader.LocalName);
				}
			}
			else if (reader.NodeType == XmlNodeType.EndElement)
			{
				if (reader.LocalName == "Template" && name != null && (editorOnly != null || initial != null))
				{
					templates[name] = (editorOnly, initial);
				}
				if (reader.LocalName == "Template" && name != null && properties.Count > 0)
				{
					templateProperties[name] = properties;
				}
				if (path.Count > 0)
				{
					path.RemoveAt(path.Count - 1);
				}
			}
			else if (reader.NodeType == XmlNodeType.Text && path.Count >= 2)
			{
				string leaf = path[^1];
				string parent = path[^2];
				if (leaf == "Name" && parent == "Template")
				{
					name = reader.Value.Trim();
				}
				else if (parent == "Mesh" && path.Count >= 3 && path[^3] == "Properties")
				{
					if (leaf == "OnlyVisibleInEditor")
					{
						editorOnly = reader.Value.Trim() == "1";
					}
					else if (leaf == "InitialVisibility")
					{
						initial = reader.Value.Trim() == "1";
					}
				}
			}
		}
	}

	/// <summary><c>DefaultValues/Mesh/{OnlyVisibleInEditor,InitialVisibility}</c> of <c>properties.xml</c>.</summary>
	private static (bool?, bool?) ReadPropertyDefaults(Stream stream)
	{
		using XmlReader reader = Open(stream);
		List<string> path = [];
		bool? editorOnly = null;
		bool? initial = null;
		while (reader.Read())
		{
			if (reader.NodeType == XmlNodeType.Element && !reader.IsEmptyElement)
			{
				path.Add(reader.LocalName);
			}
			else if (reader.NodeType == XmlNodeType.EndElement && path.Count > 0)
			{
				path.RemoveAt(path.Count - 1);
			}
			else if (reader.NodeType == XmlNodeType.Text && path.Count >= 3 && path[^2] == "Mesh" && path[^3] == "DefaultValues")
			{
				if (path[^1] == "OnlyVisibleInEditor")
				{
					editorOnly ??= reader.Value.Trim() == "1";
				}
				else if (path[^1] == "InitialVisibility")
				{
					initial ??= reader.Value.Trim() == "1";
				}
			}
		}
		return (editorOnly, initial);
	}
}
