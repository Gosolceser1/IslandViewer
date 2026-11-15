using System;
using System.Collections.Generic;
using IslandEditor.Core.Common;
using IslandEditor.Core.Terrain;
using IslandEditor.Core.Validation;

namespace IslandEditor.Core.Models;

public sealed class IslandProject
{
	public SurfaceDetailState? SurfaceDetails { get; set; }

	public int? PendingNewLandOriginalSize { get; set; }

	public Dictionary<long, float> GeneratedRiverBedDepths { get; set; } = new Dictionary<long, float>();

	public RectI? EmergedMaterialBounds { get; set; }

	public HashSet<TerrainPageKey> EmergedTintPages { get; } = new HashSet<TerrainPageKey>();

	public IslandMetadata Metadata { get; set; } = new IslandMetadata();

	public IslandRootDefinition Root { get; set; } = new IslandRootDefinition();

	public Rd3dDefinition Rd3d { get; set; } = new Rd3dDefinition();

	public GameDataDefinition GameData { get; set; } = new GameDataDefinition();

	public MaterialSetDefinition? MaterialSet { get; set; }

	public string EffectiveMaterialSetName { get; set; } = string.Empty;

	public Dictionary<TerrainPageKey, MeshPage> MeshPages { get; set; } = new Dictionary<TerrainPageKey, MeshPage>();

	public Dictionary<TerrainPageKey, NormalMapPage> NormalMapPages { get; set; } = new Dictionary<TerrainPageKey, NormalMapPage>();

	public Dictionary<TerrainPageKey, TintMapPage> TintMapPages { get; set; } = new Dictionary<TerrainPageKey, TintMapPage>();

	public HashSet<string> SuppressedTerrainPagePaths { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	public Dictionary<string, byte[]> GeneratedBinaryFileReplacements { get; } = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

	public bool ProtectBeachMaterial { get; set; } = true;

	public ValidationReport ValidationReport { get; set; } = new ValidationReport();

	public List<FileReference> SourceFiles { get; set; } = new List<FileReference>();

	public RawProjectContent RawContent { get; set; } = new RawProjectContent();

	public TerrainLocalRegenerationState? LocalRegeneration { get; set; }

	public TerrainMaterialEditState MaterialEditState { get; set; } = new TerrainMaterialEditState();

	public TerrainHeightEditState HeightEditState { get; set; } = new TerrainHeightEditState();

	public GroundObjectEditState GroundObjectEditState { get; set; } = new GroundObjectEditState();

	public bool PreserveManualGlobalTintBaseTextureData { get; set; }

	public string? RootFilePath { get; set; }

	public string? Rd3dFilePath { get; set; }

	public string? GameDataFilePath { get; set; }

	public string? MaterialSetFilePath { get; set; }

	public string? AnnoEditorLevelFilePath { get; set; }

	public bool IsModified { get; set; }

	public HashSet<string> ModifiedSections { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
}
