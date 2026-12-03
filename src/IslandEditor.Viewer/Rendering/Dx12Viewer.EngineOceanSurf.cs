using System.Numerics;
using IslandEditor.Core.Games;
using IslandEditor.Core.Logging;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace IslandEditor.Viewer;

/// <summary>
/// The engine's physical-wave simulation (<c>csPhysicalWaves</c>,
/// <c>data/shaders/fx/water_physical_waves.fx</c>, technique <c>tPhysicalWavesSimulation</c>): one
/// compute pass per frame over an N x N map (N from the Water option, settings+0xf8) covering an N/8 m window
/// placed by the engine rule of sub_141ec5e50, writing the two
/// <c>cPhysWavesRT</c> maps the surface reads as <c>cPhysicalWavesMap0</c> (height/foam state) and
/// <c>cPhysicalWavesMap1</c> (Sobel normal + choppy offset).
///
/// <para>
/// The technique's root signature is the engine's own, out of the shipped <c>.fxo</c>
/// (<c>ShippedPipelines.RootSignature</c>): p0 the shared space-1 global table, p1 a table of the
/// shader's CBVs from b0, p2 a table of its SRVs from t0, p3 a table of its two UAVs. The bindings are
/// resolved by the names the chosen variant reflects, so a variant that compiles out an input (a
/// quality define) still binds correctly.
/// </para>
///
/// <para>
/// Ping-pong: frame slot <c>f</c> reads state map <c>f</c> and writes state map <c>1-f</c> plus the
/// matching normal map; the surface binds the map that frame slot wrote. The surface's cbPerFrame
/// <c>cPhysicalWaves = (minX, minZ, 1/W, 1/W)</c> uses the same window as the settings block
/// (see <see cref="OceanSurfWindowOrigin"/>).
/// </para>
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>Physical-wave map edge N (texels) from the Water option: <see cref="WaterQuality.PhysicalWavesMapSize"/>.</summary>
	private static int OceanSurfEdge => WaterQuality.PhysicalWavesMapSize(WaterQuality.Tier);

	/// <summary>World metres per texel, read from Anno1800.exe: sub_141ec5e50 multiplies the target width by [0x14550d5ac] (0x141ec6199).</summary>
	private static float OceanSurfMetresPerTexel => IslandEditor.Core.Games.EngineConstant.Float(0x14550d5ac, "SurfMetresPerTexel");

	/// <summary>The camera-height threshold and plane height of the window placement, [0x14550dc14] (0x141ec622d).</summary>
	private static float OceanSurfPlaneHeight => IslandEditor.Core.Games.EngineConstant.Float(0x14550dc14, "SurfPlaneHeight");

	/// <summary>The test ray's normalised Y (<see cref="OceanSurfTestRayY"/>) must be below [0x14550e0e4] for the plane placement (0x141ec6240).</summary>
	private static float OceanSurfRayYLimit => IslandEditor.Core.Games.EngineConstant.Float(0x14550e0e4, "SurfRayYLimit");

	/// <summary>The half factor (W x [0x14550d700]) and the snap offset added after the floor (0x141ec62c1, 0x141ec6366).</summary>
	private static float OceanSurfHalf => IslandEditor.Core.Games.EngineConstant.Float(0x14550d700, "SurfHalf");

	/// <summary>The snap multiplier before floorf, [0x14550dc80] (0x141ec6316).</summary>
	private static float OceanSurfSnapScale => IslandEditor.Core.Games.EngineConstant.Float(0x14550dc80, "SurfSnapScale");

	/// <summary>cSettings1.zw numerator: [0x14550d868] / N (0x141ec63ed).</summary>
	private static float OceanSurfTexelNumerator => IslandEditor.Core.Games.EngineConstant.Float(0x14550d868, "SurfTexelNumerator");

	/// <summary>The window's edge in world metres, N x [0x14550d5ac].</summary>
	private static float OceanSurfWindowMetres => OceanSurfEdge * OceanSurfMetresPerTexel;

	/// <summary>The engine's path literal u"data\shaders\fx\water_physical_waves.fx" at 0x14520df70, read from Anno1800.exe.</summary>
	private static string OceanSurfEffect => EngineShaderPath(0x14520df70, "OceanSurfEffectPath");

	/// <summary>The live depth's SRV the water pass keeps at <see cref="WaterPass.DepthSrvSlot"/>.</summary>
	private const int OceanSurfDepthSourceSlot = WaterPass.DepthSrvSlot;

	private sealed class OceanSurfPass
	{
		public required ID3D12RootSignature Root { get; init; }
		public required ID3D12PipelineState Pipeline { get; init; }
		public required FxoTechnique Technique { get; init; }
		/// <summary>(kind, space, register) -> the name the chosen variant's shader reflects.</summary>
		public required Dictionary<(string Kind, uint Space, uint Register), string> Names { get; init; }
		/// <summary>Root parameter index -> first heap slot of that table, per frame.</summary>
		public required Dictionary<(int Frame, int Parameter), int> Tables { get; init; }
	}

	private OceanSurfPass? _oceanSurf;
	private ID3D12Resource? _oceanSurfState0;
	private ID3D12Resource? _oceanSurfState1;
	private ID3D12Resource? _oceanSurfNormal0;
	private ID3D12Resource? _oceanSurfNormal1;
	private ID3D12Resource? _oceanSurfSettings;
	private ID3D12DescriptorHeap? _oceanSurfHeap;
	private readonly Dictionary<ID3D12Resource, ResourceStates> _oceanSurfStates = [];
	private bool _oceanSurfReady;
	private int _oceanSurfTableSlots;
	private int _oceanSurfTargetsVersion;
	private bool _oceanSurfReported;
	private static readonly ResourceStates OceanSurfReadState = ResourceStates.NonPixelShaderResource | ResourceStates.PixelShaderResource;

	/// <summary>The window origin and width of the last simulation step (pass +0x1a8 / +0x1b0); null before the first.</summary>
	private Vector2? _oceanSurfPreviousOrigin;

	/// <summary>
	/// The window the current surf state was simulated in (the last step's origin). The surface maps world positions into
	/// the state through cbPerFrame.cPhysicalWaves (functions_water.fxh ComputePhysicalWaves), so it must use the state's own
	/// window, not the live camera window, or the foam slides against the waves between steps.
	/// </summary>
	internal Vector2 OceanSurfStateOrigin => _oceanSurfPreviousOrigin ?? OceanSurfWindowOrigin();
	private float _oceanSurfPreviousWidth;

	/// <summary>
	/// The simulation window's min corner, Anno 1800 <c>sub_141ec5e50</c> (PROVEN): with the camera position P and
	/// forward F, and width W = N x 0.125 m, when P.y &gt; 5.0 (0x14550dc14) and the test ray's normalised
	/// Y &lt; -0.26 (0x14550e0e4) the centre is where P + tF meets the plane y = 5.0, t = (5 - P.y) / F.y; otherwise
	/// it is P.xz + F.xz x W/2. The corner is centre - W/2, snapped as floor(v x 8) x 0.125 + 0.5.
	/// The intersection and the fallback use the camera's own eye ([cam+0x10], [cam+0x14] height, [cam+0x18]) and stored
	/// direction ([cam+0x38..+0x40]) - 0x141ec6251..0x141ec6312 - which are the viewer camera's position and forward.
	/// The -0.26 test uses <see cref="OceanSurfTestRayY"/>, the engine's unprojected ray, not the forward vector.
	/// </summary>
	private Vector2 OceanSurfWindowOrigin()
	{
		Vector3 p = _camera.Position;
		Vector3 f = _camera.Forward;
		float half = OceanSurfWindowMetres * OceanSurfHalf;
		float plane = OceanSurfPlaneHeight;
		float cx, cz;
		if (p.Y > plane && OceanSurfTestRayY() < OceanSurfRayYLimit)
		{
			float t = (plane - p.Y) / f.Y;
			cx = p.X + f.X * t;
			cz = p.Z + f.Z * t;
		}
		else
		{
			cx = p.X + f.X * half;
			cz = p.Z + f.Z * half;
		}
		// floorf(v x [0x14550dc80]) x [0x14550d5ac] + [0x14550d700] (0x141ec6316..0x141ec6372).
		float snap = OceanSurfSnapScale, step = OceanSurfMetresPerTexel, offset = OceanSurfHalf;
		return new Vector2((MathF.Floor((cx - half) * snap) * step) + offset, (MathF.Floor((cz - half) * snap) * step) + offset);
	}

	/// <summary>
	/// The normalised Y of the ray <c>sub_141ec5e50</c> tests against -0.26 (0x141ec5f2f..0x141ec6227, PROVEN): with M the
	/// camera's inverse view-projection ([0x1462bc808]+0x318 = camera sub-object +0x310, written by the camera update
	/// <c>sub_141c79ff0</c> as <c>sub_141fb2000</c>(+0x2d0) at 0x141c7ad9b, +0x2d0 = view +0x150 x projection +0x210),
	/// p0 = (0,0,0,1)·M (row 3) and p1 = (-1,1,1,1)·M (row 0 subtracted, rows 1..3 added, each row scaled by
	/// [0x14550d868]); the ray is p1.xyz/p1.w - p0.xyz/p0.w and its y is divided by its length when the length is
	/// positive (0x141ec620f..0x141ec621e). NDC (-1,1,1) is the top-left corner on the far plane (depth range [0,1],
	/// Camera.Projection = the engine's 0x141c6d430), so this is NOT the screen-centre ray. The viewer's view and
	/// projection are the engine's (0x141fb18e0 / 0x141c6d430), so their product's inverse is the engine's M.
	/// </summary>
	private float OceanSurfTestRayY()
	{
		float aspect = _height > 0 ? (float)_width / _height : 1f;
		if (!Matrix4x4.Invert(_camera.ViewProjection(aspect), out Matrix4x4 inverse))
		{
			return float.NaN;
		}
		float one = EngineConstant.Float(0x14550d868, "OceanSurfRayRowScale");
		Vector4 p0 = Vector4.Transform(new Vector4(0f, 0f, 0f, 1f), inverse);
		Vector4 p1 = Vector4.Transform(new Vector4(-one, one, one, 1f), inverse);
		Vector3 ray = new Vector3(p1.X, p1.Y, p1.Z) / p1.W - new Vector3(p0.X, p0.Y, p0.Z) / p0.W;
		float length = ray.Length();
		return length > 0f ? ray.Y / length : ray.Y;
	}

	/// <summary>
	/// Creates the surf pass from the shipped effect family (the variant whose globals match this
	/// device's MSAA and whose locals are the engine's 8×8 thread groups), its two state + two normal
	/// targets and the settings block.
	/// </summary>
	private void CreateOceanSurf(ArchiveGameDataSource source)
	{
		if (_water == null)
		{
			return;
		}
		if (OceanSurfEdge == 0)
		{
			// Water tier 0: the applier 0x14f8dc270 writes settings+0xf8 = 0, so the engine creates no map.
			Log.Omission("RO-OCEAN-SURF", "ocean.surf.off", "engine ocean: Water tier 0 sets the physical-wave map size settings+0xf8 to 0 (0x14f8dc270); csPhysicalWaves does not run, cPhysicalWavesMap0/1 stay labelled neutrals");
			return;
		}
		if (ShippedDiag("nosurf"))
		{
			// Diagnostic A/B arm (ISLAND_SHIPPED_DIAG=nosurf): no csPhysicalWaves dispatch, so the surface
			// keeps the labelled neutrals and a frame diff measures the pass's own contribution.
			Console.WriteLine("DIAG     engine ocean: csPhysicalWaves disabled by ISLAND_SHIPPED_DIAG=nosurf (A/B arm)");
			return;
		}
		if (!source.TryFind(OceanSurfEffect, out _))
		{
			Log.NotFound("NF-OCEAN-SURF", "ocean.surf.effect", $"engine ocean: this data source ships no {OceanSurfEffect}, so csPhysicalWaves cannot run; cPhysicalWavesMap0/1 stay labelled neutrals (no breaking-crest foam, no physical turbulence)");
			return;
		}
		string hash2 = Convert.ToHexString(System.Security.Cryptography.MD5.HashData(source.Read(OceanSurfEffect)));
		FxoFamily family = FxoFamily.Load(hash2, source.Paths, source.Read, path => FxoDocument.Read(source.Read(path), GameProfiles.Anno1800.FileDb, path), ShippedTerrainDefines.IndexPath(hash2), globals => ShippedGlobalsMatch(globals, _msaaSamples));
		(string Path, IReadOnlyList<string> Locals)[] candidates = [.. family.LocalSets
			.Where(set => set.Locals.Contains("PHYSWAVES_THREAD_GROUPS_X=8") && set.Locals.Contains("PHYSWAVES_THREAD_GROUPS_Y=8"))
			.OrderBy(set => set.Path, StringComparer.Ordinal)];
		if (candidates.Length == 0)
		{
			Log.NotFound("NF-OCEAN-SURF", "ocean.surf.variant", $"engine ocean: {family.Variants} physical-waves variant(s) match this device's globals but none carries PHYSWAVES_THREAD_GROUPS_X=8/_Y=8 (vocabulary: {string.Join(' ', family.Vocabulary.Order(StringComparer.Ordinal))}); cPhysicalWavesMap0/1 stay labelled neutrals");
			return;
		}
		string path = candidates[0].Path;
		byte[] bytes = source.Read(path);
		FxoDocument document = FxoDocument.Read(bytes, GameProfiles.Anno1800.FileDb, path);
		FxoEffectFile effect = FxoEffect.Read(bytes);
		FxoTechnique? technique = document.Techniques.FirstOrDefault(item => item.Name == "tPhysicalWavesSimulation");
		FxoPass? pass = technique is { Passes.Count: > 0 } ? technique.Passes[0] : null;
		byte[]? dxbc = pass == null ? null : effect.Find(pass.ComputeShader)?.Dxbc;
		if (technique == null || dxbc == null)
		{
			Log.NotFound("NF-OCEAN-SURF", "ocean.surf.technique", $"engine ocean: {Path.GetFileName(path)} has no tPhysicalWavesSimulation compute bytecode; cPhysicalWavesMap0/1 stay labelled neutrals");
			return;
		}
		Dictionary<(string, uint, uint), string> names = [];
		foreach (DxbcShader.Binding binding in DxbcShader.ReadBindings(dxbc).Bindings)
		{
			names[(KindClass(binding.Kind), (uint)binding.Space, (uint)binding.BindPoint)] = binding.Name;
		}
		string step = "root-signature";
		try
		{
			ID3D12RootSignature root = _device.CreateRootSignature(ShippedPipelines.RootSignature(document, technique));
			step = "pso";
			ID3D12PipelineState pipeline = _device.CreateComputePipelineState(new ComputePipelineStateDescription
			{
				RootSignature = root,
				ComputeShader = dxbc,
			});
			step = "targets";
			_oceanSurfState0 = CreateOceanSurfTarget("cPhysicalWavesMap0 (state, parity 0)");
			_oceanSurfState1 = CreateOceanSurfTarget("cPhysicalWavesMap0 (state, parity 1)");
			_oceanSurfNormal0 = CreateOceanSurfTarget("cPhysicalWavesMap1 (normals, parity 0)");
			_oceanSurfNormal1 = CreateOceanSurfTarget("cPhysicalWavesMap1 (normals, parity 1)");
			foreach (ID3D12Resource target in new[] { _oceanSurfState0, _oceanSurfState1, _oceanSurfNormal0, _oceanSurfNormal1 })
			{
				_oceanSurfStates[target] = OceanSurfReadState; // the zero upload's transition runs on the load list
			}
			_oceanSurfSettings = CreateUploadBuffer(256 * FrameCount);
			EngineOceanSurfVariant = Path.GetFileName(path);
			NoteEngineOcean($"surf variant ``{Path.GetFileName(path)}``: {string.Join(' ', document.LocalDefines)}; {technique.Parameters.Count} root table(s)");
			_oceanSurf = new OceanSurfPass { Root = root, Pipeline = pipeline, Technique = technique, Names = names, Tables = [] };
			step = "heap";
			int tableSlots = technique.Parameters.Sum(parameter => (int)parameter.Ranges.Sum(range => range.Count));
			_oceanSurfHeap = CreateShaderVisibleSrvHeap((ShippedGlobalSlots * FrameCount) + (tableSlots * FrameCount));
			step = "descriptors";
			_oceanSurfTableSlots = tableSlots;
			WriteOceanSurfDescriptors(tableSlots);
			_oceanSurfTargetsVersion = FrameTargetsVersion;
			step = "ready";
			_oceanSurfReady = true;
			Console.WriteLine($"engine ocean: physical waves <- {Path.GetFileName(path)} ({pass!.ComputeShader}), {OceanSurfEdge}x{OceanSurfEdge} map over a {OceanSurfWindowMetres} m window (Water option -> settings+0xf8, 0x14f8dc270), {OceanSurfEdge / 8}x{OceanSurfEdge / 8} groups of 8x8 (PHYSWAVES_THREAD_GROUPS 8/8), 2 state + 2 normal map(s) ping-ponged by frame slot; root signature from the shipped .fxo ({technique.Parameters.Count} table(s), {tableSlots} descriptor(s) per frame), bindings by reflected name");
			Log.Omission("RO-OCEAN-SURF", "ocean.surf.window",
				$"engine ocean: physical-wave window per sub_141ec5e50 ({OceanSurfEdge} texels x {OceanSurfMetresPerTexel} m, camera position + forward to the plane y={OceanSurfPlaneHeight} when the test ray's Y < {OceanSurfRayYLimit}, snap floor(v x {OceanSurfSnapScale}) x {OceanSurfMetresPerTexel} + {OceanSurfHalf}, all read from Anno1800.exe); the -0.26 test ray is the engine's (inverse view-projection, NDC (0,0,0) -> (-1,1,1), OceanSurfTestRayY); the target format engine enum 0x1b = RF_R16G16B16A16F (name->enum map sub_141eeb3a0, 0x141eeb819/0x141eeb833), created here as R16G16B16A16_Float; cbPerFrame.cPhysicalWaves.zw = 1/W follows the surface shader's mapping (its writer is not traced)");
		}
		catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidOperationException)
		{
			throw new InvalidOperationException($"engine ocean surf step '{step}' failed: {exception.GetType().Name}: {exception.Message}", exception);
		}
	}

	/// <summary>A zero-initialised N x N RGBA16F target with ALLOW_UNORDERED_ACCESS, via the upload rule.</summary>
	private ID3D12Resource CreateOceanSurfTarget(string name)
	{
		ResourceDescription description = ResourceDescription.Texture2D(Format.R16G16B16A16_Float, (uint)OceanSurfEdge, (uint)OceanSurfEdge, 1, 1);
		description.Flags = ResourceFlags.AllowUnorderedAccess;
		ID3D12Resource texture = _device.CreateCommittedResource(
			new HeapProperties(HeapType.Default), HeapFlags.None, description, ResourceStates.CopyDest, null);
		texture.Name = name;
		// The simulation starts from a zero field, and D3D12 does not zero a committed resource: upload zeros.
		PlacedSubresourceFootPrint[] footprints = new PlacedSubresourceFootPrint[1];
		uint[] rows = new uint[1];
		ulong[] rowSizes = new ulong[1];
		_device.GetCopyableFootprints(description, 0, 1, 0, footprints, rows, rowSizes, out ulong totalBytes);
		ID3D12Resource upload = CreateTransferBuffer(totalBytes);
		upload.Map<byte>(0, (int)totalBytes).Clear();
		upload.Unmap(0);
		SubmitCopy(list =>
		{
			list.CopyTextureRegion(new TextureCopyLocation(texture), 0, 0, 0, new TextureCopyLocation(upload, footprints[0]));
			list.ResourceBarrierTransition(texture, ResourceStates.CopyDest, OceanSurfReadState);
		});
		return texture;
	}

	/// <summary>
	/// Writes the global table (p0) and, per frame, every other parameter's table by the name each
	/// register reflects. Every slot of every range is written before the table is bound.
	/// </summary>
	private void WriteOceanSurfDescriptors(int tableSlots)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle start = _oceanSurfHeap!.GetCPUDescriptorHandleForHeapStart();
		WriteShippedGlobalTables(start, ShippedGlobalSlots * FrameCount, terrain: false);
		for (int frame = 0; frame < FrameCount; frame++)
		{
			// The global table's UAV range (u0 space1) needs a UAV descriptor, not the shared writer's null SRV.
			WriteNullOceanUav(Handle(start, increment, (frame * ShippedGlobalSlots) + ShippedGlobalCbvs + ShippedGlobalSrvs));
		}
		int baseSlot = ShippedGlobalSlots * FrameCount;
		for (int frame = 0; frame < FrameCount; frame++)
		{
			int cursor = baseSlot + (frame * tableSlots);
			for (int p = 0; p < _oceanSurf!.Technique.Parameters.Count; p++)
			{
				FxoRootParameter parameter = _oceanSurf.Technique.Parameters[p];
				if (parameter.Type != 0)
				{
					continue;
				}
				if (parameter.Ranges.Any(range => range.Space == 1))
				{
					// p0: the global table.
					_oceanSurf.Tables[(frame, p)] = frame * ShippedGlobalSlots;
					continue;
				}
				_oceanSurf.Tables[(frame, p)] = cursor;
				foreach (FxoDescriptorRange range in parameter.Ranges)
				{
					for (uint i = 0; i < range.Count; i++)
					{
						string kind = RangeClass(range.Type);
						uint register = range.BaseRegister + i;
						string? name = _oceanSurf.Names.GetValueOrDefault((kind, range.Space, register));
						CpuDescriptorHandle handle = Handle(start, increment, cursor++);
						WriteOceanSurfBinding(handle, kind, name, frame);
					}
				}
			}
		}
	}

	/// <summary>One descriptor of the surf tables, resolved by the name the shader reflects.</summary>
	private void WriteOceanSurfBinding(CpuDescriptorHandle handle, string kind, string? name, int frame)
	{
		ulong frameBase = _shippedFrameConstants!.GPUVirtualAddress + (ulong)(frame * _shippedFrameBytes);
		if (kind == "cbv")
		{
			(ulong Address, uint Size) = name switch
			{
				"cbCamera" => (frameBase + 1024, 1024u),
				"cbPerFrame" => (frameBase, 1024u),
				"cbOceanFFT" => (_oceanWaterBlocks!.GPUVirtualAddress + (ulong)(frame * EngineOceanWaterBlockBytes), 256u),
				"cbWater" => (_oceanWaterBlocks!.GPUVirtualAddress + (ulong)((frame * EngineOceanWaterBlockBytes) + 256), 256u),
				"cbWaterPhysicalWaves" => (_oceanSurfSettings!.GPUVirtualAddress + (ulong)(frame * 256), 256u),
				_ => (frameBase, 1024u),
			};
			if (name is not ("cbCamera" or "cbPerFrame" or "cbOceanFFT" or "cbWater" or "cbWaterPhysicalWaves"))
			{
				OceanSurfReport(name ?? "(unnamed CBV)", "no viewer block carries it; the frame block is bound instead");
			}
			_device.CreateConstantBufferView(new ConstantBufferViewDescription(Address, Size), handle);
			return;
		}
		if (kind == "uav")
		{
			ID3D12Resource? target = name switch
			{
				"cPhysWavesRT0" => frame == 0 ? _oceanSurfState1 : _oceanSurfState0,
				"cPhysWavesRT1" => frame == 0 ? _oceanSurfNormal1 : _oceanSurfNormal0,
				_ => null,
			};
			if (target == null)
			{
				OceanSurfReport(name ?? "(unnamed UAV)", "no surf target carries it; a null UAV is bound");
				WriteNullOceanUav(handle);
				return;
			}
			_device.CreateUnorderedAccessView(target, null, TextureUavDescription(), handle);
			return;
		}
		switch (name)
		{
			case "cNoiseTex2":
				if (_water!.RecreateSrv(WaterPass.Noise01SrvSlot, handle)) { return; }
				break;
			case "cTerrainHeightTex":
				if (_water!.RecreateSrv(WaterPass.TerrainHeightSrvSlot, handle)) { return; }
				break;
			case "cDepthBuffer":
				// The live frame depth as the variant expects it: Texture2DMS under MSAA_ENABLED, Texture2D otherwise.
				if (_msaaSamples > 1)
				{
					_device.CreateShaderResourceView(_depth, new ShaderResourceViewDescription
					{
						Format = FrameDepthSrvFormat,
						ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2DMultisampled,
						Shader4ComponentMapping = 5768,
					}, handle);
				}
				else
				{
					_device.CreateShaderResourceView(_depth, new ShaderResourceViewDescription
					{
						Format = FrameDepthSrvFormat,
						ViewDimension = Vortice.Direct3D12.ShaderResourceViewDimension.Texture2D,
						Shader4ComponentMapping = 5768,
						Texture2D = new Texture2DShaderResourceView { MostDetailedMip = 0, MipLevels = 1 },
					}, handle);
				}
				return;
			case "cLargeWaveDisplacementMap" when _oceanDisplacement != null:
				_device.CreateShaderResourceView(_oceanDisplacement, TextureSrvDescription(), handle);
				return;
			case "cLargeWaveGradientMap" when _oceanLargeGradient != null:
				ShippedSrv(handle, _oceanLargeGradient); // the full mip chain (the surf samples LOD 1)
				return;
			case "cPhysicalWavesMap":
				_device.CreateShaderResourceView((frame == 0 ? _oceanSurfState0 : _oceanSurfState1)!, TextureSrvDescription(), handle);
				return;
			case "cPropBlurredVisibilityTex" when _propVisibilityTexture != null:
				ShippedSrv(handle, _propVisibilityTexture);
				return;
			case "cSmallWaveDisplacementMapXZ":
				if (_water!.RecreateSrv(WaterPass.WaveXZSrvSlot, handle)) { return; }
				break;
			case "cSmallWaveDisplacementMapY":
				if (_water!.RecreateSrv(WaterPass.WaveYSrvSlot, handle)) { return; }
				break;
			case "cSmallWaveGradientMap" when _oceanSmallGradient != null:
				ShippedSrv(handle, _oceanSmallGradient); // the full mip chain (the surf samples LOD 1)
				return;
			case "cWaterFlowMap":
				if (_water!.RecreateSrv(WaterPass.FlowSrvSlot, handle)) { return; }
				break;
			case "cWaterInfoMap":
				if (_water!.RecreateSrv(WaterPass.InfoSrvSlot, handle)) { return; }
				break;
		}
		OceanSurfReport(name ?? "(unnamed SRV)", "no viewer resource is wired to it; a null view is bound (the shading term it feeds reads 0)");
		WriteNullTexture2DSrv(handle);
	}

	private void CopyWaterSrv(int sourceSlot, CpuDescriptorHandle destination)
	{
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		CpuDescriptorHandle source = _srvHeap.GetCPUDescriptorHandleForHeapStart();
		source.Ptr += (nuint)(increment * (uint)sourceSlot);
		_device.CopyDescriptorsSimple(1, destination, source, DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
	}

	private static void OceanSurfReport(string name, string reason) =>
		Log.NotFound("NF-OCEAN-SURF", "ocean.surf.binding." + name, $"engine ocean: csPhysicalWaves {name} - {reason}");

	/// <summary>Writes the settings block for this frame: the window and its texture-space mapping.</summary>
	private void WriteOceanSurfSettings(int frame)
	{
		Vector2 origin = OceanSurfWindowOrigin();
		Span<byte> block = _oceanSurfSettings!.Map<byte>(0, 256 * FrameCount).Slice(frame * 256, 256);
		block.Clear();
		// cSettings0 = [origin x, origin z, W, W] and cSettings1 = [offset u, offset v, 1/N, 1/N] (sub_141ec5e50,
		// PROVEN): the offset is floor((origin - previous origin) / previous W x N), the window's move in texels,
		// which csPhysicalWaves adds to the read coordinate (water_physical_waves.fx:39).
		float width = OceanSurfWindowMetres;
		int n = OceanSurfEdge;
		Vector2 shift = Vector2.Zero;
		if (_oceanSurfPreviousOrigin is Vector2 previous && _oceanSurfPreviousWidth > 0f)
		{
			shift = new Vector2(MathF.Floor((origin.X - previous.X) / _oceanSurfPreviousWidth * n), MathF.Floor((origin.Y - previous.Y) / _oceanSurfPreviousWidth * n));
		}
		_oceanSurfPreviousOrigin = origin;
		_oceanSurfPreviousWidth = width;
		SetFloats(block, 0, origin.X, origin.Y, width, width);
		float texel = OceanSurfTexelNumerator / n;
		SetFloats(block, 16, shift.X, shift.Y, texel, texel);
		EngineOceanConstants["cbWaterPhysicalWaves.cSettings0"] = $"{origin.X:0.###}, {origin.Y:0.###}, {width}, {width}";
		EngineOceanConstants["cbWaterPhysicalWaves.cSettings1"] = $"{shift.X:0}, {shift.Y:0}, {texel:0.########}, {texel:0.########}";
		_oceanSurfSettings.Unmap(0, null);
	}

	/// <summary>One simulation step: reads the previous state, writes the other parity's state + normals.</summary>
	/// <summary>True when this frame's surf step was decided at frame start (the engine's +0x190 flag).</summary>
	private bool _oceanSurfStepThisFrame;

	/// <summary>
	/// The CPU half of the surf step, run at the START of the frame, before any pass writes the shared per-frame block:
	/// sub_141ec5410 decides the step (sets +0x190), and sub_141ec5e50 moves the window only when +0x190 is set (its
	/// early-out at 0x141ec5e98). The surface maps the state through cbPerFrame.cPhysicalWaves, which every shipped pass
	/// writes once per frame from <see cref="OceanSurfStateOrigin"/>; deciding the step after that write (as before) gave
	/// the surface the previous step's window for the freshly stepped state on every step frame - the foam jumped by one
	/// step of camera movement about every fifth frame and looked detached from the waves.
	/// </summary>
	private void UpdateOceanSurfStep(int frame)
	{
		_oceanSurfStepThisFrame = false;
		if (!_oceanSurfReady || _oceanSurf == null || _oceanSurfHeap == null
			|| _oceanSurfState0 == null || _oceanSurfState1 == null || _oceanSurfNormal0 == null || _oceanSurfNormal1 == null)
		{
			return;
		}
		// sub_141ec5410: the simulation steps only when game time t ([[0x1462bc7d0]+0x4d60]+0x34 / 1000) has moved past the last
		// step by more than [0x14550d508] (1/30 s) / N, N = [[0x1462bc5e0]+0x70] (1 from the ZDX ctor, MOV [rcx+0x70],1 at
		// 0x141cd0df4); only then is +0x190 set so sub_141ec5540 dispatches. A paused or frozen clock never steps.
		double interval = OceanSurfStepInterval();
		if (double.IsNaN(interval) || (_oceanSurfLastStep is double last && SceneSeconds - last <= interval && SceneSeconds >= last))
		{
			return;
		}
		_oceanSurfLastStep = SceneSeconds;
		_oceanSurfSteps++;
		// The window move (cSettings1 offset) is measured against the window of the last STEP, and the state, its window and
		// the offset change together on step frames only (sub_141ec5e50 runs only when +0x190 is set).
		WriteOceanSurfSettings(frame);
		_oceanSurfStepThisFrame = true;
	}

	private void DispatchOceanSurf(int frame)
	{
		if (!_oceanSurfStepThisFrame || _oceanSurf == null || _oceanSurfHeap == null
			|| _oceanSurfState0 == null || _oceanSurfState1 == null || _oceanSurfNormal0 == null || _oceanSurfNormal1 == null)
		{
			return;
		}
		if (_oceanSurfTargetsVersion != FrameTargetsVersion)
		{
			// A resize recreated the frame depth: the dispatch's cDepthBuffer view (coast / object spawn) is rewritten so the
			// simulation never reads freed memory (which spawned foam over the whole window).
			WriteOceanSurfDescriptors(_oceanSurfTableSlots);
			_oceanSurfTargetsVersion = FrameTargetsVersion;
			Console.WriteLine($"engine ocean: physical-waves descriptors rewritten after a frame-target resize (version {FrameTargetsVersion})");
		}
		ID3D12Resource readState = frame == 0 ? _oceanSurfState0 : _oceanSurfState1;
		ID3D12Resource readNormal = frame == 0 ? _oceanSurfNormal0 : _oceanSurfNormal1;
		ID3D12Resource writeState = frame == 0 ? _oceanSurfState1 : _oceanSurfState0;
		ID3D12Resource writeNormal = frame == 0 ? _oceanSurfNormal1 : _oceanSurfNormal0;
		uint increment = _device.GetDescriptorHandleIncrementSize(DescriptorHeapType.ConstantBufferViewShaderResourceViewUnorderedAccessView);
		GpuDescriptorHandle heap = _oceanSurfHeap.GetGPUDescriptorHandleForHeapStart();
		TransitionOceanSurf(readState, ResourceStates.NonPixelShaderResource);
		TransitionOceanSurf(writeState, ResourceStates.UnorderedAccess);
		TransitionOceanSurf(writeNormal, ResourceStates.UnorderedAccess);
		_commandList.SetDescriptorHeaps(_oceanSurfHeap);
		_commandList.SetComputeRootSignature(_oceanSurf.Root);
		_commandList.SetPipelineState(_oceanSurf.Pipeline);
		foreach (((int tableFrame, int p), int first) in _oceanSurf.Tables)
		{
			if (tableFrame == frame)
			{
				_commandList.SetComputeRootDescriptorTable((uint)p, Offset(heap, increment, first));
			}
		}
		_commandList.Dispatch((uint)(OceanSurfEdge / 8), (uint)(OceanSurfEdge / 8), 1);
		// sub_141ec5410 rotates the slots on each step (read = previous write, write = the other), and between steps the
		// surface keeps the same maps. The viewer's ocean tables bind the maps per swap-chain slot, so the step's result is
		// copied into the other parity too: both slots then show the newest state on every frame until the next step, and
		// the next step still reads the newest state. PROVEN (BN, Anno1800.exe): the surface binder sub_141ec7e00 binds the pair
		// at watermgr +0xd0 + 8 x ((+0x194 >> 2) & 3), the slot the last step wrote, and +0x194 only rotates on a step, so between
		// steps the engine surface reads the newest state too (sub_141ec5350, the read slot, is the debug overlay only).
		TransitionOceanSurf(writeState, ResourceStates.CopySource);
		TransitionOceanSurf(writeNormal, ResourceStates.CopySource);
		TransitionOceanSurf(readState, ResourceStates.CopyDest);
		TransitionOceanSurf(readNormal, ResourceStates.CopyDest);
		_commandList.CopyResource(readState, writeState);
		_commandList.CopyResource(readNormal, writeNormal);
		// The surface samples both maps from every stage, so they rest in the combined read state.
		TransitionOceanSurf(writeState, OceanSurfReadState);
		TransitionOceanSurf(writeNormal, OceanSurfReadState);
		TransitionOceanSurf(readState, OceanSurfReadState);
		TransitionOceanSurf(readNormal, OceanSurfReadState);
		if (!_oceanSurfReported)
		{
			_oceanSurfReported = true;
			Vector2 origin = OceanSurfWindowOrigin();
			Console.WriteLine($"engine ocean: csPhysicalWaves dispatched {OceanSurfEdge / 8}x{OceanSurfEdge / 8} groups (8x8 block), window {OceanSurfWindowMetres} m at ({origin.X:0.###}, {origin.Y:0.###}), frame {frame} -> state parity {1 - frame}");
		}
	}

	private double? _oceanSurfLastStep;
	private long _oceanSurfSteps;
	private static double? _oceanSurfStepInterval;

	/// <summary>
	/// The surf step interval from Anno1800.exe: [0x14550d508] / N, N = the imm32 of MOV dword [rcx+0x70], N at 0x141cd0df4
	/// (C7 41 70 imm32). NaN when either read fails (then the step is skipped and NF-ENGINE-CONSTANT says why).
	/// </summary>
	private static double OceanSurfStepInterval()
	{
		if (_oceanSurfStepInterval is double cached)
		{
			return cached;
		}
		float numerator = IslandEditor.Core.Games.EngineConstant.Float(0x14550d508, "OceanSurfStepSeconds");
		byte[]? code = IslandEditor.Core.Games.GameExecutable.Anno1800?.Read(0x141cd0df4, 7, out _);
		double interval;
		if (code is [0xC7, 0x41, 0x70, ..] && System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(3, 4)) is int n and > 0)
		{
			interval = numerator / n;
			Console.WriteLine(FormattableString.Invariant($"engine ocean: csPhysicalWaves steps every {interval:0.#####} s of game time ([0x14550d508] {numerator:0.#####} / N {n} from 0x141cd0df4; sub_141ec5410), not every frame"));
		}
		else
		{
			Log.NotFound("NF-ENGINE-CONSTANT", "OceanSurfStepDivisor", "0x141cd0df4 is not MOV dword [rcx+0x70], imm32 - the surf step divisor cannot be read, so the surf simulation does not step");
			interval = double.NaN;
		}
		_oceanSurfStepInterval = interval;
		return interval;
	}

	private void TransitionOceanSurf(ID3D12Resource resource, ResourceStates after)
	{
		ResourceStates before = _oceanSurfStates.TryGetValue(resource, out ResourceStates known) ? known : ResourceStates.Common;
		if (before == after)
		{
			return;
		}
		_commandList.ResourceBarrierTransition(resource, before, after);
		_oceanSurfStates[resource] = after;
	}

	private void DisposeOceanSurf()
	{
		_oceanSurf?.Pipeline.Dispose();
		_oceanSurf?.Root.Dispose();
		_oceanSurf = null;
		foreach (ID3D12Resource? target in new[] { _oceanSurfState0, _oceanSurfState1, _oceanSurfNormal0, _oceanSurfNormal1, _oceanSurfSettings })
		{
			target?.Dispose();
		}
		_oceanSurfState0 = _oceanSurfState1 = _oceanSurfNormal0 = _oceanSurfNormal1 = null;
		_oceanSurfSettings = null;
		_oceanSurfStates.Clear();
		_oceanSurfHeap = null;
		_oceanSurfReady = false;
	}
}
