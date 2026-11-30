using System.Numerics;
using System.Runtime.InteropServices;

namespace IslandEditor.Viewer;

/// <summary>
/// One Anno 117 model instance, laid out as the shipped 48-byte <c>ModelInstanceData</c> block.
/// <para>
/// The struct is declared in <c>data/shaders/include/constants_model.fxh:38-46</c>
/// ("This struct must exactly match the same-named struct in ModelTypes.h"), and every field's bit
/// meaning is read from the shipped accessors in <c>functions_model.fxh</c>, each of which is annotated
/// "Packed by <c>CModelConfig::BuildInstanceData()</c>".
/// </para>
/// <para>
/// <b>This type is a layout, not a caller.</b> The engine's CPU builder is now located in the Anno 117
/// Binary Ninja database (<c>Anno117.exe</c>, entry <c>0x14e28fbe0</c>):
/// <c>sub_1424b45c0</c> (update trigger: skips <c>model[0x12] == 0xffffffff</c>, calls the builder,
/// rewrites the entry's <c>LastIndex</c> to -1 when <c>model+0x5c</c> bit 28 is set, and queues it),
/// <c>sub_1424b4630</c> (fills the 64-byte <c>ModelInstanceDataUpdate</c>: Translation @0, SplineData
/// @12, Data @16, LastIndex @28, Rotation @32/36, Scale @40/44), and <c>sub_1424b2ca0</c> (packs
/// <c>Data.x/y/z</c>; the three stores are at <c>0x1424b2f6e</c> / <c>0x1424b2f9d</c> /
/// <c>0x1424b2fa4</c>). The queue push is <c>sub_142620480</c> (64-byte stride, <c>&lt;&lt; 6</c>), the
/// buffer allocator is <c>sub_1426201d0</c> (creates <c>"ModelInstanceDataBuffer"</c>, sizes it
/// <c>(entries * 3) &lt;&lt; 4</c> = 48 B per entry), and <c>sub_1424b24c0</c> stores the returned index at
/// <c>model+0x90</c>. Those addresses are the loader evidence for this layout; drawing still needs the
/// model-config inputs that the builder reads from the model object.
/// </para>
/// <para>
/// Offsets: <c>Translation</c> float3 @0, <c>SplineData</c> uint @12, <c>Data</c> uint3 @16,
/// <c>LastIndex</c> uint @28, <c>Rotation</c> uint2 @32 (low = Rotation.x, high = Rotation.y),
/// <c>Scale</c> uint2 @40 (xy = <c>f16(x)|f16(y)</c>, z = <c>f16(z)</c>).
/// </para>
/// </summary>
internal readonly record struct ModelInstance117
{
	/// <summary>The parameterless constructor the <c>const Stride</c> field initializer requires (CS8983).</summary>
	public ModelInstance117()
	{
	}

	/// <summary><c>sizeof(ModelInstanceData)</c>: 12 + 4 + 12 + 4 + 8 + 8 = 48 B.</summary>
	public const int Stride = 48;

	/// <summary>World-space translation (float3 @0).</summary>
	public required Vector3 Translation { get; init; }

	/// <summary>
	/// <c>SplineData</c> @12. The shipped shader reads it only with spline rendering
	/// (<c>ENABLE_SPLINE_RENDERING</c>), whose semantics are not traced; a non-spline model stores 0.
	/// </summary>
	public uint SplineData { get; init; }

	/// <summary>
	/// Object colour (linear RGB) in <c>Data.x</c> bits 4..15: <c>GetObjectColor</c> reads
	/// <c>(Data.x &gt;&gt; 4) &amp; 0xfff</c> and applies <c>FastGammaToLinear</c> (x*x), so each stored
	/// nibble is <c>sqrt(linear) * 15</c> (<c>functions_model.fxh:21-43</c>).
	/// </summary>
	public required Vector4 Color { get; init; }

	/// <summary>
	/// Dye colour (linear RGB) in <c>Data.x</c> bits 16..27: <c>GetObjectDyeColor</c> reads
	/// <c>(Data.x &gt;&gt; 16) &amp; 0xfff</c> (<c>functions_model.fxh:48-53</c>). Zero when the model
	/// carries no dye.
	/// </summary>
	public Vector3 DyeColor { get; init; }

	/// <summary><c>Data.x</c> bit 28: <c>GetBrightnessBoost</c> returns 2.0 instead of 1.0 (<c>:59-63</c>).</summary>
	public bool BrightnessBoost { get; init; }

	/// <summary><c>Data.x</c> bit 0: <c>GetBurningDamage</c> (<c>:93-96</c>).</summary>
	public bool BurningDamage { get; init; }

	/// <summary><c>Data.x</c> bit 1: <c>GetDeformToTerrainHeight</c> (<c>:85-88</c>).</summary>
	public bool DeformToTerrainHeight { get; init; }

	/// <summary><c>Data.x</c> bit 2: <c>GetTestPropVisibility</c> (<c>:77-80</c>).</summary>
	public bool TestPropVisibility { get; init; }

	/// <summary><c>Data.x</c> bit 3: <c>GetStoreAnimationsInOS</c> (<c>:14-17</c>).</summary>
	public bool StoreAnimationsInOS { get; init; }

	/// <summary><c>Data.x</c> bit 29: <c>GetIsStatic</c> (<c>:69-72</c>).</summary>
	public bool IsStatic { get; init; } = true;

	/// <summary>
	/// <c>Data.y</c> bits 0..3: <c>GetDamage</c> = <c>(Data.y &amp; 0xf) / 15</c> (<c>:101-105</c>).
	/// The shader comment says the per-frame half is packed by <c>GetPerFrameData()</c>; this property
	/// covers the permanent block only.
	/// </summary>
	public float Damage { get; init; }

	/// <summary><c>Data.y</c> bits 4..6: <c>GetRandomValue</c> returns 0..7 (<c>:128-133</c>).</summary>
	public int RandomValue { get; init; }

	/// <summary><c>Data.y</c> bit 7: <c>GetNoTerrainAdapt</c> (<c>:137-142</c>).</summary>
	public bool NoTerrainAdapt { get; init; }

	/// <summary><c>Data.y</c> bits 8..15: <c>GetAtlasIndex</c> returns 0..255 (<c>:148-152</c>).</summary>
	public int AtlasIndex { get; init; }

	/// <summary>
	/// <c>Data.y</c> bit 16: <c>EffectsEnabled</c> returns 1.0 when set (<c>:157-162</c>); the setter
	/// <c>SetEffectsEnabledBit</c> is <c>:166-172</c>. The default for a static model is set, as the
	/// current viewer's block has it.
	/// </summary>
	public bool EffectsEnabled { get; init; } = true;

	/// <summary>
	/// The instance's world Y, 7.8 fixed point in <c>Data.y</c> bits 17..31:
	/// <c>GetObjectPosWS_Y</c> returns <c>(bits / 256) - 4</c>, clamped to [-4, 124)
	/// (<c>functions_model.fxh:177-184</c>).
	/// </summary>
	public required float ObjectY { get; init; }

	/// <summary><c>Data.z</c> bit 23: <c>GetLerpColor</c> (<c>:198-202</c>).</summary>
	public bool LerpColor { get; init; }

	/// <summary><c>Data.z</c> bits 19..22: <c>GetColorLerpFactor</c> = bits / 15 (<c>:207-211</c>).</summary>
	public float ColorLerpFactor { get; init; }

	/// <summary><c>Data.z</c> bits 24..31: <c>GetDamageImpactMask</c> (<c>:189-193</c>).</summary>
	public int DamageImpactMask { get; init; }

	/// <summary>
	/// <c>LastIndex</c> @28: index into <c>cLastModelOrientationBuffer</c>, or <c>-1</c> when the model
	/// did not change orientation this frame (<c>ComputeLastWorldMatrix</c>, <c>:237-252</c>).
	/// </summary>
	public uint LastIndex { get; init; } = uint.MaxValue;

	/// <summary>The rotation the shader expands with <c>UncompressQuaternion64</c> (<c>functions.fxh:2019-2061</c>).</summary>
	public required Quaternion Rotation { get; init; }

	/// <summary>The scale the shader expands with <c>UnpackScale</c> (<c>functions_model.fxh:218-221</c>).</summary>
	public required Vector3 Scale { get; init; }

	/// <summary>Packs the block into <paramref name="destination"/> (<see cref="Stride"/> bytes).</summary>
	public void Write(Span<byte> destination)
	{
		if (destination.Length < Stride)
		{
			throw new ArgumentException($"a 117 model instance block is {Stride} B", nameof(destination));
		}
		destination[..Stride].Clear();

		Vector3 translation = Translation;
		MemoryMarshal.Write(destination[0..12], in translation);
		uint splineData = SplineData;
		MemoryMarshal.Write(destination[12..16], in splineData);

		uint dataX = (uint)((BurningDamage ? 1 : 0) | (DeformToTerrainHeight ? 2 : 0)
			| (TestPropVisibility ? 4 : 0) | (StoreAnimationsInOS ? 8 : 0))
			| (PackColor12(new Vector3(Color.X, Color.Y, Color.Z)) << 4)
			| (PackColor12(DyeColor) << 16)
			| (BrightnessBoost ? 1u << 28 : 0u)
			| (IsStatic ? 1u << 29 : 0u);

		uint damage = (uint)Math.Clamp((int)MathF.Round(Math.Clamp(Damage, 0f, 1f) * 15f), 0, 15);
		uint yPosition = (uint)Math.Clamp((int)MathF.Round((ObjectY + 4f) * 256f), 0, 0x7fff);
		uint dataY = damage
			| ((uint)(Math.Clamp(RandomValue, 0, 7) & 0x7) << 4)
			| (NoTerrainAdapt ? 1u << 7 : 0u)
			| ((uint)(Math.Clamp(AtlasIndex, 0, 255) & 0xff) << 8)
			| (EffectsEnabled ? 1u << 16 : 0u)
			| (yPosition << 17);

		uint lerpFactor = (uint)Math.Clamp((int)MathF.Round(Math.Clamp(ColorLerpFactor, 0f, 1f) * 15f), 0, 15);
		uint dataZ = (lerpFactor << 19)
			| (LerpColor ? 1u << 23 : 0u)
			| ((uint)(Math.Clamp(DamageImpactMask, 0, 255) & 0xff) << 24);

		MemoryMarshal.Write(destination[16..20], in dataX);
		MemoryMarshal.Write(destination[20..24], in dataY);
		MemoryMarshal.Write(destination[24..28], in dataZ);
		uint lastIndex = LastIndex;
		MemoryMarshal.Write(destination[28..32], in lastIndex);

		(uint low, uint high) = PackQuaternion(Rotation);
		MemoryMarshal.Write(destination[32..36], in low);
		MemoryMarshal.Write(destination[36..40], in high);
		(uint scaleXy, uint scaleZ) = PackScale(Scale);
		MemoryMarshal.Write(destination[40..44], in scaleXy);
		MemoryMarshal.Write(destination[44..48], in scaleZ);
	}

	/// <summary>
	/// The inverse of <c>UncompressQuaternion64</c> (<c>data/shaders/include/functions.fxh:2019-2061</c>):
	/// the largest component's index in bits 0..1, its sign in bit 2, and the other three as 20-bit values
	/// around the bias 524287 with scale <c>sqrt(0.5) / 524287</c>.
	/// </summary>
	internal static (uint Low, uint High) PackQuaternion(Quaternion rotation)
	{
		Quaternion q = rotation;
		float length = MathF.Sqrt((q.X * q.X) + (q.Y * q.Y) + (q.Z * q.Z) + (q.W * q.W));
		if (!(length > 1e-12f))
		{
			q = Quaternion.Identity;
			length = 1f;
		}
		q = new Quaternion(q.X / length, q.Y / length, q.Z / length, q.W / length);
		// Components in x,y,z,w order; the three stored are the ones the largest is not.
		Span<float> components = stackalloc float[4] { q.X, q.Y, q.Z, q.W };
		int largest = 0;
		for (int i = 1; i < 4; i++)
		{
			if (MathF.Abs(components[i]) > MathF.Abs(components[largest]))
			{
				largest = i;
			}
		}
		const float bias = 524287f;
		const float scale = 0.7071067811865476f / 524287f;
		Span<uint> stored = stackalloc uint[3];
		stored.Clear();
		int slot = 0;
		for (int i = 0; i < 4; i++)
		{
			if (i != largest)
			{
				stored[slot++] = (uint)Math.Clamp((int)MathF.Round((components[i] / scale) + bias), 0, 0x000fffff);
			}
		}
		// UncompressQuaternion64: storedBits.x = high >> 12, storedBits.y = ((low >> 24) & 0xff) |
		// ((high << 8) & 0xfff00), storedBits.z = (low >> 4) & 0xfffff; the three are the components in
		// x,y,z,w order without the largest (its switch case maps .yzw/.xzw/.xyw/.xyz in that order).
		uint low = (uint)largest;
		low |= components[largest] < 0f ? 1u << 2 : 0u;
		low |= stored[2] << 4;
		low |= (stored[1] & 0x000000ff) << 24;
		uint high = (stored[0] & 0x000fffff) << 12;
		high |= (stored[1] >> 8) & 0x00000fff;
		return (low, high);
	}

	/// <summary>
	/// The inverse of <c>UnpackScale</c> (<c>functions_model.fxh:218-221</c>): Scale.x carries
	/// <c>f16(x)</c> in its high half and <c>f16(y)</c> in its low half, Scale.y carries <c>f16(z)</c>.
	/// </summary>
	internal static (uint Xy, uint Z) PackScale(Vector3 scale)
	{
		ushort x = BitConverter.HalfToUInt16Bits((Half)scale.X);
		ushort y = BitConverter.HalfToUInt16Bits((Half)scale.Y);
		ushort z = BitConverter.HalfToUInt16Bits((Half)scale.Z);
		return (((uint)x << 16) | y, z);
	}

	/// <summary>
	/// The 12-bit object colour: <c>UnpackColor12Bit</c> (r bits 8..11, g 4..7, b 0..3) then
	/// <c>FastGammaToLinear</c> x*x, so each stored nibble is <c>sqrt(linear) * 15</c>.
	/// </summary>
	internal static uint PackColor12(Vector3 linear)
	{
		static uint Nibble(float value)
		{
			float root = MathF.Sqrt(Math.Clamp(value, 0f, 1f));
			return (uint)Math.Clamp((int)MathF.Round(root * 15f), 0, 15);
		}
		return (Nibble(linear.X) << 8) | (Nibble(linear.Y) << 4) | Nibble(linear.Z);
	}
}
