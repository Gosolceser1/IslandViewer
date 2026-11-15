using System.Globalization;

namespace IslandEditor.Viewer;

/// <summary>The per-tier log line.</summary>
public sealed partial class EngineQualitySettings
{
	/// <summary>
	/// One log line for a tier, printing <b>every</b> field the class parses from
	/// <c>enginesettings/default.xml</c>. Values are shown as the document states them; a field the
	/// document omits prints <c>?</c> rather than the neutral default the accessor would return, so the
	/// log never presents a default as a shipped value.
	/// </summary>
	public string Describe(int tier)
	{
		if (tier < 0 || tier >= TierCount)
		{
			return "tier out of range";
		}
		float[] d = LodDistances[tier];
		// TierOrder is the inferred English label table; a document that ships more tiers than it has
		// labels falls back to the document's own QualityLevelN name.
		string label = tier < TierOrder.Length ? TierOrder[tier] : TierNames[tier];
		return string.Create(CultureInfo.InvariantCulture,
			$"{label,-9} view {Format(At(ViewDistances, tier))}"
			+ $"  obj {Format(At(ObjectViewDistances, tier))}"
			+ $"  cluster {Format(At(ClusterStartDistances, tier))}/{Format(At(ClusterViewDistances, tier))}"
			+ $"  dcluster {Format(At(DClusterCacheSizeFactors, tier))}"
			+ $"  terrain {Format(At(TerrainCacheSizeFactors, tier))}"
			+ $"  minpx {Format(At(MinimumObjectSizesInPixels, tier))}"
			+ $"  fade×{Format(At(PropFadeDistanceMultipliers, tier))}"
			+ $"  LOD {string.Join("/", d.Select(value => float.IsFinite(value) ? value.ToString("0.##", CultureInfo.InvariantCulture) : "?"))}");
	}

	/// <summary>Formats a parsed scalar for the log, or <c>?</c> when the document does not carry it.</summary>
	private static string Format(float? value)
	{
		return value?.ToString("0.######", CultureInfo.InvariantCulture) ?? "?";
	}
}
