using System.Globalization;
using IslandEditor.Sequence;
using IslandEditor.Viewer.Passes;
using Vortice.Direct3D12;

using IslandEditor.Rendering;
using IslandEditor.Rendering.Passes;

namespace IslandEditor.Viewer;

/// <summary>
/// Read-only render state for the Object Info window. Nothing here decides anything: the passes record the
/// variant they already chose (<see cref="RecordShaderChoice"/>, called where each pass adds a mesh to its
/// draw list), the prop loop records the level it already picked (<see cref="NoteInspectorLevel"/>), and the
/// texture rows read the descriptions of the resources the prop mesh already holds.
/// </summary>
public sealed partial class Dx12Viewer
{
	/// <summary>The shipped effect variant a pass picked for one mesh. Defines are the local set the pass matched.</summary>
	internal sealed record ShaderChoice(string Pass, string Effect, string? Fxo, string? Technique, IReadOnlyList<string> Defines, string? Reason);

	/// <summary>Frame marker: the instance failed the frustum test this frame.</summary>
	private const int PropLevelFrustumCulled = -2;

	private readonly Dictionary<PropGpuMesh, ShaderChoice> _shaderChoices = new();
	private int[] _propLevelThisFrame = [];

	private void RecordShaderChoice(PropGpuMesh mesh, ShaderChoice choice)
	{
		lock (_shaderChoices)
		{
			_shaderChoices[mesh] = choice;
		}
	}

	/// <summary>The local define set of the .fxo variant the mesh's pass matched; null when no pass recorded one.</summary>
	internal IReadOnlyList<string>? InspectorDefines(int instanceIndex)
	{
		if (_propScene == null || (uint)instanceIndex >= (uint)_propScene.Instances.Count)
		{
			return null;
		}
		if (!_propMeshByModel.TryGetValue(_propScene.Instances[instanceIndex].FileIndex, out PropGpuMesh? mesh))
		{
			return null;
		}
		lock (_shaderChoices)
		{
			return _shaderChoices.TryGetValue(mesh, out ShaderChoice? choice) ? choice.Defines : null;
		}
	}

	private void NoteInspectorLevel(bool decalPass, int instanceIndex, int level)
	{
		if (!decalPass && (uint)instanceIndex < (uint)_propLevelThisFrame.Length)
		{
			_propLevelThisFrame[instanceIndex] = level;
		}
	}

	/// <summary>Appends RENDER, LOD PATHS and TEXTURES sections for the picked instance.</summary>
	internal IReadOnlyList<InfoEntry> AppendRenderState(IReadOnlyList<InfoEntry> entries, int instanceIndex)
	{
		List<InfoEntry> result = new(entries);
		if (_propScene == null || (uint)instanceIndex >= (uint)_propScene.Instances.Count)
		{
			return result;
		}
		int modelIndex = _propScene.Instances[instanceIndex].FileIndex;
		PropModel model = _propScene.Models[modelIndex];
		result.Add(InfoEntry.Section("RENDER"));
		if (!_propMeshByModel.TryGetValue(modelIndex, out PropGpuMesh? mesh))
		{
			result.Add(new InfoEntry(InfoLineKind.Error, "pass", "no GPU mesh was built for this model, so no pass draws it", "upload"));
			return result;
		}

		ShaderChoice? choice;
		lock (_shaderChoices)
		{
			_shaderChoices.TryGetValue(mesh, out choice);
		}
		if (choice != null)
		{
			result.Add(new InfoEntry(InfoLineKind.Ok, "pass", choice.Pass, "bind"));
			result.Add(InfoEntry.Field("effect", choice.Effect + " [DATA effect chosen by the material ShaderID / the shipped effect table]"));
			result.Add(InfoEntry.Field("fxo variant", choice.Fxo ?? ObjectInspector.Missing));
			result.Add(InfoEntry.Field("technique", (choice.Technique ?? ObjectInspector.Missing) + " [DATA technique of the shipped .fxo variant]"));
			result.Add(InfoEntry.Field("defines", (choice.Defines.Count == 0 ? ObjectInspector.Missing : string.Join("\n", choice.Defines)) + " [DATA local defines of the shipped .fxo variant]"));
		}
		else
		{
			// The draw loop's own branch order (Dx12Viewer.Props): decal pass, model_water, shipped plant/grass, else the prop pass.
			string pass = mesh.PropType == DecalPropType ? "decals (prop decal pass)"
				: mesh.ModelWater != null ? "model_water"
				: mesh.Shipped != null ? "shipped plant/grass"
				: "props (viewer prop pass)";
			result.Add(new InfoEntry(InfoLineKind.Note, "pass", pass, "bind"));
			result.Add(new InfoEntry(InfoLineKind.Note, "fxo variant",
				"NOT FOUND: this pass records no shipped .fxo variant for the mesh (it draws with the viewer's prop pipeline)", "bind"));
		}
		result.Add(InfoEntry.Field("prop type", $"{mesh.PropTypeName ?? ObjectInspector.Missing}   distance category {mesh.DistanceCategory} [DATA <Type> of the .prp; category from the exe prop-type table]"));

		int level = (uint)instanceIndex < (uint)_propLevelThisFrame.Length ? _propLevelThisFrame[instanceIndex] : int.MinValue;
		result.Add(InfoEntry.State("level this frame", level switch
		{
			int.MinValue => "no prop frame has run yet",
			PropLevelFrustumCulled => "outside the frustum (not drawn)",
			PropLod.NotDrawn => "not drawn (distance, screen size or fade)",
			_ => level.ToString(CultureInfo.InvariantCulture),
		}));

		if (model.LevelPaths != null)
		{
			result.Add(InfoEntry.Section("LOD PATHS"));
			for (int i = 0; i < model.LevelPaths.Length; i++)
			{
				string? path = model.LevelPaths[i];
				bool decoded = i == 0 || model.LevelMeshes?[i] != null;
				string marker = i == level ? "   drawn this frame" : string.Empty;
				// The level list is the PropLod ladder (0..NotDrawn-1), not what the archive ships: a level the archive
				// does not hold is "not shipped", one that ships and has no mesh failed the decode (RO-PROP-LOD).
				string state = decoded ? marker
					: path == null || IslandEditor.Core.Games.EngineTextureName.CandidateProbe?.Invoke(path) != true ? "   (not shipped: the archive has no such file - checked as a probe)"
					: "   (shipped, not decoded: see RO-PROP-LOD in the log)";
				result.Add(new InfoEntry(decoded ? InfoLineKind.Ok : InfoLineKind.Note, $"level {i}",
					(path ?? ObjectInspector.Missing) + state, "reader"));
			}
		}

		result.Add(InfoEntry.Section("TEXTURES"));
		AppendTexture(result, "diffuse", mesh.DiffuseResource);
		AppendTexture(result, "normal", mesh.NormalResource);
		AppendTexture(result, "metallic", mesh.MetallicResource);
		AppendPlacementParts(result, instanceIndex);
		return result;
	}

