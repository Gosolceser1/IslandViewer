using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;

namespace IslandEditor.Sequence;

/// <summary>
/// Resolves the island's static placements to shipped graphical resources, using only documents the
/// game ships: <c>assets.xml</c> maps the placement GUID + Variation to a <c>.cfg</c> object config or
/// a <c>.prp</c> prop descriptor, and that file names the meshes (<c>.rdm</c>) it draws. Nothing here
/// invents a per-object mapping; a placement that cannot be resolved is returned with a reason.
/// </summary>
/// <remarks>
/// <para><b>Why the config chain is followed.</b> A shipped <c>.cfg</c> does not have to name a mesh
/// itself: a prop container names its parts as <c>&lt;FileName&gt;</c> references to <c>.prp</c>
/// descriptors (e.g. <c>data/graphics/props/storage/wooden_box_pile_01.cfg</c> →
/// <c>wooden_box_pile_01.prp</c>), and a <c>.prp</c> names its mesh as
/// <c>&lt;MeshFileName&gt;</c>. The chain is walked to its leaves, so a mesh one or more references
/// deep still resolves.</para>
/// <para><b>What "no mesh" means.</b> When the whole chain names no <c>.rdm</c>, the config is not a
/// failure to resolve: it genuinely declares no geometry (a light rig, a particle emitter, or an
/// audio-only asset). Those are reported separately from unresolved references and are never given a
/// substitute mesh.</para>
/// </remarks>
public static partial class IslandPlacementAssets
{
	/// <summary>
	/// Why a placement produced no mesh. <c>NotDrawable</c> is a shipped config that declares no
	/// geometry; <c>Missing</c> is a path the shipped document names and the install does not hold;
	/// <c>Unresolved</c> is a reference the reader could not turn into a mesh (a defect).
	/// </summary>
	public enum AssetGap
	{
		Unresolved,
		NotDrawable,
		Missing,
	}

	/// <summary>Bounds the reference walk so a malformed document cannot loop.</summary>
	internal const int MaxChainFiles = 64;

	/// <summary>
	/// Returns the config/descriptor and mesh files every placement needs, the placements whose
	/// shipped asset declares nothing drawable, the placements that name a file this data source
	/// does not hold (<c>Missing</c>), and the references that could not be resolved. Paths are the
	/// game's virtual paths, ready for a package copy.
	/// </summary>
	public static (List<string> Files, List<string> NotDrawable, List<string> Missing, List<string> Unresolved) Resolve(
		IslandScene scene,
		GameProfile profile,
		IGameDataSource source)
	{
		List<string> files = new();
		List<string> notDrawable = new();
		List<string> missing = new();
		List<string> unresolved = new();
		HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> noticed = new(StringComparer.Ordinal);
		IReadOnlyList<AreaObjectPlacement> placements = scene.GameData.StaticPlacements;
		if (placements.Count == 0)
		{
			return (files, notDrawable, missing, unresolved);
		}

		string[] assetDocuments = AssetDocuments(source);
		Dictionary<string, IslandAssetResolution> resolutions = ResolveVariations(placements, source, assetDocuments);
		if (assetDocuments.Length == 0)
		{
			foreach (AreaObjectPlacement placement in placements)
			{
				if (placement.Guid != null && noticed.Add(placement.Guid))
				{
					unresolved.Add($"{placement.Guid}: no assets.xml in this data source");
				}
			}
			return (files, notDrawable, missing, unresolved);
		}

		Dictionary<string, PlacementGraphic> graphics = new(StringComparer.OrdinalIgnoreCase);
		foreach (AreaObjectPlacement placement in placements)
		{
			if (placement.Guid == null)
			{
				continue;
			}
			// The object's own <DynamicVariation><ConfigFilename> is the reference tool's cfg source
			// (island1800.py `_object`, line 133). It overrides the assets.xml variant and is the
			// only path for a GUID the shipped assets.xml does not carry. The exception is a direct cfg
			// this install does not ship (a stale authoring path such as test_data/...) while assets.xml
			// names a shipped object: the shipped record wins. Decided by the data (does the file ship),
			// not by a folder name - a folder list wrongly skipped 52 shipped .cfg in
			// data/graphics/ui/placeholder/ (herd_goat.cfg 135 references, ...), 2026-11-25.
			string? directConfig = DirectConfig(placement);
			IslandAssetResolution? shipped = resolutions.TryGetValue(Key(placement), out IslandAssetResolution? resolved) ? resolved : null;
			IslandAssetResolution? resolution;
			if (directConfig != null)
			{
				resolution = shipped?.ConfigPath != null && !source.TryFind(directConfig, out _)
					? shipped
					: new IslandAssetResolution(placement.Guid, placement.Variation, directConfig, "DynamicVariation/ConfigFilename");
			}
			else
			{
				if (shipped == null)
				{
					// A placement GUID absent from assets.xml is a runtime/quest marker, not a lost
					// mesh: the object carries no DynamicVariation/ConfigFilename either. The
					// reference tool's _object reads that direct cfg and draws nothing when it is
					// absent. Report it as non-drawable, not as an unresolved reference.
					if (noticed.Add(placement.Guid))
					{
						notDrawable.Add($"{placement.Guid}: no assets.xml record and no DynamicVariation/ConfigFilename (runtime marker)");
					}
					continue;
				}
				resolution = shipped;
				if (resolution.ConfigPath == null)
				{
					if (noticed.Add(placement.Guid + "|" + resolution.Reason))
					{
						(resolution.NonGraphic ? notDrawable : unresolved).Add($"{placement.Guid}: {resolution.Reason}");
					}
					continue;
				}
			}
			string configPath = resolution.ConfigPath!;
			if (!graphics.TryGetValue(configPath, out PlacementGraphic? graphic))
			{
				graphic = source.TryFind(configPath, out _)
					? ReadGraphic(source, configPath)
					: PlacementGraphic.Absent;
				graphics[configPath] = graphic;
			}
			if (graphic.Files.Count == 0)
			{
				// The config is not in this data source. A dev/test placeholder is a known
				// non-drawable object, not a lost asset; any other path is a missing shipped file.
				// Both go through the same classifier the viewer uses, so the population audit and
				// the render log cannot disagree.
				foreach ((AssetGap gap, string message) in AbsenceMessages(placement, configPath, graphic))
				{
					(gap == AssetGap.NotDrawable ? notDrawable : gap == AssetGap.Missing ? missing : unresolved).Add(message);
				}
				continue;
			}
			// The config chain is copied whether or not it names a mesh: the package has to hold the
			// document assets.xml points at, so a later audit can tell "declares no mesh" from "lost".
			foreach (string file in graphic.Files)
			{
				if (seen.Add(file))
				{
					files.Add(file);
				}
			}
			// The material textures the config names, resolved to their _0.dds base mip. Without them a
			// package holds geometry whose every material resolves to nothing.
			foreach (string texture in graphic.Textures)
			{
				if (seen.Add(texture))
				{
					files.Add(texture);
				}
			}
			if (graphic.Meshes.Count == 0)
			{
				if (graphic.DecalCount > 0 && graphic.TerrainDecalCount == 0)
				{
					// A decal-only config whose DECALs are all Terrain-Baked / Vehicle / Projected (underwater_01.cfg): the engine bakes
					// Terrain-Baked into the terrain (TerrainBakeDecal), which the viewer's bake does not run. A config with a
					// Type Terrain DECAL goes on: the viewer draws it with the compiled decal_pbr variant (Dx12Viewer.ShippedDecals.cs).
					notDrawable.Add($"{placement.Guid}: decal-only config {configPath} ({graphic.DecalCount} DECAL entr(ies), none of Type Terrain) NOT drawn: Terrain-Baked/Vehicle/Projected decals are not run (TerrainBakeDecal not in the viewer bake)");
					continue;
				}
				if (graphic.TerrainDecalCount > 0)
				{
					continue;
				}
				foreach ((AssetGap gap, string message) in AbsenceMessages(placement, configPath, graphic))
				{
					(gap == AssetGap.NotDrawable ? notDrawable : gap == AssetGap.Missing ? missing : unresolved).Add(message);
				}
				continue;
			}
			foreach (string mesh in graphic.Meshes)
			{
				if (seen.Add(mesh))
				{
					files.Add(mesh);
				}
			}
		}
		return (files, notDrawable, missing, unresolved);
	}

