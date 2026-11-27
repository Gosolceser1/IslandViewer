using System.Globalization;

namespace IslandEditor.Viewer.EngineConfig;

/// <summary>One field value as the engine reader for its tag reads it.</summary>
/// <param name="Parsed">The typed value (string, int, float, bool), or null when the text does not parse as the engine's kind.</param>
public readonly record struct EngineValue(EngineField Field, string Text, object? Parsed);

/// <summary>A tag present under a config that its type's serializer does not read.</summary>
public readonly record struct EngineUnread(string Tag, string Text, int ChildCount);

/// <summary>One <c>&lt;Config&gt;</c> as the engine's dispatch sees it.</summary>
public sealed class EngineConfigNode
{
	/// <summary>The type the <c>&lt;ConfigType&gt;</c> text names in the engine table, or null when it names none.</summary>
	public required EngineConfigType? Type { get; init; }

	/// <summary>The raw <c>&lt;ConfigType&gt;</c> text.</summary>
	public required string TypeText { get; init; }

	/// <summary>The parsed element, for consumers of tags no recovered serializer reads (MODEL/DECAL/CLOTH, MATERIAL shader parameters).</summary>
	public required PropNode Source { get; init; }

	/// <summary>
	/// A field as text: the engine-read value when the type's serializer reads the tag, else the element's own text
	/// (a tag whose serializer is not recovered, see <see cref="EngineConfigSchema"/>).
	/// </summary>
	public string? Field(string tag) => Values.TryGetValue(tag, out EngineValue value) ? value.Text : Source.Text(tag);

	/// <summary>A float field: the engine reader's parse when it reads the tag, else the element text parsed invariantly.</summary>
	public float? Float(string tag) =>
		Values.TryGetValue(tag, out EngineValue value) ? value.Parsed as float?
		: float.TryParse(Source.Text(tag), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsed) ? parsed : null;

	/// <summary>Child configs in document order, across every list.</summary>
	public IEnumerable<EngineConfigNode> Children => Lists.Values.SelectMany(list => list);

	public Dictionary<string, EngineValue> Values { get; } = new(StringComparer.Ordinal);

	/// <summary>Child config lists by their group tag (<c>Models</c>, <c>Transformer</c>, <c>Materials</c>, ...).</summary>
	public Dictionary<string, List<EngineConfigNode>> Lists { get; } = new(StringComparer.Ordinal);

	public List<EngineUnread> Unread { get; } = [];

	public T? Get<T>(string tag) where T : struct => Values.TryGetValue(tag, out EngineValue value) && value.Parsed is T typed ? typed : null;

	public string? Text(string tag) => Values.TryGetValue(tag, out EngineValue value) ? value.Text : null;

	public IEnumerable<EngineConfigNode> List(string group) => Lists.TryGetValue(group, out List<EngineConfigNode>? list) ? list : [];

	/// <summary>This node and every node below it, depth first.</summary>
	public IEnumerable<EngineConfigNode> Walk()
	{
		yield return this;
		foreach (EngineConfigNode child in Lists.Values.SelectMany(list => list).SelectMany(node => node.Walk()))
		{
			yield return child;
		}
	}
}

/// <summary>
/// Anno 1800: loads a <c>.cfg</c> the way the engine's dispatch does (<c>docs/anno1800/engine/ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md</c>):
/// each <c>&lt;Config&gt;</c> is typed by its <c>&lt;ConfigType&gt;</c> through the 31-name table, its fields are read with the
/// reader its type's serializer uses, a child element holding <c>&lt;Config&gt;</c> nodes is a config list
/// (<c>0x141c98090</c>), and every other tag is recorded as unread for that type. Nothing is skipped silently and no
/// value is defaulted: an absent field is simply not in <see cref="EngineConfigNode.Values"/>.
/// </summary>
public static class EngineConfigLoader
{
	/// <summary>Loads every top-level <c>&lt;Config&gt;</c> of a parsed document.</summary>
	public static IReadOnlyList<EngineConfigNode> Load(PropNode document) =>
		document.Children.Where(child => child.Name == "Config").Select(LoadConfig).ToArray();

	public static EngineConfigNode LoadConfig(PropNode config)
	{
		string typeText = config.Text("ConfigType")?.Trim() ?? "";
		EngineConfigType? type = EngineConfigSchema.Find(typeText);
		EngineConfigNode node = new() { Type = type, TypeText = typeText, Source = config };
		Dictionary<string, EngineField> fields = type?.Fields.ToDictionary(field => field.Tag, StringComparer.Ordinal) ?? [];
		foreach (PropNode child in config.Children)
		{
			if (child.Name == "ConfigType")
			{
				node.Values[child.Name] = new EngineValue(EngineConfigSchema.ConfigTypeField, typeText, typeText);
				continue;
			}
			if (fields.TryGetValue(child.Name, out EngineField field))
			{
				node.Values[child.Name] = new EngineValue(field, child.Value, Parse(field.Kind, child.Value));
				continue;
			}
			if (child.Children.Count > 0 && child.Children.All(grand => grand.Name == "Config"))
			{
				node.Lists[child.Name] = child.Children.Select(LoadConfig).ToList();
				continue;
			}
			node.Unread.Add(new EngineUnread(child.Name, child.Value, child.Children.Count));
		}
		return node;
	}

