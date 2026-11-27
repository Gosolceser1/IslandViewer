using System.Numerics;
using IslandEditor.Core.Data;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer.Clusters;

/// <summary>
/// Cluster source geometry: a flat position + UV + u16-index mesh in the prop's own local space.
///
/// <para>
/// Two producers, one shape. The shipped <c>LowPolyData</c> block
/// (<see cref="LowPolyData"/>, read from the prop's <c>.brp</c>) is the engine's baked cluster mesh
/// and is preferred; the prop's coarsest render <c>_lodN</c> is the fallback for the models whose
/// block ships no geometry. Keeping both behind one type is what lets the builder stay a single
/// code path, and <see cref="FromLowPoly"/> makes the difference visible in the log.
/// </para>
/// </summary>
internal sealed class ClusterGeometry
{
	public required Vector3[] Positions { get; init; }

	public required Vector2[] Uvs { get; init; }

	public required ushort[] Indices { get; init; }

	public required Vector3 BoxMin { get; init; }

	public required Vector3 BoxMax { get; init; }

	/// <summary>True when this is the shipped <c>LowPolyData</c> block rather than a render LOD.</summary>
	public required bool FromLowPolyData { get; init; }

	public int VertexCount => Positions.Length;

	/// <summary>
	/// The shipped block, with its stored unorm UVs scaled into the texture set it names
	/// (<see cref="LowPolyData.UvScaleFor"/>). Null when the block carries no geometry.
	/// </summary>
	public static ClusterGeometry? FromLowPoly(LowPolyData data, out string reason)
	{
		reason = "";
		if (data.Vertices.Count == 0)
		{
			reason = "LowPolyData ships Vertices(0)/Indices(0)";
			return null;
		}
		if (data.Indices.Length < 3)
		{
			reason = $"LowPolyData ships {data.Indices.Length} index(es)";
			return null;
		}
		// The block stores one UV pair per texture set reference, not per vertex: the mesh's material
		// carries TexSetIdx and every vertex of the block is expressed against that set. A block with
		// several sets therefore needs the scale of the material that draws it, which the caller
		// resolves; here the first set is the neutral choice and the caller reports the mismatch.
		Vector2 scale = data.UvScaleFor(0);
		Vector3[] positions = new Vector3[data.Vertices.Count];
		Vector2[] uvs = new Vector2[data.Vertices.Count];
		for (int i = 0; i < positions.Length; i++)
		{
			positions[i] = data.Vertices[i].Position;
			uvs[i] = data.Vertices[i].Uv * scale;
		}
		return new ClusterGeometry
		{
			Positions = positions,
			Uvs = uvs,
			Indices = data.Indices,
			BoxMin = data.BoxMin,
			BoxMax = data.BoxMax,
			FromLowPolyData = true,
		};
	}

	/// <summary>A render LOD, used only when the prop ships no cluster geometry.</summary>
	public static ClusterGeometry FromRdm(RdmMesh mesh)
	{
		Vector3[] positions = new Vector3[mesh.Vertices.Length];
		Vector2[] uvs = new Vector2[mesh.Vertices.Length];
		for (int i = 0; i < positions.Length; i++)
		{
			positions[i] = mesh.Vertices[i].Position;
			uvs[i] = mesh.Vertices[i].Uv;
		}
		ushort[] indices = new ushort[mesh.Indices.Length];
		for (int i = 0; i < indices.Length; i++)
		{
			indices[i] = mesh.Indices[i] > ushort.MaxValue ? ushort.MaxValue : (ushort)mesh.Indices[i];
		}
		return new ClusterGeometry
		{
			Positions = positions,
			Uvs = uvs,
			Indices = indices,
			BoxMin = mesh.BoundsMin,
			BoxMax = mesh.BoundsMax,
			FromLowPolyData = false,
		};
	}
}

/// <summary>
/// One prop that can be merged into a cluster: its cluster geometry (the shipped
/// <c>LowPolyData</c> block, or the coarsest shipped LOD when the block is empty), the
/// material-buffer slot and the model's unscaled local extent, which the gather rule scales by the
/// instance's own scale.
/// </summary>
internal readonly record struct ClusterSource(
	ClusterGeometry Geometry,
	int PropType,
	int MaterialElement,
	Vector3 Extent,
	int Level);

/// <summary>A built cluster: 8-byte vertices and u16 indices, ready for the GPU.</summary>
internal sealed class ClusterMesh
{
	public required uint[] Packed { get; init; }
	public required ushort[] Indices { get; init; }
	public required Vector3 Centre { get; init; }
	public required Vector3 Scale { get; init; }
	public required Vector3 BoxMin { get; init; }
	public required Vector3 BoxMax { get; init; }
	public required int InstanceCount { get; init; }
	public required int MeshCount { get; init; }

