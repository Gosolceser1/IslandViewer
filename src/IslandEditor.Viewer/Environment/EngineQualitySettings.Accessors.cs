namespace IslandEditor.Viewer;

/// <summary>Per-tier accessors that apply the documented neutral default when a field is missing.</summary>
public sealed partial class EngineQualitySettings
{
	/// <summary>
	/// The <see cref="TierOrder"/> index of a tier name, or -1. Spaces are ignored because the shipped
	/// menu text says "Very High" while the enginesettings tiers say "VeryHigh". "Custom" has no tier.
	/// </summary>
	public static int TierIndexOfChoice(string? choice)
	{
		string name = (choice ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal);
		return Array.FindIndex(TierOrder, tier => string.Equals(tier, name, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>The shipped terrain cache factor for a tier, or 1 when the document lacks it.</summary>
	public float TerrainCacheFactor(int tier)
	{
		return tier >= 0 && tier < TerrainCacheSizeFactors.Count && TerrainCacheSizeFactors[tier] is { } factor && factor > 0f
			? factor
			: 1f;
	}

	/// <summary>
	/// The shipped <c>&lt;ObjectViewDistance&gt;</c> for a tier, or <see cref="float.PositiveInfinity"/>
	/// when <c>enginesettings/default.xml</c> lacks it. PositiveInfinity is a neutral default, not a
	/// game value: it stops the engine's object cull (<c>d² &gt; ObjectViewDistance² → 5</c>) from ever
	/// firing, so the effect is switched off instead of approximated.
	/// </summary>
	public float ObjectViewDistance(int tier) => ValueOr(ObjectViewDistances, tier, float.PositiveInfinity);

	/// <summary>
	/// The shipped <c>&lt;ClusterStartDistance&gt;</c> for a tier, or <see cref="float.PositiveInfinity"/>
	/// when <c>enginesettings/default.xml</c> lacks it — which is the case for the base document, since
	/// it declares no cluster element. PositiveInfinity is a neutral default, not a game value: the
	/// cluster band never begins, so no cluster substitution is applied.
	/// </summary>
	public float ClusterStartDistance(int tier) => ValueOr(ClusterStartDistances, tier, float.PositiveInfinity);

	/// <summary>
	/// The shipped <c>&lt;ClusterViewDistance&gt;</c> for a tier, or <see cref="float.PositiveInfinity"/>
	/// when <c>enginesettings/default.xml</c> lacks it (the base document's case). PositiveInfinity is a
	/// neutral default, not a game value: it leaves the cluster band's outer edge unbounded, so it never
	/// culls on its own.
	/// </summary>
	public float ClusterViewDistance(int tier) => ValueOr(ClusterViewDistances, tier, float.PositiveInfinity);

	/// <summary>
	/// The shipped <c>&lt;DClusterCacheSizeFactor&gt;</c> for a tier, or <b>1</b> when
	/// <c>enginesettings/default.xml</c> lacks it (the base document's case). 1 is the multiplicative
	/// identity, so it leaves any cache size unchanged; it is a neutral default, not a game value, and
	/// it mirrors <see cref="TerrainCacheFactor"/>. A shipped factor that is not positive is treated as
	/// missing, as there is no meaningful cache size at 0.
	/// </summary>
	public float DClusterCacheFactor(int tier)
	{
		float? factor = At(DClusterCacheSizeFactors, tier);
		return factor is { } f && f > 0f ? f : 1f;
	}

	/// <summary>
	/// The shipped <c>&lt;MinimumObjectSizeInPixels&gt;</c> for a tier, or <b>0</b> when
	/// <c>enginesettings/default.xml</c> lacks it. 0 is a neutral default, not a game value: the cull
	/// <c>pixelSize &lt; MinimumObjectSizeInPixels → 5</c> cannot fire for a non-negative size, so
	/// nothing is culled for being too small.
	/// </summary>
	public float MinimumObjectSizeInPixels(int tier) => ValueOr(MinimumObjectSizesInPixels, tier, 0f);

	/// <summary>
	/// The shipped <c>&lt;PropFadeDistanceMultiplier&gt;</c> for a tier, or <b>0</b> when
	/// <c>enginesettings/default.xml</c> lacks it. 0 is a neutral default, not a game value: the fade
	/// term <c>d² × multiplier</c> becomes 0, so the multiplier never shrinks an instance's draw
	/// distance and the fade-out is switched off.
	/// </summary>
	public float PropFadeDistanceMultiplier(int tier) => ValueOr(PropFadeDistanceMultipliers, tier, 0f);

	/// <summary>The raw per-tier value, or <c>null</c> when the list is short or the entry is missing.</summary>
	private static float? At(IReadOnlyList<float?> values, int tier)
	{
		return tier >= 0 && tier < values.Count ? values[tier] : null;
	}

	/// <summary>
	/// The raw per-tier value when the document shipped a usable one, otherwise <paramref name="fallback"/>.
	/// NaN is treated as missing so a malformed element cannot poison the arithmetic downstream.
	/// </summary>
	private static float ValueOr(IReadOnlyList<float?> values, int tier, float fallback)
	{
		return At(values, tier) is { } value && !float.IsNaN(value) ? value : fallback;
	}
}
