using System.Globalization;
using System.Text;
using IslandEditor.Formats.Archive;

namespace ShaderAudit;

// Decodes the game's compiled effects (.fxo) and the shader blobs inside them.
//
// An .fxo is a FileDB v3 document: EffectFile -> GlobalDefines / LocalDefines / Shaders /
// RenderStateBlocks / ConstantBuffers / Techniques / RootSignature. Each shader node carries
// SourceHash, ByteCodeSize and ByteCode (DXBC). The bytecode is disassembled with the Microsoft
// tools (fxc /dumpbin, dxc -dumpbin), so the output is the compiler's own assembly, not a guess.
internal static class Program
{
	private static int Main(string[] args)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		if (args.Length == 0)
		{
			Usage();
			return 2;
		}

		// ShaderAudit --file <effect.fxo> --dump <outDir>
		if (args.Length >= 4 && string.Equals(args[0], "--file", StringComparison.OrdinalIgnoreCase) && string.Equals(args[2], "--dump", StringComparison.OrdinalIgnoreCase))
		{
			EffectFile local = EffectFile.Read(File.ReadAllBytes(Path.GetFullPath(args[1])), args[1]);
			return Dump(local, Path.GetFullPath(args[3]));
		}

		string gameFolder = Path.GetFullPath(args[0]);
		string maindata;
		try
		{
			maindata = MaindataFolder(gameFolder);
		}
		catch (DirectoryNotFoundException ex)
		{
			Console.Error.WriteLine("error: " + ex.Message);
			return 2;
		}

		// ShaderAudit <gameFolder> --dump <index/path> <outDir>
		if (args.Length >= 4 && string.Equals(args[1], "--dump", StringComparison.OrdinalIgnoreCase))
		{
			using GameFileDatabase database = GameFileDatabase.Open(maindata);
			RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
			using RdaFileSystemReader reader = index.OpenReader();
			if (!index.TryFind(args[2], out RdaFileSystemEntry entry))
			{
				Console.WriteLine($"NOT FOUND  {args[2]}");
				return 1;
			}
			EffectFile effect = EffectFile.Read(reader.Read(entry), entry.Path);
			return Dump(effect, Path.GetFullPath(args[3]));
		}

