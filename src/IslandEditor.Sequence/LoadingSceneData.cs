using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace IslandEditor.Sequence;

/// <summary>One tip the game shows on its loading screen, resolved to text.</summary>
/// <param name="TextId">The text-asset GUID the <c>LoadingScene</c> asset references.</param>
/// <param name="Text">The resolved string; <c>&lt;br/&gt;</c> became a newline.</param>
public sealed record LoadingTip(string TextId, string Text);

/// <summary>
/// The game's own loading screen, read from <c>maindata</c>.
///
/// <para>
/// The engine's configuration is the <c>LoadingScene</c> asset in
/// <c>data/config/export/main/asset/assets.xml</c> (<c>&lt;ID&gt;LoadingScene&lt;/ID&gt;</c>, GUID 501477).
/// It names the background-image folders, the tip list and the tip interval, and the loading message
/// text; every field is read here rather than typed in. The tip and message strings are text-asset
/// GUIDs, resolved from the shipped text document (<c>data/config/gui/texts_&lt;language&gt;.xml</c>).
/// </para>
/// <para>
/// What this reader does not produce: the rule that picks the <em>one</em> painting out of the folder
/// for a session, and the screen layout. The scene document (<c>data/ui/studio/generated/loadingscene</c>)
/// is a compiled Phoenix scene whose property stream is not decoded (docs/anno117/NOTIFICATIONS.md §7),
/// so element positions and the font are the viewer's, and are reported as such by the caller.
/// </para>
/// </summary>
public sealed record LoadingSceneData(
	string AssetsPath,
	string? BackgroundFolderMain,
	string? BackgroundFolderDlcs,
	int? TipIntervalMs,
	IReadOnlyList<string> BackgroundImages,
	IReadOnlyList<string> BackgroundImagesDlcs,
	IReadOnlyList<LoadingTip> Tips,
	string? LoadingMessage,
	string TextsPath,
	IReadOnlyList<string> Missing)
{
	/// <summary>True when there is a painting to show; a folder name alone is not an image.</summary>
	public bool HasBackground => BackgroundImages.Count > 0;
}

/// <summary>Reads the shipped <c>LoadingScene</c> asset and its text references.</summary>
public static class LoadingScene
{
	/// <summary>The engine's loading-screen asset id (the <c>&lt;ID&gt;</c> of the <c>LoadingScene</c> asset).</summary>
	public const string SceneId = "LoadingScene";

	private const string MainAssets = "data/config/export/main/asset/assets.xml";

	/// <summary>Reads every field of the shipped loading screen; null when the asset document is absent.</summary>
	public static LoadingSceneData? Read(IGameDataSource source)
	{
		string? assets = source.Paths.FirstOrDefault(path => string.Equals(path, MainAssets, StringComparison.OrdinalIgnoreCase))
			?? source.Paths
				.Where(path => path.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase))
				.Where(path => path.Contains("config/export/main/asset/", StringComparison.OrdinalIgnoreCase))
				.Where(path => !path.Contains("/dlc", StringComparison.OrdinalIgnoreCase) && !path.Contains("/scenario", StringComparison.OrdinalIgnoreCase))
				.OrderByDescending(path => path.Length)
				.FirstOrDefault();
		if (assets == null)
		{
			return null;
		}
		string text = Encoding.UTF8.GetString(source.Read(assets));
		string? block = AssetBlock(text, SceneId);
		if (block == null)
		{
			return null;
		}
		List<string> missing = [];
		string? main = Leaf(block, "BackgroundImageFolderMain");
		string? dlcs = Leaf(block, "BackgroundImageFolderDLCs");
		int? interval = int.TryParse(Leaf(block, "LoadingTipInterval"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedInterval)
			&& parsedInterval > 0
				? parsedInterval
				: null;
		if (interval == null)
		{
			missing.Add("LoadingScene/LoadingTipInterval");
		}
		if (main == null)
		{
			missing.Add("LoadingScene/BackgroundImageFolderMain");
		}
		if (dlcs == null)
		{
			missing.Add("LoadingScene/BackgroundImageFolderDLCs");
		}
		string[] images = main == null ? [] : ImagesIn(source, main);
		string[] dlcImages = dlcs == null ? [] : ImagesIn(source, dlcs);
		if (main != null && images.Length == 0)
		{
			missing.Add($"{main} (*_0.dds)");
		}
		// Tip ids, in the order the asset lists them: the tips block only, so the
		// LoadingMessageTexts item (whose <Text> is 0) is not read as a tip.
		List<string> tipIds = [];
		string? tipsBlock = Between(block, "<LoadingTips>", "</LoadingTips>");
		if (tipsBlock != null)
		{
			foreach (Match match in Regex.Matches(tipsBlock, @"<Text>(\d+)</Text>"))
			{
				tipIds.Add(match.Groups[1].Value);
			}
		}
		if (tipIds.Count == 0)
		{
			missing.Add("LoadingScene/LoadingTips");
		}
		string? messageId = Leaf(block, "DefaultLoadingMessageText");
		if (messageId == null)
		{
			missing.Add("LoadingScene/DefaultLoadingMessageText");
		}
		List<string> wanted = [.. tipIds];
		if (messageId != null)
		{
			wanted.Add(messageId);
		}
		(string textsPath, Dictionary<string, string> texts) = ReadTexts(source, wanted);
		List<LoadingTip> tips = [];
		foreach (string id in tipIds)
		{
			if (texts.TryGetValue(id, out string? value))
			{
				tips.Add(new LoadingTip(id, value));
			}
			else
			{
				missing.Add($"text {id} in {textsPath}");
			}
		}
		string? message = messageId != null && texts.TryGetValue(messageId, out string? resolvedMessage) ? resolvedMessage : null;
		return new LoadingSceneData(assets, main, dlcs, interval, images, dlcImages, tips, message, textsPath, missing);
	}

