using System.Globalization;
using System.Numerics;
using Vortice.Direct3D12;

namespace IslandEditor.Viewer;

/// <summary>
/// Object Info, terrain click: the baked albedo the terrain draw actually samples at the point, read back from the GPU
/// (the live bake array <c>cBakedDiffTexArray</c>, slice = the node's <c>cTrnBakedTexArrayIndex</c>, mip 0) and decoded
/// exactly as <c>psTerrain</c> does (terrain.fxh:1058-1078): BC1 texel -> (BAKE_POW2: chroma pow2 unwrap) -> .yxz ->
/// YCCtoRGB (coefficients parsed from the shipped functions.fxh) -> max 0 -> GammaToLinear.
/// <para>Every value carries its source: [GPU] read back now, [GAME FILE] parsed from shipped data, [VIEWER] a viewer
/// rule (the texel under the point: node rect -> slice uv, INFERRED - the draw's TexCoord comes from the chunk vertex).</para>
/// </summary>
public sealed partial class Dx12Viewer
{
	private void AppendTerrainBakeTexel(List<InfoEntry> entries, Vector3 point)
	{
		entries.Add(InfoEntry.Section("BAKED ALBEDO AT THE POINT (what the terrain draw samples)"));
		if (_liveBakeArrays?[0] is not { } array || _liveBakeVisible.Count == 0)
		{
			entries.Add(new InfoEntry(InfoLineKind.Error, "bake array", "no live terrain bake exists in this run, so the drawn albedo cannot be read", "gpu"));
			return;
		}
		(TerrainNodeSelection.Node node, int slot) = (default, -1);
		foreach ((TerrainNodeSelection.Node candidate, int candidateSlot) in _liveBakeVisible)
		{
			bool inside = point.X >= candidate.X && point.X < candidate.X + candidate.Size && point.Z >= candidate.Z && point.Z < candidate.Z + candidate.Size;
			if (inside && (slot < 0 || candidate.Size < node.Size))
			{
				(node, slot) = (candidate, candidateSlot);
			}
		}
		if (slot < 0)
		{
			entries.Add(new InfoEntry(InfoLineKind.Warn, "baked node", "no baked node drawn this frame covers the point", "gpu"));
			return;
		}
		ResourceDescription description = array.Description;
		int width = (int)description.Width, height = (int)description.Height, mips = description.MipLevels;
		float u = (point.X - node.X) / node.Size, v = (point.Z - node.Z) / node.Size;
		int tx = Math.Clamp((int)(u * width), 0, width - 1), ty = Math.Clamp((int)(v * height), 0, height - 1);
		entries.Add(InfoEntry.Field("baked node", F($"level {node.Level}, {node.X:0.##}, {node.Z:0.##} size {node.Size:0.##} m -> slice {slot} of {description.DepthOrArraySize} ({description.Format}) [VIEWER: node selection + slot pool]")));
		entries.Add(InfoEntry.Field("texel", F($"({tx}, {ty}) of {width}x{height} [VIEWER, INFERRED: uv = (point - node origin) / node size; the draw's TexCoord comes from the chunk vertex]")));

		byte[] bytes;
		uint pitch;
		try
		{
			// The click runs between frames; the readback reuses frame allocator 0, so the GPU is made idle first.
			WaitForFenceValue(_gpuFence.Signal(_queue));
			bytes = ReadBackSubresource(array, (uint)(slot * mips), ResourceStates.AllShaderResource, out pitch);
		}
		catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidOperationException)
		{
			entries.Add(new InfoEntry(InfoLineKind.Error, "readback", $"the GPU readback of slice {slot} failed: {exception.Message}", "gpu"));
			return;
		}
		if (description.Format is not (Vortice.DXGI.Format.BC1_UNorm or Vortice.DXGI.Format.BC1_UNorm_SRgb))
		{
			entries.Add(new InfoEntry(InfoLineKind.Warn, "decode", $"the bake array is {description.Format}; this inspector decodes BC1 only", "gpu"));
			return;
		}
		int blockOffset = (int)((ty / 4) * pitch) + ((tx / 4) * 8);
		Vector3 raw = DecodeBc1Texel(bytes.AsSpan(blockOffset, 8), tx % 4, ty % 4);
		entries.Add(new InfoEntry(InfoLineKind.Ok, "stored (BC1)", F($"{raw.X:0.###}, {raw.Y:0.###}, {raw.Z:0.###} [GPU: read back now]"), "gpu"));

