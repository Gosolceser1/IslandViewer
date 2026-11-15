using System.Numerics;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>Values from docs/anno1800/engine/ANNO1800-CBPERFRAME-FILL.md sections 8b and 8d.</summary>
public class SunPathTests
{
	private static readonly Vector3 Moderate01 = new(-0.328436f, -0.629321f, 0.704333f);

	[Fact]
	public void Mid_day_is_the_authored_vector()
	{
		(Vector3 capped, Vector3 uncapped) = SunPath.Evaluate(Moderate01, 0.5f, isDay: true);
		Vector3 authored = Vector3.Normalize(Moderate01);

		Assert.Equal(authored.Y, capped.Y, 4);
		Assert.Equal(authored.X, capped.X, 4);
		Assert.Equal(authored.Z, uncapped.Z, 4);
	}

	[Fact]
	public void Moderate_session_matches_the_documented_height_and_azimuth()
	{
		float progress = SunPath.DayProgress(0.484375f)!.Value;
		Assert.Equal(0.46875f, progress, 5);

		(_, Vector3 uncapped) = SunPath.Evaluate(Moderate01, progress, isDay: true);
		Assert.Equal(-0.626181f, uncapped.Y, 3);

		float shift = (MathF.Atan2(uncapped.Z, uncapped.X) - MathF.Atan2(Moderate01.Z, Moderate01.X)) * 180f / MathF.PI;
		Assert.Equal(8.82f, shift, 1);
	}

	[Fact]
	public void Capped_direction_keeps_the_sun_above_the_limit_near_the_horizon()
	{
		(Vector3 capped, Vector3 uncapped) = SunPath.Evaluate(Moderate01, 0.02f, isDay: true);

		Assert.Equal(MathF.Cos(MathF.PI / 2f + MathF.PI / 8f), capped.Y, 4);
		Assert.True(uncapped.Y > capped.Y);
	}

	[Theory]
	[InlineData(0.2f)]
	[InlineData(0.8f)]
	public void Time_outside_the_day_has_no_day_progress(float time) => Assert.Null(SunPath.DayProgress(time));
}
