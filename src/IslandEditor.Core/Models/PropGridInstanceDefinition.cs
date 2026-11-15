using IslandEditor.Core.Localization;

namespace IslandEditor.Core.Models;

public sealed class PropGridInstanceDefinition
{
	public string RawNoneXml { get; set; } = string.Empty;

	public string Summary
	{
		get
		{
			string text = (RawNoneXml ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
			if (text.Length > 100)
			{
				text = text.Substring(0, 100) + "…";
			}
			return string.IsNullOrWhiteSpace(text) ? TextCatalog.T("(empty)") : text;
		}
	}
}
