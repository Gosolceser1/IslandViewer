using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;

namespace IslandEditor.Core.Common;

public static class ContentHash
{
	private const int BufferBytes = 1048576;

	public static string OfFiles(IEnumerable<string> paths, CancellationToken cancellation = default(CancellationToken))
	{
		ArgumentNullException.ThrowIfNull(paths, nameof(paths));
		using IncrementalHash incrementalHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		byte[] array = new byte[1048576];
		Span<byte> span = stackalloc byte[8];
		foreach (string path in paths)
		{
			using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.SequentialScan);
			BitConverter.TryWriteBytes(span, fileStream.Length);
			incrementalHash.AppendData(span);
			int count;
			while ((count = fileStream.Read(array, 0, array.Length)) > 0)
			{
				cancellation.ThrowIfCancellationRequested();
				incrementalHash.AppendData(array, 0, count);
			}
		}
		return Convert.ToHexString(incrementalHash.GetHashAndReset());
	}

	public static string OfFile(string path, CancellationToken cancellation = default(CancellationToken))
	{
		return OfFiles(new ReadOnlySingleElementList<string>(path), cancellation);
	}
}
