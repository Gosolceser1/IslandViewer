using System.Buffers.Binary;
using System.Numerics;
using Vortice.DXGI;
using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// One shipped <c>VSInputInlandWater</c> vertex — the 48-byte record the 117 and 1800 river draws
/// submit, as the trunk's byte-verified generator holds it
/// (<c>&lt;anno-editor-trunk&gt;/src/island/anno1800/inland_mesh/mod.rs</c>
/// <c>InlandVertex::bytes</c>, checked against the captured vertex buffers of frames 12088, 25932 and
/// 21767: 294 vertices / 11 rivers / 5 islands, all bytes).
///
/// <para>
/// Layout: <c>position f32x3</c> @0, <c>normal z,y,x</c> UNORM8 + 0 @12, <c>tangent</c> @16,
/// <c>bitangent</c> @20, <c>uv f32x2</c> @24, <c>flow f32x3</c> @32, <c>flags u16</c> @44, pad @46.
/// The three directions are packed <c>z, y, x, 0</c> with
/// <c>unorm8(v) = floor((v · 0.5 + 0.5) · 255 + 0.5)</c> (round to nearest, the captured rule; the
/// shader un-biases with <c>UnBias</c> + <c>GetColor</c> and swizzles <c>BGRAToRGBA</c>).
/// </para>
///
/// <para>
/// This type is the data layer for the shipped-DXBC binding (item 3b): the viewer's own
/// <see cref="RiverVertex"/> (32 B position/colour/turbidity/fade) is what the viewer's ported shaders
/// draw today; a pipeline that binds the shipped <c>vsRiver</c>/<c>psRiver</c> needs these 48-byte
/// vertices instead.
/// </para>
/// </summary>
public readonly record struct InlandWaterVertex117(
	Vector3 Position,
	Vector3 Normal,
	Vector3 Tangent,
	Vector3 Bitangent,
	Vector2 Uv,
	Vector3 Flow,
	ushort Flags)
{
	/// <summary>
	/// The PSO input layout the shipped <c>vsRiver</c> declares, extracted from its DXIL <c>ISG1</c>
	/// chunk (<c>DxilShader.ReadInputs</c>, pinned by <c>DxilShaderTests</c>): register 0 is
	/// <c>SV_Position</c> f32x3, registers 1-3 are the normal/tangent/bitangent as
	/// <c>R8G8B8A8_UNORM</c>, register 4 is the uv f32x2, register 5 the flow f32x3 and register 6 the
	/// flags (<c>R32_UInt</c>), stride 48. The offsets follow from the registers; the total equals
	/// <see cref="Size"/>.
	/// </summary>
	public static IReadOnlyList<(string Semantic, int SemanticIndex, Format Format, int Offset)> InputLayout { get; } =
	[
		("SV_Position", 0, Format.R32G32B32_Float, 0),
		("TEXCOORD", 0, Format.R8G8B8A8_UNorm, 12),
		("TEXCOORD", 1, Format.R8G8B8A8_UNorm, 16),
		("TEXCOORD", 2, Format.R8G8B8A8_UNorm, 20),
		("TEXCOORD", 3, Format.R32G32_Float, 24),
		("TEXCOORD", 4, Format.R32G32B32_Float, 32),
		("TEXCOORD", 5, Format.R32_UInt, 44),
	];

	/// <summary>The shipped vertex stride.</summary>
	public const int Size = 48;

	/// <summary><c>InlandWaterVertexFlag</c>: this vertex is on the right shore.</summary>
	public const ushort RightShore = 1;

	/// <summary><c>InlandWaterVertexFlag</c>: this vertex belongs to the path's first point.</summary>
	public const ushort Start = 2;

	/// <summary><c>InlandWaterVertexFlag</c>: this vertex belongs to the path's last point.</summary>
	public const ushort End = 4;

	/// <summary>FUN_141e3fff0's quantisation of one direction component (round to nearest).</summary>
	public static byte Unorm8(float value) => (byte)(((int)(((value * 0.5f) + 0.5f) * 255f + 0.5f)) & 0xFF);

	/// <summary>A direction as the vertex stores it: z, y, x, 0.</summary>
	public static void PackDirection(Vector3 value, Span<byte> destination)
	{
		destination[0] = Unorm8(value.Z);
		destination[1] = Unorm8(value.Y);
		destination[2] = Unorm8(value.X);
		destination[3] = 0;
	}

	/// <summary>The 48 bytes the vertex buffer holds.</summary>
	public byte[] Bytes()
	{
		byte[] bytes = new byte[Size];
		BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(0), Position.X);
		BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(4), Position.Y);
		BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(8), Position.Z);
		PackDirection(Normal, bytes.AsSpan(12));
		PackDirection(Tangent, bytes.AsSpan(16));
		PackDirection(Bitangent, bytes.AsSpan(20));
		BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(24), Uv.X);
		BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(28), Uv.Y);
		BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(32), Flow.X);
		BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(36), Flow.Y);
		BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(40), Flow.Z);
		BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(44), Flags);
		return bytes;
	}
}

