using Vortice.Direct3D12;

namespace IslandEditor.Rendering.Passes;

/// <summary>
/// Creates GPU-local (DEFAULT heap) vertex and index buffers and fills them on a dedicated COPY
/// queue, batched: <see cref="Create"/> only records a copy, <see cref="Flush"/> submits every
/// recorded copy at once and waits for it.
///
/// <para>Why: the D3D12 guide says upload-heap memory is for data "the CPU will write once and the
/// GPU will read once"; geometry the GPU reads every frame belongs in a DEFAULT resource filled by
/// <c>CopyBufferRegion</c> (learn.microsoft.com/windows/win32/direct3d12/uploading-resources), and
/// streaming uploads belong on a copy queue (…/user-mode-heap-synchronization). Terrain chunks and
/// prop meshes used to live in upload memory, which the GPU reads over PCIe on every draw.</para>
///
/// <para>The destination is created in <c>COMMON</c>: a buffer is promoted implicitly from
/// <c>COMMON</c> to the copy-destination state on the copy queue and to vertex/index-buffer read on
/// the direct queue, and decays back to <c>COMMON</c> when the copy queue's work completes, so no
/// barrier is recorded. The bytes the GPU reads are the same bytes as before; only where they live
/// changes. A buffer must not be drawn before the <see cref="Flush"/> that follows its
/// <see cref="Create"/>.</para>
/// </summary>
internal sealed class StaticBufferUploader : IDisposable
{
	private readonly ID3D12Device _device;
	private readonly ID3D12CommandQueue _queue;
	private readonly ID3D12CommandAllocator _allocator;
	private readonly ID3D12GraphicsCommandList _list;
	private readonly ID3D12Fence _fence;
	private readonly AutoResetEvent _event = new(false);
	private readonly List<ID3D12Resource> _staging = new();
	private ulong _fenceValue;
	private bool _recording;

	public StaticBufferUploader(ID3D12Device device)
	{
		_device = device;
		_queue = device.CreateCommandQueue(CommandListType.Copy, CommandQueuePriority.Normal, CommandQueueFlags.None, 0);
		_allocator = device.CreateCommandAllocator(CommandListType.Copy);
		_list = device.CreateCommandList<ID3D12GraphicsCommandList>(0, CommandListType.Copy, _allocator, null);
		_list.Close();
		_fence = device.CreateFence(0, FenceFlags.None);
	}

	/// <summary>Bytes recorded since the last flush, and totals for the run (a timing metric).</summary>
	public long PendingBytes { get; private set; }

	public long TotalBytes { get; private set; }

	public int TotalBuffers { get; private set; }

	public int Flushes { get; private set; }

	/// <summary>Records the copy of <paramref name="data"/> into a new DEFAULT-heap buffer.</summary>
	public ID3D12Resource Create(ReadOnlySpan<byte> data)
	{
		if (!_recording)
		{
			_allocator.Reset();
			_list.Reset(_allocator, null);
			_recording = true;
		}
		ulong bytes = (ulong)Math.Max(1, data.Length);
		ResourceDescription description = ResourceDescription.Buffer(bytes, ResourceFlags.None, 0);
		ID3D12Resource destination = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.Common, null);
		if (data.IsEmpty)
		{
			return destination;
		}
		ID3D12Resource staging = GpuUpload.CreateBuffer(_device, bytes);
		Span<byte> mapped = staging.Map<byte>(0, data.Length);
		data.CopyTo(mapped);
		staging.Unmap(0, null);
		_list.CopyBufferRegion(destination, 0, staging, 0, (ulong)data.Length);
		_staging.Add(staging);
		PendingBytes += data.Length;
		TotalBytes += data.Length;
		TotalBuffers++;
		return destination;
	}

	/// <summary>Submits every recorded copy and blocks until the copy queue has finished them.</summary>
	public void Flush()
	{
		if (!_recording)
		{
			return;
		}
		_list.Close();
		_queue.ExecuteCommandLists([_list]);
		_fenceValue++;
		_queue.Signal(_fence, _fenceValue);
		if (_fence.CompletedValue < _fenceValue)
		{
			_fence.SetEventOnCompletion(_fenceValue, _event);
			_event.WaitOne();
		}
		foreach (ID3D12Resource staging in _staging)
		{
			staging.Dispose();
		}
		_staging.Clear();
		_recording = false;
		PendingBytes = 0;
		Flushes++;
	}

	public void Dispose()
	{
		Flush();
		_event.Dispose();
		_fence.Dispose();
		_list.Dispose();
		_allocator.Dispose();
		_queue.Dispose();
	}
}
