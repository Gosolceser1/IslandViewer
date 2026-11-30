using System.Numerics;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The Anno 117 <c>ModelInstanceData</c> packing (<see cref="ModelInstance117"/>), checked against the
/// shipped shader's own decoders: <c>UncompressQuaternion64</c>
/// (<c>data/shaders/include/functions.fxh:2019-2061</c>), <c>UnpackScale</c> (<c>functions_model.fxh:218</c>),
/// <c>UnpackColor12Bit</c> (<c>functions_model.fxh:21</c>) and the bit accessors around it. A packer that
/// only round-trips through itself would prove nothing, so the decode below is transcribed from the
/// shipped source, not from the C# packer.
/// </summary>
public sealed class ModelInstance117Tests
{
	/// <summary>The shipped decoder, verbatim in shape (functions.fxh:2019-2061).</summary>
	private static Quaternion UncompressQuaternion64(uint compressedLow, uint compressedHigh)
	{
		uint largestComponent = compressedLow & 0x03;
		const float bias = 524287.0f;
		float scale = MathF.Sqrt(0.5f) / 524287.0f;
		uint storedX = (compressedHigh >> 12) & 0x000fffff;
		uint storedY = ((compressedLow >> 24) & 0x000000ff) | ((compressedHigh << 8) & 0x000fff00);
		uint storedZ = (compressedLow >> 4) & 0x000fffff;
		uint negationBit = compressedLow & 0x04;
		float factor = negationBit != 0 ? -1.0f : 1.0f;
		Vector3 storedValues = (new Vector3(storedX, storedY, storedZ) - new Vector3(bias)) * scale;
		float reconstructed = factor * MathF.Sqrt(1.0f - Vector3.Dot(storedValues, storedValues));
		return largestComponent switch
		{
			0 => new Quaternion(reconstructed, storedValues.X, storedValues.Y, storedValues.Z),
			1 => new Quaternion(storedValues.X, reconstructed, storedValues.Y, storedValues.Z),
			2 => new Quaternion(storedValues.X, storedValues.Y, reconstructed, storedValues.Z),
			_ => new Quaternion(storedValues.X, storedValues.Y, storedValues.Z, reconstructed),
		};
	}

	private static ModelInstance117 Instance(Quaternion rotation, Vector3 scale, Vector4 color) => new()
	{
		Translation = new Vector3(1f, 2f, 3f),
		Rotation = rotation,
		Scale = scale,
		Color = color,
		NoTerrainAdapt = true,
		ObjectY = 2.5f,
		IsStatic = true,
	};

	[Fact]
	public void Stride_IsTheShipped48ByteStruct()
	{
		Assert.Equal(48, ModelInstance117.Stride);
	}

	[Fact]
	public void Write_PlacesTheFieldsAtTheShippedOffsets()
	{
		ModelInstance117 instance = Instance(Quaternion.Identity, new Vector3(1f, 2f, 0.5f), new Vector4(0f, 0f, 0f, 1f));
		byte[] block = new byte[ModelInstance117.Stride];
		instance.Write(block);

		ReadOnlySpan<byte> span = block;
		Assert.Equal(1f, BitConverter.ToSingle(span[0..4]));
		Assert.Equal(2f, BitConverter.ToSingle(span[4..8]));
		Assert.Equal(3f, BitConverter.ToSingle(span[8..12]));
		// SplineData @12 = 0, no spline.
		Assert.Equal(0u, BitConverter.ToUInt32(span[12..16]));
		uint dataX = BitConverter.ToUInt32(span[16..20]);
		uint dataY = BitConverter.ToUInt32(span[20..24]);
		// GetIsStatic: Data.x bit 29.
		Assert.Equal(1u, (dataX >> 29) & 1);
		// GetNoTerrainAdapt: Data.y bit 7.
		Assert.Equal(1u, (dataY >> 7) & 1);
		// EffectsEnabled: Data.y bit 16.
		Assert.Equal(1u, (dataY >> 16) & 1);
		// GetObjectPosWS_Y = bits/256 - 4, so 2.5 m stores (2.5+4)*256.
		Assert.Equal(2.5f, (dataY >> 17) / 256f - 4f);
		// LastIndex = -1 (ComputeLastWorldMatrix).
		Assert.Equal(uint.MaxValue, BitConverter.ToUInt32(span[28..32]));
	}

	[Theory]
	[InlineData(0f, 0f, 0f)]
	[InlineData(37f, 0f, 0f)]
	[InlineData(37f, 18f, -22f)]
	[InlineData(-91f, 44f, 11f)]
	public void Quaternion_RoundTripsThroughTheShippedDecoder(float yaw, float pitch, float roll)
	{
		Quaternion rotation = Quaternion.CreateFromYawPitchRoll(
			yaw * MathF.PI / 180f, pitch * MathF.PI / 180f, roll * MathF.PI / 180f);
		(uint low, uint high) = ModelInstance117.PackQuaternion(rotation);
		Quaternion decoded = UncompressQuaternion64(low, high);

		// q and -q are the same rotation: compare the absolute dot.
		float dot = MathF.Abs(Quaternion.Dot(Quaternion.Normalize(rotation), Quaternion.Normalize(decoded)));
		Assert.True(dot > 0.99999f, $"quaternion round-trip dot was {dot}");
	}