	public int VertexCount => Packed.Length / 2;

	public int IndexCount => Indices.Length;

	/// <summary>The engine's <c>+0x1bc</c> accounting: the two buffers plus their 8-byte headers.</summary>
	public long ResidentBytes => ((long)Packed.Length * 4) + 8 + ((long)Indices.Length * 2) + 8;
}

/// <summary>What a build walk did, for the log.</summary>
internal readonly record struct ClusterBuildReport(
	int Merged,
	int KeptIndividual,
	int Dropped,
	int RejectedVertexLimit,
	int CoarsestLevel);

/// <summary>
/// The cluster gather and mesh builder: <c>FUN_141cd3010</c> (gather) and <c>FUN_141cd3a30</c>
/// (append one piece) from ENGINE-1800.md "Worker and mesh builder".
///
/// <para>
/// <b>Which geometry.</b> <see cref="ClusterGeometry.FromLowPoly"/> — the prop's own shipped
/// <c>LowPolyData</c> block — when it carries vertices, otherwise the coarsest shipped <c>_lodN</c>
/// level. The block is the engine's baked cluster mesh (docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md);
/// the LOD is only a stand-in for the models that ship none, and the run prints both counts.
/// </para>
///
/// <para>
/// <b>Which props cluster.</b> The engine tests mesh kind bits at <c>d+0x98</c>: bit 3 (<c>0x8</c>) is
/// set when the piece would overflow the object's 65,535 vertices or 3,003 indices
/// (<c>0x141cd9137 CMP RDX,0xffff</c> / <c>0x141cd915c CMP RAX,0xbbb</c>), bit 5 (<c>0x20</c>) when the
/// piece's material record has <c>+0x38 == 0</c> and <c>+0x20 == 1</c> (<c>0x141cd9f47</c>), and bits
/// 0..2 are the kind code the caller supplies (<c>&amp;UNK_1451ebf80</c> = 1, 2, 4, 0 at
/// <c>0x141cda691</c>). Those live on the runtime object <c>CLowPolyData::Add</c> builds from an
/// <c>.rdm</c> and ship in no file, so the rule is evaluated on the shipped thresholds with the
/// <c>.prp</c> type standing in for the kind, and every run prints the substitution.
/// </para>
///
/// <para>
/// <b>The vertex.</b> 8 bytes: dword 0 = x 8 bits | y 6 bits &lt;&lt; 8 | z 8 bits &lt;&lt; 14 |
/// u 5 bits &lt;&lt; 22 | v 5 bits &lt;&lt; 27; dword 1 = r 6 bits | g 6 bits &lt;&lt; 6 |
/// b 5 bits &lt;&lt; 13 | material index 14 bits &lt;&lt; 18. The shipped shader
/// (<c>distance_cluster.fx:160-190</c>) is the authority for both words: the engine's writer at
/// <c>FUN_141cd3a30</c> puts the source normal halves in the top 10 bits, but the shader reads those
/// bits as the 5|5 UV, so this port writes the UV. That difference is printed.
/// </para>
/// </summary>
internal static class ClusterBuilder
{
	/// <summary><c>FUN_141cd3160</c>: kind 4's merged footprint cap, metres.</summary>
	public const float MergeFootprintCapMetres = 16f;

	/// <summary><c>FUN_141cd3160</c>: the median-extent split, metres.</summary>
	public const float MergeMedianExtentMetres = 6f;

	/// <summary><c>FUN_141cd3a30</c>: a piece is rejected when the cluster would exceed 0xffff vertices.</summary>
	public const int MaxClusterVertices = 0xffff;

	/// <summary>
	/// <c>FUN_141cd3160</c>'s candidate test, reduced to what this build can evaluate: a decal or an
	/// impostor is never merged (it is drawn on the per-instance path), a prop whose scaled footprint
	/// reaches the 16 m cap or whose median scaled extent is over 6 m is kept individual, and
	/// everything else is merged.
	/// </summary>
	public static bool Mergeable(ClusterSource source, Vector3 instanceScale)
	{
		float scale = MathF.Max(MathF.Abs(instanceScale.X), MathF.Max(MathF.Abs(instanceScale.Y), MathF.Abs(instanceScale.Z)));
		float footprint = MathF.Max(source.Extent.X, source.Extent.Z) * scale;
		float[] extents = [source.Extent.X * scale, source.Extent.Y * scale, source.Extent.Z * scale];
		Array.Sort(extents);
		float median = extents[1];
		return source.PropType switch
		{
			// PropCuller's .prp type table: 0 SimplePBR, 1 Plant, 2 Grass, 3 Pebble, 4 Arctic,
			// 5 Decal, 6 Terrain, 7 Decal Detail, 8 Impostor.
			1 or 2 or 3 or 4 or 6 => footprint < MergeFootprintCapMetres && median <= MergeMedianExtentMetres,
			_ => false,
		};
	}

