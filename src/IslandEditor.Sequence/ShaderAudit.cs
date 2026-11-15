using System.Globalization;
using System.Text;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --shader-audit &lt;gameFolder&gt; [entryPoint ...] [--csv &lt;path&gt;]</c>:
/// answers one question with the shipped bytes — does the game ship a compiled shader for this
/// entry point, and in which <c>.fxo</c>? Nothing is compiled or inferred here; the records come
/// from <see cref="FxoEffect"/>.
/// </summary>
public static class ShaderAudit
{
	public static int Run(string gameFolder, string? csv, IReadOnlyList<string> entryPoints)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);

		string cachePath = Path.Combine(Path.GetTempPath(), "IslandEditor", "fxo-catalog.tsv");
		Console.WriteLine($"shaders  looking for {entryPoints.Count} entry point(s) over {source.Paths.Count(path => path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase))} shipped .fxo file(s); index {cachePath}");
		IReadOnlyList<FxoCatalog.Match> matches = FxoCatalog.Locate(
			source.Paths,
			path => source.Read(path),
			entryPoints,
			cachePath,
			scanned => Console.WriteLine($"shaders  scanned {scanned} .fxo file(s)"));

		StringWriter report = new();
		report.WriteLine("entry\tfxo\tbytes");
		foreach (string entry in entryPoints)
		{
			FxoCatalog.Match[] found = matches.Where(m => m.EntryPoint == entry).ToArray();
			if (found.Length == 0)
			{
				report.WriteLine($"{entry}\tNOT FOUND\t0");
				Console.WriteLine($"shaders  {entry}: NOT FOUND — no shipped .fxo carries this entry point");
				continue;
			}
			Console.WriteLine($"shaders  {entry}: {found.Length} shipped variant(s), {found.Sum(m => m.Size):N0} B of bytecode");
			FxoCatalog.Match first = found[0];
			report.WriteLine($"{entry}\t{first.Path}\t{first.Size}");
			FxoEffectFile effect = FxoEffect.Read(source.Read(first.Path));
			Console.WriteLine($"shaders    {first.Path}");
			Console.WriteLine($"shaders    defines: {string.Join(", ", effect.Defines.Select(pair => $"{pair.Key}={pair.Value}"))}");
			foreach (FxoShader shader in effect.Shaders.Where(s => s.Dxbc != null))
			{
				Console.WriteLine($"shaders      {shader.Stage,-8} {shader.EntryPoint,-32} {shader.Dxbc!.Length,8:N0} B");
			}
			FxoShader? requested = effect.Find(entry);
			if (requested?.Dxbc != null)
			{
				(IReadOnlyList<DxbcShader.ConstantBuffer> buffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(requested.Dxbc);
				Console.WriteLine($"shaders    {entry} binds {buffers.Count} constant buffer(s) and {bindings.Count} resource(s):");
				foreach (DxbcShader.ConstantBuffer buffer in buffers)
				{
					Console.WriteLine($"shaders      cbuffer {buffer.Name,-32} {buffer.Size,6:N0} B");
				}
				foreach (DxbcShader.Binding binding in bindings)
				{
					Console.WriteLine($"shaders      {binding.Kind,-10} {binding.Name,-32} slot {binding.BindPoint} count {binding.BindCount}");
				}
			}
		}

		if (csv != null)
		{
			File.WriteAllText(csv, report.ToString(), Encoding.UTF8);
			Console.WriteLine($"shaders  report -> {csv}");
		}
		return matches.Count > 0 ? 0 : 1;
	}
}
