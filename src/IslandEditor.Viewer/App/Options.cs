using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

internal sealed record Options
{
	public required string? GameFolder { get; init; }
	public required string Island { get; init; }
	public required string? Screenshot { get; init; }
	public required int Width { get; init; }
	public required int Height { get; init; }
	public required bool Probe { get; init; }
	public required bool Software { get; init; }
	public required int? Level { get; init; }
	public required string? DumpTint { get; init; }
	public required string? DumpHeightPages { get; init; }
	public required bool NoWater { get; init; }
	public required bool NoTint { get; init; }
	public required long? StreamBudgetBytes { get; init; }
	public required int StreamWalkSteps { get; init; }
	public required float? Yaw { get; init; }
	public required float? Pitch { get; init; }
	public required float? Distance { get; init; }
	public required string? Target { get; init; }
	public required string? StreamShots { get; init; }
	public required bool DumpProps { get; init; }
	public required bool NoProps { get; init; }
	public required bool DumpLut { get; init; }
	public required bool FailureMarkers { get; init; }
	public required bool EyeAdaptation { get; init; }
	public required bool ExplicitSize { get; init; }
	public required bool TraceReader { get; init; }
	public required int? BakeEdge { get; init; }
	public required bool NoEventLog { get; init; }
	public required bool DebugDevice { get; init; }
	public required bool GpuValidation { get; init; }
	public required string? DebugViewsPath { get; init; }
	public required string? Quality { get; init; }
	public required string? DebugDump { get; init; }
	/// <summary><c>--water-debug &lt;path&gt;</c>: writes the full water data-flow report (archive source → reader → GPU → binding → shader).</summary>
	public required string? WaterDebug { get; init; }
	public required bool Wpf { get; init; }
	public required bool Strict { get; init; }
	public required int? TextureTier { get; init; }
	public required int? TerrainTier { get; init; }
	/// <summary><c>--stage everything|quest|start</c>: which island stage to draw (<see cref="IslandStage"/>); the viewer default is quest (everything except editor-only objects).</summary>
	public required IslandStageKind Stage { get; init; }
	public required int? MsaaSamples { get; init; }
	public required double? SceneSeconds { get; init; }
	/// <summary><c>--game-speed 2|3|4</c>: the 117 game clock level (shipped asset GUID 140416: 2 Normal = 1, 3 Fast = 2, 4 Fastest = 5).</summary>
	public required int? GameSpeedLevel { get; init; }
	/// <summary><c>--paused</c>: start the 117 game clock paused (game time stalls, real time keeps running).</summary>
	public required bool StartPaused { get; init; }
	public required int WarmupFrames { get; init; }
	public required bool HeightAgreement { get; init; }
	/// <summary>Headless pick after the screenshot: "x,y" back-buffer pixel(s), several separated by ';'.</summary>
	public string? Pick { get; init; }
	/// <summary>Where the picked inspector body is written: &lt;stem&gt;-N.png and .txt.</summary>
	public string? PickOut { get; init; }

