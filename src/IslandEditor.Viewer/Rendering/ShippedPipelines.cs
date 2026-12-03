using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using SharpGen.Runtime;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using static Vortice.Direct3D12.D3D12;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Builds D3D12 objects straight from a shipped Anno 1800 <c>.fxo</c>: the root signature from the technique's
/// <c>RootSignature</c>, static samplers from <c>SamplerStateBlocks</c>, render state from <c>RenderStateBlocks</c>
/// through the engine's enum remap (<c>SetupRenderState</c> <c>0x141d4c330</c>, RD3D-PASSBIND.md section 6), and
/// the bytecode from the same file. No shader is compiled and no binding is typed here.
/// </summary>
internal static class ShippedPipelines
{
	/// <summary><c>DAT_1451f39a0</c>: engine state value (0..46) to D3D12 value (RD3D-PASSBIND.md 6.2).</summary>
	internal static readonly int[] StateValueRemap =
	[
		0, 1,
		1, 2, 3, 4, 5, 6, 7, 8,
		1, 2, 3, 4, 5,
		1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 16, 17, 18, 19,
		2, 3, 1,
		1, 3, 7, 8, 6,
		3, 2,
		1, 3, 2, 4,
		0, 21, 85,
	];

	private const uint ZEnable = 0x01, ZFunc = 0x02, ZWriteEnable = 0x03, FillModeKey = 0x04, CullModeKey = 0x05, AlphaBlendEnable = 0x06;
	private const uint SrcBlend = 0x09, DstBlend = 0x0a, BlendOpKey = 0x0b, SrcBlendAlpha = 0x0c, DstBlendAlpha = 0x0d, BlendOpAlpha = 0x0e;
	private const uint SlopeScaledDepthBias = 0x1f, DepthBias = 0x20, ColorWriteEnable = 0x21;
	// The stencil keys as SetupRenderState 0x141d4c330 applies them (RD3D-PASSBIND.md section 6.2): 0x0f enable,
	// 0x11-0x14 the front face (fail, depth fail, pass, func; remapped enums), 0x16/0x17 the read/write masks (raw
	// bytes), 0x18-0x1b the back face. 0x15 StencilRef is not PSO state: it is carried out for the draw's
	// OMSetStencilRef. 0x10 TwoSidedStencilMode is not consumed by the engine (both faces are always written).
	private const uint StencilEnableKey = 0x0f, StencilFailKey = 0x11, StencilZFailKey = 0x12, StencilPassKey = 0x13, StencilFuncKey = 0x14;
	private const uint StencilRefKey = 0x15, StencilMaskKey = 0x16, StencilWriteMaskKey = 0x17;
	private const uint CcwStencilFailKey = 0x18, CcwStencilZFailKey = 0x19, CcwStencilPassKey = 0x1a, CcwStencilFuncKey = 0x1b;
	private const uint SamplerFilter = 0x22, SamplerAddress = 0x23, SamplerAddressU = 0x24, SamplerAddressV = 0x25, SamplerAddressW = 0x26, SamplerAnisotropy = 0x27, SamplerCompare = 0x28, SamplerBorderColor = 0x29;

	/// <summary>Render state after the engine defaults (<c>0x145f248a0</c>, RD3D-PASSBIND.md 6.3) and the block's records.</summary>
	internal readonly record struct PipelineState(
		bool DepthEnable, int DepthFunc, bool DepthWrite, int Fill, int Cull, bool Blend,
		int Src, int Dst, int Op, int SrcAlpha, int DstAlpha, int OpAlpha, int Bias, float SlopeBias, byte WriteMask)
	{
		// Engine defaults (0x145f248a0, RD3D-PASSBIND.md 6.3): stencil off, KEEP (1), ALWAYS (8), masks 0xff.
		public bool StencilEnable { get; init; }
		public int FrontFail { get; init; } = 1;
		public int FrontDepthFail { get; init; } = 1;
		public int FrontPass { get; init; } = 1;
		public int FrontFunc { get; init; } = 8;
		public int BackFail { get; init; } = 1;
		public int BackDepthFail { get; init; } = 1;
		public int BackPass { get; init; } = 1;
		public int BackFunc { get; init; } = 8;
		public byte StencilReadMask { get; init; } = 0xff;
		public byte StencilWriteMask { get; init; } = 0xff;

		/// <summary>The block's StencilRef (key 0x15, raw), or null when it states none; set per draw, not in the PSO.</summary>
		public uint? StencilRef { get; init; }
	}