	/// <summary>
	/// PARTICLE STREAMS: the streams the particle pass holds (<see cref="Water.WaterfallScene.Emitters"/>) whose effect
	/// .cfg is this placement's config, nearest first, with the decoded .rdp values the pass draws with. Streams
	/// are matched by config path and listed with their distance, because a stream record carries no placement index.
	/// </summary>
	private void AppendParticleStreams(List<InfoEntry> result, IslandPlacementInstance origin, Float3Like at)
	{
		if (_inspectWaterfalls == null)
		{
			return;
		}
		var streams = _inspectWaterfalls.Emitters
			.Select((emitter, index) => (Emitter: emitter, Index: index, Distance: Vector3Distance(emitter.Position, at)))
			.Where(item => string.Equals(item.Emitter.ConfigPath, origin.ConfigPath, StringComparison.OrdinalIgnoreCase))
			.OrderBy(item => item.Distance).Take(InspectorNeighbours).ToList();
		result.Add(InfoEntry.Section("PARTICLE STREAMS"));
		if (streams.Count == 0)
		{
			result.Add(new InfoEntry(InfoLineKind.Note, "streams", $"the particle pass holds no stream for {origin.ConfigPath}", "pass"));
			return;
		}
		foreach (var item in streams)
		{
			Water.WaterfallEmitterInstance e = item.Emitter;
			bool volumeLine = _vlDraws.Any(draw => ReferenceEquals(draw.Emitter, e));
			result.Add(new InfoEntry(InfoLineKind.Ok, $"#{e.Emitter.Index} {e.Emitter.Name ?? "(unnamed)"}",
				ParticleStreamLine(e.System.Path, e.System.ParticleCount, e.System.Looped, e.TimeScale, e.LoopSeconds,
					volumeLine ? "shipped volume line (LineType 1)" : "waterfall quad pass", item.Distance), "pass"));
		}
	}

	private readonly record struct Float3Like(float X, float Y, float Z);

	private static float Vector3Distance(System.Numerics.Vector3 p, Float3Like at) =>
		MathF.Sqrt((p.X - at.X) * (p.X - at.X) + (p.Y - at.Y) * (p.Y - at.Y) + (p.Z - at.Z) * (p.Z - at.Z));

	/// <summary>One stream row, as text (tested without a device).</summary>
	internal static string ParticleStreamLine(string rdp, int particles, object looped, float timeScale, double loopSeconds, string pass, float distance) =>
		FormattableString.Invariant($"{rdp}   particles {particles}   looped {looped}   TimeScale {timeScale:0.###}   loop {loopSeconds:0.###} s   {pass}   {distance:0.0} m from the object");

	/// <summary>Neighbours listed (viewer UI rule: a count, not a radius; nothing in the data names one).</summary>
	private const int InspectorNeighbours = 8;

