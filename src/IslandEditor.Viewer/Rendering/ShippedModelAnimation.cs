using System.Numerics;
using IslandEditor.Core.Logging;
using IslandEditor.Sequence;
using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// One placed MODEL part's skeletal clip, resolved from the config that authored it and ready to sample:
/// the mesh's skeleton (<see cref="RdmSkeleton"/>), the clip's tracks and its duration.
///
/// <para><b>Which clips are played.</b> A model's config may name several clips; the engine picks one at
/// run time from gameplay state (the SEQUENCE track system), which a placed object does not run. The
/// viewer therefore plays the <b>first clip that passes the bind check</b> and prints the choice. The
/// check is the pose rule from <see cref="RdmPose"/>: a shipped clip's first frame is authored at the
/// mesh's bind, so a correct pairing gives an identity palette there. A pairing that does not — the
/// shared resident biped clip, whose root frame is identity where the mesh's is ±90° — is
/// <b>not played</b> and reported: playing it would turn the character, which is not the shipped look.</para>
///
/// <para><b>Which clip, not which pose.</b> Looping is the engine's: the clip's own duration wraps the
/// sample time. The loop count and scale the config carries are not applied (no consumer was traced), and
/// that is printed per model.</para>
/// </summary>
internal sealed class ShippedModelAnimation
{
	/// <summary>
	/// How far a joint's palette may displace the bone from its bind, as a multiple of the mesh's bounding
	/// box diagonal. <b>Viewer rendering rule</b>: a shipped clip's first frame is a pose, not the bind —
	/// a resident's idle legitimately differs from the T-pose by ~100° — so the angle cannot be the test.
	/// What a wrong convention does is fling the bones outside the mesh (measured: `inv(bind)·pose`
	/// stretches the resident to 1.5 × 0.7 × 1.6 m against its 0.64 × 0.635 × 0.115 m bounds, while the
	/// shipped order `pose·inv(bind)` keeps it at 0.14 × 0.63 × 0.23 m). The diagonal is read from the
	/// mesh's own stored bounds, never typed in.
	/// </summary>
	private const double BindSpread = 1.0;

	public required RdmSkeleton Skeleton { get; init; }

	public required IReadOnlyDictionary<string, RdmAnimationJoint> Tracks { get; init; }

	public required float Duration { get; init; }

	public required string ClipPath { get; init; }

	/// <summary>Model-space palettes at <paramref name="timeSeconds"/>, wrapped by the clip's own duration.</summary>
	public Matrix4x4[] Palettes(float timeSeconds)
	{
		float time = Duration > 0f ? timeSeconds % Duration : 0f;
		return RdmPose.Palettes(Skeleton, Tracks, time);
	}

