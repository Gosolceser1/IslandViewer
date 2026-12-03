using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>Reading and parsing <c>enginesettings/default.xml</c> into the tier lists.</summary>
public sealed partial class EngineQualitySettings
{
	public static EngineQualitySettings? Load(IGameDataSource source, GameProfile profile)
	{
		string documentPath = profile.Paths.GamePath(profile.Paths.EngineSettingsFile);
		if (!source.TryFind(documentPath, out _))
		{
			Console.WriteLine($"NOT FOUND  {documentPath} (LOD distances)");
			return null;
		}
		string text = Encoding.UTF8.GetString(source.Read(documentPath));
		EngineQualitySettings? parsed = Parse(text, documentPath);
		// The extended ladder ships beside the default one (data/config/engine/enginesettings/extended.xml,
		// 3,868 B: the same five QualityLevelN blocks with larger distances). Which setting selects it is
		// UNKNOWN: the ExtendedCameraDistance / ExtendedCameraDistanceEnabled keys exist in Anno1800.exe
		// (0x1450ff818 / 0x14515ffe8), but neither engine.ini nor any of the 154 extracted
		// data/config/engine documents carries them. The viewer therefore keeps the default document and
		// reports the extended one as shipped-but-unread rather than choosing it by guess.
		int slash = documentPath.LastIndexOf('/');
		string extendedPath = (slash < 0 ? "" : documentPath[..(slash + 1)]) + "extended.xml";
		if (extendedPath != documentPath && source.TryFind(extendedPath, out _))
		{
			EngineQualitySettings? extended = Parse(Encoding.UTF8.GetString(source.Read(extendedPath)), extendedPath);
			string level0 = extended == null ? "NOT PARSED" : extended.Describe(0);
			IslandEditor.Core.Logging.Log.Omission("RO-ENGINE-SETTINGS-EXTENDED", "settings.extended",
				$"engine settings: the shipped extended view-distance ladder ({extendedPath}) is not applied - which setting selects it is UNKNOWN (ExtendedCameraDistance/ExtendedCameraDistanceEnabled exist in the exe at 0x1450ff818/0x14515ffe8, but engine.ini and the 154 extracted data/config/engine documents carry neither). Its level 0 is {level0}; the viewer uses {documentPath}");
		}
		return parsed;
	}

	/// <summary>
	/// Parses the text of <c>enginesettings/default.xml</c>. <paramref name="documentPath"/> is only
	/// the name the log lines and <see cref="Source"/> carry; nothing is read from disk here.
	/// </summary>
	internal static EngineQualitySettings? Parse(string text, string documentPath)
	{
		MatchCollection tiers = Regex.Matches(text, @"<QualityLevel(\d)>(.*?)</QualityLevel\1>", RegexOptions.Singleline | RegexOptions.CultureInvariant);
		if (tiers.Count == 0)
		{
			Console.WriteLine($"NOT FOUND  <QualityLevelN> in {documentPath}");
			return null;
		}

		List<string> names = new();
		List<float[]> lods = new();
		List<float?> viewDistances = new();
		List<float?> objectViewDistances = new();
		List<float?> clusterStartDistances = new();
		List<float?> clusterViewDistances = new();
		List<float?> terrainCacheFactors = new();
		List<float?> dClusterCacheFactors = new();
		List<float?> minimumObjectSizes = new();
		List<float?> propFadeMultipliers = new();
		foreach (Match tier in tiers)
		{
			names.Add("QualityLevel" + tier.Groups[1].Value);
			string body = tier.Groups[2].Value;
			// The ladder length is whatever the document declares (LOD0..LOD4 on the shipped
			// enginesettings/default.xml), never a typed count: every <LODn> is read, and an index that
			// the tier omits or that does not parse is reported instead of being filled.
			SortedDictionary<int, float> ladder = new();
			foreach (Match lodMatch in Regex.Matches(body, @"<LOD(?<index>\d+)>(?<value>[^<]*)</LOD\k<index>>", RegexOptions.CultureInvariant))
			{
				int index = int.Parse(lodMatch.Groups["index"].Value, CultureInfo.InvariantCulture);
				ladder[index] = float.TryParse(lodMatch.Groups["value"].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float distance)
					? distance
					: float.NaN;
			}
			float[] distances = new float[ladder.Count == 0 ? 0 : ladder.Keys.Max() + 1];
			Array.Fill(distances, float.NaN);
			foreach ((int index, float distance) in ladder)
			{
				distances[index] = distance;
			}
			List<int> missingLevels = new();
			for (int lod = 0; lod < distances.Length; lod++)
			{
				if (!float.IsFinite(distances[lod]))
				{
					missingLevels.Add(lod);
				}
			}
			if (missingLevels.Count > 0)
			{
				Console.WriteLine($"NOT FOUND  {documentPath} {names[^1]}: LOD index(es) {string.Join(", ", missingLevels)} are absent or not a number; those levels are never selected");
			}
			lods.Add(distances);
			viewDistances.Add(ReadScalar(body, "ViewDistance"));
			objectViewDistances.Add(ReadScalar(body, "ObjectViewDistance"));
			clusterStartDistances.Add(ReadScalar(body, "ClusterStartDistance"));
			clusterViewDistances.Add(ReadScalar(body, "ClusterViewDistance"));
			terrainCacheFactors.Add(ReadScalar(body, "TerrainCacheSizeFactor"));
			dClusterCacheFactors.Add(ReadScalar(body, "DClusterCacheSizeFactor"));
			minimumObjectSizes.Add(ReadScalar(body, "MinimumObjectSizeInPixels"));
			propFadeMultipliers.Add(ReadScalar(body, "PropFadeDistanceMultiplier"));
		}

		return new EngineQualitySettings
		{
			Source = documentPath,
			TierNames = names,
			LodDistances = lods,
			ViewDistances = viewDistances,
			ObjectViewDistances = objectViewDistances,
			ClusterStartDistances = clusterStartDistances,
			ClusterViewDistances = clusterViewDistances,
			TerrainCacheSizeFactors = terrainCacheFactors,
			DClusterCacheSizeFactors = dClusterCacheFactors,
			MinimumObjectSizesInPixels = minimumObjectSizes,
			PropFadeDistanceMultipliers = propFadeMultipliers
		};
	}

	/// <summary>
	/// Reads one scalar element out of a <c>QualityLevelN</c> body: the same invariant-culture
	/// <see cref="float.TryParse(string, NumberStyles, IFormatProvider, out float)"/> the class has
	/// always used for <c>ViewDistance</c>. A missing element, or one that does not parse, comes back
	/// <c>null</c> — never a substitute value. Element names are plain identifiers, so they are safe to
	/// interpolate into the pattern.
	/// </summary>
	private static float? ReadScalar(string body, string element)
	{
		Match m = Regex.Match(body, "<" + element + ">([^<]*)</" + element + ">", RegexOptions.CultureInvariant);
		return m.Success && float.TryParse(m.Groups[1].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : null;
	}
}
