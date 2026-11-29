using IslandEditor.Sequence;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// The island list's grouping: the shipped data folder (pack) and the island's own session prefix.
/// The regression this pins: both the picker and File &gt; Open Island took the path component three
/// from the end, which for every shipped island is <c>pool</c> - so all 301 islands formed one group.
/// </summary>
public class IslandCatalogGroupingTests
{
	private static IslandCatalog.Entry Entry(string name, string infoPath) =>
		new(infoPath, infoPath.Replace(".a7minfo", ".a7m"), infoPath.Replace(".a7minfo", ".a7me"), name, 512, 512, 64, 64, default, 3);

	[Theory]
	// The Arctic pack: colony03 islands are The Passage, not Cape Trelawney (the Cape's 18 islands
	// are moderate_* under dlc01/sessions/maps/sunken_treasures).
	[InlineData("colony03_a03_01", "data/dlc03/sessions/islands/pool/colony03_a03_01/colony03_a03_01.a7minfo", "dlc03/colony03")]
	[InlineData("colony03_d_18", "data/dlc03/sessions/islands/pool/colony03_d_18/colony03_d_18.a7minfo", "dlc03/colony03")]
	// Base game: Old World, New World, campaign and community islands share data/sessions but not the prefix.
	[InlineData("moderate_dst_08", "data/sessions/islands/pool/moderate/moderate_dst_08/moderate_dst_08.a7minfo", "data/moderate")]
	[InlineData("colony01_l_08", "data/sessions/islands/pool/colony01/colony01_l_08/colony01_l_08.a7minfo", "data/colony01")]
	[InlineData("campaign_chapter03_colony01", "data/sessions/islands/pool/moderate/campaign_chapter03_colony01/campaign_chapter03_colony01.a7minfo", "data/campaign")]
	// Cape Trelawney (Sunken Treasures): the pack is dlc01 and its islands keep the moderate prefix.
	[InlineData("moderate_c_01", "data/dlc01/sessions/islands/pool/moderate_c_01/moderate_c_01.a7minfo", "dlc01/moderate")]
	// Enbesa (Land of Lions) is colony02.
	[InlineData("colony02_l_05", "data/dlc06/sessions/islands/pool/colony02_l_05/colony02_l_05.a7minfo", "dlc06/colony02")]
	// A scenario pack nests one more folder before sessions: the pack is still dlc12.
	[InlineData("colony01_l_01", "data/dlc12/scenario04/sessions/islands/pool/colony01/colony01_l_01/colony01_l_01.a7minfo", "dlc12/colony01")]
	[InlineData("hub_01", "data/dlc12/scenario04/sessions/islands/pool/hub/hub_01/hub_01.a7minfo", "dlc12/hub")]
	// The event pack.
	[InlineData("ggj_l_01", "data/eoy21/sessions/islands/pool/ggj_l_01/ggj_l_01.a7minfo", "eoy21/ggj")]
	// Campaign records are grouped by their chapter folder: that folder is the story stage the record
	// was authored for, and the chapter's .a7tinfo is what selects it (campaign stages evidence).
	[InlineData("campaign_colony01_prologue", "data/sessions/islands/campaign/colony01/prologue/campaign_colony01_prologue/campaign_colony01_prologue.a7minfo", "data/campaign/prologue")]
	[InlineData("campaign_colony01_prologue_deco", "data/sessions/islands/campaign/colony01/prologue/campaign_colony01_prologue_deco/campaign_colony01_prologue_deco.a7minfo", "data/campaign/prologue")]
	[InlineData("campaign_moderate_player01_01", "data/sessions/islands/campaign/moderate/chapter01/campaign_moderate_player01_01/campaign_moderate_player01_01.a7minfo", "data/campaign/chapter01")]
	[InlineData("campaign_colony01_burnt_island_01", "data/sessions/islands/campaign/colony01/chapter03/campaign_colony01_burnt_island_01/campaign_colony01_burnt_island_01.a7minfo", "data/campaign/chapter03")]
	[InlineData("campaign_moderate_pyrphorians01", "data/sessions/islands/campaign/moderate/chapter04/campaign_moderate_pyrphorians01/campaign_moderate_pyrphorians01.a7minfo", "data/campaign/chapter04")]
	public void Group_uses_the_pack_and_the_island_prefix(string name, string path, string expected)
	{
		Assert.Equal(expected, IslandCatalog.GroupOf(Entry(name, path)));
	}

	[Fact]
	public void No_shipped_island_groups_under_pool()
	{
		IslandCatalog.Entry arctic = Entry("colony03_a03_01", "data/dlc03/sessions/islands/pool/colony03_a03_01/colony03_a03_01.a7minfo");
		IslandCatalog.Entry oldWorld = Entry("moderate_dst_08", "data/sessions/islands/pool/moderate/moderate_dst_08/moderate_dst_08.a7minfo");
		Assert.NotEqual("pool", IslandCatalog.GroupOf(arctic));
		Assert.NotEqual("pool", IslandCatalog.GroupOf(oldWorld));
		Assert.StartsWith("dlc03/", IslandCatalog.GroupOf(arctic));
		Assert.StartsWith("data/", IslandCatalog.GroupOf(oldWorld));
	}
}
