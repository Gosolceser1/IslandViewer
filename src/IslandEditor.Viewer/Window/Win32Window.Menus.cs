using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>Menu bar: command ids, menu construction, check marks and window-level menu commands.</summary>
public static partial class Win32Window
{
	// Menu command ids, shared with Dx12Viewer.OnMenuCommand.
	public const int IdExit = 1000;
	public const int IdLogPanel = 1010;
	public const int IdFailuresOnly = 1011;
	public const int IdLogGrouped = 1012;
	public const int IdModuleAll = 1020;
	public const int IdModuleBase = 1021; // + (int)LogModule
	public const int IdFullscreen = 1030;
	public const int IdVsync = 1031;
	public const int IdFailureMarkers = 1040;
	public const int IdLevelBase = 1050; // + (int)LogLevel
	public const int IdQualityBase = 1070; // + tier index
	public const int IdShowSettings = 1080;
	public const int IdWindowed = 1090;
	public const int IdBorderless = 1091;
	public const int IdResolutionBase = 1100; // + index into Resolutions
	public const int IdViewDistanceBase = 1130; // + enginesettings QualityLevel index
	public const int IdTextureBase = 1140; // + TextureQuality tier
	public const int IdTerrainBase = 1150; // + TerrainQuality tier
	public const int IdAntiAliasBase = 1160; // + index into AntiAliasChoices
	public const int IdShaderBase = 1170; // + Shader Quality tier
	public const int IdFpsCapBase = 1180; // + index into Dx12Viewer.FpsCapChoices
	public const int IdStageBase = 1190; // + index into IslandStage.Choices

	/// <summary>The Anti-Aliasing row's shipped choices with their sample counts.</summary>
	private static readonly (string Label, int Samples)[] AntiAliasChoices = [("Off", 1), ("2x", 2), ("4x", 4), ("8x", 8)];

	/// <summary>Windowed sizes offered by the Rendering menu. These are window sizes, not a claim
	/// about any game setting: the engine's own resolution lives in engine.ini Window.ScreenXSize/YSize.</summary>
	private static readonly (int Width, int Height)[] Resolutions =
	{
		(1280, 720),
		(1600, 900),
		(1920, 1080),
		(2560, 1440),
		(3840, 2160),
	};
	public const int IdOpenLog = 1060;
	public const int IdAbout = 1061;
	public const int IdExplainMissing = 1062;
	public const int IdOpenGameFolder = 1063;
	public const int IdShortcuts = 1064;
	public const int IdPalette = 1065;
	public const int IdIslandBase = 2000; // + index into _islands (File > Open Island)

	/// <summary>
	/// Every setting on the game's Options &gt; Graphics screen that this renderer cannot honour yet,
	/// with the reason. Listed so the menu is complete, greyed so it cannot be mistaken for working.
	/// </summary>
	private static readonly (string Name, string Reason)[] NotImplementedGraphics =
	{
		("Adjust Gamma", "read from engine.ini Window.Gamma at start through the engine formula (0x141e68376); no in-app slider"),
		("SMAA", "settings+0x64 has no reader in .text (NOT FOUND, docs/anno1800/engine/ENGINE-ANTIALIASING.md)"),
		("Shader Quality", "selects the SHADER_QUALITY build (0x141e98723) of the shipped plant shaders; passes still on hand-written shaders do not use it"),
		("Shadow Quality", "the engine's map size and partition count are constructor values the tier does not change; the consumer of settings+0x54 is NOT FOUND (docs/anno1800/engine/ENGINE-SETTINGS-RE-RESULTS.md section 4)"),
		("Post-Processing", "tone map, dither, gamma, bloom, eye adaptation and the colour-grading LUT are applied; the filmic tone-map branch and stencil-gated darkening are not"),
		("Fix Sun Position", "not modelled: the viewer always uses the shipped <LightDirection>. Engine: [0x1462bc270+0x38] sets scene flag 2, and 0x141e44785 then sets sun azimuth = camera azimuth + [scene+0x7a8]; the producer of that offset is NOT FOUND, so the rule is not applied"),
		("Graphics Adapter", "engine.ini RenderEngine.Adapter picks the DXGI adapter at start (INFERRED as an EnumAdapters1 index); no in-app switch"),
		("FidelityFX SR 1.0", "not implemented; cUpscaleMipBias stays 0, which matches the game when FSRUpscaling is 0"),
		("Lighting Quality", "one shipped light graph (Moderate_Global_03 at the local <Time>)"),
		("Water Quality", "Water >= 2 enables screen-space reflections (0x141e4a36e -> posteffect_ssr.fx) and the reflection setup at 0x141d5733f/0x141e670e6; the viewer water has no SSR pass"),
		("Object Quality", "per-object LOD switching follows the View Distance tier's LODDistances; the per-tier distance and screen-size culling is live under Rendering > View Distance"),
		("Terrain Quality", "bake budget, LOD bias and bakes per frame are applied (Rendering > Terrain Quality); the other fields 0x14f8dd560 writes, such as BUMP_ENABLED and CAVITY_MAP, are not modelled"),
		("Feedback Quality", "not implemented"),
	};

