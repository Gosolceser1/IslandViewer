using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using AnnoMods.BBDom;
using AnnoMods.BBDom.IO;
using IslandEditor.Core.Games;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.FileDb;

public sealed class FileDbDocument
{
	// RIFF layout (public spec): "RIFF" at 0, u32 size at 4, form type at 8. A .ani cursor is a
	// RIFF file; no FileDB document starts this way, so this only rejects the wrong file early.
	private const int RiffFormTypeOffset = 8;

	private const int RiffHeaderLength = 12;

	internal BBDocument Dom { get; }

	public int Version { get; }

	public FileDbLayout Layout
	{
		get
		{
			int version = Version;
			List<FileDbName> list = new List<FileDbName>();
			list.AddRange(Dom.TagSection.Tags.Select<KeyValuePair<ushort, string>, FileDbName>((KeyValuePair<ushort, string> pair) => new FileDbName(pair.Key, pair.Value)));
			global::ReadOnlyList<FileDbName> tags = new global::ReadOnlyList<FileDbName>(list);
			List<FileDbName> list2 = new List<FileDbName>();
			list2.AddRange(Dom.TagSection.Attribs.Select<KeyValuePair<ushort, string>, FileDbName>((KeyValuePair<ushort, string> pair) => new FileDbName(pair.Key, pair.Value)));
			return new FileDbLayout(version, tags, new global::ReadOnlyList<FileDbName>(list2));
		}
	}

	private FileDbDocument(BBDocument dom, int version)
	{
		Dom = dom;
		Version = version;
	}

	public static FileDbDocument Read(byte[] bytes, GameFileDbFormat format, string source)
	{
		if (((ReadOnlySpan<byte>)bytes.AsSpan()).StartsWith("RIFF"u8) && bytes.Length >= RiffHeaderLength)
		{
			throw new FileDbFormatException(TextCatalog.F($"{source} : conteneur RIFF « {Encoding.ASCII.GetString(bytes, RiffFormTypeOffset, 4).TrimEnd('\0')} » (curseur animé Windows), pas un document FileDB ni une donnée d’île."));
		}
		int num = DetectVersion(bytes, source);
		if (!format.Accepts(num))
		{
			throw new FileDbFormatException(TextCatalog.F(FormattableStringFactory.Create("{0} : version FileDB {1}, que ce jeu n’utilise pas (versions acceptées : {2}).", source, num, string.Join(", ", format.AcceptedVersions))));
		}
		BBDocument bBDocument;
		try
		{
			using MemoryStream s = new MemoryStream(bytes, writable: false);
			bBDocument = new BBDocumentParser((BBDocumentVersion)num).LoadBBDocument(s);
		}
		catch (Exception ex) when (((ex is InvalidBBException || ex is IOException || ex is ArgumentException || ex is InvalidOperationException || ex is NullReferenceException || ex is IndexOutOfRangeException || ex is OverflowException) ? 1 : 0) != 0)
		{
			throw new FileDbFormatException(TextCatalog.F($"{source} n’est pas un document FileDB lisible : {ex.Message}"), ex);
		}
		FileDbDocument fileDbDocument = new FileDbDocument(bBDocument, num);
		fileDbDocument.EnsureNamed(source);
		if (!((ReadOnlySpan<byte>)fileDbDocument.Write().AsSpan()).SequenceEqual((ReadOnlySpan<byte>)bytes))
		{
			throw new FileDbFormatException(TextCatalog.F($"{source} : le document FileDB ne se réécrit pas à l’identique ; il n’est pas modifié."));
		}
		SetNextIds(bBDocument.TagSection);
		return fileDbDocument;
	}

	public static FileDbDocument Create(FileDbLayout layout)
	{
		BBDocument bBDocument = new BBDocument
		{
			TagSection = new TagSection(layout.Tags.ToDictionary((FileDbName name) => name.Id, (FileDbName name) => name.Name), layout.Attributes.ToDictionary((FileDbName name) => name.Id, (FileDbName name) => name.Name))
		};
		SetNextIds(bBDocument.TagSection);
		return new FileDbDocument(bBDocument, layout.Version);
	}

