using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// The only place a descriptor-validity resource (1x1 texel, one BC block, 1x1x1 volume, 1x1 cube) is
/// created. Each goes through <see cref="Placeholders.Register"/> with a name and the reason, so every
/// descriptor write that binds it prints <c>RO-PLACEHOLDER-BOUND</c>. All texels are zero unless the
/// caller passes the shader's documented neutral (for example depth 1.0 = lit, psShadow2Obj).
/// </summary>
public sealed partial class Dx12Viewer
{
	private ID3D12Resource Placeholder2D(string name, string reason, byte[] texel, int width, int height, Format format, bool block, int bytesPerTexel,
		ResourceStates finalState = ResourceStates.PixelShaderResource) =>
		Placeholders.Register(Upload2D(texel, width, height, 1, format, 0, block, bytesPerTexel, finalState), name, reason);

	private ID3D12Resource PlaceholderVolume(string name, string reason, byte[] data, Format format, int width, int height, int depth) =>
		Placeholders.Register(UploadWaveVolume(data, format, width, height, depth), name, reason);

	/// <summary>A 1x1 all-zero texture of <paramref name="format"/>.</summary>
	private ID3D12Resource PlaceholderFlat(string name, string reason, Format format, int bytesPerTexel) =>
		Placeholder2D(name, reason, new byte[bytesPerTexel], 1, 1, format, false, bytesPerTexel);

	/// <summary>A 1x1 all-zero cube (6 faces x <paramref name="mips"/>).</summary>
	private ID3D12Resource PlaceholderZeroCube(string name, string reason, Format format, int mips)
	{
		int texel = format == Format.R16G16B16A16_Float ? 8 : 16;
		byte[] pixel = new byte[6 * Math.Max(1, mips) * texel];
		return Placeholders.Register(UploadCube(pixel, 1, 1, mips, format, 0, block: false, bytesPerTexel: texel), name, reason);
	}
}
