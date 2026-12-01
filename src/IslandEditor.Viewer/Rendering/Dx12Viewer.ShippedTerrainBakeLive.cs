using System.Numerics;
using IslandEditor.Core.Data;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped terrain bake as a live pass (Anno 1800; step 1 of docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md):
/// every frame the camera-selected nodes without a slice are baked by <c>TerrainBakeSplat</c> into one slice of four
/// <c>Texture2DArray</c>s - the engine's <c>cBakedDiff/Height/Spec/NormalTexArray</c> (<c>constants_terrain.fxh:58-61</c>,
/// created by <c>0x141eba720</c>) - with the slice pool the hand bake already uses
/// (<c>RecycleTerrainBakeSlice 0x141ddfdd0</c> / <c>EvictTerrainBakeNode 0x141eb9dc0</c>).
///
/// Nothing samples these arrays until the shipped terrain draw (step 4) lands, so the pass runs only with
/// <c>ISLAND_SHIPPED_TERRAIN=1</c>; <c>ISLAND_SHIPPED_DIAG=livedump</c> writes the first baked slices as PNG at exit.
/// </summary>
public sealed partial class Dx12Viewer
{
	private int _liveBakeFallbacks;
	/// <summary>
	/// The shipped terrain effect is opt-in until its own blockers are closed: a default-on A/B on
	/// 2026-11-11 rendered a washed-out surface and drew a large bright band across the water and up
	/// the island (node coverage / bake YCC / shared exposure), i.e. worse than the hand shader, so
	/// making it the default would be a visual regression. <c>ISLAND_SHIPPED_TERRAIN=1</c> selects it
	/// for the A/B; the hand shader stays the default until the frame diff favours the shipped path.
	/// </summary>
	private static bool ShippedTerrainRequested => ViewerSwitches.ShippedTerrain;

	private ShippedBakeSetup? _liveBake;
	private ID3D12Resource[]? _liveBakeArrays;
	private TerrainBakePool? _liveBakePool;
	private int _liveBakeSlices;
	private int _liveBakeTotal;
	private int _liveBakeUnmatched;
	private bool _liveBakeKeysReported;
	private bool _liveBakeSplitReported;
	private double _liveBakeLogTime = -10.0;
	private readonly Dictionary<(int Level, int X, int Z), (ID3D12Resource Vertices, ID3D12Resource Indices, uint VertexBytes, uint IndexCount)> _liveBakeChunks = [];
	private readonly List<(int Slot, string Label)> _liveBakeDumpSlots = [];

	/// <summary>This frame's selected nodes that own a baked slice: what the shipped terrain draw draws.</summary>
	private readonly List<(TerrainNodeSelection.Node Node, int Slot)> _liveBakeVisible = [];
	private ID3D12Resource? _liveBakeReadback;
	private PlacedSubresourceFootPrint[]? _liveBakeFootprints;
	private ulong _liveBakeReadbackStride;

	/// <summary>Slices the dump reads back (viewer rule, enough to look at; not a game value).</summary>
	private const int LiveBakeDumpSlices = 4;

