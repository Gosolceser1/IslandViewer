using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Formats;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// A placement's drawable parts: the shipped graphics chain followed from its <c>.cfg</c> to every
/// mesh it declares, each with its own material and its local transform.
///
/// <code>
/// assets.xml -> &lt;cfg&gt;  MODEL   /FileName        + Materials/MATERIAL
///                    │        └ Transformer/Config ORIENTATION_TRANSFORM (Position, Rotation, Scale)
///                    └ PROPCONTAINER/PROP /FileName -> &lt;prp&gt; /MeshFileName + Material
///                                                    (Position, Rotation quaternion, Scale)
/// </code>
///
/// <para>
/// Nothing here is inferred. The <c>MODEL</c> and <c>PROP</c> node names, the
/// <c>&lt;FileName&gt;</c>/<c>&lt;MeshFileName&gt;</c> keys and the container transform fields are the
/// engine's own (the same reader the prop path uses, docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §3). A
/// <c>PROPCONTAINER</c> holds props the engine spawns at that local transform, so the viewer composes
/// it with the placement's own position and yaw instead of drawing the prop mesh at the parent's
/// origin.
/// </para>
///
/// <para>
/// <b>What is deliberately not followed.</b> A config also names <c>anim/*.rdm</c> animation clips and
/// <c>*_cloth.rdm</c> cloth meshes. They are not geometry the object draws in one pose, so they are
/// counted and reported, never drawn.
/// </para>
/// </summary>
public sealed class PlacementGraphic
{
	// No fixed nesting depth: a depth of 4 copied from the reference preview (desktopmodels.py
	// MAX_DEPTH) is not game data. The walk is bounded by a cycle check on the current PROP/FILE
	// chain, so any shipped depth is followed and a real cycle is reported.

	/// <summary>Sibling PROPs that repeat a file already listed by the same config (see Walk).</summary>
	internal static int RepeatedSiblingProps;
	internal static string? RepeatedSiblingExample;

	public required IReadOnlyList<PlacementPart> Parts { get; init; }

	/// <summary>Configs or meshes the chain names that this data source does not carry.</summary>
	public required IReadOnlyList<string> Missing { get; init; }

	/// <summary>
	/// MODEL/CLOTH/FILE/PROP entries the chain names that a placed object does not draw, each as
	/// <c>"KIND path: reason"</c> (<see cref="ParticleGate"/>'s mesh rule: VISIBILITY/DAMAGE/BONELINK/OBJECTLINK).
	/// </summary>
	public IReadOnlyList<string> Held { get; init; } = [];

	public static PlacementGraphic Resolve(IGameDataSource source, string configPath) => Resolve(source, configPath, ParticleGate.ObjectState.Placed);

	/// <summary>The chain for one placement's state: entries its transformers rule out for that state are held back.</summary>
	public static PlacementGraphic Resolve(IGameDataSource source, string configPath, ParticleGate.ObjectState state)
	{
		List<PlacementPart> parts = new();
		List<string> missing = new();
		List<string> held = new();
		HashSet<string> visited = new(StringComparer.OrdinalIgnoreCase) { configPath };
		Walk(source, configPath, 0, Vector3.Zero, Quaternion.Identity, Vector3.One, false, parts, missing, visited, held, state);
		return new PlacementGraphic { Parts = parts, Missing = missing, Held = held };
	}

	private static readonly HashSet<string> ReportedNonDrawable = new(StringComparer.OrdinalIgnoreCase);
	
