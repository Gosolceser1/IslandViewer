using IslandEditor.Core.Games;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// A <see cref="IGameDataSource"/> over the viewer's texture reader. The viewer is handed only
/// <c>Func&lt;string, byte[]?&gt;</c>, but the ambient document and the shipped post-effect textures live
/// outside the island bundle, and <see cref="AmbientSettings.Load"/> needs a source plus a
/// <see cref="GameIsland"/>. This adapter supplies both without duplicating any parser.
/// </summary>
internal sealed class TextureReaderSource : IGameDataSource
{
	private readonly Func<string, byte[]?> _read;

	private readonly Dictionary<string, byte[]?> _cache = new(StringComparer.OrdinalIgnoreCase);

	public TextureReaderSource(Func<string, byte[]?> read, IEnumerable<string> paths)
	{
		_read = read;
		Paths = paths.ToArray();
	}

	public IEnumerable<string> Paths { get; }

	public bool TryFind(string path, out GameSourceEntry entry)
	{
		byte[]? bytes = Bytes(path);
		if (bytes == null)
		{
			entry = default;
			return false;
		}
		// Archive ordinals and offsets are irrelevant: the reader already materialised the bytes.
		entry = new GameSourceEntry(path, bytes.Length, 0, -1);
		return true;
	}

	public byte[] Read(string path)
	{
		return Bytes(path) ?? throw new FileNotFoundException($"not in the game index: {path}", path);
	}

	private byte[]? Bytes(string path)
	{
		if (_cache.TryGetValue(path, out byte[]? cached))
		{
			return cached;
		}
		byte[]? bytes = _read(path);
		_cache[path] = bytes;
		return bytes;
	}
}

/// <summary>
/// The shipped post-effect inputs the viewer binds, resolved from the texture reader alone:
///
/// <list type="bullet">
/// <item>the 32^3 colour-grading LUT named by the ambient document's <c>&lt;LUTTexturePath&gt;</c>
///   (<c>posteffect_colorgrade.fx:8/38-60</c>, docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md sections 3.5/4.3/4.4);</item>
/// <item><c>cBlueNoiseTex</c>, shipped as <c>data/graphics/effects/noise/blue_noise_32_0.dds</c>
///   (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 4: engine path string
///   <c>0x14520a9c0</c> UTF-16, loaded at <c>renderer.c:400928</c>, bound to the name
///   <c>cBlueNoiseTex</c> at <c>renderer.c:401021-401061</c>).</item>
/// </list>
///
/// <para>
/// The LUT path is not in the island bundle, so the chain the engine uses is rebuilt here and handed
/// to the existing loaders: island bundle path (from the terrain pages' own game paths) →
/// <c>&lt;bundle&gt;|gamedata.data</c> → <c>GlobalAmbientName</c> → the local ambient document →
/// <c>&lt;LUTTexturePath&gt;</c> → the PNG. Nothing is assumed: a miss returns null with the reason and the
/// caller prints it as a <c>RenderOmission</c>.
/// </para>
/// </summary>
internal static class ShippedPost
{
	/// <summary>
	/// The engine's island container suffix: <c>FUN_1411710e0</c> swaps the UTF-16 <c>".a7m"</c> (0x145150d18)
	/// for <c>".a7minfo"</c> (0x145150d28), and <c>FUN_141177b00</c> builds <c>&lt;folder&gt;/_gamedata/&lt;name&gt;/</c>
	/// from the container. Used only to rebuild a known island's container name from one of its pages.
	/// </summary>
	private const string BundleExtension = ".a7m";

	private const string PageFolderMarker = "/_gamedata/";

