using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --waterfalls &lt;game&gt; [csv]</c>: reads every shipped waterfall effect with
/// <see cref="WaterfallEffect"/> and prints what the documents store — the configs, the particle
/// documents they name, and per document the stream counts, the lifetimes, the baked per-frame
/// tracks and the values derived from them — then counts how many shipped islands place one.
///
/// <para><b>Discovery.</b> Two routes, both reported: (a) configs whose file name carries
/// <c>waterfall</c> (the six the install ships), and (b) every other <c>.cfg</c> whose text mentions
/// <c>waterfall</c>, which is what catches an effect that names a waterfall particle file without
/// being named after it. Route (b) reads every <c>.cfg</c> in the install, so its count is the whole
/// population rather than a name filter.</para>
///
/// <para><b>Derived columns.</b> <see cref="WaterfallParticleSystem"/> stores no velocity, gravity,
/// spawn rate or emitter shape: the <c>.rdp</c> is a baked per-frame animation. The audit's
/// <c>gravityY</c>, <c>maxSpeed</c> and <c>spawn*</c> columns are computed from that track by finite
/// differences and are labelled <c>derived</c> — they are not shipped values.</para>
/// </summary>
public static class WaterfallEffectAudit
{
	public static int Run(string gameFolder, string? csvPath)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);

		List<string> configPaths = source.Paths.Where(path => path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)).ToList();
		List<string> byName = configPaths
			.Where(path => Path.GetFileName(path).Contains("waterfall", StringComparison.OrdinalIgnoreCase))
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();

		Stopwatch scan = Stopwatch.StartNew();
		List<string> byText = new();
		int scanned = 0;
		foreach (string path in configPaths)
		{
			scanned++;
			string text = Encoding.UTF8.GetString(source.Read(path));
			if (text.Contains("waterfall", StringComparison.OrdinalIgnoreCase) && !byName.Contains(path, StringComparer.OrdinalIgnoreCase))
			{
				byText.Add(path);
			}
		}
		scan.Stop();
		byText.Sort(StringComparer.OrdinalIgnoreCase);

		Console.WriteLine($"configs   {configPaths.Count:N0} .cfg in the install  ({scanned:N0} read in {scan.Elapsed.TotalSeconds:0.0} s to find text mentions)");
		Console.WriteLine($"waterfall {byName.Count:N0} .cfg named *waterfall*  +  {byText.Count:N0} more whose text mentions it");

		List<string> failures = new();
		List<EffectRow> rows = new();
		Dictionary<string, int> otherEmitters = new(StringComparer.OrdinalIgnoreCase);
		int skipped = 0;
		foreach (string configPath in byName.Concat(byText))
		{
			try
			{
				WaterfallEffect effect = WaterfallEffect.Read(source, configPath);
				bool named = byName.Contains(configPath, StringComparer.OrdinalIgnoreCase);
				// A config found by its text is only a waterfall effect when one of its particle
				// documents is a waterfall; a passing mention of the word is not an effect.
				if (!named && !effect.ParticlePaths.Any(path => path.Contains("waterfall", StringComparison.OrdinalIgnoreCase)))
				{
					skipped++;
					continue;
				}
				foreach (WaterfallEmitter emitter in effect.Emitters)
				{
					if (emitter.Particle == null)
					{
						failures.Add($"{configPath}: emitter {emitter.Index} names '{emitter.ParticlePath ?? "(no FileName)"}', which is not a decodable .rdp");
						continue;
					}
					if (!(emitter.ParticlePath ?? "").Contains("waterfall", StringComparison.OrdinalIgnoreCase))
					{
						// The same config can also play particles that are not waterfalls (a lake's
						// duckweed, a fountain's spray); they are counted but not listed.
						otherEmitters[configPath] = otherEmitters.GetValueOrDefault(configPath) + 1;
						continue;
					}
					rows.Add(new EffectRow(effect, emitter, emitter.Particle));
				}
			}
			catch (Exception ex) when (ex is IOException or WaterfallFormatException or UnauthorizedAccessException)
			{
				failures.Add($"{configPath}: {ex.GetType().Name}: {ex.Message}");
			}
		}
		if (skipped > 0)
		{
			Console.WriteLine($"skipped   {skipped:N0} config(s) mention 'waterfall' but name no waterfall particle document");
		}

		foreach (IGrouping<string, EffectRow> config in rows.GroupBy(row => row.Effect.ConfigPath, StringComparer.OrdinalIgnoreCase))
		{
			EffectRow first = config.First();
			WaterfallEffect effect = first.Effect;
			Console.WriteLine();
			Console.WriteLine($"{config.Key}  Radius {Number(effect.Radius)}  Center {Vector(effect.Center)}  Extent {Vector(effect.Extent)}  {config.Count()} waterfall emitter(s)  {effect.ParticlePaths.Count()} distinct .rdp  {effect.UnreadFields.Count} unread field(s)"
				+ (otherEmitters.TryGetValue(config.Key, out int other) ? $"  (+{other} non-waterfall emitter(s) not listed)" : ""));
			foreach (EffectRow row in config)
			{
				WaterfallParticleSystem system = row.System;
				Console.WriteLine(
					$"  [{row.Emitter.Index}] {system.Path}  {system.ByteCount:N0} B  "
					+ $"{system.FrameCount} frame(s) x {system.FrameTime:0.###} ms = {system.LoopSeconds:0.###} s  "
					+ $"{system.ParticleCount} particle(s)  {system.TotalTickCount:N0} tick(s)  {system.Materials.Count} material(s)  "
					+ $"scale<= {system.MaxScale:0.####}  texture {(system.TexturePath ?? "NOT FOUND")}");
				Stats stats = Stats.Of(system);
				Console.WriteLine(
					$"      lifetime {stats.MinLifetimeFrames}-{stats.MaxLifetimeFrames} frame(s) ({stats.MinLifetimeSeconds:0.###}-{stats.MaxLifetimeSeconds:0.###} s)  "
					+ $"spawn cloud {stats.SpawnSpan.X:0.###} x {stats.SpawnSpan.Y:0.###} x {stats.SpawnSpan.Z:0.###}  "
					+ $"derived: max speed {stats.MaxSpeed:0.###} u/s  mean accel y {stats.MeanAccelerationY:0.###} u/s^2"
					+ (system.OcclusionSamples > 0 ? $"  occlusion {system.OcclusionSamples:N0} sample(s)" : "")
					+ (system.UnreadFields.Count > 0 ? $"  unread {string.Join(", ", system.UnreadFields.Select(unread => unread.Name))}" : ""));
			}
		}

		(int islands, int placementIslands, int placements, Dictionary<string, int> usedConfigs, int streams) = Population(source, gameFolder, rows);
		Console.WriteLine();
		Console.WriteLine($"islands   {islands:N0} read  {placementIslands:N0} place a waterfall asset  {placements:N0} placement(s)  {streams:N0} particle stream(s) over {usedConfigs.Count} config(s)");
		foreach ((string config, int count) in usedConfigs.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal))
		{
			Console.WriteLine($"  {count,6:N0}  {config}");
		}
		Console.WriteLine($"documents {rows.Count:N0} decoder row(s)  {rows.Select(row => row.System.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()} distinct .rdp  {failures.Count:N0} failure(s)");

		if (csvPath != null)
		{
			File.WriteAllText(csvPath, Csv(rows));
			Console.WriteLine($"csv -> {csvPath}");
		}
		foreach (string failure in failures.Take(20))
		{
			Console.WriteLine($"FAILED   {failure}");
		}
		return failures.Count == 0 ? 0 : 1;
	}

	/// <summary>
	/// How many islands place a waterfall and which configs they use. The GUID→asset map is read once
	/// from the shipped <c>assets.xml</c> documents (the only place a placement's GUID becomes a file
	/// name); each island then only has to walk its own placements.
	/// </summary>
	private static (int Islands, int PlacementIslands, int Placements, Dictionary<string, int> Configs, int Streams) Population(
		ArchiveGameDataSource source, string gameFolder, List<EffectRow> rows)
	{
		Dictionary<string, int> emittersByConfig = rows
			.GroupBy(row => row.Effect.ConfigPath, StringComparer.OrdinalIgnoreCase)
			.ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
		Dictionary<string, IslandAssetIndex> waterfallIndexes = new(StringComparer.Ordinal);
		List<string> assetDocuments = source.Paths.Where(path => path.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase)).ToList();
		foreach (string document in assetDocuments)
		{
			if (!source.TryFind(document, out _))
			{
				continue;
			}
			using MemoryStream stream = new(source.Read(document), writable: false);
			IslandAssetIndex assetIndex = IslandAssetIndex.ReadMatching(stream, "waterfall");
			waterfallIndexes[document] = assetIndex;
		}

		List<string> islandPaths = source.Paths
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();
		GameInstall install = GameInstall.Detect(gameFolder);
		int islands = 0;
		int placementIslands = 0;
		int placements = 0;
		int streams = 0;
		Dictionary<string, int> used = new(StringComparer.OrdinalIgnoreCase);
		TextWriter console = Console.Out;
		foreach (string island in islandPaths)
		{
			islands++;
			GameDataTree gameData;
			try
			{
				// GameDataTree reports its own container counts on the console; that is per-island noise here.
				Console.SetOut(TextWriter.Null);
				try
				{
					FileDbDocument gamedata = FileDbDocument.Read(source.Read(island + "|gamedata.data"), install.Profile.FileDb, island + "|gamedata.data");
					gameData = GameDataTree.Read(gamedata, install.Profile.FileDb);
				}
				finally
				{
					Console.SetOut(console);
				}
			}
			catch (Exception ex)
			{
				// A single unreadable island must not abort the population count; report it and go on.
				Console.WriteLine($"FAILED   {island}: {ex.GetType().Name}: {ex.Message}");
				continue;
			}
			int onIsland = 0;
			foreach (AreaObjectPlacement placement in gameData.StaticPlacements)
			{
				string? config = null;
				foreach (IslandAssetIndex assetIndex in waterfallIndexes.Values)
				{
					IslandAssetResolution resolution = assetIndex.Resolve(placement);
					if (resolution.Resolved && resolution.ConfigPath!.Contains("waterfall", StringComparison.OrdinalIgnoreCase))
					{
						config = resolution.ConfigPath.Replace('\\', '/');
						break;
					}
				}
				// A placement can also name the effect directly, without going through assets.xml.
				if (config == null && placement.ConfigFilename is { } named && named.Contains("waterfall", StringComparison.OrdinalIgnoreCase))
				{
					config = named.Replace('\\', '/');
				}
				if (config == null)
				{
					continue;
				}
				onIsland++;
				placements++;
				used[config] = used.GetValueOrDefault(config) + 1;
				streams += emittersByConfig.GetValueOrDefault(config, 1);
			}
			if (onIsland > 0)
			{
				placementIslands++;
			}
		}
		return (islands, placementIslands, placements, used, streams);
	}

	/// <summary>Per-document numbers derived from the baked tracks (no shipped counterpart).</summary>
	private readonly record struct Stats(
		int MinLifetimeFrames,
		int MaxLifetimeFrames,
		float MinLifetimeSeconds,
		float MaxLifetimeSeconds,
		Vector3 SpawnSpan,
		float MaxSpeed,
		float MeanAccelerationY)
	{
		public static Stats Of(WaterfallParticleSystem system)
		{
			float tick = system.TickSeconds;
			int minFrames = int.MaxValue;
			int maxFrames = 0;
			Vector3 spawnMin = new(float.MaxValue);
			Vector3 spawnMax = new(float.MinValue);
			double maxSpeed = 0;
			double accelerationSum = 0;
			long accelerationCount = 0;
			foreach (WaterfallParticle particle in system.Particles)
			{
				minFrames = Math.Min(minFrames, particle.LifetimeFrames);
				maxFrames = Math.Max(maxFrames, particle.LifetimeFrames);
				spawnMin = Vector3.Min(spawnMin, particle.SpawnPosition);
				spawnMax = Vector3.Max(spawnMax, particle.SpawnPosition);
				for (int k = 0; k + 1 < particle.LifetimeFrames; k++)
				{
					maxSpeed = Math.Max(maxSpeed, particle.Velocity(k, tick).Length());
				}
				for (int k = 0; k + 2 < particle.LifetimeFrames; k++)
				{
					accelerationSum += (particle.Positions[k + 2].Y - 2 * particle.Positions[k + 1].Y + particle.Positions[k].Y) / (tick * tick);
					accelerationCount++;
				}
			}
			return new Stats(
				minFrames,
				maxFrames,
				minFrames * tick,
				maxFrames * tick,
				spawnMax - spawnMin,
				(float)maxSpeed,
				accelerationCount == 0 ? 0 : (float)(accelerationSum / accelerationCount));
		}
	}

	private sealed record EffectRow(WaterfallEffect Effect, WaterfallEmitter Emitter, WaterfallParticleSystem System);

	private static string Csv(List<EffectRow> rows)
	{
		StringBuilder csv = new();
		csv.AppendLine("cfg,emitterIndex,rdp,rdpBytes,frameCount,frameTimeMs,loopSeconds,tickSeconds,particleCount,totalTickCount,materials,texturePath,maxScale,selfOcclusion,occlusionSamples,"
			+ "lifetimeFramesMin,lifetimeFramesMax,lifetimeSecondsMin,lifetimeSecondsMax,centerX,centerY,centerZ,extentX,extentY,extentZ,"
			+ "spawnMinX,spawnMinY,spawnMinZ,spawnSpanX,spawnSpanY,spawnSpanZ,derivedMaxSpeed,derivedMeanAccelerationY,unreadFields,emitterOffsetX,emitterOffsetY,emitterOffsetZ,emitterTimeScale,emitterAlpha,emitterColorX,emitterColorY,emitterColorZ");
		foreach (EffectRow row in rows)
		{
			WaterfallParticleSystem system = row.System;
			Stats stats = Stats.Of(system);
			Vector3 spawnMin = system.Particles.Select(particle => particle.SpawnPosition).Aggregate(Vector3.Min);
			csv.AppendLine(string.Join(',',
				Quote(row.Effect.ConfigPath),
				row.Emitter.Index,
				Quote(system.Path),
				system.ByteCount,
				system.FrameCount,
				Number(system.FrameTime),
				Number(system.LoopSeconds),
				Number(system.TickSeconds),
				system.ParticleCount,
				system.TotalTickCount,
				system.Materials.Count,
				Quote(system.TexturePath),
				Number(system.MaxScale),
				system.SelfOcclusion ? 1 : 0,
				system.OcclusionSamples,
				stats.MinLifetimeFrames,
				stats.MaxLifetimeFrames,
				Number(stats.MinLifetimeSeconds),
				Number(stats.MaxLifetimeSeconds),
				Number(system.Center.X), Number(system.Center.Y), Number(system.Center.Z),
				Number(system.Extent.X), Number(system.Extent.Y), Number(system.Extent.Z),
				Number(spawnMin.X), Number(spawnMin.Y), Number(spawnMin.Z),
				Number(stats.SpawnSpan.X), Number(stats.SpawnSpan.Y), Number(stats.SpawnSpan.Z),
				Number(stats.MaxSpeed), Number(stats.MeanAccelerationY),
				Quote(string.Join(' ', system.UnreadFields.Select(unread => unread.Name))),
				Number(row.Emitter.Offset?.X), Number(row.Emitter.Offset?.Y), Number(row.Emitter.Offset?.Z),
				Number(row.Emitter.TimeScale), Number(row.Emitter.Alpha),
				Number(row.Emitter.Color?.X), Number(row.Emitter.Color?.Y), Number(row.Emitter.Color?.Z)));
		}
		return csv.ToString();
	}

	private static string Quote(string? value) => value == null ? "" : "\"" + value + "\"";

	private static string Number(float? value) => value is { } v ? v.ToString("0.######", CultureInfo.InvariantCulture) : "";

	private static string Vector(Vector3? value) =>
		value is { } v ? string.Create(CultureInfo.InvariantCulture, $"{v.X:0.######} {v.Y:0.######} {v.Z:0.######}") : "NOT FOUND";
}
