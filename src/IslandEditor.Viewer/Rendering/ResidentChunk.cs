using System.Numerics;
using Vortice.Direct3D12;

namespace IslandEditor.Viewer;

/// <summary>A resident terrain chunk: its GPU buffers, size and bounding sphere.</summary>
internal sealed class ResidentChunk
{
	public required ID3D12Resource VertexBuffer { get; init; }
	public required ID3D12Resource IndexBuffer { get; init; }
	public required uint VertexCount { get; init; }
	public required uint IndexCount { get; init; }
	public required long Bytes { get; init; }
	public required Vector3 Center { get; init; }
	public required float Radius { get; init; }
}
