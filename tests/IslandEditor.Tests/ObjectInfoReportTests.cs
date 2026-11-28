using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>Object Info: identical lines fold with a count, and the copy report keeps every entry.</summary>
public class ObjectInfoReportTests
{
	[Fact]
	public void IdenticalAttachmentLinesFoldWithACount()
	{
		InfoEntry line = new(InfoLineKind.Warn, "particle", "smoke: held", "reader");
		InfoEntry other = new(InfoLineKind.Ok, "decal", "drawn", "reader");
		List<InfoEntry> folded = ObjectConfigInspector.Fold([line, other, line, line]).ToList();
		Assert.Equal(2, folded.Count);
		Assert.EndsWith("×3", folded[0].Value);
		Assert.Equal("drawn", folded[1].Value);
	}

	[Fact]
	public void ReportTextHoldsSectionsAndEntries()
	{
		string text = ObjectInfoWindow.ReportText(
		[
			InfoEntry.Section("PLACEMENT LEDGER"),
			InfoEntry.Field("code", "PL-DRAWN"),
			new InfoEntry(InfoLineKind.Note, "level 4", "x_lod4.rdm   (not shipped)", "reader"),
		]);
		Assert.Contains("== PLACEMENT LEDGER", text);
		Assert.Contains("code: PL-DRAWN", text);
		Assert.Contains("level 4 [Note @ reader]: x_lod4.rdm", text);
	}

	[Fact]
	public void RowsNameTheirInstanceAndThePickedPartIsFound()
	{
		Assert.Equal(42, ObjectInfoWindow.InstanceIn("ledger 7   instance 42   data/x.cfg"));
		Assert.Null(ObjectInfoWindow.InstanceIn("no index here"));
		InfoEntry[] entries =
		[
			new(InfoLineKind.Ok, "part 1", "a.rdm   instance 3   drawn at level 0", "frame"),
			new(InfoLineKind.Ok, "part 2 (picked)", "b.rdm   instance 9   frustum-culled", "frame"),
		];
		Assert.Equal(9, ObjectInfoWindow.PickedInstance(entries));
	}

	[Fact]
	public void PartsAndNearbyCardsRenderOffscreen()
	{
		InfoEntry[] entries =
		[
			new(InfoLineKind.Title, "mining_01", "instance 9"),
			InfoEntry.Section("PARTS OF THIS PLACEMENT"),
			InfoEntry.Field("placement", "ledger index 7   2 draw instance(s)"),
			new(InfoLineKind.Ok, "part 1 (picked)", "data/x/mine_01_lod0.rdm   instance 9   drawn at level 0   pass NOT FOUND (no shader choice recorded)", "frame"),
			InfoEntry.Section("NEARBY"),
			InfoEntry.Field("3.5 m", "ledger 8   instance 10   data/x/other.cfg"),
		];
		Exception? failure = null;
		int lit = 0;
		Thread sta = new(() =>
		{
			try
			{
				System.Windows.Media.Imaging.BitmapSource bitmap = ObjectInfoWindow.Render(entries, 1200, 700);
				byte[] pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
				bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
				for (int i = 0; i < pixels.Length; i += 4)
				{
					lit += pixels[i + 3] > 0 && (pixels[i] > 0x60 || pixels[i + 1] > 0x60 || pixels[i + 2] > 0x60) ? 1 : 0;
				}
			}
			catch (Exception exception)
			{
				failure = exception;
			}
		});
		sta.SetApartmentState(ApartmentState.STA);
		sta.Start();
		sta.Join();
		Assert.Null(failure);
		Assert.True(lit > 1000, $"only {lit} bright pixel(s): the cards drew no text");
	}

	[Fact]
	public void ParticleStreamRowCarriesTheDecodedValues()
	{
		string line = Dx12Viewer.ParticleStreamLine("data/fx/smoke.rdp", 64, true, 3.4f, 11.56, "waterfall quad pass", 2.5f);
		Assert.Contains("particles 64", line);
		Assert.Contains("looped True", line);
		Assert.Contains("TimeScale 3.4", line);
		Assert.Contains("loop 11.56 s", line);
		Assert.Contains("waterfall quad pass", line);
		Assert.Contains("2.5 m from the object", line);
	}

	[Fact]
	public void AssetIndexKeepsEveryValuesLeafOfAPlacedGuid()
	{
		const string xml = """
			<AssetList><Groups><Group><Assets>
			<Asset><Template>FactoryBuilding7</Template><Values>
			  <Standard><GUID>1010</GUID><Name>oil_derrick</Name></Standard>
			  <Building><BuildingType>Factory</BuildingType><Region><Item>Colony01</Item></Region></Building>
			  <ConstructionAI><Ref><Asset><Values><Standard><GUID>999</GUID></Standard></Values></Asset></Ref></ConstructionAI>
			</Values></Asset>
			<Asset><Template>Other</Template><Values><Standard><GUID>2020</GUID></Standard><Building><BuildingType>X</BuildingType></Building></Values></Asset>
			</Assets></Group></Groups></AssetList>
			""";
		using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(xml));
		IslandEditor.Sequence.IslandAssetIndex index = IslandEditor.Sequence.IslandAssetIndex.Read(stream, ["1010"]);
		(string guid, IslandEditor.Sequence.IslandAssetIndex.AssetRecord record) = Assert.Single(index.Records);
		Assert.Equal("1010", guid);
		Assert.Contains(("Building/BuildingType", "Factory"), record.ValueFields);
		Assert.Contains(("Building/Region/Item", "Colony01"), record.ValueFields);
		Assert.Contains(("Standard/Name", "oil_derrick"), record.ValueFields);
		Assert.DoesNotContain(record.ValueFields, field => field.Value == "999");

		List<InfoEntry> tree = ObjectInspector.AssetValueTree(record.ValueFields).ToList();
		Assert.Contains(tree, row => row.Term == "Building" && row.Stage == "0" && row.Value.Length == 0);
		Assert.Contains(tree, row => row.Term == "BuildingType" && row.Stage == "1" && row.Value == "Factory");
		Assert.Contains(tree, row => row.Term == "Item" && row.Stage == "2" && row.Value == "Colony01");
		Assert.Single(tree, row => row.Term == "Building");
	}
}