	internal static int Remap(uint value) =>
		value < StateValueRemap.Length ? StateValueRemap[value] : throw new InvalidDataException($"render state value {value} is outside the engine's 47-entry remap");

	internal static PipelineState ApplyStates(IEnumerable<(uint Type, uint Value)> records)
	{
		PipelineState state = new(true, 2, true, 3, 3, false, 2, 1, 1, 2, 1, 1, 0, 0f, 0x0f);
		foreach ((uint type, uint value) in records)
		{
			state = type switch
			{
				ZEnable => state with { DepthEnable = Remap(value) != 0 },
				ZFunc => state with { DepthFunc = Remap(value) },
				ZWriteEnable => state with { DepthWrite = Remap(value) != 0 },
				FillModeKey => state with { Fill = Remap(value) },
				CullModeKey => state with { Cull = Remap(value) },
				AlphaBlendEnable => state with { Blend = Remap(value) != 0 },
				SrcBlend => state with { Src = Remap(value) },
				DstBlend => state with { Dst = Remap(value) },
				BlendOpKey => state with { Op = Remap(value) },
				SrcBlendAlpha => state with { SrcAlpha = Remap(value) },
				DstBlendAlpha => state with { DstAlpha = Remap(value) },
				BlendOpAlpha => state with { OpAlpha = Remap(value) },
				DepthBias => state with { Bias = (int)value },
				SlopeScaledDepthBias => state with { SlopeBias = BitConverter.UInt32BitsToSingle(value) },
				ColorWriteEnable => state with { WriteMask = (byte)value },
				StencilEnableKey => state with { StencilEnable = Remap(value) != 0 },
				StencilFailKey => state with { FrontFail = Remap(value) },
				StencilZFailKey => state with { FrontDepthFail = Remap(value) },
				StencilPassKey => state with { FrontPass = Remap(value) },
				StencilFuncKey => state with { FrontFunc = Remap(value) },
				StencilRefKey => state with { StencilRef = value },
				StencilMaskKey => state with { StencilReadMask = (byte)value },
				StencilWriteMaskKey => state with { StencilWriteMask = (byte)value },
				CcwStencilFailKey => state with { BackFail = Remap(value) },
				CcwStencilZFailKey => state with { BackDepthFail = Remap(value) },
				CcwStencilPassKey => state with { BackPass = Remap(value) },
				CcwStencilFuncKey => state with { BackFunc = Remap(value) },
				_ => state,
			};
		}
		return state;
	}

