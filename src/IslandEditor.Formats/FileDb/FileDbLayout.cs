using System.Collections.Generic;

namespace IslandEditor.Formats.FileDb;

public sealed record FileDbLayout(int Version, IReadOnlyList<FileDbName> Tags, IReadOnlyList<FileDbName> Attributes);
