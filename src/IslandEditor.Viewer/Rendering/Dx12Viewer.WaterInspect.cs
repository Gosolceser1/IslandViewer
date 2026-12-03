using System.Globalization;
using System.Numerics;
using System.Reflection;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Effects;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using IslandEditor.Viewer.Water;
using Vortice.Direct3D12;
using static IslandEditor.Viewer.WaterText;

using IslandEditor.Core.Logging;

namespace IslandEditor.Viewer;

/// <summary>
/// The water inspector: picks the river/lake ribbons, the ocean patches, waterfall emitters, model_water parts and
/// cut-out volumes under the cursor, and writes out what the viewer holds and binds for the hit. Every value is read
/// from a viewer field, an upload buffer or the run log; where the viewer holds nothing the row says so.
/// </summary>
public sealed partial class Dx12Viewer
{

	/// <summary>The island's waterfall emitters as loaded (before the volume-line split), kept for the inspector.</summary>
	private WaterfallScene? _inspectWaterfalls;

	/// <summary>The water_inland_water / water_cluster_flow .fxo variants the shipped inland pass loaded.</summary>
	private (string Inland, string Cluster)? _inspectInlandFxo;

	/// <summary>Per inland object: the CPU positions of the geometry its draw uses (strip for rivers, list for lakes).</summary>
	private readonly Dictionary<int, (Vector3[] Vertices, uint[]? Indices)> _inspectInlandGeometry = [];

	/// <summary>Headless picks set this so the pick does not open the interactive Object Info window.</summary>
	public bool SuppressSelectionEvent { get; set; }

	/// <summary>The last water hit (headless <c>--pick</c> reads it).</summary>
	public WaterHit? LastWaterHit { get; private set; }

	/// <summary>The entries of the last selection, whatever was picked (headless <c>--pick</c> reads them).</summary>
	public IReadOnlyList<InfoEntry>? LastSelection { get; private set; }

	/// <summary>
	/// Headless pick at a back-buffer pixel: runs the same <see cref="SelectAt"/> a click runs and returns the
	/// published entries, or null when nothing is under the pixel.
	/// </summary>
	public IReadOnlyList<InfoEntry>? PickAt(int x, int y)
	{
		LastSelection = null;
		LastWaterHit = null;
		SelectAt(x, y);
		return LastSelection;
	}

