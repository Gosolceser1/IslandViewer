using System.Collections.Generic;
using System.Linq;

namespace IslandEditor.Formats.FileDb;

/// <summary>
/// A read-only subtree view that preserves repeated sibling tags. <see cref="FileDbNode.Path"/>
/// intentionally flattens those siblings to the same path; this view is for formats such as
/// gamedata object arrays where the parent/child association carries placement meaning.
/// </summary>
public sealed record FileDbTreeNode(
	string Name,
	string Path,
	IReadOnlyList<FileDbAttribute> Attributes,
	IReadOnlyList<FileDbTreeNode> Children)
{
	public FileDbTreeNode? Child(string name)
	{
		return Children.FirstOrDefault(child => child.Name == name);
	}

	public IEnumerable<FileDbTreeNode> ChildrenNamed(string name)
	{
		return Children.Where(child => child.Name == name);
	}

	public FileDbAttribute? Attribute(string name)
	{
		foreach (FileDbAttribute attribute in Attributes)
		{
			if (attribute.Name == name)
			{
				return attribute;
			}
		}
		return null;
	}
}
