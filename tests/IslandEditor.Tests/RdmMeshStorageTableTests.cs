using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The engine's descriptor size table, <c>DAT_1454DAF50</c> = <c>[1,1,2,2,4,4,2,4,8,4]</c> for
/// storage ids 0..9 (ENGINE-STREAMING.md §4.5, READER-AUDIT.md:63). The viewer used to implement
/// only ids 3/5/6/7, which made a mesh using any other id unreadable.
/// </summary>
public class RdmMeshStorageTableTests
{
	[Theory]
	[InlineData(0u, 1)]
	[InlineData(1u, 1)]
	[InlineData(2u, 2)]
	[InlineData(3u, 2)]
	[InlineData(4u, 4)]
	[InlineData(5u, 4)]
	[InlineData(6u, 2)]
	[InlineData(7u, 4)]
	[InlineData(8u, 8)]
	[InlineData(9u, 4)]
	public void ComponentBytesMatchesTheEngineTable(uint storage, int expected)
	{
		Assert.Equal(expected, RdmMesh.ComponentBytes(storage));
	}

	[Fact]
	public void IdsAboveTheTableAreStillUnknown()
	{
		Assert.Equal(0, RdmMesh.ComponentBytes(10));
		Assert.Equal(0, RdmMesh.ComponentBytes(99));
	}
}
