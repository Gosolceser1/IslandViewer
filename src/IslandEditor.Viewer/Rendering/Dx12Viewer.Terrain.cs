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

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>Terrain page normals, node selection, residency streaming, terrain textures and the bake pool.</summary>
public sealed partial class Dx12Viewer
{
	/// <summary>Creates the page-normal array and indirection, or null SRVs when the island has no pages.</summary>
	private void CreatePageNormals(TerrainMesh terrain)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle arraySlot = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		arraySlot.Ptr += (nuint)(increment * 24u);
		CpuDescriptorHandle indirectionSlot = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		indirectionSlot.Ptr += (nuint)(increment * 25u);
		TerrainHeightPages? pages = terrain.HeightPages;
		_pageInterior = pages?.FinestPageInterior ?? 0;
		_pageSpan = pages?.FinestPageSpan ?? 0f;
		if (pages == null || _pageInterior <= 0 || _pageSpan <= 0f)
		{
			Console.WriteLine("RenderOmission  terrain normal pages: no decoded height page, so the per-pixel node normal (terrain.fxh:857-884) is not applied; the vertex normal is used");
			_device.CreateSrvNoted(null, new ShaderResourceViewDescription
			{
				Format = Format.R8G8B8A8_UNorm,
				ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DArray,
				Shader4ComponentMapping = ShaderComponentMapping.Default,
				Texture2DArray = new Texture2DArrayShaderResourceView { MipLevels = 1, ArraySize = 1 },
			}, arraySlot);
			_device.CreateSrvNoted(null, new ShaderResourceViewDescription
			{
				Format = Format.R16_UInt,
				ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
				Shader4ComponentMapping = ShaderComponentMapping.Default,
				Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
			}, indirectionSlot);
			return;
		}
		_pageShipped = pages.FinestPageCells.ToHashSet();
		_pageCellsX = Math.Max(1, (int)MathF.Ceiling(terrain.GridWorldX / _pageSpan));
		_pageCellsZ = Math.Max(1, (int)MathF.Ceiling(terrain.GridWorldZ / _pageSpan));
		long sliceBytes = (long)_pageInterior * _pageInterior * 4;
		_pageSlices = (int)Math.Min(_pageShipped.Count, Math.Max(1L, EngineResidencyBudget / sliceBytes));
		_pageCellBySlot = Enumerable.Repeat((-1, -1), _pageSlices).ToArray();
		_pageIndirectionData = new ushort[_pageCellsX * _pageCellsZ];

