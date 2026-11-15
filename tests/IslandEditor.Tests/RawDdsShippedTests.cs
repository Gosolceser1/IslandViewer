using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Viewer;
using Vortice.DXGI;
using Xunit;

namespace IslandEditor.Tests;

/// <summary>
/// <see cref="RawDds"/> against the files that actually ship, read out of <c>maindata</c> rather than a
/// synthesised header. RawDdsTests pins the header shapes; this pins the three water
/// resources the ocean samples, which the reader used to refuse outright:
/// <list type="bullet">
/// <item><c>waves_small_xz.dds</c> / <c>waves_small_y.dds</c> — BC6H <b>SF16</b> (dxgi 96) 512×512×48 volume;</item>
/// <item><c>noise_3d.dds</c> — R8 64³ volume declared with <c>DDPF_LUMINANCE</c>, not a FourCC;</item>
/// <item><c>perlin_noise.dds</c> — legacy FourCC 113 (<c>D3DFMT_A16B16G16R16F</c>) 64² half-float.</item>
/// </list>
/// The whole chain is checked against the file length, so a wrong depth or mip depth-shrink shows up as a
/// byte mismatch instead of a plausible-looking resource. Skips (visibly, not silently) when no install
/// is present on this machine.
/// </summary>
public class RawDdsShippedTests
{
	private static readonly (string Path, Format Format, int Width, int Height, int Depth, int Levels)[] Water =
	[
		("data/graphics/effects/water/waves_small_xz.dds", Format.BC6H_Sf16, 512, 512, 48, 1),
		("data/graphics/effects/water/waves_small_y.dds", Format.BC6H_Sf16, 512, 512, 48, 1),
		("data/graphics/effects/noise/noise_3d.dds", Format.R8_UNorm, 64, 64, 64, 7),
		("data/graphics/effects/noise/perlin_noise.dds", Format.R16G16B16A16_Float, 64, 64, 1, 7),
	];

	[Fact]
	public void ShippedWaterResourcesParseToTheirWholeFile()
	{
		string? folder = GameInstallLocator.Find(GameProfiles.Anno1800);
		Assert.True(folder != null && GameInstall.TryDetect(folder, out GameInstall? install, out _),
			"this test reads the shipped water resources; set ANNO1800_DIR to an Anno 1800 install " +
			"(a skip would report a pass without having checked the data)");
		string? archive = GameInstall.Detect(folder!).ArchiveFolder;
		using GameFileDatabase database = GameFileDatabase.Open(archive);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		foreach ((string path, Format format, int width, int height, int depth, int levels) in Water)
		{
			Assert.True(index.TryFind(path, out RdaFileSystemEntry entry), path + " is not in the index");
			byte[] bytes = reader.Read(entry);
			Assert.True(RawDds.TryParse(bytes, out RawDds? raw), path + " was refused by RawDds");
			Assert.Equal(format, raw!.Format);
			Assert.Equal(width, raw.Width);
			Assert.Equal(height, raw.Height);
			Assert.Equal(depth, raw.Depth);
			Assert.Equal(levels, raw.Levels);
			// Every byte of the file is accounted for by the chain: the last level ends exactly at the end.
			int end = raw.Offsets[^1] + (raw.Pitches[^1] * raw.Rows[^1] * Math.Max(1, raw.Depth >> (raw.Levels - 1)));
			Assert.Equal(bytes.Length, end);
		}
	}
}