/// <summary>
/// Builds the shipped inland-water strip: two <see cref="InlandWaterVertex117"/> per stored path point,
/// in point order, as the game's <c>FUN_141e3fff0</c> generator does (trunk
/// <c>anno1800/inland_mesh/mod.rs</c> <c>river_strip</c>, byte-exact on the captures).
///
/// <para>
/// The rules, all confirmed by the captured vertex buffers:
/// <list type="bullet">
/// <item><b>Offset</b>: the horizontal bitangent <c>B</c> from the ground bisector of the two unit XZ
/// directions (one segment at the ends); the first vertex is the left shore
/// <c>p + (w/2)·B</c>, the second the right shore <c>p − (w/2)·B</c> with
/// <see cref="InlandWaterVertex117.RightShore"/>. <c>B</c> is the negation of the viewer's left-hand
/// perpendicular (<c>perp = (−t.z, t.x)</c>) of the same bisector.</item>
/// <item><b>Tangent T</b> is per game: Anno 1800 the normalised bisector of the unit <b>3D</b> segment
/// directions, Anno 117 the normalised <b>central chord</b> <c>p[k+1] − p[k−1]</c> (single segment at
/// the ends). That is what makes 117's normal/tangent 134/134 bytes byte-exact.</item>
/// <item><b>Normal</b> = <c>normalize(T × B)</c>.</item>
/// <item><b>uv</b>: <c>u</c> = cumulative <b>3D</b> distance, <c>v</c> = 0 (left) / <c>w</c> (right).</item>
/// <item><b>Flow</b> = the point's <c>u0</c> triple unchanged.</item>
/// <item><b>Flags</b>: bit 1 right shore, bit 2 first point, bit 4 last point.</item>
/// </list>
/// </para>
/// </summary>
public static class InlandWaterStrip117
{
	/// <summary>The strip of one river; fewer than two points give no vertices, as in the game.</summary>
	public static IReadOnlyList<InlandWaterVertex117> Build(IReadOnlyList<WaterKnot> knots, GameId game)
	{
		List<InlandWaterVertex117> vertices = new(knots.Count * 2);
		if (knots.Count < 2)
		{
			return vertices;
		}
		int missingWidth = 0;
		foreach (WaterKnot knot in knots)
		{
			if (knot.Width is null)
			{
				missingWidth++;
			}
		}
		if (missingWidth > 0)
		{
			// Width is a shipped field on every 117 river knot; 0 is the neutral offset, not content, so
			// the substitution is reported instead of silently squashing the ribbon (ANNO1800-25 §1.2).
			Log.Omission("RO-WATER", "water.inland.117.width", $"{missingWidth} of {knots.Count} 117 river knot(s) have no Width; their strip offset is 0");
		}
		float u = 0f;
		for (int k = 0; k < knots.Count; k++)
		{
			Vector3 p = knots[k].Position;
			float width = knots[k].Width ?? 0f;
			Vector3 flow = knots[k].FlowSpeed ?? Vector3.Zero;
			Vector3 bitangent;
			Vector3 tangent;
			ushort flags;
			if (k == 0)
			{
				bitangent = GroundBitangent(knots[0].Position, knots[1].Position);
				tangent = Tangent(knots, 0, game);
				flags = InlandWaterVertex117.Start;
			}
			else if (k == knots.Count - 1)
			{
				bitangent = GroundBitangent(knots[k - 1].Position, p);
				tangent = Tangent(knots, k, game);
				u += Vector3.Distance(knots[k - 1].Position, p);
				flags = InlandWaterVertex117.End;
			}
			else
			{
				bitangent = GroundBitangent(knots[k - 1].Position, p, knots[k + 1].Position);
				tangent = Tangent(knots, k, game);
				u += Vector3.Distance(knots[k - 1].Position, p);
				flags = 0;
			}
			Vector3 normal = Unit(Vector3.Cross(tangent, bitangent));
			Vector3 left = p + bitangent * (width * 0.5f);
			Vector3 right = p - bitangent * (width * 0.5f);
			vertices.Add(new InlandWaterVertex117(left, normal, tangent, bitangent, new Vector2(u, 0f), flow, flags));
			vertices.Add(new InlandWaterVertex117(right, normal, tangent, bitangent, new Vector2(u, width), flow, (ushort)(flags | InlandWaterVertex117.RightShore)));
		}
		return vertices;
	}

