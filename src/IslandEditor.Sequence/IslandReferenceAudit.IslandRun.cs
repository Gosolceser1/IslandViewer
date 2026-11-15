using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Core.Models;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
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
}
