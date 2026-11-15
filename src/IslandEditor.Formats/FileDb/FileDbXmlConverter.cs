using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;
using AnnoMods.BBDom;
using IslandEditor.Core.Games;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.FileDb;

public static class FileDbXmlConverter
{
	private sealed class XmlOutput(XmlWriter writer, FileDbSchema schema, GameFileDbFormat format)
	{
		private readonly List<string> _path = new List<string>();

		public void WriteNodes(IEnumerable<BBNode> nodes, FileDbSchemaNode? schemaNode, string source)
		{
			foreach (BBNode node in nodes)
			{
				string nameWithFallback = node.GetNameWithFallback();
				FileDbSchemaNode schemaNode2 = schemaNode?.Child(nameWithFallback);
				_path.Add(nameWithFallback);
				writer.WriteStartElement(XmlName(nameWithFallback, source));
				if (node is Tag tag)
				{
					WriteNodes(tag.Children, schemaNode2, source);
					writer.WriteEndElement();
				}
				else
				{
					WriteAttribute((Attrib)node, schemaNode2, source);
					writer.WriteFullEndElement();
				}
				_path.RemoveAt(_path.Count - 1);
			}
		}

		private void WriteAttribute(Attrib attribute, FileDbSchemaNode? schemaNode, string source)
		{
			byte[] content = attribute.Content;
			if (content.Length != 0)
			{
				FileDbSchemaNode fileDbSchemaNode = schemaNode?.Nested;
				if (fileDbSchemaNode != null)
				{
					string source2 = Path(source);
					FileDbDocument fileDbDocument = FileDbDocument.Read(content, format, source2);
					writer.WriteStartElement(RootName);
					string[] collection = _path.ToArray();
					_path.Clear();
					WriteNodes(fileDbDocument.Dom.Roots, fileDbSchemaNode, source2);
					_path.AddRange(collection);
					writer.WriteEndElement();
				}
				else
				{
					XmlWriter xmlWriter = writer;
					FileDbField fileDbField = schemaNode?.Field;
					xmlWriter.WriteString(((object)fileDbField != null) ? fileDbField.Format(content, Path(source)) : Convert.ToHexString(content));
				}
			}
		}

		private string XmlName(string gameName, string source)
		{
			string name = schema.XmlNames.GetValueOrDefault(gameName) ?? gameName;
			try
			{
				return XmlConvert.VerifyName(name);
			}
			catch (XmlException)
			{
				throw new FileDbFormatException(TextCatalog.F($"{Path(source)} : le nom « {gameName} » n’est pas un nom XML et le schéma ne lui en donne pas."));
			}
		}

		private string Path(string source)
		{
			return source + ":" + string.Join('/', _path);
		}
	}

	private sealed class XmlInput(FileDbSchema schema, GameFileDbFormat format, PatchReportBuilder report, string sourceName)
	{
		public FileDbDocument ReadDocument(XmlReader reader, FileDbDocument source, FileDbSchemaNode schemaNode, string path)
		{
			BuildTarget buildTarget = new BuildTarget(source.EmptyCopy());
			buildTarget.Document.Dom.Roots.AddRange(ReadChildren(reader, buildTarget, source.Dom.Roots, schemaNode, path, source));
			return buildTarget.Document;
		}

		private List<BBNode> ReadChildren(XmlReader reader, BuildTarget target, IReadOnlyList<BBNode> counterparts, FileDbSchemaNode? schemaNode, string path, FileDbDocument source)
		{
			if (!reader.IsEmptyElement)
			{
				reader.Read();
				return ReadRemainingChildren(reader, target, counterparts, schemaNode, path, source);
			}
			reader.Read();
			if (counterparts.Count > 0)
			{
				report.Structure(path);
			}
			return new List<BBNode>();
		}

