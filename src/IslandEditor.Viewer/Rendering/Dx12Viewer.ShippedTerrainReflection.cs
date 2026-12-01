using System.Numerics;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Effects;
using Vortice.Direct3D12;
using Vortice.DXGI;
using IslandEditor.Viewer.Passes;
using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 planar reflection terrain drawn by the engine's own technique: terrain.fxh <c>TerrainReflectionSimple</c>
/// (RenderTarget RTT_REFLECTION, block 0 = sbTerrainReflectionCW: CullMode CW, ZFunc LESS_EQUAL, ZWrite TRUE), which
/// sub_141c39500 draws for render view 8 (registered by sub_141c389b0 as "Terrain Reflection"). The pass reads the
/// shared cbCamera, so it gets its own copy of the frame blocks with the mirrored camera written in.
/// </summary>
public sealed partial class Dx12Viewer
{
	private ShippedTerrainPass? _terrainReflectPass;
	private ID3D12Resource? _reflectionFrameConstants;
	private int _terrainReflectGlobalBase = -1;
	private bool _terrainReflectGlobalsWritten;
	private bool _terrainReflectReported;
	private double _terrainReflectLogTime = -10.0;

	private static int ReflectionGlobalTableSlots => ShippedGlobalSlots * FrameCount;

	private void CreateShippedTerrainReflection(FxoDocument document, FxoEffectFile effect, Dictionary<string, DxbcShader.ConstantBuffer> buffers)
	{
		if (!document.Techniques.Any(technique => technique.Name == "TerrainReflectionSimple"))
		{
			Log.NotFound("NF-TERRAIN-REFLECTION", "terrain.reflection.technique", $"shipped terrain: {_terrainEffect} has no TerrainReflectionSimple technique; the reflection keeps the viewer terrain shader");
			return;
		}
		// The reflection target is single-sampled and owns its own depth (ReflectionPass.DepthFormat). terrain.fxh declares
		// RootSignature = TerrainRootSignatureTemplate for TerrainReflectionSimple and TerrainDefault alike; the .fxo's recorded
		// root for the reflection technique lacks the b0 range its pixel shader reads (d3d12:690), so TerrainDefault's
		// root parameters - the same template - are used.
		try
		{
			_terrainReflectPass = CreateTerrainPass(document, effect, "TerrainReflectionSimple", [Format.R16G16B16A16_Float], buffers, ReflectionPass.DepthFormat, 1, rootTechnique: "TerrainDefault");
		}
		catch (Exception exception)
		{
			_terrainReflectPass = null;
			Log.NotFound("NF-TERRAIN-REFLECTION", "terrain.reflection.pso", $"shipped terrain: TerrainReflectionSimple pipeline could not be created ({exception.GetType().Name}: {exception.Message.Trim()}) at {exception.StackTrace?.Replace(Environment.NewLine, " | ")}; the reflection keeps the viewer terrain shader");
		}
	}

	/// <summary>Draws the reflection terrain with the shipped technique; false when the shipped terrain is not active.</summary>
	private bool DrawShippedTerrainReflection(float aspect, Matrix4x4 viewProjection, Matrix4x4 mirrorView, Matrix4x4 mirrorViewProjection, ReadOnlySpan<Vector4> cullingPlanes)
	{
		if (_terrainReflectPass == null || !ShippedTerrainActive || _terrainHeap == null || _terrainNodeConstants == null || _terrainRenderParams == null || _reflection == null || _terrainReflectGlobalBase < 0)
		{
			return false;
		}
		int count = PrepareShippedTerrainFrame(aspect, viewProjection);
		// The engine's view-8 terrain set (PROVEN): sub_141de21d0 runs ONE quadtree traversal for every view and the
		// LOD decision is the main camera's; each node's box is additionally tested against the reflection frustum
		// (cull context +0x60) when settings+0xec is set and the reflection is active, and a passing node is tagged
		// with bit 0x1000. sub_141de4c10(ctx, 3, 7)/(ctx, 4, 8) then draws the tagged chunks. The viewer therefore
		// filters the main view's visible nodes by that same box test: the reflection neither picks its own LOD nor
		// starts a second traversal.
		List<int> subset = [];
		if (_nodeBounds != null)
		{
			for (int n = 0; n < count; n++)
			{
				if (_nodeBounds.TryBox(_liveBakeVisible[n].Node, out Vector3 lo, out Vector3 hi) && BoxInFrustum(cullingPlanes, lo, hi))
				{
					subset.Add(n);
				}
			}
		}
		_reflectionFrameConstants ??= CreateUploadBuffer((ulong)(_shippedFrameBytes * FrameCount));
		// The mirrored camera block: cCamPosition = (x, -y, z) as the engine's view-8 cbCamera carries it (the reflected eye),
		// cMtxView / cMtxViewProj = the mirrored view and the MAIN projection it keeps (no oblique skew).
		Vector3 eye = _camera.Position;
		Vector3 target = _camera.Target;
		Vector3 mirroredEye = new(eye.X, -eye.Y, eye.Z);
		Vector3 mirroredTarget = new(target.X, -target.Y, target.Z);
		Span<byte> frame = _reflectionFrameConstants.Map<byte>(0, _shippedFrameBytes * FrameCount);
		WriteShippedFrame(frame.Slice((int)_frameIndex * _shippedFrameBytes, _shippedFrameBytes), aspect, mirrorViewProjection, (mirroredEye, mirroredTarget, mirrorView));
		_reflectionFrameConstants.Unmap(0, null);
		if (!_terrainReflectGlobalsWritten)
		{
			_terrainReflectGlobalsWritten = true;
			uint inc = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			CpuDescriptorHandle start = _terrainHeap.GetCPUDescriptorHandleForHeapStart();
			start.Ptr += (nuint)(inc * (uint)_terrainReflectGlobalBase);
			WriteShippedGlobalTables(start, ReflectionGlobalTableSlots, terrain: true, _reflectionFrameConstants);
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _terrainHeap.GetGPUDescriptorHandleForHeapStart();
		ulong contextAddress = _reflectionFrameConstants.GPUVirtualAddress + (ulong)(((int)_frameIndex * _shippedFrameBytes) + 2816);
		_commandList.SetDescriptorHeaps(_terrainHeap);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		_commandList.OMSetRenderTargets(_reflection.ColorRtv, _reflection.DepthDsv);
		int frameBase = (int)_frameIndex * _terrainNodeCapacity * TerrainNodeConstantBytes;
		int drawn = DrawTerrainPassNodes(_terrainReflectPass, Offset(heap, increment, _terrainReflectGlobalBase + ((int)_frameIndex * ShippedGlobalSlots)), contextAddress, count, frameBase, subset);
		RestoreViewerRoot();
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (!_terrainReflectReported || now - _terrainReflectLogTime >= 2.0)
		{
			_terrainReflectReported = true;
			_terrainReflectLogTime = now;
			Console.WriteLine(
				$"shipped  terrain reflection: {_terrainEffect} TerrainReflectionSimple drew {drawn} of {count} main-view node(s) whose box passes the mirrored frustum "
				+ "(sub_141de21d0 tags bit 0x1000; near plane = the water line, sub_141c7b950; LOD stays the main camera's) through the mirrored camera");
		}
		return true;
	}
}
