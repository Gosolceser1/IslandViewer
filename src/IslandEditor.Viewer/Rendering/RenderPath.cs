using IslandEditor.Core.Games;

namespace IslandEditor.Viewer;

/// <summary>The sky model a session draws with.</summary>
public enum SkyModel
{
	/// <summary>Anno 1800: <c>SkyPass</c> from the ambient document's scattering graphs plus its cloud box.</summary>
	ScatteringGraphs,

	/// <summary>Anno 117: <c>PhysicalSkyPass</c> from the document's <c>&lt;PhysicalAtmosphere&gt;</c> (Rayleigh/Mie/ozone).</summary>
	PhysicalAtmosphere
}

/// <summary>How a session applies surface haze / aerial perspective.</summary>
public enum HazeModel
{
	/// <summary>Anno 1800: the forward shaders' <c>ApplyScattering</c> over the <c>cbScattering</c> graphs.</summary>
	CbScattering,

	/// <summary>Anno 117: <c>SampleAtmosphere</c> / <c>ComputeAtmosphereEnd</c> in the aerial-perspective pass.</summary>
	AerialPerspective
}

/// <summary>What the sea reflects as its sky.</summary>
public enum WaterSkySource
{
	/// <summary>Anno 1800: <c>cbScattering</c> evaluated along the reflected view.</summary>
	CbScattering,

	/// <summary>Anno 117: the frame's own sky, sampled from <c>sceneColourTex</c>.</summary>
	FrameSky
}

/// <summary>How a session computes the ocean wave spectrum.</summary>
public enum OceanSpectrumModel
{
	/// <summary>Anno 1800: the shipped <c>water_ocean.fx</c> DXBC compute chain (hash-keyed <c>.fxo</c> family).</summary>
	ShippedDxbcChain,

	/// <summary>
	/// Anno 117: its own spectrum from <c>&lt;CoastalWave*&gt;</c>/<c>&lt;OffshoreWave*&gt;</c>
	/// (<c>OceanSpectrum117</c>), integrated by the viewer's compute chain
	/// (<c>Shaders/Ocean117.hlsl</c>, dispatched from <c>Rendering/OceanWaves117.cs</c>).
	/// </summary>
	Spectrum117
}

/// <summary>
/// One capability of a render path. Every capability belongs to exactly one game, so a missing one is
/// not "not ready yet" - it is the other game's rule, and <see cref="RenderPath.Require"/> refuses it.
/// </summary>
[Flags]
public enum RenderPathCapability
{
	None = 0,

	/// <summary>1800: the scattering-graph sky pass (<c>SkyPass</c>).</summary>
	ScatteringGraphSky = 1 << 0,

	/// <summary>117: the physical-atmosphere sky pass (<c>PhysicalSkyPass</c>).</summary>
	PhysicalAtmosphereSky = 1 << 1,

	/// <summary>1800: <c>cbScattering</c> haze in the forward shaders.</summary>
	CbScatteringHaze = 1 << 2,

	/// <summary>117: <c>SampleAtmosphere</c> / <c>ComputeAtmosphereEnd</c> aerial perspective.</summary>
	AerialPerspectiveHaze = 1 << 3,

	/// <summary>1800: the reflected sky is <c>cbScattering</c>.</summary>
	CbScatteringWaterSky = 1 << 4,

	/// <summary>117: the reflected sky is the frame's own sky image.</summary>
	FrameWaterSky = 1 << 5,

	/// <summary>1800: the shipped <c>water_ocean.fx</c> DXBC ocean chain.</summary>
	ShippedOceanSpectrum = 1 << 6,

	/// <summary>
	/// 117: <c>OceanSpectrum117</c> integrated by the viewer's compute chain
	/// (<c>Shaders/Ocean117.hlsl</c>); the CPU transcription is the <c>ISLAND_OCEAN117_CPU=1</c> A/B arm.
	/// </summary>
	Spectrum117 = 1 << 7,

	/// <summary>
	/// 1800: prop paths that hash a shipped <c>.fx</c> source and dispatch its <c>.fxo</c> family
	/// (<c>prop_plant</c>, <c>prop_grass</c>, <c>terrain*</c>, <c>water_ocean</c>). Anno 117 ships no
	/// <c>.fx</c> source at all, so these paths must be off there.
	/// </summary>
	ShippedEffectPropPaths = 1 << 8,

