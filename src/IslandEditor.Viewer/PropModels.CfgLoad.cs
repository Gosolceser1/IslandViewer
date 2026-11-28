using System.Text.RegularExpressions;
using IslandEditor.Formats;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

public sealed partial class PropScene
{
	/// <summary>
	/// One Anno 117 <c>.cfg</c> prop document resolved into draw models. The document names the
	/// authoring <c>.fbx</c>; its cooked mesh is the same-stem sibling <c>.rdm</c>, and each
	/// MODEL/DECAL part carries its own transform (see <see cref="PlacementGraphic"/>). The caller
	/// keeps the per-file slot contract: model <c>i</c> of the PropGrid points at the document, and
	/// every extra part model is appended after all files.
	/// </summary>
	private sealed record CfgDocumentLoad(
		List<PropModel> Models,
		List<CfgPartSlot> Slots,
		List<string> Unresolved,
		List<string> MissingMeshes,
		List<string> MaterialIndexOutOfRange,
		CfgDocumentCounters Counters);

	private sealed record CfgDocumentCounters(
		int Parts,
		int Meshes,
		int FbxReferences,
		int FbxResolved,
		int FbxMissing,
		int DecalParts,
		int NestedParts,
		int InvisibleParts,
		int CutoutParts,
		int NoUvParts,
		int UntexturedParts,
		int LevelMeshes,
		int DiffuseBound,
		int DiffuseMissing,
		int NormalBound,
		int MetallicBound);

