using System.Buffers.Binary;
using System.Numerics;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 117's shipped <c>cbInlandWater</c>, byte for byte as
/// <c>data/shaders/include/constants_inland_water.fxh:11-38</c> declares it — the constant block the
/// shipped <c>vsRiver</c>/<c>vsLake</c>/<c>psRiver</c>/<c>psLake</c> read. This is the data layer for
/// the shipped-DXBC binding (item 3b): the block is filled from the object's own River/Lake node
/// (the fields <c>FUN_143642a80</c> serialises, documented in
/// <c>&lt;anno-editor-trunk&gt;/docs/anno117/WATER.md</c> §5) and the per-draw cluster-flow values.
///
/// <para>
/// <c>cIWHeightOffset</c> is <b>0</b> here: the 117 capture analysis found 0 in all 16 inland blocks,
/// and 117's surface height is the stored path y. The block is 0x94 bytes as declared; the CBV range
/// is padded to <see cref="Size"/> = 0xA0 (a constant buffer range must be a multiple of 16).
/// </para>
///
/// <para>
/// Fields whose document source is NOT FOUND are left zero and named in <see cref="UnrecoveredFields"/>
/// rather than invented: the wave sizes/speeds, the shader flags, the wetness-mask dimensions, the
/// lava/physical-wave weights, and the ash-river block (a different cbuffer). The <c>cIW*</c> members
/// the object carries (flags, wave intensity, depth, the three colours, scatter, view depth,
/// absorption, foam) are written from the spline.
/// </para>
/// </summary>
public sealed class InlandWaterConstants117
{
	/// <summary>The CBV range: the declaration ends at 0x94, padded to the 16-byte constant-buffer multiple.</summary>
	public const int Size = 0xA0;

	// Offsets as declared (constants_inland_water.fxh:13-37). A struct of float2/float4/uint/float3
	// packs with 4-byte alignment in HLSL, which is what these are.
	public const int ClusterFlowOriginWs = 0x00;
	public const int ClusterFlowRecSizeWs = 0x08;
	public const int ClusterFlowTextureSize = 0x10;
	public const int Flags = 0x20;
	public const int ShaderFlags = 0x24;
	public const int HeightOffset = 0x28;
	public const int WaveSize = 0x2c;
	public const int WaveSpeed = 0x30;
	public const int WaveIntensity = 0x34;
	public const int ShallowDepth = 0x38;
	public const int AbsorptionShallow = 0x3c;
	public const int ColorDeep = 0x40;
	public const int ScatterStrength = 0x4c;
	public const int ColorShallow = 0x50;
	public const int ViewDepth = 0x5c;
	public const int ScatterColor = 0x60;
	public const int AbsorptionSmoothness = 0x6c;
	public const int MaxFoamDepth = 0x70;
	public const int WetnessMaskDims = 0x74;
	public const int LavaFlowOffset = 0x7c;
	public const int PhysicalWaveIntensity = 0x80;
	public const int LargeWaveWeight = 0x84;
	public const int MediumWaveWeight = 0x88;
	public const int SmallWaveWeight = 0x8c;
	public const int SmallWaveWindGustBoost = 0x90;

	/// <summary>The render flag value the 117 property serializer defaults an absent <c>RenderFlags</c> to.</summary>
	public const int DefaultRenderFlags = 3;

	private readonly byte[] _bytes = new byte[Size];

	/// <summary>The cluster-flow per-draw inputs, when the caller has the flow map for this draw.</summary>
	public InlandWaterConstants117 WithClusterFlow(Vector2 originWs, Vector2 reciprocalSizeWs, Vector4 textureSize)
	{
		WriteSingle(ClusterFlowOriginWs, originWs.X);
		WriteSingle(ClusterFlowOriginWs + 4, originWs.Y);
		WriteSingle(ClusterFlowRecSizeWs, reciprocalSizeWs.X);
		WriteSingle(ClusterFlowRecSizeWs + 4, reciprocalSizeWs.Y);
		WriteSingle(ClusterFlowTextureSize, textureSize.X);
		WriteSingle(ClusterFlowTextureSize + 4, textureSize.Y);
		WriteSingle(ClusterFlowTextureSize + 8, textureSize.Z);
		WriteSingle(ClusterFlowTextureSize + 12, textureSize.W);
		return this;
	}

	/// <summary>Fills the members the object's River/Lake node carries; the rest stay zero.</summary>
	public static InlandWaterConstants117 FromSpline(WaterSpline spline)
	{
		InlandWaterConstants117 constants = new();
		BinaryPrimitives.WriteUInt32LittleEndian(constants._bytes.AsSpan(Flags), (uint)(spline.RenderFlags ?? DefaultRenderFlags));
		// cIWHeightOffset = 0: confirmed for 117 (16/16 captured inland blocks).
		constants.WriteSingle(HeightOffset, 0f);
		constants.WriteOptional(WaveIntensity, spline.WaveIntensity);
		constants.WriteOptional(ShallowDepth, spline.ShallowDepth);
		constants.WriteOptional(AbsorptionShallow, spline.AbsorptionShallow);
		constants.WriteOptional(ColorDeep, spline.ColorDeep);
		constants.WriteOptional(ScatterStrength, spline.ScatterStrength);
		constants.WriteOptional(ColorShallow, spline.ColorShallow);
		constants.WriteOptional(ViewDepth, spline.ViewDepth);
		constants.WriteOptional(ScatterColor, spline.ScatterColor);
		constants.WriteOptional(AbsorptionSmoothness, spline.AbsorptionSmoothness);
		constants.WriteOptional(MaxFoamDepth, spline.MaxFoamDepth);
		return constants;
	}

	/// <summary>The block as the CBV uploads it.</summary>
	public byte[] Bytes() => (byte[])_bytes.Clone();

	/// <summary>
	/// The members whose document/engine source is NOT FOUND, so this builder leaves them zero:
	/// <c>cIWShaderFlags</c>, <c>cIWWaveSize</c>, <c>cIWWaveSpeed</c>, <c>cIWWetnessMaskDims</c>,
	/// <c>cIWLavaFlowOffset</c> and the physical/large/medium/small wave weights. Each is named rather
	/// than guessed; the caller reports this list.
	/// </summary>
	public static IReadOnlyList<string> UnrecoveredFields { get; } =
	[
		"cIWShaderFlags", "cIWWaveSize", "cIWWaveSpeed", "cIWWetnessMaskDims", "cIWLavaFlowOffset",
		"cIWPhysicalWaveIntensity", "cIWLargeWaveWeight", "cIWMediumWaveWeight", "cIWSmallWaveWeight",
		"cIWSmallWaveWindGustBoost",
	];

	private void WriteOptional(int offset, float? value)
	{
		WriteSingle(offset, value ?? 0f);
	}

	private void WriteOptional(int offset, Vector3? value)
	{
		if (value is not { } colour)
		{
			return;
		}
		WriteSingle(offset, colour.X);
		WriteSingle(offset + 4, colour.Y);
		WriteSingle(offset + 8, colour.Z);
	}

	private void WriteSingle(int offset, float value) =>
		BinaryPrimitives.WriteSingleLittleEndian(_bytes.AsSpan(offset), value);
}