	/// <summary>
	/// Builds one node's cluster from the instances filed in it. Returns null when nothing merged
	/// (<c>job+0x60 = 2</c>, the job goes back to the pool).
	/// </summary>
	public static ClusterMesh? Build(
		IReadOnlyList<IslandPropInstance> instances,
		Func<int, ClusterSource?> sourceOf,
		out ClusterBuildReport report)
	{
		List<uint> packed = [];
		List<ushort> indices = [];
		Vector3 boxMin = new(float.MaxValue);
		Vector3 boxMax = new(float.MinValue);
		int merged = 0;
		int kept = 0;
		int dropped = 0;
		int rejected = 0;
		int coarsestLevel = 0;

		// Pass 1: the merged pieces, so the cluster box can be the exact union before packing.
		List<(ClusterSource Source, IslandPropInstance Instance, Matrix4x4 World)> pieces = [];
		foreach (IslandPropInstance instance in instances)
		{
			if (sourceOf(instance.FileIndex) is not { } source || source.Geometry.VertexCount == 0 || source.Geometry.Indices.Length == 0)
			{
				dropped++;
				continue;
			}
			if (!Mergeable(source, new Vector3(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)))
			{
				kept++;
				continue;
			}
			if (!float.IsFinite(instance.Scale.X) || !float.IsFinite(instance.Scale.Y) || !float.IsFinite(instance.Scale.Z))
			{
				dropped++;
				continue;
			}
			Matrix4x4 world = Matrix4x4.CreateScale(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)
				* Matrix4x4.CreateFromQuaternion(instance.Rotation)
				* Matrix4x4.CreateTranslation(instance.Position.X, instance.Position.Y, instance.Position.Z);
			pieces.Add((source, instance, world));
			coarsestLevel = Math.Max(coarsestLevel, source.Level);
			foreach (Vector3 vertex in source.Geometry.Positions)
			{
				Vector3 worldVertex = Vector3.Transform(vertex, world);
				boxMin = Vector3.Min(boxMin, worldVertex);
				boxMax = Vector3.Max(boxMax, worldVertex);
			}
			merged++;
		}
		if (pieces.Count == 0 || !(boxMax.X >= boxMin.X))
		{
			report = new ClusterBuildReport(0, kept, dropped, 0, 0);
			return null;
		}

		// FUN_141cd2240: the centre at +0x68 and the half-extent + 0.5 at +0x74.
		Vector3 centre = (boxMin + boxMax) * 0.5f;
		Vector3 scale = (boxMax - boxMin) * 0.5f + new Vector3(0.5f);

		foreach ((ClusterSource source, IslandPropInstance instance, Matrix4x4 world) in pieces)
		{
			ClusterGeometry geometry = source.Geometry;
			if (packed.Count / 2 + geometry.VertexCount > MaxClusterVertices)
			{
				rejected++;
				continue;
			}
			int baseVertex = packed.Count / 2;
			// The engine's tint is (1,1,1,1) for a merged piece (job+0x98 entry) times the instance
			// colour; this port multiplies the placement colour in.
			Vector3 tint = new(
				Math.Clamp(instance.Color.X, 0f, 1f),
				Math.Clamp(instance.Color.Y, 0f, 1f),
				Math.Clamp(instance.Color.Z, 0f, 1f));
			for (int v = 0; v < geometry.VertexCount; v++)
			{
				Vector3 worldVertex = Vector3.Transform(geometry.Positions[v], world);
				Vector3 unit = new(
					(worldVertex.X - centre.X) / (scale.X * 2f) + 0.5f,
					(worldVertex.Y - centre.Y) / (scale.Y * 2f) + 0.5f,
					(worldVertex.Z - centre.Z) / (scale.Z * 2f) + 0.5f);
				unit = Vector3.Clamp(unit, Vector3.Zero, Vector3.One);
				uint qx = (uint)MathF.Round(unit.X * 255f) & 0xff;
				uint qy = (uint)MathF.Round(unit.Y * 63f) & 0x3f;
				uint qz = (uint)MathF.Round(unit.Z * 255f) & 0xff;
				Vector2 uv = geometry.Uvs[v];
				uint qu = (uint)MathF.Round(Math.Clamp(uv.X, 0f, 1f) * 31f) & 0x1f;
				uint qv = (uint)MathF.Round(Math.Clamp(uv.Y, 0f, 1f) * 31f) & 0x1f;
				uint qr = (uint)MathF.Round(Math.Clamp(tint.X * 0.5f, 0f, 1f) * 63f) & 0x3f;
				uint qg = (uint)MathF.Round(Math.Clamp(tint.Y * 0.5f, 0f, 1f) * 63f) & 0x3f;
				uint qb = (uint)MathF.Round(Math.Clamp(tint.Z * 0.5f, 0f, 1f) * 31f) & 0x1f;
				uint material = (uint)source.MaterialElement & 0x3fff;
				packed.Add(qx | (qy << 8) | (qz << 14) | (qu << 22) | (qv << 27));
				packed.Add(qr | (qg << 6) | (qb << 13) | (material << 18));
			}
			foreach (ushort index in geometry.Indices)
			{
				int target = baseVertex + index;
				if (target > 0xffff)
				{
					break;
				}
				indices.Add((ushort)target);
			}
		}
		if (indices.Count < 3)
		{
			report = new ClusterBuildReport(0, kept, dropped, rejected, coarsestLevel);
			return null;
		}
		report = new ClusterBuildReport(merged, kept, dropped, rejected, coarsestLevel);
		return new ClusterMesh
		{
			Packed = [.. packed],
			Indices = [.. indices],
			Centre = centre,
			Scale = scale,
			BoxMin = boxMin,
			BoxMax = boxMax,
			InstanceCount = merged,
			MeshCount = pieces.Count,
		};
	}

