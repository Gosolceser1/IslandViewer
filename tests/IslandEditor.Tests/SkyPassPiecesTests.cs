using System.Numerics;
using IslandEditor.Viewer.Passes;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Tests;

/// <summary>The CPU-only pieces split out of <c>SkyPass</c>: sphere mesh, cbSkyFrame packing, DDS header, ambient leaves.</summary>
public class SkyPassPiecesTests
{
	/// <summary>
	/// The engine dome of sub_141eaea60, read from the installed Anno1800.exe: 0x441 vertices and 0x840 strip indices
	/// (the buffer sizes the same function allocates, 0x4410 / 0x1080 bytes), unit directions, pad 0, every index in range.
	/// </summary>
	[Fact]
	public void SphereIsTheEngineDome()
	{
		(float[] vertices, ushort[] indices) = Assert.IsType<(float[], ushort[])>(SkySphereMesh.Build());
		int vertexCount = vertices.Length / SkySphereMesh.FloatsPerVertex;
		Assert.Equal(0x441, vertexCount);
		Assert.Equal(0x840, indices.Length);
		Assert.All(indices, index => Assert.InRange(index, 0, vertexCount - 1));
		for (int v = 0; v < vertexCount; v++)
		{
			int o = v * SkySphereMesh.FloatsPerVertex;
			float length = new Vector3(vertices[o], vertices[o + 1], vertices[o + 2]).Length();
			Assert.InRange(length, 0.9999f, 1.0001f);
			Assert.Equal(0f, vertices[o + 3]);
		}
		// Ring 0 is the zenith (cos 0 = 1), the last ring the nadir.
		Assert.Equal(1f, vertices[1]);
		Assert.InRange(vertices[((vertexCount - 1) * SkySphereMesh.FloatsPerVertex) + 1], -1.0001f, -0.9999f);
	}

	/// <summary>
	/// sub_141da2760's face matrices send the face quad's (x, y, 1) to the D3D cube face direction of the face index
	/// (+X, -X, +Y, -Y, +Z, -Z), and the bottom face (3) is the one drawn once with pass 1; target 64x64x6, 3 mips,
	/// engine format 0x1b = DXGI 10 (R16G16B16A16_FLOAT) through the exe's own format table.
	/// </summary>
	[Fact]
	public void SkyCubeIsReadFromTheEngine()
	{
		EngineSkyCube.Target target = Assert.IsType<EngineSkyCube.Target>(EngineSkyCube.ReadTarget());
		Assert.Equal(new EngineSkyCube.Target(64, 64, 6, 3, 0x1b, 10), target);
		Assert.Equal(6, EngineSkyCube.FaceLoop);
		Assert.Equal(3, EngineSkyCube.OnceFace);
		Assert.Equal(4, EngineSkyCube.QuadVertexCount);
		Assert.Equal([-1f, 1f, 0f, 0f, 1f, 1f, 0f, 0f, -1f, -1f, 0f, 0f, 1f, -1f, 0f, 0f], Assert.IsType<float[]>(EngineSkyCube.Quad()));

		(float X, float Y)[] corners = [(0.5f, 0.25f), (-0.75f, 0.5f)];
		Func<float, float, Vector3>[] d3dFace =
		[
			(x, y) => new Vector3(1, y, -x),
			(x, y) => new Vector3(-1, y, x),
			(x, y) => new Vector3(x, 1, -y),
			(x, y) => new Vector3(x, -1, y),
			(x, y) => new Vector3(x, y, 1),
			(x, y) => new Vector3(-x, y, -1),
		];
		for (int face = 0; face < 6; face++)
		{
			Matrix4x4 m = Assert.IsType<Matrix4x4>(EngineSkyCube.FaceMatrix(face));
			foreach ((float x, float y) in corners)
			{
				Vector4 mapped = Vector4.Transform(new Vector4(x, y, 1, 0), m);
				Vector3 expected = d3dFace[face](x, y);
				Assert.InRange(mapped.X - expected.X, -1e-6f, 1e-6f);
				Assert.InRange(mapped.Y - expected.Y, -1e-6f, 1e-6f);
				Assert.InRange(mapped.Z - expected.Z, -1e-6f, 1e-6f);
			}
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
