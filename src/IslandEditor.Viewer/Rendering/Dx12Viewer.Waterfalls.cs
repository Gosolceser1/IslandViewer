using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using IslandEditor.Viewer.Water;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The waterfall particle pass in the viewer: upload the five baked textures per distinct <c>.rdp</c>
/// (once, shared by every placement of that stream), the texture the stream samples - the atlas for
/// an atlas-crop stream, the animated filmstrip for a movie stream - and record one
/// <c>DrawInstanced(6, ParticleCount)</c> per emitter after the water and the transparent props
/// (<c>docs\anno1800\water\docs/anno1800/water/ANNO1800-WATER.md (old ENGINE-WATERFALLS)</c> §6.3, the engine's "Particles After Transparent").
/// </summary>
public sealed partial class Dx12Viewer
{
	private WaterfallPass? _waterfallPass;
	private readonly List<ID3D12Resource> _waterfallResources = [];

	/// <summary>Which form a stream's materials use (particle.fx:80-99, the engine's <c>crop.zw &lt;= 0</c> test).</summary>
	private enum WaterfallForm
	{
		/// <summary>Every material is a <c>cropUVWH</c> cell of <c>TexturePath</c>.</summary>
		Atlas,

		/// <summary>Every material names <c>MovieFPS</c> + <c>MovieTexPath</c>: a filmstrip (particle.fx:271-346).</summary>
		Movie,
	}

