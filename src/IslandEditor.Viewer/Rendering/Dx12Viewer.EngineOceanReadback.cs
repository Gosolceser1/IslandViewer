using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// Diagnostic only (<c>ISLAND_SHIPPED_DIAG=oceanfft</c>): after the captured frame, reads back the three FFT-fed maps the
/// ocean samples, plus the six faces of the sky cube (<c>cLargeWaveDisplacementMap</c>, <c>cLargeWaveGradientMap</c>, <c>cSmallWaveGradientMap</c>, all
/// 512x512 R16G16B16A16_FLOAT) and prints per-channel min / max / mean and the count of non-zero texels, so a chain that
/// ran but produced nothing (or NaN) shows up as numbers rather than as a frame that merely looks plausible.
/// </summary>
public sealed partial class Dx12Viewer
{
	internal void DumpOceanFftMaps()
	{
		if (!ShippedDiag("oceanfft"))
		{
			return;
		}
		List<(string Name, ID3D12Resource? Texture, uint Subresource)> targets =
		[
			("cLargeWaveDisplacementMap", _oceanDisplacement, 0),
			("cLargeWaveGradientMap", _oceanLargeGradient, 0),
			("cSmallWaveGradientMap", _oceanSmallGradient, 0),
			("cPhysicalWavesMap0 (state)", _frameIndex == 0 ? _oceanSurfState1 : _oceanSurfState0, 0),
			("cPhysicalWavesMap1 (normals)", _frameIndex == 0 ? _oceanSurfNormal1 : _oceanSurfNormal0, 0),
		];
		// The engine sky cube the water reflects (cSkyRenderTarget): mip 0 of each face (subresource = face x mips).
		for (uint face = 0; face < (uint)_skyCubeFaceCount; face++)
		{
			for (uint mip = 0; mip < (uint)SkyCubeMips; mip++)
			{
				targets.Add(($"cSkyRenderTarget face {face} mip {mip}", _skyCube, (face * (uint)SkyCubeMips) + mip));
			}
		}
		// The planar reflection colour map the ocean mixes over the sky by min(0.9, a x planarReflection) (water_ocean.fx:415).
		targets.Add(("cReflectionColorMap mip 0", _reflection?.Color, 0));
		foreach ((string name, ID3D12Resource? texture, uint subresource) in targets)
		{
			if (texture == null)
			{
				Console.WriteLine($"DIAG     ocean fft readback {name}: no producer texture in this run");
				continue;
			}
			if (texture.Description.Format != Format.R16G16B16A16_Float)
			{
				Console.WriteLine($"DIAG     ocean fft readback {name}: format {texture.Description.Format}, not read");
				continue;
			}
			int mipOf = texture.Description.MipLevels > 1 ? (int)(subresource % texture.Description.MipLevels) : 0;
			int width = Math.Max(1, (int)texture.Description.Width >> mipOf), height = Math.Max(1, (int)texture.Description.Height >> mipOf);
			byte[] bytes = ReadBackSubresource(texture, subresource, ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource, out uint pitch);
			double[] min = [double.MaxValue, double.MaxValue, double.MaxValue, double.MaxValue];
			double[] max = [double.MinValue, double.MinValue, double.MinValue, double.MinValue];
			double[] sum = new double[4];
			int[] nonZero = new int[4];
			int nan = 0;
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					int at = (int)(y * pitch) + (x * 8);
					for (int c = 0; c < 4; c++)
					{
						double v = (double)BitConverter.ToHalf(bytes, at + (c * 2));
						if (double.IsNaN(v) || double.IsInfinity(v))
						{
							nan++;
							continue;
						}
						min[c] = Math.Min(min[c], v);
						max[c] = Math.Max(max[c], v);
						sum[c] += v;
						if (v != 0d)
						{
							nonZero[c]++;
						}
					}
				}
			}
			int texels = width * height;
			Console.WriteLine($"DIAG     ocean fft readback {name} {width}x{height}: " +
				string.Join("  ", Enumerable.Range(0, 4).Select(c => $"{"rgba"[c]} [{min[c]:G4} .. {max[c]:G4}] mean {(texels > 0 ? sum[c] / texels : 0):G4} non-zero {nonZero[c]}")) +
				$"  NaN/Inf {nan}");
		}
	}
}
