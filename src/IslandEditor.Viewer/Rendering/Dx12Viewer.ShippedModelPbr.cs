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
	private readonly Dictionary<string, ShippedModelWaterVariant> _modelPbrVariants = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<ModelWaterDraw, List<(Matrix4x4 World, IslandPropInstance Instance)>> _modelPbrBatches = [];
	private readonly HashSet<string> _modelPbrUnbound = new(StringComparer.Ordinal);
	private readonly List<ShippedModelWaterVariant> _modelPbrPixelOrder = [];
	private int _modelPbrCapacity;
	private int _modelPbrPixelBase;
	private int _modelPbrPixelSlots;
	private bool _modelPbrGlobalsWritten;
	private double _modelPbrLogTime = -10;
	private readonly Dictionary<ShippedModelWaterVariant, ShippedModelWaterVariant> _modelPbrPrePasses = [];
	private readonly Dictionary<PropGpuMesh, int> _modelPbrBones = [];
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
		if (Environment.GetEnvironmentVariable("ISLAND_SHIPPED_MODELPBR") == "0")
		{
			Log.Omission("RO-MODEL-PBR", "modelpbr.off", $"model_pbr: {parts.Count} ShaderID 8 MODEL part(s) keep Prop.hlsl: ISLAND_SHIPPED_MODELPBR=0 disables the compiled model_pbr pass (diagnostic)");
			return;
		}
		if ((ShippedArchive ?? _shippedSource) is not { } source || !_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths) || !source.TryFind("data/shaders/fx/model_pbr.fx", out _))
		{
			Log.NotFound("NF-MODEL-PBR", "modelpbr.source", $"model_pbr: {parts.Count} ShaderID 8 MODEL part(s), but this session has no shipped data/shaders/fx/model_pbr.fx source to identify the compiled variant; they keep the opaque generic prop shading");
			return;
		}
		using IDisposable timer = Log.Time("init.modelpbr");
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read("data/shaders/fx/model_pbr.fx")));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		Console.WriteLine($"shipped  model_pbr: {family.Variants} local define set(s) for this device, vocabulary {string.Join(' ', family.Vocabulary.Order(StringComparer.Ordinal))}");

		List<(PropModel Model, PropGpuMesh Mesh, ShippedModelWaterVariant Variant)> drawn = [];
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
				HashSet<string> locals = ModelWaterLocals(family, fields);
				string? path = family.Find(locals);
				if (path == null)
				{
					reason = $"no shipped variant for [{string.Join(' ', locals.Order(StringComparer.Ordinal))}]";
				}
				else
				{
					try
					{
						ShippedModelWaterVariant? variant = ModelPbrVariant(source, path, format);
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
							RecordShaderChoice(mesh, new ShaderChoice("model_pbr", "model_pbr.fx", path, variant.Technique.Name, locals.Order(StringComparer.Ordinal).ToList(), null));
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
		_modelPbrPixelSlots = drawn.Max(item => ModelWaterTableSlots(item.Variant, ModelWaterTableKind.Pixel));
		_modelPbrPixelOrder.Clear();
		_modelPbrPixelOrder.AddRange(_modelPbrVariants.Values);
		_modelPbrPixelBase = ShippedGlobalSlots * FrameCount;
		int materialBase = _modelPbrPixelBase + (_modelPbrPixelSlots * FrameCount * _modelPbrPixelOrder.Count);
		int materialSlots = drawn.Sum(item => ModelWaterTableSlots(item.Variant, ModelWaterTableKind.Material));
		_modelPbrHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)Math.Max(1, materialBase + materialSlots), DescriptorHeapFlags.ShaderVisible, 0));
		CpuDescriptorHandle start = _modelPbrHeap.GetCPUDescriptorHandleForHeapStart();
		_modelPbrMaterials = CreateUploadBuffer((ulong)(drawn.Count * 2 * ModelWaterBlockBytes));
		Span<byte> materialData = _modelPbrMaterials.Map<byte>(0, drawn.Count * 2 * ModelWaterBlockBytes);
		materialData.Clear();
		int cursor = materialBase;
		HashSet<string> unwritten = new(StringComparer.Ordinal);
		for (int m = 0; m < drawn.Count; m++)
		{
			(PropModel model, PropGpuMesh mesh, ShippedModelWaterVariant variant) = drawn[m];
			IReadOnlyDictionary<string, string> fields = model.ModelPbrMaterial!.ModelWaterFields!;
			ulong blockAddress = _modelPbrMaterials.GPUVirtualAddress + (ulong)(m * 2 * ModelWaterBlockBytes);
			int nextBlock = 0;
			Dictionary<int, int> tables = [];
			for (int p = 0; p < variant.Technique.Parameters.Count; p++)
			{
				FxoRootParameter parameter = variant.Technique.Parameters[p];
				if (ModelWaterKind(parameter) != ModelWaterTableKind.Material)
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
								WriteModelWaterBlock(materialData.Slice(((m * 2) + nextBlock) * ModelWaterBlockBytes, ModelWaterBlockBytes), layout, fields, unwritten);
								_device.CreateConstantBufferView(new ConstantBufferViewDescription(blockAddress + (ulong)(nextBlock * ModelWaterBlockBytes), ModelWaterBlockBytes), handle);
								nextBlock++;
							}
							else
							{
								if (name != null)
								{
									ReportModelPbrUnbound(name, "the material table names a constant block the viewer does not write");
								}
								_device.CreateConstantBufferView(new ConstantBufferViewDescription(blockAddress, ModelWaterBlockBytes), handle);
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
			mesh.ModelPbr = new ShippedModelWaterMesh { Variant = variant, MaterialTables = tables, VertexBuffers = buffers, Stride = (uint)model.Mesh.RawStride };
			_modelPbrBones[mesh] = BoneMatrixCount(model);
		}
		_modelPbrMaterials.Unmap(0, null);
		foreach (string name in unwritten)
		{
			Log.NotFound("NF-MODEL-PBR", "modelpbr.constant:" + name, $"model_pbr: material constant {name} is declared by the compiled variant but at least one ShaderID 8 material of this scene does not carry the field; it stays 0 there (the .fx annotation default is the editor's, not applied)", "Warning");
		}

		HashSet<int> pbrModels = [.. _propMeshByModel.Where(pair => pair.Value.ModelPbr != null).Select(pair => pair.Key)];
		_modelPbrCapacity = Math.Max(1, props.Instances.Count(instance => pbrModels.Contains(instance.FileIndex)));
		_modelPbrMatrixCapacity = Math.Max(1, props.Instances.Where(instance => pbrModels.Contains(instance.FileIndex)).Sum(instance => _modelPbrBones[_propMeshByModel[instance.FileIndex]]));
		_modelPbrInstances = CreateUploadBuffer((ulong)(((_modelPbrMatrixCapacity * ModelWaterMatrixBytes) + (_modelPbrCapacity * ModelWaterInstanceBytes)) * FrameCount));
		int skinnedParts = _modelPbrBones.Count(pair => pair.Value > 1);
		if (skinnedParts > 0)
		{
			Log.Omission("RO-MODEL-PBR-REST-POSE", "modelpbr.restpose",
				$"model_pbr: {skinnedParts} skinned ShaderID 8 part(s) draw their own NUM_BONES_PER_VERTEX variant in the rest pose - no animation is decoded, so every bone matrix is the instance's world matrix (the bone matrix is the full model-to-world matrix and GetBoneMatrixIndices adds the vertex's BLENDINDICES*255 to the world-matrix index, model_base.fxh:235-259,311-392); {_modelPbrMatrixCapacity} matrices for {_modelPbrCapacity} instance(s)");
		}
		EnsureShippedFrameResources(drawn[0].Variant.Buffers);

		Log.Info("modelpbr.drawn", $"shipped  model_pbr: {drawn.Count} of {parts.Count} ShaderID 8 MODEL part(s) are drawn with the compiled model_pbr variant (technique ModelDefault, state block {ModelPbrStateBlock}) through {_modelPbrVariants.Count} variant(s) ({_modelPbrVariants.Values.Select(v => v.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()} distinct .fxo file(s)), {_modelPbrCapacity} instance(s); {parts.Count - drawn.Count} keep the opaque generic prop shading");
		Log.Omission("RO-MODEL-PBR", "modelpbr.order", "model_pbr: drawn in the opaque pass right after the props (engine order Models before Props, ANNO1800-16-RENDERER-CORE.md rows 28-34, is not reproduced: the viewer's props pass runs first); the alpha slot sbModelAlpha (model_pbr.fx:219) and its selection condition are not run");
		Log.Omission("RO-MODEL-PBR", "modelpbr.techniques", "model_pbr: only technique ModelDefault runs; Reflection, ScreenSpaceReflect and SSRDepth are not run, and the shadow/normal passes still draw these meshes with the generic path");
		Log.Omission("RO-MODEL-PBR", "modelpbr.instance", "model_pbr: cModelInstanceDataBuffer is packed as the model_water path packs it (colour ARGB4444, packed object Y + EffectsEnabled + NoTerrainAdapt, no sequence time); the engine's CModelConfig::m_ModelConstant producer is not traced");
	}

	private ShippedModelWaterVariant? ModelPbrVariant(ArchiveGameDataSource source, string path, string vertexFormat)
	{
		string key = path + "|" + vertexFormat;
		if (_modelPbrVariants.TryGetValue(key, out ShippedModelWaterVariant? existing))
		{
			return existing;
		}
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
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
		ShippedModelWaterVariant variant = new() { Path = path, Root = root, Pipeline = pipeline, Technique = technique, Names = names, Buffers = buffers, StencilRef = state.StencilRef ?? 0 };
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
			_modelPbrPrePasses[variant] = new ShippedModelWaterVariant { Path = path, Root = preRoot, Pipeline = _device.CreateGraphicsPipelineState(preDescription), Technique = preTechnique, Names = preNames, Buffers = buffers, StencilRef = 0 };
			if (_modelPbrPrePasses.Count == 1)
			{
				Console.WriteLine($"shipped  model_pbr: depth pre-pass ModelNormalsDepth ({prePass.StateBlocks[0]}: depth {preDescription.DepthStencilState.DepthFunc}/{preDescription.DepthStencilState.DepthWriteMask}, colour masked) then ModelDefault {pass.StateBlocks[slot]}");
				Log.Omission("RO-MODEL-PBR", "modelpbr.prepass.normals", "model_pbr: the ModelNormalsDepth pre-pass runs with its colour writes masked - its normals output feeds the engine's normals/SSAO consumers, which the viewer does not run; only its depth is kept");
			}
		}
		Console.WriteLine($"shipped  model_pbr: variant {Path.GetFileName(path)} [{string.Join(' ', document.LocalDefines)}], layout {vertexFormat}, state block {pass.StateBlocks[slot]}");
		return variant;
	}

	/// <summary>A material texture by the engine's <c>.psd</c> -&gt; <c>&lt;stem&gt;_0.dds</c> rule, loaded once.</summary>
	private ID3D12Resource? ModelPbrTexture(ArchiveGameDataSource source, string declared)
	{
		if (_modelPbrTextureByPath.TryGetValue(declared, out ID3D12Resource? cached))
		{
			return cached;
		}
		ID3D12Resource? texture = null;
		if (PropScene.ResolveTexture(source, declared) is { } resolved && source.TryFind(resolved, out _))
		{
			byte[] bytes = source.Read(resolved);
			if (RawDds.TryParse(bytes, out RawDds? raw) && raw != null)
			{
				using ID3D12DescriptorHeap scratch = _device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, 1, DescriptorHeapFlags.None));
				texture = UploadRawDdsTexture(raw, bytes, scratch.GetCPUDescriptorHandleForHeapStart());
				_modelPbrTextures.Add(texture);
				Console.WriteLine($"shipped  model_pbr: texture {declared} <- {resolved} {raw.Width}x{raw.Height} {raw.Format}");
			}
		}
		_modelPbrTextureByPath[declared] = texture;
		return texture;
	}

	private void ReportModelPbrUnbound(string name, string reason)
	{
		if (_modelPbrUnbound.Add(name))
		{
			Log.Omission("RO-MODEL-PBR", "modelpbr.unbound." + name, $"model_pbr: {name} is bound as a null view - {reason}");
		}
	}

	/// <summary>Queues one instance; false when this mesh level has no shipped vertex block (the generic path draws it).</summary>
	private bool QueueShippedModelPbr(PropGpuMesh mesh, IslandPropInstance instance, int level)
	{
		if (mesh.ModelPbr == null || level >= mesh.ModelPbr.VertexBuffers.Length || mesh.ModelPbr.VertexBuffers[level] == null)
		{
			return false;
		}
		ModelWaterDraw key = new(mesh, level);
		if (!_modelPbrBatches.TryGetValue(key, out List<(Matrix4x4, IslandPropInstance)>? list))
		{
			list = [];
			_modelPbrBatches[key] = list;
		}
		Matrix4x4 world = Matrix4x4.CreateScale(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)
			* Matrix4x4.CreateFromQuaternion(instance.Rotation)
			* Matrix4x4.CreateTranslation(instance.Position.X, instance.Position.Y, instance.Position.Z);
		list.Add((world, instance));
		return true;
	}

	/// <summary>The per-frame inputs (space 0 table) of the model_pbr pass, by RDEF name.</summary>
	private void WriteModelPbrPixelDescriptor(CpuDescriptorHandle handle, string? name)
	{
		switch (name)
		{
			case null:
				WriteNullTexture2DSrv(handle);
				return;
			case "cColorBufferCopy" when _water != null && _water.RecreateSrv(WaterPass.SceneColourSrvSlot, handle):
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
		ReportModelPbrUnbound(name, "no viewer resource is wired to this name");
		WriteNullTexture2DSrv(handle);
	}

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

		int matrixRegion = _modelPbrMatrixCapacity * ModelWaterMatrixBytes, instanceRegion = _modelPbrCapacity * ModelWaterInstanceBytes;
		uint matrixCursor = 0;
		int frameBytes = matrixRegion + instanceRegion;
		Span<byte> data = _modelPbrInstances.Map<byte>(0, frameBytes * FrameCount).Slice(frame * frameBytes, frameBytes);
		List<(ModelWaterDraw Key, uint First, uint Count)> draws = [];
		uint index = 0;
		foreach ((ModelWaterDraw key, List<(Matrix4x4 World, IslandPropInstance Instance)> list) in _modelPbrBatches)
		{
			uint first = index;
			foreach ((Matrix4x4 w, IslandPropInstance instance) in list)
			{
				int bones = _modelPbrBones.GetValueOrDefault(key.Mesh, 1);
				if (index >= _modelPbrCapacity || matrixCursor + bones > _modelPbrMatrixCapacity)
				{
					break;
				}
				// float4x3 in column-major storage (constants_model.fxh:66-67); one copy per bone in the rest pose.
				for (int bone = 0; bone < bones; bone++)
				{
					Span<float> matrix = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(data.Slice((int)(matrixCursor + bone) * ModelWaterMatrixBytes, ModelWaterMatrixBytes));
					matrix[0] = w.M11; matrix[1] = w.M21; matrix[2] = w.M31; matrix[3] = w.M41;
					matrix[4] = w.M12; matrix[5] = w.M22; matrix[6] = w.M32; matrix[7] = w.M42;
					matrix[8] = w.M13; matrix[9] = w.M23; matrix[10] = w.M33; matrix[11] = w.M43;
				}
				Span<uint> constant = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(data.Slice(matrixRegion + ((int)index * ModelWaterInstanceBytes), ModelWaterInstanceBytes));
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
		_commandList.OMSetRenderTargets(rtv, dsv);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _width, _height));
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		ulong matrices = _modelPbrInstances.GPUVirtualAddress + (ulong)(frame * frameBytes);
		ulong constants = matrices + (ulong)matrixRegion;
		ulong context = _shippedFrameConstants!.GPUVirtualAddress + (ulong)((frame * _shippedFrameBytes) + 2816);
		Dictionary<ShippedModelWaterVariant, int> pixelTables = [];
		foreach (ShippedModelWaterVariant variant in draws.Select(draw => draw.Key.Mesh.ModelPbr!.Variant).Distinct())
		{
			int tableFirst = _modelPbrPixelBase + (((_modelPbrPixelOrder.IndexOf(variant) * FrameCount) + frame) * _modelPbrPixelSlots);
			pixelTables[variant] = tableFirst;
			foreach (FxoRootParameter parameter in variant.Technique.Parameters.Where(parameter => ModelWaterKind(parameter) == ModelWaterTableKind.Pixel))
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
		ShippedModelWaterVariant? bound = null;
		int parts = 0;
		// Phase 0: ModelNormalsDepth writes the depth; phase 1: ModelDefault sbModel (ZFunc EQUAL) shades it.
		for (int phase = 0; phase < 2; phase++)
		foreach ((ModelWaterDraw key, uint first, uint count) in draws)
		{
			ShippedModelWaterMesh pbr = key.Mesh.ModelPbr!;
			ShippedModelWaterVariant variant = pbr.Variant;
			if (phase == 0)
			{
				if (!_modelPbrPrePasses.TryGetValue(variant, out ShippedModelWaterVariant? pre))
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
			BindModelWaterRoot(variant, pbr, first, gpu, increment, frame, pixelTables.GetValueOrDefault(pbr.Variant), matrices, constants, context);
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
		RestoreViewerRoot();
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _modelPbrLogTime >= 2.0)
		{
			_modelPbrLogTime = now;
			Console.WriteLine($"shipped  model_pbr: {parts} draw(s), {index} instance(s) with technique ModelDefault");
		}
	}

	private void DisposeShippedModelPbr()
	{
		foreach (ShippedModelWaterVariant variant in _modelPbrVariants.Values)
		{
			variant.Pipeline.Dispose();
			variant.Root.Dispose();
		}
		_modelPbrVariants.Clear();
		foreach (ShippedModelWaterVariant variant in _modelPbrPrePasses.Values)
		{
			variant.Pipeline.Dispose();
			variant.Root.Dispose();
		}
		_modelPbrPrePasses.Clear();
		_modelPbrBones.Clear();
		foreach (ID3D12Resource texture in _modelPbrTextures)
		{
			texture.Dispose();
		}
		_modelPbrTextures.Clear();
		_modelPbrHeap?.Dispose();
		_modelPbrMaterials?.Dispose();
		_modelPbrInstances?.Dispose();
	}
}