	/// <summary>A <c>.rdm</c> vertex format such as <c>P4h_N4b_G4b_B4b_T2h_C4b_C4b</c> as input elements, tightly packed in order.</summary>
	internal static InputElementDescription[] InputLayout(string vertexFormat)
	{
		List<InputElementDescription> elements = [];
		Dictionary<string, uint> indices = new(StringComparer.Ordinal);
		uint offset = 0;
		foreach (string field in vertexFormat.Split('_', StringSplitOptions.RemoveEmptyEntries))
		{
			string semantic = field[0] switch
			{
				'P' => "SV_Position",
				'N' => "NORMAL",
				'G' => "TANGENT",
				'B' => "BINORMAL",
				'T' => "TEXCOORD",
				'C' => "COLOR",
				'I' => "BLENDINDICES",
				'W' => "BLENDWEIGHT",
				_ => throw new InvalidDataException($"vertex format {vertexFormat}: field {field} has no known semantic"),
			};
			int components = field[1] - '0';
			(Format format, uint bytes) = (field[2], components) switch
			{
				('h', 4) => (Format.R16G16B16A16_Float, 8u),
				('h', 2) => (Format.R16G16_Float, 4u),
				('b', 4) => (Format.R8G8B8A8_UNorm, 4u),
				('f', 3) => (Format.R32G32B32_Float, 12u),
				('f', 4) => (Format.R32G32B32A32_Float, 16u),
				('f', 2) => (Format.R32G32_Float, 8u),
				// SkyVertex P3f_T1f (registry 0x145f245e0): the padding float after the position (sky.fx:22-26).
				('f', 1) => (Format.R32_Float, 4u),
				// The terrain nugget vertex (NuggetVertexCodec, terrain.fxh:482-487): uint4 u16 position/u, then
				// two byte quads the codec decodes with the bgra swizzle.
				('u', 4) => (Format.R16G16B16A16_UInt, 8u),
				// InlandWaterVertex's T1u (the uint Flags, VSInputInlandWater TEXCOORD5): the engine binds it as
				// R16G16_UINT at offset 44 of a 48-byte vertex (capture frame 100367 event 19268, vsRiver,
				// anno-editor-trunk assets/anno1800/frame100367/inland_river_state.json: compByteWidth 2,
				// compCount 2, UInt) - the flag word in x, 0 in y. Four bytes, not the two a u16 unit would give.
				('u', 1) => (Format.R16G16_UInt, 4u),
				('c', 4) => (Format.B8G8R8A8_UNorm, 4u),
				_ => throw new InvalidDataException($"vertex format {vertexFormat}: field {field} has no known format"),
			};
			uint index = indices.GetValueOrDefault(semantic);
			indices[semantic] = index + 1;
			elements.Add(new InputElementDescription(semantic, index, format, offset, 0));
			offset += bytes;
		}
		return elements.ToArray();
	}

	internal static RootSignatureDescription1 RootSignature(FxoDocument document, FxoTechnique technique)
	{
		RootParameter1[] parameters = technique.Parameters.Select(parameter =>
		{
			ShaderVisibility visibility = (ShaderVisibility)parameter.Visibility;
			// D3D12_ROOT_PARAMETER_TYPE: 0 table, 1 32-bit constants, 2 CBV, 3 SRV, 4 UAV.
			return parameter.Type switch
			{
				0u => new RootParameter1(new RootDescriptorTable1(parameter.Ranges.Select(range => new DescriptorRange1(
					(DescriptorRangeType)range.Type, range.Count, range.BaseRegister, range.Space, range.OffsetInTable,
					DescriptorRangeFlags.DescriptorsVolatile | ((DescriptorRangeType)range.Type == DescriptorRangeType.Sampler ? DescriptorRangeFlags.None : DescriptorRangeFlags.DataVolatile))).ToArray()), visibility),
				1u => new RootParameter1(new RootConstants(Field(parameter, "Register"), Field(parameter, "Space"), Field(parameter, "NumDwords")), visibility),
				_ => new RootParameter1((RootParameterType)parameter.Type, new RootDescriptor1(Field(parameter, "Register"), Field(parameter, "Space"), RootDescriptorFlags.DataVolatile), visibility),
			};
		}).ToArray();
		uint flags = technique.RootSignature != null && technique.RootSignature.TryGetValue("RootFlags", out byte[]? raw) ? Little(raw) : 0u;
		return new RootSignatureDescription1((RootSignatureFlags)flags, parameters, document.Samplers.Select(StaticSampler).ToArray());
	}

	/// <summary>D3D12_DESCRIPTOR_RANGE_OFFSET_APPEND: the range starts right after the previous one.</summary>
	private const uint RangeOffsetAppend = uint.MaxValue;

	/// <summary>
	/// Each range's resolved offset from the table start, and the table's width, by the D3D12 rule: a range whose
	/// OffsetInDescriptorsFromTableStart is APPEND (0xFFFFFFFF, what the shipped .fxo root signatures store) follows the
	/// previous range. Adding the raw value wrapped every append range to "table start - 1": the views landed one slot
	/// before the table and the table width wrapped to 0 (black post chain, 2026-12-02).
	/// </summary>
	public static (int[] Offsets, int Width) RangeOffsets(IReadOnlyList<FxoDescriptorRange> ranges)
	{
		int[] offsets = new int[ranges.Count];
		long next = 0, width = 0;
		for (int i = 0; i < ranges.Count; i++)
		{
			long start = ranges[i].OffsetInTable == RangeOffsetAppend ? next : ranges[i].OffsetInTable;
			offsets[i] = (int)start;
			next = start + ranges[i].Count;
			width = Math.Max(width, next);
		}
		return (offsets, (int)width);
	}

