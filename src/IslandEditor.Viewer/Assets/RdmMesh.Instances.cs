namespace IslandEditor.Viewer;

/// <summary>
/// The index buffer and the <c>meshInfo</c> instance records that slice it.
/// </summary>
public sealed partial class RdmMesh
{
	/// <summary>Index element type named by the index-format payload: 3 = u16 (the default when absent).</summary>
	private const int IndexElementU16 = 3;
	/// <summary>Index element type 5 = u32.</summary>
	private const int IndexElementU32 = 5;

	/// <summary>meshInfo record minimum: start@+0, count@+4, material@+8 (FUN_144286700:5037-5055).</summary>
	private const int MeshInfoMinStride = 12;
	private const int MeshInfoStart = 0;
	private const int MeshInfoCount = 4;
	private const int MeshInfoMaterial = 8;

	private static uint[] ReadIndices(byte[] data, int payload, int count, int stride, int elementType)
	{
		uint[] indices = new uint[count];
		for (int i = 0; i < count; i++)
		{
			int at = payload + i * stride;
			indices[i] = elementType == IndexElementU32 ? U32(data, at) : U16(data, at);
		}
		return indices;
	}

	/// <summary>
	/// meshInfo is a 0xC-byte record per instance: start@+0, count@+4, material@+8
	/// (FUN_144286700:5037-5055 copies three dwords per element into meta+0x60). Every instance
	/// indexes the same vertex buffer, so they are concatenated: dropping all but the first drew
	/// half of the buildings whose .rdm carries two instances (towers, bridges, quays). Each
	/// instance keeps its own material index (meshInfo+0x08) and its slice of the merged buffer
	/// in Instances, because the shipped 2-instance meshes bind a different material per
	/// instance (all nine of moderate_3rdparty06_01: indices {0,1} or {1,0}).
	/// </summary>
	private static (uint[] Indices, List<RdmMeshInstance> Instances, int MaterialIndex) MergeInstances(
		byte[] data, string path, uint[] indices, int meshInfoPayload, int meshInfoCount, int meshInfoStride)
	{
		int materialIndex = 0;
		List<RdmMeshInstance> instances = new();
		if (meshInfoCount > 0 && meshInfoStride >= MeshInfoMinStride && Fits(data, meshInfoPayload, meshInfoCount * meshInfoStride))
		{
			materialIndex = (int)U32(data, meshInfoPayload + MeshInfoMaterial);
			List<uint> combined = new(indices.Length);
			List<RdmMeshInstance> merged = new(meshInfoCount);
			int skipped = 0;
			for (int instance = 0; instance < meshInfoCount; instance++)
			{
				int record = meshInfoPayload + instance * meshInfoStride;
				int start = (int)U32(data, record + MeshInfoStart);
				int count = (int)U32(data, record + MeshInfoCount);
				int material = (int)U32(data, record + MeshInfoMaterial);
				if (start < 0 || count <= 0 || start + count > indices.Length)
				{
					skipped++;
					continue;
				}
				merged.Add(new RdmMeshInstance(combined.Count, count, material));
				combined.AddRange(indices.AsSpan(start, count));
			}
			if (combined.Count > 0 && skipped == 0)
			{
				indices = combined.ToArray();
				instances = merged;
				if (meshInfoCount > 1)
				{
					Console.WriteLine($"mesh      {path}: {meshInfoCount} mesh instances merged ({indices.Length:N0} indices; per-instance material indices (meshInfo+0x08): {string.Join(", ", instances.Select(instance => instance.MaterialIndex))})");
				}
			}
			else
			{
				// At least one slice lies outside the index buffer: keep the whole shipped buffer
				// as one instance rather than draw a partial mesh, and say exactly that.
				instances.Add(new RdmMeshInstance(0, indices.Length, materialIndex));
				Console.WriteLine($"RenderOmission  {path}: {skipped} of {meshInfoCount} mesh instance slice(s) lie outside the {indices.Length}-index buffer; the whole index buffer is kept as a single instance (material index {materialIndex})");
			}
		}
		else if (meshInfoCount > 0)
		{
			instances.Add(new RdmMeshInstance(0, indices.Length, 0));
			Console.WriteLine($"RenderOmission  {path}: mesh instance record unusable (count {meshInfoCount}, stride {meshInfoStride}); material index UNKNOWN, Materials[0] assumed");
		}
		else
		{
			instances.Add(new RdmMeshInstance(0, indices.Length, 0));
		}
		return (indices, instances, materialIndex);
	}
}
