namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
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
				reason = "cloth mesh: drawn at rest by the compiled cloth pass (Dx12Viewer.ShippedCloth); the simulation is the RenderOmission";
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
}
