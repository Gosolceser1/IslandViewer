using System.Numerics;

namespace IslandEditor.Viewer;

/// <summary>
/// Skinned poses for a shipped <c>.rdm</c> mesh and one of its animation clips.
///
/// <para><b>The convention is confirmed by an independent implementation</b> (<c>lukts30/rdm4</c>, MIT,
/// <c>rdm4lib/src/lib.rs</c> <c>add_skin</c> and <c>gltf_export.rs</c> <c>put_joint_nodes</c> /
/// <c>put_rdm_anim</c>) and by two shipped pairs measured in the viewer
/// (<c>fishing_boat_lod0</c> + <c>fishing_boat_walk_01</c>, 15 joints; <c>heavy_10_module_drill_lod0</c> +
/// <c>heavy_10_module_work01</c>, 2 joints): at the clip's first frame the palette is the identity on
/// every joint and the skinned vertices reproduce the mesh exactly (mean displacement 0.0000).</para>
///
/// <list type="number">
/// <item><b>Joint rest, model space</b> (rdm4 <c>add_skin</c>): the stored quaternion is the joint's
/// rotation <b>as-is</b> and the stored translation is <b>rotated by it and negated</b>:
/// <c>rest = T(−R(q)·t) · R(q)</c>. The older reading here (inverse the whole transform) agrees on
/// Y-only rigs and differs on X/Z, which is why the biped looked mirrored. A joint record is therefore
/// neither a plain pose nor a plain inverse bind.</item>
/// <item><b>Clip frame, local</b> (rdm4 <c>put_rdm_anim</c>): the frame is the joint's local transform,
/// with the quaternion's <b>w negated</b>: <c>frame = T(t) · R(x, y, z, −w)</c>. That is the same
/// conjugation the engine's sampler <c>0x142399210</c> applies, and the same value rdm4 writes as the
/// glTF node rotation.</item>
/// <item><b>Pose</b>: chain the frames down the joint parents (a root's parent is the object).</item>
/// <item><b>Palette</b> = <c>inverse(rest) · pose</c> per joint, applied to model-space vertices.</item>
/// </list>
///
/// <para>Nothing here is invented: every step has the rdm4 line and a shipped-pair measurement behind it.
/// A rig whose clip was authored in another root frame (the shared resident biped clip is one: its root
/// frame is identity where the mesh's root is ±90°) comes out rotated by that frame — the pose data is
/// played as authored, not corrected.</para>
/// </summary>
public static class RdmPose
{
	/// <summary>One joint's palette matrix, the transform a model-space vertex is multiplied by.</summary>
	public static Matrix4x4[] Palettes(RdmSkeleton skeleton, IReadOnlyDictionary<string, RdmAnimationJoint> tracks, float timeSeconds)
	{
		int count = skeleton.Joints.Count;
		Matrix4x4[] rest = new Matrix4x4[count];
		Matrix4x4[] pose = new Matrix4x4[count];
		bool[] placed = new bool[count];
		for (int i = 0; i < count; i++)
		{
			RdmSkeleton.Joint joint = skeleton.Joints[i];
			// rest = T(-R(q) t) * R(q)
			Vector3 rotated = Vector3.Transform(joint.Translation, joint.Rotation);
			rest[i] = Matrix4x4.CreateFromQuaternion(joint.Rotation);
			rest[i].Translation = -rotated;
		}
		// The parent chain is a tree; compute each joint once, in dependency order.
		for (int i = 0; i < count; i++)
		{
			Place(i);
		}
		Matrix4x4[] palette = new Matrix4x4[count];
		for (int i = 0; i < count; i++)
		{
			palette[i] = Matrix4x4.Multiply(Matrix4x4.Invert(rest[i], out Matrix4x4 inverseRest) ? inverseRest : Matrix4x4.Identity, pose[i]);
		}
		return palette;

		Matrix4x4 Place(int index)
		{
			if (placed[index])
			{
				return pose[index];
			}
			placed[index] = true;
			RdmSkeleton.Joint joint = skeleton.Joints[index];
			Matrix4x4 frame = Frame(tracks, joint.Name, timeSeconds);
			int parent = joint.Parent;
			pose[index] = parent >= 0 && parent < count ? Matrix4x4.Multiply(frame, Place(parent)) : frame;
			return pose[index];
		}
	}

	/// <summary>
	/// The joint's local frame at <paramref name="timeSeconds"/>: the sampled track when the clip animates
	/// it, the identity when it does not (a joint without a track keeps the parent's frame, which is what
	/// "no animation for this bone" means in every shipped clip: 59,853 tracks cover 21,450 meshes).
	/// </summary>
	public static Matrix4x4 Frame(IReadOnlyDictionary<string, RdmAnimationJoint> tracks, string bone, float timeSeconds)
	{
		if (!tracks.TryGetValue(bone, out RdmAnimationJoint? track) || track.Keys.Count == 0)
		{
			return Matrix4x4.Identity;
		}
		(Vector3 translation, Quaternion rotation) = track.Sample(timeSeconds);
		Matrix4x4 frame = Matrix4x4.CreateFromQuaternion(rotation);
		frame.Translation = translation;
		return frame;
	}
}
