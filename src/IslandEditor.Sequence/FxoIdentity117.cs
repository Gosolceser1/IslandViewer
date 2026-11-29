using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --fxo-identity &lt;gameFolder&gt; &lt;csv&gt;</c>: identifies which shipped effect each Anno 117
/// compiled-effect container belongs to, from the shipped files only.
///
/// <para>
/// Anno 117's cache name (<c>data/shaders/cache/windx12/&lt;c1&gt;_&lt;c2&gt;_&lt;c3&gt;_&lt;c4&gt;.fxo</c>) carries no
/// effect name, and the name hashes are not reproducible from the file contents
/// (<c>docs/anno117/ANNO117-06-SHADERS.md</c> §6.2/§6.3): <c>c1</c> and <c>c2</c> are constant over the whole cache
/// and <c>c4</c> is not a function of the stored define text (the hash consumes the engine's requested define
/// vector, which is not the stored one — the same limitation as Anno 1800's hash3,
/// <c>docs/anno1800/ANNO1800-06-SHADERS-FXO.md</c> §3.3). What <em>is</em> in the container is the compiled
/// technique set, the shader entry points and the local define vocabulary, and the shipped <c>.fx</c> source of
/// every effect declares its techniques and its material-parameter define lists. This command matches one against
/// the other. Nothing is keyed by a typed name or a table in the repository.
/// </para>
///
/// <para>
/// The match is reported with the candidates and the score, and an ambiguous group is printed as ambiguous instead
/// of being resolved by a tie-break rule. That is the guard the docs ask for: a mapping that cannot be proven from
/// the data is not written down as if it were.
/// </para>
/// </summary>
public static class FxoIdentity117
{
	private const string CachePrefix = "data/shaders/cache/";

	private static readonly Regex TechniquePattern = new(@"\btechnique\s+([A-Za-z_]\w*)", RegexOptions.Compiled);
	private static readonly Regex EntryPointPattern = new(@"Set(?:Vertex|Pixel|Geometry|Hull|Domain|Compute)Shader\s*\(\s*([A-Za-z_]\w*)", RegexOptions.Compiled);
	private static readonly Regex MaterialRefPattern = new(@"MaterialRef\s+[A-Za-z_]\w*\s*\[(.*?)\]\s*;", RegexOptions.Compiled | RegexOptions.Singleline);
	private static readonly Regex IncludePattern = new(@"#include\s+""([^""]+)""", RegexOptions.Compiled);
	private static readonly Regex IdentifierPattern = new(@"[A-Za-z_]\w*", RegexOptions.Compiled);

