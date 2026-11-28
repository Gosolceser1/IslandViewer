using System;
using System.Collections.Generic;
using IslandEditor.Core.Common;
using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Terrain;

public static class TerrainVertexAttributeCodec
{

	public static void InitializeSurface(int[] raw)
	{
		EnsureLength(raw, 8);
		raw[4] = PackSignedText(128, byte.MaxValue);
		raw[5] = PackSignedText(128, HighByte(raw[5]));
		raw[6] = PackSignedText(128, 128);
		raw[7] = PackSignedText(0, HighByte(raw[7]));
	}

	public static TerrainVertexAttributes Decode(MeshVertex vertex)
	{
		ArgumentNullException.ThrowIfNull(vertex, nameof(vertex));
		return Decode(vertex.RawValues);
	}

	public static void EncodeTexCoord(MeshVertex vertex, float u, float v)
	{
		ArgumentNullException.ThrowIfNull(vertex, nameof(vertex));
		int[] rawValues = vertex.RawValues;
		EncodeTexCoord(rawValues, u, v);
		vertex.RawValues = rawValues;
	}

	public static void EncodeTexCoord(int[] rawValues, float u, float v)
	{
		ArgumentNullException.ThrowIfNull(rawValues, nameof(rawValues));
		EnsureLength(rawValues, 8);
		ushort bits = (ushort)Math.Clamp((int)MathF.Round(Math.Clamp(float.IsFinite(u) ? u : 0f, 0f, 1f) * 65535f), 0, 65535);
		ushort num = (ushort)Math.Clamp((int)MathF.Round(Math.Clamp(float.IsFinite(v) ? v : 0f, 0f, 1f) * 65535f), 0, 65535);
		rawValues[3] = ToSignedText(bits);
		rawValues[5] = PackSignedText(LowByte(rawValues[5]), (byte)(num & 0xFF));
		rawValues[7] = PackSignedText(LowByte(rawValues[7]), (byte)(num >> 8));
	}

	public static TerrainVertexAttributes Decode(IReadOnlyList<int> rawValues)
	{
		ArgumentNullException.ThrowIfNull(rawValues, nameof(rawValues));
		int signedTextValue = ReadRaw(rawValues, 3);
		int num = ReadRaw(rawValues, 4);
		int num2 = ReadRaw(rawValues, 5);
		int num3 = ReadRaw(rawValues, 6);
		int num4 = ReadRaw(rawValues, 7);
		bool flag = num != 0 || num2 != 0 || num3 != 0 || num4 != 0;
		byte value = LowByte(num);
		byte value2 = HighByte(num);
		byte value3 = LowByte(num2);
		byte b = HighByte(num2);
		byte value4 = LowByte(num3);
		byte value5 = HighByte(num3);
		byte value6 = LowByte(num4);
		byte b2 = HighByte(num4);
		Float3 normal = NormalizeOrDefault(new Float3(DecodeSignedByte(value3), DecodeSignedByte(value2), DecodeSignedByte(value)), new Float3(0f, 1f, 0f));
		Float3 tangent = NormalizeOrDefault(new Float3(DecodeSignedByte(value6), DecodeSignedByte(value5), DecodeSignedByte(value4)), new Float3(-1f, 0f, 0f));
		int num5 = b + (b2 << 8);
		Float2 texCoord = new Float2((float)(int)ToUInt16Bits(signedTextValue) / 65535f, (float)num5 / 65535f);
		return new TerrainVertexAttributes(texCoord, normal, tangent, flag && normal.Y < 0f, ToUInt16Bits(signedTextValue), num5);
	}

	public static void EncodeNormalAndTangentPreserveUv(MeshVertex vertex, Float3 normal, Float3 tangent)
	{
		ArgumentNullException.ThrowIfNull(vertex, nameof(vertex));
		int[] rawValues = vertex.RawValues;
		EncodeNormalAndTangentPreserveUv(rawValues, normal, tangent);
		vertex.RawValues = rawValues;
	}