	internal FileDbDocument EmptyCopy()
	{
		return Create(Layout);
	}

	public byte[] Write()
	{
		using MemoryStream memoryStream = new MemoryStream();
		Dom.WriteToStream(memoryStream, (BBDocumentVersion)Version);
		return memoryStream.ToArray();
	}

	public IEnumerable<FileDbAttribute> Attributes(string path)
	{
		string[] array = path.Split('/');
		IEnumerable<BBNode> source = Dom.Roots;
		for (int i = 0; i < array.Length - 1; i++)
		{
			string name = array[i];
			source = (from tag in source.OfType<Tag>()
				where tag.GetNameWithFallback() == name
				select tag).SelectMany((Tag tag) => tag.Children);
		}
		string last = array[^1];
		return from attribute in source.OfType<Attrib>()
			where attribute.GetNameWithFallback() == last
			select new FileDbAttribute(attribute, path);
	}

	public FileDbAttribute Attribute(string path)
	{
		FileDbAttribute[] array = Attributes(path).Take(2).ToArray();
		if (array.Length != 1)
		{
			throw new FileDbFormatException(TextCatalog.F($"{path} : {array.Length} attribut(s) au lieu d’un seul."));
		}
		return array[0];
	}

	/// <summary>
	/// Every tag in document order with its own attributes. This is the schema-free view: it lets
	/// a document whose schema is not in the tree (a compiled effect, a session template) be read
	/// without inventing field types.
	/// </summary>
	public IEnumerable<FileDbNode> Nodes()
	{
		Stack<(Tag Tag, string Path)> stack = new();
		foreach (Tag root in Dom.Roots.OfType<Tag>())
		{
			stack.Push((root, root.GetNameWithFallback()));
		}
		while (stack.Count > 0)
		{
			(Tag tag, string path) = stack.Pop();
			yield return new FileDbNode(path, tag.Children.OfType<Attrib>().Select(a => new FileDbAttribute(a, path)).ToArray());
			foreach (Tag child in tag.Children.OfType<Tag>().Reverse())
			{
				stack.Push((child, path + "/" + child.GetNameWithFallback()));
			}
		}
	}

	/// <summary>
	/// Every subtree at this exact tag path, in document order. Unlike <see cref="Nodes"/>, the
	/// returned view retains child/sibling identity for repeated array items named <c>None</c>.
	/// </summary>
	/// <remarks>This view follows structural tags in this document only; FileDB documents embedded
	/// in attribute payloads require the owning schema and are not expanded here.</remarks>
	public IEnumerable<FileDbTreeNode> Subtrees(string path)
	{
		string[] names = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
		if (names.Length == 0)
		{
			yield break;
		}
		IEnumerable<Tag> current = Dom.Roots.OfType<Tag>()
			.Where(tag => string.Equals(tag.GetNameWithFallback(), names[0], StringComparison.Ordinal));
		for (int index = 1; index < names.Length; index++)
		{
			string name = names[index];
			current = current
				.SelectMany(tag => tag.Children.OfType<Tag>())
				.Where(tag => string.Equals(tag.GetNameWithFallback(), name, StringComparison.Ordinal));
		}

		foreach (Tag tag in current)
		{
			yield return BuildSubtree(tag, path);
		}
	}

	private static FileDbTreeNode BuildSubtree(Tag tag, string path)
	{
		List<FileDbAttribute> attributes = tag.Children.OfType<Attrib>()
			.Select(attribute => new FileDbAttribute(attribute, path))
			.ToList();
		List<FileDbTreeNode> children = new();
		foreach (Tag child in tag.Children.OfType<Tag>())
		{
			string name = child.GetNameWithFallback();
			children.Add(BuildSubtree(child, path + "/" + name));
		}
		return new FileDbTreeNode(tag.GetNameWithFallback(), path, attributes, children);
	}

