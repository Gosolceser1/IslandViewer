using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using IslandEditor.Core.Data;
using IslandEditor.Core.Rendering;
using IslandEditor.Core.Terrain;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using SharpGen.Runtime;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using Vortice.Dxc;
using Vortice.Mathematics;
using static Vortice.Direct3D12.D3D12;

namespace IslandEditor.Viewer;

/// <summary>Image-based-lighting cubes, BRDF and generic texture upload helpers.</summary>
public sealed partial class Dx12Viewer
{
	/// <summary>
	/// Loads <c>&lt;DiffuseCubePath0/1&gt;</c> into terrain slots t9 and t10. A missing cube is a 1×1
	/// zero face (neutral irradiance), never the non-complex constant (0.30, 0.37, 0.40).
	/// </summary>
	private void CreateIrradianceCubes()
	{
		string? path0 = _terrain?.DiffuseCubePath0;
		string? path1 = _terrain?.DiffuseCubePath1;
		_irradiance0 = LoadIrradianceCube(path0, "DiffuseCubePath0", out _irradiance0Format, out _irradiance0Mips, out bool has0, out _);
		_irradiance1 = LoadIrradianceCube(path1, "DiffuseCubePath1", out _irradiance1Format, out _irradiance1Mips, out bool has1, out _);
		// cPrefilteredCubeMapLerpFac is not a constant: PrefilteredCubeSelection.Select(<Time>)
		// picks the cube pair and the blend factor (functions_pbr_lighting.fxh:21-36). The resolved
		// value is computed in Terrain from the ambient's <Time>.
		_irradianceLerp = _terrain?.IrradianceLerp ?? 0f;
		if (!has0 || !has1)
		{
			Console.WriteLine("RenderOmission  shade: one prefiltered diffuse cube did not resolve; EnvIrradiance uses the resolved cube (a missing cube is a 1x1 zero face)");
		}
		Console.WriteLine($"shade    EnvIrradiance cPrefilteredCubeMapLerpFac {_irradianceLerp:0.###} from PrefilteredCubeSelection.Select(<Time>) (functions_pbr_lighting.fxh:21-36)");
		_environmentRotation = _terrain?.EnvironmentRotation ?? 0f;
		if (_terrain?.EnvironmentRotation is float environmentRotation)
		{
			Console.WriteLine($"shade    EnvIrradiance <EnvironmentRotation> {environmentRotation.ToString(System.Globalization.CultureInfo.InvariantCulture)} rad about +Y applied to the cube direction (cMtxEnvironmentRotation = CreateRotationY, GameLightSettings.EnvironmentRotationMatrix)");
		}
		else
		{
			Console.WriteLine("RenderOmission  shade: <EnvironmentRotation> is absent from the ambient; EnvIrradiance samples the cube with the identity rotation");
		}
		WriteCubeSrv(_srvHeap.GetCPUDescriptorHandleForHeapStart(), 9, _irradiance0, _irradiance0Format, _irradiance0Mips);
		WriteCubeSrv(_srvHeap.GetCPUDescriptorHandleForHeapStart(), 10, _irradiance1, _irradiance1Format, _irradiance1Mips);
		CreateSpecularCubes();
	}

	/// <summary>
	/// <c>&lt;SpecularCubePath0/1&gt;</c> plus the shipped BRDF LUT
	/// <c>data/graphics/effects/brdf/prefiltered_environment_brdf.dds</c> (renderer.c:412559).
	/// Terrain slots t11, t12, t13. A missing file is a 1x1 zero, which makes the environment term 0.
	/// </summary>
	private void CreateSpecularCubes()
	{
		_spec0 = LoadIrradianceCube(_terrain?.SpecularCubePath0, "SpecularCubePath0", out Format format0, out int mips0, out bool has0, out int edge0, "specular");
		_spec1 = LoadIrradianceCube(_terrain?.SpecularCubePath1, "SpecularCubePath1", out Format format1, out int mips1, out bool has1, out int edge1, "specular");
		int edge = has0 ? edge0 : has1 ? edge1 : 1;
		_specCubeLog2 = edge > 1 ? MathF.Log2(edge) : 0f;
		if (has0 || has1)
		{
			RenderProvenance.DeclareGame("shade.specCubeLog2", _specCubeLog2, "constants.fxh:135", "log2 of the loaded specular cube edge");
		}
		else
		{
			RenderProvenance.DeclareConstant("shade.specCubeLog2", 0, "no specular cube resolved");
		}
		_brdf = LoadBrdf();
		_spec0Format = format0; _spec0Mips = mips0;
		_spec1Format = format1; _spec1Mips = mips1;
		CpuDescriptorHandle start = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		WriteCubeSrv(start, 11, _spec0, format0, mips0);
		WriteCubeSrv(start, 12, _spec1, format1, mips1);
		WriteTexture2DSrv(start, 13, _brdf, _brdfFormat, _brdfMips);
	}

