using System.Text;
using AnnoMods.BBDom;
using IslandEditor.Core.Games;
using IslandEditor.Sequence;
using Xunit;

namespace IslandEditor.Tests;

public sealed class GameDocumentReaderTests
{
	private static byte[] SampleFileDb(BBDocumentVersion version)
	{
		BBDocument dom = new() { TagSection = new TagSection() };
		Tag root = dom.CreateTag("Root");
		root.AddChild(dom.CreateAttrib("Width", 7));
		Tag item = dom.CreateTag("Item");
		item.AddChild(dom.CreateAttrib("Name", "abc", Encoding.Unicode));
		root.AddChild(item);
		root.AddChild(dom.CreateTag("Item"));
		dom.AddRoot(root);
		dom.AddRoot(dom.CreateAttrib("Top", 1));
		using MemoryStream stream = new();
		dom.WriteToStream(stream, version);
		return stream.ToArray();
	}

	[Theory]
	[InlineData(BBDocumentVersion.V2)]
	[InlineData(BBDocumentVersion.V3)]
	public void FileDbTreeKeepsEveryTagAndAttributeInOrder(BBDocumentVersion version)
	{
		GameDocument doc = GameDocumentReader.Read("x.bin", SampleFileDb(version), GameProfiles.Anno1800.FileDb);
		Assert.Equal(GameDocumentReader.FormatFileDb, doc.Format);
		Assert.Null(doc.Error);
		Assert.Equal(2, doc.Root.Children.Count);
		GameNode root = doc.Root.Children[0];
		Assert.Equal(["Root/Width", "Root/Item", "Root/Item"], root.Children.Select(c => c.Path));
		Assert.Equal(GameNodeKind.Field, root.Children[0].Kind);
		Assert.Equal(BitConverter.GetBytes(7), root.Children[0].Bytes.ToArray());
		Assert.Equal("Root/Item/Name", root.Children[1].Children[0].Path);
		Assert.Empty(root.Children[2].Children);
		Assert.Equal("Top", doc.Root.Children[1].Path);
	}

	[Fact]
	public void PseudoXmlFollowsEngineTagRule()
	{
		byte[] text = Encoding.UTF8.GetBytes("<?xml?><!-- a > b --><A k=\"v\"><B>1</B><C/><D>x</></A><E>2</E>");
		GameDocument doc = GameDocumentReader.Read("f.cfg", text, GameProfiles.Anno1800.FileDb);
		Assert.Equal(GameDocumentReader.FormatPseudoXml, doc.Format);
		Assert.Null(doc.Error);
		Assert.Equal(["A", "E"], doc.Root.Children.Select(c => c.Name));
		GameNode a = doc.Root.Children[0];
		Assert.Equal("v", a.Attributes.Single(p => p.Key == "k").Value);
		Assert.Equal(["A/B", "A/C", "A/D"], a.Children.Select(c => c.Path));
		Assert.Equal("1", a.Children[0].Text);
		Assert.Equal("x", a.Children[2].Text);
		Assert.Equal("2", doc.Root.Children[1].Text);
	}

	[Fact]
	public void PseudoXmlKeepsLengthPrefixedCdataPayloadAsBytes()
	{
		// Payload bytes deliberately contain '<', '>' and ']' (FUN_14008eb40 copies by count, not by delimiter).
		byte[] payload = [(byte)'<', 0x00, (byte)'>', (byte)']', 0xFE, (byte)'<', (byte)'/'];
		using MemoryStream s = new();
		s.Write("<R><N>3</N><T_Positions>CDATA["u8);
		s.Write(BitConverter.GetBytes(payload.Length));
		s.Write(payload);
		s.Write("]</><Z>4</Z></R>"u8);
		GameDocument doc = GameDocumentReader.Read("p.rdp", s.ToArray(), GameProfiles.Anno1800.FileDb);
		Assert.Equal(GameDocumentReader.FormatPseudoXml, doc.Format);
		Assert.Null(doc.Error);
		GameNode r = doc.Root.Children.Single();
		Assert.Equal(["R/N", "R/T_Positions", "R/Z"], r.Children.Select(c => c.Path));
		Assert.Equal(payload, r.Children[1].Bytes.ToArray());
		Assert.Null(r.Children[1].Text);
		Assert.Equal("4", r.Children[2].Text);
	}

	[Fact]
	public void UnclosedPseudoXmlIsAnErrorNotASilentTree()
	{
		GameDocument doc = GameDocumentReader.Read("f.xml", Encoding.UTF8.GetBytes("<A><B>"), GameProfiles.Anno1800.FileDb);
		Assert.NotNull(doc.Error);
		Assert.Equal("A/B", doc.Root.Children[0].Children[0].Path);
	}

	[Fact]
	public void BinaryInsidePseudoXmlTruncatesWithError()
	{
		GameDocument doc = GameDocumentReader.Read("f.rdp", Encoding.UTF8.GetBytes("<A><B>1</B><\u0001\u0002>"), GameProfiles.Anno1800.FileDb);
		Assert.Contains("non-markup", doc.Error);
		Assert.Equal("A/B", doc.Root.Children[0].Children[0].Path);
	}

	[Theory]
	[InlineData("_CTT\u0000", "CTT")]
	[InlineData("DDS \u0000\u0000", "DDS")]
	[InlineData("RDM\u0001\u0000", "RDM")]
	[InlineData("DXBC\u0000\u0000", "DXBC")]
	[InlineData("  <x/>", "PseudoXML")]
	[InlineData("Resource File V2.2", "RDA")]
	public void DetectsFormatFromBytesNotExtension(string magic, string format)
	{
		Assert.Equal(format, GameDocumentReader.Detect(Encoding.ASCII.GetBytes(magic)));
	}