	/// <summary>
	/// 1800: the terrain quadtree of <c>CreateTerrainQuadNode 0x141de21d0</c> — accept a node when its
	/// projected size <c>P &lt;= 1.0</c> (or it is at the floor level), otherwise split it into four
	/// children (<c>0x141de2cb7 COMISS 1.0,P</c> / <c>0x141de2cba SETNC</c>), plus the build-time mosaic
	/// that draws a coarse chunk only where its finer children have no mesh.
	/// </summary>
	TerrainQuadTree1800 = 1 << 9,

	/// <summary>
	/// 117: its own terrain refinement predicate (<c>FUN_1423ed940</c>, metric
	/// <c>FUN_1423eeef0</c>) — accept a node when <c>P &lt;= 1.0</c> or it is at the floor level, split
	/// it further only at <c>P &gt;= 2.0</c> (<c>0x1423ee4c8 VCOMISS</c> / <c>0x1423ee4dd VCOMISS</c> /
	/// <c>0x1423ee4e5 SETNC</c>), and keep the current level between the two thresholds. Not the same
	/// rule as <see cref="TerrainQuadTree1800"/>: 1800 splits at 1.0, 117 at 2.0.
	/// </summary>
	TerrainRefinement117 = 1 << 10
}

/// <summary>
/// A 117-only (or 1800-only) capability was requested by the other game's session. Thrown instead of
/// running the wrong engine's rule, which is what produced the black sea and the frame-colour
/// feedback streak.
/// </summary>
public sealed class RenderPathMismatchException : InvalidOperationException
{
	public GameId Game { get; }

	public RenderPathCapability Capability { get; }

	public RenderPathMismatchException(GameId game, RenderPathCapability capability)
		: base($"render path: this session runs {game}, and {capability} ({RenderPath.Describe(capability)}) is not part of its path - " +
			$"that capability is {RenderPath.OwnerOf(capability)}'s. Refusing to draw {game} with the other game's rule")
	{
		Game = game;
		Capability = capability;
	}
}

/// <summary>
/// Which engine paths a session runs, answered in one place from that session's <see cref="GameProfile"/>.
///
/// <para>
/// This replaces the ad-hoc cross-game conditions that were scattered over the water, sky and frame
/// code (a bool, a null check, a "is the pass ready" test). Those conditions answered a question they
/// could not answer: whether a pass happened to exist is not which game this session is. A 117-only
/// branch must never run in an 1800 session, and the reverse, so the answer is derived once from the
/// profile and every per-game call site is gated on this object.
/// </para>
///
/// <para>
/// What is <b>not</b> split here, because the shipped data proves it shared: the RDA container, the
/// FileDB framing, the island bundle layout, the <c>.rd3d</c>/<c>.ctm</c>/<c>.ctt</c>/<c>.dds</c>
/// formats, the patch/quadtree water geometry, the terrain bake pipeline, props/materials, the camera,
/// the shadow pass structure and the post chain. The per-game formats and tables already live in
/// <see cref="GameProfile"/>. This object carries only the capabilities below.
/// </para>
///
/// <para>
/// The evidence for each row is the shipped artifact the two games differ in:
/// <c>docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md</c> / <c>.fx/sky.fx</c> for 1800's graphs,
/// <c>fx/sky.fx:853-927</c> and <c>functions_atmosphere.fxh:55-189</c> for 117's model,
/// <c>water_ocean.fx</c> (1800 source, hash-keyed <c>.fxo</c>) against <c>ocean_simulation.fx</c> and
/// the 117 documents' <c>&lt;CoastalWave*&gt;</c>/<c>&lt;OffshoreWave*&gt;</c> fields, and
/// <c>Environment/AmbientSettings.cs</c> for the document shapes (1800 <c>&lt;WaveSize&gt;</c> etc.,
/// 117 <c>&lt;OffshoreWaveFetch&gt;</c> etc.).
/// </para>
/// </summary>
public sealed class RenderPath
{
	private RenderPath(GameProfile profile, SkyModel sky, HazeModel haze, WaterSkySource waterSky, OceanSpectrumModel spectrum, RenderPathCapability capabilities)
	{
		Game = profile.Id;
		DisplayNameSource = profile.DisplayNameSource;
		Renderer = profile.Renderer;
		Sky = sky;
		Haze = haze;
		WaterSky = waterSky;
		Spectrum = spectrum;
		Capabilities = capabilities;
		Banner = BuildBanner();
	}

