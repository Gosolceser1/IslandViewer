using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// The island's <c>gamedata.data</c> manager tree, exposed section by section. Top-level managers
/// appear in <see cref="Sections"/> with their own attribute names, and paths in the outer document
/// can be read through <see cref="Attributes"/>. Embedded placement documents are decoded through
/// the shipped schema into <see cref="StaticPlacements"/>; the outer-document node/attribute counts
/// do not include those payloads.
/// </summary>
public sealed class GameDataTree
{
	private readonly FileDbDocument _document;

	private GameDataTree(FileDbDocument document, IReadOnlyList<GameDataSection> sections, IReadOnlyList<AreaObjectPlacement> staticPlacements, int nodeCount, int attributeCount)
	{
		_document = document;
		Sections = sections;
		StaticPlacements = staticPlacements;
		NodeCount = nodeCount;
		AttributeCount = attributeCount;
	}

	/// <summary>
	/// The whole gamedata document as the shipped schema decodes it (the same conversion the placements are read from), for
	/// the session managers this class does not model yet (IrrigationManager, WorldManager grids, AnimalManager).
	/// </summary>
	public XDocument? Xml { get; private init; }

	/// <summary>Top-level managers, in document order.</summary>
	public IReadOnlyList<GameDataSection> Sections { get; }

	/// <summary>Static placement records decoded from the nested AreaManagerData FileDB documents.</summary>
	public IReadOnlyList<AreaObjectPlacement> StaticPlacements { get; }

	/// <summary>Tag count in the outer FileDB document; embedded FileDB payloads are not included.</summary>
	public int NodeCount { get; }

	/// <summary>Attribute count in the outer FileDB document; embedded FileDB payloads are not included.</summary>
	public int AttributeCount { get; }

	public static GameDataTree Read(FileDbDocument document, GameFileDbFormat format)
	{
		const string root = "GameSessionManager/";
		List<FileDbNode> nodes = document.Nodes().ToList();
		List<GameDataSection> sections = new();
		foreach (FileDbNode node in nodes)
		{
			if (!node.Path.StartsWith(root, StringComparison.Ordinal))
			{
				continue;
			}
			string rest = node.Path[root.Length..];
			if (rest.Length == 0 || rest.Contains('/'))
			{
				continue;
			}
			sections.Add(new GameDataSection(node.Path, rest, node.Attributes.Select(attribute => attribute.Name).ToArray()));
		}
		int attributes = nodes.Sum(node => node.Attributes.Count);
		IReadOnlyList<AreaObjectPlacement> placements = ReadStaticPlacements(document, format, out XDocument xml);
		return new GameDataTree(document, sections, placements, nodes.Count, attributes) { Xml = xml };
	}

	private static IReadOnlyList<AreaObjectPlacement> ReadStaticPlacements(FileDbDocument document, GameFileDbFormat format, out XDocument xml)
	{
		FileDbSchema schema = FileDbSchemaLibrary.For(format.SchemaSet, FileDbDocumentKind.GameData);
		xml = XDocument.Parse(FileDbXmlConverter.ToXml(document, schema, format, "gamedata.data"));
		XElement[] managers = xml.Descendants("AreaManagerData")
			.SelectMany(manager => manager.Elements("None"))
			.SelectMany(section => section.Elements("Data"))
			.SelectMany(data => data.Elements("Content"))
			.SelectMany(content => content.Elements("AreaObjectManager"))
			.ToArray();
		// The engine reads every <objects> array under AreaObjectManager, not only <GameObject>
		// (IslandGameObject.ReadAll takes the parent tag as the Container). Print what this island
		// actually carries so a missing container is visible instead of silently dropped.
		foreach (XElement manager in managers)
		{
			foreach (XElement container in manager.Elements())
			{
				int count = container.Elements("objects").SelectMany(array => array.Elements("None")).Count();
				if (count > 0)
				{
					Console.WriteLine($"gamedata  AreaObjectManager/{container.Name.LocalName}/objects: {count:N0}");
				}
			}
		}
		// The engine reads every <objects> array under AreaObjectManager and uses the parent tag as
		// the Container (IslandGameObject.ReadAll: list2[count-2]). <GameObject> and <EditorObject>
		// are both drawn object layers; the editor's layer carries the preplaced island buildings.
		// Reading only <GameObject> dropped 34 of this island's 90 objects.
		IEnumerable<(XElement Item, string Container)> objects = managers
			.SelectMany(manager => manager.Elements())
			.SelectMany(container => container.Elements("objects")
				.SelectMany(array => array.Elements("None"))
				.Select(item => (Item: item, Container: container.Name.LocalName)));

		List<AreaObjectPlacement> placements = new();
		foreach ((XElement item, string container) in objects)
		{
			// The engine's object world matrix is S(Mesh/Scale) * R(Mesh/Orientation or -Direction)
			// * T(Position) (IslandGameObject.Read / ConfigTransform.Compose). The two Mesh fields are
			// carried verbatim so the scene layer can compose the same matrix instead of defaulting
			// the scale to 1 and the orientation to the yaw.
			XElement? mesh = item.Element("Mesh");
			// A <Prop> child overrides the mesh transform for that object (IslandGameObject.Read:
			// position/rotation/scale/color from Prop when present, else from Mesh). The Prop
			// transform fields are raw 4-byte float payloads, so they arrive as hex text.
			XElement? prop = item.Element("Prop");
			placements.Add(new AreaObjectPlacement(
				DirectValue(item, "guid"),
				DirectValue(item, "ObjectFolderID"),
				prop?.Element("Position")?.Value ?? DirectValue(item, "Position"),
				DirectValue(item, "Direction"),
				DirectValue(item, "Variation"),
				item.DescendantsAndSelf().Where(element => element.Name.LocalName == "Variation").Select(element => element.Value).ToArray(),
				item.DescendantsAndSelf().Where(element => element.Name.LocalName == "SkinGuid").Select(element => element.Value).ToArray(),
				BuildPlacementData(item),
				prop?.Element("Scale")?.Value ?? mesh?.Element("Scale")?.Value,
				prop?.Element("Rotation")?.Value ?? mesh?.Element("Orientation")?.Value,
				prop?.Element("Color")?.Value,
				mesh?.Element("DyeColorDetail")?.Value,
				container,
				item.Element("DynamicVariation")?.Element("ConfigFilename")?.Value)
			{
				Conditions = uint.TryParse(mesh?.Element("Conditions")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint conditions) ? conditions : 0u,
				CurrentSequenceId = int.TryParse(mesh?.Element("SequenceData")?.Element("CurrentSequenceID")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int sequence) ? sequence : -1,
			});
		}
		return placements;
	}

	private static AreaObjectDataNode BuildPlacementData(XElement element)
	{
		AreaObjectDataNode[] children = element.Elements().Select(BuildPlacementData).ToArray();
		return new AreaObjectDataNode(element.Name.LocalName, children.Length == 0 ? element.Value : null, children);
	}

	private static string? DirectValue(XElement element, string name)
	{
		XElement? field = element.Elements().FirstOrDefault(child => child.Name.LocalName == name && !child.HasElements);
		return field?.Value;
	}

	/// <summary>The section with this manager name, or null when the island does not carry it.</summary>
	public GameDataSection? Section(string name)
	{
		return Sections.FirstOrDefault(section => string.Equals(section.Name, name, StringComparison.Ordinal));
	}

	/// <summary>Attributes at a document path, e.g. <c>GameSessionManager/TerrainManager/WorldSize</c>.</summary>
	public IEnumerable<FileDbAttribute> Attributes(string path)
	{
		return _document.Attributes(path);
	}
}