	private static nint _viewMenu;
	private static nint _optionsMenu;
	private static nint _renderMenu;

	/// <summary>
	/// The shipped graphics menu, read from <c>maindata</c> by the caller that owns the data source.
	/// Null means the caller has not supplied it (the menu then omits the shipped-options submenu).
	/// </summary>
	public static Func<IReadOnlyList<IslandEditor.Sequence.GameSettingOption>>? SettingsProvider { get; set; }

	/// <summary>
	/// Builds the menu bar. Every item maps to a feature the viewer already had on a key, so the
	/// menu exposes the existing controls rather than inventing new behaviour.
	/// </summary>
	private static void BuildMenu(nint hwnd)
	{
		nint file = CreatePopupMenu();
		AppendMenuW(file, MfString, IdOpenGameFolder, "Open &Game Folder...	Ctrl+O");
		AppendMenuPopup(file, MfPopup, BuildIslandMenu(), $"Open &Island  ({_islands.Count})	Ctrl+I");
		(nint versions, int versionCount) = BuildVersionMenu();
		AppendMenuPopup(file, MfPopup, versions, versionCount > 0 ? $"Island &versions of this island  ({versionCount})" : "Island &versions of this island  (none)");
		AppendMenuW(file, MfSeparator, 0, null);
		AppendMenuW(file, MfString, IdExit, "E&xit\tEsc");

		_viewMenu = CreatePopupMenu();
		AppendMenuW(_viewMenu, MfString, IdLogPanel, "Log &panel\tF1");
		AppendMenuW(_viewMenu, MfString, IdFailuresOnly, "&Failures only\tF2");
		AppendMenuW(_viewMenu, MfString, IdLogGrouped, "&Grouped by subsystem\tF5");
		nint modules = CreatePopupMenu();
		AppendMenuW(modules, MfString, IdModuleAll, "&All modules");
		foreach (LogModule module in Enum.GetValues<LogModule>())
		{
			AppendMenuW(modules, MfString, IdModuleBase + (int)module, DebugLog.ModuleName(module));
		}
		AppendMenuPopup(_viewMenu, MfPopup, modules, "&Module filter\tF3");
		AppendMenuW(_viewMenu, MfSeparator, 0, null);
		AppendMenuW(_viewMenu, MfString, IdFullscreen, "&Fullscreen\tF11");

		_optionsMenu = CreatePopupMenu();
		AppendMenuW(_optionsMenu, MfString, IdFailureMarkers, "&Failure markers\tF4");
		nint levels = CreatePopupMenu();
		foreach (LogLevel level in Enum.GetValues<LogLevel>())
		{
			AppendMenuW(levels, MfString, IdLevelBase + (int)level, DebugLog.LevelName(level).Trim());
		}
		AppendMenuPopup(_optionsMenu, MfPopup, levels, "Log &level");
		// Island stage: every object is kept; the stage decides whether the ones the game hides
		// (Mesh/InitialVisibility 0, Mesh/OnlyVisibleInEditor 1) are drawn. Reloads the island in place.
		nint stages = CreatePopupMenu();
		for (int i = 0; i < IslandEditor.Sequence.IslandStage.Choices.Length; i++)
		{
			AppendMenuW(stages, MfString, IdStageBase + i, IslandEditor.Sequence.IslandStage.Choices[i].Label + " (reloads the island)");
		}
		AppendMenuPopup(_optionsMenu, MfPopup, stages, "Island &stage");

		// Rendering: mirrors the game's Options > Graphics screen item for item. Items the renderer can
		// honour are live; the rest are listed with the reason, never as a dropdown that does nothing.
		_renderMenu = CreatePopupMenu();
		nint resolutions = CreatePopupMenu();
		for (int i = 0; i < Resolutions.Length; i++)
		{
			AppendMenuW(resolutions, MfString, IdResolutionBase + i, $"{Resolutions[i].Width}x{Resolutions[i].Height}");
		}
		AppendMenuPopup(_renderMenu, MfPopup, resolutions, "&Resolution");
		nint windowMode = CreatePopupMenu();
		AppendMenuW(windowMode, MfString, IdWindowed, "&Windowed");
		AppendMenuW(windowMode, MfString, IdBorderless, "&Borderless Full Screen\tF11");
		AppendMenuPopup(_renderMenu, MfPopup, windowMode, "Window &Mode");
		nint presets = CreatePopupMenu();
		for (int i = 0; i < EngineQualitySettings.TierOrder.Length; i++)
		{
			AppendMenuW(presets, MfString, IdQualityBase + i, EngineQualitySettings.TierOrder[i]);
		}
		AppendMenuPopup(_renderMenu, MfPopup, presets, "&Graphics Quality");
		// View Distance: switches the enginesettings QualityLevel whose ObjectViewDistance /
		// PropFadeDistanceMultiplier / MinimumObjectSizeInPixels the prop cull reads every frame.
		nint viewDistance = CreatePopupMenu();
		for (int i = 0; i < EngineQualitySettings.TierOrder.Length; i++)
		{
			AppendMenuW(viewDistance, MfString, IdViewDistanceBase + i, $"{EngineQualitySettings.TierOrder[i]} (QualityLevel{i})");
		}
		AppendMenuPopup(_renderMenu, MfPopup, viewDistance, "View &Distance");
		nint textureQuality = CreatePopupMenu();
		for (int i = 0; i < TextureQuality.Tiers.Length; i++)
		{
			AppendMenuW(textureQuality, MfString, IdTextureBase + i, $"{TextureQuality.Tiers[i]} (reloads the viewer)");
		}
		AppendMenuPopup(_renderMenu, MfPopup, textureQuality, "&Texture Quality");
		nint terrainQuality = CreatePopupMenu();
		for (int i = 0; i < TextureQuality.Tiers.Length; i++)
		{
			AppendMenuW(terrainQuality, MfString, IdTerrainBase + i, $"{TextureQuality.Tiers[i]} (reloads the viewer)");
		}
		AppendMenuPopup(_renderMenu, MfPopup, terrainQuality, "T&errain Quality");
		nint antiAlias = CreatePopupMenu();
		for (int i = 0; i < AntiAliasChoices.Length; i++)
		{
			AppendMenuW(antiAlias, MfString, IdAntiAliasBase + i, $"{AntiAliasChoices[i].Label} (reloads the viewer)");
		}
		AppendMenuPopup(_renderMenu, MfPopup, antiAlias, "&Anti-Aliasing");
		AppendMenuW(_renderMenu, MfString, IdVsync, "Enable &V-Sync\tV");
		// Viewer frame-rate cap (the surf steps once per frame, so its speed follows the frame rate).
		nint fpsCap = CreatePopupMenu();
		for (int i = 0; i < Dx12Viewer.FpsCapChoices.Length; i++)
		{
			int cap = Dx12Viewer.FpsCapChoices[i];
			AppendMenuW(fpsCap, MfString, IdFpsCapBase + i, cap == 0 ? "Off" : cap == Dx12Viewer.FpsCapMonitor ? "Monitor refresh rate" : $"{cap} fps");
		}
		AppendMenuPopup(_renderMenu, MfPopup, fpsCap, "Frame rate &cap");
		AppendMenuW(_renderMenu, MfSeparator, 0, null);
		AppendMenuW(_renderMenu, MfString, IdShowSettings, "Show &settings in log");

		nint missing = CreatePopupMenu();
		// The shipped menu itself, read from maindata: every control the SettingsMenu asset 'GraphicSettings'
		// declares, with its shipped choices. A choice the viewer implements runs the same command as the
		// live item above; one it does not stays greyed, because a control that does nothing would be a lie.
		IReadOnlyList<IslandEditor.Sequence.GameSettingOption> shipped = SettingsProvider?.Invoke() ?? [];
		foreach (IslandEditor.Sequence.GameSettingOption option in shipped)
		{
			if (option.Hidden)
			{
				continue;
			}
			nint choices = CreatePopupMenu();
			bool live = false;
			if (option.Choices.Count == 0)
			{
				if (option.Key.Contains("Options VSync", StringComparison.Ordinal))
				{
					AppendMenuW(choices, MfString, IdVsync, "Toggle	V");
					live = true;
				}
				else
				{
					AppendMenuW(choices, MfString | MfGrayed, 0, "slider (shipped; value is user state)");
				}
			}
			else
			{
				foreach (string choice in option.Choices)
				{
					int command = ShippedChoiceCommand(option.Key, choice);
					live |= command != 0;
					AppendMenuW(choices, command != 0 ? MfString : MfString | MfGrayed, command, choice);
				}
			}
			AppendMenuPopup(missing, MfPopup, choices, live ? $"{option.Label}  [{option.Key}]" : $"{option.Label}  [{option.Key}]  (not implemented)");
		}
		if (shipped.Count > 0)
		{
			AppendMenuW(missing, MfSeparator, 0, null);
			AppendMenuW(missing, MfString, IdExplainMissing, "&Explain these in the log");
			AppendMenuPopup(_renderMenu, MfPopup, missing, "Shipped &options (maindata)");
		}

		nint help = CreatePopupMenu();
		AppendMenuW(help, MfString, IdPalette, "&Command palette...	Ctrl+K");
		AppendMenuW(help, MfString, IdShortcuts, "&Keyboard shortcuts	?");
		AppendMenuW(help, MfSeparator, 0, null);
		AppendMenuW(help, MfString, IdOpenLog, "Open &log file");
		AppendMenuW(help, MfString, IdAbout, "&About");

		nint menu = CreateMenu();
		AppendMenuPopup(menu, MfPopup, file, "&File");
		AppendMenuPopup(menu, MfPopup, _viewMenu, "&View");
		AppendMenuPopup(menu, MfPopup, _renderMenu, "&Rendering");
		AppendMenuPopup(menu, MfPopup, _optionsMenu, "&Options");
		AppendMenuPopup(menu, MfPopup, help, "&Help");
		_menuRoot = menu;
		if (hwnd != nint.Zero)
		{
			SetMenu(hwnd, menu);
			DrawMenuBar(hwnd);
		}
		RefreshMenuChecks();
	}

