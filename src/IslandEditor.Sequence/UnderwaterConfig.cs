using System.Xml.Linq;
using IslandEditor.Formats;

namespace IslandEditor.Sequence;

/// <summary>One <c>Underwater/Objects</c> entry from <c>data/config/engine/underwater/underwater.xml</c>.</summary>
public sealed record UnderwaterObject(string Element, string FileName, int? Chance);

/// <summary>
/// The shipped underwater scatter configuration. The engine uses it to place underwater grass and rocks
/// and to splat the underwater ground. It is a configuration file, not a runtime-generated target; read
/// it as data and keep the paths exactly as written.
/// </summary>
public sealed record UnderwaterConfig(
	IReadOnlyList<UnderwaterObject> Objects,
	IReadOnlyList<string> SplatHeightmaps,
	IReadOnlyDictionary<string, string> GroundTextures)
{
	public const string Path = "data/config/engine/underwater/underwater.xml";

	public readonly record struct Asset(string Path, string? Resolved);

	/// <summary>
	/// Resolves every referenced object/splat/ground path against the archive. The config names the
	/// authored .png/.psd files; the archive stores the engine's DDS mip chain as &lt;stem&gt;_0.dds,
	/// so that is the only fallback attempted (the same name rule the engine uses for textures).
	/// </summary>
	public IReadOnlyList<Asset> Audit(IGameDataSource source)
	{
		List<Asset> assets = [];
		foreach (string path in Objects.Select(item => item.FileName)
			.Concat(SplatHeightmaps)
			.Concat(GroundTextures.Values))
		{
			string? resolved = null;
			if (source.TryFind(path, out _))
			{
				resolved = path;
			}
			else
			{
				string stem = path[..^System.IO.Path.GetExtension(path).Length];
				foreach (string candidate in new[] { stem + "_0.dds", stem + ".dds" })
				{
					if (source.TryFind(candidate, out _))
					{
						resolved = candidate;
						break;
					}
				}
			}
			assets.Add(new Asset(path, resolved));
		}
		return assets;
	}

	/// <summary>
	/// Converts the engine XML dialect's bare <c>&lt;/&gt;</c> into a real closing tag. The stack is the
	/// element names in document order; declarations, comments and self-closing tags are left alone.
	/// </summary>
	private static string NormalizeBareClosings(string text)
	{
		System.Text.StringBuilder output = new(text.Length + 64);
		Stack<string> open = new();
		int i = 0;
		while (i < text.Length)
		{
			int start = text.IndexOf('<', i);
			if (start < 0)
			{
				output.Append(text, i, text.Length - i);
				break;
			}
			output.Append(text, i, start - i);
			int end = text.IndexOf('>', start + 1);
			if (end < 0)
			{
				output.Append(text, start, text.Length - start);
				break;
			}
			string tag = text.Substring(start, end - start + 1);
			if (tag == "</>")
			{
				output.Append("</").Append(open.Count > 0 ? open.Pop() : "Underwater").Append('>');
				i = end + 1;
				continue;
			}
			if (tag.StartsWith("</", StringComparison.Ordinal))
			{
				string name = tag[2..^1].Trim();
				if (name.Length > 0 && open.Count > 0 && string.Equals(open.Peek(), name, StringComparison.Ordinal))
				{
					open.Pop();
				}
				output.Append(tag);
				i = end + 1;
				continue;
			}
			if (!tag.StartsWith("<?", StringComparison.Ordinal) && !tag.StartsWith("<!", StringComparison.Ordinal) && !tag.EndsWith("/>", StringComparison.Ordinal))
			{
				int space = tag.IndexOfAny([' ', '\t', '\r', '\n', '>'], 1);
				string name = space < 0 ? tag[1..^1] : tag[1..space];
				if (name.Length > 0)
				{
					open.Push(name);
				}
			}
			output.Append(tag);
			i = end + 1;
		}
		return output.ToString();
	}

	public static UnderwaterConfig Read(IGameDataSource source)
	{
		byte[] bytes = source.Read(Path);
		// The shipped config uses the engine's XML dialect: a bare </> closes the current element
		// (for example <Grass>...</>). That is not well-formed XML, so normalize those closings with
		// the open-element stack before handing the text to XDocument. Everything else is kept.
		string text = System.Text.Encoding.UTF8.GetString(bytes);
		text = NormalizeBareClosings(text);
		using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(text), writable: false);
		XDocument document = XDocument.Load(stream);
		XElement root = document.Root ?? throw new InvalidDataException($"{Path}: no root element");
		List<UnderwaterObject> objects = [];
		foreach (XElement objectsElement in root.Elements("Objects"))
		{
			foreach (XElement item in objectsElement.Elements())
			{
				string? fileName = item.Element("FileName")?.Value;
				if (string.IsNullOrWhiteSpace(fileName))
				{
					continue;
				}
				int? chance = int.TryParse(item.Element("Chance")?.Value, out int parsed) ? parsed : null;
				objects.Add(new UnderwaterObject(item.Name.LocalName, fileName.Trim(), chance));
			}
		}
		List<string> splats = [];
		foreach (XElement splat in root.Elements("SplatHeightmaps").Elements("Heightmap"))
		{
			string? fileName = splat.Element("FileName")?.Value;
			if (!string.IsNullOrWhiteSpace(fileName))
			{
				splats.Add(fileName.Trim());
			}
		}
		Dictionary<string, string> ground = new(StringComparer.OrdinalIgnoreCase);
		foreach (XElement groundElement in root.Elements("GroundTextures"))
		{
			foreach (XElement texture in groundElement.Elements())
			{
				if (!string.IsNullOrWhiteSpace(texture.Value))
				{
					ground[texture.Name.LocalName] = texture.Value.Trim();
				}
			}
		}
		return new UnderwaterConfig(objects, splats, ground);
	}
}