	private void CreateWaterfalls(WaterfallScene? scene, Func<string, byte[]?>? textureReader)
	{
		// Diagnostic (ISLAND_NO_WATERFALLS=1): skip the pass entirely, so a frame diff against a
		// normal run measures exactly what the waterfall draw contributes.
		if (ViewerSwitches.NoWaterfalls)
		{
			Console.WriteLine("water    waterfall draw: skipped (ISLAND_NO_WATERFALLS=1 diagnostic)");
			return;
		}
		if (scene == null || scene.Emitters.Count == 0)
		{
			return;
		}
		// LineType-1 streams go to the shipped marching volume line (Dx12Viewer.WaterfallVolumeLines.cs);
		// the quad pass below draws what remains. ISLAND_WATERFALL_NO_VOLUMELINE=1 keeps them here.
		_inspectWaterfalls = scene; // read-only copy for the water inspector (Rendering/Dx12Viewer.WaterInspect.cs)
		scene = CreateWaterfallVolumeLines(scene, textureReader);
		// One group per (stream, texture): the baked textures are identical for every placement of the
		// same .rdp, and the texture a stream samples is a property of the stream, not of the placement.
		Dictionary<string, int> groups = new(StringComparer.OrdinalIgnoreCase);
		List<ID3D12Resource> positions = [];
		List<ID3D12Resource> rotations = [];
		List<ID3D12Resource> scales = [];
		List<ID3D12Resource> colours = [];
		List<ID3D12Resource> borns = [];
		List<ID3D12Resource> materialTextures = [];
		List<Format> textureFormats = [];
		List<ID3D12Resource> cropBuffers = [];
		List<string> unresolved = [];
		int atlasStreams = 0;
		int movieStreams = 0;
		foreach (WaterfallEmitterInstance emitter in scene.Emitters)
		{
			// The form is per stream, from the shipped materials: a material with MovieFPS is a movie
			// particle and one without is an atlas cell (particle.fx:80-99; FUN_141d985a0's crop loop
			// branches on movie speed == -1, and the reader's default for an absent MovieFPS is -1).
			WaterfallMaterial[] materials = [.. emitter.System.Materials];
			bool anyMovie = materials.Any(material => material.MovieFps != null && material.MovieTexturePath != null);
			bool allMovie = materials.Length > 0 && materials.All(material => material.MovieFps != null && material.MovieTexturePath != null);
			string key = emitter.TextureKey;
			if (groups.ContainsKey(key))
			{
				continue;
			}
			if (anyMovie && !allMovie)
			{
				// One group is one t5: a stream cannot sample a filmstrip for some particles and an
				// atlas cell for others. No shipped waterfall stream mixes the two.
				unresolved.Add($"{emitter.System.Path}: its {materials.Length} material(s) mix the movie form (MovieFPS + MovieTexPath) with the atlas form (cropUVWH); one draw binds one texture, so the stream is not drawn");
				continue;
			}
			WaterfallForm form = allMovie ? WaterfallForm.Movie : WaterfallForm.Atlas;
			// Diagnostic (ISLAND_NO_WATERFALL_MOVIES=1): treat a movie stream as unresolved, which is
			// exactly what the pass did before the movie branch existed, so a frame diff against a
			// normal run measures what the filmstrip draw adds.
			if (form == WaterfallForm.Movie && ViewerSwitches.NoWaterfallMovies)
			{
				unresolved.Add($"{emitter.System.Path}: movie stream skipped (ISLAND_NO_WATERFALL_MOVIES=1 diagnostic)");
				continue;
			}
			string? texturePath = form == WaterfallForm.Movie ? emitter.MovieTexturePath : emitter.TextureAtlas;
			if (texturePath == null)
			{
				unresolved.Add(form == WaterfallForm.Movie
					? $"{emitter.System.Path}: its materials declare MovieFPS but no shipped material names a MovieTexPath, so no filmstrip exists to sample"
					: $"{emitter.System.Path}: the .rdp declares no <TexturePath>, its .cfg declares no <TextureAtlas> and its materials name no <MovieTexPath>, so no shipped texture exists for its particles to sample");
				continue;
			}
			// The documents name the authored .psd; the install ships the DDS under the
			// `<stem>_0.dds` name the prop pipeline already uses. The candidates are tried in that
			// order and the resolved path is printed; nothing is substituted silently.
			string? resolvedPath = null;
			byte[]? textureBytes = null;
			string stem = texturePath[..^System.IO.Path.GetExtension(texturePath).Length].Replace('\\', '/');
			foreach (string candidate in new[] { stem + "_0.dds", stem + ".dds", texturePath })
			{
				if (textureReader?.Invoke(candidate) is { } bytes)
				{
					resolvedPath = candidate;
					textureBytes = bytes;
					break;
				}
			}
			RawDds? dds = null;
			if (textureBytes != null && resolvedPath != null)
			{
				RawDds.TryParse(textureBytes, out dds);
			}
			if (textureBytes == null || resolvedPath == null || dds == null || dds.Depth != 1)
			{
				unresolved.Add($"{emitter.System.Path}: {(form == WaterfallForm.Movie ? "MovieTexPath" : "TexturePath")} {texturePath} did not resolve as a single-surface DDS (tried {stem}_0.dds, {stem}.dds, the authored name), so there is no texture to sample");
				continue;
			}
			// A movie texture is a filmstrip: square frames side by side, so the frame count is the
			// width / height quotient the engine takes at instruction level (FUN_141d985a0's crop
			// loop: `(ushort)width / (ushort)height`), and the frame width is 1 / that count
			// (particle.fx:320 tileWidthTS).
			int movieFrames = form == WaterfallForm.Movie ? dds.Height > 0 ? dds.Width / dds.Height : 0 : 0;
			if (form == WaterfallForm.Movie && movieFrames < 1)
			{
				unresolved.Add($"{emitter.System.Path}: its filmstrip {resolvedPath} is {dds.Width}x{dds.Height}, which holds no whole {dds.Height}-wide frame, so no frame can be sampled");
				continue;
			}
			bool block = dds.Format.ToString().StartsWith("BC", StringComparison.Ordinal);
			ID3D12Resource texture = Upload2D(textureBytes, dds.Width, dds.Height, form == WaterfallForm.Movie ? 1 : dds.Levels, dds.Format, dds.Offsets[0], block, block ? 16 : 4, ResourceStates.AllShaderResource);
			if (form == WaterfallForm.Movie)
			{
				movieStreams++;
				Console.WriteLine($"water    waterfall filmstrip <- {resolvedPath}  {dds.Width}x{dds.Height} {dds.Format}  {movieFrames} frame(s) of {dds.Height} px  {emitter.System.Path}");
			}
			else
			{
				atlasStreams++;
				Console.WriteLine($"water    waterfall atlas <- {resolvedPath}  {dds.Width}x{dds.Height} {dds.Format}  {dds.Levels} mip(s)  {emitter.System.Path}");
			}
			int group = positions.Count;
			groups[key] = group;
			// The vertex shader samples the tracks, the material row and the filmstrip dimensions, so
			// every one of them is AllShaderResource: a PIXEL_SHADER_RESOURCE-only texture in a table
			// visible to all stages is a debug-layer error (d3d12:538).
			positions.Add(Upload2D(emitter.Textures.Position, emitter.Textures.FrameCount, emitter.Textures.ParticleCount, 1, Format.R16G16B16A16_Float, 0, false, 8, ResourceStates.AllShaderResource));
			rotations.Add(Upload2D(emitter.Textures.Rotation, emitter.Textures.FrameCount, emitter.Textures.ParticleCount, 1, Format.R8G8B8A8_UNorm, 0, false, 4, ResourceStates.AllShaderResource));
			scales.Add(Upload2D(emitter.Textures.Scale, emitter.Textures.FrameCount, emitter.Textures.ParticleCount, 1, Format.R8G8B8A8_UNorm, 0, false, 4, ResourceStates.AllShaderResource));
			colours.Add(Upload2D(emitter.Textures.Colour, emitter.Textures.FrameCount, emitter.Textures.ParticleCount, 1, Format.R8G8B8A8_UNorm, 0, false, 4, ResourceStates.AllShaderResource));
			borns.Add(Upload2D(emitter.Textures.Born, emitter.Textures.ParticleCount, 1, 1, Format.R8G8B8A8_UNorm, 0, false, 4, ResourceStates.AllShaderResource));
			materialTextures.Add(texture);
			textureFormats.Add(dds.Format);
			cropBuffers.Add(UploadCropRow(BuildCrops(emitter, form, movieFrames)));
		}
		if (positions.Count == 0)
		{
			foreach (string reason in unresolved.Distinct(StringComparer.Ordinal))
			{
				Log.NotFound("NF-WATERFALL", "waterfall.texture", reason);
			}
			return;
		}
		_waterfallResources.AddRange(positions);
		_waterfallResources.AddRange(rotations);
		_waterfallResources.AddRange(scales);
		_waterfallResources.AddRange(colours);
		_waterfallResources.AddRange(borns);
		_waterfallResources.AddRange(materialTextures);
		_waterfallResources.AddRange(cropBuffers);

		WaterfallEmitterInstance first = scene.Emitters[0];
		Console.WriteLine($"water    waterfall stream sample: {first.System.Path}  frame {first.System.FrameCount} x {first.System.ParticleCount}  FrameTime {first.System.FrameTime:0.##} ms  MaxScale {first.System.MaxScale:0.###}  Center ({first.System.Center.X:0.##}, {first.System.Center.Y:0.##}, {first.System.Center.Z:0.##})  Extent ({first.System.Extent.X:0.##}, {first.System.Extent.Y:0.##}, {first.System.Extent.Z:0.##})  particle0 scale ({first.System.Particles[0].Scales[0].X:0.###}, {first.System.Particles[0].Scales[0].Y:0.###}, {first.System.Particles[0].Scales[0].Z:0.###})  at ({first.Position.X:0.#}, {first.Position.Y:0.#}, {first.Position.Z:0.#}) scale {first.Scale:0.###}");
		// particle.fx:842 indexes ParticleMaterialCropsOrMovieSpeed by the per-particle material
		// index, so a stream may hold several crops; the count is data, not a constant.
		Console.WriteLine("water    waterfall material crops per stream: " + string.Join(", ", scene.Emitters.Select(e => e.System.Path.Split('/')[^1] + "=" + e.System.Materials.Count).Distinct()) + "  (max " + scene.Emitters.Max(e => e.System.Materials.Count) + ")");
		int biasCount = scene.Emitters.Count(e => e.UseDepthBias);
		int veryHighCount = scene.Emitters.Count(e => e.VeryHighDepthBias);
		Console.WriteLine($"water    waterfall depth bias: {biasCount} of {scene.Emitters.Count} emitter(s) set UseDepthBias ({veryHighCount} of them UseVeryHighDepthBias); the VS moves those 1 unit (18 units with the high bias) toward the camera and re-projects z (particle.fx:218)");
		// functions_particle.fxh:655-696: the shipped particle colour multiplies by
		// (1 - cDayNight.y * 0.65 * DarkenAtNight) and by the material's ColorBoost; both are applied.
		int darkenCount = scene.Emitters.Count(e => e.DarkenAtNight);
		int shadowCount = scene.Emitters.Count(e => e.ReceiveShadows);
		int boostCount = scene.Emitters.Count(e => e.ColorBoost > 1.0001f);
		int softCount = scene.Emitters.Count(e => e.SoftParticles);
		Console.WriteLine($"water    waterfall shading: night factor from cDayNight.y, {darkenCount} of {scene.Emitters.Count} emitter(s) set DarkenAtNight (colour *= 1 - night * 0.65), {boostCount} carry a material ColorBoost (sub_14f9c75a0: pow(byte x [0x14550dc58] / [0x14550dde8], [0x14550da78]) + [0x14550d868], read from the exe), {softCount} set SoftParticles (alpha fade applied)");
		if (softCount > 0)
		{
			Log.Info("waterfall.softparticles",
				$"water    waterfall soft particles: {softCount} of {scene.Emitters.Count} emitter(s) set SoftParticles; the shipped alpha fade is applied (GetSoftParticleFactor, functions_particle.fxh:655-695, SOFT_DELTA_THRESHOLD 0.2 at particle.fx:2) against the water pass's depth copy (cDepthBufferCopy as cReadOnlyDepthBuffer, t7); totalScaleX is the quad's x scale (scale texel x MaxScale)");
		}
		// The psParticle lighting variants (particle.fx:870-944), selected per emitter by the defines
		// FUN_141cb6f40 pushes (ANNO1800-WATER.md C10.8): each only for a non-additive emitter.
		int lightingCount = scene.Emitters.Count(e => e.System.Lighting && !e.Additive);
		int occlusionCount = scene.Emitters.Count(e => e.System.SelfOcclusion && !e.Additive);
		int shadowMapCount = scene.Emitters.Count(e => e.ReceiveShadows && !e.Additive);
		bool shadowMapBound = _shadowPass is { IsInitialized: true };
		if (WaterfallLightingOff)
		{
			Console.WriteLine("debug    ISLAND_WATERFALL_NO_LIGHTING=1: the waterfall pixel shader uses the pre-port shading (night factor x ColorBoost), not psParticle's totalBrightness; a diagnostic A/B arm, not a shipped path");
		}
		else
		{
			Log.Info("waterfall.lighting",
				$"water    waterfall lighting (psParticle, particle.fx:870-944): totalBrightness = ambient * AMBIENT_FACTOR 0.7 + diffuse * DIFFUSE_FACTOR 1.0 (particle.fx:15-16), additive (AMBIENT+DIFFUSE) * lerp(1, 0.3, night); "
				+ $"PARTICLE_ENABLE_LIGHTING (P.Lighting P+0x40) on {lightingCount} of {scene.Emitters.Count} emitter(s): cLgtAmbient, lerp(1, cLgtDiffuse, 0.4), nDotL = pow(dot(n, -cLgtDirection) * 0.5 + 0.5, 2.5); "
				+ $"PARTICLE_ENABLE_SELF_OCCLUSION (P.SelfOcclusion P+0x41) on {occlusionCount}: GetSelfOcclusion (functions_particle.fxh:312-337); "
				+ $"PARTICLE_USE_SHADOWMAP (cfg ReceiveShadows +0xd0) on {shadowMapCount}: psShadow2Obj(5, 12) with cShadowSampleOffsets (exe 0x14550e0f8), SHADOWMAP_INFLUENCE 0.9 (particle.fx:11), shadow map {(shadowMapBound ? "bound at t8" : "NOT bound")}");
			if (shadowMapCount > 0 && !shadowMapBound)
			{
				Log.Omission("RO-WATERFALL", "waterfall.shadowmap", $"{shadowMapCount} waterfall emitter(s) define PARTICLE_USE_SHADOWMAP but no shadow map exists, so psShadow2Obj returns 1 (lit)");
			}
			if (shadowMapCount > 0)
			{
				Log.Omission("RO-WATERFALL", "waterfall.cloudshadow",
					$"{shadowMapCount} waterfall emitter(s) define PARTICLE_USE_SHADOWMAP: the cloud-shadow terms (CalculateCloudShadowNoise / CalculateInverseCloudShadowFac, functions_shadow.fxh:157-185) need cCloudTex and cCloudShadowsDeltas, which this pass does not bind; they are the identity (cloud shadow 1, inverse factor 1)");
			}
			if (shadowMapCount > 0)
			{
				Log.Omission("RO-WATERFALL", "waterfall.shadowcascade",
					"psShadow2Obj's SDSM cascade selection, per-cascade depth range and zBias (functions_shadow.fxh:232-324) are replaced by the viewer's single shadow projection and its depth bias (the same receiver the water's ShadowFactor uses)");
			}
			if (lightingCount > 0)
			{
				Log.Omission("RO-WATERFALL", "waterfall.normalmap",
					$"{lightingCount} waterfall emitter(s) define PARTICLE_ENABLE_LIGHTING: ParticleNormalEnabled and cParticleNormalTex are NOT FOUND (no shipped waterfall material names a normal texture, and the per-draw flag's source is not traced), so the ParticleNormalEnabled = 0 path is used: CalculateNormalWSQuadParticle (functions_particle.fxh:567-578, SPHERE_NORMAL_CURVATURE 0.8 at particle.fx:5) and no normal-map perturbation");
			}
		}
		int additiveCount = scene.Emitters.Count(e => e.Additive);
		RenderTargetBlendDescription? additiveBlend = additiveCount > 0 ? ShippedParticleAdditiveBlend(additiveCount) : null;
		_waterfallPass = new WaterfallPass(_device, _msaaSamples, positions.Count, scene.Emitters.Count, additiveBlend, ShippedParticleAlphaBlend());
		for (int i = 0; i < positions.Count; i++)
		{
			_waterfallPass.FormatFromTexture = textureFormats[i];
			_waterfallPass.WriteStream(i, positions[i], rotations[i], scales[i], colours[i], borns[i], materialTextures[i], cropBuffers[i]);
		}
		_waterfallPass.SetEmitters(scene.Emitters, groups);
		if (_waterfallPass.AdditiveUndrawn > 0)
		{
			Log.Omission("RO-WATERFALL", "waterfall.additive",
				$"{_waterfallPass.AdditiveUndrawn} Additive 1 particle emitter instance(s) not drawn: the shipped sbParticleAdditive blend could not be read from a particle .fxo (see the NOT FOUND above)");
		}
		_waterfallPass.WriteDepthSrv(_depthCopy, FrameDepthSrvFormat);
		// t8: the same R32_Float view of RT_SHADOW_DEPTH the water reads at t46.
		_waterfallPass.WriteShadowSrv(shadowMapBound ? _shadowPass!.Map : null);
		// The draw count is the pass's own, not the emitter count: a stream whose texture did not
		// resolve contributes no draw, and saying otherwise was how the report overstated the pass.
		int draws = _waterfallPass.DrawCount;
		long particles = scene.Emitters.Where(e => groups.ContainsKey(e.TextureKey)).Sum(e => (long)e.Textures.ParticleCount);
		Console.WriteLine($"water    waterfall draw: {positions.Count} stream texture set(s) ({atlasStreams} atlas, {movieStreams} filmstrip), {draws} of {scene.Emitters.Count} emitter instance draw(s), {particles:N0} particle(s), {scene.Emitters.Count(e => !e.Additive)} alpha-blend (sbParticleAlpha) + {scene.Emitters.Count(e => e.Additive)} additive (sbParticleAdditive) instance(s), ViewAligned, depth test on / write off (ENGINE-WATERFALLS §6)");
		// The placement report's RO-WATER line predates this pass and says the falls are not drawn.
		// The pass is the truth, so the run states it with the counts it actually recorded; the
		// stale sentence is PropModels.cs's and is corrected there by its owner.
		if (draws > 0)
		{
			Log.Info("water.waterfalls.draw",
				$"water: {draws} of {scene.Emitters.Count} placed waterfall emitter instance(s) are DRAWN by Passes/WaterfallPass.cs - {positions.Count} stream texture set(s) ({atlasStreams} atlas, {movieStreams} filmstrip) over {scene.Emitters.Select(e => e.System.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()} distinct .rdp and {scene.Emitters.Select(e => e.ConfigPath).Distinct(StringComparer.OrdinalIgnoreCase).Count()} effect(s), {particles:N0} particle(s), one DrawInstanced(6, ParticleCount) each after the water and the transparent props");
		}
		foreach (string reason in unresolved.Distinct(StringComparer.Ordinal))
		{
			Log.NotFound("NF-WATERFALL", "waterfall.texture", reason);
		}
	}

