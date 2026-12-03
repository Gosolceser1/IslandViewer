using System.Numerics;
using IslandEditor.Core.Data;
using IslandEditor.Core.Rendering;
using IslandEditor.Sequence;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Effects;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// The terrain's shadow casters as the engine draws them: technique <c>TerrainShadow</c> of the island's own terrain effect
/// (<c>vsShadow</c>/<c>psShadow</c>, terrain.fxh:2192-2212) over the shipped terrain nodes, into the shadow map.
/// <list type="bullet">
/// <item><c>sub_141c39400</c> (verified 2026-12-02): when settings byte <c>[0x1462bc5e8]+0x119</c> is set it calls
/// <c>sub_141de4c10(ctx, 6, 4)</c> then <c>(ctx, 5, 3)</c> - terrain layer 5 with technique 3 = TerrainShadow (layer 6 /
/// technique 4 = TerrainShadowDetailed is the tessellated patch path, which the viewer's nodes do not use).</item>
/// <item><c>cbShadowPartition</c> (b7) is written by <c>sub_141dad640</c> (verified 2026-12-02): cMtxShadowVP = the partition
/// matrix, <c>cShadowPartitionRecSize = (1 / partition[+0x10], 1 / partition[+0x14])</c> where those are the partition's width
/// and height as fractions of the map (the viewport is map size x fraction), <c>cCurrentCascade</c> = the partition index.
/// The viewer has one partition covering the whole map, so (1, 1) and 0.</item>
/// <item>The light matrix the shader uses is <c>cShadowInformation[cCurrentCascade].ShadowMatrix</c> (functions_shadow.fxh:410),
/// the same record the receivers read (<see cref="WriteShippedShadowInformation"/>).</item>
/// </list>
/// </summary>
public sealed partial class Dx12Viewer
{
	private ShippedTerrainPass? _terrainShadowPass;
	private ID3D12Resource? _terrainShadowPartition;
	private int _terrainShadowGlobalBase = -1;
	private bool _terrainShadowGlobalsWritten;
	private double _terrainShadowLogTime = double.NegativeInfinity;

	private static int ShadowGlobalTableSlots => ShippedGlobalSlots * FrameCount;

	private void CreateShippedTerrainShadow(FxoDocument document, FxoEffectFile effect, Dictionary<string, DxbcShader.ConstantBuffer> buffers)
	{
		if (!document.Techniques.Any(technique => technique.Name == "TerrainShadow" && technique.Passes.Count > 0))
		{
			Log.NotFound("NF-TERRAIN-SHADOW", "terrain.shadow.technique", $"shipped terrain: {_terrainEffect} has no TerrainShadow technique; the terrain casts no shadow");
			return;
		}
		_terrainShadowPass = CreateTerrainPass(document, effect, "TerrainShadow", [], buffers, ShadowPass.MapFormat, 1);
		// cbShadowPartition's register from TerrainShadow's own bytecode (RDEF): the terrain shadow tables are written before
		// any prop shadow technique is built, so the register cannot wait for those.
		FxoTechnique shadowTechnique = document.Techniques.First(technique => technique.Name == "TerrainShadow" && technique.Passes.Count > 0);
		foreach (var pass in shadowTechnique.Passes)
		{
			foreach (string entry in new[] { pass.VertexShader, pass.PixelShader })
			{
				if (string.IsNullOrEmpty(entry) || effect.Find(entry)?.Dxbc is not { } dxbc)
				{
					continue;
				}
				foreach (DxbcShader.Binding binding in DxbcShader.ReadBindings(dxbc).Bindings)
				{
					if (binding.Name == "cbShadowPartition" && binding.Space == 0)
					{
						_shadowPartitionRegister = binding.BindPoint;
					}
				}
			}
		}
	}

