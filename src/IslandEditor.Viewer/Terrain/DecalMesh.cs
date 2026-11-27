using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>
/// The unit grid a <c>.cfg</c> <c>DECAL</c> of <c>&lt;Type&gt;Terrain</c> draws, built the way
/// <c>FUN_141e6a490</c> (<c>DecalMeshVB</c>) builds it. See docs/anno1800/ANNO1800-03-CFG-OBJECT-CONFIG.md.
/// </summary>
internal static class DecalMesh
{
	/// <summary>Largest cell count per side: <c>0x141e6a53b</c> and <c>0x141e6a547</c> reject anything above 0xff.</summary>
	private const int MaxCells = 255;

	/// <summary>
	/// Cells per side, <c>ceil(4 * size)</c> (<c>0x141e6a501..0x141e6a52d</c>, float <c>0x14550da48</c> = 2, doubled),
	/// or null when the engine returns no mesh (a size at or below zero, or more than 255 cells).
	/// </summary>
	public static (int Columns, int Rows)? GridFor(float extentX, float extentZ)
	{
		if (extentX <= 0f || extentZ <= 0f)
		{
			return null;
		}
		int columns = (int)MathF.Ceiling(extentX * 4f);
		int rows = (int)MathF.Ceiling(extentZ * 4f);
		return columns > MaxCells || rows > MaxCells ? null : (columns, rows);
	}

	/// <summary>Position <c>(u-0.5, 0, v-0.5)</c>, uv <c>(u, 1-v)</c>. The normal frame is replaced in the vertex shader.</summary>
	public static RdmMesh Build(int columns, int rows)
	{
		RdmMesh.RdmVertex[] vertices = new RdmMesh.RdmVertex[(columns + 1) * (rows + 1)];
		for (int y = 0; y <= rows; y++)
		{
			float v = y / (float)rows;
			for (int x = 0; x <= columns; x++)
			{
				float u = x / (float)columns;
				vertices[y * (columns + 1) + x] = new RdmMesh.RdmVertex(new Vector3(u - 0.5f, 0f, v - 0.5f), Vector3.UnitY, new Vector2(u, 1f - v), Vector3.UnitX, Vector3.UnitZ);
			}
		}
		uint[] indices = new uint[columns * rows * 6];
		int at = 0;
		for (int y = 0; y < rows; y++)
		{
			for (int x = 0; x < columns; x++)
			{
				uint a = (uint)(y * (columns + 1) + x);
				uint b = a + (uint)(columns + 1);
				indices[at++] = a;
				indices[at++] = b;
				indices[at++] = a + 1;
				indices[at++] = a + 1;
				indices[at++] = b;
				indices[at++] = b + 1;
			}
		}
		return new RdmMesh
		{
			Format = "P3f_N3f_G3f_T2f_T1f_T1f_T1f",
			ModelName = PathFor(columns, rows),
			BoundsMin = new Vector3(-0.5f, 0f, -0.5f),
			BoundsMax = new Vector3(0.5f, 0f, 0.5f),
			Vertices = vertices,
			Indices = indices,
			MaterialIndex = 0,
			Instances = [new RdmMesh.RdmMeshInstance(0, indices.Length, 0)],
			HasUv = true,
		};
	}

	/// <summary>Name of a generated grid: never a shipped path, and shared by every decal of the same grid size.</summary>
	public static string PathFor(int columns, int rows) => $"(on-the-fly-generated decal mesh {columns}x{rows})";
}
