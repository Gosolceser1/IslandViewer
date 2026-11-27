using System.Numerics;
using IslandEditor.Core.Games;

namespace IslandEditor.Viewer;

/// <summary>
/// A small scanline rasterizer used when DX12 cannot be created. It consumes the same decoded
/// mesh, tint atlas, water plane, view-projection matrix and background colour as the GPU path, so
/// the visual test sees the same content either way.
/// </summary>
public static class SoftwareRasterizer
{
	/// <summary>
	/// What the fallback clears to. This is the viewer's own render-target clear — the black the DX12
	/// path uses (<c>Dx12Viewer.ClearColor</c>) — not a game colour: no shipped file states the
	/// engine's clear value and the GPU frame is covered by the sky pass, so a sky-blue background
	/// here would be an invented colour. <see cref="Render"/> prints that as a <c>RenderOmission</c>
	/// once per process.
	/// </summary>
	public static readonly (byte R, byte G, byte B) Background = (0, 0, 0);

	private static bool _backgroundReported;

	public sealed record Stats(int Width, int Height, int NonBackground, double Fraction);

	private struct ClipVertex
	{
		public Vector4 Position;
		public Vector3 Color;
		public Vector2 Uv;
	}

	public static byte[] Render(TerrainMesh mesh, TintAtlas? tint, Matrix4x4 viewProjection, int width, int height, out Stats stats)
	{
		if (!_backgroundReported)
		{
			_backgroundReported = true;
			Console.WriteLine("RenderOmission  software rasterizer background: the engine's render-target clear colour is not recovered; the fallback clears to the viewer's own clear (0,0,0), the value the DX12 path uses (Dx12Viewer.ClearColor), instead of an invented sky colour");
		}
		byte[] pixels = new byte[width * height * 4];
		float[] depth = new float[width * height];
		Array.Fill(depth, float.PositiveInfinity);
		for (int i = 0; i < width * height; i++)
		{
			pixels[i * 4 + 0] = Background.R;
			pixels[i * 4 + 1] = Background.G;
			pixels[i * 4 + 2] = Background.B;
			pixels[i * 4 + 3] = 255;
		}

		Vector4[] clip = new Vector4[mesh.Vertices.Length];
		for (int i = 0; i < mesh.Vertices.Length; i++)
		{
			clip[i] = Vector4.Transform(new Vector4(mesh.Vertices[i].Position, 1f), viewProjection);
		}

		List<ClipVertex> polygon = new(8);
		List<ClipVertex> scratch = new(8);
		float halfWidth = width * 0.5f;
		float halfHeight = height * 0.5f;

		for (int triangle = 0; triangle + 2 < mesh.Indices.Length; triangle += 3)
		{
			int a = (int)mesh.Indices[triangle];
			int b = (int)mesh.Indices[triangle + 1];
			int c = (int)mesh.Indices[triangle + 2];
			DrawTriangle(
				new ClipVertex { Position = clip[a], Color = mesh.Vertices[a].Color, Uv = mesh.Vertices[a].TintUV },
				new ClipVertex { Position = clip[b], Color = mesh.Vertices[b].Color, Uv = mesh.Vertices[b].TintUV },
				new ClipVertex { Position = clip[c], Color = mesh.Vertices[c].Color, Uv = mesh.Vertices[c].TintUV },
				tint, polygon, scratch, pixels, depth, width, height, halfWidth, halfHeight);
		}


		int nonBackground = 0;
		for (int i = 0; i < width * height; i++)
		{
			if (pixels[i * 4] != Background.R || pixels[i * 4 + 1] != Background.G || pixels[i * 4 + 2] != Background.B)
			{
				nonBackground++;
			}
		}
		stats = new Stats(width, height, nonBackground, (double)nonBackground / (width * height));
		return pixels;
	}

	private static void DrawTriangle(
		ClipVertex a, ClipVertex b, ClipVertex c,
		TintAtlas? tint,
		List<ClipVertex> polygon, List<ClipVertex> scratch,
		byte[] pixels, float[] depth, int width, int height,
		float halfWidth, float halfHeight)
	{
		polygon.Clear();
		polygon.Add(a);
		polygon.Add(b);
		polygon.Add(c);

		ClipAgainstW(polygon, scratch);
		if (polygon.Count < 3)
		{
			return;
		}
		ClipAgainstZ(polygon, scratch);
		if (polygon.Count < 3)
		{
			return;
		}

		Vector3[] screen = new Vector3[polygon.Count];
		Vector3[] colors = new Vector3[polygon.Count];
		Vector2[] uvs = new Vector2[polygon.Count];
		for (int i = 0; i < polygon.Count; i++)
		{
			Vector4 p = polygon[i].Position;
			float invW = 1f / p.W;
			screen[i] = new Vector3(
				(p.X * invW * halfWidth) + halfWidth,
				(-p.Y * invW * halfHeight) + halfHeight,
				p.Z * invW);
			colors[i] = polygon[i].Color;
			uvs[i] = polygon[i].Uv;
		}

		for (int i = 1; i + 1 < screen.Length; i++)
		{
			Rasterize(screen[0], screen[i], screen[i + 1], colors[0], colors[i], colors[i + 1], uvs[0], uvs[i], uvs[i + 1], tint, pixels, depth, width, height);
		}
	}

