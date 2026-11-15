using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace IslandEditor.Core.Games;

/// <summary>
/// The engine's own <c>engine.ini</c> — a JSON document the game writes to
/// <c>%USERPROFILE%\Documents\Anno 1800\config\engine.ini</c>.
/// <para>
/// Every field here is read from that shipped/engine-written file. Nothing is defaulted from
/// plausibility: when the file or a key is absent the property is <c>null</c> and the caller must
/// treat it as NOT FOUND. The blocks that matter to the viewer are <c>Window</c> (size, fullscreen
/// mode, frame, gamma), <c>Debugging</c> (failure / test-data highlighting) and <c>Capture</c>
/// (the engine's own screenshot settings).
/// </para>
/// </summary>
public sealed class EngineIni
{
	private EngineIni(string path, JsonDocument document)
	{
		SourcePath = path;
		Document = document;
	}

	public string SourcePath { get; }

	private JsonDocument Document { get; }

	/// <summary>Reads an engine.ini, or returns null when it does not exist.</summary>
	public static EngineIni? Load(string path)
	{
		if (!File.Exists(path))
		{
			return null;
		}
		try
		{
			return new EngineIni(path, JsonDocument.Parse(File.ReadAllText(path)));
		}
		catch (JsonException)
		{
			return null;
		}
	}

	/// <summary>
	/// Default location the engine writes to. The product folder comes from the game profile
	/// (<see cref="GameInstallEvidence.UserConfigFolder"/>, the shipped Documents folder name), so
	/// the engine layer does not carry a game name of its own.
	/// </summary>
	public static string DefaultPath => DefaultPathFor(GameProfiles.All[0]);

