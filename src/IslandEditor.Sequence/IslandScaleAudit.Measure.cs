using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

public static partial class IslandScaleAudit
{
	/// <summary>Reads one island's scales and folds them into the population totals.</summary>
	private static ScaleRow Audit(
		GameProfile profile,
		IGameDataSource source,
		string islandPath,
		Dictionary<string, PropAggregate> propAggregates,
		Population population)
	{
		(List<string> propFiles, List<IslandPropInstance> propInstances) = ReadPropGrid(profile, source, islandPath);
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(islandPath + "|rd3d.data"), profile.FileDb, islandPath + "|rd3d.data");
		IslandSceneHeader header = IslandSceneLoader.ReadHeader(rd3d);
		GameDataTree gameData = GameDataTree.Read(
			FileDbDocument.Read(source.Read(islandPath + "|gamedata.data"), profile.FileDb, islandPath + "|gamedata.data"),
			profile.FileDb);

		int? gridWidth = header.GridWidth;
		int? gridHeight = header.GridHeight;
		float? unitScale = header.UnitScale;
		float? ws = gridWidth is { } w && unitScale is { } u ? w * u : null;

		// --- prop instances -------------------------------------------------
		List<float> propComponents = new();
		int propNonUnit = 0;
		int propNonFinite = 0;
		int propOutOfRangeIndex = 0;
		HashSet<(float, float, float)> propDistinct = new();
		bool propOutside = false;
		foreach (IslandPropInstance instance in propInstances)
		{
			Float3 scale = instance.Scale;
			if (!float.IsFinite(scale.X) || !float.IsFinite(scale.Y) || !float.IsFinite(scale.Z))
			{
				// Excluded from every range below and counted, so the exclusion is visible.
				propNonFinite++;
				population.PropNonFinite++;
				continue;
			}
			AddComponent(propComponents, scale.X, population.PropHistogram);
			AddComponent(propComponents, scale.Y, population.PropHistogram);
			AddComponent(propComponents, scale.Z, population.PropHistogram);
			population.PropFiniteComponents += 3;
			if (MathF.Abs(scale.X - 1f) > UnitTolerance || MathF.Abs(scale.Y - 1f) > UnitTolerance || MathF.Abs(scale.Z - 1f) > UnitTolerance)
			{
				propNonUnit++;
			}
			if (scale.X < 0.5f || scale.X > 2f || scale.Y < 0.5f || scale.Y > 2f || scale.Z < 0.5f || scale.Z > 2f)
			{
				propOutside = true;
			}
			propDistinct.Add((scale.X, scale.Y, scale.Z));

			if (instance.FileIndex < 0 || instance.FileIndex >= propFiles.Count)
			{
				propOutOfRangeIndex++;
				continue;
			}
			string propFile = propFiles[instance.FileIndex];
			if (!propAggregates.TryGetValue(propFile, out PropAggregate? aggregate))
			{
				aggregate = new PropAggregate();
				propAggregates[propFile] = aggregate;
			}
			aggregate.Add(islandPath, ws, (scale.X, scale.Y, scale.Z));
		}
		population.PropInstances += propInstances.Count;
		if (propOutside)
		{
			population.PropOutsideIslands.Add(islandPath);
		}
		if (propOutOfRangeIndex > 0)
		{
			population.PropOutOfRangeIndex += propOutOfRangeIndex;
		}

		// --- placement objects ----------------------------------------------
		List<float> placementComponents = new();
		int placementNonUnit = 0;
		int placementMissing = 0;
		int placementMalformed = 0;
		HashSet<(float, float, float)> placementDistinct = new();
		foreach (AreaObjectPlacement placement in gameData.StaticPlacements)
		{
			if (TryParsePlacementScale(placement.Scale, out Vector3 scale, out bool hexForm))
			{
				if (hexForm)
				{
					population.HexFormPlacements++;
					// What the shipped reader makes of the same bytes, for the discrepancy section.
					if (IslandPlacementAssets.TryParseScale(placement.Scale, out Vector3 shipped)
						&& (MathF.Abs(shipped.X - scale.X) > 1e-3f * MathF.Max(1f, MathF.Abs(scale.X))
							|| MathF.Abs(shipped.Y - scale.Y) > 1e-3f * MathF.Max(1f, MathF.Abs(scale.Y))
							|| MathF.Abs(shipped.Z - scale.Z) > 1e-3f * MathF.Max(1f, MathF.Abs(scale.Z))))
					{
						population.HexFormMisread++;
						if (population.HexFormSamples.Count < 10)
						{
							population.HexFormSamples.Add($"{islandPath}\t'{placement.Scale}'\tcorrect ({N(scale.X)}, {N(scale.Y)}, {N(scale.Z)})\tshipped reader ({N(shipped.X)}, {N(shipped.Y)}, {N(shipped.Z)})");
						}
					}
				}
				if (MathF.Abs(scale.X) > OutlierMagnitude || MathF.Abs(scale.Y) > OutlierMagnitude || MathF.Abs(scale.Z) > OutlierMagnitude)
				{
					// Not clamped and not dropped: the raw shipped text and what the reader made of it
					// are printed, because a magnitude this far outside every other placement is a
					// parse question, not a value to average into the population.
					if (population.OutlierSamples.Count < 40)
					{
						population.OutlierSamples.Add($"{islandPath}\t'{placement.Scale}'\t-> ({N(scale.X)}, {N(scale.Y)}, {N(scale.Z)})\tguid {placement.Guid}");
					}
					population.OutlierScaled++;
				}
				AddComponent(placementComponents, scale.X, population.PlacementHistogram);
				AddComponent(placementComponents, scale.Y, population.PlacementHistogram);
				AddComponent(placementComponents, scale.Z, population.PlacementHistogram);
				population.PlacementFiniteComponents += 3;
				if (MathF.Abs(scale.X - 1f) > UnitTolerance || MathF.Abs(scale.Y - 1f) > UnitTolerance || MathF.Abs(scale.Z - 1f) > UnitTolerance)
				{
					placementNonUnit++;
				}
				placementDistinct.Add((scale.X, scale.Y, scale.Z));
				population.PlacementScaled++;
			}
			else if (string.IsNullOrWhiteSpace(placement.Scale))
			{
				// The engine's own fallback is Vector3.One (IslandGameObject.Read, Floats.Scale ?? 1);
				// it is counted, not folded into the shipped values.
				placementMissing++;
				population.PlacementMissingScale++;
			}
			else
			{
				placementMalformed++;
				population.PlacementMalformedScale++;
				if (population.MalformedSamples.Count < 20)
				{
					population.MalformedSamples.Add($"{islandPath}: '{placement.Scale}'");
				}
			}
		}
		population.Placements += gameData.StaticPlacements.Count;

