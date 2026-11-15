using System;
using System.Collections.Generic;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Reads a FileDB document through the shipped schema, so every value comes out with the type the
/// game declares for it. The reader re-serialises the document and requires the bytes to match, so a
/// wrong schema cannot pass silently.
/// </summary>
public static class TypedDocument
{
	public static Dictionary<string, string> Read(byte[] bytes, GameInstall install, FileDbDocumentKind kind, string source, Func<string, bool> wanted)
	{
		Dictionary<string, string> result = new(StringComparer.Ordinal);
		try
		{
			FileDbDocument document = FileDbDocument.Read(bytes, install.Profile.FileDb, source);
			FileDbSchema schema = FileDbSchemaLibrary.For(install.Profile.FileDb.SchemaSet, kind);
			string xml = FileDbXmlConverter.ToXml(document, schema, install.Profile.FileDb, source);
			XDocument parsed = XDocument.Parse(xml);
			foreach (XElement element in parsed.Descendants())
			{
				string name = element.Name.LocalName;
				if (wanted(name) && !result.ContainsKey(name) && !element.HasElements)
				{
					result[name] = element.Value;
				}
			}
		}
		catch (Exception ex)
		{
			result["<parse>"] = ex.GetType().Name + ": " + ex.Message;
		}
		return result;
	}
}