	public GameId Game { get; }

	/// <summary>The profile's own <c>DisplayNameSource</c> (<c>"Anno 1800"</c> / <c>"Anno 117 - Pax Romana"</c>).</summary>
	public string DisplayNameSource { get; }

	/// <summary>The profile's declared renderer kind (<c>Forward1800</c> / <c>Deferred117</c>).</summary>
	public GameRendererKind Renderer { get; }

	public SkyModel Sky { get; }

	public HazeModel Haze { get; }

	public WaterSkySource WaterSky { get; }

	public OceanSpectrumModel Spectrum { get; }

	/// <summary>Every capability this session's path has. Never contains the other game's rows.</summary>
	public RenderPathCapability Capabilities { get; }

	/// <summary>The one line printed per session: which engine is drawing this frame, subsystem by subsystem.</summary>
	public string Banner { get; }

	public bool Has(RenderPathCapability capability) => (Capabilities & capability) == capability;

	/// <summary>
	/// Throws when <paramref name="capability"/> is not part of this session's path. Called at the entry
	/// of every per-game code path, so a wrong-game call names the capability instead of drawing it.
	/// </summary>
	public void Require(RenderPathCapability capability)
	{
		if (!Has(capability))
		{
			throw new RenderPathMismatchException(Game, capability);
		}
	}

	/// <summary>
	/// The session's path, derived from its profile and nothing else - not an environment variable and
	/// not the readiness of a pass. The label a call site needs is a member of this object.
	/// </summary>
	public static RenderPath For(GameProfile profile)
	{
		ArgumentNullException.ThrowIfNull(profile);
		GameRendererKind renderer = profile.Renderer;
		// The profile already declares both facts; if they disagree the session is not describable,
		// and guessing which one is right would be exactly the class of bug this type removes.
		if (profile.Id == GameId.Anno1800 && renderer != GameRendererKind.Forward1800)
		{
			throw new InvalidOperationException($"render path: GameProfiles.{(GameId)profile.Id} declares {renderer}, but Anno 1800 is Forward1800");
		}
		if (profile.Id == GameId.Anno117 && renderer != GameRendererKind.Deferred117)
		{
			throw new InvalidOperationException($"render path: GameProfiles.{(GameId)profile.Id} declares {renderer}, but Anno 117 is Deferred117");
		}
		return profile.Id switch
		{
			// 1800: fx/sky.fx + functions_scattering.fxh keyframe graphs, water_ocean.fx's DXBC chain,
			// and the .fx-source-keyed prop effects - all present in data/shaders/fx.
			GameId.Anno1800 => new RenderPath(
				profile,
				SkyModel.ScatteringGraphs,
				HazeModel.CbScattering,
				WaterSkySource.CbScattering,
				OceanSpectrumModel.ShippedDxbcChain,
				RenderPathCapability.ScatteringGraphSky | RenderPathCapability.CbScatteringHaze
					| RenderPathCapability.CbScatteringWaterSky | RenderPathCapability.ShippedOceanSpectrum
					| RenderPathCapability.ShippedEffectPropPaths | RenderPathCapability.TerrainQuadTree1800),
			// 117: <PhysicalAtmosphere> instead of the graphs, ComputeAtmosphereEnd instead of
			// cbScattering, ocean_simulation.fx's spectrum integrated by the viewer's own compute chain
			// instead of the shipped 1800 chain, and no .fx source to hash - its effects are compiled
			// .fxo under data/shaders/cache.
			GameId.Anno117 => new RenderPath(
				profile,
				SkyModel.PhysicalAtmosphere,
				HazeModel.AerialPerspective,
				WaterSkySource.FrameSky,
				OceanSpectrumModel.Spectrum117,
				RenderPathCapability.PhysicalAtmosphereSky | RenderPathCapability.AerialPerspectiveHaze
					| RenderPathCapability.FrameWaterSky | RenderPathCapability.Spectrum117
					| RenderPathCapability.TerrainRefinement117),
			_ => throw new ArgumentOutOfRangeException(nameof(profile), profile.Id, "render path: no render path is declared for this game")
		};
	}