	/// <summary>
	/// The 12-byte material element of <c>FUN_141cdb240</c> / <c>distance_cluster.fx:36-45</c>:
	/// dword 0 = material type | atlas partition &lt;&lt; 4; dword 1 = R11G11B10 colour in (0, 2);
	/// dword 2 = gloss in bits 0..6. The engine's colour comes from the sub-mesh record
	/// (<c>s+0x08..0x10</c>, INFERRED as a tint) and the gloss from <c>s+0x04</c>; both fields are
	/// NOT FOUND in this build, so the prop material's own colour is used at its shipped value.
	///
	/// <para>
	/// <b>Gloss.</b> A Plant material is written with gloss 0: the shipped cluster effect defines
	/// <c>BRDF_DISABLE_SPEC_ON_ZERO_GLOSS</c> with the note "non-zero gloss is especially problematic
	/// on plants" (distance_cluster.fx:9), and the per-instance Plant effect kills the sun term at
	/// gloss 0 the same way (<c>zeroGlossFactor</c>, functions_pbr_lighting.fxh:315-317,324). Every
	/// other type keeps the neutral 1.0 multiplier.
	/// </para>
	///
	/// <para>
	/// <b>Tint.</b> Bits 20..31 of dword 0 are documented as unused by the shipped shader
	/// (<c>distance_cluster.fx:38</c>) and carry this port's terrain-tint flags: bits 20..23 are the
	/// same bits <c>PropGpuMesh.TerrainFlags</c> uses (1 use tint, 8 boost) and bits 24..31 the
	/// intensity byte, so a Plant cluster multiplies the island tint exactly as prop_plant.fx:473-490
	/// does. Without it a cluster loses the dark green the per-instance plants carry.
	/// </para>
	/// </summary>
	public static uint[] Element(int materialType, int atlasSlot, Vector3 colour, float gloss, uint tintFlags)
	{
		uint packed0 = ((uint)materialType & 0xf) | (((uint)atlasSlot & 0xffff) << 4)
			| ((tintFlags & 0xf) << 20) | ((tintFlags & 0xff00) << 16);
		uint r = (uint)Math.Clamp(MathF.Round(Math.Clamp(colour.X * 0.5f, 0f, 1f) * 2047f), 0f, 2047f);
		uint g = (uint)Math.Clamp(MathF.Round(Math.Clamp(colour.Y * 0.5f, 0f, 1f) * 2047f), 0f, 2047f);
		uint b = (uint)Math.Clamp(MathF.Round(Math.Clamp(colour.Z * 0.5f, 0f, 1f) * 1023f), 0f, 1023f);
		uint packed1 = r | (g << 11) | (b << 22);
		uint packed2 = (uint)Math.Clamp(MathF.Round(Math.Clamp(gloss * 0.5f, 0f, 1f) * 255f), 0f, 255f);
		return [packed0, packed1, packed2];
	}
}