		// BAKE_YCC_COMPRESSED / BAKE_POW2 are #defined in the shipped include/functions_terrain.fxh itself (lines 8-9),
		// not passed as variant defines, so they are read from that header (and from the variant's define list).
		string? header = _textureReader?.Invoke("data/shaders/include/functions_terrain.fxh") is { } headerBytes ? System.Text.Encoding.UTF8.GetString(headerBytes) : null;
		bool HeaderDefines(string name) => header != null && System.Text.RegularExpressions.Regex.IsMatch(header, @"^\s*#define\s+" + name + @"\b", System.Text.RegularExpressions.RegexOptions.Multiline);
		bool ycc = _terrainDrawDefines.Contains("BAKE_YCC_COMPRESSED") || HeaderDefines("BAKE_YCC_COMPRESSED");
		bool pow2 = _terrainDrawDefines.Contains("BAKE_POW2") || HeaderDefines("BAKE_POW2");
		entries.Add(InfoEntry.Field("decode", $"BAKE_YCC_COMPRESSED {(ycc ? "on" : "off")}, BAKE_POW2 {(pow2 ? "on" : "off")} [GAME FILE: {(header != null ? "data/shaders/include/functions_terrain.fxh" : "functions_terrain.fxh NOT READ - variant defines only")} + {Path.GetFileName(_terrainDrawVariantPath ?? "(no variant)")}]"));
		Vector3 rgb = raw;
		if (ycc)
		{
			Vector3 c = raw;
			if (pow2)
			{
				float Unwrap(float value)
				{
					float s = (value * 2f) - 1f;
					return ((s * s * MathF.Sign(s)) * 0.5f) + 0.5f;
				}
				c = new Vector3(Unwrap(c.X), c.Y, Unwrap(c.Z));
			}
			Vector3 yxz = new(c.Y, c.X, c.Z);
			TintColorSettings k = _tintColor;
			float cb = yxz.Y - k.ChromaOffset, cr = yxz.Z - k.ChromaOffset;
			rgb = new Vector3(
				yxz.X + (k.CrFromCr * cr),
				yxz.X + (k.CbFromCb * cb) + (k.CrFromCrG * cr),
				yxz.X + (k.CbFromCbB * cb));
			rgb = Vector3.Max(rgb, Vector3.Zero);
			string coefficients = ReferenceEquals(k, TintColorSettings.Identity) ? "[VIEWER: identity - functions.fxh YCCtoRGB not parsed]" : "[GAME FILE: functions.fxh YCCtoRGB]";
			entries.Add(InfoEntry.Field("YCC -> RGB (gamma)", F($"{rgb.X:0.###}, {rgb.Y:0.###}, {rgb.Z:0.###} {coefficients} [DERIVED baked texel read back from the GPU, decoded by the functions.fxh YCC rule]")));
		}
		float gamma = _tintColor.Gamma;
		Vector3 linear = new(MathF.Pow(rgb.X, gamma), MathF.Pow(rgb.Y, gamma), MathF.Pow(rgb.Z, gamma));
		float luminance = (0.2126f * linear.X) + (0.7152f * linear.Y) + (0.0722f * linear.Z);
		entries.Add(new InfoEntry(InfoLineKind.Ok, "albedo (linear)", F($"{linear.X:0.###}, {linear.Y:0.###}, {linear.Z:0.###}, luminance {luminance:0.###} - the terrain draw's albedo before tint, cliff, grit and lighting [GPU + GAME FILE gamma {gamma}]"), "decode"));
	}

	/// <summary>One texel of a BC1 block (the D3D BC1 format: two RGB565 endpoints, 2-bit indices; no alpha used here).</summary>
	private static Vector3 DecodeBc1Texel(ReadOnlySpan<byte> block, int x, int y)
	{
		ushort c0 = (ushort)(block[0] | (block[1] << 8)), c1 = (ushort)(block[2] | (block[3] << 8));
		Vector3 Rgb(ushort c) => new(((c >> 11) & 31) / 31f, ((c >> 5) & 63) / 63f, (c & 31) / 31f);
		Vector3 a = Rgb(c0), b = Rgb(c1);
		uint indices = (uint)(block[4] | (block[5] << 8) | (block[6] << 16) | (block[7] << 24));
		int index = (int)((indices >> (2 * ((y * 4) + x))) & 3);
		return index switch
		{
			0 => a,
			1 => b,
			2 => c0 > c1 ? ((2f * a) + b) / 3f : (a + b) / 2f,
			_ => c0 > c1 ? (a + (2f * b)) / 3f : Vector3.Zero,
		};
	}
}
