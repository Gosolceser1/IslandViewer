using System.Text;
using IslandEditor.Viewer;
using Xunit;

namespace IslandEditor.Tests;

public class SessionDayTimeTests
{
	private const string Assets = """
		<Assets>
		  <Asset><Template>SessionModerate</Template><Values><Standard><GUID>180023</GUID></Standard></Values></Asset>
		  <Asset><Template>RandomIsland</Template><Values><Standard><GUID>1</GUID></Standard>
		    <RandomIsland><FilePath>data/pool/a.a7m</FilePath><IslandRegion>Moderate</IslandRegion></RandomIsland></Values></Asset>
		  <Asset><Template>RandomIsland</Template><Values><Standard><GUID>2</GUID></Standard>
		    <RandomIsland><FilePath>data/pool/b.a7m</FilePath><IslandRegion>Nowhere</IslandRegion></RandomIsland></Values></Asset>
		  <RegionGoodFilter>
		    <Item><Icon>17624</Icon><InfoTip>1</InfoTip></Item>
		    <Item><Icon>180023</Icon><InfoTip>180023</InfoTip><Region>Moderate</Region></Item>
		  </RegionGoodFilter>
		  <GameDaytimeToRendererDaytimeMapInfo>
		    <GametimeSunriseStart>6</GametimeSunriseStart><GametimeSunsetStart>18</GametimeSunsetStart>
		    <RendertimeSunriseStart>6</RendertimeSunriseStart><RenderertimeSunsetStart>15</RenderertimeSunsetStart>
		  </GameDaytimeToRendererDaytimeMapInfo>
		</Assets>
		""";

	private const string Templates = """
		<Templates><Template><Name>SessionModerate</Name><Properties><Session><FixDayTime>13.5</FixDayTime></Session></Properties></Template></Templates>
		""";

	private static SessionDayTime Load(string assets = Assets, string templates = Templates) =>
		SessionDayTime.Read(new MemoryStream(Encoding.UTF8.GetBytes(assets)), new MemoryStream(Encoding.UTF8.GetBytes(templates)));

	[Fact]
	public void MapsTheSessionHourThroughTheShippedDayMap()
	{
		Assert.Equal(0.484375f, Load().RendererTime("data/pool/a.a7m", out _));
	}

	[Fact]
	public void PathMatchIgnoresCaseAndSlashDirection()
	{
		Assert.NotNull(Load().RendererTime("DATA\\pool\\A.a7m", out _));
	}

	private const string AssetsWithMaps = """
		<Assets>
		  <Asset><Template>SessionModerate</Template><Values><Standard><GUID>180023</GUID></Standard></Values></Asset>
		  <Asset><Values><MapTemplate><TemplateFilename>data/maps/m.a7t</TemplateFilename><TemplateRegion>Moderate</TemplateRegion></MapTemplate></Values></Asset>
		  <Asset><Values><MapTemplate><TemplateFilename>data/maps/x.a7t</TemplateFilename><TemplateRegion>Colony01</TemplateRegion></MapTemplate></Values></Asset>
		  <RegionGoodFilter><Item><Icon>180023</Icon><Region>Moderate</Region></Item></RegionGoodFilter>
		  <GameDaytimeToRendererDaytimeMapInfo>
		    <GametimeSunriseStart>6</GametimeSunriseStart><GametimeSunsetStart>18</GametimeSunsetStart>
		    <RendertimeSunriseStart>6</RendertimeSunriseStart><RenderertimeSunsetStart>15</RenderertimeSunsetStart>
		  </GameDaytimeToRendererDaytimeMapInfo>
		</Assets>
		""";

	private const string BaseAndPack = """
		<Assets>
		  <Asset><Template>SessionModerate</Template><Values><Standard><GUID>180023</GUID></Standard></Values></Asset>
		  <Asset><Template>RandomIsland</Template><Values><Standard><GUID>777</GUID></Standard>
		    <RandomIsland><FilePath>data/pool/base.a7m</FilePath><IslandRegion>Moderate</IslandRegion></RandomIsland></Values></Asset>
		  <RegionGoodFilter><Item><Icon>180023</Icon><Region>Moderate</Region></Item></RegionGoodFilter>
		  <GameDaytimeToRendererDaytimeMapInfo>
		    <GametimeSunriseStart>6</GametimeSunriseStart><GametimeSunsetStart>18</GametimeSunsetStart>
		    <RendertimeSunriseStart>6</RendertimeSunriseStart><RenderertimeSunsetStart>15</RenderertimeSunsetStart>
		  </GameDaytimeToRendererDaytimeMapInfo>
		</Assets>
		""";

	[Fact]
	public void ScenarioRecordInheritsTheRegionOfItsBaseAsset()
	{
		SessionDayTime clock = Load(BaseAndPack);
		clock.ReadScenarioPack(new MemoryStream(Encoding.UTF8.GetBytes("""
			<Assets><Asset><ScenarioBaseAssetGUID>777</ScenarioBaseAssetGUID><Values><Standard /><RandomIsland><FilePath>data/pack/s.a7m</FilePath></RandomIsland></Values></Asset></Assets>
			""")));
		Assert.Equal(0.484375f, clock.RendererTime("data/pack/s.a7m", out _));
	}

	[Fact]
	public void IslandPlacedByASessionMapTakesThatMapsRegion()
	{
		SessionDayTime clock = Load(AssetsWithMaps);
		clock.AddSessionMap("data/maps/m.a7t", "data/pool/z.a7m");
		Assert.Equal(0.484375f, clock.RendererTime("data/pool/z.a7m", out _));
	}

	[Fact]
	public void SessionMapsThatDisagreeAreReportedNotPicked()
	{
		SessionDayTime clock = Load(AssetsWithMaps);
		clock.AddSessionMap("data/maps/m.a7t", "data/pool/z.a7m");
		clock.AddSessionMap("data/maps/x.a7t", "data/pool/z.a7m");
		Assert.Null(clock.RendererTime("data/pool/z.a7m", out string detail));
		Assert.Contains("disagree", detail);
	}

	[Fact]
	public void IslandWithoutARecordIsReportedNotGuessed()
	{
		Assert.Null(Load().RendererTime("data/pool/c.a7m", out string detail));
		Assert.Contains("no RandomIsland record", detail);
	}

	[Fact]
	public void RegionWithoutASessionIsReported()
	{
		Assert.Null(Load().RendererTime("data/pool/b.a7m", out string detail));
		Assert.Contains("Nowhere", detail);
	}

	[Fact]
	public void MissingTemplateHourIsReported()
	{
		Assert.Null(Load(templates: "<Templates />").RendererTime("data/pool/a.a7m", out string detail));
		Assert.Contains("FixDayTime", detail);
	}
}