	/// <summary>
	/// The session's local ambient document, resolved once per run, and the game whose own path table
	/// held it.
	///
	/// <para>
	/// The profile used to be <c>GameProfiles.Anno1800</c> fixed, which built 1800's path
	/// <c>data/config/engine/ambientsettings/local/&lt;name&gt;.xml</c>. Anno 117 ships the same document
	/// one folder up, <c>data/base/config/engine/ambientsettings/&lt;name&gt;.xml</c>
	/// (<c>GameProfiles.Anno117</c> <c>Paths.AmbientLocalFolder</c>), so a 117 session never found its
	/// own document and the sky, the colour-grading LUT, <c>&lt;PostBlur&gt;</c>, <c>&lt;BloomBias&gt;</c>
	/// and <c>&lt;BloomBrightness&gt;</c> all fell back to their neutrals.
	/// </para>
	///
	/// <para>
	/// The profile is resolved from the data, not from a viewer preference: a game's document either
	/// exists at that game's own path in this install or it does not, and only one game is opened per
	/// run. <c>GameProfiles.All</c> is ordered Anno 1800 first, so a 1800 run takes the first candidate
	/// and behaves exactly as before. The document is cached because all three callers read the same
	/// session clock (<c>terrain.SessionClockTime</c>), so re-resolving it would only repeat the parse.
	/// </para>
	/// </summary>
	private static AmbientSettings? ResolveDocument(GameIsland island, IGameDataSource source, float? resolvedSessionClock, out string error)
	{
		if (_resolvedAttempted)
		{
			error = _resolvedError;
			return _resolvedAmbient;
		}
		_resolvedAttempted = true;
		foreach (GameProfile profile in GameProfiles.All)
		{
			AmbientSettings? ambient = AmbientSettings.Load(island, source, profile, resolvedSessionClock);
			if (ambient != null)
			{
				_resolvedAmbient = ambient;
				_resolvedProfile = profile;
				error = "";
				return ambient;
			}
		}
		_resolvedError = "no game profile in this build resolves the session's local ambient document";
		error = _resolvedError;
		return null;
	}

	/// <summary>The document <see cref="ResolveDocument"/> produced, and the profile it came from.</summary>
	private static AmbientSettings? _resolvedAmbient;

	private static GameProfile? _resolvedProfile;

	private static bool _resolvedAttempted;

	private static string _resolvedError = "";

	private static bool _resolvedReported;


	/// <summary>
	/// <c>cBlueNoiseTex</c>'s source path, exactly as the engine stores it: UTF-16 literal at
	/// <c>0x14520a9c0</c> = <c>data/graphics/effects/noise/blue_noise_32.png</c>, loaded by
	/// <c>0x141e66650</c> (<c>renderer.c:400928</c>). The shipped file is the <c>_0.dds</c> mip-0
	/// payload of that name (docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 4.2).
	/// </summary>
	public static string BlueNoiseEnginePath => IslandRenderDependencies.BlueNoiseEnginePath;

	/// <summary><c>BLUE_NOISE_TEX_SIZE</c> 32 (constants.fxh:11).</summary>
	public const int BlueNoiseSize = 32;

	/// <summary>
	/// The ambient document of the island the terrain pages belong to. <paramref name="pages"/> are the
	/// island's own page records; the bundle they came from is rebuilt from their paths
	/// (<c>GameIsland.OpenCore</c> lays them out as <c>&lt;bundle folder&gt;/_gamedata/&lt;bundle name&gt;/</c>).
	/// </summary>
	public static AmbientSettings? ResolveAmbient(Func<string, byte[]?> read, IReadOnlyList<GameIslandPage> pages, out string error, float? resolvedSessionClock = null)
	{
		string? bundlePath = BundlePath(pages);
		if (bundlePath == null)
		{
			error = "the island bundle path is not derivable from the terrain pages";
			return null;
		}
		TextureReaderSource source = new(read, pages.Select(page => page.Path).Distinct(StringComparer.OrdinalIgnoreCase));
		GameIsland island = GameIsland.Open(source, bundlePath);
		AmbientSettings? ambient = ResolveDocument(island, source, resolvedSessionClock, out error);
		if (ambient == null)
		{
			return null;
		}
		ReportDocument(ambient, _resolvedProfile!);
		error = "";
		return ambient;
	}

