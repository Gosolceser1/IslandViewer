using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace IslandEditor.Viewer;

/// <summary>
/// A shipped <c>.rdm</c> skeletal-animation clip (the files a <c>.cfg</c> lists under
/// <c>&lt;Animations&gt;</c>). The format is not in <see cref="RdmMesh"/>: a clip has no vertex or index
/// block, and its root record points at <c>metaAnim</c> instead of <c>meta</c>.
///
/// <para>
/// Evidence, two independent methods (2026-11-28): the shipped bytes and the engine's own reader.
/// <c>0x144287560</c> <c>ParseRdm</c> reads root <c>+0x10</c> with cap <c>0x40</c> and handler
/// <c>0x144283150</c>, which stores record word <c>+0x08</c> at object <c>+0x38</c> and word <c>+0x0C</c>
/// at <c>+0x3C</c>, then reads the track block through <c>0x1442837a0</c> (cap <c>0x18</c>) and the key
/// block through <c>0x145f2e900</c> (cap <c>0x20</c>). The sampler <c>0x142398f80</c> reads
/// <c>(float)*(int*)(trackParent+0x38)</c> as the wrap period and passes <c>time * 0.001</c> to
/// <c>0x142399210</c>, so that word is the clip duration in <b>milliseconds</b>.
/// </para>
/// <para>
/// Measured on five shipped clips: <c>fishing_boat_walk_01.rdm</c> (2,380 B) 15 tracks, duration
/// 12,000, 15 fps, last key 12.0 s; <c>heavy_10_module_work01.rdm</c> 2 tracks, 10,000, 15 fps, last key
/// 10.0 s; <c>railway_01_walk01.rdm</c> 8 tracks, 1,000; <c>airships_walk01.rdm</c> 5 tracks, 3,333;
/// <c>stand_normal_01.rdm</c> (resident biped) <b>32 tracks</b> with the same 15. The track count comes
/// from the track block, never from word <c>+0x0C</c>. Keys are sparse: their times are multiples of
/// 1/15 s, so <c>+0x0C</c> is the authoring frame rate, not a count.
/// </para>
/// </summary>
public sealed class RdmAnimation
{
	private const int PreambleBytes = 0x20;

	private const int RootMinStride = 0x14;

	private const int RootMetaAnim = 0x10;

	private const int MetaRecordMinStride = 0x10;

	/// <summary>Model-name block pointer (<c>FUN_144283150</c> first <c>string</c> read).</summary>
	private const int MetaModelName = 0x00;

	/// <summary>Track-block pointer (<c>FUN_144283150</c> vector at <c>+0x20</c>).</summary>
	private const int MetaTracks = 0x04;

	/// <summary>Clip duration in milliseconds, stored at runtime <c>+0x38</c> and used as the wrap period by <c>0x142398f80</c>.</summary>
	private const int MetaDurationMilliseconds = 0x08;

	/// <summary>Authoring frame rate (15 on every measured clip), stored at runtime <c>+0x3C</c>.</summary>
	private const int MetaFramesPerSecond = 0x0C;

	/// <summary>Track record: name block and key block (<c>FUN_1442837a0</c>).</summary>
	private const int TrackMinStride = 0x08;

	private const int TrackName = 0x00;

	private const int TrackKeys = 0x04;

	/// <summary>Key record: <c>quaternion.xyzw</c>, <c>translation.xyz</c>, <c>time</c> (sampler <c>0x142399210</c>).</summary>
	private const int KeyStride = 0x20;

	private const byte LittleEndianVersion = 1;

	/// <summary>Every <c>metaAnim</c> record, in the clip's own order (one per animated sub-object).</summary>
	public required IReadOnlyList<RdmAnimationObject> Objects { get; init; }

	/// <summary>The first object's model name; empty when the clip carries no record.</summary>
	public string ModelName => Objects.Count > 0 ? Objects[0].ModelName : "";

	/// <summary>The first object's tracks. Use <see cref="Objects"/> for a clip that animates several sub-objects.</summary>
	public IReadOnlyList<RdmAnimationJoint> Joints => Objects.Count > 0 ? Objects[0].Joints : [];

	/// <summary>The first object's shipped duration in seconds.</summary>
	public float Duration => Objects.Count > 0 ? Objects[0].Duration : 0f;

	/// <summary>The first object's authoring frame rate.</summary>
	public int FramesPerSecond => Objects.Count > 0 ? Objects[0].FramesPerSecond : 0;

