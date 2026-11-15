using System.Collections.Generic;

namespace IslandEditor.Core.Models;

public sealed class MaterialDefinition
{
	public int Id { get; set; }

	public string? Type { get; set; }

	public string? FileName { get; set; }

	public float? Repetition { get; set; }

	public float? AlphaSharpness { get; set; }

	public string? GroundType { get; set; }

	public string? ObjectFileName { get; set; }

	public bool? GritEnabled { get; set; }

	public float? GritDirection { get; set; }

	public float? GritSlopeThreshold { get; set; }

	public Dictionary<string, string> RawFields { get; set; } = new Dictionary<string, string>();
}