	private static uint Field(FxoRootParameter parameter, string name) =>
		parameter.Raw.TryGetValue(name, out byte[]? raw) ? Little(raw) : 0u;

	private static uint Little(byte[] raw)
	{
		uint value = 0;
		for (int i = 0; i < raw.Length && i < 4; i++)
		{
			value |= (uint)raw[i] << (8 * i);
		}
		return value;
	}

	/// <summary>
	/// One <c>SamplerStateBlocks</c> entry. Its <c>TableOffset</c> equals the HLSL register (vsPlant RDEF:
	/// cPointClampSampler s0, cLinearClampSampler s3, cLinearMirrorSampler s5). The defaults Linear/Wrap are read
	/// from the shipped names (cLinearWrapSampler records neither key). A comparison sampler taking the
	/// comparison filter bit is INFERRED from D3D12's encoding.
	/// </summary>
	private static readonly HashSet<string> SamplerReported = [];

	internal static StaticSamplerDescription StaticSampler(FxoSampler sampler)
	{
		int filter = Remap(45);
		int u = Remap(40), v = Remap(40), w = Remap(40);
		uint anisotropy = 1;
		ComparisonFunction compare = ComparisonFunction.None;
		// The effect's sampler states do not all name a border colour; the effect compiler's default
		// is transparent black. Decode the state when it is present instead of typing a colour.
		StaticBorderColor border = StaticBorderColor.TransparentBlack;
		foreach ((uint type, uint value) in sampler.States)
		{
			switch (type)
			{
				case SamplerFilter: filter = Remap(value); break;
				case SamplerAddress: u = v = w = Remap(value); break;
				case SamplerAddressU: u = Remap(value); break;
				case SamplerAddressV: v = Remap(value); break;
				case SamplerAddressW: w = Remap(value); break;
				case SamplerAnisotropy: anisotropy = value; break;
				case SamplerCompare: compare = (ComparisonFunction)Remap(value); filter |= 0x80; break;
				case SamplerBorderColor:
					border = value switch
					{
						0 => StaticBorderColor.TransparentBlack,
						1 => StaticBorderColor.OpaqueBlack,
						2 => StaticBorderColor.OpaqueWhite,
						_ => StaticBorderColor.TransparentBlack,
					};
					break;
			}
		}
		if (SamplerReported.Add(sampler.Name))
		{
			// Trace: every shipped sampler's raw state records and what the viewer derives from them, once per name.
			string raw = string.Join(" ", sampler.States.Select(state => FormattableString.Invariant($"0x{state.Type:x}={state.Value}")));
			Console.WriteLine(FormattableString.Invariant($"shipped  sampler {sampler.Name} s{sampler.TableOffset}: states [{(raw.Length == 0 ? "none" : raw)}] -> filter {(Filter)filter}, address {(TextureAddressMode)u}/{(TextureAddressMode)v}/{(TextureAddressMode)w}, border {border}"));
		}
		return new StaticSamplerDescription((uint)sampler.TableOffset, (Filter)filter, (TextureAddressMode)u, (TextureAddressMode)v, (TextureAddressMode)w,
			0f, anisotropy, compare, border, 0f, float.MaxValue, ShaderVisibility.All, 0);
	}

	/// <summary>The blend of one pass's <c>StateBlockName</c> slot, as <see cref="Pipeline(FxoDocument, FxoEffectFile, FxoPass, int, ID3D12RootSignature, InputElementDescription[], Format[], Format, int)"/> applies it to each target.</summary>
	internal static RenderTargetBlendDescription TargetBlend(FxoDocument document, FxoPass pass, int stateSlot) =>
		TargetBlend(ApplyStates(document.RenderStates[pass.StateBlocks[stateSlot]]));

