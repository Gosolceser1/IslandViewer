using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

public sealed partial class Dx12Viewer
{
	/// <summary>
	/// Builds the water surface pass: the sea quad, its PSO and the shipped inputs it samples.
	/// <c>--no-water</c> (or an ambient document with no <c>&lt;WaterColorDeep&gt;</c>) leaves the
	/// pass out and says so; the rest of the frame is unchanged.
	/// </summary>
	private void CreateWater(TerrainMesh terrain, WaterPlane? water, Func<string, byte[]?>? textureReader)
	{
		if (water == null)
		{
			Console.WriteLine("RenderOmission  water surface: --no-water (or no ambient <Water><WaterColorDeep>), so no water pass runs and the sea is absent from the frame");
			return;
		}
		_water = new WaterPass(_device, _renderPath) { Stencil = WaterStencil.For(_renderPath.Game) };
		_water.Load(water);
		_water.SetIslandFootprint(terrain);
		// t47 sits inside the pass's single 19-descriptor table but no register reads it, so it is
		// written once here with a NULL SRV: the table cannot be bound while any descriptor in it is
		// uninitialised, on either the water draw or the surf step's compute list (d3d12:646).
		_water.WriteSpareSrv(_srvHeap);
		string step = "compile";
		try
		{
			// The planar reflection targets and their two descriptors (t9/t10) are created at the end
			// of this method, after every other water input has claimed its descriptor slot, so nothing
			// created later can overwrite them; --no-water never gets here because the map has no
			// consumer without the sea.
			(byte[] vertexShader, byte[] pixelShader) = WaterPass.Compile(_msaaSamples);
			step = "pso";
			_water.Pipeline = _device.CreateGraphicsPipelineState(_water.PipelineDescription(vertexShader, pixelShader, _msaaSamples));
			step = "river-pso";
			(byte[] riverVertex, byte[] riverPixel) = WaterPass.CompileRiver(_msaaSamples);
			_water.RiverPipeline = _device.CreateGraphicsPipelineState(_water.RiverPipelineDescription(riverVertex, riverPixel, _msaaSamples));
			// The river technique's pass 0 (water_inland_water.fx:1424-1442): clear the ocean's depth
			// where the water stencil bit is set, then draw the ribbon (pass 1, the PSO above).
			(byte[] clearVertex, byte[] clearPixel) = WaterPass.CompileRiverClearDepth(_msaaSamples);
			_water.RiverClearDepthPipeline = _device.CreateGraphicsPipelineState(_water.RiverClearDepthPipelineDescription(clearVertex, clearPixel, _msaaSamples));
			// River ribbons: the mesh rule recovered from the GPU capture (two vertices per knot at
			// p +- w/2 * perpendicular, colour = the object's WaterColor / 255).
			step = "rivers";
			RiverMesh rivers = RiverMesh.Build(terrain.WaterSplines, _renderPath.Game);
			_water.LoadRivers(rivers);
			// Each lake's stored surface against the island's own ground (its height pages), sampled inside the polygon
			// on a 0.25 WS grid (the pages hold 32 texels per WS at level 0): where the ground is above the lake, the depth
			// test hides it - in the game as here. Printed for every island with a lake, rivers or not.
			if (terrain.HeightPages is { } lakePages
				&& rivers.LakeSurfaceReport((float x, float z, out float height) => lakePages.TryHeight(x, z, out height), "height pages", 0.25f) is { } lakeSurface)
			{
				foreach (string line in lakeSurface.Split('\n', StringSplitOptions.RemoveEmptyEntries))
				{
					Console.WriteLine(line.TrimEnd());
				}
			}
			if (rivers.Rivers > 0 || rivers.Lakes > 0)
			{
				Console.WriteLine($"water    inland ribbons: {rivers.Rivers} river(s), {rivers.Lakes} lake(s), {rivers.Vertices.Length:N0} vertex, {rivers.Indices.Length / 3:N0} triangle(s) (river: two vertices per ribbon point at p +- w/2 * perpendicular, {rivers.Segments:N0} flattened sub-segment(s) from the shipped BezierCurve; lake: one vertex per stored path point, ear-clipped in XZ, height = stored y; colour = the object's WaterColor / 255)");
			}
			// The exact accounting, one line per kind: declared = built + reported on every island, and
			// every reported spline has already printed its own reason and locator above. The gate
			// parses these two lines over the whole population.
			ReportInlandBalance("rivers", rivers.RiversDeclared, rivers.Rivers, rivers.Skips, "River");
			ReportInlandBalance("lakes", rivers.LakesDeclared, rivers.Lakes, rivers.Skips, "Lake");
			if (rivers.Segments > 0)
			{
				Log.Omission("RO-WATER", "water.river.spline.points",
					$"the {rivers.Segments:N0} ribbon sub-segment(s) are the shipped cubic flattened by the engine's own tessellator rule (0x141fb71d0: |1-cos| < SegmentThreshold 0.001 and every arm > SegmentMinimum 0.1, both the shipped BezierCurve defaults, docs/anno1800/BEZIERPATH.md §4) — INFERRED: the leaf endpoints only, not the control points 0x141fb71d0 also appends, and the width at a point inside a knot interval is the two knots' widths interpolated along the curve parameter (the engine ships one width per knot and draws no intermediate point)");
			}
			if (rivers.MissingTangent > 0)
			{
				Log.NotFound("NF-WATER-RIVER", "water.river.tangent",
					$"{rivers.MissingTangent} knot interval(s) ship no <i>/<o> handle, so that end of the cubic uses a zero handle (the chord) instead of the tangent the engine's update 0x141fb5e80 would recompute: TangentScale is not read from the document, so the recomputed handle is not reproduced");
			}
			if (rivers.Lakes > 0)
			{
				// The lake rule is settled, so this is a fact line: the old RO-WATER water.lake.rule
				// said "filled from its centroid, INFERRED" and is retired with the geometry.
				Console.WriteLine($"water    lake surface(s): {rivers.Lakes} lake(s) are the stored Lake path ear-clipped in XZ - one vertex per path point at its own y, n-2 triangles (CONFIRMED: 14 lakes, 9 islands, 2 frames byte-exact against the 1800 inland_mesh::lake_mesh generator FUN_141e3f440, Claude session 2026-11-15; the engine's fixed N/T/B bytes and zero uv/flow/flags have no counterpart in this vertex, and cIWHeightOffset = 0 so the height is the stored y)");
			}
			if (rivers.LakeFallbacks > 0)
			{
				Log.Omission("RO-WATER", "water.lake.ear", $"{rivers.LakeFallbacks} lake(s) had no valid ear (self-intersecting or numerically degenerate polygon), so the triangulation clipped the most convex vertex instead; the surface still has n-2 triangles, but that index order is not the engine's");
			}
			if (rivers.DefaultedWaterColor > 0)
			{
				// The engine's own serializer default, not a viewer value: CPropertyRiver FUN_140da6080
				// and CPropertyLake FUN_14105e000 default WaterColor to 0xff0a5596 before the document
				// is written, so an object that omits the field is that colour (trunk
				// docs/anno1800/WATER.md §"serializers"; the same serializer defaults RenderFlags to 3
				// and a river's Turbidity to 1.0, both already used here).
				Log.Defaulted("DEF-WATER-COLOUR", "water.river.colour.default",
					$"{rivers.DefaultedWaterColor} river/lake spline(s) ship no <WaterColor>, so they are drawn with the 1800 property serializers' own default 0xff0a5596 = RGB 10, 85, 150 (CPropertyRiver FUN_140da6080 / CPropertyLake FUN_14105e000); 4 of the 6 shipped 1800 lakes declare none and were previously left undrawn",
					rivers.DefaultedWaterColor);
			}
			if (rivers.SkippedNoColour > 0)
			{
				Log.NotFound("NF-WATER-RIVER", "water.river.colour", $"{rivers.SkippedNoColour} 117 river/lake spline(s) carry no <ColorDeep>/<ColorShallow> (Anno 117 has no <WaterColor> field at all), or carry only <ScatterColor>: the 117 colour path (cIWScatterColor + cIWColorDeep/cIWColorShallow, water_inland_water.fx:1168/956-963) is not implemented, so they are not drawn");
			}
			if (rivers.SkippedNoWidth > 0 || rivers.Skipped > 0)
			{
				Log.Omission("RO-WATER", "water.river.geometry", $"{rivers.Skipped + rivers.SkippedNoWidth} river/lake spline(s) have fewer than two knots with a width, so no ribbon can be built");
			}
			if (rivers.MissingTurbidity > 0)
			{
				Log.Info("water.river.turbidity", $"water    {rivers.MissingTurbidity} river/lake spline(s) store no <Turbidity>: the serializer omits it when it equals the default 1.0 (FUN_140da6080 compares |Turbidity| at +0x20 against 0x3f800000 and skips the write), so cInlandWaterTurbidity = {RiverMesh.DefaultTurbidity:0.###} is the shipped value");
			}
			step = "wave-fallback";
			_waveFallback = PlaceholderVolume("water-wave-volume", "no shipped wave volume uploaded; one zero BC6H block", new byte[16], Format.BC6H_Sf16, 4, 4, 1);
			_water.WriteWaveSrvs(_srvHeap, _waveFallback, _waveFallback, Format.BC6H_Sf16);
			_water.SetWaveVolumes(null, null, 1f);
			step = "shadow";
			if (_shadowPass is { IsInitialized: true })
			{
				// t46 is its own R32_Float view of the same shadow map (no descriptor copy).
				WriteShadowMapSrv(WaterPass.ShadowSrvSlot, _shadowPass.Map!);
				Log.Omission("RO-WATER-SHADOW-TAPS", "water.shadow.taps",
					"water shadow: psShadow2Obj(8, 10) takes 10 taps at cShadowSampleOffsets (water_ocean.fx:432, functions_shadow.fxh:64); the offsets are runtime state in no shipped file (NOT FOUND), so one centre tap is taken");
			}
			else
			{
				// A 1x1 R32_Float depth of 1.0 keeps every pixel lit (psShadow2Obj returns 1), so the
				// descriptor is valid even when no shadow map exists.
				_shadowFallback = Placeholder2D("water-shadow-depth", "no shadow map; depth 1.0 = lit (psShadow2Obj)", [0, 0, 0x80, 0x3F], 1, 1, Format.R32_Float, false, 4, ResourceStates.AllShaderResource);
				_water.WriteShadowFallbackSrv(_srvHeap, _shadowFallback);
				Log.Omission("RO-WATER", "water.shadowmap", "no shadow map exists this frame, so the water samples a 1x1 depth of 1.0 and stays lit (psShadow2Obj returns 1)");
			}
			// The island's own grid is what the shipped cWaterInfoMap is (rd3d WaterInfos, one cell per
			// two world units, 0x141d19000); its absence is reported by UploadWaterInfos.
			step = "infos";
			UploadWaterInfos(terrain.WaterInfos);
			// The two shipped volumes are read from maindata through the session's own reader.
			step = "waves";
			UploadWaves(textureReader);
			step = "perlin";
			UploadPerlin(textureReader);
			step = "fft";
			CreateOceanFft(water, _waveVolumeXZ, _waveVolumeY);
			step = "foam";
			UploadFoamAndFlow(terrain.WaterFlow, textureReader);
			step = "surf";
			CreatePhysicalWaves(textureReader);
			// The engine's water texture list (EngineWaterTextures): every one no viewer pass binds is reported.
			EngineWaterTextures.ReportUnbound(textureReader);
			// cColorBufferCopy (t57) is filled per frame; a 1x1 black keeps the descriptor valid before
			// the first frame and whenever the copy target could not be created.
			step = "scene-colour";
			_sceneColourFallback = Placeholder2D("cColorBufferCopy", "scene colour copy not created or not yet filled; refraction reads black", new byte[8], 1, 1, Format.R16G16B16A16_Float, false, 8, ResourceStates.AllShaderResource);
			_water.WriteSceneColourSrv(_srvHeap, _sceneColourFallback);
			// The river flow map samples the coarse height that the surf step created above.
			step = "river-flow";
			UploadRiverFlow(terrain, rivers);
			step = "reflection";
			CreateReflectionTargets();
		}
		catch (Exception ex)
		{
			// With --debug-device the validation layer's message names the exact creation call and the
			// invalid field; without this drain the queue is only read on a frame, and a creation
			// failure has no frame to read it on.
			DrainValidation();
			throw new InvalidOperationException($"CreateWater step '{step}' failed: {ex.Message}", ex);
		}
		Console.WriteLine("water    pass: dual-source blend (added + scene * weight, water_ocean.fx:689), scene depth t7 = cDepthBufferCopy (a copy of the opaque depth, docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) 5.5.1 pass 1), cWaterInfoMap t40, cSmallWaveDisplacementMapXZ/_Y t41/t42, cWaveTime = 0.1 * scene seconds (0x141daa5b0)");
		Console.WriteLine($"water    stencil ({_renderPath.Game}): the ocean writes WATER_STENCIL_REF (bit {_water.Stencil.WaterRef}, write mask {_water.Stencil.WaterRef}) with the shipped cut-out test (StencilFunc {_water.Stencil.OceanFunc}, StencilMask {_water.Stencil.OceanCutoutRef}, StencilRef {_water.Stencil.OceanRef}, fail/zfail KEEP, pass REPLACE) and the inland water writes the same bit (ref {_water.Stencil.SurfaceRef}, func {_water.Stencil.SurfaceFunc}, read mask {_water.Stencil.SurfaceReadMask}, depth {_water.Stencil.SurfaceDepthFunc}), after its cut-out pass (EQUAL ref/mask {_water.Stencil.WaterRef}, ZFunc ALWAYS, ZWrite); the frame DSV is bound for both draws and the decal phase tests the water bit (EQUAL ref/mask {_water.Stencil.WaterRef})");
	}

