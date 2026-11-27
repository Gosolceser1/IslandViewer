// Anno1800Shim.cs — starts the real Anno 1800 executable under RenderDoc.
//
// The game is launched by Steam as <game>\Bin\Win64\Anno1800.exe, which is actually a thin
// launcher stub: it starts UbisoftGameLauncher, which starts the real game. RenderDoc can only
// hook a process before it initialises D3D12, so the real game must be created *by RenderDoc*.
//
// Install: rename the shipped Anno1800.exe to Anno1800.real.exe, compile this file as Anno1800.exe,
// and place it beside the real one. Steam then starts the shim, which starts
// `renderdoccmd capture ... Anno1800.real.exe <original arguments>`. Every argument Steam passed to
// the stub is forwarded unchanged.
//
// Restore: delete this shim and rename Anno1800.real.exe back to Anno1800.exe.

using System;
using System.Diagnostics;
using System.IO;
using System.Text;

internal static class Anno1800Shim
{
	private const string RenderDocCommand = @"C:\Program Files\RenderDoc\renderdoccmd.exe";
	private const string CaptureDirectory = @"C:\Users\vadim\Desktop\IslandEditor-Old-data\anno1800-water-captures";

	private static string Quote(string value)
	{
		return "\"" + value.Replace("\"", "\\\"") + "\"";
	}

	private static void Log(string message)
	{
		try
		{
			Directory.CreateDirectory(CaptureDirectory);
			File.AppendAllText(Path.Combine(CaptureDirectory, "shim.log"),
				DateTime.Now.ToString("o") + " " + message + Environment.NewLine);
		}
		catch (Exception)
		{
			// A log failure must never stop the game from starting.
		}
	}

	private static int Main(string[] args)
	{
		string shim = typeof(Anno1800Shim).Assembly.Location;
		string directory = Path.GetDirectoryName(shim);
		string real = Path.Combine(directory, "Anno1800.real.exe");
		Log("shim started; real=" + real + " cwd=" + Environment.CurrentDirectory);

		StringBuilder command = new StringBuilder();
		command.Append("capture --opt-hook-children -w");
		command.Append(" -c " + Quote(Path.Combine(CaptureDirectory, "anno1800_water")));
		command.Append(" -d " + Quote(directory));
		command.Append(" " + Quote(real));
		foreach (string argument in args)
		{
			command.Append(" " + Quote(argument));
		}

		Log("renderdoccmd " + command);
		try
		{
			ProcessStartInfo startInfo = new ProcessStartInfo
			{
				FileName = RenderDocCommand,
				Arguments = command.ToString(),
				UseShellExecute = false,
				WorkingDirectory = Environment.CurrentDirectory,
			};
			Process process = Process.Start(startInfo);
			process.WaitForExit();
			Log("renderdoccmd exited " + process.ExitCode);
			return process.ExitCode;
		}
		catch (Exception exception)
		{
			Log("renderdoccmd failed: " + exception);
			return 1;
		}
	}
}
