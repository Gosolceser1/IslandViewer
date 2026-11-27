using IslandEditor.Formats.Effects;
using Xunit;

namespace IslandEditor.Tests;

public sealed class FxoFamilyTests
{
	/// <summary>A family read from an index file: path, tab, globals, tab, locals (FxoFamily.IndexLine).</summary>
	private static FxoFamily FromIndex(params string[] lines)
	{
		string index = Path.Combine(Path.GetTempPath(), "IslandEditor.Tests", $"fxo-index-{Guid.NewGuid():N}.tsv");
		Directory.CreateDirectory(Path.GetDirectoryName(index)!);
		File.WriteAllLines(index, lines);
		try
		{
			return FxoFamily.Load("unused", [], _ => throw new InvalidOperationException("index exists"), _ => throw new InvalidOperationException("index exists"), index, _ => true);
		}
		finally
		{
			File.Delete(index);
		}
	}

	[Fact]
	public void ValuesOf_ReadsTheValueEveryVariantStates()
	{
		FxoFamily family = FromIndex(
			"a.fxo\tDIRECTX12=\tDIFFUSE_ENABLED=;TERRAIN_BAKED_TEX_SIZE=512",
			"b.fxo\tDIRECTX11=\tTERRAIN_BAKED_TEX_SIZE=512");

		Assert.Equal(["512"], family.ValuesOf("TERRAIN_BAKED_TEX_SIZE"));
	}

	[Fact]
	public void ValuesOf_ListsEveryShippedValueAndIgnoresNameOnlyAndPrefixDefines()
	{
		FxoFamily family = FromIndex(
			"a.fxo\tG=\tTERRAIN_BAKED_TEX_SIZE=256;TERRAIN_BAKED_TEX_SIZE_X=9",
			"b.fxo\tG=\tTERRAIN_BAKED_TEX_SIZE=1024;DIFFUSE_ENABLED=");

		Assert.Equal(["1024", "256"], family.ValuesOf("TERRAIN_BAKED_TEX_SIZE"));
		Assert.Empty(family.ValuesOf("DIFFUSE_ENABLED"));
	}
}
