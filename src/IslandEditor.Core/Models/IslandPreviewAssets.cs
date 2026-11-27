namespace IslandEditor.Core.Models;

/// <summary>
/// The map-image members an island bundle ships. Measured on shipped islands: every island carries
/// <c>mapimage</c>, <c>activemapimage</c> and <c>gamemapimage</c> as PNG and DDS
/// (docs/anno1800/ANNO1800-07-ISLAND-DOCUMENTS.md:114). These are the bundle's own member names, resolved against
/// the archive's file list by the loader — not a viewer choice.
///
/// <para>The former crop constants (<c>EmptyBackgroundLuma 18</c>, <c>MinimumCropMargin 4</c>,
/// <c>CropMarginDivisor 32</c>, <c>MaximumPreviewSize 4096</c>) had no shipped source; 4096 was a
/// cap on a game asset, which AGENTS.md forbids. They had no consumer and were removed
/// (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md:77). A crop, if one is ever needed, must be derived from the image's own
/// bounds, not from a typed luma/margin/size.</para>
/// </summary>
public static class IslandPreviewAssets
{
	public const string ActiveMapImagePng = "activemapimage.png";

	public const string GameMapImageDds = "gamemapimage_0.dds";

	public const string MapImageDds = "mapimage_0.dds";

	public const string MapImagePngPattern = "mapimage*.png";

	public static readonly string[] Preference = new string[4] { ActiveMapImagePng, GameMapImageDds, MapImageDds, MapImagePngPattern };

	public const string DdsExtractionPattern = "(?i)mapimage_0\\.dds$";

	public const string PngExtractionPattern = "(?i)activemapimage\\.png$";
}
