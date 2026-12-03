using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Formats;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 object water: every <c>.cfg</c> MODEL part whose MATERIAL is <c>ShaderID 7</c> (<c>model_water.fx</c>, dispatch doc
/// section 5: canals, irrigation planes, fountains, pools) draws with the compiled <c>model_water</c> variant, technique
/// <c>Default</c>, instead of the viewer's generic prop shading.
///
/// <para>Sources. Variant: the FxoFamily of <c>data/shaders/fx/model_water.fx</c> (hash2 = MD5 of that file); the local defines
/// are the material's own switches plus the engine's per-object set built by <c>0x141cb02a0</c> (catalog section 27.2).
/// Root signature, state blocks, samplers and input layout: the variant's FXO records and the material's
/// <c>&lt;VertexFormat&gt;</c>. Every constant and every descriptor is written by the RDEF name the compiled stage declares.
/// Instance data: <c>cModelMatrixBuffer</c> (<c>StructuredBuffer&lt;float4x3&gt;</c>, <c>constants_model.fxh:67</c>),
/// <c>cModelInstanceDataBuffer</c> (<c>int4</c> per instance, <c>constants_model.fxh:77</c>, layout <c>model_base.fxh:98-257</c>)
/// and <c>cbModelFast.cModelBatchDataOffset</c> (<c>constants_model.fxh:20-24</c>, read by <c>GetModelConstant</c>,
/// <c>model_base.fxh:76-79</c>).</para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The engine's path literal u"data\shaders\fx\model_water.fx" at 0x1451eae48, read from Anno1800.exe.</summary>
	private static string ModelWaterEffectPath => EngineShaderPath(0x1451eae48, "ModelWaterEffectPath");

	/// <summary><c>cModelMatrixBuffer</c> element: <c>float4x3</c> = 48 bytes (RDEF <c>$Element@0:48</c>).</summary>
	private const int ShippedModelMatrixBytes = 48;

	/// <summary><c>cModelInstanceDataBuffer</c> element: <c>int4</c> = 16 bytes (RDEF <c>$Element@0:16</c>).</summary>
	private const int ShippedModelInstanceBytes = 16;

	/// <summary>Per-material constant block size: one 256-byte CBV per material block (D3D12 CBV alignment).</summary>
	private const int ShippedModelBlockBytes = 256;

	/// <summary>
	/// Local defines the engine adds per object, not the material (catalog section 27.2, <c>0x141cb02a0</c>):
	/// <c>ENABLE_MODEL_SHADOW_GPU_CULLING</c> unconditionally (<c>141cb03a6</c>); <c>FAST_DX12_MODEL_RENDER_PATH</c> on the
	/// global path condition at <c>141cb0364..141cb037a</c>; <c>VOLUME_DAMAGE_EFFECT</c> from bit 16 of <c>[obj+0x38]</c>
	/// (<c>141cb030b</c>/<c>141cb0312</c>).
	/// </summary>
	private static readonly string[] ModelWaterEngineDefines = ["ENABLE_MODEL_SHADOW_GPU_CULLING", "FAST_DX12_MODEL_RENDER_PATH", "VOLUME_DAMAGE_EFFECT"];

	internal sealed class ShippedModelVariant1800
	{
		public required string Path { get; init; }
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public required FxoTechnique Technique { get; init; }
		public required Dictionary<(char, string, uint, uint), string> Names { get; init; }
		public required Dictionary<string, DxbcShader.ConstantBuffer> Buffers { get; init; }
		public required uint StencilRef { get; init; }
	}

	internal sealed class ShippedModelMesh1800
	{
		public required ShippedModelVariant1800 Variant { get; init; }
		/// <summary>First descriptor of this mesh's material table (one per root table that is neither global nor per-frame).</summary>
		public required Dictionary<int, int> MaterialTables { get; init; }
		public required ID3D12Resource?[] VertexBuffers { get; init; }
		public required uint Stride { get; init; }
	}

	/// <summary>
	/// The compile defines a <see cref="ObjectTerrainAdaption"/> arm needs in the selected variant. The
	/// block itself is gated by the ADJUST_TO_TERRAIN_HEIGHT material constant, but the arms are compile
	/// defines (model_base.fxh:485-501); a variant without them would keep the stored Y while the material
	/// asks for the terrain, so the pass refuses the part instead of drawing it unadapted.
	/// </summary>
	private static string? TerrainAdaptionDeficit(FxoFamily family, ObjectTerrainAdaption arm)
	{
		List<string> missing = [];
		if (arm is ObjectTerrainAdaption.Absolute or ObjectTerrainAdaption.AbsoluteVertexColored
			&& !family.Vocabulary.Contains("ABSOLUTE_TERRAIN_ADAPTION"))
		{
			missing.Add("ABSOLUTE_TERRAIN_ADAPTION");
		}
		if (arm is ObjectTerrainAdaption.VertexColored or ObjectTerrainAdaption.AbsoluteVertexColored
			&& !family.Vocabulary.Contains("VERTEX_COLORED_TERRAIN_ADAPTION"))
		{
			missing.Add("VERTEX_COLORED_TERRAIN_ADAPTION");
		}
		return missing.Count == 0 ? null : string.Join('/', missing);
	}

	private readonly record struct ShippedModelDraw(PropGpuMesh Mesh, int Level);

	private ID3D12DescriptorHeap? _modelWaterHeap;
	private ID3D12Resource? _modelWaterMaterials;
	private ID3D12Resource? _modelWaterInstances;
	private ShippedTextureCache? _modelWaterTextures;
	private readonly Dictionary<string, ShippedModelVariant1800> _modelWaterVariants = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<ShippedModelDraw, List<(Matrix4x4 World, IslandPropInstance Instance)>> _modelWaterBatches = [];
	private readonly HashSet<string> _modelWaterUnbound = new(StringComparer.Ordinal);
	private readonly List<ShippedModelVariant1800> _modelWaterPixelOrder = [];
	private int _modelWaterCapacity;
	private int _modelWaterProbes;

	/// <summary>Diagnostic: the session height the shipped cTerrainHeightTex carries at a world xz (nearest texel), or NaN.</summary>
	private float SampleCoarseHeightWorld(float x, float z)
	{
		if (_propHeightWorld is not { } heights || _terrain is not { CoarseWidth: > 0 } terrain)
		{
			return float.NaN;
		}
		int width = terrain.CoarseWidth, rows = heights.Length / width;
		int ix = Math.Clamp((int)(x * width / terrain.GridWorldX), 0, width - 1), iz = Math.Clamp((int)(z * rows / terrain.GridWorldZ), 0, rows - 1);
		return heights[(iz * width) + ix];
	}
	private int _modelWaterPixelBase;
	private int _modelWaterPixelSlots;
	private bool _modelWaterGlobalsWritten;
	private double _modelWaterLogTime = -10;

	private void CreateShippedModelWater(PropScene props, IReadOnlyDictionary<string, ID3D12Resource> textures, IReadOnlyDictionary<string, ID3D12Resource> normals)
	{
		List<(int Index, PropModel Model, PropGpuMesh Mesh)> parts = CollectShippedModelParts(props, model => model.ModelWaterMaterial != null);
		if (parts.Count == 0)
		{
			return;
		}
		if ((ShippedArchive ?? _shippedSource) is not { } source || !_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths) || !source.TryFind(ModelWaterEffectPath, out _))
		{
			Log.NotFound("NF-MODEL-WATER", "modelwater.source", $"model_water: {parts.Count} ShaderID 7 part(s), but this session has no shipped data/shaders/fx/model_water.fx source to identify the compiled variant; they keep the generic prop shading");
			return;
		}
		using IDisposable timer = Log.Time("init.modelwater");
		FxoFamily family = LoadShippedFamily1800(source, ModelWaterEffectPath, "model_water");
		ReportModelWaterEngineDefines(family);

		List<(PropModel Model, PropGpuMesh Mesh, ShippedModelVariant1800 Variant)> drawn = [];
		Dictionary<string, int> refused = new(StringComparer.Ordinal);
		string? firstRefused = null;
		foreach ((_, PropModel model, PropGpuMesh mesh) in parts)
		{
			IReadOnlyDictionary<string, string> fields = model.ModelWaterMaterial!.ModelWaterFields!;
			string? reason = null;
			string? path = null;
			if (model.Mesh.RawVertices == null || !fields.TryGetValue("VertexFormat", out string? format))
			{
				reason = "no shipped vertex block or <VertexFormat>";
			}
			else if (fields.GetValueOrDefault("VERTEX_COLOR_FOAM") is { } foam && foam != "0")
			{
				// VERTEX_COLOR_FOAM is tested by model_water.fx:93,208,276 but is in none of the shipped local define sets.
				reason = "VERTEX_COLOR_FOAM=1 has no compiled variant (in 0 shipped local define sets)";
			}
			else
			{
				HashSet<string> locals = ShippedModelLocals(source, ModelWaterEffectPath, family, fields);
				path = family.Find(locals);
				if (path == null)
				{
					reason = $"no shipped variant for [{string.Join(' ', locals.Order(StringComparer.Ordinal))}]";
				}
				else if (TerrainAdaptionDeficit(family, model.TerrainAdaption) is { } deficit)
				{
					reason = "the compiled model_water family carries no {deficit} variant, so the material's terrain adaption cannot run; the part stays on Prop.hlsl";
				}
				else
				{
					try
					{
						ShippedModelVariant1800 variant = ModelWaterVariant(source, path, format);
						if (ShippedPipelines.InputLayout(format).Sum(element => element.Format == Format.R16G16B16A16_Float ? 8 : element.Format == Format.R16G16_Float || element.Format == Format.R8G8B8A8_UNorm ? 4 : 0) != model.Mesh.RawStride)
						{
							reason = $"<VertexFormat> {format} does not sum to the mesh's stride {model.Mesh.RawStride}";
						}
						else
						{
							drawn.Add((model, mesh, variant));
							RecordShaderChoice(mesh, new ShaderChoice("model_water", "model_water.fx", path, variant.Technique.Name, locals.Order(StringComparer.Ordinal).ToList(), null));
						}
					}
					catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidDataException or InvalidOperationException or KeyNotFoundException or ArgumentException)
					{
						reason = $"pipeline creation failed for {Path.GetFileName(path)}: {exception.GetType().Name}: {exception.Message}";
						DrainValidation();
					}
				}
			}
			if (reason != null)
			{
				refused[reason] = refused.GetValueOrDefault(reason) + 1;
				firstRefused ??= $"{model.DescriptorPath} ({reason})";
			}
		}
		foreach ((string reason, int count) in refused)
		{
			Log.NotFound("NF-MODEL-WATER", "modelwater.variant:" + reason, $"model_water: {count} ShaderID 7 part(s) keep the generic prop shading - {reason}; first: {firstRefused}");
		}
		if (drawn.Count == 0)
		{
			return;
		}

		// --- descriptor heap: per-frame global tables, per-frame pixel tables, then one table set per mesh -------------
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		_modelWaterPixelSlots = drawn.Max(item => ShippedModelTableSlots(item.Variant, ShippedModelTableKind.Pixel));
		// The compiled variants pack their per-frame textures into different registers (register 4 is cSmallWaveGradientMap in one
		// and cWaterFoamMap in another), so every variant owns one per-frame input table per frame, named from its own RDEF.
		_modelWaterPixelOrder.Clear();
		_modelWaterPixelOrder.AddRange(_modelWaterVariants.Values);
		_modelWaterPixelBase = ShippedGlobalSlots * FrameCount;
		int materialBase = _modelWaterPixelBase + (_modelWaterPixelSlots * FrameCount * _modelWaterPixelOrder.Count);
		int materialSlots = drawn.Sum(item => ShippedModelTableSlots(item.Variant, ShippedModelTableKind.Material));
		_modelWaterHeap = CreateShaderVisibleSrvHeap(materialBase + materialSlots);
		CpuDescriptorHandle start = _modelWaterHeap.GetCPUDescriptorHandleForHeapStart();
		_modelWaterMaterials = CreateUploadBuffer((ulong)(drawn.Count * 2 * ShippedModelBlockBytes));
		Span<byte> materialData = _modelWaterMaterials.Map<byte>(0, drawn.Count * 2 * ShippedModelBlockBytes);
		materialData.Clear();
		int cursor = materialBase;
		HashSet<string> unwritten = new(StringComparer.Ordinal);
		for (int m = 0; m < drawn.Count; m++)
		{
			(PropModel model, PropGpuMesh mesh, ShippedModelVariant1800 variant) = drawn[m];
			IReadOnlyDictionary<string, string> fields = model.ModelWaterMaterial!.ModelWaterFields!;
			ulong blockAddress = _modelWaterMaterials.GPUVirtualAddress + (ulong)(m * 2 * ShippedModelBlockBytes);
			Dictionary<string, (ulong Address, int Offset)> blocks = new(StringComparer.Ordinal);
			int nextBlock = 0;
			Dictionary<int, int> tables = [];
			for (int p = 0; p < variant.Technique.Parameters.Count; p++)
			{
				FxoRootParameter parameter = variant.Technique.Parameters[p];
				if (ModelWaterKind(parameter) != ShippedModelTableKind.Material)
				{
					continue;
				}
				tables[p] = cursor;
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint i = 0; i < range.Count; i++)
					{
						string kind = RangeClass(range.Type);
						string? name = NameFor(variant.Names, parameter.Visibility, kind, range.Space, range.BaseRegister + i);
						CpuDescriptorHandle handle = Handle(start, increment, cursor++);
						if (kind == "cbv")
						{
							if (name != null && variant.Buffers.TryGetValue(name, out DxbcShader.ConstantBuffer? layout) && nextBlock < 2)
							{
								int offset = ((m * 2) + nextBlock) * ShippedModelBlockBytes;
								WriteModelWaterBlock(materialData.Slice(offset, ShippedModelBlockBytes), layout, fields, unwritten, MaterialSchemaFor(source, ModelWaterEffectPath));
								_device.CreateConstantBufferView(new ConstantBufferViewDescription(blockAddress + (ulong)(nextBlock * ShippedModelBlockBytes), ShippedModelBlockBytes), handle);
								nextBlock++;
							}
							else
							{
								if (name != null)
								{
									ReportModelWaterUnbound(name, "the material table names a constant block the viewer does not write");
								}
								_device.CreateConstantBufferView(new ConstantBufferViewDescription(blockAddress, ShippedModelBlockBytes), handle);
							}
							continue;
						}
						WriteModelWaterMaterialSrv(handle, name, model, fields, source, textures, normals);
					}
				}
			}
			ID3D12Resource?[] buffers = new ID3D12Resource?[PropLod.NotDrawn];
			buffers[0] = _staticUploads!.Create(model.Mesh.RawVertices!);
			for (int level = 1; level < buffers.Length; level++)
			{
				if (model.LevelMeshes?[level]?.RawVertices is { } raw && model.LevelMeshes[level]!.RawStride == model.Mesh.RawStride)
				{
					buffers[level] = _staticUploads.Create(raw);
				}
			}
			mesh.ModelWater = new ShippedModelMesh1800 { Variant = variant, MaterialTables = tables, VertexBuffers = buffers, Stride = (uint)model.Mesh.RawStride };
		}
		_modelWaterMaterials.Unmap(0, null);
		foreach (string name in unwritten)
		{
			Log.NotFound("NF-MODEL-WATER", "modelwater.constant:" + name, $"model_water: material constant {name} is declared by the compiled variant but at least one ShaderID 7 material of this scene does not carry the field; neither that material nor the compiled variant's RDEF default table carries a value, so it stays 0", "Warning");
		}

		HashSet<int> waterModels = [.. _propMeshByModel.Where(pair => pair.Value.ModelWater != null).Select(pair => pair.Key)];
		_modelWaterCapacity = Math.Max(1, props.Instances.Count(instance => waterModels.Contains(instance.FileIndex)));
		_modelWaterInstances = CreateUploadBuffer((ulong)(_modelWaterCapacity * (ShippedModelMatrixBytes + ShippedModelInstanceBytes) * FrameCount));
		EnsureShippedFrameResources(drawn[0].Variant.Buffers);

		Log.Info("modelwater.drawn", $"shipped  model_water: {drawn.Count} of {parts.Count} ShaderID 7 part(s) are drawn with the compiled model_water variant (technique Default) through {_modelWaterVariants.Count} variant(s), {_modelWaterCapacity} instance(s); {parts.Count - drawn.Count} keep the generic prop shading");
		// colony02_3rdparty10_01: the canal water of monument_01_1x1_07_nogroundplate_straight.cfg lies on the terrain; the same
		// .cfg's ShaderID 5 CUT_OUT_TERRAIN volume now clears that terrain's depth (Dx12Viewer.Cutout), so the shader's per-vertex
		// depth offset 0.0005 * frac(10x + 10z) (model_water.fx:403-411) no longer hides triangles behind coplanar terrain.
		Log.Omission("RO-MODEL-WATER", "modelwater.order", "model_water: the engine's pass position of model_water Default is NOT FOUND in docs/anno1800; the viewer draws it after the ocean and inland water block, where the colour/depth copies it samples exist");
		Log.Omission("RO-MODEL-WATER", "modelwater.stateslot", "model_water: the pass declares sbModel (slot 0) and sbModelWaterAlpha (slot 1, LESS_EQUAL + ZWrite + PREMULT_ALPHA_BLEND_STATES, model_water.fx:748-756); which slot the engine selects is not traced, slot 1 (the blended water block) is used");
		Log.Omission("RO-MODEL-WATER", "modelwater.mrt", "model_water: technique Default declares RenderTarget[0] and [1] = RTT_DEFAULT (model_water.fx:783-784) but psDefault writes only SV_Target(0) (PSOutModelWater, :416-419); the viewer binds its single scene colour target");
		Log.Omission("RO-MODEL-WATER", "modelwater.techniques", "model_water: only technique Default runs; ScreenSpaceReflect/SSRDepth (the SSR stencil marks, ENABLE_SCREEN_SPACE_REFLECTIONS model_water.fx:16), Reflection, ModelObj2Shadow and ModelNormalsDepth are not run, so cScreenReflectMap holds only the inland SSR result and the shadow/normal passes still draw these meshes with the generic path");
		Log.Omission("RO-MODEL-WATER", "modelwater.instance", "model_water: cModelInstanceDataBuffer x = instance colour as ARGB4444 (dye 0, no brightness boost, not electrified), y = packed object Y (6.9 fixed point, model_base.fxh:207-213) + EffectsEnabled 1 (no running sequence) + NoTerrainAdapt = !instance.AdaptTerrainHeight, z = 0 (no accumulated sequence time, no damage impacts); the engine's CModelConfig::m_ModelConstant producer is not traced");
	}

	private enum ShippedModelTableKind { Global, Pixel, Material, Other }

	/// <summary>A descriptor table's role, read from its ranges: space 1 = global table, space 2 = material, space 0 = per-frame inputs.</summary>
	private static ShippedModelTableKind ModelWaterKind(FxoRootParameter parameter) =>
		parameter.Type != 0 || parameter.Ranges.Count == 0 ? ShippedModelTableKind.Other
		: parameter.Ranges.Any(range => range.Space == 1) ? ShippedModelTableKind.Global
		: parameter.Ranges.All(range => range.Space == 2) ? ShippedModelTableKind.Material
		: ShippedModelTableKind.Pixel;

	private static int ShippedModelTableSlots(ShippedModelVariant1800 variant, ShippedModelTableKind kind) =>
		variant.Technique.Parameters.Where(parameter => ModelWaterKind(parameter) == kind).Sum(parameter => parameter.Ranges.Sum(range => (int)range.Count));

	/// <summary>
	/// The local define set the material asks for: every bare define of the family the material sets non-zero,
	/// every bare define the material omits but the shipped schema declares <c>default = true</c>
	/// (<see cref="MaterialSchema"/> — the engine compiles from that value, so "absent" is not "off"),
	/// <c>NUM_BONES_PER_VERTEX=n</c>, and the engine's per-object set.
	/// </summary>
	private HashSet<string> ShippedModelLocals(ArchiveGameDataSource source, string effectPath, FxoFamily family, IReadOnlyDictionary<string, string> fields)
	{
		MaterialSchema schema = MaterialSchemaFor(source, effectPath);
		HashSet<string> locals = new(StringComparer.Ordinal);
		foreach (string name in family.Vocabulary)
		{
			if (name.Contains('=') || ModelWaterEngineDefines.Contains(name, StringComparer.Ordinal))
			{
				continue;
			}
			bool present = fields.TryGetValue(name, out string? value);
			if (MaterialSchema.IsOn(name, present ? value : null, schema))
			{
				locals.Add(name);
				if (!present)
				{
					ReportSchemaDefault(name, schema);
				}
			}
		}
		if (family.ValuesOf("NUM_BONES_PER_VERTEX").Count > 0)
		{
			locals.Add("NUM_BONES_PER_VERTEX=" + (fields.GetValueOrDefault("NumBonesPerVertex") ?? "0"));
		}
		// 141cb03a6 adds ENABLE_MODEL_SHADOW_GPU_CULLING unconditionally; FAST_DX12_MODEL_RENDER_PATH is taken when the
		// family ships it (see ReportModelWaterEngineDefines); VOLUME_DAMAGE_EFFECT is left out (undamaged object).
		foreach (string engine in ModelWaterEngineDefines[..2])
		{
			if (family.Vocabulary.Contains(engine))
			{
				locals.Add(engine);
			}
		}
		return locals;
	}

	private static void ReportModelWaterEngineDefines(FxoFamily family)
	{
		Log.Omission("RO-MODEL-WATER", "modelwater.define.fast", $"model_water: FAST_DX12_MODEL_RENDER_PATH depends on the global path condition at 141cb0364..141cb037a (global [+8] in 1..2 and not [+0xe4] & 0x40), whose value is not read; the viewer chooses ON{(family.Vocabulary.Contains("FAST_DX12_MODEL_RENDER_PATH") ? "" : " (but this device's family does not ship it, so it is left out)")} - every DX12 local define set of the family carries it, so the non-fast cbModel form exists only for DX11 builds");
		Log.Omission("RO-MODEL-WATER", "modelwater.define.volume", "model_water: VOLUME_DAMAGE_EFFECT is bit 16 of the object flag word [obj+0x38] (141cb030b/141cb0312), a runtime damage state the viewer has no source for; every part takes the undamaged variant (define absent)");
		Log.Info("modelwater.define.shadow", "shipped  model_water: ENABLE_MODEL_SHADOW_GPU_CULLING is defined for every part (added unconditionally by 0x141cb02a0 at 141cb03a6)");
	}

	private ShippedModelVariant1800 ModelWaterVariant(ArchiveGameDataSource source, string path, string vertexFormat)
	{
		string key = path + "|" + vertexFormat;
		if (_modelWaterVariants.TryGetValue(key, out ShippedModelVariant1800? existing))
		{
			return existing;
		}
		(byte[] bytes, FxoDocument document, FxoEffectFile effect) = LoadShippedEffect1800(source, path);
		FxoTechnique technique = document.Techniques.First(item => item.Name == "Default");
		FxoPass pass = technique.Passes[0];
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		// Slot 1 = sbModelWaterAlpha (see the modelwater.stateslot omission).
		int slot = Math.Min(1, pass.StateBlocks.Count - 1);
		GraphicsPipelineStateDescription description = ShippedPipelines.Pipeline(document, effect, pass, slot, root, ShippedPipelines.InputLayout(vertexFormat), [Format.R16G16B16A16_Float], FrameDepthFormat, _msaaSamples);
		// Diagnostics only, printed when used: mwnodepth = depth test off, mwnocull = culling off; they isolate which
		// fixed-function state hides a surface. Neither is a rendering option.
		if (ShippedDiag("mwnodepth"))
		{
			DepthStencilDescription depth = description.DepthStencilState;
			depth.DepthFunc = ComparisonFunction.Always;
			description.DepthStencilState = depth;
			Console.WriteLine("DIAG     model_water: depth test ALWAYS (ISLAND_SHIPPED_DIAG mwnodepth)");
		}
		if (ShippedDiag("mwnocull"))
		{
			RasterizerDescription rasterizer = description.RasterizerState;
			rasterizer.CullMode = CullMode.None;
			description.RasterizerState = rasterizer;
			Console.WriteLine($"DIAG     model_water: cull NONE (ISLAND_SHIPPED_DIAG mwnocull), shipped block cull {description.RasterizerState.CullMode}");
		}
		Console.WriteLine($"shipped  model_water: {pass.StateBlocks[slot]} -> depth {description.DepthStencilState.DepthEnable}/{description.DepthStencilState.DepthFunc}/{description.DepthStencilState.DepthWriteMask}, cull {description.RasterizerState.CullMode}, blend {description.BlendState.RenderTarget[0].BlendEnable} {description.BlendState.RenderTarget[0].SourceBlend}/{description.BlendState.RenderTarget[0].DestinationBlend}");
		ID3D12PipelineState pipeline = _device.CreateGraphicsPipelineState(description);
		ShippedPipelines.PipelineState state = ShippedPipelines.ApplyStates(document.RenderStates[pass.StateBlocks[slot]]);
		Dictionary<(char, string, uint, uint), string> names = [];
		Dictionary<string, DxbcShader.ConstantBuffer> buffers = new(StringComparer.Ordinal);
		foreach ((char stage, string entry) in new[] { ('v', pass.VertexShader), ('p', pass.PixelShader) })
		{
			if (string.IsNullOrEmpty(entry) || effect.Find(entry)?.Dxbc is not { } dxbc)
			{
				continue;
			}
			(IReadOnlyList<DxbcShader.ConstantBuffer> stageBuffers, IReadOnlyList<DxbcShader.Binding> bindings) = DxbcShader.ReadBindings(dxbc);
			foreach (DxbcShader.ConstantBuffer buffer in stageBuffers)
			{
				buffers.TryAdd(buffer.Name, buffer);
			}
			foreach (DxbcShader.Binding binding in bindings)
			{
				for (int i = 0; i < Math.Max(1, binding.BindCount); i++)
				{
					names[(stage, KindClass(binding.Kind), (uint)binding.Space, (uint)(binding.BindPoint + i))] = binding.Name;
				}
			}
		}
		ShippedModelVariant1800 variant = new() { Path = path, Root = root, Pipeline = pipeline, Technique = technique, Names = names, Buffers = buffers, StencilRef = state.StencilRef ?? 0 };
		_modelWaterVariants[key] = variant;
		Console.WriteLine($"shipped  model_water: variant {Path.GetFileName(path)} [{string.Join(' ', document.LocalDefines)}], layout {vertexFormat}, state block {pass.StateBlocks[slot]}");
		return variant;
	}

	/// <summary>
	/// Writes one material constant block by RDEF name: a 4-byte variable reads the field of the same name, a 12/16-byte
	/// one the <c>.r/.g/.b(/.a)</c> or <c>.x/.y/.z(/.w)</c> fields. A declared variable with no field takes the
	/// <b>compiled variant's own default</b> (<see cref="DxbcShader.Variable.Default"/>, the RDEF default-value table),
	/// which is the value the effect compiler recorded from the parameter declaration — the engine's material system
	/// hands a material that omits the parameter that value, not 0. Only a variable that has neither is collected.
	/// </summary>
	private static void WriteModelWaterBlock(Span<byte> block, DxbcShader.ConstantBuffer layout, IReadOnlyDictionary<string, string> fields, HashSet<string> unwritten, MaterialSchema schema)
	{
		foreach (DxbcShader.Variable variable in layout.Variables ?? [])
		{
			int components = Math.Max(1, variable.Size / 4);
			string[][] suffixes = components == 1 ? [[""]] : [["r", "g", "b", "a"], ["x", "y", "z", "w"]];
			bool written = false;
			foreach (string[] set in suffixes)
			{
				float[] values = new float[components];
				bool all = true;
				for (int c = 0; c < components && all; c++)
				{
					string name = set[0].Length == 0 ? variable.Name : variable.Name + "." + set[c];
					all = fields.TryGetValue(name, out string? text) && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out values[c]);
				}
				if (all)
				{
					SetFloats(block, variable.Offset, values);
					written = true;
					break;
				}
			}
			if (written)
			{
				continue;
			}
			if (components == 1 && schema.ScalarDefaultOf(variable.Name) is { } declared)
			{
				SetFloats(block, variable.Offset, [declared]);
				ReportConstantDefault(layout.Name, variable.Name, $"the shipped schema default {declared.ToString(CultureInfo.InvariantCulture)} is written ({MaterialSchemaPath}:{schema.LineOf(variable.Name)}), which is what the engine's material system gives a material that omits the parameter");
				continue;
			}
			if (variable.Default is { Length: > 0 } defaults)
			{
				defaults.AsSpan(0, Math.Min(defaults.Length, variable.Size)).CopyTo(block[variable.Offset..]);
				ReportConstantDefault(layout.Name, variable.Name, $"the compiled variant's RDEF default is written ({Convert.ToHexString(defaults)}), which is the initializer the effect compiler recorded");
				continue;
			}
			unwritten.Add($"{layout.Name}.{variable.Name}");
		}
	}

	/// <summary>Constant names whose shipped default has been applied and printed once, so the substitution is visible in the log.</summary>
	private static readonly HashSet<string> MaterialConstantDefaultsReported = new(StringComparer.Ordinal);

	private static void ReportConstantDefault(string buffer, string name, string source)
	{
		if (MaterialConstantDefaultsReported.Add($"{buffer}.{name}"))
		{
			Log.Info("material.constant.default", $"shipped  material constant {buffer}.{name}: the material does not carry the field, so {source}");
		}
	}

	private void WriteModelWaterMaterialSrv(CpuDescriptorHandle handle, string? name, PropModel model, IReadOnlyDictionary<string, string> fields, ArchiveGameDataSource source,
		IReadOnlyDictionary<string, ID3D12Resource> textures, IReadOnlyDictionary<string, ID3D12Resource> normals)
	{
		ID3D12Resource? resource = name switch
		{
			null => null,
			"cModelDiffTex" when model.DiffusePath != null && textures.TryGetValue(model.DiffusePath, out ID3D12Resource? diffuse) => diffuse,
			"cModelNormalTex" when model.NormalPath != null && normals.TryGetValue(model.NormalPath, out ID3D12Resource? normal) => normal,
			_ when fields.TryGetValue(name, out string? declared) => ModelWaterTexture(source, declared),
			_ => null,
		};
		if (resource == null && name != null)
		{
			ReportModelWaterUnbound(name, fields.ContainsKey(name) ? "the material's texture did not resolve to a shipped .dds (<stem>_0.dds rule)" : "the material carries no field of this name");
		}
		ShippedSrv(handle, resource);
	}

	/// <summary>A material texture by the engine's <c>.psd</c> -&gt; <c>&lt;stem&gt;_0.dds</c> rule (<see cref="PropScene.ResolveTexture"/>), loaded once.</summary>
	private ID3D12Resource? ModelWaterTexture(ArchiveGameDataSource source, string declared) =>
		(_modelWaterTextures ??= new ShippedTextureCache(_device, "model_water", PropScene.ResolveTexture, UploadRawDdsTexture)).Get(source, declared);

	private void ReportModelWaterUnbound(string name, string reason) =>
		ReportShippedUnbound(_modelWaterUnbound, "RO-MODEL-WATER", "modelwater.unbound.", "model_water", name, reason);

	/// <summary>Queues one instance; false when this mesh level has no shipped vertex block (the generic path draws it).</summary>
	private bool QueueShippedModelWater(PropGpuMesh mesh, IslandPropInstance instance, int level)
	{
		if (mesh.ModelWater == null || level >= mesh.ModelWater.VertexBuffers.Length || mesh.ModelWater.VertexBuffers[level] == null)
		{
			return false;
		}
		QueueShippedModelInstance(_modelWaterBatches, mesh, level, instance);
		return true;
	}

	/// <summary>The per-frame inputs (space 0 table): written every frame into this frame's region, so no view is stale.</summary>
	private void WriteModelWaterPixelDescriptor(CpuDescriptorHandle handle, string? name)
	{
		switch (name)
		{
			case null:
				WriteNullTexture2DSrv(handle);
				return;
			case "cColorBufferCopy" when _water != null && _water.RecreateSrv(WaterPass.SceneColourSrvSlot, handle):
			case "cWaterFoamMap" when _water != null && _water.RecreateSrv(WaterPass.FoamSrvSlot, handle):
			case "cSmallWaveGradientMap" when _water != null && _water.RecreateSrv(WaterPass.SmallWaveGradientSrvSlot, handle):
				return;
			case "cDepthBufferCopy" when _depthSampleZero?.Target != null:
				_device.CreateShaderResourceView(_depthSampleZero.Target, new ShaderResourceViewDescription
				{
					Format = Format.R32_Float,
					ViewDimension = ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = 5768,
					Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
				}, handle);
				return;
			case "cDepthBufferCopy" when _depthCopy != null:
				_device.CreateShaderResourceView(_depthCopy, new ShaderResourceViewDescription
				{
					Format = FrameDepthSrvFormat,
					ViewDimension = ShaderResourceViewDimension.Texture2D,
					Shader4ComponentMapping = 5768,
					Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1, PlaneSlice = 0 },
				}, handle);
				return;
		}
		if (WriteSsrDescriptor(handle, name))
		{
			return;
		}
		ReportModelWaterUnbound(name, name is "cScreenReflectMap" or "cScreenReflectNormalMap" ? "the inland SSR chain (its only producer) is not active in this scene" : "no viewer resource is wired to this name");
		WriteNullTexture2DSrv(handle);
	}

	private void DrawShippedModelWater(float aspect, Matrix4x4 viewProjection, CpuDescriptorHandle rtv, CpuDescriptorHandle dsv)
	{
		if (_modelWaterBatches.Count == 0 || _modelWaterHeap == null || _modelWaterInstances == null)
		{
			_modelWaterBatches.Clear();
			return;
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		if (!_modelWaterGlobalsWritten)
		{
			_modelWaterGlobalsWritten = true;
			// terrain: true also binds t17/t18 cPrefilteredSpecularCube0/1 and t21 cPrefilteredBRDF, which psDefault reads.
			WriteShippedGlobalTables(_modelWaterHeap.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: true);
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle cpu = _modelWaterHeap.GetCPUDescriptorHandleForHeapStart();
		GpuDescriptorHandle gpu = _modelWaterHeap.GetGPUDescriptorHandleForHeapStart();
		int frame = _frameIndex;

		// Instance records of this frame: matrices first, then the int4 constants, each region frame-indexed.
		int matrixRegion = _modelWaterCapacity * ShippedModelMatrixBytes, instanceRegion = _modelWaterCapacity * ShippedModelInstanceBytes;
		int frameBytes = matrixRegion + instanceRegion;
		Span<byte> data = _modelWaterInstances.Map<byte>(0, frameBytes * FrameCount).Slice(frame * frameBytes, frameBytes);
		List<(ShippedModelDraw Key, uint First, uint Count)> draws = [];
		uint index = 0;
		foreach ((ShippedModelDraw key, List<(Matrix4x4 World, IslandPropInstance Instance)> list) in _modelWaterBatches)
		{
			uint first = index;
			foreach ((Matrix4x4 w, IslandPropInstance instance) in list)
			{
				if (index >= _modelWaterCapacity)
				{
					break;
				}
				// float4x3 in column-major storage (constants_model.fxh:66-67): three columns of (M1j, M2j, M3j, M4j).
				Span<float> matrix = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(data.Slice((int)index * ShippedModelMatrixBytes, ShippedModelMatrixBytes));
				matrix[0] = w.M11; matrix[1] = w.M21; matrix[2] = w.M31; matrix[3] = w.M41;
				matrix[4] = w.M12; matrix[5] = w.M22; matrix[6] = w.M32; matrix[7] = w.M42;
				matrix[8] = w.M13; matrix[9] = w.M23; matrix[10] = w.M33; matrix[11] = w.M43;
				Span<uint> constant = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(data.Slice(matrixRegion + ((int)index * ShippedModelInstanceBytes), ShippedModelInstanceBytes));
				uint Nibble(float value) => (uint)Math.Clamp((int)MathF.Round(value * 15f), 0, 15);
				// model_base.fxh:98-111 GetObjectColor: a(15..12) r(11..8) g(7..4) b(3..0).
				constant[0] = (Nibble(instance.Color.W) << 12) | (Nibble(instance.Color.X) << 8) | (Nibble(instance.Color.Y) << 4) | Nibble(instance.Color.Z);
				// model_base.fxh:207-213 (6.9 fixed point from -4), :197-202 EffectsEnabled bit 16, :179-184 NoTerrainAdapt bit 7.
				uint packedY = (uint)Math.Clamp((int)((instance.Position.Y + 4f) * 512f), 0, 0x7fff);
				// Diagnostic only (ISLAND_SHIPPED_DIAG=mwnoadapt): set NoTerrainAdapt for every instance, so a frame diff shows
				// what the shader's terrain adaption contributes.
				bool adapt = instance.AdaptTerrainHeight && !ShippedDiag("mwnoadapt");
				constant[1] = (packedY << 17) | (1u << 16) | (adapt ? 0u : 1u << 7);
				if (ShippedDiag("mwprobe") && _modelWaterProbes++ < 8)
				{
					float terrain = SampleCoarseHeightWorld(instance.Position.X, instance.Position.Z);
					Console.WriteLine(FormattableString.Invariant($"DIAG     model_water instance {index}: position ({instance.Position.X:0.###}, {instance.Position.Y:0.###}, {instance.Position.Z:0.###}), packed y {packedY} -> objectPosY {(packedY / 512f) - 4f:0.####}, adapt {adapt}, coarse terrain height at xz {terrain:0.####}, scale ({instance.Scale.X:0.###}, {instance.Scale.Y:0.###}, {instance.Scale.Z:0.###})"));
				}
				constant[2] = 0;
				constant[3] = index;
				index++;
			}
			if (index > first)
			{
				draws.Add((key, first, index - first));
			}
		}
		_modelWaterInstances.Unmap(0, null);
		_modelWaterBatches.Clear();

		_commandList.SetDescriptorHeaps(_modelWaterHeap);
		_commandList.OMSetRenderTargets(rtv, dsv);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _width, _height));
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		ulong matrices = _modelWaterInstances.GPUVirtualAddress + (ulong)(frame * frameBytes);
		ulong constants = matrices + (ulong)matrixRegion;
		ulong context = _shippedFrameConstants!.GPUVirtualAddress + (ulong)((frame * _shippedFrameBytes) + 2816);
		// The per-frame inputs are re-created every frame, so a source the water pass replaced since the last frame
		// (the scene colour copy starts as a placeholder) is never sampled stale.
		Dictionary<ShippedModelVariant1800, int> pixelTables = [];
		foreach (ShippedModelVariant1800 variant in draws.Select(draw => draw.Key.Mesh.ModelWater!.Variant).Distinct())
		{
			int tableFirst = _modelWaterPixelBase + (((_modelWaterPixelOrder.IndexOf(variant) * FrameCount) + frame) * _modelWaterPixelSlots);
			pixelTables[variant] = tableFirst;
			foreach (FxoRootParameter parameter in variant.Technique.Parameters.Where(parameter => ModelWaterKind(parameter) == ShippedModelTableKind.Pixel))
			{
				int slot = tableFirst;
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint i = 0; i < range.Count; i++)
					{
						WriteModelWaterPixelDescriptor(Handle(cpu, increment, slot++), RangeClass(range.Type) == "srv" ? NameFor(variant.Names, parameter.Visibility, "srv", range.Space, range.BaseRegister + i) : null);
					}
				}
			}
		}
		ShippedModelVariant1800? bound = null;
		int parts = 0;
		foreach ((ShippedModelDraw key, uint first, uint count) in draws)
		{
			ShippedModelMesh1800 water = key.Mesh.ModelWater!;
			ShippedModelVariant1800 variant = water.Variant;
			if (!ReferenceEquals(bound, variant))
			{
				bound = variant;
				_commandList.SetGraphicsRootSignature(variant.Root);
				_commandList.SetPipelineState(variant.Pipeline);
				_commandList.OMSetStencilRef(variant.StencilRef);
			}
			BindModelWaterRoot(variant, water, first, gpu, increment, frame, pixelTables[variant], matrices, constants, context);
			ID3D12Resource vertices = water.VertexBuffers[key.Level]!;
			_commandList.IASetVertexBuffers(0, new VertexBufferView(vertices.GPUVirtualAddress, (uint)vertices.Description.Width, water.Stride));
			PropLevelBuffers? level = key.Level == 0 ? null : key.Mesh.Levels?[key.Level];
			ID3D12Resource indexBuffer = level?.IndexBuffer ?? key.Mesh.IndexBuffer;
			uint indexCount = level?.IndexCount ?? key.Mesh.IndexCount;
			_commandList.IASetIndexBuffer(indexBuffer.GPUVirtualAddress, indexCount * 4, Format.R32_UInt);
			FrameStats.CountIndexedDraw(indexCount, count);
			_commandList.DrawIndexedInstanced(indexCount, count, 0, 0, 0);
			parts++;
		}
		RestoreViewerRoot();
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _modelWaterLogTime >= 2.0)
		{
			_modelWaterLogTime = now;
			Console.WriteLine($"shipped  model_water: {parts} draw(s), {index} instance(s) with technique Default");
		}
	}

	/// <summary>Binds every root parameter of <paramref name="variant"/> after its root signature was set.</summary>
	private void BindModelWaterRoot(ShippedModelVariant1800 variant, ShippedModelMesh1800 water, uint first, GpuDescriptorHandle gpu, uint increment, int frame, int pixelFirst, ulong matrices, ulong constants, ulong context, GpuDescriptorHandle? globalBase = null)
	{
		for (int p = 0; p < variant.Technique.Parameters.Count; p++)
		{
			FxoRootParameter parameter = variant.Technique.Parameters[p];
			switch (ModelWaterKind(parameter))
			{
				case ShippedModelTableKind.Global:
					// A draw whose global table is a second per-frame region (the shadow cut-out) passes
					// that region's base; the material tables are absolute heap slots and keep `gpu`.
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(globalBase ?? gpu, increment, frame * ShippedGlobalSlots));
					continue;
				case ShippedModelTableKind.Pixel:
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(gpu, increment, pixelFirst));
					continue;
				case ShippedModelTableKind.Material:
					_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(gpu, increment, water.MaterialTables[p]));
					continue;
			}
			uint register = parameter.Raw.TryGetValue("Register", out byte[]? raw) && raw.Length > 0 ? raw[0] : 0u;
			uint space = parameter.Raw.TryGetValue("Space", out byte[]? rawSpace) && rawSpace.Length > 0 ? rawSpace[0] : 0u;
			switch (parameter.Type)
			{
				case 1:
					_commandList.SetGraphicsRoot32BitConstant((uint)p, first, 0);
					break;
				case 2:
					_commandList.SetGraphicsRootConstantBufferView((uint)p, context);
					break;
				case 3:
					_commandList.SetGraphicsRootShaderResourceView((uint)p, NameFor(variant.Names, parameter.Visibility, "srv", space, register) == "cModelInstanceDataBuffer" ? constants : matrices);
					break;
			}
		}
	}

	private void DisposeShippedModelWater()
	{
		DisposeShippedVariants(_modelWaterVariants);
		_modelWaterTextures?.Dispose();
		_modelWaterTextures = null;
		_modelWaterHeap?.Dispose();
		_modelWaterMaterials?.Dispose();
		_modelWaterInstances?.Dispose();
	}
}