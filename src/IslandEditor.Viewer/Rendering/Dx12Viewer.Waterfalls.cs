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
		// Every stream the shipped particle effect did not take is reported, not drawn by a viewer stand-in.
		if (scene.Emitters.Count > 0)
		{
			Log.NotFound("NF-WATERFALL", "waterfall.unshipped",
				$"{scene.Emitters.Count} waterfall emitter instance(s) have no shipped particle.fx variant selected (see the refused list above) and are not drawn; first: {scene.Emitters[0].System.Path}");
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



