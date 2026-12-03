using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine-ocean half of <c>--water-debug</c>: everything a failure in the shipped water path needs
/// to be traced without guessing, for every stage of the chain the viewer now runs.
///
/// <para>
/// The report answers four questions per input: was it read from a shipped file (and which one), was it
/// produced at run time (and by which pass), is it a labelled neutral, or is there no producer at all
/// (with the reason)? It also lists the constants the surface consumes with the value written this
/// frame, the passes that were created (with the <c>.fxo</c> variant and its defines), and the dispatch
/// counts, so a chain that silently did not run is visible in one place.
/// </para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>Set by each create from the shipped <c>.fxo</c> it selected; null when the pass was not created.</summary>
	internal string? EngineOceanSurfaceVariant { get; set; }
	internal string? EngineOceanFftVariant { get; set; }
	internal string? EngineOceanGradientsVariant { get; set; }
	internal string? EngineOceanSurfVariant { get; set; }
	internal string? EngineOceanMipVariant { get; set; }

	/// <summary>Input name -> what the descriptor write resolved it to (recorded while the tables are written).</summary>
	internal Dictionary<string, string> EngineOceanBindings { get; } = new(StringComparer.Ordinal);

	/// <summary>Constant name -> the value written this frame (recorded by the constant writers).</summary>
	internal Dictionary<string, string> EngineOceanConstants { get; } = new(StringComparer.Ordinal);

	/// <summary>Free-form notes from the create paths (variant defines, root signature shape, failures).</summary>
	internal List<string> EngineOceanNotes { get; } = [];

	internal void NoteEngineOcean(string note) => EngineOceanNotes.Add(note);

	internal string DescribeEngineOceanBinding(string? name, string kind)
	{
		if (string.IsNullOrEmpty(name))
		{
			return $"**MISSING** the {kind} register's RDEF name did not resolve";
		}
		if (EngineOceanBindings.TryGetValue(name, out string? resolved))
		{
			return resolved;
		}
		// State-based description, so the report is right even before a table has been written.
		string At(ID3D12Resource? resource, string what) => resource == null ? $"**MISSING** {what}" : $"**RUNTIME** {what} - {DescribeResource(resource)}";
		string Slot(int slot, string what) => _water == null ? $"**MISSING** {what}: no water pass this session" : $"**FILE/RUNTIME** {what} (water pass slot {slot})";
		return name switch
		{
			"cLargeWaveDisplacementMap" => At(_oceanFftReady ? _oceanDisplacement : null, "the FFT chain's wrap-up output (OceanFFTWrapUp)"),
			"cLargeWaveGradientMap" => At(_oceanFftReady ? _oceanLargeGradient : null, "OceanGradients2 output"),
			"cSmallWaveGradientMap" => At(_oceanGradientsReady ? _oceanSmallGradient : null, "OceanGradients output from the two small-wave volumes"),
			"cSmallWaveDisplacementMapXZ" => Slot(WaterPass.WaveXZSrvSlot, "shipped waves_small_xz BC6H volume"),
			"cSmallWaveDisplacementMapY" => Slot(WaterPass.WaveYSrvSlot, "shipped waves_small_y BC6H volume"),
			"cWaterInfoMap" => Slot(WaterPass.InfoSrvSlot, "this island's WaterInfos block"),
			"cWaterFlowMap" => Slot(WaterPass.FlowSrvSlot, "this island's WaterFlow block"),
			"cWaterFoamMap" => Slot(WaterPass.FoamSrvSlot, "shipped foam01 texture"),
			"cNoiseTex3D" => Slot(WaterPass.NoiseSrvSlot, "shipped 3D noise volume"),
			"cPerlinNoiseTex" => At(_oceanPerlin, $"**FILE** {EngineWaterTextures.PerlinNoise.Path}"),
			"cColorBufferCopy" => Slot(WaterPass.SceneColourSrvSlot, "this frame's opaque colour copy"),
			"cDepthBufferCopy" => "**RUNTIME** this frame's depth copy (MSAA: the single-sample copy)",
			"cReflectionColorMap" => Slot(WaterPass.ReflectionColorSrvSlot, "the reflection pass' colour target"),
			"cReflectionDepthMap" => Slot(WaterPass.ReflectionDepthSrvSlot, "the reflection pass' depth target"),
			"cSkyRenderTarget" => At(_skyCube, "the shipped sky cube"),
			"cSkyBoxNight" => At(_skyPass?.NightSkyBoxTexture, "the ambient preset's night cube"),
			"cCloudBoxDense" => "<CloudBoxDensePath> is empty in every shipped ambient document, so no cube exists to bind and the dense-cloud weight is 0 while cSkyCloudDensity <= 0.5 - a data-driven neutral, not a missing producer",
			"cCloudBoxSparse" => At(_skyPass?.CloudBoxSparseTexture, "the sky pass' sparse cloud cube"),
			"cPropBlurredVisibilityTex" => At(_propVisibilityTexture, "the empty PropVisibilityGrid upload"),
			"cPhysicalWavesMap0" => At(_oceanSurfReady ? (FrameCount > 0 ? _oceanSurfState1 : null) : null, "csPhysicalWaves state map (ping-pong parity of this frame slot)"),
			"cPhysicalWavesMap1" => At(_oceanSurfReady ? _oceanSurfNormal1 : null, "csPhysicalWaves normal/choppy map"),
			"cUnderwaterHeightMap" => "**MISSING** NOT traced: cUnderwaterHeightMap is the underwater_builder output. Ghidra (Anno1800.exe): its bind function 0x141def130 is slot 1 of the vtable at 0x1451fa278, which the pass factory 0x141c3dd70 stores in its case 33 (0x141c3e5cc) and the destructor 0x141ded6e0 restores; the factory is reached only through pointers (0x141d1d416 / 0x141d37db7, type from a register), so whether pass type 33 is ever requested is not traced. No viewer producer: the map is a labelled neutral and the underwater depth correction is absent",
			"cUndiscoveredMask" => "**MISSING** no producer in the archive (gameplay discovery state, not a shipped texture)",
			"cTerrainHeightTex" => "**RUNTIME** the shared global table's terrain height texture",
			"cShadowMap" => "**RUNTIME** the shadow pass' depth map (global table)",
			"cNoiseTex2" => _noiseTex2 != null ? "**FILE** data/graphics/effects/noise/noise01.png (resolved slice, water slot 174)" : "**PLACEHOLDER** noise01 did not resolve (NF-WATER-NOISE2)",
			_ => $"**MISSING** nothing in this build produced it (no descriptor was written for the {kind} register)",
		};
	}

	/// <summary>The engine-ocean sections appended to the <c>--water-debug</c> report.</summary>
	internal void AppendEngineOceanDebug(StringBuilder report)
	{
		report.AppendLine("## 9. Engine ocean pass (the shipped water_ocean.fx chain)");
		report.AppendLine();
		report.AppendLine("The sea is the engine's own pass: the shipped `WaterFFT_TriList` technique over the");
		report.AppendLine("`(cells+1)^2` grid, with the FFT chain, the physical-wave simulation and the gradient mip");
		report.AppendLine("chain from the same archive. This section is the troubleshooting view of it.");
		report.AppendLine();

		report.AppendLine("### 9.1 Passes");
		report.AppendLine();
		report.AppendLine("| pass | created | shipped file | technique |");
		report.AppendLine("|---|---|---|---|");
		report.AppendLine($"| ocean surface | {(_oceanPass != null ? "yes" : "**NO**")} | `{EngineOceanSurfaceVariant ?? (string.IsNullOrEmpty(_oceanPass?.Technique.Name) ? "NOT CREATED" : _oceanPass?.Technique.Name)}` | {_oceanPass?.Technique.Name ?? "-"} |");
		report.AppendLine($"| FFT init/spectrum/radix/wrap-up | {(_oceanFftReady ? "yes" : "**NO**")} | `{EngineOceanFftVariant ?? "NOT CREATED"}` | 6 techniques |");
		report.AppendLine($"| OceanGradients (small-wave normals) | {(_oceanGradientsReady ? "yes" : "**NO**")} | `{EngineOceanGradientsVariant ?? "NOT CREATED"}` | OceanGradients |");
		report.AppendLine($"| csPhysicalWaves (surf) | {(_oceanSurfReady ? "yes" : "**NO**")} | `{EngineOceanSurfVariant ?? "NOT CREATED"}` | tPhysicalWavesSimulation |");
		report.AppendLine($"| generate_mips (gradient LOD chain) | {(_oceanMipsReady ? "yes" : "**NO**")} | `{EngineOceanMipVariant ?? "NOT CREATED"}` | GenerateMipsTex2D |");
		report.AppendLine();
		report.AppendLine($"Camera eye `{Vec(_camera.Position)}` target `{Vec(_camera.Target)}`; surf window origin `{Vec(OceanSurfWindowOrigin())}` (256 m); FFT dispatches so far `{_oceanFftDispatches}`; surf dispatched `{_oceanSurfReported}`; mips dispatched `{_oceanMipsReported}`.");
		report.AppendLine();

		report.AppendLine("### 9.2 Inputs, by the name the shader reflects");
		report.AppendLine();
		report.AppendLine("| input | what the viewer bound |");
		report.AppendLine("|---|---|");
		string[] known =
		[
			"cLargeWaveDisplacementMap", "cLargeWaveGradientMap", "cSmallWaveGradientMap",
			"cSmallWaveDisplacementMapXZ", "cSmallWaveDisplacementMapY",
			"cWaterInfoMap", "cWaterFlowMap", "cWaterFoamMap", "cNoiseTex3D", "cPerlinNoiseTex",
			"cColorBufferCopy", "cDepthBufferCopy", "cReflectionColorMap", "cReflectionDepthMap",
			"cSkyRenderTarget", "cSkyBoxNight", "cCloudBoxDense", "cCloudBoxSparse",
			"cPropBlurredVisibilityTex", "cPhysicalWavesMap0", "cPhysicalWavesMap1",
			"cUnderwaterHeightMap", "cUndiscoveredMask", "cTerrainHeightTex", "cShadowMap", "cNoiseTex2",
		];
		foreach (string name in known)
		{
			report.AppendLine($"| `{name}` | {DescribeEngineOceanBinding(name, "SRV")} |");
		}
		foreach (KeyValuePair<string, string> pair in EngineOceanBindings.Where(pair => !known.Contains(pair.Key)))
		{
			report.AppendLine($"| `{pair.Key}` | {pair.Value} |");
		}
		report.AppendLine();

		report.AppendLine("### 9.3 Constants written this frame");
		report.AppendLine();
		report.AppendLine("| constant | value |");
		report.AppendLine("|---|---|");
		foreach (KeyValuePair<string, string> pair in EngineOceanConstants.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			report.AppendLine($"| `{pair.Key}` | {pair.Value} |");
		}
		report.AppendLine();

		report.AppendLine("### 9.4 Creation notes");
		report.AppendLine();
		if (EngineOceanNotes.Count == 0)
		{
			report.AppendLine("- (none: no create path recorded a note, which means the ocean was not created at all)");
		}
		foreach (string note in EngineOceanNotes)
		{
			report.AppendLine($"- {note}");
		}
		report.AppendLine();

		report.AppendLine("### 9.5 If something is wrong, look here first");
		report.AppendLine();
		report.AppendLine("- A **MISSING** row in 9.2 with `no descriptor was written` means the pass that owns it is not created: check its row in 9.1 and the matching `-creation` note in 9.4 (the `NOT FOUND` code names the exact stage).");
		report.AppendLine("- A MISSING `cLargeWave*` row means the FFT chain did not build: the `NF-OCEAN-FFT` lines in the run log carry the failing technique or PSO and the reason.");
		report.AppendLine("- A MISSING `cPhysicalWaves*` row means the surf pass did not build: the `NF-OCEAN-SURF` lines name the variant, the root signature or the missing input.");
		report.AppendLine("- A MISSING `cSmallWaveGradientMap` row means the OceanGradients pass did not build, which needs the two 512x512x48 wave volumes (section 3 of this report).");
		report.AppendLine("- A neutral that should be real is a chain that ran but produced nothing: `ISLAND_SHIPPED_DIAG=oceanfft` reads the three 512x512 maps back and prints min/max/mean/non-zero/NaN per channel.");
		report.AppendLine("- A wrong image with every row present is a constant problem: 9.3 prints what the surface received this frame; compare `cbOceanFFT.cWaveTime`, `cUVBase`, `cPerlinMovement` and the surf window against this island's ambient document (section 1).");
	}
}