	public static int Run(string gameFolder, string csvPath)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		using GameFileDatabase database = GameFileDatabase.Open(Directory.Exists(maindata) ? maindata : gameFolder);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);

		EffectSourceSet effects = EffectSourceSet.Read(source);
		Console.WriteLine($"effects  {effects.Count} shipped .fx source(s) parsed");

		SortedDictionary<string, Group> groups = ReadGroups(source, out int failed);
		Console.WriteLine($"containers {groups.Values.Sum(group => group.Files):N0} .fxo in {groups.Count} group(s), {failed} read failure(s)");

		// The engine vocabulary: every local define name no effect's material list claims. A group's local names must
		// be covered by the effect's own material defines plus this set, or the group is not that effect.
		HashSet<string> claimed = new(StringComparer.Ordinal);
		foreach (EffectSource effect in effects.Items)
		{
			claimed.UnionWith(effect.MaterialDefines);
		}
		HashSet<string> engineVocabulary = new(StringComparer.Ordinal);
		foreach (Group group in groups.Values)
		{
			foreach (string local in group.Locals)
			{
				if (!claimed.Contains(local))
				{
					engineVocabulary.Add(local);
				}
			}
		}
		Console.WriteLine($"engine   {engineVocabulary.Count} local define name(s) in no effect's material list");

		int resolved = 0, ambiguous = 0, descriptionOnly = 0, unmatched = 0;
		using StreamWriter csv = new(csvPath);
		csv.WriteLine("group,files,techniques,matched_effect,score,candidates,locals,shaders");
		foreach ((string id, Group group) in groups)
		{
			if (group.Techniques.Count == 0)
			{
				descriptionOnly++;
				csv.WriteLine($"{id},{group.Files},,,\t,,{string.Join(';', group.Locals)},{string.Join(';', group.Shaders)}");
				continue;
			}
			List<EffectSource> candidates = [];
			foreach (EffectSource effect in effects.Items)
			{
				if (!effect.Techniques.IsSupersetOf(group.Techniques))
				{
					continue;
				}
				if (group.Shaders.Count > 0 && !effect.EntryPoints.IsSupersetOf(group.Shaders))
				{
					continue;
				}
				bool covered = true;
				foreach (string local in group.Locals)
				{
					if (!effect.MaterialDefines.Contains(local) && !engineVocabulary.Contains(local))
					{
						covered = false;
						break;
					}
				}
				if (covered)
				{
					candidates.Add(effect);
				}
			}
			IdentityMatch match = Match(
				new ContainerSignature(group.Techniques, group.Shaders, group.Locals),
				candidates.Select(candidate => new EffectSignature(candidate.Name, candidate.MaterialDefines)).ToArray());
			switch (match.Verdict)
			{
				case IdentityVerdict.Resolved:
					resolved++;
					break;
				case IdentityVerdict.Ambiguous:
					ambiguous++;
					break;
				default:
					unmatched++;
					break;
			}
			string verdict = match.Verdict switch
			{
				IdentityVerdict.Resolved => match.Effect!,
				IdentityVerdict.Ambiguous => "AMBIGUOUS",
				_ => "UNMATCHED",
			};
			csv.WriteLine($"{id},{group.Files},\"{string.Join(';', group.Techniques)}\",{verdict},{match.Exclusive + match.Shared},{match.Candidates},\"{string.Join(';', group.Locals)}\",\"{string.Join(';', group.Shaders)}\"");
			if (match.Verdict == IdentityVerdict.Resolved)
			{
				continue;
			}
			Console.WriteLine($"  {verdict,-9} {id}  {group.Files:N0} file(s)  techniques {string.Join(',', group.Techniques)}");
			Console.WriteLine($"            candidates: {match.Candidates}");
		}

		Console.WriteLine($"identity {resolved} group(s) resolved, {ambiguous} ambiguous, {unmatched} unmatched, {descriptionOnly} description-only");
		Console.WriteLine($"csv      {csvPath}");
		return failed == 0 ? 0 : 1;
	}

	/// <summary>One shipped effect: its declared techniques and the material-parameter defines its source claims.</summary>
	private sealed record EffectSource(string Name, HashSet<string> Techniques, HashSet<string> EntryPoints, HashSet<string> MaterialDefines);

	/// <summary>What the containers of one group agree on.</summary>
	internal sealed record ContainerSignature(HashSet<string> Techniques, HashSet<string> Shaders, HashSet<string> Locals);

	/// <summary>What one shipped effect claims, for <see cref="Match"/>.</summary>
	internal sealed record EffectSignature(string Name, HashSet<string> MaterialDefines);

	internal enum IdentityVerdict
	{
		Resolved,
		Ambiguous,
		Unmatched,
	}

	/// <summary>The outcome of one group's match, with the evidence it was decided on.</summary>
	internal sealed record IdentityMatch(IdentityVerdict Verdict, string? Effect, int Exclusive, int Shared, string Candidates)
	{
		/// <summary>A candidate is proven only when one effect claims a define no other candidate claims, or when it is the only candidate.</summary>
		public static IdentityMatch None { get; } = new(IdentityVerdict.Unmatched, null, 0, 0, string.Empty);
	}

	/// <summary>
	/// Scores the candidate effects of one group. A define only one candidate claims is evidence; a define every
	/// candidate claims is not, which is what separates <c>model_plant</c> from <c>model_tree</c> (their headers are
	/// the same two files). Ties stay ambiguous — they are never broken by name order.
	/// </summary>
	internal static IdentityMatch Match(ContainerSignature container, IReadOnlyList<EffectSignature> candidates)
	{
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

	private sealed class EffectSourceSet
	{
		public List<EffectSource> Items { get; } = [];
		public int Count => Items.Count;

		/// <summary>
		/// Every <c>data/shaders/fx/*.fx</c>, parsed with its transitive <c>#include</c> closure: the technique names it
		/// declares and the identifiers its <c>MaterialRef …[…]</c> lists allow.
		/// </summary>
		public static EffectSourceSet Read(ArchiveGameDataSource source)
		{
			Dictionary<string, string> text = new(StringComparer.OrdinalIgnoreCase);
			EffectSourceSet set = new();
			foreach (string path in source.Paths.Where(path => path.StartsWith("data/shaders/fx/", StringComparison.OrdinalIgnoreCase)
				&& path.EndsWith(".fx", StringComparison.OrdinalIgnoreCase)))
			{
				HashSet<string> techniques = new(StringComparer.Ordinal);
				HashSet<string> entryPoints = new(StringComparer.Ordinal);
				HashSet<string> defines = new(StringComparer.Ordinal);
				foreach (string file in Closure(source, path, text))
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
				set.Items.Add(new EffectSource(Path.GetFileNameWithoutExtension(path), techniques, entryPoints, defines));
			}
			return set;
		}

		/// <summary>The file and every shipped file its <c>#include</c>s reach, in discovery order.</summary>
		private static List<string> Closure(ArchiveGameDataSource source, string start, Dictionary<string, string> text)
		{
			List<string> seen = [];
			Queue<string> pending = new();
			pending.Enqueue(start);
			while (pending.Count > 0)
			{
				string path = pending.Dequeue();
				if (seen.Contains(path, StringComparer.OrdinalIgnoreCase) || !source.TryFind(path, out _))
				{
					continue;
				}
				seen.Add(path);
				string body = text.TryGetValue(path, out string? known) ? known : text[path] = Encoding.UTF8.GetString(source.Read(path));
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
	}

	/// <summary>One cache group: everything the containers of one <c>c3</c> agree on.</summary>
	private sealed class Group
	{
		public int Files { get; set; }
		public HashSet<string> Techniques { get; } = new(StringComparer.Ordinal);
		public HashSet<string> Shaders { get; } = new(StringComparer.Ordinal);
		public HashSet<string> Locals { get; } = new(StringComparer.Ordinal);
	}

	private static SortedDictionary<string, Group> ReadGroups(ArchiveGameDataSource source, out int failed)
	{
		string[] files = source.Paths
			.Where(path => path.StartsWith(CachePrefix, StringComparison.OrdinalIgnoreCase) && path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase))
			.ToArray();
		SortedDictionary<string, Group> groups = new(StringComparer.Ordinal);
		int failures = 0;
		int done = 0;
		foreach (string path in files)
		{
			string name = Path.GetFileNameWithoutExtension(path);
			string[] fields = name.Split('_');
			if (fields.Length != 4)
			{
				failures++;
				continue;
			}
			string id = fields[2];
			if (!groups.TryGetValue(id, out Group? group))
			{
				group = new Group();
				groups[id] = group;
			}
			group.Files++;
			try
			{
				FxoDocument document = FxoDocument.Read(source.Read(path), GameProfiles.Anno117.FileDb, path);
				foreach (FxoTechnique technique in document.Techniques)
				{
					group.Techniques.Add(technique.Name);
				}
				group.Shaders.UnionWith(document.ShaderNames);
				foreach (string local in document.LocalDefines)
				{
					group.Locals.Add(local.Split('=')[0]);
				}
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				failures++;
			}
			if (++done % 5000 == 0)
			{
				Console.WriteLine($"  read {done:N0}/{files.Length:N0} container(s)");
			}
		}
		failed = failures;
		return groups;
	}
}