	public static string DefaultPathFor(GameProfile profile)
	{
		ArgumentNullException.ThrowIfNull(profile, "profile");
		string folder = profile.Install.UserConfigFolder ?? string.Empty;
		return Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
			folder,
			"config",
			"engine.ini");
	}

	/// <summary>Reads <c>"Block": { "Key": value }</c>, returning null when either is absent.</summary>
	public int? Int(string block, string key)
	{
		return TryGet(block, key, out JsonElement element) && element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int value)
			? value
			: null;
	}

	/// <summary>Reads a boolean, returning null when absent or not a boolean.</summary>
	public bool? Bool(string block, string key)
	{
		return TryGet(block, key, out JsonElement element) && element.ValueKind is JsonValueKind.True or JsonValueKind.False
			? element.GetBoolean()
			: null;
	}

	/// <summary>Reads a 64-bit integer, returning null when absent. Needed for packed colours.</summary>
	public long? Long(string block, string key)
	{
		return TryGet(block, key, out JsonElement element) && element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out long value)
			? value
			: null;
	}

	/// <summary>Reads a number as double, returning null when absent.</summary>
	public double? Double(string block, string key)
	{
		return TryGet(block, key, out JsonElement element) && element.ValueKind == JsonValueKind.Number
			? element.GetDouble()
			: null;
	}

	/// <summary>Reads a string, returning null when absent or not a string.</summary>
	public string? String(string block, string key)
	{
		return TryGet(block, key, out JsonElement element) && element.ValueKind == JsonValueKind.String
			? element.GetString()
			: null;
	}

	/// <summary>True when the block and key both exist, whatever the value type.</summary>
	public bool Has(string block, string key) => TryGet(block, key, out _);

	private bool TryGet(string block, string key, out JsonElement element)
	{
		element = default;
		return Document.RootElement.ValueKind == JsonValueKind.Object
			&& Document.RootElement.TryGetProperty(block, out JsonElement section)
			&& section.ValueKind == JsonValueKind.Object
			&& section.TryGetProperty(key, out element);
	}

	// Window ---------------------------------------------------------------------------------

	/// <summary><c>Window.ScreenXSize</c> — the engine's requested back-buffer width.</summary>
	public int? ScreenXSize => Int("Window", "ScreenXSize");

	/// <summary><c>Window.ScreenYSize</c> — the engine's requested back-buffer height.</summary>
	public int? ScreenYSize => Int("Window", "ScreenYSize");

	/// <summary>
	/// <c>Window.FullscreenType</c>. The observed shipped value is <c>2</c>; what each integer means
	/// is <b>UNKNOWN</b> — the enum was not recovered, so the viewer must not interpret it.
	/// </summary>
	public int? FullscreenType => Int("Window", "FullscreenType");

	/// <summary><c>Window.NoWindowFrame</c> — drop the window frame (borderless).</summary>
	public bool? NoWindowFrame => Bool("Window", "NoWindowFrame");

	/// <summary><c>Window.Resizeable</c> — the window may be resized.</summary>
	public bool? Resizeable => Bool("Window", "Resizeable");

	/// <summary><c>Window.Gamma</c> — the shipped value is 1.0.</summary>
	public double? Gamma => Double("Window", "Gamma");

	// Debugging ------------------------------------------------------------------------------

	/// <summary>
	/// <c>Debugging.EnableFailureHighlighting</c>. The engine's default is <c>false</c>. What the
	/// engine does when it is true is only partly known: the shipped failure object and texture are
	/// in <c>data/graphics/effects/failure/</c> (see docs/anno1800/engine/ENGINE-DEBUGGING.md), but no engine reader
	/// for this key was located, so the trigger semantics are UNKNOWN.
	/// </summary>
	public bool? EnableFailureHighlighting => Bool("Debugging", "EnableFailureHighlighting");

	/// <summary><c>Debugging.FailureConfigFileName</c> — shipped path of the failure object config.</summary>
	public string? FailureConfigFileName => String("Debugging", "FailureConfigFileName");

	/// <summary><c>Debugging.FailureTextureFileName</c> — shipped path of the failure texture.</summary>
	public string? FailureTextureFileName => String("Debugging", "FailureTextureFileName");

	/// <summary><c>Debugging.EnableTestDataHighlighting</c>.</summary>
	public bool? EnableTestDataHighlighting => Bool("Debugging", "EnableTestDataHighlighting");

	/// <summary><c>Debugging.TestDataConfigFileName</c>.</summary>
	public string? TestDataConfigFileName => String("Debugging", "TestDataConfigFileName");

	/// <summary><c>Debugging.TestDataTextureFileName</c>.</summary>
	public string? TestDataTextureFileName => String("Debugging", "TestDataTextureFileName");

	/// <summary>
	/// <c>Debugging.TestDataConfigColor</c>, packed <c>0xAARRGGBB</c>. The shipped value
	/// <c>4278255615</c> is <c>0xFF00FFFF</c> (opaque cyan).
	/// </summary>
	public long? TestDataConfigColor => Long("Debugging", "TestDataConfigColor");

	/// <summary><c>Debugging.EnableFindHardcodedStringMode</c>.</summary>
	public bool? EnableFindHardcodedStringMode => Bool("Debugging", "EnableFindHardcodedStringMode");

	/// <summary><c>Debugging.GetTextsFromToolOne</c>.</summary>
	public bool? GetTextsFromToolOne => Bool("Debugging", "GetTextsFromToolOne");

	/// <summary>
	/// <c>Debugging.DebugInfoServerPort</c> (shipped <c>1800</c>). No <c>DebugInfoServer</c> string
	/// exists in the exe, so the server itself is <b>NOT FOUND</b>; the value is exposed as data only.
	/// </summary>
	public int? DebugInfoServerPort => Int("Debugging", "DebugInfoServerPort");

	/// <summary><c>Debugging.DebugInfoServerName</c> (shipped <c>"Anno 7"</c>).</summary>
	public string? DebugInfoServerName => String("Debugging", "DebugInfoServerName");

	/// <summary><c>Debugging.PauseCallInThreadDuringLoading</c>.</summary>
	public bool? PauseCallInThreadDuringLoading => Bool("Debugging", "PauseCallInThreadDuringLoading");

	/// <summary><c>Debugging.DisableInputWhenClientIsNotFocused</c>.</summary>
	public bool? DisableInputWhenClientIsNotFocused => Bool("Debugging", "DisableInputWhenClientIsNotFocused");

	// Capture --------------------------------------------------------------------------------

	/// <summary><c>Capture.Prefix</c> (shipped <c>"Frame_"</c>).</summary>
	public string? CapturePrefix => String("Capture", "Prefix");

	/// <summary><c>Capture.Format</c> (shipped <c>"bmp"</c>).</summary>
	public string? CaptureFormat => String("Capture", "Format");

	/// <summary><c>Capture.ScreenshotFormat</c> (shipped <c>"jpg"</c>).</summary>
	public string? ScreenshotFormat => String("Capture", "ScreenshotFormat");

	/// <summary><c>Capture.FixedFPS</c> (shipped <c>30</c>).</summary>
	public int? CaptureFixedFps => Int("Capture", "FixedFPS");

	// RenderEngine ---------------------------------------------------------------------------

	/// <summary><c>RenderEngine.QualitySetting</c> (shipped <c>"UltraHigh"</c>).</summary>
	public string? QualitySetting => String("RenderEngine", "QualitySetting");

	/// <summary><c>RenderEngine.DeviceType</c> (shipped <c>"DX12"</c>).</summary>
	public string? DeviceType => String("RenderEngine", "DeviceType");

	/// <summary><c>RenderEngine.Adapter</c> (shipped <c>0</c>).</summary>
	public int? Adapter => Int("RenderEngine", "Adapter");

	/// <summary>
	/// <c>RenderEngine.LightBoundToCamera</c> - the game's Options &gt; Graphics "Fix Sun Position" switch,
	/// inverted: option On is <c>false</c> (sun fixed), option Off is <c>true</c> (light bound to the camera).
	/// Live read 2026-11-09: switching the option from On to Off and applying took byte
	/// [0x1462bc270+0x38] from 0 to 1 and scene flags from 0x1 to 0x3; getter 0x1403f1c6b is the same <c>sete</c>.
	/// </summary>
	public bool? LightBoundToCamera => Bool("RenderEngine", "LightBoundToCamera");

	/// <summary>
	/// <c>RenderEngine.DisableTMMU</c>: switches the texture memory manager off. Read into settings+0x35 by the
	/// serializer <c>0x140a6f7a0</c> (<c>FUN_1400c4110(param_2, "DisableTMMU" 0x1450ff6d0, param_1 + 0x35)</c>);
	/// docs/anno1800/engine/ANNO1800-ENGINE-MEMORY-PERFORMANCE.md.
	/// </summary>
	public bool? DisableTmmu => Bool("RenderEngine", "DisableTMMU");

	/// <summary>
	/// One Options &gt; Graphics level of a preset: <c>RenderEngine.&lt;tier&gt;.&lt;key&gt;</c>, e.g.
	/// <c>RenderEngine.UltraHigh.SMAA</c>. The engine writes one block per preset (Low..UltraHigh, Custom).
	/// </summary>
	public int? TierOption(string tier, string key)
	{
		return Document.RootElement.ValueKind == JsonValueKind.Object
			&& Document.RootElement.TryGetProperty("RenderEngine", out JsonElement engine)
			&& engine.ValueKind == JsonValueKind.Object
			&& engine.TryGetProperty(tier, out JsonElement block)
			&& block.ValueKind == JsonValueKind.Object
			&& block.TryGetProperty(key, out JsonElement value)
			&& value.ValueKind == JsonValueKind.Number
			&& value.TryGetInt32(out int number)
			? number
			: null;
	}

	/// <summary><c>RenderEngine.LoadRenderDocDLL</c>.</summary>
	public bool? LoadRenderDocDll => Bool("RenderEngine", "LoadRenderDocDLL");

	/// <summary>One line per value the viewer can use, with the block/key it came from.</summary>
	public IEnumerable<string> Describe()
	{
		yield return $"source {SourcePath}";
		foreach ((string block, string key, object? value) in new (string, string, object?)[]
		{
			("RenderEngine", "DeviceType", DeviceType),
			("RenderEngine", "Adapter", Adapter),
			("RenderEngine", "QualitySetting", QualitySetting),
			("RenderEngine", "LoadRenderDocDLL", LoadRenderDocDll),
			("Window", "ScreenXSize", ScreenXSize),
			("Window", "ScreenYSize", ScreenYSize),
			("Window", "FullscreenType", FullscreenType),
			("Window", "NoWindowFrame", NoWindowFrame),
			("Window", "Resizeable", Resizeable),
			("Window", "Gamma", Gamma),
			("Capture", "Prefix", CapturePrefix),
			("Capture", "Format", CaptureFormat),
			("Capture", "ScreenshotFormat", ScreenshotFormat),
			("Capture", "FixedFPS", CaptureFixedFps),
			("Debugging", "EnableFailureHighlighting", EnableFailureHighlighting),
			("Debugging", "FailureConfigFileName", FailureConfigFileName),
			("Debugging", "FailureTextureFileName", FailureTextureFileName),
			("Debugging", "EnableTestDataHighlighting", EnableTestDataHighlighting),
			("Debugging", "TestDataConfigFileName", TestDataConfigFileName),
			("Debugging", "TestDataTextureFileName", TestDataTextureFileName),
			("Debugging", "TestDataConfigColor", TestDataConfigColor is { } color ? $"0x{color:X8}" : null),
			("Debugging", "EnableFindHardcodedStringMode", EnableFindHardcodedStringMode),
			("Debugging", "GetTextsFromToolOne", GetTextsFromToolOne),
			("Debugging", "DebugInfoServerPort", DebugInfoServerPort),
			("Debugging", "DebugInfoServerName", DebugInfoServerName),
			("Debugging", "PauseCallInThreadDuringLoading", PauseCallInThreadDuringLoading),
			("Debugging", "DisableInputWhenClientIsNotFocused", DisableInputWhenClientIsNotFocused),
		})
		{
			string shown = value switch
			{
				null => "NOT FOUND",
				bool flag => flag ? "true" : "false",
				double number => number.ToString("0.####", CultureInfo.InvariantCulture),
				IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
				_ => value.ToString() ?? "",
			};
			yield return $"ini      {block}.{key} = {shown}";
		}
	}
}
