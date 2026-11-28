using System.Numerics;
using IslandEditor.Viewer.Passes;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Tests;

/// <summary>The CPU-only pieces split out of <c>SkyPass</c>: sphere mesh, cbSkyFrame packing, DDS header, ambient leaves.</summary>
public class SkyPassPiecesTests
{
	[Fact]
	public void SphereHasExpectedCountsAndUnitDirections()
	{
		(float[] vertices, uint[] indices) = SkySphereMesh.Build();
		int vertexCount = (SkySphereMesh.Rings + 1) * (SkySphereMesh.Segments + 1);
		Assert.Equal(vertexCount * SkySphereMesh.FloatsPerVertex, vertices.Length);
		Assert.Equal(SkySphereMesh.Rings * SkySphereMesh.Segments * 6, indices.Length);
		Assert.All(indices, index => Assert.InRange(index, 0u, (uint)vertexCount - 1));
		for (int v = 0; v < vertexCount; v++)
		{
			int o = v * SkySphereMesh.FloatsPerVertex;
			float length = new Vector3(vertices[o], vertices[o + 1], vertices[o + 2]).Length();
			Assert.InRange(length, 0.9999f, 1.0001f);
			Assert.Equal(0f, vertices[o + 3]);
		}
	}

	[Fact]
	public void FrameConstantsFollowDeclarationOrder()
	{
		float[] target = new float[SkyFrameConstants.SkyFrameFloats];
		Matrix4x4 viewProjection = new(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16);
		SkyFrameConstants.Pack(target, viewProjection, Matrix4x4.Identity, new Vector3(1, 2, 3), new Vector4(4, 5, 6, 7), new Vector4(8, 9, 10, 11), new Vector3(12, 13, 14), 0.44f, true, false, true);
		Assert.Equal(2f, target[1]);
		Assert.Equal(16f, target[15]);
		Assert.Equal(1f, target[16]);
		Assert.Equal([1f, 2f, 3f, 0f], target[32..36]);
		Assert.Equal([4f, 5f, 6f, 7f], target[36..40]);
		Assert.Equal([8f, 9f, 10f, 11f], target[40..44]);
		Assert.Equal([12f, 13f, 14f, 0f], target[44..48]);
		Assert.Equal(1f, target[63]);
		Assert.Equal(1f, target[79]);
		Assert.Equal([0.44f, 1f, 0f, 1f], target[80..84]);
	}

	/// <summary>Rows as derived from <c>0x141e95bc0</c> at a time where every term is a known value.</summary>
	[Fact]
	public void SkyRotationFollowsTheSessionClockWriter()
	{
		const float Root = 0.70710678f;
		float[] target = new float[SkyFrameConstants.SkyFrameFloats];
		SkyFrameConstants.Pack(target, Matrix4x4.Identity, Matrix4x4.Identity, Vector3.Zero, Vector4.Zero, new Vector4(0.25f, 0f, 0f, 0f), Vector3.Zero, 0f, false, false, false);

		float[] expected =
		[
			// Day: a = pi/2.
			0, 0, 1, 0,
			0, 1, 0, 0,
			-1, 0, 0, 0,
			0, 0, 0, 1,
			// Night: b = 3pi/2, d = 3pi/4.
			0, 0, -1, 0,
			-Root, -Root, 0, 0,
			-Root, Root, 0, 0,
			0, 0, 0, 1,
		];
		for (int i = 0; i < expected.Length; i++)
		{
			Assert.Equal(expected[i], target[48 + i], 4);
		}
	}

	[Fact]
	public void CubeHeaderAcceptsDxt5CubeAndRejectsOthers()
	{
		byte[] dds = Dds(8, 8, 1, 0x35545844u, 0xFE00u, extraBytes: 0);
		Assert.True(SkyCubeDds.TryReadHeader(dds, out uint width, out uint height, out int mips, out string reason), reason);
		Assert.Equal((8u, 8u, 1), (width, height, mips));

		Assert.False(SkyCubeDds.TryReadHeader(Dds(8, 8, 1, 0x31545844u, 0xFE00u, 0), out _, out _, out _, out _));
		Assert.False(SkyCubeDds.TryReadHeader(Dds(8, 8, 1, 0x35545844u, 0x200u, 0), out _, out _, out _, out _));
		Assert.False(SkyCubeDds.TryReadHeader(Dds(8, 8, 1, 0x35545844u, 0xFE00u, -1), out _, out _, out _, out reason));
		Assert.Contains("mip chain needs", reason);
	}

	[Fact]
	public void Bc3FootprintRoundsUpToOneBlock()
	{
		Assert.Equal((16u, 1u), SkyCubeDds.Bc3Footprint(1, 1));
		Assert.Equal((32u, 2u), SkyCubeDds.Bc3Footprint(8, 5));
	}

	[Fact]
	public void AmbientLeavesReadPathsAndNumbers()
	{
		const string text = "<SkyBoxPath> data\\sky.dds </><CloudBoxDensePath></><SkyCloudDensity>0.44</>";
		Assert.Equal("data\\sky.dds", SkyAmbientDocument.Leaf(text, "SkyBoxPath"));
		Assert.Equal("", SkyAmbientDocument.Leaf(text, "CloudBoxDensePath"));
		Assert.Equal("", SkyAmbientDocument.Leaf(text, "SkyBoxPathNight"));
		Assert.Equal(0.44f, SkyAmbientDocument.Number(text, "SkyCloudDensity"));
		Assert.Null(SkyAmbientDocument.Number(text, "CloudBoxDensePath"));
		Assert.Null(SkyAmbientDocument.Number(text, "Missing"));
	}

	private static byte[] Dds(uint width, uint height, int mips, uint fourCc, uint caps2, int extraBytes)
	{
		long payload = 0;
		for (int mip = 0; mip < mips; mip++)
		{
			(uint rowBytes, uint rows) = SkyCubeDds.Bc3Footprint(width >> mip, height >> mip);
			payload += SkyCubeDds.CubeFaces * rowBytes * rows;
		}
		byte[] dds = new byte[SkyCubeDds.DdsHeaderBytes + payload + extraBytes];
		BitConverter.GetBytes(0x20534444u).CopyTo(dds, 0);
		BitConverter.GetBytes(height).CopyTo(dds, 12);
		BitConverter.GetBytes(width).CopyTo(dds, 16);
		BitConverter.GetBytes(mips).CopyTo(dds, 28);
		BitConverter.GetBytes(0x4u).CopyTo(dds, 80);
		BitConverter.GetBytes(fourCc).CopyTo(dds, 84);
		BitConverter.GetBytes(caps2).CopyTo(dds, 112);
		return dds;
	}
}
