using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using IslandEditor.Core.Common;
using IslandEditor.Core.Localization;

namespace IslandEditor.Formats.Archive;
/// <summary>
/// Read-only view over an interpreted island, either a ZIP archive or a decoded folder.
/// Paths are relative to the island root and always use '/' separators.
/// </summary>
public interface IIslandArchiveSession : IDisposable
{
	IReadOnlyList<ArchiveEntryIndex> ReadIndex();

	string ReadEntryText(string relativePath);

	byte[] ReadEntryBytes(string relativePath);

	IReadOnlyDictionary<string, byte[]> ReadEntriesBytes(IEnumerable<string> relativePaths);

	void ProcessEntriesTextBatched(IEnumerable<string> relativePaths, int batchSize, Action<IReadOnlyDictionary<string, string>> consumeBatch);

	void ProcessEntriesBytes(IEnumerable<string> relativePaths, Action<string, byte[]> consumeEntry);
}
