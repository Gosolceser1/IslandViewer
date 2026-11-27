using System.Buffers.Binary;
using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 <c>.rdm</c> skeletons, read from the shipped bytes (2026-11-27 data probe, recorded in
/// <c>docs/anno1800/engine/ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md</c> §4). The root record's <c>+0x0C</c> block
/// (<c>RdmMesh.Layout.cs RootSkin</c>) holds one 32-byte record per skeleton whose first word points at a block of
/// 84-byte joints: <c>+0x00</c> name, <c>+0x04</c> float3 translation, <c>+0x10</c> float4 quaternion (x, y, z, w),
/// <c>+0x20</c> int32 parent (−1 = root). The engine's runtime link record carries the same translation /
/// quaternion / parent triple (<c>RD3D-ANIMATION.md</c> §2.3).
///
/// <para><b>A joint is its inverse bind pose</b> (model space → bone space), measured two ways: the resident biped's
/// chain Pelvis 0.327 → Spine 0.362 → Spine1 0.439 → Neck 0.529 → Head 0.552 → HeadNub 0.652 only becomes a figure
/// inside its mesh bounds (height 0 … 0.642) when inverted, and the airship's rotors (identity rotation, t.y = −1.58)
/// lie inside the hull bounds (y −0.877 … 5.617) only at −t. The bone's rest pose in model space is therefore
/// <c>rotation = q⁻¹, position = −(q⁻¹ · t)</c>; no parent chain is applied because each record is already absolute.</para>
///
/// <para>A joint authored mirrored (a reflection the quaternion cannot carry) inverts to the wrong side; the caller
/// rejects a rest position outside the mesh's own bounds instead of drawing it there.</para>
/// </summary>
public sealed class RdmSkeleton
{
	public readonly record struct Joint(string Name, Vector3 Translation, Quaternion Rotation, int Parent);

	public required IReadOnlyList<IReadOnlyList<Joint>> Skeletons { get; init; }

	/// <summary>The first mesh record's <c>boundsMin</c>/<c>boundsMax</c> (meta <c>+0x1C</c>/<c>+0x28</c>, RdmMesh.Layout.cs).</summary>
	public required Vector3 BoundsMin { get; init; }

	public required Vector3 BoundsMax { get; init; }

	private const int HeaderRootOffset = 0x10;
	private const int RootMeta = 0x04;
	private const int RootSkin = 0x0C;
	private const int MetaBoundsMin = 0x1C;
	private const int MetaBoundsMax = 0x28;
	private const int JointName = 0x00;
	private const int JointTranslation = 0x04;
	private const int JointRotation = 0x10;
	private const int JointParent = 0x20;
	private const int JointMinStride = 0x24;

	/// <summary>Reads every skeleton of the file, or null with the reason when the file carries none or is malformed.</summary>
	public static RdmSkeleton? Read(byte[] data, out string error)
	{
		error = "";
		try
		{
			int root = (int)U32(data, HeaderRootOffset);
			int meta = (int)U32(data, root + RootMeta);
			int skin = (int)U32(data, root + RootSkin);
			if (skin == 0)
			{
				error = "the root record's skin block (+0x0C) is empty: the mesh has no skeleton";
				return null;
			}
			(int skeletonCount, int skeletonStride) = Block(data, skin);
			List<IReadOnlyList<Joint>> skeletons = new(skeletonCount);
			for (int s = 0; s < skeletonCount; s++)
			{
				int joints = (int)U32(data, skin + (s * skeletonStride));
				(int jointCount, int jointStride) = joints == 0 ? (0, 0) : Block(data, joints);
				if (jointCount > 0 && jointStride < JointMinStride)
				{
					error = $"skeleton {s}: joint stride {jointStride} is shorter than the {JointMinStride} bytes the record needs";
					return null;
				}
				List<Joint> list = new(jointCount);
				for (int j = 0; j < jointCount; j++)
				{
					int record = joints + (j * jointStride);
					list.Add(new Joint(
						Text(data, (int)U32(data, record + JointName)),
						new Vector3(F32(data, record + JointTranslation), F32(data, record + JointTranslation + 4), F32(data, record + JointTranslation + 8)),
						new Quaternion(F32(data, record + JointRotation), F32(data, record + JointRotation + 4), F32(data, record + JointRotation + 8), F32(data, record + JointRotation + 12)),
						BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(record + JointParent))));
				}
				skeletons.Add(list);
			}
			return new RdmSkeleton
			{
				Skeletons = skeletons,
				BoundsMin = new Vector3(F32(data, meta + MetaBoundsMin), F32(data, meta + MetaBoundsMin + 4), F32(data, meta + MetaBoundsMin + 8)),
				BoundsMax = new Vector3(F32(data, meta + MetaBoundsMax), F32(data, meta + MetaBoundsMax + 4), F32(data, meta + MetaBoundsMax + 8)),
			};
		}
		catch (ArgumentOutOfRangeException ex)
		{
			error = $"a skin/joint pointer runs past the {data.Length}-byte file ({ex.Message})";
			return null;
		}
	}

	/// <summary>
	/// The bone's rest pose in the mesh's model space (the inverse of its stored inverse bind pose), or null with the
	/// reason: no such skeleton/bone, or a rest position outside the mesh bounds (a mirrored joint).
	/// </summary>
	public (Vector3 Position, Quaternion Rotation)? RestPose(int skeleton, int bone, out string error)
	{
		error = "";
		if (skeleton < 0 || skeleton >= Skeletons.Count || bone < 0 || bone >= Skeletons[skeleton].Count)
		{
			error = $"skeleton {skeleton} bone {bone} is not in the mesh ({Skeletons.Count} skeleton(s){(skeleton >= 0 && skeleton < Skeletons.Count ? $", {Skeletons[skeleton].Count} joint(s)" : "")})";
			return null;
		}
		Joint joint = Skeletons[skeleton][bone];
		Quaternion rotation = Quaternion.Conjugate(Quaternion.Normalize(joint.Rotation));
		Vector3 position = -Vector3.Transform(joint.Translation, rotation);
		if (position.X < BoundsMin.X || position.Y < BoundsMin.Y || position.Z < BoundsMin.Z
			|| position.X > BoundsMax.X || position.Y > BoundsMax.Y || position.Z > BoundsMax.Z)
		{
			error = $"joint '{joint.Name}' rest position ({position.X:0.###}, {position.Y:0.###}, {position.Z:0.###}) is outside the mesh bounds ({BoundsMin.X:0.###}, {BoundsMin.Y:0.###}, {BoundsMin.Z:0.###})..({BoundsMax.X:0.###}, {BoundsMax.Y:0.###}, {BoundsMax.Z:0.###}); a mirrored joint's reflection is not in its quaternion";
			return null;
		}
		return (position, rotation);
	}

	private static uint U32(byte[] data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset, 4));

	private static float F32(byte[] data, int offset) => BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(offset, 4));

	private static (int Count, int Stride) Block(byte[] data, int payload) => ((int)U32(data, payload - 8), (int)U32(data, payload - 4));

	private static string Text(byte[] data, int payload)
	{
		if (payload < 8)
		{
			return "";
		}
		(int count, _) = Block(data, payload);
		return System.Text.Encoding.ASCII.GetString(data, payload, Math.Max(0, Math.Min(count, data.Length - payload)));
	}
}