	public static void EncodeNormalAndTangentPreserveUv(int[] rawValues, Float3 normal, Float3 tangent)
	{
		ArgumentNullException.ThrowIfNull(rawValues, nameof(rawValues));
		EnsureLength(rawValues, 8);
		TerrainVertexAttributes terrainVertexAttributes = Decode(rawValues);
		Float3 @float = NormalizeOrDefault(normal, new Float3(0f, 1f, 0f));
		@float = NormalizeOrDefault(new Float3(@float.X, MathF.Abs(@float.Y), @float.Z), new Float3(0f, 1f, 0f));
		Float3 value = ProjectOntoPlane(NormalizeOrDefault(tangent, terrainVertexAttributes.Tangent), @float);
		if (LengthSquared(value) < 1E-06f)
		{
			value = BuildFallbackTangent(terrainVertexAttributes.Tangent, @float);
		}
		value = NormalizeOrDefault(value, new Float3(-1f, 0f, 0f));
		byte low = EncodeSignedByte(@float.X);
		byte high = (terrainVertexAttributes.IsSkirtVertex ? EncodeSkirtNormalY(@float.Y) : EncodeSignedByte(@float.Y));
		byte low2 = EncodeSignedByte(@float.Z);
		byte low3 = EncodeSignedByte(value.X);
		byte high2 = EncodeSignedByte(value.Y);
		byte low4 = EncodeSignedByte(value.Z);
		byte high3 = HighByte(rawValues[5]);
		byte high4 = HighByte(rawValues[7]);
		rawValues[4] = PackSignedText(low2, high);
		rawValues[5] = PackSignedText(low, high3);
		rawValues[6] = PackSignedText(low4, high2);
		rawValues[7] = PackSignedText(low3, high4);
	}

	public static void RebuildSurfaceAttributes(MeshVertex vertex, Func<double, double, float> sampleWorldHeight, double sampleStepRawX, double sampleStepRawZ, float rawUnitScale)
	{
		ArgumentNullException.ThrowIfNull(vertex, nameof(vertex));
		int[] rawValues = vertex.RawValues;
		RebuildSurfaceAttributes(rawValues, sampleWorldHeight, sampleStepRawX, sampleStepRawZ, rawUnitScale);
		vertex.RawValues = rawValues;
	}

	public static void RebuildSurfaceAttributes(int[] rawValues, Func<double, double, float> sampleWorldHeight, double sampleStepRawX, double sampleStepRawZ, float rawUnitScale)
	{
		ArgumentNullException.ThrowIfNull(rawValues, nameof(rawValues));
		ArgumentNullException.ThrowIfNull(sampleWorldHeight, nameof(sampleWorldHeight));
		EnsureLength(rawValues, 8);
		int num = ReadRaw(rawValues, 0);
		int num2 = ReadRaw(rawValues, 2);
		Float3 normal = CalculateHeightFieldNormal(num, num2, sampleWorldHeight, sampleStepRawX, sampleStepRawZ, rawUnitScale);
		TerrainVertexAttributes terrainVertexAttributes = Decode(rawValues);
		Float3 @float = ProjectOntoPlane(terrainVertexAttributes.Tangent, normal);
		if (LengthSquared(@float) < 1E-06f)
		{
			@float = BuildFallbackTangent(terrainVertexAttributes.Tangent, normal);
		}
		EncodeNormalAndTangentPreserveUv(rawValues, normal, @float);
	}

