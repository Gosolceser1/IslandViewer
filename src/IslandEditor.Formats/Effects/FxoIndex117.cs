using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using IslandEditor.Core.Games;
using System.Text;

namespace IslandEditor.Formats.Effects;

/// <summary>One container of an Anno 117 <c>.fxo</c> group, as the index stores it.</summary>
/// <param name="Path">Archive path of the container.</param>
/// <param name="Group">The <c>c3</c> field of the cache name — one per effect group.</param>
/// <param name="Globals">The container's <c>GlobalDefines</c>, <c>NAME=VALUE</c>, joined with <c>;</c>.</param>
/// <param name="Locals">The container's <c>LocalDefines</c>, <c>NAME=VALUE</c>, joined with <c>;</c>.</param>
/// <param name="Shaders">Its compiled entry points, joined with <c>;</c>.</param>
/// <param name="Techniques">Its compiled technique names, joined with <c>;</c>.</param>
public sealed record FxoVariant117(string Path, string Group, string Globals, string Locals, string Shaders, string Techniques)
{
	public IReadOnlySet<string> GlobalSet() => Split(Globals);

	public string[] LocalDefines() => Split(Locals).ToArray();

	public static HashSet<string> Split(string text) =>
		text.Length == 0 ? new(StringComparer.Ordinal) : new HashSet<string>(text.Split(';'), StringComparer.Ordinal);
}

/// <summary>One <c>c3</c> group: what its containers agree on, and which effect it was matched to.</summary>
public sealed record FxoGroup117(string Id, int Files, IReadOnlyList<string> Techniques, IReadOnlyList<string> Shaders, IReadOnlyList<string> Locals, IdentityMatch Match);

/// <summary>
/// The Anno 117 compiled-effect cache, indexed by reading every container: which effect each <c>c3</c> group is, what
/// the group's variants are, and which local define names only the engine supplies.
///
/// <para>
/// The index exists because the cache name cannot be recomputed: <c>c1</c>/<c>c2</c> are build stamps, and
/// <c>c4</c> is not a function of the stored define text (<c>docs/anno117/ANNO117-06-SHADERS.md</c> §6.1b measured
/// 1,242 define sets mapping to more than one <c>c4</c>). Reading is the only way to know a variant, so it is done
/// once and cached next to the viewer's other derived data, keyed by the install's index hash.
/// </para>
/// </summary>
public sealed class FxoIndex117
{
	/// <summary>First line of a cache file written by this type; a file without it is not ours.</summary>
	public const string Magic = "#fxo-index-117";

	/// <summary>
	/// Layout version on the first line. A cache written by an older build is rebuilt instead of being read with the
	/// current field layout — a silent misparse of a derived file would be a wrong answer, not a slow one.
	/// </summary>
	public const int MagicVersion = 2;

	private static readonly StringComparer Exact = StringComparer.Ordinal;

	private readonly Dictionary<string, FxoVariant117> _variantsByPath = new(Exact);
	private readonly Dictionary<string, FxoGroup117> _groupsById = new(Exact);

	private FxoIndex117(
		string key,
		IReadOnlyList<FxoVariant117> variants,
		IReadOnlyList<FxoGroup117> groups,
		IReadOnlyDictionary<string, IdentityMatch> effects,
		IReadOnlySet<string> engineLocals)
	{
		Key = key;
		Variants = variants;
		Groups = groups;
		Effects = effects;
		EngineLocals = engineLocals;
		foreach (FxoVariant117 variant in variants)
		{
			_variantsByPath[variant.Path] = variant;
		}
		foreach (FxoGroup117 group in groups)
		{
			_groupsById[group.Id] = group;
		}
	}

	/// <summary>The install identity the index was built for (the game's own index hash).</summary>
	public string Key { get; }

	public IReadOnlyList<FxoVariant117> Variants { get; }

	/// <summary>Every <c>c3</c> group with its match verdict.</summary>
	public IReadOnlyList<FxoGroup117> Groups { get; }

	/// <summary>Effect name → the group it was resolved to (or the ambiguity, with its candidates).</summary>
	public IReadOnlyDictionary<string, IdentityMatch> Effects { get; }

