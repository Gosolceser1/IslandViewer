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

/// <summary>Debug-device validation drain, GPU timers, exposure readback, tint dump and BakeTest.</summary>
public sealed partial class Dx12Viewer
{
	/// <summary>
	/// Drains the D3D12 InfoQueue when --debug-device is on. Severity maps to the engine levels:
	/// CORRUPTION is EMERGENCY, ERROR is ERROR, WARNING is WARNING, INFO is INFO, MESSAGE is DEBUG.
	/// Each line carries <c>d3d12:&lt;MessageID&gt;</c> so validation messages count per key.
	/// <para>
	/// The vtable is called directly because this Vortice build does not expose
	/// <c>GetNumStoredMessages</c>/<c>GetMessage</c> on the bound interface: IUnknown is slots 0-2,
	/// <c>ClearStoredMessages</c> is 4, <c>GetMessage</c> is 5 and <c>GetNumStoredMessages</c> is 8
	/// (d3d12sdklayers.h order).
	/// </para>
	/// </summary>
	private void DrainValidation()
	{
		IntPtr queue = _validationQueuePointer;
		if (queue == IntPtr.Zero)
		{
			return;
		}
		IntPtr vtable = Marshal.ReadIntPtr(queue);
		GetNumStoredMessagesFn countFn = Marshal.GetDelegateForFunctionPointer<GetNumStoredMessagesFn>(Marshal.ReadIntPtr(vtable, 8 * 8));
		GetMessageFn messageFn = Marshal.GetDelegateForFunctionPointer<GetMessageFn>(Marshal.ReadIntPtr(vtable, 8 * 5));
		ClearStoredMessagesFn clearFn = Marshal.GetDelegateForFunctionPointer<ClearStoredMessagesFn>(Marshal.ReadIntPtr(vtable, 8 * 4));
		ulong count = countFn(queue);
		for (ulong i = 0; i < count; i++)
		{
			nuint length = 0;
			messageFn(queue, i, IntPtr.Zero, ref length);
			if (length == 0)
			{
				continue;
			}
			IntPtr buffer = Marshal.AllocHGlobal((int)length);
			try
			{
				messageFn(queue, i, buffer, ref length);
				int severity = Marshal.ReadInt32(buffer, 4);
				int id = Marshal.ReadInt32(buffer, 8);
				IntPtr description = Marshal.ReadIntPtr(buffer, 16);
				string text = Marshal.PtrToStringAnsi(description) ?? "";
				LogLevel level = ValidationSeverity.ToLogLevel(severity);
				if (ValidationSeverity.FailsValidation(severity))
				{
					_validationErrors++;
				}
				DebugLog.Engine(LogModule.Rd3d, "CDevice3D12", level, $"d3d12:{id} {text}");
			}
			finally
			{
				Marshal.FreeHGlobal(buffer);
			}
		}
		clearFn(queue);
	}

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate ulong GetNumStoredMessagesFn(IntPtr self);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate int GetMessageFn(IntPtr self, ulong index, IntPtr message, ref nuint length);

	[UnmanagedFunctionPointer(CallingConvention.StdCall)]
	private delegate void ClearStoredMessagesFn(IntPtr self);

	/// <summary>Validation errors seen when --debug-device is on; the process exits non-zero if any.</summary>
	public int ValidationErrors => _validationErrors;

