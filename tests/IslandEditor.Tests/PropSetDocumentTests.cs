using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// <c>prop_sets.xml</c> is read with the engine's own element order: <c>CPropSet::Load</c>
/// 0x141e03c50 binds the three sections <c>Large</c>/<c>Medium</c>/<c>Small</c> (name table
/// 0x1451fa138), the section reader 0x141e03a00 reads <c>Radius</c>, <c>ThresholdMin</c>,
/// <c>ThresholdMax</c>, <c>VegetateThresholdMin</c>, <c>VegetateThresholdMax</c> and every
/// <c>Prop</c> child, and the prop reader 0x141e03950 reads <c>FileName</c>, <c>GroundType</c>,
/// <c>Probability</c>, <c>MinScaleFactor</c>, <c>MaxScaleFactor</c>,
/// <c>AdaptTerrainHeight</c> and <c>Vegetate</c>.
///
/// <para>The tests pin three behaviours the engine's property calls have and a naive reader would
/// lose: a section or field the document does not carry stays <c>null</c> rather than becoming a
/// plausible <c>0</c>/<c>1</c>; a <c>&lt;Prop&gt;</c> belongs to the section it is written in; and
/// the set's membership test stays an exact name, not a substring.</para>
/// </summary>
public class PropSetDocumentTests
{
	private const string Document = """
<PropSets>
	<GroundTypes>
		<GroundType>
			<Name>All</>
		</>
		<GroundType>
			<Name>Grass</>
		</>
		<GroundType>
			<Name>Bushes</>
		</>
	</>
	<PropSet>
		<Name>Moderate</>
		<Large>
			<Radius>0.7</>
			<ThresholdMin>100</>
			<ThresholdMax>250</>
			<Prop>
				<FileName>data\graphics\props\terrain_props\vegetation\grass\grass_moderate_01.prp</>
				<GroundType>Grass</>
				<Probability>50</>
				<MinScaleFactor>0.6</>
				<MaxScaleFactor>0.8</>
				<AdaptTerrainHeight>1</>
			</>
			<Prop>
				<FileName>data\graphics\props\terrain_props\vegetation\bushes\bush_moderate_01_medium.prp</>
				<GroundType>Bushes</>
				<Probability>100</>
				<Vegetate>1</>
			</>
		</>
		<Medium>
			<Radius>1</>
			<ThresholdMin>50</>
			<ThresholdMax>70</>
			<VegetateThresholdMin>0.1</>
			<VegetateThresholdMax>0.2</>
			<Prop>
				<FileName>data\graphics\props\terrain_props\vegetation\grass\grass_moderate_02.prp</>
				<GroundType>Grass</>
				<Probability>50</>
			</>
		</>
		<Prop>
			<FileName>data\outside\any\section.prp</>
			<GroundType>Grass</>
		</>
	</>
	<PropSet>
		<Name>Colony</>
		<Small>
			<Prop>
				<FileName>data\graphics\props\terrain_props\vegetation\grass\grass_jungle_04.prp</>
			</>
		</>
	</>
	<PropSet>
		<Name>Colony02</>
		<Large>
			<Prop>
				<FileName>data\graphics\props\terrain_props\vegetation\grass\grass_dry_06.prp</>
			</>
		</>
	</PropSet>
</PropSets>
""";

	private static PropSetDocument Set(string name = "Moderate")
	{
		PropSetDocument? set = PropSetDocument.Parse(Document, name);
		Assert.NotNull(set);
		return set!;
	}

	[Fact]
	public void Sections_are_read_in_the_engine_order()
	{
		Assert.Equal(new[] { "Large", "Medium" }, Set().Sections.Select(section => section.Name));
		Assert.Equal(new[] { "Large", "Medium", "Small" }, PropSetDocument.SectionNames);
	}

