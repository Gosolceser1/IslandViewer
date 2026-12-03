using System.Numerics;

namespace IslandEditor.Rendering.Passes;

/// <summary>
/// The engine's per-instance prop cull after the frustum test: the type- and category-scaled distance cull
/// (<c>0x141d82d40</c>, <c>0x141da6f80</c>) and the screen-size cull (renderer.c 85370-85378). Pure arithmetic over
/// the tier's shipped ObjectViewDistance / PropFadeDistanceMultiplier / MinimumObjectSizeInPixels
/// (CEngineSettings +0x98 / +0xbc / +0xb8, parsed by FUN_141c72190; docs/anno1800/ANNO1800-11-VEGETATION.md §3.1).
/// </summary>
internal readonly struct PropCuller
{
	/// <summary>Prop type 7 "Decal Detail": its squared distance is scaled by DAT_14550de54 = 240 (renderer.c 270426).</summary>
	public static readonly int DecalDetailType = (int)(IslandEditor.Core.Games.EngineConstant.Immediate(0x141d82dff, "837B18", 1, "PropDecalDetailType") ?? -1); // cmp dword [rbx+0x18], imm8 (sub_141d82d40)

	/// <summary>The decal-detail distance scale, DAT_14550de54 (renderer.c 270426).</summary>
	public static readonly float DecalDetailDistanceScale = IslandEditor.Core.Games.EngineConstant.Float(0x14550de54, "DecalDetailDistanceScale");

	/// <summary>
	/// The UTF-16 category names at <c>0x1451f17c0</c>, tried in this order. <c>0x141f06470</c> stores the index of
	/// the first one found in the prop's path at record <c>+0x1c</c>. The island's prop installer <c>0x141eff420</c> passes
	/// each PropGrid <c>FileName</c> (<c>141eff732</c>), and <c>0x141e91ed0</c> folds its case (<c>141e91f9e</c>) first.
	/// </summary>
	private static readonly string[] CategoryNames = ReadCategoryNames();

	/// <summary>
	/// The category table read from Anno1800.exe: <see cref="NoCategory"/> 8-byte pointers at <c>0x1451f17c0</c>, each to a
	/// UTF-16 name (grass, bushes, trees, rocks, quay, water in this build). Empty when the exe is not served (every prop is
	/// then uncategorised, reported once as NF-ENGINE-CONSTANT).
	/// </summary>
	private static string[] ReadCategoryNames()
	{
		// The table's length is the "no category" index the classifier stores when nothing matches:
		// 141f064ac mov dword [rbp+0x1c], imm32.
		if (IslandEditor.Core.Games.EngineConstant.Immediate(0x141f064ac, "C7451C", 4, "PropNoCategory") is not long count)
		{
			return [];
		}
		List<string> names = [];
		for (int i = 0; i < count; i++)
		{
			byte[]? pointer = IslandEditor.Core.Games.GameExecutable.Anno1800?.Read(0x1451f17c0 + (ulong)(8 * i), 8, out _);
			string? name = pointer is { Length: 8 } ? IslandEditor.Core.Games.EngineConstant.WideString(BitConverter.ToUInt64(pointer, 0), $"PropCategoryName{i}") : null;
			if (name == null)
			{
				IslandEditor.Core.Logging.Log.NotFound("NF-ENGINE-CONSTANT", "PropCategoryNames", $"prop category name {i} of the table at 0x1451f17c0 could not be read; props are left uncategorised");
				return [];
			}
			names.Add(name);
		}
		return [.. names];
	}

	/// <summary><c>141f064ac mov dword ptr [rbp+0x1c],6</c>: a prop whose path names no category.</summary>
	public static readonly int NoCategory = CategoryNames.Length;

	/// <summary>A <c>.cfg</c> MODEL: it has no <c>.prp</c> record and no scaling for it was established, so its distance stays raw.</summary>
	public const int NotAProp = -1;

	// sub_141d82d40 (0x141d82e15..0x141d82e2b): lea eax, [rdx-imm8]; cmp eax, imm8; jbe -> trees..rocks keep the raw distance;
	// cmp edx, imm8 -> quay gets the FLT_MAX screen-size limit ([0x14550e03c]). Each immediate is read from the instruction.
	private static readonly int TreesCategory = -(int)(sbyte)(IslandEditor.Core.Games.EngineConstant.Immediate(0x141d82e18, "8D42", 1, "PropRawDistanceFirstCategory") ?? 0);
	private static readonly int RocksCategory = TreesCategory + (int)(IslandEditor.Core.Games.EngineConstant.Immediate(0x141d82e1b, "83F8", 1, "PropRawDistanceCategorySpan") ?? -1);
	private static readonly int QuayCategory = (int)(IslandEditor.Core.Games.EngineConstant.Immediate(0x141d82e28, "83FA", 1, "PropQuayCategory") ?? -1);

	public static int CategoryOf(string path)
	{
		string folded = path.ToLowerInvariant();
		for (int i = 0; i < CategoryNames.Length; i++)
		{
			if (folded.Contains(CategoryNames[i], StringComparison.Ordinal))
			{
				return i;
			}
		}
		return NoCategory;
	}

	public enum Verdict
	{
		Draw,
		CulledByDistance,
		CulledByScreenSize,
	}

	private readonly float _objectViewDistanceSquared;
	private readonly float _propFadeMultiplier;
	private readonly float _minimumObjectSizeInPixels;
	private readonly float _tanHalfFov;
	private readonly float _referenceHalfHeight;
	private readonly bool _distanceCullsEnabled;

	/// <summary>
	/// The engine's fixed reference half-height, <c>DAT_14550ded8</c> = 540.0 (bytes
	/// <c>00 00 07 44</c>, renderer.c 85376-85378, docs/anno1800/ANNO1800-17-GRAPHICS-SETTINGS.md §6.3/C9).
	/// It is half of 1080 and does NOT scale with the back buffer; using viewportHeight/2 made the
	/// screen-size cull resolution-dependent (at 720p it culled at 0.67x the engine's pixel size).
	/// </summary>
	private static readonly float ShippedReferenceHalfHeight = IslandEditor.Core.Games.EngineConstant.Float(0x14550ded8, "PropReferenceHalfHeight");

	/// <param name="distanceCullsEnabled">
	/// False for a headless screenshot: the whole-island fit distance can lie beyond ObjectViewDistance,
	/// and applying the engine's distance fade there culled every prop, so a screenshot keeps only the
	/// frustum cull (viewer rule).
	/// </param>
	public PropCuller(float objectViewDistance, float propFadeMultiplier, float minimumObjectSizeInPixels,
		float verticalFov, bool distanceCullsEnabled)
	{
		_objectViewDistanceSquared = objectViewDistance * objectViewDistance;
		_propFadeMultiplier = propFadeMultiplier;
		_minimumObjectSizeInPixels = minimumObjectSizeInPixels;
		// The engine uses its own camera's tan(fov/2) (DAT_14550d68c) and the fixed 540.0 half-height;
		// this projection's tan is used for the former, the shipped constant for the latter.
		_tanHalfFov = MathF.Tan(verticalFov * 0.5f);
		_referenceHalfHeight = ShippedReferenceHalfHeight;
		_distanceCullsEnabled = distanceCullsEnabled;
	}

	/// <summary>
	/// Decides one instance. <paramref name="worldExtent"/> is the mesh's largest bounding-box axis,
	/// <paramref name="instanceScale"/> the instance's largest absolute scale component.
	/// </summary>
	/// <param name="alwaysVisible">
	/// The prop's <c>AlwaysVisible</c>: both callers of <c>0x141e50380</c> pass <c>bAllowCull = !(flags &amp; 1)</c>
	/// (<c>0x141da7020</c>, <c>0x141d82e3f</c>), which turns a "not drawn" level into the last LOD and skips the size test.
	/// </param>
	/// <param name="category"><see cref="CategoryOf"/> for a <c>.prp</c>, <see cref="NotAProp"/> otherwise.</param>
	public Verdict Classify(Vector3 position, Vector3 camera, int propType, float worldExtent, float instanceScale, bool alwaysVisible = false, int category = NotAProp)
	{
		if (!_distanceCullsEnabled || alwaysVisible)
		{
			return Verdict.Draw;
		}
		float distanceSquared = DistanceSquared(position, camera);
		// The comparison is `scaled > ObjectViewDistance^2` (renderer.c 270434 -> 0x141e50380).
		if (ScaledDistanceSquared(distanceSquared, propType, category) > _objectViewDistanceSquared)
		{
			return Verdict.CulledByDistance;
		}
		// 141d82e2d: a "quay" prop passes FLT_MAX (0x14550e03c) as its pixel size, so the size test never culls it.
		if (category != QuayCategory && _minimumObjectSizeInPixels > 0f && distanceSquared > 0f
			&& ProjectedPixels(worldExtent * instanceScale, distanceSquared) < _minimumObjectSizeInPixels)
		{
			return Verdict.CulledByScreenSize;
		}
		return Verdict.Draw;
	}

	/// <summary>
	/// The mesh level of an instance <see cref="Classify"/> kept: <see cref="PropLod.Select"/> over the type-scaled
	/// distance the same test uses. Culling is not allowed for an always-visible prop, nor in a screenshot.
	/// </summary>
	public int SelectLevel(Vector3 position, Vector3 camera, int propType, bool alwaysVisible, ReadOnlySpan<float> squaredLodDistances, int category = NotAProp)
	{
		return squaredLodDistances.IsEmpty
			? 0
			: PropLod.Select(squaredLodDistances, ScaledDistanceSquared(DistanceSquared(position, camera), propType, category), _distanceCullsEnabled && !alwaysVisible);
	}

	/// <summary>Summed in x, y, z order, as the original inline code did, so results are bit-identical.</summary>
	private static float DistanceSquared(Vector3 a, Vector3 b)
	{
		float dx = a.X - b.X;
		float dy = a.Y - b.Y;
		float dz = a.Z - b.Z;
		return (dx * dx) + (dy * dy) + (dz * dz);
	}

	/// <summary>
	/// <c>141d82dff..141d82e37</c> and <c>141da6ff6..141da701b</c>: Decal Detail by 240; a prop in the trees or rocks
	/// category stays raw; every other prop by PropFadeDistanceMultiplier (settings+0xbc).
	/// </summary>
	private float ScaledDistanceSquared(float distanceSquared, int propType, int category)
	{
		if (propType == DecalDetailType)
		{
			return distanceSquared * DecalDetailDistanceScale;
		}
		// the engine's unsigned range test: (uint)(category - first) <= span keeps the raw distance (0x141d82e18..0x141d82e1e)
		return category == NotAProp || (uint)(category - TreesCategory) <= (uint)(RocksCategory - TreesCategory) ? distanceSquared : distanceSquared * _propFadeMultiplier;
	}

	/// <summary>`extent * scale / (distance * tan(fov/2)) * 540.0` (renderer.c 85370-85378).</summary>
	private float ProjectedPixels(float worldSize, float distanceSquared) =>
		worldSize / (MathF.Sqrt(distanceSquared) * _tanHalfFov) * _referenceHalfHeight;
}