	/// <summary>The menu command a shipped option's choice maps to, or 0 when the viewer does not implement it.</summary>
	private static int ShippedChoiceCommand(string key, string choice)
	{
		static int Find(IReadOnlyList<string> names, string choice)
		{
			string wanted = choice.Replace(" ", "", StringComparison.Ordinal);
			for (int i = 0; i < names.Count; i++)
			{
				if (string.Equals(names[i].Replace(" ", "", StringComparison.Ordinal), wanted, StringComparison.OrdinalIgnoreCase))
				{
					return i;
				}
			}
			return -1;
		}
		static int From(int commandBase, int index) => index < 0 ? 0 : commandBase + index;
		bool Is(string name) => key.Contains("Options " + name, StringComparison.Ordinal);
		if (Is("WindowMode"))
		{
			return choice.Equals("Windowed", StringComparison.OrdinalIgnoreCase) ? IdWindowed : choice.Equals("Windowed Fullscreen", StringComparison.OrdinalIgnoreCase) ? IdBorderless : 0;
		}
		if (Is("GraphicsQuality"))
		{
			return From(IdQualityBase, Find(EngineQualitySettings.TierOrder, choice));
		}
		if (Is("ViewDistance"))
		{
			return From(IdViewDistanceBase, Find(EngineQualitySettings.TierOrder, choice));
		}
		if (Is("Texture"))
		{
			return From(IdTextureBase, Find(TextureQuality.Tiers, choice));
		}
		if (Is("Terrain"))
		{
			return From(IdTerrainBase, Find(TextureQuality.Tiers, choice));
		}
		if (Is("Shader"))
		{
			return From(IdShaderBase, Find(TextureQuality.Tiers, choice));
		}
		if (Is("AntiAlias"))
		{
			return From(IdAntiAliasBase, Find(AntiAliasChoices.Select(item => item.Label).ToArray(), choice));
		}
		return 0;
	}

