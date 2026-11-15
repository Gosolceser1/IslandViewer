using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Games;
using IslandEditor.Core.Models;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// Every shared file an island's documents name, per document family, and whether a viewer code path
/// actually resolves it.
///
/// <para><b>What it measures.</b> For each shipped island it loads the scene through
/// <see cref="IslandSceneLoader"/> (the same reader the viewer calls), then follows every reference
/// kind the viewer follows — material set, prop descriptors, material documents and their four
/// texture slots, the ambient document's sky cubes / LUT / global graph, the placement chain
/// (<c>assets.xml</c> → <c>.cfg</c> → <c>.prp</c> → <c>.rdm</c> + material textures), and the
/// <c>.tmc</c> <c>GroundObjects</c> prop files. Each reference is resolved with
/// <see cref="IGameDataSource.TryFind"/> and the same path rule the viewer applies, so a count here
/// is a count of what the renderer would actually ask the archive for.</para>
///
/// <para><b>What it also measures.</b> A second scan reads every document the island names and lists
/// every field whose value looks like a game path. Fields with a known reader are marked followed
/// (with the file:line); fields without one are listed as gaps. That is how a reference nobody
/// follows is found without guessing: the field is in the shipped document, and no code path names
/// it.</para>
///
/// <para><b>What it does not do.</b> It never re-derives a value: the paths come from the island's
/// own documents, and a reference that does not resolve is counted, never substituted. The
/// placement chain is walked by <see cref="IslandPlacementAssets"/>, the Sequence-side resolver the
/// linkage audit already uses; the viewer's own walk (<c>PlacementGraphic</c>) additionally applies
/// a unique-basename relocation fallback for <c>.dds</c> stems, so a texture this audit calls
/// unresolved may still bind through that fallback — the report says so where it matters.</para>
/// </summary>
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
			"engine config", "data/graphics/effects/noise/blue_noise_32_0.dds",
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
			"counted and reported as a RenderOmission; cloth simulation not implemented (PlacementGraphic.cs:116-121)",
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

	public static int Run(string gameFolder, string? outPath, string? islandFilter)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		ReferencedExtensions.Clear();
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}

		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(gameFolder);
		ArchiveGameDataSource source = new(index, reader);
		string[] paths = source.Paths.ToArray();

		List<string> islands = paths
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Where(path => islandFilter == null || path.Contains(islandFilter, StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();

		Totals totals = new();
		Census census = new();
		List<string> rows = new();
		List<string> failures = new();
		int audited = 0;
		// Families the island loader reads directly (island-local, never a shared reference). Seeded so
		// the family table does not report a read family as unreferenced.
		foreach (string local in new[] { ".a7m", ".a7minfo", ".data", ".tmc", ".ctt" })
		{
			ReferencedExtensions.Add(local);
		}
		foreach (string islandPath in islands)
		{
			IslandRun run = new(islandPath, install.Profile, source, totals, census);
			try
			{
				run.Audit();
				audited++;
				foreach (string line in run.CsvRows())
				{
					rows.Add(line);
				}
			}
			catch (Exception ex)
			{
				failures.Add($"{islandPath}\t{ex.GetType().Name}: {ex.Message}");
			}
		}

		Console.WriteLine($"islands {islands.Count:N0}  audited {audited:N0}  failed {failures.Count:N0}");
		foreach ((string kind, KindTotals value) in totals.Rows.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			Console.WriteLine($"  {kind,-26} {value.Total,9:N0} reference(s)  {value.Resolved,9:N0} resolved  {value.Unresolved,7:N0} unresolved");
		}
		Console.WriteLine($"census  {census.Fields.Count:N0} field(s) carry a game path; {census.UnfollowedOccurrences:N0} occurrence(s) have no reader");

		Dictionary<string, FamilyRow> families = Families(index, paths);
		List<(string Path, bool Resolved)> engineInputs = install.Profile.Paths.EngineTextures.All
			.Select(path => (Path: path, Resolved: source.TryFind(path, out _)))
			.ToList();
		if (outPath != null)
		{
			File.WriteAllText(outPath, "island,kind,total,resolved,unresolved\n" + string.Join('\n', rows) + '\n');
			string reportPath = Path.ChangeExtension(outPath, ".md");
			File.WriteAllText(reportPath, Report(islands.Count, audited, failures, totals, census, families, engineInputs));
			string unresolvedPath = Path.ChangeExtension(outPath, ".unresolved.csv");
			File.WriteAllLines(unresolvedPath, new[] { "kind,value,references" }.Concat(
				totals.Unresolved
					.OrderByDescending(pair => pair.Value)
					.ThenBy(pair => pair.Key.Kind, StringComparer.Ordinal)
					.ThenBy(pair => pair.Key.Value, StringComparer.Ordinal)
					.Select(pair => $"{pair.Key.Kind},\"{pair.Key.Value.Replace("\"", "\"\"")}\",{pair.Value}")));
			Console.WriteLine($"csv    -> {outPath}");
			Console.WriteLine($"report -> {reportPath}");
			Console.WriteLine($"unresolved -> {unresolvedPath}");
		}
		foreach (string failure in failures.Take(20))
		{
			Console.WriteLine($"FAILED   {failure}");
		}
		return failures.Count == 0 ? 0 : 1;
	}

	// ------------------------------------------------------------------ per island

	private sealed class IslandRun(string island, GameProfile profile, IGameDataSource source, Totals totals, Census census)
	{
		private readonly Dictionary<string, KindTotals> _local = new(StringComparer.Ordinal);

		public void Audit()
		{
			IslandScene scene = IslandSceneLoader.Load(profile, source, island);

			MaterialSet(scene);
			Ambient(scene);
			PropFiles(scene);
			Placements(scene);
			GroundObjects(scene);
			EngineDocuments();
			MapImages(scene);

			foreach ((string kind, KindTotals value) in _local)
			{
				totals.Add(kind, value);
			}
		}

		public IEnumerable<string> CsvRows()
		{
			foreach ((string kind, KindTotals value) in _local.OrderBy(pair => pair.Key, StringComparer.Ordinal))
			{
				yield return $"{island},{kind},{value.Total},{value.Resolved},{value.Unresolved}";
			}
		}

		private void Add(string kind, string value, bool resolved)
		{
			if (!_local.TryGetValue(kind, out KindTotals? kindTotals))
			{
				kindTotals = new KindTotals();
				_local[kind] = kindTotals;
			}
			kindTotals.Add(value, resolved);
			if (resolved)
			{
				string extension = Path.GetExtension(value.Replace('|', '/'));
				if (extension.Length > 0)
				{
					ReferencedExtensions.Add(extension.ToLowerInvariant());
				}
			}
			else
			{
				totals.NoteUnresolved(kind, value);
			}
		}

		private bool Resolve(string path) => source.TryFind(path, out _);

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

		// --- prop descriptors --------------------------------------------------

		private void PropFiles(IslandScene scene)
		{
			foreach (string prop in scene.PropFiles)
			{
				bool resolved = ResolveDescriptor(prop, out _);
				Add("rd3d.propfile", prop, resolved);
				census.Add("rd3d.data", "PropGrid/FileNames/None", prop, resolved);
			}

			// Every file the prop descriptors name, resolved by the loader that walks them.
			foreach (string file in scene.PropResources)
			{
				string kind = KindOfPropFile(file);
				Add(kind, file, true);
				if (IsTexture(file))
				{
					ReferencedExtensions.Add(Path.GetExtension(file).ToLowerInvariant());
				}
			}
			foreach (string unresolved in scene.PropUnresolved)
			{
				Add("prop.resource", unresolved, false);
			}

			// Field census: every descriptor the PropGrid names. Embedded .rdm texture paths are not
			// censused here — they have no field name, and prop.resource already counts them.
			foreach (string prop in scene.PropFiles.Distinct(StringComparer.OrdinalIgnoreCase))
			{
				if (!ResolveDescriptor(prop, out string? descriptor) || descriptor == null)
				{
					continue;
				}
				CensusDocument(descriptor);
			}
		}

		/// <summary>The prop path rule <c>PropModels.ResolveDescriptor</c> applies: .prp, then the declared file, then .brp.</summary>
		private bool ResolveDescriptor(string declared, out string? descriptor)
		{
			descriptor = null;
			string stem = Stem(declared);
			foreach (string candidate in new[] { stem + ".prp", declared, stem + ".brp" })
			{
				if (Resolve(candidate))
				{
					descriptor = candidate;
					return true;
				}
			}
			return false;
		}

		private static string KindOfPropFile(string file)
		{
			if (file.EndsWith(".rdm", StringComparison.OrdinalIgnoreCase))
			{
				return "prop.mesh";
			}
			return IsTexture(file) ? "prop.resource" : "prop.resource";
		}

		private static bool IsTexture(string file)
		{
			string extension = Path.GetExtension(file);
			return extension.Equals(".dds", StringComparison.OrdinalIgnoreCase)
				|| extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
				|| extension.Equals(".tga", StringComparison.OrdinalIgnoreCase)
				|| extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase)
				|| extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase);
		}

		// --- placements --------------------------------------------------------

		private void Placements(IslandScene scene)
		{
			if (scene.GameData.StaticPlacements.Count == 0)
			{
				return;
			}
			foreach (AreaObjectPlacement placement in scene.GameData.StaticPlacements)
			{
				if (placement.ConfigFilename is { Length: > 0 } direct)
				{
					// The shipped value is authored with backslashes (the viewer's DirectConfig
					// normalises them before TryFind). Counting the raw form here reported a resolved
					// placement as unresolved on the two islands that use DynamicVariation.
					string normalised = direct.Replace('\\', '/').Trim();
					// A dev/test placeholder is handled (classified non-drawable by the placement
					// pass); the install not holding it is not an unresolved reference.
					bool resolved = IslandPlacementAssets.IsDevPlaceholderPath(normalised) || Resolve(normalised);
					Add("gamedata.placementconfig", normalised, resolved);
					census.Add("gamedata.data", "placement/DynamicVariation/ConfigFilename", normalised, resolved);
				}
				WalkPlacementData(placement.Data);
			}

			(List<string> files, List<string> notDrawable, List<string> missing, List<string> unresolved) =
				IslandPlacementAssets.Resolve(scene, profile, source);
			foreach (string file in files)
			{
				string kind = file.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".prp", StringComparison.OrdinalIgnoreCase)
					? "placement.config"
					: file.EndsWith(".rdm", StringComparison.OrdinalIgnoreCase)
						? "placement.mesh"
						: "placement.texture";
				Add(kind, file, true);
				CensusDocument(file);
			}
			foreach (string entry in missing)
			{
				Add("placement.missing", entry, false);
			}
			foreach (string entry in unresolved)
			{
				Add("placement.missing", entry, false);
			}
			_ = notDrawable;
		}

		private void WalkPlacementData(AreaObjectDataNode node)
		{
			// <DynamicVariation><ConfigFilename> is resolved explicitly by the caller; counting it here
			// would report the same reference twice, once with the wrong outcome.
			if (!string.Equals(node.Name, "ConfigFilename", StringComparison.Ordinal)
				&& node.Value is { Length: > 0 } value && LooksLikePath(value))
			{
				census.Add("gamedata.data", "placement/" + node.Name, value, false);
			}
			foreach (AreaObjectDataNode child in node.Children)
			{
				WalkPlacementData(child);
			}
		}

		// --- .tmc GroundObjects ------------------------------------------------

		private void GroundObjects(IslandScene scene)
		{
			GameIsland island = GameIsland.Open(source, scene.BundlePath);
			HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
			foreach (GameIslandPage page in island.Meshes)
			{
				FileDbDocument document;
				try
				{
					document = FileDbDocument.Read(source.Read(page.Path), profile.FileDb, page.Path);
				}
				catch (Exception)
				{
					continue;
				}
				foreach (FileDbNode node in document.Nodes())
				{
					if (!string.Equals(node.Path, "Meshes/map/None/GroundObjects/None", StringComparison.Ordinal))
					{
						continue;
					}
					foreach (FileDbAttribute attribute in node.Attributes)
					{
						if (!string.Equals(attribute.Name, "FileName", StringComparison.Ordinal))
						{
							continue;
						}
						string? declared = Decode(attribute.Content.ToArray());
						if (declared == null || !seen.Add(declared))
						{
							continue;
						}
						bool resolved = ResolveDescriptor(declared, out _);
						Add("tmc.groundobject", declared, resolved);
						census.Add(".tmc", "GroundObjects/FileName", declared, resolved);
					}
				}
			}
		}

		// --- map images --------------------------------------------------------

		/// <summary>
		/// The four shipped map-image names (IslandPreviewAssets). They are UI/map assets: the 3D
		/// frame never samples them, but the loader reads them so the island's file set is accounted
		/// for (IslandSceneLoader.cs:81-119).
		/// </summary>
		private void MapImages(IslandScene scene)
		{
			if (scene.MapImages is not { } images)
			{
				return;
			}
			foreach ((string name, string? resolved) in new[]
			{
				(IslandPreviewAssets.ActiveMapImagePng, images.ActiveMapPng),
				(IslandPreviewAssets.GameMapImageDds, images.GameMapDds),
				(IslandPreviewAssets.MapImageDds, images.MapDds),
				(IslandPreviewAssets.MapImagePngPattern, images.MapPng),
			})
			{
				Add("rd3d.mapimage", name, resolved != null);
			}
		}

		// --- engine documents --------------------------------------------------

		private void EngineDocuments()
		{
			GamePathTable paths = profile.Paths;
			Add("engine.settings", paths.GamePath(paths.EngineSettingsFile), Resolve(paths.GamePath(paths.EngineSettingsFile)));
			Add("engine.camera", paths.GamePath(paths.CameraFile), Resolve(paths.GamePath(paths.CameraFile)));
			Add("engine.bluenoise", IslandRenderDependencies.BlueNoisePath, Resolve(IslandRenderDependencies.BlueNoisePath));
			const string brdf = "data/graphics/effects/brdf/prefiltered_environment_brdf.dds";
			Add("engine.brdf", brdf, Resolve(brdf));
		}

		// --- document census ---------------------------------------------------

		private void CensusDocument(string path)
		{
			if (!source.TryFind(path, out _))
			{
				return;
			}
			string family = path.EndsWith(".prp", StringComparison.OrdinalIgnoreCase) ? "prp"
				: path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase) ? "cfg"
				: path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ? "xml"
				: "other";
			if (family is not ("prp" or "cfg"))
			{
				return;
			}
			string text;
			try
			{
				text = Encoding.UTF8.GetString(source.Read(path));
			}
			catch (Exception)
			{
				return;
			}
			WalkTags(text, (field, value) =>
			{
				if (LooksLikePath(value))
				{
					census.Add(family, field, value, false);
				}
			});
		}

		/// <summary>
		/// Walks the shipped pseudo-XML the way the engine's tree builder does
		/// (<c>PropNode.Parse</c>): a tag whose first character is <c>/</c> closes the current
		/// element, and a leaf closes with <c>&lt;/&gt;</c> or its own name. The path is the open
		/// element stack, so the census reports where a field sits, not only its name.
		/// </summary>
		private static void WalkTags(string text, Action<string, string> visit)
		{
			List<string> stack = new();
			int index = 0;
			while (index < text.Length)
			{
				int open = text.IndexOf('<', index);
				if (open < 0)
				{
					break;
				}
				int close = text.IndexOf('>', open);
				if (close < 0)
				{
					break;
				}
				string tag = text[(open + 1)..close].Trim();
				index = close + 1;
				if (tag.StartsWith('/'))
				{
					if (stack.Count > 0)
					{
						stack.RemoveAt(stack.Count - 1);
					}
					continue;
				}
				int next = text.IndexOf('<', index);
				string value = (next < 0 ? text[index..] : text[index..next]).Trim();
				string path = stack.Count == 0 ? tag : string.Join("/", stack) + "/" + tag;
				if (value.Length > 0)
				{
					visit(path, value);
				}
				if (next >= 0 && text.AsSpan(next).StartsWith("</>", StringComparison.Ordinal))
				{
					index = next + 3;
				}
				else
				{
					stack.Add(tag);
				}
			}
		}
	}

	// ------------------------------------------------------------------ totals

	private sealed class KindTotals
	{
		public int Total { get; private set; }

		public int Resolved { get; private set; }

		public int Unresolved => Total - Resolved;

		public List<string> Samples { get; } = new();

		public void Add(string value, bool resolved)
		{
			Total++;
			if (resolved)
			{
				Resolved++;
			}
			else if (Samples.Count < 5)
			{
				Samples.Add(value);
			}
		}

		public void Add(KindTotals other)
		{
			Total += other.Total;
			Resolved += other.Resolved;
			foreach (string sample in other.Samples)
			{
				if (Samples.Count < 5)
				{
					Samples.Add(sample);
				}
			}
		}
	}

	private sealed class Totals
	{
		public Dictionary<string, KindTotals> Rows { get; } = new(StringComparer.Ordinal);

		/// <summary>Every unresolved (kind, value) with its occurrence count, for the unresolved CSV.</summary>
		public Dictionary<(string Kind, string Value), int> Unresolved { get; } = new();

		public void Add(string kind, KindTotals value)
		{
			if (!Rows.TryGetValue(kind, out KindTotals? totals))
			{
				totals = new KindTotals();
				Rows[kind] = totals;
			}
			totals.Add(value);
		}

		public void NoteUnresolved(string kind, string value)
		{
			Unresolved[(kind, value)] = Unresolved.GetValueOrDefault((kind, value)) + 1;
		}
	}

	/// <summary>Field census: every <c>family|field|extension</c> whose value is a game path.</summary>
	private sealed class Census
	{
		public Dictionary<string, FieldRow> Fields { get; } = new(StringComparer.Ordinal);

		public int UnfollowedOccurrences { get; private set; }

		public void Add(string family, string field, string? value, bool resolved)
		{
			if (value == null || !LooksLikePath(value))
			{
				return;
			}
			string extension = Path.GetExtension(Normalize(value)).ToLowerInvariant();
			string key = $"{family}|{field}|{extension}";
			if (!Fields.TryGetValue(key, out FieldRow? row))
			{
				row = new FieldRow(family, field, extension);
				Fields[key] = row;
			}
			row.Count++;
			if (resolved)
			{
				row.Resolved++;
			}
			if (row.Samples.Count < 3)
			{
				row.Samples.Add(value);
			}
			row.LastFollowed = Followed(family, field, extension, out string? kind, out string? reason);
			row.Kind = kind;
			row.Reason = reason;
			if (!row.LastFollowed)
			{
				UnfollowedOccurrences++;
			}
		}

		public static bool Followed(string family, string field, string extension, out string? kind, out string? reason)
		{
			// A path-specific rule wins: a cloth or animation FileName is a FileName element like any
			// other, but no geometry pass draws it.
			if (family == "cfg" && field.Contains("/Clothes/", StringComparison.OrdinalIgnoreCase))
			{
				kind = null;
				reason = "cloth mesh: counted and reported as a RenderOmission, never drawn (PlacementGraphic.cs:116-121)";
				return false;
			}
			if (family == "cfg" && field.Contains("/Animations/", StringComparison.OrdinalIgnoreCase))
			{
				kind = null;
				reason = "animation clip: named in UndeclaredMeshPaths, never drawn (ObjectConfig.cs:74-81)";
				return false;
			}
			if (family == "cfg" && field.Contains("/Decals/", StringComparison.OrdinalIgnoreCase))
			{
				kind = null;
				reason = "decal config: a DECAL node declares no MODEL, so the placement walk classifies it non-drawable and returns before its materials (PlacementGraphic.cs:122-139)";
				return false;
			}
			if (family == "cfg" && field.Contains("/Lights/", StringComparison.OrdinalIgnoreCase))
			{
				kind = null;
				reason = "light config: a LIGHT node declares no MODEL, so it is classified non-drawable (PlacementGraphic.cs:122-139); the viewer draws no light rig";
				return false;
			}
			string leaf = field;
			int slash = field.LastIndexOf('/');
			if (slash >= 0)
			{
				leaf = field[(slash + 1)..];
			}
			if (FollowedFields.TryGetValue($"{family}|{field}|{extension}", out kind)
				|| FollowedFields.TryGetValue($"{family}|{leaf}|{extension}", out kind))
			{
				reason = null;
				return true;
			}
			foreach ((string candidate, string value) in UnfollowedFields)
			{
				if (candidate.Equals($"{family}|{leaf}", StringComparison.OrdinalIgnoreCase))
				{
					kind = null;
					reason = value;
					return false;
				}
			}
			kind = null;
			reason = "no viewer code path names this field";
			return false;
		}
	}

	private sealed class FieldRow(string family, string field, string extension)
	{
		public string Family { get; } = family;

		public string Field { get; } = field;

		public string Extension { get; } = extension;

		public int Count { get; set; }

		public int Resolved { get; set; }

		public bool LastFollowed { get; set; }

		public string? Kind { get; set; }

		public string? Reason { get; set; }

		public List<string> Samples { get; } = new();
	}

	// ------------------------------------------------------------------ shared pool

	private sealed class FamilyRow(string extension)
	{
		public string Extension { get; } = extension;

		public int Total { get; set; }

		public int OutsideIslands { get; set; }

		public List<string> Samples { get; } = new();
	}

	private static readonly Regex IslandFolder = new(
		@"^(?<folder>.*?/(?:pool/[^/]+|_benchmark)/[^/]+)/",
		RegexOptions.Compiled | RegexOptions.CultureInvariant);

	/// <summary>Counts the whole index by extension and how much of it sits outside every island folder.</summary>
	private static Dictionary<string, FamilyRow> Families(RdaFileSystem index, string[] paths)
	{
		Dictionary<string, FamilyRow> families = new(StringComparer.OrdinalIgnoreCase);
		foreach (string path in paths)
		{
			string extension = Path.GetExtension(path.Replace('|', '/'));
			if (extension.Length == 0)
			{
				continue;
			}
			extension = extension.ToLowerInvariant();
			if (!families.TryGetValue(extension, out FamilyRow? row))
			{
				row = new FamilyRow(extension);
				families[extension] = row;
			}
			row.Total++;
			if (!IslandFolder.IsMatch(path))
			{
				row.OutsideIslands++;
				if (row.Samples.Count < 3)
				{
					row.Samples.Add(path);
				}
			}
		}
		_ = index;
		return families;
	}

	// ------------------------------------------------------------------ report

	private static string Report(
		int islands,
		int audited,
		List<string> failures,
		Totals totals,
		Census census,
		Dictionary<string, FamilyRow> families,
		List<(string Path, bool Resolved)> engineInputs)
	{
		StringBuilder text = new();
		text.AppendLine("# Island shared-asset reference audit");
		text.AppendLine();
		text.AppendLine($"- islands in the index: {islands:N0}");
		text.AppendLine($"- audited: {audited:N0}");
		text.AppendLine($"- failed: {failures.Count:N0}");
		text.AppendLine($"- run: `dotnet src/IslandEditor.Sequence/bin/Debug/net10.0/SequenceCore.dll --island-refs \"<game>\" <out.csv>`");
		text.AppendLine();
		text.AppendLine("## 1. References a viewer code path resolves");
		text.AppendLine();
		text.AppendLine("Counted per island as distinct declared paths. `unresolved` is what the viewer's own");
		text.AppendLine("resolver would not find; the failure column says whether that prints a classified line.");
		text.AppendLine();
		text.AppendLine("| kind | document | field | resolver | failure | references | resolved | unresolved |");
		text.AppendLine("|---|---|---|---|---|---:|---:|---:|");
		foreach ((string kind, KindTotals value) in totals.Rows.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			if (!Kinds.TryGetValue(kind, out KindInfo? info))
			{
				continue;
			}
			text.AppendLine($"| `{kind}` | {info.Document} | `{info.Field}` | {info.Resolver} | {info.Failure} | {value.Total:N0} | {value.Resolved:N0} | {value.Unresolved:N0} |");
		}
		text.AppendLine();
		text.AppendLine("### Unresolved samples");
		text.AppendLine();
		foreach ((string kind, KindTotals value) in totals.Rows.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			if (value.Unresolved == 0)
			{
				continue;
			}
			text.AppendLine($"- `{kind}` ({value.Unresolved:N0}): {string.Join(" · ", value.Samples.Select(sample => $"`{sample}`"))}");
		}
		text.AppendLine();
		text.AppendLine("## 2. Every field that names a file");
		text.AppendLine();
		text.AppendLine("`followed` is decided from the code, not from a path match: a field is followed only when a");
		text.AppendLine("reader names it. An unfollowed field is a gap even when the file exists.");
		text.AppendLine();
		text.AppendLine("| family | field | ext | occurrences | followed | evidence / reason |");
		text.AppendLine("|---|---|---|---:|---|---|");
		foreach (FieldRow row in census.Fields.Values.OrderByDescending(row => row.Count).ThenBy(row => row.Family, StringComparer.Ordinal).ThenBy(row => row.Field, StringComparer.Ordinal))
		{
			string evidence = row.LastFollowed
				? (row.Kind != null && Kinds.TryGetValue(row.Kind, out KindInfo? info) ? $"yes: {info.Resolver}" : "yes")
				: $"**no**: {row.Reason}";
			text.AppendLine($"| {row.Family} | `{row.Field}` | {row.Extension} | {row.Count:N0} | {(row.LastFollowed ? "yes" : "no")} | {evidence} |");
		}
		text.AppendLine();
		text.AppendLine("## 3. Shared pool families");
		text.AppendLine();
		text.AppendLine("`referenced` means a followed reference kind resolved at least one file with that extension");
		text.AppendLine("during this run. `outside` is the part of the family that no island folder contains.");
		text.AppendLine();
		text.AppendLine("| ext | files | outside island folders | referenced by a followed kind | classification | sample outside an island |");
		text.AppendLine("|---|---:|---:|---|---|---|");
		foreach (FamilyRow row in families.Values.OrderByDescending(row => row.Total).ThenBy(row => row.Extension, StringComparer.Ordinal))
		{
			if (row.Total < 100 && !FamilyVerdict.ContainsKey(row.Extension))
			{
				continue;
			}
			string verdict = FamilyVerdict.TryGetValue(row.Extension, out string? known)
				? known
				: ReferencedExtensions.Contains(row.Extension) ? "referenced: read by a followed kind" : "**not referenced by any followed kind**";
			string sample = row.Samples.Count > 0 ? $"`{row.Samples[0]}`" : "";
			text.AppendLine($"| {row.Extension} | {row.Total:N0} | {row.OutsideIslands:N0} | {(ReferencedExtensions.Contains(row.Extension) ? "yes" : "no")} | {verdict} | {sample} |");
		}
		text.AppendLine();
		text.AppendLine("## 4. Declared engine inputs");
		text.AppendLine();
		text.AppendLine("`GameEngineTextureSet` is the profile's own list of engine textures (`GameEngineTextureSet.cs:5-52`).");
		text.AppendLine("Nothing in the viewer resolves this list. Blue noise is handled separately by");
		text.AppendLine("`IslandRenderDependencies.BlueNoisePath` (`ShippedPost.cs:153-179`); it is not a member of this");
		text.AppendLine("list in the Anno 1800 profile. Three of the five entries name an authoring `.psd`/`.png` and are");
		text.AppendLine("not present in the index under that name at all.");
		text.AppendLine();
		text.AppendLine("| path | present in the index | read by a render path |");
		text.AppendLine("|---|---|---|");
		foreach ((string path, bool resolved) in engineInputs)
		{
			bool blueNoise = string.Equals(path, IslandRenderDependencies.BlueNoisePath, StringComparison.OrdinalIgnoreCase);
			text.AppendLine($"| `{path}` | {(resolved ? "yes" : "no")} | {(blueNoise ? "yes (IslandRenderDependencies.BlueNoisePath / ShippedPost.cs:153-179)" : "**no**")} |");
		}
		text.AppendLine();
		text.AppendLine("`data/config/engine/posteffects/post/default.pfx` is likewise cited by the ported post chain");
		text.AppendLine("(Dx12Viewer.cs:1871-1900) and never read at run time.");
		text.AppendLine();
		if (failures.Count > 0)
		{
			text.AppendLine("## 5. Failed islands");
			text.AppendLine();
			foreach (string failure in failures)
			{
				text.AppendLine($"- {failure.Replace('\t', ' ')}");
			}
		}
		return text.ToString();
	}

	// ------------------------------------------------------------------ helpers

	private static string Normalize(string path) => path.Replace('\\', '/').Trim();

	private static string Stem(string path)
	{
		string normalized = Normalize(path);
		int dot = normalized.LastIndexOf('.');
		int slash = normalized.LastIndexOf('/');
		return dot > slash ? normalized[..dot] : normalized;
	}

	/// <summary>The archive stores the global ambient document in lower case; the name is mixed case.</summary>
	private static string LowerLeaf(string path)
	{
		int slash = path.LastIndexOf('/');
		return slash < 0 ? path.ToLowerInvariant() : path[..(slash + 1)] + path[(slash + 1)..].ToLowerInvariant();
	}

	private static bool LooksLikePath(string value)
	{
		if (value.Length < 5 || value.Length > 512)
		{
			return false;
		}
		string text = value.Trim();
		if (text.Contains('<') || text.Contains('>') || text.Contains(' ') || text.Contains('\t'))
		{
			return false;
		}
		int dot = text.LastIndexOf('.');
		if (dot <= 0 || text.Length - dot is < 2 or > 7)
		{
			return false;
		}
		string extension = text[dot..].ToLowerInvariant();
		return extension is ".rdm" or ".prp" or ".cfg" or ".brp" or ".psd" or ".png" or ".dds" or ".tga"
			or ".bmp" or ".jpg" or ".jpeg" or ".xml" or ".wem" or ".ifo" or ".a7m" or ".a7me"
			or ".bfg" or ".fc" or ".fxo" or ".tmc" or ".ctt" or ".a7minfo";
	}

	/// <summary>Value of a leaf in the game's <c>&lt;Name&gt;value&lt;/&gt;</c> XML dialect.</summary>
	private static string? TagValue(string text, string name)
	{
		Match match = Regex.Match(
			text,
			"<" + Regex.Escape(name) + ">\\s*([^<]*?)\\s*(?:</>|</" + Regex.Escape(name) + ">)",
			RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return null;
		}
		string value = match.Groups[1].Value.Trim();
		return value.Length == 0 ? null : value;
	}

	/// <summary>Text in a FileDB document is UTF-16LE when every second byte is zero, else UTF-8.</summary>
	private static string? Decode(byte[] bytes)
	{
		if (bytes.Length >= 2 && bytes.Length % 2 == 0)
		{
			bool wide = true;
			for (int i = 1; i < bytes.Length; i += 2)
			{
				if (bytes[i] != 0)
				{
					wide = false;
					break;
				}
			}
			if (wide)
			{
				string text = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
				return text.Length == 0 ? null : text;
			}
		}
		string narrow = Encoding.UTF8.GetString(bytes).TrimEnd('\0');
		return narrow.Length == 0 ? null : narrow;
	}
}