	/// <summary>
	/// The back-buffer pixel of a headless pick target: <c>wf:N</c> = waterfall emitter N's box centre, <c>mw:N</c> = the N-th
	/// model_water instance, <c>cut:N</c> = the first placement of cut-out volume N, <c>world:x,y,z</c> = a world point.
	/// </summary>
	public bool TryPickPixel(string spec, out int x, out int y, out string what)
	{
		x = y = 0;
		what = spec;
		Vector3? point = null;
		string[] parts = spec.Split(':', 2);
		int n = parts.Length == 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) ? index : -1;
		switch (parts[0])
		{
			case "wf" when _inspectWaterfalls is { } falls && n >= 0 && n < falls.Emitters.Count:
				WaterfallEmitterInstance e = falls.Emitters[n];
				point = Vector3.Transform(e.System.Center, Matrix4x4.CreateScale(e.Scale) * Matrix4x4.CreateFromQuaternion(e.Rotation) * Matrix4x4.CreateTranslation(e.Position));
				what = $"particle stream {Path.GetFileName(e.System.Path)} {n} in {e.ConfigPath}";
				break;
			case "mw" when _propScene is { } scene && n >= 0:
				int[] water = Enumerable.Range(0, scene.Instances.Count).Where(i => scene.Instances[i].FileIndex >= 0 && scene.Instances[i].FileIndex < scene.Models.Count && scene.Models[scene.Instances[i].FileIndex].ModelWaterMaterial != null).ToArray();
				what = $"model_water: {water.Length} instance(s) on this island";
				if (n < water.Length && WaterRay.TryInstanceWorld(scene.Instances[water[n]], out Matrix4x4 world))
				{
					RdmMesh mesh = scene.Models[scene.Instances[water[n]].FileIndex].Mesh;
					point = Vector3.Transform((mesh.BoundsMin + mesh.BoundsMax) * 0.5f, world);
					what = $"model_water instance {water[n]} ({n} of {water.Length})";
				}
				break;
			case "cut" when _propScene is { } scene && n >= 0 && n < scene.CutoutVolumes.Count && scene.CutoutVolumes[n].Instances.Count > 0:
				if (WaterRay.TryInstanceWorld(scene.CutoutVolumes[n].Instances[0], out Matrix4x4 placed))
				{
					RdmMesh mesh = scene.CutoutVolumes[n].Mesh;
					point = Vector3.Transform((mesh.BoundsMin + mesh.BoundsMax) * 0.5f, placed);
					what = $"cut-out volume {n} {scene.CutoutVolumes[n].MeshPath}";
				}
				break;
			case "world":
				float[] xyz = parts.Length == 2 ? parts[1].Split(',').Select(v => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : float.NaN).ToArray() : [];
				if (xyz.Length == 3 && xyz.All(float.IsFinite))
				{
					point = new Vector3(xyz[0], xyz[1], xyz[2]);
				}
				break;
		}
		if (parts[0] == "cut")
		{
			what = $"cut-out: {_propScene?.CutoutVolumes.Count ?? 0} volume(s); " + what;
		}
		if (point is not { } p || _width <= 0 || _height <= 0)
		{
			return false;
		}
		Vector4 clip = Vector4.Transform(new Vector4(p, 1f), _camera.ViewProjection((float)_width / _height));
		if (clip.W <= 0f)
		{
			return false;
		}
		x = (int)MathF.Round(((clip.X / clip.W) + 1f) * 0.5f * _width);
		y = (int)MathF.Round((1f - (clip.Y / clip.W)) * 0.5f * _height);
		what += FormattableString.Invariant($" at ({p.X:0.##}, {p.Y:0.##}, {p.Z:0.##})");
		return x >= 0 && y >= 0 && x < _width && y < _height;
	}

	private void PublishSelection(IReadOnlyList<InfoEntry> entries)
	{
		LastSelection = entries;
		WriteClickReport(entries);
		if (!SuppressSelectionEvent)
		{
			SelectionChanged?.Invoke(entries);
		}
	}

	/// <summary>
	/// The nearest water hit closer than <paramref name="limit"/> (the terrain or prop distance). Publishes it and
	/// returns true; false leaves the prop/terrain selection to the caller.
	/// </summary>
	private bool TrySelectWater(Vector3 origin, Vector3 direction, float limit, float? propDistance)
	{
		WaterHit? hit = PickWater(origin, direction, limit);
		// A model_water hit at the prop's own distance is that prop: the water description replaces the generic one.
		if (hit is not { } water || (propDistance is { } prop && water.Distance > prop + 1e-4f))
		{
			return false;
		}
		LastWaterHit = water;
		Console.WriteLine(FormattableString.Invariant($"select   water {water.Kind} #{water.Index} at ({water.Point.X:0.##}, {water.Point.Y:0.##}, {water.Point.Z:0.##}), distance {water.Distance:0.##}"));
		PublishSelection(DescribeWater(water));
		return true;
	}

	/// <summary>Ray-casts every water surface and volume the viewer draws; the nearest wins.</summary>
	internal WaterHit? PickWater(Vector3 origin, Vector3 direction, float limit)
	{
		WaterHit? best = null;
		float nearest = limit;
		void Take(WaterHitKind kind, int index, int sub, float t)
		{
			if (t < nearest)
			{
				nearest = t;
				best = new WaterHit(kind, index, sub, t, origin + direction * t);
			}
		}

		// River and lake ribbons: the shipped inland geometry when that pass draws, else the ported RiverMesh.
		for (int o = 0; o < _inlandObjects.Count; o++)
		{
			(Vector3[] vertices, uint[]? indices) = InlandGeometry(o);
			float t = nearest;
			bool hit = indices == null
				? WaterRay.TriangleStrip(origin, direction, vertices, ref t)
				: WaterRay.TriangleList(origin, direction, vertices, indices, ref t);
			if (hit)
			{
				Take(_inlandObjects[o].Lake ? WaterHitKind.Lake : WaterHitKind.River, o, -1, t);
			}
		}

		// Ocean: the engine quadtree's leaf patches drawn this frame (Dx12Viewer.EngineOceanPatches, sub_141ec7a50); the
		// undisplaced surface is the sea plane (cMtxOceanLocal scales y by 0; cMtxOceanWorld keeps the identity translation y [0x145e64ec4], sub_141d1aa10).
		float seaLevel = IslandEditor.Core.Games.EngineConstant.Float(0x145e64ec4, "OceanWorldTranslationY");
		if (EngineOceanActive && _oceanPatches.Count > 0 && WaterRay.HorizontalPlane(origin, direction, seaLevel, out float sea) && sea < nearest)
		{
			Vector3 p = origin + direction * sea;
			for (int i = 0; i < _oceanPatches.Count; i++)
			{
				OceanLeafPatch leaf = _oceanPatches[i];
				if (p.X >= leaf.X && p.X <= leaf.X + leaf.Size && p.Z >= leaf.Z && p.Z <= leaf.Z + leaf.Size)
				{
					Take(WaterHitKind.Ocean, 0, i, sea);
					break;
				}
			}
		}

		// Waterfalls: the .rdp particle box Center +/- Extent (half size, WaterfallEffect.cs:29-32) under the placement
		// transform the waterfall pass writes (scale * rotation * translation, WaterfallPass ORIENTATION_TRANSFORM).
		if (_inspectWaterfalls is { } falls)
		{
			for (int e = 0; e < falls.Emitters.Count; e++)
			{
				WaterfallEmitterInstance emitter = falls.Emitters[e];
				Matrix4x4 world = Matrix4x4.CreateScale(emitter.Scale) * Matrix4x4.CreateFromQuaternion(emitter.Rotation) * Matrix4x4.CreateTranslation(emitter.Position);
				if (WaterRay.Box(origin, direction, emitter.System.Center, emitter.System.Extent, world, out float t))
				{
					Take(WaterHitKind.Waterfall, e, -1, t);
				}
			}
		}

		if (_propScene is { } scene)
		{
			// model_water parts: the part's own triangles under the placement transform.
			for (int i = 0; i < scene.Instances.Count; i++)
			{
				IslandPropInstance instance = scene.Instances[i];
				if (instance.FileIndex < 0 || instance.FileIndex >= scene.Models.Count || scene.Models[instance.FileIndex].ModelWaterMaterial == null
					|| !WaterRay.TryInstanceWorld(instance, out Matrix4x4 world))
				{
					continue;
				}
				float t = nearest;
				if (WaterRay.Mesh(origin, direction, scene.Models[instance.FileIndex].Mesh, world, ref t))
				{
					Take(WaterHitKind.ModelWater, i, -1, t);
				}
			}
			// Cut-out volumes: every placement of every volume the loader found (drawn or refused).
			for (int v = 0; v < scene.CutoutVolumes.Count; v++)
			{
				CutoutVolume volume = scene.CutoutVolumes[v];
				for (int p = 0; p < volume.Instances.Count; p++)
				{
					if (!WaterRay.TryInstanceWorld(volume.Instances[p], out Matrix4x4 world))
					{
						continue;
					}
					float t = nearest;
					if (WaterRay.Mesh(origin, direction, volume.Mesh, world, ref t))
					{
						Take(WaterHitKind.Cutout, v, p, t);
					}
				}
			}
		}
		return best;
	}

	/// <summary>
	/// The CPU positions of inland object <paramref name="o"/>, rebuilt by the same calls <c>UploadInlandMesh</c> makes
	/// (<see cref="InlandWaterStrip117.Build"/> for a river strip, <see cref="RiverMesh.EarClip"/> for a lake list).
	/// </summary>
	private (Vector3[] Vertices, uint[]? Indices) InlandGeometry(int o)
	{
		if (_inspectInlandGeometry.TryGetValue(o, out (Vector3[], uint[]?) cached))
		{
			return cached;
		}
		InlandObject item = _inlandObjects[o];
		(Vector3[], uint[]?) geometry;
		if (!item.Lake)
		{
			geometry = (InlandWaterStrip117.Build(item.Points, GameId.Anno1800).Select(vertex => vertex.Position).ToArray(), null);
		}
		else
		{
			Vector3[] ring = item.Points.Select(point => point.Position).ToArray();
			List<uint> indices = [];
			int fallbacks = 0;
			geometry = RiverMesh.EarClip(ring, indices, 0, ref fallbacks) ? (ring, indices.ToArray()) : ([], []);
		}
		_inspectInlandGeometry[o] = geometry;
		return geometry;
	}

	// ------------------------------------------------------------------ descriptions

	private IReadOnlyList<InfoEntry> DescribeWater(WaterHit hit)
	{
		List<InfoEntry> entries = [];
		List<string> logKeys = [];
		switch (hit.Kind)
		{
			case WaterHitKind.River:
			case WaterHitKind.Lake:
				DescribeInland(hit, entries, logKeys);
				break;
			case WaterHitKind.Ocean:
				DescribeOcean(hit, entries, logKeys);
				break;
			case WaterHitKind.Waterfall:
				DescribeWaterfall(hit, entries, logKeys);
				break;
			case WaterHitKind.ModelWater:
				DescribeModelWater(hit, entries, logKeys);
				break;
			case WaterHitKind.Cutout:
				DescribeCutout(hit, entries, logKeys);
				break;
		}
		if (hit.Kind == WaterHitKind.Waterfall && _inspectWaterfalls is { } streams && (uint)hit.Index < (uint)streams.Emitters.Count)
		{
			entries = LiveTrace.AppendDependencies(entries, streams.Emitters[hit.Index].ConfigPath, _textureReader);
		}
		return Provenance.Tag(LiveTrace.Append(entries));
	}

	private void Pick(List<InfoEntry> entries, WaterHit hit)
	{
		entries.Add(InfoEntry.Section("PICK"));
		entries.Add(InfoEntry.State("position", V(hit.Point)));
		entries.Add(InfoEntry.State("distance", N(hit.Distance)));
		// The camera at the click: everything view-dependent (reflection, fresnel, surf window, terrain LOD) follows it.
		const float Deg = 180f / MathF.PI;
		Vector3 eye = _camera.Position;
		Vector3 toPoint = hit.Point - eye;
		float grazing = toPoint.LengthSquared() > 0f ? MathF.Asin(Math.Clamp(-toPoint.Y / toPoint.Length(), -1f, 1f)) * Deg : 0f;
		entries.Add(InfoEntry.Section("CAMERA"));
		entries.Add(InfoEntry.State("eye", V(eye)));
		entries.Add(InfoEntry.State("target", V(_camera.Target)));
		entries.Add(InfoEntry.State("yaw / pitch", $"{N(_camera.Yaw * Deg)} deg / {N(_camera.Pitch * Deg)} deg"));
		entries.Add(InfoEntry.State("zoom distance", N(_camera.Distance)));
		entries.Add(InfoEntry.State("eye height above sea", N(eye.Y)));
		entries.Add(InfoEntry.State("field of view", $"{N(_camera.FieldOfView * Deg)} deg"));
		entries.Add(InfoEntry.State("forward", V(_camera.Forward)));
		entries.Add(InfoEntry.State("view angle to the picked water", $"{N(grazing)} deg below horizontal (90 = straight down)"));
		entries.Add(InfoEntry.Exe("surf window origin", $"{V2(OceanSurfWindowOrigin())} (follows the camera)", "window rule sub_141ec5e50"));
		AppendOceanScreenTexels(entries, hit.Point);
	}

	/// <summary>
	/// What the ocean pixel shader reads at the clicked pixel, read back from the GPU now: the scene colour behind the water
	/// (cColorBufferCopy, the refraction source) and the planar reflection (cReflectionColorMap, sampled near the same screen
	/// position), plus the seabed depth under the point from the height pages (the water thickness the colour depends on).
	/// </summary>
	private void AppendOceanScreenTexels(List<InfoEntry> entries, Vector3 point)
	{
		entries.Add(InfoEntry.Section("SCREEN INPUTS AT THE PIXEL (read back now)"));
		float aspect = (float)_width / _height;
		Vector4 clip = Vector4.Transform(new Vector4(point, 1f), _camera.ViewProjection(aspect));
		if (clip.W <= 0f)
		{
			entries.Add(new InfoEntry(InfoLineKind.Warn, "pixel", "the point is behind the camera", "gpu"));
			return;
		}
		float ndcX = clip.X / clip.W, ndcY = clip.Y / clip.W;
		int px = Math.Clamp((int)(((ndcX * 0.5f) + 0.5f) * _width), 0, _width - 1);
		int py = Math.Clamp((int)(((-ndcY * 0.5f) + 0.5f) * _height), 0, _height - 1);
		entries.Add(InfoEntry.State("pixel", FormattableString.Invariant($"({px}, {py}) of {_width}x{_height}")));
		float seabed = _terrain?.HeightPages is { } pages && pages.TryHeight(point.X, point.Z, out float h) ? h : float.NaN;
		entries.Add(InfoEntry.Field("seabed height under the point", float.IsNaN(seabed) ? "no height page covers the point (open sea)" : FormattableString.Invariant($"{seabed:0.##} m -> water thickness {Math.Max(0f, -seabed):0.##} m [height pages]")));
		WaitForFenceValue(_gpuFence.Signal(_queue));
		void Texel(string name, ID3D12Resource? resource, ResourceStates state)
		{
			if (resource == null)
			{
				entries.Add(new InfoEntry(InfoLineKind.Warn, name, "not created in this run", "gpu"));
				return;
			}
			ResourceDescription d = resource.Description;
			if (d.Format != Vortice.DXGI.Format.R16G16B16A16_Float || d.SampleDescription.Count > 1)
			{
				entries.Add(new InfoEntry(InfoLineKind.Warn, name, $"{d.Format} x{d.SampleDescription.Count}: this inspector reads single-sample R16G16B16A16_Float only", "gpu"));
				return;
			}
			int x = Math.Clamp((int)((long)px * (long)d.Width / _width), 0, (int)d.Width - 1);
			int y = Math.Clamp((int)((long)py * d.Height / _height), 0, (int)d.Height - 1);
			try
			{
				byte[] bytes = ReadBackSubresource(resource, 0, state, out uint pitch);
				int o = (int)(y * pitch) + (x * 8);
				float C(int i) => (float)BitConverter.UInt16BitsToHalf(BitConverter.ToUInt16(bytes, o + (i * 2)));
				entries.Add(new InfoEntry(InfoLineKind.Ok, name, FormattableString.Invariant($"{C(0):0.####}, {C(1):0.####}, {C(2):0.####}, a {C(3):0.###} at ({x}, {y}) of {d.Width}x{d.Height} [GPU: read back now]"), "gpu"));
			}
			catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidOperationException)
			{
				entries.Add(new InfoEntry(InfoLineKind.Error, name, $"readback failed: {exception.Message}", "gpu"));
			}
		}
		Texel("cColorBufferCopy (refraction source)", _sceneColorCopy, ResourceStates.PixelShaderResource);
		Texel("cReflectionColorMap (planar reflection)", _reflection?.Color, ResourceStates.PixelShaderResource);
		// The breaking-wave (surf) simulation at the point: both parity buffers, so a state that blew up (huge or NaN values)
		// or one frame's buffer differing from the other's shows directly. Window: sub_141ec5e50 origin, OceanSurfEdge texels.
		Vector2 surfOrigin = OceanSurfWindowOrigin();
		float sx = (point.X - surfOrigin.X) / OceanSurfWindowMetres, sz = (point.Z - surfOrigin.Y) / OceanSurfWindowMetres;
		entries.Add(InfoEntry.Derived("surf window uv at the point", FormattableString.Invariant($"{sx:0.###}, {sz:0.###} (inside 0..1 = simulated; outside = border 0)"), "pick point minus the sub_141ec5e50 window origin, over the window size"));
		if (sx is >= 0f and < 1f && sz is >= 0f and < 1f)
		{
			void SurfTexel(string name, ID3D12Resource? resource)
			{
				if (resource == null)
				{
					entries.Add(new InfoEntry(InfoLineKind.Warn, name, "not created", "gpu"));
					return;
				}
				int edge = (int)resource.Description.Width;
				int x = Math.Clamp((int)(sx * edge), 0, edge - 1), y = Math.Clamp((int)(sz * edge), 0, edge - 1);
				try
				{
					byte[] bytes = ReadBackSubresource(resource, 0, OceanSurfReadState, out uint pitch);
					int o = (int)(y * pitch) + (x * 8);
					float C(int i) => (float)BitConverter.UInt16BitsToHalf(BitConverter.ToUInt16(bytes, o + (i * 2)));
					float c0 = C(0), c1 = C(1), c2 = C(2), c3 = C(3);
					bool bad = !float.IsFinite(c0) || !float.IsFinite(c1) || !float.IsFinite(c2) || !float.IsFinite(c3) || MathF.Abs(c0) > 100f || MathF.Abs(c1) > 100f || MathF.Abs(c2) > 100f;
					entries.Add(new InfoEntry(bad ? InfoLineKind.Error : InfoLineKind.Ok, name, FormattableString.Invariant($"{c0:0.####}, {c1:0.####}, {c2:0.####}, {c3:0.####} at ({x}, {y}) of {edge}{(bad ? " - NOT FINITE / OUT OF RANGE" : "")} [GPU: read back now]"), "gpu"));
				}
				catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidOperationException)
				{
					entries.Add(new InfoEntry(InfoLineKind.Error, name, $"readback failed: {exception.Message}", "gpu"));
				}
			}
			SurfTexel("cPhysicalWavesMap0 parity 0 (state)", _oceanSurfState0);
			SurfTexel("cPhysicalWavesMap0 parity 1 (state)", _oceanSurfState1);
			SurfTexel("cPhysicalWavesMap1 parity 0 (normal/choppy)", _oceanSurfNormal0);
			SurfTexel("cPhysicalWavesMap1 parity 1 (normal/choppy)", _oceanSurfNormal1);
		}
		// The depth the ocean reconstructs the scene behind the water from (water_ocean.fx:470-500): open sea must read the
		// cleared far depth (1.0) so viewDepth saturates to 1 and the refraction (here the sky) is not mixed in.
		if (_depthSampleZero?.Target is { } depth && depth.Description.Format == Vortice.DXGI.Format.R32_Float)
		{
			try
			{
				byte[] bytes = ReadBackSubresource(depth, 0, ResourceStates.PixelShaderResource, out uint pitch);
				float z = BitConverter.ToSingle(bytes, (int)(py * pitch) + (px * 4));
				entries.Add(new InfoEntry(z >= 0.9999f ? InfoLineKind.Ok : InfoLineKind.Warn, "cDepthBufferCopy (scene depth behind the water)",
					FormattableString.Invariant($"{z:0.#######} at ({px}, {py}) {(z >= 0.9999f ? "(far: open sea reads deep)" : "(not far: the ocean treats the water here as this thick only)")} [GPU: read back now]"), "gpu"));
			}
			catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidOperationException)
			{
				entries.Add(new InfoEntry(InfoLineKind.Error, "cDepthBufferCopy", $"readback failed: {exception.Message}", "gpu"));
			}
		}
		else
		{
			entries.Add(new InfoEntry(InfoLineKind.Warn, "cDepthBufferCopy", "the single-sample R32 depth copy does not exist in this run (no MSAA?) - not read back", "gpu"));
		}
	}

	private static string V2(Vector2 v) => FormattableString.Invariant($"{v.X:0.###}, {v.Y:0.###}");

	private void DescribeInland(WaterHit hit, List<InfoEntry> entries, List<string> logKeys)
	{
		InlandObject item = _inlandObjects[hit.Index];
		WaterSpline? spline = _terrain?.WaterSplines.FirstOrDefault(s => item.Points.Count > 0 && s.Knots.Any(knot => ReferenceEquals(knot, item.Points[0])));
		string kind = item.Lake ? "Lake" : "River";
		entries.Add(new InfoEntry(InfoLineKind.Title, $"{kind} {item.Label}", "water"));
		Pick(entries, hit);
		entries.Add(InfoEntry.Exe("inland object", $"#{hit.Index} of {_inlandObjects.Count}", "draw list sorted by RenderOrder, FUN_141f28cd0"));

		entries.Add(InfoEntry.Section("SPLINE"));
		entries.Add(InfoEntry.Island("GUID", spline?.Guid ?? "(none)", "GUID of the placed object"));
		entries.Add(InfoEntry.Island("kind", spline?.Kind ?? kind, "River / Lake node"));
		entries.Add(InfoEntry.Island("container", spline?.Container ?? "(none)", "container node"));
		entries.Add(InfoEntry.Island("knots", $"{spline?.Knots.Count ?? 0} declared, {item.Points.Count} used (the engine keeps every knot), {spline?.MalformedKnots ?? 0} malformed", "BezierPath/Path/BezierCurve knots (p, i, o, w, u0)"));
		float[] widths = item.Points.Where(k => k.Width is not null).Select(k => k.Width!.Value).ToArray();
		entries.Add(widths.Length > 0
			? InfoEntry.Island("width range", $"{N(widths.Min())} .. {N(widths.Max())}", "knot <w> values")
			: Note("width range", item.Lake ? "a Lake path carries no width" : "no knot carries a width"));
		entries.Add(InfoEntry.Island("flow speed (u0)", $"{item.Points.Count(k => k.FlowSpeed != null)}/{item.Points.Count} knot(s) carry one", "knot <u0> values"));
		entries.Add(InfoEntry.Derived("bounds XZ", $"{V(item.BoundsMin)} .. {V(item.BoundsMax)}", "knots p +/- w x [0x14550d700] (river) / the points (lake), the engine bounds rule"));

		string serializer = item.Lake ? "CPropertyLake FUN_14105e000" : "CPropertyRiver FUN_140da6080";
		entries.Add(InfoEntry.Section("PROPERTIES"));
		entries.Add(spline?.WaterColorArgb is { } argb
			? InfoEntry.Island("WaterColor", $"0x{argb:X8} ({spline.WaterColorText})", "<WaterColor>")
			: Warn("WaterColor", $"0x{RiverMesh.DefaultWaterColorArgb(item.Lake):X8} (absent in the document, so the serializer default applies) [EXE {serializer} immediate, read from Anno1800.exe]", "default"));
		entries.Add(InfoEntry.Derived("cInlandWaterColor", V(item.Color), "WaterColor bytes R, G, B / 255 ([0x14550de68]), sub_141e42910"));
		entries.Add(Declared("Turbidity", spline?.Turbidity, N(item.Turbidity), serializer));
		entries.Add(Declared("RenderFlags", spline?.RenderFlags, item.Flags.ToString(CultureInfo.InvariantCulture), serializer));
		entries.Add(Declared("RenderOrder", spline?.RenderOrder, item.Order.ToString(CultureInfo.InvariantCulture), serializer));

		entries.Add(InfoEntry.Section("TECHNIQUE"));
		InlandPass[] passes = item.Lake ? [_inlandLake!] : [_inlandClearDepth!, _inlandRiver!];
		string[] roles = item.Lake ? ["lake"] : ["clear depth", "river"];
		for (int p = 0; p < passes.Length; p++)
		{
			InlandPass? pass = passes[p];
			// One row per pass, named by its role, so the two river passes do not read as one duplicated row.
			string term = $"technique: {roles[p]}";
			if (pass == null)
			{
				entries.Add(Error(term, "the shipped pass was not created", "pipeline"));
				continue;
			}
			entries.Add(Ok(term, $"{pass.Technique.Name} (topology {pass.Technique.Topology}, {pass.Technique.Passes.Count} pass(es)), stencil ref {pass.StencilRef} [DATA technique and state block of the shipped .fxo variant]", "pipeline"));
		}
		entries.Add(_inspectInlandFxo is { } fxo
			? InfoEntry.Field(".fxo variant", $"{fxo.Inland}; flow {fxo.Cluster} [DATA shipped shader cache variant{Provenance.ReadNote(fxo.Inland)}]")
			: Warn(".fxo variant", "the shipped inland pass did not load (ported river shading)"));

		entries.Add(InfoEntry.Section("CLUSTER FLOW"));
		if (item.Cluster >= 0 && item.Cluster < _inlandClusters.Count)
		{
			InlandCluster cluster = _inlandClusters[item.Cluster];
			entries.Add(InfoEntry.Derived("cluster", $"#{item.Cluster}: {cluster.Width}x{cluster.Height} texels, origin {V(cluster.Origin)}", "river knot boxes grouped and rasterised by the shipped water_cluster_flow.fx; the grouping rule is a viewer rule (engine rule differs, audit row 6)"));
		}
		else
		{
			entries.Add(Note("cluster", item.Lake ? "lakes are not drawn into a flow cluster (FUN_141e41870 draws type 1 only)" : "no cluster"));
		}

		AppendWaterInfos(entries, hit.Point);
		AppendInlandConstants(entries, hit.Index);
		AppendInlandSlots(entries, passes, Math.Max(0, item.Cluster));
		logKeys.AddRange([item.Label, "shipped inland", "water.inland", item.Lake ? "lake" : "river"]);
	}

	/// <summary>The island's WaterInfos / WaterFlow cell under the point, at the footprint uv the ocean pass uses (Water.hlsl WaterInfo).</summary>
	private void AppendWaterInfos(List<InfoEntry> entries, Vector3 point)
	{
		entries.Add(InfoEntry.Section("WATER INFOS"));
		Vector4 footprint = _water?.Footprint ?? Vector4.Zero;
		entries.Add(InfoEntry.Derived("footprint", $"{N(footprint.X)}, {N(footprint.Y)} .. {N(footprint.Z)}, {N(footprint.W)}; bound {(_water?.WaterInfosBound ?? false)}", "island terrain extent the water info grid covers"));
		foreach ((string name, WaterGrid? grid, string channels) in new[]
		{
			("WaterInfos", _terrain?.WaterInfos, "r depth, g coast waves, b beach/cliff, a static foam (functions_water.fxh:45-63)"),
			("WaterFlow", _terrain?.WaterFlow, "rg flow dir, b coast distance, a unused (functions_water.fxh:56-63)"),
		})
		{
			if (grid is not { Width: > 0, Height: > 0 } || grid.Data.Length < grid.Cells * 4)
			{
				entries.Add(Warn(name, "NOT FOUND: the island ships no grid", "reader"));
				continue;
			}
			Vector2 size = new(footprint.Z - footprint.X, footprint.W - footprint.Y);
			if (size.X <= 0f || size.Y <= 0f)
			{
				entries.Add(Warn(name, "no island footprint", "reader"));
				continue;
			}
			int x = (int)MathF.Floor((point.X - footprint.X) / size.X * grid.Width);
			int z = (int)MathF.Floor((point.Z - footprint.Y) / size.Y * grid.Height);
			if (x < 0 || z < 0 || x >= grid.Width || z >= grid.Height)
			{
				entries.Add(Note(name, $"outside the {grid.Width}x{grid.Height} grid; the shader returns the session fill (1, 1, 0, 0) here"));
				continue;
			}
			int at = ((z * grid.Width) + x) * 4;
			entries.Add(InfoEntry.Field(name, $"cell ({x}, {z}) of {grid.Width}x{grid.Height} = {grid.Data[at]} {grid.Data[at + 1]} {grid.Data[at + 2]} {grid.Data[at + 3]} (nearest; the shader samples linear) - {channels} [DATA {grid.Path} in {Provenance.IslandDocument()}]"));
		}
	}

	/// <summary>The object's cbInlandWater block, read back from the upload buffer the draw binds, decoded by the shader's RDEF layout.</summary>
	private void AppendInlandConstants(List<InfoEntry> entries, int o)
	{
		entries.Add(InfoEntry.Section("cbInlandWater"));
		if (_inlandObjectConstants == null || _inlandBuffers == null || !_inlandBuffers.TryGetValue("cbInlandWater", out DxbcShader.ConstantBuffer? layout) || layout.Variables == null)
		{
			entries.Add(Warn("block", "the shipped inland constants were not created", "upload"));
			return;
		}
		byte[] block = _inlandObjectConstants.Map<byte>(0, InlandObjectBlockBytes * _inlandObjects.Count).Slice(o * InlandObjectBlockBytes, InlandObjectBlockBytes).ToArray();
		_inlandObjectConstants.Unmap(0, null);
		foreach (DxbcShader.Variable variable in layout.Variables)
		{
			if (variable.Offset + variable.Size > block.Length)
			{
				continue;
			}
			int offset = variable.Offset;
			string value = variable.Name.Contains("Flags", StringComparison.Ordinal)
				? "0x" + BitConverter.ToUInt32(block, offset).ToString("X", CultureInfo.InvariantCulture)
				: string.Join(", ", Enumerable.Range(0, variable.Size / 4).Select(i => N(BitConverter.ToSingle(block, offset + (i * 4)))));
			entries.Add(InfoEntry.Field(variable.Name, $"{value}  (+0x{variable.Offset:X}) [GPU UPLOAD: read from the block this draw binds; layout from the shader RDEF]"));
		}
	}

	/// <summary>Every SRV the pass's shaders name, with the resource the inland table writer puts there.</summary>
	private void AppendInlandSlots(List<InfoEntry> entries, IEnumerable<InlandPass?> passes, int cluster)
	{
		entries.Add(InfoEntry.Section("SRV SLOTS"));
		HashSet<string> seen = new(StringComparer.Ordinal);
		foreach (InlandPass? pass in passes)
		{
			if (pass == null)
			{
				continue;
			}
			foreach (((char stage, string kind, uint space, uint register), string name) in pass.Names.OrderBy(pair => pair.Key.Item3).ThenBy(pair => pair.Key.Item4))
			{
				if (kind != "srv" || !seen.Add(name))
				{
					continue;
				}
				if (space == 1)
				{
					// The space-1 table is the shared per-frame global layout (AllocateInlandTables skips it); its writer is not this table's.
					entries.Add(Note($"{stage}s t{register} space1 {name}", "shared global table (ShippedGlobalSlots), not written by the inland table writer"));
					continue;
				}
				(ID3D12Resource? resource, string rule) = InlandSrvSource(name, cluster);
				string term = $"{stage}s t{register} space{space} {name}";
				// <CloudBoxDensePath> is empty in all 82 shipped ambient documents and what the engine binds to
				// cCloudBoxDense is UNKNOWN (docs/anno1800/engine/ENGINE-ATMOSPHERE-IMPL.md:492); the water gate
				// records the null on all 115 water islands and RO-SKY reports it. A known absence is not an error.
				entries.Add(resource == null && name == "cCloudBoxDense"
					? Note(term, "null: <CloudBoxDensePath> is empty in all 82 shipped ambient documents, so nothing ships to bind; what the engine binds is UNKNOWN (reported as RO-SKY)")
					: SlotRow(term, resource, rule));
			}
		}
		entries.Add(Note("source", "resolved by WriteInlandDescriptor's name rule from the viewer fields it reads; recreated water slots come from the table writer's own record (_inlandSlotSources)"));
	}

	private (ID3D12Resource? Resource, string Rule) InlandSrvSource(string name, int cluster)
	{
		if (_inlandSlotSources.TryGetValue(name, out (int Slot, ID3D12Resource? Resource) recorded))
		{
			return (recorded.Resource, $"water slot {recorded.Slot} (recorded at the table write)");
		}
		InlandCluster? flow = cluster < _inlandClusters.Count ? _inlandClusters[cluster] : null;
		(ID3D12Resource? resource, string rule) = name switch
		{
			"cDepthBufferCopy" => (_depthSampleZero?.Target ?? _depthCopy, _depthSampleZero?.Target != null ? "MSAA sample-0 depth copy" : "depth copy"),
			"cInlandWaterClusterFlowTex" => (flow?.Flow, $"cluster #{cluster} flow"),
			"cFlowTerrainHeightTex" => (_shippedHeightTexture, "shipped height texture"),
			"cNoiseTex" => (_inlandNoiseTex, "engine noise texture"),
			"cWaterDuckweedMap" => (_inlandDuckweed, "engine duckweed"),
			"cWaterDuckweedNormMap" => (_inlandDuckweedNorm, "engine duckweed normal"),
			"cSkyRenderTarget" => (_skyCube, "shipped sky cube"),
			"cCloudBoxSparse" => (_skyPass?.CloudBoxSparseTexture, "ambient cloud box"),
			"cCloudBoxDense" => (_skyPass?.CloudBoxDenseTexture, "ambient cloud box"),
			"cSkyBoxNight" => (_skyPass?.NightSkyBoxTexture, "ambient night box"),
			"cScreenReflectColorMap" => (_ssrColor, "inland SSR"),
			"cScreenReflectNormalMap" => (_ssrNormal, "inland SSR"),
			"cScreenReflectFirstBlurPass" => (_ssrBlur, "inland SSR"),
			"cScreenReflectMap" => (_ssrResult, "inland SSR"),
			"cScreenReflectStencilMap" => (_ssrDepth, "inland SSR stencil plane"),
			_ => ((ID3D12Resource?)null, "no viewer resource is wired to this name"),
		};
		if (_inlandUnboundReported.Contains(name))
		{
			return (null, "null view (reported as unbound)");
		}
		return (resource, rule);
	}

	private static InfoEntry SlotRow(string term, ID3D12Resource? resource, string rule)
	{
		if (resource == null)
		{
			return Error(term, $"null view - {rule}", "bind");
		}
		string label = ResourceLabel(resource);
		return Placeholders.NameOf(resource) is { } placeholder
			? Warn(term, $"PLACEHOLDER {placeholder}: {label} - {rule}", "bind")
			: Ok(term, $"{label} - {rule}", "bind");
	}

	private static string ResourceLabel(ID3D12Resource resource)
	{
		string name;
		try
		{
			name = resource.Name;
		}
		catch (Exception exception) when (exception is SharpGen.Runtime.SharpGenException or InvalidOperationException)
		{
			name = "";
		}
		ResourceDescription d = resource.Description;
		string shape = d.Dimension == ResourceDimension.Buffer ? $"buffer {d.Width:N0} B" : $"{d.Width}x{d.Height}x{d.DepthOrArraySize} {d.Format} mips {d.MipLevels}";
		return $"{(string.IsNullOrEmpty(name) ? "(unnamed)" : name)} {shape}";
	}

	private void DescribeOcean(WaterHit hit, List<InfoEntry> entries, List<string> logKeys)
	{
		entries.Add(new InfoEntry(InfoLineKind.Title, "Ocean", "water"));
		Pick(entries, hit);
		entries.Add(InfoEntry.Section("PATCH"));
		if (hit.Sub >= 0 && hit.Sub < _oceanPatches.Count)
		{
			OceanLeafPatch leaf = _oceanPatches[hit.Sub];
			int cells = Math.Max(1, _oceanCells >> leaf.Level);
			int codes = leaf.SetIndex - (leaf.Level * 81);
			int left = codes / 27, right = codes / 9 % 3, bottom = codes / 3 % 3, top = codes % 3;
			string Edge(int code) => code switch { 0 => "0 (same or finer)", 1 => "1 (neighbour 2x coarser)", _ => "2 (neighbour 4x coarser)" };
			entries.Add(Ok("leaf patch", $"#{hit.Sub} of {_oceanPatches.Count} drawn this frame: origin {N(leaf.X)}, {N(leaf.Z)}, size {N(leaf.Size)} m (sub_141ec7a50)", "draw"));
			entries.Add(InfoEntry.Exe("level", $"{leaf.Level} of {_oceanLevels} -> {cells}x{cells} cells, {N(leaf.Size / cells)} m per cell (scale = size / (cells >> level), sub_141d1aa10)", "quadtree split sub_141ec7a50, threshold read from the exe"));
			entries.Add(InfoEntry.Exe("seam codes", $"left {Edge(left)}, right {Edge(right)}, -z {Edge(bottom)}, +z {Edge(top)}", "neighbour codes sub_141ec76d0"));
			OceanIndexSet set = leaf.SetIndex < _oceanSetRanges.Length ? _oceanSetRanges[leaf.SetIndex] : new OceanIndexSet(-1, 0, -1, 0);
			entries.Add(set.StripCount + set.ListCount > 0
				? Ok("index set", $"#{leaf.SetIndex} = watermgr+0x200 + 24 x set (sub_141ec29b0): strip {set.StripCount} indices from {set.StripStart} ({Math.Max(0, set.StripCount - 2)} triangles, WaterFFT_TriStrip, back faces culled), edge list {set.ListCount} indices from {set.ListStart} ({set.ListCount / 3} triangles, WaterFFT_TriList, no cull)", "draw")
				: Error("index set", $"#{leaf.SetIndex} has no indices in the built OceanIB", "draw"));
			entries.Add(InfoEntry.State("this frame", $"{_oceanPatches.Count} leaf draw(s), {_oceanPatchesCulled} record(s) culled by the view box, {_oceanPatchesSkipped} past upload capacity"));
		}
		else
		{
			entries.Add(Error("leaf patch", "the engine ocean drew no leaf under this point this frame", "draw"));
		}
		entries.Add(Note("height", $"undisplaced surface y = {N(IslandEditor.Core.Games.EngineConstant.Float(0x145e64ec4, "OceanWorldTranslationY"))} (cMtxOceanLocal scales y by 0; cMtxOceanWorld keeps the identity translation y [0x145e64ec4], sub_141d1aa10)"));

		entries.Add(InfoEntry.Section("AMBIENT WATER"));
		if (_waterPlane is { } plane)
		{
			entries.Add(InfoEntry.Field("source", plane.Source + $" [DATA the ambient document{Provenance.ReadNote(AmbientDoc(plane.Source))}]"));
			entries.Add(InfoEntry.Derived("Color (deep)", V(plane.Color), "pow(<WaterColorDeep>, 2.2) per the engine (0x141dab15d)"));
			entries.Add(InfoEntry.Derived("Shallow", V(plane.Shallow), "pow(<WaterColorShallow>, 2.2) per the engine (0x141dab15d)"));
			if (plane.Document is { } authoredColour)
			{
				// The two rows above are the engine's linear values (pow(sRGB, 2.2), 0x141dab15d); these
				// are the document's triples verbatim, so a linearised number cannot read as a bad read.
				entries.Add(InfoEntry.Data("<WaterColorDeep>", authoredColour.Deep is { } deepRgb ? V(deepRgb) : "NOT FOUND", AmbientDoc(plane.Source), "<Water><WaterColorDeep>"));
				entries.Add(InfoEntry.Data("<WaterColorShallow>", authoredColour.Shallow is { } shallowRgb ? V(shallowRgb) : "NOT FOUND", AmbientDoc(plane.Source), "<Water><WaterColorShallow>"));
				entries.Add(Note("colour decode", "the Color (deep)/Shallow rows above are the engine's linear values, pow(authored sRGB, 2.2) (0x141dab15d); these rows are the document's triples verbatim"));
			}
			entries.Add(InfoEntry.Data("ViewDepth", N(plane.ViewDepth), AmbientDoc(plane.Source), "<Water><ViewDepth>"));
			entries.Add(InfoEntry.Data("LightDepth", N(plane.LightDepth), AmbientDoc(plane.Source), "<Water><LightDepth>"));
			entries.Add(InfoEntry.Data("Absorption", N(plane.Absorption), AmbientDoc(plane.Source), "<Water><Absorption>"));
			entries.Add(plane.CausticsIntensity is { } caustics ? InfoEntry.Data("CausticsIntensity", N(caustics), AmbientDoc(plane.Source), "<Water><CausticsIntensity>") : Warn("CausticsIntensity", "NOT FOUND in the document", "reader"));
			entries.Add(InfoEntry.Derived("extent", $"{N(plane.MinX)}, {N(plane.MinZ)} .. {N(plane.MaxX)}, {N(plane.MaxZ)}", "the session/island extent the sea covers"));
			if (_water != null)
			{
				(float absorption, float causticsFrame, float lightDepth, float viewDepth) = _water.FrameWaterValues;
				entries.Add(InfoEntry.Field("frame values", $"absorption {N(absorption)}, caustics {N(causticsFrame)}, light depth {N(lightDepth)}, view depth {N(viewDepth)}; deep colour {V(_water.DeepColour)} [GPU UPLOAD: the cbWater values written this frame]"));
			}
		}
		else
		{
			entries.Add(Error("block", "NOT FOUND: the session has no water plane", "reader"));
		}

		entries.Add(InfoEntry.Section("FFT"));
		if (_waterPlane?.Fft is { } fft)
		{
			foreach (PropertyInfo property in typeof(OceanFftConstants).GetProperties(BindingFlags.Public | BindingFlags.Instance))
			{
				if (property.Name is nameof(OceanFftConstants.SceneSeconds) or nameof(OceanFftConstants.WaveTime))
				{
					// The ambient record is the load-time snapshot (SceneSeconds 0); the chain writes the live
					// cWaveTime per frame (ShippedOceanFftChain.WriteWaveTime), shown on the "chain" row.
					entries.Add(Note(property.Name, "load-time snapshot field; the live value is cWaveTime on the chain row"));
					continue;
				}
				if (property.GetIndexParameters().Length == 0)
				{
					string value = Convert.ToString(property.GetValue(fft), CultureInfo.InvariantCulture) ?? "";
					entries.Add(InfoEntry.Field(property.Name, FftFieldSource(property.Name, value, _waterPlane?.Source, _waterPlane?.Document?.WindDirection is not null)));
				}
			}
		}
		else
		{
			entries.Add(Warn("constants", "NOT FOUND: the ambient block carries no FFT constants", "reader"));
		}
		if (_waterPlane?.Document is { } authored)
		{
			// The block above is the engine's cbuffer: <WaveAmplitude> x 1e-8, <WaveSeed> x 10,
			// <WaveSize> -> cWaveWindSpeed, <WaveChoppiness> -> cChoppyScale, <WindDamping> ->
			// cWaveWindDamping. Printing the authored values beside them keeps a scaled number
			// (2.5E-09, seed 130) from reading as a reader error when the document says 0.25 / 13.
			entries.Add(Note("authored <Water>", "the document values the derived FFT block above was built from; the scales are read from Anno1800.exe (amplitude x [0x14550d410], seed x the LEA/ADD at 0x141d1836d, writer sub_141d18260); <WaveSize> -> cWaveWindSpeed, <WaveChoppiness> -> cChoppyScale, <WindDamping> -> cWaveWindDamping"));
			entries.Add(InfoEntry.Data("<WaveAmplitude>", authored.WaveAmplitude is { } amplitude ? N(amplitude) : "NOT FOUND", AmbientDoc(_waterPlane?.Source), "<Water><WaveAmplitude>"));
			entries.Add(InfoEntry.Data("<WaveSize>", authored.WaveSize is { } wind ? N(wind) : "NOT FOUND", AmbientDoc(_waterPlane?.Source), "<Water><WaveSize>"));
			entries.Add(InfoEntry.Data("<WaveChoppiness>", authored.WaveChoppiness is { } choppy ? N(choppy) : "NOT FOUND", AmbientDoc(_waterPlane?.Source), "<Water><WaveChoppiness>"));
			entries.Add(InfoEntry.Data("<WindDamping>", authored.WindDamping is { } damping ? N(damping) : "NOT FOUND", AmbientDoc(_waterPlane?.Source), "<Water><WindDamping>"));
			entries.Add(InfoEntry.Data("<WaveSeed>", authored.WaveSeed is { } seed ? N(seed) : "NOT FOUND", AmbientDoc(_waterPlane?.Source), "<Water><WaveSeed>"));
		}
		entries.Add(OceanFftActive
			? Ok("chain", "the shipped ocean FFT chain runs every frame (UpdateWaveSpectrumCS / FftCS1 / FftCS2 / OceanFFTWrapUp, EngineOceanFft)", "pass")
			: Error("chain", "the shipped ocean FFT chain is not running in this run (see NF-OCEAN-FFT)", "pass"));
		// The constants the ENGINE ocean draw uploaded this frame (WriteOceanConstants records every value it writes),
		// not a recomputation at click time.
		entries.Add(InfoEntry.Section("OCEAN CONSTANTS (uploaded this frame)"));
		foreach ((string name, string value) in EngineOceanConstants.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			entries.Add(InfoEntry.Field(name, value + " [GPU UPLOAD: written this frame]"));
		}
		if (EngineOceanConstants.Count == 0)
		{
			entries.Add(Error("constants", "the engine ocean wrote no constants yet in this run", "upload"));
		}

		AppendWaterInfos(entries, hit.Point);

		entries.Add(InfoEntry.Section("SURF / STENCIL"));
		entries.Add(_oceanSurfReady
			? Ok("physical waves", $"the shipped csPhysicalWaves runs every frame ({EngineOceanSurfVariant ?? "variant"}; window per sub_141ec5e50)", "pass")
			: Error("physical waves", "csPhysicalWaves is not running in this run (see NF-OCEAN-SURF / RO-OCEAN-SURF)", "pass"));
		if (_water != null)
		{
			WaterStencil s = _water.Stencil;
			entries.Add(InfoEntry.Field("stencil", $"water ref {s.WaterRef}, ocean cut-out ref {s.OceanCutoutRef}, ocean ref {s.OceanRef} ({s.OceanFunc}, depth {s.OceanDepthFunc}); surface ref {s.SurfaceRef} read 0x{s.SurfaceReadMask:X} write 0x{s.SurfaceWriteMask:X} ({s.SurfaceFunc}) [DATA WATER_STENCIL_REF / WATER_CUTOUT_STENCIL_REF in data/shaders/include/defines.fxh; functions and masks from the shipped state blocks]"));
			// What the ENGINE ocean draw binds (Dx12Viewer.EngineOcean records every reflected input at its table write),
			// not the retired WaterPass slot table, which no drawn surface reads.
			entries.Add(InfoEntry.Section("OCEAN SHADER INPUTS"));
			foreach ((string name, string bound) in EngineOceanBindings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
			{
				// A null whose reason is that the game data itself has no file (NOT PRESENT) is what the engine binds too:
				// a note, not an error. Any other null is a viewer gap.
				entries.Add(bound.StartsWith("**NULL**", StringComparison.Ordinal) && bound.Contains("NOT PRESENT in game data", StringComparison.Ordinal) ? Note(name, bound + " - same as the engine, not a viewer gap")
					: bound.StartsWith("**NULL**", StringComparison.Ordinal) ? Error(name, bound, "bind")
					: bound.StartsWith("**NEUTRAL**", StringComparison.Ordinal) ? Warn(name, bound, "bind")
					: Ok(name, bound, "bind"));
			}
			if (EngineOceanBindings.Count == 0)
			{
				entries.Add(Error("inputs", "the engine ocean table has not been written in this run", "bind"));
			}
		}
		logKeys.AddRange(["RO-WATER", "NF-WATER", "water.patch", "water.fft", "ocean"]);
	}

	private void DescribeWaterfall(WaterHit hit, List<InfoEntry> entries, List<string> logKeys)
	{
		WaterfallEmitterInstance e = _inspectWaterfalls!.Emitters[hit.Index];
		// Named by what it is: the stream's own .rdp particle system, placed by its .cfg (the quad pass draws every placed
		// particle stream - smoke, fire, steam, waterfalls - not only waterfalls).
		entries.Add(new InfoEntry(InfoLineKind.Title, $"Particle effect {Path.GetFileNameWithoutExtension(e.System.Path)}", $"in {Path.GetFileName(e.ConfigPath)}"));
		Pick(entries, hit);
		entries.Add(InfoEntry.Section("EFFECT"));
		entries.Add(InfoEntry.Field(".cfg", e.ConfigPath));
		entries.Add(InfoEntry.Data("emitter", $"#{e.Emitter.Index} {e.Emitter.Name ?? "(unnamed)"} of {e.Effect.Emitters.Count}", e.ConfigPath, "emitter list"));
		entries.Add(InfoEntry.Field(".rdp systems", string.Join("; ", e.Effect.ParticlePaths)));
		entries.Add(InfoEntry.Field("this stream", e.System.Path));
		bool volumeLine = _vlDraws.Any(draw => ReferenceEquals(draw.Emitter, e));
		entries.Add(InfoEntry.Data("pass", volumeLine ? "shipped volume line" : "shipped particle quad pass", e.System.Path, "material LineType (1 = volume line)"));
		entries.Add(InfoEntry.Island("placement", $"{V(e.Position)}, scale {N(e.Scale)}", "the placed object's Position / Direction / Scale"));
		entries.Add(InfoEntry.Data("box", $"centre {V(e.System.Center)}, half extent {V(e.System.Extent)}", e.System.Path, "<Center> / <Extent>"));

		entries.Add(InfoEntry.Section("SIMULATION"));
		entries.Add(InfoEntry.Data("loop", $"{e.System.Looped}; {e.System.FrameCount} frame(s) x {N(e.System.FrameTime)} ms x TimeScale = {e.LoopSeconds:0.###} s", e.System.Path, "<Looped> <FrameCount> <FrameTime>, times the .cfg TimeScale"));
		entries.Add(e.Emitter.TimeScale is { } declared ? InfoEntry.Data("TimeScale", $"{N(e.TimeScale)} (emitter declares {N(declared)})", e.ConfigPath, "emitter <TimeScale>") : InfoEntry.Exe("TimeScale", N(e.TimeScale), "absent in the .cfg: the emitter reset default"));
		entries.Add(InfoEntry.Data("particles", $"{e.System.ParticleCount}, {e.System.TotalTickCount} tick(s)", e.System.Path, "<ParticleCount>, P_Starts/P_Ends"));
		double loop = Math.Max(0.0001, e.LoopSeconds);
		entries.Add(InfoEntry.Derived("current age", $"{(SceneSeconds / loop) % 1.0:0.####} of the loop (scene {SceneSeconds:0.###} s)", "frac(scene seconds / loop), the engine age formula; the scene clock is viewer state"));
		entries.Add(Warn("desync", "per-instance age desync ((ptr & 0xfff) % 37) / 37 (0x141cb48f0) needs the engine's effect instance pointer; offset 0, looped copies run in phase [VIEWER RULE: offset 0 stands in for the pointer-based desync]", "RO-WATERFALL-DESYNC"));

		entries.Add(InfoEntry.Section("TEXTURES"));
		entries.Add(InfoEntry.Field("atlas", e.TextureAtlas ?? e.System.TexturePath ?? "(none)"));
		entries.Add(InfoEntry.Field("movie", e.MovieTexturePath ?? "(none)"));
		entries.Add(InfoEntry.Derived("baked tracks", $"{e.Textures.FrameCount} frame(s)", "T_Positions/T_Rotations/T_Scales/T_Colors of the .rdp baked into textures"));
		entries.Add(InfoEntry.Data("materials", $"{e.System.Materials.Count}; colour {V(e.Colour)} alpha {N(e.Alpha)}, ColorBoost {N(e.ColorBoost)}", e.ConfigPath, "<Color> <Alpha> (absent = exe reset default 1); ColorBoost = material byte through 0x141ede090"));
		entries.Add(InfoEntry.Data("flags", $"ViewAligned {e.ViewAligned}, Additive {e.Additive}, SoftParticles {e.SoftParticles}, DarkenAtNight {e.DarkenAtNight}, ReceiveShadows {e.ReceiveShadows}, DepthBias {e.UseDepthBias}/{e.VeryHighDepthBias}", e.ConfigPath, "emitter flags; an absent flag takes the exe reset default"));
		entries.Add(e.System.MaxSH is { } maxSh
			? InfoEntry.Data("MaxSH", $"{N(maxSh.W)}, {N(maxSh.X)}, {N(maxSh.Y)}, {N(maxSh.Z)} (w x y z) - loaded by the exe into the particle system +0x44, consumed by nothing (self-occlusion is analytic, functions_particle.fxh:312)", e.System.Path, "<MaxSH>")
			: InfoEntry.Data("MaxSH", "absent (the exe zeroes +0x44)", e.System.Path, "<MaxSH>"));
		logKeys.AddRange([e.ConfigPath, e.System.Path, "waterfall"]);
	}

	private void DescribeModelWater(WaterHit hit, List<InfoEntry> entries, List<string> logKeys)
	{
		PropScene scene = _propScene!;
		IslandPropInstance instance = scene.Instances[hit.Index];
		PropModel model = scene.Models[instance.FileIndex];
		ObjectMaterial material = model.ModelWaterMaterial!;
		entries.Add(new InfoEntry(InfoLineKind.Title, $"model_water {Path.GetFileName(model.DeclaredPath)}", "water"));
		Pick(entries, hit);
		entries.Add(InfoEntry.Field("instance", $"#{hit.Index} at {N(instance.Position.X)}, {N(instance.Position.Y)}, {N(instance.Position.Z)}"));
		entries.Add(InfoEntry.Field("model", model.DeclaredPath));
		entries.Add(InfoEntry.Field("descriptor", model.DescriptorPath));
		entries.Add(InfoEntry.Section("MATERIAL"));
		entries.Add(InfoEntry.Field("name", material.Name));
		entries.Add(InfoEntry.Field("ShaderID", material.ShaderId?.ToString(CultureInfo.InvariantCulture) ?? "(none)"));
		foreach ((string key, string value) in material.ModelWaterFields!.OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			entries.Add(InfoEntry.Field(key, value));
		}
		entries.Add(InfoEntry.Section("VARIANT"));
		if (_propMeshByModel.TryGetValue(instance.FileIndex, out PropGpuMesh? mesh) && mesh.ModelWater is { } water)
		{
			entries.Add(Ok("variant", water.Variant.Path, "pipeline"));
			entries.Add(InfoEntry.Field("technique", $"{water.Variant.Technique.Name}, stencil ref {water.Variant.StencilRef}"));
			if ((ShippedArchive ?? _shippedSource) is { } source)
			{
				try
				{
					FxoDocument document = FxoDocument.Read(source.Read(water.Variant.Path), GameProfiles.Anno1800.FileDb, water.Variant.Path);
					entries.Add(InfoEntry.Field("local defines", string.Join(' ', document.LocalDefines)));
				}
				catch (Exception exception) when (exception is IOException or InvalidDataException or KeyNotFoundException)
				{
					entries.Add(Warn("local defines", $"variant not re-read: {exception.Message}", "reader"));
				}
			}
		}
		else
		{
			entries.Add(Error("variant", "no shipped model_water pipeline: the part keeps the generic prop shading (see NF-MODEL-WATER)", "pipeline"));
		}
		entries.Add(InfoEntry.Section("CUT-OUTS"));
		int affecting = 0;
		Vector3 at = new(instance.Position.X, instance.Position.Y, instance.Position.Z);
		for (int v = 0; v < scene.CutoutVolumes.Count; v++)
		{
			CutoutVolume volume = scene.CutoutVolumes[v];
			for (int p = 0; p < volume.Instances.Count; p++)
			{
				if (WaterRay.TryInstanceWorld(volume.Instances[p], out Matrix4x4 world) && Matrix4x4.Invert(world, out Matrix4x4 inverse))
				{
					Vector3 local = Vector3.Transform(at, inverse);
					if (Vector3.Clamp(local, volume.Mesh.BoundsMin, volume.Mesh.BoundsMax) == local)
					{
						affecting++;
						entries.Add(InfoEntry.Field($"volume #{v}.{p}", $"{volume.MeshPath} ({volume.ConfigPath}) CUT_OUT_WATER {(volume.Material.CutOutWater ? 1 : 0)}"));
					}
				}
			}
		}
		if (affecting == 0)
		{
			entries.Add(Note("none", "the placement origin lies inside no cut-out volume's bounds"));
		}
		logKeys.AddRange([model.DeclaredPath, model.DescriptorPath, "model_water"]);
	}

	private void DescribeCutout(WaterHit hit, List<InfoEntry> entries, List<string> logKeys)
	{
		CutoutVolume volume = _propScene!.CutoutVolumes[hit.Index];
		IslandPropInstance placement = volume.Instances[hit.Sub];
		entries.Add(new InfoEntry(InfoLineKind.Title, $"Cut-out {Path.GetFileName(volume.MeshPath)}", "water"));
		Pick(entries, hit);
		entries.Add(InfoEntry.Section("VOLUME"));
		entries.Add(InfoEntry.Field("mesh", volume.MeshPath));
		entries.Add(InfoEntry.Field(".cfg", volume.ConfigPath));
		entries.Add(InfoEntry.Field("material", $"{volume.Material.Name}, ShaderID {volume.Material.ShaderId?.ToString(CultureInfo.InvariantCulture) ?? "(none)"}"));
		entries.Add(InfoEntry.Field("CUT_OUT_TERRAIN", volume.Material.CutOutTerrain ? "1" : "0"));
		entries.Add(InfoEntry.Field("CUT_OUT_WATER", volume.Material.CutOutWater ? "1" : "0"));
		foreach ((string key, string value) in (volume.Material.CutoutFields ?? new Dictionary<string, string>()).OrderBy(pair => pair.Key, StringComparer.Ordinal))
		{
			entries.Add(InfoEntry.Field(key, value));
		}
		CutoutGpu? gpu = _cutouts.FirstOrDefault(c => ReferenceEquals(c.Volume, volume));
		entries.Add(gpu != null
			? Ok("draw", $"{gpu.Passes.Count} pass(es): {string.Join(", ", gpu.Passes.Select(p => $"{p.Name} ({Path.GetFileName(p.Variant.Path)}, stencil ref {p.Variant.StencilRef})"))}", "pipeline")
			: Error("draw", "not drawn: the shipped cut-out pipeline refused this volume (see the cutout NOT FOUND line)", "pipeline"));
		entries.Add(InfoEntry.Section("PLACEMENTS"));
		entries.Add(InfoEntry.Field("picked", $"#{hit.Sub} of {volume.Instances.Count} at {N(placement.Position.X)}, {N(placement.Position.Y)}, {N(placement.Position.Z)}"));
		foreach ((IslandPropInstance instance, int i) in volume.Instances.Select((instance, i) => (instance, i)).Take(16))
		{
			entries.Add(InfoEntry.Field($"#{i}", $"{N(instance.Position.X)}, {N(instance.Position.Y)}, {N(instance.Position.Z)} scale {N(instance.Scale.X)}"));
		}
		if (volume.Instances.Count > 16)
		{
			entries.Add(Note("more", $"{volume.Instances.Count - 16} further placement(s)"));
		}
		logKeys.AddRange([volume.MeshPath, volume.ConfigPath, "cutout"]);
	}

	/// <summary>
	/// The source of one cbOceanFFT / cbHeightMapInit field: the exe address it is read from, or the ambient document
	/// element (its path makes Provenance tag the row with that file's live trace).
	/// </summary>
	/// <summary>The ambient document's path from a water plane source ("path <Water><Element>"): the file a [DATA] row names.</summary>
	private static string AmbientDoc(string? source) =>
		source is { Length: > 0 } text ? (text.IndexOf(" <", StringComparison.Ordinal) is int cut and > 0 ? text[..cut] : text) : "the ambient document";

	private static string FftFieldSource(string field, string value, string? ambientPath, bool documentWind)
	{
		// The plane's source names the file and the first element it read (e.g. "<Water><WaterColorDeep>"); each FFT row
		// names its own element below, so only the file path is kept.
		string doc = ambientPath is { } ambientText ? (ambientText.IndexOf(" <", StringComparison.Ordinal) is int cut and > 0 ? ambientText[..cut] : ambientText) : "the ambient document";
		string? source = field switch
		{
			"PatchLength" => "[EXE .rdata 0x14550f780 (ocean block P[0])]",
			"WaveAmplitude" => $"[DERIVED <Water><WaveAmplitude> of {doc}{Provenance.ReadNote(doc)} x exe 0x14550d410]",
			"WindSpeed" => $"[DATA <Water><WaveSize> in {doc}{Provenance.ReadNote(doc)}]",
			"WindDamping" => $"[DATA <Water><WindDamping> in {doc}{Provenance.ReadNote(doc)}]",
			"MinWaveSize" => "[EXE .rdata 0x14550f82c (P[0x16], never overwritten)]",
			"Seed" => $"[DERIVED <Water><WaveSeed> of {doc}{Provenance.ReadNote(doc)} x the exe LEA/ADD scale at 0x141d1836d]",
			"ChoppyScale" => $"[DATA <Water><WaveChoppiness> in {doc}{Provenance.ReadNote(doc)}]",
			"GridLength" => "[EXE 0x14550ded0 / P[0]]",
			"DisplacementScale" => "[EXE .rdata 0x14550f784 (P[1])]",
			"UVScale" => "[EXE 1 / (P[0] x P[1]), 0x141dab309]",
			"UVOffset" => "[EXE imm32 0x141dab2f8]",
			"TexelLengthX2" => "[EXE P[0] x 0x14550d46c x 2]",
			"PerlinAmplitude" => "[EXE .rdata 0x14550f7e4 (P[5..7])]",
			"PerlinOctave" => "[EXE .rdata 0x14550f1fc / 0x14550d610 / 0x14550d894 (P[11..13])]",
			"PerlinGradient" => "[EXE .rdata 0x14550f1f0 (P[8..10])]",
			"PerlinSize" => "[EXE .rdata 0x14550f78c (P[3])]",
			"PatchBlendBegin" => "[EXE 0x14550dd64 (define, loader 0x141daa8e5)]",
			"PatchBlendEnd" => "[EXE 0x14550de88 (define, loader 0x141daa923)]",
			"WindDirection" => "[EXE weather ctor initial wind, imm at 0x141e7376a; the engine never reads the ambient <WindDirection> (sub_141c70b20 does not parse it)" + (documentWind ? $", which {doc} carries" : "") + "; the live angle is gameplay random (WeatherFeature 140832)]",
			_ => null,
		};
		return source is null ? $"{value} [UNSOURCED: no source recorded for this cbOceanFFT field]" : $"{value} {source}";
	}
}
