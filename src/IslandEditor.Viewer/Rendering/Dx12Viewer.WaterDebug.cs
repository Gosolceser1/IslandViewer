using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;

namespace IslandEditor.Viewer;

/// <summary>
/// <c>--water-debug &lt;path&gt;</c>: the end-to-end water trace the user asked for, not another visual
/// claim. Every row is one stage of the engine's own water path:
/// <c>archive path -&gt; reader/decoder -&gt; uploaded GPU resource -&gt; RDEF binding -&gt; shader use</c>.
/// Runtime-only inputs are marked RUNTIME/NEUTRAL so a missing file is never confused with a missing
/// implementation. The report is written after the first rendered frame, so the GPU rows describe the
/// resources the frame actually drew with.
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>
	/// Writes the full water data-flow report and returns the console line. Read-only: it binds nothing,
	/// changes no descriptor and does not alter the frame.
	/// </summary>
	public string WriteWaterDebugReport(string path)
	{
		string full = Path.GetFullPath(path);
		Directory.CreateDirectory(Path.GetDirectoryName(full)!);
		StringBuilder report = new();
		report.AppendLine("# Anno 1800 water data trace");
		report.AppendLine();
		report.AppendLine($"Generated: {DateTimeOffset.Now:O}");
		report.AppendLine($"Game: `{_renderPath.Game}`");
		report.AppendLine();
		report.AppendLine("Status key: **FILE** = a shipped file read from the archive; **RUNTIME** = engine-generated");
		report.AppendLine("this frame; **NEUTRAL** = deliberately null/placeholder because the producer is not implemented;");
		report.AppendLine("**MISSING** = neither file nor producer. A neutral row is not a read failure.");
		report.AppendLine();

		report.AppendLine("## 1. Ambient document (the per-region rules)");
		report.AppendLine();
		if (_waterPlane is { } plane)
		{
			report.AppendLine($"- source: **{plane.Source}**  (status **FILE**, path is the archive path)");
			report.AppendLine($"- deep (linear): `{Vec(plane.Color)}`  shallow (linear): `{Vec(plane.Shallow)}`");
			report.AppendLine($"- ViewDepth `{plane.ViewDepth.ToString("0.######", CultureInfo.InvariantCulture)}`  LightDepth `{plane.LightDepth.ToString("0.######", CultureInfo.InvariantCulture)}`  Absorption `{plane.Absorption.ToString("0.######", CultureInfo.InvariantCulture)}`  Caustics `{plane.CausticsIntensity?.ToString("0.######", CultureInfo.InvariantCulture) ?? "NOT FOUND"}`");
			report.AppendLine(plane.SessionWidth > 0f
				? $"- cWaterInfoCoord: `{Vec(plane.InfoReciprocal)}` (1/session size from .a7tinfo MapTemplate/Size; session WaterInfos/Flow)"
				: $"- cWaterInfoCoord: `{Vec(plane.InfoReciprocal)}` (island-footprint fallback; the .a7tinfo does not place this island)");
			report.AppendLine();
			if (plane.Document is { } document)
			{
				report.AppendLine("| ambient field | value |");
				report.AppendLine("|---|---|");
				report.AppendLine($"| WindStrength | `{Show(document.WindStrength)}` |");
				report.AppendLine($"| WaveAmplitude | `{Show(document.WaveAmplitude)}` |");
				report.AppendLine($"| WaveChoppiness | `{Show(document.WaveChoppiness)}` |");
				report.AppendLine($"| WaveSize | `{Show(document.WaveSize)}` |");
				report.AppendLine($"| WindDamping | `{Show(document.WindDamping)}` |");
				report.AppendLine($"| WaveSeed | `{Show(document.WaveSeed)}` |");
				report.AppendLine($"| WindDirection | `{(document.WindDirection is { } wind ? Vec(wind) : "NOT FOUND")}` |");
				report.AppendLine($"| CausticsIntensity | `{Show(document.CausticsIntensity)}` |");
			}
			else
			{
				report.AppendLine("**MISSING** no parsed ambient document is attached to the plane.");
			}
		}
		else
		{
			report.AppendLine("**MISSING** no WaterPlane was built for this frame.");
		}
		report.AppendLine();

		report.AppendLine("## 2. Ocean FFT constant block (cbOceanFFT / cbHeightMapInit)");
		report.AppendLine();
		if (_waterPlane?.Fft is { } fft)
		{
			report.AppendLine("| constant | value |");
			report.AppendLine("|---|---|");
			report.AppendLine($"| PatchLength | `{fft.PatchLength}` |");
			report.AppendLine($"| WaveAmplitude | `{fft.WaveAmplitude}` (ambient x 1e-8) |");
			report.AppendLine($"| WindSpeed | `{fft.WindSpeed}` (ambient WaveSize) |");
			report.AppendLine($"| WindDamping | `{fft.WindDamping}` |");
			report.AppendLine($"| Seed | `{fft.Seed}` (ambient WaveSeed x 10) |");
			report.AppendLine($"| ChoppyScale | `{fft.ChoppyScale}` (ambient WaveChoppiness) |");
			report.AppendLine($"| UVScale | `{fft.UVScale}` |");
			report.AppendLine($"| UVOffset | `{Number(fft.UVOffset)}` |");
			report.AppendLine($"| DisplacementScale | `{fft.DisplacementScale}` |");
			report.AppendLine($"| PerlinSize | `{fft.PerlinSize}` |");
			report.AppendLine($"| PerlinOctave | `{Vec(fft.PerlinOctave)}` |");
			report.AppendLine($"| PerlinAmplitude | `{Vec(fft.PerlinAmplitude)}` |");
			report.AppendLine($"| PerlinGradient | `{Vec(fft.PerlinGradient)}` |");
		}
		else
		{
			report.AppendLine("**MISSING** no OceanFftConstants; the ambient lacks a wave field (see run omissions).");
		}
		report.AppendLine();

		report.AppendLine("## 3. Shipped ocean pass");
		report.AppendLine();
		report.AppendLine("- The sea is the engine ocean pass (shipped water_ocean.fx WaterFFT_TriList); its passes, inputs and constants are in section 9.");
		report.AppendLine();
		report.AppendLine("## 4. Engine water texture files (EngineWaterTextures)");
		report.AppendLine();
		report.AppendLine("| engine file | resolved archive path | reader/decoder | GPU resource | binding | status |");
		report.AppendLine("|---|---|---|---|---|---|");
		foreach (EngineWaterTextures.Entry entry in EngineWaterTextures.All)
		{
			byte[]? bytes = EngineWaterTextures.ReadForGame(_textureReader, entry, null, out string resolved);
			string dds = DescribeDds(bytes);
			string digest = bytes == null ? "NOT FOUND" : Convert.ToHexString(SHA256.HashData(bytes))[..16];
			string resource = entry.Slot == null ? "-" : DescribeSlotResource(entry.Slot);
			report.AppendLine($"| `{entry.Path}` | `{resolved}` | {(bytes == null ? "**MISSING**" : $"{dds}, {bytes.Length:N0} B, sha256 `{digest}…`")} | {resource} | `{entry.Slot ?? "-"}` | {(bytes == null ? "**MISSING**" : entry.BoundByViewer ? "**FILE** bound by a viewer pass" : "**FILE** not bound (shader does not sample it, or the pass does not draw)")} |");
		}
		report.AppendLine();

		report.AppendLine("## 5. Gamedata water grids");
		report.AppendLine();
		DescribeGrid(report, "WaterInfos", _terrain?.WaterInfos, _waterInfoTexture, "r depth/wave-set, g coast waves, b beach-vs-cliff, a static foam");
		DescribeGrid(report, "WaterFlow", _terrain?.WaterFlow, _waterFlowTexture, "rg flow direction, b coast distance / open-sea gate, a unused");
		report.AppendLine();

		report.AppendLine("## 6. GPU resources and runtime producers");
		report.AppendLine();
		report.AppendLine("| resource | value |");
		report.AppendLine("|---|---|");
		report.AppendLine($"| WaterInfos texture | {DescribeResource(_waterInfoTexture)} |");
		report.AppendLine($"| WaterFlow texture | {DescribeResource(_waterFlowTexture)} |");
		report.AppendLine($"| Perlin texture | {(_oceanPerlin != null ? "**FILE** data/graphics/effects/noise/perlin_noise.dds (the ocean VS/PS sample it)" : "**MISSING** perlin_noise.dds did not resolve")} |");
		report.AppendLine($"| Small-wave volume XZ | {DescribeResource(_waveVolumeXZ)} |");
		report.AppendLine($"| Small-wave volume Y | {DescribeResource(_waveVolumeY)} |");
		report.AppendLine($"| Foam texture | {DescribeResource(_waterFoamTexture)} |");
		report.AppendLine($"| Noise volume | {DescribeResource(_noiseVolume)} |");
		report.AppendLine($"| Ripple volume | {DescribeResource(_rippleVolume)} |");
		report.AppendLine($"| Scene colour copy | {DescribeResource(_sceneColorCopy)} |");
		report.AppendLine($"| Depth copy | {DescribeResource(_depthCopy)} |");
		report.AppendLine($"| Ocean FFT chain | {(_oceanFftReady ? "**RUNTIME** shipped InitWaveHeightMap/UpdateWaveSpectrumCS/FftCS1-2/OceanFFTWrapUp/OceanGradients2 (see section 9)" : "**MISSING** the chain did not build (see section 9.4)")} |");
		report.AppendLine($"| Physical waves pass | {(_oceanSurfReady ? "**RUNTIME** shipped csPhysicalWaves, 32x32 groups of 8x8 (see section 9)" : "**MISSING** the surf pass did not build (see section 9.4)")} |");
		report.AppendLine($"| Physical state map | {(_oceanSurfState0 != null ? "**RUNTIME** csPhysicalWaves parity map (cPhysicalWavesMap0)" : "**MISSING** no producer")} |");
		report.AppendLine($"| Physical normals map | {(_oceanSurfNormal0 != null ? "**RUNTIME** csPhysicalWaves normal/choppy map (cPhysicalWavesMap1)" : "**MISSING** no producer")} |");
		report.AppendLine();

		report.AppendLine("## 7. Per-call constants for the current frame");
		report.AppendLine();
		report.AppendLine($"- SceneSeconds `{SceneSeconds.ToString("0.####", CultureInfo.InvariantCulture)}`  cWaveTime `{(SceneSeconds * OceanFftConstants.WaveTimeScale).ToString("0.####", CultureInfo.InvariantCulture)}`");
		report.AppendLine($"- camera eye `{Vec(_camera.Position)}` target `{Vec(_camera.Target)}` pitch `{_camera.Pitch:0.####}` distance `{_camera.Distance:0.###}`");
		if (_water != null)
		{
			List<string> blocks = [];
			_water.WriteShippedWaterBlocks(
				(buffer, name, values) => blocks.Add($"{buffer}.{name} = {string.Join(", ", values.Select(Number))}"),
				SceneSeconds,
				_waterPlane?.InfoReciprocal ?? Vector2.Zero);
			foreach (string line in blocks)
			{
				report.AppendLine($"- `{line}`");
			}
		}
		report.AppendLine();
		report.AppendLine("## 8. What this trace means");
		report.AppendLine();
		report.AppendLine("- A **FILE** row means the archive bytes were read and hashed; the GPU column shows the resource this frame used.");
		report.AppendLine("- A **RUNTIME** row is computed by the engine/viewer each frame, not stored in an archive: the FFT large-wave/gradient maps, scene colour/depth copies, reflection and physical-wave targets.");
		report.AppendLine("- A **NEUTRAL** row is a deliberate null/placeholder. Binding a different resource into it is a guess and is how the grey spray regression happened.");
		report.AppendLine("- The per-region values are in section 1; the same one `water_ocean.fx` consumes them. There is no global water cfg to find.");
		AppendEngineOceanDebug(report);

		File.WriteAllText(full, report.ToString());
		return $"water debug -> {full}  ({new FileInfo(full).Length:N0} B, {report.ToString().Count(c => c == '\n'):N0} line(s))";
	}

	private string DescribeWaterInput(string? name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return "**MISSING** RDEF name did not resolve";
		}
		if (name is "cbOceanFFT" or "cbWater")
		{
			return "**RUNTIME** per-frame constants written by WaterPass.WriteShippedWaterBlocks (values in section 7)";
		}
		if (name.StartsWith("cPhysicalWavesMap", StringComparison.Ordinal))
		{
			return "**MISSING** the shipped csPhysicalWaves pass is not dispatched; this is the neutral 1x1 view";
		}
		if (name == "cUnderwaterHeightMap")
		{
			return "**MISSING** the underwater_builder destination is not generated (no dispatch/target registration in the examined build); the 4096² archive DDS is unrelated to the builder source, which is the XML-named quarter/eighth pair";
		}
		if (name == "cPropBlurredVisibilityTex")
		{
			return _propVisibilityTexture == null
				? "**MISSING** the empty PropVisibilityGrid was not uploaded"
				: "**NEUTRAL** empty PropVisibilityGrid (all 0, one texel per terrain cell, 3x3 blurred); gameplay PROPGRID_MODIFY records are not generated, so this is a RenderOmission, not engine data";
		}
		if (name.Contains("LargeWave", StringComparison.Ordinal) || name.Contains("SmallWaveGradient", StringComparison.Ordinal))
		{
			return _oceanFftReady ? "**RUNTIME** the shipped FFT chain (EngineOceanFft)" : "**MISSING** the FFT chain did not build (see section 9)";
		}
		if (name == "cColorBufferCopy")
		{
			return _sceneColorCopy == null ? "**NEUTRAL** scene colour copy not created yet" : "**RUNTIME** scene colour copy this frame";
		}
		if (name == "cDepthBufferCopy")
		{
			return _depthCopy == null ? "**NEUTRAL** depth copy not created yet" : "**RUNTIME** depth copy this frame";
		}
		if (name.StartsWith("cReflection", StringComparison.Ordinal))
		{
			return "**RUNTIME** viewer reflection pass (RT_REFLECTION_MAP_COLOR/DEPTH)";
		}
		if (name is "cSkyRenderTarget" or "cCloudBoxDense" or "cCloudBoxSparse" or "cSkyBoxNight")
		{
			return "**FILE/RUNTIME** viewer sky pass cubemaps/cloud boxes";
		}
		bool session = _waterPlane is { SessionWidth: > 0f };
		if (name is "cWaterInfoMap")
		{
			return _waterInfoTexture == null
				? "**MISSING** WaterInfos grid absent"
				: session
					? "**FILE** session WaterInfos grid from .a7tinfo MapTemplate/Size, current island block + other island layers"
					: "**FILE** island WaterInfos grid + engine fill ring (A13.4)";
		}
		if (name is "cWaterFlowMap")
		{
			return _waterFlowTexture == null
				? "**MISSING** WaterFlow grid absent"
				: session
					? "**FILE** session WaterFlow grid from .a7tinfo MapTemplate/Size, current island block + other island layers"
					: "**FILE** island WaterFlow grid + engine fill ring (A13.4)";
		}
		if (name == "cWaterRippleBumpMap")
		{
			return "**FILE** `data/graphics/effects/environment/rainsplash2_bump.dds` (rain only)";
		}
		if (name == "cWaterFoamMap")
		{
			return "**FILE** `data/graphics/effects/water/foam01_0.dds`";
		}
		if (name == "cPerlinNoiseTex")
		{
			return "**FILE** `data/graphics/effects/noise/perlin_noise.dds`";
		}
		if (name.StartsWith("cSmallWaveDisplacementMap", StringComparison.Ordinal))
		{
			return "**FILE** `data/graphics/effects/water/waves_small_*.dds` 512x512x48 BC6H volume";
		}
		if (name.Contains("TerrainHeight", StringComparison.Ordinal))
		{
			return "**RUNTIME** terrain height texture this frame";
		}
		if (name.Contains("NoiseTex", StringComparison.Ordinal) || name == "cNoiseTex3D")
		{
			return "**FILE** engine noise textures (`noise01`, `noise_3d`, `noise_tex_3_16`)";
		}
		return "**UNKNOWN** no viewer-side source mapping; inspect RDEF/load log";
	}

	private static string DescribeSlotResource(string slot)
	{
		foreach (EngineWaterTextures.Entry entry in EngineWaterTextures.All)
		{
			if (entry.Slot == slot)
			{
				return entry.Path;
			}
		}
		return "-";
	}

	private static void DescribeGrid(StringBuilder report, string label, WaterGrid? grid, ID3D12Resource? texture, string meaning)
	{
		report.AppendLine($"### {label}");
		report.AppendLine();
		if (grid == null)
		{
			report.AppendLine($"**MISSING** the island ships no {label} grid.");
			return;
		}
		report.AppendLine($"- source: island `rd3d.data`/`gamedata.data` grid `{grid.Width}x{grid.Height}`, {grid.Data.Length:N0} B, {grid.DataChunks} chunk(s)");
		report.AppendLine($"- meaning: {meaning}");
		report.AppendLine($"- GPU: {DescribeResource(texture)}");
		report.AppendLine($"- CPU samples (first/middle/last): {GridSample(grid, 0, 0)} | {GridSample(grid, grid.Width / 2, grid.Height / 2)} | {GridSample(grid, grid.Width - 1, grid.Height - 1)}");
		report.AppendLine();
	}

	private static string GridSample(WaterGrid grid, int x, int y)
	{
		if (grid.Width <= 0 || grid.Height <= 0)
		{
			return "n/a";
		}
		int i = (Math.Clamp(y, 0, grid.Height - 1) * grid.Width + Math.Clamp(x, 0, grid.Width - 1)) * 4;
		if (i + 3 >= grid.Data.Length)
		{
			return "n/a";
		}
		return $"({grid.Data[i]}, {grid.Data[i + 1]}, {grid.Data[i + 2]}, {grid.Data[i + 3]})";
	}

	private static string DescribeResource(ID3D12Resource? resource)
	{
		if (resource == null)
		{
			return "**NULL**";
		}
		ResourceDescription description = resource.Description;
		return $"`{resource.Name ?? "(unnamed)"}` {description.Width}x{description.Height}x{description.DepthOrArraySize} {description.Format} {description.MipLevels} mip(s), {description.Dimension}";
	}

	private static string DescribeDds(byte[]? bytes)
	{
		if (bytes == null)
		{
			return "NOT FOUND";
		}
		if (!RawDds.TryParse(bytes, out RawDds? raw) || raw == null)
		{
			return $"{bytes.Length:N0} B (not a DDS)";
		}
		return $"{raw.Width}x{raw.Height}x{raw.Depth} {raw.Format} {raw.Levels} mip(s)";
	}

	private static string Show(float? value) => value?.ToString("0.######", CultureInfo.InvariantCulture) ?? "NOT FOUND";

	private static string Number(float value) => value.ToString("0.######", CultureInfo.InvariantCulture);

	private static string Vec(Vector2 value) => $"({Number(value.X)}, {Number(value.Y)})";

	private static string Vec(Vector3 value) => $"({Number(value.X)}, {Number(value.Y)}, {Number(value.Z)})";


}



