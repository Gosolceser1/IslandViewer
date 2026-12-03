using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Water;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

internal static partial class Program
{
	private static int RunViewer(Options options)
	{
		// Bounded disk: each run's trace.tsv records every asset operation and measured 80.4 MB on one
		// island, so hundreds of runs had accumulated tens of gigabytes. The oldest run folders are pruned
		// before this run creates its own; nothing else in the log folder is touched.
		RunRetention.Prune();
		// A missing game folder is found through ANNO1800_DIR, the saved choice or the launchers. The island is
		// resolved inside ViewerSession from the engine's own .a7minfo documents, never from a name or
		// a path guess.
		bool defaultedGame = options.GameFolder == null;
		string gameFolder = options.GameFolder ?? GameFolderFromEnvironment();
		options = options with { GameFolder = gameFolder };
		if (!Environment.GetCommandLineArgs().Any(a => BatchFlags.Contains(a, StringComparer.OrdinalIgnoreCase)) && string.IsNullOrEmpty(ViewerSwitches.OrbitCapture))
		{
			ViewerSession.IslandChooser = IslandPicker.Ask;
		}

		// Failure highlighting is a viewer debug mode, off by default like engine.ini
		// "EnableFailureHighlighting": false (docs/anno1800/ANNO1800-20-EXE-MAP-TOOLING.md section 1); F4 toggles it live.
		FailureMarkers.Enabled = options.FailureMarkers;

		// Eye adaptation's scene multiply stays off by default: the shipped gate byte's only
		// byte-wide writer in the whole image is the constructor's zero (0x141e8416e). The compute
		// chain still runs and prints cExposureBuffer[0]; --eye-adaptation applies the multiply.
		Dx12Viewer.EyeAdaptationMultiply = options.EyeAdaptation;
		Dx12Viewer.DebugDevice = options.DebugDevice;
		Dx12Viewer.GpuValidation = options.GpuValidation;

		// --trace-reader: every value an island reader returns is printed with its document, FileDB
		// path and raw bytes, so a substituted constant cannot pass as game data.
		ReaderTrace.Enabled = options.TraceReader;
		TerrainBuilder.BakeEdgeOverride = options.BakeEdge;
		// Structured event log: one JSONL record per text line, next to the text log. It is cheap and
		// on by default; --no-event-log keeps only the text log.
		Log.Init(!options.NoEventLog);
		// The game's own active settings; a command-line option overrides them. --quality selects a
		// named preset the same way the Graphics Quality row does in the game, and the preset then
		// supplies Texture / Terrain / Shader / Anti-Aliasing / View Distance / VSync, not just the
		// prop-cull tier (the engine's preset is a bundle: engine.ini "UltraHigh": {Water, Lighting,
		// Shadow, Terrain, Texture, Anti-Aliasing, SMAA, Shader, PostEffects, VSYNC, Object,
		// ViewDistance, FSRUpscaling, FeedbackQualityLevel}).
		EngineIni? engineIni = EngineIni.Load(EngineIni.DefaultPath);
		string? presetName = options.Quality is { } requested
			? (int.TryParse(requested, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int requestedIndex)
				&& requestedIndex >= 0 && requestedIndex < EngineQualitySettings.TierOrder.Length
					? EngineQualitySettings.TierOrder[requestedIndex]
					: EngineQualitySettings.TierOrder.FirstOrDefault(tier => string.Equals(tier, requested, StringComparison.OrdinalIgnoreCase)))
			: null;
		GameQualityPreset? preset = GameQualityPreset.From(engineIni, presetName);
		GameQualityPreset.Current = preset;
		Log.Info("quality.preset", preset == null
			? "quality  engine.ini or its active QualitySetting is absent; the viewer defaults apply"
			: $"quality  engine.ini preset {preset.Name}: tier {preset.Tier ?? "?"}, Texture {preset.Texture?.ToString() ?? "?"}, Terrain {preset.Terrain?.ToString() ?? "?"} ({EngineIni.DefaultPath})");
		// The row's shipped choices are Off/2x/4x/8x, and the applier bounds the index to 3 (0x141c35893), so index i is 2^i samples.
		int? iniSamples = preset?.AntiAliasingIndex is >= 0 and <= 3 and var antiAliasing ? 1 << antiAliasing : null;
		if (iniSamples != null && options.MsaaSamples == null)
		{
			Log.Info("quality.antialiasing", $"quality  anti-aliasing {iniSamples}x from engine.ini preset {preset!.Name} (Anti-Aliasing index {preset.AntiAliasingIndex})");
		}
		// A Custom preset can put any value in the rows this build does not act on. Printing them is the
		// difference between "the game asked for this" and a frame that silently ignores it.
		if (preset != null)
		{
			string[] unapplied = [.. preset.Unapplied()];
			if (unapplied.Length > 0)
			{
				Log.Omission("RO-QUALITY-PRESET", "quality.preset.unapplied",
					$"quality  preset {preset.Name}: {unapplied.Length} row(s) this build does not act on, so a Custom preset cannot be represented exactly: {string.Join("; ", unapplied)}");
			}
		}
		// 0x141e6835c-0x141e68393 (sub_141e678a0): cInvGammaAdjusted (cbPerFrame+0x19c) = one / (gamma - one + g22),
		// cGammaAdjust (+0x1a0) = that * g22, with one = [0x14550d868] and g22 = [0x14550da78]; gamma = [0x1462bc5e0]+0x34.
		// The constants are read when first used (the exe opens with the island load).
		Dx12Viewer.Gamma = EngineIni.Load(EngineIni.DefaultPath)?.Gamma;
		Log.Info("quality.gamma", $"quality  gamma {(Dx12Viewer.Gamma is { } g ? g.ToString("0.###", CultureInfo.InvariantCulture) : "absent (engine default 1.0 at 0x14550d868)")} from engine.ini -> cInvGammaAdjusted / cGammaAdjust by 0x141e6835c-0x141e68393");
		TextureQuality.Apply(options.TextureTier ?? preset?.Texture); // before the island load decodes any texture
		TerrainQuality.Apply(options.TerrainTier ?? preset?.Terrain);
		IslandStage.Current = options.Stage; // before the placements resolve: decides which objects the game hides are drawn
		Log.Info("island.stage", $"island   stage '{IslandStage.CurrentLabel}' (--stage {IslandStage.Value(IslandStage.Current)}; Options > Island stage)");
		AntiAliasing.Requested = options.MsaaSamples ?? iniSamples;
		// A run with nobody at the screen has no loading window: the interactive viewer is the only
		// caller that shows one. DPI awareness is already set in Main, before the launch picker.
		bool interactive = !Environment.GetCommandLineArgs().Any(a => BatchFlags.Contains(a, StringComparer.OrdinalIgnoreCase))
			&& string.IsNullOrEmpty(ViewerSwitches.OrbitCapture)
			&& options.DebugDump == null;
		try
		{
			// One source only: the game's own maindata. There is no package branch.
			ViewerSession session;
			// file.db open + archive index; the step every shipped file (the loading painting included)
			// waits for.
			using (Log.Time("load.archives"))
			{
				session = ViewerSession.OpenArchives(gameFolder);
			}
			using (session)
			{
				// The shipped loading painting, tips and loading message are readable now, so the
				// window opens before the island index (the slowest single step) and covers the rest
				// of the load with a measured percentage.
				if (interactive)
				{
					LoadingScreen.Show(session.Source, session.Profile);
				}
				try
				{
					// Island index + island documents; a named stage so reader changes are measured on
					// one log line (report.md / run summary "load.session").
					// File > Open Island switches in place: the renderer returns with a pending island, the same
					// archives resolve it, and the same window shows it (Win32Window.TakePendingIsland).
					Options current = options;
					while (true)
					{
						using (Log.Time("load.session"))
						{
							session.Resolve(current.Island);
						}
						int exit = RunSession(session, current, gameFolder, defaultedGame);
						if (Win32Window.TakePendingIsland() is not { } next)
						{
							return exit;
						}
						Console.WriteLine($"island   switching in place to {next} (same process and window, new renderer and device)");
						current = current with { Island = next };
						if (interactive)
						{
							LoadingScreen.Show(session.Source, session.Profile);
						}
					}
				}
				finally
				{
					// Every exit path closes the splash; the successful one already did it when the
					// renderer was ready, and this is then a no-op.
					LoadingScreen.Close();
				}
			}
		}
		catch (OperationCanceledException)
		{
			return 0; // the island chooser was closed without a choice
		}
		catch (Exception ex)
		{
			Console.WriteLine($"{ex.GetType().Name}: {ex.Message}");
			DebugLog.Crash(ex);
			return 1;
		}
	}

	private static int RunSession(ViewerSession session, Options options, string gameFolder, bool defaultedGame)
	{
		// Game separation: a renderer is per game, not shared. The Anno 1800 forward renderer (this
		// build's only one) draws the shipped forward terrain/water/prop effects; Anno 117 is a
		// deferred renderer (psTerrainDeferred, gbuffer.fxh, ocean_simulation.fx, its own BlockMaps and
		// schema set), and 1800 rules do not transfer (docs/audit/RUNTIME-DELIVERY.md, "One renderer
		// per game").
		//
		// The island IS drawn, because the alternative (refusing) blocks every 117 island from being
		// seen at all. What cannot be honest is drawing it silently: the frame below runs 117 data
		// through 1800's forward path, so the deviation is declared once per island with the classes it
		// covers. This is an APPROXIMATION and says so on every run and in report.md; it is not a port
		// of the 117 renderer.
		if (session.Profile.Renderer is { } renderer && renderer != GameRendererKind.Forward1800)
		{
			Log.Omission("game.renderer117", $"renderer: {session.Profile.DisplayNameSource} declares {renderer} (docs/anno117/16-PORT-ENGINE.md §6.10: psTerrainDeferred + gbuffer.fxh + deferred_shading.fx). This build has only the Anno 1800 forward renderer, so this island is drawn with 1800's forward terrain/water/prop/lighting path over 117 data: APPROXIMATE, not the 117 look. Not reproduced by that path - the deferred GBuffer pass, 117's own rd3d BlockMaps, ocean_simulation.fx, and every 117 field this build has no measured value for; each of those still prints its own subsystem line");
		}
		// File > Open Island lists the same shipped index this session was resolved from.
		Win32Window.SetIslandCatalog(session.CatalogEntries, session.CatalogEntry.Name);
		// One summary per island; a multi-island process writes one each and resets the counters.
		Log.BeginIsland(session.Island.Name);
		if (defaultedGame)
		{
			Console.WriteLine($"default  game {gameFolder}  (ANNO1800_DIR / standard install; no folder given)");
		}
		if (session.IslandDefaulted)
		{
			Console.WriteLine(
				$"default  island {session.Island.Name}  " +
				$"(first entry of the shipped .a7minfo index: {session.CatalogEntry.InfoPath})");
		}
		Console.WriteLine(
			$"island   {session.Island.Name}  {session.Island.Meshes.Count} mesh page(s)  {session.Island.Heights.Count} height page(s)  " +
			$".a7minfo MapSize {session.CatalogEntry.MapSizeX}x{session.CatalogEntry.MapSizeY} WS  active grid {session.CatalogEntry.ActiveGridX}x{session.CatalogEntry.ActiveGridY}  " +
			$"active rect {session.CatalogEntry.ActiveMapRect.Left},{session.CatalogEntry.ActiveMapRect.Top}..{session.CatalogEntry.ActiveMapRect.Right},{session.CatalogEntry.ActiveMapRect.Bottom}  " +
			$"editor v{session.CatalogEntry.EditorFileVersion}  container {session.CatalogEntry.ContainerPath}");

		if (options.DumpProps)
		{
			return DumpProps(session);
		}

		if (options.DumpLut)
		{
			return DumpLut(session);
		}

		if (options.DebugDump is { } dumpDirectory)
		{
			return DebugDump(session, gameFolder, dumpDirectory);
		}

		ApplyEngineQualityTier(options.Quality);
		return RenderIsland(session, options);
	}

	private static int DumpProps(ViewerSession session)
	{
		Provenance.ViewedIsland = session.Island.BundlePath; // the island Object Info names as the source of placement/spline rows
		IslandScene scene = IslandSceneLoader.Load(session.Profile, session.Source, session.Island.BundlePath);
		IslandDataCoverage.Report(scene);
		PropScene dumpScene = PropScene.Load(scene, session.Source, session.Profile);
		Console.WriteLine($"props    {dumpScene.Models.Count} model(s), {dumpScene.Instances.Count:N0} instance(s), {dumpScene.VertexCount:N0} unique vertices, {dumpScene.TriangleCount:N0} unique triangles");
		PlacementCsv.Write(scene, session.Source, session.Profile, session.Island.Name);
		int ledgerGaps = PlacementLedger(scene, session);
		Log.SetResult(ledgerGaps == 0 ? "ok" : "ledger-gap");
		return ledgerGaps == 0 ? 0 : 3;
	}

	/// <summary>
	/// Every static placement in exactly one outcome of the loader (<see cref="IslandPlacementAssets.ResolveInstances"/>):
	/// drawn, feedback object (actors from its .fc), not drawable (by reason), missing file, unresolved. Prints the
	/// reasons grouped (paths and numbers folded) and returns how many placements no outcome accounts for.
	/// </summary>
	private static int PlacementLedger(IslandScene scene, ViewerSession session)
	{
		int total = scene.GameData.StaticPlacements.Count;
		List<IslandPlacementInstance> feedback = [];
		(List<IslandPlacementInstance> drawn, List<string> notDrawable, List<string> missing, List<string> unresolved) =
			IslandPlacementAssets.ResolveInstances(scene, session.Profile, session.Source, null, feedback);
		int accounted = drawn.Count + feedback.Count + notDrawable.Count + missing.Count + unresolved.Count;
		Console.WriteLine($"ledger   {total:N0} static placement(s): {drawn.Count:N0} drawn, {feedback.Count:N0} feedback object(s), {notDrawable.Count:N0} not drawable, {missing.Count:N0} missing file, {unresolved.Count:N0} unresolved; {(accounted == total ? "all accounted" : $"{total - accounted:N0} NOT ACCOUNTED (silent drop)")}");
		foreach ((string kind, List<string> list) in new[] { ("not drawable", notDrawable), ("missing", missing), ("unresolved", unresolved) })
		{
			foreach (IGrouping<string, string> group in list.GroupBy(LedgerReason).OrderByDescending(group => group.Count()))
			{
				Console.WriteLine($"ledger   {kind,-12} x{group.Count(),-5} {group.Key}");
				foreach (IGrouping<string, string> path in group
					.Select(message => System.Text.RegularExpressions.Regex.Match(message, @"data/[^\s,;)]+") is { Success: true } m ? m.Value : "(no path)")
					.GroupBy(value => value).OrderByDescending(paths => paths.Count()).Take(6))
				{
					Console.WriteLine($"ledger       x{path.Count(),-5} {path.Key}");
				}
			}
		}
		if (accounted != total)
		{
			Log.NotFound("NF-PLACEMENT", "placement.ledger", $"placement ledger: {total - accounted} of {total} static placement(s) reach no outcome of ResolveInstances");
		}
		return Math.Abs(total - accounted);
	}

	/// <summary>A loader message with its GUID, paths and numbers folded, so equal reasons group.</summary>
	private static string LedgerReason(string message)
	{
		int colon = message.IndexOf(": ", StringComparison.Ordinal);
		string reason = colon >= 0 && colon < 16 ? message[(colon + 2)..] : message;
		reason = System.Text.RegularExpressions.Regex.Replace(reason, @"data/[^\s,;)]+", "<path>");
		reason = System.Text.RegularExpressions.Regex.Replace(reason, @"'[^']*'", "'<name>'");
		reason = System.Text.RegularExpressions.Regex.Replace(reason, @"\b\d+\b", "N");
		return reason.Length > 220 ? reason[..220] : reason;
	}

	private static int DumpLut(ViewerSession session)
	{
		AmbientSettings? ambient = AmbientSettings.Load(session.Island, session.Source, session.Profile);
		if (ambient?.LutPath is not { } lutPath)
		{
			Console.WriteLine("NOT FOUND  LUTTexturePath in the ambient document");
			return 1;
		}
		byte[] bytes = session.Source.Read(lutPath.Replace('\\', '/'));
		StbImageSharp.ImageResult image = StbImageSharp.ImageResult.FromMemory(bytes, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
		Console.WriteLine($"png      {lutPath}  {image.Width}x{image.Height}");
		foreach ((int x, int y) in new[] { (0, 0), (1, 0), (31, 0), (32, 0), (0, 1), (0, 31), (0, 32), (512, 16), (1023, 31) })
		{
			int i = (y * image.Width + x) * 4;
			Console.WriteLine($"  ({x},{y}) = ({image.Data[i]}, {image.Data[i + 1]}, {image.Data[i + 2]})");
		}
		Log.SetResult("ok");
		return 0;
	}

	/// <summary>
	/// One island, every debugger in one folder: the object table (position, turn, tilts, scale, mesh
	/// count) grouped the way the reference Object tree groups it, the group counts, and the reference
	/// audit (each chain, its resolver and the first failing link). Nothing is summarised away.
	/// </summary>
	private static int DebugDump(ViewerSession session, string gameFolder, string directory)
	{
		Directory.CreateDirectory(directory);
		Provenance.ViewedIsland = session.Island.BundlePath; // the island Object Info names as the source of placement/spline rows
		IslandScene scene = IslandSceneLoader.Load(session.Profile, session.Source, session.Island.BundlePath);
		(int resolved, int notDrawable, int missing, int unresolved, int bad, int tilted, SortedDictionary<string, int> groups, List<string> missingPaths) =
			PlacementCsv.Write(scene, session.Source, session.Profile, session.Island.Name, directory);
		_ = missingPaths;

		System.Text.StringBuilder groupCsv = new("group,placements\n");
		foreach (KeyValuePair<string, int> group in groups)
		{
			groupCsv.Append('"').Append(group.Key.Replace("\"", "'")).Append("\",").Append(group.Value).Append('\n');
		}
		File.WriteAllText(Path.Combine(directory, "groups.csv"), groupCsv.ToString());

		string references = Path.Combine(directory, "references.csv");
		IslandReferenceAudit.Run(gameFolder, references, session.Island.Name);

		System.Text.StringBuilder index = new();
		index.Append("# Debug dump — ").AppendLine(session.Island.Name);
		index.AppendLine();
		index.Append("- island: `").Append(session.Island.BundlePath).AppendLine("`");
		index.Append("- placements: ").Append(resolved).Append(" drawn, ").Append(notDrawable)
			.Append(" without a mesh, ").Append(missing).Append(" missing file, ").Append(unresolved)
			.Append(" unresolved, ").Append(bad).Append(" bad value(s), ").Append(tilted).AppendLine(" tilted");
		index.Append("- object groups: ").Append(groups.Count).AppendLine();
		index.AppendLine();
		index.AppendLine("| file | content |");
		index.AppendLine("|---|---|");
		index.AppendLine("| `objects.csv` | one row per placement: guid, group, config, x, y, z, turn, tilt x, tilt z, scale x/y/z, meshes |");
		index.AppendLine("| `groups.csv` | object group → placements (the reference Object tree's categories) |");
		index.AppendLine("| `references.csv` / `references.md` | every reference chain, its resolver and the first failing link |");
		index.AppendLine("| `references.unresolved.csv` | the paths that do not resolve |");
		File.WriteAllText(Path.Combine(directory, "index.md"), index.ToString());

		Console.WriteLine($"debug    {resolved} placement(s), {groups.Count} group(s), {unresolved + missing} unresolved -> {directory}");
		Log.SetResult("ok");
		return 0;
	}

	private static void ApplyEngineQualityTier(string? requested)
	{
		// A batch run has no menu, so the five shipped tiers are reachable from the command line as
		// --quality 0..4 or --quality Low..UltraHigh. The order is the shipped row order.
		if (requested != null)
		{
			if (int.TryParse(requested, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
				&& index >= 0 && index < EngineQualitySettings.TierOrder.Length)
			{
				TerrainBuilder.QualityTier = EngineQualitySettings.TierOrder[index];
				Console.WriteLine($"quality  --quality {requested} -> tier {TerrainBuilder.QualityTier}");
				return;
			}
			string? byName = EngineQualitySettings.TierOrder
				.FirstOrDefault(tier => string.Equals(tier, requested, StringComparison.OrdinalIgnoreCase));
			if (byName != null)
			{
				TerrainBuilder.QualityTier = byName;
				Console.WriteLine($"quality  --quality {requested} -> tier {byName}");
				return;
			}
			Console.WriteLine($"NOT FOUND  --quality {requested} is not 0..{EngineQualitySettings.TierOrder.Length - 1} nor {string.Join("/", EngineQualitySettings.TierOrder)}; using the finest shipped tier");
		}

		if (GameQualityPreset.Current is { Tier: { } activeTier } preset)
		{
			TerrainBuilder.QualityTier = activeTier;
			Log.Info("quality.tier", $"quality  tier {activeTier} from engine.ini preset {preset.Name}");
			return;
		}

		// No engine.ini to read: take the first shipped row and say so.
		TerrainBuilder.QualityTier = EngineQualitySettings.TierOrder[0];
		Console.WriteLine($"RenderOmission  quality: no active Graphics Quality value in maindata; using the first shipped tier ({TerrainBuilder.QualityTier}) from data/config/engine/enginesettings/default.xml (--quality selects another)");
	}

	private static int RenderIsland(ViewerSession session, Options options)
	{
		TerrainMesh terrain;
		// The .ctt vs CoarseHeightMap agreement report is a diagnostic (it pre-synthesizes every page);
		// the per-page build must not run it implicitly.
		TerrainBuilder.HeightAgreementReport = options.HeightAgreement;
		LoadProgress.Begin("terrain");
		using (Log.Time("load.terrain"))
		{
			terrain = TerrainBuilder.Build(session.Island, session.Source, session.Profile, options.Level);
		}
		LoadProgress.Fraction(1);
		if (terrain.Vertices.Length == 0)
		{
			Console.WriteLine("NOT FOUND  terrain geometry");
			return 1;
		}
		Console.WriteLine($"terrain  {terrain.PageCount} page(s), {terrain.ChunkCount} chunk(s), {terrain.Vertices.Length:N0} vertices, {terrain.Indices.Length / 3:N0} triangles");
		Console.WriteLine($"bounds   min ({terrain.Min.X:0.###}, {terrain.Min.Y:0.###}, {terrain.Min.Z:0.###})  max ({terrain.Max.X:0.###}, {terrain.Max.Y:0.###}, {terrain.Max.Z:0.###})");

		if (options.Probe)
		{
			Probe.Run(session.Profile, session.Source, session.Island);
			Log.SetResult("ok");
			return 0;
		}

		// D3D12's maximum 2D texture edge is 16384 (hardware limit, not an island value). The
		// tint builder uses it only to reject a shipped level whose whole-island atlas cannot
		// exist as one texture; the engine streams that level per node instead.
		const int D3D12MaxTextureEdge = 16384;
		TintAtlas? tint;
		LoadProgress.Begin("tint");
		using (Log.Time("load.tint"))
		{
			// The whole-island rd3d rasters (TintsMap, the page sets' BaseTextureData), read in full; the tint base is the
			// page lookup's last fallback (sub_141dcf890).
			terrain.Rasters = TerrainIslandRasters.Read(session.Island, session.Source, session.Profile);
			DdsImage? tintBase = terrain.Rasters.TintBase?.Image;
			tint = options.NoTint ? null : TintAtlas.Build(session.Island, session.Source, terrain, D3D12MaxTextureEdge, baseTexture: tintBase);
			if (tint != null)
			{
				// Every coarser tint level as its own atlas: a node the page lookup (sub_141dcfe00) maps to that level samples
				// it, so every shipped tint page is read in full and drawn where the engine draws it.
				foreach (int level in TintAtlas.ShippedLevels(session.Source, session.Island.PageFolder).Where(level => level > tint.Level))
				{
					if (TintAtlas.Build(session.Island, session.Source, terrain, D3D12MaxTextureEdge, level, tintBase) is { } levelAtlas)
					{
						terrain.TintLevelAtlases[level] = levelAtlas;
					}
				}
				Console.WriteLine($"tint     engine page levels (sub_141dcfe00): widths {string.Join("/", EngineTintPageLevel.LevelWidths((int)MathF.Round(terrain.GridWorldX / terrain.UnitScale), terrain.TintPageSize))}; node level -> tint level " +
					string.Join(", ", Enumerable.Range(0, 12).Select(level => (level, tintLevel: EngineTintPageLevel.ForNode(level, (int)MathF.Round(terrain.GridWorldX / terrain.UnitScale), (int)MathF.Round(terrain.GridWorldZ / terrain.UnitScale), terrain.NodeSize, terrain.TintPageSize))).Select(pair => $"L{pair.level}->{pair.tintLevel}")) +
					$"; atlases: default level {tint.Level}{string.Concat(terrain.TintLevelAtlases.Select(pair => $", level {pair.Key} {pair.Value.Width}x{pair.Value.Height}"))}");
			}
		}
		LoadProgress.Fraction(1);
		if (options.DebugViewsPath != null)
		{
			DebugViews.Write(options.DebugViewsPath, terrain, tint);
		}
		PropScene? props = null;
		Func<string, byte[]?>? textureReader = null;
		// The engine-side scene reader (IslandSceneLoader) and the terrain builder both read the same
		// island documents. Printing where they disagree is the only way to know whether the
		// renderer's own values are the island's values; a mismatch here is a defect, not a setting.
		IslandScene islandScene;
		LoadProgress.Begin("scene");
		using (Log.Time("load.scene"))
		{
			islandScene = IslandSceneLoader.Load(session.Profile, session.Source, session.Island.BundlePath);
		}
		LoadProgress.Fraction(1);
		IslandDataCoverage.Report(islandScene);
		// The PropGrid's own instances come first; the scatter's density map is built from them only.
		int propGridInstances = islandScene.PropInstances.Count;
		islandScene = AddGroundObjects(islandScene, terrain);
		// The water pass samples the island's own WaterInfos grid (rd3d.data, 4 bytes per cell) as
		// cWaterInfoMap. Hand it to the mesh so the renderer uploads the data the reader already read.
		terrain.WaterInfos = islandScene.Water?.Infos;
		terrain.WaterFlow = islandScene.Water?.Flow;
		// The ocean quadtree's dry-patch cull needs the 1-bit land mask (WaterManager/Water): the engine
		// skips patches that lie entirely over land, which is a quarter to a third of the near patches.
		terrain.WorldWater = islandScene.Water?.WorldWater;
		terrain.WaterSplines = islandScene.Water?.Splines ?? [];
		// The placed water splines are read into the scene and no pass draws them: the sea surface
		// pass draws the ocean only. Register it as an omission (Log.Omission, not a bare print, so
		// the run summary carries the code) and do it here, before the --no-props branch, so a
		// screenshot gate without props still reports it. Only the three water kinds count: a
		// BezierPath with no River/Lake/CoastLine child is a road, not water.
		List<WaterSpline> placedWater = islandScene.Water?.Splines
			.Where(s => s.Kind is "River" or "Lake" or "CoastLine")
			.ToList() ?? new List<WaterSpline>();
		if (placedWater.Count > 0)
		{
			int waterRivers = placedWater.Count(s => s.Kind == "River");
			int waterLakes = placedWater.Count(s => s.Kind == "Lake");
			int waterCoastLines = placedWater.Count(s => s.Kind == "CoastLine");
			int waterKnots = placedWater.Sum(s => s.Knots.Count);
			Console.WriteLine($"water    splines: {waterRivers} river(s), {waterLakes} lake(s), {waterCoastLines} coastline(s), {waterKnots:N0} Bezier knot(s)");
			if (waterCoastLines > 0)
			{
				Log.Omission("RO-WATER", "water.coastlines",
					$"water: {waterCoastLines} coastline spline(s) are read from the island document, but a Coastline is a gameplay shoreline path (the engine's Coastline template carries no water mesh); only River and Lake splines become ribbons, so no coastline surface is drawn");
			}
		}
		// The island's WaterInfos grid is uploaded as cWaterInfoMap by the sea surface pass; WaterFlow
		// (the river flow field) is still read and never sampled.
		if (islandScene.Water is { } waterGrids && (waterGrids.Infos != null || waterGrids.Flow != null))
		{
			string infosText = waterGrids.Infos is { } infosGrid
				? $"{infosGrid.Width}x{infosGrid.Height} ({infosGrid.BytesPerCell:0.###} B/cell)"
				: "absent";
			string flowText = waterGrids.Flow is { } flowGrid
				? $"{flowGrid.Width}x{flowGrid.Height} ({flowGrid.BytesPerCell:0.###} B/cell)"
				: "absent";
			Console.WriteLine($"water    grids: WaterInfos {infosText}, WaterFlow {flowText}");
			if (waterGrids.Flow != null)
			{
				Console.WriteLine($"water    WaterFlow {flowText} is uploaded as cWaterFlowMap (flow direction .rg, coast distance .b) and moves the painted foam (functions_water.fxh:56-63, water_ocean.fx:606)");
			}
		}
		// The prop-set vegetation scatter is the engine's own GPU pass (shipped prop_generate.fx,
		// Dx12Viewer.ShippedPropGenerate.cs), run at device start; the shipped GroundObjects above are
		// the baked grass/flowers the island's .tmc pages carry.
		CrossCheckReader(islandScene, terrain);
		// The texture reader is needed by the sky, colour-grading LUT, blue-noise dither and prop
		// textures. It is not a prop-only dependency: --no-props must still resolve the sky.
		textureReader = path => session.Source.TryFind(path, out _) ? session.Source.Read(path) : null;
		if (!options.NoProps)
		{
			LoadProgress.Begin("props");
			using (Log.Time("load.props"))
			{
				props = PropScene.Load(islandScene, session.Source, session.Profile, propGridInstances);
			}
			LoadProgress.Fraction(1);
		}
		// The island's waterfall particle streams: the same GUID -> .cfg -> .rdp resolution the
		// population audit uses, with the engine's five baked textures built per stream
		// (docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS)). Loaded here so the counts are printed and the
		// omission below is specific; the draw itself is not implemented yet.
		// The Africa vegetate mask (green irrigated land) from the island's own irrigation data, by the engine's rule
		// (Environment/IrrigationVegetateMask); the shipped terrain binds it as cTerrainVegetateMask.
		using (Log.Time("load.vegetate"))
		{
			string? vegetateRegion = SessionDayTime.For(session.Source, session.Profile).RegionOf(session.Island.BundlePath, out string regionDetail);
			if (vegetateRegion == null && islandScene.GameData.Xml?.Root?.Element("GameSessionManager")?.Element("IrrigationManager") != null)
			{
				Log.NotFound("NF-TERRAIN", "terrain.vegetate.region", $"vegetate mask: the island's region does not resolve ({regionDetail})");
			}
			Dx12Viewer.VegetateMask = IrrigationVegetateMask.Build(islandScene.GameData.Xml, session.Source, vegetateRegion, session.Island.BundlePath);
		}
		WaterfallScene waterfalls = WaterfallScene.Empty;
		LoadProgress.Begin("waterfalls");
		using (Log.Time("load.waterfalls"))
		{
			waterfalls = WaterfallScene.Load(islandScene, session.Source);
		}
		LoadProgress.Fraction(1);
		if (waterfalls.Emitters.Count > 0)
		{
			int effects = waterfalls.Emitters.Select(e => e.ConfigPath).Distinct(StringComparer.OrdinalIgnoreCase).Count();
			// One baked texture set per distinct .rdp (WaterfallScene shares them by stream path).
			List<WaterfallEmitterInstance> distinctStreams = waterfalls.Emitters
				.GroupBy(e => e.System.Path, StringComparer.OrdinalIgnoreCase)
				.Select(group => group.First())
				.ToList();
			long bytes = distinctStreams.Sum(e => (long)e.Textures.Position.Length + e.Textures.Rotation.Length + e.Textures.Scale.Length + e.Textures.Colour.Length + e.Textures.Born.Length);
			Vector3 min = new(float.MaxValue), max = new(float.MinValue);
			foreach (WaterfallEmitterInstance emitter in waterfalls.Emitters)
			{
				min = Vector3.Min(min, emitter.Position);
				max = Vector3.Max(max, emitter.Position);
			}
			Console.WriteLine($"waterfalls {waterfalls.Emitters.Count} particle stream(s) over {effects} effect(s) and {distinctStreams.Count} distinct .rdp, {waterfalls.Emitters.Sum(e => e.Textures.ParticleCount):N0} particle(s), {bytes / 1024:N0} KiB of baked textures (one set per .rdp; docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS))");
			Console.WriteLine($"waterfalls placement bounds ({min.X:0.#}, {min.Y:0.#}, {min.Z:0.#}) .. ({max.X:0.#}, {max.Y:0.#}, {max.Z:0.#})");
			Log.Omission("RO-WATERFALL", "waterfall.clock",
				"the waterfall age starts at the scene clock (frac(sceneSeconds / loop)) and copies are desynced by a stable function of the placement; the engine starts each effect at its spawn tick and desyncs by a pointer hash, which the viewer has no event for");
		}
		else
		{
			Console.WriteLine("waterfalls 0: this island places no waterfall particle effect");
		}
		foreach (string skipped in waterfalls.Skipped)
		{
			Log.NotFound("NF-WATERFALL", "waterfall.emitter", skipped);
		}
		EngineCameraPreset? cameraPreset = EngineCameraPreset.Load(session.Source, out string cameraStatus);
		if (cameraPreset == null)
		{
			Console.WriteLine($"NOT FOUND  camera preset: {cameraStatus}");
		}
		// The water surface the engine draws for this island: the ambient document's <Water> block.
		// --no-water removes the pass entirely (and the frame must then equal the previous build).
		WaterPlane? water = options.NoWater ? null : WaterSettings.Load(session.Island, session.Source, session.Profile, terrain, islandScene.Ambient.Water);
		// The placed water splines (rivers/lakes/coastlines) are still drawn by no pass: the surface
		// pass covers the sea only. Keep the omission that was added for them.
		// What the path-keyed decode cache saved; a viewer measurement, so it is reported every run.
		Console.WriteLine($"cache    {TextureDecodeCache.Report()}");
		// ISLAND_GAME_SHADERS=1: report which of the engine's own compiled stages the .fxo cache
		// carries. The FFT ocean can only be the game's if these are present.
		if (ShippedShaderStore.Requested)
		{
			ShippedShaderStore.Probe(session.Source);
		}
		// The Rendering menu lists the game's own Options > Graphics controls, read from the shipped
		// SettingsMenu asset in the same maindata source the scene came from.
		Win32Window.SettingsProvider = () => GraphicsSettingsCatalog.ReadGraphics(session.Source, out _);
		int viewerExit = ViewerApp.Run(options, session.Profile, terrain, tint, water, props, textureReader, cameraPreset, waterfalls);
		if (options.Strict && DebugLog.FailureCount > 0)
		{
			Console.WriteLine($"strict   {DebugLog.FailureCount} warning(s) recorded (RenderOmission / NOT FOUND / ERROR); exit 3");
			return 3;
		}
		return viewerExit;
	}


	/// <summary>
	/// Reports the island's own water payload as read, and says what of it the renderer draws. The
	/// grids and splines are the shipped data; the sea surface pass draws the ocean at sea level
	/// from <c>WaterColorShallow/Deep</c> and samples <c>WaterInfos</c>, so every river/lake/coastline
	/// spline it does not draw is an explicit <c>RO-WATER</c> omission instead of a silent drop.
	/// </summary>

	/// <summary>
	/// Appends the <c>.tmc</c> page's <c>GroundObjects</c> to the prop scene's file and instance
	/// lists. The engine treats them as the terrain's grass/vegetation layer
	/// (<c>ObjectSceneBuilder</c> adds them with <c>AdaptTerrainHeight: true</c> and the
	/// <c>Grass</c> layer). The <c>.prp</c> file names are the same ones the material set's
	/// <c>ObjectFileName</c> entries point at; the instance transform is
	/// <c>R_yaw * T(X, 0, Z)</c> with <c>yaw = -2*pi*RotationByte/255</c>: the engine's
	/// <c>GroundObjectYawRadians</c> divides by the float literal <c>255.0f</c>
	/// (<c>0x141ddf610</c>, <c>0x14550de68</c>), not by 256 (ANNO1800-09 §7.3 row 10).
	/// </summary>
	private static IslandScene AddGroundObjects(IslandScene scene, TerrainMesh terrain)
	{
		if (terrain.GroundObjects.Count == 0)
		{
			return scene;
		}
		List<string> files = new(scene.PropFiles);
		List<IslandPropInstance> instances = new(scene.PropInstances);
		Dictionary<string, int> index = new(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < files.Count; i++)
		{
			index[files[i]] = i;
		}
		int addedFiles = 0;
		int drawn = 0;
		float minCoverage = float.MaxValue, maxCoverage = float.MinValue;
		foreach (GroundObjectPlacement ground in terrain.GroundObjects)
		{
			if (!index.TryGetValue(ground.FileName, out int fileIndex))
			{
				fileIndex = files.Count;
				index[ground.FileName] = fileIndex;
				files.Add(ground.FileName);
				addedFiles++;
			}
			float yaw = -2f * MathF.PI * Math.Clamp(ground.RotationByte, 0f, 255f) / 255f;
			// The record's <Coverages> array is one byte per instance (0..255, TerrainBuilder.MeshPages.cs:220-241):
			// the engine's per-instance grass coverage. It becomes the instance alpha the plant
			// shaders test/dither against (QueueShippedPlant reads instance.Color.W as that alpha).
			float coverage = Math.Clamp(ground.Coverage, 0f, 255f) / 255f;
			if (coverage <= 0f)
			{
				continue;
			}
			instances.Add(new IslandPropInstance(
				fileIndex,
				new Float3(ground.X, 0f, ground.Z),
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw),
				new Float3(1f, 1f, 1f),
				new Vector4(1f, 1f, 1f, coverage),
				AdaptTerrainHeight: true));
			drawn++;
			minCoverage = MathF.Min(minCoverage, coverage);
			maxCoverage = MathF.Max(maxCoverage, coverage);
		}
		Console.WriteLine($"groundobjects  {terrain.GroundObjects.Count:N0} .tmc instance(s) appended to the prop scene over {addedFiles} new .prp file(s); <Coverages> applied as the instance alpha: {drawn:N0} drawn (coverage {minCoverage:0.###}..{maxCoverage:0.###}), {terrain.GroundObjects.Count - drawn:N0} at coverage 0 and skipped");
		return scene with { PropFiles = files, PropInstances = instances };
	}

	/// <summary>
	/// Compares the engine-side scene reader's header with the terrain builder's own read of the same
	/// <c>rd3d.data</c>. Both must agree: a difference means the renderer is using a value the island's
	/// document does not carry, which is the one way a viewer value can silently replace game data.
	/// </summary>
	private static void CrossCheckReader(IslandScene scene, TerrainMesh terrain)
	{
		IslandSceneHeader header = scene.Header;
		List<string> differ = new();
		List<string> absent = new();
		void Compare(string field, object? reader, object? builder)
		{
			if (reader is null && terrain.MissingHeaderFields.Contains(field))
			{
				absent.Add(field);
				return;
			}
			if (!Equals(reader, builder))
			{
				differ.Add($"{field}: IslandSceneLoader {reader?.ToString() ?? "NOT FOUND"} vs TerrainBuilder {builder?.ToString() ?? "NOT FOUND"}");
			}
		}
		Compare("Terrain/NodeSize", header.NodeSize, terrain.NodeSize);
		Compare("Terrain/PageSize", header.PageSize, terrain.PageSize);
		Compare("Terrain/NodesPerMeshCluster", header.NodesPerMeshCluster, terrain.NodesPerMeshCluster);
		Compare("Terrain/UnitScale", header.UnitScale, terrain.UnitScale);
		Compare("Terrain/MinMeshLevel", header.MinMeshLevel, terrain.MinMeshLevel);
		Compare("Terrain/TintPageSize", header.TintPageSize, terrain.TintPageSize);
		Compare("GridWidth*UnitScale", header.GridWidth is { } width && header.UnitScale is { } unitX ? width * unitX : (float?)null, terrain.GridWorldX);
		Compare("GridHeight*UnitScale", header.GridHeight is { } height && header.UnitScale is { } unitZ ? height * unitZ : (float?)null, terrain.GridWorldZ);
		if (absent.Count > 0)
		{
			// Both readers saw the field missing; the builder's 0 is the neutral identity already
			// printed as a RenderOmission by TerrainBuilder, so it is not a second disagreement.
			Console.WriteLine($"reader   cross-check: {string.Join(", ", absent)} NOT FOUND in the document by both readers (builder uses the neutral 0, reported above)");
		}
		Console.WriteLine(differ.Count == 0
			? $"reader   cross-check: IslandSceneLoader and TerrainBuilder agree on all {8 - absent.Count} present rd3d header value(s) (node {terrain.NodeSize}, page {terrain.PageSize}, cluster {terrain.NodesPerMeshCluster}, unit {terrain.UnitScale}, minMeshLevel {terrain.MinMeshLevel}, tintPage {terrain.TintPageSize}, grid {terrain.GridWorldX}x{terrain.GridWorldZ} WS)"
			: $"RenderOmission  reader cross-check: {differ.Count} rd3d value(s) differ between the engine-side reader and the terrain builder ({string.Join("; ", differ)})");
	}
}
