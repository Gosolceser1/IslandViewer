using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// A MODEL's <c>&lt;Animations&gt;</c> list must reach the model record: the engine may play any of those
/// clips on it (serializer <c>0x141c8ba80</c>: <c>FileName</c>, <c>LoopCount</c>, <c>Scale</c>), and the
/// viewer used to drop the list entirely. A field the document omits stays null, never the reference
/// tool's default.
/// </summary>
public sealed class ObjectConfigAnimationTests
{
	private const string Model = """
		<Config><ConfigType>MAIN</ConfigType>
		<Models><Config><ConfigType>MODEL</ConfigType>
		<FileName>data/a/rdm/worker_lod0.rdm</FileName>
		<Animations>
		<Config><ConfigType>ANIMATION</ConfigType>
		<FileName>data/a/anim/walk_01.rdm</FileName>
		<LoopCount>2</LoopCount>
		<Scale>1.500000</Scale>
		</Config>
		<Config><ConfigType>ANIMATION</ConfigType>
		<FileName>data/a/anim/idle_01.rdm</FileName>
		</Config>
		</Animations>
		</Config></Models>
		</Config>
		""";

	[Fact]
	public void ModelCarriesItsAnimationList()
	{
		ObjectConfig? config = ObjectConfig.Read(Model, "data/a/worker.cfg", out string error);
		Assert.True(config != null, error);
		ObjectModel model = Assert.Single(config!.Models);
		Assert.Equal(2, model.Animations.Count);
		Assert.Equal("data/a/anim/walk_01.rdm", model.Animations[0].FileName);
		Assert.Equal(2, model.Animations[0].LoopCount);
		Assert.Equal(1.5f, model.Animations[0].Scale);
		Assert.Equal("data/a/anim/idle_01.rdm", model.Animations[1].FileName);
		Assert.Null(model.Animations[1].LoopCount);
		Assert.Null(model.Animations[1].Scale);
	}

	[Fact]
	public void AModelWithoutAnimationsCarriesAnEmptyList()
	{
		const string plain = """
			<Config><ConfigType>MAIN</ConfigType>
			<Models><Config><ConfigType>MODEL</ConfigType>
			<FileName>data/a/rdm/barrel_lod0.rdm</FileName>
			</Config></Models>
			</Config>
			""";
		ObjectConfig? config = ObjectConfig.Read(plain, "data/a/barrel.cfg", out string error);
		Assert.True(config != null, error);
		Assert.Empty(Assert.Single(config!.Models).Animations);
	}
}