	public static Options Parse(string[] args)
	{
		string? game = null;
		string? island = null;
		string? screenshot = null;
		int width = 3840;
		int height = 2160;
		bool explicitSize = false;
		bool probe = false;
		bool software = false;
		bool noWater = false;
		bool noTint = false;
		long? streamBudgetBytes = null;
		int streamWalkSteps = 0;
		float? yaw = null;
		float? pitch = null;
		float? distance = null;
		string? target = null;
		string? streamShots = null;
		bool dumpProps = false;
		bool noProps = false;
		bool wpf = false;
		bool strict = false;
		bool dumpLut = false;
		bool failureMarkers = false;
		bool eyeAdaptation = false;
		bool traceReader = false;
		bool noEventLog = false;
		bool debugDevice = false;
		bool gpuValidation = false;
		bool heightAgreement = false;
		string? debugViewsPath = null;
		string? quality = null;
		string? debugDump = null;
		string? waterDebug = null;
		int? bakeEdge = null;
		int? level = null;
		int? textureTier = null;
		int? terrainTier = null;
		IslandStageKind stage = IslandStageKind.QuestObjects;
		int? msaaSamples = null;
		double? sceneSeconds = null;
		int? gameSpeedLevel = null;
		bool startPaused = false;
		int warmupFrames = 0;
		string? dumpTint = null;
		string? dumpHeightPages = null;
		string? pick = null;
		string? pickOut = null;
		List<string> positional = new();
		for (int i = 0; i < args.Length; i++)
		{
			switch (args[i])
			{
				case "--pick":
					pick = args[++i];
					break;
				case "--pick-out":
					pickOut = args[++i];
					break;
				case "--screenshot":
					screenshot = args[++i];
					break;
				case "--size":
					string[] parts = args[++i].Split('x');
					width = int.Parse(parts[0], CultureInfo.InvariantCulture);
					height = int.Parse(parts[1], CultureInfo.InvariantCulture);
					if (width <= 0 || height <= 0)
					{
						throw new InvalidDataException($"--size needs positive numbers, got {width}x{height}");
					}
					explicitSize = true;
					break;
				case "--pitch":
					pitch = float.Parse(args[++i], CultureInfo.InvariantCulture);
					break;
				case "--distance":
					distance = float.Parse(args[++i], CultureInfo.InvariantCulture);
					break;
				case "--target":
					target = RequireTarget(args[++i]);
					break;
				case "--level":
					level = int.Parse(args[++i], CultureInfo.InvariantCulture);
					break;
				case "--quality":
					quality = args[++i];
					break;
				case "--texture":
					// Texture Quality: 0..2 or Low/Medium/High (TextureQuality, 0x141c359bc).
					int tier = TextureQuality.ParseTier(args[++i]);
					if (tier < 0)
					{
						throw new InvalidDataException($"--texture needs 0..2 or {string.Join("/", TextureQuality.Tiers)}, got '{args[i]}'");
					}
					textureTier = tier;
					break;
				case "--stage":
					// Island stage: everything (nothing hidden), quest (InitialVisibility 0 drawn), start (game start).
					stage = IslandStage.Parse(args[++i])
						?? throw new InvalidDataException($"--stage needs {string.Join("/", IslandStage.Choices.Select(choice => choice.Value))}, got '{args[i]}'");
					break;
				case "--terrain":
					// Terrain Quality: 0..2 or Low/Medium/High (TerrainQuality, 0x14f8dd560).
					int terrain = TextureQuality.ParseTier(args[++i]);
					if (terrain < 0)
					{
						throw new InvalidDataException($"--terrain needs 0..2 or {string.Join("/", TextureQuality.Tiers)}, got '{args[i]}'");
					}
					terrainTier = terrain;
					break;
				case "--shader":
					// Shader Quality: 0..2 or Low/Medium/High, the shipped menu choices (SHADER_QUALITY, 0x141e98723).
					int shader = TextureQuality.ParseTier(args[++i]);
					if (shader < 0)
					{
						throw new InvalidDataException($"--shader needs 0..2 or {string.Join("/", TextureQuality.Tiers)}, got '{args[i]}'");
					}
					Dx12Viewer.ShaderQualityOverride = shader;
					break;
				case "--msaa":
					// Anti-Aliasing: Off, 2x, 4x or 8x, the shipped menu choices.
					int samples = AntiAliasing.ParseSamples(args[++i]);
					if (samples < 0)
					{
						throw new InvalidDataException($"--msaa needs Off, 2x, 4x or 8x, got '{args[i]}'");
					}
					msaaSamples = samples;
					break;
				case "--debug-dump":
					debugDump = args[++i];
					break;
				case "--debug-veg":
					// Vegetation shading stage isolation (viewer diagnostic, prints what it does).
					VegDiag.Set(args[++i]);
					break;
				case "--dump-tint":
					dumpTint = args[++i];
					break;
				case "--dump-height-pages":
					dumpHeightPages = args[++i];
					break;
				case "--height-agreement":
					// Diagnostic: pre-synthesize every height page and run the .ctt vs CoarseHeightMap
					// agreement report. It is the whole-island synthesis the per-page build removed,
					// so it stays behind this flag rather than in the load path.
					heightAgreement = true;
					break;
				case "--probe":
					probe = true;
					break;
				case "--software":
					software = true;
					break;
				case "--no-water":
					noWater = true;
					break;
				case "--no-tint":
					noTint = true;
					break;
				case "--stream-budget":
					streamBudgetBytes = (long)(double.Parse(args[++i], CultureInfo.InvariantCulture) * 1024d * 1024d);
					break;
				case "--stream-walk":
					streamWalkSteps = int.Parse(args[++i], CultureInfo.InvariantCulture);
					break;
				case "--yaw":
					yaw = float.Parse(args[++i], CultureInfo.InvariantCulture);
					break;
				case "--stream-shots":
					streamShots = args[++i];
					break;
				case "--why":
					// Load the island like --dump-props and print the placement ledger record(s) whose GUID, asset name,
					// template or config contains the query: why a declared object is or is not drawn.
					PlacementLedgerLog.Why = args[++i];
					dumpProps = true;
					break;
				case "--dump-props":
					dumpProps = true;
					break;
				case "--no-props":
					noProps = true;
					break;
				case "--strict":
					// Any RenderOmission / NOT FOUND / ERROR becomes a non-zero exit, like a warning treated as an error.
					strict = true;
					break;
				case "--wpf":
					// Present the D3D12 frame through WPF D3DImage (D3D12 -> D3D11 -> D3D9Ex bridge).
					wpf = true;
					break;
				case "--dump-lut":
					dumpLut = true;
					break;
				case "--shortcuts":
					Dx12Viewer.ShortcutsAtStart = true; // open the keyboard shortcuts overlay (?) on the first frame
					Dx12Viewer.OverlayInScreenshot = true;
					break;
				case "--palette":
					Dx12Viewer.PaletteAtStart = args[++i]; // open the command palette with this query (screenshots)
					Dx12Viewer.OverlayInScreenshot = true;
					break;
				case "--fps-cap" when i + 1 < args.Length:
					// Frame-rate cap: off | monitor | N fps (default off; a tool, not a viewer rule - the engine has no limiter; Dx12Viewer.FrameCap.cs).
					Dx12Viewer.FpsCapAtStart = Dx12Viewer.ParseFpsCap(args[++i])
						?? throw new ArgumentException($"--fps-cap expects off, monitor or a positive integer, got '{args[i]}'");
					break;
				case "--log-panel":
					// Open the log panel (F1) on the first frame; with --overlay-in-screenshot it is in the image.
					Dx12Viewer.LogPanelAtStart = true;
					break;
				case "--overlay-in-screenshot":
					Dx12Viewer.OverlayInScreenshot = true; // status bar / toasts / panels also go into --screenshot
					break;
				case "--failure-markers":
					failureMarkers = true;
					break;
				case "--eye-adaptation":
					eyeAdaptation = true;
					break;
				case "--game-speed" when i + 1 < args.Length:
					gameSpeedLevel = int.Parse(args[++i], CultureInfo.InvariantCulture);
					if (gameSpeedLevel is not (2 or 3 or 4))
					{
						throw new InvalidDataException("--game-speed takes the 117 game clock level 2 (Normal = 1), 3 (Fast = 2) or 4 (Fastest = 5), from shipped asset GUID 140416");
					}
					break;
				case "--paused":
					startPaused = true;
					break;
				case "--scene-time" when i + 1 < args.Length:
					// The scene instant a screenshot represents, in seconds. A still frame freezes it so
					// the same command renders the same pixels twice; viewer input, not a game value.
					sceneSeconds = double.Parse(args[++i], CultureInfo.InvariantCulture);
					break;
				case "--warmup" when i + 1 < args.Length:
					warmupFrames = int.Parse(args[++i], CultureInfo.InvariantCulture);
					break;
				case "--bake-edge":
					// Overrides the derived albedo/normal atlas edge (power of two, 512..8192). Unset
					// means the island's own density decides, capped by the atlas budget.
					bakeEdge = int.Parse(args[++i], CultureInfo.InvariantCulture);
					break;
				case "--no-event-log":
					noEventLog = true;
					break;
				case "--log-window":
					// Read before this parser runs (Program.AttachLogging): the engine-log console
					// window is off by default, so a launch is one window. Accepted here so it is not
					// an unknown option.
					break;
				case "--menu-script":
					// Test hook: posts WM_COMMAND ids (or "palette", "remove-device") through the menu path, then closes.
					Dx12Viewer.MenuScript = args[++i];
					break;
				case "--debug-device":
					// D3D12 debug layer + InfoQueue drain; every validation message becomes a log line.
					debugDevice = true;
					break;
				case "--gpu-validation":
					// GPU-based validation is very slow; it implies the debug layer.
					gpuValidation = true;
					debugDevice = true;
					break;
				case "--debug-views":
					// Writes tint / material-id / grit-cliff / height PNGs next to the beauty shot.
					debugViewsPath = args[++i];
					break;
				case "--water-debug":
					// Full water data-flow report; no frame change. Written after the screenshot/first frame.
					waterDebug = args[++i];
					break;
				case "--trace-reader":
					// Prints, for every field an island reader returns, the document, the FileDB path
					// and the raw bytes that were decoded — so a substituted value is visible as such.
					traceReader = true;
					break;
				case "--game" when i + 1 < args.Length:
					// --game 1800 | 117 | anno1800 | anno117 | <folder>. A game id resolves to that
					// game's detected install, so a batch run never depends on which game is saved.
					game = ResolveGame(args[++i]);
					break;
				case "--package":
					// Refused by design: the viewer must read the game's own data. An extracted package
					// in the repository is a different source, and rendering from it produced results
					// that were not the shipped game.
					throw new InvalidDataException(
						"--package is not supported: the viewer reads only from <game>\\maindata. " +
						"Launch with \"<game folder>\" <island>.");
				case "--island":
					island = args[++i];
					break;
				default:
					// A mistyped flag used to fall through as a positional and became the game folder.
					if (args[i].StartsWith("--", StringComparison.Ordinal))
					{
						throw new InvalidDataException($"unknown option '{args[i]}'");
					}
					positional.Add(args[i]);
					break;
			}
		}
		// A lone name that is not a folder is an island; the install is then found automatically.
		if (game == null && (positional.Count > 1 || (positional.Count == 1 && Directory.Exists(positional[0]))))
		{
			game = positional[0];
			positional.RemoveAt(0);
		}
		if (island == null && positional.Count > 0)
		{
			island = positional[0];
		}
		// A missing island is resolved by Main from the game's own index (FirstIslandStem), so a
		// flag-only launch such as "--screenshot out.png" still renders a shipped island. No island
		// name is a viewer constant.
		return new Options
		{
			GameFolder = game == null ? null : Path.GetFullPath(game),
			Island = island ?? "",
			Screenshot = screenshot,
			Width = width,
			Height = height,
			Probe = probe,
			Software = software,
			Level = level,
			DumpTint = dumpTint,
			DumpHeightPages = dumpHeightPages,
			NoWater = noWater,
			NoTint = noTint,
			StreamBudgetBytes = streamBudgetBytes,
			StreamWalkSteps = streamWalkSteps,
			Yaw = yaw,
			Pitch = pitch,
			Distance = distance,
			Target = target,
			StreamShots = streamShots,
			DumpProps = dumpProps,
			NoProps = noProps,
			DumpLut = dumpLut,
			FailureMarkers = failureMarkers,
			EyeAdaptation = eyeAdaptation,
			ExplicitSize = explicitSize,
			TraceReader = traceReader,
			BakeEdge = bakeEdge,
			NoEventLog = noEventLog,
			DebugDevice = debugDevice,
			GpuValidation = gpuValidation,
			DebugViewsPath = debugViewsPath,
			Quality = quality,
			DebugDump = debugDump,
			WaterDebug = waterDebug,
			Wpf = wpf,
			Strict = strict,
			TextureTier = textureTier,
			TerrainTier = terrainTier,
			Stage = stage,
			MsaaSamples = msaaSamples,
			SceneSeconds = sceneSeconds,
			GameSpeedLevel = gameSpeedLevel,
			StartPaused = startPaused,
			WarmupFrames = warmupFrames,
			HeightAgreement = heightAgreement,
			Pick = pick,
			PickOut = pickOut,
		};
	}

