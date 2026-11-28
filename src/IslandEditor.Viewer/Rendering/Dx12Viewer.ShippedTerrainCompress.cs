using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped bake's mip and compression stages (Anno 1800, <c>terrain_baking.fx</c>):
/// <list type="number">
/// <item><c>TerrainGenerateMip</c> (:1155-1167): <c>psGenerateMip</c> point-samples level 0 of the four bake targets for
/// every lower level (:677-692, the shader's own TODO says it does not average).</item>
/// <item><c>TerrainCompressDiffuse</c> / <c>Height</c> / <c>Spec</c> / <c>Normal</c> (:1169-1205): <c>csCompressBC1</c> /
/// <c>csCompressBC4</c> write one <c>RF_R16G16B16A16_UINT</c> texel per 4x4 block (<c>0x141de996f</c>), copied into the
/// node's slice of the <c>RF_BC1</c> / <c>RF_BC4</c> array (0x21 / 0x27, <c>0x141eba720</c>). The diffuse kernel stores YCC
/// with a pow2 chroma (:765-790), which <c>psTerrain</c> decodes (<c>BAKE_YCC_COMPRESSED</c>, terrain.fxh:1058-1075).</item>
/// </list>
/// Array layout from <c>CreateBakedTerrainTexArrays</c> (ENGINE-TERRAIN-BAKE-ARRAYS.md 1.3): Diffuse and Normal 512^2 with 3
/// levels, Height and Spec 256^2 with 2 levels, so each slice set costs 172,032 + 40,960 + 40,960 + 172,032 = 425,984 B.
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>Per array (albedo, height, gloss, normal): technique, array format, its first bake-target level and its level count.</summary>
	private static readonly (string Technique, Format Array, int FirstLevel, int Levels)[] ShippedCompress =
	[
		("TerrainCompressDiffuse", Format.BC1_UNorm, 0, 3),
		("TerrainCompressHeight", Format.BC4_UNorm, 1, 2),
		("TerrainCompressSpec", Format.BC1_UNorm, 1, 2),
		("TerrainCompressNormal", Format.BC1_UNorm, 0, 3),
	];

	/// <summary>Bake-target levels: the deepest array level is target level 2 (512, 256, 128).</summary>
	private const int BakeTargetLevels = 3;

	/// <summary>csCompressBC1 / csCompressBC4 are <c>[numthreads(16, 16, 1)]</c> (terrain_baking.fx:723, :958), one thread per block.</summary>
	private const int CompressGroupEdge = 16;

	/// <summary>A BC1 or BC4 block is 8 bytes for 4x4 texels: 0.5 B per texel, the engine's ratio for 0x21/0x27 (FUN_141ebc8b0).</summary>
	private const double CompressedBytesPerTexel = 0.5;

	private sealed class ComputeTables
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		/// <summary>Per target level: (root index, first descriptor) of each table.</summary>
		public required List<(uint Parameter, int First)>[] Tables { get; init; }
	}

	private ComputeTables[]? _compressPasses;
	private ID3D12Resource[]? _shippedBakeTargets;
	/// <summary>[target, level]: one UINT block target per target level.</summary>
	private ID3D12Resource[,]? _compressTargets;
	private ID3D12DescriptorHeap? _compressHeap;
	private ID3D12DescriptorHeap? _bakeTargetRtvHeap;
	private ID3D12RootSignature? _mipRoot;
	private ID3D12PipelineState? _mipPipeline;
	private List<(uint Parameter, int First)> _mipTables = [];
	private ID3D12Resource? _mipQuad;

	/// <summary>The engine's cost of one slice set: mip-summed texels x 0.5 B per array (FUN_141ebc8b0), 425,984 B at 512^2.</summary>
	private static long ShippedSliceSetBytes(int edge)
	{
		long total = 0;
		foreach ((_, _, int first, int levels) in ShippedCompress)
		{
			for (int level = first; level < first + levels; level++)
			{
				long size = edge >> level;
				total += size * size;
			}
		}
		return (long)(total * CompressedBytesPerTexel);
	}

	/// <summary>Builds the mip and compute pipelines, the bake and compress targets and their descriptors. False when one is missing.</summary>
	private bool CreateShippedCompress(ArchiveGameDataSource source, string variantPath, int edge)
	{
		byte[] bytes = source.Read(variantPath);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, variantPath);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		_shippedBakeTargets = new ID3D12Resource[4];
		_compressTargets = new ID3D12Resource[4, BakeTargetLevels];
		_bakeTargetRtvHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.RenderTargetView, 4 * BakeTargetLevels, DescriptorHeapFlags.None, 0));
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		for (int i = 0; i < 4; i++)
		{
			// Where the engine writes the generated levels is not traced; the viewer keeps them as levels of the target.
			_shippedBakeTargets[i] = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
				ResourceDescription.Texture2D(ShippedBakeFormats[i], (uint)edge, (uint)edge, 1, BakeTargetLevels, 1, 0, ResourceFlags.AllowRenderTarget),
				ResourceStates.RenderTarget, new ClearValue(ShippedBakeFormats[i], new Vortice.Mathematics.Color4(0f, 0f, 0f, 0f)));
			for (int level = 0; level < BakeTargetLevels; level++)
			{
				_device.CreateRenderTargetView(_shippedBakeTargets[i], new RenderTargetViewDescription
				{
					Format = ShippedBakeFormats[i],
					ViewDimension = RenderTargetViewDimension.Texture2D,
					Texture2D = new Texture2DRenderTargetView { MipSlice = (uint)level },
				}, Handle(_bakeTargetRtvHeap.GetCPUDescriptorHandleForHeapStart(), rtvIncrement, (level * 4) + i));
				// RF_R16G16B16A16_UINT (0x1c, flags |= 0x200 at 0x141de996f/0x141de9976): one 8-byte texel per block.
				int blocks = Math.Max(1, (edge >> level) / 4);
				_compressTargets[i, level] = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
					ResourceDescription.Texture2D(Format.R16G16B16A16_UInt, (uint)blocks, (uint)blocks, 1, 1, 1, 0, ResourceFlags.AllowUnorderedAccess),
					ResourceStates.CopySource, null);
			}
		}

		List<(FxoRootParameter Parameter, uint Index, Action<CpuDescriptorHandle, FxoDescriptorRange, uint> Fill, List<(uint, int)> Into)> tables = [];
		// TerrainGenerateMip: reads cMipGen{Diffuse,Height,Gloss,Normal}Texture at level 0 (terrain_baking.fx:65-68).
		FxoTechnique? mipTechnique = document.Techniques.FirstOrDefault(item => item.Name == "TerrainGenerateMip");
		if (mipTechnique == null || mipTechnique.Passes.Count == 0 || mipTechnique.Parameters.Count == 0)
		{
			Console.WriteLine($"NOT FOUND  shipped bake mips: {Path.GetFileName(variantPath)} has no DX12 TerrainGenerateMip");
			return false;
		}
		_mipRoot = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, mipTechnique));
		_mipPipeline = _device.CreateGraphicsPipelineState(ShippedPipelines.Pipeline(document, effect, mipTechnique.Passes[0], 0, _mipRoot,
			ShippedPipelines.InputLayout("P3f_T2f"), ShippedBakeFormats, Format.Unknown, 1));
		string[] mipNames = DxbcShader.ReadBindings(effect.Find(mipTechnique.Passes[0].PixelShader)!.Dxbc).Bindings
			.Where(binding => binding.Kind == "texture" && binding.Space == 0).OrderBy(binding => binding.BindPoint).Select(binding => binding.Name).ToArray();
		_mipTables = [];
		for (int p = 0; p < mipTechnique.Parameters.Count; p++)
		{
			if (mipTechnique.Parameters[p].Type == 0)
			{
				tables.Add((mipTechnique.Parameters[p], (uint)p, (handle, range, register) =>
				{
					int target = range.Type == 0 && range.Space == 0 && register < mipNames.Length
						? mipNames[register] switch
						{
							"cMipGenDiffuseTexture" => 0,
							"cMipGenHeightTexture" => 1,
							"cMipGenGlossTexture" => 2,
							"cMipGenNormalTexture" => 3,
							_ => -1,
						}
						: -1;
					WriteTargetLevelSrv(handle, target, 0);
				}, _mipTables));
			}
		}
		// Full-screen quad in PostEffectVertex layout (float3 position, float2 uv): the screen, not game data.
		float[] quad =
		[
			-1f, 1f, 0f, 0f, 0f, 1f, 1f, 0f, 1f, 0f, -1f, -1f, 0f, 0f, 1f,
			-1f, -1f, 0f, 0f, 1f, 1f, 1f, 0f, 1f, 0f, 1f, -1f, 0f, 1f, 1f,
		];
		byte[] quadBytes = new byte[quad.Length * 4];
		Buffer.BlockCopy(quad, 0, quadBytes, 0, quadBytes.Length);
		_mipQuad = CreateUploadBuffer((ulong)quadBytes.Length);
		quadBytes.CopyTo(_mipQuad.Map<byte>(0, quadBytes.Length));
		_mipQuad.Unmap(0, null);

		_compressPasses = new ComputeTables[4];
		for (int i = 0; i < 4; i++)
		{
			FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == ShippedCompress[i].Technique);
			byte[]? code = technique?.Passes.Count > 0 ? document.ByteCode(technique.Passes[0], "ComputeShader") : null;
			if (technique == null || code == null || technique.Parameters.Count == 0)
			{
				Console.WriteLine($"NOT FOUND  shipped bake compression: {Path.GetFileName(variantPath)} {ShippedCompress[i].Technique}: technique {(technique != null)}, bytecode by SourceHash {(code != null)}, root parameters {technique?.Parameters.Count ?? 0}");
				return false;
			}
			ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
			ID3D12PipelineState pipeline = _device.CreateComputePipelineState(new ComputePipelineStateDescription { RootSignature = root, ComputeShader = code });
			List<(uint, int)>[] perLevel = new List<(uint, int)>[BakeTargetLevels];
			_compressPasses[i] = new ComputeTables { Root = root, Pipeline = pipeline, Tables = perLevel };
			for (int level = 0; level < BakeTargetLevels; level++)
			{
				perLevel[level] = [];
				int target = i, at = level;
				for (int p = 0; p < technique.Parameters.Count; p++)
				{
					if (technique.Parameters[p].Type != 0)
					{
						continue;
					}
					// cCompressSrcTex t0 = this target's level, cCompressDstTex u0 = its block target (terrain_baking.fx:69-70).
					tables.Add((technique.Parameters[p], (uint)p, (handle, range, register) =>
					{
						if (range.Type == 0 && range.Space == 0 && register == 0)
						{
							WriteTargetLevelSrv(handle, target, at);
						}
						else if (range.Type == 1 && range.Space == 0 && register == 0)
						{
							_device.CreateUnorderedAccessView(_compressTargets[target, at], null, null, handle);
						}
						else if (range.Type == 1)
						{
							_device.CreateUnorderedAccessView(null, null, new UnorderedAccessViewDescription { Format = Format.R32_UInt, ViewDimension = UnorderedAccessViewDimension.Texture2D }, handle);
						}
						else if (range.Type == 2)
						{
							_device.CreateConstantBufferView(null, handle);
						}
						else
						{
							WriteNullTexture2DSrv(handle);
						}
					}, perLevel[level]));
				}
			}
		}

		// One descriptor per range element in range order (OffsetInTable 0xffffffff = append); anything unnamed gets a null view.
		int total = tables.Sum(table => table.Parameter.Ranges.Sum(range => (int)range.Count));
		_compressHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)Math.Max(1, total), DescriptorHeapFlags.ShaderVisible, 0));
		CpuDescriptorHandle cpu = _compressHeap.GetCPUDescriptorHandleForHeapStart();
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		int next = 0;
		foreach ((FxoRootParameter parameter, uint index, Action<CpuDescriptorHandle, FxoDescriptorRange, uint> fill, List<(uint, int)> into) in tables)
		{
			into.Add((index, next));
			foreach (FxoDescriptorRange range in parameter.Ranges)
			{
				for (uint r = 0; r < range.Count; r++)
				{
					CpuDescriptorHandle handle = Handle(cpu, increment, next++);
					if (range.Type == 3)
					{
						continue; // sampler ranges live in a sampler heap; the shipped effects use static samplers
					}
					fill(handle, range, range.BaseRegister + r);
				}
			}
		}
		Console.WriteLine($"shipped  bake mips+compression: TerrainGenerateMip ({string.Join(" ", mipNames)}), {string.Join(", ", ShippedCompress.Select(item => $"{item.Technique} -> {item.Array} {edge >> item.FirstLevel}^2 x{item.Levels}"))}");
		Log.Omission("RO-SHIPPED-BAKE-MIPTARGET", "shipped.bake.miptarget", "shipped bake: TerrainGenerateMip writes the lower levels into levels of the 512^2 bake targets; where the engine keeps them before compression is not traced (the levels themselves are the shipped point copy)");
		return true;
	}

	/// <summary>An SRV of one level of one bake target; <paramref name="target"/> -1 writes a null view.</summary>
	private void WriteTargetLevelSrv(CpuDescriptorHandle handle, int target, int level)
	{
		if (target < 0)
		{
			WriteNullTexture2DSrv(handle);
			return;
		}
		_device.CreateSrvNoted(_shippedBakeTargets![target], new ShaderResourceViewDescription
		{
			Format = ShippedBakeFormats[target],
			ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
			Shader4ComponentMapping = ShaderComponentMapping.Default,
			Texture2D = new Texture2DShaderResourceView { MostDetailedMip = (uint)level, MipLevels = 1 },
		}, handle);
	}

	/// <summary>
	/// After <see cref="RecordShippedBakeNode"/> into level 0 of the bake targets: generates levels 1.. with TerrainGenerateMip,
	/// compresses every level an array uses and copies it into slice <paramref name="slot"/>. Leaves the targets in
	/// RENDER_TARGET and the arrays in ALL_SHADER_RESOURCE.
	/// </summary>
	private void RecordShippedCompress(ID3D12GraphicsCommandList list, ID3D12Resource[] arrays, int slot, int edge)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle gpu = _compressHeap!.GetGPUDescriptorHandleForHeapStart();
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		CpuDescriptorHandle rtvStart = _bakeTargetRtvHeap!.GetCPUDescriptorHandleForHeapStart();
		list.SetDescriptorHeaps(_compressHeap);

		// Levels 1.. from level 0 (psGenerateMip samples LOD 0 for every level).
		foreach (ID3D12Resource target in _shippedBakeTargets!)
		{
			list.ResourceBarrierTransition(target, ResourceStates.RenderTarget, ResourceStates.PixelShaderResource, 0);
		}
		list.SetGraphicsRootSignature(_mipRoot);
		list.SetPipelineState(_mipPipeline);
		foreach ((uint parameter, int first) in _mipTables)
		{
			list.SetGraphicsRootDescriptorTable(parameter, Offset(gpu, increment, first));
		}
		list.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		list.IASetVertexBuffers(0, new VertexBufferView(_mipQuad!.GPUVirtualAddress, (uint)_mipQuad.Description.Width, 20));
		for (int level = 1; level < BakeTargetLevels; level++)
		{
			int size = edge >> level;
			CpuDescriptorHandle[] rtvs = [Handle(rtvStart, rtvIncrement, level * 4), Handle(rtvStart, rtvIncrement, (level * 4) + 1), Handle(rtvStart, rtvIncrement, (level * 4) + 2), Handle(rtvStart, rtvIncrement, (level * 4) + 3)];
			list.OMSetRenderTargets(rtvs, null);
			list.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, size, size, 0f, 1f));
			list.RSSetScissorRect(new Vortice.RawRect(0, 0, size, size));
			list.DrawInstanced(6, 1, 0, 0);
		}

		// Every level becomes a compute source.
		foreach (ID3D12Resource target in _shippedBakeTargets)
		{
			list.ResourceBarrierTransition(target, ResourceStates.PixelShaderResource, ResourceStates.NonPixelShaderResource, 0);
			for (int level = 1; level < BakeTargetLevels; level++)
			{
				list.ResourceBarrierTransition(target, ResourceStates.RenderTarget, ResourceStates.NonPixelShaderResource, (uint)level);
			}
		}
		for (int i = 0; i < 4; i++)
		{
			(_, _, int firstLevel, int levels) = ShippedCompress[i];
			ComputeTables pass = _compressPasses![i];
			list.SetComputeRootSignature(pass.Root);
			list.SetPipelineState(pass.Pipeline);
			list.ResourceBarrierTransition(arrays[i], ResourceStates.AllShaderResource, ResourceStates.CopyDest);
			for (int arrayLevel = 0; arrayLevel < levels; arrayLevel++)
			{
				int level = firstLevel + arrayLevel;
				int blocks = Math.Max(1, (edge >> level) / 4);
				ID3D12Resource blockTarget = _compressTargets![i, level];
				list.ResourceBarrierTransition(blockTarget, ResourceStates.CopySource, ResourceStates.UnorderedAccess);
				foreach ((uint parameter, int first) in pass.Tables[level])
				{
					list.SetComputeRootDescriptorTable(parameter, Offset(gpu, increment, first));
				}
				list.Dispatch((uint)((blocks + CompressGroupEdge - 1) / CompressGroupEdge), (uint)((blocks + CompressGroupEdge - 1) / CompressGroupEdge), 1);
				list.ResourceBarrierTransition(blockTarget, ResourceStates.UnorderedAccess, ResourceStates.CopySource);
				// An 8-byte texel and an 8-byte BC1/BC4 block are copy-compatible: one texel of the UINT target is one block.
				// Subresource = level + slice x levels (D3D12CalcSubresource).
				list.CopyTextureRegion(new TextureCopyLocation(arrays[i], (uint)(arrayLevel + (slot * levels))), 0, 0, 0,
					new TextureCopyLocation(blockTarget, 0), new Vortice.Mathematics.Box(0, 0, 0, blocks, blocks, 1));
			}
			list.ResourceBarrierTransition(arrays[i], ResourceStates.CopyDest, ResourceStates.AllShaderResource);
		}
		foreach (ID3D12Resource target in _shippedBakeTargets)
		{
			for (int level = 0; level < BakeTargetLevels; level++)
			{
				list.ResourceBarrierTransition(target, ResourceStates.NonPixelShaderResource, ResourceStates.RenderTarget, (uint)level);
			}
		}
	}

	private void DisposeShippedCompress()
	{
		foreach (ComputeTables? pass in _compressPasses ?? [])
		{
			pass?.Pipeline.Dispose();
			pass?.Root.Dispose();
		}
		foreach (ID3D12Resource? resource in _shippedBakeTargets ?? [])
		{
			resource?.Dispose();
		}
		if (_compressTargets != null)
		{
			foreach (ID3D12Resource? resource in _compressTargets)
			{
				resource?.Dispose();
			}
		}
		_mipPipeline?.Dispose();
		_mipRoot?.Dispose();
		_mipQuad?.Dispose();
		_compressHeap?.Dispose();
		_bakeTargetRtvHeap?.Dispose();
	}
}