	[Fact]
	public void A_section_reads_its_five_float_fields()
	{
		PropSetSection large = Set().Sections[0];
		Assert.Equal(0.7f, large.Radius);
		Assert.Equal(100f, large.ThresholdMin);
		Assert.Equal(250f, large.ThresholdMax);
		// The section does not declare the vegetate pair; that is null, not 0.
		Assert.Null(large.VegetateThresholdMin);
		Assert.Null(large.VegetateThresholdMax);
		PropSetSection medium = Set().Sections[1];
		Assert.Equal(0.1f, medium.VegetateThresholdMin);
		Assert.Equal(0.2f, medium.VegetateThresholdMax);
	}

	[Fact]
	public void A_prop_reads_every_field_and_keeps_absent_ones_null()
	{
		PropSetProp grass = Set().Sections[0].Props[0];
		Assert.Equal(@"data\graphics\props\terrain_props\vegetation\grass\grass_moderate_01.prp", grass.FileName);
		Assert.Equal("Grass", grass.GroundType);
		Assert.Equal(50f, grass.Probability);
		Assert.Equal(0.6f, grass.MinScaleFactor);
		Assert.Equal(0.8f, grass.MaxScaleFactor);
		Assert.True(grass.AdaptTerrainHeight);
		Assert.False(grass.Vegetate);

		// The bush declares no scale at all: the engine's reader would take its default, so the
		// missing value must stay visible instead of turning into 1x.
		PropSetProp bush = Set().Sections[0].Props[1];
		Assert.Null(bush.MinScaleFactor);
		Assert.Null(bush.MaxScaleFactor);
		Assert.True(bush.Vegetate);
		Assert.False(bush.AdaptTerrainHeight);
	}

	[Fact]
	public void A_prop_outside_a_section_is_not_part_of_any_section()
	{
		// <Prop> written directly under <PropSet> is not read by CPropSet::Load, which asks each of
		// its three named sections for its children.
		Assert.DoesNotContain(
			Set().Sections.SelectMany(section => section.Props),
			prop => prop.FileName == @"data\outside\any\section.prp");
	}

	[Fact]
	public void Ground_types_are_the_documents_own_list_in_document_order()
	{
		Assert.Equal(new[] { "All", "Grass", "Bushes" }, PropSetDocument.ReadGroundTypes(Document));
		Assert.Equal(new[] { "All", "Grass", "Bushes" }, Set().GroundTypes);
	}

	[Fact]
	public void The_prop_count_and_file_names_are_reported()
	{
		PropSetDocument set = Set();
		Assert.Equal(3, set.PropCount);
		Assert.All(set.Sections.SelectMany(section => section.Props), prop => Assert.False(string.IsNullOrEmpty(prop.FileName)));
	}

	[Fact]
	public void An_unknown_set_is_null_and_a_prefix_is_not_a_set()
	{
		Assert.Null(PropSetDocument.Parse(Document, "Colon"));
		Assert.Null(PropSetDocument.Parse(Document, "Grass"));
		Assert.NotNull(PropSetDocument.Parse(Document, "Colony"));
		Assert.NotNull(PropSetDocument.Parse(Document, "Colony02"));
	}

	[Fact]
	public void Membership_and_the_parsed_set_agree()
	{
		// Two readers of the same document must not disagree about what a set is.
		foreach (string name in new[] { "Moderate", "Colony", "Colony02" })
		{
			Assert.True(IslandSceneLoader.PropSetLists(Document, name));
			Assert.NotNull(PropSetDocument.Parse(Document, name));
		}
		foreach (string name in new[] { "Colon", "Grass", "grass_moderate_01.prp", "default" })
		{
			Assert.False(IslandSceneLoader.PropSetLists(Document, name));
			Assert.Null(PropSetDocument.Parse(Document, name));
		}
	}

	[Fact]
	public void A_value_that_is_not_a_number_is_reported_as_absent_not_zero()
	{
		const string broken = """
<PropSets><PropSet><Name>X</><Large><Radius>wide</><ThresholdMin>1</>
<Prop><FileName>a.prp</><MinScaleFactor>0.5</></></></></PropSets>
""";
		PropSetDocument? set = PropSetDocument.Parse(broken, "X");
		Assert.NotNull(set);
		Assert.Null(set!.Sections[0].Radius);
		Assert.Equal(1f, set.Sections[0].ThresholdMin);
		Assert.Null(set.Sections[0].Props[0].MaxScaleFactor);
	}

