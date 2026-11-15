using System;
using System.Collections.Generic;
using System.Linq;

namespace IslandEditor.Formats.FileDb;

/// <summary>
/// One tag of a FileDB document with its own attributes, in document order. The path is the tag
/// chain as the document names it (<c>None</c> when the tag id has no name), so a document whose
/// schema is not in the tree can still be read field by field.
/// </summary>
public sealed record FileDbNode(string Path, IReadOnlyList<FileDbAttribute> Attributes)
{
	/// <summary>The attribute with this name, or null when the document does not set it.</summary>
	public FileDbAttribute? Attribute(string name)
	{
		foreach (FileDbAttribute attribute in Attributes)
		{
			if (string.Equals(attribute.Name, name, StringComparison.Ordinal))
			{
				return attribute;
			}
		}
		return null;
	}

	/// <summary>Every attribute with this name (a document may repeat one).</summary>
	public IEnumerable<FileDbAttribute> All(string name)
	{
		return Attributes.Where(attribute => string.Equals(attribute.Name, name, StringComparison.Ordinal));
	}
}
