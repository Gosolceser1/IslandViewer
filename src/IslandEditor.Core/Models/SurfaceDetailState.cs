using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using IslandEditor.Core.Terrain;

namespace IslandEditor.Core.Models;

/// <summary>
/// Editor-only surface-detail state. Every strength and seed here is a generator parameter, not a
/// shipped island value: no shipped file states a fine-normal strength, hill-normal strength or
/// seed, and none of these fields is applied to a decoded island. They are nullable so an unset
/// field is <c>NOT FOUND</c> instead of a plausible number; the former typed defaults
/// (<c>0.5 / 1.0 / 0.4 / 1</c>) had no source and were removed (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §3.6).
/// </summary>
public sealed class SurfaceDetailState
{
	public bool EnhancedLandscapeEnabled { get; set; }

	public bool FineNormalsEnabled { get; set; }

	public double? FineNormalStrength { get; set; }

	public bool FineFracturedRock { get; set; }

	public int? FineNormalSeed { get; set; }

	public double? FineHillStrength { get; set; }

	public Dictionary<int, string> FineNormalSources { get; set; } = new Dictionary<int, string>();

	public bool HillNormalEnabled { get; set; }

	public double? HillNormalStrength { get; set; }

	public string HillNormalSource { get; set; } = "";

	public bool Enabled { get; set; }

	public TintDetailOptions? TintDetails { get; set; }

	public string Key { get; set; } = Guid.NewGuid().ToString("N");

	public Dictionary<int, SurfaceDetailMaterial> Materials { get; set; } = new Dictionary<int, SurfaceDetailMaterial>();

	public string? OriginalSetReference { get; set; }

	// The material-set name comes from the island document, or from the profile's shipped default
	// (GameProfile.DefaultMaterialSetName = terra_01.xml, proved in docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md).
	// It is not repeated as a model default.
	public string OriginalSetName { get; set; } = string.Empty;

	public string OriginalSetText { get; set; } = "";

	public List<string> FilePaths { get; set; } = new List<string>();

	[JsonIgnore]
	public Dictionary<string, byte[]> Files { get; set; } = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
}
