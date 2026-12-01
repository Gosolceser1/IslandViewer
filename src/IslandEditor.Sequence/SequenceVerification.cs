using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

public sealed record SequenceCheck(string Step, bool Passed, string Detail);

/// <summary>
/// Walks the engine's sequence one step at a time and asserts that each result is what the next step
/// needs. A failure here means the chain is broken, not that a value is missing.
/// </summary>
public static class SequenceVerification
{
	public static IReadOnlyList<SequenceCheck> Run(
		GameInstall install,
		GameFileDatabase database,
		GameChecksumResult checksum,
		RdaFileSystem index,
		RdaFileSystemReader reader,
		string islandPath)
	{
		List<SequenceCheck> checks = new();
		GamePathTable paths = install.Profile.Paths;

		checks.Add(new SequenceCheck("1. checksum.db verifies file.db", checksum.IsVerified, $"{checksum.Status} {checksum.Actual}"));

		bool archives = database.Archives.Count > 0 && database.Archives.All(a => File.Exists(a.Path) && new FileInfo(a.Path).Length > 0);
		checks.Add(new SequenceCheck("2. every ArchiveFiles entry exists", archives, $"{database.Archives.Count} archives"));

		string[] bootDocuments = new[] { paths.AssetsFile, paths.AssetPropertiesFile, paths.AssetTemplatesFile };
		int bootFound = bootDocuments.Count(path => index.TryFind(paths.GamePath(path), out _));
		checks.Add(new SequenceCheck("3. boot documents resolve", bootFound == bootDocuments.Length, $"{bootFound}/{bootDocuments.Length} of assets, properties, templates"));

		string gamedataPath = islandPath + "|gamedata.data";
		string rd3dPath = islandPath + "|rd3d.data";
		bool islandDocs = index.TryFind(gamedataPath, out _) && index.TryFind(rd3dPath, out _);
		checks.Add(new SequenceCheck("4. island bundle holds gamedata + rd3d", islandDocs, Path.GetFileName(islandPath)));

		byte[]? rd3dBytes = TryRead(index, reader, rd3dPath);
		Dictionary<string, string> rd3d = rd3dBytes == null
			? new Dictionary<string, string>()
			: TypedDocument.Read(rd3dBytes, install, FileDbDocumentKind.Rd3d, rd3dPath, name => name is "UnitScale" or "MaterialMapWidth" or "MaterialMapHeight" or "MaterialIDBlockSize" or "GridWidth" or "GridHeight" or "MaterialSetFileName");
		// Compare the typed values, not their text form: "0.000000" or "" used to pass a string != "0".
		bool rd3dOk = rd3d.TryGetValue("UnitScale", out string? unitScale)
			&& float.TryParse(unitScale, NumberStyles.Float, CultureInfo.InvariantCulture, out float unitScaleValue)
			&& unitScaleValue > 0f
			&& rd3d.TryGetValue("MaterialMapWidth", out string? mapWidth)
			&& int.TryParse(mapWidth, NumberStyles.Integer, CultureInfo.InvariantCulture, out int mapWidthValue)
			&& mapWidthValue > 0;
		checks.Add(new SequenceCheck("5. rd3d header typed by schema", rd3dOk, string.Join(", ", rd3d.Select(p => $"{p.Key}={p.Value}"))));

		byte[]? gamedataBytes = TryRead(index, reader, gamedataPath);
		Dictionary<string, string> gamedata = gamedataBytes == null
			? new Dictionary<string, string>()
			: TypedDocument.Read(gamedataBytes, install, FileDbDocumentKind.GameData, gamedataPath, name => name.Contains("Ambient", StringComparison.OrdinalIgnoreCase) || name.Contains("Vegetation", StringComparison.OrdinalIgnoreCase) || name.Contains("MaterialSet", StringComparison.OrdinalIgnoreCase));
		bool namesOk = gamedata.TryGetValue("GlobalAmbientName", out string? ambient) && !string.IsNullOrWhiteSpace(ambient);
		checks.Add(new SequenceCheck("6. island names read from gamedata", namesOk, string.Join(", ", gamedata.Select(p => $"{p.Key}={p.Value}"))));

		string? ambientFile = null;
		if (namesOk)
		{
			// The engine's lookup by AmbientArea/Name (AmbientDocumentIndex, sub_141dfc590 / sub_141dfdb50).
			ambientFile = AmbientDocumentIndex.LocalPath(index.Files.Select(f => f.Path), p => TryRead(index, reader, p), paths, ambient!);
		}
		checks.Add(new SequenceCheck("7. ambient name resolves to its file", ambientFile != null, ambientFile ?? $"NOT FOUND for '{ambient}'"));

		string? materialSetFile = null;
		string? materialSetCandidate = null;
		string materialSetSource;
		if (rd3d.TryGetValue("MaterialSetFileName", out string? materialSet) && !string.IsNullOrWhiteSpace(materialSet))
		{
			// The field holds a complete game path (data/config/engine/material_sets/colony02_01.xml on
			// 203 shipped islands). GamePathTable.MaterialSetFile only prefixes a bare file name, so
			// applying GamePath() to its result produced data/data/config/... and failed on every one of
			// them. Same two-line rule as IslandSceneLoader.ReadMaterialSet.
			string named = materialSet.Replace('\\', '/');
			materialSetCandidate = paths.IsGamePath(named) ? named : paths.GamePath(paths.MaterialSetFile(named));
			materialSetFile = index.TryFind(materialSetCandidate, out _) ? materialSetCandidate : null;
			materialSetSource = "rd3d Terrain/MaterialSetFileName";
		}
		else if (install.Profile.DefaultMaterialSetName != null)
		{
			// 98 shipped islands carry no Terrain/MaterialSetFileName at all. The engine then uses its
			// own default set, which the profile records (terra_01.xml); B3 and IslandSceneLoader take
			// the same fallback, so this step no longer fails on a document that names nothing.
			materialSetCandidate = paths.GamePath(paths.MaterialSetFile(install.Profile.DefaultMaterialSetName));
			materialSetFile = index.TryFind(materialSetCandidate, out _) ? materialSetCandidate : null;
			materialSetSource = "PROFILE default (no shipped document names it)";
		}
		else
		{
			materialSetSource = "no default in the profile";
		}
		checks.Add(new SequenceCheck("8. material set resolves to its file", materialSetFile != null, (materialSetFile ?? $"NOT FOUND for '{materialSetCandidate}'") + $"  ({materialSetSource})"));

		string? vegetationFile = null;
		string vegetationDetail = "VegetationPropSetName NOT FOUND";
		// The shipped documents carry the field either at the top level or under
		// GameSessionManager/SessionSettings; IslandSceneLoader reads both, so the verifier must too,
		// otherwise a campaign island that nests it reports NOT FOUND while the viewer resolves it.
		string? vegetation = null;
		foreach (string key in new[] { "GameSessionManager/SessionSettings/VegetationPropSetName", "VegetationPropSetName" })
		{
			if (gamedata.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value))
			{
				vegetation = value;
				break;
			}
		}
		if (vegetation != null)
		{
			string propSets = paths.GamePath(paths.PropSetsFile);
			byte[]? propSetsBytes = TryRead(index, reader, propSets);
			bool listed = propSetsBytes != null && Encoding.UTF8.GetString(propSetsBytes).Contains(vegetation, StringComparison.OrdinalIgnoreCase);
			vegetationFile = listed ? propSets : null;
			vegetationDetail = listed ? $"{vegetation} listed in {propSets}" : $"'{vegetation}' not listed in {propSets}";
		}
		else
		{
			// No name is declared: the island carries no vegetation set, so there is nothing to
			// look up. That is a property of the document, not a failed step.
			vegetationDetail = "the document declares no VegetationPropSetName (no vegetation set to verify)";
		}
		checks.Add(new SequenceCheck("9. vegetation set listed in prop_sets", vegetation == null || vegetationFile != null, vegetationDetail));

		GameIsland island = GameIsland.Open(index, islandPath);
		int heightOk = 0;
		int heightFail = 0;
		foreach (GameIslandPage page in island.Heights)
		{
			try
			{
				HeightPageReader.Decode(page, GameIsland.ReadPage(index, reader, page), install.Profile.FileDb);
				heightOk++;
			}
			catch (Exception)
			{
				heightFail++;
			}
		}
		int meshOk = 0;
		int meshFail = 0;
		foreach (GameIslandPage page in island.Meshes)
		{
			try
			{
				MeshPageReader.Decode(page, GameIsland.ReadPage(index, reader, page), install.Profile.FileDb);
				meshOk++;
			}
			catch (Exception)
			{
				meshFail++;
			}
		}
		checks.Add(new SequenceCheck("10. every island page decodes", heightFail == 0 && meshFail == 0, $"height {heightOk}/{island.Heights.Count}, mesh {meshOk}/{island.Meshes.Count}"));

		return checks;
	}

	private static byte[]? TryRead(RdaFileSystem index, RdaFileSystemReader reader, string path)
	{
		return index.TryFind(path, out RdaFileSystemEntry entry) ? reader.Read(entry) : null;
	}
}
