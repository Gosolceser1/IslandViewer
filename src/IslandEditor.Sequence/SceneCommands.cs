namespace IslandEditor.Sequence;

/// <summary>
/// <c>--scene-capture</c>, <c>--dump-settings</c> and <c>--dump-camera</c>: thin delegates whose
/// argument-count guard and token match stay in <c>Main</c> (guard style A), so these methods are
/// only reached with the required arguments and keep the original path normalisation.
/// </summary>
internal static class SceneCommands
{
	/// <summary>Runs <c>--scene-capture &lt;gameFolder&gt; &lt;islandName&gt; &lt;outPath&gt;</c>.</summary>
	internal static int Capture(string gameFolder, string islandName, string outPath)
	{
		return SceneCapture.Run(Path.GetFullPath(gameFolder), islandName, Path.GetFullPath(outPath));
	}

	/// <summary>Runs <c>--dump-settings &lt;gameFolder&gt;</c>.</summary>
	internal static int Settings(string gameFolder)
	{
		return SettingsDump.Settings(Path.GetFullPath(gameFolder));
	}

	/// <summary>Runs <c>--dump-camera &lt;gameFolder&gt;</c>.</summary>
	internal static int Camera(string gameFolder)
	{
		return SettingsDump.Camera(Path.GetFullPath(gameFolder));
	}
}