	/// <summary>
	/// The per-material row <c>t6</c> holds (<c>particle.fx:842</c>): an atlas cell is
	/// <c>(u0, v0, du, dv)</c>, and a movie material reuses the same float4 as
	/// <c>(speedFactor, movieFrameCount, -hasMotionTex, -motionMultiplier)</c>
	/// (<c>functions_particle.fxh:80-99</c>). <c>FUN_141d985a0</c>'s crop loop fills it: for a
	/// material whose movie speed is not the static sentinel <c>-1.0</c>,
	/// <c>speedFactor = MovieFPS / frames</c> and <c>movieFrameCount = width / height</c> of the
	/// filmstrip; <c>hasMotionTex</c> comes from the record's motion texture and the multiplier from
	/// its <c>+0x34</c>, both 0 here because no shipped waterfall material names a motion texture
	/// (the exe's material table has no such key - only <c>MovieFPS</c> and <c>MovieTexPath</c>).
	/// </summary>
	private static List<Vector4> BuildCrops(WaterfallEmitterInstance emitter, WaterfallForm form, int movieFrames)
	{
		List<Vector4> crops = [];
		foreach (WaterfallMaterial material in emitter.System.Materials)
		{
			if (form == WaterfallForm.Movie)
			{
				float frames = Math.Max(1, movieFrames);
				crops.Add(new Vector4((material.MovieFps ?? 0f) / frames, frames, 0f, 0f));
			}
			else if (material.UvCrop is { } crop)
			{
				crops.Add(new Vector4(crop.X, crop.Y, crop.Z, crop.W));
			}
			else
			{
				// A material without a cropUVWH is reported and drawn as the whole atlas, which is
				// the identity for (u0, v0, du, dv) = (0, 0, 1, 1) - the same tuple UploadCropRow
				// writes for an empty row. (1, 0, 0, 1) was written here before: du = 0 collapsed
				// every particle to the atlas's u = 1 column.
				crops.Add(new Vector4(0f, 0f, 1f, 1f));
				Log.NotFound("NF-WATERFALL", "waterfall.crop", $"{emitter.System.Path}: a material declares no cropUVWH group; it is drawn as the whole atlas");
			}
		}
		return crops;
	}