	[Fact]
	public void Quaternion_HandlesTheNegativeLargestComponent()
	{
		// The shipped decoder reconstructs the largest component with the negation bit; a rotation whose
		// largest component is negative must still decode to the same rotation.
		Quaternion rotation = Quaternion.Normalize(new Quaternion(0.1f, -0.9f, 0.2f, 0.3f));
		(uint low, uint high) = ModelInstance117.PackQuaternion(rotation);
		Quaternion decoded = UncompressQuaternion64(low, high);
		Assert.True(MathF.Abs(Quaternion.Dot(rotation, Quaternion.Normalize(decoded))) > 0.99999f);
	}

	[Fact]
	public void Scale_RoundTripsThroughUnpackScale()
	{
		(Vector3 scale, uint xy, uint z)[] cases =
		[
			(new Vector3(1f, 2f, 0.5f), 0, 0),
			(new Vector3(0.125f, 1.5f, 4f), 0, 0),
		];
		foreach ((Vector3 scale, uint unusedXy, uint unusedZ) in cases)
		{
			_ = unusedXy;
			_ = unusedZ;
			(uint xy, uint z) = ModelInstance117.PackScale(scale);
			// UnpackScale: x = f16(Scale.x >> 16), y = f16(Scale.x & 0xffff), z = f16(Scale.y).
			Assert.Equal(scale.X, (float)BitConverter.UInt16BitsToHalf((ushort)(xy >> 16)));
			Assert.Equal(scale.Y, (float)BitConverter.UInt16BitsToHalf((ushort)(xy & 0xffff)));
			Assert.Equal(scale.Z, (float)BitConverter.UInt16BitsToHalf((ushort)z));
		}
	}

	[Fact]
	public void Color_PacksSqrtOfLinearBecauseTheShaderSquaresIt()
	{
		uint color12 = ModelInstance117.PackColor12(new Vector3(0.25f, 0.5f, 1f));
		// UnpackColor12Bit: r bits 8..11, g 4..7, b 0..3, then FastGammaToLinear (x*x) on nibble/15.
		float r = ((color12 >> 8) & 0xf) / 15f;
		float g = ((color12 >> 4) & 0xf) / 15f;
		float b = (color12 & 0xf) / 15f;
		Assert.InRange(r * r, 0.25f - 0.07f, 0.25f + 0.07f);
		Assert.InRange(g * g, 0.5f - 0.07f, 0.5f + 0.07f);
		Assert.Equal(1f, b * b, 5);
		Assert.Equal(0u, ModelInstance117.PackColor12(Vector3.Zero));
	}

	[Fact]
	public void Write_PacksEveryDataXBitTheShippedAccessorsRead()
	{
		ModelInstance117 instance = new()
		{
			Translation = Vector3.Zero,
			Rotation = Quaternion.Identity,
			Scale = Vector3.One,
			Color = new Vector4(1f, 1f, 1f, 1f),
			DyeColor = new Vector3(0.25f, 0.5f, 1f),
			BrightnessBoost = true,
			BurningDamage = true,
			DeformToTerrainHeight = true,
			TestPropVisibility = true,
			StoreAnimationsInOS = true,
			IsStatic = false,
			ObjectY = 0f,
		};
		byte[] block = new byte[ModelInstance117.Stride];
		instance.Write(block);
		uint dataX = BitConverter.ToUInt32(block.AsSpan(16, 4));

		// functions_model.fxh: GetBurningDamage (bit 0), GetDeformToTerrainHeight (1),
		// GetTestPropVisibility (2), GetStoreAnimationsInOS (3), GetBrightnessBoost (28), GetIsStatic (29).
		Assert.Equal(1u, dataX & 1);
		Assert.Equal(1u, (dataX >> 1) & 1);
		Assert.Equal(1u, (dataX >> 2) & 1);
		Assert.Equal(1u, (dataX >> 3) & 1);
		Assert.Equal(1u, (dataX >> 28) & 1);
		Assert.Equal(0u, (dataX >> 29) & 1);

		// GetObjectColor: (Data.x >> 4) & 0xfff; white packs 0xfff.
		uint objectColor12 = (dataX >> 4) & 0xfff;
		Assert.Equal(0xfffu, objectColor12);
		// GetObjectDyeColor: (Data.x >> 16) & 0xfff. sqrt(0.25)*15=7.5->8, sqrt(0.5)*15=10.6->11, 15.
		uint dyeColor12 = (dataX >> 16) & 0xfff;
		Assert.Equal(8u, (dyeColor12 >> 8) & 0xf);
		Assert.Equal(11u, (dyeColor12 >> 4) & 0xf);
		Assert.Equal(15u, dyeColor12 & 0xf);
	}

