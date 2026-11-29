using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped <c>data/config/game/camera.xml</c> camera configuration, as the engine's own reader
/// parses it (<c>0x140b502e0</c>):
///
/// <code>
/// &lt;Normal&gt;
///   &lt;Presets&gt;   &lt;Preset ID Height Pitch MinPitch MaxPitch Fov ExtendedZoom …/&gt; … &lt;/Presets&gt;
///   &lt;Settings MinZoomPreset MaxZoomPreset DefaultPreset ZoomDuration ZoomSensivity
///              MouseRotSpeed MinFromHeight MinTerrainDistance Drift… HeightSoftness …/&gt;
/// &lt;/Normal&gt;
/// </code>
///
/// The engine stores the preset record at these byte offsets (reader <c>0x140b502e0</c>):
/// <c>+0x1c</c> ID, <c>+0x20</c> Height, <c>+0x24</c> −Pitch, <c>+0x28</c> −MaxPitch,
/// <c>+0x2c</c> −MinPitch, <c>+0x30</c> Fov, <c>+0x34</c> ExtendedZoom, <c>+0x38</c>
/// EdgeScrollingSpeed, <c>+0x3c</c> GamepadPanningSpeed. The settings record stores
/// <c>+0x10</c> MaxZoomPreset, <c>+0x14</c> MinZoomPreset, <c>+0x18</c> DefaultPreset,
/// <c>+0x28</c> MinFromHeight, <c>+0x2c</c> MinTerrainDistance.
///
/// <para>
/// Height is the distance the preset applies along the camera's look direction
/// (<c>0x1413e57d0</c> computes <c>eye = focus − direction · Height</c>); azimuth is not shipped and
/// is runtime camera state.
/// </para>
/// </summary>
internal sealed record EngineCameraPreset(
	int Id,
	float Height,
	float Pitch,
	float MinPitch,
	float MaxPitch,
	float FieldOfView,
	float MinZoomHeight,
	float MaxZoomHeight,
	int MinZoomId,
	int MaxZoomId,
	IReadOnlyList<OrbitCamera.ZoomPresetStep> ZoomLadder,
	float? ZoomDurationMs,
	float? MinFromHeight,
	float? MinTerrainDistance,
	string Path)
{
	/// <summary>
	/// The shipped camera document. This is the same value as
	/// <see cref="IslandEditor.Core.Games.GamePathTable.CameraFile"/> (<c>config/game/camera.xml</c>)
	/// with the profile's <c>DataFolder</c> prefix; it is stated here because <see cref="Load"/> is
	/// handed only the data source (the caller in <c>Program.cs</c> owns the profile).
	/// </summary>
	public const string GamePath = "data/config/game/camera.xml";

	/// <summary>One <c>&lt;Preset&gt;</c> record: the zoom ladder the engine steps through.</summary>
	private sealed record Preset(int Id, float Height, float Pitch, float MinPitch, float MaxPitch, float Fov);

	public static EngineCameraPreset? Load(IGameDataSource source, out string status)
	{
		status = $"{GamePath} NOT FOUND";
		if (!source.TryFind(GamePath, out _))
		{
			return null;
		}

		string text = Encoding.UTF8.GetString(source.Read(GamePath));
		Match normal = Regex.Match(text, "<Normal>(?<body>.*?)</Normal>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		string body = normal.Success ? normal.Groups["body"].Value : text;

		Dictionary<int, Preset> presets = new();
		foreach (Match preset in Regex.Matches(body, "<Preset\\b(?<attributes>[^>]*)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
		{
			string attributes = preset.Groups["attributes"].Value;
			if (!Attribute(attributes, "ID", out int id)
				|| !Attribute(attributes, "Height", out float height)
				|| !Attribute(attributes, "Pitch", out float pitch)
				|| !Attribute(attributes, "Fov", out float fov))
			{
				continue;
			}
			if (height <= 0f || fov <= 0f || !float.IsFinite(height) || !float.IsFinite(fov) || !float.IsFinite(pitch))
			{
				continue;
			}
			// Viewer-neutral pole guard (just under ±90°, the single definition is
			// OrbitCamera.PitchLimit), used only when the shipped Preset record omits
			// MinPitch/MaxPitch. Not a game value: the shipped attributes win whenever present.
			float minPitch = Attribute(attributes, "MinPitch", out float min) ? min : -OrbitCamera.PitchLimit;
			float maxPitch = Attribute(attributes, "MaxPitch", out float max) ? max : OrbitCamera.PitchLimit;
			presets[id] = new Preset(id, height, pitch, minPitch, maxPitch, fov);
		}

		// <Settings> is a single element; its ID-valued fields select which presets bound the zoom.
		Match settings = Regex.Match(body, "<Settings\\b(?<attributes>[^>]*)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (!settings.Success)
		{
			status = $"{GamePath} has no readable <Normal><Settings>";
			return null;
		}
		string settingsAttributes = settings.Groups["attributes"].Value;
		if (!Attribute(settingsAttributes, "DefaultPreset", out int defaultId)
			|| !Attribute(settingsAttributes, "MinZoomPreset", out int minZoomId)
			|| !Attribute(settingsAttributes, "MaxZoomPreset", out int maxZoomId))
		{
			status = $"{GamePath} <Normal><Settings> is missing DefaultPreset/MinZoomPreset/MaxZoomPreset";
			return null;
		}
		if (!presets.TryGetValue(defaultId, out Preset? selected))
		{
			status = $"{GamePath} DefaultPreset {defaultId} has no Preset record";
			return null;
		}
		if (!presets.TryGetValue(minZoomId, out Preset? minZoom) || !presets.TryGetValue(maxZoomId, out Preset? maxZoom))
		{
			status = $"{GamePath} MinZoomPreset {minZoomId} / MaxZoomPreset {maxZoomId} name no Preset record";
			return null;
		}

		// The zoom ladder is the shipped preset range, ordered by Height: the engine's zoom moves the
		// preset index between MinZoomPreset and MaxZoomPreset and each preset carries its own Fov.
		List<OrbitCamera.ZoomPresetStep> ladder = presets.Values
			.Where(p => p.Id >= minZoomId && p.Id <= maxZoomId)
			.OrderBy(p => p.Height)
			.Select(p => new OrbitCamera.ZoomPresetStep(p.Height, p.Fov))
			.ToList();

		status = $"{GamePath} <Normal><Preset ID=\"{defaultId}\"> (zoom {minZoomId}..{maxZoomId}, {ladder.Count} step(s))";
		return new EngineCameraPreset(
			selected.Id,
			selected.Height,
			selected.Pitch,
			selected.MinPitch,
			selected.MaxPitch,
			selected.Fov,
			minZoom.Height,
			maxZoom.Height,
			minZoom.Id,
			maxZoom.Id,
			ladder,
			Attribute(settingsAttributes, "ZoomDuration", out float zoomDuration) && zoomDuration > 0f ? zoomDuration : null,
			Attribute(settingsAttributes, "MinFromHeight", out float minFromHeight) ? minFromHeight : null,
			Attribute(settingsAttributes, "MinTerrainDistance", out float minTerrainDistance) ? minTerrainDistance : null,
			GamePath);
	}

	private static bool Attribute(string attributes, string name, out int value)
	{
		value = default;
		Match match = Regex.Match(attributes, @"\b" + Regex.Escape(name) + @"\s*=\s*""(?<value>-?\d+)""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		return match.Success && int.TryParse(match.Groups["value"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
	}

	private static bool Attribute(string attributes, string name, out float value)
	{
		value = default;
		Match match = Regex.Match(attributes, @"\b" + Regex.Escape(name) + @"\s*=\s*""(?<value>-?(?:\d+(?:\.\d*)?|\.\d+))""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		return match.Success && float.TryParse(match.Groups["value"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
	}

	private static bool Attribute(string attributes, string name, out string? value)
	{
		value = null;
		Match match = Regex.Match(attributes, @"\b" + Regex.Escape(name) + @"\s*=\s*""(?<value>[^""]*)""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		return match.Success && !string.IsNullOrEmpty(value = match.Groups["value"].Value);
	}
}