	/// <summary>The images of one shipped folder: the top mip (<c>_0.dds</c>) of each painting.</summary>
	private static string[] ImagesIn(IGameDataSource source, string folder)
	{
		string prefix = folder.TrimEnd('/') + "/";
		return source.Paths
			.Where(path => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			.Where(path => path.EndsWith("_0.dds", StringComparison.OrdinalIgnoreCase))
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToArray();
	}

	/// <summary>The text document for the current UI language, else English; the path is reported.</summary>
	private static (string Path, Dictionary<string, string> Texts) ReadTexts(IGameDataSource source, IReadOnlyList<string> wanted)
	{
		const string folder = "data/config/gui/";
		string[] shipped = source.Paths.Where(path => path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)).ToArray();
		string english = folder + "texts_english.xml";
		string? chosen = null;
		// A viewer choice, not an engine value: the game's own language lives in user state, which is
		// not in maindata, so the current UI language selects the document and the choice is printed.
		string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
		string[] candidates = language switch
		{
			"de" => ["texts_german.xml"],
			"fr" => ["texts_french.xml"],
			"es" => ["texts_spanish.xml"],
			"it" => ["texts_italian.xml"],
			"pl" => ["texts_polish.xml"],
			"ru" => ["texts_russian.xml"],
			"pt" => ["texts_brazilian.xml", "texts_portuguese.xml"],
			"ja" => ["texts_japanese.xml"],
			"ko" => ["texts_korean.xml"],
			"zh" => CultureInfo.CurrentUICulture.Name.Contains("TW", StringComparison.OrdinalIgnoreCase) ? ["texts_taiwanese.xml", "texts_chinese.xml"] : ["texts_chinese.xml", "texts_taiwanese.xml"],
			_ => [],
		};
		foreach (string candidate in candidates)
		{
			chosen = shipped.FirstOrDefault(path => string.Equals(path, folder + candidate, StringComparison.OrdinalIgnoreCase));
			if (chosen != null)
			{
				break;
			}
		}
		chosen ??= shipped.FirstOrDefault(path => string.Equals(path, english, StringComparison.OrdinalIgnoreCase));
		Dictionary<string, string> map = new(StringComparer.Ordinal);
		if (chosen == null || wanted.Count == 0)
		{
			return (chosen ?? english, map);
		}
		string text = Encoding.UTF8.GetString(source.Read(chosen));
		foreach (string id in wanted.Distinct(StringComparer.Ordinal))
		{
			string needle = "<GUID>" + id + "</GUID>";
			int at = text.IndexOf(needle, StringComparison.Ordinal);
			if (at < 0)
			{
				continue;
			}
			int open = text.IndexOf("<Text>", at + needle.Length, StringComparison.Ordinal);
			int close = open < 0 ? -1 : text.IndexOf("</Text>", open, StringComparison.Ordinal);
			if (open < 0 || close < 0)
			{
				continue;
			}
			string value = WebUtility.HtmlDecode(text[(open + 6)..close]);
			map[id] = value.Replace("<br/>", "\n", StringComparison.OrdinalIgnoreCase).Replace("<br>", "\n", StringComparison.OrdinalIgnoreCase).Trim();
		}
		return (chosen, map);
	}

	/// <summary>The whole <c>&lt;Asset&gt;</c> element whose <c>&lt;ID&gt;</c> is <paramref name="id"/>.</summary>
	private static string? AssetBlock(string text, string id)
	{
		int at = text.IndexOf("<ID>" + id + "</ID>", StringComparison.Ordinal);
		if (at < 0)
		{
			return null;
		}
		int start = text.LastIndexOf("<Asset>", at, StringComparison.Ordinal);
		int end = text.IndexOf("</Asset>", at, StringComparison.Ordinal);
		if (start < 0 || end < 0)
		{
			return null;
		}
		return text[start..end];
	}

	private static string? Leaf(string block, string name)
	{
		Match match = Regex.Match(block, "<" + name + ">([^<]*)</" + name + ">");
		return match.Success ? match.Groups[1].Value.Trim() : null;
	}

	private static string? Between(string text, string open, string close)
	{
		int start = text.IndexOf(open, StringComparison.Ordinal);
		int end = start < 0 ? -1 : text.IndexOf(close, start, StringComparison.Ordinal);
		return start < 0 || end < 0 ? null : text[(start + open.Length)..end];
	}
}