	/// <summary>
	/// Prints, once per run, which document the sky and the post chain read and which fields this
	/// build still cannot use, by name. The per-field lists live with the readers
	/// (<c>AmbientSettings</c> prints the 117 <c>&lt;Info&gt;</c> and <c>&lt;PhysicalAtmosphere&gt;</c>
	/// names it has no consumer for); this line says which document those lists belong to, so a run
	/// can be read without guessing.
	/// </summary>
	private static void ReportDocument(AmbientSettings ambient, GameProfile profile)
	{
		if (_resolvedReported)
		{
			return;
		}
		_resolvedReported = true;
		// Which document this session reads is its render path's sky model, answered once from the
		// profile (RenderPath.For) instead of comparing the profile id at each report site.
		if (RenderPath.For(profile).Sky == SkyModel.ScatteringGraphs)
		{
			Console.WriteLine(
				$"sky/post document {ambient.Path}  resolved by {profile.DisplayNameSource} (GameProfiles.{profile.Id} Paths.AmbientLocalFolder)  " +
				$"supplies <GlobalName> '{ambient.GlobalName ?? "-"}', <LUTTexturePath>, <PostBlur>, <BloomBias>, <BloomBrightness>, <Exposure>, <ToneMappingMaxLinear>/<ToneMappingWhite>");
			return;
		}
		List<string> unmapped = new();
		if (ambient.LutPath is null)
		{
			unmapped.Add("<LUTTexturePath>");
		}
		else if (!ambient.LutPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
		{
			// The 117 documents name an .exr. The LUT chart loader is stb_image, which decodes no EXR,
			// so the field is read and its value is reported, but nothing is sampled from it.
			unmapped.Add($"<LUTTexturePath> '{ambient.LutPath}' (EXR: not decodable by stb_image, so the LUT stays unbound)");
		}
		if (ambient.FogColor is null) unmapped.Add("<FogColor>");
		if (ambient.FogDensity is null) unmapped.Add("<FogDensity>");
		if (ambient.DiffuseCubePath0 is null) unmapped.Add("<DiffuseCubePath0/1> (absent: EnvIrradiance reads the neutral 1x1 zero cube)");
		if (ambient.SpecularCubePath0 is null) unmapped.Add("<SpecularCubePath0/1> (absent: GetSpecularEnvironmentRadiance reads the neutral zero cube)");
		Console.WriteLine(
			$"sky/post document {ambient.Path}  resolved by {profile.DisplayNameSource} (GameProfiles.{profile.Id} Paths.AmbientLocalFolder)  " +
			$"supplies <PostBlur>/<BloomBias>/<BloomBrightness> (read by BloomSettings), <LUTTexturePath>, <GlobalName> '{ambient.GlobalName ?? "-"}', " +
			$"<Exposure> {ambient.Exposure?.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) ?? "NOT FOUND"}, " +
			$"tone map {ambient.ToneMappingEnabled?.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) ?? "NOT FOUND"} " +
			$"{ambient.ToneMappingMaxLinear?.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) ?? "NOT FOUND"}/{ambient.ToneMappingWhite?.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) ?? "NOT FOUND"}");
		if (unmapped.Count > 0)
		{
			Log.Omission("RO-AMBIENT-FIELD", "post.sky.unmapped117",
				$"sky/post 117: {ambient.Path} is this session's document, but {unmapped.Count} field(s) it needs are still unmapped and none is substituted: {string.Join(", ", unmapped)}. " +
				"117's <PhysicalAtmosphere> (Rayleigh/Mie/ozone single scattering, functions_atmosphere.fxh:55-189) IS implemented - the sky pass draws csComputeSky and the aerial-perspective pass runs ComputeAtmosphereEnd (PhysicalAtmosphere.Report lists the model, the two CPU-computed LUTs and the derived constants) - " +
				"but the surface ambient radiance (AmbientRadianceSH) still needs the sky's SH convolution, which is not implemented",
				Confidence.Verified, "Environment/ShippedPost.cs ResolveProfile/ReportDocument", "docs/anno117/05-CONFIG.md §6.2");
		}
	}


	/// <summary>
	/// Loads the LUT the ambient document names. <paramref name="path"/> is the shipped
	/// <c>&lt;LUTTexturePath&gt;</c> on success; <paramref name="error"/> says which step failed.
	/// </summary>
	public static ColorGradingLut? LoadColorGradingLut(Func<string, byte[]?> read, IReadOnlyList<GameIslandPage> pages, out string path, out string error, float? resolvedSessionClock = null)
	{
		path = "";
		string? bundlePath = BundlePath(pages);
		if (bundlePath == null)
		{
			error = "the island bundle path is not derivable from the terrain pages";
			return null;
		}
		TextureReaderSource source = new(read, pages.Select(page => page.Path).Distinct(StringComparer.OrdinalIgnoreCase));
		GameIsland island = GameIsland.Open(source, bundlePath);
		// One parser for the ambient document: AmbientSettings.Load owns it.
		// This source holds only the island's own pages, so it cannot see the session maps; the clock
		// the full data source resolved is passed in rather than resolved again here.
		AmbientSettings? ambient = ResolveDocument(island, source, resolvedSessionClock, out error);
		if (ambient?.LutPath is not { } lutPath)
		{
			error = ambient == null ? error : $"no <LUTTexturePath> in the ambient document of {bundlePath}";
			return null;
		}
		ReportDocument(ambient, _resolvedProfile!);
		path = lutPath;
		ColorGradingLut? lut = ColorGradingLut.Load(source, lutPath, out string lutError);
		error = lut == null ? lutError : "";
		return lut;
	}

	/// <summary>
	/// Reads <c>blue_noise_32_0.dds</c> and returns its mip-0 payload as an <c>R8_UNORM</c> 32x32 image.
	///
	/// <para>
	/// There is nothing to decode: the file is 1024 payload bytes for 32x32 texels of one 8-bit channel
	/// (DDS header <c>dwFlags 0x2100f</c>, <c>DDPF_LUMINANCE</c> with <c>R = 0xff</c>, <c>pitch 32</c> —
	/// docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 4.2). The engine's own DDS loader maps
	/// <c>dwRGBBitCount == 8</c> to <c>R8_UNORM</c> (<c>0x141db9633..0x141db9638</c>, quoted at
	/// <c>DdsTexture.cs:337-341</c>), so the payload is copied through unchanged.
	/// </para>
	/// </summary>
	public static byte[]? TryReadBlueNoise(Func<string, byte[]?> read, out string path, out string error)
	{
		byte[]? dds = EngineTextureName.Read(read, BlueNoiseEnginePath, out path);
		if (dds == null)
		{
			error = $"neither {BlueNoiseEnginePath} nor its {EngineTextureName.Mip0(BlueNoiseEnginePath)} ships in this source";
			return null;
		}
		const int header = 128;
		if (dds.Length < header || BitConverter.ToUInt32(dds, 0) != 0x20534444u)
		{
			error = $"{path}: not a DDS";
			return null;
		}
		int height = BitConverter.ToInt32(dds, 12);
		int width = BitConverter.ToInt32(dds, 16);
		int bitCount = BitConverter.ToInt32(dds, 88);
		uint redMask = BitConverter.ToUInt32(dds, 92);
		int payload = width * height * (bitCount / 8);
		if (width != BlueNoiseSize || height != BlueNoiseSize || bitCount != 8 || redMask != 0xff || dds.Length < header + payload)
		{
			error = $"{path}: {width}x{height} {bitCount}bpp mask 0x{redMask:X2}, expected {BlueNoiseSize}x{BlueNoiseSize} 8bpp R8";
			return null;
		}
		error = "";
		return dds.AsSpan(header, payload).ToArray();
	}

	/// <summary>
	/// The bundle an island's pages belong to. <c>GameIsland.OpenCore</c> builds the page folder as
	/// <c>&lt;bundle folder&gt;/_gamedata/&lt;bundle name&gt;/</c>, so both halves come back out of any page
	/// path; the extension is the one the session used to find the island (<c>.a7m</c>).
	/// </summary>
	private static string? BundlePath(IReadOnlyList<GameIslandPage> pages)
	{
		foreach (GameIslandPage page in pages)
		{
			int at = page.Path.IndexOf(PageFolderMarker, StringComparison.OrdinalIgnoreCase);
			if (at < 0)
			{
				continue;
			}
			string folder = page.Path[..at];
			string rest = page.Path[(at + PageFolderMarker.Length)..];
			int slash = rest.IndexOf('/');
			if (slash <= 0)
			{
				continue;
			}
			string name = rest[..slash];
			return folder + "/" + name + BundleExtension;
		}
		return null;
	}
}