		private BBNode ReadNode(XmlReader reader, BuildTarget target, BBNode? counterpart, string name, FileDbSchemaNode? schemaNode, string path, FileDbDocument source)
		{
			if (reader.IsEmptyElement)
			{
				reader.Read();
				return IsTag(counterpart, name, target, syntaxSaysTag: true) ? ((BBNode)NewTag(target, name, new List<BBNode>(), counterpart, path)) : ((BBNode)NewAttribute(target, name, Array.Empty<byte>(), counterpart, path));
			}
			reader.Read();
			string text = ReadText(reader);
			if (reader.NodeType == XmlNodeType.EndElement)
			{
				reader.Read();
				return (string.IsNullOrWhiteSpace(text) && IsTag(counterpart, name, target, syntaxSaysTag: false)) ? ((BBNode)NewTag(target, name, new List<BBNode>(), counterpart, path)) : ((BBNode)NewAttribute(target, name, Bytes(text, schemaNode, path), counterpart, path));
			}
			if (reader.NodeType != XmlNodeType.Element)
			{
				throw Invalid(path, TextCatalog.F($"contenu XML inattendu ({reader.NodeType})"));
			}
			if (!string.IsNullOrWhiteSpace(text))
			{
				throw Invalid(path, TextCatalog.T("an element mixes text and elements"));
			}
			FileDbSchemaNode fileDbSchemaNode = schemaNode?.Nested;
			if (fileDbSchemaNode != null && reader.LocalName == RootName)
			{
				return ReadNestedDocument(reader, target, counterpart, name, schemaNode, fileDbSchemaNode, path, source);
			}
			List<BBNode> children = ReadRemainingChildren(reader, target, (counterpart as Tag)?.Children, schemaNode, path, source);
			return NewTag(target, name, children, counterpart, path);
		}

		private static string ReadText(XmlReader reader)
		{
			string text = null;
			StringBuilder stringBuilder = null;
			while (true)
			{
				XmlNodeType nodeType = reader.NodeType;
				if (((uint)(nodeType - 3) > 1u && (uint)(nodeType - 13) > 1u) || 1 == 0)
				{
					break;
				}
				if (text == null)
				{
					text = reader.Value;
				}
				else
				{
					(stringBuilder ?? (stringBuilder = new StringBuilder(text))).Append(reader.Value);
				}
				reader.Read();
			}
			return stringBuilder?.ToString() ?? text ?? "";
		}

		private List<BBNode> ReadRemainingChildren(XmlReader reader, BuildTarget target, IReadOnlyList<BBNode>? counterparts, FileDbSchemaNode? schemaNode, string path, FileDbDocument source)
		{
			List<BBNode> list = new List<BBNode>();
			List<(int, string)> list2 = new List<(int, string)>();
			while (reader.NodeType != XmlNodeType.EndElement)
			{
				XmlNodeType nodeType = reader.NodeType;
				if (nodeType == XmlNodeType.Whitespace || nodeType == XmlNodeType.SignificantWhitespace)
				{
					reader.Read();
					continue;
				}
				if (reader.NodeType != XmlNodeType.Element)
				{
					throw Invalid(path, TextCatalog.T("text lies between elements"));
				}
				BBNode bBNode = ((counterparts != null && list.Count < counterparts.Count) ? counterparts[list.Count] : null);
				string text = schema.GameNames.GetValueOrDefault(reader.LocalName) ?? reader.LocalName;
				if (bBNode != null && bBNode.GetNameWithFallback() != text)
				{
					bBNode = null;
				}
				FileDbSchemaNode fileDbSchemaNode = schemaNode?.Child(text);
				BBNode bBNode2 = ReadNode(reader, target, bBNode, text, fileDbSchemaNode, path + "/" + text, source);
				if (bBNode2 is Attrib && fileDbSchemaNode?.Nested != null)
				{
					string nestedSizeField = fileDbSchemaNode.NestedSizeField;
					if (nestedSizeField != null)
					{
						list2.Add((list.Count, nestedSizeField));
					}
				}
				list.Add(bBNode2);
			}
			reader.Read();
			if (counterparts != null && counterparts.Count != list.Count)
			{
				report.Structure(path);
			}
			foreach (var (nestedIndex, sizeField) in list2)
			{
				SetNestedSize(list, nestedIndex, sizeField, target, path);
			}
			return list;
		}

		private Attrib ReadNestedDocument(XmlReader reader, BuildTarget target, BBNode? counterpart, string name, FileDbSchemaNode schemaNode, FileDbSchemaNode nested, string path, FileDbDocument source)
		{
			FileDbDocument fileDbDocument;
			if (counterpart is Attrib attrib)
			{
				byte[] content = attrib.Content;
				if (content != null && content.Length > 0)
				{
					fileDbDocument = FileDbDocument.Read(attrib.Content, format, path);
					goto IL_003c;
				}
			}
			fileDbDocument = FirstNestedDocument(source, schemaNode, path);
			goto IL_003c;
			IL_003c:
			FileDbDocument source2 = fileDbDocument;
			FileDbDocument fileDbDocument2 = ReadDocument(reader, source2, nested, path);
			while (true)
			{
				XmlNodeType nodeType = reader.NodeType;
				if (nodeType != XmlNodeType.Whitespace && nodeType != XmlNodeType.SignificantWhitespace)
				{
					break;
				}
				reader.Read();
			}
			if (reader.NodeType != XmlNodeType.EndElement)
			{
				throw Invalid(path, TextCatalog.F(FormattableStringFactory.Create("un seul <{0}> est attendu dans un document imbriqué", RootName)));
			}
			reader.Read();
			return NewAttribute(target, name, fileDbDocument2.Write(), counterpart, path);
		}