	/// <summary>
	/// Resolves every placement that carries a transform to a drawable instance: config, the meshes
	/// that config names, the stored position and the stored yaw. Placements whose shipped asset
	/// declares no mesh are reported as not drawable, never as a guessed asset; placements whose
	/// fields cannot be read stay out of the list.
	/// </summary>
	/// <summary>
	/// Parses the shipped <c>&lt;Mesh&gt;&lt;Scale&gt;</c>. The document writes either one scalar
	/// (<c>2.3052573</c>) or three components (<c>1.3919951 1.1562402 4.328751</c>); both are the
	/// engine's own forms (Floats.Scale in IslandGameObject.Read).
	/// </summary>
	internal static bool TryParseScale(string? text, out Vector3 scale)
	{
		scale = Vector3.One;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		// A raw FileDB float3 payload (the <Prop><Scale> form) arrives as 24 hex digits, one
		// little-endian f32 per 8 digits.
		if (text.Length == 24 && TryParseHexFloats(text, out float hx, out float hy, out float hz))
		{
			scale = new Vector3(hx, hy, hz);
			return true;
		}
		string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (parts.Length == 1)
		{
			if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float uniform))
			{
				return false;
			}
			scale = new Vector3(uniform);
			return true;
		}
		if (parts.Length == 3
			&& float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
			&& float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
			&& float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
		{
			scale = new Vector3(x, y, z);
			return true;
		}
		return false;
	}

	/// <summary>
	/// Parses the shipped <c>&lt;Mesh&gt;&lt;Orientation&gt;</c> quaternion (<c>x y z w</c>). When
	/// absent the engine falls back to a yaw about +Y built from <c>Direction</c>.
	/// </summary>
	/// <summary>
	/// The engine's placement rotation and scale for one gamedata object, the same rule the props use
	/// (IslandGameObject.Read / ConfigTransform.Compose): rotation = <c>Mesh/Orientation</c> (x y z w) when
	/// present, else <c>Quaternion.CreateFromAxisAngle(UnitY, -Direction)</c> with Direction a yaw in
	/// radians; scale = <c>Mesh/Scale</c>, else 1. Returns false only when a present value is malformed.
	/// </summary>
	public static bool TryPlacementTransform(AreaObjectPlacement placement, out Quaternion rotation, out Vector3 scale)
	{
		bool ok = true;
		if (!TryParseScale(placement.Scale, out scale))
		{
			ok &= string.IsNullOrWhiteSpace(placement.Scale);
			scale = Vector3.One;
		}
		if (TryParseQuaternion(placement.Orientation, out rotation))
		{
			return ok;
		}
		ok &= string.IsNullOrWhiteSpace(placement.Orientation);
		float yaw = 0f;
		if (!string.IsNullOrWhiteSpace(placement.Direction)
			&& !float.TryParse(placement.Direction, NumberStyles.Float, CultureInfo.InvariantCulture, out yaw))
		{
			ok = false;
			yaw = 0f;
		}
		rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -yaw);
		return ok;
	}

	private static bool TryParseQuaternion(string? text, out Quaternion rotation)
	{
		rotation = Quaternion.Identity;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		// A raw FileDB float4 payload (the <Prop><Rotation> form) arrives as 32 hex digits.
		if (text.Length == 32
			&& TryParseHexFloats(text, out float qx, out float qy, out float qz, out float qw)
			&& qx * qx + qy * qy + qz * qz + qw * qw > 1e-8f)
		{
			rotation = Quaternion.Normalize(new Quaternion(qx, qy, qz, qw));
			return true;
		}
		string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (parts.Length != 4
			|| !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
			|| !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
			|| !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z)
			|| !float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float w))
		{
			return false;
		}
		Quaternion parsed = new(x, y, z, w);
		rotation = parsed.LengthSquared() > 1e-8f ? Quaternion.Normalize(parsed) : Quaternion.Identity;
		return true;
	}

	/// <summary>
	/// Decodes 2/3/4 f32 values stored as hex text (8 digits each). The FileDB converter writes the
	/// bytes in file order, which is little-endian, so each 8-digit group is the float's bytes
	/// reversed: <c>0000803F</c> is <c>1.0f</c> (bytes 00 00 80 3F), not <c>0x0000803F</c>. Parsing the
	/// group as a big-endian hex number and reinterpreting it directly gave 1.1e-41 for 1.0 — 626 of
	/// 626 hex-form placements decoded wrong (docs/audit/SCALE-CROSSREF-2026-11-07).
	/// </summary>
	private static bool TryParseHexFloats(string text, out float a, out float b, out float c)
	{
		a = b = c = 0f;
		if (text.Length != 24)
		{
			return false;
		}
		if (!uint.TryParse(text.AsSpan(0, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint x)
			|| !uint.TryParse(text.AsSpan(8, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint y)
			|| !uint.TryParse(text.AsSpan(16, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint z))
		{
			return false;
		}
		a = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReverseEndianness(x));
		b = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReverseEndianness(y));
		c = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReverseEndianness(z));
		return float.IsFinite(a) && float.IsFinite(b) && float.IsFinite(c);
	}

	private static bool TryParseHexFloats(string text, out float a, out float b, out float c, out float d)
	{
		a = b = c = d = 0f;
		if (text.Length != 32)
		{
			return false;
		}
		if (!uint.TryParse(text.AsSpan(0, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint x)
			|| !uint.TryParse(text.AsSpan(8, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint y)
			|| !uint.TryParse(text.AsSpan(16, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint z)
			|| !uint.TryParse(text.AsSpan(24, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint w))
		{
			return false;
		}
		a = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReverseEndianness(x));
		b = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReverseEndianness(y));
		c = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReverseEndianness(z));
		d = BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReverseEndianness(w));
		return float.IsFinite(a) && float.IsFinite(b) && float.IsFinite(c) && float.IsFinite(d);
	}

	/// <summary>
	/// <c>&lt;Prop&gt;&lt;Color&gt;</c> / <c>&lt;Mesh&gt;&lt;DyeColorDetail&gt;</c>. A raw FileDB float3/float4
	/// arrives as 24 or 32 hex digits; the text form is three or four decimals.
	/// </summary>
	/// <summary><c>&lt;Mesh&gt;&lt;DyeColorDetail&gt;</c>: three or four decimal bytes 0..255, returned / 255.</summary>
	private static bool TryParseByteColor(string text, out Vector4 color, out bool alphaNeutral)
	{
		color = Vector4.One;
		alphaNeutral = false;
		string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (parts.Length is < 3 or > 4)
		{
			return false;
		}
		float[] values = new float[4];
		values[3] = 255f;
		for (int i = 0; i < parts.Length; i++)
		{
			if (!byte.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte b))
			{
				return false;
			}
			values[i] = b;
		}
		color = new Vector4(values[0], values[1], values[2], values[3]) / 255f;
		alphaNeutral = parts.Length == 3;
		return true;
	}

	private static bool TryParseColor(string text, out Vector4 color, out bool alphaNeutral)
	{
		color = Vector4.One;
		alphaNeutral = false;
		if (text.Length == 32 && TryParseHexFloats(text, out float hx, out float hy, out float hz, out float hw))
		{
			color = new Vector4(hx, hy, hz, hw);
			return true;
		}
		if (text.Length == 24 && TryParseHexFloats(text, out float x3, out float y3, out float z3))
		{
			// The document carries three components; alpha is not a shipped value here.
			color = new Vector4(x3, y3, z3, 1f);
			alphaNeutral = true;
			return true;
		}
		string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (parts.Length is < 3 or > 4)
		{
			return false;
		}
		float[] values = new float[parts.Length];
		for (int i = 0; i < parts.Length; i++)
		{
			if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]) || !float.IsFinite(values[i]))
			{
				return false;
			}
		}
		color = parts.Length == 4
			? new Vector4(values[0], values[1], values[2], values[3])
			: new Vector4(values[0], values[1], values[2], 1f);
		alphaNeutral = parts.Length == 3;
		return true;
	}

	public static (List<IslandPlacementInstance> Instances, List<string> NotDrawable, List<string> Missing, List<string> Unresolved) ResolveInstances(
		IslandScene scene,
		GameProfile profile,
		IGameDataSource source,
		List<string>? waterfallPlacements = null,
		List<IslandPlacementInstance>? feedbackPlacements = null,
		List<PlacementLedgerRecord>? outcomes = null)
	{
		List<IslandPlacementInstance> instances = new();
		List<string> notDrawable = new();
		List<string> missing = new();
		List<string> unresolved = new();
		IReadOnlyList<AreaObjectPlacement> placements = scene.GameData.StaticPlacements;
		if (placements.Count == 0)
		{
			return (instances, notDrawable, missing, unresolved);
		}

		string[] assetDocuments = AssetDocuments(source);
		Dictionary<string, IslandAssetResolution> resolutions = ResolveVariations(placements, source, assetDocuments);
		Dictionary<string, PlacementGraphic> graphics = new(StringComparer.OrdinalIgnoreCase);
		// Absent/malformed transform fields are counted and printed; the engine's own defaults
		// (Floats.Scale ?? 1, Floats.Quaternion ?? the Mesh constructor orientation) are applied only after the
		// absence is reported, so a missing field cannot look like a real shipped value.
		int missingScale = 0;
		int malformedScale = 0;
		int missingOrientation = 0;
		int malformedOrientation = 0;
		List<string> malformedTransform = new();
		int colored = 0;
		int collectableSnapped = 0;
		int colorAlphaNeutral = 0;
		int malformedColor = 0;
		int placementIndex = -1;
		// Objects the game hides in a running session that the active IslandStage draws (InitialVisibility 0 /
		// OnlyVisibleInEditor 1), counted per reason with examples for the stage summary.
		Dictionary<string, (int Count, List<string> Examples)> stageDrawn = new(StringComparer.Ordinal);
		foreach (AreaObjectPlacement placement in placements)
		{
			placementIndex++;
			int outcomeIndex = placementIndex;
			IslandAssetResolution? outcomeResolution = null;
			// One ledger record per declared placement: the last stage it reached and why it stopped there.
			void Outcome(string stage, string code, string reason) => outcomes?.Add(new PlacementLedgerRecord(
				outcomeIndex, placement.Guid, placement.Container, outcomeResolution?.Template, outcomeResolution?.AssetName,
				placement.Variation, placement.Position, outcomeResolution?.ConfigPath, stage, code, reason));
			if (placement.Guid == null)
			{
				unresolved.Add("placement without GUID");
				Outcome("read", "PL-NO-GUID", "placement without GUID");
				continue;
			}
			string? directConfig = DirectConfig(placement);
			IslandAssetResolution? shipped = resolutions.TryGetValue(Key(placement), out IslandAssetResolution? resolved) ? resolved : null;
			IslandAssetResolution? resolution;
			if (directConfig != null)
			{
				// A stale authoring path (test_data/ or a UI placeholder) does not override the
				// shipped assets.xml record for the same GUID.
				resolution = shipped?.ConfigPath != null && !source.TryFind(directConfig, out _)
					? shipped
					: new IslandAssetResolution(placement.Guid, placement.Variation, directConfig, "DynamicVariation/ConfigFilename");
			}
			else
			{
				if (shipped == null)
				{
					notDrawable.Add($"{placement.Guid}: no assets.xml record and no DynamicVariation/ConfigFilename (runtime marker)");
					Outcome("read", "PL-NO-ASSET", "no assets.xml record and no DynamicVariation/ConfigFilename (runtime marker)");
					continue;
				}
				resolution = shipped;
			}
			outcomeResolution = resolution;
			if (waterfallPlacements != null && ResolutionNamesWaterfall(resolution))
			{
				// The island names a GUID; the shipped asset record is the only place the family name
				// exists. Count the placement, not the distinct reason (one waterfall is composed of
				// several effect objects and audio spots with the same asset), and count a
				// non-graphic audio spot as well as a drawable effect object.
				waterfallPlacements.Add($"{placement.Guid}: {resolution.AssetName ?? "(unnamed)"} [{resolution.Template ?? "(no template)"}] {resolution.ConfigPath ?? resolution.Reason}");
			}
			if (resolution.ConfigPath == null)
			{
				(resolution.NonGraphic ? notDrawable : unresolved).Add($"{placement.Guid}: {resolution.Reason}");
				Outcome("resolved", !resolution.NonGraphic ? "PL-NO-GRAPHIC"
					: resolution.Reason.Contains("OnlyVisibleInEditor", StringComparison.Ordinal) ? "PL-EDITOR-ONLY"
					: resolution.Reason.Contains("InitialVisibility", StringComparison.Ordinal) ? "PL-INVISIBLE-ON-LOAD"
					: "PL-NON-GRAPHIC", resolution.Reason);
				continue;
			}
			if (!TryParsePosition(placement.Position, out Float3 position))
			{
				unresolved.Add($"{placement.Guid}: position '{placement.Position}' is not three numbers");
				Outcome("resolved", "PL-BAD-POSITION", $"position '{placement.Position}' is not three numbers");
				continue;
			}
			if (resolution.Collectable)
			{
				// Engine (sub_140c102a0, island load): a Collectable object's x and z are snapped to the tile centre,
				// floorf(v) + [0x14550d700], before the island transform (addss at 0x140c10c16 / 0x140c10c2f).
				float half = EngineConstant.Is(0x140c10c16, "F30F5805E2CA8F04", "CollectableSnapAdd")
					? EngineConstant.Float(0x14550d700, "CollectableSnapOffset")
					: float.NaN;
				if (float.IsNaN(half))
				{
					Console.WriteLine($"NOT FOUND  collectable snap: {placement.Guid} keeps its stored x/z (the exe's snap offset was not read)");
				}
				else
				{
					position = new Float3(MathF.Floor(position.X) + half, position.Y, MathF.Floor(position.Z) + half);
					collectableSnapped++;
				}
			}
			float yaw = 0f;
			if (!string.IsNullOrWhiteSpace(placement.Direction)
				&& !float.TryParse(placement.Direction, NumberStyles.Float, CultureInfo.InvariantCulture, out yaw))
			{
				unresolved.Add($"{placement.Guid}: direction '{placement.Direction}' is not a number");
				Outcome("resolved", "PL-BAD-DIRECTION", $"direction '{placement.Direction}' is not a number");
				continue;
			}
			string configPath = resolution.ConfigPath!;
			if (!graphics.TryGetValue(configPath, out PlacementGraphic? graphic))
			{
				graphic = source.TryFind(configPath, out _)
					? ReadGraphic(source, configPath)
					: PlacementGraphic.Absent;
				graphics[configPath] = graphic;
			}
			bool feedbackOnly = false;
			if (graphic.Meshes.Count == 0)
			{
				if (graphic.DecalCount > 0 && graphic.TerrainDecalCount == 0)
				{
					// See the copy rule above: only Terrain-Baked/Vehicle/Projected DECALs, none the viewer draws.
					notDrawable.Add($"{placement.Guid}: decal-only config {configPath} ({graphic.DecalCount} DECAL entr(ies), none of Type Terrain) NOT drawn: Terrain-Baked/Vehicle/Projected decals are not run (TerrainBakeDecal not in the viewer bake)");
					Outcome("resolved", "PL-DECAL-BAKED", $"decal-only config ({graphic.DecalCount} DECAL entr(ies), none of Type Terrain); Terrain-Baked/Vehicle/Projected are not run (TerrainBakeDecal not in the viewer bake)");
					continue;
				}
				// A mesh-less config with a sibling feedback file (the engine's .cfg -> .fc rule, 0x140ca8960) is a feedback
				// object: its actors are what it shows, so it is kept for FeedbackActors with its transform, not dropped.
				feedbackOnly = graphic.TerrainDecalCount == 0 && feedbackPlacements != null && FeedbackDocument.PathFor(configPath) is { } feedbackPath && source.Probe(feedbackPath, out _);
				if (!feedbackOnly && graphic.TerrainDecalCount == 0)
				{
					foreach ((AssetGap gap, string message) in AbsenceMessages(placement, configPath, graphic))
					{
						(gap == AssetGap.NotDrawable ? notDrawable : gap == AssetGap.Missing ? missing : unresolved).Add(message);
						Outcome("resolved", gap == AssetGap.Missing ? "PL-FILE-MISSING"
							: message.Contains("Particles", StringComparison.Ordinal) ? "PL-PARTICLE-ONLY"
							: message.Contains("sections: Lights", StringComparison.Ordinal) ? "PL-LIGHT-ONLY"
							: gap == AssetGap.NotDrawable ? "PL-NO-MESH" : "PL-UNRESOLVED",
							message.StartsWith(placement.Guid + ": ", StringComparison.Ordinal) ? message[(placement.Guid.Length + 2)..] : message);
					}
					continue;
				}
			}
			// Engine transform (IslandGameObject.Read / ConfigTransform.Compose):
			//   World = S(Mesh/Scale) * R(Mesh/Orientation) * T(Position)
			// with the Mesh constructor's orientation [0x145e64e78] when Mesh/Orientation is absent (sub_1410640a0, sub_1410663d0)
			// (Quaternion.CreateFromAxisAngle(UnitY, -Direction)).
			Vector3 scale;
			string scaleOrigin = "shipped";
			if (!TryParseScale(placement.Scale, out scale))
			{
				scale = Vector3.One; // engine: IslandGameObject.Read, Floats.Scale(...) ?? Vector3.One
				if (string.IsNullOrWhiteSpace(placement.Scale))
				{
					missingScale++;
					scaleOrigin = "absent->1";
				}
				else
				{
					malformedScale++;
					malformedTransform.Add(placement.Guid ?? "?");
					scaleOrigin = "malformed->1";
				}
			}
			Quaternion rotation;
			if (!TryParseQuaternion(placement.Orientation, out rotation))
			{
				// Engine: the Mesh component is constructed with the orientation [0x145e64e78] (sub_1410640a0:
				// movups xmm0, [rel 0x145e64e78] at 0x141064142 -> [mesh+0x30]); the object reader (sub_141067810) only
				// replaces it when Orientation is stated, and the render description (sub_1410663d0) always takes mesh +0x30
				// - Direction is not used for the mesh rotation.
				if (MeshDefaultOrientation() is not { } meshDefault)
				{
					unresolved.Add($"{placement.Guid}: no Orientation and the Mesh constructor default [0x145e64e78] was not read from the exe");
					Outcome("resolved", "PL-NO-ORIENTATION", "no Orientation; the Mesh constructor default [0x145e64e78] (sub_1410640a0) was not read from the exe");
					continue;
				}
				rotation = meshDefault;
				if (string.IsNullOrWhiteSpace(placement.Orientation))
				{
					missingOrientation++;
				}
				else
				{
					malformedOrientation++;
					malformedTransform.Add(placement.Guid ?? "?");
				}
			}
			// <Prop><Color> overrides <Mesh><DyeColorDetail> (IslandGameObject.Read). Absent on both
			// is the identity multiplier; a present value that does not parse is reported.
			bool fromProp = !string.IsNullOrWhiteSpace(placement.Color);
			string? colorText = fromProp ? placement.Color : placement.DyeColorDetail;
			Vector4 color = Vector4.One;
			if (!string.IsNullOrWhiteSpace(colorText))
			{
				// <Mesh><DyeColorDetail> is four decimal bytes (shipped: '255 255 255 255' beside the
				// <Prop><Color> hex float4 0000803F x4 = 1.0 for the same white), so it is u8 RGBA / 255.
				// Reading those bytes as floats multiplied the albedo by 255 (the white blow-outs on
				// moderate_3rdparty06_01).
				if (fromProp ? TryParseColor(colorText, out Vector4 parsed, out bool alphaNeutral) : TryParseByteColor(colorText, out parsed, out alphaNeutral))
				{
					color = parsed;
					colored++;
					if (alphaNeutral)
					{
						colorAlphaNeutral++;
					}
				}
				else
				{
					malformedColor++;
					Console.WriteLine($"NOT FOUND  placement transform: {placement.Guid} colour '{colorText}' is not a float3/float4; using (1,1,1,1)");
				}
			}
			bool terrainDecalOnly = graphic.Meshes.Count == 0 && graphic.TerrainDecalCount > 0;
			string stageNote = "";
			if (resolution.HiddenInGame is { } hiddenInGame)
			{
				string kind = hiddenInGame.StartsWith("Mesh/OnlyVisibleInEditor", StringComparison.Ordinal) ? "OnlyVisibleInEditor 1" : "InitialVisibility 0";
				(int count, List<string> examples) = stageDrawn.TryGetValue(kind, out var entry) ? entry : (0, new List<string>());
				if (examples.Count < 6 && !examples.Contains(resolution.AssetName ?? placement.Guid!, StringComparer.Ordinal))
				{
					examples.Add(resolution.AssetName ?? placement.Guid!);
				}
				stageDrawn[kind] = (count + 1, examples);
				stageNote = $"; drawn by island stage '{IslandStage.CurrentLabel}' although the game hides it: {hiddenInGame}";
			}
			Outcome("resolved", feedbackOnly ? "PL-FEEDBACK-OBJECT" : terrainDecalOnly ? "PL-DECAL-TERRAIN" : "PL-RESOLVED",
				(feedbackOnly ? "mesh-less config with a .fc: its actors are expanded"
				: terrainDecalOnly ? $"decal-only config ({graphic.TerrainDecalCount} of {graphic.DecalCount} DECAL entr(ies) Type Terrain): the viewer draws it with the compiled decal_pbr variant"
				: "graphic resolved") + stageNote);
			(feedbackOnly ? feedbackPlacements! : instances).Add(new IslandPlacementInstance(
				placement.Guid,
				placement.Variation,
				configPath,
				graphic.Meshes,
				position,
				yaw,
				new Float3(scale.X, scale.Y, scale.Z),
				rotation,
				color,
				placementIndex,
				placement.Position,
				placement.Direction,
				placement.Scale,
				placement.Orientation,
				scaleOrigin)
			{
				Conditions = placement.Conditions,
				CurrentSequenceId = placement.CurrentSequenceId,
			});
		}
		Console.WriteLine(stageDrawn.Count == 0
			? $"island stage '{IslandStage.CurrentLabel}': no placement the game hides was drawn"
			: $"island stage '{IslandStage.CurrentLabel}': drawn although the game hides them - "
				+ string.Join("; ", stageDrawn.Select(pair => $"{pair.Value.Count} with {pair.Key} (e.g. {string.Join(", ", pair.Value.Examples)})")));
		if (missingScale > 0 || malformedScale > 0 || missingOrientation > 0 || malformedOrientation > 0)
		{
			// An absent field is expected shipped data: the engine itself applies Floats.Scale ?? 1 and
			// the Mesh constructor orientation [0x145e64e78]. Only a PRESENT value that does not parse is a defect,
			// so the line is a NOTICE and names the malformed placements.
			Console.WriteLine(
				$"placement transform: scale missing {missingScale} (engine default 1), scale malformed {malformedScale}, orientation missing {missingOrientation} (Mesh constructor default [0x145e64e78], sub_1410640a0), orientation malformed {malformedOrientation}" +
				(malformedTransform.Count == 0 ? "" : $"; malformed placements: {string.Join(", ", malformedTransform.Take(10))}"));
		}
		if (collectableSnapped > 0)
		{
			Console.WriteLine($"placement transform: {collectableSnapped} Collectable placement(s) snapped to the tile centre (engine sub_140c102a0: floorf(x/z) + [0x14550d700])");
		}
		if (colored > 0 || malformedColor > 0)
		{
			Console.WriteLine($"placement color: {colored} placement(s) carry <Prop><Color> or <Mesh><DyeColorDetail>; {malformedColor} present value(s) did not parse; {colorAlphaNeutral} three-component value(s) got the neutral alpha 1");
		}
		// Content census: every <Values> child the island's own asset records declare, counted. This
		// is what makes a family the viewer does not consume visible in the log — audio, particles and
		// effect-only assets have no drawable mesh, so without this line they would simply be absent
		// from the frame with nothing said about them.
		Dictionary<string, int> valueKinds = new(StringComparer.OrdinalIgnoreCase);
		foreach (IslandAssetResolution resolution in resolutions.Values)
		{
			foreach (string section in resolution.ValuesSections ?? [])
			{
				valueKinds[section] = valueKinds.GetValueOrDefault(section) + 1;
			}
		}
		if (valueKinds.Count > 0)
		{
			Console.WriteLine(
				$"content  gamedata asset <Values>: {string.Join(", ", valueKinds.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key} {pair.Value}"))}");
		}
		int soundEmitters = valueKinds.GetValueOrDefault("SoundEmitter");
		int moodProviders = valueKinds.GetValueOrDefault("AmbientMoodProvider");
		if (soundEmitters > 0 || moodProviders > 0)
		{
			Console.WriteLine($"RenderOmission  audio: {soundEmitters} asset record(s) declare <SoundEmitter> and {moodProviders} <AmbientMoodProvider>; the viewer has no audio path, so no island sound is played");
		}
		int particleAssets = valueKinds.GetValueOrDefault("Particle") + valueKinds.GetValueOrDefault("ParticleEmitter") + valueKinds.GetValueOrDefault("Effect");
		if (particleAssets > 0)
		{
			Console.WriteLine($"RenderOmission  particles: {particleAssets} asset record(s) declare a particle/effect value; the viewer draws no particle emitter");
		}
		return (instances, notDrawable, missing, unresolved);
	}

	/// <summary>
	/// Reads every placement's <c>assets.xml</c> record once, keyed by GUID + Variation. When several
	/// documents carry the GUID, the first one that has it wins, in the source's path order.
	/// </summary>
	private static Dictionary<string, IslandAssetResolution> ResolveVariations(
		IReadOnlyList<AreaObjectPlacement> placements,
		IGameDataSource source,
		string[] assetDocuments)
	{
		Dictionary<string, IslandAssetResolution> resolutions = new(StringComparer.Ordinal);
		// The placed GUIDs and their SkinGuid assets (a skin's SkinVariations name the graphic, sub_140ca60e0).
		string[] guids = placements
			.SelectMany(placement => new[] { placement.Guid }.Concat(placement.SkinGuids))
			.Where(guid => !string.IsNullOrWhiteSpace(guid))
			.Select(guid => guid!)
			.Distinct(StringComparer.Ordinal)
			.ToArray();
		if (guids.Length == 0)
		{
			return resolutions;
		}
		AssetMeshVisibility visibility = AssetMeshVisibility.Read(source);
		foreach (string document in assetDocuments)
		{
			if (!source.TryFind(document, out _))
			{
				continue;
			}
			using MemoryStream stream = new(source.Read(document), writable: false);
			IslandAssetIndex assetIndex = IslandAssetIndex.Read(stream, guids, visibility);
			foreach ((string guid, IslandAssetIndex.AssetRecord record) in assetIndex.Records)
			{
				PlacedAssetRecords.Add(guid, record);
			}
			foreach (AreaObjectPlacement placement in placements)
			{
				if (placement.Guid == null)
				{
					continue;
				}
				string key = Key(placement);
				if (!resolutions.ContainsKey(key))
				{
					resolutions[key] = assetIndex.Resolve(placement);
				}
			}
		}
		return resolutions;
	}

	/// <summary>
	/// Follows a config or descriptor to its leaves: nested <c>.cfg</c>/<c>.prp</c> references named by
	/// <c>&lt;FileName&gt;</c> or <c>&lt;MeshFileName&gt;</c>, and every <c>.rdm</c> the chain names.
	/// Only shipped files are collected; a reference with no shipped file is reported as missing.
	/// </summary>
	internal static PlacementGraphic ReadGraphic(IGameDataSource source, string entryPath)
	{
		List<string> files = new();
		List<string> meshes = new();
		List<string> textures = new();
		List<string> missing = new();
		List<string> sections = new();
		int decals = 0;
		int terrainDecals = 0;
		HashSet<string> visited = new(StringComparer.OrdinalIgnoreCase) { entryPath };
		HashSet<string> meshSeen = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> textureSeen = new(StringComparer.OrdinalIgnoreCase);
		Queue<string> pending = new();
		pending.Enqueue(entryPath);
		while (pending.Count > 0 && files.Count < MaxChainFiles)
		{
			string current = pending.Dequeue();
			if (!source.TryFind(current, out _))
			{
				missing.Add(current);
				continue;
			}
			files.Add(current);
			string text = Encoding.UTF8.GetString(source.Read(current));
			if (files.Count == 1 && current.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
			{
				sections.AddRange(RootSections(text));
			}
			foreach (Match match in MaterialTexture().Matches(text))
			{
				string authored = Normalize(match.Groups[2].Value);
				if (!authored.StartsWith("data/", StringComparison.OrdinalIgnoreCase) || authored.Length <= 4)
				{
					continue;
				}
				// Engine rule: FUN_141ec11f0 cuts at the last '.' and formats "%ls_%u.dds" (0x14520d238);
				// FUN_141ebca50 calls it with index 0 (141ebd3c5 XOR R8D,R8D) after the
				// check 0x140079700 on the authored name fails (that this check is "exists in archive" is inferred).
				string dds = authored[..^Path.GetExtension(authored).Length] + "_0.dds";
				if (source.TryFind(dds, out _) && textureSeen.Add(dds))
				{
					textures.Add(dds);
				}
			}
			// A DECAL entry (decal-only configs such as gras_decal_green_3rdparty_01.cfg, sand_decal_01.cfg) is drawable
			// geometry too: the viewer's walk builds the engine's decal grid for it (FUN_141e6a490). Until 2026-11-26 such
			// placements were classed "declares no mesh" here and never reached the viewer.
			decals += DecalConfig().Count(text);
			terrainDecals += TerrainDecalType().Count(text);
			foreach (Match match in MeshPath().Matches(text))
			{
				string mesh = Normalize(match.Value);
				if (!mesh.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				// A MODEL may name a LOD the install does not ship; the next shipped sibling is the
				// level the engine would use (see LodSibling). Without this the whole placement was
				// classified as having no mesh and never reached the renderer.
				string resolved = LodSibling.Resolve(source, mesh);
				if (!source.TryFind(resolved, out _))
				{
					missing.Add($"{mesh} (named by {current})");
					continue;
				}
				if (meshSeen.Add(resolved))
				{
					meshes.Add(resolved);
				}
			}
			foreach (Match match in ConfigReference().Matches(text))
			{
				string reference = Normalize(match.Groups[1].Value);
				if (!reference.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				if (!reference.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)
					&& !reference.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				if (visited.Add(reference))
				{
					pending.Enqueue(reference);
				}
			}
		}
		if (pending.Count > 0)
		{
			Console.WriteLine($"NOT FOUND  placement config chain {entryPath}: the walk stopped at {MaxChainFiles} files; {pending.Count} reference(s) not read, first {pending.Peek()}");
		}
		return new PlacementGraphic(files, meshes, textures, missing, sections, pending.Count) { DecalCount = decals, TerrainDecalCount = terrainDecals };
	}

	/// <summary>
	/// Names the reason a config chain produced no mesh, distinguishing a config that declares no
	/// geometry at all (<c>NotDrawable</c>: a light rig, a particle emitter) from a path the shipped
	/// document names and this data source does not hold (<c>Missing</c>) and a genuine reader
	/// failure (<c>Unresolved</c>).
	/// </summary>
	private static IEnumerable<(AssetGap Gap, string Message)> AbsenceMessages(AreaObjectPlacement placement, string configPath, PlacementGraphic graphic)
	{
		if (graphic.Files.Count == 0)
		{
			// The config assets.xml names is not in this data source at all: a stale or
			// region-specific path in the shipped document, not a reader failure.
			yield return (AssetGap.Missing, $"{placement.Guid}: {configPath} is named by the shipped documents and is not present in this data source");
			yield break;
		}
		if (graphic.Missing.Count > 0)
		{
			foreach (string missing in graphic.Missing)
			{
				yield return (AssetGap.Missing, $"{placement.Guid}: {configPath} names {missing}, which this data source does not hold");
			}
			yield break;
		}
		if (graphic.Files.Count == 1)
		{
			string sections = graphic.Sections.Count == 0 ? "(none)" : string.Join(", ", graphic.Sections);
			yield return (AssetGap.NotDrawable, $"{placement.Guid}: config declares no mesh ({configPath}; sections: {sections})");
			yield break;
		}
		// A config chain with no .rdm is a decal/light/particle/cloth chain, not a lost mesh.
		yield return (AssetGap.NotDrawable, $"{placement.Guid}: config chain declares no mesh ({configPath} references {string.Join(", ", graphic.Files.Skip(1))})");
	}

	/// <summary>
	/// The names of the document's root children that carry sub-documents, i.e. the sections whose
	/// content is a nested <c>&lt;Config&gt;</c> block rather than a scalar field. Used only to name
	/// what a meshless config does carry (<c>Lights</c>, <c>Particles</c>, <c>PropContainers</c>), so
	/// the report says what the shipped file is instead of only that a mesh is absent.
	/// </summary>
	private static List<string> RootSections(string text)
	{
		List<string> sections = new();
		string? current = null;
		bool currentHasChildren = false;
		int depth = 0;
		int position = 0;
		while (position < text.Length)
		{
			int open = text.IndexOf('<', position);
			if (open < 0)
			{
				break;
			}
			int close = text.IndexOf('>', open + 1);
			if (close < 0)
			{
				break;
			}
			string tag = text[(open + 1)..close].Trim();
			position = close + 1;
			if (tag.Length == 0 || tag[0] == '!' || tag[0] == '?')
			{
				continue;
			}
			if (tag[0] == '/')
			{
				if (depth == 2)
				{
					depth--;
					if (current != null && currentHasChildren)
					{
						sections.Add(current);
					}
					current = null;
					currentHasChildren = false;
					continue;
				}
				depth--;
				continue;
			}
			bool selfClosing = tag[^1] == '/';
			string name = selfClosing ? tag[..^1].Trim() : tag;
			int space = name.IndexOfAny([' ', '\t', '\r', '\n']);
			if (space > 0)
			{
				name = name[..space];
			}
			if (depth == 1 && !selfClosing)
			{
				current = name;
				currentHasChildren = false;
			}
			else if (depth == 2 && current != null)
			{
				currentHasChildren = true;
			}
			if (!selfClosing)
			{
				depth++;
			}
		}
		return sections;
	}

	/// <summary>
	/// Every placement's config by the loader's own rule (<see cref="ResolveInstances"/>): the object's
	/// <c>DynamicVariation/ConfigFilename</c> when the source holds it, else the shipped <c>assets.xml</c>
	/// record for its GUID + Variation. A placement with neither is returned with a null resolution, so a
	/// caller counts it instead of losing it. No name, template or family filter is applied: every consumer
	/// of placed objects (props, particle emitters) sees the same population.
	/// </summary>
	public static List<(AreaObjectPlacement Placement, IslandAssetResolution? Resolution)> ResolvePlacements(
		IReadOnlyList<AreaObjectPlacement> placements,
		IGameDataSource source)
	{
		List<(AreaObjectPlacement, IslandAssetResolution?)> result = new(placements.Count);
		if (placements.Count == 0)
		{
			return result;
		}
		Dictionary<string, IslandAssetResolution> resolutions = ResolveVariations(placements, source, AssetDocuments(source));
		foreach (AreaObjectPlacement placement in placements)
		{
			IslandAssetResolution? shipped = placement.Guid != null && resolutions.TryGetValue(Key(placement), out IslandAssetResolution? found) ? found : null;
			string? directConfig = DirectConfig(placement);
			IslandAssetResolution? resolution = directConfig == null
				? shipped
				: shipped?.ConfigPath != null && !source.TryFind(directConfig, out _)
					? shipped
					: new IslandAssetResolution(placement.Guid ?? "", placement.Variation, directConfig, "DynamicVariation/ConfigFilename");
			result.Add((placement, resolution));
		}
		return result;
	}

	private static string[] AssetDocuments(IGameDataSource source) => source.Paths
		.Where(path => path.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase))
		.ToArray();

	// GUID, Variation and SkinGuid together select the graphic (sub_140ca60e0), so all three key the resolution cache.
	/// <summary>
	/// The Mesh component's constructor orientation (sub_1410640a0 copies the 16 bytes at 0x145e64e78 into mesh +0x30),
	/// read from Anno1800.exe after checking the instruction; null when it cannot be read.
	/// </summary>
	private static Quaternion? MeshDefaultOrientation()
	{
		if (!EngineConstant.Is(0x141064142, "0F10052F0DE004", "MeshCtorOrientationLoad"))
		{
			return null;
		}
		float x = EngineConstant.Float(0x145e64e78, "MeshDefaultOrientation", 0);
		float y = EngineConstant.Float(0x145e64e78, "MeshDefaultOrientation", 1);
		float z = EngineConstant.Float(0x145e64e78, "MeshDefaultOrientation", 2);
		float w = EngineConstant.Float(0x145e64e78, "MeshDefaultOrientation", 3);
		return float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z) || float.IsNaN(w) ? null : new Quaternion(x, y, z, w);
	}

	private static string Key(AreaObjectPlacement placement) => placement.Guid + "|" + placement.Variation + "|" + string.Join(",", placement.SkinGuids);

	/// <summary>True when the resolved record names the shipped waterfall effect family.</summary>
	private static bool ResolutionNamesWaterfall(IslandAssetResolution resolution) =>
		NamesWaterfall(resolution.AssetName) || NamesWaterfall(resolution.Template) || NamesWaterfall(resolution.ConfigPath);

	private static bool NamesWaterfall(string? value) =>
		value != null && value.Contains("waterfall", StringComparison.OrdinalIgnoreCase);

	private static string Normalize(string path) => path.Replace('\\', '/').Trim();

	/// <summary>The object's own <c>&lt;DynamicVariation&gt;&lt;ConfigFilename&gt;</c>, normalized.</summary>
	private static string? DirectConfig(AreaObjectPlacement placement)
	{
		string? value = placement.ConfigFilename?.Replace('\\', '/').Trim();
		return string.IsNullOrEmpty(value) ? null : value;
	}

	/// <summary>Matches a game path ending in <c>.rdm</c> inside a config or prop descriptor.</summary>
	[GeneratedRegex(@"[A-Za-z0-9_\-\./\\]*\.rdm", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex MeshPath();

	/// <summary>A <c>&lt;ConfigType&gt;DECAL&lt;/ConfigType&gt;</c> entry (the engine's config type 7, table 0x145f047c0).</summary>
	[GeneratedRegex(@"<ConfigType>\s*DECAL\s*</ConfigType>", RegexOptions.CultureInvariant)]
	private static partial Regex DecalConfig();

	/// <summary><c>&lt;Type&gt;Terrain&lt;/Type&gt;</c>: in a .cfg only DECAL, LIGHT and SEQUENCE nodes carry a Type, and only DECAL uses this value (census 2026-11-27, 3,497 nodes).</summary>
	[GeneratedRegex(@"<Type>\s*Terrain\s*</Type>", RegexOptions.CultureInvariant)]
	private static partial Regex TerrainDecalType();

	/// <summary>
	/// Matches a material texture key: the same five keys the engine's material reader looks up by name
	/// (<c>cModelDiffTex</c>/<c>cPropDiffuseTex</c>, <c>cModelNormalTex</c>/<c>cPropNormalTex</c>,
	/// <c>cModelMetallicTex</c>, docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md §4.10). The value is deliberately not closed by a
	/// matching tag, because a <c>.cfg</c> writes <c>&lt;cModelDiffTex&gt;x&lt;/cModelDiffTex&gt;</c>
	/// while a <c>.prp</c> writes <c>&lt;cModelDiffTex&gt;x&lt;/&gt;</c>. Shipped values are authored
	/// <c>.psd</c>/<c>.png</c> paths; the texture itself is <c>&lt;stem&gt;_0.dds</c>, the base mip of the
	/// shipped chain. Without it the package holds a config whose materials resolve to nothing.
	/// </summary>
	[GeneratedRegex(@"<(c(?:Model|Prop)(?:Diff|Normal|Metallic)Tex)>([^<]*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex MaterialTexture();

	/// <summary>
	/// Matches the text of a <c>FileName</c> or <c>MeshFileName</c> element in either shipped dialect:
	/// a <c>.cfg</c> closes its tags (<c>&lt;FileName&gt;x&lt;/FileName&gt;</c>), a shipped <c>.prp</c>
	/// does not (<c>&lt;MeshFileName&gt;x&lt;/&gt;</c>).
	/// </summary>
	[GeneratedRegex(@"<(?:Mesh)?FileName>\s*([^<\r\n]*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex ConfigReference();

	internal sealed record PlacementGraphic(
		IReadOnlyList<string> Files,
		IReadOnlyList<string> Meshes,
		IReadOnlyList<string> Textures,
		IReadOnlyList<string> Missing,
		IReadOnlyList<string> Sections,
		int UnreadReferences = 0)
	{
		/// <summary>A config path the data source does not hold.</summary>
		public static PlacementGraphic Absent { get; } = new(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>());

		/// <summary>The <c>&lt;ConfigType&gt;DECAL</c> entries the chain's documents hold.</summary>
		public int DecalCount { get; init; }

		/// <summary>DECAL entries of <c>&lt;Type&gt;Terrain&lt;/Type&gt;</c>: the ones the viewer draws with the compiled decal_pbr variant.</summary>
		public int TerrainDecalCount { get; init; }
	}

	private static bool TryParsePosition(string? text, out Float3 position)
	{
		position = default;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		// A raw FileDB float3 payload (the <Prop><Position> form) arrives as 24 hex digits, the same
		// encoding as <Prop><Scale>; decode it through the same little-endian helper rather than
		// failing the split below. No shipped island uses it today (0 of 301 in the scale audit), so
		// this closes a latent gap, not an observed one.
		if (text.Length == 24 && TryParseHexFloats(text, out float hx, out float hy, out float hz))
		{
			position = new Float3(hx, hy, hz);
			return true;
		}
		string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (parts.Length != 3
			|| !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
			|| !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
			|| !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
		{
			return false;
		}
		position = new Float3(x, y, z);
		return true;
	}
}

/// <summary>One ledger record: a declared placement, the last loader stage it reached and the reason code it stopped with.</summary>
public sealed record PlacementLedgerRecord(
	int Index,
	string? Guid,
	string? Container,
	string? Template,
	string? AssetName,
	string? Variation,
	string? Position,
	string? ConfigPath,
	string Stage,
	string Code,
	string Reason);

/// <summary>
/// One static placement that resolves to drawable geometry: the shipped config it selects, the
/// meshes that config names, and the placement's stored world position and yaw (radians, the
/// single <c>Direction</c> value the document carries).
/// </summary>
public sealed record IslandPlacementInstance(
	string? Guid,
	string? Variation,
	string ConfigPath,
	IReadOnlyList<string> Meshes,
	Float3 Position,
	float YawRadians,
	Float3 Scale,
	Quaternion Rotation,
	Vector4 Color,
	int PlacementIndex = -1,
	string? SourcePosition = null,
	string? SourceDirection = null,
	string? SourceScale = null,
	string? SourceOrientation = null,
	string? ScaleOrigin = null)
{
	/// <summary>The placement's <c>Mesh/Conditions</c> (default 0), see <see cref="AreaObjectPlacement.Conditions"/>.</summary>
	public uint Conditions { get; init; }

	/// <summary>The placement's <c>Mesh/SequenceData/CurrentSequenceID</c> (default -1).</summary>
	public int CurrentSequenceId { get; init; } = -1;
}
