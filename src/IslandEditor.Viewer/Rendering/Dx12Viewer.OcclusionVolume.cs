using IslandEditor.Core.Terrain;
using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Viewer;

/// <summary>
/// <c>cOcclusionProbeTex</c> for the shipped plant shaders: each placed prop's <c>.brp</c> <c>ProbeGrid</c> summed into one
/// terrain-following volume by <see cref="OcclusionProbeVolume"/>.
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The grid object's constructor literals: <c>+0x134</c> cLSAOFactor at <c>0x141e87492</c>, <c>+0x138</c> cLSAOMaximum at <c>0x141e8749c</c>.</summary>
	private const float LsaoFactor = 1f, LsaoMaximum = 0.75f;

	/// <summary><c>cProbeFading</c>, literals at <c>0x141e67e8d</c> and <c>0x141e67e97</c>.</summary>
	private const float ProbeFadeDistance = 60f, ProbeFalloffDistance = 8f;

	private ID3D12Resource? _occlusionVolume;
	private int _occlusionSizeX, _occlusionSizeZ;

	private void CreateOcclusionVolume(PropScene props, ArchiveGameDataSource source)
	{
		EnsurePropHeightTexture();
		if (_propHeightWorld is not { } heights || _terrain is not { } terrain)
		{
			Log.Omission("RO-LSAO-VOLUME", "shipped.lsao", "shipped plants LSAO: no terrain height for the probe layers; cLSAOFactor stays 0");
			return;
		}
		int sizeX = (int)MathF.Ceiling(terrain.GridWorldX), sizeZ = (int)MathF.Ceiling(terrain.GridWorldZ);
		if (sizeX <= 0 || sizeZ <= 0)
		{
			Log.Omission("RO-LSAO-VOLUME", "shipped.lsao", "shipped plants LSAO: the terrain has no world size; cLSAOFactor stays 0");
			return;
		}
		Dictionary<string, ProbeGrid?> grids = new(StringComparer.OrdinalIgnoreCase);
		HashSet<(string Path, Vector3 Position)> placed = [];
		List<ProbeGridPlacement> placements = [];
		int noGrid = 0;
		string? firstProblem = null;
		foreach (IslandPropInstance instance in props.Instances)
		{
			if (instance.FileIndex < 0 || instance.FileIndex >= props.Models.Count)
			{
				continue;
			}
			string descriptor = props.Models[instance.FileIndex].DescriptorPath;
			if (!descriptor.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			string path = Path.ChangeExtension(descriptor, ".brp");
			Vector3 position = new(instance.Position.X, instance.Position.Y, instance.Position.Z);
			// One prop can produce several models, one per material; its grid is placed once.
			if (!placed.Add((path, position)))
			{
				continue;
			}
			if (!grids.TryGetValue(path, out ProbeGrid? grid))
			{
				string reason = "not shipped";
				grid = source.TryFind(path, out _) ? ProbeGrid.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path, out reason) : null;
				grids[path] = grid;
				if (grid == null)
				{
					noGrid++;
					firstProblem ??= $"{path}: {reason}";
				}
			}
			if (grid != null)
			{
				placements.Add(new ProbeGridPlacement(grid, position, instance.Rotation, new Vector3(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)));
			}
		}
		if (placements.Count == 0)
		{
			Log.Omission("RO-LSAO-VOLUME", "shipped.lsao", $"shipped plants LSAO: no placed prop has a ProbeGrid (first: {firstProblem ?? "none"}); cLSAOFactor stays 0");
			return;
		}
		int width = terrain.CoarseWidth, rows = terrain.CoarseHeightSamples;
		float texels = CoarseHeightSampler.TexelsPerWorldUnit;
		float ColumnHeight(int x, int z)
		{
			int column = Math.Clamp((int)((x + 0.5f) * texels), 0, width - 1);
			int row = Math.Clamp((int)((z + 0.5f) * texels), 0, rows - 1);
			return heights[(row * width) + column];
		}
		Vector4[] summed = OcclusionProbeVolume.Sum(placements, sizeX, sizeZ, ColumnHeight);
		byte[] texelData = OcclusionProbeVolume.Encode(summed);
		if (Environment.GetEnvironmentVariable("ISLAND_LSAO_DUMP") is { Length: > 0 })
		{
			int nonZeroBytes = 0, nonZeroVoxels = 0;
			byte low = 255, high = 0;
			double mean = 0, constantSum = 0;
			foreach (byte value in texelData)
			{
				if (value != 0)
				{
					nonZeroBytes++;
				}
				low = Math.Min(low, value);
				high = Math.Max(high, value);
				mean += value;
			}
			foreach (Vector4 voxel in summed)
			{
				if (voxel != Vector4.Zero)
				{
					nonZeroVoxels++;
				}
				constantSum += voxel.X;
			}
			mean /= Math.Max(1, texelData.Length);
			Console.WriteLine($"shipped  LSAO volume stats: {texelData.Length} byte(s), {nonZeroBytes} non-zero ({100.0 * nonZeroBytes / Math.Max(1, texelData.Length):0.0} %), min {low}, max {high}, mean {mean:0.###}; float voxels {summed.Length}, {nonZeroVoxels} non-zero, constant-term sum {constantSum:0.###}");
		}
		UploadOcclusionVolume(texelData, sizeX, sizeZ);
		_occlusionSizeX = sizeX;
		_occlusionSizeZ = sizeZ;
		Console.WriteLine($"shipped  LSAO volume {sizeX}x{sizeZ}x{OcclusionProbeVolume.Layers} from {placements.Count} placement(s) of {grids.Count(pair => pair.Value != null)} .brp ProbeGrid(s); {noGrid} prop file(s) without a grid");
		Log.Omission("RO-LSAO-VOLUME", "shipped.lsao", "shipped plants LSAO: only prop ProbeGrids are summed (other contributors not traced); the column height source of [r15+0x28] is NOT FOUND and the CoarseHeightMap stands in; the directional turn uses the placement rotation (INFERRED); global illumination probes are off");
	}

	private void UploadOcclusionVolume(byte[] texels, int sizeX, int sizeZ)
	{
		ResourceDescription description = ResourceDescription.Texture3D(
			Format.R8G8B8A8_SNorm, (uint)sizeX, (uint)sizeZ, OcclusionProbeVolume.Layers, 1, ResourceFlags.None, TextureLayout.Unknown, 0);
		_occlusionVolume = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rowCounts = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rowCounts, rowSizes, out ulong totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;
		long slicePitch = (long)rowPitch * Math.Max(1u, rowCounts[0]);
		using ID3D12Resource upload = CreateUploadBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		for (int layer = 0; layer < OcclusionProbeVolume.Layers; layer++)
		{
			for (int z = 0; z < sizeZ; z++)
			{
				texels.AsSpan(((layer * sizeZ + z) * sizeX) * 4, sizeX * 4).CopyTo(mapped.Slice((int)((layer * slicePitch) + (z * rowPitch)), sizeX * 4));
			}
		}
		upload.Unmap(0, null);
		ID3D12CommandAllocator allocator = _allocators[0];
		allocator.Reset();
		_commandList.Reset(allocator, _terrainPipeline);
		_commandList.CopyTextureRegion(new TextureCopyLocation(_occlusionVolume, 0), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]), null);
		_commandList.ResourceBarrierTransition(_occlusionVolume, ResourceStates.CopyDest, ResourceStates.PixelShaderResource);
		_commandList.Close();
		_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
		_fenceValue++;
		_queue.Signal(_fence, _fenceValue);
		if (_fence.CompletedValue < _fenceValue)
		{
			_fence.SetEventOnCompletion(_fenceValue, _fenceEvent);
			_fenceEvent.WaitOne();
		}
	}

	private void WriteOcclusionSrv(CpuDescriptorHandle handle)
	{
		_device.CreateSrvNoted(_occlusionVolume, new ShaderResourceViewDescription
		{
			Format = Format.R8G8B8A8_SNorm,
			ViewDimension = ShaderResourceViewDimension.Texture3D,
			Shader4ComponentMapping = ShaderComponentMapping.Default,
			Texture3D = new Texture3DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
		}, handle);
	}

	private void WriteOcclusionConstants(IReadOnlyDictionary<string, DxbcShader.ConstantBuffer> buffers, Span<byte> perFrame)
	{
		if (_occlusionVolume == null || ShippedDiag("nolsao"))
		{
			return;
		}
		Set(buffers, "cbPerFrame", perFrame, "cLSAOFactor", LsaoFactor);
		Set(buffers, "cbPerFrame", perFrame, "cLSAOMaximum", LsaoMaximum);
		Set(buffers, "cbPerFrame", perFrame, "cProbeFading", ProbeFadeDistance, ProbeFalloffDistance);
		// Viewer rule: the whole island is one volume from the world origin, so its origin is zero and its size is the volume's.
		Set(buffers, "cbPerFrame", perFrame, "cProbeTexSizeRec", 1f / _occlusionSizeX, 1f / _occlusionSizeZ, 1f / OcclusionProbeVolume.Layers);
	}
}
