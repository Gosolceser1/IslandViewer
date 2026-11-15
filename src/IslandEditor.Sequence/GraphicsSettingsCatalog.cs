using System.Globalization;
using System.Text;
using IslandEditor.Core.Games;

namespace IslandEditor.Sequence;

/// <summary>One control of the shipped settings menu.</summary>
public sealed record GameSettingOption(
	string Key,
	string Label,
	string Kind,
	IReadOnlyList<string> Choices,
	string? Infotip,
	bool RestartRequired,
	bool Hidden);

/// <summary>
/// Reads the game's own settings menu from <c>assets.xml</c>.
///
/// The menu is an asset: <c>SettingsMenu</c>, <c>&lt;ID&gt;GraphicSettings&lt;/ID&gt;</c> (GUID 500513
/// in the shipped document). Inside it every control names its headline and its choice strings by
/// text-asset GUID, so the labels and the choices are game data, not the viewer's copy. The engine's
/// own option key is the <c>[Options ...]</c> textsource the control binds to.
///
/// What this reader does <b>not</b> produce: the active value of an option. The game stores that in
/// user state (the settings file the exe writes), which is not in <c>maindata</c>; callers must
/// label such a value instead of inventing one.
/// </summary>
public static class GraphicsSettingsCatalog
{
	/// <summary>The shipped menu asset id.</summary>
	public const string MenuId = "GraphicSettings";

	/// <summary>Reads every control of the shipped graphics menu, in document order.</summary>
	public static IReadOnlyList<GameSettingOption> ReadGraphics(IGameDataSource source, out string path)
	{
		path = string.Empty;
		// The menu lives in the main asset document; DLC/scenario bundles ship their own assets.xml
		// with the same suffix and must not be read as the menu.
		const string mainAssets = "data/config/export/main/asset/assets.xml";
		string? assets = source.Paths
			.FirstOrDefault(p => string.Equals(p, mainAssets, StringComparison.OrdinalIgnoreCase))
			?? source.Paths
				.Where(p => p.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase))
				.Where(p => p.Contains("config/export/main/asset/", StringComparison.OrdinalIgnoreCase))
				.Where(p => !p.Contains("/dlc", StringComparison.OrdinalIgnoreCase) && !p.Contains("/scenario", StringComparison.OrdinalIgnoreCase))
				.OrderByDescending(p => p.Length)
				.FirstOrDefault();
		if (assets == null)
		{
			return [];
		}
		path = assets;
		string text = Encoding.UTF8.GetString(source.Read(assets));
		int assetStart = FindMenuAsset(text, MenuId);
		if (assetStart < 0)
		{
			return [];
		}
		int assetEnd = text.IndexOf("</Asset>", assetStart, StringComparison.OrdinalIgnoreCase);
		if (assetEnd < 0)
		{
			assetEnd = text.Length;
		}
		string block = text[assetStart..assetEnd];