	/// <summary>
	/// PARTS OF THIS PLACEMENT: every draw instance the same ledger placement produced, with the pass, the .fxo
	/// variant, the level the prop loop picked this frame and its textures; then NEARBY: the closest other
	/// placements. Read-only: every value is what the load and the last frame already recorded.
	/// </summary>
	private void AppendPlacementParts(List<InfoEntry> result, int instanceIndex)
	{
		if (_propScene == null || !_propScene.PlacementOrigins.TryGetValue(instanceIndex, out IslandPlacementInstance? origin) || origin.PlacementIndex < 0)
		{
			return;
		}
		var at = _propScene.Instances[instanceIndex].Position;
		List<int> parts = [];
		Dictionary<int, (int Instance, float Distance)> nearest = new();
		foreach ((int index, IslandPlacementInstance other) in _propScene.PlacementOrigins)
		{
			if (other.PlacementIndex == origin.PlacementIndex)
			{
				parts.Add(index);
				continue;
			}
			if (other.PlacementIndex < 0 || (uint)index >= (uint)_propScene.Instances.Count)
			{
				continue;
			}
			var p = _propScene.Instances[index].Position;
			float d = MathF.Sqrt((p.X - at.X) * (p.X - at.X) + (p.Y - at.Y) * (p.Y - at.Y) + (p.Z - at.Z) * (p.Z - at.Z));
			if (!nearest.TryGetValue(other.PlacementIndex, out var seen) || d < seen.Distance)
			{
				nearest[other.PlacementIndex] = (index, d);
			}
		}
		parts.Sort();
		result.Add(InfoEntry.Section("PARTS OF THIS PLACEMENT"));
		result.Add(InfoEntry.State("placement", $"ledger index {origin.PlacementIndex}   {parts.Count} draw instance(s)"));
		for (int i = 0; i < parts.Count; i++)
		{
			int part = parts[i];
			int fileIndex = _propScene.Instances[part].FileIndex;
			PropModel model = _propScene.Models[fileIndex];
			int level = (uint)part < (uint)_propLevelThisFrame.Length ? _propLevelThisFrame[part] : int.MinValue;
			string frame = level switch
			{
				int.MinValue => "no prop frame yet",
				PropLevelFrustumCulled => "frustum-culled",
				PropLod.NotDrawn => "not drawn (distance, screen size or fade)",
				_ => $"drawn at level {level}",
			};
			string pass = "no GPU mesh";
			string textures = string.Empty;
			if (_propMeshByModel.TryGetValue(fileIndex, out PropGpuMesh? gpu))
			{
				ShaderChoice? choice;
				lock (_shaderChoices)
				{
					_shaderChoices.TryGetValue(gpu, out choice);
				}
				pass = choice != null ? $"{choice.Pass}   fxo {choice.Fxo ?? ObjectInspector.Missing}   technique {choice.Technique ?? ObjectInspector.Missing}" : "pass NOT FOUND (no shader choice recorded)";
				textures = string.Join("   ", new[] { ("diffuse", gpu.DiffuseResource), ("normal", gpu.NormalResource), ("metallic", gpu.MetallicResource) }
					.Select(slot => slot.Item2 is { } r ? $"{slot.Item1} {r.Description.Format} {r.Description.Width}x{r.Description.Height}" : $"{slot.Item1} none"));
			}
			InfoLineKind kind = level >= 0 && level != PropLod.NotDrawn ? InfoLineKind.Ok : InfoLineKind.Note;
			result.Add(new InfoEntry(kind, $"part {i + 1}{(part == instanceIndex ? " (picked)" : string.Empty)}",
				$"{model.DeclaredPath}   instance {part}   {frame}   {pass}" + (textures.Length > 0 ? "   " + textures : string.Empty), "frame"));
		}

		AppendParticleStreams(result, origin, new Float3Like(at.X, at.Y, at.Z));
		result.Add(InfoEntry.Section("NEARBY"));
		foreach ((int placement, (int instance, float distance)) in nearest.OrderBy(pair => pair.Value.Distance).Take(InspectorNeighbours))
		{
			IslandPlacementInstance other = _propScene.PlacementOrigins[instance];
			result.Add(InfoEntry.Field($"{distance:0.0} m", $"ledger {placement}   instance {instance}   {other.ConfigPath}"));
		}
	}

	private void AppendTexture(List<InfoEntry> result, string slot, ID3D12Resource? resource)
	{
		if (resource == null)
		{
			result.Add(new InfoEntry(InfoLineKind.Note, slot, "no resource held for this slot", "upload"));
			return;
		}
		ResourceDescription description = resource.Description;
		ulong bytes = _device.GetResourceAllocationInfo(0, description).SizeInBytes;
		result.Add(new InfoEntry(InfoLineKind.Ok, slot,
			$"{description.Format}   {description.Width} x {description.Height}   {description.MipLevels} mip(s)   {bytes / 1024.0:N0} KiB on the GPU", "upload"));
	}
}
