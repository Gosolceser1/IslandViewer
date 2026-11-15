using System.IO;

namespace IslandEditor.Formats.Archive;

public sealed record RdaArchiveStamp(string Path, long Length, long LastWriteTimeUtcTicks)
{
	public static RdaArchiveStamp Of(string path)
	{
		FileInfo fileInfo = new FileInfo(path);
		return new RdaArchiveStamp(path, fileInfo.Length, fileInfo.LastWriteTimeUtc.Ticks);
	}
}
