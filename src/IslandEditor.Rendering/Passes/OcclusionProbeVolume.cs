using System.Buffers.Binary;
using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Rendering.Passes;

/// <summary>A prop's <c>Prop/ProbeGrid</c> from its <c>.brp</c> (field order <c>0x141efc0e0</c>; <c>Occlusion</c> is the voxel's first float4, <c>0x141f36607</c>).</summary>
public sealed record ProbeGrid(int Width, int Height, int Depth, Vector3 Origin, float VoxelSize, Vector4[] Occlusion)
{
	/// <summary>The grid of a <c>.brp</c>, or null with <paramref name="reason"/> when the document has none or it is malformed.</summary>
	public static ProbeGrid? Read(byte[] bytes, GameFileDbFormat format, string source, out string reason)
	{
		FileDbTreeNode? node = FileDbDocument.Read(bytes, format, source).Subtrees("Prop/ProbeGrid").FirstOrDefault();
		if (node == null)
		{
			reason = "no Prop/ProbeGrid";
			return null;
		}
		// The engine never rejects a grid for a missing header field: each one reads as zero (FUN_141efc0e0).
		// Dimensions: 0x141cf1a70 (called at 0x141efc128) copies 12 bytes, else writes 0,0,0.
		// GridOriginRS: the float3 reader 0x14009a690 (0x141efc14a) gets R9 -> [RBP-0x49], zeroed from R15 at
		// 0x141efc130/0x141efc134. VoxelSizeRS: the float reader 0x140099ae0 gets XMM3 = 0 (0x141efc15d).
		ReadOnlySpan<byte> dimensions = node.Attribute("Dimensions") is { Content.Length: 12 } d ? d.Content : new byte[12];
		ReadOnlySpan<byte> origin = node.Attribute("GridOriginRS") is { Content.Length: 12 } o ? o.Content : new byte[12];
		ReadOnlySpan<byte> voxel = node.Attribute("VoxelSizeRS") is { Content.Length: 4 } v ? v.Content : new byte[4];
		int width = BinaryPrimitives.ReadInt32LittleEndian(dimensions);
		int height = BinaryPrimitives.ReadInt32LittleEndian(dimensions[4..]);
		int depth = BinaryPrimitives.ReadInt32LittleEndian(dimensions[8..]);
		float voxelSize = BinaryPrimitives.ReadSingleLittleEndian(voxel);
		FileDbTreeNode? data = node.Children.FirstOrDefault(child => child.Name == "Data");
		IReadOnlyList<FileDbTreeNode> records = data?.Children ?? [];
		if (width <= 0 || height <= 0 || depth <= 0 || voxelSize <= 0f || records.Count != (long)width * height * depth)
		{
			reason = $"ProbeGrid {width}x{height}x{depth}, voxel {voxelSize}, holds {records.Count} records";
			return null;
		}
		Vector4[] occlusion = new Vector4[records.Count];
		for (int i = 0; i < occlusion.Length; i++)
		{
			if (records[i].Attribute("Occlusion") is not { } value || value.Content.Length != 16)
			{
				reason = $"ProbeGrid record {i} has no 16-byte Occlusion";
				return null;
			}
			occlusion[i] = new Vector4(
				BinaryPrimitives.ReadSingleLittleEndian(value.Content),
				BinaryPrimitives.ReadSingleLittleEndian(value.Content[4..]),
				BinaryPrimitives.ReadSingleLittleEndian(value.Content[8..]),
				BinaryPrimitives.ReadSingleLittleEndian(value.Content[12..]));
		}
		reason = "";
		return new ProbeGrid(width, height, depth,
			new Vector3(
				BinaryPrimitives.ReadSingleLittleEndian(origin),
				BinaryPrimitives.ReadSingleLittleEndian(origin[4..]),
				BinaryPrimitives.ReadSingleLittleEndian(origin[8..])),
			voxelSize, occlusion);
	}
}

/// <summary>One placed grid: the same scale, rotation and position the prop is drawn with (<c>0x141ef6b01..0x141ef700d</c>).</summary>
public readonly record struct ProbeGridPlacement(ProbeGrid Grid, Vector3 Position, Quaternion Rotation, Vector3 Scale);

/// <summary>
/// The session occlusion volume <c>cOcclusionProbeTex</c>, built by the rule of <c>0x141ef6ae0</c> for the whole island at
/// once; the engine streams the same sum in blocks. One texel per world unit, terrain-following layers.
/// </summary>
public static class OcclusionProbeVolume
{
	/// <summary>Layer count: <c>cmp r12d,7</c> at <c>0x141ef7471</c>, and the literal 7 at <c>0x141efb03a</c>.</summary>
	public const int Layers = 7;

	/// <summary>Stored = value / range * 127: <c>0x14550f720</c>, <c>0x14550f7f0</c>; the shader's <c>OCCLUSION_SH_RANGE</c>, functions_probe.fxh:11.</summary>
	private static Vector4 Range => new(IslandEditor.Core.Games.EngineConstant.Float(0x14550f720, "OcclusionRange", 0), IslandEditor.Core.Games.EngineConstant.Float(0x14550f720, "OcclusionRange", 1), IslandEditor.Core.Games.EngineConstant.Float(0x14550f720, "OcclusionRange", 2), IslandEditor.Core.Games.EngineConstant.Float(0x14550f720, "OcclusionRange", 3));
	private const float SnormScale = 127f;

