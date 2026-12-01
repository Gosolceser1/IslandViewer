using IslandEditor.Core.Logging;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>F9 engine-layers view: trace totals ordered by layer, every failure listed with its caller.</summary>
public sealed class LogPanelLayersTests
{
	[Fact]
	public void LayersAreOrderedAndFailuresListed()
	{
		LogPanelInfo info = new("s", false, "", "", [], [], [], "",
			[
				new TraceLayerRow("Anno1800", "prop", "upload", "ok", 3, 10, 1),
				new TraceLayerRow("Anno1800", "data", "find", "MISS", 2, 0, 0),
				new TraceLayerRow("Anno1800", "texture", "resolve", "Split", 5, 0, 0),
			],
			[new TraceFailure("Anno1800", "data", "find", "MISS", "data/x/a.rdm", "PropModels.Load", "")]);
		List<string> text = LogPanelLayout.LayerLines(info, 200).Select(l => l.Text).ToList();
		int find = text.FindIndex(t => t.Contains("data/find"));
		int resolve = text.FindIndex(t => t.Contains("texture/resolve"));
		int upload = text.FindIndex(t => t.Contains("prop/upload"));
		Assert.True(find < resolve && resolve < upload);
		Assert.Contains(text, t => t.Contains("failed operations: 1"));
		Assert.Contains(text, t => t.Contains("data/x/a.rdm") && t.Contains("<- PropModels.Load"));
	}

	[Theory]
	[InlineData("MISS", true)]
	[InlineData("Fallback", true)]
	[InlineData("Split", false)]
	[InlineData("ok", false)]
	public void FailureResults(string result, bool failed) => Assert.Equal(failed, Log.IsTraceFailure(result));
}