	/// <summary>Rejects a malformed <c>--target x,y,z</c> here; the camera used to ignore it silently.</summary>
	private static string RequireTarget(string value)	{
		string[] parts = value.Split(',');
		if (parts.Length != 3 || parts.Any(part => !float.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out _)))
		{
			throw new InvalidDataException($"--target needs x,y,z numbers, got '{value}'");
		}
		return value;
	}

	/// <summary>
	/// <c>--game 1800</c> / <c>--game 117</c> names a game and resolves to the install found on this
	/// machine; anything else is a folder path. A named game that is not installed is an error, not a
	/// silent fallback to the other game.
	/// </summary>
	private static string ResolveGame(string value)
	{
		GameId? id = value.Trim().ToLowerInvariant() switch
		{
			"1800" or "anno1800" or "anno-1800" or "anno_1800" => GameId.Anno1800,
			"117" or "anno117" or "anno-117" or "anno_117" or "pax-romana" or "paxromana" => GameId.Anno117,
			_ => null,
		};
		if (id is not { } gameId)
		{
			return value;
		}
		GameProfile profile = GameProfiles.For(gameId);
		string? folder = GameInstallLocator.Find(profile);
		if (folder == null)
		{
			string variable = gameId == GameId.Anno1800 ? "ANNO1800_DIR" : "ANNO117_DIR";
			throw new InvalidDataException($"NOT FOUND  --game {value}: no {profile.DisplayName} install was found (looked through {variable}, the saved choice, Steam, Ubisoft Connect and Epic)");
		}
		return folder;
	}
}
