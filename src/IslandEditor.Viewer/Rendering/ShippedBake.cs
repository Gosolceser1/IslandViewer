using System.Text;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// Step 1 of replacing the hand-written terrain bake with the game's: load the shipped bake and
/// compression shaders out of <c>maindata</c> and report their real DXBC binding tables.
///
/// This probe only reads and reflects; it creates no pipeline. It exists so the binding contract is
/// printed from the shipped bytes before any PSO is built, and so a wrong assumption shows up as a
/// printed mismatch instead of a silently broken bake.
/// </summary>
internal static class ShippedBake
{
	/// <summary>Entry points the bake pipeline needs, in pipeline order.</summary>
	private static readonly string[] EntryPoints =
	[
		"vs_max",
		"psBakeSplat",
		"psBakeGritSplat",
		"psGenerateMip",
		"csCompressBC1",
		"csCompressBC4",
	];

	/// <summary>Runs the probe when <c>ISLAND_SHIPPED_BAKE=1</c>; returns false otherwise.</summary>
	public static bool ProbeIfRequested(string? gameFolder)
	{
		if (Environment.GetEnvironmentVariable("ISLAND_SHIPPED_BAKE") != "1" || gameFolder == null)
		{
			return false;
		}
		Probe(gameFolder);
		return true;
	}

	private static void Probe(string gameFolder)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		TracedGameDataSource source = new(new ArchiveGameDataSource(index, reader));
		string cache = Path.Combine(Path.GetTempPath(), "IslandEditor", "fxo-bake.tsv");

		IReadOnlyList<FxoCatalog.Match> matches = FxoCatalog.Locate(
			source.Paths,
			path => source.Read(path),
			EntryPoints,
			cache,
			scanned => Console.WriteLine($"shippedbake  scanned {scanned} .fxo"));

		// Entry names repeat across effects (`vs_max` exists in 480 of them), so the vertex stage is
		// only meaningful when it comes from the same .fxo as the pixel stage it is paired with.
		FxoCatalog.Match? pixel = matches.FirstOrDefault(m => m.EntryPoint == "psBakeSplat");
		if (pixel != null)
		{
			FxoEffectFile effect = FxoEffect.Read(source.Read(pixel.Path));
			Console.WriteLine($"shippedbake  bake effect {pixel.Path} carries {effect.Shaders.Count} compiled shader(s):");
			foreach (FxoShader shader in effect.Shaders)
			{
				Console.WriteLine($"shippedbake    {shader.Stage,-8} {shader.EntryPoint,-28} {shader.Dxbc?.Length ?? 0,7:N0} B");
				if (shader.Dxbc != null && (shader.EntryPoint == "vs_max" || shader.EntryPoint == "psBakeSplat"))
				{
					(IReadOnlyList<DxbcShader.ConstantBuffer> b, IReadOnlyList<DxbcShader.Binding> bind) = DxbcShader.ReadBindings(shader.Dxbc);
					foreach (DxbcShader.ConstantBuffer buffer in b)
					{
						Console.WriteLine($"shippedbake      cbuffer {buffer.Name,-28} {buffer.Size,6:N0} B");
					}
					foreach (DxbcShader.Binding binding in bind)
					{
						Console.WriteLine($"shippedbake      {binding.Kind,-9} {binding.Name,-28} slot {binding.BindPoint} count {binding.BindCount}");
					}
				}
			}
		}

		foreach (string entry in EntryPoints)
		{
			FxoCatalog.Match[] found = matches.Where(m => m.EntryPoint == entry).ToArray();
			if (found.Length == 0)
			{
				Console.WriteLine($"NOT FOUND  shippedbake: no shipped .fxo carries '{entry}'");
				continue;
			}
			FxoCatalog.Match first = found[0];
			byte[] dxbc = FxoCatalog.Load(path => source.Read(path), first, cache);
			(IReadOnlyList<DxbcShader.ConstantBuffer> buffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(dxbc);
			Console.WriteLine($"shippedbake  {entry,-18} {dxbc.Length,7:N0} B  {found.Length} variant(s)  {buffers.Count} cbuffer(s), {bindings.Count} binding(s)");
			foreach (DxbcShader.ConstantBuffer buffer in buffers)
			{
				Console.WriteLine($"shippedbake    cbuffer {buffer.Name,-32} {buffer.Size,6:N0} B");
			}
			foreach (DxbcShader.Binding binding in bindings)
			{
				Console.WriteLine($"shippedbake    {binding.Kind,-10} {binding.Name,-32} slot {binding.BindPoint} count {binding.BindCount}");
			}
		}
	}
}
