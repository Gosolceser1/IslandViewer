using IslandEditor.Viewer;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// `.prp` / `.cfg` tokenisation. The shipped documents use a pseudo-XML where a closing element is
/// `</>` and a self-closing element is `<Name/>`; both occur in the game's own files.
/// </summary>
public class PropNodeParseTests
{
	[Fact]
	public void SelfClosingTagDoesNotSwallowFollowingSiblings()
	{
		// 63 `<Name/>` tags ship in 2 .cfg files. Before the fix the tag was stored as "Name/" and
		// pushed onto the stack, so every later sibling became its child and monument_01_05.cfg lost
		// all 17 FILE nodes while the reader reported success
		// (docs/audit/READER-PRP-2026-11-10.md section 6).
		PropNode root = PropNode.Parse("<Prop><Name/><FILE>a</FILE><FILE>b</FILE></Prop>");
		PropNode prop = root.Child("Prop")!;

		Assert.Equal(2, prop.Children.Count(child => child.Name == "FILE"));
		Assert.Contains(prop.Children, child => child.Name == "Name" && child.Value.Length == 0);
	}

	[Fact]
	public void ClosingElementPopsTheCurrentParent()
	{
		PropNode root = PropNode.Parse("<A><B>x</B><C>y</C></A>");
		PropNode a = root.Child("A")!;

		Assert.Equal(2, a.Children.Count);
		Assert.Equal("x", a.Child("B")!.Value);
		Assert.Equal("y", a.Child("C")!.Value);
	}
}
