using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;
using IslandEditor.Core.Common;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Finds the object under a world-space ray and writes out everything the viewer holds about it. Picking
/// tests the object's own shipped triangles; the description reads the model and material records by
/// reflection, so a field added to them later is shown without touching this class.
/// </summary>
/// <summary>How one line of the Object Info body should be painted.</summary>
public enum InfoLineKind
{
	/// <summary>The object's name.</summary>
	Title,
	/// <summary>A section heading.</summary>
	Section,
	/// <summary>The name column of a field.</summary>
	Field,
	/// <summary>The value column of a field.</summary>
	Value,
	/// <summary>The reading stage succeeded: the data reached the renderer.</summary>
	Ok,
	/// <summary>Read, but something is degraded or unused.</summary>
	Warn,
	/// <summary>Not reached: the data stops before the frame, or cannot be read.</summary>
	Error,
	/// <summary>An explanatory line: paths, counts, separators.</summary>
	Note,
	/// <summary>One node of a document tree; <see cref="InfoEntry.Stage"/> holds its depth.</summary>
	Tree,
}

/// <summary>
/// One block of the inspector body: a delivery check (term = resource, stage = last proven pipeline stage,
/// value = reason), a field (term = name, value = technical value) or a heading. The window decides the
/// geometry; nothing here is pre-padded for a fixed-pitch font, because the modern layout uses proportional
/// text with mono only for technical values.
/// </summary>
public readonly record struct InfoEntry(InfoLineKind Kind, string Term, string Value, string Stage = "")
{
	/// <summary>A section heading.</summary>
	public static InfoEntry Section(string title) => new(InfoLineKind.Section, title, string.Empty);

	/// <summary>A term/value row.</summary>
	public static InfoEntry Field(string term, string value) => new(InfoLineKind.Field, term, value);

	// Source-tagged rows. Every value row should say where its value comes from; a row built with plain Field and
	// no path in it is shown as [UNSOURCED] by Provenance.Tag, so a gap is visible instead of passing as viewer state.

	/// <summary>A value read from a game file: <paramref name="field"/> of <paramref name="file"/>, with that file's read in this run.</summary>
	public static InfoEntry Data(string term, string value, string file, string field) =>
		Field(term, $"{value} [DATA {field} in {file}{Provenance.ReadNote(file)}]");

	/// <summary>A value read from the island document (.a7t) this run loaded.</summary>
	public static InfoEntry Island(string term, string value, string field) =>
		Field(term, $"{value} [DATA {field} in {Provenance.IslandDocument()}]");

	/// <summary>A value the engine supplies (an exe constant or rule), with the address it was read from or decoded at.</summary>
	public static InfoEntry Exe(string term, string value, string where) => Field(term, $"{value} [EXE {where}]");

	/// <summary>A value computed from other sourced values; <paramref name="from"/> names the inputs and the rule.</summary>
	public static InfoEntry Derived(string term, string value, string from) => Field(term, $"{value} [DERIVED {from}]");

	/// <summary>A choice the viewer makes itself with no engine counterpart; <paramref name="why"/> says what it stands for.</summary>
	public static InfoEntry Rule(string term, string value, string why) => Field(term, $"{value} [VIEWER RULE: {why}]");

	/// <summary>Live viewer state at the click (camera, pick ray, clocks) - not game data and not meant to be.</summary>
	public static InfoEntry State(string term, string value) => Field(term, $"{value} [VIEWER STATE]");
}

/// <summary>
/// One delivery check for a resource the object needs. <paramref name="Stage"/> names where the value was
/// last seen live, in the project's own pipeline order (reader -> decoder -> upload -> bind -> pass), so a
/// failure says <i>where</i> the data dies and not just that it is missing.
/// </summary>
public readonly record struct DeliveryCheck(string Resource, string Stage, InfoLineKind Kind, string Detail);

public static class ObjectInspector
{
	public readonly record struct Hit(int InstanceIndex, float Distance);

	/// <summary>The nearest instance the ray hits in front of <paramref name="maxDistance"/>, or null.</summary>
	public static Hit? Pick(PropScene scene, Vector3 origin, Vector3 direction, float maxDistance)
	{
		Hit? best = null;
		float nearest = maxDistance;
		for (int i = 0; i < scene.Instances.Count; i++)
		{
			IslandPropInstance instance = scene.Instances[i];
			if (instance.FileIndex < 0 || instance.FileIndex >= scene.Models.Count)
			{
				continue;
			}
			RdmMesh mesh = scene.Models[instance.FileIndex].Mesh;
			if (mesh.Indices.Length < 3 || !TryWorld(instance, out Matrix4x4 world) || !Matrix4x4.Invert(world, out Matrix4x4 inverse))
			{
				continue;
			}
			// Not normalised on purpose: a parameter t along this local ray is the same t along the world ray.
			Vector3 localOrigin = Vector3.Transform(origin, inverse);
			Vector3 localDirection = Vector3.TransformNormal(direction, inverse);
			if (!RayHitsBox(localOrigin, localDirection, mesh.BoundsMin, mesh.BoundsMax, nearest))
			{
				continue;
			}
			for (int t = 0; t + 2 < mesh.Indices.Length; t += 3)
			{
				if (RayTriangle(localOrigin, localDirection, mesh.Vertices[mesh.Indices[t]].Position, mesh.Vertices[mesh.Indices[t + 1]].Position, mesh.Vertices[mesh.Indices[t + 2]].Position, out float distance) && distance < nearest)
				{
					nearest = distance;
					best = new Hit(i, distance);
				}
			}
		}
		return best;
	}

