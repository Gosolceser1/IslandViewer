using System;
using System.Collections.Generic;

namespace IslandEditor.Core.Games;

/// <summary>
/// The Anno 1800 texture manager's name rule, in one place: a texture is opened by the name the engine
/// holds, and when that file does not ship, by <c>&lt;stem&gt;_0.dds</c>. <c>FUN_141ec11f0</c> cuts the name at
/// its last '.' and formats UTF-16 <c>"%ls_%u.dds"</c> (string <c>0x14520d238</c>, used at <c>0x141ec1297</c>);
/// <c>FUN_141ebca50</c> calls it with index 0 (<c>0x141ebd3c5 XOR R8D,R8D</c>).
///
/// <para>Anno 1800 only. The Anno 117 exe holds no <c>_%u.dds</c> format string (its one <c>.dds</c> format
/// is <c>"%ls%d/%ls.dds"</c> at <c>0x14557d860</c>, searched 2026-11-25), so the rule is not established for
/// 117 and must not be applied there.</para>
/// </summary>
public static class EngineTextureName
{
	/// <summary><c>&lt;stem&gt;_0.dds</c> for an engine texture name (the name cut at its last '.').</summary>
	public static string Mip0(string engineName)
	{
		int dot = engineName.LastIndexOf('.');
		int slash = engineName.LastIndexOf('/');
		return (dot > slash ? engineName[..dot] : engineName) + "_0.dds";
	}

	/// <summary>
	/// The bytes the engine would open for <paramref name="engineName"/>, through <see cref="EngineTextureResolver"/>
	/// (Anno 1800 rules: named file, else the <c>_N.dds</c> slice for <paramref name="qualityIndex"/>, else the
	/// engine's fallback — not decoded, so null). <paramref name="resolved"/> is the path that answered (the engine
	/// name when nothing did); <paramref name="trace"/> says which rule fired.
	/// </summary>
	/// <summary>Existence check for resolver candidates, set by the session to its traced probe (GameDataProbe); null = read to test.</summary>
	public static Func<string, bool>? CandidateProbe { get; set; }

	public static byte[]? Read(Func<string, byte[]?>? read, string engineName, out string resolved, int qualityIndex = 0) =>
		Read(read, engineName, out resolved, out _, qualityIndex);

	public static byte[]? Read(Func<string, byte[]?>? read, string engineName, out string resolved, out string trace, int qualityIndex = 0)
	{
		resolved = engineName;
		trace = "no reader";
		if (read == null)
		{
			return null;
		}
		Dictionary<string, byte[]?> seen = new(StringComparer.OrdinalIgnoreCase);
		bool Exists(string path)
		{
			// A resolver candidate is an expected-maybe-absent check: with a probe hook the session traces it as a probe
			// (not a request) and only the file that answers is read.
			if (CandidateProbe is { } probe)
			{
				return probe(path);
			}
			if (!seen.TryGetValue(path, out byte[]? bytes))
			{
				seen[path] = bytes = read(path);
			}
			return bytes != null;
		}
		TextureResolution resolution = EngineTextureResolver.Resolve(GameId.Anno1800, engineName, Exists, qualityIndex);
		trace = resolution.Trace;
		if (resolution.Path == null)
		{
			return null;
		}
		resolved = resolution.Path;
		return seen.TryGetValue(resolution.Path, out byte[]? hit) ? hit : read(resolution.Path);
	}
}
