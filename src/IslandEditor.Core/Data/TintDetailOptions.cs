namespace IslandEditor.Core.Terrain;

/// <summary>
/// Editor-only settings for the tint-detail texture generator. These are tool parameters, not
/// shipped island content: no shipped file states a detail strength, scale or seed. They are
/// nullable so that an unset field is <c>NOT FOUND</c> rather than a plausible number. The former
/// defaults (<c>Strength 0.65 / Scale 8.0 / Seed 1</c>) had no source and were removed
/// (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §3.6). <see cref="Enabled"/> defaults to <c>false</c>, the neutral
/// "generator off" state.
/// </summary>
public sealed record TintDetailOptions(
	bool Enabled = false,
	double? Strength = null,
	double? Scale = null,
	int? Seed = null,
	bool WhitenSummits = false);
