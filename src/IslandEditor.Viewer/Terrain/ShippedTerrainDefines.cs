using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Values the Anno 1800 engine writes into its terrain effect as local defines, read from the shipped compiled
/// variants of the island's own terrain effect - not typed into a profile.
///
/// <para>The effect is the material set's <c>ShaderType</c> index into the engine's table <c>0x1451f56f0</c>
/// (<see cref="Effects"/>). Its variants are the <c>data/shaders/cache/&lt;hash1&gt;_&lt;hash2&gt;_&lt;hash3&gt;.fxo</c> whose
/// hash2 is the MD5 of the shipped <c>.fx</c> (<see cref="FxoFamily"/>). The engine formats
/// <c>TERRAIN_BAKED_TEX_SIZE</c> with its value into the local define set (<c>FUN_141da5990</c>; the name is
/// registered at <c>0x141e09d10</c>), so every shipped variant states the size it was compiled for. Measured
/// 2026-11-24 (<c>SequenceCore --fxo-audit</c>, 56,832 <c>.fxo</c>, 0 failed): the 288 variants of each of
/// terrain / terrain_arctic / terrain_africa all carry <c>TERRAIN_BAKED_TEX_SIZE=512</c>, and no other effect
/// carries the define.</para>
///
/// <para>One value across the family is the answer. Several values mean the engine chooses one by a setting
/// that is not traced, and none means the family does not state it: both print <c>NOT FOUND</c> and return
/// null, never a stand-in.</para>
/// </summary>
internal static class ShippedTerrainDefines
{
	/// <summary>
	/// The engine's terrain effect table <c>PTR_u_data_shaders_fx_terrain_fx_1451f56f0</c> (index = material set
	/// <c>ShaderType</c>), read from Anno1800.exe at run time: a null-terminated array of pointers to UTF-16 effect paths,
	/// returned as effect names (path without folder or extension). Empty when the exe cannot be read.
	/// </summary>
	public static string[] Effects => _effects ??= ReadEffects();

	private static string[]? _effects;

	/// <summary>The full archive paths of <see cref="Effects"/> (same order), as the exe table spells them with '/' separators.</summary>
	public static string[] EffectPaths { get { _ = Effects; return _effectPaths ?? []; } }

	private static string[]? _effectPaths;

	private static string[] ReadEffects()
	{
		const ulong Table = 0x1451f56f0;
		List<string> names = [];
		List<string> paths = [];
		if (GameExecutable.Anno1800 is not { } exe)
		{
			Log.NotFound(NotFoundCode, "terrain.effects", "terrain effect table 0x1451f56f0: Anno1800.exe is not open (yet); no terrain effect can be chosen");
			return [];
		}
		for (int i = 0; i < 64; i++)
		{
			if (exe.Read(Table + (ulong)(8 * i), 8, out _) is not { } raw)
			{
				break;
			}
			ulong pointer = BitConverter.ToUInt64(raw, 0);
			if (pointer == 0)
			{
				break;
			}
			if (EngineConstant.WideString(pointer, $"TerrainEffect{i}") is not { Length: > 0 } path)
			{
				break;
			}
			paths.Add(path.Replace('\\', '/'));
			names.Add(Path.GetFileNameWithoutExtension(paths[^1]));
		}
		if (names.Count == 0)
		{
			Log.NotFound(NotFoundCode, "terrain.effects", "terrain effect table 0x1451f56f0 holds no readable path; no terrain effect can be chosen");
			return [];
		}
		Log.Info("terrain.effects", $"terrain  effects by ShaderType from Anno1800.exe 0x1451f56f0: {string.Join(", ", names.Select((n, i) => $"{i}={n}"))}");
		_effectPaths = [.. paths];
		_effects = [.. names];
		return _effects;
	}

	public const string BakedTexSizeDefine = "TERRAIN_BAKED_TEX_SIZE";

	private const string NotFoundCode = "NF-TERRAIN-BAKE-SIZE";

	/// <summary>The index file <see cref="FxoFamily.Load"/> caches the family's defines in, keyed by hash2.</summary>
	public static string IndexPath(string hash2) => Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo-index-{hash2}.tsv");

	/// <summary>
	/// The shipped <c>TERRAIN_BAKED_TEX_SIZE</c> of the terrain effect <paramref name="shaderType"/> selects, or null
	/// (printed) when the source ships no such effect or its variants do not state exactly one size.
	/// </summary>
	public static int? BakedTexSize(IGameDataSource source, int? shaderType, out string provenance)
	{
		provenance = "";
		if (shaderType is not { } type || type < 0 || type >= Effects.Length)
		{
			Log.NotFound(NotFoundCode, "terrain.baked_tex_size", $"{BakedTexSizeDefine}: the material set's ShaderType ({shaderType?.ToString() ?? "absent"}) selects no terrain effect 0..{Effects.Length - 1}, so the shipped size cannot be read");
			return null;
		}
		string effect = Effects[type];
		string fx = EffectPaths[type];
		if (!source.TryFind(fx, out _))
		{
			Log.NotFound(NotFoundCode, "terrain.baked_tex_size", $"{BakedTexSizeDefine}: this data source ships no {fx}, so the {effect} variants cannot be identified (hash2 = MD5 of the .fx)");
			return null;
		}
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(fx)));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), IndexPath(hash2), _ => true);
		IReadOnlyList<string> values = family.ValuesOf(BakedTexSizeDefine);
		if (values.Count != 1 || !int.TryParse(values[0], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int size) || size <= 0)
		{
			Log.NotFound(NotFoundCode, "terrain.baked_tex_size", $"{BakedTexSizeDefine}: the {family.Variants} shipped {effect} local define set(s) state {(values.Count == 0 ? "no value" : string.Join(", ", values))}; {(values.Count > 1 ? "the engine's choice between them is not traced" : "no size can be read")}");
			return null;
		}
		provenance = $"{BakedTexSizeDefine}={size} in all {family.Variants} shipped {effect} local define set(s) (data/shaders/cache/*_{hash2.ToLowerInvariant()}_*.fxo LocalDefines)";
		return size;
	}
}