	[Fact]
	public void FileDbIsDecidedByParseNotExtension()
	{
		GameDocument doc = GameDocumentReader.Read("texture.dds", SampleFileDb(BBDocumentVersion.V3), GameProfiles.Anno1800.FileDb);
		Assert.Equal(GameDocumentReader.FormatFileDb, doc.Format);
	}

	[Fact]
	public void UnknownBytesBecomeANamedLeaf()
	{
		GameDocument doc = GameDocumentReader.Read("a.bin", [1, 2, 3], GameProfiles.Anno1800.FileDb);
		Assert.StartsWith(GameDocumentReader.FormatUnknown, doc.Format);
		Assert.Equal(GameNodeKind.Leaf, doc.Root.Kind);
		Assert.Equal(3, doc.Root.Size);
	}

	[Fact]
	public void BrokenContainerIsRecordedAsError()
	{
		GameDocument doc = GameDocumentReader.Read("a.a7m", Encoding.ASCII.GetBytes("Resource File V2.2 garbage"), GameProfiles.Anno1800.FileDb);
		Assert.Equal(GameDocumentReader.FormatRda, doc.Format);
		Assert.NotNull(doc.Error);
	}

	[Fact]
	public void CensusCountsEveryPathPerFormat()
	{
		ReadAllCensus census = new();
		census.Add(GameDocumentReader.Read("x", SampleFileDb(BBDocumentVersion.V3), GameProfiles.Anno1800.FileDb), nested: false);
		ReadAllCensus.PathRow? item = census.Path(GameDocumentReader.FormatFileDb, "Root/Item");
		Assert.NotNull(item);
		Assert.Equal(1, item!.Files);
		Assert.Equal(2, item.Occurrences);
		Assert.Equal(1, census.Path(GameDocumentReader.FormatFileDb, "Root/Item/Name")!.FilesWithValue);
		Assert.Equal(6, census.Formats[GameDocumentReader.FormatFileDb].Nodes);
	}

	[Fact]
	public void JsonBecomesATreeOfElementsAndFields()
	{
		byte[] data = Encoding.UTF8.GetBytes("{\"Water\": {\"Speed\": 1.5, \"Name\": \"sea\"}, \"List\": [1, 2]}");
		GameDocument doc = GameDocumentReader.Read("a.json", data, GameProfiles.Anno1800.FileDb);
		Assert.Equal(GameDocumentReader.FormatJson, doc.Format);
		Assert.Null(doc.Error);
		GameNode water = doc.Root.Children[0];
		Assert.Equal("Water", water.Path);
		Assert.Equal(["Water/Speed", "Water/Name"], water.Children.Select(c => c.Path));
		Assert.Equal("1.5", water.Children[0].Text);
		Assert.Equal("sea", water.Children[1].Text);
		Assert.Equal(2, doc.Root.Children[1].Children.Count);
	}

	[Fact]
	public void PlainTextIsKeptAsText()
	{
		const string source = "import os\nx = 1\n";
		GameDocument doc = GameDocumentReader.Read("a.txt", Encoding.UTF8.GetBytes(source), GameProfiles.Anno1800.FileDb);
		Assert.Equal(GameDocumentReader.FormatText, doc.Format);
		Assert.Equal(source, doc.Root.Text);
	}

	[Theory]
	[InlineData(new byte[] { (byte)'P', (byte)'H', (byte)'X', (byte)'W', (byte)'I', 1, 2, 0xFF }, "PHXWI")]
	[InlineData(new byte[] { 0x16, 0x0D, 0x0D, 0x0A, 0, 0, 0, 0 }, "PythonBytecode:160D")]
	[InlineData(new byte[] { 0x00, 0x01, 0x00, 0x00, 0, 0x10, 0x80, 0 }, "TrueType")]
	[InlineData(new byte[] { 0xC3, 0x28, 0x00, 0x01, 0xFE, 0xFF, 0x00, 0x00 }, "Unknown:C3280001")]
	public void NonFileDbBinaryIsNamedBySignature(byte[] data, string format)
	{
		GameDocument doc = GameDocumentReader.Read("x", data, GameProfiles.Anno1800.FileDb);
		Assert.Equal(format, doc.Format);
	}

	[Theory]
	[InlineData(0, true)]
	[InlineData(1, false)]
	public void NestedV1DocumentOpensOnlyWhenByteCountMatches(int countError, bool expectMember)
	{
		byte[] inner = SampleFileDb(BBDocumentVersion.V1);
		BBDocument dom = new() { TagSection = new TagSection() };
		Tag holder = dom.CreateTag("Holder");
		holder.AddChild(dom.CreateAttrib("ByteCount", inner.Length + countError));
		holder.AddChild(dom.CreateAttrib("Data", inner));
		dom.AddRoot(holder);
		using MemoryStream stream = new();
		dom.WriteToStream(stream, BBDocumentVersion.V3);
		GameDocument doc = GameDocumentReader.Read("g.data", stream.ToArray(), GameProfiles.Anno1800.FileDb);
		Assert.Equal(GameDocumentReader.FormatFileDb, doc.Format);
		Assert.Equal(expectMember ? 1 : 0, doc.Members.Count);
		if (expectMember)
		{
			Assert.Equal("g.data#Holder/Data", doc.Members[0].SourcePath);
			Assert.Contains(doc.Members[0].Root.DescendantsAndSelf(), n => n.Path == "Root/Item/Name");
		}
	}
}