		return new ScaleRow(
			islandPath,
			ws,
			unitScale,
			gridWidth,
			gridHeight,
			propInstances.Count,
			propComponents,
			propNonUnit,
			propNonFinite,
			propDistinct.Count,
			gameData.StaticPlacements.Count,
			placementComponents,
			placementNonUnit,
			placementMissing,
			placementMalformed,
			placementDistinct);
	}

	private static void AddComponent(List<float> components, float value, int[] histogram)
	{
		components.Add(value);
		histogram[Bucket(value)]++;
	}

	private static int Bucket(float value)
	{
		for (int i = 0; i < HistogramEdges.Length; i++)
		{
			if (value < HistogramEdges[i])
			{
				return i;
			}
		}
		return HistogramEdges.Length;
	}

	/// <summary>
	/// Parses the shipped <c>&lt;Mesh&gt;&lt;Scale&gt;</c> / <c>&lt;Prop&gt;&lt;Scale&gt;</c>.
	///
	/// <para>The text form (one scalar or three numbers) is handed to
	/// <see cref="IslandPlacementAssets.TryParseScale"/>, the shipped reader. The 24-hex-digit form
	/// is a raw FileDB float3 payload, and the XML converter writes those bytes in file order
	/// (little-endian), so each 8-digit group must be assembled little-endian. The shipped reader
	/// used to assemble them big-endian, which turned the overwhelmingly common identity payload
	/// <c>0000803F0000803F0000803F</c> into <c>2.35e-41</c> instead of <c>1.0</c>; that was fixed on
	/// 2026-11-07 (<c>BinaryPrimitives.ReverseEndianness</c>, both overloads), and this audit's own
	/// decode is the independent check that the two now agree.</para>
	/// </summary>
	private static bool TryParsePlacementScale(string? text, out Vector3 scale, out bool hexForm)
	{
		hexForm = false;
		scale = Vector3.One;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		if (text.Length == 24 && IsHex(text) && TryDecodeHexFloat3(text, out float x, out float y, out float z))
		{
			hexForm = true;
			scale = new Vector3(x, y, z);
			return true;
		}
		return IslandPlacementAssets.TryParseScale(text, out scale);
	}

	private static bool IsHex(string text)
	{
		foreach (char c in text)
		{
			bool hex = c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';
			if (!hex)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>Three little-endian f32 values, each written as 8 hex digits in file byte order.</summary>
	private static bool TryDecodeHexFloat3(string text, out float x, out float y, out float z)
	{
		x = y = z = 0f;
		if (!TryDecodeHexFloat(text, 0, out x) || !TryDecodeHexFloat(text, 8, out y) || !TryDecodeHexFloat(text, 16, out z))
		{
			return false;
		}
		return float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z);
	}

	private static bool TryDecodeHexFloat(string text, int at, out float value)
	{
		value = 0f;
		Span<byte> bytes = stackalloc byte[4];
		for (int i = 0; i < 4; i++)
		{
			if (!byte.TryParse(text.AsSpan(at + i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out bytes[i]))
			{
				return false;
			}
		}
		value = BinaryPrimitives.ReadSingleLittleEndian(bytes);
		return true;
	}

	/// <summary>The prop grid, through the same reader the viewer and the bake use.</summary>
	private static (List<string> Files, List<IslandPropInstance> Instances) ReadPropGrid(GameProfile profile, IGameDataSource source, string islandPath)
	{
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(islandPath + "|rd3d.data"), profile.FileDb, islandPath + "|rd3d.data");
		return IslandSceneLoader.ReadPropGrid(rd3d);
	}

	private static float? WorldSize(GameProfile profile, IGameDataSource source, string islandPath)
	{
		FileDbDocument rd3d = FileDbDocument.Read(source.Read(islandPath + "|rd3d.data"), profile.FileDb, islandPath + "|rd3d.data");
		IslandSceneHeader header = IslandSceneLoader.ReadHeader(rd3d);
		return header.GridWidth is { } width && header.UnitScale is { } unit ? width * unit : null;
	}
}