	/// <summary>Möller–Trumbore, both faces: a double-sided or inward-facing surface is still clickable.</summary>
	public static bool RayTriangle(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, out float t)
	{
		t = 0f;
		Vector3 edge1 = b - a;
		Vector3 edge2 = c - a;
		Vector3 p = Vector3.Cross(direction, edge2);
		float determinant = Vector3.Dot(edge1, p);
		if (determinant == 0f || !float.IsFinite(determinant))
		{
			return false;
		}
		float inverse = 1f / determinant;
		Vector3 toOrigin = origin - a;
		float u = Vector3.Dot(toOrigin, p) * inverse;
		if (u < 0f || u > 1f)
		{
			return false;
		}
		Vector3 q = Vector3.Cross(toOrigin, edge1);
		float v = Vector3.Dot(direction, q) * inverse;
		if (v < 0f || u + v > 1f)
		{
			return false;
		}
		t = Vector3.Dot(edge2, q) * inverse;
		return t > 0f;
	}

	/// <summary>Slab test against the mesh bounds, as far as <paramref name="maxT"/>.</summary>
	private static bool RayHitsBox(Vector3 origin, Vector3 direction, Vector3 min, Vector3 max, float maxT)
	{
		float near = 0f;
		float far = maxT;
		for (int axis = 0; axis < 3; axis++)
		{
			float d = direction[axis];
			if (d == 0f)
			{
				if (origin[axis] < min[axis] || origin[axis] > max[axis])
				{
					return false;
				}
				continue;
			}
			float t0 = (min[axis] - origin[axis]) / d;
			float t1 = (max[axis] - origin[axis]) / d;
			near = MathF.Max(near, MathF.Min(t0, t1));
			far = MathF.Min(far, MathF.Max(t0, t1));
			if (near > far)
			{
				return false;
			}
		}
		return true;
	}

	private static bool TryWorld(IslandPropInstance instance, out Matrix4x4 world)
	{
		world = default;
		if (!float.IsFinite(instance.Scale.X) || !float.IsFinite(instance.Scale.Y) || !float.IsFinite(instance.Scale.Z))
		{
			return false;
		}
		// The same transform the draw builds (Dx12Viewer.Frame).
		world = Matrix4x4.CreateScale(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)
			* Matrix4x4.CreateFromQuaternion(instance.Rotation)
			* Matrix4x4.CreateTranslation(instance.Position.X, instance.Position.Y, instance.Position.Z);
		return true;
	}