		_pageNormalArray = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)_pageInterior, (uint)_pageInterior, (ushort)_pageSlices, 1),
			ResourceStates.PixelShaderResource, null);
		_device.CreateSrvNoted(_pageNormalArray, new ShaderResourceViewDescription
		{
			Format = Format.R8G8B8A8_UNorm,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DArray,
			Shader4ComponentMapping = ShaderComponentMapping.Default,
			Texture2DArray = new Texture2DArrayShaderResourceView { MipLevels = 1, ArraySize = (uint)_pageSlices },
		}, arraySlot);
		_pageIndirection = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(Format.R16_UInt, (uint)_pageCellsX, (uint)_pageCellsZ, 1, 1),
			ResourceStates.PixelShaderResource, null);
		_device.CreateSrvNoted(_pageIndirection, null, indirectionSlot);
		Console.WriteLine($"normals  node normal pages: {_pageShipped.Count} finest-level page(s) of {_pageInterior}^2 over {_pageSpan:0.##} WS; {_pageSlices} resident slice(s) = EngineResidencyBudget {EngineResidencyBudget:N0} B / {sliceBytes:N0} B per RGBA8 page (0x5000000); filled nearest-to-camera, csComputeNormalMap over csSynthesize heights");
	}

	/// <summary>
	/// Keeps the pages nearest the camera target resident. The first fill builds every missing page
	/// (so a screenshot is complete and deterministic); later updates build at most
	/// <see cref="EnginePagesPerUpdate"/> of them, which is the engine's own depth limit.
	/// Runs before the frame's command list is recorded.
	/// </summary>
	private void UpdatePageNormals()
	{
		if (_pageNormalArray == null || _pageIndirection == null || _terrain?.HeightPages is not { } pages)
		{
			return;
		}
		Vector3 focus = _camera.Target;
		List<(int X, int Y)> wanted = _pageShipped
			.OrderBy(c => Vector2.DistanceSquared(new Vector2((c.X + 0.5f) * _pageSpan, (c.Y + 0.5f) * _pageSpan), new Vector2(focus.X, focus.Z)))
			.Take(_pageSlices)
			.ToList();
		HashSet<(int X, int Y)> wantedSet = wanted.ToHashSet();
		List<(int X, int Y)> missing = wanted.Where(c => !_pageSlotByCell.ContainsKey(c)).ToList();
		if (missing.Count == 0)
		{
			return;
		}
		// Depth limit. The engine holds at most 3 mesh pages in flight (`+0x3088 < 3`,
		// 0x141dde030) and one height page per two ticks (0x141dcfb40) — ENGINE-STREAMING.md §4.1.
		// The first fill is exempt so a headless screenshot is complete; afterwards a camera jump
		// costs at most this many page builds in one frame instead of all of them. `wanted` is
		// distance-ordered, so the trimmed list is the nearest pages.
		if (_pageNormalsFilled && missing.Count > EnginePagesPerUpdate)
		{
			missing = missing.GetRange(0, EnginePagesPerUpdate);
		}
		Queue<int> freeSlots = new(Enumerable.Range(0, _pageSlices).Where(s => _pageCellBySlot[s].X < 0 || !wantedSet.Contains(_pageCellBySlot[s])));
		List<(int Slot, (int X, int Y) Cell)> assignments = new();
		foreach ((int X, int Y) cell in missing)
		{
			if (freeSlots.Count == 0)
			{
				break;
			}
			int slot = freeSlots.Dequeue();
			if (_pageCellBySlot[slot].X >= 0)
			{
				(int X, int Y) old = _pageCellBySlot[slot];
				_pageSlotByCell.Remove(old);
				_pageIndirectionData[old.Y * _pageCellsX + old.X] = 0;
			}
			assignments.Add((slot, cell));
		}
		byte[]?[] built = new byte[assignments.Count][];
		Parallel.For(0, assignments.Count, k => built[k] = pages.BuildNormalPage(assignments[k].Cell.X, assignments[k].Cell.Y));

		ResourceDescription arrayDesc = _pageNormalArray.Description;
		PlacedSubresourceFootPrint[] fp = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(arrayDesc, 0, 1, 0, fp, rows, rowSizes, out ulong pageUploadBytes);
		ResourceDescription indDesc = _pageIndirection.Description;
		PlacedSubresourceFootPrint[] ifp = new PlacedSubresourceFootPrint[1];
		_device.GetCopyableFootprints(indDesc, 0, 1, 0, ifp, rows, rowSizes, out ulong indUploadBytes);
		ulong pageStride = (pageUploadBytes + PlacementAlignment - 1) & ~(PlacementAlignment - 1);
		ulong total = pageStride * (ulong)assignments.Count + indUploadBytes + PlacementAlignment;
		ID3D12Resource upload = CreateTransferBuffer(total);
		Span<byte> mapped = upload.Map<byte>(0, (int)total);
		for (int k = 0; k < assignments.Count; k++)
		{
			byte[]? data = built[k];
			if (data == null)
			{
				continue;
			}
			int baseOffset = (int)(pageStride * (ulong)k);
			uint pitch = fp[0].Footprint.RowPitch;
			for (int y = 0; y < _pageInterior; y++)
			{
				data.AsSpan(y * _pageInterior * 4, _pageInterior * 4).CopyTo(mapped.Slice(baseOffset + (int)(y * pitch), _pageInterior * 4));
			}
			_pageCellBySlot[assignments[k].Slot] = assignments[k].Cell;
			_pageSlotByCell[assignments[k].Cell] = assignments[k].Slot;
			_pageIndirectionData[assignments[k].Cell.Y * _pageCellsX + assignments[k].Cell.X] = (ushort)(assignments[k].Slot + 1);
		}
		int indOffset = (int)((pageStride * (ulong)assignments.Count + PlacementAlignment - 1) & ~(PlacementAlignment - 1));
		uint indPitch = ifp[0].Footprint.RowPitch;
		for (int y = 0; y < _pageCellsZ; y++)
		{
			for (int x = 0; x < _pageCellsX; x++)
			{
				System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(mapped.Slice(indOffset + (int)(y * indPitch) + x * 2, 2), _pageIndirectionData[y * _pageCellsX + x]);
			}
		}
		upload.Unmap(0, null);

		WaitForFenceValue(_gpuFence.Value); // allocator 0 must be idle before SubmitCopy reuses it
		ID3D12Resource array = _pageNormalArray;
		ID3D12Resource indirection = _pageIndirection;
		SubmitCopy(list =>
		{
			list.ResourceBarrierTransition(array, ResourceStates.PixelShaderResource, ResourceStates.CopyDest);
			list.ResourceBarrierTransition(indirection, ResourceStates.PixelShaderResource, ResourceStates.CopyDest);
			for (int k = 0; k < assignments.Count; k++)
			{
				if (built[k] == null)
				{
					continue;
				}
				PlacedSubresourceFootPrint src = fp[0];
				src.Offset = pageStride * (ulong)k;
				list.CopyTextureRegion(new TextureCopyLocation(array, (uint)assignments[k].Slot), 0, 0, 0, new TextureCopyLocation(upload, src), null);
			}
			PlacedSubresourceFootPrint isrc = ifp[0];
			isrc.Offset = (ulong)indOffset;
			list.CopyTextureRegion(new TextureCopyLocation(indirection, 0), 0, 0, 0, new TextureCopyLocation(upload, isrc), null);
			list.ResourceBarrierTransition(array, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
			list.ResourceBarrierTransition(indirection, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		});
		_pageNormalsFilled = true;
	}

	/// <summary>
	/// The tier's shipped TerrainCacheSizeFactor (enginesettings/default.xml), which also scales the
	/// LOD pixel budget (GetTerrainLodPixelScale reads settings+0xb0). When the quality table is not
	/// loaded the neutral 1 is used and printed once - never silently.
	/// </summary>
	private float TerrainCacheFactorOrReport(int tier)
	{
		if (TerrainBuilder.Quality?.TerrainCacheFactor(tier) is { } factor && factor > 0f)
		{
			return factor;
		}
		if (!_cacheFactorReported)
		{
			_cacheFactorReported = true;
			Console.WriteLine($"NOT FOUND  TerrainCacheSizeFactor for quality tier {tier} (enginesettings/default.xml not loaded); node selection uses the neutral factor 1");
		}
		return 1f;
	}

	private void UpdateNodeSelection(Matrix4x4 viewProjection)
	{
		if (_nodeBounds == null)
		{
			return;
		}
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _nodeLogTime < 1.0 || Vector3.DistanceSquared(_camera.Position, _nodeLogCamera) < 1e-6f)
		{
			return;
		}
		Vector4[] frustum = new Vector4[6];
		ExtractFrustum(viewProjection, frustum);
		int tier = ViewDistanceTier ?? -1;
		float factor = TerrainCacheFactorOrReport(tier);
		var nodes = SelectTerrainNodes(frustum, out float k);
		LastNodeSelection = nodes;
		_nodeLogTime = now;
		_nodeLogCamera = _camera.Position;
		string histogram = string.Join(" ", nodes.GroupBy(n => n.Level).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));
		string rule = _renderPath.Has(RenderPathCapability.TerrainRefinement117) ? "117 refinement 0x1423ed940" : "CreateTerrainQuadNode 0x141de21d0";
		Console.WriteLine($"nodes    selected {nodes.Count} node(s) by level {{{histogram}}}  camera ({_camera.Position.X:0.#}, {_camera.Position.Y:0.#}, {_camera.Position.Z:0.#})  K {k:0.####} (lodBias {TerrainQuality.Active.LodBias} from Terrain Quality, factor {factor:0.##}, viewport {_width}x{_height})  floor L{_nodeBounds.FinestLevel} top L{_nodeBounds.CoarsestLevel} ({rule}; node height source printed at load)");
	}

	/// <summary>
	/// One terrain node selection, from this session's render path — never from the other game's rule.
	/// 117 runs its own refinement predicate (<c>FUN_1423ed940</c>: accept <c>P &lt;= 1.0</c>, split at
	/// <c>P &gt;= 2.0</c>, keep the current level between) and prints it once per island; 1800 keeps
	/// the <c>CreateTerrainQuadNode 0x141de21d0</c> form exactly as it was. <see cref="RenderPath.Require"/>
	/// throws when the branch does not belong to this session's game, so neither rule can fall through
	/// into the other.
	/// </summary>
	private List<TerrainNodeSelection.Node> SelectTerrainNodes(Vector4[] frustum, out float k)
	{
		if (_nodeBounds == null)
		{
			k = 0f;
			return [];
		}
		if (_renderPath.Has(RenderPathCapability.TerrainRefinement117))
		{
			_renderPath.Require(RenderPathCapability.TerrainRefinement117);
			float factor = TerrainCacheFactorOrReport(ViewDistanceTier ?? -1);
			k = TerrainNodeSelection117.PixelScale(_width, _height, factor, TerrainQuality.Active.LodBias);
			TerrainNodeSelection117.Result result = TerrainNodeSelection117.Select(
				_nodeBounds, _camera.Position, _camera.Forward, _camera.FieldOfView, k, frustum,
				(f, c, r) => SphereInFrustum(f, c, r));
			ReportTerrainRefinement117(result, k, factor);
			return result.Nodes;
		}
		_renderPath.Require(RenderPathCapability.TerrainQuadTree1800);
		float factor1800 = TerrainCacheFactorOrReport(ViewDistanceTier ?? -1);
		k = TerrainNodeSelection.PixelScale(_width, _height, factor1800, TerrainQuality.Active.LodBias);
		return TerrainNodeSelection.Select(_nodeBounds, _camera.Position, _camera.Forward, _camera.FieldOfView, k, frustum,
			(f, c, r) => SphereInFrustum(f, c, r));
	}

	/// <summary>
	/// Prints 117's refinement rule once per island: the predicate and its address, both thresholds,
	/// what happens between them, the accepted/kept/split counts, and the terms of the metric that
	/// Anno117.exe does not state (as <c>RenderOmission</c>, with the neutral value actually used).
	/// Also selects the same camera with the 1800 rule once, so "before/after" is one run's two lines.
	/// </summary>
	private void ReportTerrainRefinement117(TerrainNodeSelection117.Result result, float k, float factor)
	{
		if (_refinement117Reported || _nodeBounds == null)
		{
			return;
		}
		_refinement117Reported = true;
		List<TerrainNodeSelection.Node> mosaic1800 = TerrainNodeSelection.Select(
			_nodeBounds, _camera.Position, _camera.Forward, _camera.FieldOfView,
			TerrainNodeSelection.PixelScale(_width, _height, factor, TerrainQuality.Active.LodBias),
			FrustumFor(_camera), (f, c, r) => SphereInFrustum(f, c, r));
		string mosaicHistogram = string.Join(" ", mosaic1800.GroupBy(n => n.Level).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));
		Console.WriteLine(
			$"lod refine  Anno117 terrain refinement (predicate FUN_1423ed940, metric FUN_1423eeef0): " +
			$"accept P <= {TerrainNodeSelection117.AcceptThreshold:0.0} or level == L{_nodeBounds.FinestLevel}, " +
			$"split further at P >= {TerrainNodeSelection117.SplitThreshold:0.0} while level > L{_nodeBounds.FinestLevel}, keep the current level between them  ->  " +
			$"{result.Accepted} accepted, {result.Kept} kept, {result.Split} split, {result.Culled} culled of {result.Accepted + result.Kept + result.Split + result.Culled} node(s) visited  " +
			$"P = node size / (max({TerrainNodeSelection117.DistanceFloor:0.000}, d) * 2*tan(fov/2)) / K, K {k:0.####} = 2^{TerrainQuality.Active.LodBias:0.##} * 512 / min({_height}, 1200)  " +
			$"(factor {factor:0.##} tier TerrainCacheSizeFactor, viewport {_width}x{_height})");
		Console.WriteLine(
			$"lod refine  levels  refined {{{result.Histogram()}}}  vs 1800 quadtree 0x141de21d0 on the same camera {{{mosaicHistogram}}}  " +
			$"(before -> after: the shipped chunk mosaic itself is geometry, not camera-driven, so it is unchanged)");
		Log.Omission("RO-TERRAIN", "lod.refine.117",
			"terrain refinement 117: two terms of P are not stated by Anno117.exe and are neutral here, not guessed. " +
			"(a) the node-neighbour gap term: 0x1423eefe1-0x1423eefd1 adds 0.25 * (MaxY-MinY) to the node size when flags&4 is set and the level's HasMesh bitmask has no mesh beside the node; " +
			"the viewer has the built chunks, not that bitmask, so the proven geom = node size arm is used (0x1423ef00a SHLX). " +
			"(b) the CTerrainManager+0x160 multiplier at 0x1423ef091: it is written from the live scene settings object (0x142563bc5 -> 0x1425825a0 = [[0x1474f5a08]+0x50]+0x18) and initialised to 1.0f (0x1425f67a2 MOV qword [RSI+0x160],0x3f800000), so 1.0 is the engine's own default. " +
			"The 0.5/0.125 output scale (0x1423ef041-0x1423ef077) is not a missing term: it is gated on flags&4 being clear, and every node evaluated here passed a frustum test, so the flags&4 arm skips it (0x1423ef03d JNZ 0x1423ef07b)");
	}

	private Vector4[] FrustumFor(OrbitCamera camera)
	{
		Vector4[] frustum = new Vector4[6];
		ExtractFrustum(camera.ViewProjection((float)_width / _height), frustum);
		return frustum;
	}

	/// <summary>
	/// Camera-driven residency: keeps the nearest chunks that fit the byte budget and evicts the
	/// rest. Called once per frame; the resident set is a pure function of camera position and budget.
	/// </summary>
	private void UpdateResidency(Vector3 camera)
	{
		WriteWaterInfoConstants();
		_retiredChunks.Collect(_gpuFence.CompletedValue);
		List<TerrainChunk> ordered = _chunks.OrderBy(c => Vector3.DistanceSquared(c.Center, camera)).ToList();
		HashSet<string> target = new();
		long bytes = 0;
		foreach (TerrainChunk chunk in ordered)
		{
			if (bytes + chunk.EngineByteSize > _streamBudgetBytes)
			{
				continue;
			}
			target.Add(chunk.Key);
			bytes += chunk.EngineByteSize;
		}
		foreach (string key in _resident.Keys.ToList())
		{
			if (!target.Contains(key))
			{
				Evict(key);
			}
		}
		foreach (TerrainChunk chunk in ordered)
		{
			if (target.Contains(chunk.Key) && !_resident.ContainsKey(chunk.Key))
			{
				Load(chunk);
			}
		}
		_staticUploads?.Flush();
		if (!_streamReported)
		{
			_streamReported = true;
			Console.WriteLine($"stream   camera-driven residency: {_resident.Count}/{_chunks.Count} chunk(s), {_residentBytes:N0}/{_streamBudgetBytes:N0} B, peak {_peakResidentBytes:N0} B, {_evictions} eviction(s)");
		}
	}

	private bool _waterInfoReported;

	/// <summary>
	/// The shoreline-wetness inputs (terrain.fxh:1426-1450), written into the tail of <c>cbScattering</c>
	/// (dwords 55..60) because the terrain root signature is at 64/64 root dwords: the same block
	/// already carries the shadow tail (28..47) and <c>cTrnRenderParams</c> (52..54) for that reason.
	/// Called from <see cref="UpdateResidency"/>, which runs once per frame before the frame's
	/// <c>cbScattering</c> upload, so the values the terrain pixel shader reads are this frame's.
	///
	/// <para>
	/// The engine's <c>cWaterInfoCoord</c> is a single scalar because its map is session-wide and
	/// origin-aligned (functions_water.fxh:51). The viewer binds the island's own block, whose origin
	/// is the island footprint's minimum (<see cref="WaterSettings"/>: min(0, mesh.Min)), so the same
	/// mapping needs a per-axis reciprocal and an origin - the pair <c>Shaders/Water.hlsl WaterInfo</c>
	/// already uses for the identical texture.
	/// </para>
	/// </summary>
	private void WriteWaterInfoConstants()
	{
		// UploadWaterInfos substitutes a 1x1 placeholder when the island ships no WaterInfos grid (and
		// prints NF-WATER-INFOS), so a grid larger than one cell is the "real cells" case.
		ID3D12Resource? infoTexture = _waterInfoTexture;
		bool bound = infoTexture != null && infoTexture.Description.Width > 1u && infoTexture.Description.Height > 1u;
		// ISLAND_SHIPPED_DIAG=nowetness skips the term, so the frame with and without it can be
		// compared on a deterministic capture (--no-props): the same shape as noselfshadow above.
		bool diagnosticOff = ShippedDiag("nowetness");
		if (bound && _waterPlane is { } plane)
		{
			// The bound texture is the session-wide grid (island block at local (0,0)) when the .a7tinfo places the island,
			// so the lookup is the engine's: positionWS.xz * (1 / session size), origin 0 - the same cWaterInfoCoord the ocean,
			// shipped terrain and inland passes upload. Only without a session grid is it the island block over its footprint.
			bool session = plane.SessionWidth > 0f && plane.SessionHeight > 0f;
			float spanX = plane.MaxX - plane.MinX;
			float spanZ = plane.MaxZ - plane.MinZ;
			_scattering[55] = session ? plane.InfoReciprocal.X : spanX > 0f ? 1f / spanX : 0f;
			_scattering[56] = session ? plane.InfoReciprocal.Y : spanZ > 0f ? 1f / spanZ : 0f;
			_scattering[57] = session ? 0f : plane.MinX;
			_scattering[58] = session ? 0f : plane.MinZ;
			_scattering[59] = !diagnosticOff && _scattering[55] > 0f && _scattering[56] > 0f ? 1f : 0f;
		}
		else
		{
			_scattering[55] = 0f;
			_scattering[56] = 0f;
			_scattering[57] = 0f;
			_scattering[58] = 0f;
			_scattering[59] = 0f;
		}
		// cTimer.x (constants.fxh:81) = render time in seconds; the surf pulse is sin(cTimer.x * 0.5).
		_scattering[60] = (float)SceneSeconds;
		if (_waterInfoReported)
		{
			return;
		}
		_waterInfoReported = true;
		if (bound && _waterPlane is { } printFootprint)
		{
			Console.WriteLine(
				$"terrain  shoreline wetness: cWaterInfoMap {infoTexture!.Description.Width}x{infoTexture.Description.Height} at terrain table slot {IslandEditor.Viewer.Passes.WaterPass.InfoSrvSlot} (register t25, the water pass's own SRV), footprint {printFootprint.MinX:0.##}..{printFootprint.MaxX:0.##} x {printFootprint.MinZ:0.##}..{printFootprint.MaxZ:0.##} (WaterSettings, min(0, mesh.Min)..max(GridWorld, mesh.Max)), cWaterInfoCoord ({_scattering[55]:0.######}, {_scattering[56]:0.######}), origin ({_scattering[57]:0.##}, {_scattering[58]:0.##}); band y + 0.05 down to y ~ +0.33 m (terrain.fxh:1439-1450). The engine's session-wide map uses cWaterInfoCoord exactly 1/2016 (capture 12088 cbWater, 1/2016 as float 0x3A020821); this viewer value is footprint-derived because the island ships only its own grid — a viewer rule, not the engine constant{(diagnosticOff ? "  [OFF: ISLAND_SHIPPED_DIAG=nowetness]" : "")}");
		}
		if (diagnosticOff)
		{
			Log.Omission("RO-TERRAIN", "terrain.wetness.data",
				"the shoreline wetness term (terrain.fxh:1421-1460) is switched off for this frame by ISLAND_SHIPPED_DIAG=nowetness (the A/B capture switch, the noselfshadow pattern)");
		}
		else if (!bound || _waterPlane == null)
		{
			Log.Omission("RO-TERRAIN", "terrain.wetness.data", _waterPlane == null
				? "no water plane in this session (--no-water or a missing water ambient document), so cWaterInfoMap is not bound and the shoreline wetness term (terrain.fxh:1421-1460) does not run"
				: "the island ships no WaterInfos grid (NF-WATER-INFOS), so cWaterInfoMap holds a 1x1 placeholder and the shoreline wetness term (terrain.fxh:1421-1460) does not run");
		}
		else if (ViewerSwitches.ShippedTerrain)
		{
			// The shipped psTerrain draws the terrain: its table binds cLargeWaveDisplacementMap / cSmallWaveDisplacementMapY
			// (the water pass's views) and cbOceanFFT (cUVScale, cWaveTime) is written per frame by WriteTerrainWaterBlocks, so
			// GetFFTWaveHeight (terrain.fxh:1435) runs with the live waves wherever the variant's SHADER_QUALITY compiles it.
			Log.Info("terrain.wetness.displacement", "terrain  shoreline wetness: the shipped psTerrain runs the wave-streak displacement (terrain.fxh:1430-1436) on the bound ocean displacement maps and cbOceanFFT");
		}
		else
		{
			Log.Omission("RO-TERRAIN", "terrain.wetness.displacement",
				"the shoreline wetness band runs (terrain.fxh:1421-1460: height masks, waterInfos.b beach-vs-cliff, albedo * 0.35 lerp, gloss -> 0.65) but without the SHADER_QUALITY >= 2 wave-streak displacement (:1435 GetFFTWaveHeight on cSmallWaveDisplacementMapXZ/_Y): those volumes and cUVScale/cWaveTime are bound to the water pass, not the terrain signature, so seaLevel uses displacement = 0 (a shift of at most a few cm)");
		}
	}

	private void Load(TerrainChunk chunk)
	{
		_residencyGeneration++;
		_bakeLimitBypass = true; // node mesh delivered: the 0x8f handler's 141c6498f
		// GPU-local; the copy is flushed at the end of UpdateResidency, before any chunk is drawn.
		ID3D12Resource vertexBuffer = _staticUploads!.Create(MemoryMarshal.AsBytes(chunk.Vertices.AsSpan()));
		ID3D12Resource indexBuffer = _staticUploads.Create(MemoryMarshal.AsBytes(chunk.Indices.AsSpan()));

		_resident[chunk.Key] = new ResidentChunk
		{
			VertexBuffer = vertexBuffer,
			IndexBuffer = indexBuffer,
			VertexCount = (uint)chunk.Vertices.Length,
			IndexCount = (uint)chunk.Indices.Length,
			Bytes = chunk.EngineByteSize,
			Center = chunk.Center,
			Radius = Vector3.Distance(chunk.Min, chunk.Max) * 0.5f,
		};
		_residentBytes += chunk.EngineByteSize;
		_peakResidentBytes = Math.Max(_peakResidentBytes, _residentBytes);
	}

	/// <summary>Evicted chunk buffers waiting for the frames in flight to finish.</summary>
	private readonly GpuRetirementQueue _retiredChunks = new();

	private void Evict(string key)
	{
		if (_resident.Remove(key, out ResidentChunk? chunk))
		{
			_residencyGeneration++;
			// With FrameCount 2 the previous frame can still be on the GPU, drawing this chunk.
			_retiredChunks.Retire(chunk.VertexBuffer, _gpuFence.Value);
			_retiredChunks.Retire(chunk.IndexBuffer, _gpuFence.Value);
			_residentBytes -= chunk.Bytes;
			_evictions++;
		}
	}

	/// <summary>
	/// Deterministic camera walk for the streaming proof: orbits, recomputing the resident set at
	/// each step. Prints the load/evict counts so the camera-driven contract is visible without a
	/// window. The camera is restored before returning.
	/// </summary>
	public void StreamWalk(int steps)
	{
		if (_chunks.Count == 0)
		{
			Console.WriteLine("stream   no spatial chunks to walk");
			return;
		}
		float yaw = _camera.Yaw;
		for (int i = 0; i < steps; i++)
		{
			float t = steps == 1 ? 0f : i / (float)(steps - 1);
			_camera.Yaw = yaw + t * MathF.Tau;
			UpdateResidency(_camera.Position);
			Console.WriteLine($"stream   walk {i + 1}/{steps}  camera ({_camera.Position.X:0.#}, {_camera.Position.Y:0.#}, {_camera.Position.Z:0.#})  resident {_resident.Count}/{_chunks.Count}  {_residentBytes:N0} B  evictions {_evictions}");
		}
		_camera.Yaw = yaw;
		UpdateResidency(_camera.Position);
	}

	/// <summary>
	/// Renders the same orbit as <see cref="StreamWalk"/> to PNG files, so the resident-set change is
	/// visible frame by frame. Files are <c>&lt;prefix&gt;-1.png</c> … <c>&lt;prefix&gt;-N.png</c>.
	/// </summary>
	public void StreamShots(string prefix, int steps)
	{
		if (_chunks.Count == 0)
		{
			Console.WriteLine("stream   no spatial chunks to render");
			return;
		}
		float yaw = _camera.Yaw;
		for (int i = 0; i < steps; i++)
		{
			float t = steps == 1 ? 0f : i / (float)(steps - 1);
			_camera.Yaw = yaw + t * MathF.Tau;
			UpdateResidency(_camera.Position);
			string path = $"{prefix}-{i + 1}.png";
			RenderScreenshot(path);
			Console.WriteLine($"stream   shot {i + 1}/{steps}  yaw {_camera.Yaw:0.###}  resident {_resident.Count}/{_chunks.Count}  {_residentBytes:N0} B  evictions {_evictions}  -> {Path.GetFileName(path)}");
		}
		_camera.Yaw = yaw;
		UpdateResidency(_camera.Position);
	}

	/// <summary>
	/// Diagnostic: turns the camera <paramref name="degreesPerFrame"/> per frame and saves every frame
	/// rendered with the live window's rules (not the screenshot's unlimited bake), so frame-to-frame
	/// popping can be inspected. Files are <c>&lt;prefix&gt;-NNN.png</c>.
	/// </summary>
	/// <param name="settleFrames">
	/// When above 0, each step renders that many more frames at the same camera and saves the last as
	/// <c>&lt;prefix&gt;-NNN-settled.png</c>. The camera is identical in the pair, so any difference is
	/// streaming, baking or fade state and not camera motion (viewer diagnostic, no game value).
	/// </param>
	public void OrbitCapture(string prefix, int frames, float degreesPerFrame, int settleFrames = 0)
	{
		float yaw = _camera.Yaw;
		for (int i = 0; i < frames; i++)
		{
			_camera.Yaw = yaw + i * degreesPerFrame * MathF.PI / 180f;
			string path = $"{prefix}-{i + 1:000}.png";
			RenderScreenshot(path, interactive: true);
			for (int settle = 1; settle <= settleFrames; settle++)
			{
				if (settle == settleFrames)
				{
					RenderScreenshot($"{prefix}-{i + 1:000}-settled.png", interactive: true);
				}
				else
				{
					WaitForFenceValue(_frameFenceValues[_frameIndex]);
					RecordFrame(screenshot: false, readback: true);
					WaitForFenceValue(SubmitFrame());
				}
			}
		}
		Console.WriteLine($"orbit    captured {frames} frame(s) at {degreesPerFrame} deg/frame with the interactive bake/cull rules -> {prefix}-NNN.png (viewer diagnostic)");
		_camera.Yaw = yaw;
	}

	/// <summary>
	/// Uploads the tint YCCtoRGB matrix, chroma offset, gamma and scale parsed from the shipped
	/// shader source. Bound as a CBV at descriptor 23 and root parameter 3; the HLSL has no matrix
	/// literals.
	/// </summary>
	private void CreateTintColorBuffer()
	{
		_tintColorBuffer = CreateUploadBuffer(256);
		Span<float> data = _tintColorBuffer.Map<float>(0, 16);
		data[0] = 1f;
		data[1] = 0f;
		data[2] = _tintColor.CrFromCr;
		data[3] = 0f;
		data[4] = 1f;
		data[5] = _tintColor.CbFromCb;
		data[6] = _tintColor.CrFromCrG;
		data[7] = 0f;
		data[8] = 1f;
		data[9] = _tintColor.CbFromCbB;
		data[10] = 0f;
		data[11] = 0f;
		data[12] = _tintColor.ChromaOffset;
		data[13] = _tintColor.Gamma;
		data[14] = _tintColor.Scale;
		data[15] = 0f;
		_tintColorBuffer.Unmap(0, null);
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(increment * 23u);
		_device.CreateConstantBufferView(
			new ConstantBufferViewDescription
			{
				BufferLocation = _tintColorBuffer.GPUVirtualAddress,
				SizeInBytes = 256,
			},
			handle);
	}

	/// <summary>
	/// Uploads the tint atlas. A missing tint clears the descriptor; the shader's flag then skips
	/// the tint multiply. No 1x1 neutral texel is fabricated.
	/// </summary>
	/// <summary>The island's <c>Terrain/TintsMap</c> as uploaded by <c>sub_141ddac20</c>: the whole-terrain tint texture.</summary>
	private ID3D12Resource? _terrainTintMapTexture;

	/// <summary>
	/// <c>cTerrainTintTex</c> (constants.fxh:319, "a color texture across the whole terrain"): the island's TintsMap texture
	/// (<c>sub_141ddac20</c>; INFERRED: its global-table writer is not traced). Only when the island ships no TintsMap the
	/// streamed-page atlas stands in, reported once.
	/// </summary>
	private ID3D12Resource? GlobalTintTexture => _terrainTintMapTexture ?? _tintTexture;

	/// <summary>The world extent <see cref="GlobalTintTexture"/> covers: the terrain grid for TintsMap, the atlas world otherwise.</summary>
	private Vector2 GlobalTintWorld => _terrainTintMapTexture != null && _terrain != null
		? new Vector2(_terrain.GridWorldX, _terrain.GridWorldZ)
		: new Vector2(_terrain?.AtlasWorldX ?? 0f, _terrain?.AtlasWorldZ ?? 0f);

	private void CreateTerrainTintMapTexture(TerrainMesh terrain)
	{
		_terrainTintMapTexture?.Dispose();
		_terrainTintMapTexture = null;
		if (terrain.Rasters?.TintsMap is not { } tintsMap)
		{
			Log.Omission(Placeholders.BoundCode, "terrain.tintsmap.placeholder", "cTerrainTintTex: the island ships no readable Terrain/TintsMap, so the streamed tint-page atlas stands in for the whole-terrain tint texture props and plants sample");
			return;
		}
		ResourceDescription description = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)tintsMap.Image.Width, (uint)tintsMap.Image.Height, 1, 1);
		_terrainTintMapTexture = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		_terrainTintMapTexture.Name = "cTerrainTintTex (Terrain/TintsMap)";
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;
		for (int y = 0; y < tintsMap.Image.Height; y++)
		{
			tintsMap.Image.Rgba.AsSpan(y * tintsMap.Image.Width * 4, tintsMap.Image.Width * 4).CopyTo(mapped.Slice((int)(y * rowPitch), tintsMap.Image.Width * 4));
		}
		upload.Unmap(0, null);
		ID3D12Resource texture = _terrainTintMapTexture;
		SubmitCopy(list =>
		{
			list.CopyTextureRegion(new TextureCopyLocation(texture, 0), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]), null);
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		});
		Console.WriteLine($"terrain  cTerrainTintTex = Terrain/TintsMap {tintsMap.Image.Width}x{tintsMap.Image.Height} over the {terrain.GridWorldX}x{terrain.GridWorldZ} WS terrain grid (sub_141ddac20); props and plants sample it, the terrain draw samples its node tint page");
	}

	private void CreateTintTexture(TintAtlas? tint)
	{
		CreateTintColorBuffer();
		if (tint == null)
		{
			ClearDescriptors(0, 1);
			_tintTexture = null!;
			return;
		}
		int width = tint.Width;
		int height = tint.Height;
		byte[] pixels = tint.Rgba;

		ResourceDescription description = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)width, (uint)height, 1, 1);
		_tintTexture = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default),
			HeapFlags.None,
			description,
			ResourceStates.CopyDest,
			null);

		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;

		using ID3D12Resource upload = CreateUploadBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		for (int y = 0; y < height; y++)
		{
			pixels.AsSpan(y * width * 4, width * 4).CopyTo(mapped.Slice((int)(y * rowPitch), width * 4));
		}
		upload.Unmap(0, null);

		ID3D12CommandAllocator allocator = _allocators[0];
		allocator.Reset();
		_commandList.Reset(allocator, _terrainPipeline);
		_commandList.CopyTextureRegion(
			new TextureCopyLocation(_tintTexture, 0),
			0,
			0,
			0,
			new TextureCopyLocation(upload, footprints[0]),
			null);
		// The tint atlas is t8 of the prop table (visibility All, see UploadCube): readable by every stage.
		_commandList.ResourceBarrierTransition(_tintTexture, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		_commandList.Close();
		_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
		_gpuFence.Wait(_gpuFence.Signal(_queue));

		_device.CreateSrvNoted(_tintTexture, null, _srvHeap.GetCPUDescriptorHandleForHeapStart());
	}

	/// <summary>
	/// Binds the shipped small-wave volumes (<c>cSmallWaveDisplacementMapXZ</c> / <c>_Y</c>,
	/// water_ocean.fx:870-877) at t42/t43. The third axis of both volumes is <c>cWaveTime</c>, so the
	/// <summary>
	/// Sets the terrain camera/water values and builds the per-pixel material path. There is no
	/// baked albedo texture and no 1x1 placeholder: the material map and the shipped material
	/// textures are the only albedo source.
	/// </summary>
	private void CreateAlbedoTexture(TerrainMesh terrain)
	{
		_materialUvScale = terrain.GridWorldX > 0f && terrain.GridWorldZ > 0f
			? new Vector2((float)(terrain.AtlasWorldX / terrain.GridWorldX), (float)(terrain.AtlasWorldZ / terrain.GridWorldZ))
			: Vector2.One;
		_lightDirection = terrain.LightDirection;
		_hasLight = _lightDirection.LengthSquared() > 1e-6f;
		if (_hasLight)
		{
			_lightDirection = Vector3.Normalize(_lightDirection);
		}
		// The shipped <LightDirection> points along the light's travel; Terrain negated it into the
		// toward-light vector, so recover the shipped vector here. The sky pass overwrites this with
		// the document value it reads itself.
		_cLgtDirection = -_lightDirection;
		_ambientShare = terrain.AmbientShare;
		_diffuseShare = terrain.DiffuseShare;
		// Diagnostic A/B arm, not a rendering option: ISLAND_LIGHT_SCALE=<factor> multiplies the
		// document's cLgtDiffuse (the <LightColor> radiance the shading equation reads) so one run can
		// show that the sun term actually reaches the pixel - two frames that differ prove the value is
		// consumed; two identical frames prove it is not, which is the symptom this arm exists to test.
		// It scales the shipped value, it is never a substitute for it, and it prints what it did.
		if (ViewerSwitches.LightScale is { } scale
			&& float.IsFinite(scale) && scale >= 0f)
		{
			Console.WriteLine($"diag     ISLAND_LIGHT_SCALE={scale:0.####}: cLgtDiffuse {_diffuseShare.X:0.####},{_diffuseShare.Y:0.####},{_diffuseShare.Z:0.####} -> {_diffuseShare.X * scale:0.####},{_diffuseShare.Y * scale:0.####},{_diffuseShare.Z * scale:0.####} (A/B arm for the sun term, not a rendering option)");
			_diffuseShare *= scale;
		}
		CreateMaterialTextures(terrain);
		CreateCliffTexture(terrain);
	}

	/// <summary>
	/// Builds the mip chain for the baked albedo so the engine's anisotropic sampler
	/// (<c>cAnisoMirrorSampler</c>, <c>terrain.fxh:1060</c>) has levels to read. Each level is a
	/// <b>2x2 box average</b> of the level above: the decompiled editor's <c>PSBakeMip</c> uses the
	/// same box. The shipped <c>psGenerateMip</c> point-samples <c>cMipGenDiffuseTexture</c> with
	/// <c>cPointClampSampler</c> at LOD 0 (<c>terrain_baking.fx:679-684</c>), which aliases at
	/// minification; the box is the quality fix, and the deviation is printed.
	/// </summary>
	private static byte[][] BuildAlbedoMipChain(byte[] rgba, int size, out int[] sizes)
	{
		List<byte[]> levels = [rgba];
		List<int> levelSizes = [size];
		byte[] source = rgba;
		int current = size;
		while (current > 1)
		{
			// D3D12 halves with truncation to a minimum of 1; the bake is a power of two, so this is exact.
			int half = current / 2;
			byte[] next = new byte[half * half * 4];
			int sourceStride = current * 4;
			int nextStride = half * 4;
			for (int y = 0; y < half; y++)
			{
				for (int x = 0; x < half; x++)
				{
					// The shipped psGenerateMip point-samples (terrain_baking.fx:679-684), but a point
					// copy aliases at minification; the decompiled editor's PSBakeMip uses a 2x2 box
					// filter of the level above, which is what removes the distant block pattern. This
					// is the same box filter, applied to albedo + coverage alpha.
					int r = 0, g = 0, b = 0, a = 0;
					for (int dy = 0; dy < 2; dy++)
					{
						for (int dx = 0; dx < 2; dx++)
						{
							int i = (y * 2 + dy) * sourceStride + (x * 2 + dx) * 4;
							r += source[i];
							g += source[i + 1];
							b += source[i + 2];
							a += source[i + 3];
						}
					}
					int o = (y * nextStride) + (x * 4);
					next[o] = (byte)((r + 2) / 4);
					next[o + 1] = (byte)((g + 2) / 4);
					next[o + 2] = (byte)((b + 2) / 4);
					next[o + 3] = (byte)((a + 2) / 4);
				}
			}
			levels.Add(next);
			levelSizes.Add(half);
			source = next;
			current = half;
		}
		sizes = [.. levelSizes];
		return [.. levels];
	}

	/// <summary>
	/// Mip chain for the baked terrain normal: each level is the box average of the four texels above
	/// it, with the decoded normal renormalised and re-encoded. A point copy would average the encoded
	/// bytes of unrelated directions and a single level aliases at minification — both show up as the
	/// block pattern on distant ground.
	/// </summary>
	private static byte[][] BuildNormalMipChain(byte[] rgba, int size, out int[] sizes)
	{
		List<byte[]> levels = [rgba];
		List<int> levelSizes = [size];
		byte[] source = rgba;
		int current = size;
		while (current > 1)
		{
			int half = current / 2;
			byte[] next = new byte[half * half * 4];
			int sourceStride = current * 4;
			int nextStride = half * 4;
			for (int y = 0; y < half; y++)
			{
				for (int x = 0; x < half; x++)
				{
					float nx = 0f, ny = 0f, nz = 0f, alpha = 0f;
					for (int dy = 0; dy < 2; dy++)
					{
						for (int dx = 0; dx < 2; dx++)
						{
							int i = (y * 2 + dy) * sourceStride + (x * 2 + dx) * 4;
							nx += (source[i] / 255f) * 2f - 1f;
							ny += (source[i + 1] / 255f) * 2f - 1f;
							nz += (source[i + 2] / 255f) * 2f - 1f;
							alpha += source[i + 3];
						}
					}
					Vector3 n = new(nx, ny, nz);
					n = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.UnitY;
					int o = y * nextStride + x * 4;
					next[o] = EncodeUnit(n.X);
					next[o + 1] = EncodeUnit(n.Y);
					next[o + 2] = EncodeUnit(n.Z);
					next[o + 3] = (byte)Math.Clamp((int)(alpha / 4f + 0.5f), 0, 255);
				}
			}
			levels.Add(next);
			levelSizes.Add(half);
			source = next;
			current = half;
		}
		sizes = [.. levelSizes];
		return [.. levels];
	}

	/// <summary>Encodes one normal component to the 0..255 byte the shader decodes with 2x-1.</summary>
	private static byte EncodeUnit(float value)
	{
		return (byte)Math.Clamp((int)((Math.Clamp(value, -1f, 1f) * 0.5f + 0.5f) * 255f + 0.5f), 0, 255);
	}

	/// <summary>
	/// Builds the per-pixel material inputs: the shipped <c>MaterialIDs2</c>/<c>MaterialAlphas2</c>
	/// map (t14/t15, <c>RF_R32_UINT</c>), the material diffuse/normal/spec maps as 32-slice
	/// <c>Texture2DArray</c>s (t16/t17/t18), the per-material parameter table (t19), the set's
	/// <c>CliffNormalTexture</c> (t20), its <c>GritMap2</c> coverage (t21) and its
	/// <c>GritDiffuseTexture</c> (t22). This replaces the whole-island CPU atlas: the shader now runs
	/// the shipped <c>SampleTextures</c>/<c>GetTriPlanarWeights</c> per pixel.
	/// </summary>
	private void CreateMaterialTextures(TerrainMesh terrain)
	{
		_materialMapEnabled = 0f;
		if (terrain.Materials is not { HasData: true } materials)
		{
			// No fake 1x1 texture is invented. The material descriptors stay null and the terrain
			// shader's material branch is off, so the surface falls back to the vertex colours the
			// material map produced. The omission is printed once.
			ClearDescriptors(14, 9);
			Console.WriteLine("RenderOmission  terrain material path: the material map/set did not resolve; no placeholder texture is bound, the terrain uses the vertex colours from the material map");
			return;
		}
		TerrainMaterialMap map = materials.Map;
		_materialBlockSize = Math.Max(1, map.MaterialIdBlockSize);
		float gridX = MathF.Max(1e-6f, terrain.GridWorldX);
		float gridZ = MathF.Max(1e-6f, terrain.GridWorldZ);
		// worldXZ * this = material-map texel coordinate (0..MaterialMapWidth).
		_materialTexelScale = new Vector2(map.Width / gridX, map.Height / gridZ);
		// Grit layer, all from the material set (no viewer default).
		_gritTilingRec = materials.Grit is { Tiling: > 0f } grit ? 1f / grit.Tiling : 0f;
		_gritSlope = materials.Grit?.Slope ?? 0f;
		_gritSharpness = materials.Grit?.Sharpness ?? 0f;
		if (materials.Grit == null)
		{
			Log.Omission("RO-TERRAIN", "terrain.grit", "terrain grit: the material set carries no grit layer, so grit tiling/slope/sharpness stay the neutral 0 and no grit is drawn");
		}
		if (materials.Coverage == null)
		{
			// The grit mask is the coverage map; without it the layer is not drawn and the
			// descriptor is null, so padding4 must be 0 (the shader's sample gate).
			_gritTilingRec = 0f;
		}
		// The per-pixel path carries the grit (Slope, AlphaSharpness) pair in materialUvScale; the
		// fallback atlas path keeps its tint-UV ratio because this method only runs when the
		// material map resolved.
		_materialUvScale = new Vector2(_gritSlope, _gritSharpness);

		_materialIdTexture = UploadUIntTexture(map.BlockWidth, map.BlockHeight, map.PackedMaterialIds, 14);
		_materialAlphaTexture = UploadUIntTexture(map.Width, map.Height, map.PackedMaterialAlphas, 15);

		// One texture per material map, the shipped file's own size and mips (Anno 1800 keeps each material map as
		// its own texture, RD3D-TERRAIN-BAKE.md 7.3). No common edge, no resample.
		// The slice count is the highest material id the island's own MaterialIDs2 actually uses,
		// not the format's 5-bit ceiling. The five-bit unpack itself is functions_terrain_internal.fxh:62-68.
		uint maxMaterialId = 0;
		foreach (uint packed in map.PackedMaterialIds)
		{
			for (int slot = 0; slot < 6; slot++)
			{
				maxMaterialId = Math.Max(maxMaterialId, (packed >> (5 * slot)) & 31u);
			}
		}
		int sliceCount = Math.Max(1, (int)maxMaterialId + 1);
		System.Diagnostics.Stopwatch arrayClock = System.Diagnostics.Stopwatch.StartNew();
		ClearDescriptors(16, 3);
		ClearDescriptors(26, 1);
		var uploaded = new (int Count, int Blocks, ulong Bytes)[4];
		var formats = new SortedDictionary<string, int>(StringComparer.Ordinal);
		bool anyHeight = false;
		int heightSourceEdge = 0;
		for (int id = 0; id < sliceCount; id++)
		{
			if (!materials.Surfaces.TryGetValue(id, out TerrainMaterialColors.MaterialSurface? surface))
			{
				continue;
			}
			(DdsImage? Image, byte[]? File)[] maps =
			[
				(surface.Image, surface.DiffuseFile),
				(surface.NormalImage, surface.NormalFile),
				(surface.SpecImage, surface.SpecFile),
				(surface.HeightImage, surface.HeightFile),
			];
			for (int mapIndex = 0; mapIndex < maps.Length; mapIndex++)
			{
				(DdsImage? image, byte[]? file) = maps[mapIndex];
				if (image == null)
				{
					continue; // the map's flag bit is clear for this id (UploadMaterialParams), so the slot is never read
				}
				int descriptor = MaterialMapSlot + (mapIndex * 32) + id;
				CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
				handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * descriptor);
				if (file != null && RawDds.TryParse(file, out RawDds? raw) && raw != null)
				{
					_materialMapTextures.Add(UploadRawDdsTexture(raw, file, handle));
					uploaded[mapIndex].Blocks++;
					uploaded[mapIndex].Bytes += GpuBytes(file);
					string key = $"{raw.Format} {raw.Width}";
					formats[key] = formats.GetValueOrDefault(key) + 1;
				}
				else
				{
					// Not block-compressed (or no file bytes): the decoded RGBA8 with the viewer's mip chain.
					_materialMapTextures.Add(UploadRgbaTexture(image.Width, image.Height, image.Rgba, descriptor, normalMips: mapIndex == 1));
					uploaded[mapIndex].Bytes += (ulong)image.Width * (ulong)image.Height * 4 * 4 / 3;
					formats[$"RGBA8 {image.Width} ({image.Format})"] = formats.GetValueOrDefault($"RGBA8 {image.Width} ({image.Format})") + 1;
				}
				uploaded[mapIndex].Count++;
				if (mapIndex == 3)
				{
					anyHeight = true;
					heightSourceEdge = Math.Max(heightSourceEdge, Math.Max(image.Width, image.Height));
				}
			}
		}
		if (uploaded[0].Count == 0)
		{
			throw new InvalidOperationException("material set has no decoded diffuse");
		}
		string[] mapNames = ["diffuse", "normal", "spec", "height"];
		Console.WriteLine($"albedo   material maps, one texture each (shipped blocks + file mips): "
			+ string.Join(", ", Enumerable.Range(0, 4).Select(m => $"{mapNames[m]} {uploaded[m].Count} ({uploaded[m].Blocks} BC)"))
			+ $", {uploaded.Sum(u => (double)u.Bytes) / 1048576.0:N1} MiB; formats: {string.Join(", ", formats.Select(f => $"{f.Value}x {f.Key}"))}");
		long resampleMs = 0;
		int firstHeight = anyHeight ? 0 : -1;
		_bumpIntensity = 0f;
		// cTrnRenderParams.y/.z/.w (constants_terrain.fxh:24): measured live 7 / 3 / 1.5. They are
		// per-island engine constants, not per-node, so they do not depend on a level lookup.
		_terrainParallaxIntensity = terrain.ParallaxIntensity;
		Log.Info("terrain.parallax", $"terrain parallax: cTrnRenderParams.y = {_terrainParallaxIntensity:0.##} from cbScattering dword 52, PARALLAX_ENABLED as the shipped High/Ultra variants compile it, offset on the vertex's own tangent (terrain.fxh:561-572 frame, no inferred frame)");
		// ISLAND_SHIPPED_DIAG=noselfshadow zeroes the term, so the frame with and without it can be
		// compared on a deterministic capture (--no-props): the prop noise otherwise hides any change.
		_terrainSelfShadowIntensity = ShippedDiag("noselfshadow") ? 0f : terrain.SelfShadowIntensity;
		_terrainSelfShadowLength = terrain.SelfShadowLength;
		if (firstHeight >= 0)
		{
			// terrain.fxh:907-916,1175: chunkSizeFactor = 1 / 2^level, texSizeFactor = BAKED / 256,
			// normalIntensity = 0.5 * NORMAL_MAP_INTENSITY * texSizeFactor * chunkSizeFactor. The
			// viewer draws the finest shipped level, so level = FinestLevel and the node span is that
			// level's NodeSizeWS (rd3d Terrain/Levels) - a viewer rule from the built level.
			_bakedTexSize = terrain.BakedTexSize;
			int bumpLevel = terrain.FinestLevel;
			if (terrain.NormalMapIntensity > 0f && terrain.BakedTexSize > 0 && terrain.NodeSpanByLevel.TryGetValue(bumpLevel, out int nodeSpan) && nodeSpan > 0)
			{
				_bumpNodeRecSpan = 1f / nodeSpan;
				_bumpTexelSize = 1f / terrain.BakedTexSize;
				_bumpIntensity = 0.5f * terrain.NormalMapIntensity * (terrain.BakedTexSize / 256f) / (1 << bumpLevel);
				Console.WriteLine($"normal   height bump bound: level {bumpLevel} node span {nodeSpan} WS, normalIntensity {_bumpIntensity:0.###}, height maps up to {heightSourceEdge} (per material)");
			}
			else
			{
				Console.WriteLine($"RenderOmission  terrain height bump: NOT FOUND the finest level's NodeSizeWS (level {terrain.FinestLevel}) or the profile intensity, so the bump stays off");
			}
		}
		else
		{
			Console.WriteLine("RenderOmission  terrain height bump: no material HeightFileName map decoded, so the bump stays off");
		}
		_materialParamsTexture = UploadMaterialParams(materials, sliceCount, 19);
		Console.WriteLine($"timing   material maps: upload {arrayClock.ElapsedMilliseconds} ms, {sliceCount} id(s)");
		Log.StageEvent("material.resample", resampleMs);
		Log.StageEvent("material.upload", arrayClock.ElapsedMilliseconds - resampleMs);
		if (materials.CliffNormal != null)
		{
			_cliffNormalMapTexture = UploadRgbaTexture(materials.CliffNormal.Size, materials.CliffNormal.Size, materials.CliffNormal.Rgba, 20, normalMips: true);
		}
		else
		{
			ClearDescriptors(20, 1);
		}
		if (materials.Coverage != null)
		{
			_gritMapTexture = UploadGritMap(materials.Coverage, 21);
		}
		else
		{
			ClearDescriptors(21, 1);
		}
		if (materials.Grit != null)
		{
			_gritTexture = UploadRgbaTexture(materials.Grit.Size, materials.Grit.Size, materials.Grit.Rgba, 22, normalMips: false);
		}
		else
		{
			ClearDescriptors(22, 1);
		}

		_materialMapEnabled = 1f;
		Console.WriteLine(
			$"albedo   material maps: {sliceCount} id(s), one texture per map at the file's size; " +
			$"ids {map.BlockWidth}x{map.BlockHeight} R32_UINT, alphas {map.Width}x{map.Height} R32_UINT, params {sliceCount}x1 RGBA32F");
	}

	/// <summary>
	/// Writes null SRV descriptors at <paramref name="first"/>..<paramref name="first"/>+count-1.
	/// A missing texture is an unbound descriptor, not a fabricated 1x1 colour. The shader's own
	/// flags decide whether the slot is read, so a null descriptor is never sampled.
	/// </summary>
	private static void ClearDescriptors(int first, int count)
	{
		// No placeholder is created. The shader's presence flags (padding, lightScale bits,
		// materialParams .x/.z, cliffTilingRec, padding4) guarantee a missing slot is never
		// sampled, so the descriptor can stay unbound. Creating a null SRV here removed the
		// device on this driver, and a fabricated 1x1 texture is exactly what we are removing.
		_ = first;
		_ = count;
	}

	private ID3D12Resource UploadUIntTexture(int width, int height, uint[] data, int descriptor)
	{
		ResourceDescription description = ResourceDescription.Texture2D(Format.R32_UInt, (uint)width, (uint)height, 1, 1);
		ID3D12Resource texture = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;
		for (int y = 0; y < height; y++)
		{
			MemoryMarshal.AsBytes(data.AsSpan(y * width, width)).CopyTo(mapped.Slice((int)(y * rowPitch), width * 4));
		}
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			list.CopyTextureRegion(new TextureCopyLocation(texture, 0), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]), null);
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		});
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * descriptor);
		_device.CreateSrvNoted(texture, new ShaderResourceViewDescription
		{
			Format = Format.R32_UInt,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
		}, handle);
		return texture;
	}

	private ID3D12Resource UploadMaterialParams(TerrainMaterialColors? materials, int sliceCount, int descriptor)
	{
		// Two runs in one row: ids 0..n-1 hold the fields below, n..2n-1 the psBakeGritSplat slope
		// mask inputs (GritDirection, GritSlopeThreshold, 1 when both are shipped).
		float[] data = new float[sliceCount * 8];
		for (int id = 0; id < sliceCount; id++)
		{
			// No shipped surface for this id: every field stays 0. The shader treats Repetition 0
			// as "no material" and adds no colour for it (Terrain.hlsl:541-544). No default
			// Repetition/AlphaSharpness is invented here.
			float repetition = 0f;
			float sharpness = 0f;
			// .z is a bit mask derived from the shipped set: bit0 GritEnabled, bit1 NormalFileName
			// resolved, bit2 SpecFileName resolved. No default texture is substituted for a missing
			// slot; the shader skips that contribution.
			int flags = 0;
			float order = 0f;
			if (materials != null && materials.Surfaces.TryGetValue(id, out TerrainMaterialColors.MaterialSurface? surface))
			{
				repetition = surface.Repetition;
				sharpness = surface.AlphaSharpness;
				flags = (surface.GritEnabled ? 1 : 0)
					| (surface.NormalImage != null ? 2 : 0)
					| (surface.SpecImage != null ? 4 : 0)
					| (surface.HeightImage != null ? 8 : 0);
				if (surface.GritEnabled && surface.GritDirection is { } gritDirection && surface.GritSlopeThreshold is { } gritThreshold)
				{
					int gritAt = (sliceCount + id) * 4;
					data[gritAt] = gritDirection;
					data[gritAt + 1] = gritThreshold;
					data[gritAt + 2] = 1f;
				}
				// The engine's splat order: GritEnabled=0 first, then GritEnabled=1
				// (0x141de6f50 / 0x141de70be). TerrainMaterialColors.SplatOrder is that list.
				int index = 0;
				foreach (int splatId in materials.SplatOrder)
				{
					if (splatId == id)
					{
						order = index;
						break;
					}
					index++;
				}
			}
			data[id * 4] = repetition;
			data[id * 4 + 1] = sharpness;
			data[id * 4 + 2] = flags;
			data[id * 4 + 3] = order;
		}
		return UploadFloatTexture(sliceCount * 2, 1, data, descriptor);
	}

	private ID3D12Resource UploadFloatTexture(int width, int height, float[] data, int descriptor)
	{
		ResourceDescription description = ResourceDescription.Texture2D(Format.R32G32B32A32_Float, (uint)width, (uint)height, 1, 1);
		ID3D12Resource texture = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;
		MemoryMarshal.AsBytes(data.AsSpan()).CopyTo(mapped.Slice(0, data.Length * 4));
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			list.CopyTextureRegion(new TextureCopyLocation(texture, 0), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]), null);
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		});
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * descriptor);
		_device.CreateSrvNoted(texture, new ShaderResourceViewDescription
		{
			Format = Format.R32G32B32A32_Float,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
		}, handle);
		return texture;
	}

	private ID3D12Resource UploadRgbaTexture(int width, int height, byte[] rgba, int descriptor, bool normalMips)
	{
		byte[][] mips = normalMips
			? BuildNormalMipChain(rgba, width, out _)
			: BuildAlbedoMipChain(rgba, width, out _);
		int mipLevels = mips.Length;
		ResourceDescription description = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)width, (uint)height, 1, (ushort)mipLevels);
		ID3D12Resource texture = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[mipLevels];
		uint[] rows = new uint[mipLevels];
		ulong[] rowSizes = new ulong[mipLevels];
		_device.GetCopyableFootprints(description, 0, (uint)mipLevels, 0, footprints, rows, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		for (int mip = 0; mip < mipLevels; mip++)
		{
			int mipSize = Math.Max(1, width >> mip);
			uint rowPitch = footprints[mip].Footprint.RowPitch;
			int baseOffset = (int)footprints[mip].Offset;
			for (int y = 0; y < mipSize; y++)
			{
				mips[mip].AsSpan(y * mipSize * 4, mipSize * 4).CopyTo(mapped.Slice(baseOffset + y * (int)rowPitch, mipSize * 4));
			}
		}
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			for (int mip = 0; mip < mipLevels; mip++)
			{
				list.CopyTextureRegion(new TextureCopyLocation(texture, (uint)mip), 0, 0, 0, new TextureCopyLocation(upload, footprints[mip]), null);
			}
			// Grit/coverage/cliff textures are also bound in the prop table with visibility All (see
			// UploadCube), so they are readable by every stage.
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		});
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		handle.Ptr += (nuint)(_device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView) * descriptor);
		_device.CreateSrvNoted(texture, new ShaderResourceViewDescription
		{
			Format = Format.R8G8B8A8_UNorm,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = (uint)mipLevels, PlaneSlice = 0 },
		}, handle);
		return texture;
	}

	private ID3D12Resource UploadGritMap(TerrainGritMap coverage, int descriptor)
	{
		byte[] rgba = new byte[coverage.Width * coverage.Height * 4];
		for (int i = 0, o = 0; i < coverage.Width * coverage.Height; i++, o += 4)
		{
			rgba[o] = coverage.Grit[i];
			rgba[o + 1] = coverage.Cliff[i];
			rgba[o + 2] = 0;
			rgba[o + 3] = 255;
		}
		return UploadRgbaTexture(coverage.Width, coverage.Height, rgba, descriptor, normalMips: false);
	}

	/// <summary>
	/// Uploads the material set's slope-driven cliff texture. A set with no cliff layer clears the
	/// descriptor; no white placeholder is fabricated. The shader gates the cliff block on
	/// <c>cliffTilingRec &gt; 0</c>, which is only set when the cliff diffuse, its normal map and the
	/// GritMap2 coverage all resolved.
	/// </summary>
	private void CreateCliffTexture(TerrainMesh terrain)
	{
		if (terrain.Cliff is not { } cliff)
		{
			ClearDescriptors(2, 1);
			_cliffTilingRec = 0f;
			_cliffSlope = 0f;
			_cliffSharpness = 0f;
			CreateIrradianceCubes();
			return;
		}
		int width = cliff.Size;
		int height = width;
		byte[] pixels = cliff.Rgba;
		_cliffTilingRec = cliff.Tiling > 0f ? 1f / cliff.Tiling : 0f;
		_cliffSlope = cliff.Slope;
		_cliffSharpness = cliff.Sharpness;
		if (terrain.CliffNormal == null || terrain.Materials?.Coverage == null)
		{
			// The cliff normal block needs both; without them it is not drawn (no placeholder).
			_cliffTilingRec = 0f;
		}

		ResourceDescription description = ResourceDescription.Texture2D(Format.R8G8B8A8_UNorm, (uint)width, (uint)height, 1, 1);
		_cliffTexture = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);

		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;

		using ID3D12Resource upload = CreateUploadBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		for (int y = 0; y < height; y++)
		{
			pixels.AsSpan(y * width * 4, width * 4).CopyTo(mapped.Slice((int)(y * rowPitch), width * 4));
		}
		upload.Unmap(0, null);

		ID3D12CommandAllocator allocator = _allocators[0];
		allocator.Reset();
		_commandList.Reset(allocator, _terrainPipeline);
		_commandList.CopyTextureRegion(
			new TextureCopyLocation(_cliffTexture, 0), 0, 0, 0,
			new TextureCopyLocation(upload, footprints[0]), null);
		_commandList.ResourceBarrierTransition(_cliffTexture, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		_commandList.Close();
		_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
		_gpuFence.Wait(_gpuFence.Signal(_queue));

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		DescriptorTable.Advance(ref handle, increment, 2);
		_device.CreateSrvNoted(_cliffTexture, null, handle);
		CreateIrradianceCubes();
	}

	// ------------------------------------------------------------------------------- bake pool
	// Engine slice cache (TERRAIN-BAKE-PORT.md §5/§10, ENGINE-TERRAIN-BAKE-ARRAYS.md): N slices =
	// trunc(budget * TerrainCacheSizeFactor) / 425,984 (the engine's per-slice-set cost of its four
	// compressed arrays, FUN_141ebc8b0). Budget: 209,715,200 read live (settings+0x164; writer NOT
	// FOUND). A slice is taken when a selected node is baked and returned, least recently used
	// first, when the pool is empty (RecycleTerrainBakeSlice 0x141ddfdd0 / EvictTerrainBakeNode
	// 0x141eb9dc0). Per frame at most settings+0x170 = 5 nodes are baked (read live); screenshots
	// lift the limit like TERRAIN_DISABLE_BAKE_LIMIT_THIS_FRAME (render message 0x9b).
	private const long EngineSliceSetBytes = 425984;

	/// <summary>
	/// The bake budget while the scene's bypass byte is set: SelectVisibleTerrainChunks 0x141da64b0
	/// (141da64ce CMP byte [scene+0x1d8],0 / 141da64db MOV EAX,0x270f / 141da64e0 CMOVNZ EDX,EAX)
	/// replaces settings+0x170 with 0x270f = 9999.
	/// </summary>
	private static int EngineBakeLimitBypass => (int)(IslandEditor.Core.Games.EngineConstant.Immediate(0x141da64db, "B8", 4, "TerrainBakeLimitBypass") ?? 0);

	/// <summary>
	/// scene+0x1d8 (gTerrainScene = [0x1462bc670]): set by render message 0x9b
	/// TERRAIN_DISABLE_BAKE_LIMIT_THIS_FRAME (141c4ce15) and by every 0x8f TERRAIN_SET_NODE_DATA, whose
	/// handler 0x141c648c0 stores the node mesh through 0x141dd9c60 and then sets the byte (141c6498f);
	/// cleared by ResetTerrainSceneLists 0x141da5210 (141da554f XOR EAX,EAX / 141da5573 MOV [R15+0x1d8],AL).
	/// The viewer sets it when a chunk's mesh is delivered (Load) and clears it after the frame's selection.
	/// </summary>
	private bool _bakeLimitBypass;

	/// <summary>117's refinement rule prints its predicate, thresholds and node counts once per island.</summary>
	private bool _refinement117Reported;

	private TerrainBakeTargets? _bakeTargets;

	private int _bakeSlices;

	private int _bakeCellsX;

	private int _bakeCellsZ;

	private float _bakeCellSize;

	private TerrainBakePool? _bakePool;

	private int _bakedTotal;

	private double _bakeLogTime = -10.0;

	// The viewer's own terrain bake is enabled again (the user asked for it). It is still a C#
	// re-implementation of terrain_baking.fx, not the shipped compiled psBakeSplat; the log says so.
	// ISLAND_NO_BAKE=1 turns it off and runs the per-pixel material composite instead.
	private bool _bakeDisabled = ViewerSwitches.NoBake;

	private void CreateBakePool(TerrainMesh terrain)
	{
		int tier = ViewDistanceTier ?? -1;
		float factor = TerrainBuilder.Quality?.TerrainCacheFactor(tier) ?? 0f;
		int edge = terrain.BakedTexSize;
		// The engine's budget is bytes (settings+0x164 x TerrainCacheSizeFactor, 0x141eba720); its slice count is that
		// budget over the BC1/BC4 set it stores. This pool stores two uncompressed RGBA8 arrays with 3 levels
		// (1 + 1/4 + 1/16), so the same byte budget divided by that cost. Using the engine's count with uncompressed
		// slices allocated 6.6x the engine's memory (2,003 MiB instead of 310 MiB at 512^2).
		long sliceBytes = 2L * edge * edge * 4 * 21 / 16;
		_bakeCellSize = terrain.NodeSpanByLevel.TryGetValue(Math.Max(terrain.MinMeshLevel, terrain.NodeSpanByLevel.Keys.DefaultIfEmpty(0).Min()), out int cell) ? cell : 0;
		bool usable = !_bakeDisabled && _bakePipeline != null && _nodeBounds != null && edge > 0 && factor > 0f && _bakeCellSize > 0f;
		if (usable)
		{
			_bakeSlices = (int)((long)(TerrainQuality.Active.BakeBudgetBytes * factor) / sliceBytes);
			_bakeCellsX = Math.Max(1, (int)MathF.Ceiling(terrain.GridWorldX / _bakeCellSize));
			_bakeCellsZ = Math.Max(1, (int)MathF.Ceiling(terrain.GridWorldZ / _bakeCellSize));
			// Device limit, not game data: a Texture2DArray holds at most
			// D3D12_REQ_TEXTURE2D_ARRAY_AXIS_DIMENSION = 2048 slices, and the indirection packs slice+1
			// into 12 bits (4095). The engine's own N must fit; if it does not, the bake is rejected
			// and printed (never truncated to a smaller pool).
			const int D3D12MaxArraySlices = 2048;
			if (_bakeSlices > D3D12MaxArraySlices)
			{
				Console.WriteLine($"RenderOmission  terrain bake: the engine's slice count {_bakeSlices} exceeds the D3D12 Texture2DArray limit of {D3D12MaxArraySlices}; the pool is not created and every pixel runs the per-pixel composite");
			}
			usable = _bakeSlices > 0 && _bakeSlices <= D3D12MaxArraySlices;
		}
		if (!usable)
		{
			Console.WriteLine(_bakeDisabled
				? "RenderOmission  terrain bake: the viewer's own C# bake is disabled (the shipped compiled psBakeSplat/psBakeGritSplat/psGenerateMip are not bound); every pixel runs the per-pixel material composite"
				: $"NOT FOUND  terrain bake pool: edge {edge}, factor {factor}, floor cell {_bakeCellSize} WS, bake pipeline {(_bakePipeline != null)}; the per-pixel composite is used");
			_bakeSlices = 0;
			_bakeCellsX = _bakeCellsZ = 1;
		}
		_bakeTargets = new TerrainBakeTargets(_device, _srvHeap, edge, _bakeSlices, _bakeCellsX, _bakeCellsZ, FrameCount);
		if (_bakeSlices == 0)
		{
			return;
		}
		_bakePool = new TerrainBakePool(_bakeSlices, _bakeCellsX, _bakeCellsZ, _bakeCellSize);
		Console.WriteLine($"bake     slice pool {_bakeSlices} slice(s) = trunc({TerrainQuality.Active.BakeBudgetBytes:N0} B (settings+0x164, live) x {factor:0.##} (tier TerrainCacheSizeFactor)) / {sliceBytes:N0} B, {edge}^2, indirection {_bakeCellsX}x{_bakeCellsZ} cells of {_bakeCellSize} WS, at most {TerrainQuality.Active.BakesPerFrame} bake(s) per frame (settings+0x170, live), {EngineBakeLimitBypass} on a frame that received node data or a screenshot (scene+0x1d8 bypass, 0x141da64db)");
		Console.WriteLine($"RenderOmission  terrain bake: slices are uncompressed RGBA8 x2 ({_bakeSlices * 2L * edge * edge * 4 * 21 / 16 / 1048576.0:0} MiB with 3 levels) instead of the engine's BC1/BC4 x4 ({_bakeSlices * EngineSliceSetBytes / 1048576.0:0} MiB); height and gloss share the alpha channels at {edge}^2 instead of 256^2 arrays (the engine keeps 2 levels on those)");
	}

	private void BakeFrame(bool screenshot)
	{
		if (_bakePool == null || _bakeTargets == null || _nodeBounds == null || _bakePipeline == null)
		{
			return;
		}
		float aspect = (float)_width / _height;
		Matrix4x4 viewProjection = _camera.ViewProjection(aspect);
		Vector4[] frustum = new Vector4[6];
		ExtractFrustum(viewProjection, frustum);
		List<TerrainNodeSelection.Node> nodes = SelectTerrainNodes(frustum, out _);
		LastNodeSelection = nodes;

		// Screenshots post 0x9b; a frame that received node mesh data has the byte set by 0x8f.
		int budget = screenshot || _bakeLimitBypass ? EngineBakeLimitBypass : TerrainQuality.Active.BakesPerFrame;
		_bakeLimitBypass = false; // ResetTerrainSceneLists 0x141da5210
		List<(TerrainNodeSelection.Node Node, int Slot)> toBake = _bakePool.Assign(nodes, _camera.Position, budget);

		if (toBake.Count > 0)
		{
			_bakeTargets.BeginBake(_commandList);
			BindTerrainRoot(_bakePipeline);
			foreach (var (node, slot) in toBake)
			{
				_bakeTargets.BindSlice(_commandList, slot);
				DrawBakeRect(node.X, node.Z, node.Size);
			}
			_bakeTargets.EndBake(_commandList);
			// TerrainGenerateMip follows the node bake (TERRAIN-BAKE.md pass 6). The next pass that draws
			// rebinds its own root signature, pipeline and heaps.
			_bakeTargets.GenerateMips(_commandList, toBake.Select(b => b.Slot).ToList());
			_bakedTotal += toBake.Count;
		}
		_bakeTargets.UploadIndirection(_commandList, _bakePool.BuildIndirection(nodes), _frameIndex);

		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _bakeLogTime >= 2.0 || screenshot)
		{
			_bakeLogTime = now;
			int baked = nodes.Count(_bakePool.IsBaked);
			Console.WriteLine($"bake     {nodes.Count} node(s) selected by level {{{string.Join(" ", nodes.GroupBy(n => n.Level).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"))}}}, {baked} baked, {toBake.Count} baked this frame, pool {_bakePool.InUse}/{_bakeSlices} in use, {_bakedTotal} bake(s) so far");
		}
	}

	/// <summary>Root signature, heaps and tables the terrain shaders need, for a pass of its own.</summary>
	private void BindTerrainRoot(ID3D12PipelineState pipeline)
	{
		_commandList.SetPipelineState(pipeline);
		_commandList.SetGraphicsRootSignature(_rootSignature);
		_commandList.SetDescriptorHeaps(_srvHeap);
		_commandList.SetGraphicsRootDescriptorTable(1, _srvHeap.GetGPUDescriptorHandleForHeapStart());
		if (_scatteringBuffer != null)
		{
			_commandList.SetGraphicsRootConstantBufferView(2, UploadScattering());
		}
		uint inc = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle tintCbv = _srvHeap.GetGPUDescriptorHandleForHeapStart();
		tintCbv.Ptr += (ulong)(inc * 23u);
		_commandList.SetGraphicsRootDescriptorTable(3, tintCbv);
		_commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
	}

	/// <summary>Draws the resident terrain over one square with the top-down bake projection.</summary>
	private int DrawBakeRect(float minX, float minZ, float span)
	{
		float sc = 2f / span;
		Matrix4x4 ortho = new(
			sc, 0f, 0f, 0f,
			0f, 0f, 0f, 0f,
			0f, -sc, 0f, 0f,
			-minX * sc - 1f, minZ * sc + 1f, 0.5f, 1f);
		float[] constants = BuildConstants(1f, _lightDirection);
		float[] m = [ortho.M11, ortho.M12, ortho.M13, ortho.M14, ortho.M21, ortho.M22, ortho.M23, ortho.M24, ortho.M31, ortho.M32, ortho.M33, ortho.M34, ortho.M41, ortho.M42, ortho.M43, ortho.M44];
		Array.Copy(m, constants, 16);
		_commandList.SetGraphicsRoot32BitConstants(0, constants, 0);
		int drawn = 0;
		foreach (ResidentChunk chunk in _resident.Values)
		{
			float r = chunk.Radius;
			if (chunk.Center.X + r < minX || chunk.Center.X - r > minX + span || chunk.Center.Z + r < minZ || chunk.Center.Z - r > minZ + span)
			{
				continue;
			}
			_commandList.IASetVertexBuffers(0, new VertexBufferView(chunk.VertexBuffer.GPUVirtualAddress, (uint)(chunk.VertexCount * TerrainVertex.Stride), TerrainVertex.Stride));
			_commandList.IASetIndexBuffer(chunk.IndexBuffer.GPUVirtualAddress, (uint)(chunk.IndexCount * 4), Format.R32_UInt);
			FrameStats.CountIndexedDraw(chunk.IndexCount, 1);
			_commandList.DrawIndexedInstanced(chunk.IndexCount, 1, 0, 0, 0);
			drawn++;
		}
		return drawn;
	}
}

