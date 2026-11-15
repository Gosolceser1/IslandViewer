using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Data;
using IslandEditor.Core.Games;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>Cliff/grit slope layers, the cliff normal map and the object-file report.</summary>
public sealed partial class TerrainMaterialColors
{
	/// <summary>
	/// Loads the set's <c>CliffNormalTexture</c> — the rock normal map the shipped surface blends in on
	/// the cliff texels (<c>terrain.fxh:1098-1167</c>, <c>t7 = cCliffNormalTex</c>). It is a texture, not
	/// a slope layer: the returned <see cref="SlopeLayer"/> carries the decoded texels and, in
	/// <see cref="SlopeLayer.Tiling"/>, the <c>CliffTiling</c> value the engine turns into
	/// <c>cCliffTilingRec</c> for this map's UVs (<c>terrain.fxh:1104-1105</c>).
	/// </summary>
	private static SlopeLayer? LoadCliffNormalLayer(IGameDataSource source, string setText)
	{
		string? path = Leaf(setText, "CliffNormalTexture");
		float tiling = FloatLeaf(setText, "CliffTiling");
		if (string.IsNullOrWhiteSpace(path))
		{
			return null;
		}
		string stem = path[..^Path.GetExtension(path).Length].Replace('\\', '/');
		string? dds = TextureQuality.Resolve(stem, TextureLevel, candidate => source.TryFind(candidate, out _));
		if (dds == null)
		{
			Console.WriteLine($"NOT FOUND  cliff normal texture {stem}_0.dds (CliffNormalTexture '{path}')");
			return null;
		}
		byte[] bytes = source.Read(dds);
		DdsImage? image = DdsTexture.Decode(bytes, out string error) ?? GpuTextureDecode.Decode(bytes, out _);
		if (image == null)
		{
			Console.WriteLine($"NOT FOUND  cliff normal texture {dds} ({error})");
			return null;
		}
		if (tiling <= 0f)
		{
			Console.WriteLine($"NOT FOUND  cliff normal tiling: <CliffTiling> absent from the set; the cliff normal cannot be tiled and is not applied");
			return null;
		}
		double ar = 0, ag = 0, ab = 0;
		int downward = 0;
		for (int i = 0; i < image.Rgba.Length; i += 4)
		{
			ar += image.Rgba[i];
			ag += image.Rgba[i + 1];
			ab += image.Rgba[i + 2];
			if (image.Rgba[i + 2] < 128)
			{
				downward++;
			}
		}
		int n = Math.Max(1, image.Rgba.Length / 4);
		Console.WriteLine($"CliffN layer {dds}  {image.Width}x{image.Height} {image.Format}  tiling {tiling.ToString("0.##", CultureInfo.InvariantCulture)} (cCliffTilingRec, terrain.fxh:1104)  mean ({ar / n / 255.0:0.###}, {ag / n / 255.0:0.###}, {ab / n / 255.0:0.###})  0.5 = a flat tangent-space normal  {downward * 100.0 / n:0.##} % of texel(s) carry a below-horizon (b < 0.5) normal");
		Console.WriteLine("RenderOmission  cliff normal: the dual-planar block is NOT optional in the shipped source - include/terrain.fxh:63 carries an unconditional '#define ENABLE_DUAL_PLANAR_CLIFF_NORMALMAP' and fx/terrain.fx:49 includes that header, so every terrain permutation compiles it; the viewer ports it for that reason. The open question is the grit gate (GRIT_ENABLED), not this block");
		Console.WriteLine("RenderOmission  cliff normal: the engine blends it into the BAKED tangent-space normal, which also carries the material normal maps and the height-gradient bump (terrain.fxh:1090-1187); the viewer now bakes the material triplanar normal with the cliff composited on top, but in WORLD space - no tangent-space array and no baked height array (the height bump evaluates the composited material heights per pixel instead, Dx12Viewer CompositeHeightAt) - and the tangent-space -> world mapping uses (tangent, bitangent, normal) = (X, Z, Y) - the frame implied by cliffN.z being the up term at terrain.fxh:1157 - instead of the mesh TBN at terrain.fxh:888-891");
		return new SlopeLayer(image.Rgba, image.Width, tiling, FloatLeaf(setText, "CliffAlphaSharpness"), FloatLeaf(setText, "CliffSlope"));
	}

	/// <summary>
	/// Loads the set's <c>SubSurfaceTexture</c> — the arctic ice look the shipped
	/// <c>AddArcticTerrainIceEffect</c> samples (<c>functions_terrain.fxh:684-714</c>), called at
	/// <c>terrain.fxh:1318</c> for the surface and <c>prop_terrain.fx:559</c> for props, both under
	/// <c>ENABLE_ARCTIC_SHADING</c>. Only the values the effect reads are kept:
	/// <c>SubSurfaceTiling</c> (a divisor of <c>PositionWS</c>) and the distortion/depth pair that
	/// scales its parallax offset. The shipped texture is <c>&lt;stem&gt;_0.dds</c>, the same rule as
	/// the grit and cliff layers.
	/// </summary>
	private static SubSurfaceLayer? LoadSubSurfaceLayer(IGameDataSource source, string setText)
	{
		string? psd = Leaf(setText, "SubSurfaceTexture");
		if (string.IsNullOrWhiteSpace(psd))
		{
			return null;
		}
		float tiling = FloatLeaf(setText, "SubSurfaceTiling");
		float distortion = FloatLeaf(setText, "SubSurfaceDistortion");
		float depth = FloatLeaf(setText, "SubSurfaceDepth");
		if (tiling <= 0f)
		{
			Console.WriteLine("NOT FOUND  SubSurfaceTiling is absent or not positive; AddArcticTerrainIceEffect divides PositionWS by it and the ice layer is not applied");
			return null;
		}
		string stem = psd[..^Path.GetExtension(psd).Length].Replace('\\', '/');
		string dds = stem + "_0.dds";
		if (!source.TryFind(dds, out _))
		{
			Console.WriteLine($"NOT FOUND  subsurface ice texture {dds} (SubSurfaceTexture '{psd}')");
			return null;
		}
		byte[] bytes = source.Read(dds);
		DdsImage? image = DdsTexture.Decode(bytes, out _) ?? GpuTextureDecode.Decode(bytes, out _);
		if (image == null)
		{
			Console.WriteLine($"NOT FOUND  subsurface ice texture {dds} (undecodable)");
			return null;
		}
		double ar = 0, ag = 0, ab = 0;
		for (int i = 0; i < image.Rgba.Length; i += 4)
		{
			ar += image.Rgba[i];
			ag += image.Rgba[i + 1];
			ab += image.Rgba[i + 2];
		}
		int n = Math.Max(1, image.Rgba.Length / 4);
		Console.WriteLine($"SubSurf layer {dds}  {image.Width}x{image.Height} {image.Format}  tiling {tiling.ToString("0.##", CultureInfo.InvariantCulture)}  distortion {distortion.ToString("0.##", CultureInfo.InvariantCulture)}  depth {depth.ToString("0.##", CultureInfo.InvariantCulture)}  mean ({ar / n / 255.0:0.###}, {ag / n / 255.0:0.###}, {ab / n / 255.0:0.###})  (AddArcticTerrainIceEffect, functions_terrain.fxh:684-714: triplanar, weights = |vertexNormal|^2, glint = LinearStep(0.97, 1, -dot(N, toCam)))");
		return new SubSurfaceLayer(image.Rgba, image.Width, tiling, distortion, depth);
	}

	/// <summary>
	/// Reports what each material's <c>ObjectFileName</c> names. The loader already reads the slot into
	/// <see cref="IslandMaterial.ObjectFile"/>, but nothing in the terrain path consumed it — this prints
	/// what it points at, checks that the shipped file resolves, and records the honest consequence:
	/// on <c>terra_01.xml</c> it is the vegetation <c>.prp</c> of a <c>Type 1</c> entry, not a second
	/// terrain document, and the terrain composite therefore still skips it.
	/// </summary>
	private static void ReportObjectFiles(IGameDataSource source, IslandMaterialSet set)
	{
		List<IslandMaterial> withObject = set.Materials.Where(material => material.ObjectFile != null).ToList();
		if (withObject.Count == 0)
		{
			Console.WriteLine("objectfile 0 material(s) declare <ObjectFileName>");
			return;
		}
		int resolved = withObject.Count(material => source.TryFind(material.ObjectFile!, out _));
		List<string> extensions = withObject
			.Select(material => Path.GetExtension(material.ObjectFile!).ToLowerInvariant())
			.Distinct(StringComparer.Ordinal)
			.Order(StringComparer.Ordinal)
			.ToList();
		int terrainNamed = withObject.Count(material => material.TerrainFile != null);
		Console.WriteLine($"objectfile {withObject.Count}/{set.Materials.Count} material(s) declare <ObjectFileName>  ids {string.Join(", ", withObject.Select(material => material.Id).Order())}  extension(s) {string.Join(", ", extensions)}  {resolved}/{withObject.Count} resolve in the archives  {terrainNamed} of them also declare a terrain <FileName>");
		Console.WriteLine($"objectfile names, verbatim: {string.Join(", ", withObject.Select(material => material.ObjectFile).Distinct(StringComparer.Ordinal))}");
		// A .prp is a <Prop> document (Type, MeshFileName, MATERIAL with prop texture slots); a terrain
		// material is an .xml whose slots are Diffuse/Height/Spec/NormalFileName. Which one the slot
		// holds decides what the honest statement is.
		List<string> propFiles = withObject
			.Select(material => material.ObjectFile!)
			.Where(file => string.Equals(Path.GetExtension(file), ".prp", StringComparison.OrdinalIgnoreCase))
			.ToList();
		if (propFiles.Count == withObject.Count)
		{
			Console.WriteLine("RenderOmission  material <ObjectFileName>: every one of them is a .prp, i.e. a <Prop> document (Type / MeshFileName / MATERIAL with prop texture slots), not a terrain variant document. The terrain albedo composite draws the Type 0 ground materials only, so this slot contributes nothing to it and is not rendered");
		}
		int flowers = propFiles.Count(file => file.Contains("flowers_", StringComparison.OrdinalIgnoreCase));
		if (flowers > 0)
		{
			Console.WriteLine($"RenderOmission  flowers: {flowers} material <ObjectFileName> entries are flowers_*.prp. data/config/engine/prop_sets/prop_sets.xml is the palette (CPropSet::Load 0x141e03c50) and the viewer does not run that scatter, so these .prp files are not instantiated. .tmc GroundObjects batches are a separate list and are drawn when a batch names them");
		}
		else
		{
			Console.WriteLine($"RenderOmission  material <ObjectFileName>: {withObject.Count - propFiles.Count} of the {withObject.Count} entries name a non-.prp document; the viewer reads the slot but neither parses nor renders it, so what it adds to the surface is UNKNOWN");
		}
	}

	/// <summary>
	/// Loads one slope-driven layer (Cliff/Grit/Slush) from the material set: the diffuse texture plus
	/// its tiling, alpha sharpness and slope threshold. The shipped texture is <c>&lt;stem&gt;_0.dds</c>.
	/// </summary>
	private static SlopeLayer? LoadSlopeLayer(IGameDataSource source, string setText, string prefix)
	{
		string? psd = Leaf(setText, prefix + "DiffuseTexture");
		float tiling = FloatLeaf(setText, prefix + "Tiling");
		float sharpness = FloatLeaf(setText, prefix + "AlphaSharpness");
		float slope = FloatLeaf(setText, prefix + "Slope");
		if (string.IsNullOrWhiteSpace(psd) || tiling <= 0f)
		{
			return null;
		}
		string stem = psd[..^Path.GetExtension(psd).Length].Replace('\\', '/');
		string dds = stem + "_0.dds";
		if (!source.TryFind(dds, out _))
		{
			Console.WriteLine($"NOT FOUND  {prefix} layer texture {dds}");
			return null;
		}
		byte[] bytes = source.Read(dds);
		DdsImage? image = DdsTexture.Decode(bytes, out _) ?? GpuTextureDecode.Decode(bytes, out _);
		if (image == null)
		{
			Console.WriteLine($"NOT FOUND  {prefix} layer texture {dds} (undecodable)");
			return null;
		}
		Console.WriteLine($"{prefix,-6} layer {dds}  {image.Width}x{image.Height}  tiling {tiling:0.##}  sharpness {sharpness:0.##}  slope {slope:0.##}");
		double ar = 0, ag = 0, ab = 0, aa = 0;
		for (int i = 0; i < image.Rgba.Length; i += 4)
		{
			ar += image.Rgba[i];
			ag += image.Rgba[i + 1];
			ab += image.Rgba[i + 2];
			aa += image.Rgba[i + 3];
		}
		int n = image.Rgba.Length / 4;
		// The alpha is the layer's own coverage multiplier and the first term of BlendSplat
		// (functions_terrain.fxh:369 / :450), so it decides how much of the map's coverage survives.
		Console.WriteLine($"{prefix,-6} layer mean ({ar / n / 255.0:0.###}, {ag / n / 255.0:0.###}, {ab / n / 255.0:0.###})  alpha mean {aa / n / 255.0:0.###}");
		return new SlopeLayer(image.Rgba, image.Width, tiling, sharpness, slope);
	}
}