	private static readonly HashSet<string> ReportedLodFallbacks = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// A <c>.cfg</c> MODEL names one LOD (<c>..._lodN.rdm</c>). Some shipped configs name a level the
	/// install does not hold (the DLC06 fortress <c>fortress_square_01_02.cfg</c> names
	/// <c>..._lod0.rdm</c>, while only <c>_lod1</c>..<c>_lod4</c> ship). The engine picks a shipped
	/// level at runtime; the rule was not recovered, so the next shipped sibling is used and the
	/// substitution is printed instead of silently dropping the object.
	/// </summary>
	private static string ResolveLodSibling(IGameDataSource source, string path, string configPath)
	{
		string resolved = LodSibling.Resolve(source, path);
		if (string.Equals(resolved, path, StringComparison.OrdinalIgnoreCase))
		{
			return path;
		}
		if (path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
		{
			// Anno 117 names the authoring .fbx; the cooked mesh is the same-stem sibling .rdm. That is
			// the shipped naming rule, not a level substitution, so it is reported once as the rule
			// instead of once per document as an omission. Anno 1800 names .rdm and never reaches here.
			ReportFbxMeshRuleOnce();
			return resolved;
		}
		lock (ReportedLodFallbacks)
		{
			if (ReportedLodFallbacks.Add(path))
			{
				Log.Omission("RO-PLACEMENT", "placement.lod",
					$"placement LOD: {configPath} names {path}, which this data source does not hold; drawing the shipped sibling {resolved} (the MODEL's LOD ladder has no such level; the engine's level-selection rule was not recovered)");
			}
		}
		return resolved;
	}

	private static bool _fbxMeshRuleReported;

	/// <summary>
	/// One line per process for the 117 mesh naming rule (<c>.fbx</c> → sibling <c>.rdm</c>), measured
	/// over the shipped archive: 481 of 481 <c>.fbx</c> references in the 603 prop documents the 145
	/// islands' PropGrids name resolve to a same-stem <c>.rdm</c>, and none of them ships
	/// <c>_lod0.rdm</c>. The rule lives in <see cref="LodSibling"/> so the PropGrid and placement paths
	/// resolve a document identically.
	/// </summary>
	private static void ReportFbxMeshRuleOnce()
	{
		if (_fbxMeshRuleReported)
		{
			return;
		}
		_fbxMeshRuleReported = true;
		Log.Info("prop.fbx",
			"prop mesh: an Anno 117 .cfg MODEL names the authoring .fbx and the cooked mesh is the same directory, same stem, extension .rdm (481/481 references measured over the shipped 117 archive; no _lod0.rdm ships); an Anno 1800 .cfg names the .rdm directly and is unchanged");
	}

	private static void Walk(
		IGameDataSource source,
		string path,
		int depth,
		Vector3 offset,
		Quaternion rotation,
		Vector3 scale,
		bool fromProp,
		List<PlacementPart> parts,
		List<string> missing,
		HashSet<string> visited,
		List<string> held,
		ParticleGate.ObjectState state)
	{
		if (!source.TryFind(path, out _))
		{
			missing.Add(path);
			return;
		}
		// The container is decided from the bytes (ObjectConfigFormat.Detect), not from the extension:
		// both installs ship .cfg as the engine's pseudo-XML text, and a .brp is a FileDB document.
		byte[] bytes = source.Read(path);

		if (path.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
		{
			// A .prp is the same pseudo-XML dialect; a FileDB .prp is not a descriptor this reader can
			// read, and is reported instead of being regexed as text.
			if (ObjectConfigFormat.Detect(bytes, out string prpReason) != ObjectConfigContainer.XmlText)
			{
				missing.Add($"{path}: {prpReason}");
				return;
			}
			string text = Encoding.UTF8.GetString(bytes);
			// A .prp carries one display mesh and its own material set (PropDescriptor).
			PropDescriptor? descriptor = PropDescriptor.Read(text, path, out string descriptorError);
			if (descriptor == null)
			{
				missing.Add($"{path}: {descriptorError}");
				return;
			}
			parts.Add(new PlacementPart(
				descriptor.MeshFileName,
				// Every material, in document order: the .rdm's mesh instance selects one by index,
				// the same rule the PropGrid and .cfg paths use. Passing only Materials[0] silently
				// painted a multi-material prop with its first material.
				descriptor.Materials.Select(material => FromPropMaterial(material, descriptor.Type)).ToList(),
				offset,
				rotation,
				scale,
				false,
				fromProp,
				descriptor.Type)
			{
				AlwaysVisible = descriptor.AlwaysVisible,
				// The shipped material set, kept whole. The ObjectMaterial list above is the
				// .cfg-shaped projection, which cannot carry DOUBLE_SIDED, cShadowAlphaRef,
				// ENABLE_TERRAIN_MATERIAL, cTerrainTexRepetition, cNormalSkirtHeight,
				// cUseTerrainGrit or cAdaptToTerrainNormal; PropModels binds this list so a .prp
				// shades as it does on the PropGrid path. A .cfg part leaves it null.
				PropSourceMaterials = descriptor.Materials,
				// The .prp <Colors> palette: one entry per instance is the engine's colour in
				// data3.x (functions_prop.fxh:101-110; prop_plant.fx:404).
				Colors = descriptor.Colors,
				// prop_terrain.fx:67-73 gates the island tint multiply on USE_TERRAIN_TINT, a
				// descriptor-level switch (<Type>Terrain</Type> with no material authoring
				// <USE_TERRAIN_TINT>0</>), so it is carried beside the material list. A .cfg part
				// has no descriptor and leaves it false.
				UseTerrainTint = descriptor.UseTerrainTint,
				BoostTerrainTint = descriptor.BoostTerrainTint,
				// The document this part's <Type>, material record and effect defines come from. The
				// part is reached through a PROPCONTAINER/PROP of the placement's own .cfg, so that
				// path (not the .cfg) is what a shipped-effect resolver has to read.
				PropDescriptorPath = path,
			});
			return;
		}

		// The models' .rdm bytes let a BONELINK_TRANSFORM entry sit on its bone's rest pose (RdmSkeleton).
		ObjectConfig? config = ObjectConfig.Read(bytes, path, out string error, mesh => source.TryFind(mesh, out _) ? source.Read(mesh) : null);
		if (config == null)
		{
			missing.Add($"{path}: {error}");
			return;
		}
		if (config.ClothCount > 0)
		{
			// CLOTH names a .rdm; the compiled cloth.fx Default pass draws it at its authored rest shape (Dx12Viewer.ShippedCloth).
			Console.WriteLine($"RenderOmission  placement cloth: {path} has {config.ClothCount} CLOTH node(s), drawn by the compiled cloth pass at their rest pose; the cloth simulation (wind, gravity, collision) is not advanced");
		}
		if (config.NonDrawableType != null
			&& config.Models.Count == 0
			&& config.Files.Count == 0
			&& config.Props.Count == 0
			&& config.ClothCount == 0
			&& config.Decals.Count == 0)
		{
			// DECAL/LIGHT/PARTICLE/AUDIO configs declare no mesh on purpose. They are not a lost
			// reference and must not be counted as one. Printed once per config path: a street
			// lamp placed 47 times is one omission, not 47.
			lock (ReportedNonDrawable)
			{
				if (ReportedNonDrawable.Add(path))
				{
					Console.WriteLine($"RenderOmission  placement non-drawable config: {path} is {config.NonDrawableType} and declares no mesh");
				}
			}
			return;
		}
		foreach (ObjectModel model in config.Models)
		{
			if (model.Gate?.Evaluate(state) is { } modelGate)
			{
				held.Add($"MODEL {model.FileName}: {modelGate}");
				continue;
			}
			// A MODEL may carry its own <Transformer><ConfigType>ORIENTATION_TRANSFORM</ConfigType>
			// node; when it does not, ObjectConfig returns the identity and this is the parent's
			// transform unchanged.
			Vector3 local = Vector3.Transform(model.Position * scale, rotation);
			// Row-vector composition: the engine's matrix is part.LocalTransform * parent, i.e.
			// R_model * R_parent, not R_parent * R_model. Reversing it misorients nested
			// PROPCONTAINER parts. The offset still applies the parent rotation to the child
			// position (offset + R_parent(model.Position * parentScale)).
			parts.Add(new PlacementPart(
				ResolveLodSibling(source, model.FileName, path),
				model.Materials,
				offset + local,
				Quaternion.Normalize(model.Rotation * rotation),
				scale * model.Scale,
				model.InvisibleAtStart,
				fromProp,
				""));
		}
		foreach (ObjectDecal decal in config.Decals)
		{
			if (DecalMesh.GridFor(decal.ExtentX, decal.ExtentZ) is not { } grid)
			{
				missing.Add($"{path}: DECAL extents {decal.ExtentX} x {decal.ExtentZ}: the engine builds no mesh for this size (FUN_141e6a490)");
				continue;
			}
			Vector3 local = Vector3.Transform(decal.Position * scale, rotation);
			// The unit grid spans twice the shipped half extents; the height comes from the terrain, so y stays 1.
			parts.Add(new PlacementPart(
				DecalMesh.PathFor(grid.Columns, grid.Rows),
				decal.Materials,
				offset + local,
				Quaternion.Normalize(decal.Rotation * rotation),
				scale * decal.Scale * new Vector3(decal.ExtentX * 2f, 1f, decal.ExtentZ * 2f),
				false,
				fromProp,
				"Decal")
			{
				DecalGrid = grid,
				DecalExtents = new Vector2(decal.ExtentX, decal.ExtentZ),
			});
		}
		if (config.Props.Count == 0 && config.Files.Count == 0)
		{
			return;
		}
		foreach (ObjectFile file in config.Files)
		{
			if (file.Gate?.Evaluate(state) is { } fileGate)
			{
				held.Add($"FILE {file.FileName}: {fileGate}");
				continue;
			}
			if (!visited.Add(file.FileName))
			{
				missing.Add($"{path}: FILE {file.FileName} is already on this chain (cycle); not followed again");
				continue;
			}
			Vector3 local = Vector3.Transform(file.Position * scale, rotation);
			Walk(source, file.FileName, depth + 1, offset + local, Quaternion.Normalize(file.Rotation * rotation), scale * file.Scale, fromProp, parts, missing, visited, held, state);
			visited.Remove(file.FileName);
		}
		var siblings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (ObjectProp prop in config.Props)
		{
			if (prop.Gate?.Evaluate(state) is { } propGate)
			{
				held.Add($"PROP {prop.FileName}: {propGate}");
				continue;
			}
			if (!siblings.Add(prop.FileName))
			{
				// Evidence for the 2026-11-07 fix: the old whole-placement `visited` set dropped every
				// repeat of a sibling PROP. Counted and one example kept for the log.
				Interlocked.Increment(ref RepeatedSiblingProps);
				RepeatedSiblingExample ??= $"{path} lists {prop.FileName} more than once (this copy at {prop.Position})";
			}
			if (!visited.Add(prop.FileName))
			{
				missing.Add($"{path}: PROP {prop.FileName} is already on this chain (cycle); not followed again");
				continue;
			}
			// The container transform is local to the object it sits in: rotate its position by the
			// parent's rotation and compose the two rotations.
			Vector3 local = Vector3.Transform(prop.Position * scale, rotation);
			Walk(source, prop.FileName, depth + 1, offset + local, Quaternion.Normalize(prop.Rotation * rotation), scale * prop.Scale, true, parts, missing, visited, held, state);
			visited.Remove(prop.FileName);
		}
	}

	/// <summary>
	/// A <c>.prp</c> material as a <c>.cfg</c>-shaped one: the prop descriptor's keys
	/// (<c>cModelDiffTex</c>/<c>cPropDiffuseTex</c>, <c>cModelNormalTex</c>, <c>cDiffuseColor</c>,
	/// <c>cAlphaRef</c>) are the same names, so the same binder reads them. The normal and metallic
	/// gates are the material's own defines, the same rule the PropGrid path runs
	/// (<c>NORMAL_ENABLED</c>, <c>METALLIC_TEX_ENABLED</c>); Terrain takes its normal from
	/// <c>cPropTerrainNormalTex</c> instead, which the PropGrid path binds separately.
	/// </summary>
	private static ObjectMaterial FromPropMaterial(PropMaterial material, string type)
	{
		bool isTerrain = string.Equals(type, "Terrain", StringComparison.Ordinal);
		bool isPlant = string.Equals(type, "Plant", StringComparison.Ordinal);
		bool isModelFamily = !isTerrain && !isPlant;
		return new ObjectMaterial(
			material.DiffusePath,
			// The model branch must bind cModelNormalTex only: NormalPath also accepts the Plant
			// cPropNormalTex, whose blue channel is not a glow mask (the white-glow route).
			isModelFamily ? material.ModelNormalPath ?? "" : material.NormalPath ?? "",
			material.MetallicPath ?? "",
			material.DiffuseColor,
			// A .prp material without a diffuse key has nothing to sample; binding the white 1x1 default
			// leaves cDiffuseColor as the albedo, which is what the prop path already does.
			DiffuseEnabled: material.DiffuseEnabled,
			NormalEnabled: isModelFamily ? material.ModelNormalEnabled : isPlant && material.NormalMapEnabled,
			MetallicEnabled: isModelFamily && material.MetallicEnabled && material.MetallicPath != null,
			material.AlphaRef,
			Cutout: false,
			AlphaBlend: false,
			Name: "")
		{
			GlossinessFactor = material.GlossinessFactor,
			GlowEnabled = material.Glow,
			EmissiveColor = material.Emissive,
		};
	}
}

/// <summary>
/// One mesh a placement draws, the materials its config declares for it (chosen by the mesh
/// instance's material index), and its local transform inside the object.
/// </summary>
/// <param name="MeshPath">The shipped <c>.rdm</c>.</param>
/// <param name="Materials">The config's material list; the mesh instance's index selects one.</param>
/// <param name="Offset">The container's shipped local position, zero for a <c>MODEL</c>.</param>
/// <param name="Rotation">The container's shipped local rotation, identity for a <c>MODEL</c>.</param>
/// <param name="Scale">
/// The composed <c>PROP</c>/<c>MODEL</c> <c>&lt;Scale&gt;</c>; <c>&lt;Scale&gt;1.6&lt;/Scale&gt;</c> is
/// the shipped uniform form, the per-axis <c>&lt;Scale.x/y/z&gt;</c> form is accepted too. The draw
/// submits it as one TRS (<c>S·R·T</c>), which is exact while every composed scale is uniform; a
/// non-uniform parent scale under a rotated child would shear and needs a per-part matrix instead —
/// no such combination is drawn differently today, and the residual is reported by the instance count
/// in <c>PropModels</c>.
/// </param>
/// <param name="InvisibleAtStart">
/// The <c>.cfg</c> MODEL's <c>COLOR_TRANSFORM</c> starts it invisible
/// (<c>&lt;StartInvisible&gt;1&lt;/StartInvisible&gt;</c>, or an <c>ApplyAlways</c> state with
/// <c>Color.a</c> 0). The engine's frame-0 render does not draw it; neither does the viewer, and the
/// count is reported.
/// </param>
/// <param name="FromProp">
/// The mesh was reached through a <c>PROPCONTAINER</c>/<c>PROP</c> node rather than a <c>MODEL</c> of
/// the placement's own config, so <paramref name="Offset"/>/<paramref name="Rotation"/> are the
/// container's shipped local transform.
/// </param>
/// <param name="Type">
/// The <c>.prp</c> <c>&lt;Type&gt;</c> (<c>SimplePBR</c>, <c>Plant</c>, <c>Terrain</c>) when the part
/// came from a prop descriptor, empty for a <c>.cfg</c> <c>MODEL</c>.
/// </param>
public sealed record PlacementPart(
	string MeshPath,
	IReadOnlyList<ObjectMaterial> Materials,
	Vector3 Offset,
	Quaternion Rotation,
	Vector3 Scale,
	bool InvisibleAtStart,
	bool FromProp,
	string Type)
{
	/// <summary>The <c>.prp</c>'s <c>&lt;AlwaysVisible&gt;</c>; a <c>.cfg</c> MODEL part has none.</summary>
	public bool AlwaysVisible { get; init; }

	/// <summary>
	/// The <c>.prp</c> material set as shipped, in document order, for a part that came from a
	/// <c>.prp</c> descriptor (the walker's <c>.prp</c> branch, normally reached through a
	/// <c>PROPCONTAINER</c>/<c>PROP</c>); null for a <c>.cfg</c> <c>MODEL</c> part.
	///
	/// <para>
	/// <see cref="Materials"/> is the <c>.cfg</c>-shaped projection of these records
	/// (<c>PlacementGraphic.FromPropMaterial</c>), which is lossy: <c>ObjectMaterial</c> has no field
	/// for <c>DOUBLE_SIDED</c>, <c>cShadowAlphaRef</c>, <c>ENABLE_TERRAIN_MATERIAL</c>,
	/// <c>cTerrainTexRepetition</c>, <c>cNormalSkirtHeight</c>, <c>cUseTerrainGrit</c> or
	/// <c>cAdaptToTerrainNormal</c>. The draw binds this list so the same descriptor shades the same
	/// way whichever path reached it (the PropGrid path binds the descriptor directly).
	/// </para>
	/// </summary>
	public IReadOnlyList<PropMaterial>? PropSourceMaterials { get; init; }

	/// <summary>
	/// The <c>.prp</c>'s authored <c>&lt;Colors&gt;</c> palette: the engine packs one entry per instance
	/// as the colour in the prop instance data (<c>data3.x</c>, <c>UnpackPropColor</c>
	/// <c>functions_prop.fxh:101-110</c>), which the plant/SimplePBR shaders multiply into the base
	/// colour. Empty for a <c>.cfg</c> MODEL part or a prop with no palette.
	/// </summary>
	public IReadOnlyList<Vector3> Colors { get; init; } = [];

	/// <summary>
	/// <see cref="PropDescriptor.UseTerrainTint"/> for a part that came from a <c>.prp</c>
	/// descriptor (<c>prop_terrain.fx:67-73,564-568</c>): true for a <c>&lt;Type&gt;Terrain&lt;/Type&gt;</c>
	/// descriptor whose materials do not author <c>USE_TERRAIN_TINT 0</c>. False for a <c>.cfg</c>
	/// <c>MODEL</c> part, which has no descriptor and no type.
	/// </summary>
	public bool UseTerrainTint { get; init; }

	/// <summary>
	/// <see cref="PropDescriptor.BoostTerrainTint"/> (<c>prop_plant.fx:218-224</c>, default true;
	/// filter at <c>:478-484</c>). False for a <c>.cfg</c> <c>MODEL</c> part, which has no descriptor.
	/// </summary>
	public bool BoostTerrainTint { get; init; }

	/// <summary>The generated grid of a <c>.cfg</c> Terrain <c>DECAL</c> (<see cref="DecalMesh"/>); null for a shipped mesh.</summary>
	public (int Columns, int Rows)? DecalGrid { get; init; }

	/// <summary>The DECAL's shipped <c>Extents.x</c>/<c>Extents.z</c> (the <c>FUN_141e6a490</c> size input); zero for a shipped mesh.</summary>
	public Vector2 DecalExtents { get; init; }

	/// <summary>
	/// The <c>.prp</c> that authored this part when the placement's own document is a <c>.cfg</c> that
	/// reaches it through a <c>PROPCONTAINER</c>/<c>PROP</c> node. The part's <see cref="Type"/>,
	/// material record and effect defines are that document's; the enclosing <c>.cfg</c> only names it.
	/// Null for a <c>.cfg</c> <c>MODEL</c> part, which has no prop descriptor.
	/// </summary>
	public string? PropDescriptorPath { get; init; }
}
