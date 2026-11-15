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
	/// The shipped cBlueNoiseTex asset: the executable's path string at 0x14520a9c0 resolves to
	/// data/graphics/effects/noise/blue_noise_32.png; the loader selects its _0.dds mip (see
	/// docs/anno1800/engine/ENGINE-POST-CONSTANTS.md §4).
	/// </summary>
	public const string BlueNoisePath = "data/graphics/effects/noise/blue_noise_32_0.dds";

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
			if (globalName != null && profile.Paths.AmbientGlobalFile(globalName) is { } globalRelative)
			{
				string globalPath = profile.Paths.GamePath(globalRelative);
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

		Add(BlueNoisePath, "render-texture");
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
