using System;
using System.Globalization;

namespace IslandEditor.Core.Localization;

/// <summary>
/// Message text for the reader layer.
///
/// The sequence-first rewrite is English-only: there is no translation catalog any more. A source
/// string is returned unchanged and an interpolated message is formatted with the current culture,
/// so no table of old editor strings ships with the code.
/// </summary>
public static class TextCatalog
{
	public static string Language { get; set; } = "en";

	public static string T(string source)
	{
		return source;
	}

	public static string F(FormattableString message)
	{
		return message.ToString(CultureInfo.CurrentCulture);
	}
}
