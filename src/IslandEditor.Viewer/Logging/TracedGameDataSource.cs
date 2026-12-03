using System.Diagnostics;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The game's own data source with every lookup and read written to <c>trace.tsv</c>. It adds no data
/// and changes no result: an exception from the wrapped source is recorded and rethrown.
/// </summary>
internal sealed class TracedGameDataSource(IGameDataSource inner) : IGameDataSource, IProbingGameDataSource
{
	public IEnumerable<string> Paths => inner.Paths;

	/// <summary>An expected-maybe-absent existence check (GameDataProbe): traced as probe ok / absent, never MISS.</summary>
	public bool Probe(string path, out GameSourceEntry entry)
	{
		ArchiveGameDataSource.EnterWrapper();
		bool found;
		try
		{
			found = inner.TryFind(path, out entry);
		}
		finally
		{
			ArchiveGameDataSource.ExitWrapper();
		}
		Log.Trace("data", "probe", found ? "ok" : "absent", path, found ? entry.Size : -1, detail: found ? $"archive {entry.Archive} offset {entry.Offset}" : "expected-maybe-absent check, not a request", caller: Caller(2));
		return found;
	}

	public bool TryFind(string path, out GameSourceEntry entry)
	{
		ArchiveGameDataSource.EnterWrapper();
		bool found;
		try
		{
			found = inner.TryFind(path, out entry);
		}
		finally
		{
			ArchiveGameDataSource.ExitWrapper();
		}
		Log.Trace("data", "find", found ? "ok" : "MISS", path, found ? entry.Size : -1, detail: found ? $"archive {entry.Archive} offset {entry.Offset}" : "", caller: Caller());
		return found;
	}

	public byte[] Read(string path) => Traced("read", path, () => inner.Read(path));

	public byte[] ReadPrefix(string path, int count) => Traced("read-prefix", path, () => inner.ReadPrefix(path, count));

	private static byte[] Traced(string op, string path, Func<byte[]> read)
	{
		string caller = Caller(2);
		long start = Stopwatch.GetTimestamp();
		try
		{
			ArchiveGameDataSource.EnterWrapper();
			byte[] bytes;
			try
			{
				bytes = read();
			}
			finally
			{
				ArchiveGameDataSource.ExitWrapper();
			}
			Log.LastRead = path;
			if (op == "read")
			{
				LoadUse.MarkRead(path);
			}
			Log.Trace("data", op, "ok", path, bytes.Length, Stopwatch.GetElapsedTime(start).TotalMilliseconds, caller: caller);
			return bytes;
		}
		catch (Exception exception)
		{
			Log.Trace("data", op, "FAIL", path, -1, Stopwatch.GetElapsedTime(start).TotalMilliseconds, $"{exception.GetType().Name}: {exception.Message}", caller);
			throw;
		}
	}

	/// <summary>The method that called into this source, for the trace's caller column.</summary>
	private static string Caller(int skip = 1)
	{
		System.Reflection.MethodBase? method = new StackFrame(skip + 1, false).GetMethod();
		if (method == null)
		{
			return "";
		}
		// A lambda / local function lives in a compiler-generated class (<>c__DisplayClass..): name the class that owns it.
		Type? type = method.DeclaringType;
		while (type is { DeclaringType: not null } && type.Name.StartsWith('<'))
		{
			type = type.DeclaringType;
		}
		return $"{type?.Name}.{method.Name}";
	}
}
