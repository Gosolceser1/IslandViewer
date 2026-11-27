using System.Buffers.Binary;
using System.Text;
using IslandEditor.Sequence;
using Xunit;

namespace IslandEditor.Tests;

public sealed class PhxReaderTests
{
	private static byte[] Sample(Guid reference, uint referencedId, string name)
	{
		byte[] data = new byte[0x200];
		Encoding.ASCII.GetBytes("PHXWI").CopyTo(data, 0);
		BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x11), 0xAABBCCDDu);
		BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x65), 0x11223344u);
		byte[] text = Encoding.ASCII.GetBytes(name);
		BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x100), PhxReader.Crc32(text));
		data[0x104] = (byte)text.Length;
		data[0x105] = 0x01;
		text.CopyTo(data, 0x106);
		data[0x150] = 0x70;
		data[0x151] = 0x01;
		BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x152), referencedId);
		reference.TryWriteBytes(data.AsSpan(0x156, 16));
		return data;
	}

	[Fact]
	public void EngineCrcMatchesKnownValues()
	{
		// crc32("Object") = 0xaf01aeda and crc32("Asset") = 0xc36e7558, found at 0x26/0x50 in 22/22 shipped files.
		Assert.Equal(0xaf01aedau, PhxReader.Crc32("Object"u8));
		Assert.Equal(0xc36e7558u, PhxReader.Crc32("Asset"u8));
	}

	[Fact]
	public void DecodesTagIdsNamesAndTemplateReferences()
	{
		Guid target = Guid.Parse("9ff93f50-1234-4abc-8def-0123456789ab");
		GameDocument doc = PhxReader.Read("data/ui/studio/generated/x", Sample(target, 0xDA06BD6Eu, "Item_Description"));
		Assert.Equal("PHXWI", doc.Format);
		Assert.Equal(["aabbccdd", "11223344"], doc.Root.Children.Where(c => c.Name == "ClassId").Select(c => c.Text));
		GameNode names = doc.Root.Children.Single(c => c.Name == "Names");
		Assert.Equal(["Item_Description"], names.Children.Select(c => c.Text));
		GameNode reference = doc.Root.Children.Single(c => c.Name == "TemplateRefs").Children.Single();
		Assert.Equal(target.ToString("D"), reference.Text);
		Assert.Contains(new KeyValuePair<string, string>("classId", "da06bd6e"), reference.Attributes);
	}

	[Fact]
	public void EmptyNameIsNotAcceptedAsValidated()
	{
		// crc32("") = 0, so an all-zero record would pass a CRC test: it must not become a name.
		byte[] data = new byte[0x40];
		Encoding.ASCII.GetBytes("PHXIM").CopyTo(data, 0);
		data[0x25] = 0x01;
		GameDocument doc = PhxReader.Read("x", data);
		Assert.Empty(doc.Root.Children.Single(c => c.Name == "Names").Children);
	}
}
