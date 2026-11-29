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

	/// <summary>
	/// Anno 117's containers store a name-only define as <c>NAME=</c> (the 117 index reads
	/// <c>FxoDocument.LocalDefines</c>), while a selector asks for the bare <c>NAME</c>. The 117 factory
	/// must normalise the trailing '=' exactly as <see cref="FxoFamily.Load"/> does for an 1800 index
	/// line, otherwise no 117 <see cref="FxoFamily.Find"/> can match.
	/// </summary>
	[Fact]
	public void FromVariants_TrimsTheTrailingEqualsLikeTheIndexLoader()
	{
		FxoFamily family = FxoFamily.FromVariants(
			[("a.fxo", new[] { "DIFFUSE_ENABLED=", "TERRAIN_BAKED_TEX_SIZE=512" })]);

		Assert.Equal("a.fxo", family.Find(["DIFFUSE_ENABLED", "TERRAIN_BAKED_TEX_SIZE=512"]));
		// The normalisation is on the variant side, as in FxoFamily.Load: a selector asks for bare names.
		Assert.Null(family.Find(["DIFFUSE_ENABLED=", "TERRAIN_BAKED_TEX_SIZE=512"]));
	}
}