	/// <summary>Draws this frame's terrain nodes with TerrainShadow into the shadow map the shadow pass has bound.</summary>
	private int DrawShippedTerrainShadow()
	{
		if (_terrainShadowPass == null || !ShippedTerrainActive || _terrainHeap == null || _terrainNodeConstants == null || _terrainRenderParams == null || _terrainShadowGlobalBase < 0)
		{
			return 0;
		}
		float aspect = (float)_width / _height;
		int count = PrepareShippedTerrainFrame(aspect, _camera.ViewProjection(aspect));
		WriteTerrainShadowPartition();
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		if (!_terrainShadowGlobalsWritten && _terrainShadowPartition != null)
		{
			// Final only once cbShadowPartition's register is known: TerrainShadow's own bytecode may not declare the block, and
			// the prop shadow techniques that do are built later in the frame, so until then the tables are rewritten each frame.
			_terrainShadowGlobalsWritten = _shadowPartitionRegister >= 0;
			WriteTerrainShadowGlobals(increment);
		}
		int frameBase = (int)_frameIndex * _terrainNodeCapacity * TerrainNodeConstantBytes;
		GpuDescriptorHandle heap = _terrainHeap.GetGPUDescriptorHandleForHeapStart();
		ulong contextAddress = _shippedFrameConstants!.GPUVirtualAddress + (ulong)(((int)_frameIndex * _shippedFrameBytes) + 2816);
		_commandList.SetDescriptorHeaps(_terrainHeap);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		int drawn = DrawTerrainPassNodes(_terrainShadowPass, Offset(heap, increment, _terrainShadowGlobalBase + ((int)_frameIndex * ShippedGlobalSlots)), contextAddress, count, frameBase);
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _terrainShadowLogTime >= 2)
		{
			_terrainShadowLogTime = now;
			Console.WriteLine($"shipped  terrain shadow {_terrainEffect}: {drawn} node(s) drawn with TerrainShadow (sub_141c39400 layer 5 -> technique 3) into the shadow map");
			Log.Omission("RO-TERRAIN-SHADOW", "terrain.shadow.nodes",
				"terrain shadow: the casters are the main view's selected nodes; the engine culls terrain against each shadow partition's own frustum (layers 5/6 of the shadow cull context), so a hill outside the view but inside the light's frustum casts no shadow here");
		}
		return drawn;
	}

	/// <summary>cbShadowPartition for this frame, written by the RDEF offsets (<c>sub_141dad640</c>'s values for one full-map partition).</summary>
	private void WriteTerrainShadowPartition()
	{
		_terrainShadowPartition ??= CreateUploadBuffer((ulong)(256 * FrameCount));
		Span<byte> all = _terrainShadowPartition.Map<byte>(0, 256 * FrameCount);
		Span<byte> block = all.Slice((int)_frameIndex * 256, 256);
		block.Clear();
		if (_shadowProjection is { } shadow && _terrainBuffers is { } layout)
		{
			Matrix4x4 m = Matrix4x4.Transpose(shadow.LightViewProjection);
			Set(layout, "cbShadowPartition", block, "cMtxShadowVP",
				m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44);
			Set(layout, "cbShadowPartition", block, "cShadowPartitionRecSize", 1f, 1f);
			// cCurrentCascade stays 0: the single partition's index.
		}
		_terrainShadowPartition.Unmap(0, null);
	}

	/// <summary>
	/// The terrain shadow draw's global tables: the frame tables (real cbCamera/cbPerFrame/cbPerContext/cbShadow at b0..b3),
	/// then the shadow overrides (<see cref="WriteShadowOverrides"/>).
	/// </summary>
	private void WriteTerrainShadowGlobals(uint increment)
	{
		CpuDescriptorHandle start = _terrainHeap!.GetCPUDescriptorHandleForHeapStart();
		start.Ptr += (nuint)(increment * (uint)_terrainShadowGlobalBase);
		WriteShippedGlobalTables(start, ShadowGlobalTableSlots, terrain: true);
		if (_terrainCbRegisters.TryGetValue("cbShadowPartition", out int declared))
		{
			_shadowPartitionRegister = declared;
		}
		WriteShadowOverrides(start, increment);
	}

	/// <summary>cbShadowPartition's register as a shipped shadow technique's bytecode declares it (b7, constants_shadow.fxh:36); -1 until read.</summary>
	private int _shadowPartitionRegister = -1;

	/// <summary>Frames the register lookup has waited for a technique that declares cbShadowPartition before it is reported.</summary>
	private int _shadowPartitionLookups;

	/// <summary>
	/// Per frame table: b{cbShadowPartition} = this frame's partition block, t0 = null (the shadow map is the draw's depth
	/// target and cannot be read at the same time).
	/// </summary>
	private void WriteShadowOverrides(CpuDescriptorHandle start, uint increment)
	{
		if ((_shadowPartitionRegister < 0 && _shadowPartitionLookups++ > FrameCount * 4) || _shadowPartitionRegister >= ShippedGlobalCbvs || _terrainShadowPartition == null)
		{
			Log.NotFound("NF-SHADOW-PARTITION", "shadow.partition.register", $"shadow casters: no shipped shadow technique declared cbShadowPartition in the global CBV range (register {_shadowPartitionRegister}); cCurrentCascade/cShadowPartitionRecSize read the frame table's slot");
		}
		for (int frame = 0; frame < FrameCount; frame++)
		{
			int baseSlot = frame * ShippedGlobalSlots;
			if (_shadowPartitionRegister >= 0 && _shadowPartitionRegister < ShippedGlobalCbvs && _terrainShadowPartition != null)
			{
				_device.CreateConstantBufferView(new ConstantBufferViewDescription(_terrainShadowPartition.GPUVirtualAddress + (ulong)(frame * 256), 256), Handle(start, increment, baseSlot + _shadowPartitionRegister));
			}
			WriteNullTexture2DSrv(Handle(start, increment, baseSlot + ShippedGlobalCbvs));
		}
	}

	/// <summary>True while the shipped prop families record into the shadow map (<see cref="DrawPropShadows"/>).</summary>
	private bool _propShadowPass;

	private readonly HashSet<ID3D12DescriptorHeap> _propShadowGlobalsWritten = [];

	/// <summary>
	/// Where a prop heap's global tables start for the current draw: 0 (the frame tables) outside the shadow pass; inside it,
	/// the shadow copy at the heap's end (written on first use).
	/// </summary>
	private int PropShadowGlobalBase(ID3D12DescriptorHeap? heap, bool terrain)
	{
		if (!_propShadowPass || heap == null)
		{
			return 0;
		}
		int baseSlot = (int)heap.Description.DescriptorCount - ShadowGlobalTableSlots;
		if (_propShadowGlobalsWritten.Add(heap))
		{
			uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			CpuDescriptorHandle start = heap.GetCPUDescriptorHandleForHeapStart();
			start.Ptr += (nuint)(increment * (uint)baseSlot);
			WriteShippedGlobalTables(start, ShadowGlobalTableSlots, terrain);
			WriteShadowOverrides(start, increment);
		}
		return baseSlot;
	}

	private double _propShadowLogTime = double.NegativeInfinity;

	/// <summary>
	/// Prop casters as the engine draws them: every placed prop with a shipped family mesh, queued at its finest level and
	/// drawn with the family's compiled shadow technique (PlantShadow / PropShadow / GrassShadow). A prop whose family has no
	/// shipped mesh casts nothing (counted and reported; no viewer stand-in).
	/// </summary>
	private void DrawPropShadows()
	{
		if (_propScene == null)
		{
			return;
		}
		WriteTerrainShadowPartition();
		int queued = 0, unshipped = 0;
		_propShadowPass = true;
		try
		{
			foreach (IslandPropInstance instance in _propScene!.Instances)
			{
				if (!_propMeshByModel.TryGetValue(instance.FileIndex, out PropGpuMesh? mesh) || mesh.PropType == DecalPropType)
				{
					continue;
				}
				if (!float.IsFinite(instance.Scale.X) || !float.IsFinite(instance.Scale.Y) || !float.IsFinite(instance.Scale.Z))
				{
					continue;
				}
				if (mesh.ModelPbr != null)
				{
					// .cfg MODEL parts: the model_pbr ModelObj2Shadow caster ("Model Shadow", sub_141c389b0).
					if (QueueShippedModelPbr(mesh, instance, 0))
					{
						queued++;
					}
				}
				else if (mesh.Shipped != null || _grassMeshes.ContainsKey(mesh) || FamilyOwns(mesh))
				{
					if (QueueShippedProp(mesh, instance, 0, false, 1f))
					{
						queued++;
					}
				}
				else
				{
					unshipped++;
				}
			}
			float aspect = (float)_width / _height;
			Matrix4x4 viewProjection = _camera.ViewProjection(aspect);
			DrawShippedPlants(viewProjection, aspect);
			DrawShippedGrass(viewProjection, aspect);
			DrawShippedFamilies(viewProjection, aspect);
			DrawShippedModelPbr(aspect, viewProjection, default, default);
			DrawShippedCloth(aspect, viewProjection, default, default);
		}
		finally
		{
			_propShadowPass = false;
		}
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _propShadowLogTime >= 2)
		{
			_propShadowLogTime = now;
			Console.WriteLine($"shipped  prop shadow: {queued:N0} placement(s) queued for the families' compiled shadow techniques (PlantShadow/PropShadow/GrassShadow); {unshipped:N0} placement(s) without a shipped prop mesh cast no shadow");
		}
	}

	private void DisposeShippedTerrainShadow()
	{
		_terrainShadowPass?.Pipeline.Dispose();
		_terrainShadowPass?.Root.Dispose();
		_terrainShadowPass = null;
		_terrainShadowPartition?.Dispose();
		_terrainShadowPartition = null;
		_terrainShadowGlobalBase = -1;
		_terrainShadowGlobalsWritten = false;
	}
}
