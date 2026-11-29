using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

public sealed class RdmAnimationTests
{
	[Fact]
	public void ReadsTheClipHeaderJointAndKeyBlocks()
	{
		byte[] clip = BuildClip();
		RdmAnimation? animation = RdmAnimation.Read(clip, "data/test/anim/walk.rdm", out string error);
		Assert.Empty(error);
		Assert.NotNull(animation);
		Assert.Equal("Root0", animation.ModelName);
		RdmAnimationJoint joint = Assert.Single(animation.Joints);
		Assert.Equal("SKN_0", joint.Name);
		Assert.Equal(2, joint.Keys.Count);
		Assert.Equal(0f, joint.Keys[0].Time);
		Assert.Equal(12f, joint.Keys[1].Time);
		// The duration is the shipped +0x08 word (ms) that 0x142398f80 uses as the wrap period.
		Assert.Equal(12f, animation.Duration);
		Assert.Equal(15, animation.FramesPerSecond);
		Assert.Equal(12f, animation.Objects[0].LastKeyTime);
		Assert.Equal(new Vector3(1, 2, 3), joint.Keys[0].Translation);
		Assert.Equal(Quaternion.Identity, joint.Keys[0].Rotation);
		Assert.Equal(new Vector3(4, 5, 6), joint.Keys[1].Translation);
		Assert.Equal(new Quaternion(0.1f, 0.2f, 0.3f, 0.9f), joint.Keys[1].Rotation);
	}

	[Fact]
	public void ReadsEveryTrackWhateverTheFrameRate()
	{
		// Regression: +0x0C is the authoring frame rate (15 on every measured clip), not a track count.
		// The resident biped's stand clip ships 32 tracks with 15 at +0x0C; a reader that trusts +0x0C
		// rejects it.
		byte[] clip = BuildClip(trackCount: 32, framesPerSecond: 15);
		RdmAnimation? animation = RdmAnimation.Read(clip, "data/test/anim/stand.rdm", out string error);
		Assert.True(animation != null, error);
		Assert.Equal(32, animation!.Joints.Count);
		Assert.Equal(32, animation.Objects[0].KeyCount / 2);
	}

	[Fact]
	public void ReadsEveryAnimatedSubObject()
	{
		byte[] clip = BuildClip(trackCount: 2, objectCount: 3);
		RdmAnimation? animation = RdmAnimation.Read(clip, "data/test/anim/multi.rdm", out string error);
		Assert.True(animation != null, error);
		Assert.Equal(3, animation!.Objects.Count);
		Assert.Equal(["Root0", "Root1", "Root2"], animation.Objects.Select(item => item.ModelName));
		Assert.All(animation.Objects, item => Assert.Equal(2, item.Joints.Count));
	}

	[Fact]
	public void ReadsAClipWithANullModelName()
	{
		// workshop_01_work_01.rdm ships a null model-name pointer with named tracks; the engine's
		// readers skip a pointer below 9 and leave the string empty (0x144283150 / 0x1442837a0).
		byte[] clip = BuildClip(nullModelName: true);
		RdmAnimation? animation = RdmAnimation.Read(clip, "data/test/anim/workshop.rdm", out string error);
		Assert.True(animation != null, error);
		Assert.Equal("", animation!.ModelName);
		Assert.Equal("SKN_0", Assert.Single(animation.Joints).Name);
	}

	[Fact]
	public void RejectsUnsortedKeys()
	{
		// 0x142399210 binary-searches the key times, so an unsorted block would sample the wrong pose.
		byte[] clip = BuildClip(secondKeyTime: -1f);
		Assert.Null(RdmAnimation.Read(clip, "walk.rdm", out string error));
		Assert.Contains("binary-searches", error, StringComparison.Ordinal);
	}

	[Fact]
	public void RejectsAMeshClipAndABadVersion()
	{
		byte[] clip = BuildClip();
		clip[3] = 2;
		Assert.Null(RdmAnimation.Read(clip, "walk.rdm", out string version));
		Assert.Contains("version", version, StringComparison.OrdinalIgnoreCase);

		clip = BuildClip();
		BinaryPrimitives.WriteUInt32LittleEndian(clip.AsSpan(0x30, 4), 0);
		Assert.Null(RdmAnimation.Read(clip, "walk.rdm", out string mesh));
		Assert.Contains("metaAnim", mesh, StringComparison.Ordinal);
	}