	/// <summary>The game whose path a capability belongs to.</summary>
	public static GameId OwnerOf(RenderPathCapability capability) => capability switch
	{
		RenderPathCapability.ScatteringGraphSky or RenderPathCapability.CbScatteringHaze
			or RenderPathCapability.CbScatteringWaterSky or RenderPathCapability.ShippedOceanSpectrum
			or RenderPathCapability.ShippedEffectPropPaths or RenderPathCapability.TerrainQuadTree1800 => GameId.Anno1800,
		RenderPathCapability.PhysicalAtmosphereSky or RenderPathCapability.AerialPerspectiveHaze
			or RenderPathCapability.FrameWaterSky or RenderPathCapability.Spectrum117
			or RenderPathCapability.TerrainRefinement117 => GameId.Anno117,
		_ => throw new ArgumentOutOfRangeException(nameof(capability), capability, "render path: not a single capability")
	};

	/// <summary>The shipped artifact a capability comes from, for the guard's message.</summary>
	public static string Describe(RenderPathCapability capability) => capability switch
	{
		RenderPathCapability.ScatteringGraphSky => "SkyPass from the ambient document's scattering graphs",
		RenderPathCapability.PhysicalAtmosphereSky => "PhysicalSkyPass from <PhysicalAtmosphere>, csComputeSky",
		RenderPathCapability.CbScatteringHaze => "cbScattering ApplyScattering in the forward shaders",
		RenderPathCapability.AerialPerspectiveHaze => "SampleAtmosphere / ComputeAtmosphereEnd",
		RenderPathCapability.CbScatteringWaterSky => "cbScattering along the reflected view",
		RenderPathCapability.FrameWaterSky => "the frame's own sky (sceneColourTex)",
		RenderPathCapability.ShippedOceanSpectrum => "the shipped water_ocean.fx DXBC chain",
		RenderPathCapability.Spectrum117 => "<CoastalWave*>/<OffshoreWave*> via OceanSpectrum117, integrated by Shaders/Ocean117.hlsl",
		RenderPathCapability.ShippedEffectPropPaths => "prop_plant/prop_grass/terrain*/water_ocean .fx source + .fxo family",
		RenderPathCapability.TerrainQuadTree1800 => "the terrain quadtree CreateTerrainQuadNode 0x141de21d0 (split when P > 1.0) and its build-time mosaic",
		RenderPathCapability.TerrainRefinement117 => "117's terrain refinement FUN_1423ed940 (accept P <= 1.0, split at P >= 2.0, keep between)",
		_ => capability.ToString()
	};

	public override string ToString() => Banner;

	private string BuildBanner()
	{
		string engine = $"{DisplayNameSource} ({(Renderer == GameRendererKind.Forward1800 ? "forward" : "deferred")})";
		return Game switch
		{
			GameId.Anno1800 =>
				$"render path  {engine}: sky = SkyPass scattering graphs, haze = cbScattering, water sky = cbScattering, " +
				"spectrum = shipped DXBC chain, shipped prop effects = on, " +
				"terrain LOD = CreateTerrainQuadNode 0x141de21d0 (accept P <= 1.0, else split)",
			GameId.Anno117 =>
				$"render path  {engine}: sky = PhysicalSkyPass <PhysicalAtmosphere> Rayleigh/Mie/ozone, haze = SampleAtmosphere/ComputeAtmosphereEnd, " +
				"water sky = the frame's own sky (sceneColourTex), spectrum = <CoastalWave*>/<OffshoreWave*> (OceanSpectrum117) integrated by Shaders/Ocean117.hlsl on the GPU, " +
				"shipped prop effects = off (this install ships no .fx source), " +
				"terrain LOD = 117's own refinement 0x1423ed940 (accept P <= 1.0, split at P >= 2.0, keep between)",
			_ => $"render path  {engine}: no path declared"
		};
	}
}
