using System;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Games;

public sealed class GameFeatureNotSupportedException(GameProfile profile, GameFeature feature) : NotSupportedException(TextCatalog.F($"{profile.DisplayName} : {Describe(feature)} n’est pas encore pris en charge."))
{
	public GameId Game { get; } = profile.Id;

	public GameFeature Feature { get; } = feature;

	public static string Describe(GameFeature feature)
	{
		if (1 == 0)
		{
		}
		string result = feature switch
		{
			GameFeature.ArchiveSet => TextCatalog.T("reading the game's archives"), 
			GameFeature.Paths => TextCatalog.T("the location of the game's files"), 
			GameFeature.IslandFormats => TextCatalog.T("writing islands (FileDB encoding and A7M archive)"), 
			GameFeature.MaterialMapStorage => TextCatalog.T("the material map"), 
			GameFeature.TerrainConstants => TextCatalog.T("the terrain engine constants"), 
			GameFeature.Renderer => TextCatalog.T("rendering"), 
			GameFeature.ModPackaging => TextCatalog.T("exporting as a mod"), 
			GameFeature.Rd3dBlockMaps => TextCatalog.T("the rd3d's block-compressed maps"), 
			GameFeature.ObjectShaders => TextCatalog.T("the model shaders"), 
			_ => throw new ArgumentOutOfRangeException(nameof(feature), feature, null), 
		};
		if (1 == 0)
		{
		}
		return result;
	}
}
