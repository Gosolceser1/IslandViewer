using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// Characterization tests for the archive-census classification. These pin the rule the audit uses
/// to decide whether a shipped family is read, deliberately not rendered, or unknown — the decision
/// that makes an unclassified format visible instead of silent.
/// </summary>
public class IslandFileAuditTests
{
	[Theory]
	[InlineData(".dds", "READ")]
	[InlineData(".prp", "READ")]
	[InlineData(".a7minfo", "READ")]
	public void A_family_with_a_reader_is_read(string extension, string expected)
	{
		Assert.Equal(expected, IslandFileAudit.Classify(extension).Status);
	}

	[Theory]
	[InlineData(".wem")]
	[InlineData(".fxo")]
	[InlineData(".brp")]
	[InlineData(".rdp")]
	[InlineData(".bin")]
	public void A_classified_non_render_family_is_not_unknown(string extension)
	{
		Assert.Equal("NOT RENDER", IslandFileAudit.Classify(extension).Status);
	}

	[Fact]
	public void An_unclassified_family_is_unknown_and_says_so()
	{
		(string status, string detail) = IslandFileAudit.Classify(".sp");

		Assert.Equal("UNKNOWN", status);
		Assert.Equal("", detail);
	}

	[Theory]
	[InlineData("data/ui/studio/generated/00029316-ca02-4c73-86cf-14b01ab03459")]
	[InlineData("data/config/defaultstamp/enbesa/default/marketplace")]
	[InlineData("data/script/lib/ctypes/macholib/fetch_macholib")]
	[InlineData("data/sound/stt/en-us/acoustics/mdef")]
	[InlineData("data/config/http/libs/d3/license")]
	public void A_suffixless_file_is_classified_by_its_directory(string sample)
	{
		Assert.Equal("NOT RENDER", IslandFileAudit.Classify("(none)", sample).Status);
	}

	[Fact]
	public void Each_suffixless_directory_keeps_its_own_reason()
	{
		// Grouping by extension alone let the first sample's reason speak for every directory.
		string ui = IslandFileAudit.Classify("(none)", "data/ui/studio/generated/x").Detail;
		string stamp = IslandFileAudit.Classify("(none)", "data/config/defaultstamp/x").Detail;
		string sound = IslandFileAudit.Classify("(none)", "data/sound/x").Detail;

		Assert.NotEqual(ui, stamp);
		Assert.NotEqual(ui, sound);
		Assert.NotEqual(stamp, sound);
	}

	[Fact]
	public void An_island_owns_the_files_in_its_folder()
	{
		HashSet<string> folders = new(StringComparer.OrdinalIgnoreCase)
		{
			"data/sessions/islands/pool/moderate/moderate_l_01",
		};

		Assert.Equal(
			"data/sessions/islands/pool/moderate/moderate_l_01",
			IslandFileAudit.IslandOwner("data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7minfo", folders));
	}

	[Fact]
	public void A_container_member_belongs_to_the_container_island()
	{
		HashSet<string> folders = new(StringComparer.OrdinalIgnoreCase)
		{
			"data/sessions/islands/pool/moderate/moderate_l_01",
		};

		Assert.Equal(
			"data/sessions/islands/pool/moderate/moderate_l_01",
			IslandFileAudit.IslandOwner("data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m|rd3d.data", folders));
	}

	[Fact]
	public void A_file_above_an_island_folder_has_no_owner()
	{
		HashSet<string> folders = new(StringComparer.OrdinalIgnoreCase)
		{
			"data/sessions/islands/pool/moderate/moderate_l_01",
		};

		Assert.Null(IslandFileAudit.IslandOwner("data/sessions/islands/pool/moderate/index.txt", folders));
	}

	[Fact]
	public void A_folder_name_that_is_a_prefix_of_another_does_not_match()
	{
		HashSet<string> folders = new(StringComparer.OrdinalIgnoreCase)
		{
			"data/sessions/islands/pool/moderate/moderate_l_0",
		};

		Assert.Null(IslandFileAudit.IslandOwner("data/sessions/islands/pool/moderate/moderate_l_01/x.a7m", folders));
	}

	[Fact]
	public void A_path_without_a_directory_has_no_owner()
	{
		Assert.Null(IslandFileAudit.IslandOwner("moderate_l_01.a7m", new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
	}

	[Fact]
	public void A_suffixless_file_in_an_unlisted_directory_stays_unknown()
	{
		// The fallback is the point: a new layout must print a gap, never inherit a guess.
		Assert.Equal("UNKNOWN", IslandFileAudit.Classify("(none)", "data/newlayout/asset").Status);
	}

	[Fact]
	public void Classification_ignores_extension_case()
	{
		Assert.Equal(IslandFileAudit.Classify(".dds").Status, IslandFileAudit.Classify(".DDS").Status);
	}

	[Fact]
	public void The_documented_unknown_is_accepted_at_its_path_and_length()
	{
		Assert.True(IslandFileAudit.IsKnownUnknown("data/config/game/2052503.sp", 409));
	}

	[Fact]
	public void A_changed_or_additional_unknown_still_fails()
	{
		// Same path, different bytes: the file was replaced.
		Assert.False(IslandFileAudit.IsKnownUnknown("data/config/game/2052503.sp", 410));
		// Same length, different path: a second file of the same extension.
		Assert.False(IslandFileAudit.IsKnownUnknown("data/config/game/2052504.sp", 409));
		Assert.False(IslandFileAudit.IsKnownUnknown(null, 409));
	}
}