	private static RenderTargetBlendDescription TargetBlend(PipelineState state) => new()
	{
		BlendEnable = state.Blend,
		SourceBlend = state.Blend ? (Blend)state.Src : Blend.One,
		DestinationBlend = state.Blend ? (Blend)state.Dst : Blend.Zero,
		BlendOperation = state.Blend ? (BlendOperation)state.Op : BlendOperation.Add,
		SourceBlendAlpha = state.Blend ? (Blend)state.SrcAlpha : Blend.One,
		DestinationBlendAlpha = state.Blend ? (Blend)state.DstAlpha : Blend.Zero,
		BlendOperationAlpha = state.Blend ? (BlendOperation)state.OpAlpha : BlendOperation.Add,
		LogicOp = LogicOp.Noop,
		RenderTargetWriteMask = (ColorWriteEnable)state.WriteMask,
	};

	/// <summary>The pipeline state of one pass and one of its <c>StateBlockName</c> slots.</summary>
	internal static GraphicsPipelineStateDescription Pipeline(FxoDocument document, FxoEffectFile bytecode, FxoPass pass, int stateSlot, ID3D12RootSignature root, InputElementDescription[] layout, Format target, Format depth, int samples) =>
		Pipeline(document, bytecode, pass, stateSlot, root, layout, [target], depth, samples);

	/// <summary>
	/// The same for a pass with several render targets (<c>RTT_TERRAIN_BAKE</c>). The block's states are D3D9-style
	/// and apply to every target alike: one blend, one <c>ColorWriteEnable</c> mask (the bake's <c>0x7</c> keeps the
	/// splat alpha out of the targets, <c>terrain_baking.fx:1073</c>). <paramref name="depth"/> may be
	/// <see cref="Format.Unknown"/> for a pass without a depth buffer.
	/// </summary>
	internal static GraphicsPipelineStateDescription Pipeline(FxoDocument document, FxoEffectFile bytecode, FxoPass pass, int stateSlot, ID3D12RootSignature root, InputElementDescription[] layout, Format[] targets, Format depth, int samples)
	{
		PipelineState state = ApplyStates(document.RenderStates[pass.StateBlocks[stateSlot]]);
		BlendDescription blend = BlendDescription.Opaque;
		for (int i = 0; i < targets.Length; i++)
		{
			blend.RenderTarget[i] = TargetBlend(state);
		}
		DepthStencilDescription depthStencil = DepthStencilDescription.Default;
		depthStencil.DepthEnable = depth != Format.Unknown && state.DepthEnable;
		depthStencil.DepthFunc = (ComparisonFunction)state.DepthFunc;
		depthStencil.DepthWriteMask = depth != Format.Unknown && state.DepthWrite ? DepthWriteMask.All : DepthWriteMask.Zero;
		depthStencil.StencilEnable = depth != Format.Unknown && state.StencilEnable;
		depthStencil.StencilReadMask = state.StencilReadMask;
		depthStencil.StencilWriteMask = state.StencilWriteMask;
		depthStencil.FrontFace = new DepthStencilOperationDescription((StencilOperation)state.FrontFail, (StencilOperation)state.FrontDepthFail, (StencilOperation)state.FrontPass, (ComparisonFunction)state.FrontFunc);
		depthStencil.BackFace = new DepthStencilOperationDescription((StencilOperation)state.BackFail, (StencilOperation)state.BackDepthFail, (StencilOperation)state.BackPass, (ComparisonFunction)state.BackFunc);
		RasterizerDescription rasterizer = new((CullMode)state.Cull, (FillMode)state.Fill);
		rasterizer.DepthBias = state.Bias;
		rasterizer.SlopeScaledDepthBias = state.SlopeBias;
		rasterizer.MultisampleEnable = samples > 1;
		return new GraphicsPipelineStateDescription
		{
			RootSignature = root,
			VertexShader = Stage(bytecode, pass.VertexShader),
			PixelShader = Stage(bytecode, pass.PixelShader),
			BlendState = blend,
			RasterizerState = rasterizer,
			DepthStencilState = depthStencil,
			InputLayout = new InputLayoutDescription(layout),
			PrimitiveTopologyType = PrimitiveTopologyType.Triangle,
			RenderTargetFormats = targets,
			DepthStencilFormat = depth,
			SampleDescription = new SampleDescription((uint)Math.Max(1, samples), 0),
			SampleMask = uint.MaxValue,
		};
	}

