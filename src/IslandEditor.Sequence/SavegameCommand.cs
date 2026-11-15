namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --save &lt;path to .a7s&gt;</c>: lists the savegame's container blocks. A short
/// invocation prints its own usage line and returns 2; a missing file prints NOT FOUND and returns 2.
/// </summary>
internal static class SavegameCommand
{
	/// <summary>Runs the command. <paramref name="args"/>[0] is <c>--save</c>.</summary>
	internal static int Run(string[] args)
	{
		if (args.Length < 2)
		{
			Console.WriteLine("usage: SequenceCore --save <path to .a7s>");
			return 2;
		}
		return DumpSavegame(Path.GetFullPath(args[1]));
	}

	private static int DumpSavegame(string path)
	{
		if (!File.Exists(path))
		{
			Console.WriteLine($"NOT FOUND  {path}");
			return 2;
		}
		IslandEditor.Formats.Savegame.SavegameContainer container = IslandEditor.Formats.Savegame.SavegameContainer.Open(path);
		Console.WriteLine($"savegame  {Path.GetFileName(path)}  {container.Blocks.Count} block(s)");
		foreach (IslandEditor.Formats.Savegame.SavegameBlock block in container.Blocks)
		{
			string head = block.Payload is { Length: >= 16 } p
				? string.Join(' ', Array.ConvertAll(p[..16], b => b.ToString("x2")))
				: "(none)";
			Console.WriteLine(
				$"  block {block.Index,2}  header {block.HeaderOffset,10:N0}  data {block.DataOffset,10:N0}  "
				+ $"payload {block.PayloadBytes,10:N0} B  document {block.LooksLikeDocument}  head {head}");
		}
		return 0;
	}
}
