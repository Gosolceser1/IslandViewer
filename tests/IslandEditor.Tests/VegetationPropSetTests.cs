using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// <c>prop_sets.xml</c> membership is a set name, not a substring of the document: the old
/// <c>text.Contains(name)</c> matched a GroundType, a <c>.prp</c> path, or a prefix of another set.
/// </summary>
public class VegetationPropSetTests
{
	private const string Document = """
<PropSet>
	<Name>Colony</>
	<Large>
		<Prop>
			<FileName>data\graphics\props\grass\grass_moderate_02.prp</>
			<GroundType>Grass</>
		</>
	</Large>
</>
<PropSet>
	<Name>Colony02</>
</>
""";

	[Fact]
	public void An_exact_set_name_is_listed()
	{
		Assert.True(IslandSceneLoader.PropSetLists(Document, "Colony"));
	}

	[Fact]
	public void A_later_set_is_listed()
	{
		Assert.True(IslandSceneLoader.PropSetLists(Document, "Colony02"));
	}

	[Fact]
	public void A_prefix_of_a_set_name_is_not_listed()
	{
		Assert.False(IslandSceneLoader.PropSetLists(Document, "Colon"));
	}

	[Fact]
	public void A_ground_type_or_file_name_is_not_a_set()
	{
		Assert.False(IslandSceneLoader.PropSetLists(Document, "Grass"));
		Assert.False(IslandSceneLoader.PropSetLists(Document, "grass_moderate_02.prp"));
	}
}
