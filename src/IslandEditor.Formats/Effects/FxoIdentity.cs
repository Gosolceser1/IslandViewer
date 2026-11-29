using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace IslandEditor.Formats.Effects;

/// <summary>What the containers of one Anno 117 <c>.fxo</c> group agree on: techniques, shaders, local defines.</summary>
public sealed record ContainerSignature(HashSet<string> Techniques, HashSet<string> Shaders, HashSet<string> Locals)
{
	public static ContainerSignature Empty { get; } = new(new(StringComparer.Ordinal), new(StringComparer.Ordinal), new(StringComparer.Ordinal));
}

/// <summary>What one shipped <c>.fx</c> effect claims, read from its source and its <c>#include</c> closure.</summary>
public sealed record EffectSignature(string Name, HashSet<string> Techniques, HashSet<string> EntryPoints, HashSet<string> MaterialDefines);

/// <summary>How a group's match ended.</summary>
public enum IdentityVerdict
{
	Resolved,
	Ambiguous,
	Unmatched,
}

/// <summary>The outcome of one group's match, with the evidence it was decided on.</summary>
public sealed record IdentityMatch(IdentityVerdict Verdict, string? Effect, int Exclusive, int Shared, string Candidates)
{
	public static IdentityMatch None { get; } = new(IdentityVerdict.Unmatched, null, 0, 0, string.Empty);
}

/// <summary>
/// Identifies which shipped effect an Anno 117 compiled-effect container belongs to, from the shipped files only.
///
/// <para>
/// The container name carries no effect name and its hashes are not reproducible from the file contents
/// (<c>docs/anno117/ANNO117-06-SHADERS.md</c> §6.1b), so identity comes from what the files do carry: the compiled
/// technique set, the shader entry points and the local define vocabulary, matched against the techniques,
/// <c>Set*Shader</c> entry points and <c>MaterialRef[…]</c> define lists of every shipped <c>.fx</c>. A define only
/// one candidate claims is evidence; a define every candidate shares is not. A tie stays ambiguous — it is never
/// broken by name order.
/// </para>
/// </summary>
public static class FxoIdentity
{
	private static readonly Regex TechniquePattern = new(@"\btechnique\s+([A-Za-z_]\w*)", RegexOptions.Compiled);
	private static readonly Regex EntryPointPattern = new(@"Set(?:Vertex|Pixel|Geometry|Hull|Domain|Compute)Shader\s*\(\s*([A-Za-z_]\w*)", RegexOptions.Compiled);
	private static readonly Regex MaterialRefPattern = new(@"MaterialRef\s+[A-Za-z_]\w*\s*\[(.*?)\]\s*;", RegexOptions.Compiled | RegexOptions.Singleline);
	private static readonly Regex IncludePattern = new(@"#include\s+""([^""]+)""", RegexOptions.Compiled);
	private static readonly Regex IdentifierPattern = new(@"[A-Za-z_]\w*", RegexOptions.Compiled);

	/// <summary>
	/// Reads one shipped effect: every technique name, entry point and material-parameter define its source and its
	/// transitive includes declare.
	/// </summary>
	public static EffectSignature ReadEffect(string fxPath, Func<string, bool> exists, Func<string, byte[]> read)
	{
		ArgumentNullException.ThrowIfNull(fxPath);
		ArgumentNullException.ThrowIfNull(exists);
		ArgumentNullException.ThrowIfNull(read);
		HashSet<string> techniques = new(StringComparer.Ordinal);
		HashSet<string> entryPoints = new(StringComparer.Ordinal);
		HashSet<string> defines = new(StringComparer.Ordinal);
		Dictionary<string, string> text = new(StringComparer.OrdinalIgnoreCase);
		foreach (string file in Closure(fxPath, exists, read, text))
		{
			string body = text[file];
			foreach (Match match in TechniquePattern.Matches(body))
			{
				techniques.Add(match.Groups[1].Value);
			}
			foreach (Match match in EntryPointPattern.Matches(body))
			{
				entryPoints.Add(match.Groups[1].Value);
			}
			foreach (Match match in MaterialRefPattern.Matches(body))
			{
				foreach (Match identifier in IdentifierPattern.Matches(match.Groups[1].Value))
				{
					defines.Add(identifier.Value);
				}
			}
		}
		return new EffectSignature(Path.GetFileNameWithoutExtension(fxPath), techniques, entryPoints, defines);
	}

	/// <summary>The file and every shipped file its <c>#include</c>s reach, in discovery order.</summary>
	private static List<string> Closure(string start, Func<string, bool> exists, Func<string, byte[]> read, Dictionary<string, string> text)
	{
		List<string> seen = [];
		Queue<string> pending = new();
		pending.Enqueue(start);
		while (pending.Count > 0)
		{
			string path = pending.Dequeue();
			if (seen.Contains(path, StringComparer.OrdinalIgnoreCase) || !exists(path))
			{
				continue;
			}
			seen.Add(path);
			string body = text.TryGetValue(path, out string? known) ? known : text[path] = Encoding.UTF8.GetString(read(path));
			foreach (Match match in IncludePattern.Matches(body))
			{
				string include = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, match.Groups[1].Value.Replace('\\', '/')))
					.Replace('\\', '/');
				int at = include.IndexOf("data/shaders/", StringComparison.OrdinalIgnoreCase);
				pending.Enqueue(at >= 0 ? include[at..] : include);
			}
		}
		return seen;
	}

	/// <summary>
	/// Scores the candidate effects of one group and returns the verdict with its evidence. A group whose local names
	/// are not covered by an effect's material list (plus <paramref name="engineLocals"/>) is not a candidate for it.
	/// </summary>
	public static IdentityMatch Match(ContainerSignature container, IReadOnlyList<EffectSignature> candidates)
	{
		ArgumentNullException.ThrowIfNull(container);
		ArgumentNullException.ThrowIfNull(candidates);
		if (candidates.Count == 0)
		{
			return IdentityMatch.None;
		}
		List<(EffectSignature Effect, int Exclusive, int Shared)> scored = [];
		foreach (EffectSignature effect in candidates)
		{
			HashSet<string> others = new(StringComparer.Ordinal);
			foreach (EffectSignature other in candidates)
			{
				if (!ReferenceEquals(other, effect))
				{
					others.UnionWith(other.MaterialDefines);
				}
			}
			int exclusive = container.Locals.Count(local => effect.MaterialDefines.Contains(local) && !others.Contains(local));
			int shared = container.Locals.Count(local => effect.MaterialDefines.Contains(local));
			scored.Add((effect, exclusive, shared));
		}
		scored.Sort((left, right) => right.Exclusive != left.Exclusive ? right.Exclusive.CompareTo(left.Exclusive) : right.Shared.CompareTo(left.Shared));
		string text = string.Join('|', scored.Take(6).Select(candidate => $"{candidate.Effect.Name}:{candidate.Exclusive}+{candidate.Shared}"));
		bool tie = scored.Count > 1 && scored[0].Exclusive == scored[1].Exclusive && scored[0].Shared == scored[1].Shared;
		bool noEvidence = scored[0].Exclusive == 0 && scored.Count > 1;
		return tie || noEvidence
			? new IdentityMatch(IdentityVerdict.Ambiguous, null, scored[0].Exclusive, scored[0].Shared, text)
			: new IdentityMatch(IdentityVerdict.Resolved, scored[0].Effect.Name, scored[0].Exclusive, scored[0].Shared, text);
	}
}