	/// <summary>
	/// Reads every <c>metaAnim</c> record of a clip. Returns null with <paramref name="error"/> for every
	/// malformed block; a clip that would be played at a made-up pose is never returned.
	/// </summary>
	public static RdmAnimation? Read(byte[] data, string path, out string error)
	{
		error = "";
		if (data.Length < PreambleBytes)
		{
			error = $"{path}: shorter than the RDM preamble ({data.Length} B)";
			return null;
		}
		if (data[0] != (byte)'R' || data[1] != (byte)'D' || data[2] != (byte)'M')
		{
			error = $"{path}: missing RDM signature";
			return null;
		}
		if (data[3] != LittleEndianVersion)
		{
			error = $"{path}: RDM version {data[3]}; only little-endian version 1 is implemented";
			return null;
		}
		if (U32(data, 0x04) != 0x14 || U32(data, 0x08) != 0 || U32(data, 0x0C) != 4)
		{
			error = $"{path}: header is not the RDM 0x14/0/4 shape";
			return null;
		}
		int root = (int)U32(data, 0x10);
		int rootCount = (int)U32(data, 0x14);
		int rootStride = (int)U32(data, 0x18);
		if (rootCount != 1 || rootStride < RootMinStride || !Fits(data, root, rootStride))
		{
			error = $"{path}: root {rootCount}×{rootStride} does not fit";
			return null;
		}
		int meta = (int)U32(data, root + RootMetaAnim);
		if (meta == 0)
		{
			error = $"{path}: no metaAnim payload; this is a mesh clip, not an animation clip";
			return null;
		}
		(int records, int recordStride) = Block(data, meta);
		if (records <= 0 || recordStride < MetaRecordMinStride || !Fits(data, meta, records * recordStride))
		{
			error = $"{path}: metaAnim block is {records}×{recordStride}";
			return null;
		}
		List<RdmAnimationObject> objects = new(records);
		for (int r = 0; r < records; r++)
		{
			int record = meta + (r * recordStride);
			string modelName = ReadString(data, (int)U32(data, record + MetaModelName), path, out error);
			if (error.Length != 0)
			{
				return null;
			}
			int durationMilliseconds = (int)U32(data, record + MetaDurationMilliseconds);
			int framesPerSecond = (int)U32(data, record + MetaFramesPerSecond);
			int tracks = (int)U32(data, record + MetaTracks);
			(int trackCount, int trackStride) = Block(data, tracks);
			if (trackCount <= 0 || trackStride < TrackMinStride || !Fits(data, tracks, trackCount * trackStride))
			{
				error = $"{path}: object '{modelName}' track block is {trackCount}×{trackStride}";
				return null;
			}
			List<RdmAnimationJoint> joints = new(trackCount);
			for (int i = 0; i < trackCount; i++)
			{
				int track = tracks + (i * trackStride);
				string name = ReadString(data, (int)U32(data, track + TrackName), path, out error);
				if (error.Length != 0)
				{
					return null;
				}
				int keys = (int)U32(data, track + TrackKeys);
				(int keyCount, int keyStride) = Block(data, keys);
				if (keyCount <= 0 || keyStride < KeyStride || !Fits(data, keys, keyCount * keyStride))
				{
					error = $"{path}: track '{name}' key block is {keyCount}×{keyStride}, expected 32-byte keys";
					return null;
				}
				List<RdmAnimationKey> keysOfJoint = new(keyCount);
				float previous = float.NegativeInfinity;
				for (int k = 0; k < keyCount; k++)
				{
					int at = keys + (k * keyStride);
					Quaternion rotation = new(F32(data, at), F32(data, at + 4), F32(data, at + 8), F32(data, at + 12));
					Vector3 translation = new(F32(data, at + 16), F32(data, at + 20), F32(data, at + 24));
					float time = F32(data, at + 28);
					if (!float.IsFinite(rotation.X) || !float.IsFinite(rotation.Y) || !float.IsFinite(rotation.Z) || !float.IsFinite(rotation.W)
						|| !float.IsFinite(translation.X) || !float.IsFinite(translation.Y) || !float.IsFinite(translation.Z) || !float.IsFinite(time))
					{
						error = $"{path}: track '{name}' key {k} is not finite";
						return null;
					}
					// 0x142399210 binary-searches the key times, so an unsorted block would sample the wrong pose.
					if (time < previous)
					{
						error = $"{path}: track '{name}' key {k} time {time} is before key {k - 1} ({previous}); the sampler binary-searches";
						return null;
					}
					previous = time;
					keysOfJoint.Add(new RdmAnimationKey(rotation, translation, time));
				}
				joints.Add(new RdmAnimationJoint(name, keysOfJoint));
			}
			objects.Add(new RdmAnimationObject(modelName, durationMilliseconds, framesPerSecond, joints));
		}
		return new RdmAnimation { Objects = objects };
	}