	private static void Rasterize(
		Vector3 v0, Vector3 v1, Vector3 v2,
		Vector3 c0, Vector3 c1, Vector3 c2,
		Vector2 uv0, Vector2 uv1, Vector2 uv2,
		TintAtlas? tint,
		byte[] pixels, float[] depth, int width, int height)
	{
		double area = Edge(v0, v1, v2);
		if (Math.Abs(area) < 1e-9)
		{
			return;
		}
		if (area < 0)
		{
			(v1, v2) = (v2, v1);
			(c1, c2) = (c2, c1);
			(uv1, uv2) = (uv2, uv1);
			area = -area;
		}

		int minX = Math.Max(0, (int)MathF.Floor(MathF.Min(v0.X, MathF.Min(v1.X, v2.X))));
		int maxX = Math.Min(width - 1, (int)MathF.Ceiling(MathF.Max(v0.X, MathF.Max(v1.X, v2.X))));
		int minY = Math.Max(0, (int)MathF.Floor(MathF.Min(v0.Y, MathF.Min(v1.Y, v2.Y))));
		int maxY = Math.Min(height - 1, (int)MathF.Ceiling(MathF.Max(v0.Y, MathF.Max(v1.Y, v2.Y))));
		if (minX > maxX || minY > maxY)
		{
			return;
		}

		for (int y = minY; y <= maxY; y++)
		{
			double py = y + 0.5;
			for (int x = minX; x <= maxX; x++)
			{
				double px = x + 0.5;
				double w0 = ((v1.X - px) * (v2.Y - py) - (v1.Y - py) * (v2.X - px)) / area;
				if (w0 < 0)
				{
					continue;
				}
				double w1 = ((v2.X - px) * (v0.Y - py) - (v2.Y - py) * (v0.X - px)) / area;
				if (w1 < 0)
				{
					continue;
				}
				double w2 = 1.0 - w0 - w1;
				if (w2 < 0)
				{
					continue;
				}
				float z = (float)(w0 * v0.Z + w1 * v1.Z + w2 * v2.Z);
				if (!(z >= 0f) || z > 1f)
				{
					continue;
				}
				int index = y * width + x;
				if (z >= depth[index])
				{
					continue;
				}
				depth[index] = z;
				float r = (float)(w0 * c0.X + w1 * c1.X + w2 * c2.X);
				float g = (float)(w0 * c0.Y + w1 * c1.Y + w2 * c2.Y);
				float b = (float)(w0 * c0.Z + w1 * c1.Z + w2 * c2.Z);
				if (tint != null)
				{
					float u = (float)(w0 * uv0.X + w1 * uv1.X + w2 * uv2.X);
					float v = (float)(w0 * uv0.Y + w1 * uv1.Y + w2 * uv2.Y);
					// Same signed-chroma decode as psTerrain (docs/anno1800/ANNO1800-10-TERRAIN-MATERIALS-BAKE-TINT.md); the tint page
					// is a scalar gain encoded in Cr/Cb/Y, not an RGB colour. The atlas's coverage
					// channel decides whether a page covers this texel at all: where none does the
					// multiplier is the exact identity 1, not the 8-bit neutral (128/255 = 1.0087).
					Vector3 stored = tint.Sample(u, v, out bool covered);
					if (covered)
					{
						float signedR = 2f * stored.X - 1f;
						float signedB = 2f * stored.Z - 1f;
						float cr = signedR * MathF.Abs(signedR);
						float cb = signedB * MathF.Abs(signedB);
						float luma = stored.Y;
						float gain = 2f * MathF.Max(MathF.Max(luma + 0.701f * cb, luma - 0.172f * cr - 0.357f * cb), MathF.Max(luma + 0.886f * cr, 0f));
						r *= gain;
						g *= gain;
						b *= gain;
					}
				}
				pixels[index * 4 + 0] = ToByte(r);
				pixels[index * 4 + 1] = ToByte(g);
				pixels[index * 4 + 2] = ToByte(b);
				pixels[index * 4 + 3] = 255;
			}
		}
	}

	private static double Edge(Vector3 a, Vector3 b, Vector3 c)
	{
		return ((double)b.X - a.X) * ((double)c.Y - a.Y) - ((double)b.Y - a.Y) * ((double)c.X - a.X);
	}

	private static byte ToByte(float value)
	{
		// LinearToGamma, the shipped post tail (include/functions.fxh:107-109, gamma 2.2; the same
		// posteffect_aa_bloom.fx:465 tail the GPU frame runs), so the software image matches it.
		float gamma = MathF.Pow(Math.Clamp(value, 0f, 1f), 1f / 2.2f);
		return (byte)Math.Clamp((int)(gamma * 255f + 0.5f), 0, 255);
	}

	private static void ClipAgainstW(List<ClipVertex> input, List<ClipVertex> scratch)
	{
		Clip(input, scratch, static p => p.W - 1e-4f);
	}

	private static void ClipAgainstZ(List<ClipVertex> input, List<ClipVertex> scratch)
	{
		Clip(input, scratch, static p => p.Z);
	}

	private static void Clip(List<ClipVertex> input, List<ClipVertex> scratch, Func<Vector4, float> plane)
	{
		scratch.Clear();
		for (int i = 0; i < input.Count; i++)
		{
			ClipVertex a = input[i];
			ClipVertex b = input[(i + 1) % input.Count];
			float da = plane(a.Position);
			float db = plane(b.Position);
			bool inA = da >= 0f;
			bool inB = db >= 0f;
			if (inA)
			{
				scratch.Add(a);
			}
			if (inA != inB)
			{
				float t = da / (da - db);
				scratch.Add(new ClipVertex
				{
					Position = Vector4.Lerp(a.Position, b.Position, t),
					Color = Vector3.Lerp(a.Color, b.Color, t),
					Uv = Vector2.Lerp(a.Uv, b.Uv, t),
				});
			}
		}
		input.Clear();
		input.AddRange(scratch);
	}
}
