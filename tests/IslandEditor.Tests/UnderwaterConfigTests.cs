using IslandEditor.Sequence;

namespace IslandEditor.Tests;

public sealed class UnderwaterConfigTests
{
	private sealed class Source(string xml, params string[] assets) : IGameDataSource
	{
		private readonly HashSet<string> _assets = new(assets, StringComparer.Ordinal);
		public IEnumerable<string> Paths => [UnderwaterConfig.Path, .. _assets];
		public bool TryFind(string path, out GameSourceEntry entry)
		{
			entry = new GameSourceEntry(path, 0, 0, 0);
			return string.Equals(path, UnderwaterConfig.Path, StringComparison.Ordinal) || _assets.Contains(path);
		}
		public byte[] Read(string path) => System.Text.Encoding.UTF8.GetBytes(xml);
	}

	[Fact]
	public void ReadsBareClosingDialect()
	{
		const string xml = """
			<Underwater>
			  <Objects>
			    <Grass>
			      <FileName>data/graphics/props/grass.prp</>
			    </>
			    <Rock>
			      <FileName>data/graphics/effects/rock.cfg</>
			      <Chance>50</>
			    </>
			  </Objects>
			  <SplatHeightmaps>
			    <Heightmap><FileName>data/graphics/effects/underwater/quarter.dds</></Heightmap>
			  </SplatHeightmaps>
			  <GroundTextures>
			    <SandDiffuse>data/graphics/landscape/sand_diff.png</SandDiffuse>
			  </GroundTextures>
			</Underwater>
			""";
		UnderwaterConfig config = UnderwaterConfig.Read(new Source(xml));
		Assert.Equal(2, config.Objects.Count);
		Assert.Equal("Grass", config.Objects[0].Element);
		Assert.Equal("data/graphics/props/grass.prp", config.Objects[0].FileName);
		Assert.Equal("Rock", config.Objects[1].Element);
		Assert.Equal(50, config.Objects[1].Chance);
		Assert.Single(config.SplatHeightmaps);
		Assert.Equal("data/graphics/landscape/sand_diff.png", config.GroundTextures["SandDiffuse"]);
	}

	[Fact]
	public void AuditResolvesEngineDdsSuffix()
	{
		const string xml = """
			<Underwater>
			  <Objects><Rock><FileName>data/graphics/effects/underwater/stone.cfg</></Rock></Objects>
			  <SplatHeightmaps><Heightmap><FileName>data/graphics/effects/underwater/height.png</></Heightmap></SplatHeightmaps>
			  <GroundTextures><SandDiffuse>data/graphics/landscape/sand.png</SandDiffuse></GroundTextures>
			</Underwater>
			""";
		Source source = new(xml,
			"data/graphics/effects/underwater/stone.cfg",
			"data/graphics/effects/underwater/height_0.dds",
			"data/graphics/landscape/sand_0.dds");
		UnderwaterConfig config = UnderwaterConfig.Read(source);
		IReadOnlyList<UnderwaterConfig.Asset> assets = config.Audit(source);
		Assert.Equal(3, assets.Count);
		Assert.All(assets, asset => Assert.NotNull(asset.Resolved));
		Assert.Equal("data/graphics/effects/underwater/height_0.dds", assets[1].Resolved);
	}
}
