using System.Buffers.Binary;
using System.Numerics;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// The planar water reflection, frame side: the targets, the mirrored-camera terrain render and the
/// blur/copy pair. The engine's pass 8 registers five content stages (model 0, terrain 1, prop 2,
/// cloth 5, particle 10) into one pass, and in every capture only the terrain stage drew anything -
/// 109 <c>vsTerrain</c>/<c>psTerrain#3</c> draws, no model, prop or particle draw (ENGINE-WATER.md
/// #6, docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.1)). This pass therefore draws the terrain and prints that
/// the other four stages have no content in the reference frames.
///
/// <para>
/// The terrain is drawn through the mirrored camera (<see cref="ReflectionCamera"/>) with the
/// <b>unchanged</b> geometry, world matrices and terrain constants - only the view-projection and the
/// packed <c>cCamPosition.y</c> differ, exactly as the captured per-object block being byte-identical
/// between the main and the reflection draw requires. The shipped cull pair
/// (<c>terrain.fxh:2296-2297</c> swaps the two state-block slots) is satisfied by the viewer's
/// terrain PSO being <c>CullNone</c>, which draws both windings; that is a fact about the PSO, not a
/// substitute for the engine's rule (docs/anno1800/water/ANNO1800-WATER.md (old REFLECTION-DESIGN) gap G9).
/// </para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>
	/// <c>ISLAND_NO_WATER_REFLECTION=1</c> (diagnostic): no reflection targets, no mirrored render,
	/// no blur, and the water keeps the sky-scattering reflection it had before this pass existed.
	/// It is the A/B arm for a with/without frame diff, not a rendering option, and it says so.
	/// </summary>
	private static readonly bool ReflectionDisabled = Environment.GetEnvironmentVariable("ISLAND_NO_WATER_REFLECTION") == "1";

	private ReflectionPass? _reflection;

	/// <summary>
	/// Creates the reflection targets and binds them into the water pass's table (t9/t10). Called from
	/// <c>CreateWater</c>: without a water surface the map has no consumer, so none is created.
	/// </summary>
	private void CreateReflectionTargets()
	{
		if (_water == null)
		{
			return;
		}
		if (ReflectionDisabled)
		{
			// The shader declares t9/t10 unconditionally, so the two descriptors must still be valid:
			// 1x1 neutrals, and waterEdge.y = 0 keeps the shader off them (the engine's #else arm at
			// water_ocean.fx:429).
			_reflectionColorFallback?.Dispose();
			_reflectionDepthFallback?.Dispose();
			_reflectionColorFallback = Placeholder2D("reflection-colour", "planar reflection not created; waterEdge.y = 0 keeps the shader off it", new byte[8], 1, 1, Format.R16G16B16A16_Float, false, 8);
			_reflectionDepthFallback = Placeholder2D("reflection-depth", "planar reflection not created; waterEdge.y = 0 keeps the shader off it", [0, 0, 0x80, 0x3F], 1, 1, Format.R32_Float, false, 4);
			_water.WriteReflectionSrvs(_srvHeap, _reflectionColorFallback, _reflectionDepthFallback, 1);
			_water.SetReflectionBound(false);
			Log.Omission("RO-WATER", "water.reflection.disabled",
				"ISLAND_NO_WATER_REFLECTION=1 (diagnostic): RT_REFLECTION_MAP_COLOR/_DEPTH/_TEMP are not created, the mirrored terrain render does not run and t9/t10 are 1x1 neutrals, so the water keeps the sky-scattering reflection (water_ocean.fx:429, the #else arm); this is the A/B arm, not a rendering option");
			return;
		}
		// tWaterReflection runs from its compiled variant (data/shaders/fx/water_reflection.fx, the .fxo whose hash2 is
		// that file's MD5 and whose globals match this device); no source is compiled for it.
		(IslandEditor.Formats.Effects.FxoDocument Document, IslandEditor.Formats.Effects.FxoEffectFile Effect, string Path)? reflectionEffect =
			(ShippedArchive ?? _shippedSource) is { } reflectionSource ? LoadSingleVariant(reflectionSource, "water_reflection") : null;
		if (reflectionEffect == null)
		{
			Log.NotFound("NF-WATER", "water.reflection.effect", "planar reflection: no compiled water_reflection.fx variant for this device (no archive source, or not exactly one local define set), so tWaterReflection cannot run");
		}
		else
		{
			Console.WriteLine($"reflection blur: tWaterReflection from {System.IO.Path.GetFileName(reflectionEffect.Value.Path)} (compiled vsWaterReflection/psWaterReflection, sbWaterReflection)");
		}
		// The reflection targets are the back buffer multiplied by settings+0xf0, which the Water tier
		// applier 0x14f8dc270 writes as 0.5 / 0.5 / 1.0 (WaterQuality.ReflectionScale). Rendering them
		// at half resolution on tiers 0/1 is the engine's own saving, not a viewer shortcut.
		float reflectionScale = WaterQuality.ReflectionScale(WaterQuality.Tier);
		int reflectionWidth = Math.Max(1, (int)MathF.Round(_width * reflectionScale));
		int reflectionHeight = Math.Max(1, (int)MathF.Round(_height * reflectionScale));
		Console.WriteLine(
			$"reflection targets: {reflectionWidth}x{reflectionHeight} = back buffer {_width}x{_height} x {reflectionScale:0.##}"
			+ (WaterQuality.Tier is { } waterTier
				? $" (Water tier {waterTier}, settings+0xf0 from 0x14f8dc270)"
				: " (no engine.ini preset: the captured +0xf0 = 1.0 is kept)"));
		_reflection = new ReflectionPass(_device, reflectionWidth, reflectionHeight, reflectionEffect?.Document, reflectionEffect?.Effect);
		if (!_reflection.Ready)
		{
			_reflection.Dispose();
			_reflection = null;
			_reflectionColorFallback?.Dispose();
			_reflectionDepthFallback?.Dispose();
			_reflectionColorFallback = Placeholder2D("reflection-colour", "planar reflection not created; waterEdge.y = 0 keeps the shader off it", new byte[8], 1, 1, Format.R16G16B16A16_Float, false, 8);
			_reflectionDepthFallback = Placeholder2D("reflection-depth", "planar reflection not created; waterEdge.y = 0 keeps the shader off it", [0, 0, 0x80, 0x3F], 1, 1, Format.R32_Float, false, 4);
			_water.WriteReflectionSrvs(_srvHeap, _reflectionColorFallback, _reflectionDepthFallback, 1);
			_water.SetReflectionBound(false);
			Log.Omission("RO-WATER", "water.reflection.targets",
				"the planar reflection targets could not be created, so the mirrored terrain render does not run and the water keeps the sky-scattering reflection (water_ocean.fx:429)");
			return;
		}
		_water.WriteReflectionSrvs(_srvHeap, _reflection.Color!, _reflection.Depth!, ReflectionPass.MipCount);
		_water.SetReflectionBound(true);
		Console.WriteLine(
			$"reflection pass: terrain only, into RT_REFLECTION_MAP_COLOR (mip 0 = {_width}x{_height}) through the mirrored camera about y = {ReflectionCamera.MirrorHeight}, "
			+ "then psWaterReflection at cMipMapLevel 0.0 -> temp mip 1 -> colour mip 1 and 1.0 -> temp mip 2 -> colour mip 2 (CopyTextureRegion, no resample); "
			+ "the ocean samples the COLOUR map at t9 with LOD = roughness (1.0..2.25) and its depth at t10 (engine register not measured: this port's choice). "
			+ "Content: the terrain is the only stage that drew in all 15 captured frames, so model/prop/cloth/particle reflection is not drawn; "
			+ "the shipped cull pair (terrain.fxh:2296-2297) is covered by the terrain PSO's CullNone; CROP() is skipped because the water target is uncropped (cViewportCropFactor = (1,1)); "
			+ "DecompressLDR is the identity because the map is RGBA16F and the terrain writes it through the same LDR_COMPRESS_FACTOR = 1.0 as the main target");
		// The engine packs the mirrored eye into cbCamera for this draw (cCamPosition.y = -eye.y);
		// cbTerrainRenderParams and the geometry are untouched (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN §5.6.2)).
		Console.WriteLine(
			$"reflection pass: cbCamera for the reflection draw = the main block with cCamPosition.y negated ({-_camera.Position.Y:0.####}) and the mirrored view-projection at b0[0..15]; "
			+ "cCamDirection is not read in this pass (the engine's jittered one there is a bug it never notices, since water is not drawn)");
	}

	private ID3D12Resource? _reflectionColorFallback;
	private ID3D12Resource? _reflectionDepthFallback;

	/// <summary>Recreates the targets after a resize and rewrites the two descriptors (same handles).</summary>
	private void ResizeReflection()
	{
		if (_reflection == null || _water == null)
		{
			return;
		}
		_reflection.CreateTargets(_width, _height);
		if (_reflection.Ready)
		{
			_water.WriteReflectionSrvs(_srvHeap, _reflection.Color!, _reflection.Depth!, ReflectionPass.MipCount);
			_water.SetReflectionBound(true);
		}
	}

	/// <summary>
	/// Records the engine's reflection pass: the mirrored camera, the full-size viewport, the terrain
	/// geometry with the frame's own constants and the reflection targets bound. Called from
	/// <c>RecordFrame</c> after the shadow and bake passes (the terrain PS reads the shadow map) and
	/// before the scene target is cleared, which is where the engine runs its pass 8.
	/// </summary>
	private void RecordReflectionPass()
	{
		if (_reflection == null || !_reflection.Ready)
		{
			return;
		}
		float aspect = (float)_width / _height;
		Matrix4x4 view = _camera.View();
		Matrix4x4 projection = _camera.Projection(aspect);
		(Matrix4x4 mirrorView, Matrix4x4 oblique, Matrix4x4 mirrorViewProjection, Vector4 plane) = ReflectionCamera.Build(view, projection, ReflectionCamera.MirrorHeight);
		ReflectionCamera.Report(_camera, view, mirrorView, oblique, plane);
		Vector4[] frustum = new Vector4[6];
		ExtractFrustum(mirrorViewProjection, frustum);
		_reflection.BeginTerrain(_commandList);
		// The frame-level binds happen after this pass (RecordFrame re-sets them for the opaque
		// phase), so the terrain signature's tables are bound here.
		_commandList.SetPipelineState(_reflectionTerrainPipeline ?? _terrainPipeline);
		_commandList.SetGraphicsRootSignature(_rootSignature);
		_commandList.SetDescriptorHeaps(_srvHeap);
		_commandList.SetGraphicsRootDescriptorTable(1, _srvHeap.GetGPUDescriptorHandleForHeapStart());
		if (_scatteringBuffer != null)
		{
			_commandList.SetGraphicsRootConstantBufferView(2, UploadScattering());
		}
		{
			uint tintIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			GpuDescriptorHandle tintCbv = _srvHeap.GetGPUDescriptorHandleForHeapStart();
			tintCbv.Ptr += (ulong)(tintIncrement * 23u);
			_commandList.SetGraphicsRootDescriptorTable(3, tintCbv);
		}
		float[] constants = BuildConstants(aspect, _lightDirection, mirrorViewProjection);
		// The engine's cbCamera for this pass negates the eye's y (cCamPosition = (x, -y, z)); the
		// terrain shading reads cCamPosition for its view vector, so the reflected surface is lit from
		// the reflected eye exactly as the engine's is.
		constants[33] = -_camera.Position.Y;
		_commandList.SetGraphicsRoot32BitConstants(0, constants, 0);
		DrawTerrainGeometry(frustum);
		// 117: the engine's reflection map carries the sky as well as the mirrored terrain (the water
		// reflects cSkyRenderTarget where its map has no geometry). Drawing the physical sky here is
		// what stops the sea's reflection being the black of 1800's neutral scattering block. The arm
		// is the session's render path, not the presence of the pass.
		if (_renderPath.Sky == SkyModel.PhysicalAtmosphere)
		{
			_renderPath.Require(RenderPathCapability.PhysicalAtmosphereSky);
			if (_physicalSkyPass is { IsReady: true })
			{
				Matrix4x4.Invert(mirrorViewProjection, out Matrix4x4 inverseMirrorViewProjection);
				_physicalSkyPass.DrawReflection(_commandList, inverseMirrorViewProjection, _camera.Position, _camera.NearPlane, _camera.FarPlane, _frameIndex);
			}
		}
		_reflection.EndTerrain(_commandList);
	}

	/// <summary>Records the two blur draws and the two region copies into the colour map's mips.</summary>
	private void RecordReflectionBlur()
	{
		if (_reflection == null || !_reflection.Ready)
		{
			return;
		}
		_reflection.RecordBlurAndCopy(_commandList, _srvHeap);
	}

	/// <summary>
	/// Diagnostic (<c>ISLAND_WATER_REFLECTION_DUMP=&lt;png&gt;</c>): copies all three mips of the
	/// reflection colour map back and writes one PNG per mip, so "the pass drew the island, and the
	/// blur filled the mips the water samples" is a picture and not a claim. The copy runs on its own
	/// command list after the captured frame's fence, so the frame is unchanged. Half floats are
	/// clamped to [0,1] into the 8-bit file; each PNG's alpha channel is the map's own alpha, which is
	/// what the water weights the reflection by.
	/// </summary>
	private void DumpReflectionColor()
	{
		string? path = Environment.GetEnvironmentVariable("ISLAND_WATER_REFLECTION_DUMP");
		if (string.IsNullOrEmpty(path) || _reflection?.Color == null)
		{
			return;
		}
		ID3D12Resource color = _reflection.Color;
		ResourceDescription description = color.Description;
		int width = (int)description.Width;
		int height = (int)description.Height;
		const int mips = ReflectionPass.MipCount;
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[mips];
		uint[] rows = new uint[mips];
		ulong[] rowSizes = new ulong[mips];
		_device.GetCopyableFootprints(description, 0, mips, 0, footprints, rows, rowSizes, out ulong totalBytes);
		using ID3D12Resource readback = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Readback),
			HeapFlags.None,
			ResourceDescription.Buffer(totalBytes, ResourceFlags.None, 0),
			ResourceStates.CopyDest,
			null);
		_allocators[0].Reset();
		_commandList.Reset(_allocators[0], _terrainPipeline);
		_commandList.ResourceBarrierTransition(color, ResourceStates.PixelShaderResource, ResourceStates.CopySource, uint.MaxValue);
		for (int mip = 0; mip < mips; mip++)
		{
			_commandList.CopyTextureRegion(
				new TextureCopyLocation(readback, footprints[mip]),
				0,
				0,
				0,
				new TextureCopyLocation(color, (uint)mip),
				null);
		}
		_commandList.ResourceBarrierTransition(color, ResourceStates.CopySource, ResourceStates.PixelShaderResource, uint.MaxValue);
		_commandList.Close();
		_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
		_fenceValue++;
		_queue.Signal(_fence, _fenceValue);
		WaitForFenceValue(_fenceValue);
		Span<byte> mapped = readback.Map<byte>(0, (int)totalBytes);
		for (int mip = 0; mip < mips; mip++)
		{
			int mipWidth = Math.Max(1, width >> mip);
			int mipHeight = Math.Max(1, height >> mip);
			int rowPitch = (int)footprints[mip].Footprint.RowPitch;
			int offset = (int)footprints[mip].Offset;
			byte[] rgba = new byte[mipWidth * mipHeight * 4];
			int opaque = 0;
			for (int y = 0; y < mipHeight; y++)
			{
				ReadOnlySpan<byte> row = mapped.Slice(offset + (y * rowPitch), mipWidth * 8);
				for (int x = 0; x < mipWidth; x++)
				{
					float r = (float)BitConverter.UInt16BitsToHalf(BinaryPrimitives.ReadUInt16LittleEndian(row[(x * 8)..]));
					float g = (float)BitConverter.UInt16BitsToHalf(BinaryPrimitives.ReadUInt16LittleEndian(row[(x * 8 + 2)..]));
					float b = (float)BitConverter.UInt16BitsToHalf(BinaryPrimitives.ReadUInt16LittleEndian(row[(x * 8 + 4)..]));
					float a = (float)BitConverter.UInt16BitsToHalf(BinaryPrimitives.ReadUInt16LittleEndian(row[(x * 8 + 6)..]));
					int i = ((y * mipWidth) + x) * 4;
					rgba[i + 0] = (byte)Math.Clamp((int)MathF.Round(MathF.Pow(MathF.Max(r, 0f), 1f / 2.2f) * 255f), 0, 255);
					rgba[i + 1] = (byte)Math.Clamp((int)MathF.Round(MathF.Pow(MathF.Max(g, 0f), 1f / 2.2f) * 255f), 0, 255);
					rgba[i + 2] = (byte)Math.Clamp((int)MathF.Round(MathF.Pow(MathF.Max(b, 0f), 1f / 2.2f) * 255f), 0, 255);
					rgba[i + 3] = (byte)Math.Clamp((int)MathF.Round(a * 255f), 0, 255);
					if (a >= 0.001f)
					{
						opaque++;
					}
				}
			}
			string mipPath = mip == 0 ? path : Path.Combine(Path.GetDirectoryName(path) ?? ".", $"{Path.GetFileNameWithoutExtension(path)}-mip{mip}.png");
			PngWriter.Write(mipPath, mipWidth, mipHeight, rgba);
			Console.WriteLine($"reflection dump: RT_REFLECTION_MAP_COLOR mip {mip} {mipWidth}x{mipHeight}, {opaque:N0} of {mipWidth * mipHeight:N0} texel(s) with alpha >= 0.001 ({(double)opaque / (mipWidth * mipHeight):P1}) -> {mipPath}");
		}
		readback.Unmap(0, null);
	}
}