	/// <summary>Reads the uploaded tint texture back to a PNG (diagnostic for the tint pass).</summary>
	public void SaveTint(string path)
	{
		ResourceDescription description = _tintTexture.Description;
		int width = (int)description.Width;
		int height = (int)description.Height;
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;
		using ID3D12Resource readback = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Readback),
			HeapFlags.None,
			ResourceDescription.Buffer(totalBytes, ResourceFlags.None, 0),
			ResourceStates.CopyDest,
			null);

		_allocators[0].Reset();
		_commandList.Reset(_allocators[0], _terrainPipeline);
		_commandList.ResourceBarrierTransition(_tintTexture, ResourceStates.AllShaderResource, ResourceStates.CopySource);
		_commandList.CopyTextureRegion(
			new TextureCopyLocation(readback, footprints[0]),
			0,
			0,
			0,
			new TextureCopyLocation(_tintTexture, 0),
			null);
		_commandList.ResourceBarrierTransition(_tintTexture, ResourceStates.CopySource, ResourceStates.AllShaderResource);
		_commandList.Close();
		_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
		_fenceValue++;
		_queue.Signal(_fence, _fenceValue);
		WaitForFenceValue(_fenceValue);

		Span<byte> mapped = readback.Map<byte>(0, (int)totalBytes);
		byte[] rgba = new byte[width * height * 4];
		for (int y = 0; y < height; y++)
		{
			mapped.Slice((int)(y * rowPitch), width * 4).CopyTo(rgba.AsSpan(y * width * 4, width * 4));
		}
		readback.Unmap(0, null);
		PngWriter.Write(path, width, height, rgba);
		Console.WriteLine($"tint gpu  {width}x{height}  ->  {path}");
	}

	/// <summary>
	/// Copies <c>cExposureBuffer[0]</c> back once per process and reports the number the shipped
	/// compute chain produced for this frame, next to the settings that produced it. The copy runs
	/// on its own command list after the frame's fence, so the recorded frame is unchanged.
	/// </summary>
	private void ReadEyeExposureOnce()
	{
		if (_eye.ExposureLogged || _eye.Failed
			|| _eye.ExposureBuffer == null || _eye.ExposureReadback == null)
		{
			return;
		}
		_eye.ExposureLogged = true;
		try
		{
			ID3D12CommandAllocator allocator = _allocators[0];
			allocator.Reset();
			_commandList.Reset(allocator, _terrainPipeline);
			_eye.RecordExposureCopy(_commandList);
			_commandList.Close();
			_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
			_fenceValue++;
			_queue.Signal(_fence, _fenceValue);
			WaitForFenceValue(_fenceValue);
			Span<byte> mapped = _eye.ExposureReadback.Map<byte>(0, sizeof(float));
			_eye.ExposureValue = System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(mapped);
			_eye.ExposureReadback.Unmap(0, null);
			Console.WriteLine($"eye      cExposureBuffer[0] = {_eye.ExposureValue:0.######} for this frame (csCalculateExposure over {_width}x{_height}: 64-bin log2-luminance histogram, window [{_eye.Settings.HistogramMin:0.####}, {_eye.Settings.HistogramMax:0.####}], filter {_eye.Settings.HistogramFilterMin:0.####}/{_eye.Settings.HistogramFilterMax:0.####}, clamp [{_eye.Settings.MinExposure:0.####}, {_eye.Settings.MaxExposure:0.####}], steady-state blend); the combine multiplies scene rgb by it at posteffect_aa_bloom.fx:412");
			// Metric with bounds: the summary carries the value and Log warns when it sits on a clamp.
			Log.Metric("exposure", _eye.ExposureValue, _eye.Settings.MinExposure, _eye.Settings.MaxExposure);
		}
		catch (Exception ex)
		{
			Console.WriteLine($"RenderOmission  eye adaptation: cExposureBuffer[0] could not be read back ({ex.Message}); the combine still multiplies by whatever the chain wrote");
		}
	}

	/// <summary>
	/// Bake test (viewer diagnostic, ISLAND_BAKE_TEST=&lt;dir&gt;[;&lt;span WS&gt;]): bakes the square of
	/// <paramref name="spanWs"/> world units centred on the camera target into the four bake targets
	/// at TERRAIN_BAKED_TEX_SIZE, reads them back and writes one PNG per target plus coverage and
	/// mean values. It runs the same ComposeTerrainMaterials the surface runs, so it checks the bake
	/// path before the surface is switched to sampled slices.
	/// </summary>
	public string BakeTest(string directory, float spanWs, int edgeOverride = 0)
	{
		if (_bakePipeline == null || _bakedTexSize <= 0)
		{
			string why = _bakePipeline == null ? "bake pipeline not created" : "TERRAIN_BAKED_TEX_SIZE NOT FOUND";
			Console.WriteLine($"NOT FOUND  bake test: {why}");
			return why;
		}
		Directory.CreateDirectory(directory);
		// Residency is filled per frame; the test can run before the first frame.
		UpdateResidency(_camera.Position);
		// edgeOverride is a test-only density (the comparison bakes a fine reference); 0 = the
		// shipped TERRAIN_BAKED_TEX_SIZE.
		int edge = edgeOverride > 0 ? edgeOverride : _bakedTexSize;
		Vector3 centre = _camera.Target;
		float minX = centre.X - spanWs * 0.5f;
		float minZ = centre.Z - spanWs * 0.5f;
		// Top-down orthographic map: world (x, z) -> clip (-1..1, 1..-1), so texel (u, v) runs along
		// +X / +Z from (minX, minZ), the direction the .tmc UV runs (Probe uvspan). Row-vector
		// convention, as Camera.ViewProjection.
		float s = 2f / spanWs;
		Matrix4x4 ortho = new(
			s, 0f, 0f, 0f,
			0f, 0f, 0f, 0f,
			0f, -s, 0f, 0f,
			-minX * s - 1f, minZ * s + 1f, 0.5f, 1f);

		ID3D12Resource[] targets = new ID3D12Resource[BakeFormats.Length];
		ID3D12DescriptorHeap rtvHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.RenderTargetView, (uint)targets.Length, DescriptorHeapFlags.None, 0));
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		CpuDescriptorHandle[] rtvs = new CpuDescriptorHandle[targets.Length];
		for (int i = 0; i < targets.Length; i++)
		{
			targets[i] = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
				ResourceDescription.Texture2D(BakeFormats[i], (uint)edge, (uint)edge, 1, 1, 1, 0, ResourceFlags.AllowRenderTarget),
				ResourceStates.RenderTarget, new ClearValue(BakeFormats[i], new Color4(0f, 0f, 0f, 0f)));
			rtvs[i] = rtvHeap.GetCPUDescriptorHandleForHeapStart();
			rtvs[i].Ptr += (nuint)(i * rtvIncrement);
			_device.CreateRenderTargetView(targets[i], null, rtvs[i]);
		}
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[targets.Length];
		ulong[] offsets = new ulong[targets.Length];
		ulong total = 0;
		for (int i = 0; i < targets.Length; i++)
		{
			PlacedSubresourceFootPrint[] fp = new PlacedSubresourceFootPrint[1];
			_device.GetCopyableFootprints(targets[i].Description, 0, 1, 0, fp, new uint[1], new ulong[1], out ulong bytes);
			total = (total + 511ul) & ~511ul; // D3D12_TEXTURE_DATA_PLACEMENT_ALIGNMENT
			fp[0].Offset = total;
			footprints[i] = fp[0];
			offsets[i] = total;
			total += bytes;
		}
		using ID3D12Resource readback = _device.CreateCommittedResource(new HeapProperties(HeapType.Readback), HeapFlags.None,
			ResourceDescription.Buffer(total, ResourceFlags.None, 0), ResourceStates.CopyDest, null);

		ID3D12CommandAllocator allocator = _allocators[0];
		allocator.Reset();
		_commandList.Reset(allocator, _bakePipeline);
		foreach (CpuDescriptorHandle rtv in rtvs)
		{
			_commandList.ClearRenderTargetView(rtv, new Color4(0f, 0f, 0f, 0f));
		}
		_commandList.OMSetRenderTargets(rtvs, null);
		_commandList.RSSetViewport(new Viewport(0, 0, edge, edge, 0f, 1f));
		_commandList.RSSetScissorRects([new RawRect(0, 0, edge, edge)]);
		_commandList.SetGraphicsRootSignature(_rootSignature);
		_commandList.SetDescriptorHeaps(_srvHeap);
		_commandList.SetGraphicsRootDescriptorTable(1, _srvHeap.GetGPUDescriptorHandleForHeapStart());
		if (_scatteringBuffer != null)
		{
			_commandList.SetGraphicsRootConstantBufferView(2, UploadScattering());
		}
		{
			uint inc = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
			GpuDescriptorHandle tintCbv = _srvHeap.GetGPUDescriptorHandleForHeapStart();
			tintCbv.Ptr += (ulong)(inc * 23u);
			_commandList.SetGraphicsRootDescriptorTable(3, tintCbv);
		}
		float[] constants = BuildConstants(1f, _lightDirection);
		float[] m = [ortho.M11, ortho.M12, ortho.M13, ortho.M14, ortho.M21, ortho.M22, ortho.M23, ortho.M24, ortho.M31, ortho.M32, ortho.M33, ortho.M34, ortho.M41, ortho.M42, ortho.M43, ortho.M44];
		Array.Copy(m, constants, 16);
		_commandList.SetGraphicsRoot32BitConstants(0, constants, 0);
		_commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
		int drawn = 0;
		foreach (ResidentChunk chunk in _resident.Values)
		{
			float r = chunk.Radius;
			if (chunk.Center.X + r < minX || chunk.Center.X - r > minX + spanWs || chunk.Center.Z + r < minZ || chunk.Center.Z - r > minZ + spanWs)
			{
				continue;
			}
			_commandList.IASetVertexBuffers(0, new VertexBufferView(chunk.VertexBuffer.GPUVirtualAddress, (uint)(chunk.VertexCount * TerrainVertex.Stride), TerrainVertex.Stride));
			_commandList.IASetIndexBuffer(chunk.IndexBuffer.GPUVirtualAddress, (uint)(chunk.IndexCount * 4), Format.R32_UInt);
			FrameStats.CountIndexedDraw(chunk.IndexCount, 1);
			_commandList.DrawIndexedInstanced(chunk.IndexCount, 1, 0, 0, 0);
			drawn++;
		}
		for (int i = 0; i < targets.Length; i++)
		{
			_commandList.ResourceBarrierTransition(targets[i], ResourceStates.RenderTarget, ResourceStates.CopySource);
			_commandList.CopyTextureRegion(new TextureCopyLocation(readback, footprints[i]), 0, 0, 0, new TextureCopyLocation(targets[i], 0), null);
		}
		_commandList.Close();
		Stopwatch clock = Stopwatch.StartNew();
		_queue.ExecuteCommandLists([_commandList]);
		DrainValidation();
		_fenceValue++;
		_queue.Signal(_fence, _fenceValue);
		WaitForFenceValue(_fenceValue);
		double gpuMs = clock.Elapsed.TotalMilliseconds;

		Span<byte> mapped = readback.Map<byte>(0, (int)total);
		var report = new System.Text.StringBuilder();
		report.Append($"bake     test {spanWs:0.###} WS square at ({minX:0.##}, {minZ:0.##}), {edge}^2 = {edge / spanWs:0.#} texel/WS, {drawn} chunk draw(s), submit+wait {gpuMs:0.0} ms:");
		for (int i = 0; i < targets.Length; i++)
		{
			int channels = BakeFormats[i] switch { Format.R8_UNorm => 1, Format.R8G8_UNorm => 2, _ => 4 };
			uint pitch = footprints[i].Footprint.RowPitch;
			byte[] rgba = new byte[edge * edge * 4];
			double sum0 = 0, sum1 = 0, sum2 = 0;
			int covered = 0;
			for (int y = 0; y < edge; y++)
			{
				ReadOnlySpan<byte> row = mapped.Slice((int)(offsets[i] + (ulong)y * pitch), edge * channels);
				for (int x = 0; x < edge; x++)
				{
					byte c0 = row[x * channels];
					byte c1 = channels > 1 ? row[x * channels + 1] : c0;
					byte c2 = channels > 2 ? row[x * channels + 2] : c0;
					byte a = channels == 4 ? row[x * channels + 3] : channels == 2 ? row[x * channels + 1] : (byte)255;
					int o = (y * edge + x) * 4;
					rgba[o] = c0;
					rgba[o + 1] = channels == 2 ? c0 : c1;
					rgba[o + 2] = channels == 2 ? c0 : c2;
					rgba[o + 3] = 255;
					if (a > 0)
					{
						covered++;
						sum0 += c0; sum1 += c1; sum2 += c2;
					}
				}
			}
			string path = Path.Combine(directory, $"bake_{BakeTargetNames[i]}.png");
			PngWriter.Write(path, edge, edge, rgba);
			double n = Math.Max(1, covered);
			report.Append($"  {BakeTargetNames[i]} covered {covered * 100.0 / (edge * edge):0.#}% mean ({sum0 / n / 255:0.###}, {sum1 / n / 255:0.###}, {sum2 / n / 255:0.###})");
		}
		readback.Unmap(0, null);
		foreach (ID3D12Resource target in targets)
		{
			target.Dispose();
		}
		rtvHeap.Dispose();
		Console.WriteLine(report.ToString());
		Console.WriteLine($"bake     test PNGs: {Path.Combine(directory, "bake_*.png")}");
		return report.ToString();
	}
}
