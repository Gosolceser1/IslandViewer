using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using IslandEditor.Core.Common;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

internal static partial class Program
{
	private const int AttachParentProcess = -1;

	/// <summary>Flags of a run with nobody at the screen: it never opens a log window or a chooser.</summary>
	private static readonly string[] BatchFlags = ["--screenshot", "--dump-props", "--dump-lut", "--dump-tint", "--dump-height-pages", "--list-islands", "--probe", "--stream-shots", "--stream-walk", "--animation-audit"];

	[DllImport("kernel32.dll")]
	private static extern bool AttachConsole(int processId);


	[STAThread]
	private static int Main(string[] args)
	{
		// Game documents use '.' as the decimal separator on every machine. Worker threads take the default,
		// so setting only the main thread would leave them following the user's Windows region.
		CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
		CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		if (IsListIslandsCommand(args))
		{
			return ListIslandsCommand(args);
		}
		if (args.Length > 0 && string.Equals(args[0], "--scan-placements", StringComparison.OrdinalIgnoreCase))
		{
			return ScanPlacementsCommand(args);
		}
		if (args.Length > 0 && string.Equals(args[0], "--list-games", StringComparison.OrdinalIgnoreCase))
		{
			// A WinExe has no console of its own: print into the terminal that started it.
			if (!Console.IsOutputRedirected && AttachConsole(AttachParentProcess))
			{
				Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
			}
			return ListGames();
		}
		if (args.Length >= 2 && string.Equals(args[0], "--find-paths", StringComparison.OrdinalIgnoreCase))
		{
			// A WinExe has no console of its own: print into the terminal that started it.
			if (!Console.IsOutputRedirected && AttachConsole(AttachParentProcess))
			{
				Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
			}
			return FindPaths(args[1], args.Length > 2 ? args[2] : "");
		}
		if (args.Length > 0 && string.Equals(args[0], "--cfg-audit", StringComparison.OrdinalIgnoreCase))
		{
			// A WinExe has no console of its own: print into the terminal that started it.
			if (!Console.IsOutputRedirected && AttachConsole(AttachParentProcess))
			{
				Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
			}
			string folder = args.Length > 1 ? args[1] : GameFolderFromEnvironment();
			return CfgAudit.Run(folder, args.Length > 2 ? args[2] : null);
		}
		if (args.Length > 0 && string.Equals(args[0], "--animation-audit", StringComparison.OrdinalIgnoreCase))
		{
			// A WinExe has no console of its own: print into the terminal that started it.
			if (!Console.IsOutputRedirected && AttachConsole(AttachParentProcess))
			{
				Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
			}
			string folder = args.Length > 1 ? args[1] : GameFolderFromEnvironment();
			return AnimationClipAudit.Run(folder, args.Length > 2 ? args[2] : null);
		}
		if (args.Length >= 4 && string.Equals(args[0], "--pose-audit", StringComparison.OrdinalIgnoreCase))
		{
			// A WinExe has no console of its own: print into the terminal that started it.
			if (!Console.IsOutputRedirected && AttachConsole(AttachParentProcess))
			{
				Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
			}
			return PoseAudit.Run(args[1], args[2], args[3]);
		}
		if (args.Length > 0 && string.Equals(args[0], "--veg-inventory", StringComparison.OrdinalIgnoreCase))
		{
			// Every vegetation prop over every shipped island, in one process, through the same
			// readers the renderer uses. A WinExe needs the parent console for its progress lines.
			if (!Console.IsOutputRedirected && AttachConsole(AttachParentProcess))
			{
				Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
			}
			string folder = args.Length > 1 ? args[1] : GameFolderFromEnvironment();
			if (args.Length < 3)
			{
				Console.WriteLine("usage: IslandViewer --veg-inventory <gameFolder> <out.csv>");
				return 2;
			}
			return VegetationInventory(folder, args[2]);
		}
		// DPI awareness before any window: the launch picker, the loading splash and the viewer all work in
		// physical pixels (or WPF places dialogs off-screen at 150 % scaling; measured 2026-11-14).
		Win32Window.SetDpiAware();
		if (args.Length == 0)
		{
			// A bare launch asks which game first. The picker lists the installs the launchers recorded
			// (Steam, Ubisoft Connect, Epic, the per-game environment variable) and preselects the game
			// chosen last time; closing it cancels the launch.
			// Attach first: the picker's own lines (which installs were found, which logo was read)
			// must reach the log file even when the launch is cancelled.
			AttachLogging(args);
			GameInstall? picked = GamePicker.Ask();
			if (picked == null)
			{
				return 0;
			}
			args = [Path.GetDirectoryName(picked.ArchiveFolder) ?? picked.ArchiveFolder];
		}
		AttachLogging(args);
		if (TryRunFileCommand(args, out int fileExit))
		{
			return fileExit;
		}
		if (!TryParseOptions(args, out Options options))
		{
			return 2;
		}
		int exit = RunViewer(options);
		// Process-exit rule (viewer, not a game value): the renderer owns a native GPU stack, a
		// log-window console and a background log writer. Once the renderer has been disposed and the
		// log flushed, none of those may decide whether the process ends; a closed window with a
		// process still alive is the failure mode this closes.
		Log.FlushSync();
		Environment.Exit(exit);
		return exit;
	}

