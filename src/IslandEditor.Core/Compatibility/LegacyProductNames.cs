namespace IslandEditor.Core.Compatibility;

public static class LegacyProductNames
{
	public const string SettingsFolder = "Anno1800IslandTool";

	public const string GpuCacheFolder = "Anno1800IslandTool";

	public const string ArchiveMetadataFolder = "_anno1800islandtool";

	public const string FrameRecordFormat = "anno1800-island-editor/frame-record";

	public const string EnvironmentVariablePrefix = "ANNO1800_ISLAND_TOOL_";

	public const string MineObjectGroupPrefix = "IslandToolMine_";

	public static string ArchivePath(string name)
	{
		return "_anno1800islandtool/" + name;
	}

	public static string EnvironmentVariable(string name)
	{
		return "ANNO1800_ISLAND_TOOL_" + name;
	}
}
