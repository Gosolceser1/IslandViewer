using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The water textures the Anno 1800 engine opens by name, as its own code names them - not paths the
/// viewer chose. Each path is a UTF-16 string in <c>Anno1800.exe</c>, loaded by a <c>LEA RDX,[string]</c> that
/// is followed by the string constructor <c>0x140051850</c> (found with <c>ghidra.ps1 whereis --raw</c> /
/// <c>whereis --func</c>, docs/anno1800/water/ANNO1800-WATER.md §R). Nine of them are opened in order by the
/// water texture loader <c>0x141ec3510</c>; the wave volumes by <c>0x141d16933</c>/<c>0x141d169a0</c>; the noise
/// pair by <c>0x141e6679a</c>/<c>0x141e66807</c>.
///
/// <para>A name resolves the way the engine's texture manager resolves it: the named file when it ships,
/// else <c>&lt;stem&gt;_0.dds</c> - <c>FUN_141ec11f0</c> cuts at the last '.' and formats <c>"%ls_%u.dds"</c>
/// (0x14520d238); <c>FUN_141ebca50</c> calls it with index 0 (<c>141ebd3c5 XOR R8D,R8D</c>).</para>
///
/// <para><see cref="Entry.Slot"/> is the shader binding the exe ties to the texture when one is shown
/// (<c>cWaterFoamMap</c> at 0x141ec3626, <c>cWaterRippleBumpMap</c> at 0x141ec37e7, the inland
/// <c>cWaterDuckweed(Norm)Map</c>/<c>cWaterAlgae(Norm)Map</c> at 0x141e423e0); null when it is not traced.
/// <see cref="Entry.BoundByViewer"/> says whether a viewer pass binds it today; every unbound texture is
/// reported by <see cref="ReportUnbound"/>, so an engine input the viewer lacks is never silent.</para>
/// </summary>
internal static class EngineWaterTextures
{
	internal sealed record Entry(string StringVa, string LoadSite, string? Slot, bool BoundByViewer, string? EngineUse = null)
	{
		/// <summary>The path the engine loads: the UTF-16 literal at <see cref="StringVa"/> read from Anno1800.exe (never typed here); empty when unreadable (NF-ENGINE-CONSTANT is logged).</summary>
		public string Path => EngineConstant.WideString(Convert.ToUInt64(StringVa, 16), "WaterTexturePath." + (Slot ?? StringVa)) ?? "";
	}

	public static readonly Entry WaveSmallXZ = new("0x1451f6580", "0x141d16933", "cSmallWaveDisplacementMapXZ", true);
	public static readonly Entry WaveSmallY = new("0x1451f64d0", "0x141d169a0", "cSmallWaveDisplacementMapY", true);
	public static readonly Entry Caustics = new("0x14520d420", "0x141ec353e", null, false, "the shipped shaders never sample it: the cWaterCausticsMap code is commented out (functions_water.fxh:173-194) and live caustics are computed without a texture (CalculateWaterCausticIntensity, functions_water.fxh:104), so not binding it matches the game");
	public static readonly Entry Foam = new("0x14520d480", "0x141ec35b9", "cWaterFoamMap", true);
	public static readonly Entry PerlinNoise = new("0x14520d6b0", "0x141ec36ff", "cPerlinNoiseTex", true);
	public static readonly Entry RippleBump = new("0x14520d710", "0x141ec377a", "cWaterRippleBumpMap", true, "uploaded as the shipped 256x256x16 BC3 volume and bound at the global table t16 by WriteShippedGlobalTables; sampled only when cRainDensity > 0 (ApplyRainRipples, functions_water.fxh:250-275; water_ocean.fx RAIN_RIPPLES_ENABLED), so a dry frame reads no texel");
	public static readonly Entry Duckweed = new("0x14520d530", "0x141ec38bf", "cWaterDuckweedMap", true, "sampled by psLake only (techniques LakeDefault/SwampDefault; ComputeDuckweed functions_water.fxh:295-300, coverage = waterInfos.b; water_inland_water.fx:568-579); uploaded and bound by RDEF name by the shipped inland pass (Dx12Viewer.ShippedInlandWater) when the island has a lake, which prints the bind or NF-WATER-INLAND");
	public static readonly Entry DuckweedNormal = new("0x14520d590", "0x141ec3936", "cWaterDuckweedNormMap", true, "sampled by psLake only for the duckweed lighting (water_inland_water.fx:570-577); uploaded and bound by RDEF name by the shipped inland pass (Dx12Viewer.ShippedInlandWater) when the island has a lake, which prints the bind or NF-WATER-INLAND");
	public static readonly Entry Algae = new("0x14520d5f0", "0x141ec39ad", "cWaterAlgaeMap", false, "the shipped shaders never sample it: ComputeAlgae and its calls are commented out (functions_water.fxh:283-291, water_inland_water.fx:546-563), so not binding it matches the game");
	public static readonly Entry AlgaeNormal = new("0x14520d640", "0x141ec3a24", "cWaterAlgaeNormMap", false, "the shipped shaders never sample it: the cWaterAlgaeNormMap sample is commented out (water_inland_water.fx:550), so not binding it matches the game");
	public static readonly Entry SprayParticles = new("0x14520ddb0", "0x141ec3a9b", "cDiffuseMap0", true, "not sampled by the water surfaces; bound by the shipped water-effects pass (Dx12Viewer.ShippedWaterEffects) as cDiffuseMap0 of psWaterEffectsRender - PROVEN: loaded into water manager +0x1d8 (0x141ec3af8), bound to handle +0x1b8 = cDiffuseMap0 by sub_141d1ba30 (handle from sub_141d1bc80)");
	public static readonly Entry Noise01 = new("0x14520ab00", "0x141e6679a", "cNoiseTex2", true);
	public static readonly Entry Noise3D = new("0x14520ab50", "0x141e66807", "cNoiseTex3D", true);
	// cNoiseTex: the same loader opens noise_tex_3_16.png first (0x141e6672b), then noise01 and noise_3d, and registers
	// the names cNoiseTex (0x141e668e7), cNoiseTex2 (0x141e66983), cNoiseTex3D (0x141e66a27) in the same order; the
	// pairing of the first file with the first name is INFERRED from that order. psRiver samples cNoiseTex (t5).
	public static readonly Entry NoiseTex = new("0x14520aaa0", "0x141e6672b", "cNoiseTex", false, "sampled by the shipped psRiver (water_inland_water.fx); bound by the shipped inland pass (Dx12Viewer.ShippedInlandWater, the default; ISLAND_SHIPPED_INLAND=0 selects the port, which does not read it)");

