using System.Numerics;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Water;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// The Anno 1800 water reader fixes of the 2026-11-25 audit
/// (<c>docs/anno1800/water/ANNO1800-WATER-READER-AUDIT-2026-11-25.md</c>): each test fails on the code
/// before the fix.
/// </summary>
public class WaterReaderAuditTests
{
	/// <summary>
	/// The Lake <c>WaterColor</c> ships as the field's raw bytes (the schema has no type for it), so the
	/// hex text is the little-endian Int32: <c>321C03FF</c> = <c>0xFF031C32</c> = <c>-16573390</c>, the
	/// decimal colour the River objects of the same two islands store. The old big-endian read gave
	/// <c>0x321C03FF</c> (alpha 0x32, pure blue).
	/// </summary>
	[Fact]
	public void RawHexWaterColorIsTheLittleEndianInt32()
	{
		Assert.Equal(-16573390, IslandWater.ParseWaterColor("321C03FF"));
		Assert.Equal(unchecked((int)0xFF031C32), IslandWater.ParseWaterColor("321C03FF"));
		Assert.Equal(-16573390, IslandWater.ParseWaterColor("-16573390"));
		Assert.Equal(-15557966, IslandWater.ParseWaterColor("-15557966"));
		// No other form ships: a 6-digit or prefixed value is not guessed into a colour.
		Assert.Null(IslandWater.ParseWaterColor("1C03FF"));
		Assert.Null(IslandWater.ParseWaterColor("0x321C03FF"));
		Assert.Null(IslandWater.ParseWaterColor("not a colour"));
		Assert.Null(IslandWater.ParseWaterColor(null));
	}

	private static AreaObjectDataNode Leaf(string name, string value) => new(name, value, []);

	private static AreaObjectDataNode Node(string name, params AreaObjectDataNode[] children) => new(name, null, children);

	private static AreaObjectPlacement Placement(string guid, params AreaObjectDataNode[] children) =>
		new(guid, null, "0 0 0", null, null, [], [], Node("None", children), Container: "EditorObject");

	private static AreaObjectDataNode Path(params AreaObjectDataNode[] knots) =>
		Node("BezierPath", Node("Path",
			Leaf("Minimum", "0 0 0"),
			Leaf("Maximum", "1 0 1"),
			Node("BezierCurve", knots)));

	/// <summary>
	/// Every shipped field the spline reader does not carry is counted by path, and the object shapes it
	/// would drop without a word (kind without path, several kinds, unparsable colour) are counted too.
	/// Before the audit none of this was reported.
	/// </summary>
	[Fact]
	public void UnreadBezierAndKindFieldsAreCounted()
	{
		AreaObjectDataNode coastKnot = Node("None", Leaf("p", "0 0 0"), Leaf("i", "0 0 0"), Leaf("o", "0 0 0"), Leaf("d", "0 -1"));
		AreaObjectDataNode riverKnot = Node("None", Leaf("p", "0 0 0"), Leaf("w", "8"), Leaf("u0", "1 2 1"));
		List<AreaObjectPlacement> placements =
		[
			Placement("1003910", Path(coastKnot, coastKnot), Node("CoastLine")),
			Placement("1001608", Path(riverKnot, riverKnot), Node("River", Leaf("WaterColor", "-16573390"), Leaf("RenderOrder", "3"), Leaf("Future", "1"))),
			Placement("1001607", Node("Lake", Leaf("WaterColor", "1C03FF"))),
			Placement("1", Path(riverKnot, riverKnot), Node("River"), Node("Lake")),
			Placement("618", Node("BezierPath", Node("Path", Leaf("TangentScale", "0.3"), Node("BezierCurve", riverKnot)))),
			Placement("2", Leaf("Building", "")),
		];

		WaterFieldReport report = IslandWater.Census(placements);

		Assert.Equal(2, report.UnreadFields["CoastLine/BezierPath/Path/BezierCurve/None/d"]);
		Assert.Equal(1, report.UnreadFields["CoastLine/BezierPath/Path/Minimum"]);
		Assert.Equal(2, report.UnreadFields["River/BezierPath/Path/Maximum"]);
		Assert.Equal(1, report.UnreadFields["River/River/Future"]);
		Assert.Equal(1, report.UnreadFields["(no water child)/BezierPath/Path/TangentScale"]);
		Assert.False(report.UnreadFields.ContainsKey("River/River/WaterColor"));
		Assert.False(report.UnreadFields.ContainsKey("River/BezierPath/Path/BezierCurve/None/u0"));
		Assert.Equal(4, report.PathObjects);
		Assert.Equal(1, report.NonWaterPathObjects);
		Assert.Equal(1, report.WaterObjectsWithoutPath);
		Assert.Equal(1, report.ObjectsWithSeveralWaterKinds);
		Assert.Single(report.UnparsedWaterColors);
	}

