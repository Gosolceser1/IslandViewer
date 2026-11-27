using IslandEditor.Sequence;
using Xunit;

namespace IslandEditor.Tests;

public sealed class FieldTypeTableTests
{
	private static FieldTypeTable Table => FieldTypeTable.Anno1800 ?? throw new InvalidOperationException("embedded Anno 1800 field-type table missing");

	[Fact]
	public void ExactPathDecodesWithItsSerializerType()
	{
		Assert.True(Table.TryDecode("Objects/None/InternalID", BitConverter.GetBytes(42), out string kind, out string text));
		Assert.Equal("Int32", kind);
		Assert.Equal("42", text);
	}

	[Fact]
	public void SubtreeRowMatchesUnderAnyParent()
	{
		byte[] uv = [.. BitConverter.GetBytes(0.25f), .. BitConverter.GetBytes(0.5f)];
		Assert.True(Table.TryDecode("Config/LowPolyData/TextureSets/None/MinUV", uv, out string kind, out string text));
		Assert.Equal("Float2", kind);
		Assert.Equal("0.25 0.5", text);
	}

	[Fact]
	public void WrongPayloadLengthStaysRaw()
	{
		Assert.False(Table.TryDecode("Objects/None/InternalID", [1, 2], out _, out _));
	}

	[Fact]
	public void UntracedPathStaysRaw()
	{
		Assert.False(Table.TryDecode("Some/Other/Position", BitConverter.GetBytes(1), out _, out _));
	}
}