	/// <summary>Diagnostic: what one shipped variant reads - its defines, root tables and each stage's reflected bindings.</summary>
	private static void DumpBindings(string path, FxoDocument document, FxoEffectFile bytecode, FxoTechnique technique, int passIndex)
	{
		Console.WriteLine($"shippedpso  dump {Path.GetFileName(path)}");
		Console.WriteLine($"shippedpso    global {string.Join(' ', document.GlobalDefines)}");
		Console.WriteLine($"shippedpso    local  {string.Join(' ', document.LocalDefines)}");
		foreach (FxoNode target in technique.RenderTargets)
		{
			Console.WriteLine($"shippedpso    target {target.Name} {string.Join(" ", target.Raw.Select(pair => $"{pair.Key}={Convert.ToHexString(pair.Value)}"))}");
		}
		Console.WriteLine($"shippedpso    technique {string.Join(" ", technique.Raw.Select(pair => $"{pair.Key}={(pair.Value.Length <= 8 ? Convert.ToHexString(pair.Value) : pair.Value.Length + "B")}"))}");
		foreach (FxoRootParameter parameter in technique.Parameters)
		{
			Console.WriteLine($"shippedpso    root type {parameter.Type} vis {parameter.Visibility} {string.Join(", ", parameter.Ranges.Select(range => $"range type {range.Type} count {range.Count} base {range.BaseRegister} space {range.Space} offset {range.OffsetInTable}"))} {string.Join(" ", parameter.Raw.Where(pair => pair.Key is "Register" or "Space").Select(pair => $"{pair.Key}={Little(pair.Value)}"))}");
		}
		FxoPass pass = technique.Passes[passIndex];
		Console.WriteLine($"shippedpso    pass {passIndex} {pass.VertexShader}/{pass.PixelShader} state blocks {string.Join(",", pass.StateBlocks)}");
		foreach ((string stageName, string entry) in new[] { ("vs", pass.VertexShader), ("ps", pass.PixelShader) })
		{
			if (string.IsNullOrEmpty(entry) || bytecode.Find(entry)?.Dxbc is not { } dxbc)
			{
				continue;
			}
			(IReadOnlyList<DxbcShader.ConstantBuffer> buffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(dxbc);
			foreach (DxbcShader.Binding binding in bindings)
			{
				Console.WriteLine($"shippedpso    {stageName} {binding.Kind} {binding.Name} reg {binding.BindPoint} space {binding.Space} count {binding.BindCount}");
			}
			foreach (DxbcShader.ConstantBuffer buffer in buffers)
			{
				Console.WriteLine($"shippedpso    {stageName} cbuffer {buffer.Name} {buffer.Size} B: {string.Join(" ", (buffer.Variables ?? []).Select(variable => $"{variable.Name}@{variable.Offset}"))}");
			}
		}
	}

	private static void DrainDebugMessages(ID3D12Device device)
	{
		using ID3D12InfoQueue? queue = device.QueryInterfaceOrNull<ID3D12InfoQueue>();
		if (queue == null)
		{
			return;
		}
		for (ulong index = 0; index < queue.NumStoredMessages; index++)
		{
			Console.WriteLine($"shippedpso    d3d12:{(int)queue.GetMessage(index).Id} {queue.GetMessage(index).Description}");
		}
		queue.ClearStoredMessages();
	}

	private static byte[] Stage(FxoEffectFile bytecode, string name) =>
		bytecode.Find(name)?.Dxbc ?? throw new InvalidDataException($"entry point {name} has no bytecode in this .fxo");

	/// <summary>
	/// Diagnostic, <c>ISLAND_SHIPPED_PSO=&lt;effect&gt;;&lt;technique&gt;;&lt;state slot&gt;;&lt;vertex format&gt;[;&lt;pass&gt;]</c>: creates the
	/// root signature and pipeline of every DX12 variant of one shipped effect on a real device. The pass index
	/// (default 0) selects which pass of the technique is created and dumped.
	/// </summary>
	public static bool ProbeIfRequested(string? gameFolder)
	{
		if (ViewerSwitches.ShippedPipelineSpec is not { Length: > 0 } spec || gameFolder == null)
		{
			return false;
		}
		string[] parts = spec.Split(';');
		int passIndex = parts.Length > 4 && parts[4].Length > 0 ? int.Parse(parts[4], System.Globalization.CultureInfo.InvariantCulture) : 0;
		Probe(gameFolder, parts[0], parts[1], int.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture), parts[3], passIndex);
		return true;
	}

