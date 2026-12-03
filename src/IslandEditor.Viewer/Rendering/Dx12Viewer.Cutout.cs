using System.Numerics;
using System.Security.Cryptography;
using IslandEditor.Core.Games;
using IslandEditor.Formats;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using Vortice.Direct3D12;
using Vortice.DXGI;

using IslandEditor.Core.Logging;

using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// Anno 1800 cutout volumes: every <c>.cfg</c> MODEL part whose MATERIAL sets <c>CUT_OUT_TERRAIN</c> / <c>CUT_OUT_WATER</c> = 1
/// draws the compiled cutout effect's technique <c>CutOut</c> between the terrain depth pre-pass and the terrain shading.
///
/// <para>Sources (shipped <c>data/shaders/fx/model_cutout.fx</c>, <c>model_volume_cutout.fx</c>, <c>include/terrain.fxh</c>):
/// p0 <c>sbCutOutMarkStencil</c> writes <c>CUTOUT_STENCIL_VALUE</c> (<c>WATER_CUTOUT_STENCIL_REF</c> with <c>CUT_OUT_WATER</c>,
/// else <c>WATER_STENCIL_REF</c>) where the volume passes the depth test; p1 <c>sbCutOutClearDepth</c> (only with
/// <c>CUT_OUT_TERRAIN</c>) writes z = w (far) with ZFunc ALWAYS where that bit is set. <c>sbTerrain</c> then shades with
/// ZFunc EQUAL ("Terrain and cut-out are already contained in depth from depth pre-pass", <c>terrain.fxh:1990</c>), so the
/// cleared pixels keep no terrain, and the ocean's <c>NOT_EQUAL</c> test on <c>WATER_CUTOUT_STENCIL_REF</c>
/// (<c>water_ocean.fx:1228-1239</c>) skips the marked ones. Engine pass order: Z pre-pass (0x0b) sub-passes
/// Terrain, Streets, Decals, CutOut, Model, Props (<c>0x141c389b0</c>, ANNO1800-16-RENDERER-CORE.md). Every state is the
/// compiled variant's own block; the z bias is the compiled vertex shader's (<c>ApplyDepthBias(.., Z_BIAS 0.3)</c> in
/// model_cutout.fx, <c>z -= 0.0005</c> in model_volume_cutout.fx) - nothing is added or removed here.</para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>
	/// MATERIAL <c>ShaderID</c> -> cutout effect. INFERRED from the data (dispatch doc section 5 leaves 4/5 unsplit): every shipped
	/// ShaderID 5 cutout MATERIAL carries <c>cAdjustToTerrainHeight</c>, <c>VERTEX_COLORED_TERRAIN_ADAPTION</c> and
	/// <c>ABSOLUTE_TERRAIN_ADAPTION</c>, which only <c>model_cutout.fx</c>'s <c>mCutOut</c> declares (:29-52); 4 is the other one.
	/// </summary>
	private static string? CutoutEffect(int? shaderId) => shaderId switch
	{
		5 => Dx12Viewer.EngineShaderPath(0x1451ead70, "ModelCutoutEffectPath"),
		4 => Dx12Viewer.EngineShaderPath(0x1451ead10, "ModelVolumeCutoutEffectPath"),
		_ => null,
	};

	private sealed class CutoutPass
	{
		public required ShippedModelVariant1800 Variant { get; init; }
		public required string Name { get; init; }

		/// <summary>The shipped <c>.fx</c> the variant was compiled from, for its own material declarations.</summary>
		public required string EffectPath { get; init; }
	}

	private sealed class CutoutGpu
	{
		public required CutoutVolume Volume { get; init; }
		public required List<CutoutPass> Passes { get; init; }

		/// <summary>
		/// The same compiled variant's <c>CutOutShadow</c> passes, drawn into the shadow map: p0 marks the
		/// cut-out stencil bit where the volume passes the shadow depth test, p1 clears the map's depth to
		/// 1 there (<c>sbCutOutMarkStencil</c>/<c>sbCutOutClearDepth</c>, model_cutout.fx:357-380). Empty
		/// when the compiled variant carries no <c>CutOutShadow</c> technique.
		/// </summary>
		public required List<CutoutPass> ShadowPasses { get; init; }

		public required Dictionary<ShippedModelVariant1800, ShippedModelMesh1800> Tables { get; init; }
		public required ID3D12Resource Vertices { get; init; }
		public required ID3D12Resource Indices { get; init; }
		public required uint Stride { get; init; }
		public required uint IndexCount { get; init; }
		public int FirstInstance { get; set; }
	}

	private readonly List<CutoutGpu> _cutouts = [];
	private readonly Dictionary<string, ShippedModelVariant1800> _cutoutVariants = new(StringComparer.OrdinalIgnoreCase);
	private ID3D12DescriptorHeap? _cutoutHeap;
	private ID3D12Resource? _cutoutMaterials;
	private ID3D12Resource? _cutoutInstances;
	private int _cutoutCapacity;
	private bool _cutoutGlobalsWritten;
	private double _cutoutLogTime = -10;
	private double _cutoutShadowLogTime = -10;

	/// <summary>
	/// A 256-byte zero block bound as every CBV of the shadow draw's global table. The shipped
	/// <c>CutOutShadow</c> vertex shader reads <c>cbShadowPartition.cCurrentCascade</c> (b7), whose value
	/// is 0 for the viewer's single partition; the other global CBVs are never read by the mark/clear
	/// shaders, so a valid zero view is enough (a null CBV while the table is bound is not used).
	/// </summary>
	private ID3D12Resource? _cutoutShadowZero;

	/// <summary>Descriptor slot where the shadow draw's global table starts (before the material tables).</summary>
	private int _cutoutShadowGlobalBase = -1;

	private void CreateCutoutVolumes(PropScene props)
	{
		if (props.CutoutVolumes.Count == 0)
		{
			return;
		}
		int placements = props.CutoutVolumes.Sum(volume => volume.Instances.Count);
		if ((ShippedArchive ?? _shippedSource) is not { } source || !_renderPath.Has(RenderPathCapability.ShippedEffectPropPaths))
		{
			Log.NotFound("NF-CUTOUT", "cutout.source", $"cutout: {props.CutoutVolumes.Count} cutout volume(s) ({placements} placement(s)), but this session has no shipped effect source; terrain and water are not cut");
			return;
		}
		using IDisposable timer = Log.Time("init.cutout");
		Dictionary<string, FxoFamily> families = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, int> refused = new(StringComparer.Ordinal);
		string? firstRefused = null;
		List<(CutoutVolume Volume, List<CutoutPass> Passes, List<CutoutPass> ShadowPasses)> accepted = [];
		foreach (CutoutVolume volume in props.CutoutVolumes)
		{
			IReadOnlyDictionary<string, string> fields = volume.Material.CutoutFields!;
			string? reason = null;
			string? effectPath = CutoutEffect(volume.Material.ShaderId);
			if (effectPath == null || !source.TryFind(effectPath, out _))
			{
				reason = $"ShaderID {volume.Material.ShaderId?.ToString() ?? "absent"} names no shipped cutout effect";
			}
			else if (volume.Mesh.RawVertices == null || !fields.TryGetValue("VertexFormat", out string? format))
			{
				reason = "no shipped vertex block or <VertexFormat>";
			}
			else if (volume.Instances.Count == 0)
			{
				reason = "no placement instance";
			}
			else
			{
				if (!families.TryGetValue(effectPath, out FxoFamily? family))
				{
					string hash2 = Convert.ToHexString(MD5.HashData(source.Read(effectPath)));
					family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globals => ShippedGlobalsMatch(globals, _msaaSamples));
					families[effectPath] = family;
					Console.WriteLine($"shipped  cutout {Path.GetFileName(effectPath)}: {family.Variants} local define set(s) for this device, vocabulary {string.Join(' ', family.Vocabulary.Order(StringComparer.Ordinal))}");
				}
				HashSet<string> locals = ShippedModelLocals(source, effectPath, family, fields);
				string? path = family.Find(locals);
				if (path == null)
				{
					reason = $"no shipped {Path.GetFileName(effectPath)} variant for [{string.Join(' ', locals.Order(StringComparer.Ordinal))}]";
				}
				else
				{
					try
					{
						if (ShippedPipelines.InputLayout(format).Sum(element => element.Format == Format.R16G16B16A16_Float ? 8 : element.Format == Format.R16G16_Float || element.Format == Format.R8G8B8A8_UNorm ? 4 : 0) != volume.Mesh.RawStride)
						{
							reason = $"<VertexFormat> {format} does not sum to the mesh's stride {volume.Mesh.RawStride}";
						}
						else
						{
							(List<CutoutPass> passes, List<CutoutPass> shadowPasses) = CutoutPasses(source, effectPath, path, format);
							accepted.Add((volume, passes, shadowPasses));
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
				refused[reason] = refused.GetValueOrDefault(reason) + volume.Instances.Count;
				firstRefused ??= $"{volume.ConfigPath} {volume.MeshPath} ({reason})";
			}
		}
		foreach ((string reason, int count) in refused)
		{
			Log.NotFound("NF-CUTOUT", "cutout.variant:" + reason, $"cutout: {count} cutout placement(s) do not cut terrain/water - {reason}; first: {firstRefused}");
		}
		if (accepted.Count == 0)
		{
			return;
		}

		// Heap: the colour pass' per-frame global tables, then (when the compiled variants carry
		// CutOutShadow) a second per-frame global table for the shadow draw whose t0 is null - the shadow
		// map cannot be bound as an SRV while it is the pass' DSV - then the material tables.
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		bool hasShadowPasses = accepted.Any(item => item.ShadowPasses.Count > 0);
		int shadowGlobalBase = hasShadowPasses ? ShippedGlobalSlots * FrameCount : -1;
		int materialBase = ShippedGlobalSlots * FrameCount + (hasShadowPasses ? ShippedGlobalSlots * FrameCount : 0);
		int blocks = 0, materialSlots = 0;
		foreach ((_, List<CutoutPass> passes, _) in accepted)
		{
			foreach (ShippedModelVariant1800 variant in passes.Select(pass => pass.Variant).Distinct())
			{
				materialSlots += ShippedModelTableSlots(variant, ShippedModelTableKind.Material);
				blocks += 2;
			}
		}
		_cutoutHeap = CreateShaderVisibleSrvHeap(materialBase + materialSlots);
		CpuDescriptorHandle start = _cutoutHeap.GetCPUDescriptorHandleForHeapStart();
		_cutoutMaterials = CreateUploadBuffer((ulong)(Math.Max(1, blocks) * ShippedModelBlockBytes));
		Span<byte> materialData = _cutoutMaterials.Map<byte>(0, Math.Max(1, blocks) * ShippedModelBlockBytes);
		materialData.Clear();
		int cursor = materialBase, block = 0, instanceCursor = 0;
		HashSet<string> unwritten = new(StringComparer.Ordinal);
		foreach ((CutoutVolume volume, List<CutoutPass> passes, List<CutoutPass> shadowPasses) in accepted)
		{
			IReadOnlyDictionary<string, string> fields = volume.Material.CutoutFields!;
			Dictionary<ShippedModelVariant1800, ShippedModelMesh1800> tables = [];
			foreach (ShippedModelVariant1800 variant in passes.Select(pass => pass.Variant).Distinct())
			{
				Dictionary<int, int> parameterTables = [];
				int nextBlock = 0;
				for (int p = 0; p < variant.Technique.Parameters.Count; p++)
				{
					FxoRootParameter parameter = variant.Technique.Parameters[p];
					if (ModelWaterKind(parameter) != ShippedModelTableKind.Material)
					{
						continue;
					}
					parameterTables[p] = cursor;
					foreach (FxoDescriptorRange range in parameter.Ranges)
					{
						for (uint i = 0; i < range.Count; i++)
						{
							string kind = RangeClass(range.Type);
							string? name = NameFor(variant.Names, parameter.Visibility, kind, range.Space, range.BaseRegister + i);
							CpuDescriptorHandle handle = Handle(start, increment, cursor++);
							ulong address = _cutoutMaterials.GPUVirtualAddress + (ulong)((block + Math.Min(nextBlock, 1)) * ShippedModelBlockBytes);
							if (kind == "cbv")
							{
								if (name != null && variant.Buffers.TryGetValue(name, out DxbcShader.ConstantBuffer? layout) && nextBlock < 2)
								{
									WriteModelWaterBlock(materialData.Slice((block + nextBlock) * ShippedModelBlockBytes, ShippedModelBlockBytes), layout, fields, unwritten, MaterialSchemaFor(source, passes.First(pass => pass.Variant == variant).EffectPath));
									nextBlock++;
								}
								else if (name != null)
								{
									Log.Omission("RO-CUTOUT", "cutout.cbv:" + name, $"cutout: constant block {name} of {Path.GetFileName(variant.Path)} is not written by the cutout pass; it reads zeros");
								}
								_device.CreateConstantBufferView(new ConstantBufferViewDescription(address, ShippedModelBlockBytes), handle);
								continue;
							}
							if (name != null)
							{
								Log.Omission("RO-CUTOUT", "cutout.srv:" + name, $"cutout: material view {name} of {Path.GetFileName(variant.Path)} is bound as a null view (a cutout MATERIAL declares no texture)");
							}
							WriteNullTexture2DSrv(handle);
						}
					}
				}
				block += 2;
				tables[variant] = new ShippedModelMesh1800 { Variant = variant, MaterialTables = parameterTables, VertexBuffers = [], Stride = (uint)volume.Mesh.RawStride };
			}
			byte[] indexBytes = new byte[volume.Mesh.Indices.Length * 4];
			Buffer.BlockCopy(volume.Mesh.Indices, 0, indexBytes, 0, indexBytes.Length);
			_cutouts.Add(new CutoutGpu
			{
				Volume = volume,
				Passes = passes,
				ShadowPasses = shadowPasses,
				Tables = tables,
				Vertices = _staticUploads!.Create(volume.Mesh.RawVertices!),
				Indices = _staticUploads.Create(indexBytes),
				Stride = (uint)volume.Mesh.RawStride,
				IndexCount = (uint)volume.Mesh.Indices.Length,
				FirstInstance = instanceCursor,
			});
			instanceCursor += volume.Instances.Count;
			IslandPropInstance firstPlacement = volume.Instances[0];
			Console.WriteLine(System.FormattableString.Invariant($"shipped  cutout volume {volume.MeshPath} ({volume.ConfigPath}): ShaderID {volume.Material.ShaderId}, CUT_OUT_TERRAIN {(volume.Material.CutOutTerrain ? 1 : 0)}, CUT_OUT_WATER {(volume.Material.CutOutWater ? 1 : 0)}, {passes.Count} pass(es), {volume.Instances.Count} placement(s), first at ({firstPlacement.Position.X:0.##}, {firstPlacement.Position.Y:0.##}, {firstPlacement.Position.Z:0.##})"));
		}
		_cutoutMaterials.Unmap(0, null);
		foreach (string name in unwritten)
		{
			Log.NotFound("NF-CUTOUT", "cutout.constant:" + name, $"cutout: material constant {name} is declared by the compiled variant but at least one cutout MATERIAL of this scene does not carry the field; neither that material nor the compiled variant's RDEF default table carries a value, so it stays 0");
		}
		_cutoutCapacity = Math.Max(1, instanceCursor);
		_cutoutInstances = CreateUploadBuffer((ulong)(_cutoutCapacity * (ShippedModelMatrixBytes + ShippedModelInstanceBytes) * FrameCount));
		EnsureShippedFrameResources(_cutoutVariants.Values.First().Buffers);
		WriteCutoutInstances();
		if (hasShadowPasses)
		{
			_cutoutShadowGlobalBase = shadowGlobalBase;
			_cutoutShadowZero = CreateUploadBuffer(256);
			_cutoutShadowZero.Map<byte>(0, 256).Clear();
			_cutoutShadowZero.Unmap(0, null);
			WriteCutoutShadowGlobals(start, increment);
		}

		Log.Info("cutout.drawn", $"shipped  cutout: {_cutouts.Count} cutout volume(s), {instanceCursor} placement(s) drawn with technique CutOut ({_cutoutVariants.Count} pass variant(s)) between the terrain depth pre-pass and the terrain shading; {props.CutoutVolumes.Count - _cutouts.Count} volume(s) refused");
		if (hasShadowPasses)
		{
			Console.WriteLine($"shipped  cutout: {_cutouts.Count(v => v.ShadowPasses.Count > 0)} volume(s) run technique CutOutShadow into the shadow map - p0 marks the cut-out stencil bit where the volume passes the shadow depth test, p1 writes depth 1 there (model_cutout.fx:357-380, sbCutOutMarkStencil/sbCutOutClearDepth)");
			Log.Omission("RO-CUTOUT", "cutout.shadow.bias", "cutout shadow: the shipped SHADOW_Z_BIAS -0.002 (model_cutout.fx:79) is applied by vsObj2ShadowEx in the engine's normalised partition-depth units; the viewer's ShadowInformation record maps the raw ortho depth (0..1 over 1..800 m), so the same -0.002 is 0.002 of 799 m rather than of the partition's own depth range - a scale difference on the mark pass only (the clear pass writes depth 1)");
		}
		else
		{
			Log.Omission("RO-CUTOUT", "cutout.shadow", "cutout: no compiled variant carries a CutOutShadow technique, so the shadow map still sees uncut terrain");
		}
		Log.Omission("RO-CUTOUT", "cutout.instance", "cutout: cModelInstanceDataBuffer x = placement colour as ARGB4444, y = packed object Y (6.9 fixed point, model_base.fxh:207-213) with NoTerrainAdapt 0, z = 0; the engine's CModelConfig::m_ModelConstant producer is not traced");
		Log.Omission("RO-CUTOUT", "cutout.order", "cutout: the passes run per volume (p0 then p1, technique pass loop per draw); whether the engine loops passes per draw or per batch is not traced. Streets and decals are not in the viewer's depth pre-pass");
		Log.Omission("RO-CUTOUT", "cutout.target", "cutout: technique CutOut declares RenderTarget RTT_NORMALS; both passes have ColorWriteEnable 0, so the viewer binds no colour target (no pixel differs)");
	}

	/// <summary>
	/// The compiled <c>CutOut</c> and <c>CutOutShadow</c> techniques of one variant. <c>CutOut</c> writes
	/// the frame depth/stencil between the terrain pre-pass and shading; <c>CutOutShadow</c> runs the same
	/// mark/clear into the shadow map (model_cutout.fx:357-380). Both techniques share one root parameter
	/// layout on every shipped container (global table, per-context CBV, two root SRVs - verified with
	/// <c>SequenceCore --fxo-family</c>), so the material tables built for <c>CutOut</c> index the shadow
	/// technique's parameters too. The shadow PSO uses <see cref="ShadowPass.MapFormat"/> single-sampled.
	/// </summary>
	private (List<CutoutPass> Passes, List<CutoutPass> ShadowPasses) CutoutPasses(ArchiveGameDataSource source, string effectPath, string path, string vertexFormat)
	{
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoTechnique technique = document.Techniques.First(item => item.Name == "CutOut");
		if (technique.Parameters.Any(parameter => ModelWaterKind(parameter) == ShippedModelTableKind.Pixel))
		{
			throw new InvalidDataException($"{Path.GetFileName(path)} CutOut declares a per-frame input table the cutout pass does not fill");
		}
		List<CutoutPass> passes = [];
		for (int index = 0; index < technique.Passes.Count; index++)
		{
			string key = path + "|" + vertexFormat + "|" + index;
			if (!_cutoutVariants.TryGetValue(key, out ShippedModelVariant1800? variant))
			{
				variant = BuildCutoutVariant(document, effect, technique, technique.Passes[index], path, vertexFormat, key, FrameDepthFormat, _msaaSamples, "CutOut", index);
			}
			passes.Add(new CutoutPass { Variant = variant, Name = "p" + index, EffectPath = effectPath });
		}

		List<CutoutPass> shadowPasses = [];
		FxoTechnique? shadow = document.Techniques.FirstOrDefault(item => item.Name == "CutOutShadow");
		if (shadow == null)
		{
			return (passes, shadowPasses);
		}
		if (shadow.Parameters.Count != technique.Parameters.Count)
		{
			Log.NotFound("NF-CUTOUT", "cutout.shadow.params", $"cutout: {Path.GetFileName(path)} CutOutShadow declares {shadow.Parameters.Count} root parameter(s) against CutOut's {technique.Parameters.Count}; a shared material-table index would be wrong, so the shadow cut-out is not drawn");
			return (passes, shadowPasses);
		}
		for (int index = 0; index < shadow.Passes.Count; index++)
		{
			string key = path + "|shadow|" + vertexFormat + "|" + index;
			if (!_cutoutVariants.TryGetValue(key, out ShippedModelVariant1800? variant))
			{
				variant = BuildCutoutVariant(document, effect, shadow, shadow.Passes[index], path, vertexFormat, key, ShadowPass.MapFormat, 1, "CutOutShadow", index);
			}
			shadowPasses.Add(new CutoutPass { Variant = variant, Name = "s" + index, EffectPath = effectPath });
		}
		return (passes, shadowPasses);
	}

	/// <summary>One technique pass' PSO, root signature, RDEF names and constant-buffer layouts.</summary>
	private ShippedModelVariant1800 BuildCutoutVariant(
		FxoDocument document,
		FxoEffectFile effect,
		FxoTechnique technique,
		FxoPass pass,
		string path,
		string vertexFormat,
		string key,
		Format depthFormat,
		int samples,
		string techniqueName,
		int index)
	{
		ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
		GraphicsPipelineStateDescription description = ShippedPipelines.Pipeline(document, effect, pass, 0, root, ShippedPipelines.InputLayout(vertexFormat), [], depthFormat, samples);
		ID3D12PipelineState pipeline = _device.CreateGraphicsPipelineState(description);
		ShippedPipelines.PipelineState state = ShippedPipelines.ApplyStates(document.RenderStates[pass.StateBlocks[0]]);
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
		DepthStencilDescription ds = description.DepthStencilState;
		Console.WriteLine($"shipped  cutout: {Path.GetFileName(path)} [{string.Join(' ', document.LocalDefines)}] {techniqueName} p{index} {pass.VertexShader}/{pass.PixelShader} block {pass.StateBlocks[0]}: depth {ds.DepthEnable}/{ds.DepthFunc}/{ds.DepthWriteMask}, stencil {ds.StencilEnable} read 0x{ds.StencilReadMask:x2} write 0x{ds.StencilWriteMask:x2} front {ds.FrontFace.StencilFunc}/{ds.FrontFace.StencilPassOp} back {ds.BackFace.StencilFunc}/{ds.BackFace.StencilPassOp} ref {state.StencilRef?.ToString() ?? "none"}, cull {description.RasterizerState.CullMode}, write mask 0x{state.WriteMask:x}; root params {technique.Parameters.Count}");
		ShippedModelVariant1800 variant = new() { Path = path, Root = root, Pipeline = pipeline, Technique = technique, Names = names, Buffers = buffers, StencilRef = state.StencilRef ?? 0 };
		_cutoutVariants[key] = variant;
		return variant;
	}

	/// <summary>
	/// Fills the shadow draw's per-frame global tables. Every CBV points at the 256-byte zero block -
	/// the only field the CutOutShadow VS reads from <c>cbShadowPartition</c> is
	/// <c>cCurrentCascade</c>, which is 0 for the viewer's single partition; t0 is null because the
	/// shadow map is the pass' DSV and cannot be bound as an SRV at the same time; t1 is this frame's
	/// ShadowInformation record (functions_shadow.fxh:32, t1); the UAV slot stays null.
	/// </summary>
	private void WriteCutoutShadowGlobals(CpuDescriptorHandle start, uint increment)
	{
		for (int frame = 0; frame < FrameCount; frame++)
		{
			int baseSlot = _cutoutShadowGlobalBase + (frame * ShippedGlobalSlots);
			for (int slot = 0; slot < ShippedGlobalSlots; slot++)
			{
				WriteNullTexture2DSrv(Handle(start, increment, baseSlot + slot));
			}
			for (int cbv = 0; cbv < ShippedGlobalCbvs; cbv++)
			{
				_device.CreateConstantBufferView(new ConstantBufferViewDescription(_cutoutShadowZero!.GPUVirtualAddress, 256), Handle(start, increment, baseSlot + cbv));
			}
			_device.CreateSrvNoted(_shippedShadowInformation!, new ShaderResourceViewDescription
			{
				Format = Format.Unknown,
				ViewDimension = ShaderResourceViewDimension.Buffer,
				Shader4ComponentMapping = ShaderComponentMapping.Default,
				Buffer = new BufferShaderResourceView { FirstElement = (ulong)frame, NumElements = 1, StructureByteStride = 128 },
			}, Handle(start, increment, baseSlot + ShippedGlobalCbvs + 1));
		}
	}

	/// <summary>
	/// Rewrites this frame's ShadowInformation record before the shadow cut-out draw. The record is the
	/// same one the surface shaders use (<see cref="WriteShippedShadowInformation"/>); the shadow pass
	/// runs before the shipped model passes write it for the frame, so the cut-out draw cannot rely on
	/// that later write.
	/// </summary>
	private void WriteCutoutShadowInformationForShadow()
	{
		if (_shippedShadowInformation == null)
		{
			return;
		}
		Span<float> information = _shippedShadowInformation.Map<float>(0, 32 * FrameCount);
		WriteShippedShadowInformation(information.Slice(_frameIndex * 32, 32));
		_shippedShadowInformation.Unmap(0, null);
	}

	/// <summary>
	/// Technique <c>CutOutShadow</c> into the current shadow map, after the terrain casters and before the props (the engine's pre-pass order).
	/// p0 marks the cut-out stencil bit where the volume passes the shadow depth test; p1 writes depth 1
	/// where that bit is set, so the terrain inside the cut-out no longer occludes (model_cutout.fx:357-380).
	/// The shadow pass' DSV, viewport and scissor are already set; this only binds the shipped variant's
	/// root signature, material tables and the shadow global table.
	/// </summary>
	private void DrawCutoutShadows()
	{
		if (_cutoutShadowGlobalBase < 0 || _cutoutHeap == null || _cutoutInstances == null)
		{
			return;
		}
		if (ShippedDiag("nocutoutshadow"))
		{
			Console.WriteLine("debug    ISLAND_SHIPPED_DIAG=nocutoutshadow: technique CutOutShadow is skipped, so the shadow map keeps the uncut terrain (A/B arm)");
			return;
		}
		WriteCutoutShadowInformationForShadow();
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle gpu = _cutoutHeap.GetGPUDescriptorHandleForHeapStart();
		GpuDescriptorHandle shadowGlobals = gpu;
		shadowGlobals.Ptr += (ulong)(increment * (uint)_cutoutShadowGlobalBase);
		int frame = _frameIndex;
		int matrixRegion = _cutoutCapacity * ShippedModelMatrixBytes;
		int frameBytes = matrixRegion + (_cutoutCapacity * ShippedModelInstanceBytes);
		ulong matrices = _cutoutInstances.GPUVirtualAddress + (ulong)(frame * frameBytes);
		ulong constants = matrices + (ulong)matrixRegion;
		_commandList.SetDescriptorHeaps(_cutoutHeap);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		int draws = 0;
		foreach (CutoutGpu cutout in _cutouts)
		{
			if (cutout.ShadowPasses.Count == 0)
			{
				continue;
			}
			// The material tables were built from the colour technique; the two techniques declare the
			// same root parameters, so this index is the shadow technique's too.
			ShippedModelVariant1800 tableKey = cutout.Passes[0].Variant;
			_commandList.IASetVertexBuffers(0, new VertexBufferView(cutout.Vertices.GPUVirtualAddress, (uint)cutout.Vertices.Description.Width, cutout.Stride));
			_commandList.IASetIndexBuffer(cutout.Indices.GPUVirtualAddress, cutout.IndexCount * 4, Format.R32_UInt);
			foreach (CutoutPass pass in cutout.ShadowPasses)
			{
				_commandList.SetGraphicsRootSignature(pass.Variant.Root);
				_commandList.SetPipelineState(pass.Variant.Pipeline);
				_commandList.OMSetStencilRef(pass.Variant.StencilRef);
				BindModelWaterRoot(pass.Variant, cutout.Tables[tableKey], (uint)cutout.FirstInstance, gpu, increment, frame, 0, matrices, constants, 0, shadowGlobals);
				FrameStats.CountIndexedDraw(cutout.IndexCount, (uint)cutout.Volume.Instances.Count);
				_commandList.DrawIndexedInstanced(cutout.IndexCount, (uint)cutout.Volume.Instances.Count, 0, 0, 0);
				draws++;
			}
		}
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _cutoutShadowLogTime >= 2.0)
		{
			_cutoutShadowLogTime = now;
			Console.WriteLine($"shipped  cutout shadow: {draws} draw(s) of technique CutOutShadow over {_cutouts.Count(c => c.ShadowPasses.Count > 0)} volume(s) in the shadow map");
		}
	}
	/// <summary>The placements are static: their records are written once into every frame's region.</summary>
	private void WriteCutoutInstances()
	{
		int matrixRegion = _cutoutCapacity * ShippedModelMatrixBytes, frameBytes = matrixRegion + (_cutoutCapacity * ShippedModelInstanceBytes);
		Span<byte> all = _cutoutInstances!.Map<byte>(0, frameBytes * FrameCount);
		for (int frame = 0; frame < FrameCount; frame++)
		{
			Span<byte> data = all.Slice(frame * frameBytes, frameBytes);
			foreach (CutoutGpu cutout in _cutouts)
			{
				for (int n = 0; n < cutout.Volume.Instances.Count; n++)
				{
					IslandPropInstance instance = cutout.Volume.Instances[n];
					int index = cutout.FirstInstance + n;
					Matrix4x4 w = Matrix4x4.CreateScale(instance.Scale.X, instance.Scale.Y, instance.Scale.Z)
						* Matrix4x4.CreateFromQuaternion(instance.Rotation)
						* Matrix4x4.CreateTranslation(instance.Position.X, instance.Position.Y, instance.Position.Z);
					// float4x3 in column-major storage (constants_model.fxh:66-67), the layout DrawShippedModelWater writes.
					Span<float> matrix = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(data.Slice(index * ShippedModelMatrixBytes, ShippedModelMatrixBytes));
					matrix[0] = w.M11; matrix[1] = w.M21; matrix[2] = w.M31; matrix[3] = w.M41;
					matrix[4] = w.M12; matrix[5] = w.M22; matrix[6] = w.M32; matrix[7] = w.M42;
					matrix[8] = w.M13; matrix[9] = w.M23; matrix[10] = w.M33; matrix[11] = w.M43;
					Span<uint> constant = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(data.Slice(matrixRegion + (index * ShippedModelInstanceBytes), ShippedModelInstanceBytes));
					uint Nibble(float value) => (uint)Math.Clamp((int)MathF.Round(value * 15f), 0, 15);
					// model_base.fxh:98-111 GetObjectColor a(15..12) r g b; :207-213 object Y 6.9 fixed point from -4; :197-202 bit 16.
					constant[0] = (Nibble(instance.Color.W) << 12) | (Nibble(instance.Color.X) << 8) | (Nibble(instance.Color.Y) << 4) | Nibble(instance.Color.Z);
					uint packedY = (uint)Math.Clamp((int)((instance.Position.Y + 4f) * 512f), 0, 0x7fff);
					constant[1] = (packedY << 17) | (1u << 16);
					constant[2] = 0;
					constant[3] = (uint)index;
				}
			}
		}
		_cutoutInstances.Unmap(0, null);
	}

	/// <summary>
	/// Technique CutOut for every volume, into the frame depth/stencil only. Runs after the terrain depth pre-pass and before
	/// the terrain shading; leaves the shipped root and heap unbound (the caller rebinds its own).
	/// </summary>
	private bool DrawCutoutVolumes(float aspect, Matrix4x4 viewProjection, CpuDescriptorHandle dsv)
	{
		if (_cutouts.Count == 0 || _cutoutHeap == null || _cutoutInstances == null)
		{
			return false;
		}
		// Diagnostic only (ISLAND_SHIPPED_DIAG=nocutout): skip the pass, for a before/after frame diff.
		if (ShippedDiag("nocutout"))
		{
			return false;
		}
		WriteShippedFrameOnce(aspect, viewProjection);
		if (!_cutoutGlobalsWritten)
		{
			_cutoutGlobalsWritten = true;
			WriteShippedGlobalTables(_cutoutHeap.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: true);
		}
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle gpu = _cutoutHeap.GetGPUDescriptorHandleForHeapStart();
		int frame = _frameIndex;
		int matrixRegion = _cutoutCapacity * ShippedModelMatrixBytes, frameBytes = matrixRegion + (_cutoutCapacity * ShippedModelInstanceBytes);
		ulong matrices = _cutoutInstances.GPUVirtualAddress + (ulong)(frame * frameBytes);
		ulong constants = matrices + (ulong)matrixRegion;
		ulong context = _shippedFrameConstants!.GPUVirtualAddress + (ulong)((frame * _shippedFrameBytes) + 2816);
		_commandList.SetDescriptorHeaps(_cutoutHeap);
		_commandList.OMSetRenderTargets(Array.Empty<CpuDescriptorHandle>(), dsv);
		_commandList.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
		int draws = 0;
		foreach (CutoutGpu cutout in _cutouts)
		{
			_commandList.IASetVertexBuffers(0, new VertexBufferView(cutout.Vertices.GPUVirtualAddress, (uint)cutout.Vertices.Description.Width, cutout.Stride));
			_commandList.IASetIndexBuffer(cutout.Indices.GPUVirtualAddress, cutout.IndexCount * 4, Format.R32_UInt);
			foreach (CutoutPass pass in cutout.Passes)
			{
				ShippedModelVariant1800 variant = pass.Variant;
				_commandList.SetGraphicsRootSignature(variant.Root);
				_commandList.SetPipelineState(variant.Pipeline);
				_commandList.OMSetStencilRef(variant.StencilRef);
				BindModelWaterRoot(variant, cutout.Tables[variant], (uint)cutout.FirstInstance, gpu, increment, frame, 0, matrices, constants, context);
				FrameStats.CountIndexedDraw(cutout.IndexCount, (uint)cutout.Volume.Instances.Count);
				_commandList.DrawIndexedInstanced(cutout.IndexCount, (uint)cutout.Volume.Instances.Count, 0, 0, 0);
				draws++;
			}
		}
		double now = _overlayClock.Elapsed.TotalSeconds;
		if (now - _cutoutLogTime >= 2.0)
		{
			_cutoutLogTime = now;
			Console.WriteLine($"shipped  cutout: {draws} draw(s) of technique CutOut over {_cutouts.Count} volume(s)");
		}
		return true;
	}

	private bool _cutoutViewerTerrainReported;

	private void ReportViewerTerrainCutout()
	{
		if (!_cutoutViewerTerrainReported)
		{
			_cutoutViewerTerrainReported = true;
			Log.Omission("RO-CUTOUT", "cutout.viewerterrain", "cutout: the viewer terrain (ISLAND_SHIPPED_TERRAIN unset) draws colour and depth in one pass, not the engine's depth pre-pass + ZFunc EQUAL shading (terrain.fxh:1990), so the cut terrain's colour stays where nothing later draws; the stencil mark and the depth clear are applied");
		}
	}

	private void DisposeCutoutVolumes()
	{
		foreach (ShippedModelVariant1800 variant in _cutoutVariants.Values)
		{
			variant.Pipeline.Dispose();
			variant.Root.Dispose();
		}
		_cutoutVariants.Clear();
		foreach (CutoutGpu cutout in _cutouts)
		{
			cutout.Vertices.Dispose();
			cutout.Indices.Dispose();
		}
		_cutouts.Clear();
		_cutoutHeap?.Dispose();
		_cutoutMaterials?.Dispose();
		_cutoutInstances?.Dispose();
		_cutoutShadowZero?.Dispose();
		_cutoutShadowZero = null;
		_cutoutShadowGlobalBase = -1;
	}
}
