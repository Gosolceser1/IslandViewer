using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using IslandEditor.Core.Common;

namespace IslandEditor.Core.Terrain;

public static class TerrainHeightEncoding
{
	// MeshAndNormalUnitsPerRawStep / MeshAndNormalRawWorldZero: shipped decode, not viewer numbers.
	// UNPACK_POSITION's y lane is `v * 1.0/256.0 + (-128.0)`
	// (data/shaders/include/functions_terrain_internal.fxh:8), i.e. 1/256 = 0.00390625 world units
	// per raw step with raw 32768 at world 0 — the same arithmetic the .tmc vertex decode uses
	// (NuggetVertexCodec, cited there) and the scale proven in docs/anno1800/ANNO1800-09-TERRAIN-PAGES-MESH.md:64.
	// GameDataUnitsPerRawStep (1/128): UNKNOWN — no shipped source was found
	// (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §3.3: rg over docs for 1/128 / 0.0078125 / GameDataRaw found
	// nothing; HEIGHT-PAGE.md documents only 1/256). It is the editor-side gamedata height decode,
	// not the viewer render path — the viewer samples heights through CoarseHeightSampler, the
	// proven 1/256 port of 0x141dd8730. Kept for the editor's round-trip, flagged UNKNOWN here so
	// no consumer mistakes it for a proven scale.
	public const float MeshAndNormalUnitsPerRawStep = 0.00390625f;

	public const float GameDataUnitsPerRawStep = 1f / 128f;

	public const int MeshAndNormalRawWorldZero = 32768;

	public const int LegacyFineHeightRawZero = 32767;

	public static float MeshRawToWorldHeight(int rawValue)
	{
		return (float)(int)(ushort)rawValue * 0.00390625f - 128f;
	}

	public static int WorldHeightToMeshRaw(float worldHeight)
	{
		if (!float.IsFinite(worldHeight))
		{
			return 32768;
		}
		int value = (int)Math.Round((worldHeight + 128f) * 256f, MidpointRounding.AwayFromZero);
		return Math.Clamp(value, 0, 65535);
	}

	public static int WorldHeightToMeshSignedTextRaw(float worldHeight)
	{
		return (short)(ushort)WorldHeightToMeshRaw(worldHeight);
	}

	public static int MeshRawUInt16ToSignedText(int rawValue)
	{
		return (short)(ushort)Math.Clamp(rawValue, 0, 65535);
	}

	public static float NormalPageRawToWorldHeight(int rawValue)
	{
		return MeshRawToWorldHeight(rawValue);
	}

	public static int WorldHeightToNormalPageRaw(float worldHeight)
	{
		return WorldHeightToMeshRaw(worldHeight);
	}

	public static float GameDataRawToWorldHeight(int rawValue)
	{
		return (float)(short)(ushort)rawValue * (1f / 128f);
	}

	public static int WorldHeightToGameDataRaw(float worldHeight)
	{
		if (!float.IsFinite(worldHeight))
		{
			return 0;
		}
		int value = (int)Math.Round(worldHeight * 128f, MidpointRounding.AwayFromZero);
		value = Math.Clamp(value, -32768, 32767);
		return (ushort)(short)value;
	}

	public static int MeshRawToLegacyFineHeight(int rawValue)
	{
		return (ushort)rawValue - 32767;
	}

	public static int LegacyFineHeightToMeshRaw(float fineHeight)
	{
		if (!float.IsFinite(fineHeight))
		{
			return 32767;
		}
		int value = (int)Math.Round(fineHeight, MidpointRounding.AwayFromZero) + 32767;
		return Math.Clamp(value, 0, 65535);
	}

	public static float LegacyFineHeightToWorldHeight(float fineHeight)
	{
		return fineHeight * 0.00390625f;
	}

	public static float WorldHeightToLegacyFineHeight(float worldHeight)
	{
		return worldHeight * 256f;
	}

	public static float SampleToWorldHeight(float sample, TerrainHeightSampleEncoding encoding)
	{
		if (!float.IsFinite(sample))
		{
			return 0f;
		}
		return encoding switch
		{
			TerrainHeightSampleEncoding.GameDataRawUInt16 => GameDataRawToWorldHeight(RoundToInt(sample)), 
			TerrainHeightSampleEncoding.MeshOrNormalRawUInt16 => MeshRawToWorldHeight(RoundToInt(sample)), 
			TerrainHeightSampleEncoding.WorldUnits => sample, 
			TerrainHeightSampleEncoding.LegacyFineHeight => LegacyFineHeightToWorldHeight(sample), 
			_ => UnknownEncodingWorldHeight(), 
		};
	}

	// The document must declare the encoding (TerrainHeightSampleEncoding). When it does not, the
	// former range thresholds (49152 / 8192 / -0.5) guessed between two scales with no shipped
	// source and could silently change every height on the island (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §3.4).
	// They are gone: an undeclared encoding is NOT FOUND and the neutral world height 0 is used.
	private static int _unknownEncodingReported;

	private static float UnknownEncodingWorldHeight()
	{
		if (Interlocked.Exchange(ref _unknownEncodingReported, 1) == 0)
		{
			DiagnosticsLog.Write(LogCategory.Terrain, "RenderOmission  height encoding: the sample's encoding is not declared (TerrainHeightSampleEncoding.Unknown) and no shipped rule infers it; using the neutral world height 0. The document must carry the encoding, not the viewer.", LogLevel.Warning);
		}
		return 0f;
	}

