using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using IslandEditor.Core.Games;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.FileDb;

public static class FileDbSchemaLibrary
{
	// Embedded-resource names of this assembly, not game data: the schemas are compiled into
	// IslandEditor.Formats (see the csproj EmbeddedResource items).
	private const string ResourcePrefix = "IslandEditor.Formats.FileDb.Schemas.";

	// Hex characters of the schema identity kept in reports (a short SHA-256 prefix). Tool rule.
	private const int IdentityHexLength = 16;

	private static readonly ConcurrentDictionary<(FileDbSchemaSet, FileDbDocumentKind), FileDbSchema> Loaded = new ConcurrentDictionary<(FileDbSchemaSet, FileDbDocumentKind), FileDbSchema>();

	public static string Identity { get; } = ComputeIdentity();

	public static FileDbSchema For(FileDbSchemaSet set, FileDbDocumentKind kind)
	{
		return Loaded.GetOrAdd((set, kind), Load);
	}

	private static FileDbSchema Load((FileDbSchemaSet Set, FileDbDocumentKind Kind) key)
	{
		string text = ResourceName(key.Set, key.Kind);
		using Stream stream = typeof(FileDbSchemaLibrary).Assembly.GetManifestResourceStream(text) ?? throw new FileDbFormatException(TextCatalog.F($"Aucun schéma FileDB {key.Kind} pour {key.Set}."));
		return FileDbSchema.Parse(XDocument.Load(stream), text);
	}

	private static string ResourceName(FileDbSchemaSet set, FileDbDocumentKind kind)
	{
		return $"{ResourcePrefix}{set}.{kind}.xml";
	}

	private static string ComputeIdentity()
	{
		Assembly assembly = typeof(FileDbSchemaLibrary).Assembly;
		StringBuilder stringBuilder = new StringBuilder();
		foreach (string item in (from n in assembly.GetManifestResourceNames()
			where n.StartsWith(ResourcePrefix, StringComparison.Ordinal)
			select n).Order<string>(StringComparer.Ordinal))
		{
			using Stream source = assembly.GetManifestResourceStream(item);
			stringBuilder.Append(item).Append('=').Append(Convert.ToHexString(SHA256.HashData(source)))
				.Append('\n');
		}
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stringBuilder.ToString()))).Substring(0, IdentityHexLength);
	}
}
