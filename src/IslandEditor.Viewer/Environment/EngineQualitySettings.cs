namespace IslandEditor.Viewer;

/// <summary>
/// The shipped quality tiers from <c>data/config/engine/enginesettings/default.xml</c>.
///
/// The document holds one <c>ViewDistance</c> block with five <c>QualityLevel0..4</c> children, each
/// carrying <c>ViewDistance</c>, <c>ObjectViewDistance</c>, cluster distances, cache factors, and a
/// <c>LODDistances</c> block with <c>LOD0..LOD4</c> in world units. Nothing here is invented: the
/// values are read verbatim and a missing field comes back null.
///
/// <para>
/// Layout (loader <c>0x141C72190</c>, per-tier parser called from <c>0x141C35339</c> — cited, not
/// re-verified here): the settings object <c>[DAT_1462bc5e8]</c> holds a tier array at
/// <c>+0x198</c>, stride <b>0x58</b>. <b>The selector does not read that array</b>; it reads a
/// second, already-flattened copy at <c>DAT_1462bc5e8+0xD4..+0xE4</c> (five floats, see below).
/// Whether the XML tier vector is ever copied into <c>+0xD4</c> is still open, so this class
/// applies the document's values and reports them rather than claiming the engine's exact read.
/// In every shipped tier the values ascend, so <b>index 0 is the nearest level and index 4 the
/// farthest</b>.
/// </para>
///
/// <para>
/// The compiled defaults (<c>0x141C720F0</c>) are <c>20/60/140/200/400</c>. They are used only when
/// the document is absent (e.g. a package that ships no <c>enginesettings</c>), and are labelled as
/// defaults in the log rather than presented as the document's values.
/// </para>
///
/// <para>
/// The distance→level rule, from the decompiled <c>FUN_141e50380</c> @ <c>0x141e50380</c>:
/// <code>
///   pfVar2 = (float *)(DAT_1462bc5e8 + 0xd4);          // NOT +0x90
///   iVar5 = 5;
///   do { if (param_3 &lt; *pfVar2) { iVar5 = iVar4; break; } ... pfVar2 = pfVar2 + 1; } while (lVar3 &lt; 5);
/// </code>
/// so <c>level = first i in 0..4 with dist² &lt; d[i]</c> and <c>5</c> means not drawn. <c>param_3</c>
/// is a <b>squared</b> distance at both call sites: <c>FUN_141da6d90</c> computes
/// <c>dx*dx + dy*dy + dz*dz</c> into <c>fVar15</c> and passes it (optionally scaled by
/// <c>DAT_1462bc5e8+0xbc</c>); <c>FUN_141d82d40</c> passes the object's own squared distance.
/// The five floats are therefore in squared-distance units, which is why this class squares the
/// document's world-unit distances before comparing.
/// </para>
///
/// <para>
/// <b>Omitted from this class</b> (they are compiled engine state, not shipped fields, so there is
/// no value to read and none is invented):
/// <list type="bullet">
/// <item><c>*(int *)(DAT_1462bc5e8 + 0x84) &gt;= 0</c> short-circuits the whole rule and returns that
/// cached/forced level;</item>
/// <item><c>level = max(*(int *)(DAT_1462bc5e8 + 0x80), level)</c> — a floor on the level index;</item>
/// <item><c>param_2 == 0 &amp;&amp; level == 5 → level = 4</c> (the “no shadows/off” flag);</item>
/// <item>the fade weight written to <c>*param_5</c> from <c>+0x9c</c> with a <c>10000.0</c> offset, which
/// returns <c>5</c> when the weight reaches 0 (the viewer passes <c>param_5 = null</c>, so the engine
/// skips it too);</item>
/// <item>the min-object-size cull <c>param_4 &lt; *(float *)(DAT_1462bc5e8 + 0xb8) → 5</c>.</item>
/// </list>
/// </para>
/// </summary>
public sealed partial class EngineQualitySettings
{
	// The document path comes from the profile's path table (EngineSettingsFile), not a literal.

	// The engine's compiled fallback (0x141C720F0) is not applied: maindata ships the ladder in
	// enginesettings/default.xml, and a typed copy here would be a value the game never gave us.
	// When the document is missing the caller reports NOT FOUND and skips LOD selection.

	/// <summary>
	/// The engine's "not drawn" level: <c>FUN_141e50380</c> starts its scan at 5 and returns 5 when no
	/// threshold matched, i.e. past <c>LOD4</c> of the shipped five-level ladder. Used only for an
	/// invalid tier index; past a valid ladder the method returns that ladder's own length.
	/// </summary>
	public const int NotDrawnLevel = 5;