	/// <summary>The game's engine.ini value behind one Options &gt; Graphics item, or "engine.ini: n/a".</summary>
	private static string GameValue(IslandEditor.Core.Games.EngineIni? ini, string? tier, string name)
	{
		if (ini == null)
		{
			return "engine.ini not found";
		}
		string Tier(string key) => tier != null && ini.TierOption(tier, key) is { } v ? $"{tier}.{key} {v}" : $"{key} n/a";
		return name switch
		{
			"Adjust Gamma" => ini.Gamma is { } g ? $"Window.Gamma {g:0.##}" : "Window.Gamma n/a",
			"Anti-Aliasing" => $"{Tier("Anti-Aliasing")}, {Tier("SMAA")}",
			"Shader Quality" => Tier("Shader"),
			"Shadow Quality" => Tier("Shadow"),
			"Post-Processing" => Tier("PostEffects"),
			"View Distance" => Tier("ViewDistance"),
			"Fix Sun Position" => ini.LightBoundToCamera is { } bound ? $"LightBoundToCamera {(bound ? "true" : "false")}" : "LightBoundToCamera n/a",
			"Graphics Adapter" => ini.Adapter is { } a ? $"Adapter {a}" : "Adapter n/a",
			"FidelityFX SR 1.0" => Tier("FSRUpscaling"),
			"Texture Quality" => Tier("Texture"),
			"Lighting Quality" => Tier("Lighting"),
			"Water Quality" => Tier("Water"),
			"Object Quality" => Tier("Object"),
			"Terrain Quality" => Tier("Terrain"),
			"Feedback Quality" => Tier("FeedbackQualityLevel"),
			_ => "",
		};
	}