	/// <summary>
	/// An ambient colour whose component does not parse is absent, not a zero component: the old
	/// parser returned (0, 0.3, 0.4) here, a colour no document stores.
	/// </summary>
	[Fact]
	public void AmbientColourWithAnUnparsableComponentIsAbsent()
	{
		const string text = "<Water><WaterColorDeep><x>bad</><y>0.3</><z>0.4</></><WaterColorShallow><x>0.32</><y>0.88</><z>0.98</></><ViewDepth>11.1</></>";
		TextWriter console = System.Console.Out;
		AmbientWater water;
		System.Console.SetOut(TextWriter.Null);
		try
		{
			water = AmbientWater.Parse("test", "test.xml", text);
		}
		finally
		{
			System.Console.SetOut(console);
		}
		Assert.Null(water.Deep);
		Assert.Equal(new Vector3(0.32f, 0.88f, 0.98f), water.Shallow);
		Assert.Equal(11.1f, water.ViewDepth);
	}

	private sealed class MemorySource(Dictionary<string, byte[]> files) : IGameDataSource
	{
		public IEnumerable<string> Paths => files.Keys;

		public bool TryFind(string path, out GameSourceEntry entry)
		{
			if (files.TryGetValue(path, out byte[]? bytes))
			{
				entry = new GameSourceEntry(path, bytes.Length, 0, -1);
				return true;
			}
			entry = default;
			return false;
		}

		public byte[] Read(string path) => files[path];
	}

	/// <summary>
	/// A config the reader rejects with its own <see cref="WaterfallFormatException"/> is a skipped effect
	/// with its reason, not an exception out of the island load (the catch filter lacked the type).
	/// </summary>
	[Fact]
	public void MalformedWaterfallConfigIsSkippedNotThrown()
	{
		MemorySource source = new(new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
		{
			["data/graphics/effects/water/waterfall_bad.cfg"] = Encoding.UTF8.GetBytes("<Config><ConfigType"),
		});
		List<string> skipped = [];

		WaterfallEffect? effect = WaterfallScene.TryReadEffect(source, "data/graphics/effects/water/waterfall_bad.cfg", skipped);

		Assert.Null(effect);
		Assert.Single(skipped);
		Assert.Contains(nameof(WaterfallFormatException), skipped[0]);
	}

	/// <summary>
	/// The shipped <c>waterfall_01.cfg</c>: the transformer keys the reader does not interpret are kept on
	/// the emitter (19 shipped emitters carry <c>ORIENTATION_TRANSFORM/Conditions</c>, 4 carry a
	/// <c>DAYNIGHT_TRANSFORM</c> with <c>Conditions</c> and <c>ApplyRandomOffset</c>); before the audit they
	/// were dropped without a trace.
	/// </summary>
	[Fact]
	public void ShippedWaterfallEmitterKeepsItsUnreadTransformerKeys()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno1800);
		Assert.True(folder != null && GameInstall.TryDetect(folder, out _, out _),
			"this test reads the shipped waterfall config; set ANNO1800_DIR to an Anno 1800 install");
		using GameFileDatabase database = GameFileDatabase.Open(GameInstall.Detect(folder!).ArchiveFolder!);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		WaterfallEffect effect = WaterfallEffect.Read(new ArchiveGameDataSource(index, reader), "data/graphics/effects/water/waterfall_01.cfg");

		Assert.Equal(5, effect.Emitters.Count);
		Assert.Equal(
			["Transformer/ORIENTATION_TRANSFORM/Conditions", "Transformer/DAYNIGHT_TRANSFORM/Conditions", "Transformer/DAYNIGHT_TRANSFORM/ApplyRandomOffset"],
			effect.Emitters[0].UnreadFields.Select(field => field.Name).ToArray());
		Assert.Equal("0", effect.Emitters[0].UnreadFields[2].Value);
		Assert.Equal(["Transformer/ORIENTATION_TRANSFORM/Conditions"], effect.Emitters[1].UnreadFields.Select(field => field.Name).ToArray());
		Assert.All(effect.Emitters.Select(emitter => emitter.Particle!).SelectMany(system => system.Materials), material => Assert.Empty(material.UnreadFields));
	}
}