	/// <summary>
	/// Height-field normal from four height samples. <paramref name="rawUnitScale"/> is the island's
	/// shipped <c>Terrain/UnitScale</c> (world units per grid step); it has no default because the
	/// former 1/32 was the shipped island's value typed into the codec (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md
	/// §3.5). A non-positive or non-finite scale is a missing document field, not a usable number.
	/// </summary>
	public static Float3 CalculateHeightFieldNormal(double rawX, double rawZ, Func<double, double, float> sampleWorldHeight, double sampleStepRawX, double sampleStepRawZ, float rawUnitScale)
	{
		ArgumentNullException.ThrowIfNull(sampleWorldHeight, nameof(sampleWorldHeight));
		if (!float.IsFinite(rawUnitScale) || rawUnitScale <= 0f)
		{
			throw new ArgumentOutOfRangeException(nameof(rawUnitScale), TextCatalog.T("The island's Terrain/UnitScale is required; the codec has no typed fallback."));
		}
		double num = Math.Max(0.001, Math.Abs(sampleStepRawX));
		double num2 = Math.Max(0.001, Math.Abs(sampleStepRawZ));
		float num3 = rawUnitScale;
		float num4 = sampleWorldHeight(rawX - num, rawZ);
		float num5 = sampleWorldHeight(rawX + num, rawZ);
		float num6 = sampleWorldHeight(rawX, rawZ - num2);
		float num7 = sampleWorldHeight(rawX, rawZ + num2);
		float num8 = (float)Math.Max(0.0001, num * 2.0 * (double)num3);
		float num9 = (float)Math.Max(0.0001, num2 * 2.0 * (double)num3);
		float num10 = (num5 - num4) / num8;
		float num11 = (num7 - num6) / num9;
		return NormalizeOrDefault(new Float3(0f - num10, 1f, 0f - num11), new Float3(0f, 1f, 0f));
	}

	public static ushort ToUInt16Bits(int signedTextValue)
	{
		return (ushort)signedTextValue;
	}

	public static int ToSignedText(ushort bits)
	{
		return (short)bits;
	}

	private static int ReadRaw(IReadOnlyList<int> rawValues, int index)
	{
		return (index >= 0 && index < rawValues.Count) ? rawValues[index] : 0;
	}

	private static void EnsureLength(int[] rawValues, int minLength)
	{
		if (rawValues.Length < minLength)
		{
			throw new ArgumentException(TextCatalog.F($"Le tableau de vertex doit contenir au moins {minLength} valeurs."), nameof(rawValues));
		}
	}

	private static byte LowByte(int signedTextValue)
	{
		return (byte)(ToUInt16Bits(signedTextValue) & 0xFF);
	}

	private static byte HighByte(int signedTextValue)
	{
		return (byte)((ToUInt16Bits(signedTextValue) >> 8) & 0xFF);
	}

	private static int PackSignedText(byte low, byte high)
	{
		ushort bits = (ushort)(low | (high << 8));
		return ToSignedText(bits);
	}

	private static float DecodeSignedByte(byte value)
	{
		return (float)(int)value / 255f * 2f - 1f;
	}

	private static byte EncodeSignedByte(float value)
	{
		float num = (float.IsFinite(value) ? Math.Clamp(value, -1f, 1f) : 0f);
		return (byte)Math.Clamp((int)MathF.Round((num * 0.5f + 0.5f) * 255f), 0, 255);
	}

	private static byte EncodeSkirtNormalY(float absoluteY)
	{
		return Math.Min(EncodeSignedByte(0f - absoluteY), (byte)127);
	}

	private static Float3 NormalizeOrDefault(Float3 value, Float3 fallback)
	{
		float num = MathF.Sqrt(LengthSquared(value));
		if (!float.IsFinite(num) || num < 1E-06f)
		{
			return fallback;
		}
		return new Float3(value.X / num, value.Y / num, value.Z / num);
	}

	private static float LengthSquared(Float3 value)
	{
		return value.X * value.X + value.Y * value.Y + value.Z * value.Z;
	}

	private static float Dot(Float3 a, Float3 b)
	{
		return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
	}

	private static Float3 ProjectOntoPlane(Float3 value, Float3 normal)
	{
		float num = Dot(value, normal);
		return new Float3(value.X - normal.X * num, value.Y - normal.Y * num, value.Z - normal.Z * num);
	}

	private static Float3 BuildFallbackTangent(Float3 originalTangent, Float3 normal)
	{
		float num = ((MathF.Abs(originalTangent.X) > 0.01f) ? ((float)MathF.Sign(originalTangent.X)) : (-1f));
		Float3 value = ProjectOntoPlane(new Float3(num, 0f, 0f), normal);
		if (LengthSquared(value) < 1E-06f)
		{
			value = ProjectOntoPlane(new Float3(0f, 0f, num), normal);
		}
		return NormalizeOrDefault(value, new Float3(num, 0f, 0f));
	}
}
