using System.Collections.Generic;
using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

public sealed partial class Dx12Viewer
{
	/// <summary>
	/// Loads a shipped effect document and its effect file for the model/decal families. The FileDB schema
	/// is Anno 1800's, because these families are 1800's: <c>ModelDefault</c>/<c>Default</c>/the decal
	/// technique live in 1800's shipped <c>.fxo</c> set. The 117 shipped paths go through their own
	/// <c>FxFamily</c> lookup and never call this.
	/// </summary>
	private static (byte[] Bytes, FxoDocument Document, FxoEffectFile Effect) LoadShippedEffect1800(ArchiveGameDataSource source, string path)
	{
		byte[] bytes = source.Read(path);
		return (bytes, FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path), FxoEffect.Read(bytes));
	}

	/// <summary>Reports a family view that had to be bound as null, once per name.</summary>
	private static void ReportShippedUnbound(HashSet<string> seen, string code, string keyPrefix, string label, string name, string reason)
	{
		if (seen.Add(name))
		{
			Log.Omission(code, keyPrefix + name, $"{label}: {name} is bound as a null view - {reason}");
		}
	}
}
