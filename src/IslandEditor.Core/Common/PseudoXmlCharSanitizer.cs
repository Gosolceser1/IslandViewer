using System;
using System.CodeDom.Compiler;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace IslandEditor.Core.Common;

public static class PseudoXmlCharSanitizer
{
	public static bool IsLegalXmlChar(int codePoint)
	{
		return codePoint == 9 || codePoint == 10 || codePoint == 13 || (codePoint >= 32 && codePoint <= 55295) || (codePoint >= 57344 && codePoint <= 65533) || (codePoint >= 65536 && codePoint <= 1114111);
	}

	public static string Sanitize(string? text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text ?? string.Empty;
		}
		if (!text.Contains("&#", StringComparison.Ordinal))
		{
			return text;
		}
		StringBuilder stringBuilder = null;
		int num = 0;
		foreach (Match item in IllegalCharReference().Matches(text))
		{
			if (!IsLegalXmlChar(ParseCodePoint(item)))
			{
				if (stringBuilder == null)
				{
					stringBuilder = new StringBuilder(text.Length);
				}
				stringBuilder.Append(text, num, item.Index - num);
				stringBuilder.Append('\ufffd');
				num = item.Index + item.Length;
			}
		}
		if (stringBuilder == null)
		{
			return text;
		}
		stringBuilder.Append(text, num, text.Length - num);
		return stringBuilder.ToString();
	}

	public static string SanitizeLiteralXmlCharacters(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text ?? string.Empty;
		}
		StringBuilder stringBuilder = null;
		int num = 0;
		int num2;
		for (num2 = 0; num2 < text.Length; num2++)
		{
			int codePoint = text[num2];
			int num3 = 1;
			if (char.IsHighSurrogate(text[num2]) && num2 + 1 < text.Length && char.IsLowSurrogate(text[num2 + 1]))
			{
				codePoint = char.ConvertToUtf32(text[num2], text[num2 + 1]);
				num3 = 2;
			}
			if (IsLegalXmlChar(codePoint))
			{
				num2 += num3 - 1;
			}
			else
			{
				if (stringBuilder == null)
				{
					stringBuilder = new StringBuilder(text.Length);
				}
				stringBuilder.Append(text, num, num2 - num);
				stringBuilder.Append('\ufffd');
				num = num2 + num3;
				num2 += num3 - 1;
			}
		}
		if (stringBuilder == null)
		{
			return text;
		}
		stringBuilder.Append(text, num, text.Length - num);
		return stringBuilder.ToString();
	}

	public static string SanitizeXmlComments(string text)
	{
		if (string.IsNullOrEmpty(text) || !text.Contains("--", StringComparison.Ordinal))
		{
			return text ?? string.Empty;
		}
		MatchCollection matchCollection = Comment().Matches(text);
		if (matchCollection.Count == 0)
		{
			return text;
		}
		StringBuilder stringBuilder = null;
		int num = 0;
		foreach (Match item in matchCollection)
		{
			string value = item.Groups["body"].Value;
			string text2 = Regex.Replace(value, "-{2,}", (Match run) => string.Join(" ", Enumerable.Repeat("-", run.Length)));
			if (text2.EndsWith('-'))
			{
				text2 += " ";
			}
			if (!(text2 == value))
			{
				if (stringBuilder == null)
				{
					stringBuilder = new StringBuilder(text.Length);
				}
				stringBuilder.Append(text, num, item.Index - num);
				stringBuilder.Append("<!--").Append(text2).Append("-->");
				num = item.Index + item.Length;
			}
		}
		if (stringBuilder == null)
		{
			return text;
		}
		stringBuilder.Append(text, num, text.Length - num);
		return stringBuilder.ToString();
	}

	private static int ParseCodePoint(Match match)
	{
		bool success = match.Groups["hex"].Success;
		ReadOnlySpan<char> valueSpan = match.Groups[success ? "hex" : "dec"].ValueSpan;
		int result;
		return int.TryParse(valueSpan, success ? NumberStyles.HexNumber : NumberStyles.None, CultureInfo.InvariantCulture, out result) ? result : int.MinValue;
	}

	private static readonly Regex IllegalCharReferenceRegex = new Regex("&#(?:x(?<hex>[0-9A-Fa-f]+)|(?<dec>[0-9]+));");

	private static readonly Regex CommentRegex = new Regex("<!--(?<body>.*?)-->", RegexOptions.Singleline);

	private static Regex IllegalCharReference()
	{
		return IllegalCharReferenceRegex;
	}

	private static Regex Comment()
	{
		return CommentRegex;
	}
}
