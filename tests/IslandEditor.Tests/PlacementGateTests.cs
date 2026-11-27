using System.Numerics;
using System.Text;
using IslandEditor.Sequence;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// Anno 1800 config structure the props and particle walks must follow (2026-11-26): a PROPCONTAINER's own
/// ORIENTATION_TRANSFORM places its PROPs, OBJECTLINK_TRANSFORM places an entry in one of the document's MODELs'
/// frame, and VISIBILITY (non-zero Conditions) / BONELINK entries are held back on a placed object. Synthetic
/// documents in the shipped shape (the fire bowl's container: 3rd_party_10_firebowl_fire_daynight.cfg).
/// </summary>
public class PlacementGateTests
{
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

	private static string Orientation(string position, string rotation, string scale, string conditions = "0")
	{
		string[] p = position.Split(',');
		string[] r = rotation.Split(',');
		return "<Config><ConfigType>ORIENTATION_TRANSFORM</ConfigType>"
			+ $"<Conditions>{conditions}</Conditions>"
			+ $"<Position.x>{p[0]}</Position.x><Position.y>{p[1]}</Position.y><Position.z>{p[2]}</Position.z>"
			+ $"<Rotation.x>{r[0]}</Rotation.x><Rotation.y>{r[1]}</Rotation.y><Rotation.z>{r[2]}</Rotation.z><Rotation.w>{r[3]}</Rotation.w>"
			+ $"<Scale>{scale}</Scale></Config>";
	}

	private static string Model(string file, string transformers) =>
		$"<Config><ConfigType>MODEL</ConfigType><Transformer>{transformers}</Transformer><FileName>{file}</FileName></Config>";

	private static string Prop(string file, string position, string transformers = "") =>
		"<Config><ConfigType>PROP</ConfigType>" + (transformers.Length > 0 ? $"<Transformer>{transformers}</Transformer>" : "")
		+ $"<FileName>{file}</FileName>"
		+ $"<Position.x>{position.Split(',')[0]}</Position.x><Position.y>{position.Split(',')[1]}</Position.y><Position.z>{position.Split(',')[2]}</Position.z>"
		+ "<Rotation.x>0</Rotation.x><Rotation.y>0</Rotation.y><Rotation.z>0</Rotation.z><Rotation.w>1</Rotation.w>"
		+ "<Scale.x>1</Scale.x><Scale.y>1</Scale.y><Scale.z>1</Scale.z></Config>";

	private static string Container(string transformers, string props) =>
		$"<Config><ConfigType>PROPCONTAINER</ConfigType><Transformer>{transformers}</Transformer><Props>{props}</Props></Config>";

	private static MemorySource Source(string mainBody)
	{
		Dictionary<string, byte[]> files = new(StringComparer.OrdinalIgnoreCase)
		{
			["data/object.cfg"] = Encoding.UTF8.GetBytes($"<Config><ConfigType>MAIN</ConfigType>{mainBody}</Config>"),
			["data/leaf.cfg"] = Encoding.UTF8.GetBytes("<Config><ConfigType>MAIN</ConfigType><Models>" + Model("data/leaf.rdm", "") + "</Models></Config>"),
		};
		return new MemorySource(files);
	}

	private static void Close(Vector3 expected, Vector3 actual) =>
		Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");

	[Fact]
	public void Container_transform_places_its_props()
	{
		// Container at (1,0,0), scale 0.5; the PROP at (2,0,0) inside it lands at 1 + 2*0.5 = 2 with scale 0.5.
		MemorySource source = Source("<PropContainers>" + Container(Orientation("1,0,0", "0,0,0,1", "0.5"), Prop("data/leaf.cfg", "2,0,0")) + "</PropContainers>");

		PlacementGraphic graphic = PlacementGraphic.Resolve(source, "data/object.cfg");

		PlacementPart part = Assert.Single(graphic.Parts);
		Close(new Vector3(2, 0, 0), part.Offset);
		Close(new Vector3(0.5f), part.Scale);
	}

	[Fact]
	public void Bone_linked_and_state_gated_props_are_held_back()
	{
		string bone = "<Config><ConfigType>BONELINK_TRANSFORM</ConfigType><Conditions>0</Conditions><ModelID>0</ModelID><SkeletonID>0</SkeletonID></Config>";
		string visible = "<Config><ConfigType>VISIBILITY_TRANSFORM</ConfigType><Conditions>64</Conditions></Config>";
		string always = "<Config><ConfigType>VISIBILITY_TRANSFORM</ConfigType><Conditions>0</Conditions></Config>";
		MemorySource source = Source("<PropContainers>"
			+ Container(Orientation("0,0,0", "0,0,0,1", "1"), Prop("data/leaf.cfg", "0,0,0", bone))
			+ Container(visible, Prop("data/leaf.cfg", "0,0,0"))
			+ Container(always, Prop("data/leaf.cfg", "5,0,0"))
			+ "</PropContainers>");

		PlacementGraphic graphic = PlacementGraphic.Resolve(source, "data/object.cfg");

		PlacementPart drawn = Assert.Single(graphic.Parts);
		Close(new Vector3(5, 0, 0), drawn.Offset);
		Assert.Equal(2, graphic.Held.Count);
		Assert.Contains(graphic.Held, held => held.Contains("BONELINK_TRANSFORM", StringComparison.Ordinal));
		Assert.Contains(graphic.Held, held => held.Contains("VISIBILITY_TRANSFORM Conditions 64", StringComparison.Ordinal));
	}

