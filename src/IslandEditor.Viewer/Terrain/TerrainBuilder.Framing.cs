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

public static partial class TerrainBuilder
{
	/// <summary>
	/// Fixes the orbit framing once, at build time, from <b>every</b> built vertex.
	///
	/// <para>
	/// This used to be a computed property over <see cref="TerrainMesh.Min"/>/<see cref="TerrainMesh.Max"/>,
	/// which is the same value — but only for as long as nothing else writes those fields. Making it an
	/// explicit one-shot assignment means the camera framing is a pure function of the finished build:
	/// it cannot follow the camera, the resident chunk set, or any later mutation. The line printed here
	/// records centre and radius, plus the shipped island footprint, so a build that covers only part
	/// of the island is visible in the log. <see cref="ViewerApp.Run"/> reports the viewport-derived
	/// camera distance after it knows the actual client size.
	/// instead of silently zooming the camera in.
	/// </para>
	/// </summary>
	private static void SetFraming(TerrainMesh mesh, TerrainHeader header)
	{
		mesh.IslandMin = new Vector3(0f, mesh.Min.Y, 0f);
		mesh.IslandMax = new Vector3(header.GridWidth * header.UnitScale, mesh.Max.Y, header.GridHeight * header.UnitScale);
		float tolerance = 1e-3f;
		mesh.CoversIslandFootprint = mesh.Min.X <= mesh.IslandMin.X + tolerance
			&& mesh.Min.Z <= mesh.IslandMin.Z + tolerance
			&& mesh.Max.X >= mesh.IslandMax.X - tolerance
			&& mesh.Max.Z >= mesh.IslandMax.Z - tolerance;

		Vector3 extent = mesh.Max - mesh.Min;
		float diagonal = extent.Length();
		if (!float.IsFinite(diagonal) || diagonal <= 0f)
		{
			// A build with no usable extent: frame the shipped footprint rather than an infinity.
			extent = mesh.IslandMax - mesh.IslandMin;
			diagonal = extent.Length();
			mesh.Center = (mesh.IslandMin + mesh.IslandMax) * 0.5f;
			Console.WriteLine($"NOT FOUND  terrain framing: the built geometry has no usable extent ({mesh.Min} .. {mesh.Max}); framing the shipped island footprint instead");
		}
		else
		{
			mesh.Center = (mesh.Min + mesh.Max) * 0.5f;
		}
		mesh.Radius = MathF.Max(diagonal * 0.5f, 0.001f);
		Console.WriteLine($"framing  center ({mesh.Center.X:0.###}, {mesh.Center.Y:0.###}, {mesh.Center.Z:0.###})  radius {mesh.Radius:0.###}  from {mesh.Vertices.Length:N0} built vertex/vertices (whole island, not the resident set)");
		Console.WriteLine($"framing  shipped island footprint ({mesh.IslandMin.X:0.###}, {mesh.IslandMin.Z:0.###}) .. ({mesh.IslandMax.X:0.###}, {mesh.IslandMax.Z:0.###})  built geometry {(mesh.CoversIslandFootprint ? "covers it" : "covers only part of it (the framing follows the built geometry)")}");
	}

	/// <summary>Mean of a weight sum over a texel count, 0 when the count is 0.</summary>
	private static double Mean(double sum, int count)
	{
		return count <= 0 ? 0.0 : sum / count;
	}
}