	/// <summary>Sums the grids into float voxels, indexed <c>((layer * sizeZ + z) * sizeX + x)</c> (<c>0x141ef731f..0x141ef7377</c>).</summary>
	public static Vector4[] Sum(IEnumerable<ProbeGridPlacement> placements, int sizeX, int sizeZ, Func<int, int, float> columnHeight)
	{
		Vector4[] voxels = new Vector4[sizeX * sizeZ * Layers];
		foreach (ProbeGridPlacement placement in placements)
		{
			Add(voxels, placement, sizeX, sizeZ, columnHeight);
		}
		return voxels;
	}

	/// <summary>Packs float voxels to signed bytes: <c>cvtps2dq</c> rounds to even, the two packs saturate (<c>0x141ef76b5..0x141ef76c7</c>).</summary>
	public static byte[] Encode(ReadOnlySpan<Vector4> voxels)
	{
		byte[] bytes = new byte[voxels.Length * 4];
		for (int i = 0; i < voxels.Length; i++)
		{
			Vector4 scaled = voxels[i] / Range * SnormScale;
			bytes[(i * 4) + 0] = Pack(scaled.X);
			bytes[(i * 4) + 1] = Pack(scaled.Y);
			bytes[(i * 4) + 2] = Pack(scaled.Z);
			bytes[(i * 4) + 3] = Pack(scaled.W);
		}
		return bytes;
	}

	private static byte Pack(float value) => unchecked((byte)(sbyte)Math.Clamp(MathF.Round(value, MidpointRounding.ToEven), sbyte.MinValue, sbyte.MaxValue));

	private static void Add(Vector4[] voxels, ProbeGridPlacement placement, int sizeX, int sizeZ, Func<int, int, float> columnHeight)
	{
		ProbeGrid grid = placement.Grid;
		Matrix4x4 world = Matrix4x4.CreateScale(placement.Scale) * Matrix4x4.CreateFromQuaternion(placement.Rotation) * Matrix4x4.CreateTranslation(placement.Position);
		if (!Matrix4x4.Invert(world, out Matrix4x4 toGrid))
		{
			return;
		}
		(int minX, int maxX, int minZ, int maxZ) = ColumnBounds(grid, world, sizeX, sizeZ);
		for (int layer = 0; layer < Layers; layer++)
		{
			for (int z = minZ; z < maxZ; z++)
			{
				for (int x = minX; x < maxX; x++)
				{
					Vector3 position = new(x + 0.5f, layer + columnHeight(x, z), z + 0.5f);
					Vector4 sample = Sample(grid, Vector3.Transform(position, toGrid));
					if (sample == Vector4.Zero)
					{
						continue;
					}
					// The first component is a constant term; the other three are a direction, turned with the placement (0x141ef7333..0x141ef73ab).
					Vector3 direction = Vector3.Transform(new Vector3(sample.Y, sample.Z, sample.W), placement.Rotation);
					voxels[((layer * sizeZ + z) * sizeX) + x] += new Vector4(sample.X, direction.X, direction.Y, direction.Z);
				}
			}
		}
	}

	private static (int MinX, int MaxX, int MinZ, int MaxZ) ColumnBounds(ProbeGrid grid, Matrix4x4 world, int sizeX, int sizeZ)
	{
		Vector3 extent = new Vector3(grid.Width, grid.Height, grid.Depth) * grid.VoxelSize;
		float lowX = float.MaxValue, highX = float.MinValue, lowZ = float.MaxValue, highZ = float.MinValue;
		for (int corner = 0; corner < 8; corner++)
		{
			Vector3 local = grid.Origin + new Vector3((corner & 1) * extent.X, ((corner >> 1) & 1) * extent.Y, ((corner >> 2) & 1) * extent.Z);
			Vector3 point = Vector3.Transform(local, world);
			lowX = MathF.Min(lowX, point.X);
			highX = MathF.Max(highX, point.X);
			lowZ = MathF.Min(lowZ, point.Z);
			highZ = MathF.Max(highZ, point.Z);
		}
		return (Math.Max(0, (int)MathF.Floor(lowX)), Math.Min(sizeX, (int)MathF.Floor(highX) + 1),
			Math.Max(0, (int)MathF.Floor(lowZ)), Math.Min(sizeZ, (int)MathF.Floor(highZ) + 1));
	}

	/// <summary>Trilinear sample; a corner outside the grid adds nothing (<c>0x141efb340</c>, index <c>((z * H + y) * W + x)</c>).</summary>
	public static Vector4 Sample(ProbeGrid grid, Vector3 local)
	{
		Vector3 coordinate = ((local - grid.Origin) / grid.VoxelSize) - new Vector3(0.5f);
		Vector3 floor = new(MathF.Floor(coordinate.X), MathF.Floor(coordinate.Y), MathF.Floor(coordinate.Z));
		Vector3 fraction = coordinate - floor;
		Vector4 sum = Vector4.Zero;
		for (int corner = 0; corner < 8; corner++)
		{
			int stepX = corner & 1, stepY = (corner >> 1) & 1, stepZ = (corner >> 2) & 1;
			int x = (int)floor.X + stepX, y = (int)floor.Y + stepY, z = (int)floor.Z + stepZ;
			if (x < 0 || y < 0 || z < 0 || x >= grid.Width || y >= grid.Height || z >= grid.Depth)
			{
				continue;
			}
			float weight = (stepX == 1 ? fraction.X : 1f - fraction.X) * (stepY == 1 ? fraction.Y : 1f - fraction.Y) * (stepZ == 1 ? fraction.Z : 1f - fraction.Z);
			sum += grid.Occlusion[((z * grid.Height + y) * grid.Width) + x] * weight;
		}
		return sum;
	}
}
