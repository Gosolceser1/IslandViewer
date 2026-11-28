using IslandEditor.Core.Games;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800: what the engine's vegetation scatter (<c>data/shaders/fx/prop_generate.fx</c>, driven per 8-WS chunk by
/// <c>FUN_141f028c0</c>) needs from the island's documents. The GPU pass runs in
/// <c>Dx12Viewer.ShippedPropGenerate.cs</c>; this record only carries the shipped inputs to it.
/// </summary>
/// <param name="Set">The island's <c>VegetationPropSetName</c> set, read by <see cref="PropSetDocument"/>.</param>
/// <param name="SectionModels">Per section (engine order Large/Medium/Small), per <c>&lt;Prop&gt;</c>: the index into
/// <see cref="PropScene.Models"/> of that prop's <c>.prp</c>, loaded by the same path as a <c>PropGrid/FileNames</c> entry, or -1.</param>
/// <param name="StaticPropInstances">Instances <c>[0, n)</c> of <see cref="PropScene.Instances"/> are the island's
/// <c>PropGrid/Instances</c> - the placed props whose bounds build the density map (<c>FUN_141f028c0</c>, chunk list
/// <c>propGrid+0x1f8</c>). Later instances (the <c>.tmc</c> GroundObjects, the AreaManager placements) are not in it.</param>
/// <param name="Materials">The island's material set, in document order: the <c>&lt;GroundType&gt;</c> of each material.</param>
public sealed record VegetationScatterInput(
	PropSetDocument Set,
	IReadOnlyList<IReadOnlyList<int>> SectionModels,
	int StaticPropInstances,
	IReadOnlyList<IslandMaterial> Materials,
	string? MaterialSetName);

public sealed partial class PropScene
{
	/// <summary>The scatter's shipped inputs, or null when the island selects no readable vegetation set.</summary>
	public VegetationScatterInput? Scatter { get; init; }

	/// <summary>
	/// Appends every <c>&lt;Prop&gt;&lt;FileName&gt;</c> of the island's vegetation set to the prop file list, so the
	/// set's <c>.prp</c> files load through the same <see cref="LoadPrpDocument"/> path as the PropGrid's own
	/// <c>FileNames</c> (the engine instantiates a generated record with the prop record's <c>FileName</c>,
	/// <c>0x141e03950</c> +0x00). A file already in the list is reused; a file whose descriptor does not resolve is not
	/// appended (it would only add an unresolved PropGrid entry) and is printed here, and a record that picks it is
	/// dropped and counted by the scatter.
	/// </summary>
	private static IslandScene AddVegetationFiles(IslandScene scene, IGameDataSource source, out List<List<int>>? sectionFiles)
	{
		sectionFiles = null;
		if (scene.Vegetation.Set is not { } set)
		{
			return scene;
		}
		List<string> files = new(scene.PropFiles);
		Dictionary<string, int> index = new(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < files.Count; i++)
		{
			index.TryAdd(files[i].Replace('\\', '/'), i);
		}
		sectionFiles = [];
		int added = 0, reused = 0, missing = 0, unnamed = 0;
		HashSet<string> reportedMissing = new(StringComparer.OrdinalIgnoreCase);
		foreach (PropSetSection section in set.Sections)
		{
			List<int> models = [];
			foreach (PropSetProp prop in section.Props)
			{
				if (string.IsNullOrEmpty(prop.FileName))
				{
					models.Add(-1);
					unnamed++;
					continue;
				}
				string key = prop.FileName.Replace('\\', '/');
				if (index.TryGetValue(key, out int existing))
				{
					models.Add(existing);
					reused++;
					continue;
				}
				if (ResolveDescriptor(source, key, out string reason) == null)
				{
					models.Add(-1);
					missing++;
					if (reportedMissing.Add(key))
					{
						Log.NotFound("NF-PROP-GENERATE", "prop-set-file:" + key, $"vegetation set '{set.Name}' {section.Name}: <FileName> {key} ({reason}); a generated record that picks this prop is dropped");
					}
					continue;
				}
				int at = files.Count;
				files.Add(key);
				index[key] = at;
				models.Add(at);
				added++;
			}
			sectionFiles.Add(models);
		}
		Console.WriteLine($"props    vegetation set '{set.Name}': {added} .prp file(s) appended to the prop file list for the scatter, {reused} already named by the PropGrid, {missing} NOT FOUND, {unnamed} <Prop> without <FileName>");
		return scene with { PropFiles = files };
	}
}
