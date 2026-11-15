using System.Text;
using System.Text.RegularExpressions;

namespace IslandEditor.Sequence;

public static partial class IslandReferenceAudit
{
	// ------------------------------------------------------------------ helpers

	private static string Normalize(string path) => path.Replace('\\', '/').Trim();

	private static string Stem(string path)
	{
		string normalized = Normalize(path);
		int dot = normalized.LastIndexOf('.');
		int slash = normalized.LastIndexOf('/');
		return dot > slash ? normalized[..dot] : normalized;
	}

	/// <summary>The archive stores the global ambient document in lower case; the name is mixed case.</summary>
	private static string LowerLeaf(string path)
	{
		int slash = path.LastIndexOf('/');
		return slash < 0 ? path.ToLowerInvariant() : path[..(slash + 1)] + path[(slash + 1)..].ToLowerInvariant();
	}

	private static bool LooksLikePath(string value)
	{
		if (value.Length < 5 || value.Length > 512)
		{
			return false;
		}
		string text = value.Trim();
		if (text.Contains('<') || text.Contains('>') || text.Contains(' ') || text.Contains('\t'))
		{
			return false;
		}
		int dot = text.LastIndexOf('.');
		if (dot <= 0 || text.Length - dot is < 2 or > 7)
		{
			return false;
		}
		string extension = text[dot..].ToLowerInvariant();
		return extension is ".rdm" or ".prp" or ".cfg" or ".brp" or ".psd" or ".png" or ".dds" or ".tga"
			or ".bmp" or ".jpg" or ".jpeg" or ".xml" or ".wem" or ".ifo" or ".a7m" or ".a7me"
			or ".bfg" or ".fc" or ".fxo" or ".tmc" or ".ctt" or ".a7minfo";
	}

	/// <summary>Value of a leaf in the game's <c>&lt;Name&gt;value&lt;/&gt;</c> XML dialect.</summary>
	private static string? TagValue(string text, string name)
	{
		Match match = Regex.Match(
			text,
			"<" + Regex.Escape(name) + ">\\s*([^<]*?)\\s*(?:</>|</" + Regex.Escape(name) + ">)",
			RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return null;
		}
		string value = match.Groups[1].Value.Trim();
		return value.Length == 0 ? null : value;
	}

	/// <summary>Text in a FileDB document is UTF-16LE when every second byte is zero, else UTF-8.</summary>
	private static string? Decode(byte[] bytes)
	{
		if (bytes.Length >= 2 && bytes.Length % 2 == 0)
		{
			bool wide = true;
			for (int i = 1; i < bytes.Length; i += 2)
			{
				if (bytes[i] != 0)
				{
					wide = false;
					break;
				}
			}
			if (wide)
			{
				string text = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
				return text.Length == 0 ? null : text;
			}
		}
		string narrow = Encoding.UTF8.GetString(bytes).TrimEnd('\0');
		return narrow.Length == 0 ? null : narrow;
	}
}
