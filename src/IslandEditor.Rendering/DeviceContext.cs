using System;
using Vortice.Direct3D12;

namespace IslandEditor.Rendering;

/// <summary>
/// The D3D12 device and the direct queue that submits its work, with one owner and one disposal order
/// (queue before device). Creation still happens in the viewer, which knows the adapter, the Agility
/// factory and the debug layer; this type owns the handles from the moment they exist.
/// </summary>
internal sealed class DeviceContext : IDisposable
{
	public ID3D12Device Device { get; private set; } = null!;

	public ID3D12CommandQueue Queue { get; private set; } = null!;

	public bool HasDevice => Device != null;

	public bool HasQueue => Queue != null;

	public void AttachDevice(ID3D12Device device) => Device = device;

	public void AttachQueue(ID3D12CommandQueue queue) => Queue = queue;

	public void Dispose()
	{
		// Idempotent: the viewer disposes the context on both the normal and the exception path, and the
		// second call used to touch an already-released COM pointer.
		ID3D12CommandQueue? queue = Queue;
		Queue = null!;
		queue?.Dispose();
		ID3D12Device? device = Device;
		Device = null!;
		device?.Dispose();
	}
}