		// Collect the text GUIDs the controls reference, then resolve them in one pass over the
		// whole document (it is ~289 MB; one IndexOf walk beats 40 targeted full scans).
		HashSet<string> wanted = new(StringComparer.Ordinal);
		foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(block, @"<Text>(\d+)</Text>"))
		{
			wanted.Add(m.Groups[1].Value);
		}
		foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(block,
			@"<(?:ComboboxHeadline|SliderHeadline|ToggleHeadline|HeadlineHeadline|ComboboxInfotip|SliderInfotip|ToggleInfotip)>(\d+)</"))
		{
			wanted.Add(m.Groups[1].Value);
		}
		Dictionary<string, string> labels = ResolveTexts(text, wanted);

		List<GameSettingOption> options = [];
		foreach (System.Text.RegularExpressions.Match control in System.Text.RegularExpressions.Regex.Matches(block,
			@"<Template>(?<template>Option(?:Combobox|Toggle|Slider))</Template>"))
		{
			int start = control.Index;
			int next = block.IndexOf("<Template>", control.Index + control.Length, StringComparison.Ordinal);
			string body = block[start..(next > 0 ? next : block.Length)];
			string kind = control.Groups["template"].Value switch
			{
				"OptionCombobox" => "combobox",
				"OptionToggle" => "toggle",
				"OptionSlider" => "slider",
				_ => "unknown",
			};

			string? Leaf(string name)
			{
				System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(body,
					"<" + name + ">(?<v>[^<]*)</" + name + ">");
				return m.Success ? m.Groups["v"].Value.Trim() : null;
			}

			string? headline = Leaf("ComboboxHeadline") ?? Leaf("SliderHeadline") ?? Leaf("ToggleHeadline") ?? Leaf("HeadlineHeadline");
			string? key = Leaf("IndexTextsource") ?? Leaf("ValueTextsource") ?? Leaf("ToggleTextsource") ?? Leaf("ToggleDisabledTextsource");
			string? infotip = Leaf("ComboboxInfotip") ?? Leaf("SliderInfotip") ?? Leaf("ToggleInfotip");
			if (headline == null && key == null)
			{
				continue;
			}
			List<string> choiceIds = [];
			foreach (System.Text.RegularExpressions.Match entry in System.Text.RegularExpressions.Regex.Matches(body, @"<Item>\s*<Text>(\d+)</Text>"))
			{
				choiceIds.Add(entry.Groups[1].Value);
			}
			options.Add(new GameSettingOption(
				Key: key ?? $"(unkeyed control {headline})",
				Label: Label(headline, labels) ?? "(no headline)",
				Kind: kind,
				Choices: choiceIds.Select(id => labels.TryGetValue(id, out string? value) ? value : id).ToArray(),
				Infotip: infotip == null ? null : Label(infotip, labels),
				RestartRequired: Leaf("IsRestartRequired") == "1",
				Hidden: Leaf("HiddenControl") == "1"));
		}
		return options;
	}

	private static int FindMenuAsset(string text, string id)
	{
		string needle = "<ID>" + id + "</ID>";
		int at = text.IndexOf(needle, StringComparison.Ordinal);
		if (at < 0)
		{
			return -1;
		}
		int asset = text.LastIndexOf("<Asset>", at, StringComparison.Ordinal);
		return asset < 0 ? at : asset;
	}

	/// <summary>Resolves text-asset GUIDs to the English string in one pass over the document.</summary>
	private static Dictionary<string, string> ResolveTexts(string text, HashSet<string> wanted)
	{
		Dictionary<string, string> map = new(StringComparer.Ordinal);
		int pos = 0;
		while (wanted.Count > map.Count)
		{
			int at = text.IndexOf("<GUID>", pos, StringComparison.Ordinal);
			if (at < 0)
			{
				break;
			}
			int close = text.IndexOf("</GUID>", at, StringComparison.Ordinal);
			if (close < 0)
			{
				break;
			}
			string id = text[(at + 6)..close].Trim();
			pos = close + 7;
			if (!wanted.Contains(id) || map.ContainsKey(id))
			{
				continue;
			}
			// The English text is a few hundred bytes ahead, inside this asset.
			int english = text.IndexOf("<English>", pos, StringComparison.Ordinal);
			int assetEnd = text.IndexOf("</Asset>", pos, StringComparison.Ordinal);
			if (english < 0 || (assetEnd >= 0 && english > assetEnd))
			{
				continue;
			}
			int open = text.IndexOf("<Text>", english, StringComparison.Ordinal);
			int end = open < 0 ? -1 : text.IndexOf("</Text>", open, StringComparison.Ordinal);
			if (open < 0 || end < 0 || (assetEnd >= 0 && end > assetEnd))
			{
				continue;
			}
			string value = text[(open + 6)..end];
			map[id] = System.Net.WebUtility.HtmlDecode(value).Trim();
		}
		return map;
	}

	private static string? Label(string? guid, Dictionary<string, string> labels)
	{
		if (guid == null)
		{
			return null;
		}
		return labels.TryGetValue(guid, out string? value) ? value : guid;
	}
}