	/// <summary>
	/// The engine's ground bitangent at a path end, pointing from the right shore to the left: the
	/// backward unit XZ direction (point → previous for the last point, point → next for the first;
	/// the caller passes the two points in that order) rotated a quarter turn:
	/// <c>FUN_141e3fff0</c> computes <c>a = normalize(p0 − p1)</c> and <c>B = (−a.z, 0, a.x)</c>.
	/// </summary>
	public static Vector3 GroundBitangent(Vector3 previous, Vector3 point)
	{
		Vector2 back = Ground(previous - point);
		return Direction(new Vector2(-back.Y, back.X));
	}

	/// <summary>
	/// The interior form (<c>FUN_141e3fff0</c>): <c>a1 = normalize(p[k−1] − p[k])</c> and
	/// <c>a2 = normalize(p[k] − p[k+1])</c> (both backward), and the quarter turn of their sum
	/// (<c>s17 = a2z + a1z</c>, <c>s14 = −a2x − a1x</c>, <c>B = normalize(−s17, −s14)</c> in x/z).
	/// </summary>
	public static Vector3 GroundBitangent(Vector3 previous, Vector3 point, Vector3 next)
	{
		Vector2 a1 = Ground(previous - point);
		Vector2 a2 = Ground(point - next);
		Vector2 sum = a1 + a2;
		// The engine normalises the quarter-turned sum (FUN_141e3fff0 interior branch). Leaving it unnormalised made the
		// interior shores up to 2x the stored width apart: the captured prologue rivers (frame 26268) put them exactly
		// `width` apart (e.g. 3.0276 = v), the viewer 5.98 (2026-11-26 vertex diff, 300 vertices).
		Vector2 quarter = new(-sum.Y, sum.X);
		return Direction(quarter.LengthSquared() > 0f ? Vector2.Normalize(quarter) : Vector2.Zero);
	}

	/// <summary>
	/// The shipped tangent T at point <paramref name="k"/>: the per-game rule (see the type remarks).
	/// </summary>
	public static Vector3 Tangent(IReadOnlyList<WaterKnot> knots, int k, GameId game)
	{
		if (game == GameId.Anno117)
		{
			Vector3 chord = k > 0 && k < knots.Count - 1
				? knots[k + 1].Position - knots[k - 1].Position
				: k > 0
					? knots[k].Position - knots[k - 1].Position
					: knots[k + 1].Position - knots[k].Position;
			return Unit(chord);
		}
		Vector3 sum = Vector3.Zero;
		if (k > 0)
		{
			sum += Unit(knots[k].Position - knots[k - 1].Position);
		}
		if (k < knots.Count - 1)
		{
			sum += Unit(knots[k + 1].Position - knots[k].Position);
		}
		return Unit(sum);
	}

	private static Vector2 Ground(Vector3 delta)
	{
		Vector2 flat = new(delta.X, delta.Z);
		return flat.LengthSquared() > 0f ? Vector2.Normalize(flat) : Vector2.Zero;
	}

	private static Vector3 Direction(Vector2 flat) => new(flat.X, 0f, flat.Y);

	private static Vector3 Unit(Vector3 value)
	{
		float length = value.Length();
		return length > 0f ? value / length : Vector3.Zero;
	}
}
