using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped mip generator (<c>data/shaders/fx/generate_mips.fx</c>, technique
/// <c>GenerateMipsTex2D</c>) applied to the two gradient maps the surface samples with a LOD: the
/// ocean reads <c>cLargeWaveGradientMap</c> at LOD 0..4 and the surf reads both at LOD 1, so a
/// one-mip target would clamp and alias. The generator is the engine's own compute shader; its DX12
/// path reads the source as a typed UAV and bilinearly filters four texels into each destination
/// texel, one dispatch per mip level.
///
/// <para>
/// Root signature from the shipped effect: p0 a root CBV (<c>cbMipGenerator</c>: dst texel size and
/// src size, 16 B) and p1 a table of the two UAVs (<c>cMipGenTextureDst</c> u0,
/// <c>cMipGenTextureSrc</c> u1). Dispatches are <c>ceil(dst/8) × ceil(dst/8)</c> groups of 8x8.
/// </para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The engine's path literal u"data/shaders/fx/generate_mips.fx" at 0x145200900, read from Anno1800.exe.</summary>
	private static string OceanMipsEffect => EngineShaderPath(0x145200900, "GenerateMipsEffectPath");

	/// <summary>
	/// Mip levels of the two gradient maps: the descriptor <c>sub_141d157b0</c> builds for <c>FFT_GradientsTex0/1</c> (format
	/// 0x1b, 0x200 x 0x200 at 0x141d16207/0x141d1620f) sets its level field with <c>or eax, imm8</c> at 0x141d1623a (bytes
	/// checked, value read from Anno1800.exe; field identity INFERRED from the 512 -&gt; 16 chain it gives). 0 when unreadable.
	/// </summary>
	private static int OceanMipLevels => (int)(EngineConstant.Immediate(0x141d1623a, "83C8", 1, "OceanGradientMipLevels") ?? 0);

	private int OceanMipBlock;

	private sealed class OceanMipPass
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public required FxoTechnique Technique { get; init; }
	}

	private OceanMipPass? _oceanMips;
	private ID3D12Resource? _oceanMipConstants;
	private ID3D12DescriptorHeap? _oceanMipHeap;
	private readonly Dictionary<ID3D12Resource, ResourceStates> _oceanMipStates = [];
	private bool _oceanMipsReady;
	private bool _oceanMipsReported;

	/// <summary>Builds the mip generator once the two gradient targets exist (6 mips each).</summary>
	private void CreateOceanMipChain(ArchiveGameDataSource source)
	{
		if (_oceanLargeGradient == null || _oceanSmallGradient == null)
		{
			Log.NotFound("NF-OCEAN-MIPS", "ocean.mips.targets", "engine ocean: a gradient target is absent, so generate_mips cannot run; the gradient maps stay at mip 0 and the surface's LOD sampling clamps (reported as RO-OCEAN-MIPS)");
			return;
		}
		if (!source.TryFind(OceanMipsEffect, out _))
		{
			Log.NotFound("NF-OCEAN-MIPS", "ocean.mips.effect", $"engine ocean: this data source ships no {OceanMipsEffect}; the gradient maps stay at mip 0 and the surface's LOD sampling clamps");
			return;
		}
		string hash2 = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(source.Read(OceanMipsEffect)));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		(string Path, IReadOnlyList<string> Locals)[] candidates = [.. family.LocalSets.OrderBy(set => set.Path, StringComparer.Ordinal)];
		if (candidates.Length == 0)
		{
			Log.NotFound("NF-OCEAN-MIPS", "ocean.mips.variant", $"engine ocean: no generate_mips variant matches this device's globals ({family.Variants} kept); the gradient maps stay at mip 0");
			return;
		}
		string path = candidates[0].Path;
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == "GenerateMipsTex2D");
		FxoPass? pass = technique is { Passes.Count: > 0 } ? technique.Passes[0] : null;
		byte[]? dxbc = pass == null ? null : effect.Find(pass.ComputeShader)?.Dxbc;
		if (technique == null || dxbc == null)
		{
			Log.NotFound("NF-OCEAN-MIPS", "ocean.mips.technique", $"engine ocean: {Path.GetFileName(path)} has no GenerateMipsTex2D compute bytecode; the gradient maps stay at mip 0");
			return;
		}
		if (OceanMipLevels < 2)
		{
			Log.NotFound("NF-OCEAN-MIPS", "ocean.mips.levels", "engine ocean: the gradient map level count (or eax, imm8 at 0x141d1623a) could not be read from Anno1800.exe; the gradient maps stay at mip 0");
			return;
		}
		if (DxbcShader.ReadThreadGroup(dxbc) is not { } group)
		{
			Log.NotFound("NF-OCEAN-MIPS", "ocean.mips.group", $"engine ocean: {Path.GetFileName(path)} GenerateMipsTex2D has no dcl_thread_group; the gradient maps stay at mip 0");
			return;
		}
		OceanMipBlock = group.X; // the shader's numthreads
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		ID3D12PipelineState pipeline = _device.CreateComputePipelineState(new ComputePipelineStateDescription
		{
			RootSignature = root,
			ComputeShader = dxbc,
		});
		EngineOceanMipVariant = Path.GetFileName(path);
		NoteEngineOcean($"generate_mips variant ``{Path.GetFileName(path)}``: {OceanMipLevels} level(s) (0x141d1623a)");
		_oceanMips = new OceanMipPass { Root = root, Pipeline = pipeline, Technique = technique };
		// cbMipGenerator: one 256 B block per generated level (static sizes for a 512-edged chain).
		int levels = OceanMipLevels - 1;
		_oceanMipConstants = CreateUploadBuffer((ulong)(256 * levels));
		Span<byte> constants = _oceanMipConstants.Map<byte>(0, 256 * levels);
		for (int level = 1; level < OceanMipLevels; level++)
		{
			int dstEdge = OceanFftEdge >> level;
			int srcEdge = OceanFftEdge >> (level - 1);
			Span<byte> block = constants.Slice((level - 1) * 256, 256);
			block.Clear();
			// cbMipGenerator: cMipGenDstTexelSize (1/dst edge), cMipGenSrcSize (src edge in texels).
			SetFloats(block, 0, 1f / dstEdge, 1f / dstEdge);
			SetFloats(block, 8, srcEdge, srcEdge);
		}
		_oceanMipConstants.Unmap(0, null);
		_oceanMipHeap = CreateShaderVisibleSrvHeap(levels * 3 * 2);
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle start = _oceanMipHeap.GetCPUDescriptorHandleForHeapStart();
		for (int texture = 0; texture < 2; texture++)
		{
			ID3D12Resource target = (texture == 0 ? _oceanLargeGradient : _oceanSmallGradient)!;
			_oceanMipStates[target] = OceanFftReadState;
			for (int level = 1; level < OceanMipLevels; level++)
			{
				int slot = ((texture * levels) + (level - 1)) * 3;
				_device.CreateConstantBufferView(
					new ConstantBufferViewDescription(_oceanMipConstants.GPUVirtualAddress + (ulong)((level - 1) * 256), 256),
					Handle(start, increment, slot));
				_device.CreateUnorderedAccessView(target, null, TextureMipUavDescription(level), Handle(start, increment, slot + 1));
				_device.CreateUnorderedAccessView(target, null, TextureMipUavDescription(level - 1), Handle(start, increment, slot + 2));
			}
		}
		_oceanMipsReady = true;
		Console.WriteLine($"engine ocean: gradient mip chain <- {Path.GetFileName(path)} ({pass!.ComputeShader}), {OceanMipLevels} level(s) per map (512..16), {levels} dispatch(es) of 8x8 groups per map, cbMipGenerator dst texel size + src size; root signature from the shipped .fxo");
		Log.Omission("RO-OCEAN-MIPS", "ocean.mips.generator",
			"engine ocean: the gradient mip chain runs the shipped generate_mips.fx right after each frame's gradient dispatch, as the engine orders it: sub_141d1a1b0 calls sub_141d185b0 for both maps every frame, which dispatches 0x20 x 0x20 groups (vtable +0xc8) and then calls the gradient target's vtable +0xc0. INFERRED: +0xc0 is the target's mip generation through the per-context generate_mips effect CRenderEngine::Create loads (sub_141c3f7b0, 0x141c3feff); the vtable slot itself is not resolved");
	}

	private static UnorderedAccessViewDescription TextureMipUavDescription(int mip) => new()
	{
		Format = Format.R16G16B16A16_Float,
		ViewDimension = Vortice.Direct3D12.UnorderedAccessViewDimension.Texture2D,
		Texture2D = new Texture2DUnorderedAccessView { MipSlice = (uint)mip, PlaneSlice = 0 },
	};

	/// <summary>Regenerates every mip of both gradient maps after this frame's gradient dispatches.</summary>
	private void DispatchOceanMips()
	{
		if (!_oceanMipsReady || _oceanMips == null || _oceanMipHeap == null || _oceanMipConstants == null
			|| _oceanLargeGradient == null || _oceanSmallGradient == null)
		{
			return;
		}
		int levels = OceanMipLevels - 1;
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _oceanMipHeap.GetGPUDescriptorHandleForHeapStart();
		TransitionOceanMip(_oceanLargeGradient, ResourceStates.UnorderedAccess);
		TransitionOceanMip(_oceanSmallGradient, ResourceStates.UnorderedAccess);
		_commandList.SetDescriptorHeaps(_oceanMipHeap);
		_commandList.SetComputeRootSignature(_oceanMips.Root);
		_commandList.SetPipelineState(_oceanMips.Pipeline);
		for (int texture = 0; texture < 2; texture++)
		{
			for (int level = 1; level < OceanMipLevels; level++)
			{
				int slot = ((texture * levels) + (level - 1)) * 3;
				int dstEdge = OceanFftEdge >> level;
				_commandList.SetComputeRootConstantBufferView(0, _oceanMipConstants.GPUVirtualAddress + (ulong)((level - 1) * 256));
				_commandList.SetComputeRootDescriptorTable(1, Offset(heap, increment, slot + 1));
				_commandList.Dispatch((uint)((dstEdge + (OceanMipBlock - 1)) / OceanMipBlock), (uint)((dstEdge + (OceanMipBlock - 1)) / OceanMipBlock), 1);
			}
		}
		TransitionOceanMip(_oceanLargeGradient, OceanFftReadState);
		TransitionOceanMip(_oceanSmallGradient, OceanFftReadState);
		if (!_oceanMipsReported)
		{
			_oceanMipsReported = true;
			Console.WriteLine($"engine ocean: generate_mips dispatched {levels * 2} time(s) (2 maps x {levels} level(s)), 8x8 groups");
		}
	}

	private void TransitionOceanMip(ID3D12Resource resource, ResourceStates after)
	{
		ResourceStates before = _oceanMipStates.TryGetValue(resource, out ResourceStates known) ? known : ResourceStates.Common;
		if (before == after)
		{
			return;
		}
		_commandList.ResourceBarrierTransition(resource, before, after);
		_oceanMipStates[resource] = after;
	}

	private void DisposeOceanMips()
	{
		_oceanMips?.Pipeline.Dispose();
		_oceanMips?.Root.Dispose();
		_oceanMips = null;
		_oceanMipConstants?.Dispose();
		_oceanMipConstants = null;
		_oceanMipStates.Clear();
		_oceanMipHeap = null;
		_oceanMipsReady = false;
	}
}