	private static string ReadString(byte[] data, int payload, string path, out string error)
	{
		error = "";
		if (payload < 8)
		{
			// A null name pointer is legal: the engine's readers (0x144283150 for the model name,
			// 0x1442837a0 for a track) skip a pointer below 9 and leave the string empty, and
			// data/graphics/buildings/production/workshop_01/anim/workshop_01_work_01.rdm ships a null
			// model name with named tracks.
			return "";
		}
		(int count, int stride) = Block(data, payload);
		// The model-name field may point at a one-record block whose first word is the character block.
		if (count == 1 && stride != 1 && Fits(data, payload, 4))
		{
			payload = (int)U32(data, payload);
			(count, stride) = Block(data, payload);
		}
		if (count <= 0 || stride != 1 || !Fits(data, payload, count))
		{
			error = $"{path}: string block at 0x{payload:X} is {count}×{stride}";
			return "";
		}
		return Encoding.UTF8.GetString(data, payload, count).TrimEnd('\0');
	}

	private static (int Count, int Stride) Block(byte[] data, int payload)
	{
		if (payload < 8 || payload > data.Length - 8)
		{
			return (0, 0);
		}
		return ((int)U32(data, payload - 8), (int)U32(data, payload - 4));
	}

	private static bool Fits(byte[] data, int offset, int length) => offset >= 0 && length >= 0 && offset <= data.Length - length;

	private static uint U32(byte[] data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(offset, 4));

	private static float F32(byte[] data, int offset) => BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset, 4)));
}

/// <summary>
/// One <c>metaAnim</c> record: the sub-object it animates, the shipped duration and frame rate, and its
/// bone tracks. <see cref="Duration"/> is the shipped field (<c>+0x08</c> ms), not the last key time.
/// </summary>
public sealed record RdmAnimationObject(string ModelName, int DurationMilliseconds, int FramesPerSecond, IReadOnlyList<RdmAnimationJoint> Joints)
{
	/// <summary>The shipped duration in seconds (<c>+0x08</c> ÷ 1000, the sampler's unit).</summary>
	public float Duration => DurationMilliseconds / 1000f;

	/// <summary>The largest key time; a diagnostic, not the duration.</summary>
	public float LastKeyTime => Joints.Count == 0 ? 0f : Joints.Max(track => track.Keys[^1].Time);

	/// <summary>Every key, for a population check that the shipped duration covers the keys.</summary>
	public int KeyCount => Joints.Sum(track => track.Keys.Count);
}

/// <summary>One joint's keyed local rotation/translation track.</summary>
public sealed record RdmAnimationJoint(string Name, IReadOnlyList<RdmAnimationKey> Keys)
{
	/// <summary>
	/// The joint's frame at <paramref name="time"/>, sampled exactly as the engine's sampler does
	/// (<c>0x142399210</c>: binary search on the key time, linear translation, component-wise quaternion
	/// interpolation with the hemisphere fix, then normalize) and with the quaternion's <b>w negated</b> —
	/// the conjugation the engine applies and the value <c>rdm4</c> writes as the glTF node rotation.
	/// </summary>
	public (Vector3 Translation, Quaternion Rotation) Sample(float time)
	{
		int last = Keys.Count - 1;
		int lo = 0;
		int hi = last;
		while (lo < hi)
		{
			int mid = (lo + hi + 1) / 2;
			if (Keys[mid].Time <= time)
			{
				lo = mid;
			}
			else
			{
				hi = mid - 1;
			}
		}
		int next = lo;
		int previous = lo > 0 ? lo - 1 : lo;
		float t0 = Keys[previous].Time;
		float t1 = Keys[next].Time;
		float f = t1 == t0 ? 1f : Math.Clamp((time - t0) / (t1 - t0), 0f, 1f);
		Vector3 translation = Vector3.Lerp(Keys[previous].Translation, Keys[next].Translation, f);
		Quaternion a = Conjugate(Keys[previous].Rotation);
		Quaternion b = Conjugate(Keys[next].Rotation);
		if (Quaternion.Dot(a, b) < 0f)
		{
			b = Quaternion.Negate(b);
		}
		// Component-wise (nlerp), not slerp: 0x142399210 calls 0x141420b10, which lerps and the caller then
		// normalizes. The difference only matters for large angles between two keys.
		Quaternion mixed = new(
			a.X + ((b.X - a.X) * f),
			a.Y + ((b.Y - a.Y) * f),
			a.Z + ((b.Z - a.Z) * f),
			a.W + ((b.W - a.W) * f));
		float length = mixed.Length();
		return (translation, length > 0f ? Quaternion.Normalize(mixed) : Quaternion.Identity);
	}

	/// <summary>The stored frame's quaternion with w negated: <c>(x, y, z, −w)</c>.</summary>
	private static Quaternion Conjugate(Quaternion q) => new(q.X, q.Y, q.Z, -q.W);
}

/// <summary>One sampled local pose. <see cref="Time"/> is in seconds.</summary>
public readonly record struct RdmAnimationKey(Quaternion Rotation, Vector3 Translation, float Time);