	/// <summary>
	/// The input layout a shipped vertex shader declares in its DXBC <c>ISGN</c> chunk. Used when the
	/// effect has no vertex-format string to pass to <see cref="InputLayout"/> — the ocean's
	/// <c>vsWaterFFT</c> is one: it takes application-provided input (D3D12 rejects a null layout with
	/// <c>d3d12:658</c>) but the technique carries no format name.
	/// </summary>
	internal static InputElementDescription[] InputLayoutFromShader(FxoDocument document, FxoPass pass)
	{
		FxoCompiledShader? shader = document.CompiledShaders.FirstOrDefault(item => item.Name == pass.VertexShader);
		if (shader == null)
		{
			return [];
		}
		List<InputElementDescription> elements = [];
		uint offset = 0;
		foreach (DxbcShader.InputElement input in DxbcShader.ReadInputs(shader.ByteCode))
		{
			int components = System.Numerics.BitOperations.PopCount(input.Mask);
			(Format format, uint bytes) = InputFormat(input.ComponentType, components);
			if (format == Format.Unknown)
			{
				Console.WriteLine($"shippedpso  {pass.VertexShader}: input '{input.Semantic}{input.Index}' has component type {input.ComponentType} with mask 0x{input.Mask:X2}, which the layout map does not know; the pipeline will not be created");
				return [];
			}
			elements.Add(new InputElementDescription(input.Semantic, (uint)input.Index, format, 0u, offset));
			offset += bytes;
		}
		return [.. elements];
	}

	/// <summary>
	/// A compiled signature's component type (1 uint32, 2 sint32, 3 float32, 4 float16) and component
	/// count → the view format and its byte size. The shader stores no DXGI format; D3D rebuilds the
	/// element the same way.
	/// </summary>
	private static (Format Format, uint Bytes) InputFormat(uint componentType, int components) => (componentType, components) switch
	{
		(3, 1) => (Format.R32_Float, 4),
		(3, 2) => (Format.R32G32_Float, 8),
		(3, 3) => (Format.R32G32B32_Float, 12),
		(3, 4) => (Format.R32G32B32A32_Float, 16),
		(1, 1) => (Format.R32_UInt, 4),
		(1, 2) => (Format.R32G32_UInt, 8),
		(1, 3) => (Format.R32G32B32_UInt, 12),
		(1, 4) => (Format.R32G32B32A32_UInt, 16),
		(2, 1) => (Format.R32_SInt, 4),
		(2, 2) => (Format.R32G32_SInt, 8),
		(2, 3) => (Format.R32G32B32_SInt, 12),
		(2, 4) => (Format.R32G32B32A32_SInt, 16),
		(4, 1) => (Format.R16_Float, 2),
		(4, 2) => (Format.R16G16_Float, 4),
		(4, 3) or (4, 4) => (Format.R16G16B16A16_Float, 8),
		_ => (Format.Unknown, 0),
	};

