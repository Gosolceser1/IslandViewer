using IslandEditor.Core.Models;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
	private sealed partial class IslandRun
	{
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

	}
}
