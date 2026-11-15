using System;

namespace IslandEditor.Sequence;

public sealed record GameBootStep(
	GameBootStepKind Kind,
	string Path,
	int Archive,
	long Offset,
	long StoredSize,
	long Size,
	string? Sha256,
	long ElapsedMilliseconds,
	string? Note)
{
	/// <summary>
	/// True for the steps of the engine's boot function <c>boot_load_filedb_and_config</c>
	/// (0x1400e0db0), plus the two the editor records around it: the user config, which the engine
	/// reads outside that function, and the archive mount loop, which runs inside the <c>file.db</c>
	/// load (0x14007e402..0x14007e437). An explicit set, not an enum comparison, so inserting a kind
	/// cannot silently reclassify a step.
	/// </summary>
	public bool IsBootStep => Kind is GameBootStepKind.UserConfig or GameBootStepKind.Index or GameBootStepKind.Checksum or GameBootStepKind.Archives or GameBootStepKind.Assets or GameBootStepKind.Properties or GameBootStepKind.Templates or GameBootStepKind.Benchmark;

	public string Describe()
	{
		string source = (Archive < 0) ? "file" : $"archive {Archive}";
		string size = (Size > 0) ? $"{Size:N0} B" : "-";
		string hash = string.IsNullOrEmpty(Sha256) ? "" : $" sha256:{Sha256}";
		string note = (Note == null) ? "" : $" ({Note})";
		string prefix = IsBootStep ? "boot " : "config ";
		return $"{prefix}{Kind}: {Path} [{source}, offset {Offset:N0}, {size}{hash}] {ElapsedMilliseconds} ms{note}";
	}
}
