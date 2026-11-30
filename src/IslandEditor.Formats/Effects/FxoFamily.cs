using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IslandEditor.Formats.Effects;

/// <summary>
/// One effect's shipped Anno 1800 <c>.fxo</c> variants, indexed by their own <c>GlobalDefines</c> and
/// <c>LocalDefines</c>. The defines are read out of the files, so a material's variant is found by comparing
/// define sets; nothing about the filename hash is computed except <c>hash2</c>, the MD5 of the shipped <c>.fx</c>.
/// </summary>
public sealed class FxoFamily
{
	private readonly Dictionary<string, string> _pathByLocals = new(StringComparer.Ordinal);
	private readonly Dictionary<string, string[]> _localsByLocals = new(StringComparer.Ordinal);

	/// <summary>Every local define name this family uses, without <c>=</c>.</summary>
	public IReadOnlySet<string> Vocabulary { get; }

	public int Variants => _pathByLocals.Count;

	/// <summary>
	/// Each kept variant with the local defines it was compiled with, so a caller can select a
	/// variant by a define the engine sets (<c>water_ocean.fx</c> ships one family with and one
	/// without <c>PHYSICAL_WAVES_ENABLED</c>) instead of guessing the whole set. One entry per
	/// distinct local-define set, in load order.
	/// </summary>
	public IReadOnlyList<(string Path, IReadOnlyList<string> Locals)> LocalSets =>
		_pathByLocals.Select(pair => (pair.Value, (IReadOnlyList<string>)_localsByLocals[pair.Key])).ToArray();

	private FxoFamily(IEnumerable<(string Path, string[] Locals)> variants)
	{
		HashSet<string> vocabulary = new(StringComparer.Ordinal);
		foreach ((string path, string[] locals) in variants)
		{
			foreach (string local in locals)
			{
				vocabulary.Add(local);
			}
			_pathByLocals[Key(locals)] = path;
			_localsByLocals[Key(locals)] = locals;
		}
		Vocabulary = vocabulary;
	}

	/// <summary>
	/// A family built from variants another index already enumerated (Anno 117's cache needs a read to know a
	/// variant's defines, so its <see cref="FxoIndex117"/> supplies the rows). Keys are the local define sets, as in
	/// <see cref="Load"/>.
	/// </summary>
	public static FxoFamily FromVariants(IEnumerable<(string Path, IReadOnlyList<string> Locals)> variants)
	{
		ArgumentNullException.ThrowIfNull(variants);
		// The same normalisation FxoFamily.Load applies to an index line: drop empty entries and trim the
		// trailing '=' of a name-only define. Anno 117's containers write an empty-valued define as
		// "NAME=" (FxoDocument.LocalDefines), while the selector builds bare names; without this trim no
		// 117 variant key can ever equal a requested set.
		return new FxoFamily(variants.Select(variant => (variant.Path, variant.Locals
			.Where(local => local.Length > 0)
			.Select(local => local.TrimEnd('='))
			.ToArray())));
	}

	private static string Key(IEnumerable<string> locals) => string.Join(';', locals.Distinct(StringComparer.Ordinal).OrderBy(name => name, StringComparer.Ordinal));

	/// <summary>
	/// Every value the shipped variants give the local define <paramref name="name"/> (<c>NAME=VALUE</c> entries of
	/// <see cref="Vocabulary"/>), sorted; empty when no variant carries it with a value.
	/// </summary>
	public IReadOnlyList<string> ValuesOf(string name) => Vocabulary
		.Where(local => local.Length > name.Length + 1 && local[name.Length] == '=' && local.StartsWith(name, StringComparison.Ordinal))
		.Select(local => local[(name.Length + 1)..])
		.OrderBy(value => value, StringComparer.Ordinal)
		.ToArray();

	/// <summary>The variant built with exactly these local defines, or null when none shipped.</summary>
	public string? Find(IEnumerable<string> locals) => _pathByLocals.GetValueOrDefault(Key(locals));

	/// <summary>A line of the index file: path, tab, globals joined with ';', tab, locals joined with ';'.</summary>
	internal static string IndexLine(string path, FxoDocument document) =>
		$"{path}\t{string.Join(';', document.GlobalDefines)}\t{string.Join(';', document.LocalDefines)}";

	/// <summary>
	/// Optional machine-local source of variants the running game wrote itself
	/// (<c>&lt;Documents&gt;\&lt;game&gt;\shaders\precompiled\*.fxo</c>).  It is keyed by the effect's
	/// hash2 and its variants are appended after the archive's, so an identical local-define set
	/// resolves to the file the game actually ran on this machine.
	/// </summary>
	public static Func<string, IReadOnlyList<string>>? ExtraVariants { get; set; }

	/// <summary>
	/// Loads the family, reusing <paramref name="indexPath"/> when it exists. <paramref name="globals"/> selects the
	/// device and quality build; only variants it accepts are kept.
	/// </summary>
	public static FxoFamily Load(string hash2, IEnumerable<string> paths, Func<string, byte[]> read, Func<string, FxoDocument> parse, string indexPath, Func<IReadOnlySet<string>, bool> globals)
	{
		string[] lines;
		if (File.Exists(indexPath))
		{
			lines = File.ReadAllLines(indexPath);
		}
		else
		{
			lines = paths
				.Where(path => path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase)
					&& string.Equals(Path.GetFileNameWithoutExtension(path).Split('_')[1], hash2, StringComparison.OrdinalIgnoreCase))
				.Select(path => IndexLine(path, parse(path)))
				.ToArray();
			Directory.CreateDirectory(Path.GetDirectoryName(indexPath)!);
			File.WriteAllLines(indexPath, lines);
		}
		List<(string, string[])> kept = [];
		foreach (string line in lines)
		{
			string[] fields = line.Split('\t');
			if (fields.Length == 3 && globals(new HashSet<string>(fields[1].Split(';'), StringComparer.Ordinal)))
			{
				kept.Add((fields[0], fields[2].Split(';', StringSplitOptions.RemoveEmptyEntries).Select(local => local.TrimEnd('=')).ToArray()));
			}
		}
		if (ExtraVariants is { } extras)
		{
			foreach (string path in extras(hash2) ?? [])
			{
				FxoDocument document;
				try
				{
					document = parse(path);
				}
				catch (IOException)
				{
					continue;
				}
				if (globals(new HashSet<string>(document.GlobalDefines, StringComparer.Ordinal)))
				{
					kept.Add((path, document.LocalDefines.Where(local => local.Length > 0).Select(local => local.TrimEnd('=')).ToArray()));
				}
			}
		}
		return new FxoFamily(kept);
	}
}
