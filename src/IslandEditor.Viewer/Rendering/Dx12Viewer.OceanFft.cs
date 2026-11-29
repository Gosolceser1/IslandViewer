using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The ocean FFT chain's place in the viewer: resolve the shipped DX12 variant of
/// <c>data/shaders/fx/water_ocean.fx</c>, build <see cref="ShippedOceanFftChain"/> from its bytecode,
/// bind its products at the water pass's t48..t51, and dispatch it once per frame on the scene clock.
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>
	/// The local defines of the shipped ocean effect, i.e. the compile-time grid the simulation is built
	/// for (<c>FFT_MAP_SIZE</c> 512, <c>ACTUAL_DIM</c> 512, <c>IN_WIDTH</c> 516, the two block offsets,
	/// the perlin blending band and the two thread-group sizes). They are <b>inputs the effect was
	/// compiled with</b>, not viewer choices: the variant is selected by them, exactly as the shipped
	/// terrain/prop variants are selected by theirs. <c>PHYSICAL_WAVES_ENABLED</c> is deliberately absent:
	/// its maps come from <c>water_physical_waves.fx</c>, a simulation this viewer does not run.
	/// </summary>
	private static readonly string[] ShippedWaterLocals =
	[
		"CS_BLOCK_SIZE_X=16", "CS_BLOCK_SIZE_Y=16", "COHERENCY_GRANULARITY=128",
		"FFT_MAP_SIZE=512.000000", "FFT_MAP_SIZE_DIV=256.000000", "ACTUAL_DIM=512",
		"IN_WIDTH=516", "OUT_WIDTH=512", "OUT_HEIGHT=512",
		"ADDRESS_OFFSET_DX=262144", "ADDRESS_OFFSET_DY=524288",
		"PATCH_BLEND_BEGIN=35.000000", "PATCH_BLEND_END=320.000000",
		"FFT_WRAPUP_THREAD_GROUPS=32", "FFT_GRADIENTS_THREAD_GROUPS=16",
	];

	/// <summary>
	/// Diagnostic (<c>ISLAND_NO_WATER_FFT=1</c>): skip the ocean simulation, so the sea keeps the shipped
	/// small-wave volumes as a direct per-pixel sample and a flat wave normal — the A/B arm for a
	/// with/without frame diff. It is a diagnostic, not a rendering option, and it says so in the log.
	/// </summary>
	private static readonly bool OceanFftDisabled = ViewerSwitches.NoWaterFft;

	private ShippedOceanFftChain? _oceanFft;
	private OceanWaves117? _oceanWaves117;
	/// <summary>
	/// The 117 band-2 chain: the same published spectrum and map geometry as the large-wave chain,
	/// band-limited to k = 0.2 .. this map's Nyquist (the representable part of the shipped band 2,
	/// patch 211 m, k 0.2..1.19). Its gradient map is <c>cSmallWaveGradientMap</c> (t50), the near-shore
	/// normal detail the surface blends in; without it t50 was the neutral block and the sea read as a
	/// smooth mirror. Shipped band table: 2521/0-0.13, 1201/0.13-0.2, 211/0.2-1.19, 31/1.19+ (trunk
	/// docs/anno117/WATER.md §2); band 3 is beyond a 512^2 map over the chain patch.
	/// </summary>
	private OceanWaves117? _oceanWaves117Small;
	private ID3D12Resource? _perlinTexture;
	private ID3D12Resource? _waterFftFallback;

	/// <summary>
	/// Binds neutral 1x1 targets at t48..t50 before the chain exists, so a failure to build it leaves
	/// zeros in the wave maps instead of whatever the heap held (no unbound descriptor is ever sampled).
	/// The chain replaces them on success.
	/// </summary>
	private void BindWaterFftFallbacks()
	{
		_waterFftFallback?.Dispose();
		// 1x1 R16G16B16A16_FLOAT, all lanes 0: no displacement, no gradient, no perlin. Left in
		// NON_PIXEL|PIXEL because the surface's table is visible to every stage and the surf step reads
		// t48..t50 from a compute table: a PIXEL_SHADER_RESOURCE-only fallback is d3d12:538.
		// Bound before the chain is built and overwritten by the chain's own maps on success. The reason
		// says so: "not produced" was a false claim in the log after a successful build (the FFT slots
		// showed the real maps while this line still read as a failure).
		_waterFftFallback = Placeholder2D("water-fft", "neutral until the shipped ocean FFT chain is created (replaced on success; zero displacement/gradient only if the chain fails)", new byte[8], 1, 1, Format.R16G16B16A16_Float, false, 8, ResourceStates.AllShaderResource);
		_water?.WriteSrv(_srvHeap, WaterPass.LargeWaveDisplacementSrvSlot, _waterFftFallback, Format.R16G16B16A16_Float, false);
		_water?.WriteSrv(_srvHeap, WaterPass.LargeWaveGradientSrvSlot, _waterFftFallback, Format.R16G16B16A16_Float, false);
		_water?.WriteSrv(_srvHeap, WaterPass.SmallWaveGradientSrvSlot, _waterFftFallback, Format.R16G16B16A16_Float, false);
	}

	/// <summary>
	/// Builds the chain and binds its output. Called after the two wave volumes are uploaded, because
	/// <c>csOceanGradients</c> reads them. Every failure prints what is missing and leaves the surface on
	/// the shipped small-wave volumes alone.
	/// </summary>
	private void CreateOceanFft(WaterPlane water, ID3D12Resource? waveXZ, ID3D12Resource? waveY)
	{
		BindWaterFftFallbacks();
		if (OceanFftDisabled)
		{
			Log.Omission("RO-WATER-FFT", "water.fft.diagnostic",
				"water fft: ISLAND_NO_WATER_FFT=1 (diagnostic) - the ocean simulation is off, so the sea keeps the shipped small-wave volumes as a direct per-pixel sample and a flat wave normal; this is the A/B arm, not a rendering option");
			return;
		}
		if (water.Fft is not { } constants)
		{
			// OceanFftConstants.From already printed which <Water> field is missing.
			return;
		}
		// Which wave simulation runs is the session's render path (_renderPath.Spectrum): 1800 has the
		// shipped water_ocean.fx DXBC chain, 117 has no .fxo variant to dispatch there and integrates its
		// own <CoastalWave*>/<OffshoreWave*> spectrum with the viewer's compute chain (Shaders/Ocean117.hlsl,
		// Rendering/OceanWaves117.cs). The document is still checked because the path states which model the
		// session runs, not that its document carries the fields; a miss stays the neutral fallback and
		// prints which field is absent.
		switch (_renderPath.Spectrum)
		{
			case OceanSpectrumModel.Spectrum117:
			{
				_renderPath.Require(RenderPathCapability.Spectrum117);
				if (constants.Spectrum117 is not { } spectrum117)
				{
					// OceanFftConstants.From already printed which <Water> field is missing.
					return;
				}
				_oceanWaves117 = new OceanWaves117(_device, spectrum117, constants);
				// Diagnostic A/B arms (2026-11-16): bind the neutral fallback for one map while the other
				// stays the 117 field, to tell a displaced-geometry artifact from a shading one.
				bool noDisplacement = ViewerSwitches.WaterNoDisplacement;
				bool noGradients = ViewerSwitches.WaterNoGradients;
				if (!noDisplacement)
				{
					_water?.WriteSrv(_srvHeap, WaterPass.LargeWaveDisplacementSrvSlot, _oceanWaves117.Displacement, Format.R16G16B16A16_Float, false);
				}
				if (!noGradients)
				{
					_water?.WriteSrv(_srvHeap, WaterPass.LargeWaveGradientSrvSlot, _oceanWaves117.GradientMap, Format.R16G16B16A16_Float, false);
				}
				Console.WriteLine($"water    fft 117 diagnostics: displacement {(noDisplacement ? "NEUTRAL (ISLAND_WATER_NO_DISPLACEMENT=1)" : "117 field")}, gradients {(noGradients ? "NEUTRAL (ISLAND_WATER_NO_GRADIENTS=1)" : "117 field")}");
				// Band 2 of the 117 cascade: a second spectrum integration with the same chain geometry,
				// limited to k = 0.2 .. Nyquist. Its gradient map is the small-wave normal the surface
				// blends near shallow water (t50); without it the sea is a smooth mirror with no ripples.
				if (!noGradients && !ViewerSwitches.Water117NoSmall)
				{
					float nyquistK = MathF.PI * ShippedOceanFftChain.FftMapSize / (2f * constants.PatchLength);
					OceanFftConstants smallBand = constants with { BandMinK = 0.2f, BandMaxK = nyquistK };
					_oceanWaves117Small = new OceanWaves117(_device, spectrum117, smallBand);
					_water?.WriteSrv(_srvHeap, WaterPass.SmallWaveGradientSrvSlot, _oceanWaves117Small.GradientMap, Format.R16G16B16A16_Float, false);
					Log.Omission("RO-WATER-FFT", "water.fft.117.small-band",
						$"water fft: cSmallWaveGradientMap t50 is a second 117 spectrum chain band-limited to k {smallBand.BandMinK}..{smallBand.BandMaxK:0.###} rad/m (the representable part of the shipped band 2, patch 211 m, k 0.2..1.19); band 3 (k >= 1.19, patch 31 m) is beyond this 512^2/{constants.PatchLength:0} m map's Nyquist and is not represented");
					Console.WriteLine($"water    fft bound (117): cLargeWaveDisplacementMap t{48}, cLargeWaveGradientMap t{49} and cSmallWaveGradientMap t{50} (band-2 chain, k 0.2..{smallBand.BandMaxK:0.###} rad/m) from the 117 spectrum");
				}
				else
				{
					Console.WriteLine($"water    fft bound (117): cLargeWaveDisplacementMap t{48} and cLargeWaveGradientMap t{49} from the 117 spectrum; cSmallWaveGradientMap t{50} is the neutral block ({(ViewerSwitches.Water117NoSmall ? "ISLAND_WATER_117_NO_SMALL=1" : "no 117 gradient path")})");
				}
				return;
			}
			case OceanSpectrumModel.ShippedDxbcChain:
				_renderPath.Require(RenderPathCapability.ShippedOceanSpectrum);
				break;
			default:
				throw new InvalidOperationException($"render path: {_renderPath.Game} declares no ocean spectrum");
		}
		if (waveXZ == null || waveY == null)
		{
			// The shipped small-wave volumes are 1800's. Anno 117 ships waves_small_y under its own
			// folder and no _xz counterpart at all (docs/anno117/exe-paths.csv:142 lists the one name),
			// so the pair cannot be complete. The chain still runs: the missing volume becomes a 1x1x1
			// BC6H block of zeros, whose neighbour differences are 0 (csOceanGradients) and whose
			// displacement term is 0, so the small-wave set contributes nothing instead of the sea
			// losing its large-wave FFT. Printed, together with which volume is absent.
			Log.Omission("RO-WATER-FFT", "water.fft.volumes",
				$"water fft: cSmallWaveDisplacementMapXZ/{(waveY == null ? "_Y" : "")} did not resolve, so that volume is a 1x1x1 block of zeros and the small-wave set contributes no displacement or gradient; the large-wave FFT chain (cLargeWaveDisplacementMap/GradientMap) runs from the session's own spectrum");
			waveXZ ??= NeutralWaveVolume();
			waveY ??= NeutralWaveVolume();
		}
		ArchiveGameDataSource? source = ShippedArchive;
		if (source == null)
		{
			Log.Omission("RO-WATER-FFT", "water.fft.source",
				"water fft: the session's archive index is not available (ShippedArchive is null), so the shipped water_ocean.fxo cannot be read and the ocean simulation does not run");
			return;
		}

		string effectPath;
		byte[] effectBytes;
		(byte[] Bytes, string Path)? mipEffect = null;
		try
		{
			string hash2 = Convert.ToHexString(MD5.HashData(source.Read("data/shaders/fx/water_ocean.fx")));
			string indexPath = Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo-index-{hash2}.tsv");
			FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read,
				path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), indexPath,
				globals => ShippedGlobalsMatch(globals, _msaaSamples));
			string? path = family.Find(ShippedWaterLocals);
			if (path == null)
			{
				Console.WriteLine($"NOT FOUND  water fft: water_ocean has no DX12 variant with [{string.Join(' ', ShippedWaterLocals)}] for these globals ({family.Variants} variant(s), index {indexPath})");
				return;
			}
			effectPath = path;
			effectBytes = source.Read(path);
			StoreOceanSurfaceEffect(effectBytes, effectPath);
			Console.WriteLine($"water    fft effect: {path} ({effectBytes.Length:N0} B, {family.Variants} variant(s) for this device)");
			// The engine's mip generator is the separate generate_mips.fx effect.
			string mipHash = Convert.ToHexString(MD5.HashData(source.Read("data/shaders/fx/generate_mips.fx")));
			string mipIndex = Path.Combine(Path.GetTempPath(), "IslandEditor", $"fxo-index-{mipHash}.tsv");
			FxoFamily mipFamily = FxoFamily.Load(mipHash, source.Paths, source.Read,
				item => FxoDocument.Read(source.Read(item), GameProfiles.Anno1800.FileDb, item), mipIndex,
				globals => globals.Contains("DIRECTX12="));
			string? mipPath = mipFamily.Find(Array.Empty<string>());
			if (mipPath != null)
			{
				mipEffect = (source.Read(mipPath), mipPath);
				Console.WriteLine($"water    fft mip effect: {mipPath} ({mipFamily.Variants} variant(s))");
			}
			else
			{
				Log.NotFound("NF-WATER-FFT", "water.fft.mips.effect",
					$"water fft: generate_mips has no DX12 variant without local defines ({mipFamily.Variants} variant(s), vocabulary {string.Join(' ', mipFamily.Vocabulary.Order(StringComparer.Ordinal))}); the gradient maps stay single-level", "Warning");
			}
		}
		catch (Exception exception) when (exception is InvalidDataException or KeyNotFoundException or IOException)
		{
			Console.WriteLine($"NOT FOUND  water fft: water_ocean variant: {exception.GetType().Name}: {exception.Message}");
			return;
		}

		using (Log.Time("init.ocean-fft"))
		{
			_oceanFft = ShippedOceanFftChain.Create(_device, effectBytes, effectPath, constants, waveXZ, waveY, mipEffect);
		}
		if (_oceanFft == null)
		{
			return;
		}
		_water?.WriteSrv(_srvHeap, WaterPass.LargeWaveDisplacementSrvSlot, _oceanFft.LargeWaveDisplacement, Format.R16G16B16A16_Float, false);
		_water?.WriteSrv(_srvHeap, WaterPass.LargeWaveGradientSrvSlot, _oceanFft.LargeWaveGradient, Format.R16G16B16A16_Float, false);
		_water?.WriteSrv(_srvHeap, WaterPass.SmallWaveGradientSrvSlot, _oceanFft.SmallWaveGradient, Format.R16G16B16A16_Float, false);
		if (!_oceanFft.HasMipChain)
		{
			Log.Omission("RO-WATER-FFT", "water.fft.mips.missing",
				"water fft: the gradient maps are single-level (the shipped GenerateMipsTex2D could not be bound), so the wave normal is not filtered to the pixel footprint and distant water shimmers");
		}
		Console.WriteLine($"water    fft bound: cLargeWaveDisplacementMap t{48} (vsWaterFFT's t0), cLargeWaveGradientMap t{49} (psWaterFFT t4), cSmallWaveGradientMap t{50} (psWaterFFT t11), sampled with auto-mip");
		using (Log.Time("init.ocean-surface"))
		{
			CreateShippedOceanSurface();
		}
	}

	/// <summary>
	/// A 1x1x1 BC6H volume of zeros: the neutral identity for a shipped small-wave volume a game does
	/// not ship. Every neighbour difference of a constant volume is 0, so <c>csOceanGradients</c>
	/// contributes nothing and the surface's small-wave displacement term is 0 — the large-wave FFT is
	/// unaffected. A zero BC6H block is mode 0 with all endpoints 0, i.e. a decoded value of 0.
	/// </summary>
	private ID3D12Resource NeutralWaveVolume()
	{
		return PlaceholderVolume("water-wave-volume-neutral", "neutral wave volume; one zero BC6H block", new byte[16], Format.BC6H_Sf16, 4, 4, 1);
	}

	/// <summary>
	/// Runs <paramref name="frames"/> frames with the live scene clock and no capture, exactly the loop
	/// <see cref="RunInteractive"/> runs (rotate the frame slots, wait on each slot's fence, record,
	/// submit), and lets <see cref="FrameStats"/> report the result. This is the viewer's frame-cost
	/// measurement: a screenshot freezes the scene clock, so its warm-up frames are all the same instant
	/// and any per-frame work keyed to the clock (the 117 spectrum, prop fades) runs once, not every
	/// frame. Nothing is drawn to a window and no file is written; it is a diagnostic, not a mode.
	/// </summary>
	internal void RunFrameBenchmark(int frames)
	{
		if (frames <= 0)
		{
			return;
		}
		Console.WriteLine($"frame    benchmark: {frames} frame(s) at {_width}x{_height} with the live scene clock (no capture, no present); the wave clock advances every frame, so a per-frame CPU stage is measured per frame");
		if (FpsCap != 0)
		{
			Console.WriteLine($"viewer-tool frame.cap {FpsCapLabel()} ignored: the benchmark never presents and never paces, so this number is uncapped (the game has no frame-rate limiter)");
		}
		// The live clock is the point: a frozen one would make every frame after the first skip the
		// 117 spectrum (OceanWaves117.Record returns false for a wave time already integrated).
		_frozenSceneSeconds = null;
		// One frame at a time: the frame's own fence is waited before the next one records. Pipelining
		// two frames without a swap-chain Present removed the device on both games (the per-frame
		// upload buffers are written for the whole frame), so the benchmark measures the CPU+GPU sum of
		// one frame and reports it as such. The CPU stages it prints do not depend on the pacing.
		for (int i = 0; i < frames; i++)
		{
			WaitForFenceValue(_frameFenceValues[_frameIndex]);
			RecordFrame(screenshot: false);
			_frameFenceValues[_frameIndex] = SubmitFrame();
			WaitForFenceValue(_frameFenceValues[_frameIndex]);
		}
		FrameStats.Report($"{frames} benchmark frame(s)");
	}

	/// <summary>
	/// Uploads <c>cPerlinNoiseTex</c> (<c>data/graphics/effects/noise/perlin_noise.dds</c>, the legacy
	/// A16B16G16R16F code 113 the raw DDS reader resolves) and binds it at t51 for the far-field perlin
	/// blend of <c>water_ocean.fx:260-268</c>. A miss keeps a 1x1x1 neutral and prints the omission.
	/// </summary>
	private void UploadPerlin(Func<string, byte[]?>? textureReader)
	{
		// Engine-named: Anno 1800's water texture loader opens perlin_noise.dds at 0x141ec36ff
		// (EngineWaterTextures). Anno 117 names data/base/graphics/engine/noise/perlin_noise_and_gradients.dds
		// (UTF-16 0x145595de0); its profile row is read directly, and the archive file is the legacy
		// A16B16G16R16F code 113 this loader accepts (64x64, 7 mips).
		byte[]? bytes = EngineWaterTextures.ReadForGame(textureReader, EngineWaterTextures.PerlinNoise, _engineTextures.PerlinNoise, out string path);
		if (bytes == null || !RawDds.TryParse(bytes, out RawDds? raw) || raw == null
			|| raw.Format != Format.R16G16B16A16_Float || raw.Depth != 1 || raw.Levels < 1)
		{
			Log.Omission("RO-WATER-FFT", "water.perlin",
				$"{path} did not resolve as an R16G16B16A16_FLOAT 2D texture (cPerlinNoiseTex); the far-field perlin blend (water_ocean.fx:260-268) is off and its 1x1 fallback contributes no gradient");
			_perlinTexture?.Dispose();
			_perlinTexture = Placeholder2D("cPerlinNoiseTex", "perlin noise did not resolve", new byte[8], 1, 1, Format.R16G16B16A16_Float, false, 8, ResourceStates.AllShaderResource);
			_water?.WriteSrv(_srvHeap, WaterPass.PerlinSrvSlot, _perlinTexture, Format.R16G16B16A16_Float, false);
			_water?.SetPerlinBound(false);
			return;
		}
		_perlinTexture?.Dispose();
		_perlinTexture = Upload2D(bytes, raw.Width, raw.Height, raw.Levels, raw.Format, raw.Offsets[0], false, 8, ResourceStates.AllShaderResource);
		_water?.WriteSrv(_srvHeap, WaterPass.PerlinSrvSlot, _perlinTexture, Format.R16G16B16A16_Float, false, (uint)raw.Levels);
		_water?.SetPerlinBound(true);
		Console.WriteLine($"water    cPerlinNoiseTex <- {path}  {raw.Width}x{raw.Height} {raw.Format}  {raw.Levels} mip(s)  (water_ocean.fx:139-143, :260-268)");
	}
}
