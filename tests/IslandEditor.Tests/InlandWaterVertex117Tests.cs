using System.Buffers.Binary;
using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Sequence;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The shipped 48-byte inland-water vertex (item 3b's data layer). The layout, packing and per-game
/// tangent are the trunk's byte-verified generator
/// (<c>&lt;anno-editor-trunk&gt;/src/island/anno1800/inland_mesh/mod.rs</c> <c>InlandVertex::bytes</c>
/// and <c>anno117/river_strip_117.rs</c>), checked there against the captured vertex buffers of frames
/// 12088/25932/21767 (294 vertices, 11 rivers, 5 islands).
/// </summary>
public sealed class InlandWaterVertex117Tests
{
	private static WaterKnot Knot(float x, float y, float z, float width, float speed = 4f) =>
		new(new Vector3(x, y, z), null, null, width, new Vector3(speed));

	[Fact]
	public void TheVertexIsTheShippedFortyEightByteRecord()
	{
		Assert.Equal(48, InlandWaterVertex117.Size);
		InlandWaterVertex117 vertex = new(
			new Vector3(1f, 2f, 3f), new Vector3(0f, 1f, 0f), new Vector3(1f, 0f, 0f),
			new Vector3(0f, 0f, -1f), new Vector2(7f, 4f), new Vector3(0.5f, 0.5f, 0.5f), 3);
		byte[] bytes = vertex.Bytes();
		Assert.Equal(48, bytes.Length);
		// position f32x3 at 0, directions z,y,x at 12/16/20, uv at 24, flow at 32, flags u16 at 44.
		Assert.Equal(1f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(0)));
		Assert.Equal(2f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(4)));
		Assert.Equal(3f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(8)));
		// normal (0,1,0) packed z,y,x -> [128, 255, 128, 0]; tangent (1,0,0) -> [128, 128, 255, 0];
		// bitangent (0,0,-1) -> [0, 128, 128, 0].
		Assert.Equal(new byte[] { 128, 255, 128, 0 }, bytes[12..16]);
		Assert.Equal(new byte[] { 128, 128, 255, 0 }, bytes[16..20]);
		Assert.Equal(new byte[] { 0, 128, 128, 0 }, bytes[20..24]);
		Assert.Equal(7f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(24)));
		Assert.Equal(4f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(28)));
		Assert.Equal(0.5f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(32)));
		Assert.Equal(3, BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(44)));
		// The last two bytes are padding.
		Assert.Equal(0, bytes[46]);
		Assert.Equal(0, bytes[47]);
	}

	[Fact]
	public void TheDirectionPackingIsRoundToNearest()
	{
		Assert.Equal(128, InlandWaterVertex117.Unorm8(0f));
		Assert.Equal(255, InlandWaterVertex117.Unorm8(1f));
		Assert.Equal(0, InlandWaterVertex117.Unorm8(-1f));
		// 0.5 -> (0.75 * 255 + 0.5) = 191.75 -> 191
		Assert.Equal(191, InlandWaterVertex117.Unorm8(0.5f));
	}

	[Fact]
	public void FlagsAndUvFollowTheCapturedOrder()
	{
		// A straight +x river with widths 10 and three points spaced 3 and 4 units apart.
		IReadOnlyList<InlandWaterVertex117> strip = InlandWaterStrip117.Build(
			[Knot(0f, 5f, 0f, 10f), Knot(3f, 5f, 0f, 10f), Knot(7f, 5f, 0f, 10f)], GameId.Anno1800);
		Assert.Equal(6, strip.Count);
		Assert.Equal(
			new ushort[]
			{
				InlandWaterVertex117.Start, InlandWaterVertex117.Start | InlandWaterVertex117.RightShore,
				0, InlandWaterVertex117.RightShore,
				InlandWaterVertex117.End, InlandWaterVertex117.End | InlandWaterVertex117.RightShore,
			},
			strip.Select(vertex => vertex.Flags));
		// u = cumulative 3D distance, v = 0 / width.
		Assert.Equal(new Vector2(0f, 0f), strip[0].Uv);
		Assert.Equal(new Vector2(0f, 10f), strip[1].Uv);
		Assert.Equal(new Vector2(3f, 0f), strip[2].Uv);
		Assert.Equal(new Vector2(3f, 10f), strip[3].Uv);
		Assert.Equal(new Vector2(7f, 0f), strip[4].Uv);
		Assert.Equal(new Vector2(7f, 10f), strip[5].Uv);
		// Left first, right second: B = (-a.z, 0, a.x) of the backward direction (-1, 0) = (0, 0, -1),
		// so the left shore is z = -5 and the right +5.
		Assert.Equal(new Vector3(0f, 5f, -5f), strip[0].Position);
		Assert.Equal(new Vector3(0f, 5f, 5f), strip[1].Position);
		Assert.Equal(-1f, strip[0].Bitangent.Z, 5);
		// N = normalize(T x B) = (1,0,0) x (0,0,-1) = (0, 1, 0).
		Assert.Equal(1f, strip[0].Normal.Y, 5);
	}

	[Fact]
	public void TheTangentIsTheGamesOwnRule()
	{
		// 1 WS in, 10 WS out, flat: 1800's 3D bisector is (1,1)/sqrt 2, 117's central chord (1,10)/sqrt 101.
		WaterKnot[] knots = [Knot(0f, 5f, 0f, 10f), Knot(1f, 5f, 0f, 10f), Knot(1f, 5f, 10f, 10f)];
		IReadOnlyList<InlandWaterVertex117> bisector = InlandWaterStrip117.Build(knots, GameId.Anno1800);
		IReadOnlyList<InlandWaterVertex117> chord = InlandWaterStrip117.Build(knots, GameId.Anno117);
		float inv2 = 1f / MathF.Sqrt(2f);
		float inv101 = 1f / MathF.Sqrt(101f);
		Assert.Equal(inv2, bisector[2].Tangent.X, 5);
		Assert.Equal(inv2, bisector[2].Tangent.Z, 5);
		Assert.Equal(inv101, chord[2].Tangent.X, 5);
		Assert.Equal(10f * inv101, chord[2].Tangent.Z, 5);
		// The byte form differs where the vectors differ.
		Assert.NotEqual(bisector[2].Bytes()[16..20], chord[2].Bytes()[16..20]);
		// On a straight run both rules agree.
		WaterKnot[] straight = [Knot(0f, 5f, 0f, 10f), Knot(5f, 5f, 0f, 10f), Knot(10f, 5f, 0f, 10f)];
		Assert.Equal(InlandWaterStrip117.Build(straight, GameId.Anno1800)[2].Bytes()[16..20],
			InlandWaterStrip117.Build(straight, GameId.Anno117)[2].Bytes()[16..20]);
	}

	[Fact]
	public void FewerThanTwoPointsGiveNoVertices()
	{
		Assert.Empty(InlandWaterStrip117.Build([], GameId.Anno117));
		Assert.Empty(InlandWaterStrip117.Build([Knot(0f, 5f, 0f, 10f)], GameId.Anno117));
	}

	/// <summary>
	/// Interior shores are exactly the stored width apart: the engine normalises the quarter-turned bisector
	/// (FUN_141e3fff0). Measured on the captured prologue rivers (frame 26268): 300/300 vertices within 0.0001 m once
	/// normalised; unnormalised, a 90-degree bend put them up to 2x the width apart.
	/// </summary>
	[Fact]
	public void InteriorShoresAreTheStoredWidthApart()
	{
		IReadOnlyList<InlandWaterVertex117> strip = InlandWaterStrip117.Build(
			[Knot(0f, 0f, 0f, 4f), Knot(10f, 0f, 0f, 4f), Knot(10f, 0f, 10f, 4f)], GameId.Anno1800);
		Assert.Equal(6, strip.Count);
		Assert.Equal(4f, Vector3.Distance(strip[2].Position, strip[3].Position), 3);
		Assert.Equal(4f, Vector3.Distance(strip[0].Position, strip[1].Position), 3);
	}
}
