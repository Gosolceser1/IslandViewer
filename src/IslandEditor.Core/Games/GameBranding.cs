using System.Collections.Generic;

namespace IslandEditor.Core.Games;

/// <summary>
/// The shipped brand art of each game, for a picker that shows the game's own logo.
///
/// <para>
/// Every path below was read out of that game's own <c>maindata</c> and its content checked
/// (2026-11-14): the Anno 1800 wordmark at 1948×656 ("ANNO 1800", no publisher mention) and the
/// Anno 117 wordmark ("ANNO 117: PAX ROMANA", 1792×704 decoded from the 4K page). A path the install
/// does not hold is <b>NOT FOUND</b> and the caller shows the game's name only — a logo is never
/// substituted from elsewhere.
/// </para>
///
/// <para>
/// The list is ordered: the clean wordmark first, then the same wordmark with the shipped shine or the
/// publisher mention. Reading the page is the caller's job, because only the viewer holds the archive
/// reader and the DDS decoders.
/// </para>
/// </summary>
public static class GameBranding
{
	/// <summary>The shipped logo pages of one game, most preferred first. Empty for an unknown game.</summary>
	public static IReadOnlyList<string> LogoPaths(GameId id) => id switch
	{
		// data/ui/2kimages/main/assets16/logo_large_{nomention,bigshine,blur_shine,mention}_0.dds:
		// the main-menu title art, four treatments of the same shipped wordmark.
		GameId.Anno1800 =>
		[
			"data/ui/2kimages/main/assets16/logo_large_nomention_0.dds",
			"data/ui/2kimages/main/assets16/logo_large_bigshine_0.dds",
			"data/ui/2kimages/main/assets16/logo_large_blur_shine_0.dds",
			"data/ui/2kimages/main/assets16/logo_large_mention_0.dds",
		],
		// The main-menu logo: the 4K page first, then the 2K one.
		GameId.Anno117 =>
		[
			"data/ui/4k/base/features/mainmenu/logo_anno117paxromana_880x328_0.dds",
			"data/ui/2kimages/main/assets/logo/logo_anno117paxromana_880x328_0.dds",
		],
		_ => [],
	};
}