	private static object? Parse(EngineFieldKind kind, string text)
	{
		string value = text.Trim();
		return kind switch
		{
			EngineFieldKind.String or EngineFieldKind.FileName or EngineFieldKind.Raw => value,
			EngineFieldKind.Int => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) ? i
				: uint.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint u) ? unchecked((int)u) : null,
			EngineFieldKind.Float => float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : null,
			EngineFieldKind.Bool => value switch { "1" => true, "0" => false, _ => null },
			_ => null,
		};
	}
}

/// <summary>Population census of what the engine table reads and what it does not, per ConfigType.</summary>
public sealed class EngineConfigCensus
{
	private readonly Dictionary<string, int> _configs = new(StringComparer.Ordinal);
	private readonly Dictionary<string, string> _examples = new(StringComparer.Ordinal);
	private readonly Dictionary<string, (int Count, string Example)> _parameterValues = new(StringComparer.Ordinal);
	private readonly Dictionary<string, (int Count, string Example, HashSet<string> Keys)> _shaderIds = new(StringComparer.Ordinal);
	private readonly Dictionary<(string Type, string Tag), (int Count, string Example)> _unread = new();
	private readonly Dictionary<(string Type, string Tag), int> _badValues = new();
	private int _documents;

	public void Add(string path, IReadOnlyList<EngineConfigNode> roots)
	{
		_documents++;
		foreach (EngineConfigNode node in roots.SelectMany(root => root.Walk()))
		{
			string type = node.Type?.Name ?? $"(not in table: '{node.TypeText}')";
			_configs[type] = _configs.GetValueOrDefault(type) + 1;
			_examples.TryAdd(type, path);
			if (type == "MATERIAL")
			{
				foreach (string key in (string[])["ADJUST_TO_TERRAIN_HEIGHT", "VERTEX_COLORED_TERRAIN_ADAPTION", "ABSOLUTE_TERRAIN_ADAPTION"])
				{
					if (node.Source.Text(key)?.Trim() is { Length: > 0 } value)
					{
						string histogramKey = $"{key}={value} (ShaderID {node.Field("ShaderID") ?? "?"})";
						(int c, string e) = _parameterValues.GetValueOrDefault(histogramKey, (0, path));
						_parameterValues[histogramKey] = (c + 1, e);
					}
				}
			}
			if (type == "MATERIAL" && node.Field("ShaderID") is { } shaderId)
			{
				(int count, string example, HashSet<string> keys) = _shaderIds.GetValueOrDefault(shaderId, (0, path, new HashSet<string>(StringComparer.Ordinal)));
				foreach (PropNode child in node.Source.Children)
				{
					keys.Add(child.Name);
				}
				_shaderIds[shaderId] = (count + 1, example, keys);
			}
			foreach (EngineUnread unread in node.Unread)
			{
				(int count, string example) = _unread.GetValueOrDefault((type, unread.Tag), (0, path));
				_unread[(type, unread.Tag)] = (count + 1, example);
			}
			foreach (EngineValue value in node.Values.Values.Where(value => value.Parsed == null))
			{
				_badValues[(type, value.Field.Tag)] = _badValues.GetValueOrDefault((type, value.Field.Tag)) + 1;
			}
		}
	}

	public IEnumerable<string> Report()
	{
		yield return $"cfg engine table: {_documents:N0} document(s), {_configs.Values.Sum():N0} config node(s)";
		foreach ((string type, int count) in _configs.OrderByDescending(pair => pair.Value))
		{
			EngineConfigType? schema = EngineConfigSchema.Find(type);
			string serializer = schema == null ? "not in the ConfigType table" : schema.Serializer == null ? "serializer NOT FOUND" : $"{schema.Serializer} ({(schema.Proven ? "proven" : "INFERRED")}, {schema.Fields.Count} field(s))";
			var unread = _unread.Where(pair => pair.Key.Type == type).OrderByDescending(pair => pair.Value.Count).ToArray();
			yield return $"cfg  {type,-24} {count,8:N0} node(s)  {serializer}  e.g. {_examples.GetValueOrDefault(type)}  unread tag(s) {unread.Length}"
				+ (unread.Length == 0 ? "" : ": " + string.Join(", ", unread.Take(14).Select(pair => $"{pair.Key.Tag} {pair.Value.Count:N0}")) + (unread.Length > 14 ? ", ..." : ""));
		}
		foreach ((string key, (int count, string example)) in _parameterValues.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			yield return $"cfg  MATERIAL parameter {key}: {count:N0} material(s), e.g. {example}";
		}
		foreach ((string id, (int count, string example, HashSet<string> keys)) in _shaderIds.OrderByDescending(pair => pair.Value.Count))
		{
			yield return $"cfg  MATERIAL ShaderID {id,3}: {count,7:N0} material(s), e.g. {example}; keys: {string.Join(" ", keys.Where(key => key.Contains("ENABLED", StringComparison.Ordinal) || key.Contains("Tex", StringComparison.Ordinal) || key.Contains("Alpha", StringComparison.Ordinal) || key.Contains("TERRAIN", StringComparison.Ordinal) || key.Contains("Blend", StringComparison.OrdinalIgnoreCase)).OrderBy(key => key, StringComparer.Ordinal))}";
		}
		foreach (((string type, string tag), int count) in _badValues.OrderByDescending(pair => pair.Value))
		{
			yield return $"NOT FOUND  cfg {type}/{tag}: {count:N0} value(s) do not parse as the engine reader's type";
		}
	}
}