	private static CfgDocumentLoad LoadCfgDocument(
		IGameDataSource source,
		string declared,
		string descriptorPath,
		int fileIndex,
		HashSet<string> reportedCfgMesh)
	{
		int cfgParts = 0;
		int meshes = 0;
		int cfgFbxReferences = 0;
		int cfgFbxResolved = 0;
		int cfgFbxMissing = 0;
		int cfgDecalParts = 0;
		int cfgNestedParts = 0;
		int cfgInvisibleParts = 0;
		int cfgCutoutParts = 0;
		int cfgNoUvParts = 0;
		int cfgUntexturedParts = 0;
		int cfgLevelMeshes = 0;
		int cfgDiffuseBound = 0;
		int cfgDiffuseMissing = 0;
		int cfgNormalBound = 0;
		int cfgMetallicBound = 0;
		List<string> unresolved = new();
		List<string> missingMesh = new();
		List<string> materialIndexOutOfRange = new();
		// Anno 117 ships its PropGrid prop documents as <prop>.cfg — the same object config the
		// placement path reads — and Anno 1800 ships none (0 of its 94 prop files, 0 of its 7,927
		// object configs is reached here), so this branch is the 117 path and leaves 1800 alone.
		//
		// The document's MODEL <FileName> is the authoring .fbx, whose cooked mesh is the
		// same-stem sibling .rdm (LodSibling). The walk is PlacementGraphic's, so a document
		// that composes [[FILE]]/[[PROP]] children or a Terrain DECAL reaches the same parts the
		// placement path would draw, with the transform the document authors for each part.
		byte[] cfgBytes = source.Read(descriptorPath);
		if (ObjectConfigFormat.Detect(cfgBytes, out _) == ObjectConfigContainer.XmlText)
		{
			string cfgText = ObjectConfigFormat.DecodeXmlText(cfgBytes);
			foreach (Match meshReference in Regex.Matches(cfgText, "<FileName>([^<]+)</FileName>", RegexOptions.CultureInvariant))
			{
				string named = meshReference.Groups[1].Value.Replace('\\', '/').Trim();
				if (!named.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				cfgFbxReferences++;
				if (source.TryFind(named[..^4] + ".rdm", out _))
				{
					cfgFbxResolved++;
				}
				else
				{
					cfgFbxMissing++;
					// Named once per process: a prop document shared by many islands must not
					// repeat the miss on each island's load.
					if (reportedCfgMesh.Add(named))
					{
						missingMesh.Add($"{named}: the .cfg names the authoring .fbx and this install holds no same-stem sibling {named[..^4]}.rdm; the cooked mesh is not shipped for this part, so it is not drawn (no other file is substituted)");
					}
				}
			}
		}
		PlacementGraphic graphic = PlacementGraphic.Resolve(source, descriptorPath);
		foreach (string line in graphic.Missing)
		{
			if (line.Contains(": ", StringComparison.Ordinal))
			{
				unresolved.Add($"{descriptorPath}: {line}");
			}
			else
			{
				missingMesh.Add($"{line}: named by {descriptorPath}, which this data source does not hold");
			}
		}
		List<PropModel> docModels = new();
		List<CfgPartSlot> docSlots = new();
		foreach (PlacementPart part in graphic.Parts)
		{
			cfgParts++;
			if (part.InvisibleAtStart)
			{
				// The document's COLOR_TRANSFORM starts it invisible; the sequence that fades it
				// in is runtime state the viewer does not simulate (same rule as the placement path).
				cfgInvisibleParts++;
				continue;
			}
			if (part.FromProp)
			{
				cfgNestedParts++;
			}
			RdmMesh? partMesh;
			string partError;
			if (part.DecalGrid is { } decalGrid)
			{
				partMesh = DecalMesh.Build(decalGrid.Columns, decalGrid.Rows);
				partError = "";
				cfgDecalParts++;
			}
			else if (source.TryFind(part.MeshPath, out _))
			{
				partMesh = RdmMesh.Read(source.Read(part.MeshPath), part.MeshPath, out partError);
			}
			else
			{
				partMesh = null;
				partError = "";
			}
			if (partMesh == null)
			{
				if (partError.Length > 0)
				{
					unresolved.Add($"{part.MeshPath}: {partError}");
				}
				continue;
			}
			if (part.DecalGrid == null)
			{
				meshes++;
			}
			// The same per-material split the placement path applies: a .rdm whose meshInfo
			// instances bind different materials becomes one draw model per material.
			foreach (IGrouping<int, RdmMesh.RdmMeshInstance> group in partMesh.Instances.GroupBy(instance => instance.MaterialIndex))
			{
				ObjectMaterial cfgMaterial = part.Materials.Count == 0
					? ObjectConfig.DefaultMaterial
					: group.Key >= 0 && group.Key < part.Materials.Count
						? part.Materials[group.Key]
						: part.Materials[0];
				if (part.Materials.Count > 0 && (group.Key < 0 || group.Key >= part.Materials.Count))
				{
					materialIndexOutOfRange.Add(
						$"{part.MeshPath}: mesh instance material index {group.Key} but the part declares {part.Materials.Count} material(s); Materials[0] used");
				}
				if (cfgMaterial.Cutout)
				{
					cfgCutoutParts++;
					continue;
				}
				if (!partMesh.HasUv)
				{
					cfgNoUvParts++;
					continue;
				}
				if (cfgMaterial.DiffusePath == null && cfgMaterial.NormalPath.Length == 0 && cfgMaterial.MetallicPath.Length == 0
					&& !cfgMaterial.NormalEnabled && !cfgMaterial.MetallicEnabled)
				{
					cfgUntexturedParts++;
					continue;
				}
				string? cfgDiffuse = cfgMaterial.DiffuseEnabled ? ResolveTexture(source, cfgMaterial.DiffusePath) : null;
				string? cfgNormal = cfgMaterial.NormalEnabled ? ResolveTexture(source, cfgMaterial.NormalPath) : null;
				string? cfgMetallic = cfgMaterial.MetallicEnabled && cfgMaterial.MetallicPath.Length > 0 ? ResolveTexture(source, cfgMaterial.MetallicPath) : null;
				if (cfgMaterial.DiffuseEnabled)
				{
					if (cfgDiffuse != null) cfgDiffuseBound++; else if (cfgMaterial.DiffusePath != null) cfgDiffuseMissing++;
				}
				if (cfgNormal != null) cfgNormalBound++;
				if (cfgMetallic != null) cfgMetallicBound++;
				RdmMesh?[]? levels = part.DecalGrid != null
					? null
					: ReadLevelMeshes(source, part.MeshPath, level => SliceForMaterial(level, group.Key), CfgLevelPath);
				cfgLevelMeshes += levels?.Count(level => level != null) ?? 0;
				docModels.Add(new PropModel
				{
					DeclaredPath = declared,
					DescriptorPath = descriptorPath,
					PropDescriptorPath = part.PropDescriptorPath,
					// A .cfg MODEL part has no <Type>; "Decal" is the walker's marker for a
					// generated terrain decal grid (the same value the placement path passes).
					Type = part.Type,
					AlwaysVisible = part.AlwaysVisible,
					TypeFromPropDocument = part.Type.Length != 0,
					Mesh = SliceForMaterial(partMesh, group.Key)!,
					LevelMeshes = levels,
					LevelPaths = levels == null ? null : LevelPathList(part.MeshPath, CfgLevelPath),
					Material = CfgMaterial(cfgMaterial, part.Type),
					DiffusePath = cfgDiffuse,
					NormalPath = cfgNormal,
					MetallicPath = cfgMetallic,
					UseTerrainTint = part.UseTerrainTint,
					BoostTerrainTint = part.BoostTerrainTint,
					TerrainDecal = part.DecalGrid != null,
				});
				docSlots.Add(new CfgPartSlot(fileIndex, part.Offset, part.Rotation, part.Scale));
			}
		}
		return new CfgDocumentLoad(
			docModels,
			docSlots,
			unresolved,
			missingMesh,
			materialIndexOutOfRange,
			new CfgDocumentCounters(
				cfgParts,
				meshes,
				cfgFbxReferences,
				cfgFbxResolved,
				cfgFbxMissing,
				cfgDecalParts,
				cfgNestedParts,
				cfgInvisibleParts,
				cfgCutoutParts,
				cfgNoUvParts,
				cfgUntexturedParts,
				cfgLevelMeshes,
				cfgDiffuseBound,
				cfgDiffuseMissing,
				cfgNormalBound,
				cfgMetallicBound));
	}
}
