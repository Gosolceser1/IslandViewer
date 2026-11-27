using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.FileDb;
using IslandEditor.Sequence;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The lake rule over the whole shipped population, both games: every declared <c>Lake</c> path is
/// either built as one vertex per stored point at that point's own position (ear-clipped into n-2
/// triangles) or reported with a reason, and no shipped lake needs the ear-clipping fallback. This
/// reads the installs rather than a fixture; the rule is CONFIRMED on 14 lakes (Claude session,
/// 2026-11-15) and this is the population gate that the viewer's geometry runs on every island.
/// The console is silenced per island because the readers print their container counts.
/// </summary>
[Collection("RiverFlowMapTests")]
public sealed class LakePopulationTests
{
	[Fact]
	public void EveryShippedIslandsLakesAreTheStoredPathsEarClipped()
	{
		int games = 0, islands = 0, lakes = 0, vertices = 0;
		List<string> failures = [];
		foreach (GameProfile profile in new[] { GameProfiles.Anno1800, GameProfiles.Anno117 })
		{
			string? folder = GameInstallLocator.Find(profile);
			if (string.IsNullOrEmpty(folder))
			{
				continue;
			}
			games++;
			using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder, "maindata"));
			RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
			using RdaFileSystemReader reader = index.OpenReader();
			GameInstall install = GameInstall.Detect(folder);
			ArchiveGameDataSource source = new(index, reader);
			List<string> paths = [.. source.Paths
				.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.Order(StringComparer.OrdinalIgnoreCase)];
			TextWriter console = System.Console.Out;
			int declaredLakes = 0, builtLakes = 0, scatterLakes = 0;
			Dictionary<string, int> reasons = new(StringComparer.Ordinal);
			try
			{
				foreach (string island in paths)
				{
					System.Console.SetOut(TextWriter.Null);
					try
					{
						FileDbDocument rd3d = FileDbDocument.Read(source.Read(island + "|rd3d.data"), install.Profile.FileDb, island + "|rd3d.data");
						FileDbDocument gamedata = FileDbDocument.Read(source.Read(island + "|gamedata.data"), install.Profile.FileDb, island + "|gamedata.data");
						GameDataTree tree = GameDataTree.Read(gamedata, install.Profile.FileDb);
						IslandWater water = IslandWater.Read(rd3d, tree);
						// The ribbon rule is per game (1800 XZ bisector, 117 central chord); the population
						// gate must exercise each install with its own rule and its own colour default
						// (the 1800 WaterColor serializer default applies to 1800 only).
						RiverMesh mesh = RiverMesh.Build(water.Splines, install.Profile.Id);
						islands++;
						declaredLakes += water.Splines.Count(s => s.Kind == "Lake");
						scatterLakes += water.Splines.Count(s => s.Kind == "Lake" && s.WaterColorArgb is null && s.ScatterColor is not null);
						builtLakes += mesh.Lakes;
						if (mesh.LakeFallbacks > 0)
						{
							failures.Add($"{island}: {mesh.LakeFallbacks} lake ear fallback(s)");
						}
						foreach (WaterSpline spline in water.Splines.Where(s => s.Kind == "Lake"))
						{
							RiverStrip? strip = null;
							foreach (RiverStrip candidate in mesh.Strips)
							{
								if (candidate.Lake && candidate.Guid == spline.Guid)
								{
									strip = candidate;
									break;
								}
							}
							if (strip is null)
							{
								string reason = "not reported at all";
								foreach (RiverSkip candidate in mesh.Skips)
								{
									if (candidate.Guid == spline.Guid)
									{
										reason = candidate.Reason;
										break;
									}
								}
								reasons[reason] = reasons.GetValueOrDefault(reason) + 1;
								if (reason == "not reported at all")
								{
									failures.Add($"{island}: lake {spline.Guid} is neither built nor reported");
								}
								continue;
							}
							RiverStrip built = strip.Value;
							if (built.VertexCount != spline.Knots.Count)
							{
								failures.Add($"{island}: lake {spline.Guid} has {built.VertexCount} vertex for {spline.Knots.Count} stored point(s)");
								continue;
							}
							for (int i = 0; i < spline.Knots.Count; i++)
							{
								Vector3 got = mesh.Vertices[built.FirstVertex + i].Position;
								if (got != spline.Knots[i].Position)
								{
									failures.Add($"{island}: lake {spline.Guid} point {i} is ({got.X:0.###}, {got.Y:0.###}, {got.Z:0.###}), stored ({spline.Knots[i].Position.X:0.###}, {spline.Knots[i].Position.Y:0.###}, {spline.Knots[i].Position.Z:0.###})");
									break;
								}
								vertices++;
							}
							lakes++;
						}
					}
					catch (Exception ex)
					{
						System.Console.SetOut(console);
						failures.Add($"{island}: {ex.GetType().Name}: {ex.Message}");
					}
					finally
					{
						System.Console.SetOut(console);
					}
				}
			}
			finally
			{
				System.Console.SetOut(console);
			}
			System.Console.WriteLine($"  {profile.Id}: {paths.Count:N0} island(s), {declaredLakes:N0} declared lake(s), {builtLakes:N0} built, {scatterLakes:N0} with 117 ScatterColor");
			foreach ((string reason, int count) in reasons.OrderByDescending(pair => pair.Value))
			{
				System.Console.WriteLine($"    {count,4} x {reason}");
			}
		}
		System.Console.WriteLine($"lake population: {games} game(s), {islands:N0} island(s), {lakes:N0} lake(s), {vertices:N0} vertex checked");
		Assert.True(games > 0, "neither game install was found, so the population was not checked");
		Assert.Empty(failures);
		Assert.True(lakes > 0, "no shipped island produced a lake surface");
	}
}
