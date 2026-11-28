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
	/// <summary>
	/// The big text above the tips: Anno 117 ships <c>LoadingScene/NewGameConfig/SandboxConfig/Meta/Headline</c>;
	/// Anno 1800 has no such element, so it stays null there and the screen keeps its viewer layout.
	/// </summary>
	public string? Headline { get; init; }

	/// <summary>
	/// <c>BackgroundMinDisplayTime</c> (ms), shipped by Anno 117 only: the shortest time a painting stays
	/// up. Null when the document does not carry it, and the caller's own pacing applies.
	/// </summary>
	public int? MinDisplayTimeMs { get; init; }

	/// <summary>True when there is a painting to show; a folder name alone is not an image.</summary>
	public bool HasBackground => BackgroundImages.Count > 0;
}

/// <summary>Reads the shipped <c>LoadingScene</c> asset and its text references.</summary>
public static class LoadingScene
{
	/// <summary>The engine's loading-screen asset id (the <c>&lt;ID&gt;</c> of the <c>LoadingScene</c> asset).</summary>
	public const string SceneId = "LoadingScene";

	/// <summary>Anno 1800's asset document; the fallback when no profile is given.</summary>
	private const string MainAssets = "data/config/export/main/asset/assets.xml";

	/// <summary>
	/// Reads every field of the shipped loading screen; null when the asset document is absent.
	/// <para>
	/// The document and the text folder are <b>the game's own</b>: Anno 1800 keeps its assets at
	/// <c>data/config/export/main/asset/assets.xml</c> and its texts at <c>data/config/gui/</c>, Anno 117 at
	/// <c>data/base/config/export/assets.xml</c> and <c>data/base/config/gui/</c> (both measured on the
	/// installed games). Passing the profile is what keeps the two screens from sharing a path that only
	/// one of them ships.
	/// </para>
	/// </summary>
	public static LoadingSceneData? Read(IGameDataSource source, IslandEditor.Core.Games.GameProfile? profile = null)
	{
		string? profiled = profile is { } p ? p.Paths.GamePath(p.Paths.AssetsFile) : null;
		string? assets = profiled != null && source.Paths.Contains(profiled, StringComparer.OrdinalIgnoreCase)
			? profiled
			: source.Paths.FirstOrDefault(path => string.Equals(path, MainAssets, StringComparison.OrdinalIgnoreCase))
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
		// Anno 117 has no BackgroundImageFolderMain: its paintings are listed by a separate
		// <Template>LoadingScreenFolder</Template> asset (<Artworks><Item><File>), and its tips and message
		// are <Texts>/<LoadingMessages><PC><Text> instead of 1800's <Text>/<DefaultLoadingMessageText>.
		string? folderAsset = ArtworkFiles(source, text);
		string[] images = main != null ? ImagesIn(source, main) : ArtworkPaths(source, folderAsset);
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
			// 1800: <Text>123</Text>; 117: <Item><Texts>-6907693886675885468</Texts></Item>
			foreach (Match match in Regex.Matches(tipsBlock, @"<(?:Text|Texts)>(-?\d+)</(?:Text|Texts)>"))
			{
				if (!tipIds.Contains(match.Groups[1].Value))
				{
					tipIds.Add(match.Groups[1].Value);
				}
			}
		}
		if (tipIds.Count == 0)
		{
			missing.Add("LoadingScene/LoadingTips");
		}
		string? messageId = Leaf(block, "DefaultLoadingMessageText")
			?? FirstText(block, "<LoadingMessages>", "</LoadingMessages>");
		if (messageId == null)
		{
			missing.Add("LoadingScene/DefaultLoadingMessageText");
		}
		List<string> wanted = [.. tipIds];
		if (messageId != null)
		{
			wanted.Add(messageId);
		}
			string textsFolder = profile is { } paths ? paths.Paths.GamePath("config/gui/") : "data/config/gui/";
		(string textsPath, Dictionary<string, string> texts) = ReadTexts(source, wanted, textsFolder);
		List<LoadingTip> tips = [];
		foreach (string id in tipIds)
		{
			if (texts.TryGetValue(id, out string? value))
			{
				tips.Add(new LoadingTip(id, value));
				continue;
			}
			// Anno 117's <Texts> is a tip *group*: texts_metadata.xml maps the folder id to its
			// <LineId> members and texts_<language>.xml holds one string per LineId.
			List<string> members = GroupMembers(source, textsFolder, id);
			if (members.Count == 0)
			{
				missing.Add($"text {id} in {textsPath}");
				continue;
			}
			(_, Dictionary<string, string> groupTexts) = ReadTexts(source, members, textsFolder);
			int added = 0;
			foreach (string member in members)
			{
				if (groupTexts.TryGetValue(member, out string? memberText))
				{
					tips.Add(new LoadingTip(member, memberText));
					added++;
				}
				else
				{
					missing.Add($"text {member} (group {id}) in {textsPath}");
				}
			}
			if (added == 0)
			{
				missing.Add($"group {id} has no readable tip");
			}
		}
		string? message = messageId != null ? ResolveOne(source, textsFolder, texts, messageId) : null;
		string? headlineId = Leaf(block, "Headline");
		string? headline = headlineId != null ? ResolveOne(source, textsFolder, texts, headlineId) : null;
		int? minDisplay = int.TryParse(Leaf(block, "BackgroundMinDisplayTime"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedMin) && parsedMin > 0
			? parsedMin
			: null;
		return new LoadingSceneData(assets, main, dlcs, interval, images, dlcImages, tips, message, textsPath, missing)
		{
			Headline = headline,
			MinDisplayTimeMs = minDisplay,
		};
	}

