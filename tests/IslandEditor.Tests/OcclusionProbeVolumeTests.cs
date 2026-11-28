using System.Numerics;
using IslandEditor.Viewer.Passes;
using Xunit;

using IslandEditor.Rendering.Passes;

namespace IslandEditor.Tests;

public class OcclusionProbeVolumeTests
{
	private static ProbeGrid Uniform(Vector4 value) => new(4, 4, 4, Vector3.Zero, 1f, Enumerable.Repeat(value, 64).ToArray());

	[Fact]
	public void SampleAtVoxelCentreReturnsThatVoxel()
	{
		Vector4[] data = new Vector4[8];
		data[7] = new Vector4(1f, 2f, 3f, 4f);
		ProbeGrid grid = new(2, 2, 2, Vector3.Zero, 1f, data);
		Assert.Equal(data[7], OcclusionProbeVolume.Sample(grid, new Vector3(1.5f)));
	}

	[Fact]
	public void CornersOutsideTheGridAddNothing()
	{
		Assert.Equal(0.5f, OcclusionProbeVolume.Sample(new ProbeGrid(1, 1, 1, Vector3.Zero, 1f, [Vector4.One]), new Vector3(1f, 0.5f, 0.5f)).X, 5);
	}

	[Fact]
	public void VoxelSizeAndOriginScaleTheCoordinate()
	{
		Vector4[] data = [Vector4.Zero, Vector4.One];
		ProbeGrid grid = new(2, 1, 1, new Vector3(10f, 0f, 0f), 2f, data);
		Assert.Equal(1f, OcclusionProbeVolume.Sample(grid, new Vector3(13f, 1f, 1f)).X, 5);
	}

	[Fact]
	public void SumFollowsColumnHeightAndUsesTheEngineIndex()
	{
		ProbeGrid grid = new(1, 1, 1, Vector3.Zero, 1f, [new Vector4(1f, 0f, 0f, 0f)]);
		// Column (1, 2), layer 0, height 5: world (1.5, 5, 2.5), so a placement at y 4.5 puts it at the voxel centre (0.5, 0.5, 0.5).
		ProbeGridPlacement placement = new(grid, new Vector3(1f, 4.5f, 2f), Quaternion.Identity, Vector3.One);
		Vector4[] voxels = OcclusionProbeVolume.Sum([placement], 4, 4, (_, _) => 5f);
		Assert.Equal(1f, voxels[(((0 * 4) + 2) * 4) + 1].X, 5);
	}

	[Fact]
	public void DirectionalPartTurnsWithThePlacementAndConstantDoesNot()
	{
		ProbeGrid grid = Uniform(new Vector4(1f, 1f, 0f, 0f));
		Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f);
		Vector4[] voxels = OcclusionProbeVolume.Sum([new ProbeGridPlacement(grid, new Vector3(4f, 0f, 2f), turn, Vector3.One)], 8, 8, (_, _) => 0f);
		// The turned grid covers x 4..8, z -2..2; column (6, 0), layer 1 is inside it.
		Vector4 voxel = voxels[(((1 * 8) + 0) * 8) + 6];
		Assert.Equal(1f, voxel.X, 4);
		Assert.Equal(0f, voxel.Y, 4);
		Assert.Equal(-1f, voxel.W, 4);
	}

	[Fact]
	public void EncodeDividesByRangeAndSaturates()
	{
		byte[] bytes = OcclusionProbeVolume.Encode([new Vector4(3f, 1.6f, -1.6f, 100f)]);
		Assert.Equal(127, (sbyte)bytes[0]);
		Assert.Equal(127, (sbyte)bytes[1]);
		Assert.Equal(-127, (sbyte)bytes[2]);
		Assert.Equal(127, (sbyte)bytes[3]);
	}

	[Fact]
	public void EncodeMatchesTheShaderDecode()
	{
		byte[] bytes = OcclusionProbeVolume.Encode([new Vector4(1.5f, 0.8f, 0f, 0f)]);
		Assert.Equal(1.5f, (sbyte)bytes[0] / 127f * 3f, 1);
		Assert.Equal(0.8f, (sbyte)bytes[1] / 127f * 1.6f, 1);
	}
}
