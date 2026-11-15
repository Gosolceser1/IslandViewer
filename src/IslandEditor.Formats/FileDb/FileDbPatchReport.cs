using System.Collections.Generic;

namespace IslandEditor.Formats.FileDb;

public sealed record FileDbPatchReport(int ChangedAttributes, int StructuralChanges, IReadOnlyList<string> ChangedPaths)
{
	public bool IsUnchanged => ChangedAttributes == 0 && StructuralChanges == 0;
}
