namespace IslandEditor.Core.Terrain;

/// <summary>
/// Editor-only settings for the rock / surface-detail texture generator. These are tool parameters,
/// not shipped island content: no shipped file states a rock strength, frequency, angle or seed, and
/// the values are never applied to a decoded island. They are nullable so that an unset field is
/// <c>NOT FOUND</c> rather than a plausible number. The former defaults
/// (<c>Strength 0.6 / Frequency 8 / Angle 90 / Seed 1</c>) had no source and were removed
/// (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §3.6).
/// </summary>
public sealed record RockSurfaceOptions(
	double? Strength = null,
	int? Frequency = null,
	int? Angle = null,
	int? Seed = null,
	bool Tint = false);