	[Fact]
	public void A_document_without_a_propsets_root_parses_to_nothing()
	{
		Assert.Null(PropSetDocument.Parse("<PropSet><Name>X</></>", "X"));
		Assert.Empty(PropSetDocument.ReadGroundTypes(""));
	}

	/// <summary>
	/// The shipped document, read through the same reader. Every one of its sets must resolve with a
	/// section and at least one prop, and the ground types must be the ones <c>prop_sets.xml</c>
	/// declares — a wrong element order or a lost <c>&lt;Prop&gt;</c> shows up here.
	/// </summary>
	[Fact]
	public void The_shipped_prop_sets_resolve()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno1800);
		if (folder == null || !GameInstall.TryDetect(folder, out GameInstall? detected, out _))
		{
			Assert.Fail(
				"this test reads the shipped prop_sets.xml; set ANNO1800_DIR to an Anno 1800 install " +
				"(a skip would report a pass without having checked the data)");
			return;
		}
		GameInstall install = detected;
		GameProfile profile = install.Profile;
		using GameFileDatabase database = GameFileDatabase.Open(install.ArchiveFolder);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GamePathTable paths = profile.Paths;
		string path = paths.GamePath(paths.PropSetsFile);
		Assert.True(index.TryFind(path, out RdaFileSystemEntry entry), path + " is not in the index");
		string text = Encoding.UTF8.GetString(reader.Read(entry));

		string[] sets = new[] { "Default", "Moderate", "Colony", "Arctic", "Colony02", "DLC10_Scenario02", "None" };
		IReadOnlyList<string> groundTypes = PropSetDocument.ReadGroundTypes(text);
		Assert.Contains("Grass", groundTypes);
		Assert.Contains("Bushes", groundTypes);
		// <PropSet><Name>None</> ships the three empty sections: an island that selects it scatters
		// nothing, so it must resolve with no props rather than fall through to "not listed".
		PropSetDocument none = PropSetDocument.Parse(text, "None")!;
		Assert.Equal(0, none.PropCount);
		foreach (string name in sets.Where(name => name != "None"))
		{
			PropSetDocument? set = PropSetDocument.Parse(text, name);
			Assert.True(set != null, $"{name} did not resolve");
			// A shipped set may declare a section and ship no <Prop> in it (the section carries the
			// radius and threshold band; the props are optional), so the requirement is one populated
			// section and a file name on every prop that does exist.
			Assert.Contains(set!.Sections, section => section.Props.Count > 0);
			Assert.All(
				set.Sections.SelectMany(section => section.Props),
				prop => Assert.False(string.IsNullOrEmpty(prop.FileName), $"{name} has a <Prop> without <FileName>"));
		}

		PropSetDocument moderate = PropSetDocument.Parse(text, "Moderate")!;
		Assert.Equal(3, moderate.Sections.Count);
		PropSetSection large = moderate.Sections[0];
		Assert.Equal("Large", large.Name);
		Assert.Equal(0.7f, large.Radius);
		Assert.Equal(100f, large.ThresholdMin);
		Assert.Equal(250f, large.ThresholdMax);
		// The Large section ships seven <Prop> entries (four grasses, two bushes and bush_moderate_01_medium twice).
		Assert.Equal(7, large.Props.Count);
		Assert.Contains(large.Props, prop => prop.GroundType == "Grass" && prop.FileName!.EndsWith("grass_moderate_01.prp", StringComparison.Ordinal));
		Assert.All(large.Props, prop => Assert.True(prop.Probability.HasValue, "every Moderate/Large prop declares <Probability>"));
		Assert.Equal(
			large.Props.Count,
			large.Props.Count(prop => prop.AdaptTerrainHeight));
		// A prop may ship several entries in its own .prp; nothing in the set names a palette index.
		Assert.DoesNotContain(
			large.Props,
			prop => string.IsNullOrEmpty(prop.GroundType));
	}
}