	[Fact]
	public void Write_PacksEveryDataYAndDataZFieldTheShippedAccessorsRead()
	{
		ModelInstance117 instance = new()
		{
			Translation = Vector3.Zero,
			Rotation = Quaternion.Identity,
			Scale = Vector3.One,
			Color = Vector4.Zero,
			Damage = 1f,
			RandomValue = 5,
			NoTerrainAdapt = true,
			AtlasIndex = 0xAB,
			EffectsEnabled = false,
			ObjectY = 10f,
			LerpColor = true,
			ColorLerpFactor = 0.4f,
			DamageImpactMask = 0xC3,
		};
		byte[] block = new byte[ModelInstance117.Stride];
		instance.Write(block);
		uint dataY = BitConverter.ToUInt32(block.AsSpan(20, 4));
		uint dataZ = BitConverter.ToUInt32(block.AsSpan(24, 4));

		// GetDamage (bits 0..3), GetRandomValue (4..6), GetNoTerrainAdapt (7), GetAtlasIndex (8..15),
		// EffectsEnabled (16), GetObjectPosWS_Y (17..31).
		Assert.Equal(15u, dataY & 0xf);
		Assert.Equal(5u, (dataY >> 4) & 0x7);
		Assert.Equal(1u, (dataY >> 7) & 1);
		Assert.Equal(0xABu, (dataY >> 8) & 0xff);
		Assert.Equal(0u, (dataY >> 16) & 1);
		Assert.Equal(10f, (dataY >> 17) / 256f - 4f);

		// GetColorLerpFactor (19..22), GetLerpColor (23), GetDamageImpactMask (24..31).
		Assert.Equal(6u, (dataZ >> 19) & 0xf);
		Assert.Equal(1u, (dataZ >> 23) & 1);
		Assert.Equal(0xC3u, (dataZ >> 24) & 0xff);
	}

	[Fact]
	public void Write_DefaultsLeaveTheNeutralBlock()
	{
		ModelInstance117 instance = new()
		{
			Translation = Vector3.Zero,
			Rotation = Quaternion.Identity,
			Scale = Vector3.One,
			Color = Vector4.Zero,
			ObjectY = 0f,
		};
		byte[] block = new byte[ModelInstance117.Stride];
		instance.Write(block);

		Assert.Equal(0u, BitConverter.ToUInt32(block.AsSpan(12, 4)));       // SplineData
		Assert.Equal(1u << 29, BitConverter.ToUInt32(block.AsSpan(16, 4))); // only IsStatic
		// Data.y: effects enabled (bit 16) and ObjectY 0 -> (0+4)*256 = 1024 at bit 17.
		uint dataY = BitConverter.ToUInt32(block.AsSpan(20, 4));
		Assert.Equal(1u, (dataY >> 16) & 1);
		Assert.Equal(0f, (dataY >> 17) / 256f - 4f);
		Assert.Equal(0u, BitConverter.ToUInt32(block.AsSpan(24, 4)));       // Data.z
		Assert.Equal(uint.MaxValue, BitConverter.ToUInt32(block.AsSpan(28, 4)));
	}

	[Theory]
	[InlineData(-10f, 0f, -4f)]
	[InlineData(-4f, 0f, -4f)]
	[InlineData(124f, 0x7fffu, 123.996f)]
	public void ObjectY_ClampsToTheShipped_4_To_124_Range(float input, uint expectedBits, float expectedDecoded)
	{
		ModelInstance117 instance = new()
		{
			Translation = Vector3.Zero,
			Rotation = Quaternion.Identity,
			Scale = Vector3.One,
			Color = Vector4.Zero,
			ObjectY = input,
		};
		byte[] block = new byte[ModelInstance117.Stride];
		instance.Write(block);
		uint bits = (BitConverter.ToUInt32(block.AsSpan(20, 4)) >> 17) & 0x7fff;
		Assert.Equal(expectedBits, bits);
		Assert.Equal(expectedDecoded, bits / 256f - 4f, 3);
	}

	[Fact]
	public void Write_EncodeDescribesTheSameInstanceAsTheDecodedBlock()
	{
		ModelInstance117 instance = Instance(Quaternion.CreateFromYawPitchRoll(0.6f, -0.2f, 0.1f), new Vector3(1.25f, 0.75f, 2f), new Vector4(1f, 1f, 1f, 1f));
		byte[] block = new byte[ModelInstance117.Stride];
		instance.Write(block);
		ReadOnlySpan<byte> span = block;

		uint low = BitConverter.ToUInt32(span[32..36]);
		uint high = BitConverter.ToUInt32(span[36..40]);
		Assert.True(MathF.Abs(Quaternion.Dot(Quaternion.Normalize(instance.Rotation), Quaternion.Normalize(UncompressQuaternion64(low, high)))) > 0.99999f);

		uint scaleXy = BitConverter.ToUInt32(span[40..44]);
		uint scaleZ = BitConverter.ToUInt32(span[44..48]);
		Assert.Equal(1.25f, (float)BitConverter.UInt16BitsToHalf((ushort)(scaleXy >> 16)));
		Assert.Equal(0.75f, (float)BitConverter.UInt16BitsToHalf((ushort)(scaleXy & 0xffff)));
		Assert.Equal(2f, (float)BitConverter.UInt16BitsToHalf((ushort)scaleZ));
	}
}
