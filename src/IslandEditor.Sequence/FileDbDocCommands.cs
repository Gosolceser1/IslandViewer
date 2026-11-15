using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>--doc</c>, <c>--doc-save</c>, <c>--doc-save-all</c>, <c>--doc-tree</c>, <c>--doc-text</c>
/// and <c>--doc-attrs</c>: decode one FileDB document the user names. The argument-count guard and
/// token match stay in <c>Main</c> (guard style A); each method keeps the exact call, catch and
/// raw-vs-full-path behaviour of its original branch. <see cref="DecodeText"/> is here because only
/// <c>--doc-text</c> uses it.
/// </summary>
internal static class FileDbDocCommands
{
	/// <summary>Runs <c>--doc &lt;file&gt;</c>. Catches every exception and prints type + message, no stack.</summary>
	internal static int Doc(string[] args)
	{
		byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
		try
		{
			FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
			Console.WriteLine($"v{document.Version}  {document.Layout.Tags.Count} tag name(s)  {document.Layout.Attributes.Count} attribute name(s)  {bytes.Length:N0} B");
			foreach (FileDbName tag in document.Layout.Tags.OrderBy(t => t.Id))
			{
				Console.WriteLine($"  tag {tag.Id,5}  {tag.Name}");
			}
			foreach (FileDbName attribute in document.Layout.Attributes.OrderBy(a => a.Id))
			{
				Console.WriteLine($"  attr {attribute.Id,5}  {attribute.Name}");
			}
		}
		catch (Exception ex)
		{
			Console.WriteLine($"{ex.GetType().Name}: {ex.Message}");
			return 1;
		}
		return 0;
	}

	/// <summary>Runs <c>--doc-save &lt;file&gt; &lt;attrPath&gt; &lt;out&gt; &lt;index&gt;</c>.</summary>
	internal static int DocSave(string[] args)
	{
		byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
		FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
		FileDbAttribute[] matches = document.Attributes(args[2]).ToArray();
		int which = int.Parse(args[4], CultureInfo.InvariantCulture);
		if (which < 0 || which >= matches.Length)
		{
			Console.WriteLine($"{matches.Length} attribute(s) at '{args[2]}', index {which} out of range");
			return 1;
		}
		byte[] content = matches[which].Content.ToArray();
		File.WriteAllBytes(args[3], content);
		Console.WriteLine($"{content.Length:N0} B  [{which}/{matches.Length}]  ->  {args[3]}");
		return 0;
	}

	/// <summary>Runs <c>--doc-save-all &lt;file&gt; &lt;attrPath&gt; &lt;out&gt;</c>.</summary>
	internal static int DocSaveAll(string[] args)
	{
		byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
		FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
		using FileStream stream = File.Create(args[3]);
		int count = 0;
		foreach (FileDbAttribute attribute in document.Attributes(args[2]))
		{
			stream.Write(attribute.Content);
			count++;
		}
		Console.WriteLine($"{count} attribute(s), {stream.Length:N0} B  ->  {args[3]}");
		return 0;
	}

	/// <summary>Runs <c>--doc-tree &lt;file&gt;</c>.</summary>
	internal static int DocTree(string[] args)
	{
		byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
		FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
		foreach (string line in document.Describe())
		{
			Console.WriteLine(line);
		}
		return 0;
	}

	/// <summary>Runs <c>--doc-text &lt;file&gt; &lt;attrPath&gt;</c>.</summary>
	internal static int DocText(string[] args)
	{
		byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
		FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
		foreach (FileDbAttribute attribute in document.Attributes(args[2]))
		{
			Console.WriteLine(DecodeText(attribute.Content));
		}
		return 0;
	}

	/// <summary>Runs <c>--doc-attrs &lt;file&gt; &lt;nodePath&gt;</c>.</summary>
	internal static int DocAttrs(string[] args)
	{
		byte[] bytes = File.ReadAllBytes(Path.GetFullPath(args[1]));
		FileDbDocument document = FileDbDocument.Read(bytes, GameProfiles.Anno1800.FileDb, args[1]);
		int count = 0;
		int nodeIndex = 0;
		// Walk Nodes(), not Attributes(path): documents repeat element names (every item is
		// "None"), and the path-keyed lookup cannot see those repeats.
		foreach (FileDbNode node in document.Nodes())
		{
			if (!string.Equals(node.Path, args[2], StringComparison.Ordinal))
			{
				continue;
			}
			Console.WriteLine($"-- node {nodeIndex}  {node.Path}  ({node.Attributes.Count} attribute(s))");
			foreach (FileDbAttribute attribute in node.Attributes)
			{
				ReadOnlySpan<byte> content = attribute.Content;
				string text = Encoding.ASCII.GetString(content).Replace('\0', '.');
				string numbers = content.Length switch
				{
					1 => content[0].ToString(CultureInfo.InvariantCulture),
					2 => BitConverter.ToInt16(content).ToString(CultureInfo.InvariantCulture),
					4 => $"{BitConverter.ToInt32(content):N0} / {BitConverter.ToSingle(content):0.######}",
					8 => $"{BitConverter.ToInt64(content):N0} / {BitConverter.ToDouble(content):0.######}",
					_ => ""
				};
				Console.WriteLine($"   {attribute.Name,-22} len {content.Length,-4} {numbers,-28} {(text.Length > 48 ? text[..48] : text)}");
				count++;
			}
			nodeIndex++;
		}
		Console.WriteLine($"{count} attribute(s) at '{args[2]}'");
		return 0;
	}

	private static string DecodeText(ReadOnlySpan<byte> bytes)
	{
		if (bytes.Length >= 2 && bytes.Length % 2 == 0)
		{
			bool wide = true;
			for (int i = 1; i < bytes.Length; i += 2)
			{
				if (bytes[i] != 0)
				{
					wide = false;
					break;
				}
			}
			if (wide)
			{
				return Encoding.Unicode.GetString(bytes).TrimEnd('\0');
			}
		}
		return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
	}
}
