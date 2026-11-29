using System.Numerics;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;

using IslandEditor.Viewer.Passes;
using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's shadow pass, single-partition first: one <c>RT_SHADOW_DEPTH</c> depth map, a depth-only
/// draw for terrain and one for props, and the matrix the surface shaders use to project a world
/// position into shadow UV.
///
/// <para>
/// The engine's structure is in <c>docs/anno1800/ANNO1800-15-SHADOWS.md</c>: <b>one</b> 2048x2048 shadow map divided
/// into 1-4 screen-space partitions (<c>141ea05d0</c> creates it, <c>141e9da70</c> fixes the size), the
/// partitions split geometrically over the visible view-space z range, and the map sampled through a
/// hardware comparison sampler. This class implements <b>one</b> partition - division
/// <c>{0,1,0,1}</c> (<c>0x14550f3d0</c>) - which is the engine's own 1-partition case, so no atlas
/// remap and no split distance are needed. The deliberate deviations are printed as
/// <c>RenderOmission</c> lines by <see cref="Initialize"/> (docs/anno1800/ANNO1800-15-SHADOWS.md section 8.2).
/// </para>
///
/// <para>
/// Every constant below carries the address or shipped <c>file:line</c> that produced it. The two that
/// cannot be traced are the shadow-map <i>pixel format</i> (docs/anno1800/ANNO1800-15-SHADOWS.md section 2.3
/// lists both readings and proves neither) and the caster rasterizer/depth-test state (the engine's
/// per-partition render state was never read); both fall back to the viewer's existing neutral state
/// and are printed as omissions.
/// </para>
/// </summary>
public sealed partial class ShadowPass : IDisposable
{
	/// <summary>
	/// Shadow-map edge in texels. The constructor <c>141e9da70</c> first writes <c>0x600</c> to
	/// <c>+0x1e4</c>/<c>+0x1e8</c> (<c>141e9dac0</c>/<c>141e9daca</c>), then the final <c>0x800</c>
	/// (<c>141e9dbc4</c>/<c>141e9dbce</c>), and
	/// <c>141ea05d0</c> copies exactly those two fields into the descriptor's width/height
	/// (<c>141ea0604: MOV EAX,[R14+0x1e4]</c> -> <c>desc+0x20</c>).
	/// </summary>
	public const int MapSize = 2048;

	/// <summary>
	/// <c>RT_SHADOW_DEPTH</c> = <c>D32_FLOAT_S8X24_UINT</c>, the format resolved on 2026-11-28
	/// (<c>docs/anno1800/ANNO1800-15-SHADOWS.md</c> §7.3, correction row 9; the earlier D24S8/D32FS8
	/// ambiguity is closed). The stencil plane is what the shipped <c>CutOutShadow</c> technique's
	/// mark/clear passes need: p0 writes the stencil bit, p1 clears depth only where it is set.
	/// </summary>
	public const Format MapFormat = Format.D32_Float_S8X24_UInt;

	/// <summary>Shadow ortho near plane: <c>shadow.fx:449</c> <c>const float shadowNearPlane = 1.0;</c>.</summary>
	public const float ShadowNearPlane = 1.0f;

	/// <summary>Shadow ortho far plane: <c>shadow.fx:450</c> <c>const float shadowFarPlane = 800.0;</c>.</summary>
	public const float ShadowFarPlane = 800.0f;

	/// <summary>
	/// Light-space z padding applied to the AABB before the depth range is stored:
	/// <c>shadow.fx:433</c> <c>float zOffset = 10.0;</c>, used at <c>shadow.fx:439-440</c>.
	/// </summary>
	public const float LightSpaceZPadding = 10.0f;

	/// <summary>
	/// Depth-comparison bias coefficient: <c>functions_shadow.fxh:312</c>
	/// <c>float zBias = 0.0004 * AbsPow(avgLength, 1.0 / 3.0);</c>. <b>Not</b> a tunable - the engine
	/// value is used and any change has to be printed as a <c>RenderOmission</c> (AGENTS.md).
	/// </summary>
	public const float DepthBiasCoefficient = 0.0004f;

	/// <summary>
	/// Maximum shadow render distance in world/view space: <c>functions_shadow.fxh:12</c>
	/// <c>#define MAX_SHADOW_DISTANCE_WS 500.0</c>. Only used to clamp the caller's AABB distance;
	/// beyond it the engine returns a fully lit shadow term (<c>functions_shadow.fxh:284-287</c>).
	/// </summary>
	public const float MaxShadowDistanceWS = 500.0f;