	private void CreateShippedTerrainBake(TerrainMesh terrain)
	{
		if (!ShippedTerrainRequested || ShippedGameFolder is not { } folder)
		{
			return;
		}
		using (Log.Time("shipped.bake.create"))
		{
			_liveBake = CreateShippedBakeSetup(terrain, EnsureShippedSource(folder));
		}
		if (_liveBake == null)
		{
			return;
		}
		int edge = _liveBake.Edge;
		int tier = ViewDistanceTier ?? -1;
		float factor = TerrainCacheFactorOrReport(tier);
		// The engine's N = trunc(budget x factor) / slice cost (0x141eba720). The arrays hold the engine's BC1/BC4 blocks
		// (0.5 B per texel); all four are 512^2 with one level here, so the set costs 4 x 512^2 x 0.5 instead of the
		// engine's 425,984 B (height/spec at 256^2, 3/2 levels) - printed below.
		long sliceBytes = ShippedSliceSetBytes(edge);
		_liveBakeSlices = (int)((long)(TerrainQuality.Active.BakeBudgetBytes * factor) / sliceBytes);
		// Device limit, not game data: D3D12_REQ_TEXTURE2D_ARRAY_AXIS_DIMENSION. The count is rejected, never cut.
		const int D3D12MaxArraySlices = 2048;
		if (_liveBakeSlices <= 0 || _liveBakeSlices > D3D12MaxArraySlices)
		{
			Console.WriteLine($"RenderOmission  shipped bake: {_liveBakeSlices} slice(s) is outside 1..{D3D12MaxArraySlices} (the D3D12 array limit); the live bake is not created");
			_liveBake.Dispose();
			_liveBake = null;
			return;
		}
		_liveBakeArrays = new ID3D12Resource[4];
		for (int i = 0; i < 4; i++)
		{
			_liveBakeArrays[i] = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
				ResourceDescription.Texture2D(ShippedCompress[i].Array, (uint)(edge >> ShippedCompress[i].FirstLevel), (uint)(edge >> ShippedCompress[i].FirstLevel), (ushort)_liveBakeSlices, (ushort)ShippedCompress[i].Levels), ResourceStates.AllShaderResource, null);
		}
		if (!CreateShippedCompress(EnsureShippedSource(folder), _liveBake.Variant.Path, edge))
		{
			foreach (ID3D12Resource array in _liveBakeArrays)
			{
				array.Dispose();
			}
			_liveBakeArrays = null;
			_liveBake.Dispose();
			_liveBake = null;
			return;
		}