		// ShaderAudit <gameFolder> --catalog [--limit N] [--out file]
		int limit = 0;
		string? outPath = null;
		for (int i = 1; i < args.Length; i++)
		{
			if (string.Equals(args[i], "--limit", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
			{
				limit = int.Parse(args[++i], CultureInfo.InvariantCulture);
			}
			else if (string.Equals(args[i], "--out", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
			{
				outPath = args[++i];
			}
		}
		return Catalog(maindata, limit, outPath);
	}

	// Resolves <gameFolder>\maindata explicitly. The old code silently retried with the game folder
	// itself, so a mistyped path opened whatever file.db happened to sit there, or none. Both
	// candidates are named in the error, and the fallback is printed instead of being taken quietly.
	private static string MaindataFolder(string gameFolder)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (Directory.Exists(maindata))
		{
			return maindata;
		}
		string flat = Path.Combine(gameFolder, "file.db");
		if (File.Exists(flat))
		{
			Console.Error.WriteLine($"note: no maindata subfolder under '{gameFolder}'; using the folder itself as maindata");
			return gameFolder;
		}
		throw new DirectoryNotFoundException($"no maindata under '{gameFolder}': neither '{maindata}' nor '{flat}' exists");
	}

	private static int Catalog(string maindata, int limit, string? outPath)
	{
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();

		StringBuilder report = new();
		report.AppendLine("# Compiled effects (.fxo)");
		report.AppendLine();
		report.AppendLine("| effect | shaders | bytecode | stages | defines | nodes |");
		report.AppendLine("|---|---:|---:|---|---:|---:|");
		int count = 0;
		int failed = 0;
		foreach (RdaFileSystemEntry entry in index.Files.Where(file => file.Path.StartsWith("data/shaders/cache/", StringComparison.OrdinalIgnoreCase) && file.Path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase)))
		{
			if (limit > 0 && count >= limit)
			{
				break;
			}
			EffectFile effect;
			try
			{
				effect = EffectFile.Read(reader.Read(entry), entry.Path);
			}
			catch
			{
				failed++;
				continue;
			}
			string name = Path.GetFileNameWithoutExtension(entry.Path);
			report.AppendLine($"| `{name}` | {effect.Shaders.Count} | {effect.ByteCodeBytes:N0} | {effect.Stages} | {effect.Defines.Count} | {effect.Nodes.Count} |");
			count++;
		}
		report.AppendLine();
		report.AppendLine($"Decoded {count:N0} effect(s), {failed:N0} unreadable.");
		string text = report.ToString();
		if (outPath != null)
		{
			File.WriteAllText(outPath, text);
			Console.WriteLine($"{count:N0} effect(s) -> {outPath}");
		}
		else
		{
			Console.Write(text);
		}
		return failed == 0 ? 0 : 1;
	}

	private static int Dump(EffectFile effect, string outDir)
	{
		Directory.CreateDirectory(outDir);
		StringBuilder text = new();
		text.AppendLine($"source     {effect.Source}");
		text.AppendLine($"shaders    {effect.Shaders.Count}");
		text.AppendLine($"bytecode   {effect.ByteCodeBytes:N0} B");
		text.AppendLine($"stages     {effect.Stages}");
		text.AppendLine($"defines    {effect.Defines.Count}");
		text.AppendLine($"nodes      {effect.Nodes.Count}");
		text.AppendLine();
		text.AppendLine("## defines");
		foreach (EffectDefine define in effect.Defines)
		{
			text.AppendLine(define.Value == null ? $"  {define.Name}" : $"  {define.Name} = {define.Value}");
		}
		text.AppendLine();
		text.AppendLine("## shaders");
		foreach (EffectShader shader in effect.Shaders)
		{
			text.AppendLine($"  [{shader.Index:D2}] {shader.Name,-24} stage {shader.Stage}  bytecode {shader.ByteCode.Length:N0} B  source {shader.SourceHash:x16}");
		}
		text.AppendLine();
		text.AppendLine("## tree");
		foreach (string line in effect.Document.Describe())
		{
			text.AppendLine("  " + line);
		}
		File.WriteAllText(Path.Combine(outDir, "effect.txt"), text.ToString());

		string shaderDir = Path.Combine(outDir, "shaders");
		Directory.CreateDirectory(shaderDir);
		int disassembled = 0;
		foreach (EffectShader shader in effect.Shaders)
		{
			string baseName = $"{shader.Index:D2}_{Sanitize(shader.Name)}";
			File.WriteAllBytes(Path.Combine(shaderDir, baseName + ".dxbc"), shader.ByteCode);
			if (Disassembler.Disassemble(shader.ByteCode, Path.Combine(shaderDir, baseName + ".asm")) != null)
			{
				disassembled++;
			}
		}
		Console.WriteLine($"{effect.Source}");
		Console.WriteLine($"  {effect.Shaders.Count} shader(s), {effect.ByteCodeBytes:N0} B bytecode, {effect.Defines.Count} define(s)");
		Console.WriteLine($"  disassembled {disassembled}/{effect.Shaders.Count} with {(Disassembler.Fxc == null && Disassembler.Dxc == null ? "no fxc/dxc found" : "fxc/dxc")}");
		Console.WriteLine($"  -> {outDir}");
		return 0;
	}

	private static string Sanitize(string name)
	{
		char[] invalid = Path.GetInvalidFileNameChars();
		StringBuilder builder = new(name.Length);
		foreach (char c in name)
		{
			builder.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
		}
		return builder.ToString();
	}

	private static void Usage()
	{
		Console.WriteLine("usage: ShaderAudit <gameFolder> --catalog [--limit N] [--out report.md]");
		Console.WriteLine("       ShaderAudit <gameFolder> --dump <index/path.fxo> <outDir>");
		Console.WriteLine("       ShaderAudit --file <effect.fxo> --dump <outDir>");
	}
}
