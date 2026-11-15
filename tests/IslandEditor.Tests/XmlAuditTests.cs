using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// The pseudo-XML count is the independent side of the XML audit. A count alone cannot see a
/// document cut at a tag boundary — both sides then agree — so the structural result is what the
/// audit must act on.
/// </summary>
public class XmlAuditTests
{
	[Fact]
	public void A_complete_pseudo_xml_document_is_balanced()
	{
		var result = XmlAudit.CountPseudoXml("<A><B>x</></>");

		Assert.Equal(2, result.Nodes);
		Assert.Equal(2, result.MaxDepth);
		Assert.Equal(0, result.OpenDepth);
		Assert.False(result.Unterminated);
	}

	[Fact]
	public void Several_top_level_siblings_are_still_balanced()
	{
		// The shipped dialect: no single root, every element closes with a bare </>.
		var result = XmlAudit.CountPseudoXml("<A>1</>\r\n<B>2</>\r\n<C>3</>");

		Assert.Equal(3, result.Nodes);
		Assert.Equal(0, result.OpenDepth);
		Assert.False(result.Unterminated);
	}

	[Fact]
	public void A_tag_cut_before_its_close_is_reported()
	{
		var result = XmlAudit.CountPseudoXml("<A><B>x</><C");

		Assert.True(result.Unterminated);
	}

	[Fact]
	public void An_element_left_open_is_reported()
	{
		var result = XmlAudit.CountPseudoXml("<A><B>x</>");

		Assert.Equal(1, result.OpenDepth);
		Assert.False(result.Unterminated);
	}

	[Fact]
	public void Self_closing_tags_balance_like_standard_xml()
	{
		// camera.xml: standard syntax, several top-level roots, /> everywhere.
		var result = XmlAudit.CountPseudoXml("<Settings><A/><B/></Settings><Simple><C/></Simple>");

		Assert.Equal(5, result.Nodes);
		Assert.Equal(0, result.OpenDepth);
		Assert.False(result.Unterminated);
	}

	[Fact]
	public void A_close_that_names_a_different_element_is_malformed()
	{
		var result = XmlAudit.CountPseudoXml("<A><B>x</A></>");

		Assert.True(result.Malformed);
	}

	[Fact]
	public void A_close_with_nothing_open_is_malformed()
	{
		var result = XmlAudit.CountPseudoXml("</>");

		Assert.True(result.Malformed);
	}

	[Fact]
	public void An_empty_document_has_no_nodes()
	{
		Assert.Equal(0, XmlAudit.CountPseudoXml("").Nodes);
		Assert.Equal(0, XmlAudit.CountPseudoXml("<!-- only a comment -->").Nodes);
	}

	[Fact]
	public void A_comment_is_not_tree_content()
	{
		// prop_sets.xml quotes whole <Prop> blocks inside comments; counting them would invent nodes.
		var result = XmlAudit.CountPseudoXml("<A><!-- <Prop><FileName>x</> --></>");

		Assert.Equal(1, result.Nodes);
		Assert.Equal(0, result.OpenDepth);
	}
}
