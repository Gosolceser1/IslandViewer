using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;
using IslandEditor.Viewer;

namespace IslandEditor.Tests;

/// <summary>
/// Item 4's confirmed rule: the ocean block's colours come from the session's <c>amb_*</c> preset
/// (the captured session binds the Celtic document this test reads), gamma-decoded with
/// <c>pow(x, 2.2)</c> (<c>functions.fxh:107 GammaToLinear</c>, applied at
/// <c>141dab15d</c>/<c>141dab1b9</c>); the scalar fields are uploaded unchanged. This reads the
/// shipped Celtic ambient document the frame-12088/21767 captures bind, so the input is game data
/// rather than a fixture. The session field that names the preset is NOT FOUND — see the
/// <c>NF-WATER water.ambient.session</c> omission in <c>WaterSettings</c>.
/// </summary>
public sealed class OceanPresetTests
{
	[Fact]
	public void CelticAmbientColoursAreGammaDecodedAndScalarsUnchanged()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno117);
		Assert.False(string.IsNullOrEmpty(folder), "no 117 install");
		using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder!, "maindata"));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		string path = source.Paths.First(candidate =>
			candidate.Contains("ambientsettings", StringComparison.OrdinalIgnoreCase)
			&& candidate.Contains("amb_celtic_", StringComparison.OrdinalIgnoreCase)
			&& candidate.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));
		string text = System.Text.Encoding.UTF8.GetString(source.Read(path));
		AmbientWater? ambient = AmbientWater.Parse(Path.GetFileNameWithoutExtension(path), path, text);
		Assert.NotNull(ambient);
		Assert.NotNull(ambient!.Deep);
		Assert.NotNull(ambient.Shallow);

		// The decode is what the pass uploads; it must be the exact pow(2.2) of the document's triple.
		Vector3 linear = WaterSettings.GammaToLinear(ambient.Deep!.Value);
		Vector3 expected = new(
			MathF.Pow(ambient.Deep.Value.X, 2.2f),
			MathF.Pow(ambient.Deep.Value.Y, 2.2f),
			MathF.Pow(ambient.Deep.Value.Z, 2.2f));
		Assert.Equal(expected.X, linear.X, 6);
		Assert.Equal(expected.Y, linear.Y, 6);
		Assert.Equal(expected.Z, linear.Z, 6);
		// The scalar surface terms are shipped values and are not gamma-decoded.
		if (ambient.ViewDepth is { } viewDepth)
		{
			Assert.True(viewDepth > 0f);
		}
		// A shipped triple is not a viewer default: the document carries it, so it must not be black.
		Assert.True(ambient.Deep.Value.LengthSquared() > 0f);
		Assert.True(ambient.Shallow!.Value.LengthSquared() > 0f);
	}

	/// <summary>
	/// The two Celtic presets both ship; they carry the same deep/shallow/ViewDepth but different
	/// scatter strength and different wave sets. Frame 21767's cbWater binds ScatterStrength 0.15,
	/// i.e. <c>amb_celtic_01</c>, while trader_02's <c>GlobalAmbientName</c> resolves
	/// <c>amb_celtic_03</c> (0.10) — the mismatch the viewer reports as
	/// <c>NF-WATER water.ambient.session</c> instead of substituting a preset. Values from the region
	/// table in the trunk's <c>docs/anno117/WATER.md</c>, re-read here from the shipped documents.
	/// </summary>
	[Fact]
	public void CelticPresetsCarryTheScatterValuesThatDistinguishTheSession()
	{
		AmbientWater one = Read("amb_celtic_01");
		AmbientWater three = Read("amb_celtic_03");

		Assert.Equal(0.15f, one.ScatterStrength!.Value, 4);
		Assert.Equal(0.10f, three.ScatterStrength!.Value, 4);
		Assert.Equal(one.Deep, three.Deep);
		Assert.Equal(one.Shallow, three.Shallow);
		Assert.Equal(one.ViewDepth, three.ViewDepth);
		Assert.Equal(80000f, one.OffshoreWaveFetch!.Value, 2);
		Assert.Equal(13f, one.OffshoreWaveWindSpeed!.Value, 3);
		Assert.Equal(120000f, three.OffshoreWaveFetch!.Value, 2);
		Assert.Equal(21.5f, three.OffshoreWaveWindSpeed!.Value, 2);

		// The remaining 117 <Water> fields are read and exposed; they have no consumer in this build,
		// which the omission `RO-WATER water.ambient.117` names.
		Assert.NotNull(one.ScatterColor);
		Assert.Equal(0.45f, one.ScatterColor!.Value.X, 4);
		Assert.Equal(0.59f, one.ScatterColor.Value.Y, 4);
		Assert.Equal(0.63f, one.ScatterColor.Value.Z, 4);
		Assert.Equal(0.3f, one.AbsorptionShallow!.Value, 4);
		Assert.Equal(0.999f, one.ShallowWaterDepth!.Value, 4);
		Assert.Equal(2.8f, one.AbsorptionSmoothness!.Value, 4);
		Assert.Equal(0.1f, one.WaveScatterScale0!.Value, 4);
		Assert.Equal(0.1f, one.WaveScatterScale1!.Value, 4);
		// Celtic carries no <SpraySizeFactor>; Egypt ships 0.6 (the same table).
		Assert.Null(one.SpraySizeFactor);
		AmbientWater egypt = Read("amb_egypt_01");
		Assert.Equal(0.6f, egypt.SpraySizeFactor!.Value, 4);
	}

	private static AmbientWater Read(string name)
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno117);
		Assert.False(string.IsNullOrEmpty(folder), "no 117 install");
		using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder!, "maindata"));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		string path = source.Paths.First(candidate =>
			candidate.EndsWith(name + ".xml", StringComparison.OrdinalIgnoreCase));
		return AmbientWater.Parse(name, path, System.Text.Encoding.UTF8.GetString(source.Read(path)))!;
	}
}
