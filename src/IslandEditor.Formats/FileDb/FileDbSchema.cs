using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.FileDb;

public sealed class FileDbSchema
{
	private readonly FileDbSchemaNode _root;

	internal FileDbSchemaNode Root => _root;

	internal IReadOnlyDictionary<string, string> XmlNames { get; }

	internal IReadOnlyDictionary<string, string> GameNames { get; }

	private FileDbSchema(FileDbSchemaNode root, IReadOnlyDictionary<string, string> xmlNames)
	{
		_root = root;
		XmlNames = xmlNames;
		GameNames = xmlNames.ToDictionary<KeyValuePair<string, string>, string, string>((KeyValuePair<string, string> pair) => pair.Value, (KeyValuePair<string, string> pair) => pair.Key, StringComparer.Ordinal);
	}

	public static FileDbSchema Parse(XDocument definition, string source)
	{
		XElement xElement = definition.Root ?? throw Invalid(source, TextCatalog.T("empty document"));
		Dictionary<string, string> xmlNames = xElement.Elements("XmlName").ToDictionary<XElement, string, string>((XElement element) => Required(element, "Game", source), (XElement element) => Required(element, "Xml", source), StringComparer.Ordinal);
		return new FileDbSchema(ParseNode(xElement, source), xmlNames);
	}

	private static FileDbSchemaNode ParseNode(XElement container, string source)
	{
		FileDbSchemaNode fileDbSchemaNode = new FileDbSchemaNode();
		foreach (XElement item in container.Elements())
		{
			switch (item.Name.LocalName)
			{
			case "Field":
			{
				FileDbSchemaNode fileDbSchemaNode3 = fileDbSchemaNode.Descend(Required(item, "Path", source));
				if ((object)fileDbSchemaNode3.Field != null || fileDbSchemaNode3.Nested != null)
				{
					throw Invalid(source, TextCatalog.F(FormattableStringFactory.Create("chemin déclaré deux fois : {0}", item.Attribute("Path").Value)));
				}
				if (!Enum.TryParse<FileDbValueType>(Required(item, "Type", source), out var result))
				{
					throw Invalid(source, TextCatalog.F(FormattableStringFactory.Create("type inconnu : {0}", item.Attribute("Type").Value)));
				}
				fileDbSchemaNode3.Field = new FileDbField(result, (bool?)item.Attribute("List") == true);
				break;
			}
			case "Document":
			{
				FileDbSchemaNode fileDbSchemaNode2 = fileDbSchemaNode.Descend(Required(item, "Path", source));
				if ((object)fileDbSchemaNode2.Field != null || fileDbSchemaNode2.Nested != null)
				{
					throw Invalid(source, TextCatalog.F(FormattableStringFactory.Create("chemin déclaré deux fois : {0}", item.Attribute("Path").Value)));
				}
				fileDbSchemaNode2.Nested = ParseNode(item, source);
				fileDbSchemaNode2.NestedSizeField = (string?)item.Attribute("SizeField");
				break;
			}
			default:
				throw Invalid(source, TextCatalog.F($"élément inconnu : {item.Name.LocalName}"));
			case "XmlName":
				break;
			}
		}
		return fileDbSchemaNode;
	}

	private static string Required(XElement element, string attribute, string source)
	{
		string text = (string?)element.Attribute(attribute);
		if (text == null || text.Length <= 0)
		{
			throw Invalid(source, TextCatalog.F($"attribut {attribute} manquant sur {element.Name.LocalName}"));
		}
		return text;
	}

	private static FileDbFormatException Invalid(string source, string reason)
	{
		return new FileDbFormatException(TextCatalog.F($"Schéma FileDB {source} invalide : {reason}."));
	}
}
