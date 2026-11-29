using System.IO;
using System.Numerics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IslandEditor.Core.Common;
using IslandEditor.Sequence;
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

	[Fact]
	public void ExtractedCfgKeepsItsArchivePathUnderTheInspectFolder()
	{
		string target = Dx12Viewer.InspectorExtractPath(@"data\graphics\buildings\production\mining_01\mining_01_left.cfg");
		string expected = Path.Combine(Path.GetTempPath(), "IslandEditor", "inspect", "data", "graphics", "buildings", "production", "mining_01", "mining_01_left.cfg");
		Assert.Equal(Path.GetFullPath(expected), Path.GetFullPath(target));
		Assert.DoesNotContain("..", target);
	}

	[Fact]
	public void OpenCfgLinkQueuesTheDocumentForExtraction()
	{
		InfoEntry[] entries =
		[
			new(InfoLineKind.Title, "mine_01_lod0", "model 129/249   instance 67,114/127,887"),
			InfoEntry.Section("PARTS OF THIS PLACEMENT"),
			new(InfoLineKind.Ok, "part 1 (picked)", "data/x/mine_01_lod0.rdm   instance 9   drawn at level 0", "frame"),
			InfoEntry.Section("PLACEMENT LEDGER"),
			InfoEntry.Field("config", "data/graphics/buildings/production/mining_01/mining_01_left.cfg"),
		];
		Exception? failure = null;
		Thread sta = new(() =>
		{
			try
			{
				while (ObjectInfoWindow.Requests.TryDequeue(out _))
				{
				}
				FrameworkElement body = ObjectInfoWindow.BuildBody(entries);
				body.Measure(new Size(1000, 700));
				body.Arrange(new Rect(0, 0, 1000, 700));
				body.UpdateLayout();
				TextBlock link = FindAll<TextBlock>(body).First(item => item.Text == "open .cfg");
				link.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
				bool queued = false;
				while (ObjectInfoWindow.Requests.TryDequeue(out ObjectInfoWindow.Request request))
				{
					queued = true;
					Assert.Equal(ObjectInfoWindow.RequestAction.Extract, request.Action);
					Assert.Equal(9, request.Instance);
					Assert.Equal("data/graphics/buildings/production/mining_01/mining_01_left.cfg", request.Path);
				}
				Assert.True(queued, "the open .cfg link enqueued no request");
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
	}

	[Fact]
	public void ManyWarningsKeepTheSectionBodyScrollable()
	{
		List<InfoEntry> entries =
		[
			new(InfoLineKind.Title, "mine_01_lod0", "model 129/249   instance 67,114/127,887"),
			InfoEntry.Section("PARTS OF THIS PLACEMENT"),
			new(InfoLineKind.Ok, "part 1 (picked)", "data/x/mine_01_lod0.rdm   instance 9   drawn at level 0", "frame"),
			InfoEntry.Section("PLACEMENT LEDGER"),
			InfoEntry.Field("config", "data/graphics/buildings/production/mining_01/mining_01_left.cfg"),
		];
		// The real body carries one Warn row per log line whose text names the object's cfg; the screenshot's
		// mining_01 page had dozens of RO-CFG-ELEMENT lines. A long status card must not consume the window.
		for (int i = 0; i < 150; i++)
		{
			entries.Add(new InfoEntry(InfoLineKind.Warn, "RO-CFG-ELEMENT", $"object-config element <Element{i}>: the object-config model reads no element of this name", "Omission"));
		}
		for (int i = 0; i < 60; i++)
		{
			entries.Add(InfoEntry.Field($"filler {i}", $"value {i}"));
		}
		Exception? failure = null;
		Thread sta = new(() =>
		{
			try
			{
				FrameworkElement body = ObjectInfoWindow.BuildBody(entries);
				body.Measure(new Size(1000, 600));
				body.Arrange(new Rect(0, 0, 1000, 600));
				body.UpdateLayout();
				ScrollViewer? scroll = FindAll<ScrollViewer>(body).FirstOrDefault(item =>
					item.VerticalScrollBarVisibility == ScrollBarVisibility.Auto
					&& item.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled
					&& item.Padding.Left == 20);
				Assert.NotNull(scroll);
				Assert.True(scroll.ActualHeight > 100, $"the section body measured {scroll.ActualHeight:0.#} px of a 600 px window");
				Assert.True(scroll.ViewportHeight > 0, "the section body has no scroll viewport");
				Assert.True(scroll.ScrollableHeight > 0, "the section body does not report the rows below the fold");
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
	}

	[Fact]
	public void CfgMaterialCarriesItsNormalMetallicAndWaterCutoutSwitches()
	{
		ObjectMaterial material = new(
			"data/x_diff.psd", "data/x_norm.psd", "data/x_metal.psd", Vector3.One,
			DiffuseEnabled: true, NormalEnabled: true, MetallicEnabled: true,
			AuthoredAlphaRef: null, Cutout: false, AlphaBlend: false, Name: "x")
		{
			WaterCutout = true,
		};
		PropMaterial draw = PropScene.CfgMaterial(material, string.Empty);
		Assert.True(draw.ModelNormalEnabled);
		Assert.Equal("data/x_norm.psd", draw.ModelNormalPath);
		Assert.True(draw.MetallicEnabled);
		Assert.True(draw.WaterCutout);
	}

	[Fact]
	public void ObjectConfigReadsTheWaterCutoutMaterialKey()
	{
		const string cfg = """
			<Config><ConfigType>MAIN</ConfigType>
			<Models><Config><ConfigType>MODEL</ConfigType>
			<FileName>data/graphics/x/rdm/x_lod0.rdm</FileName>
			<Materials><Config><ConfigType>MATERIAL</ConfigType>
			<Name>x_water</Name><ShaderID>8</ShaderID>
			<DIFFUSE_ENABLED>1</DIFFUSE_ENABLED><cModelDiffTex>data/graphics/x/maps/x_diff.psd</cModelDiffTex>
			<WATER_CUTOUT_ENABLED>1</WATER_CUTOUT_ENABLED>
			</Config></Materials>
			</Config></Models>
			</Config>
			""";
		ObjectConfig? parsed = ObjectConfig.Read(Encoding.UTF8.GetBytes(cfg), "data/graphics/x/x.cfg", out string error);
		Assert.NotNull(parsed);
		ObjectMaterial material = Assert.Single(Assert.Single(parsed!.Models).Materials);
		Assert.True(material.WaterCutout);
		Assert.Equal("x_water", material.Name);
	}

	[Fact]
	public void DisabledPrpDiffuseIsReportedAsBindNotMissing()
	{
		PropModel model = new()
		{
			DeclaredPath = "data/x.rdm",
			DescriptorPath = "data/x.prp",
			Type = "SimplePBR",
			Mesh = RdmMesh.Empty,
			Material = PropMaterial.Default with { DiffuseEnabled = false, DiffusePath = "data/x_diff.psd" },
			DiffusePath = null,
		};
		PropScene scene = new()
		{
			Models = [model],
			Instances = [new IslandPropInstance(0, new Float3(0f, 0f, 0f), Quaternion.Identity, new Float3(1f, 1f, 1f), Vector4.One, false)],
			Unresolved = [],
		};
		InfoEntry diffuse = ObjectInspector.DescribeEntries(scene, 0).First(entry => entry.Term == "diffuse" && entry.Kind == InfoLineKind.Ok);
		Assert.Equal(InfoLineKind.Ok, diffuse.Kind);
		Assert.Contains("DIFFUSE_ENABLED=0", diffuse.Value);
	}

	[Fact]
	public void AnimationParticleAndSequenceAreKnownLimitationsNotWarnings()
	{
		const string cfg = """
			<Config><ConfigType>MAIN</ConfigType>
			<Models><Config><ConfigType>MODEL</ConfigType><FileName>data/x.rdm</FileName></Config></Models>
			<Animations><Config><ConfigType>ANIMATION</ConfigType><FileName>data/x_anim.rdm</FileName></Config></Animations>
			<Particles><Config><ConfigType>PARTICLE</ConfigType>
			<Transformer><Config><ConfigType>VISIBILITY_TRANSFORM</ConfigType><Conditions>32</Conditions></Config></Transformer>
			<FileName>data/x.rdp</FileName></Config></Particles>
			<Sequences><Config><ConfigType>SEQUENCE</ConfigType><SequenceID>0</SequenceID></Config></Sequences>
			</Config>
			""";
		IReadOnlyList<InfoEntry> entries = ObjectConfigInspector.Append([], "data/x.cfg", path => path.EndsWith(".rdm", StringComparison.OrdinalIgnoreCase) ? RdmAnimationTests.BuildClip() : Encoding.UTF8.GetBytes(cfg));
		Assert.Contains(entries, entry => entry.Term == "animation" && entry.Kind == InfoLineKind.Note && entry.Stage == "known");
		Assert.Contains(entries, entry => entry.Term == "particle" && entry.Kind == InfoLineKind.Note && entry.Stage == "known");
		Assert.Contains(entries, entry => entry.Term == "sequence" && entry.Kind == InfoLineKind.Note && entry.Stage == "known");
	}

	private static List<T> FindAll<T>(DependencyObject root) where T : DependencyObject
	{
		List<T> hits = new();
		if (root is T hit)
		{
			hits.Add(hit);
		}
		int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
		for (int i = 0; i < count; i++)
		{
			hits.AddRange(FindAll<T>(System.Windows.Media.VisualTreeHelper.GetChild(root, i)));
		}
		return hits;
	}
}
