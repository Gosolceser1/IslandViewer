using System.Text;
using IslandEditor.Sequence;

namespace IslandEditor.Tests;

/// <summary>
/// <c>assets.xml</c> nests <c>Asset</c> elements inside <c>Asset</c>: 8,088 of the shipped 1800
/// document's 104,190 records are references such as
/// <c>Asset/Values/ConstructionAI/UnlockReferenceAssets/Item/Asset</c>. A nested record is a
/// reference, not a definition, so it must not replace the outer record's GUID, template or
/// filename vector. These fixtures pin that, and the two records that look like a variation but
/// are not.
/// </summary>
public class IslandAssetIndexTests
{
	private static AreaObjectPlacement Placement(string guid, string? variation = null) =>
		new(
			guid,
			null,
			null,
			null,
			variation,
			Array.Empty<string>(),
			Array.Empty<string>(),
			new AreaObjectDataNode("objects", null, Array.Empty<AreaObjectDataNode>()));

	private static IslandAssetIndex Read(string xml, params string[] guids)
	{
		using MemoryStream stream = new(Encoding.UTF8.GetBytes(xml));
		return IslandAssetIndex.Read(stream, guids);
	}

	private static string MeshAsset(string section, string flag) => $"""
		<Assets><Asset><Template>Blocker</Template><Values>
		<Standard><GUID>200</GUID><Name>Cube</Name></Standard>
		<Object><Variations><Item><Filename>data/a.cfg</Filename></Item></Variations></Object>
		<{section}><OnlyVisibleInEditor>{flag}</OnlyVisibleInEditor></{section}>
		</Values></Asset></Assets>
		""";

	[Theory]
	[InlineData("Mesh", "1", true)]
	[InlineData("Mesh", "0", false)]
	[InlineData("Other", "1", false)]
	public void Editor_only_mesh_has_no_graphic_in_the_game(string section, string flag, bool hidden)
	{
		IslandAssetResolution result = Read(MeshAsset(section, flag), "200").Resolve(Placement("200"));

		Assert.Equal(hidden ? null : "data/a.cfg", result.ConfigPath);
		Assert.Equal(hidden, result.NonGraphic);
	}

	private const string NestedAsset = """
		<Assets>
		  <Asset>
		    <Template>Building</Template>
		    <Values>
		      <Standard>
		        <GUID>100</GUID>
		        <Name>Warehouse</Name>
		      </Standard>
		      <Object>
		        <Variations>
		          <Item>
		            <Filename>data/config/objects/warehouse.cfg</Filename>
		          </Item>
		        </Variations>
		      </Object>
		      <ConstructionAI>
		        <UnlockReferenceAssets>
		          <Item>
		            <Asset>
		              <Template>Unlock</Template>
		              <Values>
		                <Standard>
		                  <GUID>900</GUID>
		                </Standard>
		              </Values>
		            </Asset>
		          </Item>
		        </UnlockReferenceAssets>
		      </ConstructionAI>
		    </Values>
		  </Asset>
		</Assets>
		""";

	[Fact]
	public void Nested_asset_reference_keeps_the_outer_record()
	{
		IslandAssetResolution result = Read(NestedAsset, "100").Resolve(Placement("100"));

		Assert.Equal("data/config/objects/warehouse.cfg", result.ConfigPath);
		Assert.Equal("Building", result.Template);
		Assert.Equal("Warehouse", result.AssetName);
		Assert.True(result.Resolved);
	}

	[Fact]
	public void Nested_asset_reference_is_not_indexed_as_a_definition()
	{
		IslandAssetIndex index = Read(NestedAsset, "100", "900");

		// The nested record is a reference. Reading it as a definition would make GUID 900 look
		// like a graphic-less asset that the viewer then reports as a placement.
		Assert.True(index.Resolve(Placement("100")).Resolved);
		Assert.Equal("GUID not found in assets.xml (runtime marker; no direct ConfigFilename)",
			index.Resolve(Placement("900")).Reason);
	}

	private const string DecoyFilename = """
		<Assets>
		  <Asset>
		    <Template>Prop</Template>
		    <Values>
		      <Standard>
		        <GUID>200</GUID>
		        <Filename>data/config/objects/decoy.cfg</Filename>
		      </Standard>
		      <Object>
		        <Variations>
		          <Item>
		            <Filename>data/config/objects/real.prp</Filename>
		          </Item>
		        </Variations>
		      </Object>
		    </Values>
		  </Asset>
		</Assets>
		""";

	[Fact]
	public void Filename_outside_the_variation_path_is_not_a_config()
	{
		IslandAssetResolution result = Read(DecoyFilename, "200").Resolve(Placement("200"));

		// The shipped path is Asset/Values/Object/Variations/Item/Filename; a Filename under
		// Values/Standard names something else and must not be offered as the graphic.
		Assert.Equal("data/config/objects/real.prp", result.ConfigPath);
	}

	private const string TwoRecords = """
		<Assets>
		  <Asset>
		    <Template>Building</Template>
		    <Values>
		      <Standard>
		        <GUID>300</GUID>
		      </Standard>
		      <Object>
		        <Variations>
		          <Item>
		            <Filename>data/config/objects/first.cfg</Filename>
		          </Item>
		        </Variations>
		      </Object>
		    </Values>
		  </Asset>
		  <Asset>
		    <Template>Building</Template>
		    <Values>
		      <Standard>
		        <GUID>300</GUID>
		      </Standard>
		    </Values>
		  </Asset>
		</Assets>
		""";

	[Fact]
	public void Two_records_for_one_guid_are_reported_not_silently_picked()
	{
		IslandAssetResolution result = Read(TwoRecords, "300").Resolve(Placement("300"));

		Assert.Null(result.ConfigPath);
		Assert.Contains("2 Asset records", result.Reason);
	}

	private const string ThreeVariations = """
		<Assets>
		  <Asset>
		    <Template>Building</Template>
		    <Values>
		      <Standard>
		        <GUID>400</GUID>
		      </Standard>
		      <Object>
		        <Variations>
		          <Item><Filename>a.cfg</Filename></Item>
		          <Item><Filename>b.cfg</Filename></Item>
		          <Item><Filename>c.cfg</Filename></Item>
		        </Variations>
		      </Object>
		    </Values>
		  </Asset>
		</Assets>
		""";

	[Fact]
	public void Variation_selects_the_vector_entry_by_modulo()
	{
		IslandAssetIndex index = Read(ThreeVariations, "400");

		Assert.Equal("a.cfg", index.Resolve(Placement("400", "0")).ConfigPath);
		Assert.Equal("c.cfg", index.Resolve(Placement("400", "2")).ConfigPath);
		Assert.Equal("b.cfg", index.Resolve(Placement("400", "4")).ConfigPath);
		// sub_140ca60e0 reads the variation unsigned: -1 is 0xFFFFFFFF, and 0xFFFFFFFF % 3 = 0.
		Assert.Equal("a.cfg", index.Resolve(Placement("400", "-1")).ConfigPath);
	}
}
