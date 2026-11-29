using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace IslandEditor.Formats.Effects;

/// <summary>
/// An Anno 117 effect's shipped variants, taken from <see cref="FxoIndex117"/>. This is the 117 counterpart of
/// <see cref="FxoFamily.Load"/>: 1800 finds a family by the MD5 of the <c>.fx</c> in the cache name, 117 cannot
/// (§6.1b of <c>docs/anno117/ANNO117-06-SHADERS.md</c>), so it finds it by the group the index resolved from the
/// containers' own technique and define data.
/// </summary>
public static class FxoFamily117
{
	/// <summary>
	/// Builds the effect's family from the containers of its resolved group whose global build the device accepts.
	/// Returns false with a printable <paramref name="detail"/> when the index has no resolved group for the effect
	/// (unmatched, ambiguous, or not shipped in this install) — never an empty family passed off as success.
	/// </summary>
	public static bool TryLoad(
		FxoIndex117 index,
		string effectName,
		Func<IReadOnlySet<string>, bool> globals,
		out FxoFamily family,
		out string detail)
	{
		ArgumentNullException.ThrowIfNull(index);
		ArgumentNullException.ThrowIfNull(effectName);
		ArgumentNullException.ThrowIfNull(globals);
		family = FxoFamily.FromVariants(Array.Empty<(string, IReadOnlyList<string>)>());
		if (!index.Effects.TryGetValue(effectName, out IdentityMatch? match))
		{
			detail = $"effect '{effectName}' is not in the index ({index.Effects.Count} shipped effect(s) with containers)";
			return false;
		}
		if (match.Verdict != IdentityVerdict.Resolved || match.Effect == null)
		{
			detail = $"effect '{effectName}' has no single container group ({match.Verdict}: {match.Candidates})";
			return false;
		}
		string group = match.Effect;
		List<(string Path, IReadOnlyList<string> Locals)> kept = [];
		Dictionary<string, string> pathByLocals = new(StringComparer.Ordinal);
		int duplicates = 0;
		string? example = null;
		foreach (FxoVariant117 variant in index.Variants)
		{
			if (!string.Equals(variant.Group, group, StringComparison.Ordinal) || !globals(variant.GlobalSet()))
			{
				continue;
			}
			string[] locals = variant.LocalDefines();
			string key = string.Join(';', locals.Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal));
			if (pathByLocals.TryGetValue(key, out string? previous))
			{
				// The same local set in two containers of the chosen build: the name hash consumes a define order the
				// file does not store, so two containers can compile the same set. They are the same defines, so the
				// first is kept; the count is reported rather than hidden.
				duplicates++;
				example ??= $"{previous} vs {variant.Path}";
				continue;
			}
			pathByLocals[key] = variant.Path;
			kept.Add((variant.Path, locals));
		}
		family = FxoFamily.FromVariants(kept);
		detail = $"group {group} ({match.Exclusive}+{match.Shared} against {match.Candidates}): {kept.Count:N0} variant(s)"
			+ (duplicates > 0 ? $", {duplicates:N0} local set(s) map to more than one container of the build (e.g. {example})" : string.Empty);
		return kept.Count > 0;
	}

	/// <summary>
	/// Picks the global build of the effect's containers that this renderer can honour. The viewer's frame is
	/// <b>forward</b> — one colour target — so it needs the <c>USING_FORWARD_SHADING</c> build: 117's deferred build
	/// compiles the colour pass to write a G-buffer (<c>GBufferOut</c>, four targets), which this frame does not have.
	/// Among the forward builds it takes the device's <c>SHADER_AA_SAMPLES</c>, then the fewest features it does not
	/// implement (RTGI, SSR, local shadows, ray-traced reflections) and the most sampling stages off. The choice is a
	/// <b>viewer rendering rule</b> — the engine picks by its own settings — so it is returned with the alternatives it
	/// was chosen from and must be printed.
	/// </summary>
	public static bool SelectBuild(FxoIndex117 index, string effectName, int msaaSamples, out string globals, out string reason)
	{
		ArgumentNullException.ThrowIfNull(index);
		ArgumentNullException.ThrowIfNull(effectName);
		globals = string.Empty;
		if (!index.Effects.TryGetValue(effectName, out IdentityMatch? match) || match.Effect == null)
		{
			reason = $"effect '{effectName}' has no resolved container group ({match?.Verdict.ToString() ?? "absent"})";
			return false;
		}
		int samples = Math.Max(1, msaaSamples);
		SortedDictionary<string, int> builds = new(StringComparer.Ordinal);
		foreach (FxoVariant117 variant in index.Variants)
		{
			if (!string.Equals(variant.Group, match.Effect, StringComparison.Ordinal))
			{
				continue;
			}
			builds[variant.Globals] = builds.GetValueOrDefault(variant.Globals) + 1;
		}
		List<(string Globals, int Cost)> candidates = [];
		int forwardBuilds = 0;
		int aaBuilds = 0;
		foreach ((string candidate, int count) in builds)
		{
			IReadOnlySet<string> flags = FxoVariant117.Split(candidate);
			if (!flags.Contains("USING_FORWARD_SHADING=1"))
			{
				continue;
			}
			forwardBuilds++;
			if (!flags.Contains($"SHADER_AA_SAMPLES={samples}"))
			{
				continue;
			}
			aaBuilds++;
			int cost = 0;
			foreach (string unimplemented in UnimplementedFeatures)
			{
				if (flags.Contains(unimplemented))
				{
					cost += 4;
				}
			}
			foreach (string sampling in OffByViewer)
			{
				if (!flags.Contains(sampling))
				{
					cost++;
				}
			}
			candidates.Add((candidate, cost));
		}
		if (candidates.Count == 0)
		{
			reason = $"{forwardBuilds} forward build(s) shipped, none at SHADER_AA_SAMPLES={samples} of {builds.Count} build(s) total";
			return false;
		}
		candidates.Sort((left, right) => left.Cost != right.Cost ? left.Cost.CompareTo(right.Cost) : string.CompareOrdinal(left.Globals, right.Globals));
		globals = candidates[0].Globals;
		reason = $"viewer build rule: forward build, cost {candidates[0].Cost}, {builds.GetValueOrDefault(globals):N0} container(s); "
			+ $"chosen from {candidates.Count} forward build(s) at SHADER_AA_SAMPLES={samples} ({forwardBuilds} forward, {aaBuilds} at this AA, {builds.Count} shipped)"
			+ (candidates.Count > 1 ? $"; runner-up cost {candidates[1].Cost}" : string.Empty);
		return true;
	}

	/// <summary>Features the viewer has no pass for; a build that enables one costs more.</summary>
	private static readonly string[] UnimplementedFeatures =
	[
		"ENABLE_RTGI=",
		"ENABLE_SSR=",
		"ENABLE_LOCAL_SHADOWS=",
		"ENABLE_RAYTRACED_REFLECTIONS=",
	];

	/// <summary>Sampling stages the viewer does not run; a build that turns them off costs less.</summary>
	private static readonly string[] OffByViewer =
	[
		"DISABLE_SSAO_SAMPLING=",
		"DISABLE_LSAO_SAMPLING=",
		"DISABLE_LSSO_SAMPLING=",
	];

	/// <summary>Loads the family for the build <see cref="SelectBuild"/> chose at this sample count.</summary>
	public static bool TryLoadForDevice(
		FxoIndex117 index,
		string effectName,
		int msaaSamples,
		out FxoFamily family,
		out string detail)
	{
		if (!SelectBuild(index, effectName, msaaSamples, out string globals, out string reason))
		{
			family = FxoFamily.FromVariants(Array.Empty<(string, IReadOnlyList<string>)>());
			detail = reason;
			return false;
		}
		IReadOnlySet<string> chosen = FxoVariant117.Split(globals);
		bool loaded = TryLoad(index, effectName, candidate => candidate.SetEquals(chosen), out family, out string loadDetail);
		detail = $"{reason}; {loadDetail}";
		return loaded;
	}

	/// <summary>Prints the global builds the group actually ships, so a device rule that filters everything out says so.</summary>
	public static string DescribeGlobals(FxoIndex117 index, string effectName)
	{
		ArgumentNullException.ThrowIfNull(index);
		ArgumentNullException.ThrowIfNull(effectName);
		if (!index.Effects.TryGetValue(effectName, out IdentityMatch? match) || match.Effect == null)
		{
			return $"group: {match?.Verdict.ToString() ?? "absent"}";
		}
		SortedDictionary<string, int> builds = new(StringComparer.Ordinal);
		foreach (FxoVariant117 variant in index.Variants)
		{
			if (string.Equals(variant.Group, match.Effect, StringComparison.Ordinal))
			{
				builds[variant.Globals] = builds.GetValueOrDefault(variant.Globals) + 1;
			}
		}
		StringBuilder text = new();
		text.Append($"{builds.Count} global build(s)");
		foreach ((string globals, int count) in builds.OrderByDescending(pair => pair.Value).Take(4))
		{
			text.Append($"\n    {count,6:N0} x {globals.Replace(";", " ")}");
		}
		return text.ToString();
	}
}

