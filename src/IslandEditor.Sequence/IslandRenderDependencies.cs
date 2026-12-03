using System.Text.RegularExpressions;
using IslandEditor.Core.Games;

namespace IslandEditor.Sequence;

public sealed record IslandRenderDependency(string Path, string Kind);

/// <summary>
/// Resolves viewer assets/settings that are selected indirectly by an island's local ambient document,
/// the shipped post shader, the game's engine settings, or its default camera configuration. They are not part of
/// IslandSceneLoader's structural data graph, but the viewer needs them in archive and package mode.
/// </summary>
public static class IslandRenderDependencies
{
	/// <summary>
	/// <c>cBlueNoiseTex</c> as the engine names it: UTF-16 string <c>0x14520a9c0</c>, loaded at <c>0x141e66874</c>
	/// (<c>LEA RDX</c>, then the string constructor <c>0x140051850</c>). Not a viewer path.
	/// </summary>
	public const string BlueNoiseEnginePath = "data/graphics/effects/noise/blue_noise_32.png";

	/// <summary>
	/// The file the engine's texture name rule opens for <see cref="BlueNoiseEnginePath"/> when the named file
	/// does not ship (<see cref="EngineTextureName.Mip0"/>; docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md §4).
	/// </summary>
	public static readonly string BlueNoisePath = EngineTextureName.Mip0(BlueNoiseEnginePath);

	public static IReadOnlyList<IslandRenderDependency> Resolve(
		IslandScene scene,
		GameProfile profile,
		Func<string, byte[]?> read)
	{
		List<IslandRenderDependency> dependencies = new();
		HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

		void Add(string? path, string kind)
		{
			if (!string.IsNullOrWhiteSpace(path) && seen.Add(path))
			{
				dependencies.Add(new IslandRenderDependency(path, kind));
			}
		}

		if (scene.Ambient.Path is { } ambientPath && read(ambientPath) is { } ambientBytes)
		{
			string ambientText = System.Text.Encoding.UTF8.GetString(ambientBytes);
			string? globalName = Leaf(ambientText, "GlobalName");
			// Reader-only caller: the engine index must already exist (built by the session's full-archive ambient load).
			if (globalName != null && AmbientDocumentIndex.GlobalPathForReader(profile.Paths, globalName) is { } globalPath)
			{
				if (read(globalPath) == null)
				{
					int slash = globalPath.LastIndexOf('/');
					string directory = slash < 0 ? "" : globalPath[..(slash + 1)];
					string lowerPath = directory + globalPath[(slash + 1)..].ToLowerInvariant();
					if (read(lowerPath) != null)
					{
						globalPath = lowerPath;
					}
				}
				Add(globalPath, "ambient-global");
			}

			string? lutPath = Leaf(ambientText, "LUTTexturePath");
			if (lutPath != null)
			{
				lutPath = lutPath.Replace('\\', '/');
				if (!profile.Paths.IsGamePath(lutPath))
				{
					lutPath = profile.Paths.GamePath(lutPath);
				}
				Add(lutPath, "render-texture");
			}
		}

		Add(EngineTextureName.Read(read, BlueNoiseEnginePath, out string blueNoise) != null ? blueNoise : BlueNoisePath, "render-texture");
		Add(profile.Paths.GamePath(profile.Paths.EngineSettingsFile), "engine-settings");
		// The default camera document is the profile's CameraFile ("config/game/camera.xml"),
		// the same path the boot reads; it is not retyped here.
		Add(profile.Paths.GamePath(profile.Paths.CameraFile), "camera-config");
		AddMaterialSetLayers(scene, read, Add);
		return dependencies;
	}

	/// <summary>
	/// The material set's own slope/coverage layers. They are <b>not</b> reachable from any
	/// <c>IslandMaterial</c>: the set header names them once
	/// (<c>GritDiffuseTexture</c>, <c>CliffDiffuseTexture</c>, <c>CliffNormalTexture</c>,
	/// <c>SlushDiffuseTexture</c>/<c>SlushNormalTexture</c>/<c>SlushHeightTexture</c>,
	/// <c>SubSurfaceTexture</c>), so a package built from the per-material texture chains silently
	/// loses them. Only the <c>_0.dds</c> mip is added because that is what the viewer samples: the
	/// shipped filename is <c>.psd</c>/<c>.png</c> and the index holds <c>&lt;stem&gt;_N.dds</c>.
	/// </summary>
	private static void AddMaterialSetLayers(IslandScene scene, Func<string, byte[]?> read, Action<string?, string> add)
	{
		if (scene.MaterialSet.Path == null || read(scene.MaterialSet.Path) is not { } bytes)
		{
			return;
		}
		string text = System.Text.Encoding.UTF8.GetString(bytes);
		foreach (string slot in new[]
		{
			"GritDiffuseTexture",
			"CliffDiffuseTexture",
			"CliffNormalTexture",
			"SlushDiffuseTexture",
			"SlushNormalTexture",
			"SlushHeightTexture",
			"SubSurfaceTexture",
		})
		{
			string? declared = Leaf(text, slot)?.Replace('\\', '/');
			if (declared == null)
			{
				continue;
			}
			int dot = declared.LastIndexOf('.');
			if (dot > 0)
			{
				declared = declared[..dot];
			}
			add(declared + "_0.dds", "material-set-layer");
		}
	}

	private static string? Leaf(string text, string name)
	{
		Match match = Regex.Match(
			text,
			"<" + Regex.Escape(name) + @">\s*(?<value>[^<]*)\s*(?:</>|</" + Regex.Escape(name) + @">)",
			RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return null;
		}
		string value = match.Groups["value"].Value.Trim();
		return value.Length == 0 ? null : value;
	}
}