	/// <summary>Pushes the current viewer state into the menu check marks.</summary>
	public static void RefreshMenuChecks()
	{
		if (_viewMenu == nint.Zero || _optionsMenu == nint.Zero)
		{
			return;
		}
		CheckMenuItem(_viewMenu, IdLogPanel, _viewer?.LogPanelVisible == true ? MfChecked : 0);
		CheckMenuItem(_viewMenu, IdFailuresOnly, _viewer?.ShowFailuresOnly == true ? MfChecked : 0);
		CheckMenuItem(_viewMenu, IdLogGrouped, _viewer?.ShowGrouped == true ? MfChecked : 0);
		CheckMenuItem(_viewMenu, IdFullscreen, _fullscreen ? MfChecked : 0);
		CheckMenuItem(_optionsMenu, IdFailureMarkers, FailureMarkers.Enabled ? MfChecked : 0);
		if (_renderMenu != nint.Zero)
		{
			CheckMenuItem(_renderMenu, IdVsync, _viewer?.VSync == true ? MfChecked : 0);
			for (int i = 0; i < Dx12Viewer.FpsCapChoices.Length; i++)
			{
				CheckMenuItem(_renderMenu, IdFpsCapBase + i, _viewer?.FpsCap == Dx12Viewer.FpsCapChoices[i] ? MfChecked : 0);
			}
			CheckMenuItem(_renderMenu, IdWindowed, _fullscreen ? 0 : MfChecked);
			CheckMenuItem(_renderMenu, IdBorderless, _fullscreen ? MfChecked : 0);
			(int clientWidth, int clientHeight) = ClientSize(_hwnd);
			for (int i = 0; i < Resolutions.Length; i++)
			{
				bool active = !_fullscreen && Resolutions[i].Width == clientWidth && Resolutions[i].Height == clientHeight;
				CheckMenuItem(_renderMenu, IdResolutionBase + i, active ? MfChecked : 0);
			}
			for (int i = 0; i < EngineQualitySettings.TierOrder.Length; i++)
			{
				bool active = IsActiveQualityPreset(EngineQualitySettings.TierOrder[i], TerrainBuilder.QualityTier, GameQualityPreset.Current?.Name);
				CheckMenuItem(_renderMenu, IdQualityBase + i, active ? MfChecked : 0);
				CheckMenuItem(_renderMenu, IdViewDistanceBase + i, _viewer?.ViewDistanceTier == i ? MfChecked : 0);
			}
			for (int i = 0; i < TextureQuality.Tiers.Length; i++)
			{
				CheckMenuItem(_renderMenu, IdTextureBase + i, TextureQuality.Tier == i ? MfChecked : 0);
				CheckMenuItem(_renderMenu, IdTerrainBase + i, TerrainQuality.Tier == i ? MfChecked : 0);
				CheckMenuItem(_renderMenu, IdShaderBase + i, Dx12Viewer.ActiveShaderQuality == i ? MfChecked : 0);
			}
			for (int i = 0; i < AntiAliasChoices.Length; i++)
			{
				CheckMenuItem(_renderMenu, IdAntiAliasBase + i, _viewer?.MsaaSamples == AntiAliasChoices[i].Samples ? MfChecked : 0);
			}
		}
		foreach (LogModule module in Enum.GetValues<LogModule>())
		{
			CheckMenuItem(_viewMenu, IdModuleBase + (int)module, DebugLog.ModuleFilter == module ? MfChecked : 0);
		}
		CheckMenuItem(_viewMenu, IdModuleAll, DebugLog.ModuleFilter == null ? MfChecked : 0);
		foreach (LogLevel level in Enum.GetValues<LogLevel>())
		{
			CheckMenuItem(_optionsMenu, IdLevelBase + (int)level, DebugLog.Threshold == level ? MfChecked : 0);
		}
		for (int i = 0; i < IslandEditor.Sequence.IslandStage.Choices.Length; i++)
		{
			CheckMenuItem(_optionsMenu, IdStageBase + i, IslandEditor.Sequence.IslandStage.Current == IslandEditor.Sequence.IslandStage.Choices[i].Kind ? MfChecked : 0);
		}
	}

