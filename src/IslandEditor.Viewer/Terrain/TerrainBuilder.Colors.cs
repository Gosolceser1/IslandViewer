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
	/// Viewer diagnostic albedo. The game's baked diffuse pages are not shipped, so the land base is
	/// a height ramp and the shipped tint page is multiplied on top — this is <b>not</b> engine
	/// behaviour and is reported as a <c>RenderOmission</c> at run time.
	///
	/// Two parts are real data, not invented:
	/// <list type="bullet">
	/// <item>the directional term uses <c>&lt;LightDirection&gt;</c> from the session's ambient document;</item>
	/// <item>the underwater ramp uses the shipped <c>&lt;Water&gt;&lt;WaterColorShallow&gt;</c> and
	///   <c>&lt;WaterColorDeep&gt;</c>, with <c>&lt;Water&gt;&lt;ViewDepth&gt;</c> as the depth at which
	///   deep is reached. Recovered field offsets in <c>CAmbientSettings</c>: <c>+0xb44 ViewDepth</c>,
	///   <c>+0xb54 WaterColorDeep</c>, <c>+0xb60 WaterColorShallow</c>
	///   (<c>RD3D-SHADOW-WATER.md</c>).</item>
	/// </list>
	/// Sea level is world Y 0. When a value is missing the term is omitted rather than defaulted.
	/// </summary>
	// The engine's ambient and diffuse COLOURS are not in any shipped document: they are evaluated from
	// the sky cube at runtime (docs/anno1800/tools/RUNTIME-CAPTURE.md). Until that derivation exists, only the proven
	// structure is applied — pure directional light, no invented colours.
	private static readonly Vector3 AmbientShare = Vector3.Zero;
	private static readonly Vector3 DiffuseShare = Vector3.One;

	/// <summary>Diagnostic sentinel for a vertex with no resolved colour. Not a game colour.</summary>
	private static readonly Vector3 MissingData = new(1f, 0f, 1f);

	/// <summary>
	/// The per-page field residency budget, in <b>synthesized height fields</b>. This is not an engine
	/// number: the engine's <c>0x5000000</c> counts packed mesh-page payload, not these float fields
	/// (ENGINE-RENDER-CONTRACT §1.5), so applying it here would be the same unit mistake the old
	/// <c>SynthesizedCacheLimit</c> made. Instead the pass holds at most one parallel synthesis batch:
	/// every page in the batch is synthesized concurrently (a page's synthesis is ~20 ms; serialising
	/// 2,600 of them is what made an earlier attempt 108 s), then each page's vertices are resolved and
	/// the field is dropped before the next batch starts. The peak is therefore the batch width, and it
	/// is printed every run as <c>heights  per-page fields …</c>.
	/// </summary>
	private static int HeightFieldBatch => Math.Clamp(Environment.ProcessorCount, 1, 32);

	/// <summary>Makes the flag list as long as the vertex list; every new vertex starts unresolved.</summary>
	private static void EnsureResolved(TerrainBuildState s, int vertexCount)
	{
		while (s.resolved.Count < vertexCount)
		{
			s.resolved.Add(false);
		}
	}

	/// <summary>
	/// Resolves one decoded mesh page's vertices from the height pages that cover them, then drops each
	/// field. This is the load-path restructure: the island is no longer pre-synthesized
	/// (<c>SynthesizeAll</c>), each mesh page asks only for the height pages its own vertices fall on,
	/// assigns <c>Position.Y</c>, the <c>csComputeNormalMap</c> normal and the material colour, and the
	/// field is released as soon as that page's vertices are done.
	///
	/// <para><b>Why the vertices are bucketed by height page.</b> One mesh page spans many height pages
	/// (a level-2 mesh page on a 384 WS island is 128 WS = 8×8 level-0 height pages), and a coarse mesh
	/// page can touch pages all over the island. Resolving one page at a time inside the mesh-page loop
	/// keeps the residency at one batch while every value still comes from the same function the
	/// whole-island pass used (<see cref="TerrainHeightPages.TrySample"/>), so the result is
	/// bit-identical.</para>
	///
	/// <para><b>Skirt vertices are resolved with their page.</b> A skirt is a duplicate of a boundary
	/// vertex at the same XZ and a lower Y (AppendChunk), so it falls on the same height page as that
	/// vertex; resolving it in the same pass is what keeps each field synthesized once. The shipped
	/// vertex shader's skirt offset (<c>terrain.fxh:752-755</c>) is applied here, and the vertices no
	/// page covers at all are left to <see cref="Colorize"/>.</para>
	/// </summary>
	private static void ResolvePageVertices(TerrainBuildState s, int start, int end)
	{
		EnsureResolved(s, end);
		if (s.heightPages == null || end <= start)
		{
			return;
		}
		Dictionary<TerrainHeightPages.HeightPageKey, List<(int Vertex, int I, int J)>> buckets = new();
		for (int v = start; v < end; v++)
		{
			Vector3 position = s.vertices[v].Position;
			if (!s.heightPages.TryLocateKey(position.X, position.Z, out TerrainHeightPages.HeightPageKey key, out int i, out int j))
			{
				continue;
			}
			if (!buckets.TryGetValue(key, out List<(int Vertex, int I, int J)>? list))
			{
				list = new List<(int Vertex, int I, int J)>();
				buckets[key] = list;
			}
			list.Add((v, i, j));
		}
		ResolveBuckets(s, buckets);
	}

	/// <summary>
	/// Synthesizes a bounded batch of height pages in parallel, then resolves each page's vertices and
	/// releases that page. Deterministic: the vertices are read in index order and every sample is the
	/// same pure function of the shipped page data.
	/// </summary>
	private static void ResolveBuckets(TerrainBuildState s, Dictionary<TerrainHeightPages.HeightPageKey, List<(int Vertex, int I, int J)>> buckets)
	{
		if (buckets.Count == 0 || s.heightPages == null)
		{
			return;
		}
		TerrainHeightPages pages = s.heightPages;
		List<TerrainHeightPages.HeightPageKey> keys = buckets.Keys
			.OrderBy(key => key.Level)
			.ThenBy(key => key.Y)
			.ThenBy(key => key.X)
			.ToList();
		int batch = HeightFieldBatch;
		for (int offset = 0; offset < keys.Count; offset += batch)
		{
			int count = Math.Min(batch, keys.Count - offset);
			if (count > 1)
			{
				Parallel.For(0, count, index => pages.Preload(keys[offset + index]));
			}
			else
			{
				pages.Preload(keys[offset]);
			}
			for (int index = 0; index < count; index++)
			{
				TerrainHeightPages.HeightPageKey key = keys[offset + index];
				foreach ((int vertexIndex, int i, int j) in buckets[key])
				{
					ResolveVertexFromPage(s, key, i, j, vertexIndex);
				}
				pages.Release(key);
			}
		}
	}

	/// <summary>Assigns Y, normal and colour for one vertex from the page texel that covers it.</summary>
	private static void ResolveVertexFromPage(TerrainBuildState s, TerrainHeightPages.HeightPageKey key, int i, int j, int vertexIndex)
	{
		if (s.heightPages == null || !s.heightPages.TrySample(key, i, j, out float height, out Vector3 normal))
		{
			return;
		}
		// A skirt vertex duplicates a boundary vertex at the same XZ; the shipped vertex shader
		// lowers it by max((1 << level) >> 6, 0.25) WS (terrain.fxh:752-755).
		if (s.skirts[vertexIndex])
		{
			height -= s.skirtDrop;
		}
		TerrainVertex vertex = s.vertices[vertexIndex];
		Vector3 position = new(vertex.Position.X, height, vertex.Position.Z);
		vertex.Position = position;
		vertex.Normal = normal;
		vertex.Color = SampleMaterialColor(s, position);
		s.vertices[vertexIndex] = vertex;
		s.resolved[vertexIndex] = true;
		s.fromPage++;
		s.pageNormalVertices++;
	}

	/// <summary>
	/// The material-map colour at a world position, or the magenta diagnostic sentinel when no material
	/// colour resolves. Skirt vertices are resolved here too, so the same rule as the page pass applies.
	/// </summary>
	private static Vector3 SampleMaterialColor(TerrainBuildState s, Vector3 position)
	{
		if (s.materials is { HasData: true } materials && materials.Sample(position) is { } color)
		{
			s.materialVertices++;
			return color;
		}
		s.missingColorVertices++;
		// No material colour resolved for this vertex. Magenta is a diagnostic sentinel,
		// not a game colour: it marks missing data instead of inventing a plausible one.
		return MissingData;
	}

	/// <summary>
	/// Prints what the material and height sources resolved before the per-page pass starts. These are
	/// the <c>RenderOmission</c> lines that used to sit at the top of <c>Colorize</c>; they must not
	/// disappear with the restructure, so they run once here, before any page is resolved.
	/// </summary>
	private static void ReportColorSources(TerrainMaterialColors? materials, TerrainHeightPages? heightPages, PropTerrainHeightField? heightField)
	{
		bool albedoFromData = materials?.HasData == true;
		if (albedoFromData)
		{
			Console.WriteLine($"albedo   {materials!.DecodedMaterials}/{materials.DeclaredMaterials} material diffuse(s) decoded; {materials.TexturedMaterials} have Repetition/AlphaSharpness and are keyed by shipped <ID> for the per-pixel terrain shader");
			Console.WriteLine($"normal   {materials.DecodedNormals}/{materials.TexturedMaterials} material NormalFileName map(s) decoded and sampled per pixel with the shipped triplanar normal transform (terrain_baking.fx:104-136, functions_terrain.fxh:56-91); the set's CliffNormalTexture is blended on top where the cliff coverage reaches (terrain.fxh:1098-1167)");
			if (materials.Coverage == null)
			{
				Console.WriteLine("RenderOmission  terrain grit/cliff layer: the GritMap2 coverage map (grit .r / cliff .g) did not decode, and the slope factor alone would paint every steep texel with the layer texture, so the layer is left out");
			}
			else if (materials.Cliff == null && materials.Grit == null)
			{
				Console.WriteLine("RenderOmission  terrain grit/cliff layer: the material set declares neither GritDiffuseTexture nor CliffDiffuseTexture");
			}
		}
		else
		{
			Console.WriteLine("RenderOmission  terrain albedo: no material map or no decoded diffuse; vertices with no resolved colour are drawn magenta (diagnostic sentinel, not a game colour)");
		}
		if (heightPages == null && heightField == null)
		{
			Console.WriteLine("RenderOmission  terrain normals: neither a height page nor the coarse height field resolved, so the .tmc vertex normal is used and the .ctt height is not baked into a BC5 node normal (csComputeNormalMap, terrain_compress.fx:290-308)");
		}
		else if (heightPages != null)
		{
			Console.WriteLine($"RenderOmission  terrain normals: the shipped csComputeNormalMap kernel (terrain_compress.fx:297-304) is evaluated on the CPU over the island's own .ctt height pages ({heightPages.FinestTexelsPerWorldUnit:0.#} texel(s)/WS at level {heightPages.FinestLevel}), not on the GPU into a BC5 node page, and the surface applies the result directly instead of through the mesh TBN");
		}
		else
		{
			Console.WriteLine($"RenderOmission  terrain normals: no .ctt height page resolved, so the normals come from rd3d Terrain/CoarseHeightMap ({CoarseHeightSampler.TexelsPerWorldUnit} texel(s) per world unit) with the shipped csComputeNormalMap kernel (terrain_compress.fx:297-304); the engine instead samples a BC5 node normal page derived from the .ctt height at page resolution, so this normal is smoother than the engine's");
		}
		Console.WriteLine("shadows  RT_SHADOW_DEPTH 2048^2 depth-only pass runs per frame (docs/anno1800/engine/ENGINE-SHADOWS.md); the remaining deviations (single partition, fitted light-space AABB, raw ortho depth, hard cutout clip) are printed by ShadowPass.Initialize");

		// The water omissions (FFT cascade, sky cube, displacement) are printed once, by WaterSettings.Load.
	}

	/// <summary>
	/// The vertices the per-page pass did not resolve: those no height page covers, which take the
	/// coarse field (<c>rd3d Terrain/CoarseHeightMap</c>) or, where that has no sample either, the
	/// stored <c>.tmc</c> Y and normal. Skirt vertices are normally resolved with their page in
	/// <see cref="ResolvePageVertices"/> (they share the page of the boundary vertex they duplicate);
	/// any that reach this pass are lowered by the shipped offset
	/// <c>max((1 &lt;&lt; level) &gt;&gt; 6, 0.25)</c> WS (<c>terrain.fxh:752-755</c>). Every value comes
	/// from the same function the whole-island pass used, so the mesh is unchanged.
	/// </summary>
	private static void Colorize(TerrainBuildState s)
	{
		List<TerrainVertex> vertices = s.vertices;
		int count = vertices.Count;
		EnsureResolved(s, count);
		Dictionary<TerrainHeightPages.HeightPageKey, List<(int Vertex, int I, int J)>> buckets = new();
		List<int> uncovered = new();
		for (int v = 0; v < count; v++)
		{
			if (s.resolved[v])
			{
				continue;
			}
			Vector3 position = vertices[v].Position;
			if (s.heightPages != null && s.heightPages.TryLocateKey(position.X, position.Z, out TerrainHeightPages.HeightPageKey key, out int i, out int j))
			{
				if (!buckets.TryGetValue(key, out List<(int Vertex, int I, int J)>? list))
				{
					list = new List<(int Vertex, int I, int J)>();
					buckets[key] = list;
				}
				list.Add((v, i, j));
			}
			else
			{
				uncovered.Add(v);
			}
		}
		ResolveBuckets(s, buckets);

		// The shipped skirt offset, from the island's own finest mesh level (terrain.fxh:752-755).
		float skirtDrop = s.skirtDrop;
		foreach (int v in uncovered)
		{
			TerrainVertex vertex = vertices[v];
			Vector3 position = vertex.Position;
			float y;
			Vector3 normal;
			// The vertex-shader height rule (BuildNearPath before this restructure) only ran when the
			// island shipped height pages at all; without them the stored .tmc Y is the surface and
			// must not be replaced (the coarse map is still the normal source below, as before).
			if (s.heightPages != null && s.heightField != null && s.heightField.TrySample(position.X, position.Z, out float coarseHeight))
			{
				y = coarseHeight;
				s.fromCoarse++;
			}
			else
			{
				y = position.Y;
				s.kept++;
			}
			if (s.normals3d != null && s.normals3d.TryCoarseNormal(position.X, position.Z, out Vector3 coarseNormal))
			{
				normal = coarseNormal;
				s.coarseNormalVertices++;
			}
			else
			{
				normal = s.normals[v];
				s.packedNormalVertices++;
			}
			if (s.heightPages != null && s.skirts[v])
			{
				y -= skirtDrop;
			}
			position = new Vector3(position.X, y, position.Z);
			vertex.Position = position;
			vertex.Normal = normal;
			vertex.Color = SampleMaterialColor(s, position);
			vertices[v] = vertex;
			s.resolved[v] = true;
		}

		// The final Y extent is the built geometry's own, computed from every resolved vertex so the
		// framing (center/radius) is exactly the whole-island value it was before the restructure.
		float minY = float.MaxValue;
		float maxY = float.MinValue;
		for (int v = 0; v < count; v++)
		{
			float y = vertices[v].Position.Y;
			minY = MathF.Min(minY, y);
			maxY = MathF.Max(maxY, y);
		}
		if (count > 0)
		{
			s.min.Y = minY;
			s.max.Y = maxY;
		}
		// The source counts the whole-island pass printed: same totals, now accumulated across the
		// per-page pass and this residual one.
		if (s.normals3d != null)
		{
			Console.WriteLine($"normals  {s.pageNormalVertices}/{count} vertex/vertices from the .ctt page gradient, {s.coarseNormalVertices} from the coarse height field, {count - s.pageNormalVertices - s.coarseNormalVertices} outside both (kept the .tmc vertex normal)");
		}
		if (s.materials?.HasData == true)
		{
			int ramped = count - s.materialVertices;
			Console.WriteLine($"albedo   {s.materialVertices}/{count} vertex/vertices from the material map, {ramped} magenta sentinel (zero weight {s.materials.ZeroWeightSamples}, no decoded colour {s.materials.MissingColorSamples})");
		}
	}
}
