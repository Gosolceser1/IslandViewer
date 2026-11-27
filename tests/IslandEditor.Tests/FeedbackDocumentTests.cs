using System.Text;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// Anno 1800 feedback file (<c>.fc</c>) in the shipped shape (colony02_fb_11_goat_random.fc): a DummyRoot group with
/// dummies, one FeedbackConfig whose GuidVariationList is a CDATA payload of (GUID, variation) pairs, FeedbackLoops
/// k/v pairs, and a SequenceDefinitions entry with Loop0 and Loop1 (a BranchList inside Loop1).
/// </summary>
public class FeedbackDocumentTests
{
	private static byte[] Payload(params int[] values)
	{
		byte[] body = values.SelectMany(BitConverter.GetBytes).ToArray();
		return [.. Encoding.ASCII.GetBytes("CDATA["), .. BitConverter.GetBytes(body.Length), .. body, (byte)']'];
	}

	private static byte[] Document()
	{
		List<byte> bytes = [];
		void Text(string text) => bytes.AddRange(Encoding.ASCII.GetBytes(text));
		Text("<DummyRoot><hasValue>1</hasValue><Name></Name><Groups><i><hasValue>1</hasValue><Name>walking_unit</Name><Groups></Groups><Dummies>");
		Text("<i><hasValue>1</hasValue><Name>walking_unit_0</Name><Position><x>1.5</x><y>0</y><z>-2</z></Position><Orientation><w>0.707107</w><x>0</x><y>0.707107</y><z>0</z></Orientation><Id>2</Id><HeightAdaptationMode>0</HeightAdaptationMode></i>");
		Text("</Dummies><Id>1</Id></i></Groups><Dummies></Dummies><Id>10</Id></DummyRoot><IdCounter>17</IdCounter><SplineData></SplineData>");
		Text("<FeedbackDefinition><FeedbackConfigs><i><hasValue>1</hasValue><AssetVariationList><GuidVariationList>");
		bytes.AddRange(Payload(118194, 0, 118194, -1));
		Text("</GuidVariationList></AssetVariationList><MainObject>0</MainObject><FeedbackLoops><k>0</k><v>0</v><k>1</k><v>1</v></FeedbackLoops>");
		Text("<SequenceDefinitions><i><hasValue>1</hasValue>");
		Text("<Loop0><hasValue>1</hasValue><DefaultState><DummyName>walking_unit_0</DummyName><DummyId>2</DummyId><SequenceID>1000</SequenceID><Visible>0</Visible><FadeVisibility>0</FadeVisibility><ResetToDefaultEveryLoop>1</ResetToDefaultEveryLoop></DefaultState>");
		Text("<ElementContainer><Elements><i><hasValue>1</hasValue><elementType>6</elementType><ShowObject>1</ShowObject><FadingMode>2</FadingMode><TimeOffset>30</TimeOffset></i></Elements></ElementContainer></Loop0>");
		Text("<Loop1><hasValue>1</hasValue><DefaultState><DummyName>walking_unit_0</DummyName><DummyId>2</DummyId><SequenceID>1000</SequenceID><Visible>0</Visible></DefaultState>");
		Text("<ElementContainer><Elements><i><hasValue>1</hasValue><elementType>3</elementType><BranchList><i><pair1>50</pair1><pair2><hasValue>1</hasValue><Elements>");
		Text("<i><hasValue>1</hasValue><elementType>12</elementType><m_SequenceIds>");
		bytes.AddRange(Payload(1000, 1001));
		Text("</m_SequenceIds></i></Elements></pair2></i></BranchList></i></Elements></ElementContainer></Loop1>");
		Text("</i></SequenceDefinitions><ActorCount>1</ActorCount><MaxActorCount>1</MaxActorCount><CreateChance>100</CreateChance><IgnoreRootObjectXZRotation>1</IgnoreRootObjectXZRotation></i></FeedbackConfigs>");
		Text("<ValidSequenceIDs>");
		bytes.AddRange(Payload(0, 1));
		Text("</ValidSequenceIDs></FeedbackDefinition>");
		return [.. bytes];
	}

	[Fact]
	public void PathRuleSwapsCfgOrPrpForFc()
	{
		Assert.Equal("data/a/b/goat.fc", FeedbackDocument.PathFor(@"Data\A\B\Goat.cfg"));
		Assert.Equal("data/a/b/goat.fc", FeedbackDocument.PathFor("data/a/b/goat.prp"));
		Assert.Null(FeedbackDocument.PathFor("data/a/b/goat.rdm"));
	}

	[Fact]
	public void ReadsDummiesActorsLoopsAndElements()
	{
		FeedbackDocument document = FeedbackDocument.Read("goat.fc", Document());
		Assert.Null(document.Error);
		FeedbackDummy dummy = Assert.Single(document.Dummies);
		Assert.Equal(2, dummy.Id);
		Assert.Equal("walking_unit", dummy.Group);
		Assert.Equal(1.5f, dummy.Position.X);
		Assert.Equal(-2f, dummy.Position.Z);
		Assert.Equal(0.707107f, dummy.Orientation.Y, 5);

		FeedbackConfig config = Assert.Single(document.Configs);
		Assert.Equal([new FeedbackActorChoice(118194, 0), new FeedbackActorChoice(118194, -1)], config.Actors);
		Assert.Equal([new KeyValuePair<int, int>(0, 0), new KeyValuePair<int, int>(1, 1)], config.FeedbackLoops);
		Assert.True(config.IgnoreRootObjectXZRotation);
		Assert.Equal(100, config.CreateChance);

		FeedbackSequenceDefinition definition = Assert.Single(config.SequenceDefinitions);
		Assert.Equal(3, definition.Loops.Count);
		Assert.NotNull(definition.Loops[0]);
		Assert.NotNull(definition.Loops[1]);
		Assert.Null(definition.Loops[2]);
		Assert.Equal(2, definition.Loops[0]!.DefaultState.DummyId);
		Assert.Equal(1000, definition.Loops[0]!.DefaultState.SequenceId);
		Assert.False(definition.Loops[0]!.DefaultState.Visible);
		Assert.True(definition.Loops[0]!.DefaultState.ResetToDefaultEveryLoop);
		FeedbackElement show = Assert.Single(definition.Loops[0]!.Elements);
		Assert.Equal(6, show.Type);
		Assert.Equal("1", show.Fields["ShowObject"]);
		FeedbackElement branch = Assert.Single(definition.Loops[1]!.Elements);
		Assert.Equal(3, branch.Type);
		FeedbackElement nested = Assert.Single(branch.Branches);
		Assert.Equal("1000 1001", nested.Fields["m_SequenceIds"]);
		Assert.Equal([0, 1], document.ValidSequenceIds);
	}
}
