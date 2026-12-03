using IslandEditor.Core.Games;

namespace IslandEditor.Sequence.Discovery;

/// <summary>
/// <c>SequenceCore --resolve &lt;gameFolder&gt; &lt;texturePath&gt; [Texture]</c> — the resolver stage as a debugger: prints
/// every rule <see cref="EngineTextureResolver"/> applies to one request against this install's engine index
/// (through <see cref="AssetRegistry"/>), for the engine.ini <c>Texture</c> option (0 Low, 1 Medium, 2 High;
/// default 2). Quality index = 2 − Texture (Anno 1800 <c>sub_141c35170</c>).
/// </summary>
public static class ResolveCommand
{
	public static int Run(string gameFolder, string path, string? textureOption)
	{
		GameInstall install = GameInstall.Detect(gameFolder);
		using AssetRegistry registry = AssetRegistry.Open(install);
		int texture = int.TryParse(textureOption, out int parsed) && parsed is >= 0 and <= 2 ? parsed : 2;
		TextureResolution resolution = EngineTextureResolver.Resolve(install.Profile.Id, path, registry.Contains, 2 - texture);
		Console.WriteLine($"resolve  game        {install.Profile.Id}");
		Console.WriteLine($"resolve  requested   {resolution.Requested}");
		Console.WriteLine($"resolve  normalized  {resolution.Normalized}");
		Console.WriteLine($"resolve  Texture     {texture} -> quality index {2 - texture}");
		Console.WriteLine($"resolve  status      {resolution.Status}");
		Console.WriteLine($"resolve  slices      [{string.Join(",", resolution.SlicesPresent)}]");
		Console.WriteLine($"resolve  opens       {resolution.Path ?? "(nothing)"}");
		Console.WriteLine($"resolve  rule        {resolution.Trace}");
		if (resolution.Path != null && registry.TryGet(resolution.Path, out AssetRecord record))
		{
			Console.WriteLine($"resolve  file        archive {record.Archive}, {record.Size:N0} B, stored {record.StoredSize:N0} B, flags {record.Flags}");
		}
		return resolution.Found ? 0 : 1;
	}
}