	/// <summary>
	/// The <c>&lt;Template&gt;LoadingScreenFolder&lt;/Template&gt;</c> asset's artwork paths (Anno 117).
	/// The list is a resource reference like any other: absent means the game lists no artworks there.
	/// </summary>
	private static string? ArtworkFiles(IGameDataSource source, string text)
	{
		int at = text.IndexOf("<Template>LoadingScreenFolder</Template>", StringComparison.Ordinal);
		if (at < 0)
		{
			return null;
		}
		int end = text.IndexOf("</Asset>", at, StringComparison.Ordinal);
		return end < 0 ? null : text[at..end];
	}

	/// <summary>
	/// The artwork files of an Anno 117 folder asset. The document names the <b>authoring</b> path
	/// (<c>img_bridge.png</c>); the installation ships the cooked <c>&lt;stem&gt;_0.dds</c> beside it - the same
	/// <c>&lt;stem&gt;_0.dds</c> rule the island textures use - so a listed PNG is mapped to that sibling when
	/// the sibling exists (20 of 20 on the installed game) and left as listed otherwise.
	/// </summary>
	private static string[] ArtworkPaths(IGameDataSource source, string? folderAsset)
	{
		if (folderAsset == null)
		{
			return [];
		}
		List<string> files = [];
		foreach (Match match in Regex.Matches(folderAsset, "<File>([^<]+)</File>"))
		{
			string file = match.Groups[1].Value.Trim();
			string shipped = file;
			if (file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
			{
				string sibling = file[..^4] + "_0.dds";
				if (source.Paths.Contains(sibling, StringComparer.OrdinalIgnoreCase))
				{
					shipped = sibling;
				}
			}
			if (!files.Contains(shipped, StringComparer.OrdinalIgnoreCase))
			{
				files.Add(shipped);
			}
		}
		return [.. files];
	}

	/// <summary>
	/// A shipped line as plain text for a GDI+ draw: entities decoded, line breaks kept, and the inline
	/// markup the UI renderer would normally interpret (<c>&lt;i&gt;</c>, <c>&lt;b&gt;</c>, colour tags) stripped so
	/// it does not reach the screen as literal angle brackets. Runtime tokens such as
	/// <c>{AssetData(...).Text}</c> are left alone: they are unresolved data, not markup.
	/// </summary>
	private static string PlainText(string raw)
	{
		string value = WebUtility.HtmlDecode(raw)
			.Replace("<br/>", "\n", StringComparison.OrdinalIgnoreCase)
			.Replace("<br>", "\n", StringComparison.OrdinalIgnoreCase)
			.Replace("<br />", "\n", StringComparison.OrdinalIgnoreCase);
		// One pass of inline tags: <i>, </i>, <b>, <color=...>, <size=...> and friends.
		value = Regex.Replace(value, "</?[A-Za-z][^<>]{0,60}>", string.Empty, RegexOptions.CultureInvariant);
		return value.Trim();
	}

	/// <summary>One id resolved directly, else through its 117 tip-group members (first string wins).</summary>
	private static string? ResolveOne(IGameDataSource source, string folder, Dictionary<string, string> texts, string id)
	{
		if (texts.TryGetValue(id, out string? direct))
		{
			return direct;
		}
		List<string> members = GroupMembers(source, folder, id);
		if (members.Count == 0)
		{
			return null;
		}
		(_, Dictionary<string, string> groupTexts) = ReadTexts(source, members, folder);
		foreach (string member in members)
		{
			if (groupTexts.TryGetValue(member, out string? value))
			{
				return value;
			}
		}
		return null;
	}

	/// <summary>
	/// The <c>&lt;LineId&gt;</c> members of an Anno 117 text group: <c>texts_metadata.xml</c> carries one
	/// <c>&lt;Text&gt;&lt;LineId&gt;…&lt;/LineId&gt;&lt;Name&gt;Tips 039&lt;/Name&gt;&lt;FolderId&gt;…&lt;/FolderId&gt;&lt;/Text&gt;</c>
	/// record per line, so the folder id selects the group. Empty when the document or the group is absent.
	/// </summary>
	private static List<string> GroupMembers(IGameDataSource source, string folder, string folderId)
	{
		string metadata = folder.TrimEnd('/') + "/texts_metadata.xml";
		string? path = source.Paths.FirstOrDefault(candidate => string.Equals(candidate, metadata, StringComparison.OrdinalIgnoreCase));
		if (path == null)
		{
			return [];
		}
		string text = Encoding.UTF8.GetString(source.Read(path));
		string needle = "<FolderId>" + folderId + "</FolderId>";
		List<string> members = [];
		int at = 0;
		while ((at = text.IndexOf(needle, at, StringComparison.Ordinal)) >= 0)
		{
			int open = text.LastIndexOf("<Text>", at, StringComparison.Ordinal);
			int close = text.IndexOf("</Text>", at, StringComparison.Ordinal);
			if (open >= 0 && close > open)
			{
				foreach (Match match in Regex.Matches(text[open..close], @"<LineId>(-?\d+)</LineId>"))
				{
					string member = match.Groups[1].Value;
					if (!members.Contains(member))
					{
						members.Add(member);
					}
				}
			}
			at += needle.Length;
		}
		return members;
	}

	/// <summary>The first <c>&lt;Text&gt;</c> of a block: 117 nests its loading message under a platform.</summary>
	private static string? FirstText(string block, string open, string close)
	{
		string? inner = Between(block, open, close);
		if (inner == null)
		{
			return null;
		}
		Match match = Regex.Match(inner, @"<Text>(-?\d+)</Text>");
		return match.Success ? match.Groups[1].Value : null;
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
	private static (string Path, Dictionary<string, string> Texts) ReadTexts(IGameDataSource source, IReadOnlyList<string> wanted, string folder)
	{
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
			// 1800 keys a line by <GUID>; 117 keys it by <LineId>.
			string needle = "<GUID>" + id + "</GUID>";
			int at = text.IndexOf(needle, StringComparison.Ordinal);
			if (at < 0)
			{
				needle = "<LineId>" + id + "</LineId>";
				at = text.IndexOf(needle, StringComparison.Ordinal);
			}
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
			map[id] = PlainText(text[(open + 6)..close]);
		}
		return (chosen, map);
	}

	/// <summary>The whole <c>&lt;Asset&gt;</c> element whose <c>&lt;ID&gt;</c> is <paramref name="id"/>.</summary>
	private static string? AssetBlock(string text, string id)
	{
		int at = text.IndexOf("<ID>" + id + "</ID>", StringComparison.Ordinal);
		if (at < 0)
		{
			// Anno 117 names the asset through its template: <Template>LoadingScene</Template>
			at = text.IndexOf("<Template>" + id + "</Template>", StringComparison.Ordinal);
		}
		if (at < 0)
		{
			return null;
		}
		int start = text.LastIndexOf("<Asset>", at, StringComparison.Ordinal);
		if (start < 0)
		{
			return null;
		}
		// Balanced scan: an asset may contain nested <Asset> elements (Anno 117's LoadingScene wraps its
		// values in NewGameConfig/SandboxConfig, which ship nested assets), so the first </Asset> after the
		// opening tag is not necessarily this asset's own close.
		int depth = 0;
		int cursor = start;
		int end = -1;
		while (cursor < text.Length)
		{
			int open = text.IndexOf("<Asset>", cursor, StringComparison.Ordinal);
			int close = text.IndexOf("</Asset>", cursor, StringComparison.Ordinal);
			if (close < 0)
			{
				break;
			}
			if (open >= 0 && open < close)
			{
				depth++;
				cursor = open + "<Asset>".Length;
				continue;
			}
			depth--;
			cursor = close + "</Asset>".Length;
			if (depth == 0)
			{
				end = close;
				break;
			}
		}
		if (end < 0)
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