		private FileDbDocument FirstNestedDocument(FileDbDocument source, FileDbSchemaNode schemaNode, string path)
		{
			Attrib attrib = FindAttribute(source.Dom.Roots, schema.Root, schemaNode);
			if (attrib == null)
			{
				throw Invalid(path, TextCatalog.T("the source document has no nested document at this place to take the version from"));
			}
			return FileDbDocument.Read(attrib.Content, format, path);
		}

		private static Attrib? FindAttribute(IEnumerable<BBNode> nodes, FileDbSchemaNode? schemaNode, FileDbSchemaNode wanted)
		{
			if (schemaNode == null)
			{
				return null;
			}
			foreach (BBNode node in nodes)
			{
				FileDbSchemaNode fileDbSchemaNode = schemaNode.Child(node.GetNameWithFallback());
				if (fileDbSchemaNode == null)
				{
					continue;
				}
				if (node is Attrib attrib)
				{
					byte[] content = attrib.Content;
					if (content != null && content.Length > 0 && fileDbSchemaNode == wanted)
					{
						return attrib;
					}
				}
				if (node is Tag tag)
				{
					Attrib attrib2 = FindAttribute(tag.Children, fileDbSchemaNode, wanted);
					if (attrib2 != null)
					{
						return attrib2;
					}
				}
			}
			return null;
		}

		private static bool IsTag(BBNode? counterpart, string name, BuildTarget target, bool syntaxSaysTag)
		{
			if (counterpart != null)
			{
				return counterpart is Tag;
			}
			bool flag = target.Document.HasTagName(name);
			bool flag2 = target.Document.HasAttributeName(name);
			return (flag == flag2) ? syntaxSaysTag : flag;
		}

		private byte[] Bytes(string text, FileDbSchemaNode? schemaNode, string path)
		{
			FileDbField fileDbField = schemaNode?.Field;
			if ((object)fileDbField != null)
			{
				FileDbValueType type = fileDbField.Type;
				if (type == FileDbValueType.Utf8 || type == FileDbValueType.Utf16)
				{
					return fileDbField.Parse(text, path);
				}
			}
			if (string.IsNullOrWhiteSpace(text))
			{
				return Array.Empty<byte>();
			}
			if ((object)fileDbField != null)
			{
				return fileDbField.Parse(text, path);
			}
			try
			{
				return Convert.FromHexString(text.Trim());
			}
			catch (FormatException)
			{
				throw Invalid(path, TextCatalog.T("the value is not hexadecimal and the schema gives it no type"));
			}
		}

		private Tag NewTag(BuildTarget target, string name, List<BBNode> children, BBNode? counterpart, string path)
		{
			Tag tag = target.Document.Dom.CreateTag("None");
			tag.ID = target.TagId(name);
			foreach (BBNode child in children)
			{
				child.Parent = tag;
			}
			tag.Children.AddRange(children);
			if (!(counterpart is Tag))
			{
				report.Structure(path);
			}
			return tag;
		}

		private Attrib NewAttribute(BuildTarget target, string name, byte[] content, BBNode? counterpart, string path)
		{
			Attrib attrib = target.Document.Dom.CreateAttrib("None", content);
			attrib.ID = target.AttributeId(name);
			if (!(counterpart is Attrib attrib2))
			{
				report.Structure(path);
			}
			else if (!((ReadOnlySpan<byte>)attrib2.Content.AsSpan()).SequenceEqual((ReadOnlySpan<byte>)content))
			{
				report.Changed(path);
			}
			return attrib;
		}

