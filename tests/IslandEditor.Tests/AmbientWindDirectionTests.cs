using System.Numerics;
using IslandEditor.Sequence;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// The ambient <c>&lt;WindDirection&gt;</c> field: the one shipped value that feeds
/// <c>cbPerFrame.cWindDirection</c> (<c>OceanFftConstants.WindDirection</c>).
///
/// <para>
/// The document is the engine's FileDB text dialect (every element closes with a bare <c>&lt;/&gt;</c>),
/// so a well-formed-XML reader is not usable. The field ships in 7 of the 116 extracted ambient documents,
/// always as a two-component <c>&lt;x&gt;/&lt;y&gt;</c> block; the other documents do not carry it, which
/// must stay <c>null</c> (never a substituted value).
/// </para>
/// </summary>
public sealed class AmbientWindDirectionTests
{
	/// <summary>A document that carries the field: its own two components come back, in order.</summary>
	[Fact]
	public void ParsesTheShippedTwoComponentBlock()
	{
		const string document = """
			<WindDirection>
			  <x>0.6368</>
			  <y>0.7710</>
			</>
			<WindStrength>1.111000</>
			<Water>
			""";

		AmbientWater water = AmbientWater.Parse("moderate_session_2", "ambientsettings/local/moderate_session_2.xml", document);

		Assert.NotNull(water.WindDirection);
		Vector2 direction = water.WindDirection.Value;
		Assert.Equal(0.6368f, direction.X, 4);
		Assert.Equal(0.7710f, direction.Y, 4);
	}

	/// <summary>
	/// A document without the field (the other 109) leaves it null: the ocean FFT then reports the omission
	/// instead of being handed an invented direction.
	/// </summary>
	[Fact]
	public void AbsentFieldStaysNull()
	{
		const string document = """
			<WindStrength>1.111000</>
			<Water>
			  <WaveSize>850.000000</>
			</>
			""";

		AmbientWater water = AmbientWater.Parse("south_america_caribic_01", "ambientsettings/local/south_america_caribic_01.xml", document);

		Assert.Null(water.WindDirection);
		// The neighbouring wave field still parses, so the null above is the field's absence and not a
		// document the reader failed to read at all.
		Assert.Equal(850f, water.WaveSize);
	}

	/// <summary>
	/// The chain's constant block takes the document's direction when the document carries one, and the
	/// labelled neutral unit vector only when it does not — the value <c>ShippedOceanFftChain</c> copies to
	/// <c>cbPerFrame+248</c>, which is <c>csInitWaveHeightMap</c>'s <c>cWindDirection</c>.
	/// </summary>
	[Fact]
	public void ConstantBlockUsesTheShippedDirectionOrTheLabelledNeutralOne()
	{
		// Every field the spectrum needs; only <WindDirection> differs between the two records.
		AmbientWater Ambient(Vector2? direction) => new(
			Name: "test", Path: "test.xml", Deep: null, Shallow: null, ViewDepth: null, Absorption: null,
			WaveSize: 850f, WaveAmplitude: 0.5f, WaveChoppiness: 1.4f, WindDamping: 0.3f, WindStrength: 1.111f,
			WaveSeed: 13f, LightDepth: null, CausticsIntensity: null, WindDirection: direction);

		OceanFftConstants? shipped = OceanFftConstants.From(Ambient(new Vector2(0.6368f, 0.7710f)), 0.0);
		Assert.NotNull(shipped);
		Assert.Equal(0.6368f, shipped.WindDirection.X, 4);
		Assert.Equal(0.7710f, shipped.WindDirection.Y, 4);

		OceanFftConstants? absent = OceanFftConstants.From(Ambient(null), 0.0);
		Assert.NotNull(absent);
		Assert.Equal(OceanFftConstants.ViewerWindDirection, absent.WindDirection);
		Assert.Equal(1f, absent.WindDirection.Length(), 5);
	}
}
