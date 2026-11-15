using System.IO;
using IslandEditor.Core.Games;

namespace IslandEditor.Formats.FileDb;

public sealed class FileDbIslandCodec(GameFileDbFormat format)
{
	public GameFileDbFormat Format => format;

	public FileDbDocument Read(byte[] bytes, string source)
	{
		return FileDbDocument.Read(bytes, format, source);
	}

	public string Decode(byte[] bytes, FileDbDocumentKind kind, string source)
	{
		return FileDbXmlConverter.ToXml(Read(bytes, source), Schema(kind), format, source);
	}

	public FileDbPatch Encode(string xml, FileDbDocument source, FileDbDocumentKind kind, string sourceName)
	{
		using StringReader xml2 = new StringReader(xml);
		return FileDbXmlConverter.FromXml(xml2, Schema(kind), format, source, sourceName);
	}

	private FileDbSchema Schema(FileDbDocumentKind kind)
	{
		return FileDbSchemaLibrary.For(format.SchemaSet, kind);
	}
}
