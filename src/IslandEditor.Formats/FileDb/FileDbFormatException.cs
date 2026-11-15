using System;
using System.IO;

namespace IslandEditor.Formats.FileDb;

public sealed class FileDbFormatException : IOException
{
	public FileDbFormatException(string message, Exception? inner = null)
		: base(message, inner)
	{
	}
}
