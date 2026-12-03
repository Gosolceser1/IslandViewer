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
/// Anno 1800 PBR models: every <c>.cfg</c> MODEL part whose MATERIAL is <c>ShaderID 8</c> (<c>model_pbr.fx</c>; shader record table
/// <c>0x145f246d0</c>, ANNO1800-GAP-LEDGER.md) draws with the compiled <c>model_pbr</c> variant, technique <c>ModelDefault</c>,
/// state block <c>sbModel</c> (slot 0 of <c>model_pbr.fx:218</c>), in the opaque pass right after the props, instead of the
/// viewer's Prop.hlsl. A copy of the model_glass path (<see cref="CreateShippedModelGlass"/>): variant from the material's own
/// switches plus the engine's per-object defines (<c>0x141cb02a0</c>, catalog section 27.2), root signature, input layout, samplers
/// and states from the variant's FXO records, every constant and descriptor by RDEF name.
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The opaque state block of ModelDefault, by its shipped name (slot 0, <c>model_pbr.fx:218</c>).</summary>
	private const string ModelPbrStateBlock = "sbModel";

	private ID3D12DescriptorHeap? _modelPbrHeap;
	private ID3D12Resource? _modelPbrMaterials;
	private ID3D12Resource? _modelPbrInstances;
	private readonly List<ID3D12Resource> _modelPbrTextures = [];
	private readonly Dictionary<string, ID3D12Resource?> _modelPbrTextureByPath = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, ShippedModelVariant1800> _modelPbrVariants = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<ShippedModelDraw, List<(Matrix4x4 World, IslandPropInstance Instance)>> _modelPbrBatches = [];
	private readonly HashSet<string> _modelPbrUnbound = new(StringComparer.Ordinal);
	private readonly List<ShippedModelVariant1800> _modelPbrPixelOrder = [];
	private int _modelPbrCapacity;
	private int _modelPbrPixelBase;
	private int _modelPbrPixelSlots;
	private bool _modelPbrGlobalsWritten;
	private double _modelPbrLogTime = -10;
	private readonly Dictionary<ShippedModelVariant1800, ShippedModelVariant1800> _modelPbrPrePasses = [];
	private readonly Dictionary<ShippedModelVariant1800, ShippedModelVariant1800> _modelPbrShadows = [];
	private readonly Dictionary<PropGpuMesh, int> _modelPbrBones = [];
	private readonly Dictionary<PropGpuMesh, ShippedModelAnimation> _modelPbrAnimation = [];
	private int _modelPbrMatrixCapacity;

	/// <summary>
	/// Matrices one instance occupies in cModelMatrixBuffer: 1 + the largest BLENDINDICES byte in any level's vertices
	/// (GetBoneMatrixIndices, model_base.fxh:243-250: index = byte*255+0.5 added to the world-matrix index), 1 unskinned.
	/// </summary>
	private static int BoneMatrixCount(PropModel model)
	{
		string format = model.ModelPbrMaterial?.ModelWaterFields?.GetValueOrDefault("VertexFormat") ?? model.Mesh.Format;
		InputElementDescription[] layout;
		try
		{
			layout = ShippedPipelines.InputLayout(format);
		}
		catch (InvalidDataException)
		{
			return 1;
		}
		int max = -1;
		foreach (InputElementDescription element in layout.Where(element => element.SemanticName == "BLENDINDICES"))
		{
			foreach (RdmMesh? level in new[] { model.Mesh }.Concat(model.LevelMeshes ?? []))
			{
				if (level?.RawVertices is not { } raw || level.RawStride <= 0)
				{
					continue;
				}
				for (int vertex = 0; vertex + level.RawStride <= raw.Length; vertex += level.RawStride)
				{
					for (int c = 0; c < 4; c++)
					{
						max = Math.Max(max, raw[vertex + (int)element.AlignedByteOffset + c]);
					}
				}
			}
		}
		return Math.Max(1, max + 1);
	}

	private void CreateShippedModelPbr(PropScene props, IReadOnlyDictionary<string, ID3D12Resource> textures, IReadOnlyDictionary<string, ID3D12Resource> normals)
	{
		List<(PropModel Model, PropGpuMesh Mesh)> parts = [];
		foreach ((int modelIndex, PropGpuMesh mesh) in _propMeshByModel)
		{
			if (props.Models[modelIndex].ModelPbrMaterial != null)
			{
				parts.Add((props.Models[modelIndex], mesh));
			}
		}
		if (parts.Count == 0)
		{
			Log.Info("modelpbr.none", "shipped  model_pbr: this scene places no ShaderID 8 MODEL part");
			return;
		}
		if (!ViewerSwitches.ShippedModelPbr)
		{
			Log.Omission("RO-MODEL-PBR", "modelpbr.off", $"model_pbr: {parts.Count} ShaderID 8 MODEL part(s) keep Prop.hlsl: ISLAND_SHIPPED_MODELPBR=0 disables the compiled model_pbr pass (diagnostic)");
			return;
		}
		if ((ShippedArchive ?? _shippedSource) is not { } source || !_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths) || !source.TryFind(Dx12Viewer.EngineShaderPath(0x1451eae08, "ModelPbrEffectPath"), out _))
		{
			Log.NotFound("NF-MODEL-PBR", "modelpbr.source", $"model_pbr: {parts.Count} ShaderID 8 MODEL part(s), but this session has no shipped data/shaders/fx/model_pbr.fx source to identify the compiled variant; they keep the opaque generic prop shading");
			return;
		}
		using IDisposable timer = Log.Time("init.modelpbr");
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(Dx12Viewer.EngineShaderPath(0x1451eae08, "ModelPbrEffectPath"))));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		Console.WriteLine($"shipped  model_pbr: {family.Variants} local define set(s) for this device, vocabulary {string.Join(' ', family.Vocabulary.Order(StringComparer.Ordinal))}");

		List<(PropModel Model, PropGpuMesh Mesh, ShippedModelVariant1800 Variant)> drawn = [];
		Dictionary<string, int> refused = new(StringComparer.Ordinal);
		string? firstRefused = null;
		foreach ((PropModel model, PropGpuMesh mesh) in parts)
		{
			IReadOnlyDictionary<string, string> fields = model.ModelPbrMaterial!.ModelWaterFields!;
			string? reason = null;
			if (model.Mesh.RawVertices == null || !fields.TryGetValue("VertexFormat", out string? format))
			{
				reason = "no shipped vertex block or <VertexFormat>";
			}
			else
			{
				// The material's own switches, NUM_BONES_PER_VERTEX and the engine's per-object set (0x141cb02a0, the rule the
				// model_water path documents) - the selector is the model family's, not water-specific.
				// WATER_CUTOUT_ENABLED is a pre-pass state define (model_footer.fxh:473-482), not a colour-shader
				// define: the colour variant must be selected without it, then the colour PSO writes the same
				// stencil bit. Including it made every water-cutout material miss its colour variant (NF-MODEL-PBR).
				HashSet<string> locals = ShippedModelLocals(source, Dx12Viewer.EngineShaderPath(0x1451eae08, "ModelPbrEffectPath"), family, fields);
				bool waterCutout = fields.GetValueOrDefault("WATER_CUTOUT_ENABLED") == "1";
				locals.Remove("WATER_CUTOUT_ENABLED");
				string? path = family.Find(locals);
				if (path == null)
				{
					reason = $"no shipped variant for [{string.Join(' ', locals.Order(StringComparer.Ordinal))}]";
				}
				else if (TerrainAdaptionDeficit(family, model.TerrainAdaption) is { } deficit)
				{
					reason = "the compiled model_pbr family carries no {deficit} variant, so the material's terrain adaption cannot run; the part stays on Prop.hlsl";
				}
				else
				{
					try
					{
						ShippedModelVariant1800? variant = ModelPbrVariant(source, path, format, waterCutout);
						if (variant == null)
						{
							reason = $"the compiled pass declares no {ModelPbrStateBlock} state block";
						}
						else if (ShippedPipelines.InputLayout(format).Sum(element => element.Format == Format.R16G16B16A16_Float ? 8 : element.Format == Format.R16G16_Float || element.Format == Format.R8G8B8A8_UNorm ? 4 : 0) != model.Mesh.RawStride)
						{
							reason = $"<VertexFormat> {format} does not sum to the mesh's stride {model.Mesh.RawStride}";
						}
						else
						{
							drawn.Add((model, mesh, variant));
							RecordShaderChoice(mesh, new ShaderChoice("model_pbr", "model_pbr.fx", path, variant.Technique.Name, locals.Order(StringComparer.Ordinal).ToList(), waterCutout ? "water cut-out: the colour pass writes WATER_CUTOUT_STENCIL_REF before the ocean draw" : null));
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
			Log.NotFound("NF-MODEL-PBR", "modelpbr.variant:" + reason, $"model_pbr: {count} ShaderID 8 MODEL part(s) keep the opaque generic prop shading - {reason}; first: {firstRefused}");
		}
		if (drawn.Count == 0)
		{
			return;
		}

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		_modelPbrPixelSlots = drawn.Max(item => ShippedModelTableSlots(item.Variant, ShippedModelTableKind.Pixel));
		_modelPbrPixelOrder.Clear();
		_modelPbrPixelOrder.AddRange(_modelPbrVariants.Values);
		_modelPbrPixelBase = ShippedGlobalSlots * FrameCount;
		int materialBase = _modelPbrPixelBase + (_modelPbrPixelSlots * FrameCount * _modelPbrPixelOrder.Count);
		int materialSlots = drawn.Sum(item => ShippedModelTableSlots(item.Variant, ShippedModelTableKind.Material));
		// + the shadow pass' copy of the global tables at the heap's end (PropShadowGlobalBase).
		_modelPbrHeap = CreateShaderVisibleSrvHeap(materialBase + materialSlots + ShadowGlobalTableSlots);
		CpuDescriptorHandle start = _modelPbrHeap.GetCPUDescriptorHandleForHeapStart();
		_modelPbrMaterials = CreateUploadBuffer((ulong)(drawn.Count * 2 * ShippedModelBlockBytes));
		Span<byte> materialData = _modelPbrMaterials.Map<byte>(0, drawn.Count * 2 * ShippedModelBlockBytes);
		materialData.Clear();
		int cursor = materialBase;
		HashSet<string> unwritten = new(StringComparer.Ordinal);
		for (int m = 0; m < drawn.Count; m++)
		{
			(PropModel model, PropGpuMesh mesh, ShippedModelVariant1800 variant) = drawn[m];
			IReadOnlyDictionary<string, string> fields = model.ModelPbrMaterial!.ModelWaterFields!;
			ulong blockAddress = _modelPbrMaterials.GPUVirtualAddress + (ulong)(m * 2 * ShippedModelBlockBytes);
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
								WriteModelWaterBlock(materialData.Slice(((m * 2) + nextBlock) * ShippedModelBlockBytes, ShippedModelBlockBytes), layout, fields, unwritten, MaterialSchemaFor(source, Dx12Viewer.EngineShaderPath(0x1451eae08, "ModelPbrEffectPath")));
								_device.CreateConstantBufferView(new ConstantBufferViewDescription(blockAddress + (ulong)(nextBlock * ShippedModelBlockBytes), ShippedModelBlockBytes), handle);
								nextBlock++;
							}
							else
							{
								if (name != null)
								{
									ReportModelPbrUnbound(name, "the material table names a constant block the viewer does not write");
								}
								_device.CreateConstantBufferView(new ConstantBufferViewDescription(blockAddress, ShippedModelBlockBytes), handle);
							}
							continue;
						}
						ID3D12Resource? resource = name switch
						{
							null => null,
							"cModelDiffTex" when model.DiffusePath != null && textures.TryGetValue(model.DiffusePath, out ID3D12Resource? diffuse) => diffuse,
							"cModelNormalTex" when model.NormalPath != null && normals.TryGetValue(model.NormalPath, out ID3D12Resource? normal) => normal,
							_ when fields.TryGetValue(name, out string? declared) => ModelPbrTexture(source, declared),
							_ => null,
						};
						if (resource == null && name != null)
						{
							ReportModelPbrUnbound(name, fields.ContainsKey(name) ? "the material's texture did not resolve to a shipped .dds (<stem>_0.dds rule)" : "the material carries no field of this name");
						}
						ShippedSrv(handle, resource);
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
			mesh.ModelPbr = new ShippedModelMesh1800 { Variant = variant, MaterialTables = tables, VertexBuffers = buffers, Stride = (uint)model.Mesh.RawStride };
			_modelPbrBones[mesh] = BoneMatrixCount(model);
			// A skinned part may carry <Animations> in the config that authored it. The first clip that
			// passes the bind check is played (ShippedModelAnimation); the rest keep the rest pose and say
			// why.
			if (_modelPbrBones[mesh] > 1 && ViewerSwitches.ModelAnim)
			{
				string animationReason = "";
				if (ShippedModelAnimation.Resolve(source, model, out animationReason) is { } animation)
				{
					_modelPbrAnimation[mesh] = animation;
					Console.WriteLine($"shipped  model_pbr: {model.DeclaredPath} plays {animation.ClipPath} ({animation.Skeleton.Joints.Count} joint(s), {animation.Duration:0.###} s, wrapped by the clip's own duration)");
				}
				else if (animationReason.Length > 0 && animationReason != "the MODEL carries no <Animations>")
				{
					Log.Omission("RO-MODEL-PBR-REST-POSE", "modelpbr.restpose:" + Path.GetFileName(model.DeclaredPath), $"model_pbr: {model.DeclaredPath} stays in its rest pose: {animationReason}");
				}
			}
		}
		_modelPbrMaterials.Unmap(0, null);
		foreach (string name in unwritten)
		{
			Log.NotFound("NF-MODEL-PBR", "modelpbr.constant:" + name, $"model_pbr: material constant {name} is declared by the compiled variant but at least one ShaderID 8 material of this scene does not carry the field; neither that material nor the compiled variant's RDEF default table carries a value, so it stays 0", "Warning");
		}

		HashSet<int> pbrModels = [.. _propMeshByModel.Where(pair => pair.Value.ModelPbr != null).Select(pair => pair.Key)];
		_modelPbrCapacity = Math.Max(1, props.Instances.Count(instance => pbrModels.Contains(instance.FileIndex)));
		_modelPbrMatrixCapacity = Math.Max(1, props.Instances.Where(instance => pbrModels.Contains(instance.FileIndex)).Sum(instance => _modelPbrBones[_propMeshByModel[instance.FileIndex]]));
		// Two regions per frame: the main view's instances and the shadow pass' instances.
		_modelPbrInstances = CreateUploadBuffer((ulong)(((_modelPbrMatrixCapacity * ShippedModelMatrixBytes) + (_modelPbrCapacity * ShippedModelInstanceBytes)) * FrameCount * 2));
		int skinnedParts = _modelPbrBones.Count(pair => pair.Value > 1);
		if (skinnedParts > 0)
		{
			Log.Omission("RO-MODEL-PBR-REST-POSE", "modelpbr.restpose",
				$"model_pbr: {skinnedParts} skinned ShaderID 8 part(s) draw their own NUM_BONES_PER_VERTEX variant; {_modelPbrAnimation.Count} of them play a shipped clip and {skinnedParts - _modelPbrAnimation.Count} stay in the rest pose (reason per part above; the pairing must reproduce the bind at the clip's first frame within 2 degrees, the check ANNO1800-04 §7.4b records); {_modelPbrMatrixCapacity} matrices for {_modelPbrCapacity} instance(s)");
		}
		EnsureShippedFrameResources(drawn[0].Variant.Buffers);

		Log.Info("modelpbr.drawn", $"shipped  model_pbr: {drawn.Count} of {parts.Count} ShaderID 8 MODEL part(s) are drawn with the compiled model_pbr variant (technique ModelDefault, state block {ModelPbrStateBlock}) through {_modelPbrVariants.Count} variant(s) ({_modelPbrVariants.Values.Select(v => v.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()} distinct .fxo file(s)), {_modelPbrCapacity} instance(s); {parts.Count - drawn.Count} keep the opaque generic prop shading");
		Log.Omission("RO-MODEL-PBR", "modelpbr.order", "model_pbr: drawn in the opaque pass right after the props (engine order Models before Props, ANNO1800-16-RENDERER-CORE.md rows 28-34, is not reproduced: the viewer's props pass runs first); the alpha slot sbModelAlpha (model_pbr.fx:219) and its selection condition are not run");
		Log.Omission("RO-MODEL-PBR", "modelpbr.techniques", "model_pbr: only technique ModelDefault runs; Reflection, ScreenSpaceReflect and SSRDepth are not run, and the shadow/normal passes still draw these meshes with the generic path");
		Log.Omission("RO-MODEL-PBR", "modelpbr.instance", "model_pbr: cModelInstanceDataBuffer is packed as the model_water path packs it (colour ARGB4444, packed object Y + EffectsEnabled + NoTerrainAdapt, no sequence time); the engine's CModelConfig::m_ModelConstant producer is not traced");
	}

	private ShippedModelVariant1800? ModelPbrVariant(ArchiveGameDataSource source, string path, string vertexFormat, bool waterCutout = false)
	{
		string key = path + "|" + vertexFormat + (waterCutout ? "|watercutout" : "");
		if (_modelPbrVariants.TryGetValue(key, out ShippedModelVariant1800? existing))
		{
			return existing;
		}
		(byte[] bytes, FxoDocument document, FxoEffectFile effect) = LoadShippedEffect1800(source, path);
		FxoTechnique technique = document.Techniques.First(item => item.Name == "ModelDefault");
		FxoPass pass = technique.Passes[0];
		int slot = -1;
		for (int i = 0; i < pass.StateBlocks.Count; i++)
		{
			if (string.Equals(pass.StateBlocks[i], ModelPbrStateBlock, StringComparison.Ordinal))
			{
				slot = i;
				break;
			}
		}
		if (slot < 0)
		{
			Console.WriteLine($"NOT FOUND  model_pbr: {Path.GetFileName(path)} Default pass declares [{string.Join(' ', pass.StateBlocks)}], no {ModelPbrStateBlock}");
			return null;
		}
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		GraphicsPipelineStateDescription description = ShippedPipelines.Pipeline(document, effect, pass, slot, root, ShippedPipelines.InputLayout(vertexFormat), [Format.R16G16B16A16_Float], FrameDepthFormat, _msaaSamples);
		if (waterCutout)
		{
			// model_footer.fxh:473-482: StencilEnable, fail/zfail KEEP, pass REPLACE, func ALWAYS,
			// read/write mask WATER_CUTOUT_STENCIL_REF. The engine writes it in sbModelNormalsDepth;
			// the viewer writes the same bit in the colour pass, which runs before the ocean.
			uint cutoutRef = (uint)WaterStencil.For(_renderPath.Game).OceanCutoutRef;
			DepthStencilDescription cutout = description.DepthStencilState;
			DepthStencilOperationDescription face = new()
			{
				StencilFailOp = StencilOperation.Keep,
				StencilDepthFailOp = StencilOperation.Keep,
				StencilPassOp = StencilOperation.Replace,
				StencilFunc = ComparisonFunction.Always,
			};
			cutout.StencilEnable = true;
			cutout.StencilReadMask = (byte)cutoutRef;
			cutout.StencilWriteMask = (byte)cutoutRef;
			cutout.FrontFace = face;
			cutout.BackFace = face;
			description.DepthStencilState = cutout;
		}
		Console.WriteLine($"shipped  model_pbr: {pass.StateBlocks[slot]} -> depth {description.DepthStencilState.DepthEnable}/{description.DepthStencilState.DepthFunc}/{description.DepthStencilState.DepthWriteMask}, cull {description.RasterizerState.CullMode}, blend {description.BlendState.RenderTarget[0].BlendEnable} {description.BlendState.RenderTarget[0].SourceBlend}/{description.BlendState.RenderTarget[0].DestinationBlend}");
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
		ShippedModelVariant1800 variant = new() { Path = path, Root = root, Pipeline = pipeline, Technique = technique, Names = names, Buffers = buffers, StencilRef = waterCutout ? (uint)WaterStencil.For(_renderPath.Game).OceanCutoutRef : state.StencilRef ?? 0 };
		if (waterCutout)
		{
			Console.WriteLine($"shipped  model_pbr: {Path.GetFileName(path)} is a water cut-out variant; the colour PSO writes WATER_CUTOUT_STENCIL_REF {(uint)WaterStencil.For(_renderPath.Game).OceanCutoutRef} before the ocean draw (model_footer.fxh:473-482)");
		}
		_modelPbrVariants[key] = variant;
		// sbModel is ZFunc EQUAL with no depth write (the colour pass behind a depth pre-pass), so the model's own depth comes from
		// technique ModelNormalsDepth (model_footer.fxh:502-513, state block sbModelNormalsDepth). Its normals output has no
		// viewer consumer: colour writes are masked, as for the prop pre-passes.
		if (description.DepthStencilState.DepthFunc == ComparisonFunction.Equal)
		{
			FxoTechnique? preTechnique = document.Techniques.FirstOrDefault(item => item.Name == "ModelNormalsDepth");
			if (preTechnique == null || preTechnique.Passes.Count == 0 || preTechnique.Passes[0].StateBlocks.Count == 0)
			{
				Log.NotFound("NF-MODEL-PBR", "modelpbr.prepass", $"model_pbr: {Path.GetFileName(path)} colour state {pass.StateBlocks[slot]} is ZFunc EQUAL but the variant carries no ModelNormalsDepth technique; its parts would draw nothing and are refused");
				_modelPbrVariants.Remove(key);
				return null;
			}
			FxoPass prePass = preTechnique.Passes[0];
			ID3D12RootSignature preRoot = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, preTechnique));
			GraphicsPipelineStateDescription preDescription = ShippedPipelines.Pipeline(document, effect, prePass, 0, preRoot, ShippedPipelines.InputLayout(vertexFormat), [Format.R16G16B16A16_Float], FrameDepthFormat, _msaaSamples);
			ShippedPipelines.PipelineState preState = ShippedPipelines.ApplyStates(document.RenderStates[prePass.StateBlocks[0]]);
			BlendDescription blend = preDescription.BlendState;
			blend.RenderTarget[0].RenderTargetWriteMask = ColorWriteEnable.None;
			preDescription.BlendState = blend;
			Dictionary<(char, string, uint, uint), string> preNames = [];
			foreach ((char stage, string entry) in new[] { ('v', prePass.VertexShader), ('p', prePass.PixelShader) })
			{
				if (string.IsNullOrEmpty(entry) || effect.Find(entry)?.Dxbc is not { } dxbc)
				{
					continue;
				}
				foreach (DxbcShader.Binding binding in DxbcShader.ReadBindings(dxbc).Bindings)
				{
					for (int i = 0; i < Math.Max(1, binding.BindCount); i++)
					{
						preNames[(stage, KindClass(binding.Kind), (uint)binding.Space, (uint)(binding.BindPoint + i))] = binding.Name;
					}
				}
			}
			_modelPbrPrePasses[variant] = new ShippedModelVariant1800 { Path = path, Root = preRoot, Pipeline = _device.CreateGraphicsPipelineState(preDescription), Technique = preTechnique, Names = preNames, Buffers = buffers, StencilRef = preState.StencilRef ?? 0 };
			if (_modelPbrPrePasses.Count == 1)
			{
				Console.WriteLine($"shipped  model_pbr: depth pre-pass ModelNormalsDepth ({prePass.StateBlocks[0]}: depth {preDescription.DepthStencilState.DepthFunc}/{preDescription.DepthStencilState.DepthWriteMask}, colour masked) then ModelDefault {pass.StateBlocks[slot]}");
				Log.Omission("RO-MODEL-PBR", "modelpbr.prepass.normals", "model_pbr: the ModelNormalsDepth pre-pass runs with its colour writes masked - its normals output feeds the engine's normals/SSAO consumers, which the viewer does not run; only its depth is kept");
			}
		}
		// The model shadow caster (sub_141c389b0 "Model Shadow"): technique ModelObj2Shadow (model_footer.fxh:488) for the
		// shadow map - no colour target, the map's depth format, one sample.
		if (document.Techniques.FirstOrDefault(item => item.Name == "ModelObj2Shadow") is { Passes.Count: > 0 } shadowTechnique
			&& !string.IsNullOrEmpty(shadowTechnique.Passes[0].VertexShader) && shadowTechnique.Passes[0].StateBlocks.Count > 0)
		{
			FxoPass shadowPass = shadowTechnique.Passes[0];
			ID3D12RootSignature shadowRoot = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, shadowTechnique));
			GraphicsPipelineStateDescription shadowDescription = ShippedPipelines.Pipeline(document, effect, shadowPass, 0, shadowRoot, ShippedPipelines.InputLayout(vertexFormat), [], ShadowPass.MapFormat, 1);
			Dictionary<(char, string, uint, uint), string> shadowNames = [];
			foreach ((char stage, string entry) in new[] { ('v', shadowPass.VertexShader), ('p', shadowPass.PixelShader) })
			{
				if (string.IsNullOrEmpty(entry) || effect.Find(entry)?.Dxbc is not { } dxbc)
				{
					continue;
				}
				foreach (DxbcShader.Binding binding in DxbcShader.ReadBindings(dxbc).Bindings)
				{
					for (int i = 0; i < Math.Max(1, binding.BindCount); i++)
					{
						shadowNames[(stage, KindClass(binding.Kind), (uint)binding.Space, (uint)(binding.BindPoint + i))] = binding.Name;
					}
					if (binding.Name == "cbShadowPartition" && binding.Space == 0)
					{
						_shadowPartitionRegister = binding.BindPoint;
					}
				}
			}
			ShippedPipelines.PipelineState shadowState = ShippedPipelines.ApplyStates(document.RenderStates[shadowPass.StateBlocks[0]]);
			_modelPbrShadows[variant] = new ShippedModelVariant1800 { Path = path, Root = shadowRoot, Pipeline = _device.CreateGraphicsPipelineState(shadowDescription), Technique = shadowTechnique, Names = shadowNames, Buffers = buffers, StencilRef = shadowState.StencilRef ?? 0 };
		}
		Console.WriteLine($"shipped  model_pbr: variant {Path.GetFileName(path)} [{string.Join(' ', document.LocalDefines)}], layout {vertexFormat}, state block {pass.StateBlocks[slot]}");
		return variant;
	}

	/// <summary>A material texture by the engine's <c>.psd</c> -&gt; <c>&lt;stem&gt;_0.dds</c> rule, loaded once.</summary>
	private ID3D12Resource? ModelPbrTexture(ArchiveGameDataSource source, string declared) =>
		ShippedTexture(_modelPbrTextureByPath, _modelPbrTextures, "model_pbr", source, declared);

	private void ReportModelPbrUnbound(string name, string reason) =>
		ReportShippedUnbound(_modelPbrUnbound, "RO-MODEL-PBR", "modelpbr.unbound.", "model_pbr", name, reason);

	/// <summary>Queues one instance; false when this mesh level has no shipped vertex block (the generic path draws it).</summary>
	private bool QueueShippedModelPbr(PropGpuMesh mesh, IslandPropInstance instance, int level)
	{
		if (mesh.ModelPbr == null || level >= mesh.ModelPbr.VertexBuffers.Length || mesh.ModelPbr.VertexBuffers[level] == null)
		{
			return false;
		}
		QueueShippedModelInstance(_modelPbrBatches, mesh, level, instance);
		return true;
	}

	/// <summary>The per-frame inputs (space 0 table) of the model_pbr pass, by RDEF name.</summary>
	private void WriteModelPbrPixelDescriptor(CpuDescriptorHandle handle, string? name) =>
		WriteShippedModelPixelDescriptor(handle, name, ReportModelPbrUnbound);

	private void DrawShippedModelPbr(float aspect, Matrix4x4 viewProjection, CpuDescriptorHandle rtv, CpuDescriptorHandle dsv)
	{
		if (_modelPbrBatches.Count == 0 || _modelPbrHeap == null || _modelPbrInstances == null)
		{
			_modelPbrBatches.Clear();
			return;
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		if (!_modelPbrGlobalsWritten)
		{
			_modelPbrGlobalsWritten = true;
			WriteShippedGlobalTables(_modelPbrHeap.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: true);
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle cpu = _modelPbrHeap.GetCPUDescriptorHandleForHeapStart();
		GpuDescriptorHandle gpu = _modelPbrHeap.GetGPUDescriptorHandleForHeapStart();
		int frame = _frameIndex;
		// The shadow pass writes its own instance region (frames FrameCount..2*FrameCount-1).
		int region = frame + (_propShadowPass ? FrameCount : 0);

		int matrixRegion = _modelPbrMatrixCapacity * ShippedModelMatrixBytes, instanceRegion = _modelPbrCapacity * ShippedModelInstanceBytes;
		uint matrixCursor = 0;
		int frameBytes = matrixRegion + instanceRegion;
		Span<byte> data = _modelPbrInstances.Map<byte>(0, frameBytes * FrameCount * 2).Slice(region * frameBytes, frameBytes);
		List<(ShippedModelDraw Key, uint First, uint Count)> draws = [];
		uint index = 0;
		foreach ((ShippedModelDraw key, List<(Matrix4x4 World, IslandPropInstance Instance)> list) in _modelPbrBatches)
		{
			uint first = index;
			foreach ((Matrix4x4 w, IslandPropInstance instance) in list)
			{
				int bones = _modelPbrBones.GetValueOrDefault(key.Mesh, 1);
				if (index >= _modelPbrCapacity || matrixCursor + bones > _modelPbrMatrixCapacity)
				{
					break;
				}
				// float4x3 in column-major storage (constants_model.fxh:66-67); one copy per bone. A part with
				// a playable clip writes palette[bone] * world (the model-space skin transform then the
				// instance), the rest keep the instance's world matrix for every bone.
				Matrix4x4[]? palettes = _modelPbrAnimation.TryGetValue(key.Mesh, out ShippedModelAnimation? animation)
					? animation.Palettes((float)SceneSeconds)
					: null;
				for (int bone = 0; bone < bones; bone++)
				{
					Matrix4x4 m = palettes != null && bone < palettes.Length ? Matrix4x4.Multiply(palettes[bone], w) : w;
					Span<float> matrix = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(data.Slice((int)(matrixCursor + bone) * ShippedModelMatrixBytes, ShippedModelMatrixBytes));
					matrix[0] = m.M11; matrix[1] = m.M21; matrix[2] = m.M31; matrix[3] = m.M41;
					matrix[4] = m.M12; matrix[5] = m.M22; matrix[6] = m.M32; matrix[7] = m.M42;
					matrix[8] = m.M13; matrix[9] = m.M23; matrix[10] = m.M33; matrix[11] = m.M43;
				}
				Span<uint> constant = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(data.Slice(matrixRegion + ((int)index * ShippedModelInstanceBytes), ShippedModelInstanceBytes));
				uint Nibble(float value) => (uint)Math.Clamp((int)MathF.Round(value * 15f), 0, 15);
				// model_base.fxh:98-111 GetObjectColor: a(15..12) r(11..8) g(7..4) b(3..0).
				constant[0] = (Nibble(instance.Color.W) << 12) | (Nibble(instance.Color.X) << 8) | (Nibble(instance.Color.Y) << 4) | Nibble(instance.Color.Z);
				// model_base.fxh:207-213 (6.9 fixed point from -4), :197-202 EffectsEnabled bit 16, :179-184 NoTerrainAdapt bit 7.
				uint packedY = (uint)Math.Clamp((int)((instance.Position.Y + 4f) * 512f), 0, 0x7fff);
				constant[1] = (packedY << 17) | (1u << 16) | (instance.AdaptTerrainHeight ? 0u : 1u << 7);
				constant[2] = 0;
				// GetWorldMtxIndex = modelConstant.w (model_base.fxh:235-239): the first of this instance's matrices.
				constant[3] = matrixCursor;
				matrixCursor += (uint)bones;
				index++;
			}
			if (index > first)
			{
				draws.Add((key, first, index - first));
			}
		}
		_modelPbrInstances.Unmap(0, null);
		_modelPbrBatches.Clear();

		_commandList.SetDescriptorHeaps(_modelPbrHeap);
		if (!_propShadowPass)
		{
			_commandList.OMSetRenderTargets(rtv, dsv);
			_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
			_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _width, _height));
		}
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		ulong matrices = _modelPbrInstances.GPUVirtualAddress + (ulong)(region * frameBytes);
		GpuDescriptorHandle? globals = _propShadowPass ? Offset(gpu, increment, PropShadowGlobalBase(_modelPbrHeap, terrain: true)) : null;
		ulong constants = matrices + (ulong)matrixRegion;
		ulong context = _shippedFrameConstants!.GPUVirtualAddress + (ulong)((frame * _shippedFrameBytes) + 2816);
		Dictionary<ShippedModelVariant1800, int> pixelTables = [];
		foreach (ShippedModelVariant1800 variant in draws.Select(draw => draw.Key.Mesh.ModelPbr!.Variant).Distinct())
		{
			int tableFirst = _modelPbrPixelBase + (((_modelPbrPixelOrder.IndexOf(variant) * FrameCount) + frame) * _modelPbrPixelSlots);
			pixelTables[variant] = tableFirst;
			foreach (FxoRootParameter parameter in variant.Technique.Parameters.Where(parameter => ModelWaterKind(parameter) == ShippedModelTableKind.Pixel))
			{
				int slot = tableFirst;
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint i = 0; i < range.Count; i++)
					{
						WriteModelPbrPixelDescriptor(Handle(cpu, increment, slot++), RangeClass(range.Type) == "srv" ? NameFor(variant.Names, parameter.Visibility, "srv", range.Space, range.BaseRegister + i) : null);
					}
				}
			}
		}
		ShippedModelVariant1800? bound = null;
		int parts = 0;
		// Phase 0: ModelNormalsDepth writes the depth; phase 1: ModelDefault sbModel (ZFunc EQUAL) shades it.
		// Shadow mode: one phase with ModelObj2Shadow.
		for (int phase = _propShadowPass ? 2 : 0; phase < (_propShadowPass ? 3 : 2); phase++)
		foreach ((ShippedModelDraw key, uint first, uint count) in draws)
		{
			ShippedModelMesh1800 pbr = key.Mesh.ModelPbr!;
			ShippedModelVariant1800 variant = pbr.Variant;
			if (phase == 2)
			{
				if (!_modelPbrShadows.TryGetValue(variant, out ShippedModelVariant1800? shadow))
				{
					continue;
				}
				variant = shadow;
			}
			else if (phase == 0)
			{
				if (!_modelPbrPrePasses.TryGetValue(variant, out ShippedModelVariant1800? pre))
				{
					continue;
				}
				variant = pre;
			}
			if (!ReferenceEquals(bound, variant))
			{
				bound = variant;
				_commandList.SetGraphicsRootSignature(variant.Root);
				_commandList.SetPipelineState(variant.Pipeline);
				_commandList.OMSetStencilRef(variant.StencilRef);
			}
			BindModelWaterRoot(variant, pbr, first, gpu, increment, frame, pixelTables.GetValueOrDefault(pbr.Variant), matrices, constants, context, globals);
			ID3D12Resource vertices = pbr.VertexBuffers[key.Level]!;
			_commandList.IASetVertexBuffers(0, new VertexBufferView(vertices.GPUVirtualAddress, (uint)vertices.Description.Width, pbr.Stride));
			PropLevelBuffers? level = key.Level == 0 ? null : key.Mesh.Levels?[key.Level];
			ID3D12Resource indexBuffer = level?.IndexBuffer ?? key.Mesh.IndexBuffer;
			uint indexCount = level?.IndexCount ?? key.Mesh.IndexCount;
			_commandList.IASetIndexBuffer(indexBuffer.GPUVirtualAddress, indexCount * 4, Format.R32_UInt);
			FrameStats.CountIndexedDraw(indexCount, count);
			_commandList.DrawIndexedInstanced(indexCount, count, 0, 0, 0);
			parts++;
		}
		if (!_propShadowPass)
		{
			RestoreViewerRoot();
		}
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (!_propShadowPass && now - _modelPbrLogTime >= 2)
		{
			_modelPbrLogTime = now;
			Console.WriteLine($"shipped  model_pbr: {parts} draw(s), {index} instance(s) with technique ModelDefault");
		}
	}

	private void DisposeShippedModelPbr()
	{
		DisposeShippedVariants(_modelPbrVariants);
		DisposeShippedVariants(_modelPbrPrePasses);
		DisposeShippedVariants(_modelPbrShadows);
		_modelPbrBones.Clear();
		DisposeShippedTextures(_modelPbrTextures);
		_modelPbrHeap?.Dispose();
		_modelPbrMaterials?.Dispose();
		_modelPbrInstances?.Dispose();
	}
}
