using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;

namespace IslandEditor.Viewer;

/// <summary>
/// The game's own precompiled shader cache, written by the running game into
/// <c>&lt;Documents&gt;\&lt;game&gt;\shaders\precompiled\*.fxo</c>.
///
/// <para>
/// The archive ships one <c>.fxo</c> per (global defines × local defines) build; the running game
/// writes the ones it actually compiled on this machine.  That folder is the engine's own record of
/// which variant it used, so it is read before the archive's compile-time set: same effect hash2,
/// same global-defines filter, and the local-define set resolves to the file the game ran.
/// </para>
/// </summary>
internal static class GameShaderCache
{
	private static readonly Dictionary<string, string[]> ByHash2 = new(StringComparer.OrdinalIgnoreCase);
	private static string? _root;

	/// <summary>Resolves the session game's cache folder and installs the FXO variant lookup.</summary>
	public static void Install(GameId game)
	{
		string folder = game == GameId.Anno117 ? "Anno 117 - Pax Romana" : "Anno 1800";
		string root = Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
			folder,
			"shaders",
			"precompiled");
		ByHash2.Clear();
		if (!Directory.Exists(root))
		{
			FxoFamily.ExtraVariants = null;
			_root = null;
			Console.WriteLine($"shaders: no precompiled cache at {root}; the archive's .fxo variants are used");
			return;
		}
		int files = 0;
		foreach (string path in Directory.EnumerateFiles(root, "*.fxo"))
		{
			// <global-defines hash>_<effect hash2>_<local-defines hash>.fxo
			string[] parts = Path.GetFileNameWithoutExtension(path).Split('_');
			if (parts.Length < 3)
			{
				continue;
			}
			if (!ByHash2.TryGetValue(parts[1], out string[]? list))
			{
				ByHash2[parts[1]] = list = [];
			}
			ByHash2[parts[1]] = [.. list, path];
			files++;
		}
		_root = root;
		FxoFamily.ExtraVariants = hash2 => ByHash2.TryGetValue(hash2, out string[]? paths) ? paths : [];
		Console.WriteLine($"shaders: the game's own precompiled cache {root}: {files} .fxo variant(s) over {ByHash2.Count} effect(s); a local-define set the game compiled resolves to that file, not the archive's");
	}

	/// <summary>The cache path an effect's variant came from, or null when it came from the archive.</summary>
	public static string? Origin(string path) =>
		_root != null && path.StartsWith(_root, StringComparison.OrdinalIgnoreCase) ? "precompiled cache" : null;
}