	/// <summary>
	/// Uploads <c>water_small_xz.dds</c> / <c>waves_small_y.dds</c> (512x512x48 R8, one time slice per
	/// Z coordinate) and binds them at t41/t42. Both must resolve; a miss keeps the 1x1 fallback and
	/// prints the omission.
	/// </summary>
	private void UploadWaves(Func<string, byte[]?>? textureReader)
	{
		// The session's own engine names (EngineWaterTextures keeps 1800's; the profile row is the game's):
		// Anno 117 names only waves_small_y.dds, so its XZ row is null and the pair cannot run. The 117
		// engine's own ocean samples cPhysicalWavesMap from water_physical_waves.fx, which this pass does
		// not replace; the pair below is the 1800 expression's input, so a missing half stays flat and
		// printed rather than being fed a placeholder the 117 shader never had.
		string? pathXZ = _engineTextures.WaveSmallXZ;
		string? pathY = _engineTextures.WaveSmallY;
		if (pathXZ == null || pathY == null)
		{
			Log.NotFound("NF-WATER-WAVES", "water.waves",
				pathXZ == null
					? $"this game's engine names no waves_small_xz texture (Anno 117 ships only waves_small_y.dds, UTF-16 0x145597ca0), so cSmallWaveDisplacementMapXZ is a 1x1x1 volume and the 1800 expression's small-wave pair is off"
					: $"this game's engine names no waves_small_y texture, so cSmallWaveDisplacementMapY is a 1x1x1 volume and the sea is flat");
			_waveVolumeXZ?.Dispose();
			_waveVolumeY?.Dispose();
			_waveVolumeXZ = null;
			_waveVolumeY = null;
			return;
		}
		ID3D12Resource? xz = UploadWaveVolume(textureReader, pathXZ, out int width);
		ID3D12Resource? y = UploadWaveVolume(textureReader, pathY, out _);
		if (xz == null || y == null)
		{
			Log.Omission("RO-WATER", "water.waves",
				$"{pathXZ} / {pathY} did not resolve, so cSmallWaveDisplacementMapXZ/_Y are 1x1x1 volumes and the sea has no wave displacement or wave normal (water_ocean.fx:870-877)");
			xz?.Dispose();
			y?.Dispose();
			return;
		}
		_waveVolumeXZ?.Dispose();
		_waveVolumeY?.Dispose();
		_waveVolumeXZ = xz;
		_waveVolumeY = y;
		_water?.WriteWaveSrvs(_srvHeap, xz, y, Format.BC6H_Sf16);
		_water?.SetWaveVolumes(xz, y, 1f / width);
	}