	/// <summary>
	/// Window-level graphics settings, handled here rather than in the viewer because they are window
	/// concerns: resolution and windowed/borderless mode.
	/// </summary>
	private static bool HandleWindowCommand(int id)
	{
		if (id == IdPalette)
		{
			_viewer?.OpenPalette(PaletteCommands());
			return true;
		}
		if (id == IdOpenGameFolder)
		{
			OpenGameFolder();
			return true;
		}
		if (id >= IdIslandBase && id < IdIslandBase + _islands.Count)
		{
			OpenIsland(id - IdIslandBase);
			return true;
		}
		if (id >= IdStageBase && id < IdStageBase + IslandEditor.Sequence.IslandStage.Choices.Length)
		{
			SetIslandStage(IslandEditor.Sequence.IslandStage.Choices[id - IdStageBase].Kind);
			return true;
		}
		if (id >= IdQualityBase && id < IdQualityBase + EngineQualitySettings.TierOrder.Length)
		{
			// The Graphics Quality row is the engine's preset bundle, not just the cull tier: the
			// shipped preset changes Texture / Terrain / Shader / Anti-Aliasing / ViewDistance / VSync
			// together (engine.ini "UltraHigh": {...}), so the viewer restarts with the whole preset
			// applied instead of silently changing only the prop cull.
			string tier = EngineQualitySettings.TierOrder[id - IdQualityBase];
			if (!IsActiveQualityPreset(tier, TerrainBuilder.QualityTier, GameQualityPreset.Current?.Name))
			{
				Relaunch("--quality", tier);
			}
			return true;
		}
		if (id >= IdTextureBase && id < IdTextureBase + TextureQuality.Tiers.Length)
		{
			int tier = id - IdTextureBase;
			if (tier != TextureQuality.Tier)
			{
				Relaunch("--texture", TextureQuality.Tiers[tier]);
			}
			return true;
		}
		if (id >= IdTerrainBase && id < IdTerrainBase + TextureQuality.Tiers.Length)
		{
			int tier = id - IdTerrainBase;
			if (tier != TerrainQuality.Tier)
			{
				Relaunch("--terrain", TextureQuality.Tiers[tier]);
			}
			return true;
		}
		if (id >= IdShaderBase && id < IdShaderBase + TextureQuality.Tiers.Length)
		{
			int tier = id - IdShaderBase;
			if (tier != Dx12Viewer.ActiveShaderQuality)
			{
				Relaunch("--shader", TextureQuality.Tiers[tier]);
			}
			return true;
		}
		if (id >= IdAntiAliasBase && id < IdAntiAliasBase + AntiAliasChoices.Length)
		{
			(string label, int samples) = AntiAliasChoices[id - IdAntiAliasBase];
			if (samples != _viewer?.MsaaSamples)
			{
				Relaunch("--msaa", label);
			}
			return true;
		}
		if (id == IdExplainMissing)
		{
			IslandEditor.Core.Games.EngineIni? ini = IslandEditor.Core.Games.EngineIni.Load(IslandEditor.Core.Games.EngineIni.DefaultPath);
			foreach ((string name, string reason) in NotImplementedGraphics)
			{
				Console.WriteLine($"RenderOmission  settings {name} [{GameValue(ini, ini?.QualitySetting, name)}]: {reason}");
			}
			return true;
		}
		if (id == IdWindowed)
		{
			SetBorderlessFullscreen(false);
			return true;
		}
		if (id == IdBorderless)
		{
			SetBorderlessFullscreen(true);
			return true;
		}
		if (id >= IdResolutionBase && id < IdResolutionBase + Resolutions.Length)
		{
			(int width, int height) = Resolutions[id - IdResolutionBase];
			SetClientSize(width, height);
			return true;
		}
		return false;
	}

