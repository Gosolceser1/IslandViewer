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
	/// <summary>The install on this machine (<see cref="GameInstallLocator"/>), or "" when none was found.</summary>
	private static string GameFolderFromEnvironment() => GameInstallLocator.Find() ?? "";

	/// <summary>
	/// Lists every island the game ships, read from the engine's own island documents: one
	/// <c>.a7minfo</c> per island, parsed with the FileDB reader (<see cref="IslandCatalog"/>). The
	/// container path, the map grid and the editor document version are fields of that document, not
	/// a path guess; the order is the order the index ships them, not a name sort.
	/// </summary>
	private static int ListIslands(string gameFolder)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			Console.WriteLine($"NOT FOUND  {maindata}");
			return 2;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		GameInstall install = GameInstall.Detect(gameFolder);
		// The shipped template role labels (IslandLabel) are read from the same session templates the
		// ambient clock uses; they name the campaign stage without any typed table.
		IslandRoleIndex.Load(SessionDayTime.For(source, install.Profile));
		// The FileDB library writes its own "BBDocument loaded" chatter to Console.Out from inside the
		// reader. This command runs before DebugLog.Attach, so that noise would land in the island list;
		// filter it here with the same rule the log sink uses.
		TextWriter stdout = Console.Out;
		Console.SetOut(new DebugLog.NoiseFilterWriter(stdout));
		IslandCatalog.Catalog catalog;
		try
		{
			catalog = IslandCatalog.Read(source, install.Profile);
		}
		finally
		{
			Console.SetOut(stdout);
		}
		// `data/sessions/_benchmark/...` is the engine's benchmark fixture, not a session island: it
		// has no Terrain/MinMeshLevel and no HasMeshArray, and the reader reports both as missing.
		// Keep it out of the playable list, but do not hide it from an explicit request.
		int benchmark = catalog.Entries.Count(entry => entry.InfoPath.Contains("/_benchmark/", StringComparison.OrdinalIgnoreCase));
		int playable = catalog.Entries.Count - benchmark;
		Console.WriteLine(
			$"islands  {playable:N0}  from the shipped .a7minfo documents in {maindata}" +
			(benchmark > 0 ? $"  ({benchmark:N0} _benchmark fixture(s) excluded; not session islands)" : "") +
			(catalog.Unreadable > 0 ? $"  {catalog.Unreadable:N0} unreadable" : "") +
			(catalog.WithoutContainer > 0 ? $"  {catalog.WithoutContainer:N0} island container(s) without an .a7minfo record" : ""));
		foreach (IslandCatalog.Entry entry in catalog.Entries)
		{
			if (entry.InfoPath.Contains("/_benchmark/", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			string region = IslandRoleIndex.Region(entry);
			string role = IslandRoleIndex.Text(entry);
			string tags = (region.Length > 0 ? $"   [{region}]" : "") + (role.Length > 0 ? $"   [{role}]" : "");
			Console.WriteLine($"  {entry.Name,-34} MapSize {entry.MapSizeX}x{entry.MapSizeY} WS  active grid {entry.ActiveGridX}x{entry.ActiveGridY}  active rect {entry.ActiveMapRect.Left},{entry.ActiveMapRect.Top}..{entry.ActiveMapRect.Right},{entry.ActiveMapRect.Bottom}  editor v{entry.EditorFileVersion}  {entry.InfoPath}{tags}");
		}
		reader.Dispose();
		return catalog.Unreadable == 0 && catalog.WithoutContainer == 0 ? 0 : 1;
	}

	/// <summary>Reads one game path through the index; diagnostic only, never writes into the repo.</summary>
	private static int DumpFile(string gameFolder, string gamePath, string? output)	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		if (!index.TryFind(gamePath, out RdaFileSystemEntry entry))
		{
			Console.WriteLine($"NOT FOUND  {gamePath}");
			return 1;
		}
		byte[] bytes = reader.Read(entry);
		if (output != null)
		{
			File.WriteAllBytes(output, bytes);
			Console.WriteLine($"{bytes.Length:N0} B  ->  {output}");
		}
		else
		{
			Console.Out.Write(System.Text.Encoding.UTF8.GetString(bytes));
		}
		return 0;
	}

	/// <summary>Prints a DDS page's header, decoded format and mean colour.</summary>
	private static int DdsProbe(string gameFolder, string gamePath, string? png)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		if (!index.TryFind(gamePath, out RdaFileSystemEntry entry))
		{
			Console.WriteLine($"NOT FOUND  {gamePath}");
			return 1;
		}
		byte[] bytes = reader.Read(entry);
		DdsImage? image = DdsTexture.Decode(bytes, out string error);
		if (image == null && error.StartsWith("unsupported format", StringComparison.Ordinal))
		{
			// Same fallback the prop texture path uses: the shipped BC7/BC6H pages decode through
			// D3D12 (GpuTextureDecode), not the CPU block decoder.
			image = GpuTextureDecode.Decode(bytes, out string gpuError);
			if (image == null)
			{
				error = gpuError;
			}
		}
		if (image == null)
		{
			Console.WriteLine($"NOT FOUND  {gamePath}: {error}");
			return 1;
		}
		long r = 0, g = 0, b = 0;
		int count = image.Width * image.Height;
		for (int i = 0; i < count; i++)
		{
			r += image.Rgba[i * 4];
			g += image.Rgba[i * 4 + 1];
			b += image.Rgba[i * 4 + 2];
		}
		Console.WriteLine($"{gamePath}  {image.Width}x{image.Height}  {image.Format}  mean ({r / (double)count / 255:0.###}, {g / (double)count / 255:0.###}, {b / (double)count / 255:0.###})");
		if (png != null)
		{
			PngWriter.Write(png, image.Width, image.Height, image.Rgba);
			Console.WriteLine($"-> {png}");
		}
		return 0;
	}

	/// <summary>
	/// Every shipped path whose text contains <paramref name="filter"/>, with its uncompressed size,
	/// read from the game's own index. A data investigation tool: it answers "what does the install
	/// ship under X" from <c>maindata</c> instead of a guess about a folder name.
	/// </summary>
	private static int FindPaths(string gameFolder, string filter)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		GameSourceEntry[] matches = source.Paths
			.Where(path => path.Contains(filter, StringComparison.OrdinalIgnoreCase))
			.Select(path => source.TryFind(path, out GameSourceEntry entry) ? entry : new GameSourceEntry(path, 0, 0, -1))
			.OrderBy(entry => entry.Path, StringComparer.OrdinalIgnoreCase)
			.ToArray();
		Console.WriteLine($"paths    {matches.Length:N0} path(s) matching '{filter}' in {maindata}");
		foreach (GameSourceEntry entry in matches)
		{
			Console.WriteLine($"  {entry.Size,12:N0}  {entry.Path}");
		}
		return 0;
	}
}
