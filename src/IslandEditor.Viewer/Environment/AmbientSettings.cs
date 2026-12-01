using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The session's ambient document, resolved the way the game resolves it: <c>gamedata.data</c>
/// names <c>GlobalAmbientName</c>, the profile maps that to an <c>ambientsettings/local</c> file.
///
/// The document is the engine's own FileDB text serialization, which closes elements with
/// <c>&lt;/&gt;</c> and is therefore not well-formed XML. Every value is read with a targeted
/// regex on the shipped bytes; nothing is defaulted silently — a missing field comes back null
/// and the caller reports <c>NOT FOUND</c>.
///
/// Fields recovered from `data/config/engine/ambientsettings/local/Moderate_01.xml`
/// (`moderate_3rdparty06_01`):
/// <code>
///   &lt;LightDirection&gt;  x -0.328436  y -0.629321  z  0.704333
///   &lt;Water&gt;&lt;WaterColorDeep&gt;    0.054902  0.160784  0.270588
///   &lt;Water&gt;&lt;WaterColorShallow&gt; 0.000000  0.770000  0.820000
///   &lt;Water&gt;&lt;ViewDepth&gt; 12.0   &lt;Water&gt;&lt;Absorption&gt; 3.5
///   &lt;Exposure&gt; 0.63
/// </code>
/// </summary>
public sealed record AmbientSettings(
	string Path,
	Vector3? LightDirection,
	Vector3? WaterColorDeep,
	Vector3? WaterColorShallow,
	float? ViewDepth,
	float? Absorption,
	float? Exposure,
	Vector3? FogColor,
	float? FogDensity,
	float? Time,
	Vector3? AmbientVariance,
	Vector3? DiffuseVariance,
	string? GlobalName,
	LightingGraph? AmbientGraph,
	LightingGraph? DiffuseGraph,
	float? ToneMappingMaxLinear,
	float? ToneMappingWhite,
	string? LutPath,
	float? ToneMappingEnabled,
	string? DiffuseCubePath0 = null,
	string? DiffuseCubePath1 = null,
	string? DiffuseCubePath2 = null,
	string? SpecularCubePath0 = null,
	string? SpecularCubePath1 = null,
	string? SpecularCubePath2 = null,
	float? EnvironmentRotation = null,
	float? WaveSize = null,
	float? WaveAmplitude = null,
	float? WaveChoppiness = null,
	float? WindDamping = null,
	float? WindStrength = null,
	float? WaveSeed = null,
	float? SunAO = null,
	float? AOIntensity = null,
	float? SpecOcclusionIntensity = null,
	Vector3? SunDirectionUncapped = null,
	float? SessionClockTime = null,
	Vector4? CloudShadowParams = null,
	float? InvertCloudShadows = null,
	// Ambient <WindDirection><x/><y/>: the shipped field behind cbPerFrame.cWindDirection
	// (constants.fxh:109), read by ComputeWind (functions.fxh:739-756). It is the water block's own
	// field, parsed once by AmbientWater; null when the document does not carry it.
	Vector2? WindDirection = null,
	// ---------------------------------------------------------------------------------------
	// Anno 117's DIRECT light fields (docs/anno117/05-CONFIG.md §6.2: 117 has no AmbientGraph /
	// DiffuseGraph / SunColorGraph - 0 of 101 documents - and replaces them with these). Every one
	// stays null on an 1800 document, which is what keeps the 1800 path byte-identical: the two
	// shapes are told apart by the fields below, never by the profile or the file name.
	// ---------------------------------------------------------------------------------------
	/// <summary><c>&lt;Info&gt;&lt;LightColor&gt;</c>: the sun's linear HDR colour, see <see cref="SunDiffuseShare"/>.</summary>
	Vector3? SunRadiance = null,
	/// <summary><c>&lt;Info&gt;&lt;GroundColorAmbient&gt;</c>: the ground-bounce ambient colour.</summary>
	Vector3? GroundColorAmbient = null,
	/// <summary><c>&lt;Info&gt;&lt;AmbientLightFactor&gt;</c>: the engine's multiplier on ambient radiance (constants.fxh:129).</summary>
	float? AmbientLightFactor = null,
	/// <summary><c>&lt;Info&gt;&lt;AmbientLightFactorOcean&gt;</c>: the same multiplier for the ocean (117 functions_water.fxh:893).</summary>
	float? AmbientLightFactorOcean = null,
	/// <summary><c>&lt;Info&gt;&lt;MoonLight&gt;</c>: the moon's radiance, same scale class as <see cref="SunRadiance"/>.</summary>
	Vector3? MoonLight = null,
	/// <summary><c>&lt;Info&gt;&lt;MoonDirection&gt;</c>: the moon's direction of travel (y &lt; 0 points down).</summary>
	Vector3? MoonDirection = null,
	/// <summary><c>&lt;Info&gt;&lt;StaticLightDir&gt;</c>: 1 = the authored sun is the sun, 0 = the sun is swept by the clock.</summary>
	float? StaticLightDir = null,
	/// <summary><c>&lt;Info&gt;&lt;MinSunElevation&gt;</c>: the swept sun's lower elevation (a y component, i.e. sin of the angle).</summary>
	float? MinSunElevation = null,
	/// <summary><c>&lt;Info&gt;&lt;MaxSunElevation&gt;</c>: the swept sun's upper elevation.</summary>
	float? MaxSunElevation = null,
	/// <summary><c>&lt;Info&gt;&lt;UseAtmosphere&gt;</c>: 1 when PhysicalAtmosphere drives the sky and ambient.</summary>
	float? UseAtmosphere = null)
{
	/// <summary>
	/// The engine's per-frame ambient colour: <c>pow(AmbientGraph(t) * AmbientVariance, 2.2)</c>
	/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §1/§8.2, 0x141c719f0 + 0x141e79570). Null when the global graph did
	/// not resolve, in which case the caller prints an omission instead of inventing a colour.
	///
	/// <para>
	/// A 117 document has no graph, so its ambient is the direct-field value
	/// <see cref="DirectAmbientColour"/>; an 1800 document has no direct fields, so it stays exactly
	/// what the graph produced.
	/// </para>
	/// </summary>
	public Vector3? AmbientColour => Shade(AmbientGraph, AmbientVariance) ?? DirectAmbientColour();

	/// <summary>The engine's per-frame diffuse colour, same derivation as <see cref="AmbientColour"/>.</summary>
	public Vector3? DiffuseColour => Shade(DiffuseGraph, DiffuseVariance) ?? SunDiffuseShare;

	/// <summary>
	/// <c>&lt;LightColor&gt;</c> as the value cbPerFrame's <c>cLgtDiffuse</c> must carry for this viewer.
	///
	/// <para>
	/// <b>What the field is.</b> The 117 shaders use it as the sun's radiance directly:
	/// <c>radiance * diffuseColor * nDotL * ao</c> (functions_pbr_lighting.fxh:283-289,
	/// <c>GetAnalyticalDiffuse</c>, <b>no π</b>) with <c>radiance = shadow * cLightBuffer[0].LgtDiffuse</c>
	/// (functions_lighting_base.fxh:1574-1575). 1800's differs: <c>PI * diffuseColor * radiance * nDotL * ao</c>
	/// (reference/shaders/1800/include/functions_pbr_lighting.fxh:328) — and this viewer's terrain and prop
	/// shaders are 1800's form (Terrain.hlsl:1211 <c>PI * radiance * nDotL</c>, Prop.hlsl the same). Feeding
	/// <c>&lt;LightColor&gt;</c> unchanged would light the surface π times too strongly, so the π the 1800
	/// equation adds is removed here, once, instead of changing a shader that 1800 also uses.
	/// </para>
	/// <para>
	/// <b>Why it is a radiance and not a 0..1 colour.</b> Values run to 4.2 (99 of 101 documents; the
	/// triple is the same palette value everywhere, 4.197/3.597/3.198 for 84 of them), and the document's
	/// own tone-map pair agrees: <c>&lt;ToneMappingMaxLinear&gt;/&lt;Exposure&gt;</c> is 0.7/0.55 = 1.27 for
	/// celtic_01 and 0.7/0.28 = 2.50 for egypt_01, i.e. exactly <c>&lt;LightColor&gt; × albedo</c> for
	/// grass (~0.30) and sand (~0.60) — the art is authored so a fully lit surface lands on the tone
	/// curve's linear maximum with this value as the incoming radiance. 1800's comparable number, the
	/// <c>DiffuseGraph</c> peak <c>c.rgb * c.a</c>, is 2.4 (moderate_global_day_night.xml), the same HDR
	/// class, and its colour channels are 0..1 before the <c>c.a</c> scale.
	/// </para>
	/// <para>
	/// INFERRED in one respect: that <c>&lt;LightColor&gt;</c> reaches the shader as <c>LgtDiffuse</c>
	/// unchanged (no other file states the field's consumer, and 117's exe transfer was not read), so
	/// <see cref="ReportDirectLight"/> prints the divisor, the value it used and a
	/// <c>RenderOmission</c> naming that uncertainty. Null on an 1800 document and on a 117 document
	/// without <c>&lt;LightColor&gt;</c> (2 of 101).
	/// </para>
	/// </summary>
	public Vector3? SunDiffuseShare => SunRadiance is { } radiance ? radiance * (1f / MathF.PI) : null;

	/// <summary>
	/// 117's ambient fill, from the two fields the document itself gives that role:
	/// <c>&lt;GroundColorAmbient&gt;</c> (the ground-bounce colour, 0.2 grey in 81 of 101 documents) times
	/// <c>&lt;AmbientLightFactor&gt;</c> (the engine's own multiplier on ambient radiance,
	/// constants.fxh:129 <c>cAmbientLightFactor</c>).
	///
	/// <para>
	/// The directional half of 117's ambient is not a file value: <c>GetAmbientLightDiffuse</c> evaluates
	/// <c>AmbientRadianceSH</c>, a spherical-harmonic radiance <b>computed on the GPU from
	/// PhysicalAtmosphere</b> (functions_pbr_lighting.fxh:9-12, constants.fxh:44-52). That model is not
	/// implemented here, so it is printed as an omission and the ground colour is what remains.
	/// </para>
	/// </summary>
	private Vector3? DirectAmbientColour()
	{
		if (GroundColorAmbient is not { } ground)
		{
			return null;
		}
		// A missing <AmbientLightFactor> (4 of 101 documents) keeps 1, the identity of a multiply; the
		// exe's constructor default for the field is not recovered and ReportDirectLight says so.
		return ground * (AmbientLightFactor ?? 1f);
	}

	/// <summary>
	/// The document has 117's direct light fields instead of 1800's graphs. True for 100 of the 101
	/// shipped 117 ambient documents; the one legacy-shaped 117 file (bob_sreenshots_back.xml) and every
	/// 1800 document are false.
	/// </summary>
	public bool DirectLightFields => StaticLightDir is not null || SunRadiance is not null || MinSunElevation is not null;

	private const float Gamma = 2.2f; // DAT_14550da78

	private Vector3? Shade(LightingGraph? graph, Vector3? variance)
	{
		if (graph is null || Time is not { } time)
		{
			// Neither the session clock nor the document gave a time of day, so there is no honest
			// value to substitute: report the gap and let the caller use its own omission path.
			return null;
		}
		Vector3 linear = graph.Evaluate(time) * (variance ?? Vector3.One);
		return new Vector3(
			MathF.Pow(MathF.Max(linear.X, 0f), Gamma),
			MathF.Pow(MathF.Max(linear.Y, 0f), Gamma),
			MathF.Pow(MathF.Max(linear.Z, 0f), Gamma));
	}

	/// <summary>
	/// The vector to shade with. The shipped <c>LightDirection</c> has a negative Y, i.e. it points
	/// along the direction the light travels (downward). Shading needs the vector *toward* the
	/// light, so this negates it.
	///
	/// That negation is an interpretation of the shipped vector, not a decompiled fact — no
	/// recovered function was found that consumes <c>LightDirection</c> yet. Recorded as such.
	/// </summary>
	public Vector3? TowardLight => LightDirection is { } direction ? -direction : null;

	/// <param name="resolvedSessionClock">
	/// The clock an earlier load resolved from the full archive. The GPU-side resolvers read through a
	/// source that lists only the island's own pages, so they cannot find the session maps themselves.
	/// </param>
	public static AmbientSettings? Load(GameIsland island, IGameDataSource source, GameProfile profile, float? resolvedSessionClock = null)
	{
		string gamedataPath = island.BundlePath + "|gamedata.data";
		if (!source.TryFind(gamedataPath, out _))
		{
			Console.WriteLine("NOT FOUND  gamedata.data (ambient settings)");
			return null;
		}
		FileDbDocument gamedata = FileDbDocument.Read(source.Read(gamedataPath), profile.FileDb, gamedataPath);
		string? ambientName = Text(gamedata, "GameSessionManager/SessionSettings/GlobalAmbientName")
			?? Text(gamedata, "GlobalAmbientName");
		if (ambientName == null)
		{
			Console.WriteLine("NOT FOUND  GlobalAmbientName in gamedata.data");
			return null;
		}
		GamePathTable paths = profile.Paths;
		string? ambientPath = AmbientDocumentIndex.LocalPath(source, paths, ambientName);
		if (ambientPath == null)
		{
			Console.WriteLine($"NOT FOUND  ambient: no local document whose AmbientArea/Name is '{ambientName}' (engine index sub_141dfc590 / sub_141dfdb50)");
			return null;
		}
		string text = Encoding.UTF8.GetString(source.Read(ambientPath));
		// The water block has one parser (AmbientWater); the settings record only carries its values.
		AmbientWater water = AmbientWater.Parse(ambientName, ambientPath, text);
		string? globalName = Leaf(text, "GlobalName");
		// ------------------------------------------------------------------ document shape
		// 117 replaced 1800's graph documents with direct light fields (docs/anno117/05-CONFIG.md
		// §6.2: AmbientGraph/DiffuseGraph/SunColorGraph ship in 0 of 101 117 documents,
		// StaticLightDir/SunDirection in 100). The shape is read from the fields, not from the
		// profile or the file name: the one legacy-shaped 117 file (bob_sreenshots_back.xml) is a
		// genuine 1800-shaped document and must keep going down the 1800 path, and every 1800
		// document is 1800-shaped by construction (0 of 116 carry <SunDirection> or <LightColor>).
		Vector3? sunDirectionField = Vector(text, "SunDirection");
		float? staticLightDir = Number(text, "StaticLightDir");
		bool directFields = sunDirectionField is not null || staticLightDir is not null;
		bool sessionClock = resolvedSessionClock != null;
		// 117 has no <Time> and no graph to evaluate it against, so the 1800 session-clock rule does
		// not apply: the direct fields are the values, and SessionClockTime stays absent.
		float? time = directFields
			? null
			: resolvedSessionClock ?? SessionTime(island, source, profile, Number(text, "Time"), out sessionClock);
		// 117's <SunDirection> is the same quantity 1800's <LightDirection> is - the direction the
		// light travels, cLgtDirection ("e.g. y = -1 for a sun shining down", constants.fxh:115), which
		// shading negates into the toward-light vector. 1800's <LightDirection> is turned by the
		// session clock through SunPath; 117's authored vector is not (its sweep is gated by
		// <StaticLightDir>/<MinSunElevation>/<MaxSunElevation>, reported by ReportDirectLight).
		(Vector3? sunDirection, Vector3? sunUncapped) = directFields
			? (sunDirectionField ?? Vector(text, "LightDirection"), sunDirectionField ?? Vector(text, "LightDirection"))
			: SunDirections(Vector(text, "LightDirection"), time, sessionClock, ambientPath);
		Vector3? ambientVariance = Rgb(text, "AmbientVariance");
		Vector3? diffuseVariance = Rgb(text, "DiffuseVariance");
		LightingGraph? ambientGraph = null;
		LightingGraph? diffuseGraph = null;
		string? globalPath = globalName == null ? null : AmbientDocumentIndex.GlobalPath(source, paths, globalName);
		if (globalPath != null && !source.TryFind(globalPath, out _))
		{
			// The archive stores the global document in lower case; <GlobalName> is mixed case.
			int slash = globalPath.LastIndexOf('/');
			string directory = slash < 0 ? "" : globalPath[..(slash + 1)];
			string lower = directory + globalPath[(slash + 1)..].ToLowerInvariant();
			globalPath = source.TryFind(lower, out _) ? lower : null;
		}
		if (globalPath != null && source.TryFind(globalPath, out _))
		{
			string globalText = Encoding.UTF8.GetString(source.Read(globalPath));
			ambientGraph = Graph(globalText, "AmbientGraph", "DiffuseGraph");
			diffuseGraph = Graph(globalText, "DiffuseGraph", "Atmosphere");
		}
		else if (!directFields)
		{
			Console.WriteLine($"NOT FOUND  global ambient '{globalName ?? "?"}' (ambient/diffuse light colours)");
		}
		// A 117 document has no second document to point at; its own <Name> is what the report lines
		// name, and ReportDirectLight prints the derivation of every value it produced.
		string? documentName = directFields ? Leaf(text, "Name") : globalName;
		AmbientSettings settings = new(
			ambientPath,
			sunDirection,
			water.Deep,
			water.Shallow,
			water.ViewDepth,
			water.Absorption,
			Number(text, "Exposure"),
			Rgb(text, "WeatherFogColor"),
			Number(text, "WeatherFogDensity"),
			time,
			ambientVariance,
			diffuseVariance,
			documentName,
			ambientGraph,
			diffuseGraph,
			Number(text, "ToneMappingMaxLinear"),
			Number(text, "ToneMappingWhite"),
			Leaf(text, "LUTTexturePath"),
			Number(text, "ToneMappingEnabled"),
			Leaf(text, "DiffuseCubePath0"),
			Leaf(text, "DiffuseCubePath1"),
			Leaf(text, "DiffuseCubePath2"),
			Leaf(text, "SpecularCubePath0"),
			Leaf(text, "SpecularCubePath1"),
			Leaf(text, "SpecularCubePath2"),
			Number(text, "EnvironmentRotation"),
			water.WaveSize,
			water.WaveAmplitude,
			water.WaveChoppiness,
			water.WindDamping,
			water.WindStrength,
			water.WaveSeed,
			// cbPerFrame cSunAO / cAOIntensity / cSOIntensity (constants.fxh:100-102). The live
			// cbPerFrame+0xE0 read (0.13, 1, 0.75) equals Moderate_01.xml's values exactly.
			Number(text, "SunAO"),
			Number(text, "AOIntensity"),
			Number(text, "SpecOcclusionIntensity"),
			sunUncapped,
			sessionClock ? time : null,
			// cbShadow cCloudShadows / cInvertCloudShadows (constants_shadow.fxh:28-30). The document
			// serialises the block as <w><x><y><z> (Moderate_01.xml), so the reader orders it itself.
			// These are read because functions_shadow.fxh:184 multiplies the sun by
			// 1 + CalculateCloudShadow(noise, invert) * (1 - invert) * (2 + cCloudShadows.w): with the
			// block left at zero every shipped-effect prop draw gets 1 + 1 * 1 * 2 = 3x its sun.
			CloudShadows(text),
			Number(text, "InvertCloudShadows"),
			water.WindDirection,
			// 117's direct light fields (null on an 1800 document).
			directFields ? Vector(text, "LightColor") : null,
			directFields ? Vector(text, "GroundColorAmbient") : null,
			directFields ? Number(text, "AmbientLightFactor") : null,
			directFields ? Number(text, "AmbientLightFactorOcean") : null,
			directFields ? Vector(text, "MoonLight") : null,
			directFields ? Vector(text, "MoonDirection") : null,
			staticLightDir,
			directFields ? Number(text, "MinSunElevation") : null,
			directFields ? Number(text, "MaxSunElevation") : null,
			directFields ? Number(text, "UseAtmosphere") : null);
		if (directFields)
		{
			settings.ReportDirectLight(text);
		}
		return settings;
	}

	/// <summary>
	/// Prints where every 117 direct-field light constant came from, and names everything the document
	/// carries that this reader does not turn into one. One call per document: the terrain build and the
	/// post chain both resolve the ambient, and the lines must appear once.
	/// </summary>
	internal void ReportDirectLight(string text)
	{
		lock (ReportedDirectFields)
		{
			if (!ReportedDirectFields.Add(Path))
			{
				return;
			}
		}
		string file = Path;
		// ------------------------------------------------------------------ sun direction
		if (LightDirection is { } travel)
		{
			Vector3 toward = -travel;
			Log.Info("ambient117.sun",
				$"light    sun  cLgtDirection ({travel.X:0.####}, {travel.Y:0.####}, {travel.Z:0.####}) -> toward light ({toward.X:0.####}, {toward.Y:0.####}, {toward.Z:0.####})  " +
				$"from {file} <Info><SunDirection> (117's cLgtDirection is the direction of travel, constants.fxh:115, exactly 1800's <LightDirection> role)");
		}
		else
		{
			Log.NotFound("NF-AMBIENT-FIELD", "ambient117.sun",
				$"ambient 117 sun: {file} carries no <SunDirection> (1 of 101 117 ambient documents; the other 100 carry it), so cLgtDirection stays 0 and the analytic sun term is flat");
		}
		// ------------------------------------------------------------------ the StaticLightDir gate
		// <StaticLightDir> is the gate on the authored vector. Measured over all 101 shipped 117
		// ambient documents: every document with StaticLightDir = 1 (27 of 101) carries a unit
		// <SunDirection> that is NOT the straight-down placeholder, and every document with it = 0
		// (73 of 101) carries exactly (0, -1, 0). So 1 = the authored vector is the sun; 0 = the sun is
		// swept by the session clock between <MinSunElevation> and <MaxSunElevation> and the authored
		// vector is the placeholder. The sweep itself is engine code with no template in the file.
		string gate = StaticLightDir switch
		{
			1f => "1 - the authored <SunDirection> IS the sun (every 117 document with this flag set carries a non-placeholder unit vector)",
			0f => "0 - the sun is swept by the session clock between <MinSunElevation> and <MaxSunElevation>, so the authored <SunDirection> is the straight-down placeholder",
			_ => "absent - the gate that selects static vs swept is not in this document",
		};
		string elevations = MinSunElevation is { } min && MaxSunElevation is { } max
			? $"the sweep's elevation range <MinSunElevation> {min.ToString("0.######", CultureInfo.InvariantCulture)} .. <MaxSunElevation> {max.ToString("0.######", CultureInfo.InvariantCulture)} (y components, i.e. sin of the angle)"
			: "<MinSunElevation>/<MaxSunElevation> absent";
		if (StaticLightDir == 1f)
		{
			Log.Info("ambient117.staticLightDir",
				$"light    sun gate <StaticLightDir> {gate}; {elevations} - not applied, the static vector is used as shipped");
		}
		else
		{
			Log.Omission("RO-AMBIENT-FIELD", "ambient117.staticLightDir",
				$"ambient 117 sun gate: {file} <Info><StaticLightDir> {gate}; " +
				$"{elevations}. The sweep's own rule (how the clock maps onto that range, and the azimuth) is engine code that no shipped file " +
				"states and it is NOT modelled: the viewer uses the authored <SunDirection>, which for this document is what the file carries. " +
				"With the sun straight down every terrain normal faces it fully, so the island is lit but the day is not the island's real hour",
				Confidence.Inferred, "docs/anno117/05-CONFIG.md 6.2 (counts over 101 documents)");
		}
		// ------------------------------------------------------------------ sun radiance
		if (SunRadiance is { } radiance && SunDiffuseShare is { } share)
		{
			Log.Info("ambient117.lightColor",
				$"light    sun radiance <LightColor> ({radiance.X:0.####}, {radiance.Y:0.####}, {radiance.Z:0.####}) -> cLgtDiffuse ({share.X:0.####}, {share.Y:0.####}, {share.Z:0.####}) by 1/PI, " +
				$"from {file} <Info><LightColor> (117's GetAnalyticalDiffuse is radiance*albedo*nDotL with no PI, functions_pbr_lighting.fxh:283-289; the viewer's shader is 1800's PI*radiance*nDotL form, Terrain.hlsl:1211)");
			Log.Omission("RO-AMBIENT-FIELD", "ambient117.lightColor.scale",
				$"ambient 117 sun radiance: <LightColor> is used as the sun's linear radiance, divided by PI for the 1800-form shading equation. " +
				"The scale is INFERRED, not proven from the exe: it rests on (1) 117's GetAnalyticalDiffuse having no PI where 1800's has one, (2) the document's own tone-map pair, " +
				$"<ToneMappingMaxLinear>/<Exposure> = {ToneMappingMaxLinear?.ToString("0.####", CultureInfo.InvariantCulture) ?? "?"}/{Exposure?.ToString("0.####", CultureInfo.InvariantCulture) ?? "?"} " +
				$"= {(ToneMappingMaxLinear is { } a && Exposure is { } b && b != 0f ? (a / b).ToString("0.###", CultureInfo.InvariantCulture) : "?")}, which is <LightColor> x a surface albedo of 0.3-0.6, " +
				"and (3) the magnitude being outside 0..1 while 1800's equivalent (DiffuseGraph c.rgb * c.a) peaks at 2.4. If <LightColor> is already radiance/PI the picture is PI times too dark; " +
				"the exe's transfer of the field into cLightBuffer[0].LgtDiffuse was not read",
				Confidence.Inferred, "functions_pbr_lighting.fxh:283-289", "reference/shaders/1800/data/shaders/include/functions_pbr_lighting.fxh:328", "constants.fxh:51");
		}
		else
		{
			Log.NotFound("NF-AMBIENT-FIELD", "ambient117.lightColor",
				$"ambient 117 sun radiance: {file} carries no <LightColor> (2 of 101 117 ambient documents do not), so cLgtDiffuse stays 0 and the sun has no colour");
		}
		// ------------------------------------------------------------------ ambient
		if (GroundColorAmbient is { } ground && AmbientColour is { } ambientColour)
		{
			string factor = AmbientLightFactor is { } f
				? $"<AmbientLightFactor> {f.ToString("0.####", CultureInfo.InvariantCulture)}"
				: "<AmbientLightFactor> absent -> the neutral identity 1";
			Log.Info("ambient117.ambient",
				$"light    ambient  cLgtAmbient ({ambientColour.X:0.####}, {ambientColour.Y:0.####}, {ambientColour.Z:0.####}) = <GroundColorAmbient> " +
				$"({ground.X:0.####}, {ground.Y:0.####}, {ground.Z:0.####}) x {factor}  from {file} <Info> (cAmbientLightFactor multiplies ambient radiance, constants.fxh:129)");
		}
		else
		{
			Log.NotFound("NF-AMBIENT-FIELD", "ambient117.ambient",
				$"ambient 117 ambient: {file} carries no <GroundColorAmbient> (20 of 101 117 ambient documents do not), so cLgtAmbient stays 0 and only the analytic sun lights the surface");
		}
		if (AmbientLightFactor is null)
		{
			Log.Omission("RO-AMBIENT-FIELD", "ambient117.ambientFactor",
				$"ambient 117: {file} carries no <AmbientLightFactor> (4 of 101 117 documents do not; the 3 physical ones use <AmbientFactor> instead), so the multiplier is the neutral identity 1 - " +
				"the exe's constructor default for the field is not recovered");
		}
		Log.Omission("RO-AMBIENT-FIELD", "ambient117.ambient.sh",
			$"ambient 117: the directional half of the ambient is NOT a file value. 117 evaluates AmbientRadianceSH, a spherical-harmonic radiance of the sky (functions_pbr_lighting.fxh:9-24, constants.fxh:44-52), " +
			"and this viewer does not implement the convolution that produces it (ConvolveSkyIrradiance, fx/sky.fx:944-1156): the sky itself is now the document's <PhysicalAtmosphere> (PhysicalSkyPass), but its " +
			"SH coefficients are not extracted, so the ambient the document can supply is the ground colour above and nothing else. " +
			"The viewer's ambient term is moreover gated by EnvIrradiance() - the prefiltered diffuse cube (functions_pbr_lighting.fxh:356-370) - and a 117 document carries no <DiffuseCubePath0/1> (1 of 101 does), " +
			"so that texture is the neutral 1x1 zero face and the ambient term contributes 0 to the frame whatever cLgtAmbient holds",
			Confidence.Inferred, "functions_pbr_lighting.fxh:9-24", "fx/sky.fx:944-1156");
		// ------------------------------------------------------------------ moon
		if (MoonLight is not null || MoonDirection is not null)
		{
			Log.Omission("RO-AMBIENT-FIELD", "ambient117.moon",
				$"ambient 117 moon: <MoonDirection> {(MoonDirection is { } md ? $"({md.X:0.####}, {md.Y:0.####}, {md.Z:0.####})" : "absent")} and <MoonLight> " +
				$"{(MoonLight is { } ml ? $"({ml.X:0.####}, {ml.Y:0.####}, {ml.Z:0.####})" : "absent")} are read but not applied: in 117 the moon's contribution arrives through the same " +
				"atmosphere integral as the sun (functions_atmosphere.fxh:108-122, SampleAtmosphere 'ASF_MOON'), which is not implemented, and the viewer has a single analytic light " +
				"(cLgtDirection) whose colour comes from <LightColor>",
				Confidence.Inferred, "functions_atmosphere.fxh:108-122");
		}
		// ------------------------------------------------------------------ ocean ambient multiplier
		if (AmbientLightFactorOcean is { } oceanFactor)
		{
			Log.Omission("RO-AMBIENT-FIELD", "ambient117.ambientOcean",
				$"ambient 117 ocean ambient: {file} <Info><AmbientLightFactorOcean> {oceanFactor.ToString("0.####", CultureInfo.InvariantCulture)} is read and has no consumer in this build: " +
				"117 multiplies the water's ambient SH by it (functions_water.fxh:893 cAmbientLightFactorOcean), and the viewer's water shader declares no such constant " +
				"(Shaders/Water.hlsl). Reported rather than dropped; the water path is outside this reader",
				Confidence.Inferred, "functions_water.fxh:893");
		}
		// ------------------------------------------------------------------ post constants that live here
		float? postBlur = ParseNumber(text, "PostBlur");
		float? bloomBias = ParseNumber(text, "BloomBias");
		float? bloomBrightness = ParseNumber(text, "BloomBrightness");
		Log.Info("ambient117.post",
			$"post     117 fields in the same <Info>: <PostBlur> {Format(postBlur)}  <BloomBias> {Format(bloomBias)}  <BloomBrightness> {Format(bloomBrightness)}  " +
			$"<LUTTexturePath> {Leaf(text, "LUTTexturePath") ?? "absent"}  (CAmbientSettings+0xc0c/+0xc20/+0xc24, constants_posteffect.fxh:15-17)");
		// These ARE consumed now: ShippedPost resolves the profile from the session instead of
		// hard-coding GameProfiles.Anno1800, so the 117 document is the one that is read. What stays
		// unresolved is the LUT itself, which is an EXR, and that is reported by the LUT path.
		// ------------------------------------------------------------------ PhysicalAtmosphere
		if (Section(text, "PhysicalAtmosphere") is { } atmosphere)
		{
			List<string> fields = AtmosphereFieldNames(atmosphere);
			Log.Info("ambient117.atmosphere",
				$"atmosphere 117: <PhysicalAtmosphere> ({fields.Count} field(s): {string.Join(", ", fields)}) is consumed by PhysicalAtmosphere " +
				"(Rayleigh/Mie/ozone single scattering, functions_atmosphere.fxh:55-189 and constants_atmosphere.fxh, as the sky pass and the aerial perspective) rather than by 1800's keyframe scattering graphs. " +
				$"<UseAtmosphere> {Format(UseAtmosphere)} says the sky is the atmosphere; PhysicalAtmosphere.Report prints the model, its two computed LUTs and every derived constant");
		}
		// ------------------------------------------------------------------ everything else, by name
		if (Section(text, "Info") is { } info)
		{
			List<string> unmapped = new();
			foreach ((string name, string _) in LeafNames(info))
			{
				if (name is "x" or "y" or "z" or "r" or "g" or "b" or "a" or "w"
					// <Info>'s own block children are reported by the lines above, element by element.
					or "PhysicalAtmosphere" or "Water" or "Atmosphere" or "SnowInfo" or "Snow"
					|| MappedDirectField(name)
					|| unmapped.Contains(name))
				{
					continue;
				}
				unmapped.Add(name);
			}
			if (unmapped.Count > 0)
			{
				Log.Omission("RO-AMBIENT-FIELD", "ambient117.unmapped",
					$"ambient 117: {unmapped.Count} <Info> field(s) of {file} are read by no constant in this build, so they are named here and none is substituted: {string.Join(", ", unmapped)}. " +
					"<Water> is the one block in <Info> that is consumed by its own reader (AmbientWater -> WaterSettings, Shaders/Water.hlsl) and it reports its own gaps; " +
					"<EnvironmentMapRotation> is named because 117 renames 1800's <EnvironmentRotation> and no 117 shader line ties it to cMtxEnvironmentRotation, so the viewer keeps its identity",
					Confidence.Unknown, "docs/anno117/05-CONFIG.md 6.2");
			}
		}
	}

	private static string Format(float? value) =>
		value?.ToString("0.####", CultureInfo.InvariantCulture) ?? "absent";

	/// <summary>The names a 117 <c>&lt;Info&gt;</c> field carries that this reader (or another reader of the same document) consumes.</summary>
	private static bool MappedDirectField(string name) => name switch
	{
		// this reader's 117 branch
		"StaticLightDir" or "SunDirection" or "LightColor" or "MinSunElevation" or "MaxSunElevation"
			or "AmbientLightFactor" or "AmbientLightFactorOcean" or "GroundColorAmbient"
			or "MoonLight" or "MoonDirection" or "UseAtmosphere" => true,
		// the shared reader (same element names in both games)
		"SunAO" or "AOIntensity" or "SpecOcclusionIntensity"
			or "Exposure" or "ToneMappingEnabled" or "ToneMappingMaxLinear" or "ToneMappingWhite"
			or "LUTTexturePath" or "LUTTextureTwoPath" => true,
		// consumed by the same document's PhysicalAtmosphere reader (the <PhysicalAtmosphere> block,
		// parsed by Environment/PhysicalAtmosphere.cs)
		"GroundAlbedo" or "MieStrength" or "NearFadeDist" or "Scale" or "RayleighStrength"
			or "OzoneStrength" or "MieG" or "MieScaleHeight" or "RayleighScaleHeight"
			or "RayleighScattering" or "SunIrradiance" or "SunStrength"
			or "CustomScattering" or "CustomAbsorption" or "CustomStrength" or "CustomHeight" or "CustomWidth" => true,
		// consumed by other readers of the same document, named with their provenance so it is visible
		// that they are not silently dropped here
		"WindStrength" or "PostBlur" or "BloomBias" or "BloomBrightness" or "GlowBrightness"
			or "NightGlowBrightness" => true,
		_ => false,
	};

	/// <summary>
	/// The element names of one <c>&lt;PhysicalAtmosphere&gt;</c> block, vector components folded into the
	/// name of the vector they belong to (<c>&lt;GroundAlbedo&gt;&lt;x/&gt;&lt;y/&gt;&lt;z/&gt;</c> gives
	/// <c>GroundAlbedo</c> once).
	/// </summary>
	private static List<string> AtmosphereFieldNames(string block)
	{
		List<string> names = new();
		foreach ((string name, string parent) in LeafNames(block))
		{
			string element = name is "x" or "y" or "z" or "r" or "g" or "b" or "a" or "w" ? parent : name;
			if (element.Length > 0 && !names.Contains(element))
			{
				names.Add(element);
			}
		}
		return names;
	}

	/// <summary>The document paths whose 117 report has already been printed.</summary>
	private static readonly HashSet<string> ReportedDirectFields = new(StringComparer.Ordinal);

	private static readonly Regex DocumentToken = new(@"<([^<>/]+)>|</>", RegexOptions.CultureInvariant);

	/// <summary>
	/// The text between one element's open tag and its matching <c>&lt;/&gt;</c>. The dialect has no
	/// named close tags, so the match is a depth count over <see cref="DocumentToken"/>; a missing close
	/// returns the rest of the document.
	/// </summary>
	internal static string? Section(string text, string name)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(name, "AmbientSettings");
		Match open = Regex.Match(text, "<" + Regex.Escape(name) + ">", RegexOptions.CultureInvariant);
		if (!open.Success)
		{
			return null;
		}
		int start = open.Index + open.Length;
		int depth = 1;
		foreach (Match token in DocumentToken.Matches(text, start))
		{
			if (token.Groups[1].Success)
			{
				depth++;
			}
			else if (--depth == 0)
			{
				return text[start..token.Index];
			}
		}
		return text[start..];
	}

	/// <summary>
	/// Every element inside a section that carries a value, with the name of its parent element. A
	/// vector component comes back as <c>("x", "SunDirection")</c>.
	/// </summary>
	internal static List<(string Name, string Parent)> LeafNames(string section)
	{
		List<(string, string)> names = [];
		Stack<(string Name, int Start)> open = new();
		foreach (Match token in DocumentToken.Matches(section))
		{
			if (token.Groups[1].Success)
			{
				open.Push((token.Groups[1].Value, token.Index + token.Length));
				continue;
			}
			if (open.Count == 0)
			{
				continue;
			}
			(string element, int start) = open.Pop();
			if (section.AsSpan(start, token.Index - start).Trim().Length > 0)
			{
				names.Add((element, open.Count > 0 ? open.Peek().Name : ""));
			}
		}
		return names;
	}

	/// <summary>
	/// The two wind values cbPerFrame carries as <c>cWindDirection</c> / <c>cWindStrength</c>
	/// (constants.fxh:109-110) and <c>ComputeWind</c> swings every plant with
	/// (functions.fxh:739-756). Both come from the session's own ambient document: the direction from
	/// <c>&lt;WindDirection&gt;</c>, the strength from <c>&lt;WindStrength&gt;</c>.
	///
	/// <para>
	/// The direction is written exactly as the document carries it. <c>&lt;WindDirection&gt;</c> ships
	/// in 7 of the 116 extracted ambient documents, and a document without it means the exe reads a
	/// live wind simulation at weather <c>[+0x2c,+0x30]</c> that is in no file
	/// (<c>141e67ff3</c>, ANNO1800-CBPERFRAME-FILL.md:61); that case is reported as an omission and
	/// the weather object's initial wind read from Anno1800.exe (ctor sub_141e73650 MOV [rdi+0x2c] at 0x141e7376a; live value = (cos, sin) of game-state angle +0xbc8 in sub_141e73f10, angle source NOT FOUND) <see cref="OceanFftConstants.ViewerWindDirection"/> is used, so
	/// the sway runs along +x instead of the session's wind. A missing <c>&lt;WindStrength&gt;</c> is
	/// reported and keeps 0, never a plausible number; <c>ComputeWind</c> then runs with no gust, no
	/// lean and only the <c>max(0.5, windStrength)</c> swing amplitude (functions.fxh:751).
	/// </para>
	///
	/// <para>Called once per build, so the provenance (or the omission) is printed once.</para>
	/// </summary>
	public static (Vector2 Direction, float Strength, bool DirectionShipped, bool StrengthShipped) ResolveWind(AmbientSettings? ambient)
	{
		string source = ambient?.Path ?? "the ambient document (did not resolve)";
		Vector2 direction;
		bool directionShipped = ambient?.WindDirection is not null;
		if (ambient?.WindDirection is { } shippedDirection)
		{
			direction = shippedDirection;
			Log.Info("wind.direction",
				$"wind     cWindDirection ({direction.X:0.####}, {direction.Y:0.####})  length {direction.Length():0.####}  from {source} " +
				"<WindDirection> (cbPerFrame+0xf8 from weather [+0x2c,+0x30], 0x141e67ff3) - shipped, so the plants sway along the session's wind");
		}
		else
		{
			direction = OceanFftConstants.ViewerWindDirection;
			Log.Omission("RO-AMBIENT-FIELD", "wind.direction",
				$"wind: {source} carries no <WindDirection> (the field ships in 7 of the 116 extracted ambient documents, always just above <WindStrength>; absence means the exe reads a live wind simulation at weather [+0x2c,+0x30] that is in no file), " +
				$"so cbPerFrame cWindDirection is the weather object's initial wind read from Anno1800.exe (ctor sub_141e73650 MOV [rdi+0x2c] at 0x141e7376a; live value = (cos, sin) of game-state angle +0xbc8 in sub_141e73f10, angle source NOT FOUND) ({direction.X:0.####}, {direction.Y:0.####}). ComputeWind normalises it with a per-instance " +
				"jitter (functions.fxh:739), so its length is not a scale and a unit vector only chooses which way the plants lean - +x instead of the session's wind",
				Confidence.Unknown, "0x141e67ff3", "docs/anno1800/engine/ANNO1800-CBPERFRAME-FILL.md:61");
		}
		if (ambient?.WindStrength is { } shippedStrength)
		{
			Log.Info("wind.strength",
				$"wind     cWindStrength {shippedStrength:0.####}  from {source} <WindStrength> (constants.fxh:110) - shipped, so ComputeWind's gust, swing and lean terms have their authored amplitude");
			return (direction, shippedStrength, directionShipped, true);
		}
		Log.Omission("RO-AMBIENT-FIELD", "wind.strength",
			$"wind: {source} carries no <WindStrength>, so cbPerFrame cWindStrength stays 0 and ComputeWind keeps only the trunk lean (functions.fxh:742-758); " +
			"the gust and sway terms need the authored strength, which is not inferred here",
			Confidence.Unknown, "constants.fxh:110", "functions.fxh:742");
		return (direction, 0f, directionShipped, false);
	}

	/// <summary>
	/// cbPerFrame <c>cAccumulatedWind</c> at scene time <paramref name="seconds"/>: the shipped
	/// declaration is "wind direction and strength numerically integrated over time
	/// (<c>+= windDir * windStrength * dt</c>)" (constants.fxh:108), and
	/// <c>functions_environment.fxh:29-32</c> states the identity it is equivalent to for a wind that
	/// does not change - <c>-cAccumulatedWind</c> there equals
	/// <c>cTimer.x * -cWindDirection.xy * cWindStrength</c>, i.e.
	/// <c>cAccumulatedWind = cTimer.x * cWindDirection * cWindStrength</c>. With the document's
	/// constant direction and strength that integral is <c>direction * strength * t</c>.
	///
	/// <para>
	/// INFERRED in one respect only: the integration starts at the viewer's scene clock zero, while
	/// the exe accumulates from whenever its wind state was created. The rule and the operand order
	/// are shipped; the phase origin is the same clock <c>cTimer</c> carries, so the ripple/foam
	/// coordinates stay consistent with the plant sway.
	/// </para>
	/// </summary>
	public static Vector2 AccumulatedWind(Vector2 direction, float strength, float seconds) =>
		direction * strength * seconds;

	/// <summary>
	/// <c>&lt;CloudShadowParams&gt;</c> as the four components <c>cCloudShadows.xyzw</c> means
	/// (x scale, y speed, z density, w intensity — <c>constants_shadow.fxh:28</c>). The document writes
	/// the children in <c>w, x, y, z</c> order, so they are matched by name and not by position.
	/// </summary>
	private static Vector4? CloudShadows(string text) => ParseCloudShadows(text).CloudShadows;

	/// <summary>
	/// Both cloud-shadow fields of an ambient document, for the reader and for the test that checks the
	/// shipped documents carry them.
	/// </summary>
	internal static (Vector4? CloudShadows, float? Invert) ParseCloudShadows(string text)
	{
		// The block is a run of leaf children closed by the parent's bare </>: matching
		// `<Name>(<x>..</><y>..</>...)` stops at the parent close, where a non-greedy
		// `(.*?)</>` would stop at the first child's own close.
		IslandEditor.Core.Logging.AmbientFieldUse.Mark("CloudShadowParams", "AmbientSettings");
		Match block = Regex.Match(text, "<CloudShadowParams>((?:\\s*<[xyzw]>\\s*[^<]*</>)+)", RegexOptions.CultureInvariant);
		if (!block.Success)
		{
			return (null, null);
		}
		float? Component(string name)
		{
			Match match = Regex.Match(block.Groups[1].Value, "<" + name + ">([^<]*)</>", RegexOptions.CultureInvariant);
			return match.Success && float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
				? value
				: null;
		}
		float? x = Component("x"), y = Component("y"), z = Component("z"), w = Component("w");
		Vector4? cloudShadows = x is null || y is null || z is null || w is null ? null : new Vector4(x.Value, y.Value, z.Value, w.Value);
		return (cloudShadows, ParseNumber(text, "InvertCloudShadows"));
	}

	/// <summary>One named number, or null when the document does not carry it (never a substituted 0).</summary>
	internal static float? ParseNumber(string text, string name)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(name, "AmbientSettings");
		Match match = Regex.Match(text, "<" + Regex.Escape(name) + ">([^<]*)</>", RegexOptions.CultureInvariant);
		return match.Success && float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
			? value
			: null;
	}

	/// <summary>The document's sun turned by the session clock (<see cref="SunPath"/>); the document's own vector when there is no clock.</summary>
	private static (Vector3? Capped, Vector3? Uncapped) SunDirections(Vector3? document, float? time, bool sessionClock, string ambientPath)
	{
		if (document is not { } authored || authored.LengthSquared() <= 0f || !sessionClock || time is not { } clock)
		{
			return (document, document);
		}
		if (SunPath.DayProgress(clock) is not { } progress)
		{
			Log.Omission("RO-SESSION-CLOCK", "ambient.sun.night",
				$"ambient clock: time of day {clock.ToString("0.######", CultureInfo.InvariantCulture)} is outside the day and the night progress is not recovered; {ambientPath} <LightDirection> is used unturned",
				Confidence.Inferred, "docs/anno1800/engine/ANNO1800-CBPERFRAME-FILL.md section 8b");
			return (document, document);
		}
		(Vector3 capped, Vector3 uncapped) = SunPath.Evaluate(authored, progress, isDay: true);
		Log.Info("ambient.sun", $"light    sun path 0x141c719f0 at day progress {progress.ToString("0.######", CultureInfo.InvariantCulture)} (INFERRED from the clock): ({capped.X:0.####}, {capped.Y:0.####}, {capped.Z:0.####}) from {ambientPath} <LightDirection> ({authored.X:0.####}, {authored.Y:0.####}, {authored.Z:0.####})");
		return (capped, uncapped);
	}

	/// <summary>
	/// The engine evaluates the lighting graphs at the session clock, not the document's <c>&lt;Time&gt;</c>
	/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 8, ANNO1800-CBPERFRAME-FILL.md section 8d). An island the
	/// shipped configuration does not place in a session keeps the document's value and says so.
	/// </summary>
	private static float? SessionTime(GameIsland island, IGameDataSource source, GameProfile profile, float? documentTime, out bool fromSession)
	{
		float? sessionTime = SessionDayTime.For(source, profile).RendererTime(island.BundlePath, out string detail);
		fromSession = sessionTime != null;
		string document = documentTime?.ToString("0.######", CultureInfo.InvariantCulture) ?? "absent";
		if (sessionTime is { } time)
		{
			Log.Info("ambient.clock", $"ambient  time of day {time.ToString("0.######", CultureInfo.InvariantCulture)} from the session clock: {detail} (document <Time> {document})");
			return time;
		}
		Log.Omission("RO-SESSION-CLOCK", "ambient.clock.missing",
			$"ambient clock: {detail}; using the document <Time> {document}, while the engine uses the session clock",
			Confidence.Inferred, "docs/anno1800/engine/ANNO1800-CBPERFRAME-FILL.md section 8d");
		return documentTime;
	}

	/// <summary>Parses an <c>&lt;r&gt;/&lt;g&gt;/&lt;b&gt;</c> colour block (the ambient document uses r,g,b,a).</summary>
	private static Vector3? Rgb(string text, string element)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "AmbientSettings");
		Match match = Regex.Match(
			text,
			"<" + Regex.Escape(element) + @">\s*<r>([^<]*)</>\s*<g>([^<]*)</>\s*<b>([^<]*)</>",
			RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return null;
		}
		if (float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float r)
			&& float.TryParse(match.Groups[2].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float g)
			&& float.TryParse(match.Groups[3].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float b))
		{
			return new Vector3(r, g, b);
		}
		return null;
	}

	/// <summary>Reads a plain <c>&lt;Name&gt;value&lt;/&gt;</c> leaf (the FileDB dialect closes with <c>&lt;/&gt;</c>).</summary>
	private static string? Leaf(string text, string element)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "AmbientSettings");
		Match match = Regex.Match(text, "<" + Regex.Escape(element) + ">([^<]*)</>", RegexOptions.CultureInvariant);
		return match.Success ? match.Groups[1].Value.Trim() : null;
	}

	private static readonly Regex GraphKey = new(
		@"<t>([^<]*)</>\s*<c\.r>([^<]*)</>\s*<c\.g>([^<]*)</>\s*<c\.b>([^<]*)</>\s*<c\.a>([^<]*)</>",
		RegexOptions.CultureInvariant);

	/// <summary>
	/// Reads one keyframe graph from the global ambient document. The sections are flat, so the block
	/// is bounded by the next top-level element rather than by a matching close tag
	/// (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §8.1).
	/// </summary>
	private static LightingGraph? Graph(string text, string element, string next)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "AmbientSettings");
		int start = text.IndexOf("<" + element + ">", StringComparison.Ordinal);
		if (start < 0)
		{
			return null;
		}
		int end = text.IndexOf("<" + next + ">", start, StringComparison.Ordinal);
		string section = end < 0 ? text[start..] : text[start..end];
		List<LightingKey> keys = new();
		foreach (Match match in GraphKey.Matches(section))
		{
			keys.Add(new LightingKey(
				Parse(match.Groups[1].Value),
				new Vector3(Parse(match.Groups[2].Value), Parse(match.Groups[3].Value), Parse(match.Groups[4].Value)),
				Parse(match.Groups[5].Value)));
		}
		return keys.Count == 0 ? null : new LightingGraph(keys);
	}

	private static Vector3? Vector(string text, string element)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "AmbientSettings");
		Match match = Regex.Match(
			text,
			"<" + Regex.Escape(element) + @">\s*<x>([^<]*)</>\s*<y>([^<]*)</>\s*<z>([^<]*)</>",
			RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return null;
		}
		return new Vector3(Parse(match.Groups[1].Value), Parse(match.Groups[2].Value), Parse(match.Groups[3].Value));
	}

	private static float? Number(string text, string element)
	{
		IslandEditor.Core.Logging.AmbientFieldUse.Mark(element, "AmbientSettings");
		Match match = Regex.Match(
			text,
			"<" + Regex.Escape(element) + ">([^<]*)</>",
			RegexOptions.CultureInvariant);
		if (!match.Success || !float.TryParse(match.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
		{
			return null;
		}
		return value;
	}

	private static float Parse(string text)
	{
		if (float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
		{
			return value;
		}
		// A shipped number that does not parse is reported, not turned into 0 silently.
		Console.WriteLine($"NOT FOUND  ambient value '{text}' is not a number; using 0");
		return 0f;
	}

	private static byte[] Content(FileDbDocument document, string path)
	{
		return document.Attributes(path).Select(attribute => attribute.Content.ToArray()).FirstOrDefault() ?? [];
	}

	private static string? Text(FileDbDocument document, string path)
	{
		return Decode(Content(document, path));
	}

	/// <summary>Text in a FileDB document is UTF-16LE when every second byte is zero, else UTF-8.</summary>
	internal static string? Decode(byte[] bytes)
	{
		if (bytes.Length >= 2 && bytes.Length % 2 == 0)
		{
			bool wide = true;
			for (int i = 1; i < bytes.Length; i += 2)
			{
				if (bytes[i] != 0)
				{
					wide = false;
					break;
				}
			}
			if (wide)
			{
				string text = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
				return text.Length == 0 ? null : text;
			}
		}
		string narrow = Encoding.UTF8.GetString(bytes).TrimEnd('\0');
		return narrow.Length == 0 ? null : narrow;
	}
}

/// <summary>
/// <c>functions_pbr_lighting.fxh:21-36</c> / <c>PrefilteredCubeSelection.Select</c>: the engine picks
/// which two of the three prefiltered cubes to blend and the blend factor from the time of day.
/// The engine's factor is <c>1 - (saturate((cDayNight.y - 0.25) * 4) + saturate((cDayNight.z - 0.5) * 2))</c>
/// (<c>141e67d70..141e67db3</c>); this time-based form and its <see cref="DipHalfWidth"/> are unconfirmed
/// until the writer of <c>cDayNight</c> is read (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 2).
/// </summary>
public static class PrefilteredCubeSelection
{
	public readonly record struct Selection(int Cube0Index, int Cube1Index, float LerpFactor);

	public const float Sunrise = 0.25f;
	public const float Sundown = 0.75f;
	public const float DipHalfWidth = 1f / 13f;
	public const int DayIndex = 0;
	public const int DawnIndex = 1;
	public const int NightIndex = 2;

	public static Selection Select(float timeOfDay)
	{
		if (!float.IsFinite(timeOfDay))
		{
			timeOfDay = 0.5f;
		}
		float num = timeOfDay - MathF.Floor(timeOfDay);
		bool day = num >= Sunrise && num <= Sundown;
		float distance = MathF.Min(MathF.Abs(num - Sunrise), MathF.Abs(num - Sundown));
		float lerp = Math.Clamp(distance / DipHalfWidth, 0f, 1f);
		return new Selection(DawnIndex, day ? DayIndex : NightIndex, float.IsFinite(lerp) ? lerp : 0f);
	}

	/// <summary>
	/// Resolves the two cube paths and the blend factor. A missing selected path falls back to the
	/// first shipped path, exactly as the engine's <c>Resolve</c> does; a fully missing list is
	/// reported by the caller, never substituted with a colour.
	/// </summary>
	public static (string? Cube0, string? Cube1, float LerpFactor) Resolve(IReadOnlyList<string?> paths, float timeOfDay)
	{
		Selection selection = Select(timeOfDay);
		string? fallback = At(0) ?? At(1) ?? At(2);
		return (At(selection.Cube0Index) ?? fallback, At(selection.Cube1Index) ?? fallback, selection.LerpFactor);
		string? At(int index) => index < paths.Count && !string.IsNullOrWhiteSpace(paths[index]) ? paths[index] : null;
	}
}

/// <summary>
/// One keyframe of a shipped lighting graph: time, linear colour and the <c>c.a</c> scale. The engine
/// interpolates the <c>rgb * a</c> product, not the rgb alone (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §2).
/// </summary>
public readonly record struct LightingKey(float Time, Vector3 Colour, float Scale)
{
	public Vector3 Scaled => Colour * Scale;
}

/// <summary>A shipped keyframe graph and the engine's evaluation of it at time <c>t</c>.</summary>
public sealed record LightingGraph(IReadOnlyList<LightingKey> Keys)
{
	public Vector3 Evaluate(float t)
	{
		if (Keys.Count == 0)
		{
			return Vector3.One;
		}
		if (t <= Keys[0].Time)
		{
			return Keys[0].Scaled;
		}
		if (t >= Keys[^1].Time)
		{
			return Keys[^1].Scaled;
		}
		for (int i = 1; i < Keys.Count; i++)
		{
			if (t <= Keys[i].Time)
			{
				LightingKey a = Keys[i - 1];
				LightingKey b = Keys[i];
				float f = (t - a.Time) / (b.Time - a.Time);
				return b.Scaled * f + a.Scaled * (1f - f);
			}
		}
		return Keys[^1].Scaled;
	}
}