	/// <summary>File &gt; Open Game Folder: a validated folder is remembered and opens in a new viewer.</summary>
	private static void OpenGameFolder()
	{
		string? folder = GameFolderPicker.Ask(message => Console.WriteLine($"NOT FOUND  {message}"));
		if (folder == null)
		{
			return;
		}
		string host = Environment.ProcessPath ?? Environment.GetCommandLineArgs()[0];
		var psi = new System.Diagnostics.ProcessStartInfo(host) { UseShellExecute = false };
		if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
		{
			psi.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
		}
		psi.ArgumentList.Add(folder);
		try
		{
			System.Diagnostics.Process.Start(psi);
		}
		catch (Exception exc) when (exc is System.ComponentModel.Win32Exception or InvalidOperationException)
		{
			// The other relaunch paths already caught this; this one threw out of the window procedure.
			Console.WriteLine($"NOT FOUND  could not start a viewer for {folder}: {exc.Message}");
			return;
		}
		Console.WriteLine($"game     opening {folder} in a new viewer; this one closes");
		PostMessage(_hwnd, WmClose, nint.Zero, nint.Zero);
	}

	/// <summary>Starts a new viewer with one option changed; this one closes, as for File &gt; Open Island.</summary>
	private static void Relaunch(string flag, string value)
	{
		if (StartRelaunch(flag, value))
		{
			PostMessage(_hwnd, WmClose, nint.Zero, nint.Zero);
		}
	}

	/// <summary>
	/// The rows the engine.ini preset bundle supplies (Program.Viewer: Texture / Terrain / Shader /
	/// Anti-Aliasing). A command-line value for one of them overrides the preset, so a Graphics Quality
	/// relaunch drops them; otherwise a Texture choice made earlier silently survived the new preset.
	/// </summary>
	private static readonly string[] PresetRowFlags = ["--texture", "--terrain", "--shader", "--msaa"];