		// Every shipped chunk, keyed by its node: (level, X / node span, Z / node span).
		int skipped = 0;
		foreach (RawTerrainChunk chunk in terrain.RawChunks)
		{
			if (!terrain.NodeSpanByLevel.TryGetValue(chunk.Level, out int span) || span <= 0)
			{
				skipped++;
				continue;
			}
			(int, int, int) key = (chunk.Level, (int)MathF.Floor((chunk.MinX / span) + 0.5f), (int)MathF.Floor((chunk.MinZ / span) + 0.5f));
			if (_liveBakeChunks.ContainsKey(key))
			{
				skipped++;
				continue;
			}
			_liveBakeChunks[key] = (_staticUploads!.Create(chunk.Vertices), _staticUploads.Create(chunk.Indices), (uint)chunk.Vertices.Length, (uint)(chunk.Indices.Length / 2));
		}
		float cell = terrain.NodeSpanByLevel.Count > 0 ? terrain.NodeSpanByLevel.Values.Min() : 0f;
		int cellsX = cell > 0f ? Math.Max(1, (int)MathF.Ceiling(terrain.GridWorldX / cell)) : 1;
		int cellsZ = cell > 0f ? Math.Max(1, (int)MathF.Ceiling(terrain.GridWorldZ / cell)) : 1;
		_liveBakePool = new TerrainBakePool(_liveBakeSlices, cellsX, cellsZ, Math.Max(cell, 1f));
		Console.WriteLine($"shipped  bake live: {_liveBakeSlices} slice(s) = trunc({TerrainQuality.Active.BakeBudgetBytes:N0} B x {factor:0.##}) / {sliceBytes:N0} B (the engine's slice set: BC1 {edge}^2 x3 levels diffuse/normal, BC1/BC4 {edge / 2}^2 x2 spec/height), {_liveBakeChunks.Count} shipped chunk(s) keyed by node, {skipped} without a level span or duplicate");
		Log.Omission("RO-SHIPPED-BAKE-LIVE", "shipped.bake.live", $"shipped bake live: {_liveBakeSlices} slice(s), {(long)_liveBakeSlices * sliceBytes / 1048576.0:0} MiB in the engine's layout; the grit splat (TerrainBakeGritSplat) and decal bake (TerrainBakeDecal) are not run");
	}

	/// <summary>The frame's bake: selected nodes without a slice get one and are baked, up to the engine's per-frame budget.</summary>
	private void ShippedBakeFrame(bool screenshot)
	{
		if (_liveBake == null || _liveBakeArrays == null || _liveBakePool == null || _shippedBakeTargets == null || _nodeBounds == null)
		{
			return;
		}
		float aspect = (float)_width / _height;
		Vector4[] frustum = new Vector4[6];
		ExtractFrustum(_camera.ViewProjection(aspect), frustum);
		List<TerrainNodeSelection.Node> selected = SelectTerrainNodes(frustum, out _);
		// Only nodes with a shipped chunk can be baked; the rest are counted, not given a slice.
		List<TerrainNodeSelection.Node> nodes = [];
		int unmatched = 0;
		int split = 0;
		foreach (TerrainNodeSelection.Node node in selected)
		{
			if (_liveBakeChunks.ContainsKey(ChunkKey(node)))
			{
				nodes.Add(node);
			}
			else if (SplitToShippedChunks(node, nodes) is > 0 and int children)
			{
				// CreateTerrainQuadNode 0x141de21d0 splits a node whose own mesh is not ready (0x141de2ff9 / 0x141de3001).
				// A node at a level the island ships no chunk for is split down to the levels it does ship.
				split += children;
				unmatched++;
			}
			else
			{
				unmatched++;
			}
		}
		if (split > 0 && !_liveBakeSplitReported)
		{
			_liveBakeSplitReported = true;
			Log.Omission("RO-SHIPPED-BAKE-COARSE", "shipped.bake.coarse", $"shipped bake live: {unmatched} selected node(s) are at a level with no shipped .tmc mesh; they are split into {split} shipped chunk node(s) because no shipped chunk exists at their level - more slices than a node with its own mesh would use");
		}
		_liveBakeUnmatched = unmatched;
		if (nodes.Count == 0 && unmatched > 0 && !_liveBakeKeysReported)
		{
			_liveBakeKeysReported = true;
			string nodeKeys = string.Join(" ", selected.Take(6).Select(node => $"L{node.Level}@{node.X:0.##},{node.Z:0.##}/{node.Size:0.##}->{ChunkKey(node)}"));
			string chunkKeys = string.Join(" ", _liveBakeChunks.Keys.GroupBy(key => key.Level).OrderBy(group => group.Key).Select(group => $"L{group.Key}:{group.Count()} x{group.Min(key => key.X)}..{group.Max(key => key.X)} z{group.Min(key => key.Z)}..{group.Max(key => key.Z)}"));
			Console.WriteLine($"NOT FOUND  shipped bake live: {unmatched} selected node(s) have no shipped chunk under their key; nodes {nodeKeys}; chunks {chunkKeys}");
		}
		// Same budget rule as the hand bake: screenshots and frames that received node data bypass the limit
		// (scene+0x1d8, 0x141da64db); the flag itself is reset by BakeFrame, which runs after this pass.
		int budget = screenshot || _bakeLimitBypass ? EngineBakeLimitBypass : TerrainQuality.Active.BakesPerFrame;
		List<(TerrainNodeSelection.Node Node, int Slot)> toBake = _liveBakePool.Assign(nodes, _camera.Position, budget);
		_liveBakeVisible.Clear();
		// CreateTerrainQuadNode 0x141de21d0: a node is replaced by its children only when all of them are ready; until then the
		// parent (its own chunk and bake) is drawn. Here: a selected node whose bake has not run yet (5 per frame) falls back
		// to its nearest ancestor that still owns a baked slice, and the ancestor's baked descendants are not drawn that frame,
		// so a camera move never leaves a hole for the frames the new bakes take.
		List<TerrainNodeSelection.Node> fallbacks = [];
		List<TerrainNodeSelection.Node> childFallbacks = [];
		foreach (TerrainNodeSelection.Node node in nodes)
		{
			if (_liveBakePool.IsBaked(node))
			{
				continue;
			}
			// Zooming out: the coarse node is new, its four children still own their bakes - keep drawing them.
			if (node.Level > 0)
			{
				float half = node.Size * 0.5f;
				TerrainNodeSelection.Node[] children =
				[
					new(node.Level - 1, node.X, node.Z, half, node.P), new(node.Level - 1, node.X + half, node.Z, half, node.P),
					new(node.Level - 1, node.X, node.Z + half, half, node.P), new(node.Level - 1, node.X + half, node.Z + half, half, node.P),
				];
				if (children.All(c => _liveBakeChunks.ContainsKey(ChunkKey(c)) && _liveBakePool.IsBaked(c)))
				{
					childFallbacks.AddRange(children);
					continue;
				}
			}
			TerrainNodeSelection.Node ancestor = node;
			for (int up = 0; up < 8; up++)
			{
				float span = ancestor.Size * 2f;
				ancestor = new TerrainNodeSelection.Node(ancestor.Level + 1, MathF.Floor(ancestor.X / span) * span, MathF.Floor(ancestor.Z / span) * span, span, ancestor.P);
				if (_liveBakeChunks.ContainsKey(ChunkKey(ancestor)) && _liveBakePool.IsBaked(ancestor))
				{
					if (!fallbacks.Any(f => f.Level == ancestor.Level && f.X == ancestor.X && f.Z == ancestor.Z))
					{
						fallbacks.Add(ancestor);
					}
					break;
				}
			}
		}
		foreach (TerrainNodeSelection.Node child in childFallbacks)
		{
			if (_liveBakePool.TryGetSlot(child, out int childSlot))
			{
				_liveBakeVisible.Add((child, childSlot));
			}
		}
		foreach (TerrainNodeSelection.Node ancestor in fallbacks)
		{
			if (_liveBakePool.TryGetSlot(ancestor, out int slot))
			{
				_liveBakeVisible.Add((ancestor, slot));
			}
		}
		foreach (TerrainNodeSelection.Node node in nodes)
		{
			bool covered = fallbacks.Any(f => node.X >= f.X && node.Z >= f.Z && node.X < f.X + f.Size && node.Z < f.Z + f.Size);
			if (!covered && _liveBakePool.TryGetSlot(node, out int slot))
			{
				_liveBakeVisible.Add((node, slot));
			}
		}
		_liveBakeFallbacks = fallbacks.Count + (childFallbacks.Count / 4);
		if (toBake.Count > 0)
		{
			uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
			CpuDescriptorHandle rtvStart = _bakeTargetRtvHeap!.GetCPUDescriptorHandleForHeapStart();
			CpuDescriptorHandle[] rtvs = [Handle(rtvStart, rtvIncrement, 0), Handle(rtvStart, rtvIncrement, 1), Handle(rtvStart, rtvIncrement, 2), Handle(rtvStart, rtvIncrement, 3)];
			foreach ((TerrainNodeSelection.Node node, int slot) in toBake)
			{
				var chunk = _liveBakeChunks[ChunkKey(node)];
				RecordShippedBakeNode(_commandList, _liveBake, rtvs, chunk.Vertices, chunk.Indices, chunk.VertexBytes, chunk.IndexCount);
				if (ShippedDiag("livedump") && _liveBakeDumpSlots.Count < LiveBakeDumpSlices)
				{
					_liveBakeDumpSlots.Add((slot, $"live_L{node.Level}_{node.X:0}_{node.Z:0}"));
					RecordLiveBakeDump(_liveBakeDumpSlots.Count - 1);
				}
				RecordShippedCompress(_commandList, _liveBakeArrays, slot, _liveBake.Edge);
			}
			_liveBakeTotal += toBake.Count;
		}
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _liveBakeLogTime >= 2.0 || screenshot)
		{
			_liveBakeLogTime = now;
			Console.WriteLine($"shipped  bake live: {selected.Count} node(s) selected, {nodes.Count} with a shipped chunk ({_liveBakeUnmatched} without), {nodes.Count(_liveBakePool.IsBaked)} baked, {toBake.Count} this frame, pool {_liveBakePool.InUse}/{_liveBakeSlices}, {_liveBakeTotal} bake(s) so far, {_liveBakeFallbacks} parent fallback(s) while children bake (0x141de21d0)");
		}
	}

	/// <summary>Adds the descendants of <paramref name="node"/> that have a shipped chunk, nearest level first; returns how many.</summary>
	private int SplitToShippedChunks(TerrainNodeSelection.Node node, List<TerrainNodeSelection.Node> output)
	{
		if (node.Level <= 0 || node.Size < 2f)
		{
			return 0;
		}
		int added = 0;
		float half = node.Size / 2f;
		for (int dz = 0; dz < 2; dz++)
		{
			for (int dx = 0; dx < 2; dx++)
			{
				TerrainNodeSelection.Node child = new(node.Level - 1, node.X + (dx * half), node.Z + (dz * half), half, node.P);
				if (_liveBakeChunks.ContainsKey(ChunkKey(child)))
				{
					output.Add(child);
					added++;
				}
				else
				{
					added += SplitToShippedChunks(child, output);
				}
			}
		}
		return added;
	}

	private static (int Level, int X, int Z) ChunkKey(TerrainNodeSelection.Node node) =>
		(node.Level, (int)MathF.Floor((node.X / node.Size) + 0.5f), (int)MathF.Floor((node.Z / node.Size) + 0.5f));

	/// <summary>Copies the bake targets of dump entry <paramref name="index"/> into a readback buffer in this frame's list; written at shutdown.</summary>
	private void RecordLiveBakeDump(int index)
	{
		int edge = _liveBake!.Edge;
		if (_liveBakeReadback == null)
		{
			_liveBakeFootprints = new PlacedSubresourceFootPrint[4];
			ulong offset = 0;
			for (int i = 0; i < 4; i++)
			{
				PlacedSubresourceFootPrint[] one = new PlacedSubresourceFootPrint[1];
				_device.GetCopyableFootprints(ResourceDescription.Texture2D(ShippedBakeFormats[i], (uint)edge, (uint)edge, 1, 1), 0, 1, offset, one, new uint[1], new ulong[1], out ulong bytes);
				_liveBakeFootprints[i] = one[0];
				offset = (offset + bytes + 511) & ~511ul;
			}
			_liveBakeReadbackStride = offset;
			_liveBakeReadback = _device.CreateCommittedResource(new HeapProperties(HeapType.Readback), HeapFlags.None, ResourceDescription.Buffer(offset * LiveBakeDumpSlices), ResourceStates.CopyDest, null);
		}
		for (int i = 0; i < 4; i++)
		{
			PlacedSubresourceFootPrint at = _liveBakeFootprints![i];
			at.Offset += _liveBakeReadbackStride * (ulong)index;
			_commandList.ResourceBarrierTransition(_shippedBakeTargets![i], ResourceStates.RenderTarget, ResourceStates.CopySource);
			_commandList.CopyTextureRegion(new TextureCopyLocation(_liveBakeReadback, at), 0, 0, 0, new TextureCopyLocation(_shippedBakeTargets[i], 0), null);
			_commandList.ResourceBarrierTransition(_shippedBakeTargets[i], ResourceStates.CopySource, ResourceStates.RenderTarget);
		}
	}

	/// <summary>Writes the dumped slices (the GPU is idle) and releases the live bake.</summary>
	private void DisposeShippedTerrainBake()
	{
		if (_liveBakeReadback != null && _liveBakeFootprints != null && _liveBake != null)
		{
			int count = _liveBakeDumpSlots.Count;
			Span<byte> data = _liveBakeReadback.Map<byte>(0, (int)(_liveBakeReadbackStride * (ulong)count));
			for (int d = 0; d < count; d++)
			{
				for (int i = 0; i < 4; i++)
				{
					PlacedSubresourceFootPrint at = _liveBakeFootprints[i];
					at.Offset += _liveBakeReadbackStride * (ulong)d;
					WriteBakeTarget(data, at, i, _liveBake.Edge, _liveBakeDumpSlots[d].Label, $"live slice {_liveBakeDumpSlots[d].Slot} ({_liveBakeDumpSlots[d].Label})");
				}
			}
			_liveBakeReadback.Unmap(0, null);
		}
		_liveBakeReadback?.Dispose();
		foreach (var chunk in _liveBakeChunks.Values)
		{
			chunk.Vertices.Dispose();
			chunk.Indices.Dispose();
		}
		_liveBakeChunks.Clear();
		if (_liveBakeArrays != null)
		{
			foreach (ID3D12Resource array in _liveBakeArrays)
			{
				array.Dispose();
			}
		}
		DisposeShippedCompress();
		_liveBake?.Dispose();
	}
}