	/// <summary>Local define names no shipped effect's material list claims; the engine supplies them.</summary>
	public IReadOnlySet<string> EngineLocals { get; }

	public FxoVariant117? Find(string path) => _variantsByPath.GetValueOrDefault(path);

	public FxoGroup117? Group(string id) => _groupsById.GetValueOrDefault(id);

	/// <summary>
	/// Loads the cached index when it was built for this install, and otherwise reads every container once and writes
	/// the cache. <paramref name="paths"/> and <paramref name="read"/> are the archive; nothing is read from outside
	/// the game's own <c>maindata</c>.
	/// </summary>
	public static FxoIndex117 BuildOrLoad(
		string key,
		IEnumerable<string> paths,
		Func<string, byte[]> read,
		GameFileDbFormat format,
		string cachePath,
		Action<string>? log = null)
	{
		ArgumentNullException.ThrowIfNull(key);
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(read);
		ArgumentNullException.ThrowIfNull(format);
		ArgumentNullException.ThrowIfNull(cachePath);
		if (File.Exists(cachePath))
		{
			try
			{
				FxoIndex117 cached = Parse(File.ReadLines(cachePath));
				if (string.Equals(cached.Key, key, StringComparison.Ordinal))
				{
					log?.Invoke($"shader cache index: {cached.Variants.Count:N0} container(s), {cached.Effects.Count} effect(s) from {cachePath}");
					return cached;
				}
				log?.Invoke($"shader cache index: {cachePath} was built for another install (key changed); rebuilding");
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				log?.Invoke($"shader cache index: {cachePath} is unreadable ({exception.GetType().Name}: {exception.Message}); rebuilding");
			}
		}
		FxoIndex117 built = Build(key, paths, read, format, log);
		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(cachePath))!);
		string temporary = cachePath + ".tmp";
		using (StreamWriter writer = new(temporary, false, new UTF8Encoding(false)))
		{
			built.Save(writer);
		}
		File.Move(temporary, cachePath, true);
		log?.Invoke($"shader cache index: {built.Variants.Count:N0} container(s), {built.Effects.Count} effect(s) written to {cachePath}");
		return built;
	}

	/// <summary>Reads every container and resolves the effect of every group. No sample.</summary>
	public static FxoIndex117 Build(
		string key,
		IEnumerable<string> paths,
		Func<string, byte[]> read,
		GameFileDbFormat format,
		Action<string>? log = null)
	{
		ArgumentNullException.ThrowIfNull(paths);
		ArgumentNullException.ThrowIfNull(read);
		ArgumentNullException.ThrowIfNull(format);
		string[] pathList = paths as string[] ?? paths.ToArray();
		HashSet<string> known = new(paths, Exact);
		List<EffectSignature> effects = [];
		foreach (string path in pathList.Where(path => path.StartsWith("data/shaders/fx/", StringComparison.OrdinalIgnoreCase)
			&& path.EndsWith(".fx", StringComparison.OrdinalIgnoreCase)).OrderBy(path => path, Exact))
		{
			effects.Add(FxoIdentity.ReadEffect(path, known.Contains, read));
		}
		string[] containers = pathList
			.Where(path => path.StartsWith("data/shaders/cache/", StringComparison.OrdinalIgnoreCase) && path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase))
			.OrderBy(path => path, Exact)
			.ToArray();
		List<FxoVariant117> variants = new(containers.Length);
		Dictionary<string, (HashSet<string> Techniques, HashSet<string> Shaders, HashSet<string> Locals)> groups = new(Exact);
		int failed = 0;
		int done = 0;
		foreach (string path in containers)
		{
			string name = Path.GetFileNameWithoutExtension(path);
			string[] fields = name.Split('_');
			if (fields.Length != 4)
			{
				failed++;
				continue;
			}
			string groupId = fields[2];
			try
			{
				FxoDocument document = FxoDocument.Read(read(path), format, path);
				string techniques = string.Join(';', document.Techniques.Select(technique => technique.Name).Distinct().OrderBy(name => name, Exact));
				string shaders = string.Join(';', document.ShaderNames.Distinct().OrderBy(name => name, Exact));
				string locals = string.Join(';', document.LocalDefines.Distinct().OrderBy(name => name, Exact));
				string globals = string.Join(';', document.GlobalDefines.OrderBy(name => name, Exact));
				variants.Add(new FxoVariant117(path, groupId, globals, locals, shaders, techniques));
				if (!groups.TryGetValue(groupId, out var group))
				{
					group = (new(Exact), new(Exact), new(Exact));
					groups[groupId] = group;
				}
				foreach (string technique in FxoVariant117.Split(techniques))
				{
					group.Techniques.Add(technique);
				}
				foreach (string shader in FxoVariant117.Split(shaders))
				{
					group.Shaders.Add(shader);
				}
				foreach (string local in FxoVariant117.Split(locals))
				{
					group.Locals.Add(local.Split('=')[0]);
				}
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				failed++;
			}
			if (log != null && ++done % 5000 == 0)
			{
				log($"shader cache index: read {done:N0}/{containers.Length:N0} container(s)");
			}
		}

		// The engine supplies every local define no effect's material list claims (per-object flags, bone counts …).
		HashSet<string> claimed = new(effects.SelectMany(effect => effect.MaterialDefines), Exact);
		HashSet<string> engineLocals = new(Exact);
		foreach (var group in groups.Values)
		{
			foreach (string local in group.Locals)
			{
				if (!claimed.Contains(local))
				{
					engineLocals.Add(local);
				}
			}
		}

		// Resolve each group, then invert it to effect → group.
		List<FxoGroup117> groupRecords = [];
		Dictionary<string, IdentityMatch> effectMatches = new(Exact);
		foreach ((string groupId, var group) in groups.OrderBy(pair => pair.Key, Exact))
		{
			IdentityMatch match = IdentityMatch.None;
			if (group.Techniques.Count > 0)
			{
				List<EffectSignature> candidates = [];
				foreach (EffectSignature effect in effects)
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
						if (!effect.MaterialDefines.Contains(local) && !engineLocals.Contains(local))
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
				match = FxoIdentity.Match(new ContainerSignature(group.Techniques, group.Shaders, group.Locals), candidates);
			}
			groupRecords.Add(new FxoGroup117(
				groupId,
				variants.Count(variant => string.Equals(variant.Group, groupId, StringComparison.Ordinal)),
				group.Techniques.OrderBy(name => name, Exact).ToArray(),
				group.Shaders.OrderBy(name => name, Exact).ToArray(),
				group.Locals.OrderBy(name => name, Exact).ToArray(),
				match));
			if (match.Verdict == IdentityVerdict.Resolved && match.Effect != null)
			{
				effectMatches[match.Effect] = new IdentityMatch(IdentityVerdict.Resolved, groupId, match.Exclusive, match.Shared, match.Candidates);
			}
			else
			{
				// An ambiguous group cannot be assigned to any single effect; record it against every candidate so a
				// later request reports the ambiguity instead of silently picking the first.
				foreach (string candidate in match.Candidates.Split('|').Where(text => text.Length > 0).Select(text => text.Split(':')[0]))
				{
					effectMatches.TryAdd(candidate, new IdentityMatch(IdentityVerdict.Ambiguous, null, match.Exclusive, match.Shared, match.Candidates));
				}
			}
		}
		log?.Invoke($"shader cache index: {variants.Count:N0} container(s) in {groups.Count} group(s), {failed} read failure(s); "
			+ $"{groupRecords.Count(group => group.Match.Verdict == IdentityVerdict.Resolved)} group(s) resolved, "
			+ $"{groupRecords.Count(group => group.Match.Verdict == IdentityVerdict.Ambiguous)} ambiguous, "
			+ $"{groupRecords.Count(group => group.Match.Verdict == IdentityVerdict.Unmatched)} unmatched");
		return new FxoIndex117(key, variants, groupRecords, effectMatches, engineLocals);
	}

	/// <summary>Reads a cache file back. Throws when the first line is not this type's.</summary>
	public static FxoIndex117 Parse(IEnumerable<string> lines)
	{
		ArgumentNullException.ThrowIfNull(lines);
		using IEnumerator<string> reader = lines.GetEnumerator();
		if (!reader.MoveNext() || !reader.Current.StartsWith(Magic, StringComparison.Ordinal))
		{
			throw new InvalidDataException($"not an Anno 117 effect index (expected a '{Magic}' header)");
		}
		string[] header = reader.Current.TrimEnd('\r').Split('\t');
		if (header.Length < 2 || !int.TryParse(header[1], out int version) || version != MagicVersion)
		{
			throw new InvalidDataException($"Anno 117 effect index layout {header.ElementAtOrDefault(1)} is not {MagicVersion}; rebuilding");
		}
		string key = string.Empty;
		List<FxoVariant117> variants = [];
		List<FxoGroup117> groups = [];
		Dictionary<string, IdentityMatch> effects = new(Exact);
		HashSet<string> engineLocals = new(Exact);
		while (reader.MoveNext())
		{
			string line = reader.Current.TrimEnd('\r');
			if (line.Length == 0 || line[0] != '#')
			{
				continue;
			}
			string[] fields = line.Split('\t');
			switch (fields[0])
			{
				case "#key" when fields.Length >= 2:
					key = fields[1];
					break;
				case "#engine" when fields.Length >= 2:
					engineLocals = FxoVariant117.Split(fields[1]);
					break;
				case "#effect" when fields.Length >= 7:
					effects[fields[1]] = new IdentityMatch(
						Enum.Parse<IdentityVerdict>(fields[2], ignoreCase: false),
						fields[3].Length == 0 ? null : fields[3],
						int.TryParse(fields[4], CultureInfo.InvariantCulture, out int effectExclusive) ? effectExclusive : 0,
						int.TryParse(fields[5], CultureInfo.InvariantCulture, out int effectShared) ? effectShared : 0,
						fields[6]);
					break;
				case "#group" when fields.Length >= 11:
					groups.Add(new FxoGroup117(
						fields[1],
						int.TryParse(fields[2], CultureInfo.InvariantCulture, out int files) ? files : 0,
						SplitList(fields[3]),
						SplitList(fields[4]),
						SplitList(fields[5]),
						new IdentityMatch(
							Enum.Parse<IdentityVerdict>(fields[6], ignoreCase: false),
							fields[7].Length == 0 ? null : fields[7],
							int.TryParse(fields[8], CultureInfo.InvariantCulture, out int groupExclusive) ? groupExclusive : 0,
							int.TryParse(fields[9], CultureInfo.InvariantCulture, out int groupShared) ? groupShared : 0,
							fields[10])));
					break;
				case "#variant" when fields.Length >= 7:
					variants.Add(new FxoVariant117(fields[1], fields[2], fields[3], fields[4], fields[5], fields[6]));
					break;
			}
		}
		return new FxoIndex117(key, variants, groups, effects, engineLocals);
	}

	private static string[] SplitList(string text) => text.Length == 0 ? [] : text.Split(';');

	/// <summary>Writes the cache file. One line per container; a path, a group and four joined name lists.</summary>
	public void Save(TextWriter writer)
	{
		ArgumentNullException.ThrowIfNull(writer);
		writer.WriteLine($"{Magic}\t{MagicVersion}");
		writer.WriteLine($"#key\t{Key}");
		writer.WriteLine($"#engine\t{string.Join(';', EngineLocals.OrderBy(name => name, Exact))}");
		foreach ((string name, IdentityMatch match) in Effects.OrderBy(pair => pair.Key, Exact))
		{
			writer.WriteLine($"#effect\t{name}\t{match.Verdict}\t{match.Effect ?? string.Empty}\t{match.Exclusive}\t{match.Shared}\t{match.Candidates}");
		}
		foreach (FxoGroup117 group in Groups)
		{
			writer.WriteLine($"#group\t{group.Id}\t{group.Files}\t{string.Join(';', group.Techniques)}\t{string.Join(';', group.Shaders)}"
				+ $"\t{string.Join(';', group.Locals)}\t{group.Match.Verdict}\t{group.Match.Effect ?? string.Empty}"
				+ $"\t{group.Match.Exclusive}\t{group.Match.Shared}\t{group.Match.Candidates}");
		}
		foreach (FxoVariant117 variant in Variants)
		{
			writer.WriteLine($"#variant\t{variant.Path}\t{variant.Group}\t{variant.Globals}\t{variant.Locals}\t{variant.Shaders}\t{variant.Techniques}");
		}
	}
}