	public string Source { get; init; } = string.Empty;

	/// <summary>Tier names in document order: QualityLevel0..4.</summary>
	public IReadOnlyList<string> TierNames { get; init; } = Array.Empty<string>();

	/// <summary>Per-tier LOD switch distances in world units, indexed [tier][lod].</summary>
	public IReadOnlyList<float[]> LodDistances { get; init; } = Array.Empty<float[]>();

	public IReadOnlyList<float?> ViewDistances { get; init; } = Array.Empty<float?>();

	/// <summary>
	/// Shipped per-tier <c>&lt;TerrainCacheSizeFactor&gt;</c> from the same document
	/// (<c>enginesettings/default.xml</c>). The engine applies it to its own working set; whether it
	/// scales the hard residency immediate <c>0x5000000</c> was not traced
	/// (docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md §8). The viewer applies the engine's hard budget
	/// (<c>Dx12Viewer.EngineResidencyBudget</c>, <c>0x14f9937f0</c>) and reports this factor without
	/// deriving a budget from it.
	/// </summary>
	public IReadOnlyList<float?> TerrainCacheSizeFactors { get; init; } = Array.Empty<float?>();

	/// <summary>
	/// Shipped per-tier <c>&lt;ObjectViewDistance&gt;</c> from <c>enginesettings/default.xml</c>: the
	/// object cull radius in world units. Read into <c>CEngineSettings+0x98</c> and squared into
	/// <c>+0x9c</c> (<c>docs/anno1800/ANNO1800-11-VEGETATION.md</c> §3.1, <c>renderer.c:65362</c>). The two are parsed
	/// separately because the document declares them separately, and they do differ: the base
	/// <c>default.xml</c> repeats <c>&lt;ViewDistance&gt;</c>, while the packaged copies ship a smaller
	/// object radius (e.g. 450 / 375 in <c>packages/colony03_a01_01</c>).
	/// </summary>
	public IReadOnlyList<float?> ObjectViewDistances { get; init; } = Array.Empty<float?>();

	/// <summary>
	/// Shipped per-tier <c>&lt;ClusterStartDistance&gt;</c> from <c>enginesettings/default.xml</c>: the
	/// distance at which cluster substitution starts. Read into <c>CEngineSettings+0xa0</c>, squared
	/// into <c>+0xa4</c> (<c>docs/anno1800/ANNO1800-11-VEGETATION.md</c> §3.1, <c>renderer.c:65363</c>).
	///
	/// <para>
	/// <b>Absent from <c>data/config/engine/enginesettings/default.xml</c></b> — that file declares no
	/// cluster element at all; only the packaged copies (e.g.
	/// <c>packages/colony03_a01_01/.../default.xml</c>) carry it. So this list is empty for the base
	/// document and the accessor falls back to its documented neutral default.
	/// </para>
	/// </summary>
	public IReadOnlyList<float?> ClusterStartDistances { get; init; } = Array.Empty<float?>();

	/// <summary>
	/// Shipped per-tier <c>&lt;ClusterViewDistance&gt;</c> from <c>enginesettings/default.xml</c>: the
	/// outer edge of the cluster band. Read into <c>CEngineSettings+0xa8</c>, squared into
	/// <c>+0xac</c> (<c>docs/anno1800/ANNO1800-11-VEGETATION.md</c> §3.1, <c>renderer.c:65364</c>). Absent from the
	/// base <c>enginesettings/default.xml</c>; see <see cref="ClusterStartDistances"/>.
	/// </summary>
	public IReadOnlyList<float?> ClusterViewDistances { get; init; } = Array.Empty<float?>();

	/// <summary>
	/// Shipped per-tier <c>&lt;DClusterCacheSizeFactor&gt;</c> from <c>enginesettings/default.xml</c>.
	/// Reported as data only: no offset for the engine field that receives it was traced (the
	/// <c>0xb0</c>/<c>0xb4</c> slots next to the cache factors are not documented in
	/// <c>docs/anno1800/ANNO1800-11-VEGETATION.md</c> §3.1), so nothing is derived from it. Absent from the base
	/// <c>enginesettings/default.xml</c>; see <see cref="ClusterStartDistances"/>.
	/// </summary>
	public IReadOnlyList<float?> DClusterCacheSizeFactors { get; init; } = Array.Empty<float?>();

