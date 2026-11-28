using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Formats;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 terrain decals: every <c>.cfg</c> <c>DECAL</c> of <c>&lt;Type&gt;Terrain&lt;/Type&gt;</c> (3,497 of 3,573 shipped DECAL nodes,
/// material <c>ShaderID 1</c>, <c>docs/anno1800/ANNO1800-03-CFG-OBJECT-CONFIG.md</c> §6.1) draws with the compiled
/// <c>decal_pbr</c> variant, technique <c>TerrainDecal</c> (<c>vsDecal</c> / <c>psDecal</c>), state block <c>sbDecal</c> by name
/// (<c>decal_pbr.fx:530-538</c>: CCW cull, depth test, no depth write, <c>PREMULT_ALPHA_BLEND_STATES</c>).
///
/// <para>The variant is the FxoFamily of <c>data/shaders/fx/decal_pbr.fx</c> chosen by the material's own defines (the model
/// family's rule, <see cref="ModelWaterLocals"/>). Root signature, input layout, samplers and states come from the variant's FXO
/// records; the per-instance block <c>cbDecal.cDecalInstanceData</c> (<c>constants_decal.fxh</c>, 4 float4 per decal) and every
/// material constant and texture are written by the RDEF name the compiled stages declare. The decal grid is the engine's
/// <c>FUN_141e6a490</c> mesh (<see cref="DecalMesh"/>), laid out as the material's <c>P3f_N3f_G3f_T2f_T1f_T1f_T1f</c>.</para>
///
/// <para>Order: the engine runs <c>Decals before Streets</c> / <c>Decals after Streets</c> right after <c>Terrain</c> and before
/// <c>Models</c>/<c>Props</c> (<c>ANNO1800-16-RENDERER-CORE.md</c> render-order rows 28-34); the viewer has no street pass, so both
/// subsets draw in one pass after the terrain.</para>
/// </summary>
public sealed partial class Dx12Viewer
{
	private const string DecalEffectPath = "data/shaders/fx/decal_pbr.fx";
	private const string DecalTechniqueName = "TerrainDecal";
	private const string DecalStateBlock = "sbDecal";

	/// <summary><c>NUM_CONSTANTS_PER_DECAL</c> (<c>constants_decal.fxh</c>): float4 rows per decal.</summary>
	private const int DecalRowsPerInstance = 4;

	/// <summary><c>MAX_NUM_DECAL_CONSTANTS</c> (<c>constants_decal.fxh</c>): rows of <c>cDecalInstanceData</c> per draw.</summary>
	private const int DecalMaxRows = 1024;

	private const int DecalInstanceBytes = DecalRowsPerInstance * 16;
	private const int DecalInstancesPerBatch = DecalMaxRows / DecalRowsPerInstance;
	private const int DecalBatchBytes = DecalMaxRows * 16;

	/// <summary>The <c>P3f_N3f_G3f_T2f_T1f_T1f_T1f</c> stride: 0x38 (<c>FUN_141e6a490</c>, doc §6.5).</summary>
	private const string DecalVertexFormat = "P3f_N3f_G3f_T2f_T1f_T1f_T1f";
	private const int DecalVertexFloats = 14;

	private ID3D12DescriptorHeap? _decalHeap;
	private ID3D12Resource? _decalMaterials;
	private ID3D12Resource? _decalInstances;
	private readonly List<ID3D12Resource> _decalTextures = [];
	private readonly Dictionary<string, ID3D12Resource?> _decalTextureByPath = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, ShippedModelWaterVariant> _decalVariants = new(StringComparer.OrdinalIgnoreCase);
	private readonly HashSet<string> _decalUnbound = new(StringComparer.Ordinal);
	private readonly HashSet<string> _decalRootSrvReported = new(StringComparer.Ordinal);
	private int _decalBatchesPerFrame;
	private bool _decalGlobalsWritten;
	private double _decalLogTime = -10;

	private void CreateShippedDecals(PropScene props, IReadOnlyDictionary<string, ID3D12Resource> textures, IReadOnlyDictionary<string, ID3D12Resource> normals)
	{
		List<(PropModel Model, PropGpuMesh Mesh)> parts = [];
		foreach ((int modelIndex, PropGpuMesh mesh) in _propMeshByModel)
		{
			if (props.Models[modelIndex].DecalMaterial != null)
			{
				parts.Add((props.Models[modelIndex], mesh));
			}
		}
		if (parts.Count == 0)
		{
			Log.Info("decal.none", "shipped  decal_pbr: this scene places no .cfg DECAL of Type Terrain");
			return;
		}
		if ((ShippedArchive ?? _shippedSource) is not { } source || !_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths) || !source.TryFind(DecalEffectPath, out _))
		{
			Log.NotFound("NF-DECAL", "decal.source", $"decal_pbr: {parts.Count} Terrain DECAL part(s), but this session has no shipped {DecalEffectPath} to identify the compiled variant; they keep the generic prop decal path");
			return;
		}
		using IDisposable timer = Log.Time("init.decal");
		string hash2 = Convert.ToHexString(MD5.HashData(source.Read(DecalEffectPath)));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		Console.WriteLine($"shipped  decal_pbr: {family.Variants} local define set(s) for this device, vocabulary {string.Join(' ', family.Vocabulary.Order(StringComparer.Ordinal))}");

		List<(PropModel Model, PropGpuMesh Mesh, ShippedModelWaterVariant Variant)> drawn = [];
		Dictionary<string, int> refused = new(StringComparer.Ordinal);
		string? firstRefused = null;
		foreach ((PropModel model, PropGpuMesh mesh) in parts)
		{
			IReadOnlyDictionary<string, string> fields = model.DecalMaterial!.DecalFields!;
			string? reason = null;
			if (!fields.TryGetValue("VertexFormat", out string? format) || !string.Equals(format, DecalVertexFormat, StringComparison.Ordinal))
			{
				reason = $"<VertexFormat> {format ?? "absent"} is not the decal grid's {DecalVertexFormat}";
			}
			else
			{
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
						ShippedModelWaterVariant? variant = DecalVariant(source, path);
						if (variant == null)
						{
							reason = $"the compiled {DecalTechniqueName} pass declares no {DecalStateBlock} state block";
						}
						else
						{
							drawn.Add((model, mesh, variant));
							RecordShaderChoice(mesh, new ShaderChoice("decal_pbr", "decal_pbr.fx", path, variant.Technique.Name, locals.Order(StringComparer.Ordinal).ToList(), null));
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
			Log.NotFound("NF-DECAL", "decal.variant:" + reason, $"decal_pbr: {count} Terrain DECAL part(s) keep the generic prop decal path - {reason}; first: {firstRefused}");
		}
		if (drawn.Count == 0)
		{
			return;
		}

		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		int materialBase = ShippedGlobalSlots * FrameCount;
		int materialSlots = drawn.Sum(item => ModelWaterTableSlots(item.Variant, ModelWaterTableKind.Material));
		_decalHeap = _device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)Math.Max(1, materialBase + materialSlots), DescriptorHeapFlags.ShaderVisible, 0));
		CpuDescriptorHandle start = _decalHeap.GetCPUDescriptorHandleForHeapStart();
		_decalMaterials = CreateUploadBuffer((ulong)(drawn.Count * 2 * ModelWaterBlockBytes));
		Span<byte> materialData = _decalMaterials.Map<byte>(0, drawn.Count * 2 * ModelWaterBlockBytes);
		materialData.Clear();
		int cursor = materialBase;
		HashSet<string> unwritten = new(StringComparer.Ordinal);
		for (int m = 0; m < drawn.Count; m++)
		{
			(PropModel model, PropGpuMesh mesh, ShippedModelWaterVariant variant) = drawn[m];
			IReadOnlyDictionary<string, string> fields = model.DecalMaterial!.DecalFields!;
			ulong blockAddress = _decalMaterials.GPUVirtualAddress + (ulong)(m * 2 * ModelWaterBlockBytes);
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
									ReportDecalUnbound(name, "the material table names a constant block the viewer does not write");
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
							_ when fields.TryGetValue(name, out string? declared) => DecalTexture(source, declared),
							_ => null,
						};
						if (resource == null && name != null)
						{
							ReportDecalUnbound(name, fields.ContainsKey(name) ? $"the material's texture {fields[name]} did not resolve to a shipped .dds (<stem>_0.dds rule)" : "the material carries no field of this name");
						}
						ShippedSrv(handle, resource);
					}
				}
			}
			mesh.ShippedDecal = new ShippedModelWaterMesh { Variant = variant, MaterialTables = tables, VertexBuffers = [_staticUploads!.Create(MemoryMarshal.AsBytes(DecalVertices(model).AsSpan()))], Stride = DecalVertexFloats * 4 };
		}
		_decalMaterials.Unmap(0, null);
		foreach (string name in unwritten)
		{
			Log.NotFound("NF-DECAL", "decal.constant:" + name, $"decal_pbr: material constant {name} is declared by the compiled variant but at least one Terrain DECAL material of this scene does not carry the field; it stays 0 there (the .fx annotation default is the editor's, not applied)", "Warning");
		}

		HashSet<int> decalModels = [.. _propMeshByModel.Where(pair => pair.Value.ShippedDecal != null).Select(pair => pair.Key)];
		int capacity = Math.Max(1, props.Instances.Count(instance => decalModels.Contains(instance.FileIndex)));
		// One root-CBV window of cbDecal per draw (DecalInstancesPerBatch instances, 16 KB, 256-byte aligned); a batch never mixes meshes.
		_decalBatchesPerFrame = ((capacity + DecalInstancesPerBatch - 1) / DecalInstancesPerBatch) + decalModels.Count;
		_decalInstances = CreateUploadBuffer((ulong)(_decalBatchesPerFrame * DecalBatchBytes * FrameCount));
		EnsureShippedFrameResources(drawn[0].Variant.Buffers);

		Log.Info("decal.drawn", $"shipped  decal_pbr: {drawn.Count} of {parts.Count} Terrain DECAL part(s) are drawn with the compiled decal_pbr variant (technique {DecalTechniqueName}, state block {DecalStateBlock}) through {_decalVariants.Count} variant(s), {capacity} instance(s), after the terrain and before the props (engine 'Decals before/after Streets'); {parts.Count - drawn.Count} keep the generic prop decal path");
		Log.Omission("RO-DECAL", "decal.technique", "decal_pbr: technique TerrainDecal (psDecal) runs for every Terrain DECAL; the engine's choice between TerrainDecal and TerrainDecalDetailed (psDecalParallax, for PARALLAX_MAPPING_ENABLED materials) and the TerrainDecalPreZ stencil mark (sbDecalPreZ, NO_TERRAIN_SHADING_REF) are NOT FOUND in docs/anno1800 (decode job DECAL-1, DEEPSEEK-DECODE-JOBS-DECALS-2026-11-27.md), so parallax and the terrain-shading skip are not applied");
		Log.Omission("RO-DECAL", "decal.instance", "decal_pbr: cDecalInstanceData row 0 = (packed colour of the neutral 0.5 grey that UnpackColor * 2 turns into 1.0, alpha 1, ClampTexCoord 0, HeightMapFade 1); the engine's per-decal producer (colour, alpha, clamp flag, fade) is NOT FOUND (decode job DECAL-2), so these are neutral identities, not shipped values");
		Log.Omission("RO-DECAL", "decal.vertex", "decal_pbr: grid vertex TEXCOORD1 Age = 0 (no age fade, decal_pbr.fx:268), TEXCOORD2 = 1/(columns*rows*4), TEXCOORD3 = Extents.x/Extents.z (FUN_141e6a490 +0x30, doc §6.5); the Age float at +0x2c is not in the decode (decode job DECAL-3)");
		Log.Omission("RO-DECAL", "decal.order", "decal_pbr: 'Decals before Streets' and 'Decals after Streets' draw as one pass after the terrain (the viewer runs no street pass; the subset split by OnStreets is INFERRED, decode job DECAL-1); decals are frustum-culled by their grid sphere only - the decal renderer's distance/fade culling (FadeDuration) is not traced");
	}

	private ShippedModelWaterVariant? DecalVariant(ArchiveGameDataSource source, string path)
	{
		if (_decalVariants.TryGetValue(path, out ShippedModelWaterVariant? existing))
		{
			return existing;
		}
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == DecalTechniqueName);
		if (technique == null || technique.Passes.Count == 0)
		{
			Console.WriteLine($"NOT FOUND  decal_pbr: {Path.GetFileName(path)} has no technique {DecalTechniqueName} with a pass");
			return null;
		}
		FxoPass pass = technique.Passes[0];
		int slot = -1;
		for (int i = 0; i < pass.StateBlocks.Count; i++)
		{
			if (string.Equals(pass.StateBlocks[i], DecalStateBlock, StringComparison.Ordinal))
			{
				slot = i;
				break;
			}
		}
		if (slot < 0)
		{
			Console.WriteLine($"NOT FOUND  decal_pbr: {Path.GetFileName(path)} {DecalTechniqueName} pass declares [{string.Join(' ', pass.StateBlocks)}], no {DecalStateBlock}");
			return null;
		}
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		GraphicsPipelineStateDescription description = ShippedPipelines.Pipeline(document, effect, pass, slot, root, ShippedPipelines.InputLayout(DecalVertexFormat), [Format.R16G16B16A16_Float], FrameDepthFormat, _msaaSamples);
		Console.WriteLine($"shipped  decal_pbr: {pass.StateBlocks[slot]} -> depth {description.DepthStencilState.DepthEnable}/{description.DepthStencilState.DepthFunc}/{description.DepthStencilState.DepthWriteMask}, stencil {description.DepthStencilState.StencilEnable}, cull {description.RasterizerState.CullMode}, blend {description.BlendState.RenderTarget[0].BlendEnable} {description.BlendState.RenderTarget[0].SourceBlend}/{description.BlendState.RenderTarget[0].DestinationBlend}");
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
		_decalVariants[path] = variant;
		string roots = string.Join(", ", technique.Parameters.Select((parameter, p) => parameter.Type == 2
			? $"[{p}] root CBV {NameFor(names, parameter.Visibility, "cbv", ShippedRootField(parameter, "Space"), ShippedRootField(parameter, "Register")) ?? "(unnamed)"}"
			: $"[{p}] {ModelWaterKind(parameter)}"));
		Console.WriteLine($"shipped  decal_pbr: variant {Path.GetFileName(path)} [{string.Join(' ', document.LocalDefines)}], technique {technique.Name} VS {pass.VertexShader} PS {pass.PixelShader}, state block {pass.StateBlocks[slot]}, root {roots}");
		return variant;
	}

	private static uint ShippedRootField(FxoRootParameter parameter, string name) =>
		parameter.Raw.TryGetValue(name, out byte[]? raw) && raw.Length > 0 ? raw[0] : 0u;

	/// <summary>
	/// The decal grid as the material's <c>P3f_N3f_G3f_T2f_T1f_T1f_T1f</c> vertex: position, normal, tangent, uv from
	/// <see cref="DecalMesh"/>; Age 0; UV coverage <c>1/(columns*rows*4)</c>; aspect <c>Extents.x/Extents.z</c> (doc §6.5).
	/// </summary>
	private static float[] DecalVertices(PropModel model)
	{
		RdmMesh mesh = model.Mesh;
		// The part exists only because GridFor returned a grid for these extents (PlacementGraphic).
		(int columns, int rows) = DecalMesh.GridFor(model.DecalExtents.X, model.DecalExtents.Y)!.Value;
		float coverage = 1f / (columns * rows * 4f);
		float aspect = model.DecalExtents.X / model.DecalExtents.Y;
		float[] data = new float[mesh.Vertices.Length * DecalVertexFloats];
		for (int i = 0; i < mesh.Vertices.Length; i++)
		{
			RdmMesh.RdmVertex v = mesh.Vertices[i];
			Span<float> o = data.AsSpan(i * DecalVertexFloats, DecalVertexFloats);
			o[0] = v.Position.X; o[1] = v.Position.Y; o[2] = v.Position.Z;
			o[3] = v.Normal.X; o[4] = v.Normal.Y; o[5] = v.Normal.Z;
			o[6] = v.Tangent.X; o[7] = v.Tangent.Y; o[8] = v.Tangent.Z;
			o[9] = v.Uv.X; o[10] = v.Uv.Y;
			o[11] = 0f;
			o[12] = coverage;
			o[13] = aspect;
		}
		return data;
	}

	/// <summary>A material texture by the engine's <c>.psd</c> -&gt; <c>&lt;stem&gt;_0.dds</c> rule, loaded once.</summary>
	private ID3D12Resource? DecalTexture(ArchiveGameDataSource source, string declared)
	{
		if (_decalTextureByPath.TryGetValue(declared, out ID3D12Resource? cached))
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
				_decalTextures.Add(texture);
				Console.WriteLine($"shipped  decal_pbr: texture {declared} <- {resolved} {raw.Width}x{raw.Height} {raw.Format}");
			}
		}
		_decalTextureByPath[declared] = texture;
		return texture;
	}

	private void ReportDecalUnbound(string name, string reason)
	{
		if (_decalUnbound.Add(name))
		{
			Log.Omission("RO-DECAL", "decal.unbound." + name, $"decal_pbr: {name} is bound as a null view - {reason}");
		}
	}

	/// <summary>
	/// Packs <c>UnpackColor</c>'s inverse (<c>functions.fxh:184-196</c>, precision 128, base 129) for one channel triple in [0,1].
	/// </summary>
	private static float PackDecalColor(Vector3 color)
	{
		float Channel(float value) => MathF.Round(Math.Clamp(value, 0f, 1f) * 128f);
		return Channel(color.X) + (Channel(color.Y) * 129f) + (Channel(color.Z) * 129f * 129f);
	}

	/// <summary>Culls, batches and draws every Terrain DECAL instance with its compiled variant. Runs after the terrain.</summary>
	private void DrawShippedDecals(float aspect, Matrix4x4 viewProjection, Vector4[] frustum, CpuDescriptorHandle rtv, CpuDescriptorHandle dsv)
	{
		if (_decalHeap == null || _decalInstances == null || _propScene == null)
		{
			return;
		}
		Dictionary<PropGpuMesh, List<Matrix4x4>> batches = [];
		int instanceIndex = -1;
		foreach (IslandPropInstance instance in _propScene.Instances)
		{
			instanceIndex++;
			if (!_propMeshByModel.TryGetValue(instance.FileIndex, out PropGpuMesh? mesh) || mesh.ShippedDecal == null)
			{
				continue;
			}
			if (_isolatedInstance >= 0 && instanceIndex != _isolatedInstance)
			{
				continue;
			}
			Matrix4x4 world = Matrix4x4.CreateScale(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)
				* Matrix4x4.CreateFromQuaternion(instance.Rotation)
				* Matrix4x4.CreateTranslation(instance.Position.X, instance.Position.Y, instance.Position.Z);
			(Vector3 center, float radius) = PropCullSphere(instanceIndex, instance, mesh, world);
			if (!SphereInFrustum(frustum, center, radius))
			{
				continue;
			}
			if (!batches.TryGetValue(mesh, out List<Matrix4x4>? list))
			{
				list = [];
				batches[mesh] = list;
			}
			list.Add(world);
		}
		if (batches.Count == 0)
		{
			return;
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		if (!_decalGlobalsWritten)
		{
			_decalGlobalsWritten = true;
			WriteShippedGlobalTables(_decalHeap.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: true);
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle gpu = _decalHeap.GetGPUDescriptorHandleForHeapStart();
		int frame = _frameIndex;
		int frameBytes = _decalBatchesPerFrame * DecalBatchBytes;
		Span<byte> data = _decalInstances.Map<byte>(0, frameBytes * FrameCount).Slice(frame * frameBytes, frameBytes);
		// Row 0 neutral identities (RO-DECAL decal.instance): grey 0.5 -> UnpackColor*2 = 1, alpha 1, clamp 0, height-map fade 1.
		float neutralColor = PackDecalColor(new Vector3(0.5f));
		List<(PropGpuMesh Mesh, int Batch, uint Count)> draws = [];
		int batch = 0;
		foreach ((PropGpuMesh mesh, List<Matrix4x4> list) in batches)
		{
			for (int first = 0; first < list.Count && batch < _decalBatchesPerFrame; first += DecalInstancesPerBatch, batch++)
			{
				int count = Math.Min(DecalInstancesPerBatch, list.Count - first);
				Span<float> rows = MemoryMarshal.Cast<byte, float>(data.Slice(batch * DecalBatchBytes, DecalBatchBytes));
				for (int i = 0; i < count; i++)
				{
					Matrix4x4 w = list[first + i];
					Span<float> r = rows.Slice(i * DecalRowsPerInstance * 4, DecalRowsPerInstance * 4);
					r[0] = neutralColor; r[1] = 1f; r[2] = 0f; r[3] = 1f;
					// decal_pbr.fx:139-144: rows 1-3 are transposed into the row-vector world matrix, so each row is one column.
					r[4] = w.M11; r[5] = w.M21; r[6] = w.M31; r[7] = w.M41;
					r[8] = w.M12; r[9] = w.M22; r[10] = w.M32; r[11] = w.M42;
					r[12] = w.M13; r[13] = w.M23; r[14] = w.M33; r[15] = w.M43;
				}
				draws.Add((mesh, batch, (uint)count));
			}
		}
		_decalInstances.Unmap(0, null);

		_commandList.SetDescriptorHeaps(_decalHeap);
		_commandList.OMSetRenderTargets(rtv, dsv);
		_commandList.RSSetViewport(new Vortice.Mathematics.Viewport(0, 0, _width, _height));
		_commandList.RSSetScissorRect(new Vortice.Mathematics.RectI(0, 0, _width, _height));
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		ulong instances = _decalInstances.GPUVirtualAddress + (ulong)(frame * frameBytes);
		ulong context = _shippedFrameConstants!.GPUVirtualAddress + (ulong)((frame * _shippedFrameBytes) + 2816);
		ShippedModelWaterVariant? bound = null;
		uint drawnInstances = 0;
		foreach ((PropGpuMesh mesh, int batchIndex, uint count) in draws)
		{
			ShippedModelWaterMesh decal = mesh.ShippedDecal!;
			ShippedModelWaterVariant variant = decal.Variant;
			if (!ReferenceEquals(bound, variant))
			{
				bound = variant;
				_commandList.SetGraphicsRootSignature(variant.Root);
				_commandList.SetPipelineState(variant.Pipeline);
				_commandList.OMSetStencilRef(variant.StencilRef);
			}
			for (int p = 0; p < variant.Technique.Parameters.Count; p++)
			{
				FxoRootParameter parameter = variant.Technique.Parameters[p];
				switch (ModelWaterKind(parameter))
				{
					case ModelWaterTableKind.Global:
						_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(gpu, increment, frame * ShippedGlobalSlots));
						continue;
					case ModelWaterTableKind.Material:
						_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(gpu, increment, decal.MaterialTables[p]));
						continue;
				}
				if (parameter.Type == 3)
				{
					// The clustered-shading light buffer: the same empty cluster buffer every shipped effect binds (RO-SHIPPED-CLUSTERS).
					string? srv = NameFor(variant.Names, parameter.Visibility, "srv", ShippedRootField(parameter, "Space"), ShippedRootField(parameter, "Register"));
					if (_decalRootSrvReported.Add(srv ?? "(unnamed)"))
					{
						Console.WriteLine($"shipped  decal_pbr: root SRV [{p}] {srv ?? "(unnamed)"} <- the empty light cluster buffer (RO-SHIPPED-CLUSTERS)");
					}
					_commandList.SetGraphicsRootShaderResourceView((uint)p, _emptyLightClusters!.GPUVirtualAddress);
					continue;
				}
				if (parameter.Type != 2)
				{
					ReportDecalUnbound($"root parameter {p} type {parameter.Type}", "the decal pass binds only the global/material tables, root CBVs and the root light-cluster SRV");
					continue;
				}
				string? name = NameFor(variant.Names, parameter.Visibility, "cbv", ShippedRootField(parameter, "Space"), ShippedRootField(parameter, "Register"));
				if (name == "cbDecal")
				{
					_commandList.SetGraphicsRootConstantBufferView((uint)p, instances + (ulong)(batchIndex * DecalBatchBytes));
				}
				else
				{
					if (name != "cbPerContext")
					{
						ReportDecalUnbound(name ?? $"root CBV {p}", "bound to the shared cbPerContext block (the only other root CBV the shipped effects declare)");
					}
					_commandList.SetGraphicsRootConstantBufferView((uint)p, context);
				}
			}
			ID3D12Resource vertices = decal.VertexBuffers[0]!;
			_commandList.IASetVertexBuffers(0, new VertexBufferView(vertices.GPUVirtualAddress, (uint)vertices.Description.Width, decal.Stride));
			_commandList.IASetIndexBuffer(mesh.IndexBuffer.GPUVirtualAddress, mesh.IndexCount * 4, Format.R32_UInt);
			FrameStats.CountIndexedDraw(mesh.IndexCount, count);
			_commandList.DrawIndexedInstanced(mesh.IndexCount, count, 0, 0, 0);
			drawnInstances += count;
		}
		RestoreViewerRoot();
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _decalLogTime >= 2.0)
		{
			_decalLogTime = now;
			Console.WriteLine($"shipped  decal_pbr: {draws.Count} draw(s), {drawnInstances} instance(s) with technique {DecalTechniqueName}");
		}
	}

	private void DisposeShippedDecals()
	{
		foreach (ShippedModelWaterVariant variant in _decalVariants.Values)
		{
			variant.Pipeline.Dispose();
			variant.Root.Dispose();
		}
		_decalVariants.Clear();
		foreach (ID3D12Resource texture in _decalTextures)
		{
			texture.Dispose();
		}
		_decalTextures.Clear();
		_decalHeap?.Dispose();
		_decalMaterials?.Dispose();
		_decalInstances?.Dispose();
	}
}