	/// <summary>sky.fx <c>cMoonMap</c>: <c>sub_141eae440</c> loads it at <c>0x141eae630</c> into sky resource +0x98; <c>sub_141da2ef0</c> binds it (<c>0x141da3094</c>-<c>0x141da30b9</c>).</summary>
	public static readonly Entry Moon = new("0x14520c4e0", "0x141eae630", "cMoonMap", true, "sampled by sky.fx psMoon (technique 1 Moon, drawn by sub_141dc2670 at night); bound by the shipped sky box (Dx12Viewer.ShippedSkyCube)");

	public static IReadOnlyList<Entry> All { get; } =
	[
		WaveSmallXZ, WaveSmallY, Caustics, Foam, PerlinNoise, RippleBump, Duckweed, DuckweedNormal, Algae,
		AlgaeNormal, SprayParticles, Noise01, Noise3D, NoiseTex,
	];

	/// <summary>
	/// The bytes of <paramref name="entry"/> by the engine's name rule, and the path that answered: the
	/// named file, else <c>&lt;stem&gt;_0.dds</c>. Null when neither ships.
	/// </summary>
	public static byte[]? Read(Func<string, byte[]?>? reader, Entry entry, out string resolved) =>
		IslandEditor.Core.Games.EngineTextureName.Read(reader, entry.Path, out resolved);

	/// <summary>
	/// The bytes for one engine water texture in this session. When the game's profile names a file
	/// other than the 1800 one (every 117 path in <see cref="IslandEditor.Core.Games.GameProfiles.Anno117"/>),
	/// that archive path is read directly: the profile stores the path the game ships, and the
	/// <c>&lt;stem&gt;_0.dds</c> rule <see cref="Read"/> applies is established for Anno 1800 only
	/// (<see cref="IslandEditor.Core.Games.EngineTextureName"/>). For 1800, whose profile rows are the
	/// engine names themselves, the engine's own name rule still resolves them.
	/// </summary>
	public static byte[]? ReadForGame(Func<string, byte[]?>? reader, Entry entry, string? profilePath, out string resolved)
	{
		resolved = profilePath is { Length: > 0 } ? profilePath : entry.Path;
		if (profilePath is { Length: > 0 } && !string.Equals(profilePath, entry.Path, System.StringComparison.OrdinalIgnoreCase))
		{
			return reader?.Invoke(profilePath);
		}
		return Read(reader, entry, out resolved);
	}

	/// <summary>One omission per engine water texture no viewer pass binds, with where the engine loads it.</summary>
	public static void ReportUnbound(Func<string, byte[]?>? reader)
	{
		foreach (Entry entry in All.Where(e => !e.BoundByViewer))
		{
			bool ships = Read(reader, entry, out string resolved) != null;
			Log.Omission("RO-WATER", "water.engine." + System.IO.Path.GetFileNameWithoutExtension(entry.Path),
				$"the engine opens {entry.Path} (UTF-16 string {entry.StringVa}, loaded at {entry.LoadSite})"
				+ (entry.Slot != null ? $" for {entry.Slot}" : "")
				+ $"; {(ships ? "it ships as " + resolved : "it does not ship")}; the viewer does not bind it: "
				+ (entry.EngineUse ?? "no viewer water pass binds it yet"));
		}
	}
}
