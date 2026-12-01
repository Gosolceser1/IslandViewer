using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 ocean patch quadtree, decoded from Anno1800.exe (BN view_3 / Ghidra ghproj_anim):
/// <list type="bullet">
/// <item>root (<c>sub_141ec4e80</c> 0x141ec4f58..0x141ec502a): minPatch = P[0]*P[1] (P = watermgr+0x4680, defaults
/// <c>sub_141d157b0</c>: 4096 * 1/256 = 16 m); size = nextPow2(trunc(far / minPatch)) * minPatch; origin = eye.xz -
/// fmod(eye.xz, minPatch) - size/2; far = camera view +0x13C.</item>
/// <item>subdivision (<c>sub_141ec7a50</c>): error = <c>sub_141ec71b0</c> * screenW * screenH; a patch splits into four
/// half-size children while error &gt; CEngineSettings+0x100 and size &gt; minPatch.</item>
/// <item>error (<c>sub_141ec71b0</c>): k = (size/128)^2 * proj.m00 * proj.m11 (view +0x210 / +0x224, the projection
/// <c>sub_141c79ff0</c> stores); error = 0.25 * max over the 16 samples (u,v) of .rdata 0x145206bc0 of
/// k / ((x + size*u - eye.x)^2 + (z + size*v - eye.z)^2 + eye.y^2).</item>
/// <item>threshold CEngineSettings+0x100: ctor <c>0x141c34cd0</c> writes 32.0, the Water applier <c>0x14f8dc270</c>
/// overwrites it with 16.0 (0xf13148ff ^ 0xb0b148ff) on every tier.</item>
/// <item>leaf level: 0, then x4 per step while error &lt;= threshold, clamped to levels-2 (levels = watermgr+0x1fc =
/// log2(cells), <c>sub_141ec29b0</c> 0x141ec2c46..0x141ec2c60). Leaf draw scale = size / (cells &gt;&gt; level)
/// (<c>sub_141d1aa10</c>).</item>
/// </list>
/// NOT reproduced: the per-patch cull <c>sub_141ec6e50</c> (9 points against the island height grid + view box
/// <c>sub_141fb4b90</c>) - every leaf is drawn - and the 4 neighbour fields / seam draws.
/// screenW * screenH: TLS+0x1560 -&gt; +0x28 -&gt; +0x118 * +0x11C, taken as the render target size (INFERRED).
/// </summary>
public sealed partial class Dx12Viewer
{
	private const float OceanMinPatch = 4096f * (1f / 256f);   // ocean params P[0] * P[1], .rdata 0x14550f780
	private const float OceanSplitThreshold = 16f;             // CEngineSettings+0x100 after 0x14f8dc270
	// Upload capacity of per-patch cbOceanFFTPerCall blocks per frame (viewer buffer size, not an engine cap):
	// leaves past it are counted and printed, never silently dropped.
	private const int OceanPatchCapacity = 4096;

	// .rdata 0x145206bc0: 16 (u, v) sample points read by sub_141ec71b0 (0x141ec71c5 .. 0x141ec71d0 end 0x145206c4c).
	private static readonly float[] OceanErrorSamples = Decode(
		"0000000000000000000000000000803f0000803f000000000000803f0000803f0000003ffa7eaa3e0000803e83c02a3f0000403ff853e33d" +
		"0000003ef853e33e0000203f022b473f0000c03ef853633e0000603f04560e3f0000803d8195633f0000103f508d173d0000a03ea470bd3e" +
		"0000503f5839343f0000403e508d173e");

	private readonly record struct OceanLeafPatch(float X, float Z, float Size, int Level);

	private readonly List<OceanLeafPatch> _oceanPatches = new();
	private int _oceanLevels;
	private (int Start, int Count)[] _oceanLevelRanges = [];
	private int _oceanPatchesSkipped;

	private static float[] Decode(string hex)
	{
		byte[] bytes = Convert.FromHexString(hex);
		float[] values = new float[bytes.Length / 4];
		for (int i = 0; i < values.Length; i++)
		{
			values[i] = BitConverter.ToSingle(bytes, i * 4);
		}
		return values;
	}

	/// <summary>Builds this frame's leaf list; returns the root (origin, size).</summary>
	private (float X, float Z, float Size) BuildOceanPatches(Vector3 eye, float sea, Matrix4x4 projection)
	{
		_oceanPatches.Clear();
		uint count = Math.Max(1u, (uint)(int)(_camera.FarPlane / OceanMinPatch));
		float size = BitOperations.RoundUpToPowerOf2(count) * OceanMinPatch;
		float x = eye.X - (eye.X % OceanMinPatch) - (size * 0.5f);
		float z = eye.Z - (eye.Z % OceanMinPatch) - (size * 0.5f);
		// Engine plane y = 0; the viewer's sea sits at `sea`, so the eye height is taken relative to it.
		float height = eye.Y - sea;
		float screen = (float)_width * _height;
		Subdivide(x, z, size);
		return (x, z, size);

		void Subdivide(float px, float pz, float s)
		{
			float error = Error(px, pz, s) * screen;
			if (error > OceanSplitThreshold && s > OceanMinPatch)
			{
				float h = s * 0.5f;
				Subdivide(px, pz, h);
				Subdivide(px + h, pz, h);
				Subdivide(px, pz + h, h);
				Subdivide(px + h, pz + h, h);
				return;
			}
			int level = 0;
			while (level < _oceanLevels - 1 && !(error > OceanSplitThreshold))
			{
				level++;
				error *= 4f;
			}
			level = Math.Min(level, _oceanLevels - 2);
			_oceanPatches.Add(new OceanLeafPatch(px, pz, s, Math.Max(0, level)));
		}

		float Error(float px, float pz, float s)
		{
			float r = s * 0.0078125f;
			float k = r * r * projection.M11 * projection.M22;
			float best = 0f;
			for (int i = 0; i < OceanErrorSamples.Length; i += 2)
			{
				float dx = px + (s * OceanErrorSamples[i]) - eye.X;
				float dz = pz + (s * OceanErrorSamples[i + 1]) - eye.Z;
				float d = (dx * dx) + (dz * dz) + (height * height);
				best = MathF.Max(k / d, best);
			}
			return best * 0.25f;
		}
	}
}