		private void SetNestedSize(List<BBNode> siblings, int nestedIndex, string sizeField, BuildTarget target, string path)
		{
			ushort num = target.AttributeId(sizeField);
			for (int num2 = nestedIndex - 1; num2 >= 0; num2--)
			{
				if (siblings[num2] is Attrib attrib && attrib.ID == num)
				{
					byte[] array = new byte[4];
					BinaryPrimitives.WriteInt32LittleEndian(array, ((Attrib)siblings[nestedIndex]).Content.Length);
					if (!((ReadOnlySpan<byte>)attrib.Content.AsSpan()).SequenceEqual((ReadOnlySpan<byte>)array))
					{
						attrib.Content = array;
						report.Changed(path + "/" + sizeField);
					}
					return;
				}
			}
			throw Invalid(path, TextCatalog.F($"l’attribut {sizeField} qui donne la taille du document imbriqué manque"));
		}

		private FileDbFormatException Invalid(string path, string reason)
		{
			return new FileDbFormatException(TextCatalog.F($"{sourceName}:{path} : {reason}."));
		}
	}

	private sealed class BuildTarget(FileDbDocument document)
	{
		private readonly Dictionary<string, ushort> _tagIds = new Dictionary<string, ushort>(StringComparer.Ordinal);

		private readonly Dictionary<string, ushort> _attributeIds = new Dictionary<string, ushort>(StringComparer.Ordinal);

		public FileDbDocument Document { get; } = document;

		public ushort TagId(string name)
		{
			if (!_tagIds.TryGetValue(name, out var value))
			{
				value = (_tagIds[name] = Document.TagId(name));
			}
			return value;
		}

		public ushort AttributeId(string name)
		{
			if (!_attributeIds.TryGetValue(name, out var value))
			{
				value = (_attributeIds[name] = Document.AttributeId(name));
			}
			return value;
		}
	}

	private sealed class PatchReportBuilder
	{
		private readonly List<string> _changed = new List<string>();

		private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);

		private int _changedAttributes;

		private int _structuralChanges;

		public void Changed(string path)
		{
			_changedAttributes++;
			Remember(path);
		}

		public void Structure(string path)
		{
			_structuralChanges++;
			Remember(path);
		}

		private void Remember(string path)
		{
			if (_changed.Count < ReportedPathLimit && _seen.Add(path))
			{
				_changed.Add(path);
			}
		}

		public FileDbPatchReport Build()
		{
			return new FileDbPatchReport(_changedAttributes, _structuralChanges, _changed);
		}
	}

	private const string RootName = "Content";

	private const int ReportedPathLimit = 200;

	private static readonly XmlWriterSettings WriterSettings = new XmlWriterSettings
	{
		Indent = true,
		IndentChars = "  ",
		NewLineChars = "\r\n",
		OmitXmlDeclaration = true,
		Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
	};

	private static readonly XmlReaderSettings ReaderSettings = new XmlReaderSettings
	{
		DtdProcessing = DtdProcessing.Prohibit,
		IgnoreComments = true,
		IgnoreProcessingInstructions = true
	};

	public static void ToXml(FileDbDocument document, FileDbSchema schema, GameFileDbFormat format, TextWriter output, string source)
	{
		using XmlWriter xmlWriter = XmlWriter.Create(output, WriterSettings);
		xmlWriter.WriteStartElement(RootName);
		new XmlOutput(xmlWriter, schema, format).WriteNodes(document.Dom.Roots, schema.Root, source);
		xmlWriter.WriteEndElement();
	}

	public static string ToXml(FileDbDocument document, FileDbSchema schema, GameFileDbFormat format, string source)
	{
		using StringWriter stringWriter = new StringWriter(CultureInfo.InvariantCulture);
		ToXml(document, schema, format, stringWriter, source);
		return stringWriter.ToString();
	}

	public static FileDbPatch FromXml(TextReader xml, FileDbSchema schema, GameFileDbFormat format, FileDbDocument source, string sourceName)
	{
		using XmlReader xmlReader = XmlReader.Create(xml, ReaderSettings);
		xmlReader.MoveToContent();
		if (xmlReader.NodeType != XmlNodeType.Element || xmlReader.LocalName != RootName)
		{
			throw new FileDbFormatException(TextCatalog.F(FormattableStringFactory.Create("{0} : la racine XML doit être <{1}>.", sourceName, RootName)));
		}
		PatchReportBuilder patchReportBuilder = new PatchReportBuilder();
		FileDbDocument document = new XmlInput(schema, format, patchReportBuilder, sourceName).ReadDocument(xmlReader, source, schema.Root, sourceName);
		return new FileDbPatch(document, patchReportBuilder.Build());
	}
}
