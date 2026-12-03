using System;

namespace IslandEditor.Core.Games;

/// <summary>What the model-document resolver decided for one request.</summary>
public enum ModelResolutionStatus
{
	/// <summary>The declared document ships and is the primary request (kind 0).</summary>
	Primary,
	/// <summary>The declared document does not ship; its companion (kind 1) does, so only the companion loads.</summary>
	CompanionOnly,
	/// <summary>Neither the declared document nor its companion ships.</summary>
	Missing,
	/// <summary>The game's resolver for this extension is not traced; the result is a plain lookup of the declared file.</summary>
	NotTraced,
}

/// <summary>One model-document request: the primary file, the companion the engine also requests, and what ships.</summary>
public sealed record ModelResolution(
	string Requested,
	ModelResolutionStatus Status,
	string? Path,
	string? Companion,
	bool CompanionShips,
	string Trace)
{
	public bool Found => Path != null;
}

/// <summary>
/// The engine's model-document request rules, per game — one implementation for every caller.
///
/// <para><b>Anno 1800</b>, PROVEN in Anno1800.exe (ledger <c>docs/anno1800/engine/DECODE-LEDGER.tsv</c>):</para>
/// <list type="bullet">
/// <item><c>.prp</c> — resolver <c>0x141e91ed0</c>: on a cache miss it requests the declared path
/// (<c>sub_141f78490</c> kind 0), then a copy with every <c>.prp</c> replaced by <c>.brp</c> (kind 1). Both are
/// requested; there is no "only when absent" condition.</item>
/// <item><c>.cfg</c> — resolver <c>0x141e59210</c>: requests the <c>.cfg</c> (kind 0) and a copy with every
/// <c>.cfg</c> replaced by <c>.bfg</c> (kind 1).</item>
/// </list>
/// <para>What each file contributes beyond being requested is not shown by the resolver code. Any other
/// extension (<c>.rdm</c> included) has no traced resolver: plain lookup, <see cref="ModelResolutionStatus.NotTraced"/>.</para>
/// <para><b>Anno 117</b>: no model resolver is traced in Anno117.exe; every request is a plain lookup labelled
/// <see cref="ModelResolutionStatus.NotTraced"/> and no companion is assumed (Anno 1800's rules are never applied).</para>
/// </summary>
public static class EngineModelResolver
{
	public static ModelResolution Resolve(GameId game, string requested, Func<string, bool> exists)
	{
		string path = requested.Replace('\\', '/');
		string? companion = game == GameId.Anno1800 ? CompanionOf1800(path) : null;
		if (companion == null)
		{
			bool ships = exists(path);
			string why = game == GameId.Anno1800
				? $"no resolver traced for '{System.IO.Path.GetExtension(path)}' in Anno1800.exe; plain lookup"
				: $"{game}: model resolver not traced in the exe; plain lookup, no companion assumed";
			return new ModelResolution(requested, ships ? ModelResolutionStatus.NotTraced : ModelResolutionStatus.Missing, ships ? path : null, null, false,
				why + (ships ? "" : "; the file does not ship"));
		}
		string address = path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase) ? "0x141e59210" : "0x141e91ed0";
		if (path.EndsWith(".brp", StringComparison.OrdinalIgnoreCase))
		{
			// The kind 0 request of a declared .brp goes to the text prop loader 0x141f04220, which finds no Prop root in the
			// FileDB bytes and reads no MeshFileName (docs/anno1800/engine/ANNO1800-FILE-TYPE-ENGINE-MAP.md section 5, INFERRED);
			// kind 1 parses it as FileDB (ProbeGrid, LowPolyData only).
			bool ships = exists(path);
			return new ModelResolution(requested, ships ? ModelResolutionStatus.CompanionOnly : ModelResolutionStatus.Missing, ships ? path : null, path, ships,
				$"{address}: declared .brp is requested as kind 0 and kind 1 ({(ships ? "ships" : "does NOT ship")}); kind 0 text loader 0x141f04220 gets no Prop root -> no display mesh (INFERRED); kind 1 0x141f05d00 -> ProbeGrid/LowPolyData");
		}
		bool primary = exists(path);
		bool second = exists(companion);
		if (primary)
		{
			return new ModelResolution(requested, ModelResolutionStatus.Primary, path, companion, second,
				$"{address}: kind 0 {path} ships; kind 1 {companion} {(second ? "ships" : "does NOT ship")}");
		}
		return second
			? new ModelResolution(requested, ModelResolutionStatus.CompanionOnly, companion, companion, true,
				$"{address}: kind 0 {path} does NOT ship; only kind 1 {companion} loads")
			: new ModelResolution(requested, ModelResolutionStatus.Missing, null, companion, false,
				$"{address}: neither kind 0 {path} nor kind 1 {companion} ships");
	}

	/// <summary>The Anno 1800 kind-1 companion: every <c>.prp</c> → <c>.brp</c> or every <c>.cfg</c> → <c>.bfg</c>; null for other extensions.</summary>
	public static string? CompanionOf1800(string path)
	{
		// 0x141e91ed0 takes any declared prop name (caller 0x141ddf610 passes the PropGrid entry whatever its extension):
		// kind 1 is the name with every ".prp" replaced by ".brp", so a declared .brp requests itself again.
		if (path.EndsWith(".prp", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".brp", StringComparison.OrdinalIgnoreCase))
		{
			return ReplaceAll(path, ".prp", ".brp");
		}
		if (path.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
		{
			return ReplaceAll(path, ".cfg", ".bfg");
		}
		return null;
	}

	private static string ReplaceAll(string path, string from, string to) =>
		path.Replace(from, to, StringComparison.OrdinalIgnoreCase);
}