	/// <summary>A synthetic cliff: <paramref name="objectCount"/> 48-byte metaAnim records, each with <paramref name="trackCount"/> tracks of two keys.</summary>
	internal static byte[] BuildClip(int trackCount = 1, int objectCount = 1, int framesPerSecond = 15, float secondKeyTime = 12f, bool nullModelName = false)
	{
		const int root = 0x20;
		ClipBuilder builder = new(0x50);
		builder.SetByte(0, (byte)'R');
		builder.SetByte(1, (byte)'D');
		builder.SetByte(2, (byte)'M');
		builder.SetByte(3, 1);
		builder.U32(0x04, 0x14);
		builder.U32(0x08, 0);
		builder.U32(0x0C, 4);
		builder.U32(0x10, root);
		builder.U32(0x14, 1);
		builder.U32(0x18, 0x30);

		byte[][] names = new byte[objectCount][];
		int[] trackBlocks = new int[objectCount];
		for (int o = 0; o < objectCount; o++)
		{
			names[o] = Encoding.ASCII.GetBytes("Root" + o.ToString(System.Globalization.CultureInfo.InvariantCulture));
			byte[] tracks = new byte[trackCount * 24];
			for (int t = 0; t < trackCount; t++)
			{
				int name = builder.Block(Encoding.ASCII.GetBytes("SKN_" + t.ToString(System.Globalization.CultureInfo.InvariantCulture)), 8, 1);
				byte[] keys = new byte[64];
				WriteKey(keys, 0, Quaternion.Identity, new Vector3(1, 2, 3), 0f);
				WriteKey(keys, 32, new Quaternion(0.1f, 0.2f, 0.3f, 0.9f), new Vector3(4, 5, 6), secondKeyTime);
				int keyBlock = builder.Block(keys, 2, 32);
				BinaryPrimitives.WriteUInt32LittleEndian(tracks.AsSpan(t * 24, 4), (uint)name);
				BinaryPrimitives.WriteUInt32LittleEndian(tracks.AsSpan((t * 24) + 4, 4), (uint)keyBlock);
			}
			trackBlocks[o] = builder.Block(tracks, trackCount, 24);
		}

		byte[] meta = new byte[48 * objectCount];
		for (int o = 0; o < objectCount; o++)
		{
			int at = o * 48;
			BinaryPrimitives.WriteUInt32LittleEndian(meta.AsSpan(at, 4), nullModelName ? 0u : (uint)builder.Block(names[o], names[o].Length, 1));
			BinaryPrimitives.WriteUInt32LittleEndian(meta.AsSpan(at + 4, 4), (uint)trackBlocks[o]);
			BinaryPrimitives.WriteUInt32LittleEndian(meta.AsSpan(at + 8, 4), 12000u);
			BinaryPrimitives.WriteUInt32LittleEndian(meta.AsSpan(at + 12, 4), (uint)framesPerSecond);
		}
		builder.U32(root + 0x10, (uint)builder.Block(meta, objectCount, 48));
		return builder.ToArray();
	}

	private static void WriteKey(byte[] target, int offset, Quaternion rotation, Vector3 translation, float time)
	{
		BinaryPrimitives.WriteInt32LittleEndian(target.AsSpan(offset, 4), BitConverter.SingleToInt32Bits(rotation.X));
		BinaryPrimitives.WriteInt32LittleEndian(target.AsSpan(offset + 4, 4), BitConverter.SingleToInt32Bits(rotation.Y));
		BinaryPrimitives.WriteInt32LittleEndian(target.AsSpan(offset + 8, 4), BitConverter.SingleToInt32Bits(rotation.Z));
		BinaryPrimitives.WriteInt32LittleEndian(target.AsSpan(offset + 12, 4), BitConverter.SingleToInt32Bits(rotation.W));
		BinaryPrimitives.WriteInt32LittleEndian(target.AsSpan(offset + 16, 4), BitConverter.SingleToInt32Bits(translation.X));
		BinaryPrimitives.WriteInt32LittleEndian(target.AsSpan(offset + 20, 4), BitConverter.SingleToInt32Bits(translation.Y));
		BinaryPrimitives.WriteInt32LittleEndian(target.AsSpan(offset + 24, 4), BitConverter.SingleToInt32Bits(translation.Z));
		BinaryPrimitives.WriteInt32LittleEndian(target.AsSpan(offset + 28, 4), BitConverter.SingleToInt32Bits(time));
	}

	private sealed class ClipBuilder(int reserve)
	{
		private readonly List<byte> _bytes = new(new byte[reserve]);

		public void SetByte(int offset, byte value) => _bytes[offset] = value;

		public void U32(int offset, uint value)
		{
			Span<byte> four = stackalloc byte[4];
			BinaryPrimitives.WriteUInt32LittleEndian(four, value);
			for (int i = 0; i < 4; i++)
			{
				_bytes[offset + i] = four[i];
			}
		}

		/// <summary>Appends count/stride, then the payload; returns the payload offset.</summary>
		public int Block(byte[] payload, int count, int stride)
		{
			while ((_bytes.Count & 3) != 0)
			{
				_bytes.Add(0);
			}
			int header = _bytes.Count;
			_bytes.AddRange(new byte[8]);
			U32(header, (uint)count);
			U32(header + 4, (uint)stride);
			int at = _bytes.Count;
			_bytes.AddRange(payload);
			return at;
		}

		public byte[] ToArray() => _bytes.ToArray();
	}
}