	private static void Probe(string gameFolder, string effect, string techniqueName, int stateSlot, string vertexFormat, int passIndex)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		using GameFileDatabase database = GameFileDatabase.Open(Directory.Exists(maindata) ? maindata : gameFolder);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		// Keyed by the MD5 of the 1800 .fx SOURCE; a game that ships only compiled .fxo has none.
		if (!source.TryFind($"data/shaders/fx/{effect}.fx", out _))
		{
			Console.WriteLine($"NOT FOUND  shipped pipeline probe: this data source ships no data/shaders/fx/{effect}.fx; nothing to probe");
			return;
		}
		string hash = Convert.ToHexString(MD5.HashData(source.Read($"data/shaders/fx/{effect}.fx")));
		string[] family = source.Paths.Where(path => path.EndsWith(".fxo", StringComparison.OrdinalIgnoreCase) && string.Equals(Path.GetFileNameWithoutExtension(path).Split('_')[1], hash, StringComparison.OrdinalIgnoreCase)).ToArray();
		// Diagnostic only: the debug layer names the field a create call rejects. Its absence is printed, not hidden.
		if (D3D12GetDebugInterface(out ID3D12Debug? debug).Success && debug != null)
		{
			debug.EnableDebugLayer();
			debug.Dispose();
		}
		else
		{
			Console.WriteLine("shippedpso  debug layer unavailable: failures carry only the HRESULT");
		}
		Result created = D3D12CreateDevice(null, FeatureLevel.Level_12_0, out ID3D12Device? device);
		if (created.Failure || device == null)
		{
			Console.WriteLine($"shippedpso  no D3D12 device: {created}");
			return;
		}
		InputElementDescription[] layout = InputLayout(vertexFormat);
		int ok = 0, failed = 0, skipped = 0;
		foreach (string path in family)
		{
			byte[] bytes = source.Read(path);
			FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
			if (!document.GlobalDefines.Contains("DIRECTX12="))
			{
				skipped++;
				continue;
			}
			FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == techniqueName);
			if (techniqueName == "*")
			{
				// List mode: name the techniques and passes this variant carries, so a probe spec can
				// use the real name instead of guessing one.
				Console.WriteLine($"shippedpso  {Path.GetFileName(path)}: {string.Join(" | ", document.Techniques.Select(item => $"{item.Name}[{string.Join(",", item.Passes.Select(pass => pass.VertexShader + "/" + pass.PixelShader))}]"))}");
				skipped++;
				continue;
			}
			if (technique == null || technique.Passes.Count <= passIndex)
			{
				skipped++;
				continue;
			}
			string stage = "root signature";
			try
			{
				int samples = int.Parse(document.GlobalDefines.First(define => define.StartsWith("AA_SAMPLES=", StringComparison.Ordinal))["AA_SAMPLES=".Length..], System.Globalization.CultureInfo.InvariantCulture);
				using ID3D12RootSignature root = device.CreateRootSignature(RootSignature(document, technique));
				stage = "pipeline";
				// An empty --format means "read the layout from the vertex shader's own signature".
				InputElementDescription[] effective = layout.Length > 0 ? layout : InputLayoutFromShader(document, technique.Passes[passIndex]);
				if (layout.Length == 0 && ok == 0 && failed == 0)
				{
					Console.WriteLine($"shippedpso  {Path.GetFileName(path)} {technique.Passes[passIndex].VertexShader} input: {string.Join(", ", effective.Select(item => $"{item.SemanticName}{item.SemanticIndex} {item.Format} @{item.AlignedByteOffset}"))}");
				}
				using ID3D12PipelineState pipeline = device.CreateGraphicsPipelineState(Pipeline(document, FxoEffect.Read(bytes), technique.Passes[passIndex], stateSlot, root, effective, Format.R16G16B16A16_Float, Format.D32_Float, samples));
				ok++;
				if (ViewerSwitches.ShippedPipelineDump is { Length: > 0 } wanted
					&& wanted.Split(',').All(define => document.GlobalDefines.Concat(document.LocalDefines).Any(item => item.StartsWith(define, StringComparison.Ordinal))))
				{
					DumpBindings(path, document, FxoEffect.Read(bytes), technique, passIndex);
				}
			}
			catch (Exception exception) when (exception is SharpGenException or InvalidDataException or InvalidOperationException or KeyNotFoundException or ArgumentException)
			{
				if (failed++ < 6)
				{
					Console.WriteLine($"shippedpso  FAIL {Path.GetFileName(path)} ({stage}): {exception.GetType().Name}: {exception.Message}");
					DrainDebugMessages(device);
				}
			}
		}
		Console.WriteLine($"shippedpso  {effect}/{techniqueName} slot {stateSlot}: {ok} created, {failed} failed, {skipped} not DX12 or without the technique, of {family.Length} file(s)");
		device.Dispose();
	}
}

