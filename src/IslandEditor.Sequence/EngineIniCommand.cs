using IslandEditor.Core.Games;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --engine-ini [path]</c>: prints the engine.ini the engine wrote, or
/// <see cref="EngineIni.DefaultPath"/> when no path is given. A missing or unreadable file prints
/// NOT FOUND and returns 2.
/// </summary>
internal static class EngineIniCommand
{
	/// <summary>Runs the command. <paramref name="args"/>[0] is <c>--engine-ini</c>.</summary>
	internal static int Run(string[] args)
	{
		return DumpEngineIni(args.Length > 1 ? args[1] : EngineIni.DefaultPath);
	}

	private static int DumpEngineIni(string path)
	{
		string full = Path.GetFullPath(path);
		EngineIni? ini = EngineIni.Load(full);
		if (ini == null)
		{
			Console.WriteLine($"NOT FOUND  engine.ini  {full}");
			return 2;
		}
		foreach (string line in ini.Describe())
		{
			Console.WriteLine(line);
		}
		return 0;
	}
}
