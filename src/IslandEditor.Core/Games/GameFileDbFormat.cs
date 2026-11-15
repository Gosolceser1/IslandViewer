using System.Collections.Generic;
using System.Linq;

namespace IslandEditor.Core.Games;

public sealed record GameFileDbFormat(IReadOnlyList<int> AcceptedVersions, FileDbSchemaSet SchemaSet)
{
	public bool Accepts(int version)
	{
		return AcceptedVersions.Contains(version);
	}
}