	/// <summary>One line per tag: the path, then each attribute's name and content length.</summary>
	public IEnumerable<string> Describe()
	{
		foreach (FileDbNode node in Nodes())
		{
			string attributes = string.Join(", ", node.Attributes.Select(a => $"{a.Name}({a.Content.Length})"));
			yield return attributes.Length == 0 ? node.Path : $"{node.Path}  [{attributes}]";
		}
	}

	public static void SetContent(FileDbAttribute attribute, byte[] content)
	{
		attribute.Node.Content = content;
	}

	// The two dictionaries are based at 1 (tags) and 0x8000 (attributes) — FUN_1400988b0 calls
	// FUN_1400b18b0(…, 1) and FUN_1400b18b0(…, 0x8000) — and "None" is the reserved entry in each
	// (docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md §1.2). The ids live in FileDbNames so they are stated once.
	internal ushort TagId(string name)
	{
		return (ushort)((name == FileDbNames.None) ? FileDbNames.NoneTagId : Dom.TagSection.GetOrCreateTagId(name));
	}

	internal ushort AttributeId(string name)
	{
		return (ushort)((name == FileDbNames.None) ? FileDbNames.NoneAttributeId : Dom.TagSection.GetOrCreateAttribId(name));
	}

	internal bool HasTagName(string name)
	{
		return Dom.TagSection.Tags.Values.Contains(name);
	}

	internal bool HasAttributeName(string name)
	{
		return Dom.TagSection.Attribs.Values.Contains(name);
	}

	private static int DetectVersion(byte[] bytes, string source)
	{
		int compressionVersion;
		try
		{
			using MemoryStream fs = new MemoryStream(bytes, writable: false);
			compressionVersion = (int)VersionDetector.GetCompressionVersion(fs);
		}
		catch (Exception ex) when (ex is ArgumentException || ex is IOException)
		{
			throw new FileDbFormatException(TextCatalog.F($"{source} n’est pas un document FileDB lisible : {ex.Message}"), ex);
		}
		if (compressionVersion == 1)
		{
			// v1 has no sentinel: its last u32 is the tag-table offset (FileDb_ParseFooter
			// 0x140099120 falls through to this variant when the high half is not -3). 6 bytes is
			// the smallest file that can hold a 2-byte record plus that 4-byte footer word; the
			// `num < 2` floor is a sanity bound on the offset, not a shipped value.
			int num = ((bytes.Length >= 6) ? BitConverter.ToInt32(bytes, bytes.Length - 4) : (-1));
			if (num < 2 || num > bytes.Length - 4)
			{
				throw new FileDbFormatException(TextCatalog.F($"{source} n’est pas un document FileDB lisible : fin de fichier invalide."));
			}
		}
		return compressionVersion;
	}

	private void EnsureNamed(string source)
	{
		Stack<IEnumerable<BBNode>> stack = new Stack<IEnumerable<BBNode>>();
		stack.Push(Dom.Roots);
		while (stack.Count > 0)
		{
			foreach (BBNode item in stack.Pop())
			{
				bool num;
				if (!(item is Tag))
				{
					if (item.ID != FileDbNames.NoneAttributeId)
					{
						num = Dom.TagSection.Attribs.ContainsKey((ushort)item.ID);
						goto IL_0097;
					}
				}
				else if (item.ID != FileDbNames.NoneTagId)
				{
					num = Dom.TagSection.Tags.ContainsKey((ushort)item.ID);
					goto IL_0097;
				}
				goto IL_00d0;
				IL_0097:
				if (!num)
				{
					throw new FileDbFormatException(TextCatalog.F($"{source} : le nœud {item.ID} n’a pas de nom dans le dictionnaire du document."));
				}
				goto IL_00d0;
				IL_00d0:
				if (item is Tag tag)
				{
					stack.Push(tag.Children);
				}
			}
		}
	}

	internal static void SetNextIds(TagSection section)
	{
		section.MaxTagID = (ushort)((section.Tags.Count <= 0) ? FileDbNames.NoneTagId : section.Tags.Keys.Max());
		section.MaxAttribID = (ushort)((section.Attribs.Count > 0) ? section.Attribs.Keys.Max() : FileDbNames.NoneAttributeId);
	}
}
