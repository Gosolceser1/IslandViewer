using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// The validator's folder source: island files win, the 1800 index is the fallback, and the folder is
/// presented under <c>data/</c> so the loader's <c>_gamedata/&lt;name&gt;/</c> sibling rule works.
/// </summary>
public sealed class FolderIslandSourceTests : IDisposable
{
	private readonly string _root = Path.Combine(Path.GetTempPath(), "opencode", "folder-source-" + Guid.NewGuid().ToString("N")[..8]);

	public FolderIslandSourceTests()
	{
		Directory.CreateDirectory(Path.Combine(_root, "_gamedata", "island", "meshes", "0"));
		File.WriteAllText(Path.Combine(_root, "island.a7minfo"), "info");
		File.WriteAllBytes(Path.Combine(_root, "_gamedata", "island", "meshes", "0", "0x0.tmc"), new byte[] { 1, 2, 3 });
	}

	public void Dispose()
	{
		if (Directory.Exists(_root))
		{
			Directory.Delete(_root, recursive: true);
		}
	}

	private sealed class Fallback(params string[] paths) : IGameDataSource
	{
		public IEnumerable<string> Paths => paths;

		public bool TryFind(string path, out GameSourceEntry entry)
		{
			if (paths.Contains(path, StringComparer.OrdinalIgnoreCase))
			{
				entry = new GameSourceEntry(path, 1, 0, 0);
				return true;
			}
			entry = default;
			return false;
		}

		public byte[] Read(string path) => TryFind(path, out _) ? new byte[] { 9 } : throw new FileNotFoundException(path);
	}

	[Fact]
	public void Folder_files_are_exposed_under_data()
	{
		FolderIslandSource source = new(_root, new Fallback());

		Assert.Contains("data/island.a7minfo", source.Paths);
		Assert.Contains("data/_gamedata/island/meshes/0/0x0.tmc", source.Paths);
		Assert.Equal(new byte[] { 1, 2, 3 }, source.Read("data/_gamedata/island/meshes/0/0x0.tmc"));
	}

	[Fact]
	public void Folder_wins_over_the_index_for_the_same_path()
	{
		FolderIslandSource source = new(_root, new Fallback("data/island.a7minfo"));

		Assert.Single(source.Paths, path => path == "data/island.a7minfo");
		Assert.Equal("info", System.Text.Encoding.UTF8.GetString(source.Read("data/island.a7minfo")));
	}

	[Fact]
	public void Everything_else_comes_from_the_index()
	{
		FolderIslandSource source = new(_root, new Fallback("data/config/engine/material_sets/terra_01.xml"));

		Assert.Contains("data/config/engine/material_sets/terra_01.xml", source.Paths);
		Assert.Equal(new byte[] { 9 }, source.Read("data/config/engine/material_sets/terra_01.xml"));
	}

	[Fact]
	public void Missing_folder_throws_instead_of_reading_silently()
	{
		Assert.Throws<DirectoryNotFoundException>(() => new FolderIslandSource(Path.Combine(_root, "absent"), new Fallback()));
	}
}
