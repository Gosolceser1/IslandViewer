using IslandEditor.Viewer;

using IslandEditor.Core.Logging;

namespace IslandEditor.Tests;

/// <summary>DebugLog line classification: kind from the leading keyword, level from kind, module/source from prefix.</summary>
public class DebugLogClassificationTests
{
	[Theory]
	[InlineData("RenderOmission  water: x", LogKind.Omission)]
	[InlineData("NOT FOUND  tint pages", LogKind.NotFound)]
	[InlineData("PASS all", LogKind.Ok)]
	[InlineData("terrain build OK", LogKind.Ok)]
	[InlineData("placement .cfg material: 0 cModelDiffTex NOT FOUND", LogKind.Info)]
	[InlineData("renderomission lower case", LogKind.Info)]
	[InlineData("plain line", LogKind.Info)]
	public void Kind_comes_from_the_leading_keyword(string line, LogKind expected)
	{
		Assert.Equal(expected, DebugLog.ClassifyText(line));
	}

	[Theory]
	[InlineData(LogKind.Error, LogLevel.Error)]
	[InlineData(LogKind.NotFound, LogLevel.Error)]
	[InlineData(LogKind.Omission, LogLevel.Warning)]
	[InlineData(LogKind.Ok, LogLevel.Notice)]
	[InlineData(LogKind.Info, LogLevel.Notice)]
	public void Level_follows_kind(LogKind kind, LogLevel expected)
	{
		Assert.Equal(expected, DebugLog.LevelForKind(kind));
	}

	[Theory]
	[InlineData("RenderOmission  x", LogModule.Rd3d, "CIslandViewer::Render")]
	[InlineData("NOT FOUND  x", LogModule.Rdsdk, "CIslandViewer::Load")]
	[InlineData("Terrain built", LogModule.Rd3d, "CIslandViewer::Load")]
	[InlineData("controls F3", LogModule.Rdsdk, "CIslandViewer::Input")]
	[InlineData("DX12 device", LogModule.Rd3d, "CIslandViewer::CreateDevice")]
	[InlineData("zzz unattributed", LogModule.Rd3d, "CIslandViewer::Render")]
	public void Module_and_source_come_from_the_prefix_and_text_is_verbatim(string line, LogModule module, string source)
	{
		(LogModule m, string s, string t) = DebugLog.AttributeText(line);
		Assert.Equal(module, m);
		Assert.Equal(source, s);
		Assert.Equal(line, t);
	}

	[Theory]
	[InlineData(LogLevel.Notice, "   NOTICE")]
	[InlineData(LogLevel.Error, "    ERROR")]
	[InlineData(LogLevel.Emergency, "EMERGENCY")]
	public void Level_names_are_right_aligned_in_nine(LogLevel level, string expected)
	{
		Assert.Equal(expected, DebugLog.LevelName(level));
	}

	[Theory]
	[InlineData("BBDocument loaded", true)]
	[InlineData("BB Document x", true)]
	[InlineData("terrain BBDocument", false)]
	public void Noise_is_the_FileDB_prefix_only(string line, bool expected)
	{
		Assert.Equal(expected, DebugLog.IsNoise(line));
	}
}
