namespace IslandEditor.Sequence;

/// <summary>
/// A data source that can record an existence check separately from a request. Implemented by the viewer's traced
/// source: a probe that finds nothing is traced as <c>probe / absent</c>, not <c>find / MISS</c>, so the loading
/// debugger lists only real misses as failures.
/// </summary>
public interface IProbingGameDataSource
{
	bool Probe(string path, out GameSourceEntry entry);
}

public static class GameDataProbe
{
	/// <summary>
	/// An existence check whose negative answer is expected and not a failure: the next mip level past the last
	/// shipped one, a LOD level past the last one, an optional companion file, a resolver candidate the engine tries
	/// before the shipped name. Requests for a file the data names must keep using <see cref="IGameDataSource.TryFind"/>.
	/// </summary>
	public static bool Probe(this IGameDataSource source, string path, out GameSourceEntry entry) =>
		source is IProbingGameDataSource probing ? probing.Probe(path, out entry) : source.TryFind(path, out entry);

	public static bool Probe(this IGameDataSource source, string path) => source.Probe(path, out _);
}
