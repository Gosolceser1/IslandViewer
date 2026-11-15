using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Core.Models;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
	private sealed partial class IslandRun
	{
		// --- rd3d material set ------------------------------------------------

		private void MaterialSet(IslandScene scene)
		{
			IslandSceneHeader header = scene.Header;
			if (header.MaterialSetFileName is { Length: > 0 } declared)
			{
				census.Add("rd3d.data", "Terrain/MaterialSetFileName", declared, scene.MaterialSet.Path != null);
				Add("rd3d.materialset", declared, scene.MaterialSet.Path != null);
			}

			if (scene.MaterialSet.Path is not { } setPath)
			{
				return;
			}
			string text;
			try
			{
				text = Encoding.UTF8.GetString(source.Read(setPath));
			}
			catch (Exception)
			{
				Add("rd3d.materialset", setPath, false);
				return;
			}

			foreach (IslandMaterial material in scene.MaterialSet.Materials)
			{
				if (material.TerrainFile is { Length: > 0 } terrainFile)
				{
					bool resolved = Resolve(terrainFile);
					Add("materialset.terrainfile", terrainFile, resolved);
					census.Add("materialset.xml", "FileName", terrainFile, resolved);
				}
				if (material.ObjectFile is { Length: > 0 } objectFile)
				{
					bool resolved = Resolve(objectFile);
					Add("materialset.objectfile", objectFile, resolved);
					census.Add("materialset.xml", "ObjectFileName", objectFile, resolved);
				}
				foreach (IslandTextureMipChain chain in material.Textures)
				{
					// A chain with no file is a slot the material declares and the install does not hold.
					Add("materialset.texture", $"{chain.SourceFile} [{chain.Slot}]", chain.Files.Count > 0);
					census.Add("materialset.xml", chain.Slot, chain.SourceFile, chain.Files.Count > 0);
				}
			}

			// The set header's own layer textures. Grit/Cliff/CliffNormal are loaded; the slush and
			// subsurface slots are declared by the shipped set and read by nothing.
			foreach (string slot in new[]
			{
				"GritDiffuseTexture",
				"CliffDiffuseTexture",
				"CliffNormalTexture",
				"SlushDiffuseTexture",
				"SlushNormalTexture",
				"SlushHeightTexture",
				"SubSurfaceTexture",
			})
			{
				string? layerPath = TagValue(text, slot);
				if (layerPath == null)
				{
					continue;
				}
				string dds = Stem(layerPath) + "_0.dds";
				bool followed = slot is "GritDiffuseTexture" or "CliffDiffuseTexture" or "CliffNormalTexture";
				bool resolved = followed && Resolve(dds);
				if (followed)
				{
					Add("materialset.layer", layerPath, resolved);
				}
				census.Add("materialset.xml", slot, layerPath, resolved);
			}
		}

		// --- ambient -----------------------------------------------------------

		private void Ambient(IslandScene scene)
		{
			if (scene.Ambient.Name is { Length: > 0 } name)
			{
				bool resolved = scene.Ambient.Path != null;
				Add("gamedata.ambientname", name, resolved);
				census.Add("gamedata.data", "GameSessionManager/SessionSettings/GlobalAmbientName", name, resolved);
			}
			if (scene.Vegetation.Name is { Length: > 0 } vegetation)
			{
				bool resolved = scene.Vegetation.Listed;
				Add("gamedata.vegetationset", vegetation, resolved);
				census.Add("gamedata.data", "GameSessionManager/SessionSettings/VegetationPropSetName", vegetation, resolved);
			}
			if (scene.Vegetation.PropSetsFile is { Length: > 0 } propSets)
			{
				Add("engine.propsets", propSets, Resolve(propSets));
			}

			if (scene.Ambient.Path is not { } ambientPath)
			{
				return;
			}
			string text;
			try
			{
				text = Encoding.UTF8.GetString(source.Read(ambientPath));
			}
			catch (Exception)
			{
				return;
			}

			GamePathTable paths = profile.Paths;
			if (TagValue(text, "GlobalName") is { } globalName)
			{
				string? relative = paths.AmbientGlobalFile(globalName);
				string? globalPath = relative == null ? null : paths.GamePath(relative);
				bool resolved = globalPath != null && (Resolve(globalPath) || Resolve(LowerLeaf(globalPath)));
				Add("ambient.global", globalName, resolved);
				census.Add("ambient.xml", "GlobalName", globalName, resolved);
			}
			if (TagValue(text, "LUTTexturePath") is { } lut)
			{
				string path = Normalize(lut);
				bool resolved = Resolve(path);
				Add("ambient.lut", lut, resolved);
				census.Add("ambient.xml", "LUTTexturePath", lut, resolved);
			}
			foreach (string slot in new[]
			{
				"DiffuseCubePath0",
				"DiffuseCubePath1",
				"DiffuseCubePath2",
				"SpecularCubePath0",
				"SpecularCubePath1",
				"SpecularCubePath2",
			})
			{
				if (TagValue(text, slot) is { } cube)
				{
					bool resolved = Resolve(Normalize(cube));
					Add("ambient.cube", cube, resolved);
					census.Add("ambient.xml", slot, cube, resolved);
				}
			}
			foreach (string slot in new[] { "SkyBoxPath", "CloudBoxDensePath", "SkyBoxPathNight" })
			{
				if (TagValue(text, slot) is { } cube)
				{
					bool resolved = Resolve(Normalize(cube));
					Add("ambient.skycube", cube, resolved);
					census.Add("ambient.xml", slot, cube, resolved);
				}
			}
		}
	}
}
