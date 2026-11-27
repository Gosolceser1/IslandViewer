using System.Buffers.Binary;
using System.Numerics;
using IslandEditor.Sequence;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The shipped 117 <c>cbInlandWater</c> block (item 3b's constant layer). The offsets are the
/// declaration in <c>data/shaders/include/constants_inland_water.fxh:11-38</c>; the values come from
/// the object's own River/Lake node, with <c>cIWHeightOffset = 0</c> confirmed by the capture analysis.
/// </summary>
public sealed class InlandWaterConstants117Tests
{
	private static WaterSpline River(
		Vector3? colorDeep = null, Vector3? colorShallow = null, Vector3? scatterColor = null,
		float? scatterStrength = null, float? waveIntensity = null, float? viewDepth = null,
		float? maxFoamDepth = null, float? shallowDepth = null, float? absorptionShallow = null,
		float? absorptionSmoothness = null, int? renderFlags = null)
	{
		WaterKnot[] knots = [new WaterKnot(new Vector3(0f, 5f, 0f), null, null, 10f, new Vector3(4f))];
		return new WaterSpline(
			"1001607", "GameObject", "River", null, null, knots, 0,
			Turbidity: null, RenderFlags: renderFlags, RenderOrder: 1,
			ScatterColor: scatterColor, ColorDeep: colorDeep, ColorShallow: colorShallow,
			ScatterStrength: scatterStrength, WaveIntensity: waveIntensity, ViewDepth: viewDepth,
			MaxFoamDepth: maxFoamDepth, ShallowDepth: shallowDepth, AbsorptionSmoothness: absorptionSmoothness, AbsorptionShallow: absorptionShallow);
	}

	[Fact]
	public void TheBlockIsTheShippedSizeAndPacksEveryFieldAtItsDeclaredOffset()
	{
		Assert.Equal(0xA0, InlandWaterConstants117.Size);
		WaterSpline spline = River(
			colorDeep: new Vector3(0.21f, 0.25f, 0.29f),
			colorShallow: new Vector3(0.26f, 0.30f, 0.35f),
			scatterColor: new Vector3(0.42f, 0.58f, 0.78f),
			scatterStrength: 0.1f, waveIntensity: 0.7f, viewDepth: 10f, maxFoamDepth: 0.02f,
			shallowDepth: 0.2f, absorptionShallow: 0.3f, absorptionSmoothness: 2.8f,
			renderFlags: 5);
		byte[] bytes = InlandWaterConstants117.FromSpline(spline).Bytes();
		Assert.Equal(0xA0, bytes.Length);

		static float F(byte[] data, int offset) => BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(offset));
		Assert.Equal(5u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(InlandWaterConstants117.Flags)));
		// cIWHeightOffset is 0 by the confirmed capture rule.
		Assert.Equal(0f, F(bytes, InlandWaterConstants117.HeightOffset));
		Assert.Equal(0.7f, F(bytes, InlandWaterConstants117.WaveIntensity), 6);
		Assert.Equal(0.2f, F(bytes, InlandWaterConstants117.ShallowDepth), 6);
		Assert.Equal(0.3f, F(bytes, InlandWaterConstants117.AbsorptionShallow), 6);
		Assert.Equal(0.21f, F(bytes, InlandWaterConstants117.ColorDeep), 6);
		Assert.Equal(0.25f, F(bytes, InlandWaterConstants117.ColorDeep + 4), 6);
		Assert.Equal(0.29f, F(bytes, InlandWaterConstants117.ColorDeep + 8), 6);
		Assert.Equal(0.1f, F(bytes, InlandWaterConstants117.ScatterStrength), 6);
		Assert.Equal(0.26f, F(bytes, InlandWaterConstants117.ColorShallow), 6);
		Assert.Equal(10f, F(bytes, InlandWaterConstants117.ViewDepth), 6);
		Assert.Equal(0.42f, F(bytes, InlandWaterConstants117.ScatterColor), 6);
		Assert.Equal(2.8f, F(bytes, InlandWaterConstants117.AbsorptionSmoothness), 6);
		Assert.Equal(0.02f, F(bytes, InlandWaterConstants117.MaxFoamDepth), 6);

		// The unrecovered members stay zero (the caller reports them by name).
		Assert.Equal(0u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(InlandWaterConstants117.ShaderFlags)));
		Assert.Equal(0f, F(bytes, InlandWaterConstants117.WaveSize));
		Assert.Equal(0f, F(bytes, InlandWaterConstants117.WaveSpeed));
		Assert.All(InlandWaterConstants117.UnrecoveredFields, field => Assert.False(string.IsNullOrEmpty(field)));
	}

	[Fact]
	public void AnAbsentRenderFlagsFallsBackToTheSerialiserDefault()
	{
		byte[] bytes = InlandWaterConstants117.FromSpline(River()).Bytes();
		Assert.Equal(3u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(InlandWaterConstants117.Flags)));
		// No colours in the document: the colour members stay zero rather than being invented.
		Assert.Equal(0f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(InlandWaterConstants117.ColorDeep)));
	}

	[Fact]
	public void TheClusterFlowValuesLandAtTheirDeclaredOffsets()
	{
		byte[] bytes = InlandWaterConstants117.FromSpline(River())
			.WithClusterFlow(new Vector2(125f, 92f), new Vector2(0.0625f, 0.125f), new Vector4(17f, 43f, 1f / 17f, 1f / 43f))
			.Bytes();
		BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(InlandWaterConstants117.ClusterFlowOriginWs));
		Assert.Equal(125f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(InlandWaterConstants117.ClusterFlowOriginWs)));
		Assert.Equal(92f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(InlandWaterConstants117.ClusterFlowOriginWs + 4)));
		Assert.Equal(0.0625f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(InlandWaterConstants117.ClusterFlowRecSizeWs)));
		Assert.Equal(17f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(InlandWaterConstants117.ClusterFlowTextureSize)));
		Assert.Equal(43f, BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(InlandWaterConstants117.ClusterFlowTextureSize + 4)));
	}
}