	/// <summary>
	/// The model's first playable clip, or null with the reason when the config names none, none resolves,
	/// the mesh has no skeleton, or the pairing fails the bind check.
	/// </summary>
	public static ShippedModelAnimation? Resolve(IGameDataSource source, PropModel model, out string reason)
	{
		reason = "";
		if (!source.TryFind(model.DescriptorPath, out _))
		{
			reason = "the descriptor is not in the data source";
			return null;
		}
		ObjectConfig? config = ObjectConfig.Read(source.Read(model.DescriptorPath), model.DescriptorPath, out string configError);
		if (config == null)
		{
			reason = $"the descriptor does not parse: {configError}";
			return null;
		}
		string mesh = model.DeclaredPath.Replace('\\', '/');
		ObjectModel? part = config.Models.FirstOrDefault(candidate =>
			string.Equals(candidate.FileName.Replace('\\', '/'), mesh, StringComparison.OrdinalIgnoreCase));
		if (part == null)
		{
			reason = $"the descriptor names no MODEL with FileName {mesh}";
			return null;
		}
		if (part.Animations.Count == 0)
		{
			reason = "the MODEL carries no <Animations>";
			return null;
		}
		if (!source.TryFind(mesh, out _))
		{
			reason = $"the mesh {mesh} is not in the data source";
			return null;
		}
		RdmSkeleton? skeleton = RdmSkeleton.Read(source.Read(mesh), out string skeletonError);
		if (skeleton == null)
		{
			reason = $"the mesh has no usable skeleton: {skeletonError}";
			return null;
		}
		string skipped = "";
		foreach (ObjectAnimation animation in part.Animations)
		{
			if (!source.TryFind(animation.FileName, out _))
			{
				skipped += skipped.Length == 0 ? $"{animation.FileName} is not shipped" : $"; {animation.FileName} is not shipped";
				continue;
			}
			RdmAnimation? clip = RdmAnimation.Read(source.Read(animation.FileName), animation.FileName, out string clipError);
			if (clip == null)
			{
				skipped += (skipped.Length == 0 ? "" : "; ") + $"{animation.FileName}: {clipError}";
				continue;
			}
			if (clip.Objects.Count == 0 || clip.Objects[0].Joints.Count == 0)
			{
				skipped += (skipped.Length == 0 ? "" : "; ") + $"{animation.FileName} has no tracks";
				continue;
			}
			// A shipped clip can name the same joint twice (observed: `bucketR_LOD2` in the campaign's
			// resident clips). ToDictionary threw on the duplicate, which aborted the whole DX12 init on
			// those islands; the first track of a name is kept and the repeat is reported, because the
			// engine's mapping for a duplicated name is not decoded.
			Dictionary<string, RdmAnimationJoint> tracks = new(StringComparer.Ordinal);
			List<string> duplicated = [];
			foreach (RdmAnimationJoint track in clip.Objects[0].Joints)
			{
				if (!tracks.TryAdd(track.Name, track))
				{
					duplicated.Add(track.Name);
				}
			}
			if (duplicated.Count > 0)
			{
				Log.Omission(
					"RO-RDM-ANIM-DUPLICATE-JOINT",
					"animation.duplicate:" + animation.FileName,
					$"animation {animation.FileName}: {duplicated.Count} joint name(s) occur more than once ({string.Join(", ", duplicated.Distinct(StringComparer.Ordinal).Take(4))}); the first track of each name drives it and the repeat is dropped - the engine's mapping for a duplicated joint name is not decoded");
			}
			// The palette's first frame must keep every bone inside the mesh's own bounds. The pose angle is
			// printed beside it (an idle is ~100° from the T-pose bind), never used as the test.
			double spread = MaxPaletteTranslation(skeleton, tracks);
			double diagonal = (model.Mesh.BoundsMax - model.Mesh.BoundsMin).Length();
			double angle = MaxPaletteAngle(skeleton, tracks);
			if (spread > diagonal * BindSpread)
			{
				skipped += (skipped.Length == 0 ? "" : "; ") + $"{animation.FileName} first frame displaces a joint {spread:0.00} m (mesh diagonal {diagonal:0.00} m, {angle:0.#}° from the bind), which is not a pose of this mesh";
				continue;
			}
			return new ShippedModelAnimation
			{
				Skeleton = skeleton,
				Tracks = tracks,
				Duration = clip.Duration,
				ClipPath = animation.FileName,
			};
		}
		reason = skipped.Length > 0 ? skipped : "no clip resolved";
		return null;
	}

	/// <summary>The largest palette translation at the clip's first frame, in metres.</summary>
	private static double MaxPaletteTranslation(RdmSkeleton skeleton, IReadOnlyDictionary<string, RdmAnimationJoint> tracks)
	{
		Matrix4x4[] palette = RdmPose.Palettes(skeleton, tracks, 0f);
		double max = 0;
		foreach (Matrix4x4 matrix in palette)
		{
			max = Math.Max(max, matrix.Translation.Length());
		}
		return max;
	}

	/// <summary>The largest palette rotation angle at the clip's first frame, for the report only.</summary>
	private static double MaxPaletteAngle(RdmSkeleton skeleton, IReadOnlyDictionary<string, RdmAnimationJoint> tracks)
	{
		Matrix4x4[] palette = RdmPose.Palettes(skeleton, tracks, 0f);
		double max = 0;
		foreach (Matrix4x4 matrix in palette)
		{
			float trace = matrix.M11 + matrix.M22 + matrix.M33;
			double angle = Math.Acos(Math.Clamp((trace - 1f) * 0.5f, -1.0, 1.0)) * 180.0 / Math.PI;
			max = Math.Max(max, angle);
		}
		return max;
	}
}