	/// <summary>Diagnostic `ISLAND_WATERFALL_NO_SOFT=1`: the A/B arm without the soft-particle fade.</summary>
	private static readonly bool WaterfallSoftOff = ViewerSwitches.WaterfallNoSoft;

	/// <summary>Diagnostic ISLAND_WATERFALL_NO_LIGHTING=1: the A/B arm with the pre-port shading (night factor x ColorBoost).</summary>
	private static readonly bool WaterfallLightingOff = ViewerSwitches.WaterfallNoLighting;

	/// <summary>Records the waterfall draws; the caller has the scene colour and depth targets bound.</summary>
	private void DrawWaterfalls(ID3D12GraphicsCommandList commandList, Matrix4x4 viewProjection, int frameIndex)
	{
		// cDayNight.y is the frame's night factor (the same value cbPerFrame carries at +0x54 for the
		// sky and the water); the shipped particle colour darkens with it only when the cfg sets
		// DarkenAtNight (functions_particle.fxh:655-696).
		// t7: the soft-particle fade reads the water pass's depth copy (already in PIXEL_SHADER_RESOURCE,
		// refreshed by CopyDepthForWater this frame). Without a water pass the copy is not refreshed, so
		// the fade is gated off rather than reading a stale depth.
		DrawWaterfallVolumeLines(commandList, viewProjection, frameIndex);
		if (_waterfallPass == null)
		{
			return;
		}
		// The light block: the shadow tail of the frame's scattering constants (dwords 28..47, the
		// terrain's and water's cMtxShadowVP), cLgtDirection / cLgtAmbient / cLgtDiffuse as
		// cbPerFrame carries them for the shipped-effect draws (ShippedPlants), and the exe's
		// cShadowSampleOffsets kernel.
		WaterfallLight light = new(
			_scattering[28..48],
			_shadowPass is { IsInitialized: true } && _shadowProjection != null,
			_cLgtDirection,
			_ambientShare,
			_diffuseShare,
			ShippedShadowOffsets,
			WaterfallLightingOff);
		_waterfallPass.Draw(commandList, viewProjection, _camera.Right, _camera.Up, _camera.Position, _camera.Forward, SceneSeconds, frameIndex, _dayNight.Y, _water != null && _depthCopy != null && !WaterfallSoftOff, light);
	}

