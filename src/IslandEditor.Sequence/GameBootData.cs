using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IslandEditor.Sequence;

/// <summary>
/// The documents the engine reads at boot, in the engine's order.
/// </summary>
public sealed class GameBootData
{
	public IReadOnlyList<GameBootStep> Steps { get; init; } = Array.Empty<GameBootStep>();

	public string? UserConfigPath { get; init; }

	public string? UserConfigText { get; init; }

	public byte[]? Assets { get; init; }

	public byte[]? Properties { get; init; }

	public byte[]? Templates { get; init; }

	public byte[]? EngineSettings { get; init; }

	public byte[]? PropSets { get; init; }

	public byte[]? Camera { get; init; }

	public IReadOnlyList<(string Path, byte[] Bytes)> AmbientSettings { get; init; } = Array.Empty<(string, byte[])>();

	public IReadOnlyList<(string Path, byte[] Bytes)> MaterialSets { get; init; } = Array.Empty<(string, byte[])>();

	public int NotFound => Steps.Count(step => step.Note != null && step.Note.StartsWith("NOT FOUND", StringComparison.Ordinal));

	public int Errors => Steps.Count(step => step.Note != null && step.Note.StartsWith("ERROR", StringComparison.Ordinal));

	public string Summary()
	{
		GameBootStep? index = Steps.FirstOrDefault(step => step.Kind == GameBootStepKind.Index);
		GameBootStep? checksum = Steps.FirstOrDefault(step => step.Kind == GameBootStepKind.Checksum);
		GameBootStep? archives = Steps.FirstOrDefault(step => step.Kind == GameBootStepKind.Archives);
		int bootSteps = Steps.Count(step => step.IsBootStep);
		int configSteps = Steps.Count - bootSteps;
		// Name the index and checksum files this install actually ships (file.db / file_h.db,
		// checksum.db / checksum_h.db) instead of the Anno 1800 literals.
		string indexName = string.IsNullOrEmpty(index?.Path) ? "index" : Path.GetFileName(index.Path);
		string checksumName = string.IsNullOrEmpty(checksum?.Path) ? "checksum" : Path.GetFileName(checksum.Path);
		return string.Join(" -> ", new[]
		{
			"engine.ini",
			indexName + (index?.Note == null ? "" : $" ({index.Note})"),
			checksumName + (checksum?.Note == null ? "" : $" ({checksum.Note})"),
			"archives" + (archives?.Note == null ? "" : $" ({archives.Note})"),
			"assets.xml",
			"properties.xml",
			"templates.xml",
			"benchmark.rda",
			"enginesettings",
			"ambientsettings",
			"material_sets",
			"prop_sets",
			"camera.xml",
		}) + $"; {bootSteps} boot step(s), {configSteps} on-demand config document(s), {NotFound} not found, {Errors} error(s)";
	}
}
