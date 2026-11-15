using System;
using IslandEditor.Core.Games;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Tests;

/// <summary>
/// Every schema set × document kind a call site can ask for must resolve to an embedded schema.
/// <see cref="FileDbSchemaLibrary.For"/> throws when the resource is missing, and one of its callers
/// (<c>GameDataTree.ReadStaticPlacements</c>) runs on every island load, so a missing resource is a
/// whole-game load failure rather than a tooling annoyance. Anno 117 shipped without its schema set
/// for exactly that reason: 145/145 islands failed to audit.
/// </summary>
public sealed class FileDbSchemaSetTests
{
	[Theory]
	[InlineData(FileDbSchemaSet.Anno1800Island)]
	[InlineData(FileDbSchemaSet.Anno117Island)]
	public void EveryDocumentKind_HasAnEmbeddedSchema(FileDbSchemaSet set)
	{
		foreach (FileDbDocumentKind kind in Enum.GetValues<FileDbDocumentKind>())
		{
			FileDbSchema schema = FileDbSchemaLibrary.For(set, kind);
			Assert.NotNull(schema);
		}
	}
}
