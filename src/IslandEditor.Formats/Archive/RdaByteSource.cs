using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.Archive;

public abstract class RdaByteSource : IDisposable
{
	private sealed class MappedRdaFile : RdaByteSource
	{
		private readonly MemoryMappedFile _file;

		private readonly MemoryMappedViewAccessor _view;

		public override long Length { get; }

		public MappedRdaFile(string path)
			: base(Path.GetFileName(path))
		{
			FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			try
			{
				Length = fileStream.Length;
				if (Length == 0)
				{
					throw Damaged(0L);
				}
				_file = MemoryMappedFile.CreateFromFile(fileStream, null, 0L, MemoryMappedFileAccess.Read, HandleInheritability.None, leaveOpen: false);
			}
			catch
			{
				fileStream.Dispose();
				throw;
			}
			try
			{
				_view = _file.CreateViewAccessor(0L, 0L, MemoryMappedFileAccess.Read);
			}
			catch
			{
				_file.Dispose();
				throw;
			}
		}

		protected override void ReadInRange(long offset, Span<byte> destination)
		{
			_view.SafeMemoryMappedViewHandle.ReadSpan((ulong)(_view.PointerOffset + offset), destination);
		}

		public override void Dispose()
		{
			_view.Dispose();
			_file.Dispose();
		}
	}

	private sealed class InMemoryRdaBytes(string name, ReadOnlyMemory<byte> bytes) : RdaByteSource(name)
	{
		public override long Length => bytes.Length;

		protected override void ReadInRange(long offset, Span<byte> destination)
		{
			bytes.Span.Slice((int)offset, destination.Length).CopyTo(destination);
		}

		public override void Dispose()
		{
		}
	}

	public string Name { get; }

	public abstract long Length { get; }

	protected RdaByteSource(string name)
	{
		Name = name;
	}

	public static RdaByteSource Map(string path)
	{
		return new MappedRdaFile(path);
	}

	public static RdaByteSource FromBytes(string name, ReadOnlyMemory<byte> bytes)
	{
		return new InMemoryRdaBytes(name, bytes);
	}

	public void Read(long offset, Span<byte> destination)
	{
		if (offset < 0 || offset > Length - destination.Length)
		{
			throw Damaged(offset);
		}
		ReadInRange(offset, destination);
	}

	public byte[] Read(long offset, long count)
	{
		if (count < 0 || count > Array.MaxLength)
		{
			throw Damaged(offset);
		}
		byte[] array = new byte[count];
		Read(offset, array);
		return array;
	}

	public InvalidDataException Damaged(long offset)
	{
		return new InvalidDataException(TextCatalog.F($"L’archive {Name} est endommagée à l’octet {offset}."));
	}

	protected abstract void ReadInRange(long offset, Span<byte> destination);

	public abstract void Dispose();
}