	/// <summary>
	/// True when the Graphics Quality row <paramref name="tier"/> is the running state: the prop-cull
	/// tier matches, and the engine.ini preset (when one was loaded) is that same named preset. A
	/// Custom preset therefore checks no row, which is the truth. The check mark and the click handler
	/// both use this, so a checked row never relaunches and an unchecked one always does.
	/// </summary>
	internal static bool IsActiveQualityPreset(string tier, string? activeTier, string? presetName)
	{
		return string.Equals(tier, activeTier, StringComparison.OrdinalIgnoreCase)
			&& (presetName == null || string.Equals(tier, presetName, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>The relaunch command line: <paramref name="flag"/> set, and for --quality the preset rows removed.</summary>
	internal static List<string> RelaunchArguments(IReadOnlyList<string> arguments, string flag, string value)
	{
		List<string> kept = [];
		bool quality = string.Equals(flag, "--quality", StringComparison.OrdinalIgnoreCase);
		for (int i = 0; i < arguments.Count; i++)
		{
			if (quality && i + 1 < arguments.Count && PresetRowFlags.Contains(arguments[i], StringComparer.OrdinalIgnoreCase))
			{
				Console.WriteLine($"settings Graphics Quality {value}: dropping {arguments[i]} {arguments[i + 1]} so the preset supplies that row");
				i++;
				continue;
			}
			kept.Add(arguments[i]);
		}
		return TextureQuality.WithOption(kept, flag, value);
	}

	/// <summary>Launches a copy of this process with <paramref name="flag"/> set; false (and logged) if it cannot start.</summary>
	internal static bool StartRelaunch(string flag, string value)
	{
		string[] argv = Environment.GetCommandLineArgs();
		string host = Environment.ProcessPath ?? argv[0];
		var psi = new System.Diagnostics.ProcessStartInfo(host) { UseShellExecute = false };
		if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
		{
			psi.ArgumentList.Add(argv[0]); // the viewer .dll
		}
		foreach (string argument in RelaunchArguments(argv[1..], flag, value))
		{
			psi.ArgumentList.Add(argument);
		}
		try
		{
			System.Diagnostics.Process.Start(psi);
			Console.WriteLine($"settings reloading with {flag} {value} in a new viewer; this one closes");
			return true;
		}
		catch (Exception exc) when (exc is System.ComponentModel.Win32Exception or InvalidOperationException)
		{
			Console.WriteLine($"NOT FOUND  could not start a viewer with {flag} {value}: {exc.Message}");
			return false;
		}
	}

	/// <summary>Resizes so the CLIENT area is exactly the requested size.</summary>
	private static void SetClientSize(int width, int height)
	{
		if (_hwnd == nint.Zero)
		{
			return;
		}
		if (_fullscreen)
		{
			// A borderless client is the monitor, so a window size cannot apply. Leave fullscreen and
			// apply the choice instead of ignoring the click (the old behaviour only logged it, which
			// is what made a resolution change look like it did nothing).
			Console.WriteLine($"window   resolution {width}x{height}: leaving borderless fullscreen and applying it");
			SetBorderlessFullscreen(false);
		}
		if (IsZoomed(_hwnd))
		{
			// Windows ignores SetWindowPos sizing on a maximised window; restore first.
			ShowWindow(_hwnd, SwRestore);
		}
		GetWindowRect(_hwnd, out RECT window);
		GetClientRect(_hwnd, out RECT client);
		int borderX = (window.right - window.left) - (client.right - client.left);
		int borderY = (window.bottom - window.top) - (client.bottom - client.top);
		SetWindowPos(_hwnd, nint.Zero, window.left, window.top, width + borderX, height + borderY, SwpNoZOrder);
		Console.WriteLine($"window   resolution {width}x{height} applied (client {ClientSize(_hwnd).Width}x{ClientSize(_hwnd).Height}); the renderer follows the client size each frame");
	}
}