	/// <summary>
	/// Everything the viewer holds for one placed object, as structured entries the Object Info window can
	/// lay out (a modern two-column body: term left, technical value right), instead of pre-formatted text
	/// the UI would have to parse back.
	///
	/// <para>
	/// The body opens with a <b>delivery</b> block: one entry per resource the object needs, naming the last
	/// pipeline stage the viewer can prove the value reached ("reader", "decoder", "resolver", "bind") and
	/// the reason when it stops there. Nothing is claimed beyond what the records hold: a resource the draw
	/// binds from a resolved path is reported as resolved, never as uploaded or bound.
	/// </para>
	/// </summary>
	public static IReadOnlyList<InfoEntry> DescribeEntries(PropScene scene, int index, Func<string, bool>? fileExists = null, float? pickDistance = null, IReadOnlyList<string>? defines = null)
	{
		IslandPropInstance instance = scene.Instances[index];
		PropModel model = scene.Models[instance.FileIndex];
		// The matched .fxo's own define set is the draw's truth: a .cfg MODEL material carries NORMAL_ENABLED in the
		// effect switch, while the .prp material record keeps the key set its own loader filled.
		bool normalSampled = NormalSampled(model, defines);
		List<DeliveryCheck> checks = Checks(model, fileExists, normalSampled);
		List<InfoEntry> entries = new(96);

		string name = Path.GetFileNameWithoutExtension(model.DeclaredPath);
		string identity = $"model {instance.FileIndex + 1:N0}/{scene.Models.Count:N0}   instance {index + 1:N0}/{scene.Instances.Count:N0}";
		entries.Add(new InfoEntry(InfoLineKind.Title, name, identity));
		entries.Add(InfoEntry.Section("DELIVERY"));
		foreach (DeliveryCheck check in checks)
		{
			entries.Add(new InfoEntry(check.Kind, check.Resource, check.Detail, check.Stage));
		}

		entries.Add(InfoEntry.Section("PLACEMENT"));
		string materialDoc = model.PropDescriptorPath ?? model.DescriptorPath;
		entries.Add(InfoEntry.Island("position", $"{Num(instance.Position.X)}, {Num(instance.Position.Y)}, {Num(instance.Position.Z)}", "the placement's Position (plus the .cfg part offset)"));
		(float yaw, float tiltX, float tiltZ) = Euler(instance.Rotation);
		entries.Add(InfoEntry.Derived("rotation", $"turn {Angle(yaw)}   tilt {Angle(tiltX)} / {Angle(tiltZ)}", "Euler angles of the quaternion below"));
		entries.Add(InfoEntry.Island("quaternion", Unit(instance.Rotation), "the placement's Direction / Orientation composed with the .cfg part rotation"));
		entries.Add(InfoEntry.Island("scale", $"{Num(instance.Scale.X)}, {Num(instance.Scale.Y)}, {Num(instance.Scale.Z)}", "the placement scale times the .cfg part scale"));
		entries.Add(InfoEntry.Field("colour", $"{Num(instance.Color.X)}, {Num(instance.Color.Y)}, {Num(instance.Color.Z)}, {Num(instance.Color.W)} [VIEWER RULE: per-instance colour; the engine source for static island objects is NOT FOUND (audit row 59)]"));
		entries.Add(InfoEntry.Data("terrain adapt", $"instance {YesNo(instance.AdaptTerrainHeight)}   model {YesNo(model.AdjustToTerrainHeight)}", model.DescriptorPath, "<AdaptTerrainHeight> / ObjectTerrainAdaption"));
		if (pickDistance is { } distance)
		{
			// The cursor ray starts on the near plane (Dx12Viewer.Input TryCursorRay), so this is the hit
			// distance from there, not from the eye.
			entries.Add(InfoEntry.State("pick distance", $"{Num(distance)} from the near plane along the cursor ray"));
		}

		entries.Add(InfoEntry.Section("INSTANCES"));
		int sharing = 0;
		int ordinal = 0;
		for (int i = 0; i < scene.Instances.Count; i++)
		{
			if (scene.Instances[i].FileIndex == instance.FileIndex)
			{
				sharing++;
				if (i == index)
				{
					ordinal = sharing;
				}
			}
		}
		entries.Add(InfoEntry.Derived("sharing model", $"{sharing:N0} placement(s) on this island draw this model", "count of the scene instances that use this model"));
		entries.Add(InfoEntry.State("this one", $"{ordinal:N0} of {sharing:N0}   (scene instance {index + 1:N0} of {scene.Instances.Count:N0})"));

		entries.Add(InfoEntry.Section("SOURCE"));
		entries.Add(InfoEntry.Field("document", model.DescriptorPath));
		if (model.PropDescriptorPath is { } propDocument)
		{
			// A PROPCONTAINER/PROP part: the .cfg above only names this .prp, which is the document
			// carrying the <Type>, the material keys and the effect's define switches. The draw model
			// is shared by every .cfg that names the same mesh+material, so DescriptorPath is whichever
			// .cfg reached it first and is not necessarily the picked instance's placement document.
			entries.Add(InfoEntry.Field("prop document", propDocument));
		}
		entries.Add(InfoEntry.Field("declared by", model.DeclaredPath));
		entries.Add(InfoEntry.Data("type", $"{Dashed(model.Type)}   from .prp {YesNo(model.TypeFromPropDocument)}   always visible {YesNo(model.AlwaysVisible)}", materialDoc, "<Type> <AlwaysVisible>"));
		if (scene.PlacementOrigins.TryGetValue(index, out IslandPlacementInstance? origin))
		{
			entries.Add(InfoEntry.Section("DOCUMENT"));
			Fields(entries, origin, Provenance.IslandDocument());
		}

		entries.Add(InfoEntry.Section("MESH"));
		entries.Add(InfoEntry.Data("geometry", $"{model.Mesh.Vertices.Length:N0} vertices   {model.Mesh.Indices.Length / 3:N0} triangles", model.DeclaredPath, "vertex / index buffers"));
		entries.Add(InfoEntry.Data("bounds min", $"{Num(model.Mesh.BoundsMin.X)}, {Num(model.Mesh.BoundsMin.Y)}, {Num(model.Mesh.BoundsMin.Z)}", model.DeclaredPath, "mesh bounds"));
		entries.Add(InfoEntry.Data("bounds max", $"{Num(model.Mesh.BoundsMax.X)}, {Num(model.Mesh.BoundsMax.Y)}, {Num(model.Mesh.BoundsMax.Z)}", model.DeclaredPath, "mesh bounds"));
		Vector3 extent = model.Mesh.BoundsMax - model.Mesh.BoundsMin;
		entries.Add(InfoEntry.Field("world size", $"{Num(extent.X * instance.Scale.X)}, {Num(extent.Y * instance.Scale.Y)}, {Num(extent.Z * instance.Scale.Z)}   (local bounds x scale) [DERIVED mesh bounds x placement scale]"));
		int levels = model.LevelMeshes?.Count(level => level != null) ?? 0;
		entries.Add(InfoEntry.Field("uv", $"{YesNo(model.Mesh.HasUv)}   level meshes {(model.LevelMeshes == null ? "not read" : levels == 0 ? "none decoded" : levels.ToString(CultureInfo.InvariantCulture))} [DATA vertex format and LOD meshes in {model.DeclaredPath}]"));

		entries.Add(InfoEntry.Section("MATERIAL"));
		entries.Add(InfoEntry.Field("diffuse", Dashed(model.DiffusePath) + $" [DATA diffuse texture key in {materialDoc}]"));
		entries.Add(InfoEntry.Field("normal", $"{Authored(model.Material.NormalPath)}   switch {(normalSampled ? "on" : "off")} [DATA normal key in {materialDoc}; switch from the matched .fxo defines]"));
		entries.Add(InfoEntry.Field("metallic", Authored(model.Material.MetallicPath) + $" [DATA metallic key in {materialDoc}]"));
		entries.Add(InfoEntry.Field("flags", string.Join("   ",
			$"terrain material {YesNo(model.Material.TerrainMaterial)}",
			$"double sided {YesNo(model.Material.DoubleSided)}",
			$"glow {YesNo(model.Material.Glow)}",
			$"alpha ref {Num(model.Material.AlphaRef)}") + $" [DATA material keys in {materialDoc}]"));
		entries.Add(InfoEntry.Field("tint", $"use {YesNo(model.UseTerrainTint)}   intensity {Num(model.TerrainTintIntensity)}   boost {YesNo(model.BoostTerrainTint)} [DATA tint keys in {materialDoc}]"));
		entries.Add(InfoEntry.Field("decal", $"terrain {YesNo(model.TerrainDecal)}   model {YesNo(model.ModelDecal)} [DATA decal flags in {materialDoc}]"));
		if (model.LevelMeshes != null)
		{
			entries.Add(InfoEntry.Section("LOD LEVELS"));
			entries.Add(InfoEntry.Field("level 0", $"{model.Mesh.Vertices.Length:N0} vertices   {model.Mesh.Indices.Length / 3:N0} triangles   (base mesh) [DATA {model.DeclaredPath}]"));
			for (int level = 1; level < model.LevelMeshes.Length; level++)
			{
				RdmMesh? mesh = model.LevelMeshes[level];
				entries.Add(InfoEntry.Field($"level {level}", (mesh == null ? Missing : $"{mesh.Vertices.Length:N0} vertices   {mesh.Indices.Length / 3:N0} triangles") + $" [DATA LOD {level} mesh declared by {model.DescriptorPath}]"));
			}
		}
		entries.Add(InfoEntry.Section("MATERIAL RECORD"));
		Fields(entries, model.Material, materialDoc);
		if (model.ModelWaterMaterial is { } waterMaterial)
		{
			entries.Add(InfoEntry.Section("MODEL_WATER MATERIAL"));
			Fields(entries, waterMaterial, materialDoc);
		}

		return entries;
	}

