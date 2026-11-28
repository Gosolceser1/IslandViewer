using System.Text;
using System.Xml;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --decal-census &lt;gameFolder&gt;</c>: every <c>&lt;ConfigType&gt;DECAL&lt;/ConfigType&gt;</c> node of every shipped
/// <c>.cfg</c>, counted by <c>&lt;Type&gt;</c>, material <c>ShaderID</c>, the material fields and the DECAL fields. Read-only; nothing
/// is inferred - a file that is not XML is counted and named.
/// </summary>
internal static class DecalCensusCommand
{
	internal static int Run(string[] args)
	{
		string maindata = Path.Combine(Path.GetFullPath(args[1]), "maindata");
		using GameFileDatabase db = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(db);
		using RdaFileSystemReader reader = index.OpenReader();
		int files = 0, withDecals = 0, decals = 0, unreadable = 0, decalOnly = 0;
		Dictionary<string, int> byType = new(StringComparer.Ordinal);
		Dictionary<string, int> byTypeShader = new(StringComparer.Ordinal);
		Dictionary<string, int> decalFields = new(StringComparer.Ordinal);
		Dictionary<string, Dictionary<string, int>> materialFieldsByType = new(StringComparer.Ordinal);
		Dictionary<string, string> firstByType = new(StringComparer.Ordinal);
		foreach (RdaFileSystemEntry entry in index.Files.Where(e => e.Path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)))
		{
			files++;
			XmlDocument document = new();
			try
			{
				document.LoadXml("<R>" + Encoding.UTF8.GetString(reader.Read(entry)).TrimStart('﻿') + "</R>");
			}
			catch (XmlException)
			{
				unreadable++;
				continue;
			}
			List<XmlElement> nodes = [.. document.SelectNodes("//Config[ConfigType='DECAL']")!.Cast<XmlElement>()];
			if (nodes.Count == 0)
			{
				continue;
			}
			withDecals++;
			if (document.SelectNodes("//Config[ConfigType='MODEL']")!.Count == 0 && document.SelectNodes("//FileName")!.Count == 0)
			{
				decalOnly++;
			}
			foreach (XmlElement node in nodes)
			{
				decals++;
				string type = node.SelectSingleNode("Type")?.InnerText.Trim() ?? "(none)";
				byType[type] = byType.GetValueOrDefault(type) + 1;
				firstByType.TryAdd(type, entry.Path);
				foreach (XmlElement field in node.ChildNodes.OfType<XmlElement>().Where(child => child.Name != "Materials"))
				{
					decalFields[field.Name] = decalFields.GetValueOrDefault(field.Name) + 1;
				}
				foreach (XmlElement material in node.SelectNodes("Materials/Config")!.Cast<XmlElement>())
				{
					string shader = material.SelectSingleNode("ShaderID")?.InnerText.Trim() ?? "(none)";
					string key = type + " / ShaderID " + shader;
					byTypeShader[key] = byTypeShader.GetValueOrDefault(key) + 1;
					if (!materialFieldsByType.TryGetValue(type, out Dictionary<string, int>? fields))
					{
						fields = new(StringComparer.Ordinal);
						materialFieldsByType[type] = fields;
					}
					foreach (XmlElement field in material.ChildNodes.OfType<XmlElement>())
					{
						fields[field.Name] = fields.GetValueOrDefault(field.Name) + 1;
					}
				}
			}
		}
		Console.WriteLine($"decal census: {files:N0} .cfg, {unreadable:N0} not XML, {withDecals:N0} with DECAL nodes ({decalOnly:N0} with no MODEL and no FileName), {decals:N0} DECAL node(s)");
		foreach ((string type, int count) in byType.OrderByDescending(pair => pair.Value))
		{
			Console.WriteLine($"  Type {type,-14} {count,6:N0}  first {firstByType[type]}");
		}
		foreach ((string key, int count) in byTypeShader.OrderByDescending(pair => pair.Value))
		{
			Console.WriteLine($"  {key,-30} {count,6:N0} material(s)");
		}
		Console.WriteLine("  DECAL fields: " + string.Join(", ", decalFields.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} {pair.Value}")));
		foreach ((string type, Dictionary<string, int> fields) in materialFieldsByType)
		{
			Console.WriteLine($"  material fields under Type {type}: " + string.Join(", ", fields.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} {pair.Value}")));
		}
		return 0;
	}
}
