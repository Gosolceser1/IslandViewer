using System.Globalization;
using System.Text.RegularExpressions;

namespace IslandEditor.Sequence;

/// <summary>
/// One <c>&lt;PropSet&gt;</c> of <c>data/config/engine/prop_sets/prop_sets.xml</c>, read with the
/// engine's own element order.
///
/// <para><b>Section order.</b> <c>CPropSet::Load</c> 0x141e03c50 walks a fixed three-entry name
/// table at 0x1451fa138 — <c>Large</c> (0x14520293c), <c>Medium</c> (0x145054de0), <c>Small</c>
/// (0x145202998) — and stores each section at <c>+0x20 + i*0x30</c> of the set object. A section the
/// set does not ship keeps the reader's defaults.</para>
///
/// <para><b>Section fields.</b> The section reader 0x141e03a00 reads, in this order, the float
/// properties <c>Radius</c> (0x1450b8fd0, +0x00), <c>ThresholdMin</c> (0x145202988, +0x04),
/// <c>ThresholdMax</c> (0x145202978, +0x08), <c>VegetateThresholdMin</c> (0x1452029b8, +0x0c) and
/// <c>VegetateThresholdMax</c> (0x1452029a0, +0x10), then every child element whose name is the
/// four characters <c>Prop</c> (immediate 0x1450d6210 compared at 4 bytes) into a vector of
/// <c>0x60</c>-byte records.</para>
///
/// <para><b>Prop fields.</b> The prop reader 0x141e03950 reads <c>FileName</c> (0x145050f88, +0x00),
/// <c>GroundType</c> (0x1451f5dc8, +0x28), <c>Probability</c> (0x145112ba8, +0x4c),
/// <c>MinScaleFactor</c> (0x145202968, +0x50), <c>MaxScaleFactor</c> (0x145202958, +0x54),
/// <c>AdaptTerrainHeight</c> (0x1451ea018, +0x58, bool) and <c>Vegetate</c> (0x145202948, +0x59,
/// bool).</para>
///
/// <para><b>Absent versus zero.</b> The reader's property calls take a default, so a missing field
/// becomes the default rather than a shipped value. This model keeps <c>null</c> for every field the
/// document does not carry, so the caller can report it; the two booleans are the exception, because
/// the engine's default for a bool is <c>0</c> and is therefore itself the engine's answer.</para>
/// </summary>
public sealed record PropSetDocument(
	string Name,
	IReadOnlyList<PropSetSection> Sections,
	IReadOnlyList<string> GroundTypes)
{
	/// <summary>The three sections the engine reads, in its own order (0x1451fa138).</summary>
	public static IReadOnlyList<string> SectionNames { get; } = ["Large", "Medium", "Small"];

	public int PropCount => Sections.Sum(section => section.Props.Count);

	/// <summary>
	/// Reads one named set out of the document text, or <c>null</c> when no <c>&lt;PropSet&gt;</c>
	/// carries that exact <c>&lt;Name&gt;</c>. The comparison is ordinal, like the map lookup in
	/// <c>FUN_141e038a0</c> (a name, not a substring).
	/// </summary>
	public static PropSetDocument? Parse(string text, string name)
	{
		Element root = Element.Parse(text);
		if (root.Child("PropSets") is not { } propSets)
		{
			return null;
		}
		Element? set = propSets.Children
			.FirstOrDefault(child => child.Name == "PropSet" && string.Equals(child.Child("Name")?.Value, name, StringComparison.Ordinal));
		if (set == null)
		{
			return null;
		}
		List<PropSetSection> sections = new();
		foreach (string sectionName in SectionNames)
		{
			if (set.Child(sectionName) is not { } node)
			{
				continue;
			}
			List<PropSetProp> props = node.Children
				.Where(child => child.Name == "Prop")
				.Select(ReadProp)
				.ToList();
			sections.Add(new PropSetSection(
				sectionName,
				Number(node, "Radius"),
				Number(node, "ThresholdMin"),
				Number(node, "ThresholdMax"),
				Number(node, "VegetateThresholdMin"),
				Number(node, "VegetateThresholdMax"),
				props));
		}
		return new PropSetDocument(name, sections, ReadGroundTypes(text));
	}

	/// <summary>
	/// The document's <c>&lt;GroundTypes&gt;</c> list, in document order. The document reader
	/// 0x141e029a0 opens <c>GroundTypes</c> (0x145202b78) and its loop at 0x141e03300 compares each
	/// child's name against the ten characters <c>GroundType</c> (0x1451f5dc8) and appends the child's
	/// <c>Name</c> to a string vector at <c>+0x40</c>. <c>0x141eff7d0</c> then maps every terrain
	/// material to an index in that vector by comparing the material's own ground type against it.
	/// </summary>
	public static IReadOnlyList<string> ReadGroundTypes(string text)
	{
		Element root = Element.Parse(text);
		if (root.Child("PropSets")?.Child("GroundTypes") is not { } groundTypes)
		{
			return Array.Empty<string>();
		}
		return groundTypes.Children
			.Where(child => child.Name == "GroundType")
			.Select(child => child.Child("Name")?.Value)
			.Where(value => !string.IsNullOrEmpty(value))
			.Select(value => value!)
			.ToList();
	}

	private static PropSetProp ReadProp(Element node) => new(
		Text(node, "FileName"),
		Text(node, "GroundType"),
		Number(node, "Probability"),
		Number(node, "MinScaleFactor"),
		Number(node, "MaxScaleFactor"),
		Flag(node, "AdaptTerrainHeight"),
		Flag(node, "Vegetate"));

	private static string? Text(Element node, string name) =>
		node.Child(name) is { Value.Length: > 0 } child ? child.Value : null;

	private static float? Number(Element node, string name)
	{
		string? text = Text(node, name);
		if (text == null)
		{
			return null;
		}
		return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;
	}

	private static bool Flag(Element node, string name) =>
		Text(node, name) is { } text && text != "0" && !text.Equals("False", StringComparison.OrdinalIgnoreCase);

	/// <summary>
	/// The document's element shape: every leaf is <c>&lt;Name&gt;value&lt;/&gt;</c> and every container
	/// is <c>&lt;Name&gt;…&lt;/&gt;</c>, so a stack over the <c>&lt;…&gt;</c> tokens is the whole
	/// grammar. Whitespace between elements is insignificant.
	/// </summary>
	private sealed class Element
	{
		private static readonly Regex Token = new("<([^<>]*)>", RegexOptions.CultureInvariant);

		private Element(string name)
		{
			Name = name;
		}

		public string Name { get; }

		public string Value { get; private set; } = "";

		public List<Element> Children { get; } = new();

		public Element? Child(string name) => Children.FirstOrDefault(child => child.Name == name);

		public static Element Parse(string text)
		{
			Element root = new("#root");
			Stack<Element> open = new();
			open.Push(root);
			int position = 0;
			foreach (Match match in Token.Matches(text))
			{
				string value = text[position..match.Index].Trim();
				if (value.Length > 0 && open.Count > 0)
				{
					open.Peek().Value = value;
				}
				position = match.Index + match.Length;
				string tag = match.Groups[1].Value;
				if (tag == "/")
				{
					if (open.Count > 1)
					{
						open.Pop();
					}
					continue;
				}
				Element element = new(tag);
				open.Peek().Children.Add(element);
				open.Push(element);
			}
			return root;
		}
	}
}

/// <summary>
/// One of a set's three sections (<c>Large</c>/<c>Medium</c>/<c>Small</c>). <c>Radius</c> is the
/// circle radius the density pass draws per static prop object and the radius the slope test samples
/// (<c>prop_generate.fx:107,115,352-355</c>); the two threshold pairs are the density band a candidate
/// must fall in (<c>prop_generate.fx:341-348</c>), the <c>Vegetate</c> pair being used when
/// <c>SampleVegetateMask</c> exceeds 0.7.
/// </summary>
public sealed record PropSetSection(
	string Name,
	float? Radius,
	float? ThresholdMin,
	float? ThresholdMax,
	float? VegetateThresholdMin,
	float? VegetateThresholdMax,
	IReadOnlyList<PropSetProp> Props);

/// <summary>
/// One <c>&lt;Prop&gt;</c> of a section: the <c>.prp</c> to instantiate, the ground type it belongs
/// to, its selection weight, its uniform-scale range and the two engine flags.
/// </summary>
public sealed record PropSetProp(
	string? FileName,
	string? GroundType,
	float? Probability,
	float? MinScaleFactor,
	float? MaxScaleFactor,
	bool AdaptTerrainHeight,
	bool Vegetate);
