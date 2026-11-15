namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
	private sealed partial class IslandRun
	{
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
	}
}
