using System;
using AnnoMods.BBDom;

namespace IslandEditor.Formats.FileDb;

public readonly struct FileDbAttribute
{
	internal Attrib Node { get; }

	public string Path { get; }

	/// <summary>Name the document gives this attribute in its own dictionary.</summary>
	public string Name => Node.GetNameWithFallback();

	public ReadOnlySpan<byte> Content => Node.Content;

	internal FileDbAttribute(Attrib node, string path)
	{
		Node = node;
		Path = path;
	}
}
