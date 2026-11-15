using IslandEditor.Core.Terrain;

namespace IslandEditor.Sequence;

/// <summary>
/// The CPU-side scene description the viewer consumes: the island header, the packed terrain
/// material map, the tint/height/mesh page sets, the prop grid, the resolved material set with its
/// texture mip chains, and the ambient/vegetation selections. It holds descriptors and resolved
/// documents only; it contains no GPU resource, no render pass and no DX12 type.
/// </summary>
public sealed record IslandScene(
	string BundlePath,
	string Name,
	string PageFolder,
	IslandSceneHeader Header,
	TerrainMaterialMap MaterialMap,
	IslandTintPageSet TintPages,
	IslandPageSet HeightPages,
	IslandPageSet MeshPages,
	IReadOnlyList<string> PropFiles,
	IReadOnlyList<IslandPropInstance> PropInstances,
	IslandMaterialSet MaterialSet,
	IslandAmbient Ambient,
	IslandVegetationPropSet Vegetation,
	GameDataTree GameData,
	IReadOnlyList<string> PropResources,
	IReadOnlyList<string> PropUnresolved,
	IslandMapImages? MapImages = null,
	IslandWater? Water = null);

/// <summary>
/// The island's map-image files, the ones that are neither terrain pages nor prop data:
/// <c>activemapimage.png</c>, <c>gamemapimage_0.dds</c>, <c>mapimage_0.dds</c> and the
/// <c>mapimage*.png</c> fallback. The shipped names are <c>IslandPreviewAssets</c>
/// (Core.Models). The 3D frame does not sample them; they are read and reported so the island's
/// full file set is accounted for and a map/overlay can bind them without a path guess.
/// </summary>
public sealed record IslandMapImages(
	string? ActiveMapPng,
	string? GameMapDds,
	string? MapDds,
	string? MapPng)
{
	public int ResolvedCount =>
		(ActiveMapPng != null ? 1 : 0)
		+ (GameMapDds != null ? 1 : 0)
		+ (MapDds != null ? 1 : 0)
		+ (MapPng != null ? 1 : 0);
}
