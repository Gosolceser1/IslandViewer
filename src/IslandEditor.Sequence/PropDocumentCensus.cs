using System.Globalization;
using IslandEditor.Formats;
namespace IslandEditor.Sequence;

/// <summary>
/// What the prop-document walk found, per container. One object per run, printed once at the end of
/// <c>IslandSceneLoader.ReadPropResources</c> so the number is in the log even when a later stage of
/// the load fails (the 117 load currently stops in the gamedata schema, long after the props).
///
/// <para>
/// The two installs ship the same element vocabulary in <b>different containers</b>, and neither is
/// identifiable from the path: Anno 1800's PropGrid names <c>&lt;prop&gt;.prp</c> (text) and, for a
/// few, the same-stem <c>.brp</c> (FileDB); Anno 117's PropGrid names <c>&lt;prop&gt;.cfg</c>, which
/// is the engine's pseudo-XML text. Anno 117 ships no <c>.prp</c> and no <c>.brp</c> at all
/// (<c>SequenceCore --find</c>: 0 of each), so a reader keyed on the extension rejected the whole
/// 117 prop population. The container is decided per document by
/// <see cref="ObjectConfigFormat.Detect"/> and the decision is counted here.
/// </para>
/// </summary>
internal sealed class PropDocumentCensus
{
	private int _xmlCfg;
	private int _xmlPrp;
	private int _xmlOther;
	private int _fileDb;
	private int _unknown;
	private int _failed;
	private readonly List<string> _unknownExamples = new();
	private readonly List<string> _failedExamples = new();

	/// <summary>Documents decoded through the pseudo-XML branch, split by the extension the PropGrid used.</summary>
	public int XmlTotal => _xmlCfg + _xmlPrp + _xmlOther;

	/// <summary>Documents decoded through the FileDB branch.</summary>
	public int FileDbTotal => _fileDb;

	/// <summary>Documents neither container test accepted: decoded as nothing.</summary>
	public int UnknownTotal => _unknown;

	/// <summary>Documents detected as FileDB that the FileDB reader then rejected.</summary>
	public int FailedTotal => _failed;

	/// <summary>Prop documents that produced a config: the acceptance number of the walk.</summary>
	public int Resolved => XmlTotal + FileDbTotal;

	/// <summary>Prop documents that produced nothing and are reported as NOT FOUND.</summary>
	public int NotFound => _unknown + _failed;

	public void Xml(string path)
	{
		if (path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
		{
			_xmlCfg++;
		}
		else if (path.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
		{
			_xmlPrp++;
		}
		else
		{
			_xmlOther++;
		}
	}

	public void FileDb() => _fileDb++;

	public void Unknown(string path, string reason)
	{
		_unknown++;
		if (_unknownExamples.Count < 5)
		{
			_unknownExamples.Add(path + " (" + reason + ")");
		}
	}

	public void Failed(string path, string reason)
	{
		_failed++;
		if (_failedExamples.Count < 5)
		{
			_failedExamples.Add(path + " (" + reason + ")");
		}
	}

	/// <summary>
	/// The per-run line. <paramref name="files"/> are the distinct shipped files the walk resolved out
	/// of the documents, <paramref name="unresolved"/> the paths they named that this install does not
	/// hold: a document that decodes but names a missing path still counts as resolved, and the line
	/// says so, because the two numbers answer different questions. Up to five of the unresolved paths
	/// are named, so a count is never the only evidence a run leaves behind.
	/// </summary>
	public void Report(List<string> files, List<string> unresolved)
	{
		List<string> parts = new();
		if (_xmlCfg > 0)
		{
			parts.Add(_xmlCfg.ToString("N0", CultureInfo.InvariantCulture) + " .cfg");
		}
		if (_xmlPrp > 0)
		{
			parts.Add(_xmlPrp.ToString("N0", CultureInfo.InvariantCulture) + " .prp");
		}
		if (_xmlOther > 0)
		{
			parts.Add(_xmlOther.ToString("N0", CultureInfo.InvariantCulture) + " other");
		}
		string xmlDetail = parts.Count == 0 ? "none" : string.Join(", ", parts);
		// The extension breakdown of the references that did not resolve: on Anno 117's prop configs
		// they are the authoring .fbx paths the document names beside the cooked .rdm, which is a
		// different fact from "the mesh is missing" and must not read as one.
		List<string> unresolvedKinds = unresolved
			.GroupBy(path => Path.GetExtension(path).ToLowerInvariant())
			.OrderByDescending(group => group.Count())
			.ThenBy(group => group.Key, StringComparer.Ordinal)
			.Take(4)
			.Select(group => $"{(group.Key.Length == 0 ? "(no extension)" : group.Key)} x{group.Count()}")
			.ToList();
		string unresolvedDetail = unresolved.Count == 0 ? "" : " (" + string.Join(", ", unresolvedKinds) + ")";
		Console.WriteLine(
			$"props    documents {Resolved + NotFound:N0}: resolved {Resolved:N0}, NOT FOUND {NotFound:N0} "
			+ $"({XmlTotal:N0} decoded as pseudo-XML: {xmlDetail}; {_fileDb:N0} decoded as FileDB; "
			+ $"{_unknown:N0} neither container; {_failed:N0} FileDB that did not decode) "
			+ $"- {files.Count:N0} reference(s) resolved, {unresolved.Count:N0} unresolved{unresolvedDetail}");
		foreach (string example in unresolved.Take(5))
		{
			Console.WriteLine($"props    unresolved reference (of {unresolved.Count:N0}): {example}");
		}
		foreach (string example in _unknownExamples)
		{
			Console.WriteLine($"NOT FOUND  prop document container: {example}");
		}
		foreach (string example in _failedExamples)
		{
			Console.WriteLine($"NOT FOUND  prop document container: {example}");
		}
	}
}
