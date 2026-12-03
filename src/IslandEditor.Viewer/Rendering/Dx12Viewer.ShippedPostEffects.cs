using System.Buffers.Binary;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Vortice.Mathematics;
using IslandEditor.Rendering;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's post-effect chain, run 1:1 from the shipped script: <c>default.pfx</c> (path at <c>0x1451ffff0</c>) executed
/// by a .pfx runner on the game's compiled effects. Decoded 2026-12-02 (Binary Ninja, verified):
/// <list type="bullet">
/// <item>Init <c>sub_141d9e580</c>: <c>PostEffectQuadVB</c> = 6 vertices P3f_T2f (0x78 bytes) from immediates; flag registry
/// <c>sub_141d9f4c0</c> (handles at renderer +0x68.. in bit order).</item>
/// <item>Per frame <c>sub_141ee6030</c> / <c>sub_141ee7980</c>: flags = bits of game state <c>+0x4688</c> (session default
/// <c>0x20</c> = cGodRays, <c>0x141dbb0b2</c>); cbPostEffect mirror: cPostBlur = ambient +0xc0c, cBloomBias =
/// pow(+0xc20, 2.2), cBloomBrightness = pow(+0xc24, 2.2), cUseEyeAdaptation = 1 when eye adaptation ran, cDarkeningFactor 1.</item>
/// <item><c>setTexture(n, x)</c> binds shader texture <c>cTexture{n}</c>; <c>shade(fx, i)</c> runs technique i;
/// <c>g_Result</c> alternates between two result targets of the render-target set <c>[0x1462bc780]</c> (+0x80 / +0x88; the toggle is the post renderer's +0x180, 0x141ee61e7) and the final one is copied
/// out (device vtable +0x140).</item>
/// </list>
/// INFERRED (labelled in the log): the result targets' format (the back buffer's), the scatteringInput texture.
/// </summary>
public sealed partial class Dx12Viewer
{
	private sealed class PostTechnique
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public required FxoTechnique Source { get; init; }
		public required Dictionary<(string Class, int Register, int Space), string> Names { get; init; }
	}

	private sealed class PostTarget
	{
		public required string Name { get; init; }
		public required ID3D12Resource Resource { get; init; }
		public required Format Format { get; init; }
		public required int Width { get; init; }
		public required int Height { get; init; }
		public required int Rtv { get; init; }
		public ResourceStates State { get; set; } = ResourceStates.PixelShaderResource;
	}

	private readonly Dictionary<string, PfxScript?> _pfxScripts = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, (FxoDocument Document, FxoEffectFile Effect, string Path)?> _postEffects = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<(string Effect, int Technique, Format Target), PostTechnique?> _postTechniques = [];
	private readonly Dictionary<string, PostTarget> _postTargets = new(StringComparer.Ordinal);
	private readonly HashSet<string> _postReported = new(StringComparer.Ordinal);
	private ID3D12DescriptorHeap? _postHeap, _postRtvHeap;
	private ID3D12Resource? _postQuad, _postConstants;
	private PostTarget? _postResultA, _postResultB;
	private int _postHeapCursor, _postHeapCapacity, _postRtvCount;
	private int _postSizeW, _postSizeH;
	private bool _postReady;

	/// <summary>The default.pfx path from the exe (the post renderer's script, sub_141d9f4c0).</summary>
	private static string DefaultPfxPath => EngineShaderPath(0x1451ffff0, "DefaultPostEffectScript");

	private PfxScript? LoadPfx(string path)
	{
		if (_pfxScripts.TryGetValue(path, out PfxScript? cached))
		{
			return cached;
		}
		PfxScript? script = null;
		if (ShippedArchive is { } source && source.TryFind(path, out _))
		{
			try
			{
				script = PfxScript.Parse(path, Encoding.Latin1.GetString(source.Read(path)));
			}
			catch (FormatException ex)
			{
				Log.NotFound("NF-POST", "post.pfx.parse." + path, $"post: {path} could not be parsed ({ex.Message}); it does not run");
			}
		}
		else
		{
			Log.NotFound("NF-POST", "post.pfx.missing." + path, $"post: the game archive ships no {path}; it does not run");
		}
		_pfxScripts[path] = script;
		return script;
	}

	/// <summary>Creates the quad, heaps and the cbPostEffect block once; the targets follow the output size.</summary>
	private bool EnsurePostResources()
	{
		if (_postReady && _postSizeW == _width && _postSizeH == _height)
		{
			return true;
		}
		if (_postQuad == null)
		{
			// PostEffectQuadVB (sub_141d9e580): (-1,1)(0,0) (1,1)(1,0) (1,-1)(1,1) (-1,-1)(0,1) (-1,1)(0,0) (1,-1)(1,1), z 0.
			// The corners are the immediates 0xbf800000 / 0x3f800000 that function builds the buffer from.
			float[] quad = [-1, 1, 0, 0, 0, 1, 1, 0, 1, 0, 1, -1, 0, 1, 1, -1, -1, 0, 0, 1, -1, 1, 0, 0, 0, 1, -1, 0, 1, 1];
			_postQuad = CreateUploadBuffer((ulong)(quad.Length * 4));
			quad.AsSpan().CopyTo(_postQuad.Map<float>(0, quad.Length));
			_postQuad.Unmap(0, null);
			_postConstants = CreateUploadBuffer((ulong)(ShippedPostConstantBytes * FrameCount));
			_postHeapCapacity = (ShippedGlobalSlots * FrameCount) + 4096;
			_postHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView, (uint)_postHeapCapacity, DescriptorHeapFlags.ShaderVisible);
			_postRtvHeap = DescriptorHeapFactory.Create(_device, DescriptorHeapType.RenderTargetView, 64, DescriptorHeapFlags.None);
			WriteShippedGlobalTables(_postHeap.GetCPUDescriptorHandleForHeapStart(), ShippedGlobalSlots * FrameCount, terrain: false);
		}
		foreach (PostTarget target in _postTargets.Values)
		{
			target.Resource.Dispose();
		}
		_postTargets.Clear();
		_postResultA?.Resource.Dispose();
		_postResultB?.Resource.Dispose();
		_postRtvCount = 0;
		_postSizeW = _width;
		_postSizeH = _height;
		// INFERRED: the result targets ([0x1462bc780]+0x80/+0x88, verified 0x141ee61f0/0x141ee61f9) take the back buffer's format and size;
		// their creator is not decoded. The final copy (device vtbl +0x140, 0x141ee65b7..) writes into [0x1462bc780]+0x80, or +0x388 when set.
		_postResultA = CreatePostTarget("g_Result#0", _width, _height, Format.B8G8R8A8_UNorm);
		_postResultB = CreatePostTarget("g_Result#1", _width, _height, Format.B8G8R8A8_UNorm);
		_postReady = true;
		return true;
	}

	/// <summary>One root-CBV block: D3D12_CONSTANT_BUFFER_DATA_PLACEMENT_ALIGNMENT (an API rule, not an engine value).</summary>
	private static int ShippedPostConstantBytes => (int)D3D12.ConstantBufferDataPlacementAlignment;

	private PostTarget CreatePostTarget(string name, int width, int height, Format format)
	{
		ID3D12Resource resource = _device.CreateCommittedResource(new HeapProperties(HeapType.Default), HeapFlags.None,
			ResourceDescription.Texture2D(format, (uint)Math.Max(1, width), (uint)Math.Max(1, height), 1, 1, 1, 0, ResourceFlags.AllowRenderTarget),
			ResourceStates.PixelShaderResource, new ClearValue(format, new Color4(0, 0, 0, 0)));
		resource.Name = "post " + name;
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		CpuDescriptorHandle rtv = _postRtvHeap!.GetCPUDescriptorHandleForHeapStart();
		rtv.Ptr += (nuint)(rtvIncrement * (uint)_postRtvCount);
		_device.CreateRenderTargetView(resource, null, rtv);
		return new PostTarget { Name = name, Resource = resource, Format = format, Width = width, Height = height, Rtv = _postRtvCount++ };
	}

	private static Format PfxFormat(string name) => name switch
	{
		"RF_R11G11B10F" => Format.R11G11B10_Float,
		"RF_R8G8B8A8" => Format.R8G8B8A8_UNorm,
		"RF_R16G16F" => Format.R16G16_Float,
		"RF_R16G16B16A16F" => Format.R16G16B16A16_Float,
		"RF_R32F" => Format.R32_Float,
		_ => Format.Unknown,
	};

	private PostTechnique? PostTechniqueFor(string effectPath, int index, Format target)
	{
		if (_postTechniques.TryGetValue((effectPath, index, target), out PostTechnique? cached))
		{
			return cached;
		}
		PostTechnique? result = null;
		if (!_postEffects.TryGetValue(effectPath, out var loaded))
		{
			loaded = ShippedArchive is { } source ? LoadSingleVariant(source, effectPath) : null;
			_postEffects[effectPath] = loaded;
		}
		if (loaded is { } effect && index >= 0 && index < effect.Document.Techniques.Count)
		{
			FxoTechnique technique = effect.Document.Techniques[index];
			FxoPass pass = technique.Passes[0];
			ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(effect.Document, technique));
			Dictionary<(string, int, int), string> names = [];
			foreach (string entry in new[] { pass.VertexShader, pass.PixelShader })
			{
				if (string.IsNullOrEmpty(entry) || effect.Effect.Find(entry)?.Dxbc is not { } dxbc)
				{
					continue;
				}
				foreach (DxbcShader.Binding binding in DxbcShader.ReadBindings(dxbc).Bindings)
				{
					for (int i = 0; i < Math.Max(1, binding.BindCount); i++)
					{
						names.TryAdd((KindClass(binding.Kind), binding.BindPoint + i, binding.Space), binding.Name);
					}
				}
			}
			byte[] vs = effect.Effect.Find(pass.VertexShader)!.Dxbc!;
			GraphicsPipelineStateDescription description = ShippedPipelines.Pipeline(effect.Document, effect.Effect, pass, 0, root, InputLayoutFromSignature(vs), target, Format.Unknown, 1);
			if (PostTraceEnabled)
			{
				foreach ((string stage, string entry) in new[] { ("vs", pass.VertexShader), ("ps", pass.PixelShader) })
				{
					if (string.IsNullOrEmpty(entry) || effect.Effect.Find(entry)?.Dxbc is not { } code)
					{
						continue;
					}
					var read = DxbcShader.ReadBindings(code);
					Console.WriteLine($"posttrace rdef {technique.Name} {stage} {entry}: bindings {string.Join(" ", read.Bindings.Select(b => $"{b.Name}({b.Kind} r{b.BindPoint} s{b.Space})"))}; cbuffers {string.Join(" | ", read.Buffers.Select(cb => $"{cb.Name}[{cb.Size}]: {string.Join(" ", (cb.Variables ?? []).Select(v => $"{v.Name}@{v.Offset}"))}"))}");
				}
				var rt0 = description.BlendState.RenderTarget[0];
				string layout = string.Join(" ", (description.InputLayout?.Elements ?? []).Select(e => $"{e.SemanticName}{e.SemanticIndex}:{e.Format}@{e.AlignedByteOffset}"));
				Console.WriteLine($"posttrace pso {technique.Name}: rootFlags {ShippedPipelines.RootSignature(effect.Document, technique).Flags}; blend {rt0.BlendEnable} {rt0.SourceBlend}/{rt0.DestinationBlend} writeMask {rt0.RenderTargetWriteMask}; cull {description.RasterizerState.CullMode} fill {description.RasterizerState.FillMode} frontCCW {description.RasterizerState.FrontCounterClockwise}; depth {description.DepthStencilState.DepthEnable} {description.DepthStencilState.DepthFunc} stencil {description.DepthStencilState.StencilEnable}; dsv {description.DepthStencilFormat}; rt {description.RenderTargetFormats[0]}; topology {description.PrimitiveTopologyType}; samples {description.SampleDescription.Count}; mask 0x{description.SampleMask:x}; layout {layout}");
			}
			try
			{
				result = new PostTechnique { Root = root, Pipeline = _device.CreateGraphicsPipelineState(description), Source = technique, Names = names };
			}
			catch (SharpGen.Runtime.SharpGenException ex)
			{
				root.Dispose();
				Log.NotFound("NF-POST", "post.pso." + effectPath + index, $"post: {Path.GetFileName(effect.Path)} technique {index} {technique.Name} pipeline was rejected ({ex.ResultCode}); the shade does not run");
				_postTechniques[(effectPath, index, target)] = null;
				return null;
			}
			if (_postReported.Add("tech:" + effectPath + index))
			{
				Console.WriteLine($"post     {Path.GetFileName(effect.Path)} technique {index} {technique.Name} -> {target}");
			}
		}
		else if (_postReported.Add("tech-missing:" + effectPath + index))
		{
			Log.NotFound("NF-POST", "post.technique." + effectPath + index, $"post: {effectPath} technique {index} is not in a shipped variant for this device; the shade does not run");
		}
		_postTechniques[(effectPath, index, target)] = result;
		return result;
	}

	/// <summary>cbPostEffect, written by the RDEF names (the engine mirror at renderer +0x50, sub_141ee6030 / sub_141ee7980).</summary>
	private ulong WritePostConstants(PostTechnique technique, uint mask)
	{
		byte[] block = new byte[ShippedPostConstantBytes];
		float gamma = EngineConstant.Float(0x14550da78, "BloomGammaExponent") /* movss xmm6 at 0x141ee60c8, both powf calls */;
		void F(string name, float value)
		{
			if (ShippedPostVariable(technique, name) is { } offset)
			{
				BinaryPrimitives.WriteSingleLittleEndian(block.AsSpan(offset), value);
			}
		}
		void I(string name, int value)
		{
			if (ShippedPostVariable(technique, name) is { } offset)
			{
				BinaryPrimitives.WriteInt32LittleEndian(block.AsSpan(offset), value);
			}
		}
		F("cPostBlur", _post.PostBlur);
		F("cBloomBias", MathF.Pow(_post.BloomBias, gamma));
		F("cBloomBrightness", MathF.Pow(_post.BloomBrightness, gamma));
		I("cUseEyeAdaptation", EyeAdaptationMultiply && !_eye.Failed ? 1 : 0);
		F("cDarkeningFactor", CDarkeningFactor);
		I("cUsedLUTTextures", (mask & (1u << 10)) != 0 && _colorGradingLut != null ? 1 : 0);
		F("cLUTWeights", 1f);
		block.CopyTo(_postConstants!.Map<byte>(0, ShippedPostConstantBytes * FrameCount).Slice((int)_frameIndex * ShippedPostConstantBytes, ShippedPostConstantBytes));
		_postConstants.Unmap(0, null);
		return _postConstants.GPUVirtualAddress + (ulong)((int)_frameIndex * ShippedPostConstantBytes);
	}

	private int? ShippedPostVariable(PostTechnique technique, string name)
	{
		if (_postCbLayout == null && _postEffects.Values.FirstOrDefault(e => e != null) is { } any)
		{
			foreach (FxoPass pass in any.Document.Techniques.SelectMany(t => t.Passes))
			{
				foreach (string entry in new[] { pass.VertexShader, pass.PixelShader })
				{
					if (!string.IsNullOrEmpty(entry) && any.Effect.Find(entry)?.Dxbc is { } dxbc
						&& DxbcShader.ReadBindings(dxbc).Buffers.FirstOrDefault(b => b.Name == "cbPostEffect") is { } cb)
					{
						_postCbLayout = cb;
						break;
					}
				}
				if (_postCbLayout != null)
				{
					break;
				}
			}
		}
		return _postCbLayout?.Variables?.FirstOrDefault(v => v.Name == name)?.Offset;
	}

	private DxbcShader.ConstantBuffer? _postCbLayout;

	/// <summary>Runs default.pfx into the back buffer. False when the script or its effects are not available (reported).</summary>
	private bool _godRaysRuleReported;

	private bool DrawShippedPostEffects()
	{
		if (_sceneColor == null || DefaultPfxPath is not { Length: > 0 } path || LoadPfx(path) is not { } script || !EnsurePostResources())
		{
			return false;
		}
		// Flags: the session's post-effect mask (default 0x20, sub_141dbaf40); the viewer runs no gameplay command that changes it.
		uint mask = (uint)(EngineConstant.Immediate(0x141dbb0b1, "48C78688460000", 4, "SessionPostEffectMask") ?? 0);
		string[] flagOrder = ["cBlur", "cDof", "cLensFlare", "cMotionBlur", "cColorize", "cGodRays", "cWorldEnd", "cSnowDrift", "cRadialBlur", "cVignette", "cColorGrade", "cFishEye", "cDebugView", "cOverdrawVisualize", "cMirage", "cPostGuiRadialBlur"];
		Dictionary<string, bool> flags = new(StringComparer.Ordinal);
		for (int i = 0; i < flagOrder.Length; i++)
		{
			flags[flagOrder[i]] = (mask & (1u << i)) != 0;
		}
		// sub_141ee7980 0x141ee7c2e..0x141ee7cb4 (verified 2026-12-02): with bit 5 set the engine turns cGodRays off for the frame
		// unless [0x1462bc710]->vtbl[1]() is true AND  1 - camera[+0x13c] * [0x14550d700]  <  dot(-light, camera[+0x38..+0x40]),
		// light = game state +0x78c..+0x794, camera = [0x1462bc808]. INFERRED: +0x78c is cLgtDirection, camera +0x38 the view
		// forward and +0x13c the field of view; the vtbl[1] gate is NOT FOUND (taken as true).
		if (flags["cGodRays"])
		{
			float facing = System.Numerics.Vector3.Dot(-_cLgtDirection, _camera.Forward);
			float limit = 1f - (_camera.FieldOfView * EngineConstant.Float(0x14550d700, "GodRaysFovFactor"));
			if (!(limit < facing))
			{
				flags["cGodRays"] = false;
			}
			if (!_godRaysRuleReported)
			{
				_godRaysRuleReported = true;
				Log.Omission("RO-POST", "post.godrays.gate", "post: cGodRays is dropped when the sun is outside the view (sub_141ee7980 0x141ee7c2e); the [0x1462bc710] vtbl[1] gate is not decoded and is taken as true, and the light/camera fields are INFERRED");
			}
		}
		_postHeapCursor = ShippedGlobalSlots * FrameCount;
		Transition(_sceneColor, ref _sceneColorState, ResourceStates.PixelShaderResource);
		ReportConstantCoverage(300);
		BeginPostTrace();
		TracePostTexture("0 g_ColorInput (scene colour)", _sceneColor, ResourceStates.PixelShaderResource);
		TracePostBufferFloat("0 cExposureBuffer[0]", _eye.ExposureBuffer);
		if (PostTraceVerbose && _shippedFrameConstants != null)
		{
			// The live cbPerFrame the post shaders read (space 1 b0 = frame block offset 0), at the post RDEF offsets.
			Span<byte> all = _shippedFrameConstants.Map<byte>(0, _shippedFrameBytes * FrameCount);
			byte[] pf = all.Slice((int)_frameIndex * _shippedFrameBytes, 1024).ToArray();
			float F(int offset) => BitConverter.ToSingle(pf, offset);
			Console.WriteLine($"posttrace cbPerFrame slot {_frameIndex} (written for serial {_shippedFrameWrittenFor}, now {_shippedFrameSerial}): cViewportCropFactor ({F(200)}, {F(204)}) cBackBufferSize ({F(208)}, {F(212)}) cBackBufferSizeRec ({F(216)}, {F(220)}) cExposure {F(396)} cToneMappingEnabled {BitConverter.ToInt32(pf, 400)} cToneMappingMaxLinear {F(404)} cToneMappingWhite {F(408)} cInvGammaAdjusted {F(412)} cGammaAdjust {F(416)} cUpscaleFactor {F(420)} cFilmicToneMapEnabled {BitConverter.ToInt32(pf, 624)}");
			_shippedFrameConstants.Unmap(0, null);
		}
		if (PostTraceVerbose)
		{
			Console.WriteLine($"posttrace flags mask 0x{mask:x}: {string.Join(" ", flags.Where(f => f.Value).Select(f => f.Key))}");
		}
		// g_ColorInput is the engine's scene colour target itself. With MSAA on, the shipped post variants are compiled with
		// MSAA_ENABLED and read it per sample (posteffect_aa_bloom.fx psBloomCombineAA: TEXELFETCH2DMS(cTexture2, ...); psBright
		// thresholds every sub-pixel), so they need the multisampled target, not the viewer's resolved copy: a multisample
		// load from a single-sample view returns 0, which made every post output black (posttrace 2026-12-02).
		ID3D12Resource colorInput = _msaaColor ?? _sceneColor;
		if (_msaaColor != null)
		{
			_commandList.ResourceBarrierTransition(_msaaColor, ResourceStates.RenderTarget, ResourceStates.PixelShaderResource);
		}
		Dictionary<string, object?> env = new(StringComparer.Ordinal)
		{
			["g_ColorInput"] = colorInput,
			// The opaque depth the water pass copied this frame (_depthCopy); the engine's own copy is taken after the transparent
			// pass ("Copy Depth After Transparent"), so water depth is missing here (INFERRED difference, reported once).
			["g_Depth"] = _depthCopy,
			["g_Stencil"] = null,
		};
		PostTarget? result = null;
		bool toggle = false;
		Run(script, env, flags, mask, ref result, ref toggle, []);
		if (_msaaColor != null)
		{
			_commandList.ResourceBarrierTransition(_msaaColor, ResourceStates.PixelShaderResource, ResourceStates.RenderTarget);
		}
		if (result == null)
		{
			if (PostTraceVerbose)
			{
				Console.WriteLine("posttrace no g_Result was produced: the script ran no shade into g_Result (or every such shade failed); the post chain returns false");
			}
			return false;
		}
		// The final g_Result into the back buffer (device copy, vtable +0x140 in sub_141ee6030).
		ID3D12Resource backBuffer = _renderTargets[_frameIndex];
		TransitionPost(result, ResourceStates.CopySource);
		_commandList.ResourceBarrierTransition(backBuffer, ResourceStates.Present, ResourceStates.CopyDest);
		_commandList.CopyResource(backBuffer, result.Resource);
		_commandList.ResourceBarrierTransition(backBuffer, ResourceStates.CopyDest, ResourceStates.RenderTarget);
		TransitionPost(result, ResourceStates.PixelShaderResource);
		// Leave the back buffer bound for what draws after the post chain (the text overlay): it binds no target of its own,
		// and inheriting the last post RTV (g_Result, now a shader resource) was d3d12:538 on every overlay draw.
		uint backRtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		_commandList.OMSetRenderTargets(DescriptorTable.At(_rtvHeap.GetCPUDescriptorHandleForHeapStart(), backRtvIncrement, (uint)_frameIndex), null);
		_commandList.RSSetViewport(new Viewport(0, 0, _width, _height, 0f, 1f));
		_commandList.RSSetScissorRect(new RectI(0, 0, _width, _height));
		TracePostTexture("9 back buffer after the final copy", backBuffer, ResourceStates.RenderTarget);
		return true;
	}

	private void Run(PfxScript script, Dictionary<string, object?> env, Dictionary<string, bool> flags, uint mask, ref PostTarget? result, ref bool toggle, IReadOnlyList<object?> args)
	{
		Dictionary<string, object?> local = new(env, StringComparer.Ordinal);
		for (int i = 0; i < script.Inputs.Count; i++)
		{
			local[script.Inputs[i]] = i < args.Count ? args[i] : null;
		}
		foreach (PfxScript.RenderTarget declared in script.Targets)
		{
			string key = script.Path + ":" + declared.Name;
			if (!_postTargets.TryGetValue(key, out PostTarget? target))
			{
				target = CreatePostTarget(key, (int)MathF.Ceiling(_width * declared.ScaleX), (int)MathF.Ceiling(_height * declared.ScaleY), PfxFormat(declared.Format));
				_postTargets[key] = target;
			}
			local[declared.Name] = target;
		}
		object?[] slots = new object?[8];
		RunBody(script.Body, local, flags, mask, slots, ref result, ref toggle);
	}

	private void RunBody(IReadOnlyList<PfxScript.Statement> body, Dictionary<string, object?> local, Dictionary<string, bool> flags, uint mask, object?[] slots, ref PostTarget? result, ref bool toggle)
	{
		foreach (PfxScript.Statement statement in body)
		{
			switch (statement)
			{
				case PfxScript.Block block:
					RunBody(block.Body, local, flags, mask, slots, ref result, ref toggle);
					break;
				case PfxScript.If condition:
					if (flags.GetValueOrDefault(condition.Flag))
					{
						RunBody(condition.Body, local, flags, mask, slots, ref result, ref toggle);
					}
					break;
				case PfxScript.SetTexture set:
					slots[set.Slot] = set.Source == "g_Result" ? result : local.GetValueOrDefault(set.Source);
					if (set.Source != "g_Result" && !local.ContainsKey(set.Source) && _postReported.Add("src:" + set.Source))
					{
						Log.NotFound("NF-POST", "post.source." + set.Source, $"post: script source {set.Source} has no viewer resource; bound as a null view");
					}
					break;
				case PfxScript.Shade shade:
				{
					PostTarget? target;
					if (shade.Target == "g_Result")
					{
						// The two result targets alternate ([0x1462bc780]+0x80/+0x88, toggle = post renderer +0x180).
						target = toggle ? _postResultB : _postResultA;
						toggle = !toggle;
					}
					else
					{
						target = local.GetValueOrDefault(shade.Target) as PostTarget;
					}
					if (target == null)
					{
						break;
					}
					int index = int.TryParse(shade.Technique, out int literal) ? literal : PostVariable(shade.Technique);
					PostTechnique? shadeTechnique = PostTechniqueFor(shade.Effect, index, target.Format);
					bool shaded = shadeTechnique != null && DrawPostShade(shadeTechnique, target, slots, mask);
					if (PostTraceVerbose)
					{
						string inputs = string.Join(", ", slots.Select((s, i) => s == null ? null : $"t{i}={(s is PostTarget pt ? pt.Name : ReferenceEquals(s, _sceneColor) ? "sceneColor" : ReferenceEquals(s, _msaaColor) ? "msaaSceneColor" : ReferenceEquals(s, _depthCopy) ? "depthCopy" : "resource")}").Where(s => s != null));
						Console.WriteLine($"posttrace shade {Path.GetFileName(shade.Effect)} #{index} -> {shade.Target} [{target.Name}]: {(shadeTechnique == null ? "NO TECHNIQUE" : shaded ? "drawn" : "NOT DRAWN (heap full)")}; inputs {inputs}");
						if (shaded)
						{
							TracePostTexture($"shade {shadeTechnique!.Source.Name} -> {target.Name}", target.Resource, target.State);
						}
					}
					if (shaded)
					{
						if (shade.Target == "g_Result")
						{
							result = target;
						}
					}
					break;
				}
				case PfxScript.Execute execute:
				{
					if (LoadPfx(execute.Script) is { } sub)
					{
						object?[] arguments = new object?[execute.Arguments.Count];
						for (int a = 0; a < arguments.Length; a++)
						{
							arguments[a] = execute.Arguments[a] == "g_Result" ? result : local.GetValueOrDefault(execute.Arguments[a]);
						}
						Run(sub, local, flags, mask, ref result, ref toggle, arguments);
					}
					break;
				}
			}
		}
	}

	/// <summary>Integer script variables (cVignetteMode): read from the flag mask the same way; 0 when not set.</summary>
	private static int PostVariable(string name) => 0;

	private bool DrawPostShade(PostTechnique technique, PostTarget target, object?[] slots, uint mask)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle cpu = _postHeap!.GetCPUDescriptorHandleForHeapStart();
		GpuDescriptorHandle gpu = _postHeap.GetGPUDescriptorHandleForHeapStart();
		ulong constants = WritePostConstants(technique, mask);
		ulong context = _shippedFrameConstants!.GPUVirtualAddress + (ulong)(((int)_frameIndex * _shippedFrameBytes) + 2816);
		foreach (object? slot in slots)
		{
			if (slot is PostTarget input && !ReferenceEquals(input, target))
			{
				TransitionPost(input, ResourceStates.PixelShaderResource);
			}
		}
		TransitionPost(target, ResourceStates.RenderTarget);
		_commandList.SetDescriptorHeaps(_postHeap);
		_commandList.SetGraphicsRootSignature(technique.Root);
		_commandList.SetPipelineState(technique.Pipeline);
		for (int p = 0; p < technique.Source.Parameters.Count; p++)
		{
			FxoRootParameter parameter = technique.Source.Parameters[p];
			if (IsGlobalTable(parameter))
			{
				_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(gpu, increment, (int)_frameIndex * ShippedGlobalSlots));
				continue;
			}
			if (parameter.Type == 0)
			{
				(int[] rangeOffsets, int width) = ShippedPipelines.RangeOffsets(parameter.Ranges);
				if (_postHeapCursor + width > _postHeapCapacity)
				{
					return false;
				}
				int first = _postHeapCursor;
				_postHeapCursor += width;
				for (int r = 0; r < parameter.Ranges.Count; r++)
				{
					FxoDescriptorRange range = parameter.Ranges[r];
					string cls = RangeClass(range.Type);
					for (int i = 0; i < range.Count; i++)
					{
						CpuDescriptorHandle at = Handle(cpu, increment, first + rangeOffsets[r] + i);
						string? name = technique.Names.GetValueOrDefault((cls, (int)range.BaseRegister + i, (int)range.Space));
						bool bound = WritePostDescriptor(name, cls, at, slots);
						if (!bound)
						{
							WriteNullTexture2DSrv(at);
						}
						if (PostTraceVerbose)
						{
							Console.WriteLine($"posttrace   {technique.Source.Name} root {p} {cls} reg {range.BaseRegister + i} space {range.Space} offsetInTable 0x{range.OffsetInTable:x} table first {first} written at slot {first + rangeOffsets[r] + i} name {name ?? "(no RDEF name)"} -> {(bound ? "bound" : "NULL")}");
						}
					}
				}
				_commandList.SetGraphicsRootDescriptorTable((uint)p, Offset(gpu, increment, first));
				continue;
			}
			if (PostTraceVerbose && IsGlobalTable(parameter))
			{
				Console.WriteLine($"posttrace   {technique.Source.Name} root {p} = global table");
			}
			int register = parameter.Raw.TryGetValue("Register", out byte[]? raw) && raw.Length > 0 ? raw[0] : 0;
			int space = parameter.Raw.TryGetValue("Space", out byte[]? rawSpace) && rawSpace.Length > 0 ? rawSpace[0] : 0;
			string? rootName = technique.Names.GetValueOrDefault((parameter.Type == 2 ? "cbv" : "srv", register, space));
			if (PostTraceVerbose)
			{
				Console.WriteLine($"posttrace   {technique.Source.Name} root {p} type {parameter.Type} reg {register} space {space} name {rootName ?? "(no RDEF name)"}");
			}
			if (parameter.Type == 2)
			{
				_commandList.SetGraphicsRootConstantBufferView((uint)p, rootName == "cbPostEffect" ? constants : context);
			}
			else if (parameter.Type == 3)
			{
				_commandList.SetGraphicsRootShaderResourceView((uint)p, rootName == "cExposureBuffer" && _eye.ExposureBuffer != null ? _eye.ExposureBuffer.GPUVirtualAddress : _emptyLightClusters!.GPUVirtualAddress);
			}
		}
		uint rtvIncrement = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
		CpuDescriptorHandle rtv = _postRtvHeap!.GetCPUDescriptorHandleForHeapStart();
		rtv.Ptr += (nuint)(rtvIncrement * (uint)target.Rtv);
		if (PostTraceVerbose)
		{
			Console.WriteLine($"posttrace   {technique.Source.Name} -> {target.Name}: rtv index {target.Rtv} of {_postRtvCount}, handle 0x{rtv.Ptr:x}, tracked state {target.State}, size {target.Width}x{target.Height}");
		}
		_commandList.OMSetRenderTargets(rtv, null);
		if (PostTraceVerbose)
		{
			// Trace probe: magenta before the draw. Magenta afterwards = the draw wrote nothing; 0 = the shader wrote black.
			_commandList.ClearRenderTargetView(rtv, new Color4(1f, 0f, 1f, 1f));
		}
		_commandList.RSSetViewport(new Viewport(0, 0, target.Width, target.Height, 0f, 1f));
		_commandList.RSSetScissorRect(new RectI(0, 0, target.Width, target.Height));
		_commandList.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
		_commandList.IASetVertexBuffers(0, new VertexBufferView(_postQuad!.GPUVirtualAddress, (uint)_postQuad.Description.Width, 20));
		_commandList.DrawInstanced(6, 1, 0, 0);
		TransitionPost(target, ResourceStates.PixelShaderResource);
		return true;
	}

	private bool WritePostDescriptor(string? name, string cls, CpuDescriptorHandle at, object?[] slots)
	{
		if (name == null || cls != "srv")
		{
			return false;
		}
		if (name.StartsWith("cTexture", StringComparison.Ordinal) && int.TryParse(name.AsSpan(8), out int slot) && slot < slots.Length)
		{
			switch (slots[slot])
			{
				case PostTarget target:
					ShippedSrv(at, target.Resource);
					return true;
				case ID3D12Resource resource when ReferenceEquals(resource, _depthCopy):
					_device.CreateSrvNoted(resource, new ShaderResourceViewDescription
					{
						Format = FrameDepthSrvFormat,
						ViewDimension = _msaaSamples > 1 ? Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DMultisampled : Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
						Shader4ComponentMapping = ShaderComponentMapping.Default,
						Texture2D = new Texture2DShaderResourceView { MipLevels = 1 },
					}, at);
					return true;
				case ID3D12Resource resource:
					ShippedSrv(at, resource);
					return true;
				default:
					return false;
			}
		}
		switch (name)
		{
			case "cLUTTexture0" when _colorGradingLut != null:
				ShippedSrv(at, _colorGradingLut);
				return true;
			case "cExposureBuffer" when _eye.ExposureBuffer != null:
				_device.CreateSrvNoted(_eye.ExposureBuffer, Passes.EyeAdaptationPass.StructuredView(Passes.EyeAdaptationPass.ExposureBufferBytes / sizeof(float)), at);
				return true;
		}
		if (_postReported.Add("unbound:" + name))
		{
			Log.Omission("RO-POST", "post.unbound." + name, $"post: the shipped post effect reads {name}, which the viewer has no resource for; bound as a null view");
		}
		return false;
	}

	private void TransitionPost(PostTarget target, ResourceStates next)
	{
		if (target.State == next)
		{
			return;
		}
		_commandList.ResourceBarrierTransition(target.Resource, target.State, next);
		target.State = next;
	}
}
