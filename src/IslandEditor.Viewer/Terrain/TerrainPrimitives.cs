using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using System.Runtime.InteropServices;
using IslandEditor.Core.Common;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;
// Core.Terrain also declares a MeshPage; the terrain chunk-mesh page used here is the Sequence reader.
using MeshPage = IslandEditor.Sequence.MeshPage;

namespace IslandEditor.Viewer;

/// <summary>One GPU vertex: world position, height/normal colour and the tint-atlas UV.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct TerrainVertex
{
	public const int Stride = 56;

	public Vector3 Position;
	public Vector3 Color;
	public Vector2 TintUV;
	/// <summary>World normal; the pixel shader computes N.L from it.</summary>
	public Vector3 Normal;
	/// <summary>
	/// The tangent the shipped <c>.tmc</c> vertex carries (COLOR(2), terrain.fxh:486; decoded by
	/// <see cref="IslandEditor.Core.Data.NuggetVertexCodec"/>). The engine builds its tangent frame from
	/// it (terrain.fxh:561-572), so the surface can use the game's own frame instead of inferring one.
	/// </summary>
	public Vector3 Tangent;
}

/// <summary>One streamable spatial chunk: the terrain triangles whose centroid falls in one tile.</summary>
public sealed class TerrainChunk
{
	public required string Key { get; init; }
	public required Vector3 Min { get; init; }
	public required Vector3 Max { get; init; }
	public required TerrainVertex[] Vertices { get; init; }
	public required uint[] Indices { get; init; }

	public Vector3 Center => (Min + Max) * 0.5f;

	/// <summary>Bytes this chunk occupies as an interleaved TerrainVertex.Stride-byte vertex buffer plus 4-byte indices.</summary>
	public long ByteSize => Vertices.Length * (long)TerrainVertex.Stride + Indices.Length * 4L;

	/// <summary>
	/// What the engine's residency counter would charge for this geometry: 0x141ddc1a0 sums u16 indices
	/// (count * 2) and 16-byte vertices (count * 16) per page (docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md
	/// 255-258); the 0x70-byte per-chunk records are not counted because their count per viewer chunk is
	/// not recovered (printed). The 80 MiB budget (0x5000000, 0x14f993842) is compared against this, not
	/// against the viewer's own wider vertex format - charging ByteSize evicted ground the game keeps.
	/// </summary>
	public long EngineByteSize => Vertices.Length * 16L + Indices.Length * 2L;
}

/// <summary>
/// One <c>.tmc</c> <c>GroundObjects</c> instance: the shipped <c>.prp</c> it draws, its world XZ,
/// its yaw byte (0..255, mapped to <c>-2*pi*value/255</c> by the engine: <c>GroundObjectYawRadians</c>
/// divides by <c>255.0f</c> at <c>0x141ddf610</c>, not by 256) and its coverage byte.
/// </summary>
public readonly record struct GroundObjectPlacement(int? Id, string FileName, float X, float Z, float RotationByte, float Coverage);
