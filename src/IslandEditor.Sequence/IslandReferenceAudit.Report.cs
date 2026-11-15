using System.Text;

namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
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

}