	/// <summary>
	/// Appends a LOG section: every RenderOmission / NOT FOUND / error line already in the run log whose text
	/// names this object's .cfg/.prp, declaring mesh, GUID or a mesh the document lists. Read-only: the lines
	/// and their codes come from the log as written (<see cref="Log.OmissionCode"/>/<see cref="Log.NotFoundCode"/>).
	/// </summary>
	/// <summary>
	/// The asset's <c>Values</c> leaves (path, text) as depth-tagged <see cref="InfoLineKind.Tree"/> rows: one node per
	/// path segment not shared with the previous leaf, then the leaf with its text. Nothing is selected or renamed.
	/// </summary>
	internal static IEnumerable<InfoEntry> AssetValueTree(IReadOnlyList<(string Path, string Value)> fields)
	{
		string[] previous = [];
		foreach ((string path, string value) in fields)
		{
			string[] parts = path.Split('/');
			int shared = 0;
			while (shared < parts.Length - 1 && shared < previous.Length - 1 && parts[shared] == previous[shared])
			{
				shared++;
			}
			for (int depth = shared; depth < parts.Length - 1; depth++)
			{
				yield return new InfoEntry(InfoLineKind.Tree, parts[depth], string.Empty, depth.ToString(CultureInfo.InvariantCulture));
			}
			yield return new InfoEntry(InfoLineKind.Tree, parts[^1], value, (parts.Length - 1).ToString(CultureInfo.InvariantCulture));
			previous = parts;
		}
	}

