using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Core.Data;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>Per-frame recording: constants, shadow pass, terrain/reflection draws, culling helpers, submit and screenshot.</summary>
public sealed partial class Dx12Viewer
{

	/// <summary>
	/// Draws the terrain geometry with whatever pipeline and constants are bound: the resident chunks
	/// inside <paramref name="frustum"/>, or the single whole-island buffer when the island is not chunked.
	/// Shared by the opaque terrain pass and the reflection pass.
	/// </summary>
	private void DrawTerrainGeometry(Vector4[] frustum)
	{
		_commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
		if (_chunks.Count == 0)
		{
			_commandList.IASetVertexBuffers(0, new VertexBufferView(_vertexBuffer.GPUVirtualAddress, (uint)(_vertexCount * TerrainVertex.Stride), TerrainVertex.Stride));
			_commandList.IASetIndexBuffer(_indexBuffer.GPUVirtualAddress, (uint)(_indexCount * 4), Format.R32_UInt);
			FrameStats.CountIndexedDraw(_indexCount, 1);
		_commandList.DrawIndexedInstanced(_indexCount, 1, 0, 0, 0);
			return;
		}
		foreach (ResidentChunk chunk in _resident.Values)
		{
			if (!SphereInFrustum(frustum, chunk.Center, chunk.Radius))
			{
				continue;
			}
			_commandList.IASetVertexBuffers(0, new VertexBufferView(chunk.VertexBuffer.GPUVirtualAddress, (uint)(chunk.VertexCount * TerrainVertex.Stride), TerrainVertex.Stride));
			_commandList.IASetIndexBuffer(chunk.IndexBuffer.GPUVirtualAddress, (uint)(chunk.IndexCount * 4), Format.R32_UInt);
			FrameStats.CountIndexedDraw(chunk.IndexCount, 1);
			_commandList.DrawIndexedInstanced(chunk.IndexCount, 1, 0, 0, 0);
		}
	}

	/// <summary>
	/// No camera-bound sun. The shipped ambient document's &lt;LightDirection&gt; is the sun for this
	/// viewer; the game's "Fix Sun Position" toggle is user state that is not in maindata, and the
	/// previously measured azimuth rule was a viewer value, so it is not applied.
	/// </summary>
	private static void UpdateCameraBoundLight()
	{
	}

	/// <summary>
	/// Extracts the six world-space frustum planes from a row-vector view-projection matrix
	/// (<c>clip = v * M</c>). Each plane is normalised so the sphere test is in world units.
	/// </summary>
	private static void ExtractFrustum(Matrix4x4 m, Span<Vector4> planes)
	{
		planes[0] = NormalizePlane(new Vector4(m.M11 + m.M14, m.M21 + m.M24, m.M31 + m.M34, m.M41 + m.M44)); // left
		planes[1] = NormalizePlane(new Vector4(m.M14 - m.M11, m.M24 - m.M21, m.M34 - m.M31, m.M44 - m.M41)); // right
		planes[2] = NormalizePlane(new Vector4(m.M12 + m.M14, m.M22 + m.M24, m.M32 + m.M34, m.M42 + m.M44)); // bottom
		planes[3] = NormalizePlane(new Vector4(m.M14 - m.M12, m.M24 - m.M22, m.M34 - m.M32, m.M44 - m.M42)); // top
		planes[4] = NormalizePlane(new Vector4(m.M13, m.M23, m.M33, m.M43)); // near
		planes[5] = NormalizePlane(new Vector4(m.M14 - m.M13, m.M24 - m.M23, m.M34 - m.M33, m.M44 - m.M43)); // far
	}

	private static Vector4 NormalizePlane(Vector4 plane)
	{
		float length = MathF.Sqrt(plane.X * plane.X + plane.Y * plane.Y + plane.Z * plane.Z);
		return length > 1e-8f ? plane / length : plane;
	}

	private static bool SphereInFrustum(ReadOnlySpan<Vector4> planes, Vector3 center, float radius)
	{
		for (int i = 0; i < planes.Length; i++)
		{
			Vector4 plane = planes[i];
			if (plane.X * center.X + plane.Y * center.Y + plane.Z * center.Z + plane.W < -radius)
			{
				return false;
			}
		}
		return true;
	}

	internal static void WriteMatrix(Span<float> target, int offset, Matrix4x4 matrix)
	{
		target[offset + 0] = matrix.M11;
		target[offset + 1] = matrix.M12;
		target[offset + 2] = matrix.M13;
		target[offset + 3] = matrix.M14;
		target[offset + 4] = matrix.M21;
		target[offset + 5] = matrix.M22;
		target[offset + 6] = matrix.M23;
		target[offset + 7] = matrix.M24;
		target[offset + 8] = matrix.M31;
		target[offset + 9] = matrix.M32;
		target[offset + 10] = matrix.M33;
		target[offset + 11] = matrix.M34;
		target[offset + 12] = matrix.M41;
		target[offset + 13] = matrix.M42;
		target[offset + 14] = matrix.M43;
		target[offset + 15] = matrix.M44;
	}

	private ID3D12Resource CreateUploadBuffer(ulong bytes) => GpuUpload.CreateBuffer(_device, bytes);