	private ID3D12Resource? UploadWaveVolume(Func<string, byte[]?>? read, string path, out int width)
	{
		width = 0;
		byte[]? bytes = read?.Invoke(path);
		if (bytes == null)
		{
			Log.NotFound("NF-WATER-WAVES", "water.waves", $"{path}; cSmallWaveDisplacementMap is a 1x1x1 volume and the sea is flat");
			return null;
		}
		RawDds.TryParse(bytes, out RawDds? raw);
		bool block = raw != null && raw.Format is Format.BC6H_Sf16 or Format.BC6H_Uf16;
		if (raw == null || !block || raw.Depth <= 1 || raw.Levels != 1)
		{
			Log.NotFound("NF-WATER-WAVES", "water.waves", $"{path} is not a single-mip BC6H volume (RawDds: {raw?.Format}, depth {raw?.Depth}, mips {raw?.Levels})");
			return null;
		}
		width = raw.Width;
		ID3D12Resource volume = UploadWaveVolume(bytes[raw.Offsets[0]..], raw.Format, raw.Width, raw.Height, raw.Depth);
		Console.WriteLine($"water    cSmallWaveDisplacementMap <- {path}  {raw.Width}x{raw.Height}x{raw.Depth} {raw.Format}  {bytes.Length:N0} B  (water_ocean.fx:870-877)");
		return volume;
	}

