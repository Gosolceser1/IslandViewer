namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
	/// <summary>One reference kind: which document names it, which field, and who resolves it.</summary>
	private sealed record KindInfo(string Document, string Field, string Resolver, string Failure);

	/// <summary>
	/// The reference kinds this audit counts. The resolver column is the shipped code path, not a
	/// description: a kind whose resolver is empty is a field no code path reads.
	/// </summary>
	private static readonly Dictionary<string, KindInfo> Kinds = new(StringComparer.Ordinal)
	{
		["rd3d.materialset"] = new(
			"rd3d.data", "Terrain/MaterialSetFileName",
			"IslandSceneLoader.cs:516-528 (TryFind :525)",
			"NOT FOUND material set (TerrainMaterialColors.cs:212-216)"),
		["rd3d.propfile"] = new(
			"rd3d.data", "PropGrid/FileNames/None",
			"IslandSceneLoader.cs:213,326-336 + PropModels.cs:68,772-794",
			"unresolved prop descriptor (PropModels.cs:71, :685)"),
		["rd3d.mapimage"] = new(
			"rd3d.data", "(implicit) activemapimage.png / gamemapimage_0.dds / mapimage_0.dds / mapimage*.png",
			"IslandSceneLoader.cs:88-119",
			"printed as NOT FOUND inside the mapimages line (IslandSceneLoader.cs:59), not classified"),
		["gamedata.ambientname"] = new(
			"gamedata.data", "GameSessionManager/SessionSettings/GlobalAmbientName",
			"IslandSceneLoader.cs:589-596; AmbientSettings.cs:114-127",
			"NOT FOUND ambient (AmbientSettings.cs:125, Water.cs:66)"),
		["gamedata.vegetationset"] = new(
			"gamedata.data", "GameSessionManager/SessionSettings/VegetationPropSetName -> prop_sets.xml",
			"IslandSceneLoader.cs:599-614 (TryFind :604)",
			"no NOT FOUND: PropSetsFile=null and Listed=false are returned silently"),
		["gamedata.placementconfig"] = new(
			"gamedata.data", "DynamicVariation/ConfigFilename",
			"IslandPlacementAssets.cs:93-98,812-816",
			"counted as Missing/Unresolved by IslandPlacementAssets"),
		["placement.config"] = new(
			".cfg / .prp", "<FileName> / PROP / FILE chain",
			"PlacementGraphic.cs:140-195; IslandPlacementAssets.cs:615-690",
			"unresolved/missing (PropModels.cs:311-327)"),
		["placement.mesh"] = new(
			".cfg", "MODEL/FileName (.rdm)",
			"PlacementGraphic.cs:140-159; PropModels.cs:367-394",
			"unresolved reference (PropModels.cs:386-390)"),
		["placement.texture"] = new(
			".cfg / .prp", "cModelDiffTex / cModelNormalTex / cModelMetallicTex",
			"PropModels.cs:446-447,555 (ResolveTexture :823-850)",
			"diffuse miss counted (PropModels.cs:456-460); normal/metallic miss silent"),
		["placement.missing"] = new(
			".cfg / .prp", "(chain file the install does not hold)",
			"IslandPlacementAssets.cs:630-663",
			"reported as a named-file not shipped (PropModels.cs:613)"),
		["prop.mesh"] = new(
			".prp", "MeshFileName (.rdm)",
			"PropModels.cs:96-101",
			"unresolved reference (PropModels.cs:98)"),
		["prop.resource"] = new(
			".prp", "every data/ value the descriptor names (.rdm / .dds / .psd)",
			"IslandSceneLoader.cs:266-397 (ResolvePath :442-465, AddMipChain :467-514)",
			"unresolved list (PropModels.cs:685)"),
		["materialset.terrainfile"] = new(
			"material set", "<Material>/<FileName>",
			"IslandSceneLoader.cs:539,556-562",
			"only indirect: 'no DiffuseFileName level 0' (TerrainMaterialColors.cs:297)"),
		["materialset.texture"] = new(
			"material document", "DiffuseFileName / HeightFileName / SpecFileName / NormalFileName",
			"IslandSceneLoader.cs:568-583; TerrainMaterialColors.cs:294-383",
			"NOT FOUND material N: no DiffuseFileName level 0 (diffuse only)"),
		["materialset.objectfile"] = new(
			"material set", "<Material>/<ObjectFileName>",
			"TerrainMaterialColors.cs:764-801 (TryFind :772)",
			"RenderOmission (read, resolved, deliberately not rendered)"),
		["materialset.layer"] = new(
			"material set", "GritDiffuseTexture / CliffDiffuseTexture / CliffNormalTexture",
			"TerrainMaterialColors.cs:220-222,711-755,807-845",
			"NOT FOUND <layer> texture (TerrainMaterialColors.cs:723,821)"),
		["ambient.global"] = new(
			"ambient.xml", "<GlobalName>",
			"AmbientSettings.cs:129-154 (TryFind :137-145)",
			"NOT FOUND global ambient (AmbientSettings.cs:153)"),
		["ambient.lut"] = new(
			"ambient.xml", "<LUTTexturePath>",
			"ColorGradingLut.cs:26-39 (TryFind :35)",
			"error string returned, printed by Program.cs:150 / ShippedPost.cs:131-139"),
		["ambient.cube"] = new(
			"ambient.xml", "<DiffuseCubePath0/1/2> <SpecularCubePath0/1/2>",
			"Dx12Viewer.cs:7785-7817 (LoadIrradianceCube)",
			"NOT FOUND <element> (Dx12Viewer.cs:7800)"),
		["ambient.skycube"] = new(
			"ambient.xml", "<SkyBoxPath> <CloudBoxDensePath> <SkyBoxPathNight>",
			"SkyPass.cs:493-569 (UploadCube :933-957)",
			"NOT FOUND <register> (SkyPass.cs:955)"),
		["tmc.groundobject"] = new(
			".tmc", "Meshes/map/None/GroundObjects/None/FileName (.prp)",
			"Terrain.cs:705-719; Program.cs:267-283; PropModels.cs:68,772-794",
			"unresolved prop descriptor (PropModels.cs:71, :685)"),
		["engine.settings"] = new(
			"engine config", "profile.Paths.EngineSettingsFile",
			"EngineQualitySettings.cs:215-222",
			"NOT FOUND <path> (LOD distances) (EngineQualitySettings.cs:220)"),
		["engine.camera"] = new(
			"engine config", "profile.Paths.CameraFile",
			"EngineCameraPreset.cs:58-63",
			"NOT FOUND camera preset (Program.cs:233)"),
		["engine.propsets"] = new(
			"engine config", "profile.Paths.PropSetsFile",
			"IslandSceneLoader.cs:603-604",
			"no NOT FOUND: PropSetsFile=null is returned silently"),
		["engine.bluenoise"] = new(
			"engine config", IslandRenderDependencies.BlueNoisePath,
			"ShippedPost.cs:153-179; IslandRenderDependencies.cs:20,70",
			"error string returned by TryReadBlueNoise"),
		["engine.brdf"] = new(
			"engine config", "data/graphics/effects/brdf/prefiltered_environment_brdf.dds",
			"Dx12Viewer.cs:7919-7930",
			"NOT FOUND <path> (Dx12Viewer.cs:7927)"),
	};

	/// <summary>
	/// Fields whose value is a game path and that <b>do</b> have a reader, keyed by
	/// <c>family|field|extension</c>. The value is the kind key above.
	/// </summary>
	private static readonly Dictionary<string, string> FollowedFields = new(StringComparer.OrdinalIgnoreCase)
	{
		["rd3d.data|Terrain/MaterialSetFileName|.xml"] = "rd3d.materialset",
		["rd3d.data|PropGrid/FileNames/None|.prp"] = "rd3d.propfile",
		["rd3d.data|PropGrid/FileNames/None|.brp"] = "rd3d.propfile",
		["gamedata.data|GameSessionManager/SessionSettings/GlobalAmbientName|"] = "gamedata.ambientname",
		["gamedata.data|GameSessionManager/SessionSettings/VegetationPropSetName|"] = "gamedata.vegetationset",
		["gamedata.data|placement/DynamicVariation/ConfigFilename|.cfg"] = "gamedata.placementconfig",
		["gamedata.data|placement/DynamicVariation/ConfigFilename|.prp"] = "gamedata.placementconfig",
		["ambient.xml|GlobalName|"] = "ambient.global",
		["ambient.xml|LUTTexturePath|.png"] = "ambient.lut",
		["ambient.xml|DiffuseCubePath0|.dds"] = "ambient.cube",
		["ambient.xml|DiffuseCubePath1|.dds"] = "ambient.cube",
		["ambient.xml|DiffuseCubePath2|.dds"] = "ambient.cube",
		["ambient.xml|SpecularCubePath0|.dds"] = "ambient.cube",
		["ambient.xml|SpecularCubePath1|.dds"] = "ambient.cube",
		["ambient.xml|SpecularCubePath2|.dds"] = "ambient.cube",
		["ambient.xml|SkyBoxPath|.dds"] = "ambient.skycube",
		["ambient.xml|CloudBoxDensePath|.dds"] = "ambient.skycube",
		["ambient.xml|SkyBoxPathNight|.dds"] = "ambient.skycube",
		["materialset.xml|FileName|.xml"] = "materialset.terrainfile",
		["materialset.xml|DiffuseFileName|.psd"] = "materialset.texture",
		["materialset.xml|DiffuseFileName|.png"] = "materialset.texture",
		["materialset.xml|HeightFileName|.psd"] = "materialset.texture",
		["materialset.xml|HeightFileName|.png"] = "materialset.texture",
		["materialset.xml|SpecFileName|.psd"] = "materialset.texture",
		["materialset.xml|SpecFileName|.png"] = "materialset.texture",
		["materialset.xml|NormalFileName|.psd"] = "materialset.texture",
		["materialset.xml|NormalFileName|.png"] = "materialset.texture",
		["materialset.xml|ObjectFileName|.prp"] = "materialset.objectfile",
		["materialset.xml|ObjectFileName|.xml"] = "materialset.objectfile",
		["materialset.xml|GritDiffuseTexture|.psd"] = "materialset.layer",
		["materialset.xml|GritDiffuseTexture|.png"] = "materialset.layer",
		["materialset.xml|CliffDiffuseTexture|.psd"] = "materialset.layer",
		["materialset.xml|CliffDiffuseTexture|.png"] = "materialset.layer",
		["materialset.xml|CliffNormalTexture|.psd"] = "materialset.layer",
		["materialset.xml|CliffNormalTexture|.png"] = "materialset.layer",
		["cfg|FileName|.rdm"] = "placement.mesh",
		["cfg|FileName|.cfg"] = "placement.config",
		["cfg|FileName|.prp"] = "placement.config",
		["cfg|MeshFileName|.rdm"] = "placement.mesh",
		["cfg|cModelDiffTex|.psd"] = "placement.texture",
		["cfg|cModelDiffTex|.png"] = "placement.texture",
		["cfg|cModelNormalTex|.psd"] = "placement.texture",
		["cfg|cModelNormalTex|.png"] = "placement.texture",
		["cfg|cModelMetallicTex|.psd"] = "placement.texture",
		["cfg|cModelMetallicTex|.png"] = "placement.texture",
		["prp|MeshFileName|.rdm"] = "prop.mesh",
		["prp|cModelDiffTex|.psd"] = "prop.resource",
		["prp|cModelDiffTex|.png"] = "prop.resource",
		["prp|cPropDiffuseTex|.psd"] = "prop.resource",
		["prp|cPropDiffuseTex|.png"] = "prop.resource",
		// The viewer resolves both on the prop path since 2026-11-07 (PropModels model branch and
		// placement loop); they are followed as prop resources.
		["prp|cModelNormalTex|.psd"] = "prop.resource",
		["prp|cModelNormalTex|.png"] = "prop.resource",
		["prp|cModelMetallicTex|.psd"] = "prop.resource",
		["prp|cModelMetallicTex|.png"] = "prop.resource",
		["prp|cPropTerrainDiffuseTex|.psd"] = "prop.resource",
		["prp|cPropTerrainDiffuseTex|.png"] = "prop.resource",
		["prp|cPropTerrainNormalTex|.psd"] = "prop.resource",
		["prp|cPropTerrainNormalTex|.png"] = "prop.resource",
		[".tmc|GroundObjects/FileName|.prp"] = "tmc.groundobject",
	};

	/// <summary>
	/// Fields whose value is a game path and that <b>no</b> render code path resolves. The reason is
	/// the honest consequence, not a placeholder.
	/// </summary>
	private static readonly Dictionary<string, string> UnfollowedFields = new(StringComparer.OrdinalIgnoreCase)
	{
		["materialset.xml|SlushDiffuseTexture"] =
			"no consumer: IslandRenderDependencies copies it for packaging, TerrainMaterialColors loads only Grit/Cliff/CliffNormal",
		["materialset.xml|SlushNormalTexture"] =
			"no consumer: same as SlushDiffuseTexture",
		["materialset.xml|SlushHeightTexture"] =
			"no consumer: same as SlushDiffuseTexture",
		["materialset.xml|SubSurfaceTexture"] =
			"no consumer: no subsurface pass in the viewer",
		["prp|cModelMetallicTex"] =
			"resolved in both paths, gated by METALLIC_TEX_ENABLED (PropModels.cs PropGrid and placement loops); counted as 'SimplePBR cModelMetallicTex: N resolved, M NOT FOUND, K no key'",
		["prp|cModelNormalTex"] =
			"resolved for the model family when NORMAL_ENABLED=1, binding cModelNormalTex only (PropModels.cs model branch); counted as 'SimplePBR cModelNormalTex: N resolved, M NOT FOUND, K no key'",
		["prp|cPropNormalTex"] =
			"resolved only for Type=Terrain or Plant with NORMAL_MAP_ENABLED (PropModels.cs); never bound through the model decode",
		["cfg|CLOTH/FileName"] =
			"drawn by the compiled cloth pass at its rest shape; the cloth simulation is the reported RenderOmission (Dx12Viewer.ShippedCloth)",
		["cfg|anim/.rdm"] =
			"animation clips are named in UndeclaredMeshPaths and never drawn (ObjectConfig.cs:74-81)",
		["cfg|cSeparateAOTex"] =
			"separate AO mask (PROP-MODELS.md:417; the shipped model shader gates it with DISABLE_SEPARATE_AO_TEXTURE, ENGINE-PROP-SHADING.md:401); the viewer's model shader has no separate-AO input",
		["prp|cSeparateAOTex"] =
			"separate AO mask (PROP-MODELS.md:417); same gap as the .cfg key",
		["cfg|cHeightMap"] =
			"parallax height map (SHADER-DEFINE-TABLE.md:355, include/model_materials.fxh:17); the viewer's model shader has no parallax path",
		["cfg|cModelSpecOcclusionTex"] =
			"dead key: no shipped shader reads it (ENGINE-PROP-SHADING.md §12), so not resolving it loses nothing",
		["prp|cModelSpecOcclusionTex"] =
			"dead key: no shipped shader reads it (ENGINE-PROP-SHADING.md §12), so not resolving it loses nothing",
		["cfg|cWindRippleTex"] =
			"wind-ripple mask; the shipped model shader gates it with ENABLE_MODEL_WIND_RIPPLES (ENGINE-PROP-SHADING.md:400); the viewer has no wind pass",
		["prp|cPropTintTex"] =
			"prop tint mask, Plant effect only (ENGINE-PROP-SHADING.md:617); the viewer's plant path applies the island tint atlas and has no prop-tint input",
		["cfg|LightTexture"] =
			"light cookie texture; the viewer has no light-cookie pass (lights are not drawn at all)",
		["cfg|cDyeMask"] =
			"dye mask; the shipped model shader gates it with DISABLE_DYE_MASK (ENGINE-PROP-SHADING.md:401) and the viewer applies the placement colour only",
		["cfg|DetailTemplateFileName"] =
			"decal detail template (.prp); the decal config is non-drawable, so nothing reads the template (PlacementGraphic.cs:122-139)",
		["cfg|cNightGlowMap"] =
			"night-glow mask; the shipped model shader gates it with DISABLE_NIGHT_GLOW (ENGINE-PROP-SHADING.md:403); the viewer has no night-glow pass",
		["prp|cWindRippleTex"] =
			"wind-ripple mask; the viewer has no wind pass",
	};

	/// <summary>Extensions of the shipped shared pool that are classified as not needed for the render.</summary>
	private static readonly Dictionary<string, string> FamilyVerdict = new(StringComparer.OrdinalIgnoreCase)
	{
		[".wem"] = "not needed: Wwise audio bank. The viewer has no audio path and already prints `RenderOmission audio` (IslandPlacementAssets.cs:552-557)",
		[".fxo"] = "not needed: compiled shader container. The viewer runs its own HLSL ports of the shipped .fx/.fxh sources; .fxo is read only by the offline ShaderAudit (GameEngineConstants.cs:24)",
		[".ifo"] = "not needed: `<Info>` document (BoundingBox / Position / Rotation) shipped beside an object; no viewer reader and no island document names one",
		[".bfg"] = "not needed: binary geometry blob shipped beside buildings and units; no viewer reader and no island document names one (the viewer draws the .rdm chain)",
		[".brp"] = "partially needed: a .brp is a FileDB prop descriptor. The viewer prefers the same-stem .prp and reports the .brp-only case as a RenderOmission (PropModels.cs:75-85)",
		[".fc"] = "not needed: `<DummyRoot><Groups>` XML shipped beside an ornamental building (group list); no viewer reader and no island document names one",
		[".a7me"] = "not needed for the render: `<AnnoEditorLevel>` (FileVersion, Dimensions, grid). The renderer never reads it; EditorLevelFile reads it only for a dimension/grid consistency check (EditorLevel.cs:85-345)",
		[".a7m"] = "needed and read: the island container (GameIsland.Open); island-local, so it is not a shared reference",
		[".a7minfo"] = "needed and read: the island index record (IslandCatalog); island-local",
		[".data"] = "needed and read: the `|rd3d.data` / `|gamedata.data` members inside the .a7m (IslandSceneLoader); island-local",
		[".tmc"] = "needed and read: the island's mesh pages (MeshPageReader, Terrain.cs); island-local, so no shared reference is counted",
		[".ctt"] = "needed and read: the island's height pages (HeightPageReader); island-local",
		[".rdp"] = "not needed: particle/effect definition; the viewer has no particle pass (already a RenderOmission)",
		[".py"] = "not needed: game script, never named by an island document",
		[".pyc"] = "not needed: compiled game script, never named by an island document",
		[".json"] = "not needed: UI/web data, never named by an island document",
		[".txt"] = "not needed: game text data, never named by an island document",
		[".dectest"] = "not needed: script test fixture, never named by an island document",
	};

	/// <summary>Extensions that a followed reference kind resolved during the run (filled by <see cref="Run"/>).</summary>
	private static readonly HashSet<string> ReferencedExtensions = new(StringComparer.OrdinalIgnoreCase);
}
