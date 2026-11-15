using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Core.Models;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
	// ------------------------------------------------------------------ per island

	private sealed partial class IslandRun(string island, GameProfile profile, IGameDataSource source, Totals totals, Census census)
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
