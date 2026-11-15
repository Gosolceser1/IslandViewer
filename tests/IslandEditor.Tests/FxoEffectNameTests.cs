using System.Buffers.Binary;
using System.Text;
using IslandEditor.Formats.Effects;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>The <c>0x8001</c> name record is length-prefixed; names filling their padding exactly carry no NUL.</summary>
public class FxoEffectNameTests
{
	/// <summary>{u32 length, u32 0x8001, text padded to 4} as in the shipped terrain_baking effect.</summary>
	private static void Name(List<byte> file, string text)
	{
		byte[] word = new byte[4];
		BinaryPrimitives.WriteUInt32LittleEndian(word, (uint)text.Length);
		file.AddRange(word);
		BinaryPrimitives.WriteUInt32LittleEndian(word, 0x8001);
		file.AddRange(word);
		file.AddRange(Encoding.ASCII.GetBytes(text));
		while (file.Count % 4 != 0)
		{
			file.Add(0);
		}
	}

	/// <summary>A minimal blob the reader accepts: magic, declared size at +24, one chunk at +28.</summary>
	private static void Blob(List<byte> file)
	{
		byte[] blob = new byte[32];
		"DXBC"u8.CopyTo(blob);
		BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan(24), 32);
		BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan(28), 1);
		file.AddRange(blob);
	}

	[Fact]
	public void EightCharacterNameWithoutTerminatorIsRead()
	{
		List<byte> file = [];
		Name(file, "vsBaking");
		// The next record starts right after the 8 name bytes - no NUL in between.
		file.AddRange([4, 0, 0, 0, 3, 0x80, 0, 0]);
		Blob(file);
		Name(file, "psBakeSplat");
		Blob(file);

		FxoEffectFile effect = FxoEffect.Read(file.ToArray());

		Assert.Equal(["vsBaking", "psBakeSplat"], effect.Shaders.Select(shader => shader.EntryPoint));
		Assert.NotNull(effect.Find("vsBaking"));
	}

	[Fact]
	public void RecordWithInvalidLengthIsNotAName()
	{
		List<byte> file = [];
		Name(file, "psMain");
		// A stray 0x8001 word whose length word is out of range must not replace the real name.
		file.AddRange([0xff, 0xff, 0, 0, 1, 0x80, 0, 0]);
		Blob(file);

		Assert.Equal("psMain", FxoEffect.Read(file.ToArray()).Shaders[0].EntryPoint);
	}
}
