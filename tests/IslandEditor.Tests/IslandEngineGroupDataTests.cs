using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;
using IslandEditor.Viewer;
using Xunit.Abstractions;

namespace IslandEditor.Tests;

/// <summary>
/// Anno 1800, on the installed game: every shipped island gets the engine's group (RandomIsland region · MapGenerator
/// size class · type, or the session template that places it), and versions linked by the engine base name share
/// their region. Skipped (returns) when no Anno 1800 install is found.
/// </summary>
public sealed class IslandEngineGroupDataTests(ITestOutputHelper output)
{
	[Fact]
	public void EveryShippedIslandHasAnEngineGroup()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno1800);
		if (string.IsNullOrEmpty(folder))
		{
			return;
		}
		using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder, "maindata"));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		IslandCatalog.Catalog catalog = IslandCatalog.Read(source, GameProfiles.Anno1800);
		SessionDayTime dayTime = SessionDayTime.For(source, GameProfiles.Anno1800);

		var groups = catalog.Entries
			.GroupBy(entry => dayTime.EngineGroup(entry.ContainerPath, entry.ActiveMapRect))
			.OrderBy(group => group.Key, StringComparer.Ordinal)
			.ToArray();
		foreach (var group in groups)
		{
			output.WriteLine($"{group.Count(),4}  {group.Key}");
		}
		foreach (IslandCatalog.Entry entry in catalog.Entries.Where(e => dayTime.EngineGroup(e.ContainerPath, e.ActiveMapRect).StartsWith("no RandomIsland", StringComparison.Ordinal)))
		{
			output.WriteLine($"      neither: {entry.ContainerPath}");
		}
		Assert.NotEmpty(catalog.Entries);
		Assert.DoesNotContain(groups, group => group.Key.Contains("NOT FOUND", StringComparison.Ordinal));
		Assert.Equal(catalog.Entries.Count, groups.Sum(group => group.Count()));

		foreach (IslandCatalog.Entry entry in catalog.Entries)
		{
			IReadOnlyList<SessionDayTime.IslandVersion> versions = dayTime.VersionsOf(entry.ContainerPath);
			if (versions.Count > 1)
			{
				string region = dayTime.RegionOf(entry.ContainerPath, out _) ?? "";
				foreach (SessionDayTime.IslandVersion version in versions)
				{
					string other = dayTime.RegionOf(version.Path, out _) ?? "";
					if (other != region)
					{
						output.WriteLine($"      region differs: {entry.ContainerPath} = '{region}', version {version.Path} = '{other}'");
					}
				}
				Assert.All(versions, version => Assert.Equal(region, dayTime.RegionOf(version.Path, out _) ?? ""));
			}
		}
	}
}
