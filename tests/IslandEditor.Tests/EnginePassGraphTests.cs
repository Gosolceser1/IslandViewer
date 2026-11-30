using IslandEditor.Viewer;

namespace IslandEditor.Tests;

public sealed class EnginePassGraphTests
{
	[Fact]
	public void ContextsCoverAllPassesExactlyOnce()
	{
		int[] all = EnginePassGraph.Contexts.SelectMany(context => context.PassIds).Order().ToArray();
		Assert.Equal(EnginePassGraph.PassIds.Order(), all);
		Assert.Equal(15, all.Length);
	}

	[Fact]
	public void MainThreadAndWorkerOrdersMatchTheRecoveredEngine()
	{
		Assert.Equal([0xa, 0x8, 0x9, 0x1], EnginePassGraph.MainThreadOrder);
		Assert.Empty(EnginePassGraph.Contexts[1].PassIds);
		Assert.Equal([0x2], EnginePassGraph.Contexts[2].PassIds);
		Assert.Equal([0xe, 0x12, 0x10, 0x3], EnginePassGraph.Contexts[3].PassIds);
		Assert.Equal([0xd, 0xb], EnginePassGraph.Contexts[4].PassIds);
		Assert.Equal([0x4, 0x5, 0x6, 0x7], EnginePassGraph.Contexts[5].PassIds);
	}
}