	public static int WorldHeightToRawSample(float worldHeight, TerrainHeightSampleEncoding targetEncoding)
	{
		return targetEncoding switch
		{
			TerrainHeightSampleEncoding.GameDataRawUInt16 => WorldHeightToGameDataRaw(worldHeight), 
			TerrainHeightSampleEncoding.MeshOrNormalRawUInt16 => WorldHeightToMeshRaw(worldHeight), 
			TerrainHeightSampleEncoding.LegacyFineHeight => LegacyFineHeightToMeshRaw(WorldHeightToLegacyFineHeight(worldHeight)), 
			TerrainHeightSampleEncoding.WorldUnits => RoundToInt(worldHeight), 
			_ => UnknownEncodingRawSample(), 
		};
	}

	private static int _unknownRawTargetReported;

	private static int UnknownEncodingRawSample()
	{
		if (Interlocked.Exchange(ref _unknownRawTargetReported, 1) == 0)
		{
			DiagnosticsLog.Write(LogCategory.Terrain, "RenderOmission  height encoding: the target raw encoding is not declared (TerrainHeightSampleEncoding.Unknown); using the neutral raw sample 0. The document must carry the encoding, not the viewer.", LogLevel.Warning);
		}
		return 0;
	}

	public static float CoarseSampleToWorldHeight(CoarseHeightMap map, float sample)
	{
		return SampleToWorldHeight(sample, ResolveCoarseHeightMapEncoding(map));
	}

	public static int CoarseSampleToGameDataRaw(CoarseHeightMap map, float sample)
	{
		TerrainHeightSampleEncoding terrainHeightSampleEncoding = ResolveCoarseHeightMapEncoding(map);
		// GameDataRawUInt16 is already the target raw space; Unknown has no scale to apply, so the
		// raw sample passes through unchanged (identity) instead of being zeroed.
		if (terrainHeightSampleEncoding == TerrainHeightSampleEncoding.GameDataRawUInt16 || terrainHeightSampleEncoding == TerrainHeightSampleEncoding.Unknown)
		{
			return ClampUInt16(sample);
		}
		return WorldHeightToGameDataRaw(SampleToWorldHeight(sample, terrainHeightSampleEncoding));
	}

	public static int CoarseSampleToNormalPageRaw(CoarseHeightMap map, float sample)
	{
		TerrainHeightSampleEncoding terrainHeightSampleEncoding = ResolveCoarseHeightMapEncoding(map);
		if (terrainHeightSampleEncoding == TerrainHeightSampleEncoding.MeshOrNormalRawUInt16 || terrainHeightSampleEncoding == TerrainHeightSampleEncoding.Unknown)
		{
			return ClampUInt16(sample);
		}
		return WorldHeightToNormalPageRaw(SampleToWorldHeight(sample, terrainHeightSampleEncoding));
	}

	public static string FormatRawUInt16(int rawValue)
	{
		return Math.Clamp(rawValue, 0, 65535).ToString(CultureInfo.InvariantCulture);
	}

	public static TerrainHeightSampleEncoding ResolveCoarseHeightMapEncoding(CoarseHeightMap? map)
	{
		if (map == null)
		{
			return TerrainHeightSampleEncoding.Unknown;
		}
		if (map.SampleEncoding != TerrainHeightSampleEncoding.Unknown)
		{
			return map.SampleEncoding;
		}
		return InferSampleEncoding(map.Samples);
	}

	/// <summary>
	/// The document's own encoding, or <see cref="TerrainHeightSampleEncoding.Unknown"/> when it does
	/// not declare one. The former range thresholds (49152 / 8192 / -0.5) had no shipped source and a
	/// wrong guess silently changed every height on the island (docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §3.4).
	/// An undeclared encoding is therefore reported as NOT FOUND, never guessed.
	/// </summary>
	public static TerrainHeightSampleEncoding InferSampleEncoding(IReadOnlyList<float>? samples)
	{
		return TerrainHeightSampleEncoding.Unknown;
	}

	public static TerrainHeightSampleEncoding InferSampleEncoding(float sample)
	{
		return TerrainHeightSampleEncoding.Unknown;
	}

	public static float SampleCoarseHeightMapWorld(CoarseHeightMap map, double x, double y)
	{
		if (map.Width <= 0 || map.Height <= 0 || map.Samples == null || map.Samples.Length == 0)
		{
			return 0f;
		}
		TerrainHeightSampleEncoding encoding = ResolveCoarseHeightMapEncoding(map);
		int num = Math.Clamp((int)Math.Floor(x), 0, map.Width - 1);
		int num2 = Math.Clamp((int)Math.Ceiling(x), 0, map.Width - 1);
		int num3 = Math.Clamp((int)Math.Floor(y), 0, map.Height - 1);
		int num4 = Math.Clamp((int)Math.Ceiling(y), 0, map.Height - 1);
		double num5 = x - (double)num;
		double num6 = y - (double)num3;
		float num7 = SampleToWorldHeight(map.Samples[num3 * map.Width + num], encoding);
		float num8 = SampleToWorldHeight(map.Samples[num3 * map.Width + num2], encoding);
		float num9 = SampleToWorldHeight(map.Samples[num4 * map.Width + num], encoding);
		float num10 = SampleToWorldHeight(map.Samples[num4 * map.Width + num2], encoding);
		double num11 = (double)num7 + (double)(num8 - num7) * num5;
		double num12 = (double)num9 + (double)(num10 - num9) * num5;
		return (float)(num11 + (num12 - num11) * num6);
	}

	public static int ClampUInt16(float value)
	{
		if (!float.IsFinite(value))
		{
			return 0;
		}
		return Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero), 0, 65535);
	}

	private static int RoundToInt(float value)
	{
		return (int)Math.Round(value, MidpointRounding.AwayFromZero);
	}
}
