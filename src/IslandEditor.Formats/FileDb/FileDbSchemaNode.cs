using System;
using System.Collections.Generic;

namespace IslandEditor.Formats.FileDb;

internal sealed class FileDbSchemaNode
{
	private readonly Dictionary<string, FileDbSchemaNode> _children = new Dictionary<string, FileDbSchemaNode>(StringComparer.Ordinal);

	public FileDbField? Field { get; set; }

	public FileDbSchemaNode? Nested { get; set; }

	public string? NestedSizeField { get; set; }

	public FileDbSchemaNode? Child(string name)
	{
		return _children.GetValueOrDefault(name);
	}

	public FileDbSchemaNode Descend(string path)
	{
		FileDbSchemaNode fileDbSchemaNode = this;
		string[] array = path.Split('/');
		foreach (string key in array)
		{
			if (!fileDbSchemaNode._children.TryGetValue(key, out FileDbSchemaNode value))
			{
				value = (fileDbSchemaNode._children[key] = new FileDbSchemaNode());
			}
			fileDbSchemaNode = value;
		}
		return fileDbSchemaNode;
	}
}