	public static IReadOnlyList<InfoEntry> WithLog(IReadOnlyList<InfoEntry> entries, PropScene scene, int index, IReadOnlyList<LogEntry> log)
	{
		IslandPropInstance instance = scene.Instances[index];
		PropModel model = scene.Models[instance.FileIndex];
		List<string> keys = new() { model.DeclaredPath, model.DescriptorPath };
		if (scene.PlacementOrigins.TryGetValue(index, out IslandPlacementInstance? origin))
		{
			keys.Add(origin.ConfigPath);
			keys.AddRange(origin.Meshes);
			if (!string.IsNullOrEmpty(origin.Guid))
			{
				keys.Add(origin.Guid);
			}
		}
		keys = keys.Where(key => !string.IsNullOrEmpty(key)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		List<InfoEntry> result = new(entries);
		// The placement ledger record (placements.jsonl / --why) of the placement this instance came from.
		if (origin != null && origin.PlacementIndex >= 0)
		{
			result.Add(InfoEntry.Section("PLACEMENT LEDGER"));
			if (PlacementLedgerLog.Describe(origin.PlacementIndex) is { } ledger)
			{
				foreach ((string term, string value) in ledger)
				{
					result.Add(InfoEntry.Derived(term, value, "the viewer's placement ledger record of this placement (placements.jsonl)"));
				}
			}
			else
			{
				result.Add(new InfoEntry(InfoLineKind.Note, "record", $"placement {origin.PlacementIndex}: no ledger record in this run", "ledger"));
			}
		}
		if (origin != null && IslandEditor.Sequence.PlacedAssetRecords.Find(origin.Guid) is { } asset)
		{
			result.Add(InfoEntry.Section("ASSET"));
			result.Add(InfoEntry.Island("guid", origin.Guid!, "placement GUID"));
			result.Add(InfoEntry.Data("template", asset.Template ?? Missing, "data/config/export/main/asset/assets.xml", $"<Template> of Asset {origin.Guid}"));
			result.Add(InfoEntry.Data("name", asset.Name ?? Missing, "data/config/export/main/asset/assets.xml", $"<Name> of Asset {origin.Guid}"));
			result.Add(InfoEntry.Data("values sections", asset.ValuesSections.Count == 0 ? Missing : string.Join("\n", asset.ValuesSections), "data/config/export/main/asset/assets.xml", $"<Values> of Asset {origin.Guid}"));
			result.Add(InfoEntry.Section("ASSET VALUES"));
			result.AddRange(AssetValueTree(asset.ValueFields));
		}
		result.Add(InfoEntry.Section("LOG"));
		int matched = 0;
		foreach (LogEntry line in log)
		{
			if (line.Kind is not (LogKind.Omission or LogKind.NotFound or LogKind.Error)
				|| !keys.Any(key => line.Text.Contains(key, StringComparison.OrdinalIgnoreCase)))
			{
				continue;
			}
			// The typed code the line was written with, when it has one. Re-deriving it from the
			// text here would print NF-OTHER for an explicit code whose wording matches no needle
			// (e.g. "shipped grass variant: ..." is written as NF-SHIPPED-GRASS-VARIANT).
			string code = line.Code ?? (line.Kind switch
			{
				LogKind.Omission => Log.OmissionCode(line.Text),
				LogKind.NotFound => Log.NotFoundCode(line.Text),
				_ => "ERROR",
			});
			result.Add(new InfoEntry(line.Kind == LogKind.Error ? InfoLineKind.Error : InfoLineKind.Warn, code, line.Text, line.Kind.ToString()));
			matched++;
		}
		if (matched == 0)
		{
			result.Add(new InfoEntry(InfoLineKind.Note, "none", $"no omission, not-found or error line in this run names {string.Join(", ", keys.Select(Path.GetFileName))}", "log"));
		}
		return result;
	}

	/// <summary>
	/// The terrain pick plus every omission / not-found / error line of this run in the F1 "Terrain" group (and the shipped
	/// terrain/bake codes), so the panel shows the terrain's open items instead of an empty, falsely green check list.
	/// </summary>
	public static IReadOnlyList<InfoEntry> WithTerrainLog(IReadOnlyList<InfoEntry> entries, IReadOnlyList<LogEntry> log)
	{
		List<InfoEntry> result = [.. entries, InfoEntry.Section("RUN LOG - TERRAIN GROUP (load-time messages, not specific to this point)")];
		int matched = 0;
		foreach (LogEntry line in log)
		{
			if (line.Kind is not (LogKind.Omission or LogKind.NotFound or LogKind.Error))
			{
				continue;
			}
			string code = line.Code ?? (line.Kind switch
			{
				LogKind.Omission => Log.OmissionCode(line.Text),
				LogKind.NotFound => Log.NotFoundCode(line.Text),
				_ => "ERROR",
			});
			if (Log.SubsystemOf(code) != "Terrain" && !code.Contains("TERRAIN", StringComparison.Ordinal) && !code.Contains("BAKE", StringComparison.Ordinal))
			{
				continue;
			}
			// A Note, not a Warn: these lines were written at load and describe the whole terrain, so they must not
			// drive this point's status (only the checks read from game data at the clicked point do).
			result.Add(new InfoEntry(InfoLineKind.Note, code, line.Text, "log " + line.Kind));
			matched++;
		}
		if (matched == 0)
		{
			result.Add(new InfoEntry(InfoLineKind.Note, "none", "no omission, not-found or error line of this run is in the Terrain group", "log"));
		}
		return result;
	}

	/// <summary>The terrain pick as entries: a position is a fact, not a check.</summary>
	public static IReadOnlyList<InfoEntry> DescribeTerrainEntries(Vector3 point) =>
	[
		new InfoEntry(InfoLineKind.Title, "Terrain", "picked"),
		InfoEntry.Section("PICK"),
		InfoEntry.State("position", $"{Num(point.X)}, {Num(point.Y)}, {Num(point.Z)}"),
		InfoEntry.State("position x", Num(point.X)),
		InfoEntry.Derived("height", Num(point.Y), "terrain height pages at the picked point"),
		InfoEntry.State("position z", Num(point.Z)),
	];

	/// <summary>The plain-text form of <see cref="DescribeEntries"/>, for logs and text-only consumers.</summary>
	public static string Describe(PropScene scene, int index) => ToText(DescribeEntries(scene, index));

	/// <summary>The plain-text form, with the data source proving that each resolved texture exists.</summary>
	public static string Describe(PropScene scene, int index, Func<string, bool>? fileExists) =>
		ToText(DescribeEntries(scene, index, fileExists));

	/// <summary>Renders entries as the aligned plain-text body (the shape the log and the WPF panel show).</summary>
	public static string ToText(IReadOnlyList<InfoEntry> entries)
	{
		StringBuilder text = new();
		foreach (InfoEntry entry in entries)
		{
			switch (entry.Kind)
			{
				case InfoLineKind.Title:
					text.Append(entry.Term).Append("   ").Append(entry.Value).Append("\r\n");
					text.Append(new string('\u2550', 78)).Append("\r\n");
					break;
				case InfoLineKind.Section:
					text.Append("\r\n").Append(entry.Term).Append("\r\n");
					break;
				case InfoLineKind.Note:
					text.Append("        ").Append(PadToken(entry.Term, 12)).Append(entry.Value).Append("\r\n");
					break;
				case InfoLineKind.Tree:
					text.Append(ObjectConfigInspector.TreeLine(entry)).Append("\r\n");
					break;
				case InfoLineKind.Field:
				case InfoLineKind.Value:
					text.Append("      ").Append(entry.Term).Append(": ").Append(entry.Value.Replace("\n", "\r\n" + new string(' ', entry.Term.Length + 8), StringComparison.Ordinal)).Append("\r\n");
					break;
				default:
					string mark = entry.Kind switch
					{
						InfoLineKind.Ok => "ok    ",
						InfoLineKind.Warn => "warn  ",
						InfoLineKind.Error => "ERROR ",
						_ => "      ",
					};
					text.Append(mark).Append(PadToken(entry.Term, 12)).Append(entry.Stage.Length > 0 ? PadToken(entry.Stage, 10) : string.Empty).Append(entry.Value).Append("\r\n");
					break;
			}
		}
		return text.ToString();
	}

	private static string PadToken(string token, int width) =>
		token.Length >= width ? token + " " : token + new string(' ', width - token.Length);

	/// <summary>
	/// The delivery checks, in pipeline order. Each row names the furthest stage the viewer can prove the
	/// value reached, so a stop is locatable: <c>reader</c> (the document was not read or names nothing),
	/// <c>decoder</c> (the bytes decoded to nothing usable), <c>resolver</c> (a path was named but no
	/// shipped file has it), <c>bind</c> (the material switch keeps it out of the draw).
	/// </summary>
	/// <summary>
	/// Whether the draw samples the material's normal map. The .prp record carries <c>NORMAL_MAP_ENABLED</c> /
	/// <c>NORMAL_ENABLED</c>; a .cfg MODEL material carries the latter only in the effect switch, so the matched
	/// .fxo's own define set settles it for the shipped model_pbr / prop_simple_pbr paths.
	/// </summary>
	private static bool NormalSampled(PropModel model, IReadOnlyList<string>? defines) =>
		model.Material.NormalMapEnabled
		|| model.Material.ModelNormalEnabled
		|| (defines != null && defines.Contains("NORMAL_ENABLED", StringComparer.Ordinal));

	private static List<DeliveryCheck> Checks(PropModel model, Func<string, bool>? fileExists, bool normalSampled)
	{
		List<DeliveryCheck> checks = new();

		bool geometry = model.Mesh.Vertices.Length > 0 && model.Mesh.Indices.Length >= 3;
		checks.Add(geometry
			? new("mesh", "decoder", InfoLineKind.Ok, $"{model.Mesh.Vertices.Length:N0} vertices, {model.Mesh.Indices.Length / 3:N0} triangles decoded from the .rdm")
			: new("mesh", "decoder", InfoLineKind.Error, $"the .rdm decoded to {model.Mesh.Vertices.Length:N0} vertices and {model.Mesh.Indices.Length:N0} indices, so this instance has nothing to draw"));

		checks.Add(model.Mesh.HasUv
			? new("mesh uv", "decoder", InfoLineKind.Ok, "the vertex format declares UVs, so the material's textures can bind")
			: new("mesh uv", "decoder", InfoLineKind.Warn, "the vertex format declares no UV, so no texture of this material can bind"));

		if (string.IsNullOrEmpty(model.DescriptorPath))
		{
			checks.Add(new("document", "reader", InfoLineKind.Error, "the instance carries no descriptor path, so no material or mesh field could be read"));
		}
		else
		{
			checks.Add(new("document", "reader", InfoLineKind.Ok, model.DescriptorPath));
		}

		checks.Add(model.Material.DiffuseEnabled
			? model.DiffusePath != null
				? new("diffuse", "resolver", fileExists?.Invoke(model.DiffusePath) == false ? InfoLineKind.Error : InfoLineKind.Ok,
					fileExists?.Invoke(model.DiffusePath) == false
						? $"{model.DiffusePath} is named but the data source does not hold it"
						: model.DiffusePath)
				: model.Material.DiffusePath != null
					? new("diffuse", "resolver", InfoLineKind.Error, $"the material names {model.Material.DiffusePath} but no shipped .dds has that stem, so the surface keeps the flat constant")
					: new("diffuse", "reader", InfoLineKind.Warn, "the material declares no diffuse key, so the surface keeps the flat constant")
			: new("diffuse", "bind", InfoLineKind.Ok, "DIFFUSE_ENABLED=0: the model shader uses its (0.5,0.5,0.5,1) constant and samples no texture"));

		string? normalPath = model.Material.NormalPath;
		bool normalDds = normalPath != null && normalPath.EndsWith(".dds", StringComparison.OrdinalIgnoreCase);
		bool normalMissing = normalDds && fileExists?.Invoke(normalPath!) == false;
		checks.Add(normalPath == null
			? new("normal", "reader", InfoLineKind.Note, "no normal map declared")
			: normalMissing
				? new("normal", "resolver", InfoLineKind.Error, $"{normalPath} is named but the data source does not hold it")
				: normalSampled
					? new("normal", "resolver", InfoLineKind.Ok, normalPath)
					: new("normal", "bind", InfoLineKind.Warn, $"{Path.GetFileName(normalPath)} is declared but no normal switch is on (NORMAL_ENABLED / NORMAL_MAP_ENABLED), so it is never sampled"));

		checks.Add(model.Material.MetallicPath != null
			? new("metallic", "resolver", InfoLineKind.Ok, model.Material.MetallicPath)
			: new("metallic", "reader", InfoLineKind.Note, "no metallic map declared; the material uses its constant"));

		int levels = model.LevelMeshes?.Count(level => level != null) ?? 0;
		checks.Add(model.LevelMeshes == null
			? new("lod meshes", "reader", InfoLineKind.Note, "the LOD ladder was not read for this instance")
			: levels == 0
				? new("lod meshes", "reader", InfoLineKind.Warn, "the LOD ladder decoded to no usable level, so only the base mesh is drawn")
				: new("lod meshes", "decoder", InfoLineKind.Ok, $"{levels} level mesh(es) decoded"));

		checks.Add(model.ModelWaterMaterial != null
			? new("model water", "reader", InfoLineKind.Ok, "the instance carries a model_water material, so the water path reads its fields")
			: new("model water", "reader", InfoLineKind.Note, "no model_water material: this instance is not a water surface"));
		return checks;
	}


	private static void Fields(List<InfoEntry> entries, object record, string source, params string[] skip)
	{
		foreach (PropertyInfo property in record.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(p => p.Name, StringComparer.Ordinal))
		{
			if (property.GetIndexParameters().Length == 0 && !skip.Contains(property.Name) && property.Name != "EqualityContract")
			{
				entries.Add(InfoEntry.Field(property.Name, $"{Format(property.GetValue(record))} [DATA {property.Name} in {source}]"));
			}
		}
	}

	private static List<string> EmptyProperties(object record, params string[] skip)
	{
		List<string> empty = new();
		foreach (PropertyInfo property in record.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(p => p.Name, StringComparer.Ordinal))
		{
			if (property.GetIndexParameters().Length != 0 || skip.Contains(property.Name) || property.Name == "EqualityContract")
			{
				continue;
			}
			object? value = property.GetValue(record);
			bool isNothing = value is null
				|| (value is string text && text.Length == 0)
				|| (value is IEnumerable items and not string && !items.Cast<object?>().Any());
			if (isNothing)
			{
				empty.Add(property.Name);
			}
		}
		return empty;
	}

	/// <summary>Coordinates, scales and other world quantities: at most three decimals, trailing zeros dropped.</summary>
	private static string Num(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

	/// <summary>Angles in degrees, one decimal.</summary>
	private static string Angle(float degrees) => degrees.ToString("0.#", CultureInfo.InvariantCulture) + "°";

	/// <summary>Unit-length quantities (quaternion components): four decimals.</summary>
	private static string Unit(Quaternion q) => string.Join(", ", new[] { q.X, q.Y, q.Z, q.W }.Select(c => c.ToString("0.####", CultureInfo.InvariantCulture)));

	/// <summary>What every missing value shows: one em dash, never "(none)", "-" or "(empty)".</summary>
	public const string Missing = "—";

	private static string YesNo(bool value) => value ? "yes" : "no";

	private static string Dashed(string? value) => string.IsNullOrEmpty(value) ? Missing : value;

	/// <summary>
	/// A material texture key as authored. A <c>.psd</c>/<c>.tga</c> is the authoring path the shipped
	/// material names; the draw resolves the shipped <c>&lt;stem&gt;_0.dds</c> beside it, so the row says so
	/// instead of showing a file that does not exist in the installation.
	/// </summary>
	private static string Authored(string? value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return Missing;
		}
		string extension = Path.GetExtension(value);
		return extension.Equals(".dds", StringComparison.OrdinalIgnoreCase)
			? value
			: $"{value}   (authored path; the draw resolves the shipped .dds beside it)";
	}

	/// <summary>
	/// A document value in the same shape PLACEMENT uses: vectors as <c>x, y, z</c>, a missing value as
	/// <see cref="Missing"/>, and a list as one item per line (the window counts and folds them).
	/// </summary>
	private static string Format(object? value) => value switch
	{
		null => Missing,
		string s => s.Length == 0 ? Missing : s,
		float f => Num(f),
		Float3 v => $"{Num(v.X)}, {Num(v.Y)}, {Num(v.Z)}",
		Vector2 v => $"{Num(v.X)}, {Num(v.Y)}",
		Vector3 v => $"{Num(v.X)}, {Num(v.Y)}, {Num(v.Z)}",
		Vector4 v => $"{Num(v.X)}, {Num(v.Y)}, {Num(v.Z)}, {Num(v.W)}",
		Quaternion q => Unit(q),
		IEnumerable items => items.Cast<object?>().Select(Format).ToList() is { Count: > 0 } lines ? string.Join("\n", lines) : Missing,
		IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
		_ => value.ToString() ?? Missing,
	};

	public static string DescribeTerrain(Vector3 point) => ToText(DescribeTerrainEntries(point));

	private static (float Yaw, float TiltX, float TiltZ) Euler(Quaternion q)
	{
		const double ToDegrees = 180.0 / Math.PI;
		double sinp = 2 * (q.W * q.X - q.Y * q.Z);
		double tiltX = Math.Abs(sinp) >= 1 ? Math.CopySign(Math.PI / 2, sinp) : Math.Asin(sinp);
		double yaw = Math.Atan2(2 * (q.W * q.Y + q.X * q.Z), 1 - 2 * (q.X * q.X + q.Y * q.Y));
		double tiltZ = Math.Atan2(2 * (q.W * q.Z + q.X * q.Y), 1 - 2 * (q.X * q.X + q.Z * q.Z));
		return ((float)(yaw * ToDegrees), (float)(tiltX * ToDegrees), (float)(tiltZ * ToDegrees));
	}

	/// <summary>
	/// The terrain pick reuses the plain-text form only (it has no object record to colour), so it builds
	/// its own small body instead of going through the line model.
	/// </summary>
	private static string Row(string name, object? value) => $"{name}: {Format(value)}\r\n";
}
