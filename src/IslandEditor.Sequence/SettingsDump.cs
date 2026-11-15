using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --dump-settings &lt;gameFolder&gt;</c> and <c>--dump-camera &lt;gameFolder&gt;</c>.
///
/// Both print what <c>maindata</c> contains, verbatim: the shipped settings-menu controls with their
/// labels and choices, and every attribute of the three camera documents. Nothing is defaulted or
/// guessed; a missing document is reported.
/// </summary>
public static class SettingsDump
{
	public static int Settings(string gameFolder)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		using GameFileDatabase database = GameFileDatabase.Open(Maindata(gameFolder));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);

		IReadOnlyList<GameSettingOption> options = GraphicsSettingsCatalog.ReadGraphics(source, out string path);
		if (options.Count == 0)
		{
			Console.WriteLine($"settings  NOT FOUND — no SettingsMenu asset '{GraphicsSettingsCatalog.MenuId}' with readable controls ({path})");
			return 1;
		}
		Console.WriteLine($"settings  {path}  SettingsMenu '{GraphicsSettingsCatalog.MenuId}'  {options.Count} control(s)");
		for (int i = 0; i < options.Count; i++)
		{
			GameSettingOption option = options[i];
			Console.WriteLine($"  {i + 1,2}. {option.Label}  [{option.Key}]  {option.Kind}{(option.RestartRequired ? "  restart" : string.Empty)}{(option.Hidden ? "  hidden" : string.Empty)}");
			if (option.Choices.Count > 0)
			{
				Console.WriteLine($"      {option.Choices.Count} shipped choice(s): {string.Join(" | ", option.Choices)}");
			}
			if (option.Infotip != null)
			{
				Console.WriteLine($"      infotip: {option.Infotip}");
			}
		}
		Console.WriteLine("settings  the active value of each option is user state (the file the exe writes), not in maindata");
		return 0;
	}

	public static int Camera(string gameFolder)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		using GameFileDatabase database = GameFileDatabase.Open(Maindata(gameFolder));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);

		string[] documents =
		[
			"data/config/game/camera.xml",
			"data/config/game/camera_2kmap.xml",
			"data/config/game/camera_region_view.xml",
		];
		int found = 0;
		foreach (string document in documents)
		{
			if (!source.TryFind(document, out _))
			{
				Console.WriteLine($"camera  NOT FOUND  {document}");
				continue;
			}
			found++;
			string text = Encoding.UTF8.GetString(source.Read(document));
			Console.WriteLine($"camera  {document}  ({text.Length:N0} chars)");
			foreach (Match preset in Regex.Matches(text, @"<Preset\b(?<a>[^>]*)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
			{
				Console.WriteLine($"    Preset {Attributes(preset.Groups["a"].Value)}");
			}
			foreach (Match settings in Regex.Matches(text, @"<Settings\b(?<a>[^>]*)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
			{
				Console.WriteLine($"    Settings {Attributes(settings.Groups["a"].Value)}");
			}
			foreach (Match anchor in Regex.Matches(text, @"<Anchor\b(?<a>[^>]*)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
			{
				Console.WriteLine($"    Anchor {Attributes(anchor.Groups["a"].Value)}");
			}
		}
		return found > 0 ? 0 : 1;
	}

	private static string Attributes(string text)
	{
		List<string> parts = [];
		foreach (Match m in Regex.Matches(text, @"(?<k>[A-Za-z][A-Za-z0-9]*)\s*=\s*""(?<v>[^""]*)"""))
		{
			parts.Add($"{m.Groups["k"].Value}={m.Groups["v"].Value}");
		}
		return string.Join(", ", parts);
	}

	private static string Maindata(string gameFolder)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		return Directory.Exists(maindata) ? maindata : gameFolder;
	}
}
