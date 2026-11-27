using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Viewer;

/// <summary>
/// <c>IslandViewer --cfg-audit &lt;game&gt; [outDir]</c>: parses every shipped <c>.cfg</c> with the
/// viewer's own reader (<see cref="ObjectConfig.Read"/> over <see cref="PropNode.Parse"/>) and
/// reports what the files contain and what the reader takes out of them.
///
/// <para>This is the population evidence for "every cfg is read": the scan is over the archive
/// index, not over a list of cfgs the viewer already knows, so a cfg nobody references is still
/// counted. The tag census is the evidence for "what is inside": every element name is counted,
/// and the report separates the names the reader consumes from the ones it does not.</para>
/// </summary>
public static class CfgAudit
{
	public static int Run(string gameFolder, string? outDir)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();

		List<RdaFileSystemEntry> files = index.Files
			.Where(file => file.Path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
			.OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
			.ToList();
		if (outDir != null)
		{
			Directory.CreateDirectory(outDir);
		}

		Dictionary<string, long> tags = new(StringComparer.Ordinal);
		Dictionary<string, long> configTypes = new(StringComparer.Ordinal);
		Dictionary<(string Type, string Tag), long> tagsByType = new();
		List<string> rows = new()
		{
			"path,bytes,nodes,models,props,files,cloth,non_drawable,undeclared_meshes,parse_errors"
		};
		int parsed = 0;
		int withDrawable = 0;
		int nonDrawableOnly = 0;
		int placeholder = 0;
		int noKnownNode = 0;
		int failed = 0;
		long bytes = 0;
		int readErrors = 0;
		Dictionary<ObjectConfigContainer, int> containers = new();
		// The engine-dispatch census (docs/anno1800/engine/ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md).
		EngineConfig.EngineConfigCensus engineCensus = new();
		foreach (RdaFileSystemEntry entry in files)
		{
			byte[] data;
			try
			{
				data = reader.Read(entry);
			}
			catch (Exception ex)
			{
				failed++;
				Console.WriteLine($"FAILED  {entry.Path}: {ex.GetType().Name}: {ex.Message}");
				continue;
			}
			bytes += data.Length;
			// The container comes from the bytes (ObjectConfigFormat.Detect), never from the extension:
			// the audit has to say which install ships which container, not assume it.
			ObjectConfigContainer container = ObjectConfigFormat.Detect(data, out string containerReason);
			containers[container] = containers.GetValueOrDefault(container) + 1;
			string text = container == ObjectConfigContainer.XmlText ? ObjectConfigFormat.DecodeXmlText(data) : "";
			PropNode root = PropNode.Parse(text);
			int nodes = Count(root, tags, configTypes, tagsByType, "(root)");
			if (nodes == 0 && container != ObjectConfigContainer.XmlText)
			{
				// Not a text document, so there is no tag census to take: report the container fact
				// instead of calling the file empty.
				Console.WriteLine($"NOT FOUND  object-config container {entry.Path}: {containerReason}");
				continue;
			}
			if (nodes == 0)
			{
				readErrors++;
				Console.WriteLine($"NOT FOUND  {entry.Path}: no <tag> in the file ({data.Length} B)");
				continue;
			}
			engineCensus.Add(entry.Path, EngineConfig.EngineConfigLoader.Load(root));
			ObjectConfig? config = ObjectConfig.Read(data, entry.Path, out string error);
			parsed++;
			if (config != null && (config.Models.Count > 0 || config.Props.Count > 0 || config.Files.Count > 0))
			{
				withDrawable++;
			}
			else if (config?.NonDrawableType != null || config?.ClothCount > 0)
			{
				nonDrawableOnly++;
			}
			else if (text.Contains("<ConfigType>MAIN</ConfigType>", StringComparison.Ordinal)
				&& !text.Contains("<ConfigType>MODEL</ConfigType>", StringComparison.Ordinal)
				&& !text.Contains("<ConfigType>PROP</ConfigType>", StringComparison.Ordinal)
				&& !text.Contains("<ConfigType>FILE</ConfigType>", StringComparison.Ordinal))
			{
				// A MAIN-only document with a 0.5 bounding box and no child graphic: a shipped
				// placeholder, not a reader failure.
				placeholder++;
			}
			else
			{
				noKnownNode++;
				Console.WriteLine($"NOT FOUND  {entry.Path}: {error}");
			}
			rows.Add(string.Join(',',
				"\"" + entry.Path + "\"",
				data.Length.ToString(CultureInfo.InvariantCulture),
				nodes.ToString(CultureInfo.InvariantCulture),
				(config?.Models.Count ?? 0).ToString(CultureInfo.InvariantCulture),
				(config?.Props.Count ?? 0).ToString(CultureInfo.InvariantCulture),
				(config?.Files.Count ?? 0).ToString(CultureInfo.InvariantCulture),
				(config?.ClothCount ?? 0).ToString(CultureInfo.InvariantCulture),
				"\"" + (config?.NonDrawableType ?? "") + "\"",
				(config?.UndeclaredMeshPaths.Count ?? 0).ToString(CultureInfo.InvariantCulture),
				"\"" + error.Replace("\"", "'") + "\""));
		}

		Console.WriteLine($"cfg      {files.Count:N0} file(s), {bytes:N0} B, read {parsed:N0}, read failure(s) {failed:N0}, empty/unreadable {readErrors:N0}");
		Console.WriteLine($"cfg      containers: {containers.GetValueOrDefault(ObjectConfigContainer.XmlText):N0} pseudo-XML, {containers.GetValueOrDefault(ObjectConfigContainer.FileDb):N0} FileDB, {containers.GetValueOrDefault(ObjectConfigContainer.Unknown):N0} neither (ObjectConfigFormat.Detect)");
		Console.WriteLine($"cfg      models/props/files {withDrawable:N0}, non-drawable ConfigType only {nonDrawableOnly:N0}, placeholder MAIN-only {placeholder:N0}, no known node {noKnownNode:N0}");
		// The element census the object-config model keeps while it reads: every element name it maps,
		// and every name it does not (each already printed once as RO-CFG-ELEMENT).
		ObjectConfig.ReportCensus();
		List<string> engineReport = engineCensus.Report().ToList();
		foreach (string line in engineReport)
		{
			Console.WriteLine(line);
		}
		Console.WriteLine($"cfg      {tags.Count:N0} distinct tag(s), {configTypes.Count:N0} distinct ConfigType(s)");
		foreach ((string tag, long count) in tags.OrderByDescending(pair => pair.Value).Take(40))
		{
			Console.WriteLine($"tag      {count,12:N0}  {tag}");
		}
		foreach ((string type, long count) in configTypes.OrderByDescending(pair => pair.Value))
		{
			Console.WriteLine($"config   {count,12:N0}  {type}");
		}
		if (outDir != null)
		{
			File.WriteAllLines(Path.Combine(outDir, "cfg-files.csv"), rows, new UTF8Encoding(false));
			File.WriteAllLines(
				Path.Combine(outDir, "cfg-tags.tsv"),
				tags.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key}\t{pair.Value}"),
				new UTF8Encoding(false));
			File.WriteAllLines(
				Path.Combine(outDir, "cfg-configtypes.tsv"),
				configTypes.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key}\t{pair.Value}"),
				new UTF8Encoding(false));
			File.WriteAllLines(
				Path.Combine(outDir, "cfg-tags-by-type.tsv"),
				tagsByType
					.OrderBy(pair => pair.Key.Type, StringComparer.Ordinal)
					.ThenByDescending(pair => pair.Value)
					.Select(pair => $"{pair.Key.Type}\t{pair.Key.Tag}\t{pair.Value}"),
				new UTF8Encoding(false));
			File.WriteAllLines(Path.Combine(outDir, "cfg-engine-table.txt"), engineReport, new UTF8Encoding(false));
			Console.WriteLine($"csv      {Path.Combine(outDir, "cfg-files.csv")}");
			Console.WriteLine($"tags     {Path.Combine(outDir, "cfg-tags.tsv")}");
			Console.WriteLine($"types    {Path.Combine(outDir, "cfg-configtypes.tsv")}");
		}
		return failed == 0 ? 0 : 1;
	}

	private static int Count(
		PropNode node,
		Dictionary<string, long> tags,
		Dictionary<string, long> configTypes,
		Dictionary<(string Type, string Tag), long> tagsByType,
		string context)
	{
		int count = 1;
		tags[node.Name] = tags.GetValueOrDefault(node.Name) + 1;
		// A <Config> node's own ConfigType names the context of everything below it, so a tag is
		// counted against the node type that actually gives it meaning (Position.x under
		// ORIENTATION_TRANSFORM is not the same field as Position.x under PARTICLE).
		string childContext = context;
		if (node.Name == "Config")
		{
			PropNode? type = node.Child("ConfigType");
			if (type != null && type.Value.Length > 0)
			{
				childContext = type.Value.Trim();
			}
		}
		(string Type, string Tag) key = (childContext, node.Name);
		tagsByType[key] = tagsByType.GetValueOrDefault(key) + 1;
		if (node.Name == "ConfigType" && node.Value.Length > 0)
		{
			string type = node.Value.Trim();
			configTypes[type] = configTypes.GetValueOrDefault(type) + 1;
		}
		foreach (PropNode child in node.Children)
		{
			count += Count(child, tags, configTypes, tagsByType, childContext);
		}
		return count;
	}
}
