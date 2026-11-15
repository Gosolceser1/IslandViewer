using System;
using System.Buffers.Binary;
using System.Threading;

namespace IslandEditor.Formats.Archive;

public static class RdaKeyStream
{
	// RDA block flag "Encrypted" is the engine's deterministic XOR stream, not a cipher:
	// FUN_14006ba80 does srand(0x71C71C71) then XORs each u16 with rand(). Verified in the
	// shipped exe: `B9 71 1C C7 71` (MOV ECX,0x71C71C71) at file offset 0x6B095.
	// The generator is the MSVC rand() LCG (state = state*0x343FD + 0x269EC3, result
	// (state>>16)&0x7fff) — docs/anno1800/engine/ENGINE-SEQUENCE-ARCHIVES.md §"rand-XOR", lines 438-452.
	private const int Seed = 1908874353; // 0x71C71C71

	private const int Multiplier = 214013; // 0x343FD, MSVC rand()

	private const int Increment = 2531011; // 0x269EC3, MSVC rand()

	private const int ResultShift = 16; // (state >> 16) & 0x7FFF

	private const int ResultMask = 0x7FFF;

	private static readonly Lock Gate = new Lock();

	private static ushort[] _keys = Array.Empty<ushort>();

	public static void Apply(Span<byte> data)
	{
		int num = data.Length / 2;
		ushort[] array = Keys(num);
		for (int i = 0; i < num; i++)
		{
			Span<byte> span = data.Slice(i * 2, 2);
			BinaryPrimitives.WriteUInt16LittleEndian(span, (ushort)(BinaryPrimitives.ReadUInt16LittleEndian(span) ^ array[i]));
		}
	}

	private static ushort[] Keys(int count)
	{
		ushort[] array = Volatile.Read(in _keys);
		if (array.Length >= count)
		{
			return array;
		}
		using (Gate.EnterScope())
		{
			if (_keys.Length >= count)
			{
				return _keys;
			}
			ushort[] array2 = new ushort[Math.Max(count, _keys.Length * 2)];
			int num = Seed;
			for (int i = 0; i < array2.Length; i++)
			{
				num = num * Multiplier + Increment;
				array2[i] = (ushort)((num >> ResultShift) & ResultMask);
			}
			Volatile.Write(ref _keys, array2);
			return array2;
		}
	}
}
