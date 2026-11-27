using System.Numerics;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// Anno 1800 <c>FUN_141f02fa0</c>: the hash is the shipped <c>TeaRand</c> (<c>functions.fxh</c>) on the record's
/// truncated (x, z), four rounds, returning v1; the rest of the rule follows from it
/// (docs/anno1800/scene/GENERATED-PROP-PLACEMENT-2026-11-27.md).
/// </summary>
public sealed class GeneratedPropPlacementTests
{
	/// <summary>The shipped shader function, transcribed line by line, run for <paramref name="rounds"/> rounds.</summary>
	private static uint TeaRand(uint v0, uint v1, int rounds)
	{
		const uint delta = 0x9e3779b9;
		uint[] k = [0xa341316c, 0xc8013ea4, 0xad90777d, 0x7e95761e];
		for (int i = 0; i < rounds; i++)
		{
			v0 += ((v1 << 4) + k[0]) ^ (v1 + delta) ^ ((v1 >> 5) + k[1]);
			v1 += ((v0 << 4) + k[2]) ^ (v0 + delta) ^ ((v0 >> 5) + k[3]);
		}
		return v1;
	}

	[Theory]
	[InlineData(0f, 0f)]
	[InlineData(12.7f, 301.2f)]
	[InlineData(511.9f, 3.1f)]
	[InlineData(-4.5f, 77f)]
	public void HashIsFourRoundTeaRandOfTruncatedXz(float x, float z)
	{
		uint expected = TeaRand((uint)(int)x, (uint)(int)z, 4);
		Assert.Equal(expected, GeneratedPropPlacement.Hash(new Vector3(x, 5f, z)));
	}

	[Fact]
	public void PickScaleYawAndPaletteFollowTheHash()
	{
		Vector3 position = new(40.25f, 3f, 90.75f);
		uint hash = GeneratedPropPlacement.Hash(position);
		GeneratedPropPlacement.Candidate grass = new(GroundTypeIndex: 2, Probability: 100, MinScale: 1f, MaxScale: 2f, AdaptTerrainHeight: true, Vegetate: false, BoundRadius: 0.5f);
		GeneratedPropPlacement.Instance? placed = GeneratedPropPlacement.Place(new(0, position, 0), hash, 2, [grass], (_, _) => false);

		Assert.NotNull(placed);
		float t = (hash % 0xffff) / 65535f;
		Assert.Equal(new Vector3(1f, 1f + t, 1f), placed!.Value.Scale);
		Assert.Equal(-MathF.Sin(t * MathF.PI), placed.Value.Rotation.Y, 6);
		Assert.Equal(hash & 0xf, placed.Value.PaletteIndex);
		Assert.Equal(0x23u, placed.Value.Flags);
	}

	[Fact]
	public void NoneGroundTypeAndBlockedFootprintAreDropped()
	{
		Vector3 position = new(10.5f, 1f, 10.5f);
		uint hash = GeneratedPropPlacement.Hash(position);
		GeneratedPropPlacement.Candidate any = new(0, 100, 1f, 1f, false, false, 1f);
		Assert.Null(GeneratedPropPlacement.Place(new(0, position, 0), hash, GeneratedPropPlacement.SkippedGroundType, [any], (_, _) => false));
		Assert.Null(GeneratedPropPlacement.Place(new(0, position, 0), hash, 3, [any], (_, _) => true));
		// A vegetate record (Type 1) only takes Vegetate props.
		Assert.Null(GeneratedPropPlacement.Place(new(1, position, 0), hash, 3, [any], (_, _) => false));
	}
}