	/// <summary>
	/// Partition overlap factor: <c>functions_shadow.fxh:23</c>
	/// <c>#define SHADOW_CASCADE_OVERLAP_FACTOR 1.1</c>. Carried so the constant block does not have to
	/// change when the second partition is added; one partition never blends.
	/// </summary>
	public const float CascadeOverlapFactor = 1.1f;

	/// <summary>
	/// The shadow map's <b>resource</b> format: the typeless form of <see cref="MapFormat"/>.
	/// <c>R32G8X24_Typeless</c> is the typeless parent of <c>D32_FLOAT_S8X24_UINT</c>; the DSV names the
	/// depth+stencil format and the SRV names <c>R32_FLOAT_X8X24_TYPELESS</c> (the depth plane), which D3D12 allows only
	/// through a typeless resource.
	/// </summary>
	public const Format MapResourceFormat = Format.R32G8X24_Typeless;

	/// <summary>Terrain vertex stride in bytes - the layout <c>Dx12Viewer.Pipelines.cs:272-275</c> declares.</summary>
	public const int TerrainVertexStride = TerrainVertex.Stride;

	/// <summary>Prop vertex stride in bytes - the layout <c>Dx12Viewer.Pipelines.cs:421-429</c> declares.</summary>
	public const int PropVertexStride = 60; // 14 floats + the Plant foliage mask (Dx12Viewer.UploadRdmMesh)

	/// <summary>
	/// <c>b0</c> dwords: 16 light view-projection + 16 per-draw world + 1 alpha reference. Well inside
	/// <c>D3D12_MAX_ROOT_COST</c> (64); the shadow pass needs no textures of its own except the prop
	/// cutout map, which is bound through a one-descriptor table.
	/// </summary>
	private const int RootConstantDwords = 38;


	private readonly float[] _constants = new float[RootConstantDwords];

	private readonly float[] _lightViewProjection = new float[16];

	private ID3D12Resource? _map;
	private CpuDescriptorHandle _dsvCpu;

	private ID3D12DescriptorHeap? _dsvHeap;

	private ID3D12DescriptorHeap? _srvHeap;

	private ID3D12RootSignature? _rootSignature;

	private ID3D12PipelineState? _terrainPipeline;

	private ID3D12PipelineState? _propPipeline;

	private ID3D12PipelineState? _propCutoutPipeline;

	private ResourceStates _mapState;

	private ID3D12GraphicsCommandList? _commandList;

	/// <summary>The shadow-map resource, for a caller that wants its own barriers or a debug view.</summary>
	public ID3D12Resource? Map => _map;

	/// <summary>True once <see cref="Initialize"/> has created the resources and pipelines.</summary>
	public bool IsInitialized => _rootSignature != null;

	/// <summary>
	/// GPU handle of the shadow-map SRV (format <c>R32_Float</c> over the <c>D32_Float</c> resource -
	/// D3D12 requires the float cast for a depth texture). Bind it to the terrain and prop surface
	/// shaders' comparison sampler; see the wiring block at the end of this file.
	/// </summary>

	/// <summary>CPU handle of the same descriptor, for a caller that copies it into another heap.</summary>
	public CpuDescriptorHandle SrvCpuHandle => _srvHeap?.GetCPUDescriptorHandleForHeapStart() ?? default;

	/// <summary>
	/// The light view x off-centre ortho handed to the last <see cref="BeginPass"/> - <b>without</b> the
	/// [0,1] bias. This is what the engine's GPU path stores in
	/// <c>ShadowInformation.ShadowMatrix</c> (<c>shadow.fx:459</c>) and what the engine's shader then
	/// remaps itself (<c>functions_shadow.fxh:291-294</c>).
	/// </summary>
	public Matrix4x4 LightViewProjection { get; private set; } = Matrix4x4.Identity;

	/// <summary>
	/// World -> shadow UV and depth, <b>with</b> the engine's scale/offset bias
	/// (<see cref="BiasScale"/>, from <c>141eaa100</c>). <c>xy</c> is already in [0,1] with the y flip
	/// and the half-texel offset, so a surface shader does <c>uv = mul(float4(worldPos, 1), cMtxShadowVP).xy</c>
	/// with no further remap. See the wiring block at the end of this file.
	/// </summary>
	public Matrix4x4 ShadowMatrix { get; private set; } = Matrix4x4.Identity;

