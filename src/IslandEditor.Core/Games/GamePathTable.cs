using System;
using System.Collections.Generic;

namespace IslandEditor.Core.Games;

public sealed record GamePathTable(string DataFolder, string? SharedFolder, string BaseContentFolder, string AssetsFile, string AssetTemplatesFile, string AssetPropertiesFile, string EngineConfigFolder, string MaterialSetsFolder, string AmbientLocalFolder, string? AmbientGlobalFolder, string EngineSettingsFile, string? EngineGlobalsFile, string PropSetsFile, string CameraFile, string GraphicsFolder, string TerrainMaterialsFolder, string SkyCubeFolder, string ColorGradingFolder, GameEngineTextureSet EngineTextures, string? ModdedIslandPoolFolder, string PostEffectsFile, string ColorGradingPattern = "[^/]*\\.png", string? PostEffectsPattern = null)
{
	public string GamePathPrefix => DataFolder + "/";

	public string? SharedPathPrefix
	{
		get
		{
			string sharedFolder = SharedFolder;
			return (sharedFolder != null && sharedFolder.Length > 0) ? (sharedFolder + "/") : null;
		}
	}

	private string BaseContentPrefix => (BaseContentFolder.Length == 0) ? "" : (BaseContentFolder + "/");

	public string GamePath(string contentRelative)
	{
		return ArchivePath(DataRelative(contentRelative));
	}

	public string DataRelative(string contentRelative)
	{
		return BaseContentPrefix + contentRelative.Replace('\\', '/').TrimStart('/');
	}

	public string ArchivePath(string dataRelative)
	{
		return GamePathPrefix + dataRelative.Replace('\\', '/').TrimStart('/');
	}

	public bool IsGamePath(string path)
	{
		return path.StartsWith(GamePathPrefix, StringComparison.OrdinalIgnoreCase);
	}

	public bool IsSharedPath(string path)
	{
		string sharedPathPrefix = SharedPathPrefix;
		return sharedPathPrefix != null && path.StartsWith(sharedPathPrefix, StringComparison.OrdinalIgnoreCase);
	}

	public bool IsContentPath(string path)
	{
		return IsGamePath(path) || IsSharedPath(path);
	}

	public IReadOnlyList<string> ArchiveAlternatives(string path)
	{
		string text = path.Trim().Replace('\\', '/');
		if (IsGamePath(text))
		{
			string text2 = text.Substring(GamePathPrefix.Length);
			string sharedPathPrefix = SharedPathPrefix;
			IReadOnlyList<string> result;
			if (sharedPathPrefix == null)
			{
				IReadOnlyList<string> readOnlyList = new ReadOnlySingleElementList<string>(text);
				result = readOnlyList;
			}
			else
			{
				IReadOnlyList<string> readOnlyList = new ReadOnlyArray<string>(new string[2]
				{
					text,
					sharedPathPrefix + text2
				});
				result = readOnlyList;
			}
			return result;
		}
		if (IsSharedPath(text))
		{
			string text3 = text.Substring(SharedPathPrefix.Length);
			return new ReadOnlyArray<string>(new string[2]
			{
				text,
				GamePathPrefix + text3
			});
		}
		return Array.Empty<string>();
	}

	public string ContentRelative(string gamePath)
	{
		if (!IsGamePath(gamePath))
		{
			return gamePath;
		}
		string text = gamePath.Substring(GamePathPrefix.Length);
		return (BaseContentPrefix.Length > 0 && text.StartsWith(BaseContentPrefix, StringComparison.OrdinalIgnoreCase)) ? text.Substring(BaseContentPrefix.Length) : text;
	}

	public string AmbientLocalFile(string ambientName)
	{
		return AmbientLocalFolder + "/" + ambientName + ".xml";
	}

	public string? AmbientGlobalFile(string globalName)
	{
		return (AmbientGlobalFolder == null) ? null : (AmbientGlobalFolder + "/" + globalName + ".xml");
	}

	public string MaterialSetFile(string fileName)
	{
		// Most islands store a complete path here; only a bare file name needs the folder prefix.
		return fileName.Contains('/') || fileName.Contains('\\') ? fileName : MaterialSetsFolder + "/" + fileName;
	}
}