	/// <summary>
	/// Creates a single-mip volume from packed rows and records its copy on the init load list. A 3D
	/// footprint stores every slice contiguously, so slice <c>z</c> row <c>y</c> starts at
	/// <c>(z * height + y) * bytesPerRow</c>.
	/// </summary>
	private ID3D12Resource UploadWaveVolume(byte[] data, Format format, int width, int height, int depth)
	{
		ResourceDescription description = ResourceDescription.Texture3D(format, (uint)width, (uint)height, (ushort)depth, (ushort)1, 0);
		ID3D12Resource volume = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rowCounts = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rowCounts, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		bool compressed = format is Format.BC6H_Sf16 or Format.BC6H_Uf16 or Format.BC3_UNorm;
		int bytesPerRow = compressed ? Math.Max(1, (width + 3) / 4) * 16 : width * (format == Format.R8G8B8A8_UNorm ? 4 : 1);
		int rows = compressed ? Math.Max(1, (height + 3) / 4) : height;
		uint rowPitch = footprints[0].Footprint.RowPitch;
		int destination = (int)footprints[0].Offset;
		for (int z = 0; z < depth; z++)
		{
			for (int y = 0; y < rows; y++)
			{
				int source = (z * rows + y) * bytesPerRow;
				if (source + bytesPerRow > data.Length)
				{
					continue;
				}
				data.AsSpan(source, bytesPerRow).CopyTo(mapped.Slice(destination + (z * rows + y) * (int)rowPitch, bytesPerRow));
			}
		}
		upload.Unmap(0);
		SubmitCopy(list =>
		{
			list.CopyTextureRegion(new TextureCopyLocation(volume), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]));
			list.ResourceBarrierTransition(volume, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		});
		return volume;
	}

	/// <summary>
	/// Binds <c>cWaterFoamMap</c> (t43), <c>cWaterFlowMap</c> (t44) and <c>cNoiseTex3D</c> (t45).
	/// Missing inputs keep a 1x1 fallback so the descriptors are valid, and the omission says which
	/// foam term is lost.
	/// </summary>
	private void UploadFoamAndFlow(WaterGrid? flow, Func<string, byte[]?>? textureReader)
	{
		// Foam: the engine opens foam01.psd (0x141ec35b9) for cWaterFoamMap; it resolves to the shipped
		// foam01_0.dds by the engine's name rule (water_ocean.fx:596-660), BC3 with 5 mips.
		// Anno 117 ships its own cWaterFoamMap input too (engine/water/foam01_0.dds, 2048^2 BC7, 12 mips,
		// UTF-16 0x14559cfe0), but its ocean shader samples it with the 117 UV convention: binding it to
		// the 1800 expression tiled its atlas across the sea (measured 2026-11-29, 960x540 frame). The
		// 117 foam belongs to the 117 ocean pass, not to this one, so this path keeps the 1800 name and
		// the 117 input stays unbound until that pass exists (docs/anno117/ANNO117-11-PATHS.md).
		ID3D12Resource? foam = null;
		byte[]? foamBytes = EngineWaterTextures.Read(textureReader, EngineWaterTextures.Foam, out string foamPath);
		if (foamBytes != null && RawDds.TryParse(foamBytes, out RawDds? foamDds) && foamDds != null && foamDds.Format is Format.BC3_UNorm or Format.BC7_UNorm && foamDds.Depth == 1)
		{
			foam = Upload2D(foamBytes, foamDds.Width, foamDds.Height, foamDds.Levels, foamDds.Format, foamDds.Offsets[0], true, 16, ResourceStates.AllShaderResource);
			Console.WriteLine($"water    cWaterFoamMap <- {foamPath}  {foamDds.Width}x{foamDds.Height} {foamDds.Format}  {foamDds.Levels} mip(s)  (water_ocean.fx:596-660)");
		}
		else
		{
			Log.Omission("RO-WATER", "water.foam", $"{foamPath} did not resolve; cWaterFoamMap is a 1x1 fallback and no painted foam is drawn (water_ocean.fx:596-660)");
			foam = Placeholder2D("cWaterFoamMap", "foam01 did not resolve; one zero BC7 block", new byte[16], 4, 4, Format.BC7_UNorm, true, 16, ResourceStates.AllShaderResource);
		}

		// Noise: data/graphics/effects/noise/noise_3d.dds, the 64^3 R8 volume the foam bubbles and the
		// normal turbulence read (:272, :650). Level 0 only (the shader samples LOD 0).
		ID3D12Resource? noise = null;
		// Anno 1800 opens noise_3d.dds at 0x141e66807 (EngineWaterTextures.Noise3D). Anno 117 names
		// data/base/graphics/engine/noise/noise_3d.dds (UTF-16 0x145595e30), which its profile carries.
		byte[]? noiseBytes = EngineWaterTextures.ReadForGame(textureReader, EngineWaterTextures.Noise3D, _engineTextures.Noise3D, out string noisePath);
		if (noiseBytes != null && RawDds.TryParse(noiseBytes, out RawDds? noiseDds) && noiseDds != null && noiseDds.Format == Format.R8_UNorm && noiseDds.Depth > 1)
		{
			noise = UploadWaveVolume(noiseBytes[noiseDds.Offsets[0]..], noiseDds.Format, noiseDds.Width, noiseDds.Height, noiseDds.Depth);
			Console.WriteLine($"water    cNoiseTex3D <- {noisePath}  {noiseDds.Width}x{noiseDds.Height}x{noiseDds.Depth} {noiseDds.Format}  level 0 of {noiseDds.Levels}  (:272, :650)");
		}
		else
		{
			Log.Omission("RO-WATER", "water.noise3d", "noise_3d.dds did not resolve; cNoiseTex3D is a 1x1x1 volume and the foam bubbles are constant (:272, :650)");
			noise = PlaceholderVolume("cNoiseTex3D", "noise_3d.dds did not resolve", [0], Format.R8_UNorm, 1, 1, 1);
		}

		// Rain ripple bump: Anno 1800 opens data/graphics/effects/environment/rainsplash2_bump.dds
		// (EngineWaterTextures.RippleBump, 0x141ec377a) for cWaterRippleBumpMap; Anno 117 names
		// data/base/graphics/engine/environment/rainsplash2_bump.dds (UTF-16 0x14559d05c), shipped as a
		// 256x256x16 BC3 volume. The profile row is read directly for 117.
		ID3D12Resource? ripple = null;
		byte[]? rippleBytes = EngineWaterTextures.ReadForGame(textureReader, EngineWaterTextures.RippleBump, _engineTextures.RippleBump, out string ripplePath);
		if (rippleBytes != null && RawDds.TryParse(rippleBytes, out RawDds? rippleDds) && rippleDds != null
			&& rippleDds.Format == Format.BC3_UNorm && rippleDds.Depth > 1)
		{
			ripple = UploadWaveVolume(rippleBytes[rippleDds.Offsets[0]..], rippleDds.Format, rippleDds.Width, rippleDds.Height, rippleDds.Depth);
			Console.WriteLine($"water    cWaterRippleBumpMap <- {ripplePath}  {rippleDds.Width}x{rippleDds.Height}x{rippleDds.Depth} {rippleDds.Format}  (global t16; rain only)");
		}
		else
		{
			Log.Omission("RO-WATER", "water.ripple", $"{ripplePath} did not resolve as a BC3 volume; cWaterRippleBumpMap is a null view and rain ripples are absent (functions_water.fxh:250-275)");
		}

		// Flow: the island's WaterFlow grid, 4 bytes per cell (functions_water.fxh:56-63).
		ID3D12Resource? flowTexture;
		if (flow != null && flow.Width > 0 && flow.Height > 0 && flow.Data.Length >= flow.Cells * 4)
		{
			flowTexture = Upload2D(flow.Data, flow.Width, flow.Height, 1, Format.R8G8B8A8_UNorm, 0, false, 4, ResourceStates.AllShaderResource);
			Console.WriteLine($"water    cWaterFlowMap <- WaterFlow {flow.Width}x{flow.Height} RF_R8G8B8A8 (functions_water.fxh:56-63)");
			if (ViewerSwitches.WaterGridStats)
			{
				ReportGridChannels("WaterFlow", flow, "r flow dir x, g flow dir z, b distance from the coast, a unused");
			}
		}
		else
		{
			Log.NotFound("NF-WATER-FLOW", "water.flow", "WaterFlow is absent; the foam has no flow direction or coast distance (functions_water.fxh:56-63)");
			flowTexture = Placeholder2D("water-flow", "WaterFlow absent (NF-WATER-FLOW)", new byte[4], 1, 1, Format.R8G8B8A8_UNorm, false, 4, ResourceStates.AllShaderResource);
		}

		_waterFoamTexture?.Dispose();
		_waterFlowTexture?.Dispose();
		_noiseVolume?.Dispose();
		_rippleVolume?.Dispose();
		_waterFoamTexture = foam;
		_waterFlowTexture = flowTexture;
		_noiseVolume = noise;
		_rippleVolume = ripple;
		_water?.WriteFoamSrvs(_srvHeap, foam, Format.BC7_UNorm, flowTexture, noise);
	}

	private PhysicalWavesPass? _physicalWaves;
	private ID3D12Resource? _noise01Texture;

	/// <summary>The neutral 1x1 inputs/outputs the surf-off diagnostic writes at t52..t56.</summary>
	private ID3D12Resource? _surfNeutral8;

	private ID3D12Resource? _surfNeutral16;
	private ID3D12Resource? _surfNeutralHeight;

	/// <summary>
	/// Diagnostic (<c>ISLAND_NO_WATER_SURF=1</c>): skip the surf step, so the sea keeps the FFT waves
	/// without the breaking crests and the coastal foam - the A/B arm for a with/without frame diff.
	/// It is a diagnostic, not a rendering option, and it says so in the log.
	/// </summary>
	private static readonly bool SurfDisabled = ViewerSwitches.NoWaterSurf;

	/// <summary>
	/// Creates the surf step (<c>csPhysicalWaves</c>, water_physical_waves.fx) and binds the two inputs
	/// it needs that nothing else sampled yet: <c>cNoiseTex2</c> (noise01_0.dds, t52) and the coarse
	/// terrain height map (t53). Its three targets go to t54..t56.
	/// </summary>
	private void CreatePhysicalWaves(Func<string, byte[]?>? textureReader)
	{
		if (SurfDisabled)
		{
			Log.Omission("RO-WATER-SURF", "water.surf.diagnostic",
				"water surf: ISLAND_NO_WATER_SURF=1 (diagnostic) - csPhysicalWaves does not run, so the sea has the FFT waves but no breaking crests, no physical foam and no turbulence roughness; this is the A/B arm, not a rendering option");
			// The surface's table still spans t52..t56, and a descriptor that was never written is
			// undefined behaviour at the draw (d3d12:1023, "Static Descriptor SRV resource dimensions
			// (Invalid) differs from that expected by shader ... at register 54"): this arm writes the
			// neutral 1x1 each of those slots would otherwise hold.
			WriteSurfNeutrals();
			return;
		}
		// cNoiseTex2: data/graphics/effects/noise/noise01_0.dds in Anno 1800 (the same texture the
		// capture's 2D Texture 983 is byte-for-byte, AUDIT-PHYSICAL-WAVES); Anno 117's engine names
		// data/base/graphics/engine/noise/noise01.png, which the 117 archive ships as
		// engine/noise/noise01_0.dds - the profile's own row, read directly (no 1800 name rule).
		ID3D12Resource noise;
		Format noiseFormat = Format.R8G8B8A8_UNorm;
		byte[]? bytes = EngineWaterTextures.ReadForGame(textureReader, EngineWaterTextures.Noise01, _engineTextures.Noise2, out string noisePath);
		RawDds? raw = null;
		if (bytes != null)
		{
			RawDds.TryParse(bytes, out raw);
		}
		bool block = raw != null && raw.Format.ToString().StartsWith("BC", StringComparison.Ordinal);
		if (bytes != null && raw != null && raw.Depth == 1 && raw.Levels >= 1)
		{
			noiseFormat = raw.Format;
			noise = Upload2D(bytes, raw.Width, raw.Height, raw.Levels, raw.Format, raw.Offsets[0], block, block ? 16 : 4, ResourceStates.AllShaderResource);
			Console.WriteLine($"water    cNoiseTex2 <- {noisePath}  {raw.Width}x{raw.Height} {raw.Format}  {raw.Levels} mip(s)  (water_physical_waves.fx:156-163, water_ocean.fx:374-400)");
		}
		else
		{
			Log.Omission("RO-WATER-SURF", "water.surf.noise",
				$"{noisePath} did not resolve; cNoiseTex2 is a 1x1 neutral, so the surf foam noise, the coast/beach wave break-up and the fake-cloud reflection are constant");
			noise = Placeholder2D("cNoiseTex2", "surf noise did not resolve", new byte[4], 1, 1, Format.R8G8B8A8_UNorm, false, 4, ResourceStates.AllShaderResource);
		}

		EnsurePropHeightTexture();
		_noise01Texture?.Dispose();
		_noise01Texture = noise;
		_water?.WriteSurfInputSrvs(_srvHeap, noise, noiseFormat, _propHeightTexture!);
		// The same map is t53 for the water pass: vsWaterFFT samples it for the shallow-beach damping
		// (water_ocean.fx:154-157). The reciprocal is the prop path's own (2 texels per world unit /
		// the map's texel count), so both stages read the field at one coordinate, not two.
		_water?.SetTerrainHeight(new Vector2(_heightRecX, _heightRecZ), _propHeightTexture != null);

		_physicalWaves = new PhysicalWavesPass(_device, _msaaSamples, PhysicalWaveMap.For(_renderPath.Game));
		_water?.WritePhysicalWaveSrvs(_srvHeap, _physicalWaves.State0, _physicalWaves.State1, _physicalWaves.Normals);
		_water?.WritePhysicalWaveUavs(_srvHeap, _physicalWaves.State0, _physicalWaves.State1, _physicalWaves.Normals);
		Console.WriteLine($"water    surf: csPhysicalWaves {_physicalWaves.MapSize}x{_physicalWaves.MapSize} R16G16B16A16_FLOAT ({( _renderPath.Game == GameId.Anno117 ? "1440 map over 180 m" : "2048 map over 256 m")}), two ping-pong state maps + normals, Dispatch({_physicalWaves.MapSize / 8},{_physicalWaves.MapSize / 8},1) 8x8 threads, map origin follows the eye on the 0.125 m texel grid (water_physical_waves.fx:42-50)");
		Log.Omission("RO-WATER-SURF", "water.surf.placement",
			"water surf: map placement is the measured fit - the centre is 128 m ahead of the eye and the origin is snapped to the shipped 0.125 m texel (captured origins (1805.625, 2073.75) and (1803.875, 2099.875) are 125.7 m and 128.2 m ahead); the code that fills cSettings0 is not in the decompiled set");
		Log.Omission("RO-WATER-SURF", "water.surf.visibility",
			"water surf: cPropBlurredVisibilityTex is NOT FOUND (no writer exists in any capture), so waves spawn under coastal buildings and props");
	}

	/// <summary>
	/// Writes the neutral 1x1 the surf step's own inputs and outputs occupy (t52 <c>cNoiseTex2</c>,
	/// t53 the coarse height, t54..t56 the two state maps and the normals) when the step is off. The
	/// surface's table spans those registers regardless, and a descriptor that was never written is
	/// undefined behaviour at the draw (d3d12:1023, "Static Descriptor SRV resource dimensions
	/// (Invalid) differs from that expected by shader ... at register 54"). The terrain height stays the
	/// real map when the prop path built one: it is the same field the vertex stage damps the waves by.
	/// </summary>
	private void WriteSurfNeutrals()
	{
		if (_water == null)
		{
			return;
		}
		_surfNeutral8 ??= Placeholder2D("surf-neutral-rgba8", "surf input not produced", new byte[4], 1, 1, Format.R8G8B8A8_UNorm, false, 4, ResourceStates.AllShaderResource);
		_surfNeutralHeight ??= Placeholder2D("surf-neutral-height", "surf terrain height not produced", new byte[4], 1, 1, Format.R32_Float, false, 4, ResourceStates.AllShaderResource);
		_surfNeutral16 ??= Placeholder2D("surf-neutral-rgba16f", "surf state not produced", new byte[8], 1, 1, Format.R16G16B16A16_Float, false, 8, ResourceStates.AllShaderResource);
		EnsurePropHeightTexture();
		_water.WriteSurfInputSrvs(_srvHeap, _surfNeutral8, Format.R8G8B8A8_UNorm, _propHeightTexture ?? _surfNeutralHeight);
		_water.WritePhysicalWaveSrvs(_srvHeap, _surfNeutral16, _surfNeutral16, _surfNeutral16);
		Console.WriteLine("water    surf: ISLAND_NO_WATER_SURF=1 - t52..t56 are the neutral 1x1 (no cNoiseTex2, no state maps), so the surface's table is valid without the step");
	}

	/// <summary>
	/// Fills <c>cColorBufferCopy</c> with the opaque scene colour and binds it at t57. With MSAA the
	/// opaque phase drew into the multisampled target, so this is a resolve of it; without MSAA it is a
	/// resource copy of the scene target. The water cannot sample the target it renders into, which is
	/// why the engine ships its own "Copy Default" colour copy (INVENTORY-1800 pass 43).
	/// </summary>
	private void CopySceneColourForWater()
	{
		if (_sceneColorCopy == null || _water == null)
		{
			return;
		}
		if (_msaaColor != null)
		{
			_commandList.ResourceBarrierTransition(_msaaColor, ResourceStates.RenderTarget, ResourceStates.ResolveSource);
			_commandList.ResourceBarrierTransition(_sceneColorCopy, ResourceStates.PixelShaderResource, ResourceStates.ResolveDest);
			_commandList.ResolveSubresource(_sceneColorCopy, 0, _msaaColor, 0, Format.R16G16B16A16_Float);
			// NON_PIXEL|PIXEL, not PIXEL alone: the surface samples t57 from a table declared visible
			// to every stage, and a PIXEL_SHADER_RESOURCE-only resource in such a table is a debug-layer
			// error (d3d12:538). The water block puts it back to PIXEL after the draws (Frame.cs).
			_commandList.ResourceBarrierTransition(_sceneColorCopy, ResourceStates.ResolveDest, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource);
			_commandList.ResourceBarrierTransition(_msaaColor, ResourceStates.ResolveSource, ResourceStates.RenderTarget);
		}
		else
		{
			Transition(_sceneColor!, ref _sceneColorState, ResourceStates.CopySource);
			_commandList.ResourceBarrierTransition(_sceneColorCopy, ResourceStates.PixelShaderResource, ResourceStates.CopyDest);
			_commandList.CopyResource(_sceneColorCopy, _sceneColor!);
			_commandList.ResourceBarrierTransition(_sceneColorCopy, ResourceStates.CopyDest, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource);
			Transition(_sceneColor!, ref _sceneColorState, ResourceStates.RenderTarget);
		}
		_water.WriteSceneColourSrv(_srvHeap, _sceneColorCopy);
	}

	/// <summary>
	/// Fills <c>cDepthBufferCopy</c> (<c>constants.fxh:302</c>) with the opaque frame depth and points the
	/// water's t7 at it. The engine makes this copy in the "Copy Default" pass that runs right after the
	/// opaque phase (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.5.1) pass 1, <c>vs 2062 / ps 2063</c>) and samples the copy from
	/// <c>psWaterFFT</c> (<c>water_ocean.fx:443</c>, <c>:469/:478/:485</c>), never the live target: the
	/// surface also writes the water stencil bit into that target, and D3D12 forbids one resource being a
	/// DSV and an SRV at once.
	/// <para>
	/// The copy keeps the frame's sample count because <c>CopyResource</c> requires identical
	/// descriptions (D3D12 has no depth resolve for <c>R32G8X24</c>). At the default 1x MSAA it is
	/// therefore single-sampled; with MSAA the surface loads it as <c>Texture2DMS</c> sample 0, exactly as
	/// it loaded the live target before this copy existed.
	/// </para>
	/// </summary>
	private void CopyDepthForWater()
	{
		if (_depthCopy == null || _water == null)
		{
			return;
		}
		_commandList.ResourceBarrierTransition(_depth, ResourceStates.DepthWrite, ResourceStates.CopySource);
		_commandList.ResourceBarrierTransition(_depthCopy, ResourceStates.PixelShaderResource, ResourceStates.CopyDest);
		_commandList.CopyResource(_depthCopy, _depth);
		if (_depthSampleZero?.Target != null)
		{
			// MSAA: the shipped inland pass declares cDepthBufferCopy as a plain Texture2D, so it gets
			// sample 0 in a single-sample texture (DepthSampleZeroCopy).
			_commandList.ResourceBarrierTransition(_depthCopy, ResourceStates.CopyDest, ResourceStates.NonPixelShaderResource);
			_depthSampleZero.Copy(_commandList);
			_commandList.SetDescriptorHeaps(_srvHeap);
			_commandList.ResourceBarrierTransition(_depthCopy, ResourceStates.NonPixelShaderResource, ResourceStates.PixelShaderResource);
		}
		else
		{
			_commandList.ResourceBarrierTransition(_depthCopy, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		}
		// The surf step reads the live depth from here to the water draws, so it stays a non-pixel
		// shader resource; the water draws put it back to DEPTH_WRITE and bind its DSV.
		_commandList.ResourceBarrierTransition(_depth, ResourceStates.CopySource, ResourceStates.NonPixelShaderResource);
	}

	/// <summary>
	/// Builds and uploads <c>cInlandWaterClusterFlowTex</c> (one RGBA8 texel per world unit) and binds it
	/// at t58. The rasteriser and the blend are <see cref="RiverFlowMap"/>'s; this only chooses the
	/// ground-height input (the island's <c>CoarseHeightMap</c>, the standing substitute for the
	/// session's BC5 height texture) and reports every gap the builder found.
	/// </summary>
	/// <summary>
	/// One line per kind: <c>water rivers N declared, M built, K reported (reason: ...)</c>, and a FAIL
	/// line if the identity does not hold. <c>declared = built + reported</c> is exact because
	/// <see cref="RiverMesh.Build"/> counts every River/Lake spline it is handed and records exactly one
	/// reason for each one it does not build; the reason strings are the closed set the accounting uses.
	/// </summary>
	private static void ReportInlandBalance(string label, int declared, int built, IReadOnlyList<RiverSkip> skips, string kind)
	{
		List<RiverSkip> mine = skips.Where(skip => skip.Kind == kind).ToList();
		int reported = mine.Count;
		string histogram = string.Join(", ", mine
			.GroupBy(skip => skip.Reason)
			.OrderByDescending(group => group.Count())
			.Select(group => group.Key + " x" + group.Count()));
		Console.WriteLine($"water    {label} {declared} declared, {built} built, {reported} reported" + (histogram.Length == 0 ? string.Empty : " (" + histogram + ")"));
		if (declared != built + reported)
		{
			Console.WriteLine($"water    {label} ACCOUNTING FAIL: {declared} declared != {built} built + {reported} reported ({declared - built - reported} unexplained)");
		}
	}

	private void UploadRiverFlow(TerrainMesh terrain, RiverMesh rivers)
	{
		if (_water == null)
		{
			return;
		}
		RiverFlowMap flow = RiverFlowMap.Build(terrain.WaterSplines, GroundHeight, _renderPath.Game);
		_inspectRiverFlow = flow; // read-only copy for the water inspector (Rendering/Dx12Viewer.WaterInspect.cs)
		if (flow.Width <= 0 || flow.Height <= 0 || flow.Texels.Length < flow.Width * flow.Height * 4)
		{
			_riverFlowTexture?.Dispose();
			_riverFlowTexture = Placeholder2D("cInlandWaterClusterFlowTex", "no river flow map built", new byte[4], 1, 1, Format.R8G8B8A8_UNorm, false, 4, ResourceStates.AllShaderResource);
			_water.WriteRiverFlowSrv(_srvHeap, _riverFlowTexture);
			_water.SetRiverFlow(Vector2.Zero, Vector2.One, Vector2.One, false);
			int riverSplines = terrain.WaterSplines.Count(s => s.Kind == "River");
			if (riverSplines == 0)
			{
				// Nothing is missing: the island declares no River spline, so no consumer of the flow map exists.
				Log.Info("water.river.flowmap", $"water    river flow map: the island declares no River spline ({terrain.WaterSplines.Count} lake/coastline spline(s)); cInlandWaterClusterFlowTex is a 1x1 placeholder that psRiver never samples");
			}
			else
			{
				Log.NotFound("NF-WATER-RIVER", "water.river.flowmap", $"no river produced a flow strip ({riverSplines} River spline(s) of {terrain.WaterSplines.Count}); cInlandWaterClusterFlowTex is a 1x1 texel and a ribbon has no directional waves, foam or slow-water factor");
			}
			return;
		}
		_riverFlowTexture?.Dispose();
		_riverFlowTexture = Upload2D(flow.Texels, flow.Width, flow.Height, 1, Format.R8G8B8A8_UNorm, 0, false, 4, ResourceStates.AllShaderResource);
		_water.WriteRiverFlowSrv(_srvHeap, _riverFlowTexture);
		_water.SetRiverFlow(flow.Origin, new Vector2(1f / flow.Width, 1f / flow.Height), new Vector2(flow.Width, flow.Height), true);
		Console.WriteLine($"water    cInlandWaterClusterFlowTex <- {flow.Width}x{flow.Height} RF_R8G8B8A8 from {flow.Rivers} river(s), origin ({flow.Origin.X:0.#}, {flow.Origin.Y:0.#}), {flow.CoveredTexels:N0} covered texel(s) (water_inland_water.fx:77-127, one texel per world unit)");
		ReportRiverGates(terrain, flow);
		// Diagnostic: the height channel is `river y - ground y` (water_cluster_flow.fx:150-153), so a zero
		// coverage means the ground lookup sits above the river. Reported per river over the vertices the
		// ribbon pass actually draws (Water/RiverMesh.cs HeightReport), not over the flow map's strip.
		if (rivers.HeightReport(GroundHeight) is { } heights)
		{
			foreach (string line in heights.Split('\n', StringSplitOptions.RemoveEmptyEntries))
			{
				Console.WriteLine(line.TrimEnd());
			}
		}
		// The centre line against the height pages: the field the drawn terrain is built from
		// (TerrainBuilder.NearPath, terrain.fxh:733-745), so it is the bed the river surface has to sit in.
		// The coarse map above is the flow map's own quantity (water_cluster_flow.fx:150-153); at 2 texels
		// per world unit it cannot resolve a channel, so it is not the burial test.
		if (terrain.HeightPages is { } heightPages
			&& rivers.SurfaceReport((float x, float z, out float height) => heightPages.TryHeight(x, z, out height), "height pages") is { } surface)
		{
			foreach (string line in surface.Split('\n', StringSplitOptions.RemoveEmptyEntries))
			{
				Console.WriteLine(line.TrimEnd());
			}
		}
		if (flow.MissingRenderOrder > 0)
		{
			Log.Info("water.river.renderorder", $"water    {flow.MissingRenderOrder} river(s) store no <RenderOrder>: the serializer default is 0 (FUN_140da6080 FUN_140099720(..., \"RenderOrder\", +0x24, 0)), so they draw at order 0");
		}
		if (flow.PointsWithoutFlowSpeed > 0)
		{
			Log.NotFound("NF-WATER-RIVER", "water.river.flowspeed", $"{flow.PointsWithoutFlowSpeed} river point(s) carry no u0 flow speed; their texels store speed 0 (still water)");
		}
		if (flow.TexelsWithoutGround > 0)
		{
			Log.Omission("RO-WATER", "water.river.ground", $"{flow.TexelsWithoutGround} flow texel(s) found no ground height (outside the CoarseHeightMap); their height channel is 0 (water_cluster_flow.fx:150-153)");
		}
	}

	/// <summary>
	/// The ground height the flow map's height channel needs (<c>water_cluster_flow.fx:150-153</c>), read
	/// from the same world-space CoarseHeightMap texture the props adapt to.
	/// </summary>
	private bool GroundHeight(float x, float z, out float height)
	{
		height = 0f;
		float[]? world = _propHeightWorld;
		int width = _terrain?.CoarseWidth ?? 0;
		int rows = _terrain?.CoarseHeightSamples ?? 0;
		if (!_propHeightBound || world == null || width <= 0 || rows <= 0)
		{
			return false;
		}
		// The height texture's own sampling rule ((xz + 0.25) * 2/edge, functions_terrain.fxh:210-221).
		float u = (x + 0.25f) * _heightRecX;
		float v = (z + 0.25f) * _heightRecZ;
		int ix = Math.Clamp((int)(u * width), 0, width - 1);
		int iy = Math.Clamp((int)(v * rows), 0, rows - 1);
		height = world[(iy * width) + ix];
		return true;
	}

	/// <summary>Creates the R32_Float shadow-map SRV at <paramref name="slot"/> from the depth resource.</summary>
	private void WriteShadowMapSrv(int slot, ID3D12Resource map)
	{
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * (uint)slot);
		_device.CreateSrvNoted(map, new ShaderResourceViewDescription
		{
			Format = Format.R32_Float_X8X24_Typeless,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
		}, handle);
	}

	/// <summary>
	/// Uploads <c>WaterInfos</c> as a single-mip <c>R8G8B8A8</c> texture at descriptor slot
	/// <see cref="WaterPass.InfoSrvSlot"/>. The engine copies the 4-byte cells verbatim into the same
	/// format (<c>0x141d19000</c>: <c>141d191ae MOV [RCX+RDX*4],EAX</c>, one texel per two cells).
	/// </summary>
	private void UploadWaterInfos(WaterGrid? grid)
	{
		_water?.SetWaterInfosBound(false);
		if (_water == null)
		{
			return;
		}
		if (grid == null || grid.Width <= 0 || grid.Height <= 0 || grid.Data.Length < grid.Cells * 4)
		{
			Log.NotFound("NF-WATER-INFOS", "water.infos",
				$"WaterInfos ({grid?.Width ?? 0}x{grid?.Height ?? 0}, {(grid != null ? grid.Data.Length : 0)} B): the view-depth range stays <ViewDepth>, so the shallow shelf is not per-cell");
			_waterInfoTexture?.Dispose();
			_waterInfoTexture = Placeholder2D("cWaterInfoMap", "island ships no WaterInfos grid (NF-WATER-INFOS)", new byte[4], 1, 1, Format.R8G8B8A8_UNorm, false, 4, ResourceStates.AllShaderResource);
			_water.WriteInfoSrv(_srvHeap, _waterInfoTexture);
			return;
		}
		_waterInfoTexture?.Dispose();
		_waterInfoTexture = Upload2D(grid.Data, grid.Width, grid.Height, 1, Format.R8G8B8A8_UNorm, 0, false, 4, ResourceStates.AllShaderResource);
		_water.WriteInfoSrv(_srvHeap, _waterInfoTexture);
		_water.SetWaterInfosBound(true);
		int foamCells = 0;
		for (int i = 3; i < grid.Data.Length; i += 4)
		{
			if (grid.Data[i] != 0)
			{
				foamCells++;
			}
		}
		Console.WriteLine($"water    cWaterInfoMap <- WaterInfos {grid.Width}x{grid.Height} RF_R8G8B8A8 (0x141d19000); view-depth range = <ViewDepth> * (1 - 0.85 * r) (water_ocean.fx:454)");
		Console.WriteLine($"water    WaterInfos painted foam: {foamCells:N0} cell(s) with .a != 0 of {grid.Cells:N0} (gates the foam at water_ocean.fx:586)");
		if (ViewerSwitches.WaterGridStats)
		{
			ReportGridChannels("WaterInfos", grid, "r depth/wave-set, g coast waves, b beach-vs-cliff, a static foam");
		}
	}

	/// <summary>
	/// Diagnostic (<c>ISLAND_WATER_GRID_STATS=1</c>): per-channel distribution of a water grid. The
	/// surf step's source terms are gated by <c>coastDist = saturate(g * flow.b)</c> and
	/// <c>beachDist</c> (<c>water_physical_waves.fx:225-246</c>), so a channel that is constant over the
	/// grid turns those gates into a sweeping contour instead of a coast band - the number this line
	/// exists to expose. Read-only; it changes no upload.
	/// </summary>
	private static void ReportGridChannels(string label, WaterGrid grid, string meaning)
	{
		int cells = (int)Math.Min(int.MaxValue, grid.Cells);
		if (cells <= 0 || grid.Data.Length < cells * 4)
		{
			return;
		}
		string[] names = ["r", "g", "b", "a"];
		Console.WriteLine($"water    {label} grid stats ({grid.Width}x{grid.Height}, {cells:N0} cell(s)): {meaning}");
		for (int channel = 0; channel < 4; channel++)
		{
			int min = 255, max = 0, zero = 0; long full = 0;
			long sum = 0;
			for (int i = channel; i < cells * 4; i += 4)
			{
				int value = grid.Data[i];
				min = Math.Min(min, value);
				max = Math.Max(max, value);
				sum += value;
				if (value == 0)
				{
					zero++;
				}
				else if (value == 255)
				{
					full++;
				}
			}
			Console.WriteLine($"water      .{names[channel]}  min {min,3}  max {max,3}  mean {sum / (double)cells,7:0.##}  zero {zero,7:N0}  full {full,7:N0}");
		}
	}

	/// <summary>
	/// Readback of psRiver's two input gates over every covered flow texel (the uploaded bytes, which
	/// RiverFlowMapTests pins byte-exact against frame 100367): the normal gate
	/// <c>0.01 + 0.99 * pow(saturate(flow.a * 4), 4)</c> (water_inland_water.fx:671) and the foam term
	/// <c>saturate(pow(flow.a, 2) * 4) * (0.25 + 4 * waterInfos.a)</c> (water_inland_water.fx:692-696).
	/// </summary>
	private static void ReportRiverGates(TerrainMesh terrain, RiverFlowMap flow)
	{
		WaterGrid? infos = terrain.WaterInfos;
		int count = 0, infosHit = 0, normalFull = 0;
		float aMin = float.MaxValue, aMax = 0f, aSum = 0f, foamSum = 0f, paintSum = 0f, gateSum = 0f;
		for (int z = 0; z < flow.Height; z++)
		{
			for (int x = 0; x < flow.Width; x++)
			{
				ReadOnlySpan<byte> t = flow.Texel(x, z);
				if (t[3] == 0)
				{
					continue;
				}
				float a = t[3] / 255f;
				count++;
				aMin = Math.Min(aMin, a);
				aMax = Math.Max(aMax, a);
				aSum += a;
				float gate = 0.01f + (0.99f * MathF.Pow(Math.Clamp(a * 4f, 0f, 1f), 4f));
				gateSum += gate;
				normalFull += gate >= 0.99f ? 1 : 0;
				float painted = 0f;
				if (infos is { Width: > 0, Height: > 0 } grid && terrain.GridWorldX > 0f && terrain.GridWorldZ > 0f && grid.Data.Length >= grid.Width * grid.Height * 4)
				{
					float wx = flow.Origin.X + x + 0.5f, wz = flow.Origin.Y + z + 0.5f;
					int ix = Math.Clamp((int)(wx / (terrain.GridWorldX / grid.Width)), 0, grid.Width - 1);
					int iz = Math.Clamp((int)(wz / (terrain.GridWorldZ / grid.Height)), 0, grid.Height - 1);
					painted = grid.Data[(((iz * grid.Width) + ix) * 4) + 3] / 255f;
					infosHit += painted > 0f ? 1 : 0;
				}
				paintSum += painted;
				foamSum += Math.Clamp(Math.Clamp(a * a * 4f, 0f, 1f) * (0.25f + (4f * painted)), 0f, 1f) + Math.Clamp(painted - 0.5f, 0f, 1f);
			}
		}
		if (count == 0)
		{
			return;
		}
		Console.WriteLine(FormattableString.Invariant(
			$"DIAG     river gates over {count:N0} flow texel(s): flow.a min {aMin:0.000} mean {aSum / count:0.000} max {aMax:0.000}; normal gate mean {gateSum / count:0.000} ({normalFull:N0} at full); WaterInfos.a > 0 on {infosHit:N0} (mean {paintSum / count:0.000}); foamIntensity before border boost mean {foamSum / count:0.000} (water_inland_water.fx:671, 692-696)"));
	}
}



