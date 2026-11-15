using System.Collections.Concurrent;
using System.Text;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// Loads compiled shader bytecode out of the game's <c>.fxo</c> cache and keeps it for the session.
///
/// The cache is 605,409 files, so the first request scans once and records the matches in a small
/// index under <c>%TEMP%\IslandEditor</c>; later requests are dictionary lookups. The scan reads the
/// shipped bytes through <see cref="FxoCatalog"/> — no bytecode is synthesised here.
/// </summary>
internal sealed class ShippedShaderStore
{
	/// <summary>Every entry point the viewer can bind today.</summary>
	private static readonly string[] Wanted =
	[
		"vs_max",
		"psBakeSplat",
		"psBakeGritSplat",
		"vsGenerateMip",
		"psGenerateMip",
		"csCompressBC1",
		"csCompressBC4",
		"vsWaterFFT",
		"psWaterFFT",
		// The FFT ocean simulation (water_ocean.fx:1033-1250). The viewer binds the engine's own
		// bytecode for the compute chain instead of porting it: csInitWaveHeightMap and
		// csUpdateWaveSpectrum build H0(k)/H(t), the two radix-8 passes run the 512^2 complex FFT,
		// csOceanFFTWrapUp writes the choppy displacement map, and the two gradient passes fold the
		// large and small wave gradient maps. Every constant they read is named in
		// docs/anno1800/engine/WATER-FFT-PORT.md.
		"csInitWaveHeightMap",
		"csUpdateWaveSpectrum",
		"csRadix008A_1",
		"csRadix008A_2",
		"csOceanFFTWrapUp",
		"csOceanGradients",
		"csOceanGradients2",
	];

	private readonly IGameDataSource _source;
	private readonly string _cachePath;
	private readonly ConcurrentDictionary<string, byte[]?> _loaded = new(StringComparer.Ordinal);
	private readonly object _gate = new();
	private Dictionary<string, FxoCatalog.Match>? _index;
	private bool _scanned;

	/// <summary>True when the caller asked for the game's shaders (<c>ISLAND_GAME_SHADERS=1</c>).</summary>
	public static bool Requested => Environment.GetEnvironmentVariable("ISLAND_GAME_SHADERS") == "1";

	public ShippedShaderStore(IGameDataSource source)
	{
		_source = source;
		_cachePath = Path.Combine(Path.GetTempPath(), "IslandEditor", "fxo-viewer.tsv");
	}

	/// <summary>The compiled DXBC for <paramref name="entryPoint"/>, or null when it does not ship.</summary>
	/// <summary>
	/// Reports which of the <see cref="Wanted"/> entry points the shipped <c>.fxo</c> cache carries.
	/// Nothing in the viewer bound this class before 2026-11-11, so this is the check that says
	/// whether the engine's own FFT ocean (and the other shipped stages) can be bound at all.
	/// </summary>
	public static void Probe(IGameDataSource source)
	{
		ShippedShaderStore store = new(source);
		foreach (string entry in Wanted)
		{
			store.Get(entry);
		}
	}

	public byte[]? Get(string entryPoint)
	{
		if (_loaded.TryGetValue(entryPoint, out byte[]? cached))
		{
			return cached;
		}
		EnsureIndex();
		if (_index!.TryGetValue(entryPoint, out FxoCatalog.Match? match))
		{
			byte[]? bytes = FxoCatalog.Load(_source.Read, match, _cachePath);
			_loaded[entryPoint] = bytes;
			Console.WriteLine($"gameshader  {entryPoint,-20} {bytes.Length,7:N0} B from {match.Path}");
			return bytes;
		}
		Console.WriteLine($"NOT FOUND  gameshader: no shipped .fxo carries '{entryPoint}'");
		_loaded[entryPoint] = null;
		return null;
	}

	private void EnsureIndex()
	{
		lock (_gate)
		{
			if (_scanned)
			{
				return;
			}
			_scanned = true;
			IReadOnlyList<FxoCatalog.Match> matches = FxoCatalog.Locate(
				_source.Paths,
				_source.Read,
				Wanted,
				_cachePath,
				scanned => Console.WriteLine($"gameshader  scanned {scanned} .fxo"));
			_index = new Dictionary<string, FxoCatalog.Match>(StringComparer.Ordinal);
			foreach (FxoCatalog.Match match in matches)
			{
				_index.TryAdd(match.EntryPoint, match);
			}
			Console.WriteLine($"gameshader  {_index.Count} of {Wanted.Length} entry point(s) found in the shipped cache");
		}
	}

	/// <summary>
	/// Reads one entry from a specific <c>.fxo</c> — used when an entry name exists in several
	/// effects and only the one in the same file as its paired stage is correct.
	/// </summary>
	public byte[]? GetFrom(string fxoPath, string entryPoint)
	{
		FxoEffectFile effect = FxoEffect.Read(_source.Read(fxoPath));
		return effect.Find(entryPoint)?.Dxbc;
	}

	/// <summary>The <c>.fxo</c> path that carries <paramref name="entryPoint"/>, or null.</summary>
	public string? PathOf(string entryPoint)
	{
		EnsureIndex();
		return _index!.TryGetValue(entryPoint, out FxoCatalog.Match? match) ? match.Path : null;
	}
}
