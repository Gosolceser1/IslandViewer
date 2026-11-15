using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using IslandEditor.Core.Common;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.Archive;

/// <summary>
/// What a pipelined archive read actually cost. <see cref="ReadMilliseconds"/> is the wall time the
/// reader sessions spent in file reads + inflate + text decode, summed over the sessions (so it can
/// exceed <see cref="WallMilliseconds"/>); the caller's parse time is measured separately, which is
/// what makes the two halves of a page pass attributable.
/// </summary>
public sealed record ArchiveReadStats(int Entries, int Batches, int Readers, long ReadMilliseconds, long WallMilliseconds);