	private static bool IsListIslandsCommand(string[] args) =>
		args.Length > 0 && (string.Equals(args[0], "--list-islands", StringComparison.OrdinalIgnoreCase) || string.Equals(args[0], "--islands", StringComparison.OrdinalIgnoreCase));

	private static int ListIslandsCommand(string[] args)
	{
		// Enumerated from the game's own RDA index. No island name is hardcoded anywhere.
		string folder = args.Length > 1 ? args[1] : GameFolderFromEnvironment();
		return ListIslands(folder);
	}

	private static int ScanPlacementsCommand(string[] args)
	{
		// One process for the whole population: the game index is opened once and every island is
		// resolved in turn (a process per island re-read the index each time and opened a window each).
		string filter = args.Length > 1 ? args[1] : "";
		string exclude = args.Length > 2 ? args[2] : "";
		// The install is normally the detected one (GameInstallLocator.Find() defaults to Anno 1800);
		// an explicit folder as the fourth argument lets the same one-process gate run the Anno 117
		// population, which the per-island render smoke covers separately.
		string folder = args.Length > 3 ? args[3] : GameFolderFromEnvironment();
		// A WinExe has no console of its own: print into the terminal that started it.
		if (!Console.IsOutputRedirected && AttachConsole(AttachParentProcess))
		{
			Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
		}
		return PlacementCsv.ScanAll(folder, filter, exclude);
	}

	/// <summary>Lists the games this build can open and the install each was found at (or NOT FOUND).</summary>
	private static int ListGames()
	{
		IReadOnlyList<GameInstall> installed = GameInstallLocator.Installed();
		Console.WriteLine($"games  {GameProfiles.All.Count} in this build, {installed.Count} installed on this machine");
		foreach (GameProfile profile in GameProfiles.All)
		{
			GameInstall? install = installed.FirstOrDefault(found => found.Profile == profile);
			Console.WriteLine(install == null
				? $"  {profile.DisplayName,-26} NOT FOUND  (looked through ANNO{(profile.Id == GameId.Anno1800 ? "1800" : "117")}_DIR, the saved choice, Steam, Ubisoft Connect, Epic)"
				: $"  {profile.DisplayName,-26} {install.ArchiveFolder}  executable {install.Executable ?? "NOT FOUND"}");
		}
		return installed.Count == 0 ? 1 : 0;
	}

	private static void AttachLogging(string[] args)
	{
		if (!Console.IsOutputRedirected)
		{
			AttachConsole(AttachParentProcess);
		}
		// One-shot commands print and exit: they are batch runs and must not open a log window (a scan
		// over 300 islands opened one empty window per island). The interactive viewer is one window:
		// the engine log goes to the file and the in-scene panel unless --log-window asks for a console.
		bool batch = args.Any(a => BatchFlags.Contains(a, StringComparer.OrdinalIgnoreCase));
		bool consoleWindow = args.Any(a => string.Equals(a, "--log-window", StringComparison.OrdinalIgnoreCase));
		DebugLog.ConsoleWindowStyler = Win32Window.ApplyDarkTitle;
		DebugLog.Attach(!batch, consoleWindow);
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
	}

	/// <summary>The --dump / --dds / --dds-png file probes; false when <paramref name="args"/> is none of them.</summary>
	private static bool TryRunFileCommand(string[] args, out int exitCode)
	{
		if (args.Length >= 3 && string.Equals(args[0], "--dump", StringComparison.OrdinalIgnoreCase))
		{
			exitCode = DumpFile(Path.GetFullPath(args[1]), args[2], args.Length > 3 ? args[3] : null);
			return true;
		}
		if (args.Length >= 3 && string.Equals(args[0], "--dds", StringComparison.OrdinalIgnoreCase))
		{
			exitCode = DdsProbe(Path.GetFullPath(args[1]), args[2], null);
			return true;
		}
		if (args.Length >= 4 && string.Equals(args[0], "--dds-png", StringComparison.OrdinalIgnoreCase))
		{
			exitCode = DdsProbe(Path.GetFullPath(args[1]), args[2], args[3]);
			return true;
		}
		exitCode = 0;
		return false;
	}

	private static bool TryParseOptions(string[] args, out Options options)
	{
		try
		{
			options = Options.Parse(args);
		}
		catch (Exception ex)
		{
			Console.WriteLine($"usage: IslandViewer [<gameFolder>|--game 1800|117] [<islandStem>] [--screenshot <path.png>] [--size WxH] [--dump-height-pages <dir>] [--probe] [--software] [--failure-markers] [--eye-adaptation] [--quality 0..4|Low..UltraHigh] [--wpf]");
			Console.WriteLine(@"       (only <gameFolder>\maindata is read; there is no package mode; with no island the");
			Console.WriteLine(@"        first island in <gameFolder>\maindata\file.db is used; --list-islands lists them)");
			Console.WriteLine(ex.Message);
			options = null!;
			return false;
		}
		return true;
	}
}

