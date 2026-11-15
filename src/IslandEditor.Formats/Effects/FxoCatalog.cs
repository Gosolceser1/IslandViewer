using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace IslandEditor.Formats.Effects;

/// <summary>
/// Finds a compiled shader entry point in the game's <c>.fxo</c> cache.
///
/// The cache holds 605,409 files in <c>maindata</c>, so a launch cannot scan it every time: the
/// first lookup writes the matches to <c>cachePath</c> and later launches read that file. The cache
/// only records what the scan saw (path, entry, bytecode offset and size); it never invents an
/// effect that was not there.
/// </summary>
public static class FxoCatalog
{
	/// <summary>One located compiled shader.</summary>
	public sealed record Match(string Path, string EntryPoint, int Size, int Offset);

	/// <summary>
	/// Locates every <c>.fxo</c> that carries one of <paramref name="entryPoints"/>.
	/// </summary>
	/// <param name="paths">Every archive path (the caller's index).</param>
	/// <param name="read">Reads one archive path to bytes.</param>
	/// <param name="entryPoints">Entry-point names to keep, e.g. <c>vsWaterFFT</c>.</param>
	/// <param name="cachePath">Where the matches are remembered between runs.</param>
	/// <param name="progress">Optional progress callback (files scanned).</param>
	public static IReadOnlyList<Match> Locate(
		IEnumerable<string> paths,
		Func<string, byte[]> read,
		IReadOnlyCollection<string> entryPoints,
		string cachePath,
		Action<int>? progress = null)
	{
		HashSet<string> wanted = new(entryPoints, StringComparer.Ordinal);

		// A cache written for a different entry-point set cannot answer this query.
		IReadOnlyList<Match>? cached = ReadCache(cachePath, wanted);
		if (cached != null)
		{
			return cached;
		}

		List<Match> matches = [];
		int scanned = 0;
		foreach (string path in paths)
		{
			if (!path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			scanned++;
			if (progress != null && scanned % 5000 == 0)
			{
				progress(scanned);
			}
			byte[] data;
			try
			{
				data = read(path);
			}
			catch (IOException)
			{
				continue;
			}
			FxoEffectFile effect = FxoEffect.Read(data);
			foreach (FxoShader shader in effect.Shaders)
			{
				if (shader.Dxbc != null && wanted.Contains(shader.EntryPoint))
				{
					matches.Add(new Match(path, shader.EntryPoint, shader.Dxbc.Length, IndexOf(data, shader.Dxbc)));
				}
			}
		}

		WriteCache(cachePath, wanted, matches);
		return matches;
	}

	/// <summary>Reads one located shader's DXBC bytecode back out of the archive.</summary>
	public static byte[] Load(Func<string, byte[]> read, Match match, string cachePath)
	{
		FxoShader? shader = FxoEffect.Read(read(match.Path)).Find(match.EntryPoint);
		if (shader?.Dxbc == null)
		{
			throw new InvalidDataException(
				$"{match.Path} no longer carries a compiled '{match.EntryPoint}' (the shader cache changed); cached index '{cachePath}' is stale");
		}
		return shader.Dxbc;
	}

	private static int IndexOf(byte[] haystack, byte[] needle)
	{
		return haystack.AsSpan().IndexOf(needle);
	}

	private static IReadOnlyList<Match>? ReadCache(string cachePath, HashSet<string> wanted)
	{
		if (!File.Exists(cachePath))
		{
			return null;
		}
		List<Match> matches = [];
		HashSet<string> cachedEntries = new(StringComparer.Ordinal);
		foreach (string line in File.ReadLines(cachePath))
		{
			if (line.Length == 0 || line[0] == '#')
			{
				continue;
			}
			string[] parts = line.Split('\t');
			if (parts.Length != 4
				|| !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int size)
				|| !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int offset))
			{
				return null;
			}
			cachedEntries.Add(parts[1]);
			if (wanted.Contains(parts[1]))
			{
				matches.Add(new Match(parts[0], parts[1], size, offset));
			}
		}
		// The cache only answers a query when it was built for the same entry-point set.
		return cachedEntries.SetEquals(wanted) ? matches : null;
	}

	private static void WriteCache(string cachePath, HashSet<string> entries, IReadOnlyList<Match> matches)
	{
		string? directory = Path.GetDirectoryName(cachePath);
		if (!string.IsNullOrEmpty(directory))
		{
			Directory.CreateDirectory(directory);
		}
		StringBuilder text = new();
		text.Append("# entry-points: ").AppendJoin(',', entries.Order(StringComparer.Ordinal)).Append('\n');
		foreach (Match match in matches.OrderBy(m => m.Path, StringComparer.Ordinal).ThenBy(m => m.EntryPoint, StringComparer.Ordinal))
		{
			text.Append(match.Path).Append('\t')
				.Append(match.EntryPoint).Append('\t')
				.Append(match.Size.ToString(CultureInfo.InvariantCulture)).Append('\t')
				.Append(match.Offset.ToString(CultureInfo.InvariantCulture)).Append('\n');
		}
		File.WriteAllText(cachePath, text.ToString(), Encoding.UTF8);
	}
}
