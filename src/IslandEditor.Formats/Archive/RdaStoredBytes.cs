using System;
using System.IO;
using System.IO.Compression;

namespace IslandEditor.Formats.Archive;

internal static class RdaStoredBytes
{
	public static byte[] Decode(byte[] stored, RdaBlockFlags flags, long size, RdaByteSource source, long offset)
	{
		if ((flags & RdaBlockFlags.Encrypted) != RdaBlockFlags.None)
		{
			RdaKeyStream.Apply(stored);
		}
		if ((flags & RdaBlockFlags.Compressed) == 0)
		{
			if (stored.LongLength != size)
			{
				throw source.Damaged(offset);
			}
			return stored;
		}
		if (size < 0 || size > Array.MaxLength)
		{
			throw source.Damaged(offset);
		}
		byte[] array = new byte[size];
		bool flag;
		try
		{
			using ZLibStream zLibStream = new ZLibStream(new MemoryStream(stored, writable: false), CompressionMode.Decompress);
			zLibStream.ReadExactly(array);
			flag = zLibStream.ReadByte() >= 0;
		}
		catch (Exception ex) when (ex is EndOfStreamException || ex is InvalidDataException)
		{
			throw new InvalidDataException(source.Damaged(offset).Message, ex);
		}
		if (flag)
		{
			throw source.Damaged(offset);
		}
		return array;
	}
}