	private ID3D12Resource LoadIrradianceCube(string? declared, string element, out Format format, out int mips, out bool resolved, out int edge, string label = "EnvIrradiance")
	{
		format = Format.R16G16B16A16_Float;
		mips = 1;
		edge = 1;
		resolved = false;
		if (string.IsNullOrWhiteSpace(declared) || _textureReader == null)
		{
			Console.WriteLine($"RenderOmission  shade: <{element}> is not in the ambient document; cPrefilteredDiffuseCube is a 1x1 zero face");
			return CreateZeroCube(format, 1);
		}
		string normalised = declared.Replace('\\', '/');
		byte[]? dds = _textureReader(normalised) ?? _textureReader(declared);
		if (dds == null)
		{
			Console.WriteLine($"NOT FOUND  <{element}> {declared}");
			Console.WriteLine($"RenderOmission  shade: <{element}> names {declared}, which is not in this source; cPrefilteredDiffuseCube is a 1x1 zero face");
			return CreateZeroCube(format, 1);
		}
		if (!TryParseIrradianceCube(dds, out int width, out int height, out mips, out format, out int dataOffset, out bool block, out int bytesPerTexel, out string why))
		{
			Console.WriteLine($"RenderOmission  shade: <{element}> {normalised} is not an irradiance cube this pass can upload ({why}); using a 1x1 zero face");
			format = Format.R16G16B16A16_Float;
			mips = 1;
			return CreateZeroCube(format, 1);
		}
		resolved = true;
		edge = width;
		ID3D12Resource cube = UploadCube(dds, width, height, mips, format, dataOffset, block, bytesPerTexel);
		string cite = label == "specular" ? "functions_pbr_lighting.fxh:190-191" : "functions_pbr_lighting.fxh:367-370";
		Console.WriteLine($"shade    {label} {element} {normalised}  {width}x{height} {format}  {mips} mip(s)  ({cite})");
		return cube;
	}

	/// <summary>
	/// The BRDF LUT the specular term samples (functions_pbr_lighting.fxh:204). The path is the one
	/// FUN_141e78050 loads (renderer.c:412559), not an ambient field.
	/// </summary>
	private ID3D12Resource LoadBrdf()
	{
		const string path = "data/graphics/effects/brdf/prefiltered_environment_brdf.dds";
		_brdfFormat = Format.R16G16B16A16_Float;
		_brdfMips = 1;
		byte[]? dds = _textureReader?.Invoke(path);
		if (dds == null)
		{
			Console.WriteLine($"NOT FOUND  {path}");
			Console.WriteLine("RenderOmission  shade: cPrefilteredBRDF (functions_pbr_lighting.fxh:204) did not resolve; the environment specular scale is 0");
			return UploadFlat(Format.R16G16B16A16_Float, 8);
		}
		if (!TryParseBrdf(dds, out int width, out int height, out _brdfMips, out _brdfFormat, out int dataOffset, out bool block, out int bytesPerTexel, out string why))
		{
			Console.WriteLine($"RenderOmission  shade: cPrefilteredBRDF {path} is not a 2D texture this pass can upload ({why}); the environment specular scale is 0");
			_brdfFormat = Format.R16G16B16A16_Float;
			_brdfMips = 1;
			return UploadFlat(Format.R16G16B16A16_Float, 8);
		}
		Console.WriteLine($"shade    cPrefilteredBRDF {path}  {width}x{height} {_brdfFormat}  {_brdfMips} mip(s)  (functions_pbr_lighting.fxh:204, renderer.c:412559)");
		return Upload2D(dds, width, height, _brdfMips, _brdfFormat, dataOffset, block, bytesPerTexel);
	}

