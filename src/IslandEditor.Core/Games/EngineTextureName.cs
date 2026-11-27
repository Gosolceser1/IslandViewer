using System;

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
	/// The bytes the engine would open for <paramref name="engineName"/>: the named file, else its
	/// <see cref="Mip0"/>. <paramref name="resolved"/> is the path that answered (the engine name when neither ships).
	/// </summary>
	public static byte[]? Read(Func<string, byte[]?>? read, string engineName, out string resolved)
	{
		resolved = engineName;
		if (read == null)
		{
			return null;
		}
		byte[]? bytes = read(engineName);
		if (bytes != null)
		{
			return bytes;
		}
		string mip0 = Mip0(engineName);
		bytes = read(mip0);
		if (bytes != null)
		{
			resolved = mip0;
		}
		return bytes;
	}
}