	private void PrepareReadback()
	{
		ResourceDescription description = _renderTargets[0].Description;
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		_footprint = footprints[0];
		_readbackBytes = totalBytes;
		_rowPitch = _footprint.Footprint.RowPitch;
		_readback = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Readback),
			HeapFlags.None,
			ResourceDescription.Buffer(totalBytes, ResourceFlags.None, 0),
			ResourceStates.CopyDest,
			null);
	}

	private float[] BuildConstants(float aspect, Vector3 lightOrColor, Matrix4x4? viewProjectionOverride = null)
	{
		Matrix4x4 matrix = viewProjectionOverride ?? _camera.ViewProjection(aspect);
		// 60 dwords: the 48 the terrain and water shaders declare plus the three cbPerFrame values the
		// sky scattering reads (constants.fxh:83/84/134). Root parameter 0 uploads all 60.
		float[] constants = new float[60];
		constants[0] = matrix.M11;
		constants[1] = matrix.M12;
		constants[2] = matrix.M13;
		constants[3] = matrix.M14;
		constants[4] = matrix.M21;
		constants[5] = matrix.M22;
		constants[6] = matrix.M23;
		constants[7] = matrix.M24;
		constants[8] = matrix.M31;
		constants[9] = matrix.M32;
		constants[10] = matrix.M33;
		constants[11] = matrix.M34;
		constants[12] = matrix.M41;
		constants[13] = matrix.M42;
		constants[14] = matrix.M43;
		constants[15] = matrix.M44;
		constants[16] = lightOrColor.X;
		constants[17] = lightOrColor.Y;
		constants[18] = lightOrColor.Z;
		// padding: 1 when the per-pixel material map and texture arrays are bound (t14..t22).
		constants[19] = _materialMapEnabled;
		// materialUvScale: on the per-pixel path it carries the grit (Slope, AlphaSharpness) pair;
		// on the baked-atlas path it stays the tint UV -> material UV ratio.
		constants[20] = _materialUvScale.X;
		constants[21] = _materialUvScale.Y;
		// padding2: material-map texels per world unit (worldXZ * this = material texel coord).
		constants[22] = _materialTexelScale.X;
		constants[23] = _materialTexelScale.Y;
		// cLgtAmbient / cLgtDiffuse do not depend on the light direction
		// (functions_pbr_lighting.fxh:54, functions_lighting_base.fxh:1005-1006), so a missing
		// <LightDirection> must not replace the colours the ambient document produced.
		constants[24] = _ambientShare.X;
		constants[25] = _ambientShare.Y;
		constants[26] = _ambientShare.Z;
		// padding3: MaterialIDBlockSize (2x2 texels per ID block).
		constants[27] = _materialBlockSize;
		constants[28] = _diffuseShare.X;
		constants[29] = _diffuseShare.Y;
		constants[30] = _diffuseShare.Z;
		// padding4: 1 / GritTiling, the grit layer's worldXZ UV scale (the set's own value).
		constants[31] = _gritTilingRec;
		Vector3 eye = _camera.Position;
		constants[32] = eye.X;
		constants[33] = eye.Y;
		constants[34] = eye.Z;
		constants[35] = _specCubeLog2; // cPrefilteredSpecCubeSizeLog2 (constants.fxh:135)
		// Post-effect tail constants: cDarkeningFactor (posteffect_aa_bloom.fx:461, proven 1.0 at
		// 0x141ee6030) and cGammaAdjust (functions.fxh:124, proven 1.0 in the render-target branch at
		// 0x141e678a0), then the two texture-bound flags.
		constants[36] = CDarkeningFactor;
		constants[37] = CGammaAdjust;
		constants[38] = _lutEnabled;
		constants[39] = _blueNoiseEnabled;
		constants[40] = _cliffTilingRec;
		constants[41] = _cliffSlope;
		constants[42] = _cliffSharpness;
		constants[43] = _toneMappingEnabled;
		constants[44] = _exposure;
		constants[45] = _toneMapMaxLinear;
		constants[46] = _toneMapWhite;
		// Texture-presence flags, not a light intensity: bit0 tint atlas, bit1 cliff normal,
		// bit2 grit layer. The shader reads this as a mask and never samples an unbound descriptor.
		uint textureFlags = 0u;
		if (_tintTexture != null)
		{
			textureFlags |= 1u;
		}
		if (_cliffTilingRec > 0f)
		{
			textureFlags |= 2u;
		}
		if (_gritTilingRec > 0f)
		{
			textureFlags |= 4u;
		}
		constants[47] = textureFlags;
		// Tail read only by the sky scattering: cTimeOfDay, cDayNight and cLgtDirectionUncapped.
		constants[48] = _timeOfDay.X;
		constants[49] = _timeOfDay.Y;
		constants[50] = _timeOfDay.Z;
		constants[51] = _timeOfDay.W;
		constants[52] = _dayNight.X;
		constants[53] = _dayNight.Y;
		constants[54] = _dayNight.Z;
		constants[55] = _dayNight.W;
		constants[56] = _cLgtDirection.X;
		constants[57] = _cLgtDirection.Y;
		constants[58] = _cLgtDirection.Z;
		constants[59] = _irradianceLerp;
		return constants;
	}

	private float[] BuildConstants(float aspect)
	{
		// The terrain pass uploads the light direction (PSMain's N·L); the water pass uploads the deep
		// water colour in the same field (water_ocean.fx:449 cWaterColorDeep).
		return BuildConstants(aspect, Vector3.Zero);
	}

	/// <summary>
	/// Runs the engine's shadow pass (docs/anno1800/ANNO1800-15-SHADOWS.md): fits the light-space AABB to the
	/// resident terrain chunks and the prop instances, renders them depth-only into
	/// <c>RT_SHADOW_DEPTH</c>, and leaves the map as a pixel-shader resource for this frame's
	/// terrain and prop draws. Called before the scene target is cleared.
	/// </summary>
	// Shadow-map cache (viewer rule). The map is fitted to the light direction and the drawn
	// geometry's light-space AABB, never to the camera (see the RenderOmission "shadow projection"),
	// so while the light, the resident terrain and the prop set are unchanged every frame redraws
	// the identical map: 36,209 props + 1.2M terrain triangles, 23 ms of GPU on benchmark_island.
	// It is redrawn whenever any input changes; the pixels are the same as redrawing every frame.
	private int _residencyGeneration;

	private bool _shadowCached;

	private Vector3 _shadowCachedLight;

	private int _shadowCachedGeneration = -1;

	private int _shadowCachedProps = -1;

	private int _shadowRedraws;

	private void DrawShadowPass()
	{
		if (_shadowPass is not { IsInitialized: true } || !_hasLight)
		{
			_shadowProjection = null;
			_shadowCached = false;
			return;
		}
		int propCount = _propScene?.Instances.Count ?? 0;
		if (_shadowCached && _shadowProjection != null
			&& _shadowCachedLight == _cLgtDirection
			&& _shadowCachedGeneration == _residencyGeneration
			&& _shadowCachedProps == propCount)
		{
			return;
		}
		_shadowCachedLight = _cLgtDirection;
		_shadowCachedGeneration = _residencyGeneration;
		_shadowCachedProps = propCount;
		_shadowCached = true;
		_shadowRedraws++;
		if (_shadowRedraws <= 3 || _shadowRedraws % 100 == 0)
		{
			Console.WriteLine($"shadow   map redrawn ({_shadowRedraws} time(s)): light ({_cLgtDirection.X:0.####}, {_cLgtDirection.Y:0.####}, {_cLgtDirection.Z:0.####}), residency generation {_residencyGeneration}, {propCount:N0} prop instance(s); reused until one of these changes (viewer cache rule)");
		}
		// _lightDirection is the TOWARD-light vector (Terrain.cs:91, negated from the shipped
		// <LightDirection>); the shadow pass fits its light view along the direction the light
		// TRAVELS, which is _cLgtDirection (the shipped vector, functions_lighting_base.fxh:1006).
		// Passing _lightDirection here built the light view from below the terrain, so every
		// caster/receiver pair was inverted.
		Matrix4x4 lightView = ShadowPass.LightView(_cLgtDirection);
		Vector3 min = new(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
		Vector3 max = new(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
		bool any = false;
		foreach (ResidentChunk chunk in _resident.Values)
		{
			AccumulateLightBounds(ref min, ref max, lightView, chunk.Center, chunk.Radius, ref any);
		}
		if (_propScene != null)
		{
			int boundsIndex = -1;
			foreach (IslandPropInstance instance in _propScene.Instances)
			{
				boundsIndex++;
				// technique PropShadow in prop_decal.fx:339-342 is empty: a decal casts no shadow.
				if (!_propMeshByModel.TryGetValue(instance.FileIndex, out PropGpuMesh? mesh) || mesh.PropType == DecalPropType)
				{
					continue;
				}
				if (!float.IsFinite(instance.Scale.X) || !float.IsFinite(instance.Scale.Y) || !float.IsFinite(instance.Scale.Z))
				{
					continue;
				}
				Vector3 instanceScale = new(instance.Scale.X, instance.Scale.Y, instance.Scale.Z);
				Vector3 instancePosition = new(instance.Position.X, instance.Position.Y, instance.Position.Z);
				Matrix4x4 world = Matrix4x4.CreateScale(instanceScale)
					* Matrix4x4.CreateFromQuaternion(instance.Rotation)
					* Matrix4x4.CreateTranslation(instancePosition);
				(Vector3 center, float radius) = PropCullSphere(boundsIndex, instance, mesh, world);
				AccumulateLightBounds(ref min, ref max, lightView, center, radius, ref any);
			}
		}
		if (!any)
		{
			_shadowProjection = null;
			return;
		}
		// A small pad keeps a caster whose bounding sphere touches the fitted edge inside the map.
		Vector3 pad = (max - min) * 0.01f;
		min -= pad;
		max += pad;
		_shadowProjection = ShadowPass.BuildProjection(_cLgtDirection, min, max);
		_shadowPass.BeginPass(_commandList, _shadowProjection.Value.LightViewProjection);
		foreach (ResidentChunk chunk in _resident.Values)
		{
			_shadowPass.DrawTerrain(
				_commandList,
				chunk.VertexBuffer.GPUVirtualAddress,
				(uint)(chunk.VertexCount * TerrainVertex.Stride),
				chunk.IndexBuffer.GPUVirtualAddress,
				chunk.IndexCount);
		}
		// The engine's Z pre-pass order is Terrain, CutOut, Model, Props (0x141c389b0). The cut-out
		// mark/clear must see the terrain depth only; a prop above a terrain hole would otherwise block
		// the mark. ResumeAfterExternalDraw restores this pass' root signature before the props.
		DrawCutoutShadows();
		_shadowPass.ResumeAfterExternalDraw(_commandList);
		if (_propScene != null && _props.SrvHeap != null)
		{
			foreach (IslandPropInstance instance in _propScene.Instances)
			{
				// technique PropShadow in prop_decal.fx:339-342 is empty: a decal casts no shadow.
				if (!_propMeshByModel.TryGetValue(instance.FileIndex, out PropGpuMesh? mesh) || mesh.PropType == DecalPropType)
				{
					continue;
				}
				if (!float.IsFinite(instance.Scale.X) || !float.IsFinite(instance.Scale.Y) || !float.IsFinite(instance.Scale.Z))
				{
					continue;
				}
				Vector3 instanceScale = new(instance.Scale.X, instance.Scale.Y, instance.Scale.Z);
				Vector3 instancePosition = new(instance.Position.X, instance.Position.Y, instance.Position.Z);
				Matrix4x4 world = Matrix4x4.CreateScale(instanceScale)
					* Matrix4x4.CreateFromQuaternion(instance.Rotation)
					* Matrix4x4.CreateTranslation(instancePosition);
				uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
				GpuDescriptorHandle diffuse = _props.SrvHeap.GetGPUDescriptorHandleForHeapStart();
				// TextureIndex is -1 for a mesh whose material resolved no diffuse. (uint)(-1) put the
				// handle ~4 billion descriptors past the heap: undefined in release, and the debug layer
				// stops the process (SEHException in SetGraphicsRootDescriptorTable on
				// moderate_3rdparty06_01). With no diffuse there is no alpha to cut out with, so the
				// caster is drawn opaque.
				bool hasDiffuse = mesh.TextureIndex >= 0;
				if (hasDiffuse)
				{
					diffuse.Ptr += (ulong)(increment * (uint)mesh.TextureIndex);
				}
				GpuDescriptorHandle heightGpu = _props.SrvHeap.GetGPUDescriptorHandleForHeapStart();
				if (_props.HeightDescriptor >= 0)
				{
					heightGpu.Ptr += (ulong)(increment * (uint)_props.HeightDescriptor);
				}
				if (mesh.VertexColouredAdapt && _terrainAdaptShadowReported.Add(mesh))
				{
					// The shadow pass' prop layout has no model vertex colour, so the vertex-coloured lerp
					// cannot run there; the caster takes the same arm without the lerp and says so.
					Log.Omission("RO-TERRAIN-ADAPT-VARIANT", "placement.terrain-adapt.shadow",
						$"shadow terrain adaption: {System.IO.Path.GetFileName(_propScene!.Models[instance.FileIndex].DeclaredPath)} requests VERTEX_COLORED_TERRAIN_ADAPTION; the shadow vertex layout has no model vertex colour, so the caster takes the {(mesh.ShadowTerrainAdaptMode == PropConstantLayout.TerrainAdaptAbsolute ? "absolute" : "relative")} arm without the 1 - Color.r lerp");
				}
				_shadowPass.DrawProps(
					_commandList,
					mesh.VertexBuffer.GPUVirtualAddress,
					(uint)(mesh.VertexCount * ShadowPass.PropVertexStride),
					mesh.IndexBuffer.GPUVirtualAddress,
					mesh.IndexCount,
					world,
					hasDiffuse ? mesh.ShadowAlphaRef : -1f,
					_props.SrvHeap,
					diffuse,
					heightGpu,
					_propHeightBound
						? mesh.FromPropDocument
							? (instance.AdaptTerrainHeight ? PropConstantLayout.TerrainAdaptRelative : PropConstantLayout.TerrainAdaptNone)
							: mesh.ShadowTerrainAdaptMode
						: PropConstantLayout.TerrainAdaptNone,
					instance.Position.Y,
					_heightRecX,
					_heightRecZ);
			}
		}
		_shadowPass.EndPass();
	}

	private static void AccumulateLightBounds(ref Vector3 min, ref Vector3 max, Matrix4x4 lightView, Vector3 center, float radius, ref bool any)
	{
		if (!float.IsFinite(radius) || radius <= 0f || !float.IsFinite(center.X) || !float.IsFinite(center.Y) || !float.IsFinite(center.Z))
		{
			return;
		}
		Vector3 lightCenter = Vector3.Transform(center, lightView);
		Vector3 low = lightCenter - new Vector3(radius);
		Vector3 high = lightCenter + new Vector3(radius);
		min = Vector3.Min(min, low);
		max = Vector3.Max(max, high);
		any = true;
	}

	private void RecordFrame(bool screenshot, bool readback = false)
	{
		// The only frame-timing hook in this file: FrameStats accumulates the frame's interval and the
		// CPU time of its named stages, and prints one line every 120 frames (Rendering/FrameStats.cs).
		FrameStats.FrameBegin();
		// Anno 117 renders on the game clock's game time (speed-scaled, 100 ms ticks, pausable); 1800
		// keeps the viewer wall clock. See Dx12Viewer.AdvanceGameClock117 / GameClock117.
		AdvanceGameClock117();
		// This slot's GPU timestamps are final now: every caller waits on _frameFenceValues[frameIndex]
		// before RecordFrame, and that fence covers the resolve this method recorded for the slot, so
		// the map below never waits on the GPU (Rendering/GpuTimers.cs).
		_gpu.Retire(_frameIndex);
		readback |= screenshot;
		// Node normal pages near the camera: built and uploaded before this frame's list is recorded
		// (UpdatePageNormals submits its own copy through allocator 0 and waits for it).
		UpdatePageNormals();
		ID3D12CommandAllocator allocator = _allocators[_frameIndex];
		allocator.Reset();
		_commandList.Reset(allocator, _terrainPipeline);
		// Timestamps are recorded into this frame's own command list, i.e. the main DIRECT queue's
		// timeline. The shadow and reflection passes below record into the same list, so their marks
		// are comparable with every other mark; nothing on the copy queue is ever marked.
		_gpu.BeginFrame(_commandList, _frameIndex);
		_gpu.Mark(GpuMark.FrameStart);

		// Residency and the shadow pass run before the scene target is touched: the shadow map is its
		// own depth-only target, and the terrain/prop draws below read it as an SRV.
		UpdateResidency(_camera.Position);
		UpdateCameraBoundLight();
		// Two passes that run before the scene target is touched. The engine wraps one pass at a time
		// (BeginTerrainTechniquePass / EndTerrainTechniquePass), so a set per phase is the faithful
		// shape; the frame-level setup between sets stays in this method.
		_shippedFrameSerial++;
		TechniqueSet setup = new("frame.setup");
		setup.Add(new DelegatePass("shadow", () =>
		{
			DrawShadowPass();
			_gpu.Mark(GpuMark.Shadow);
			return true;
		}));
		setup.Add(new DelegatePass("terrain-bake-shipped", () =>
		{
			ShippedBakeFrame(screenshot);
			_gpu.Mark(GpuMark.TerrainBakeShipped);
			return true;
		}));
		setup.Add(new DelegatePass("terrain-bake", () =>
		{
			BakeFrame(screenshot);
			_gpu.Mark(GpuMark.TerrainBake);
			return true;
		}));
		_framePasses.Run(setup);

		// The engine's pass 8 - "Model/Prop/Terrain/Cloth/Particle Reflection" - draws into
		// RT_REFLECTION_MAP_COLOR/_DEPTH through the mirrored camera (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN)
		// §5.6.1). It runs after the shadow pass, whose map the terrain PS reads, and before the scene
		// target is touched; only the terrain stage has content in the captures.
		RecordReflections();

		// The opaque phase renders into the scene colour target, not the back buffer: that target is
		// the engine's g_ColorInput (default.pfx:7), which the bloom bright pass and the combine read.
		// The back buffer is only touched by the combine pass at the end of the frame.
		(CpuDescriptorHandle rtv, CpuDescriptorHandle dsv) = BindSceneTarget();

		(float aspect, Matrix4x4 viewProjection, Vector4[] frustum) = SetSceneDrawState();
		// The opaque phase is a technique set: the engine indexes a set's pass vector and runs each
		// pass's Begin/End (docs/anno1800/ANNO1800-06-SHADERS-FXO.md). Order is execution order, so this is the
		// same sequence the inline code ran — the phases are now nameable and replaceable.
		TechniqueSet opaque = new("frame.opaque");
		opaque.Add(new DelegatePass("terrain", () =>
		{
			if (ShippedTerrainActive)
			{
				// The game's own terrain effect replaces the viewer's terrain draw (ISLAND_SHIPPED_TERRAIN=1).
				DrawShippedTerrain(aspect, viewProjection, rtv, dsv);
				_gpu.Mark(GpuMark.OpaqueTerrain);
				return true;
			}
			_commandList.SetPipelineState(_terrainPipeline);
			_commandList.SetGraphicsRoot32BitConstants(0, BuildConstants(aspect, _lightDirection), 0);
			DrawTerrainGeometry(frustum);
			// The viewer terrain has no depth pre-pass, so its colour is already written: the cutout still marks the
			// stencil the ocean tests and clears the depth the props/model water test against (Dx12Viewer.Cutout).
			if (DrawCutoutVolumes(aspect, viewProjection, dsv))
			{
				ReportViewerTerrainCutout();
				_commandList.OMSetRenderTargets(rtv, dsv);
				RestoreViewerRoot();
			}
			_gpu.Mark(GpuMark.OpaqueTerrain);
			return true;
		}));
		// Engine order: Terrain, Decals before Streets, Streets, Decals after Streets, Models, Props (ANNO1800-16-RENDERER-CORE.md
		// rows 28-34). The viewer has no street pass, so the compiled decal_pbr Terrain decals draw here in one pass.
		opaque.Add(new DelegatePass("decals", () =>
		{
			DrawShippedDecals(aspect, viewProjection, frustum, rtv, dsv);
			return true;
		}));
		opaque.Add(new DelegatePass("props", () =>
		{
			if (_propMeshByModel.Count > 0)
			{
				DrawProps(viewProjection, frustum, screenshot);
				// ShaderID 8 MODEL parts queued by DrawProps, on the compiled model_pbr ModelDefault/sbModel.
				DrawShippedModelPbr(aspect, viewProjection, rtv, dsv);
				// ShaderID 0 CLOTH parts, compiled cloth.fx Default technique at their rest pose (RO-CLOTH: simulation absent).
				DrawShippedCloth(aspect, viewProjection, rtv, dsv);
			}
			_gpu.Mark(GpuMark.OpaqueProps);
			return true;
		}));
		opaque.Add(new DelegatePass("failure-markers", () =>
		{
			if (FailureMarkers.Enabled)
			{
				FailureMarkers.ReportOmission();
				DrawFailureMarkers(viewProjection, frustum);
			}
			_gpu.Mark(GpuMark.FailureMarkers);
			return true;
		}));
		_framePasses.Run(opaque);

		// Sky after the opaque terrain and props, before water: the engine's pass 2 sub-pass 13
		// "Sky (after opaque)" sits immediately before "Transparent Models before Water", and the
		// water passes (0x10, 3) come after it (0x141c389b0; docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 4).
		// The sky model is the session's render path (_renderPath.Sky), not whichever pass happened to
		// initialise; IsReady only says the chosen pass came up (a failed pipeline must not draw).
		DrawSky(viewProjection);

		// The water surface: the engine's ocean passes (0x10, 3) come after "Sky (after opaque)"
		// (0x141c389b0, docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md section 4). The pass reads the
		// scene depth as cDepthBufferCopy and writes the WATER_STENCIL_REF bit into the frame depth, so
		// the depth is copied first and the frame DSV is bound for the draws (a DSV and an SRV on one
		// resource at the same time is invalid).
		RecordWaterPasses(rtv, dsv, aspect, viewProjection);

		DrawDecalsAndWaterfalls(viewProjection, frustum, screenshot);

		// Eye adaptation (eye_adaptation.fx via 0x141ee8780, called from FUN_141ee6030 at 0x141c39880):
		// the histogram chain runs after the opaque/water passes and before the bloom chain, so
		// cExposureBuffer[0] is final when the combine multiplies it (posteffect_aa_bloom.fx:412).
		// The engine's SSRCopy (posteffect_ssr.fx csSSRCopyDefault): this frame's colour/depth for next frame's inland SSR.
		RecordShippedSsrCopy();
		ResolveMsaaTarget();

		// 117's aerial perspective runs on the finished scene (opaque + sky + water), before eye
		// adaptation reads it: fx/environment.fx:3180-3194 ComputeAtmosphereEnd. Doing it here rather
		// than before the sky is what lets the sea's far field - most of a downward-looking frame, and
		// the region the water shader leaves black because it has no sky cube to reflect - take the
		// atmosphere's in-scatter. The 1800 path has no such pass: there the scattering is
		// cbScattering, applied by the forward shaders themselves. Which of the two runs is the
		// session's render path, never the presence of a pass object.
		if (_renderPath.Haze == HazeModel.AerialPerspective
			&& _aerialPerspectivePass is { IsReady: true } && _physicalAtmosphere != null && _sceneColorCopy != null
			&& _depthCopy != null)
		{
			RecordAerialPerspective(rtv, dsv, viewProjection);
		}
		_gpu.Mark(GpuMark.AerialPerspective);
		RunEyeAdaptation();
		_gpu.Mark(GpuMark.EyeAdaptation);

		// default.pfx:12-41: the bloom chain and the combine run immediately after the water passes,
		// i.e. before every optional post effect and before ColorGrade (default.pfx:130-137). The
		// combine also owns the whole post tail (tone map, dither, gamma, LUT), so it is the last
		// thing that touches scene colour.
		TechniqueSet post = new("frame.post");
		post.Add(new DelegatePass("bloom-combine", () =>
		{
			DrawPostEffects();
			return true;
		}));
		_framePasses.Run(post);
		_gpu.Mark(GpuMark.Post);
		// Resolve after the last mark, inside the frame's own list: the copy is on the same GPU
		// timeline and the numbers are final once this frame's fence completes.
		_gpu.Resolve();

		// Keep the interactive diagnostics on the live window, never in a screenshot artifact,
		// unless --overlay-in-screenshot (or --shortcuts) asked for the overlay in the image.
		if (!readback || OverlayInScreenshot)
		{
			DrawTextOverlay();
		}

		CopyFrameOutput(readback);

		_commandList.Close();
		_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
		FrameStats.FrameEnd();
	}

	/// <summary>
	/// Binds the frame's viewport, root signature/heap/descriptors and cbScattering/tint blocks, then
	/// derives the camera aspect, view-projection and frustum and updates node selection. The
	/// SceneSetup GPU mark stays inside.
	/// </summary>
	private (float Aspect, Matrix4x4 ViewProjection, Vector4[] Frustum) SetSceneDrawState()
	{
		_commandList.RSSetViewport(new Viewport(0, 0, _width, _height, 0f, 1f));
		_commandList.RSSetScissorRects([new RawRect(0, 0, _width, _height)]);
		_commandList.SetGraphicsRootSignature(_rootSignature);
		_commandList.SetDescriptorHeaps(_srvHeap);
		_commandList.SetGraphicsRootDescriptorTable(1, _srvHeap.GetGPUDescriptorHandleForHeapStart());
		// Root parameter 2 is cbScattering (b2). Every shader compiled from ShaderSource declares that
		// block - the terrain and water pixel shaders run the scattering too - so it is written and
		// bound once here, before the first draw of the frame.
		if (_scatteringBuffer != null)
		{
			_commandList.SetGraphicsRootConstantBufferView(2, UploadScattering());
		}
		// Root parameter 3 is the tint colour CBV at descriptor 23. The values came from the
		// shipped functions.fxh, not from the shader.
		{
			uint tintIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			GpuDescriptorHandle tintCbv = _srvHeap.GetGPUDescriptorHandleForHeapStart();
			tintCbv.Ptr += (ulong)(tintIncrement * 23u);
			_commandList.SetGraphicsRootDescriptorTable(3, tintCbv);
		}
		float aspect = (float)_width / _height;
		Matrix4x4 viewProjection = _camera.ViewProjection(aspect);
		// An array, not stackalloc: the pass list below is built from closures and a lambda cannot
		// capture a ref struct. Six planes per frame is 96 bytes.
		Vector4[] frustum = new Vector4[6];
		ExtractFrustum(viewProjection, frustum);
		UpdateNodeSelection(viewProjection);
		_gpu.Mark(GpuMark.SceneSetup);
		return (aspect, viewProjection, frustum);
	}

	/// <summary>
	/// Binds the scene colour/depth target for the frame, selecting the MSAA RTV when multisampling
	/// is active, and clears both planes. Returns the handles the later phases draw with.
	/// </summary>
	private (CpuDescriptorHandle Rtv, CpuDescriptorHandle Dsv) BindSceneTarget()
	{
		if (_sceneColor == null || _post.RtvHeap == null)
		{
			throw new InvalidOperationException("the scene colour target was not created");
		}
		CpuDescriptorHandle rtv = _post.RtvHeap.GetCPUDescriptorHandleForHeapStart();
		if (_msaaColor != null)
		{
			// Hardware MSAA (ENGINE-ANTIALIASING.md): the scene is drawn into the multisampled target and
			// resolved into _sceneColor after the water, before eye adaptation and bloom read it.
			DescriptorTable.Advance(ref rtv, _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView), 4);
		}
		else
		{
			Transition(_sceneColor, ref _sceneColorState, ResourceStates.RenderTarget);
		}
		CpuDescriptorHandle dsv = _dsvHeap.GetCPUDescriptorHandleForHeapStart();
		_commandList.OMSetRenderTargets(rtv, dsv);
		_commandList.ClearRenderTargetView(rtv, ClearColor);
		// Depth and stencil: the stencil plane carries WATER_STENCIL_REF (bit 2), which the water writes
		// and the decal effect tests (prop_decal.fx:317-334). It is cleared every frame, or a pixel the
		// previous frame's water covered would keep the bit after the water moves off it.
		_commandList.ClearDepthStencilView(dsv, ClearFlags.Depth | ClearFlags.Stencil, 1f, 0);
		return (rtv, dsv);
	}

	/// <summary>
	/// The decal pass (water-stencil-gated props plus the ungated terrain decals) and the waterfall
	/// particles that follow the transparent props. Both GPU marks stay inside.
	/// </summary>
	private void DrawDecalsAndWaterfalls(Matrix4x4 viewProjection, Vector4[] frustum, bool screenshot)
	{
		// The Decal effect tests the water stencil bit (prop_decal.fx:317-334: EQUAL, ref 4, mask 4, all
		// operations KEEP, ZWriteEnable FALSE), which the water passes above wrote. The reference is set
		// here because it is per-draw state, not a PSO field. The .cfg terrain decals keep the ungated
		// PSO: the engine bakes those into the terrain (TerrainBakeDecal) and never runs them through
		// prop_decal.fx, so the water bit must not reject them.
		// Diagnostic ISLAND_NO_DECALS=1: skip the decal pass (A/B arm for the decal-over-water check).
		if (_propMeshByModel.Count > 0 && !ViewerSwitches.NoDecals)
		{
			_commandList.OMSetStencilRef((uint)(_water?.Stencil ?? WaterStencil.Anno1800).WaterRef);
			DrawProps(viewProjection, frustum, screenshot, decalPass: true);
			ReportDecalStencil();
		}
		_gpu.Mark(GpuMark.Decals);
		// The engine's "Particles After Transparent" pass: the waterfalls draw after the water and the
		// transparent props, into the scene colour with the depth test on and depth write off
		// (ENGINE-WATERFALLS §6.3). The depth target is already bound as a DSV here.
		DrawWaterfalls(_commandList, viewProjection, _frameIndex);
		_gpu.Mark(GpuMark.Waterfalls);
	}

	/// <summary>
	/// Copies or presents the finished frame: readback texture, WPF shared texture, or the swap
	/// chain. The three arms are mutually exclusive and each leaves its resources in the state the
	/// next frame expects.
	/// </summary>
	private void CopyFrameOutput(bool readback)
	{
		if (readback)
		{
			ID3D12Resource backBuffer = _renderTargets[_frameIndex];
			_commandList.ResourceBarrierTransition(backBuffer, ResourceStates.RenderTarget, ResourceStates.CopySource);
			_commandList.CopyTextureRegion(
				new TextureCopyLocation(_readback!, _footprint),
				0,
				0,
				0,
				new TextureCopyLocation(backBuffer, 0),
				null);
			_commandList.ResourceBarrierTransition(backBuffer, ResourceStates.CopySource, ResourceStates.Present);
		}
		else if (_presenter != null)
		{
			// WPF D3DImage bridge: copy the finished frame into the shared D3D12 texture for this
			// slot. The scene target returns to RENDER_TARGET, never to COMMON: the D3D12 docs call
			// out transitions to COMMON as a GPU cost ("excessive transitions to the common state
			// can dramatically slow down GPU performance"). Only the cross-API texture must be
			// COMMON, because D3D11 reads it.
			ID3D12Resource shared = _presenter.Shared12(_presentSlot);
			ID3D12Resource target = _renderTargets[_frameIndex];
			_commandList.ResourceBarrierTransition(target, ResourceStates.RenderTarget, ResourceStates.CopySource);
			_commandList.ResourceBarrierTransition(shared, ResourceStates.Common, ResourceStates.CopyDest);
			_commandList.CopyResource(shared, target);
			_commandList.ResourceBarrierTransition(shared, ResourceStates.CopyDest, ResourceStates.Common);
			_commandList.ResourceBarrierTransition(target, ResourceStates.CopySource, ResourceStates.RenderTarget);
		}
		else
		{
			_commandList.ResourceBarrierTransition(_renderTargets[_frameIndex], ResourceStates.RenderTarget, ResourceStates.Present);
		}
	}

	/// <summary>
	/// The planar reflection pass and its two blur copies, with their GPU marks. The marks stay
	/// inside so the timer order is unchanged.
	/// </summary>
	private void RecordReflections()
	{
		RecordReflectionPass();
		_gpu.Mark(GpuMark.ReflectionTerrain);
		// psWaterReflection x2 (cMipMapLevel 0.0 then 1.0) and the two region copies that land the
		// results in colour mips 1 and 2 - the temp map is scratch, never sampled by the water.
		RecordReflectionBlur();
		_gpu.Mark(GpuMark.ReflectionBlur);
	}

	/// <summary>
	/// Resolves the MSAA colour target into the scene colour and restores both resource states.
	/// The GPU mark stays inside so the timer order is unchanged.
	/// </summary>
	private void ResolveMsaaTarget()
	{
		if (_msaaColor != null)
		{
			_commandList.ResourceBarrierTransition(_msaaColor, ResourceStates.RenderTarget, ResourceStates.ResolveSource);
			Transition(_sceneColor!, ref _sceneColorState, ResourceStates.ResolveDest);
			_commandList.ResolveSubresource(_sceneColor!, 0, _msaaColor, 0, Format.R16G16B16A16_Float);
			_commandList.ResourceBarrierTransition(_msaaColor, ResourceStates.ResolveSource, ResourceStates.RenderTarget);
		}
		_gpu.Mark(GpuMark.MsaaResolve);
	}

	/// <summary>The session's sky model, drawn after the opaque pass and before the water; the GPU mark stays inside so the timer order is unchanged.</summary>
	private void DrawSky(Matrix4x4 viewProjection)
	{
		switch (_renderPath.Sky)
		{
			case SkyModel.ScatteringGraphs:
				if (_skyPass is { IsReady: true })
				{
					Matrix4x4.Invert(viewProjection, out Matrix4x4 inverseViewProjection);
					_skyPass.Draw(
						_commandList,
						viewProjection,
						inverseViewProjection,
						_camera.Position,
						_dayNight,
						_timeOfDay,
						_cLgtDirection,
						_scattering,
						_frameIndex);
				}
				break;
			case SkyModel.PhysicalAtmosphere:
				if (_physicalSkyPass is { IsReady: true })
				{
					// 117: csComputeSky on the document's <PhysicalAtmosphere>. Same depth rule as the 1800
					// pass - the sky sits at z = 0.99999 with ZFunc LESS - so the opaque pixels keep theirs.
					Matrix4x4.Invert(viewProjection, out Matrix4x4 inverseViewProjection);
					_physicalSkyPass.Draw(_commandList, inverseViewProjection, _camera.Position, _camera.NearPlane, _camera.FarPlane, _frameIndex);
				}
				break;
			default:
				throw new InvalidOperationException($"render path: {_renderPath.Game} declares no sky model");
		}
		_gpu.Mark(GpuMark.Sky);
	}

	/// <summary>The water phase: scene-colour/depth copies, the ocean spectrum, physical waves, the surface and river draws, and the descriptor rebind the decals/waterfalls expect. All transitions and GPU marks stay inside.</summary>
	private void RecordWaterPasses(CpuDescriptorHandle rtv, CpuDescriptorHandle dsv, float aspect, Matrix4x4 viewProjection)
	{
		if (_water is { HasWater: true })
		{
			// cColorBufferCopy (water_ocean.fx:488-489): the opaque scene colour before the water. With
			// MSAA the opaque phase drew into the multisampled target, so the copy is a resolve of it;
			// without MSAA it is a resource copy. The water cannot read the target it is rendering into,
			// which is why the engine has its own "Copy Default" pass (INVENTORY-1800 pass 43).
			// The inland SSR (frame 100367 events 9547-9646) traces the LAST frame's colour and depth, so it runs
			// before this frame's copies overwrite them.
			DrawShippedInlandSsr(aspect, viewProjection);
			CopySceneColourForWater();
			// cDepthBufferCopy (constants.fxh:302), the same "Copy Default" pass' depth half: the surface
			// samples it at t7, so the frame depth itself can stay a DSV for the draws below.
			CopyDepthForWater();
			// The surf step reads the live depth (it runs before the water draws and writes no stencil),
			// so the depth is in NON_PIXEL_SHADER_RESOURCE for the dispatches. The surf step is the
			// shipped order: depth prepass, surf dispatch, then the ocean draws (events 7794 / 9801 / 18847).
			// The RTV is re-set without a DSV here because a DSV bound while the same resource is
			// transitioned to a shader-read state is itself invalid.
			_commandList.OMSetRenderTargets(rtv);
			// End of the "Copy Default" half: the colour and depth copies the water samples.
			_gpu.Mark(GpuMark.WaterPrepare);
			// The ocean simulation runs on this frame's wave clock before the surface draw; the chain
			// leaves its three targets in PIXEL_SHADER_RESOURCE for the draw. Which chain runs is the
			// session's render path (_renderPath.Spectrum), never which object the loader built.
			switch (_renderPath.Spectrum)
			{
				case OceanSpectrumModel.ShippedDxbcChain:
					if (_oceanFft != null && _oceanFft.Record(_commandList, (float)(SceneSeconds * OceanFftConstants.WaveTimeScale)))
					{
						if (_oceanFftDispatches != _oceanFft.Dispatches)
						{
							_oceanFftDispatches = _oceanFft.Dispatches;
							Console.WriteLine($"water    fft frame: {_oceanFft.Dispatches} dispatch(es) at cWaveTime {(float)(SceneSeconds * OceanFftConstants.WaveTimeScale):0.####} (0.1 x scene seconds {SceneSeconds:0.###})");
						}
					}
					break;
				case OceanSpectrumModel.Spectrum117:
					if (_oceanWaves117 != null)
					{
						// The 117 path: the same cWaveTime drives the integration, whichever arm runs it
						// (the compute chain by default, the CPU transcription under ISLAND_OCEAN117_CPU=1).
						float waveClock117 = (float)(SceneSeconds * OceanFftConstants.WaveTimeScale);
						// The band-2 chain integrates the same wave clock; its map feeds the small-wave normal.
						_oceanWaves117Small?.Record(_commandList, waveClock117);
						if (_oceanWaves117.Record(_commandList, waveClock117))
						{
							if (_oceanFftDispatches != _oceanWaves117.Transforms)
							{
								_oceanFftDispatches = _oceanWaves117.Transforms;
								Console.WriteLine($"water    fft frame (117): {_oceanWaves117.Describe} at cWaveTime {(float)(SceneSeconds * OceanFftConstants.WaveTimeScale):0.####} (0.1 x scene seconds {SceneSeconds:0.###}), writing cLargeWaveDisplacementMap/GradientMap");
							}
						}
					}
					break;
				default:
					throw new InvalidOperationException($"render path: {_renderPath.Game} declares no ocean spectrum");
			}
			if (_physicalWaves != null)
			{
				_physicalWaves.Record(
					_commandList,
					_srvHeap,
					viewProjection,
					_camera.Projection(aspect),
					_camera.Position,
					_camera.Forward,
					_water.Footprint,
					new Vector2(_heightRecX, _heightRecZ),
					_propHeightBound,
					_water.FftDisplacementScale,
					_water.FftUvScale,
					_water.WaterInfosBound,
					_width,
					_height,
					SceneSeconds,
					_frameIndex);
				_water.SetPhysicalWaves(_physicalWaves.Origin!.Value, _physicalWaves.WrittenParity, true, _physicalWaves.InverseWorldSize);
				CountSurfStep(_physicalWaves.WrittenParity);
			}
			// End of the ocean simulation: the FFT chain's dispatches (1800) or the spectrum's compute
			// chain (117). Both are GPU spans on this timer; the 117 CPU arm (ISLAND_OCEAN117_CPU=1) is
			// CPU time and appears on the frame.stats line instead.
			_gpu.Mark(GpuMark.WaterSpectrum);
			// The water draws write the water stencil bit, so the frame depth goes back to DEPTH_WRITE and
			// its DSV is bound. The surface samples the copy made above, not this resource.
			_commandList.ResourceBarrierTransition(_depth, ResourceStates.NonPixelShaderResource, ResourceStates.DepthWrite);
			_commandList.OMSetRenderTargets(rtv, dsv);
			// The reflected sky's source is the session's render path: 117 reflects its own sky image
			// (the PhysicalSkyPS pass above), 1800 reflects cbScattering. The second argument is only
			// the physical precondition that those pixels were written this frame; it is not the
			// selector, which is why an 1800 session can never take the 117 arm.
			_water.SetSkyFromFrame(_renderPath.WaterSky, _physicalSkyPass is { IsReady: true });
			// The surface's input table is declared visible to EVERY stage (WaterPass's root
			// signature: vsWaterFFT reads the wave and height maps), so every descriptor in it must be
			// readable by the non-pixel stage too. The shadow map is left PIXEL_SHADER_RESOURCE by the
			// shadow pass and the colour copy is PIXEL by its own copy, so both are widened for the
			// water draws and put back afterwards: a PIXEL-only resource in that table is d3d12:538.
			ID3D12Resource? waterShadowMap = _shadowPass is { IsInitialized: true } ? _shadowPass.Map : null;
			ResourceStates bothStages = ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource;
			if (waterShadowMap != null)
			{
				_commandList.ResourceBarrierTransition(waterShadowMap, ResourceStates.PixelShaderResource, bothStages);
			}
			float[] waterCamera = BuildConstants(aspect, _water.DeepColour);
			bool shippedOcean = ShippedOceanActive;
			_water.Draw(
				_commandList,
				_srvHeap,
				waterCamera,
				viewProjection,
				_width,
				_height,
				_camera.FarPlane,
				_cLgtDirection,
				_camera.Forward,
				SceneSeconds,
				_scattering,
				_frameIndex,
				drawGeometry: !shippedOcean);
			if (shippedOcean)
			{
				if (!DrawShippedOceanSurface(aspect, viewProjection, rtv, dsv))
				{
					// The shipped pass stood down after the prep call; draw the port so the frame still has a sea.
					_water.Draw(
						_commandList,
						_srvHeap,
						waterCamera,
						viewProjection,
						_width,
						_height,
						_camera.FarPlane,
						_cLgtDirection,
						_camera.Forward,
						SceneSeconds,
						_scattering,
						_frameIndex);
				}
				else
				{
					// DrawRivers shares the port's root signature and PSOs and does not bind it itself;
					// the shipped surface left its own root bound, so restore the water pass root/table
					// (no geometry) before the river draws.
					_water.Draw(
						_commandList,
						_srvHeap,
						waterCamera,
						viewProjection,
						_width,
						_height,
						_camera.FarPlane,
						_cLgtDirection,
						_camera.Forward,
						SceneSeconds,
						_scattering,
						_frameIndex,
						drawGeometry: false);
				}
			}
			// The river ribbons share the ocean's constants and the depth copy; only the PSO, the stencil
			// reference and the input assembler change. Its two passes (clear the ocean's depth where the
			// water bit is set, then the ribbon) are issued inside.
			_gpu.Mark(GpuMark.WaterOcean);
			// Default (ISLAND_SHIPPED_INLAND=0 for the port): the engine's own inland passes (compiled RiverDefault/LakeDefault, GPU flow map)
			// replace the viewer's ported river shading.
			// Diagnostic only: ISLAND_SHIPPED_DIAG=noinland skips the inland draw so the frame shows what lies under the rivers.
			if (ShippedInlandActive && !ShippedDiag("noinland"))
			{
				DrawShippedInland(aspect, viewProjection, rtv, dsv);
				// The engine's "Render Water Effects" pass follows the water draws (pass 0x03, FUN_141d1ba30,
				// ANNO1800-WATER.md:195/211): it reads the depth and stencil the water just wrote.
				DrawShippedWaterEffects(rtv, dsv, viewProjection);
			}
			else if (!ShippedInlandActive && !ShippedInlandRequested)
			{
				// Opt-in A/B only (ISLAND_SHIPPED_INLAND=0): the viewer's ported river shading.
				_water.DrawRivers(_commandList);
			}
			else if (!ShippedInlandActive && !_inlandFallbackReported)
			{
				// The shipped inland pass did not build: nothing stands in for it.
				_inlandFallbackReported = true;
				Log.Omission("RO-WATER", "water.inland.inactive", "water    inland water: the shipped RiverDefault/LakeDefault passes are not active for this scene, so no river or lake surface is drawn (no ported stand-in)");
			}
			_gpu.Mark(GpuMark.WaterRivers);
			// Object water (ShaderID 7, model_water.fx) samples the same colour/depth copies as the inland pass.
			DrawShippedModelWater(aspect, viewProjection, rtv, dsv);
			// Glass (ShaderID 2 MODEL, model_glass.fx) is premultiplied-alpha blended over the finished opaque and water frame.
			DrawShippedModelGlass(aspect, viewProjection, rtv, dsv);
			// End of the water block's widened states: the decal/waterfall/post passes sample these two
			// as pixel shaders only, and the next frame's copy/resolve starts from PIXEL_SHADER_RESOURCE.
			if (waterShadowMap != null)
			{
				_commandList.ResourceBarrierTransition(waterShadowMap, bothStages, ResourceStates.PixelShaderResource);
			}
			if (_sceneColorCopy != null)
			{
				_commandList.ResourceBarrierTransition(_sceneColorCopy, bothStages, ResourceStates.PixelShaderResource);
			}
			// The depth is already DEPTH_WRITE for the decal and waterfall passes that follow.
			_commandList.SetGraphicsRootSignature(_rootSignature);
			_commandList.SetDescriptorHeaps(_srvHeap);
			_commandList.SetGraphicsRootDescriptorTable(1, _srvHeap.GetGPUDescriptorHandleForHeapStart());
			if (_scatteringBuffer != null)
			{
				_commandList.SetGraphicsRootConstantBufferView(2, UploadScattering());
			}
		}
	}

	/// <summary>Set once the inactive-shipped-inland omission has been printed.</summary>
	private bool _inlandFallbackReported;

	/// <summary>Set once <see cref="ReportDecalStencil"/> has printed its one-shot line.</summary>
	private bool _decalStencilReported;

	/// <summary>
	/// The one line about the decal pass' stencil gate: which state its PSO carries, which reference the
	/// phase sets, and how many decal instances of each kind the scene has. The two kinds are not the
	/// same thing in the engine: a <c>.prp</c> <c>Type=Decal</c> prop runs <c>prop_decal.fx</c> and is
	/// gated by the water bit, while a <c>.cfg</c> DECAL grid is baked into the terrain by
	/// <c>TerrainBakeDecal</c> and never reaches that state block, so the viewer draws it ungated.
	/// </summary>
	private void ReportDecalStencil()
	{
		if (_decalStencilReported || _propScene == null)
		{
			return;
		}
		_decalStencilReported = true;
		int effect = 0;
		int terrain = 0;
		foreach (IslandPropInstance instance in _propScene.Instances)
		{
			if (!_propMeshByModel.TryGetValue(instance.FileIndex, out PropGpuMesh? mesh) || mesh.PropType != DecalPropType)
			{
				continue;
			}
			if (mesh.TerrainDecal)
			{
				terrain++;
			}
			else
			{
				effect++;
			}
		}
		Log.Info("prop.decal.stencil",
			$"prop decal: {effect} shipped prop_decal.fx decal instance(s) draw with the shipped test (StencilEnable, StencilFunc EQUAL, StencilRef {( _water?.Stencil ?? WaterStencil.Anno1800).WaterRef}, StencilMask {( _water?.Stencil ?? WaterStencil.Anno1800).WaterRef}, fail/zfail/pass KEEP, ZWriteEnable FALSE, prop_decal.fx:317-334), so only the pixels the water marked with WATER_STENCIL_REF pass; {terrain} .cfg terrain decal(s) keep the ungated PSO because the engine bakes those into the terrain (TerrainBakeDecal) and never runs them through that state block");
	}

	/// <summary>
	/// 117's aerial perspective (see <see cref="AerialPerspectivePass"/>): copy the finished scene
	/// colour, read <c>cDepthBufferCopy</c> as the ray's end distance, and composite the atmosphere's
	/// transmittance and in-scatter over it. Runs with the scene colour as the only render target - the
	/// pass reads a depth image, so no DSV is bound - then hands the frame back the way it found it.
	/// </summary>
	private void RecordAerialPerspective(CpuDescriptorHandle rtv, CpuDescriptorHandle dsv, Matrix4x4 viewProjection)
	{
		// 117-only: throw with the capability's name if an 1800 session ever reaches this method.
		_renderPath.Require(RenderPathCapability.AerialPerspectiveHaze);
		// The pass writes the *resolved* colour target (heap slot 0): with MSAA the frame's rtv points
		// at the multisampled copy, which a single-sample pixel shader cannot write.
		CpuDescriptorHandle resolvedRtv = _post.RtvHeap!.GetCPUDescriptorHandleForHeapStart();
		// The pass writes the target it reads, so the scene colour is copied first, exactly as the
		// water pass's cColorBufferCopy does (CopySceneColourForWater).
		Transition(_sceneColor!, ref _sceneColorState, ResourceStates.CopySource);
		_commandList.ResourceBarrierTransition(_sceneColorCopy!, ResourceStates.PixelShaderResource, ResourceStates.CopyDest);
		_commandList.CopyResource(_sceneColorCopy!, _sceneColor!);
		_commandList.ResourceBarrierTransition(_sceneColorCopy!, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		Transition(_sceneColor!, ref _sceneColorState, ResourceStates.RenderTarget);

		// The ray's end distance is read from cDepthBufferCopy, the copy taken before the water draws
		// (CopyDepthForWater): the water now writes its own depth and the stencil into the frame target,
		// and the engine's post passes read the opaque depth copy, not the water surface. A pixel with no
		// depth over open water is the sea plane (ReflectionCamera.MirrorHeight), exactly as before.
		_commandList.OMSetRenderTargets(resolvedRtv);
		Matrix4x4.Invert(viewProjection, out Matrix4x4 inverseViewProjection);
		_aerialPerspectivePass!.Draw(
			_commandList,
			_sceneColorCopy!,
			_depthCopy!,
			inverseViewProjection,
			_camera.Position,
			_camera.NearPlane,
			_camera.FarPlane,
			// The sea plane the water pass draws is the engine's mirror plane (docs/anno1800/water/ANNO1800-WATER.md (old OCEAN) 5.6.2,
			// ReflectionCamera.MirrorHeight): a pixel with no depth over open water ends there.
			ReflectionCamera.MirrorHeight,
			_frameIndex);
		_commandList.OMSetRenderTargets(rtv, dsv);
		// The frame-level state the opaque phase set, so the next frame (and any pass in between) sees
		// the root signature, heap, t0.. table and cbScattering it expects.
		_commandList.SetGraphicsRootSignature(_rootSignature);
		_commandList.SetDescriptorHeaps(_srvHeap);
		_commandList.SetGraphicsRootDescriptorTable(1, _srvHeap.GetGPUDescriptorHandleForHeapStart());
		if (_scatteringBuffer != null)
		{
			_commandList.SetGraphicsRootConstantBufferView(2, UploadScattering());
		}
	}

	/// <summary>
	/// How long one CPU wait on the GPU timeline may block before the viewer treats the queue as lost.
	/// Viewer rule, not a shipped value: the engine's own waits are unbounded, and an unbounded wait on
	/// a removed or stalled device is a process that never exits (docs/anno1800/ANNO1800-16-RENDERER-CORE.md,
	/// "fence-based-resource-management" / "user-mode-heap-synchronization").
	/// </summary>
	private const int FenceTimeoutMs = 120_000;

	/// <summary>Shorter bound for shutdown: a closing window must not sit on a lost queue.</summary>
	private const int ShutdownFenceTimeoutMs = 15_000;

	/// <summary>A bounded wait: throws instead of blocking the process forever.</summary>
	private void WaitForFenceValueTimed(ulong value, int timeoutMilliseconds)
	{
		_gpuFence.Wait(value, timeoutMilliseconds);
	}

	private void WaitForFenceValue(ulong value) => WaitForFenceValueTimed(value, FenceTimeoutMs);

	private ulong SubmitFrame()
	{
		return _gpuFence.Signal(_queue);
	}

	/// <param name="interactive">Record the frame with the live window's rules (per-frame bake limit,
	/// prop distance culls) and only read it back; used by --orbit-capture to see what the window shows.</param>
	/// <summary>
	/// Frames rendered and discarded before the captured one (<c>--warmup</c>). A still that is diffed
	/// against another run must be past every first-frame effect; 0 captures the first frame.
	/// </summary>
	internal int WarmupFrames { get; set; }

	public string RenderScreenshot(string path, bool interactive = false)
	{
		// A non-interactive screenshot is a still of one scene instant, so the clock is frozen: without
		// it the same command renders a different frame every run (props mid-LOD-fade, water at a
		// different wave phase) and no pixel diff can verify a change. The instant is --scene-time,
		// defaulting to 0.
		if (!interactive)
		{
			double instant = ScreenshotSceneSeconds ?? 0.0;
			// The warm-up may not keep the scene clock frozen: the engine advances its per-frame
			// systems every frame, and the surf step's coast/beach source terms are phase-driven by
			// cCamera.w (water_physical_waves.fx:225-246, 1 - frac(cCamera.w * 0.07) * 0.95). Holding
			// the instant for every discarded frame fed the same contours on every step and saturated
			// the surf state (measured: |h| -> the shipped clamp after 40 frozen frames), so a warm-up
			// still was not a still of the interactive state.
			// A warm-up frame now advances the scene clock by one 1/60 s frame, so a warm-up is
			// frames/60 seconds of scene time and the captured frame is the requested instant. The
			// surf step is NOT tied to this: it steps once per its own 1/16 s period
			// (PhysicalWavesPass.StepPeriodSeconds), so 40 warm-up frames are ~0.67 s and ~10 steps,
			// and a developed sea needs --warmup 300 (~5 s). A viewer rendering rule for the warm-up,
			// not a game value.
			const double WarmupStepSeconds = 1.0 / 60.0;
			// The last frames render the requested instant so the eye adaptation (a temporal filter over
			// frames) converges on the captured content: with every warm-up frame at a different instant
			// the adaptation never settles and the exposure metric pinned at its clamp on 14 islands
			// (omission compare, 2026-11-24), where the frozen warm-up used to converge. 12 frames is the
			// viewer's own convergence window for the adaptation, not a game value.
			int convergenceFrames = Math.Min(WarmupFrames, 12);
			for (int warm = 0; warm < WarmupFrames; warm++)
			{
				FreezeSceneTime(warm < WarmupFrames - convergenceFrames
					? instant - ((WarmupFrames - warm) * WarmupStepSeconds)
					: instant);
				WaitForFenceValue(_frameFenceValues[_frameIndex]);
				RecordFrame(screenshot: false);
				WaitForFenceValue(SubmitFrame());
			}
			FreezeSceneTime(instant);
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		WaitForFenceValue(_frameFenceValues[_frameIndex]);
		RenderDocCapture.Start();
		RecordFrame(screenshot: !interactive, readback: true);
		ulong value = SubmitFrame();
		WaitForFenceValue(value);
		RenderDocCapture.End();
		ReadEyeExposureOnce();
		// Diagnostic (ISLAND_WATER_FFT_READBACK=1): the ocean simulation's intermediates are final once
		// this frame's fence has completed, so the capture buffer is read here and never mid-frame.
		_oceanFft?.DumpReadback();
		_oceanWaves117?.DumpReadback();
		_physicalWaves?.DumpReadback();
		DumpWaterEffectsState();
		DumpWaterEffectsGate();
		DumpInlandFlowMaps();
		DumpOceanFlowMap();
		DumpReflectionColor();

		Span<byte> mapped = _readback!.Map<byte>(0, (int)_readbackBytes);
		byte[] rgba = new byte[_width * _height * 4];
		for (int y = 0; y < _height; y++)
		{
			ReadOnlySpan<byte> row = mapped.Slice((int)(y * _rowPitch), _width * 4);
			for (int x = 0; x < _width; x++)
			{
				rgba[(y * _width + x) * 4 + 0] = row[x * 4 + 2];
				rgba[(y * _width + x) * 4 + 1] = row[x * 4 + 1];
				rgba[(y * _width + x) * 4 + 2] = row[x * 4 + 0];
				rgba[(y * _width + x) * 4 + 3] = 255;
			}
		}
		_readback.Unmap(0, null);

		int nonBackground = 0;
		byte clearR = (byte)Math.Clamp((int)MathF.Round(ClearColor.R * 255f), 0, 255);
		byte clearG = (byte)Math.Clamp((int)MathF.Round(ClearColor.G * 255f), 0, 255);
		byte clearB = (byte)Math.Clamp((int)MathF.Round(ClearColor.B * 255f), 0, 255);
		for (int i = 0; i < _width * _height; i++)
		{
			if (rgba[i * 4] != clearR || rgba[i * 4 + 1] != clearG || rgba[i * 4 + 2] != clearB)
			{
				nonBackground++;
			}
		}
		PngWriter.Write(path, _width, _height, rgba);
		stopwatch.Stop();
		return FinishScreenshot(path, stopwatch, nonBackground);
	}

	private byte[] ReadBackRgba()
	{
		Span<byte> mapped = _readback!.Map<byte>(0, (int)_readbackBytes);
		byte[] rgba = new byte[_width * _height * 4];
		for (int y = 0; y < _height; y++)
		{
			ReadOnlySpan<byte> row = mapped.Slice((int)(y * _rowPitch), _width * 4);
			for (int x = 0; x < _width; x++)
			{
				rgba[(y * _width + x) * 4 + 0] = row[x * 4 + 2];
				rgba[(y * _width + x) * 4 + 1] = row[x * 4 + 1];
				rgba[(y * _width + x) * 4 + 2] = row[x * 4 + 0];
				rgba[(y * _width + x) * 4 + 3] = 255;
			}
		}
		_readback.Unmap(0, null);
		return rgba;
	}

	/// <summary>
	/// Diagnostic (<c>ISLAND_FRAME_SEQUENCE=&lt;shots&gt;:&lt;every&gt;[:live]</c>): after the screenshot, runs frames the
	/// way <see cref="RunInteractive"/> does - the frame slot alternates over <see cref="FrameCount"/> like the swap
	/// chain's back-buffer index, and the scene clock advances every frame - and writes every
	/// <c>every</c>-th frame as <c>&lt;path&gt;-seqNNN.png</c>. Without <c>live</c> the clock advances by a fixed 1/30 s per
	/// frame (frames 33 ms apart, so a sequence is comparable between runs); with <c>live</c> it is the wall clock. Each
	/// frame is waited before the next records (no Present exists headless). Viewer diagnostic, not a mode.
	/// </summary>
	private void RunFrameSequence(string path)
	{
		string? spec = ViewerSwitches.FrameSequence;
		if (string.IsNullOrEmpty(spec))
		{
			return;
		}
		string[] parts = spec.Split(':');
		int shots = int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
		int every = parts.Length > 1 ? Math.Max(1, int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture)) : 1;
		bool live = parts.Length > 2 && parts[2] == "live";
		const double StepSeconds = 1.0 / 30.0;
		double start = SceneSeconds;
		if (live)
		{
			_frozenSceneSeconds = null;
		}
		Console.WriteLine($"frame    sequence: {shots} shot(s), one every {every} frame(s), clock {(live ? "live wall clock" : $"+{StepSeconds * 1000:0.##} ms per frame from {start:0.###} s")}, frame slot = the swap chain's back buffer (Present after every frame)");
		string stem = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, Path.GetFileNameWithoutExtension(path));
		// Diagnostic camera move (ISLAND_FRAME_SEQUENCE_DOLLY=<world units per frame>): the orbit distance grows by that much
		// every frame, so distance-dependent passes (LOD, prop fade) are seen changing. Viewer diagnostic, printed.
		float dolly = ViewerSwitches.FrameSequenceDolly;
		if (dolly != 0f)
		{
			Console.WriteLine($"DIAG     frame sequence: camera distance {_camera.Distance:0.##} changes by {dolly:0.###} WS per frame (ISLAND_FRAME_SEQUENCE_DOLLY)");
		}
		int frame = 0;
		for (int shot = 0; shot < shots; shot++)
		{
			for (int k = 0; k < every; k++)
			{
				frame++;
				_camera.Distance += dolly;
				if (!live)
				{
					FreezeSceneTime(start + (frame * StepSeconds));
				}
				// The slot is the swap chain's current back buffer, as in RunInteractive (a list that writes
				// another back buffer is rejected: d3d12:907, then device removal), and Present rotates it.
				_frameIndex = (int)_swapChain.CurrentBackBufferIndex;
				WaitForFenceValue(_frameFenceValues[_frameIndex]);
				bool capture = k == every - 1;
				RecordFrame(screenshot: false, readback: capture);
				_frameFenceValues[_frameIndex] = SubmitFrame();
				_swapChain.Present(0u, PresentFlags.None);
				WaitForFenceValue(_frameFenceValues[_frameIndex]);
			}
			string file = $"{stem}-seq{shot:000}.png";
			PngWriter.Write(file, _width, _height, ReadBackRgba());
			Console.WriteLine($"frame    sequence shot {shot}: camera distance {_camera.Distance:0.##}, frame {frame} slot {_frameIndex} scene {SceneSeconds:0.####} s -> {file}");
		}
	}

	private string FinishScreenshot(string path, Stopwatch stopwatch, int nonBackground)
	{
		// Diagnostic (ISLAND_FRAME_BENCH=<frames>): after the capture, run that many frames on the live
		// scene clock and report the frame rate and the frame's stage breakdown. It runs after the
		// screenshot is written, so it cannot change a pixel, and it is the only way to measure a
		// headless frame rate: a screenshot's warm-up frames are all one frozen instant.
		if (ViewerSwitches.FrameBenchFrames is int benchmarkFrames)
		{
			RunFrameBenchmark(benchmarkFrames);
		}
		RunFrameSequence(path);
		double fraction = (double)nonBackground / (_width * _height);
		return $"DX12  {_width}x{_height}  non-clear {nonBackground:N0}/{_width * _height:N0} ({fraction:P1})  {stopwatch.ElapsedMilliseconds} ms";
	}
}