	/// <summary>
	/// Uploads one stream's material row as a 1 x N `R32G32B32A32_FLOAT` texture: texel i is
	/// `(u0, v0, du, dv)` for an atlas material or `(speed, frames, -hasMotion, -multiplier)` for a
	/// movie material, which the pixel shader loads by the particle's material index
	/// (<c>particle.fx:842</c>). A row wider than the texture limit is reported and refused.
	/// </summary>
	private ID3D12Resource UploadCropRow(IReadOnlyList<Vector4> crops)
	{
		int count = Math.Max(1, crops.Count);
		byte[] data = new byte[count * 4 * sizeof(float)];
		if (crops.Count == 0)
		{
			// An empty material list would load out of bounds; a full-atlas identity cell is the
			// neutral value and the caller reports the omission.
			BitConverter.GetBytes(1f).CopyTo(data, 2 * sizeof(float));
			BitConverter.GetBytes(1f).CopyTo(data, 3 * sizeof(float));
		}
		for (int i = 0; i < crops.Count; i++)
		{
			BitConverter.GetBytes(crops[i].X).CopyTo(data, (((i * 4) + 0) * sizeof(float)));
			BitConverter.GetBytes(crops[i].Y).CopyTo(data, (((i * 4) + 1) * sizeof(float)));
			BitConverter.GetBytes(crops[i].Z).CopyTo(data, (((i * 4) + 2) * sizeof(float)));
			BitConverter.GetBytes(crops[i].W).CopyTo(data, (((i * 4) + 3) * sizeof(float)));
		}
		return Upload2D(data, count, 1, 1, Format.R32G32B32A32_Float, 0, false, 16, ResourceStates.AllShaderResource);
	}
}