	private ID3D12Resource UploadFlat(Format format, int bytesPerTexel)
	{
		byte[] pixel = new byte[bytesPerTexel];
		return Upload2D(pixel, 1, 1, 1, format, 0, false, bytesPerTexel);
	}

	private ID3D12Resource Upload2D(byte[] source, int width, int height, int mips, Format format, int dataOffset, bool block, int bytesPerTexel)
	{
		return Upload2D(source, width, height, mips, format, dataOffset, block, bytesPerTexel, ResourceStates.PixelShaderResource);
	}

	/// <param name="finalState">
	/// The state the texture is left in. A texture whose vertex shader samples it (the waterfall tracks)
	/// must be <c>AllShaderResource</c>: a PIXEL_SHADER_RESOURCE-only texture in a table that is
	/// visible to all stages is a debug-layer error (d3d12:538).
	/// </param>
	private ID3D12Resource Upload2D(byte[] source, int width, int height, int mips, Format format, int dataOffset, bool block, int bytesPerTexel, ResourceStates finalState)
	{
		ResourceDescription description = ResourceDescription.Texture2D(format, (uint)width, (uint)height, 1, (ushort)mips);
		ID3D12Resource texture = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[mips];
		uint[] rowCounts = new uint[mips];
		ulong[] rowSizes = new ulong[mips];
		_device.GetCopyableFootprints(description, 0, (uint)mips, 0, footprints, rowCounts, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		int cursor = dataOffset;
		for (int mip = 0; mip < mips; mip++)
		{
			int mipWidth = Math.Max(1, width >> mip);
			int mipHeight = Math.Max(1, height >> mip);
			int rowBytes = block ? Math.Max(1, (mipWidth + 3) / 4) * bytesPerTexel : mipWidth * bytesPerTexel;
			int rows = block ? Math.Max(1, (mipHeight + 3) / 4) : mipHeight;
			uint rowPitch = footprints[mip].Footprint.RowPitch;
			int destination = (int)footprints[mip].Offset;
			for (int row = 0; row < rows; row++)
			{
				if (cursor + rowBytes <= source.Length)
				{
					source.AsSpan(cursor, rowBytes).CopyTo(mapped.Slice(destination + (row * (int)rowPitch), rowBytes));
				}
				cursor += rowBytes;
			}
		}
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			for (int mip = 0; mip < mips; mip++)
			{
				list.CopyTextureRegion(new TextureCopyLocation(texture, (uint)mip), 0, 0, 0, new TextureCopyLocation(upload, footprints[mip]), null);
			}
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, finalState);
		});
		return texture;
	}

	private void WriteTexture2DSrv(CpuDescriptorHandle heapStart, int slot, ID3D12Resource resource, Format format, int mips)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = heapStart;
		handle.Ptr = UIntPtr.Add(handle.Ptr, (int)(increment * (uint)slot));
		ShaderResourceViewDescription view = new()
		{
			Format = format,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = 5768,
		};
		view.Texture2D.MostDetailedMip = 0;
		view.Texture2D.MipLevels = (uint)Math.Max(1, mips);
		view.Texture2D.PlaneSlice = 0;
		view.Texture2D.ResourceMinLODClamp = 0f;
		_device.CreateShaderResourceView(resource, view, handle);
	}

	private static bool TryParseBrdf(byte[] dds, out int width, out int height, out int mips, out Format format, out int dataOffset, out bool block, out int bytesPerTexel, out string why)
	{
		width = height = mips = 0;
		format = Format.Unknown;
		dataOffset = 128;
		block = false;
		bytesPerTexel = 0;
		why = "";
		if (dds.Length < 128 || BitConverter.ToUInt32(dds, 0) != 0x20534444)
		{
			why = "not a DDS";
			return false;
		}
		height = BitConverter.ToInt32(dds, 12);
		width = BitConverter.ToInt32(dds, 16);
		mips = BitConverter.ToInt32(dds, 28);
		if (mips <= 0)
		{
			mips = 1;
		}
		uint caps2 = BitConverter.ToUInt32(dds, 112);
		if ((caps2 & 0x200u) != 0 || width <= 0 || height <= 0)
		{
			why = "header is a cube or empty";
			return false;
		}
		uint fourCc = BitConverter.ToUInt32(dds, 84);
		if (fourCc == 0x30315844 && dds.Length >= 148)
		{
			uint dxgi = BitConverter.ToUInt32(dds, 128);
			dataOffset = 148;
			if (dxgi == 10)
			{
				format = Format.R16G16B16A16_Float;
				bytesPerTexel = 8;
				return true;
			}
			if (dxgi == 34)
			{
				format = Format.R16G16_Float;
				bytesPerTexel = 4;
				return true;
			}
			why = $"DXGI format {dxgi} is not R16G16B16A16_FLOAT or R16G16_FLOAT";
			return false;
		}
		if (fourCc == 113)
		{
			format = Format.R16G16B16A16_Float;
			bytesPerTexel = 8;
			dataOffset = 128;
			return true;
		}
		why = $"fourCC 0x{fourCc:X8} is not a float BRDF LUT";
		return false;
	}

	private void WriteCubeSrv(CpuDescriptorHandle heapStart, int slot, ID3D12Resource resource, Format format, int mips)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle handle = heapStart;
		handle.Ptr = UIntPtr.Add(handle.Ptr, (int)(increment * (uint)slot));
		ShaderResourceViewDescription view = new()
		{
			Format = format,
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.TextureCube,
			Shader4ComponentMapping = 5768,
		};
		view.TextureCube.MostDetailedMip = 0;
		view.TextureCube.MipLevels = (uint)Math.Max(1, mips);
		view.TextureCube.ResourceMinLODClamp = 0f;
		_device.CreateShaderResourceView(resource, view, handle);
	}

	private ID3D12Resource CreateZeroCube(Format format, int mips)
	{
		int texel = format == Format.R16G16B16A16_Float ? 8 : 16;
		byte[] pixel = new byte[6 * Math.Max(1, mips) * texel];
		return UploadCube(pixel, 1, 1, mips, format, 0, block: false, bytesPerTexel: texel);
	}

	private ID3D12Resource UploadR32(float[] pixels, int width, int height)
	{
		ResourceDescription description = ResourceDescription.Texture2D(Format.R32_Float, (uint)width, (uint)height, 1, 1);
		ID3D12Resource texture = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		uint rowPitch = footprints[0].Footprint.RowPitch;
		for (int y = 0; y < height; y++)
		{
			MemoryMarshal.AsBytes(pixels.AsSpan(y * width, width)).CopyTo(mapped.Slice((int)(y * rowPitch), width * 4));
		}
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			list.CopyTextureRegion(new TextureCopyLocation(texture, 0), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]), null);
			// The only R32 texture is the prop height field, which the prop and shadow VERTEX shaders
			// sample (AdaptTerrainHeight, prop_simple_pbr.fx:285-289) through a ShaderVisibility.All
			// table, so it must be readable by non-pixel stages too (d3d12:538 expected 0xC0).
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		});
		return texture;
	}

	private ID3D12Resource UploadCube(byte[] source, int width, int height, int mips, Format format, int dataOffset, bool block, int bytesPerTexel)
	{
		ResourceDescription description = new()
		{
			Dimension = ResourceDimension.Texture2D,
			Width = (ulong)width,
			Height = (uint)height,
			DepthOrArraySize = 6,
			MipLevels = (ushort)mips,
			Format = format,
			SampleDescription = new SampleDescription(1, 0),
			Layout = TextureLayout.Unknown,
			Flags = ResourceFlags.None,
		};
		ID3D12Resource cube = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		int subresources = 6 * mips;
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[subresources];
		uint[] rowCounts = new uint[subresources];
		ulong[] rowSizes = new ulong[subresources];
		_device.GetCopyableFootprints(description, 0, (uint)subresources, 0, footprints, rowCounts, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		Span<byte> mapped = upload.Map<byte>(0, (int)totalBytes);
		int cursor = dataOffset;
		for (int face = 0; face < 6; face++)
		{
			for (int mip = 0; mip < mips; mip++)
			{
				int mipWidth = Math.Max(1, width >> mip);
				int mipHeight = Math.Max(1, height >> mip);
				int rowBytes;
				int rows;
				if (block)
				{
					rowBytes = Math.Max(1, (mipWidth + 3) / 4) * 16;
					rows = Math.Max(1, (mipHeight + 3) / 4);
				}
				else
				{
					rowBytes = mipWidth * bytesPerTexel;
					rows = mipHeight;
				}
				int sub = face * mips + mip;
				uint rowPitch = footprints[sub].Footprint.RowPitch;
				int destination = (int)footprints[sub].Offset;
				for (int row = 0; row < rows; row++)
				{
					if (cursor + rowBytes <= source.Length)
					{
						source.AsSpan(cursor, rowBytes).CopyTo(mapped.Slice(destination + (row * (int)rowPitch), rowBytes));
					}
					cursor += rowBytes;
				}
			}
		}
		upload.Unmap(0, null);
		SubmitCopy(list =>
		{
			for (int sub = 0; sub < subresources; sub++)
			{
				list.CopyTextureRegion(new TextureCopyLocation(cube, (uint)sub), 0, 0, 0, new TextureCopyLocation(upload, footprints[sub]), null);
			}
			// The irradiance cubes sit in the prop root signature's last table, whose visibility is All
			// because its t5 (height) is read by the vertex shader; the debug layer therefore requires
			// NON_PIXEL | PIXEL for every resource in it (d3d12:538 expected 0xC0). Splitting the table
			// would exceed the 64-DWORD root limit (56 + 6 tables + 2 = 64).
			list.ResourceBarrierTransition(cube, ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		});
		return cube;
	}

	private static bool TryParseIrradianceCube(byte[] dds, out int width, out int height, out int mips, out Format format, out int dataOffset, out bool block, out int bytesPerTexel, out string why)
	{
		width = height = mips = 0;
		format = Format.Unknown;
		dataOffset = 128;
		block = false;
		bytesPerTexel = 0;
		why = "";
		if (dds.Length < 128 || BitConverter.ToUInt32(dds, 0) != 0x20534444)
		{
			why = "not a DDS";
			return false;
		}
		height = BitConverter.ToInt32(dds, 12);
		width = BitConverter.ToInt32(dds, 16);
		mips = BitConverter.ToInt32(dds, 28);
		if (mips <= 0)
		{
			mips = 1;
		}
		uint fourCc = BitConverter.ToUInt32(dds, 84);
		uint caps2 = BitConverter.ToUInt32(dds, 112);
		bool cube = (caps2 & 0x200u) != 0;
		if (fourCc == 113)
		{
			format = Format.R16G16B16A16_Float;
			bytesPerTexel = 8;
			dataOffset = 128;
		}
		else if (fourCc == 0x30315844 && dds.Length >= 148)
		{
			uint dxgi = BitConverter.ToUInt32(dds, 128);
			uint misc = BitConverter.ToUInt32(dds, 136);
			cube |= (misc & 0x4u) != 0;
			dataOffset = 148;
			if (dxgi == 10)
			{
				format = Format.R16G16B16A16_Float;
				bytesPerTexel = 8;
			}
			else if (dxgi == 96)
			{
				format = Format.BC6H_Sf16;
				block = true;
				bytesPerTexel = 16;
			}
			else
			{
				why = $"DXGI format {dxgi} is not R16G16B16A16_FLOAT or BC6H_SF16";
				return false;
			}
		}
		else
		{
			why = $"fourCC 0x{fourCc:X8} is not A16B16G16R16F (113) or DX10";
			return false;
		}
		if (!cube || width <= 0 || height <= 0 || width != height)
		{
			why = $"header {width}x{height} caps2 0x{caps2:X8} is not a square cube";
			return false;
		}
		return true;
	}

	/// <summary>2×2 box average per level, the same filter the decompiled editor's PSBakeMip uses.</summary>
	private static byte[][] BuildGlossMipChain(byte[] source, int size, out int[] sizes)
	{
		List<byte[]> levels = [source];
		List<int> levelSizes = [size];
		int current = size;
		while (current > 1)
		{
			int half = Math.Max(1, current / 2);
			byte[] next = new byte[half * half];
			for (int y = 0; y < half; y++)
			{
				for (int x = 0; x < half; x++)
				{
					int sum = 0;
					for (int dy = 0; dy < 2; dy++)
					{
						int sy = Math.Min(current - 1, y * 2 + dy);
						for (int dx = 0; dx < 2; dx++)
						{
							int sx = Math.Min(current - 1, x * 2 + dx);
							sum += source[sy * current + sx];
						}
					}
					next[y * half + x] = (byte)((sum + 2) / 4);
				}
			}
			levels.Add(next);
			levelSizes.Add(half);
			source = next;
			current = half;
		}
		sizes = [.. levelSizes];
		return [.. levels];
	}
}
