namespace IslandEditor.Sequence;

/// <summary>What a <see cref="GameNode"/> is in its own format. The kind is structural, never a meaning.</summary>
internal enum GameNodeKind
{
	/// <summary>The synthetic root of one document.</summary>
	Document,
	/// <summary>A FileDB tag or a pseudo-XML element: it has children.</summary>
	Element,
	/// <summary>A FileDB attribute: a named byte payload (its type needs the owning schema).</summary>
	Field,
	/// <summary>One member of an RDA container; the decoded member is in <see cref="GameDocument.Members"/>.</summary>
	Member,
	/// <summary>A format without a tree here (DDS, RDM, DXBC, audio, ...): name + size only.</summary>
	Leaf,
}

/// <summary>
/// One node of a game document as the format stores it: no field is picked, typed or interpreted.
/// A FileDB attribute keeps its raw bytes; a pseudo-XML element keeps its raw text and the
/// <c>name="value"</c> pairs written inside its tag.
/// </summary>
internal sealed class GameNode
{
	public GameNode(GameNodeKind kind, string name, string path)
	{
		Kind = kind;
		Name = name;
		Path = path;
	}

	public GameNodeKind Kind { get; }

	public string Name { get; }

	/// <summary>Names from the first top-level node down to this one, joined by '/'; empty for the document root.</summary>
	public string Path { get; }

	/// <summary>Element text (pseudo-XML), or null when the format stores bytes.</summary>
	public string? Text { get; set; }

	/// <summary>Raw payload (FileDB attribute content). Empty when the node has none.</summary>
	public ReadOnlyMemory<byte> Bytes { get; set; }

	/// <summary>Byte length of a leaf/member body (the content itself is not kept).</summary>
	public long Size { get; set; }

	public List<KeyValuePair<string, string>> Attributes { get; } = [];

	public List<GameNode> Children { get; } = [];

	public bool HasValue => (Text != null && Text.Length > 0) || Bytes.Length > 0;

	/// <summary>A short, format-neutral preview: the text (first 60 chars) or the first 16 bytes as hex.</summary>
	public string Preview()
	{
		if (Text != null && Text.Length > 0)
		{
			return Text.Length > 60 ? Text[..60] : Text;
		}
		if (Bytes.Length > 0)
		{
			ReadOnlySpan<byte> span = Bytes.Span;
			return $"{Convert.ToHexString(span[..Math.Min(16, span.Length)])} ({span.Length} B)";
		}
		return "";
	}

	/// <summary>This node and every descendant, depth first in document order.</summary>
	public IEnumerable<GameNode> DescendantsAndSelf()
	{
		Stack<GameNode> stack = new();
		stack.Push(this);
		while (stack.Count > 0)
		{
			GameNode node = stack.Pop();
			yield return node;
			for (int i = node.Children.Count - 1; i >= 0; i--)
			{
				stack.Push(node.Children[i]);
			}
		}
	}
}

/// <summary>One decoded file: its format (decided from the bytes), its full tree, and any error.</summary>
internal sealed class GameDocument
{
	public GameDocument(string sourcePath, string format, long size, GameNode root)
	{
		SourcePath = sourcePath;
		Format = format;
		Size = size;
		Root = root;
	}

	public string SourcePath { get; }

	/// <summary>Format name decided from the first bytes (see <see cref="GameDocumentReader.Detect"/>).</summary>
	public string Format { get; }

	public long Size { get; }

	public GameNode Root { get; }

	/// <summary>Null when the document decoded completely; otherwise why it did not. Never silently empty.</summary>
	public string? Error { get; set; }

	/// <summary>Decoded members of an RDA container (recursively), in directory order.</summary>
	public List<GameDocument> Members { get; } = [];

	/// <summary>This document and every nested member document.</summary>
	public IEnumerable<GameDocument> SelfAndMembers()
	{
		yield return this;
		foreach (GameDocument member in Members)
		{
			foreach (GameDocument nested in member.SelfAndMembers())
			{
				yield return nested;
			}
		}
	}
}