	/// <summary>Light view matrix; see <see cref="ShadowProjection.LightView"/> (<c>141fb18e0</c>).</summary>
	public static Matrix4x4 LightView(Vector3 lightDirection, float roll = 0f) => ShadowProjection.LightView(lightDirection, roll);

	/// <summary>Off-centre ortho; see <see cref="ShadowProjection.OffCentreOrtho"/> (<c>shadow.fx:442-457</c>).</summary>
	public static Matrix4x4 OffCentreOrtho(Vector2 minLightSpace, Vector2 maxLightSpace) => ShadowProjection.OffCentreOrtho(minLightSpace, maxLightSpace);

	/// <summary>Scale/offset bias; see <see cref="ShadowProjection.BiasScale"/> (<c>141eaa100</c>).</summary>
	public static Matrix4x4 BiasScale(int width, int height) => ShadowProjection.BiasScale(width, height);

	/// <summary>Padded depth range; see <see cref="ShadowProjection.DepthRange"/> (<c>shadow.fx:439-440</c>).</summary>
	public static Vector2 DepthRange(Vector3 minLightSpace, Vector3 maxLightSpace) => ShadowProjection.DepthRange(minLightSpace, maxLightSpace);

	/// <summary>Receiver depth bias; see <see cref="ShadowProjection.DepthBias"/> (<c>functions_shadow.fxh:306-312</c>).</summary>
	public static float DepthBias(Vector3 minLightSpace, Vector3 maxLightSpace) => ShadowProjection.DepthBias(minLightSpace, maxLightSpace);

	/// <summary>One partition's complete projection; see <see cref="ShadowProjection.BuildProjection"/>.</summary>
	public static Projection BuildProjection(Vector3 lightDirection, Vector3 minLightSpace, Vector3 maxLightSpace) => ShadowProjection.BuildProjection(lightDirection, minLightSpace, maxLightSpace);

	private ID3D12PipelineState? _boundPipeline;
	private ID3D12DescriptorHeap? _boundHeap;

	/// <summary>
	/// Restores this pass' root signature, light view-projection and tracked pipeline/heap after an
	/// external draw (the shipped CutOutShadow technique binds its own root signature and heap). The
	/// engine's Z pre-pass order is Terrain, CutOut, Model, Props, so the cut-out runs between them.
	/// </summary>
	public void ResumeAfterExternalDraw(ID3D12GraphicsCommandList list)
	{
		ArgumentNullException.ThrowIfNull(list);
		if (_rootSignature == null)
		{
			throw new InvalidOperationException("ShadowPass.Initialize has not been called");
		}
		list.SetGraphicsRootSignature(_rootSignature);
		list.SetGraphicsRoot32BitConstants(0, _lightViewProjection, 0);
		_boundPipeline = null;
		_boundHeap = null;
	}
	private void BindPipeline(ID3D12GraphicsCommandList list, ID3D12PipelineState pipeline)
	{
		if (!ReferenceEquals(pipeline, _boundPipeline))
		{
			list.SetPipelineState(pipeline);
			_boundPipeline = pipeline;
		}
	}

	/// <summary>
	/// Binds the shadow map as the render target, clears it to the far plane and uploads the light
	/// view-projection. The map is transitioned to <c>DepthWrite</c> on entry and to
	/// <c>PixelShaderResource</c> by <see cref="EndPass"/>.
	/// </summary>
	/// <param name="list">The frame's command list.</param>
	/// <param name="lightViewProjection">
	/// <see cref="Projection.LightViewProjection"/> from <see cref="BuildProjection"/> - the light view
	/// times the off-centre ortho, <b>without</b> the bias.
	/// </param>
	public void BeginPass(ID3D12GraphicsCommandList list, Matrix4x4 lightViewProjection)
	{
		ArgumentNullException.ThrowIfNull(list);
		if (_map == null || _dsvHeap == null || _rootSignature == null || _terrainPipeline == null || _propPipeline == null)
		{
			throw new InvalidOperationException("ShadowPass.Initialize has not been called");
		}

		_commandList = list;
		_boundPipeline = null;
		_boundHeap = null;
		LightViewProjection = lightViewProjection;
		ShadowMatrix = lightViewProjection * BiasScale(MapSize, MapSize);

		if (_mapState != ResourceStates.DepthWrite)
		{
			list.ResourceBarrierTransition(_map, _mapState, ResourceStates.DepthWrite);
			_mapState = ResourceStates.DepthWrite;
		}

		CpuDescriptorHandle dsv = _dsvHeap.GetCPUDescriptorHandleForHeapStart();
		// Cleared to 1.0 = the far plane, which is the neutral clear for a depth map compared with
		// LESS_EQUAL (constants.fxh:362) and the same clear the viewer's own depth buffer uses
		// (the ClearValue in Dx12Viewer.cs).
		// Depth AND stencil: the stencil plane is the cut-out mark/clear scratch (CutOutShadow p0/p1).
		list.ClearDepthStencilView(dsv, ClearFlags.Depth | ClearFlags.Stencil, 1f, 0);
		// Depth-only: zero render targets, one depth-stencil view.
		list.OMSetRenderTargets(0, ReadOnlySpan<CpuDescriptorHandle>.Empty, false, dsv);
		list.RSSetViewport(new Viewport(0f, 0f, MapSize, MapSize, 0f, 1f));
		list.RSSetScissorRects([new RawRect(0, 0, MapSize, MapSize)]);
		list.SetGraphicsRootSignature(_rootSignature);
		list.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);