	/// <summary>
	/// Shipped per-tier <c>&lt;MinimumObjectSizeInPixels&gt;</c> from
	/// <c>enginesettings/default.xml</c>: the screen-size threshold below which the engine culls
	/// (<c>param_4 &lt; *(float *)(DAT_1462bc5e8 + 0xb8) → 5</c>, see the class remarks).
	/// </summary>
	public IReadOnlyList<float?> MinimumObjectSizesInPixels { get; init; } = Array.Empty<float?>();

	/// <summary>
	/// Shipped per-tier <c>&lt;PropFadeDistanceMultiplier&gt;</c> from
	/// <c>enginesettings/default.xml</c>: scales the squared distance in the prop/ground-cover fade
	/// (<c>fVar19 * *(float *)(DAT_1462bc5e8 + 0xbc)</c>, <c>renderer.c:65368</c>;
	/// <c>docs/anno1800/ANNO1800-11-VEGETATION.md</c> §3.2). Applied to prop types only — trees (<c>Plant</c>) are
	/// not scaled by it.
	/// </summary>
	public IReadOnlyList<float?> PropFadeDistanceMultipliers { get; init; } = Array.Empty<float?>();

	public int TierCount => TierNames.Count;

	/// <summary>
	/// The engine's distance→level rule, decompiled at <c>0x141e50380</c>:
	/// <code>
	///   pfVar2 = (float *)(DAT_1462bc5e8 + 0xd4);
	///   do { if (param_3 &lt; *pfVar2) { iVar5 = iVar4; break; } ... pfVar2 = pfVar2 + 1; } while (lVar3 &lt; 5);
	/// </code>
	/// So
	///
	/// <code>level = first i in 0..4 with dist² &lt; d[i]²   (5 = not drawn)</code>
	///
	/// The stored floats are already in squared-distance units (the call sites pass a squared
	/// distance), and this method takes the document's world-unit distances, so it squares them.
	/// i.e. LOD *i* is used for `d[i-1] &lt;= dist &lt; d[i]`. Distance 0 therefore gives level 0 when
	/// `d[0] &gt; 0`, and skips every zero-width level otherwise (Low `0/0/40/110/375` → 2).
	/// </summary>
	public int LevelForDistanceSquared(int tier, float distanceSquared)
	{
		if (tier < 0 || tier >= LodDistances.Count)
		{
			return NotDrawnLevel;
		}
		float[] distances = LodDistances[tier];
		for (int i = 0; i < distances.Length; i++)
		{
			float d = distances[i];
			if (distanceSquared < d * d)
			{
				return i;
			}
		}
		// Past the last declared level: the engine's "not drawn" sentinel is the ladder length (5 on
		// the shipped five-level document), read from the document rather than typed.
		return distances.Length;
	}

	/// <summary>
	/// The finest LOD level that can ever be displayed for this tier.
	///
	/// This is <see cref="LevelForDistanceSquared"/> at distance 0: the first level with a non-zero
	/// distance. `UltraHigh` (30/60/100/200/600) → 0, `Low` (0/0/40/110/375) → 2, `Medium` → 1.
	/// </summary>
	public int? FinestReachableLevel(int tier)
	{
		if (tier < 0 || tier >= LodDistances.Count)
		{
			return null;
		}
		float[] distances = LodDistances[tier];
		for (int lod = 0; lod < distances.Length; lod++)
		{
			if (distances[lod] > 0f)
			{
				return lod;
			}
		}
		return null;
	}

	/// <summary>
	/// Maps a shipped tier name (e.g. <c>UltraHigh</c>) to its index. The document itself names the
	/// tiers only <c>QualityLevel0..4</c> (<c>enginesettings/default.xml:3,20,37,54,71</c>); no
	/// shipped file was found that spells out Low/Medium/High/VeryHigh/UltraHigh, so this order is
	/// <b>INFERRED from the LOD numbers</b> (QualityLevel4 has the largest LOD0 = 30, so index 4 is
	/// the finest tier) and is not engine-derived. Reported as an omission by the caller.
	/// </summary>
	public static readonly string[] TierOrder = ["Low", "Medium", "High", "VeryHigh", "UltraHigh"];

	public int? IndexOfTier(string tier)
	{
		int i = Array.FindIndex(TierOrder, t => string.Equals(t, tier, StringComparison.OrdinalIgnoreCase));
		return i >= 0 && i < TierCount ? i : null;
	}
}
