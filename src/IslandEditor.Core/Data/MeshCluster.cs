using System.Collections.Generic;

namespace IslandEditor.Core.Terrain;

/// <summary>
/// One terrain cluster of a <c>.tmc</c> page — one <c>Meshes/map/&lt;child&gt;</c> node, and one
/// 0x60-byte record in the engine's cluster array.
///
/// <para>Engine record offsets (<c>0x141ddecd0</c>, <c>R14</c> = the cluster record; the 0x60 stride
/// is <c>lVar3 = uStack_138 * 0x60 + lVar3</c> in <c>0x141e238b0</c>):</para>
/// <code>
/// +0x10  vector&lt;short&gt;  Indices            count = bytes / 2   (0x141cf8770)
/// +0x28  vector&lt;byte&gt;   Vertices           count = bytes / 16  (0x141ddf2dd, 0x141ddf2e3)
/// +0x40  int32          UsedMaterialBits   0xffffffff = attribute absent (0x1400997c0)
/// </code>
/// <para>The remaining bytes of the 0x60-byte record are runtime state (GPU buffers, bounds) and
/// are not serialised; they are UNKNOWN here.</para>
///
/// <para>See <c>docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md</c>.</para>
/// </summary>
public sealed class MeshCluster
{
	public List<MeshVertex> Vertices { get; set; } = new List<MeshVertex>();

	public List<int> Indices { get; set; } = new List<int>();

	/// <summary><c>UsedMaterialBits</c>, a 4-byte mask. The engine's "attribute absent" value is
	/// <c>0xffffffff</c> (<c>1400997c0</c>: the serialiser writes the attribute only when
	/// <c>param_4 != *param_3</c>, with <c>param_4 = 0xffffffff</c>), not <c>0</c>.</summary>
	public int UsedMaterialBits { get; set; }

	public bool HasUsedMaterialBits { get; set; } = true;

	public List<GroundObjectInstance> GroundObjects { get; set; } = new List<GroundObjectInstance>();

	public bool WritesUsedMaterialBits => HasUsedMaterialBits || UsedMaterialBits != 0;
}