	[Fact]
	public void Visibility_follows_the_placements_condition_mask()
	{
		// 0x141cca420: drawn when Conditions == 0 or (object mask & Conditions) != 0.
		string visible = "<Config><ConfigType>VISIBILITY_TRANSFORM</ConfigType><Conditions>192</Conditions></Config>";
		MemorySource source = Source("<PropContainers>" + Container(visible, Prop("data/leaf.cfg", "0,0,0")) + "</PropContainers>");

		Assert.Empty(PlacementGraphic.Resolve(source, "data/object.cfg", new ParticleGate.ObjectState(0, -1)).Parts);
		Assert.Empty(PlacementGraphic.Resolve(source, "data/object.cfg", new ParticleGate.ObjectState(32, -1)).Parts);
		Assert.Single(PlacementGraphic.Resolve(source, "data/object.cfg", new ParticleGate.ObjectState(64, -1)).Parts);
	}

	[Fact]
	public void Color_transform_settles_on_the_matching_state()
	{
		// 0x141c952b0: not applied without ApplyAlways and a sequence (start colour); otherwise the first state whose
		// Condition matches the mask, or the Condition-0 state for mask 0.
		string color = "<Config><ConfigType>COLOR_TRANSFORM</ConfigType><Conditions>96</Conditions><ApplyAlways>0</ApplyAlways><StartInvisible>1</StartInvisible>"
			+ "<State><Color.a>0</Color.a><Condition>0</Condition></State><State><Color.a>1</Color.a><Condition>64</Condition></State></Config>";
		ParticleGate.Transformer transform = ParticleGate.TransformersOf(WaterfallDocument.Parse(Encoding.UTF8.GetBytes(
			$"<Config><ConfigType>MODEL</ConfigType><Transformer>{color}</Transformer></Config>"), "t.cfg").Root.Children[0])[0];

		Assert.Equal(0f, ParticleGate.ColorAlpha(transform, new ParticleGate.ObjectState(64, -1)));
		Assert.Equal(1f, ParticleGate.ColorAlpha(transform, new ParticleGate.ObjectState(64, 1000)));
		Assert.Equal(0f, ParticleGate.ColorAlpha(transform, new ParticleGate.ObjectState(0, 1000)));
		Assert.Equal(0f, ParticleGate.ColorAlpha(transform, new ParticleGate.ObjectState(128, 1000)));
	}

	[Fact]
	public void Object_link_places_the_container_in_the_linked_models_frame()
	{
		// Model 1 sits at (0,0,10); a container linked to ModelID 1 puts its PROP at (0,0,10) + (3,0,0).
		string link = "<Config><ConfigType>OBJECTLINK_TRANSFORM</ConfigType><Conditions>0</Conditions><ModelID>1</ModelID></Config>";
		MemorySource source = Source("<Models>"
			+ Model("data/m0.rdm", Orientation("0,0,0", "0,0,0,1", "1"))
			+ Model("data/m1.rdm", Orientation("0,0,10", "0,0,0,1", "1"))
			+ "</Models><PropContainers>" + Container(link, Prop("data/leaf.cfg", "3,0,0")) + "</PropContainers>");

		PlacementGraphic graphic = PlacementGraphic.Resolve(source, "data/object.cfg");

		Assert.Empty(graphic.Held);
		PlacementPart leaf = Assert.Single(graphic.Parts, part => part.MeshPath == "data/leaf.rdm");
		Close(new Vector3(3, 0, 10), leaf.Offset);
	}

	[Fact]
	public void Sequence_played_particle_is_gated_and_free_one_is_not()
	{
		byte[] bytes = Encoding.UTF8.GetBytes("<Config><ConfigType>MAIN</ConfigType><Particles>"
			+ "<Config><ConfigType>PARTICLE</ConfigType><FileName>a.rdp</FileName></Config>"
			+ "<Config><ConfigType>PARTICLE</ConfigType><FileName>b.rdp</FileName></Config>"
			+ "</Particles><Sequences><Config><ConfigType>SEQUENCE</ConfigType><SequenceID>1053</SequenceID>"
			+ "<Track><TrackID>4</TrackID><TrackElement><Type>1</Type><StartTime>1319</StartTime><EndTime>4318</EndTime><ParticleID>1</ParticleID></TrackElement></Track>"
			+ "</Config></Sequences></Config>");
		WaterfallNode root = WaterfallDocument.Parse(bytes, "test.cfg").Root;

		Dictionary<int, SortedSet<string>> played = ParticleGate.SequenceParticles(root);

		Assert.Equal(["1053"], played[1]);
		Assert.False(played.ContainsKey(0));
		// The placement's Mesh/SequenceData/CurrentSequenceID decides: sequence 1053 plays ParticleID 1, no sequence does not.
		Assert.Null(ParticleGate.Of([], played[1], drawable: false, new ParticleGate.ObjectState(0, 1053)));
		Assert.NotNull(ParticleGate.Of([], played[1], drawable: false, ParticleGate.ObjectState.Placed));
	}
}