		ShadowConstantWriter.WriteMatrix(_constants, 0, lightViewProjection);
		Array.Copy(_constants, _lightViewProjection, 16);
		list.SetGraphicsRoot32BitConstants(0, _lightViewProjection, 0);
	}

	/// <summary>
	/// Draws one terrain chunk (or the whole terrain) into the shadow map. Strides and the index format
	/// are the ones the main pass uses (Dx12Viewer.Terrain.cs: 44-byte vertices, <c>R32_UInt</c>
	/// indices).
	/// </summary>
	public void DrawTerrain(ID3D12GraphicsCommandList list, ulong vertexBufferAddress, uint vertexBufferBytes, ulong indexBufferAddress, uint indexCount)
	{
		ArgumentNullException.ThrowIfNull(list);
		if (_terrainPipeline == null)
		{
			throw new InvalidOperationException("ShadowPass.Initialize has not been called");
		}
		BindPipeline(list, _terrainPipeline);
		list.IASetVertexBuffers(0, new VertexBufferView(vertexBufferAddress, vertexBufferBytes, TerrainVertexStride));
		list.IASetIndexBuffer(indexBufferAddress, (uint)(indexCount * 4), Format.R32_UInt);
		list.DrawIndexedInstanced(indexCount, 1, 0, 0, 0);
	}

	/// <summary>
	/// Draws one prop instance into the shadow map. The instance transform is the caller's
	/// <c>T * R * S</c> (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md section 7), the same matrix the main pass uploads
	/// (Dx12Viewer.Props.cs); the stride is <see cref="PropVertexStride"/>.
	///
	/// <para>
	/// When <paramref name="alphaRef"/> is non-negative and a diffuse descriptor is supplied, the
	/// cutout pipeline is used and the draw discards texels below the threshold - the same test the
	/// main prop pass performs (Prop.hlsl). Without them the instance is drawn opaque,
	/// which is the right choice only for meshes whose material has no cutout.
	/// </para>
	/// </summary>
	/// <param name="list">The frame's command list.</param>
	/// <param name="vertexBufferAddress">GPU virtual address of the prop mesh vertices.</param>
	/// <param name="vertexBufferBytes">Size of that vertex buffer in bytes.</param>
	/// <param name="indexBufferAddress">GPU virtual address of the prop mesh indices.</param>
	/// <param name="indexCount">Index count of the instance's sub-mesh.</param>
	/// <param name="world">The instance's world matrix.</param>
	/// <param name="alphaRef"><c>cAlphaRef</c>; negative selects the opaque pipeline.</param>
	/// <param name="diffuseHeap">The shader-visible heap that owns <paramref name="diffuse"/>.</param>
	/// <param name="diffuse">GPU handle of the instance's diffuse texture.</param>
	/// <param name="terrainAdaptMode">0 none, <see cref="PropConstantLayout.TerrainAdaptRelative"/> or
	/// <see cref="PropConstantLayout.TerrainAdaptAbsolute"/>; the shader samples the coarse height map.</param>
	public void DrawProps(
		ID3D12GraphicsCommandList list,
		ulong vertexBufferAddress,
		uint vertexBufferBytes,
		ulong indexBufferAddress,
		uint indexCount,
		Matrix4x4 world,
		float alphaRef = -1f,
		ID3D12DescriptorHeap? diffuseHeap = null,
		GpuDescriptorHandle diffuse = default,
		GpuDescriptorHandle height = default,
		float terrainAdaptMode = 0f,
		float objectY = 0f,
		float heightRecX = 0f,
		float heightRecZ = 0f)
	{
		ArgumentNullException.ThrowIfNull(list);
		if (_propPipeline == null)
		{
			throw new InvalidOperationException("ShadowPass.Initialize has not been called");
		}

		bool cutout = alphaRef >= 0f && diffuseHeap != null && _propCutoutPipeline != null;
		BindPipeline(list, cutout ? _propCutoutPipeline! : _propPipeline);
		// SetDescriptorHeaps once per heap, not per draw: it was called for every one of ~36k casters a
		// frame, and a heap switch can stall the GPU front end - most of a 200 ms frame.
		if (diffuseHeap != null && !ReferenceEquals(diffuseHeap, _boundHeap))
		{
			list.SetDescriptorHeaps(diffuseHeap);
			_boundHeap = diffuseHeap;
		}
		if (cutout)
		{
			list.SetGraphicsRootDescriptorTable(1, diffuse);
		}
		if (height.Ptr != 0)
		{
			list.SetGraphicsRootDescriptorTable(2, height);
		}

		ShadowConstantWriter.WriteMatrix(_constants, 16, world);
		_constants[32] = cutout ? alphaRef : 0f;
		_constants[33] = height.Ptr != 0 ? terrainAdaptMode : 0f;
		_constants[34] = objectY;
		_constants[35] = heightRecX;
		_constants[36] = heightRecZ;
		_constants[37] = 0f;
		list.SetGraphicsRoot32BitConstants(0, _constants, 0);

		list.IASetVertexBuffers(0, new VertexBufferView(vertexBufferAddress, vertexBufferBytes, PropVertexStride));
		list.IASetIndexBuffer(indexBufferAddress, (uint)(indexCount * 4), Format.R32_UInt);
		list.DrawIndexedInstanced(indexCount, 1, 0, 0, 0);
	}

	/// <summary>
	/// Ends the pass: the map goes to <c>PixelShaderResource</c> so the surface shaders can sample it.
	/// The caller re-binds its own render target and root signature for the main pass afterwards.
	/// </summary>
	public void EndPass()
	{
		if (_commandList == null || _map == null)
		{
			return;
		}
		if (_mapState != ResourceStates.PixelShaderResource)
		{
			_commandList.ResourceBarrierTransition(_map, _mapState, ResourceStates.PixelShaderResource);
			_mapState = ResourceStates.PixelShaderResource;
		}
		_commandList = null;
	}


	public void Dispose()
	{
		_terrainPipeline?.Dispose();
		_propPipeline?.Dispose();
		_propCutoutPipeline?.Dispose();
		_rootSignature?.Dispose();
		_srvHeap?.Dispose();
		_dsvHeap?.Dispose();
		_map?.Dispose();
		_terrainPipeline = null;
		_propPipeline = null;
		_propCutoutPipeline = null;
		_rootSignature = null;
		_srvHeap = null;
		_dsvHeap = null;
		_map = null;
	}

	/// <summary>
	/// One shadow partition's projection, as <see cref="BuildProjection"/> returns it.
	/// </summary>
	public readonly struct Projection
	{
		internal Projection(
			Matrix4x4 lightViewProjection,
			Matrix4x4 shadowMatrix,
			Vector2 depthRange,
			float depthBias,
			Vector3 minLightSpace,
			Vector3 maxLightSpace)
		{
			LightViewProjection = lightViewProjection;
			ShadowMatrix = shadowMatrix;
			DepthRange = depthRange;
			DepthBias = depthBias;
			MinLightSpace = minLightSpace;
			MaxLightSpace = maxLightSpace;
		}

		/// <summary>Light view x off-centre ortho, no bias - what <see cref="BeginPass"/> takes.</summary>
		public Matrix4x4 LightViewProjection { get; }

		/// <summary>World -> shadow UV and depth, bias included - what the surface shaders upload.</summary>
		public Matrix4x4 ShadowMatrix { get; }

		/// <summary>Padded light-space z range, <c>shadow.fx:461</c>.</summary>
		public Vector2 DepthRange { get; }

		/// <summary>Receiver depth bias in raw ortho depth units, see <see cref="ShadowPass.DepthBias"/>.</summary>
		public float DepthBias { get; }

		/// <summary>Partition AABB minimum in light space, <c>shadow.fx:464</c>.</summary>
		public Vector3 MinLightSpace { get; }

		/// <summary>Partition AABB maximum in light space, <c>shadow.fx:465</c>.</summary>
		public Vector3 MaxLightSpace { get; }
	}
}
