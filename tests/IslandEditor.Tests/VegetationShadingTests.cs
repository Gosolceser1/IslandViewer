using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;
using IslandEditor.Viewer;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// The vegetation shading diagnostics and the two ambient values that decide whether a shipped-effect
/// prop gets its sun once or three times.
/// </summary>
public sealed class VegetationShadingTests
{
	[Fact]
	public void Debug_veg_refuses_a_name_it_does_not_implement()
	{
		ArgumentException? error = null;
		try
		{
			VegDiag.Set("brighten");
		}
		catch (ArgumentException ex)
		{
			error = ex;
		}
		finally
		{
			VegDiag.Set(null);
		}

		Assert.NotNull(error);
		Assert.Contains("unlit", error.Message, StringComparison.Ordinal);
	}

	[Fact]
	public void Debug_veg_maps_each_mode_to_its_shader_value_and_clears_to_zero()
	{
		try
		{
			for (int index = 0; index < VegDiag.ModeNames.Length; index++)
			{
				VegDiag.Set(VegDiag.ModeNames[index]);
				Assert.Equal(index, (int)VegDiag.ShaderMode);
				Assert.Equal(VegDiag.ModeNames[index], VegDiag.Requested);
			}
		}
		finally
		{
			VegDiag.Set(null);
		}

		// The default run must write 0 into propAO.w, which is what a shipped term expects of the pad.
		Assert.Equal(0f, VegDiag.ShaderMode);
		Assert.Null(VegDiag.Requested);
		Assert.False(VegDiag.Active);
	}

	[Fact]
	public void Debug_veg_full_is_the_untouched_path()
	{
		try
		{
			VegDiag.Set("full");
			Assert.Equal(0f, VegDiag.ShaderMode);
			Assert.False(VegDiag.NeedsShaderBranch);
		}
		finally
		{
			VegDiag.Set(null);
		}
	}

	/// <summary>
	/// <c>functions_shadow.fxh:174-184</c> as the shipped shader evaluates it, for the two inputs the
	/// viewer can be in: the shipped document's <c>CloudShadowParams</c>, and the zeroed block the viewer
	/// wrote before this was read. The factor multiplies the sun
	/// (<c>functions_lighting_base.fxh:251</c>), so the zeroed block tripled it.
	/// </summary>
	[Theory]
	// z density, w intensity, invert, noise, expected sun multiplier (x scale and y speed only move the
	// cloud-tex lookup, and the texture is unbound, so they do not enter the factor).
	[InlineData(1.025f, 0.2f, 0f, 0f, 1f)]
	[InlineData(0f, 0f, 0f, 0f, 3f)]
	public void Cloud_shadow_factor_is_the_shipped_formula(
		float z, float w, float invert, float noise, float expected)
	{
		// functions_shadow.fxh:175
		float lerp = 1f + ((noise - 1f) * (2.75f * z));
		float difference = MathF.Abs(invert - Math.Clamp(lerp, 0f, 1f));
		float cloudShadow = Math.Clamp(MathF.Pow(difference, (2f + invert) * w), 0f, 1f);
		// functions_shadow.fxh:184
		float factor = 1f + (cloudShadow * (1f - invert) * (2f + w));

		Assert.Equal(expected, factor, 3);
	}

	/// <summary>
	/// The shipped ambient document carries the block, and the reader must map its
	/// <c>&lt;w&gt;&lt;x&gt;&lt;y&gt;&lt;z&gt;</c> child order onto <c>cCloudShadows.xyzw</c>
	/// (constants_shadow.fxh:28). Read from the installed game, because the values are game data.
	/// </summary>
	[Fact]
	public void Shipped_ambient_document_supplies_cloud_shadow_params()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno1800);
		Assert.False(string.IsNullOrEmpty(folder),
			"no Anno 1800 install was found, so the cloud-shadow fields were NOT verified (a skip would report a pass without having checked the data)");
		using GameFileDatabase database = GameFileDatabase.Open(Path.Combine(folder!, "maindata"));
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		foreach (string relative in index.Files.Select(file => file.Path)
			.Where(path => path.Contains("/ambientsettings/local/", StringComparison.OrdinalIgnoreCase) && path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
			.Take(12))
		{
			string text = System.Text.Encoding.UTF8.GetString(source.Read(relative));
			if (!text.Contains("<CloudShadowParams>", StringComparison.Ordinal))
			{
				continue;
			}
			(System.Numerics.Vector4? cloudShadows, float? invert) = AmbientSettings.ParseCloudShadows(text);
			Assert.NotNull(cloudShadows);
			// Moderate_01.xml: x 2, y 1, z 1.025, w 0.2 written as <w><x><y><z>.
			Assert.InRange(cloudShadows!.Value.X, 0.01f, 100f);
			Assert.InRange(cloudShadows.Value.Z, 0.01f, 100f);
			Assert.NotNull(invert);
			return;
		}
		throw new InvalidOperationException("no shipped ambient document carried <CloudShadowParams>; the field was NOT verified");
	}
}
