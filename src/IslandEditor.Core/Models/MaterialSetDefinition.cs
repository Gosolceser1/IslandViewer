using System.Collections.Generic;

namespace IslandEditor.Core.Models;

public sealed class MaterialSetDefinition
{
	public string FileName { get; set; } = string.Empty;

	public List<MaterialDefinition> Materials { get; set; } = new List<MaterialDefinition>();

	public string? GritDiffuseTexture { get; set; }

	public float? GritTiling { get; set; }

	public float? GritAlphaSharpness { get; set; }

	public float? GritSlope { get; set; }

	public string? CliffNormalTexture { get; set; }

	public float? CliffTiling { get; set; }

	public float? CliffSlope { get; set; }
}
