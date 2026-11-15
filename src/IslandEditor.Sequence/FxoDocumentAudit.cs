using System.Globalization;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --fxo-audit &lt;gameFolder&gt; &lt;csv&gt;</c>: reads every shipped Anno 1800 <c>.fxo</c> with
/// <see cref="FxoDocument"/> and checks each one against itself. No sample: a file that fails is listed.
/// </summary>
public static class FxoDocumentAudit
{
	public static int Run(string gameFolder, string csvPath)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		using GameFileDatabase database = GameFileDatabase.Open(Directory.Exists(maindata) ? maindata : gameFolder);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		string[] files = source.Paths.Where(path => path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase)).ToArray();

		// hash2 of data/shaders/cache/<hash1>_<hash2>_<hash3>.fxo is the MD5 of the effect's shipped .fx bytes
		// (docs/anno1800/engine/ENGINE-SHADER-CACHE-KEY.md).
		Dictionary<string, string> effectOfHash = new(StringComparer.OrdinalIgnoreCase);
		foreach (string fx in source.Paths.Where(path => path.EndsWith(".fx", StringComparison.OrdinalIgnoreCase) && path.StartsWith("data/shaders/fx/", StringComparison.OrdinalIgnoreCase)))
		{
			effectOfHash[Convert.ToHexString(System.Security.Cryptography.MD5.HashData(source.Read(fx)))] = Path.GetFileNameWithoutExtension(fx);
		}
		SortedDictionary<string, (int Files, HashSet<string> Locals, HashSet<string> Globals)> families = new(StringComparer.Ordinal);
		using StreamWriter variants = new(Path.ChangeExtension(csvPath, ".variants.tsv"));
		variants.WriteLine("path\teffect\tglobals\tlocals");
		int descriptions = 0;
		int failed = 0;
		int done = 0;
		long techniques = 0;
		long passes = 0;
		long parameters = 0;
		long ranges = 0;
		long withRootSignature = 0;
		SortedDictionary<string, long> parameterTypes = new(StringComparer.Ordinal);
		using StreamWriter csv = new(csvPath);
		csv.WriteLine("path,status,detail");
		foreach (string path in files)
		{
			List<string> problems = [];
			try
			{
				byte[] bytes = source.Read(path);
				FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
				// The DXBC side read by FxoEffect: every pass shader must resolve to a compiled blob by name.
				FxoEffectFile bytecode = FxoEffect.Read(bytes);
				HashSet<string> shaders = new(document.ShaderNames, StringComparer.Ordinal);
				HashSet<string> blocks = new(document.StateBlockNames, StringComparer.Ordinal);
				string hash2 = Path.GetFileNameWithoutExtension(path).Split('_')[1];
				string effect = effectOfHash.GetValueOrDefault(hash2, "(no shipped .fx) " + hash2);
				string globals = string.Join(';', document.GlobalDefines);
				string locals = string.Join(';', document.LocalDefines);
				variants.WriteLine($"{path}\t{effect}\t{globals}\t{locals}");
				if (!families.TryGetValue(effect, out var family))
				{
					family = (0, new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));
				}
				family.Locals.Add(locals);
				family.Globals.Add(globals);
				families[effect] = (family.Files + 1, family.Locals, family.Globals);
				if (document.Techniques.Count == 0)
				{
					if (document.ShaderNames.Count == 0)
					{
						// ENGINE-SHADER-CACHE-KEY.md: 18 bytecode-less families of 96 description-only containers.
						descriptions++;
					}
					else
					{
						problems.Add("shaders but no technique");
					}
				}
				foreach (FxoTechnique technique in document.Techniques)
				{
					techniques++;
					withRootSignature += technique.RootSignature != null ? 1 : 0;
					foreach (FxoPass pass in technique.Passes)
					{
						passes++;
						foreach (string shader in new[] { pass.VertexShader, pass.PixelShader, pass.GeometryShader, pass.ComputeShader })
						{
							if (shader.Length > 0 && !shaders.Contains(shader))
							{
								problems.Add($"{technique.Name}: shader {shader} is not in Shaders");
							}
							else if (shader.Length > 0 && bytecode.Find(shader) == null)
							{
								problems.Add($"{technique.Name}: shader {shader} has no DXBC blob under that name (FxoEffect)");
							}
						}
						foreach (string block in pass.StateBlocks)
						{
							if (block.Length > 0 && !blocks.Contains(block))
							{
								problems.Add($"{technique.Name}: state block {block} is not in RenderStateBlocks");
							}
						}
					}
					foreach (FxoRootParameter parameter in technique.Parameters)
					{
						parameters++;
						ranges += parameter.Ranges.Count;
						string key = parameter.Raw.ContainsKey("TableType") ? $"Type {parameter.Type} table" : $"Type {parameter.Type}";
						parameterTypes[key] = parameterTypes.GetValueOrDefault(key) + 1;
						if (parameter.RangeBytes != parameter.RangeCount * FxoDocument.RangeStride)
						{
							problems.Add($"{technique.Name}: RangeCount {parameter.RangeCount} but {parameter.RangeBytes} range bytes");
						}
					}
				}
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				problems.Add($"{exception.GetType().Name}: {exception.Message}");
			}
			if (problems.Count > 0)
			{
				failed++;
				csv.WriteLine($"{path},FAIL,\"{problems[0].Replace('"', '\'')}\" ({problems.Count} problem(s))");
			}
			if (++done % 5000 == 0)
			{
				Console.WriteLine($"fxo-audit {done:N0}/{files.Length:N0}, {failed:N0} failed");
				csv.Flush();
			}
		}
		Console.WriteLine($"fxo-audit {files.Length - failed:N0}/{files.Length:N0} PASS ({descriptions:N0} of them description-only, no shaders), {failed:N0} FAIL -> {csvPath}");
		foreach (var pair in families)
		{
			Console.WriteLine($"fxo-family {pair.Key}\tfiles {pair.Value.Files}\tlocal sets {pair.Value.Locals.Count}\tglobal sets {pair.Value.Globals.Count}");
		}
		Console.WriteLine($"fxo-audit {techniques:N0} technique(s), {withRootSignature:N0} with a root signature, {passes:N0} pass(es), {parameters:N0} root parameter(s), {ranges:N0} descriptor range(s)");
		Console.WriteLine("fxo-audit root parameters: " + string.Join(", ", parameterTypes.Select(pair => $"{pair.Key}: {pair.Value:N0}")));
		return failed == 0 ? 0 : 1;
	}
}
