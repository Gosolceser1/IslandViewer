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
/// Anno 1800 glass: every <c>.cfg</c> MODEL part whose MATERIAL is <c>ShaderID 2</c> (<c>model_glass.fx</c>, 98 MODEL materials,
/// <see cref="ObjectConfig.ModelGlassShaderId"/>) draws with the compiled <c>model_glass</c> variant, technique <c>Default</c>,
/// instead of the viewer's opaque generic prop shading.
///
/// <para>The same structure as <see cref="CreateShippedModelWater"/> (the model family shares <c>model_base.fxh</c> instance data
/// and the space 1/2/0 table split): the variant is the FxoFamily of <c>data/shaders/fx/model_glass.fx</c> chosen by the material's
/// own defines plus the engine's per-object set; root signature, input layout, samplers and the state block come from the variant's
/// FXO records; every constant and descriptor is written by the RDEF name the compiled stage declares. The state block is the pass's
/// <c>sbModelGlassAlpha</c> (premultiplied alpha, <c>model_glass.fx:231-252</c>, <c>ANNO1800-GAP-LEDGER.md</c>), selected by name.</para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The blended state block of the glass pass, by its shipped name (<c>model_glass.fx:231-252</c>).</summary>
	private const string ModelGlassStateBlock = "sbModelGlassAlpha";

	private ID3D12DescriptorHeap? _modelGlassHeap;
	private ID3D12Resource? _modelGlassMaterials;
	private ID3D12Resource? _modelGlassInstances;
	private readonly List<ID3D12Resource> _modelGlassTextures = [];
	private readonly Dictionary<string, ID3D12Resource?> _modelGlassTextureByPath = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, ShippedModelWaterVariant> _modelGlassVariants = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<ModelWaterDraw, List<(Matrix4x4 World, IslandPropInstance Instance)>> _modelGlassBatches = [];
	private readonly HashSet<string> _modelGlassUnbound = new(StringComparer.Ordinal);
	private readonly List<ShippedModelWaterVariant> _modelGlassPixelOrder = [];
	private int _modelGlassCapacity;
	private int _modelGlassPixelBase;
	private int _modelGlassPixelSlots;
	private bool _modelGlassGlobalsWritten;
	private double _modelGlassLogTime = -10;

	private void CreateShippedModelGlass(PropScene props, IReadOnlyDictionary<string, ID3D12Resource> textures, IReadOnlyDictionary<string, ID3D12Resource> normals)
	{
		List<(PropModel Model, PropGpuMesh Mesh)> parts = [];
		foreach ((int modelIndex, PropGpuMesh mesh) in _propMeshByModel)
		{
			if (props.Models[modelIndex].ModelGlassMaterial != null)
			{
				parts.Add((props.Models[modelIndex], mesh));
			}
		}
		if (parts.Count == 0)
		{
			Log.Info("modelglass.none", "shipped  model_glass: this scene places no ShaderID 2 MODEL part");
			return;
		}
		if ((ShippedArchive ?? _shippedSource) is not { } source || !_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths) || !source.TryFind("data/shaders/fx/model_glass.fx", out _))
		{
			Log.NotFound("NF-MODEL-GLASS", "modelglass.source", $"model_glass: {parts.Count} ShaderID 2 MODEL part(s), but this session has no shipped data/shaders/fx/model_glass.fx source to identify the compiled variant; they keep the opaque generic prop shading");
			return;
		}
		using IDisposable timer = Log.Time("init.modelglass");
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read("data/shaders/fx/model_glass.fx")));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		Console.WriteLine($"shipped  model_glass: {family.Variants} local define set(s) for this device, vocabulary {string.Join(' ', family.Vocabulary.Order(StringComparer.Ordinal))}");

		List<(PropModel Model, PropGpuMesh Mesh, ShippedModelWaterVariant Variant)> drawn = [];
		Dictionary<string, int> refused = new(StringComparer.Ordinal);
		string? firstRefused = null;
		foreach ((PropModel model, PropGpuMesh mesh) in parts)
		{
			IReadOnlyDictionary<string, string> fields = model.ModelGlassMaterial!.ModelWaterFields!;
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
						ShippedModelWaterVariant? variant = ModelGlassVariant(source, path, format);
						if (variant == null)
						{
							reason = $"the compiled pass declares no {ModelGlassStateBlock} state block";
						}
						else if (ShippedPipelines.InputLayout(format).Sum(element => element.Format == Format.R16G16B16A16_Float ? 8 : element.Format == Format.R16G16_Float || element.Format == Format.R8G8B8A8_UNorm ? 4 : 0) != model.Mesh.RawStride)
						{
							reason = $"<VertexFormat> {format} does not sum to the mesh's stride {model.Mesh.RawStride}";
						}
						else
						{
							drawn.Add((model, mesh, variant));
							RecordShaderChoice(mesh, new ShaderChoice("model_glass", "model_glass.fx", path, variant.Technique.Name, locals.Order(StringComparer.Ordinal).ToList(), null));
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
			Log.NotFound("NF-MODEL-GLASS", "modelglass.variant:" + reason, $"model_glass: {count} ShaderID 2 MODEL part(s) keep the opaque generic prop shading - {reason}; first: {firstRefused}");
		}
		if (drawn.Count == 0)
		{
			return;
		}

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		_modelGlassPixelSlots = drawn.Max(item => ModelWaterTableSlots(item.Variant, ModelWaterTableKind.Pixel));
		_modelGlassPixelOrder.Clear();
		_modelGlassPixelOrder.AddRange(_modelGlassVariants.Values);
		_modelGlassPixelBase = ShippedGlobalSlots * FrameCount;
		int materialBase = _modelGlassPixelBase + (_modelGlassPixelSlots * FrameCount * _modelGlassPixelOrder.Count);
		int materialSlots = drawn.Sum(item => ModelWaterTableSlots(item.Variant, ModelWaterTableKind.Material));
		_modelGlassHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)Math.Max(1, materialBase + materialSlots), DescriptorHeapFlags.ShaderVisible, 0));
		CpuDescriptorHandle start = _modelGlassHeap.GetCPUDescriptorHandleForHeapStart();
		_modelGlassMaterials = CreateUploadBuffer((ulong)(drawn.Count * 2 * ModelWaterBlockBytes));
		Span<byte> materialData = _modelGlassMaterials.Map<byte>(0, drawn.Count * 2 * ModelWaterBlockBytes);
		materialData.Clear();
		int cursor = materialBase;
		HashSet<string> unwritten = new(StringComparer.Ordinal);
		for (int m = 0; m < drawn.Count; m++)
		{
			(PropModel model, PropGpuMesh mesh, ShippedModelWaterVariant variant) = drawn[m];
			IReadOnlyDictionary<string, string> fields = model.ModelGlassMaterial!.ModelWaterFields!;
			ulong blockAddress = _modelGlassMaterials.GPUVirtualAddress + (ulong)(m * 2 * ModelWaterBlockBytes);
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
									ReportModelGlassUnbound(name, "the material table names a constant block the viewer does not write");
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
							_ when fields.TryGetValue(name, out string? declared) => ModelGlassTexture(source, declared),
							_ => null,
						};
						if (resource == null && name != null)
						{
							ReportModelGlassUnbound(name, fields.ContainsKey(name) ? "the material's texture did not resolve to a shipped .dds (<stem>_0.dds rule)" : "the material carries no field of this name");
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
			mesh.ModelGlass = new ShippedModelWaterMesh { Variant = variant, MaterialTables = tables, VertexBuffers = buffers, Stride = (uint)model.Mesh.RawStride };
		}
		_modelGlassMaterials.Unmap(0, null);
		foreach (string name in unwritten)
		{
			Log.NotFound("NF-MODEL-GLASS", "modelglass.constant:" + name, $"model_glass: material constant {name} is declared by the compiled variant but at least one ShaderID 2 material of this scene does not carry the field; it stays 0 there (the .fx annotation default is the editor's, not applied)", "Warning");
		}

		HashSet<int> glassModels = [.. _propMeshByModel.Where(pair => pair.Value.ModelGlass != null).Select(pair => pair.Key)];
		_modelGlassCapacity = Math.Max(1, props.Instances.Count(instance => glassModels.Contains(instance.FileIndex)));
		_modelGlassInstances = CreateUploadBuffer((ulong)(_modelGlassCapacity * (ModelWaterMatrixBytes + ModelWaterInstanceBytes) * FrameCount));
		EnsureShippedFrameResources(drawn[0].Variant.Buffers);

		Log.Info("modelglass.drawn", $"shipped  model_glass: {drawn.Count} of {parts.Count} ShaderID 2 MODEL part(s) are drawn with the compiled model_glass variant (technique Default, state block {ModelGlassStateBlock}) through {_modelGlassVariants.Count} variant(s), {_modelGlassCapacity} instance(s); {parts.Count - drawn.Count} keep the opaque generic prop shading");
		Log.Omission("RO-MODEL-GLASS", "modelglass.order", "model_glass: the engine's pass position of model_glass Default is NOT FOUND in docs/anno1800; the viewer draws it after the water block and model_water, over the finished opaque frame, unsorted (the engine's transparent sort is not traced)");
		Log.Omission("RO-MODEL-GLASS", "modelglass.techniques", "model_glass: only technique Default runs; Reflection, ScreenSpaceReflect and SSRDepth are not run, and the shadow/normal passes still draw these meshes with the generic path");
		Log.Omission("RO-MODEL-GLASS", "modelglass.instance", "model_glass: cModelInstanceDataBuffer is packed as the model_water path packs it (colour ARGB4444, packed object Y + EffectsEnabled + NoTerrainAdapt, no sequence time); the engine's CModelConfig::m_ModelConstant producer is not traced");
	}

	private ShippedModelWaterVariant? ModelGlassVariant(ArchiveGameDataSource source, string path, string vertexFormat)
	{
		string key = path + "|" + vertexFormat;
		if (_modelGlassVariants.TryGetValue(key, out ShippedModelWaterVariant? existing))
		{
			return existing;
		}
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoTechnique technique = document.Techniques.First(item => item.Name == "Default");
		FxoPass pass = technique.Passes[0];
		int slot = -1;
		for (int i = 0; i < pass.StateBlocks.Count; i++)
		{
			if (string.Equals(pass.StateBlocks[i], ModelGlassStateBlock, StringComparison.Ordinal))
			{
				slot = i;
				break;
			}
		}
		if (slot < 0)
		{
			Console.WriteLine($"NOT FOUND  model_glass: {Path.GetFileName(path)} Default pass declares [{string.Join(' ', pass.StateBlocks)}], no {ModelGlassStateBlock}");
			return null;
		}
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		GraphicsPipelineStateDescription description = ShippedPipelines.Pipeline(document, effect, pass, slot, root, ShippedPipelines.InputLayout(vertexFormat), [Format.R16G16B16A16_Float], FrameDepthFormat, _msaaSamples);
		Console.WriteLine($"shipped  model_glass: {pass.StateBlocks[slot]} -> depth {description.DepthStencilState.DepthEnable}/{description.DepthStencilState.DepthFunc}/{description.DepthStencilState.DepthWriteMask}, cull {description.RasterizerState.CullMode}, blend {description.BlendState.RenderTarget[0].BlendEnable} {description.BlendState.RenderTarget[0].SourceBlend}/{description.BlendState.RenderTarget[0].DestinationBlend}");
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
		_modelGlassVariants[key] = variant;
		Console.WriteLine($"shipped  model_glass: variant {Path.GetFileName(path)} [{string.Join(' ', document.LocalDefines)}], layout {vertexFormat}, state block {pass.StateBlocks[slot]}");
		return variant;
	}

	/// <summary>A material texture by the engine's <c>.psd</c> -&gt; <c>&lt;stem&gt;_0.dds</c> rule, loaded once.</summary>
	private ID3D12Resource? ModelGlassTexture(ArchiveGameDataSource source, string declared)
	{
		if (_modelGlassTextureByPath.TryGetValue(declared, out ID3D12Resource? cached))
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
				_modelGlassTextures.Add(texture);
				Console.WriteLine($"shipped  model_glass: texture {declared} <- {resolved} {raw.Width}x{raw.Height} {raw.Format}");
			}
		}
		_modelGlassTextureByPath[declared] = texture;
		return texture;
	}

	private void ReportModelGlassUnbound(string name, string reason)
	{
		if (_modelGlassUnbound.Add(name))
		{
			Log.Omission("RO-MODEL-GLASS", "modelglass.unbound." + name, $"model_glass: {name} is bound as a null view - {reason}");
		}
	}

	/// <summary>Queues one instance; false when this mesh level has no shipped vertex block (the generic path draws it).</summary>
	private bool QueueShippedModelGlass(PropGpuMesh mesh, IslandPropInstance instance, int level)
	{
		if (mesh.ModelGlass == null || level >= mesh.ModelGlass.VertexBuffers.Length || mesh.ModelGlass.VertexBuffers[level] == null)
		{
			return false;
		}
		ModelWaterDraw key = new(mesh, level);
		if (!_modelGlassBatches.TryGetValue(key, out List<(Matrix4x4, IslandPropInstance)>? list))
		{
			list = [];
			_modelGlassBatches[key] = list;
		}
		Matrix4x4 world = Matrix4x4.CreateScale(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)
			* Matrix4x4.CreateFromQuaternion(instance.Rotation)
			* Matrix4x4.CreateTranslation(instance.Position.X, instance.Position.Y, instance.Position.Z);
		list.Add((world, instance));
		return true;
	}

	/// <summary>The per-frame inputs (space 0 table) of the glass pass, by RDEF name.</summary>
	private void WriteModelGlassPixelDescriptor(CpuDescriptorHandle handle, string? name)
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
		ReportModelGlassUnbound(name, "no viewer resource is wired to this name");
		WriteNullTexture2DSrv(handle);
	}

	private void DrawShippedModelGlass(float aspect, Matrix4x4 viewProjection, CpuDescriptorHandle rtv, CpuDescriptorHandle dsv)
	{
		if (_modelGlassBatches.Count == 0 || _modelGlassHeap == null || _modelGlassInstances == null)
		{
			_modelGlassBatches.Clear();
			return;
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		if (!_modelGlassGlobalsWritten)
		{
			_modelGlassGlobalsWritten = true;
			WriteShippedGlobalTables(_modelGlassHeap.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: true);
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle cpu = _modelGlassHeap.GetCPUDescriptorHandleForHeapStart();
		GpuDescriptorHandle gpu = _modelGlassHeap.GetGPUDescriptorHandleForHeapStart();
		int frame = _frameIndex;

		int matrixRegion = _modelGlassCapacity * ModelWaterMatrixBytes, instanceRegion = _modelGlassCapacity * ModelWaterInstanceBytes;
		int frameBytes = matrixRegion + instanceRegion;
		Span<byte> data = _modelGlassInstances.Map<byte>(0, frameBytes * FrameCount).Slice(frame * frameBytes, frameBytes);
		List<(ModelWaterDraw Key, uint First, uint Count)> draws = [];
		uint index = 0;
		foreach ((ModelWaterDraw key, List<(Matrix4x4 World, IslandPropInstance Instance)> list) in _modelGlassBatches)
		{
			uint first = index;
			foreach ((Matrix4x4 w, IslandPropInstance instance) in list)
			{
				if (index >= _modelGlassCapacity)
				{
					break;
				}
				// float4x3 in column-major storage (constants_model.fxh:66-67).
				Span<float> matrix = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(data.Slice((int)index * ModelWaterMatrixBytes, ModelWaterMatrixBytes));
				matrix[0] = w.M11; matrix[1] = w.M21; matrix[2] = w.M31; matrix[3] = w.M41;
				matrix[4] = w.M12; matrix[5] = w.M22; matrix[6] = w.M32; matrix[7] = w.M42;
				matrix[8] = w.M13; matrix[9] = w.M23; matrix[10] = w.M33; matrix[11] = w.M43;
				Span<uint> constant = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(data.Slice(matrixRegion + ((int)index * ModelWaterInstanceBytes), ModelWaterInstanceBytes));
				uint Nibble(float value) => (uint)Math.Clamp((int)MathF.Round(value * 15f), 0, 15);
				// model_base.fxh:98-111 GetObjectColor: a(15..12) r(11..8) g(7..4) b(3..0).
				constant[0] = (Nibble(instance.Color.W) << 12) | (Nibble(instance.Color.X) << 8) | (Nibble(instance.Color.Y) << 4) | Nibble(instance.Color.Z);
				// model_base.fxh:207-213 (6.9 fixed point from -4), :197-202 EffectsEnabled bit 16, :179-184 NoTerrainAdapt bit 7.
				uint packedY = (uint)Math.Clamp((int)((instance.Position.Y + 4f) * 512f), 0, 0x7fff);
				constant[1] = (packedY << 17) | (1u << 16) | (instance.AdaptTerrainHeight ? 0u : 1u << 7);
				constant[2] = 0;
				constant[3] = index;
				index++;
			}
			if (index > first)
			{
				draws.Add((key, first, index - first));
			}
		}
		_modelGlassInstances.Unmap(0, null);
		_modelGlassBatches.Clear();

		_commandList.SetDescriptorHeaps(_modelGlassHeap);
		_commandList.OMSetRenderTargets(rtv, dsv);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _width, _height));
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		ulong matrices = _modelGlassInstances.GPUVirtualAddress + (ulong)(frame * frameBytes);
		ulong constants = matrices + (ulong)matrixRegion;
		ulong context = _shippedFrameConstants!.GPUVirtualAddress + (ulong)((frame * _shippedFrameBytes) + 2816);
		Dictionary<ShippedModelWaterVariant, int> pixelTables = [];
		foreach (ShippedModelWaterVariant variant in draws.Select(draw => draw.Key.Mesh.ModelGlass!.Variant).Distinct())
		{
			int tableFirst = _modelGlassPixelBase + (((_modelGlassPixelOrder.IndexOf(variant) * FrameCount) + frame) * _modelGlassPixelSlots);
			pixelTables[variant] = tableFirst;
			foreach (FxoRootParameter parameter in variant.Technique.Parameters.Where(parameter => ModelWaterKind(parameter) == ModelWaterTableKind.Pixel))
			{
				int slot = tableFirst;
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint i = 0; i < range.Count; i++)
					{
						WriteModelGlassPixelDescriptor(Handle(cpu, increment, slot++), RangeClass(range.Type) == "srv" ? NameFor(variant.Names, parameter.Visibility, "srv", range.Space, range.BaseRegister + i) : null);
					}
				}
			}
		}
		ShippedModelWaterVariant? bound = null;
		int parts = 0;
		foreach ((ModelWaterDraw key, uint first, uint count) in draws)
		{
			ShippedModelWaterMesh glass = key.Mesh.ModelGlass!;
			ShippedModelWaterVariant variant = glass.Variant;
			if (!ReferenceEquals(bound, variant))
			{
				bound = variant;
				_commandList.SetGraphicsRootSignature(variant.Root);
				_commandList.SetPipelineState(variant.Pipeline);
				_commandList.OMSetStencilRef(variant.StencilRef);
			}
			BindModelWaterRoot(variant, glass, first, gpu, increment, frame, pixelTables[variant], matrices, constants, context);
			ID3D12Resource vertices = glass.VertexBuffers[key.Level]!;
			_commandList.IASetVertexBuffers(0, new VertexBufferView(vertices.GPUVirtualAddress, (uint)vertices.Description.Width, glass.Stride));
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
		if (now - _modelGlassLogTime >= 2.0)
		{
			_modelGlassLogTime = now;
			Console.WriteLine($"shipped  model_glass: {parts} draw(s), {index} instance(s) with technique Default");
		}
	}

	private void DisposeShippedModelGlass()
	{
		foreach (ShippedModelWaterVariant variant in _modelGlassVariants.Values)
		{
			variant.Pipeline.Dispose();
			variant.Root.Dispose();
		}
		_modelGlassVariants.Clear();
		foreach (ID3D12Resource texture in _modelGlassTextures)
		{
			texture.Dispose();
		}
		_modelGlassTextures.Clear();
		_modelGlassHeap?.Dispose();
		_modelGlassMaterials?.Dispose();
		_modelGlassInstances?.Dispose();
	}
}
