using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace IslandEditor.Core.Terrain;

internal sealed class CompactGeneratedText
{
	private readonly string? _plain;

	private readonly byte[]? _compressed;

	private readonly int _length;

	public bool HasContent { get; }

	public CompactGeneratedText(string? text)
	{
		if (text == null)
		{
			text = string.Empty;
		}
		HasContent = !string.IsNullOrWhiteSpace(text);
		_length = text.Length;
		if (text.Length < 8192)
		{
			_plain = text;
			return;
		}
		using MemoryStream memoryStream = new MemoryStream();
		using (BrotliStream brotliStream = new BrotliStream(memoryStream, CompressionLevel.Fastest, leaveOpen: true))
		{
			brotliStream.Write(MemoryMarshal.AsBytes(text.AsSpan()));
		}
		if (memoryStream.Length >= (long)text.Length * 2L)
		{
			_plain = text;
		}
		else
		{
			_compressed = memoryStream.ToArray();
		}
	}

	public string Read()
	{
		if (_plain != null)
		{
			return _plain;
		}
		return string.Create(_length, _compressed, delegate(Span<char> chars, byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes, writable: false);
			using BrotliStream brotliStream = new BrotliStream(stream, CompressionMode.Decompress);
			brotliStream.ReadExactly(MemoryMarshal.AsBytes(chars));
		});
	}
}
