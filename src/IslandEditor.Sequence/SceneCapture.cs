using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;

namespace IslandEditor.Sequence;

/// <summary>
/// <c>SequenceCore --scene-capture &lt;game&gt; &lt;island&gt; &lt;out.json&gt;</c>: writes the island's
/// reconstructed scene, not an extraction table.
///
/// <para>The difference matters. The CSV exports list one entity kind per file; a scene is the graph:
/// island identity and region, the terrain header the rest of the data is placed against, the ambient
/// document, the water payload (grids, placed splines with their knot geometry, placed waterfalls), and
/// every static placement with its own raw property tree and the references it carries.</para>
///
/// <para><b>Raw and decoded are kept apart.</b> Placement transforms, colours and config paths are
/// written as the strings the shipped document stores (<c>raw</c>); anything computed here (region,
/// ARGB decode of a water colour, grid cell size) is written beside it under its own name and never
/// replaces the original. A field the document does not carry is <c>null</c>, never a default.</para>
///
/// <para><b>Diagnostics are part of the capture.</b> Repeated GUIDs, placements with no position, and
/// splines whose object declares no water child are counted and listed, because those are exactly the
/// cases where a table would look complete and the scene would be wrong.</para>
/// </summary>
public static class SceneCapture
{
	public static int Run(string gameFolder, string islandName, string outPath)
	{
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		GameInstall install = GameInstall.Detect(gameFolder);
		ArchiveGameDataSource source = new(index, reader);

		string? bundle = source.Paths
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.FirstOrDefault(path => path.Contains(islandName, StringComparison.OrdinalIgnoreCase));
		if (bundle == null)
		{
			Console.WriteLine($"NOT FOUND  island '{islandName}' is not in {maindata}");
			return 1;
		}

		IslandScene scene = IslandSceneLoader.Load(install.Profile, source, bundle);
		GameDataTree gamedata = scene.GameData;
		AmbientWater? ambient = AmbientWater.Read(source, install.Profile, ReadGameData(source, install, bundle));
		// The placement -> asset GUID -> config path link is not on the placement (configFilename is
		// null for every GameObject on the test island); it exists only through assets.xml. Resolve it
		// here so the scene carries the relationship instead of leaving it to each consumer.
		IslandAssetIndex? assets = ReadAssets(source, gamedata);

		JsonObject root = new()
		{
			["format"] = "island-scene-capture/1",
			["island"] = new JsonObject
			{
				["name"] = scene.Name,
				["bundlePath"] = scene.BundlePath,
				["pageFolder"] = scene.PageFolder,
				["region"] = Region(scene.BundlePath),
			},
			["header"] = Header(scene.Header),
			["ambient"] = Ambient(ambient),
			["water"] = Water(scene.Water, gamedata),
			["waterfalls"] = Waterfalls(gamedata, assets),
			["placements"] = Placements(gamedata, assets),
			["counts"] = new JsonObject
			{
				["sections"] = gamedata.Sections.Count,
				["nodes"] = gamedata.NodeCount,
				["attributes"] = gamedata.AttributeCount,
				["staticPlacements"] = gamedata.StaticPlacements.Count,
				["splines"] = scene.Water?.Splines.Count ?? 0,
				["terrainPages"] = scene.HeightPages.Pages.Count,
				["meshPages"] = scene.MeshPages.Pages.Count,
				["tintPages"] = scene.TintPages.Pages.Count,
				["propFiles"] = scene.PropFiles.Count,
				["propInstances"] = scene.PropInstances.Count,
			},
			["diagnostics"] = Diagnostics(scene),
			["provenance"] = new JsonObject
			{
				["readers"] = "IslandSceneLoader.Load / GameDataTree.Read / IslandWater.Read / AmbientWater.Read",
				["rawVsDecoded"] = "every placement and spline value under 'raw' is the string the shipped document stores; computed fields are named separately (region, waterColorArgb, grids[].bytesPerCell)",
				["unknowns"] = "knot closure/interpolation, per-knot attributes beyond p/i/o/w, and the GameObject splines' classification are not decoded (see diagnostics.unknowns)",
			},
		};

		File.WriteAllText(outPath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
		Console.WriteLine($"scene    {scene.Name}  {root["counts"]!.ToJsonString()}");
		Console.WriteLine($"json  -> {outPath}");
		return 0;
	}

	private static IslandEditor.Formats.FileDb.FileDbDocument ReadGameData(ArchiveGameDataSource source, GameInstall install, string bundle)
	{
		return IslandEditor.Formats.FileDb.FileDbDocument.Read(
			source.Read(bundle + "|gamedata.data"), install.Profile.FileDb, bundle + "|gamedata.data");
	}

	private static JsonObject Header(IslandSceneHeader header)
	{
		return JsonSerializer.SerializeToNode(header)!.AsObject();
	}

	private static JsonObject Ambient(AmbientWater? ambient)
	{
		if (ambient == null)
		{
			return new JsonObject { ["found"] = false };
		}
		return new JsonObject
		{
			["found"] = true,
			["name"] = ambient.Name,
			["path"] = ambient.Path,
			["deep"] = Vec(ambient.Deep),
			["shallow"] = Vec(ambient.Shallow),
			["viewDepth"] = ambient.ViewDepth,
			["absorption"] = ambient.Absorption,
			["waveSize"] = ambient.WaveSize,
			["waveAmplitude"] = ambient.WaveAmplitude,
			["waveChoppiness"] = ambient.WaveChoppiness,
			["windDamping"] = ambient.WindDamping,
			["windStrength"] = ambient.WindStrength,
			["waveSeed"] = ambient.WaveSeed,
		};
	}

	private static JsonObject Water(IslandWater? water, GameDataTree gamedata)
	{
		if (water == null)
		{
			return new JsonObject { ["found"] = false };
		}
		// Path-level attributes that the spline record does not carry: Minimum / Maximum / TangentScale
		// live on the placement's BezierPath node, not on a knot.
		Dictionary<string, (string? Min, string? Max, string? TangentScale)> pathAttributes = new(StringComparer.Ordinal);
		foreach (AreaObjectPlacement placement in gamedata.StaticPlacements)
		{
			if (placement.Guid == null)
			{
				continue;
			}
			AreaObjectDataNode? path = placement.Data.Children.FirstOrDefault(child => child.Name == "BezierPath");
			if (path == null)
			{
				continue;
			}
			pathAttributes[placement.Guid] = (
				FindDeep(path, "Minimum"),
				FindDeep(path, "Maximum"),
				FindDeep(path, "TangentScale"));
		}
		JsonArray splines = new();
		for (int i = 0; i < water.Splines.Count; i++)
		{
			WaterSpline spline = water.Splines[i];
			pathAttributes.TryGetValue(spline.Guid ?? "", out (string? Min, string? Max, string? TangentScale) attributes);
			JsonArray knots = new();
			foreach (WaterKnot knot in spline.Knots)
			{
				knots.Add(new JsonObject
				{
					["p"] = new JsonArray(knot.Position.X, knot.Position.Y, knot.Position.Z),
					["in"] = knot.In is { } vin ? new JsonArray(vin.X, vin.Y, vin.Z) : null,
					["out"] = knot.Out is { } vout ? new JsonArray(vout.X, vout.Y, vout.Z) : null,
					["w"] = knot.Width,
				});
			}
			splines.Add(new JsonObject
			{
				["index"] = i,
				["raw"] = new JsonObject
				{
					["kind"] = spline.Kind,
					["guid"] = spline.Guid,
					["container"] = spline.Container,
					["waterColor"] = spline.WaterColorText,
				},
				["path"] = new JsonObject
				{
					["minimum"] = attributes.Min,
					["maximum"] = attributes.Max,
					["tangentScale"] = attributes.TangentScale,
					["closure"] = null,
				},
				["waterColorArgb"] = spline.WaterColorArgb,
				["malformedKnots"] = spline.MalformedKnots,
				["knots"] = knots,
			});
		}
		return new JsonObject
		{
			["found"] = true,
			["grids"] = new JsonObject
			{
				["infos"] = Grid(water.Infos),
				["flow"] = Grid(water.Flow),
				["worldWater"] = Grid(water.WorldWater),
				["riverGrid"] = Grid(water.RiverGrid),
			},
			["splines"] = splines,
			["waterfalls"] = new JsonArray(water.Waterfalls.Select(text => (JsonNode?)JsonValue.Create(text)).ToArray()),
		};
	}

	private static JsonObject? Grid(WaterGrid? grid)
	{
		if (grid == null)
		{
			return null;
		}
		return new JsonObject
		{
			["path"] = grid.Path,
			["width"] = grid.Width,
			["height"] = grid.Height,
			["dataBytes"] = grid.Data.Length,
			["bytesPerCell"] = Math.Round(grid.BytesPerCell, 6),
			["nonZeroBytes"] = grid.NonZeroBytes,
		};
	}

	private static IslandAssetIndex? ReadAssets(ArchiveGameDataSource source, GameDataTree gamedata)
	{
		List<string> guids = gamedata.StaticPlacements
			.SelectMany(placement => new[] { placement.Guid }.Concat(placement.SkinGuids))
			.Where(guid => !string.IsNullOrEmpty(guid))
			.Select(guid => guid!)
			.Distinct(StringComparer.Ordinal)
			.ToList();
		foreach (string document in source.Paths.Where(path => path.EndsWith("assets.xml", StringComparison.OrdinalIgnoreCase)))
		{
			if (!source.TryFind(document, out _))
			{
				continue;
			}
			using MemoryStream stream = new(source.Read(document), writable: false);
			return IslandAssetIndex.Read(stream, guids);
		}
		return null;
	}

	private static string? FindDeep(AreaObjectDataNode node, string name)
	{
		foreach (AreaObjectDataNode child in node.Children)
		{
			if (child.Name == name)
			{
				return child.Value;
			}
			if (FindDeep(child, name) is { } found)
			{
				return found;
			}
		}
		return null;
	}

	/// <summary>
	/// Waterfalls as the renderer counts them: a placed object whose asset record names a waterfall.
	/// The scene's own <see cref="IslandWater.Waterfalls"/> is empty on islands where the placements
	/// carry no <c>ConfigFilename</c>, because that list is built from the placement text alone — this
	/// node is the relationship that actually resolves (assets.xml), and the two are printed side by
	/// side so the difference stays visible instead of being papered over.
	/// </summary>
	private static JsonObject Waterfalls(GameDataTree gamedata, IslandAssetIndex? assets)
	{
		JsonArray items = new();
		int visual = 0;
		int audio = 0;
		if (assets != null)
		{
			foreach (AreaObjectPlacement placement in gamedata.StaticPlacements)
			{
				IslandAssetResolution resolution = assets.Resolve(placement);
				string haystack = $"{resolution.AssetName} {resolution.Template} {resolution.ConfigPath}";
				if (!haystack.Contains("waterfall", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				bool isVisual = resolution.Template is "VisualObject" or "VisualSoundEmitter";
				if (isVisual)
				{
					visual++;
				}
				else
				{
					audio++;
				}
				items.Add(new JsonObject
				{
					["guid"] = placement.Guid,
					["assetName"] = resolution.AssetName,
					["template"] = resolution.Template,
					["configPath"] = resolution.ConfigPath,
					["position"] = placement.Position,
					["visual"] = isVisual,
				});
			}
		}
		return new JsonObject
		{
			["visual"] = visual,
			["audioSpots"] = audio,
			["items"] = items,
			["note"] = "resolved through assets.xml by asset GUID; the placement's own ConfigFilename is null on the islands checked so far",
		};
	}

	private static JsonObject Placements(GameDataTree gamedata, IslandAssetIndex? assets)
	{
		JsonArray items = new();
		Dictionary<string, int> byContainer = new(StringComparer.Ordinal);
		foreach (AreaObjectPlacement placement in gamedata.StaticPlacements)
		{
			string container = placement.Container ?? "(none)";
			byContainer[container] = byContainer.GetValueOrDefault(container) + 1;
			IslandAssetResolution? resolution = assets?.Resolve(placement);
			items.Add(new JsonObject
			{
				["raw"] = new JsonObject
				{
					["guid"] = placement.Guid,
					["objectFolderId"] = placement.ObjectFolderId,
					["container"] = placement.Container,
					["position"] = placement.Position,
					["direction"] = placement.Direction,
					["scale"] = placement.Scale,
					["orientation"] = placement.Orientation,
					["color"] = placement.Color,
					["dyeColorDetail"] = placement.DyeColorDetail,
					["variation"] = placement.Variation,
					["configFilename"] = placement.ConfigFilename,
				},
				["resolved"] = resolution == null
					? null
					: new JsonObject
					{
						["assetName"] = resolution.AssetName,
						["template"] = resolution.Template,
						["configPath"] = resolution.ConfigPath,
						["reason"] = resolution.Reason,
						["nonGraphic"] = resolution.NonGraphic,
						["valuesSections"] = resolution.ValuesSections == null
							? null
							: new JsonArray(resolution.ValuesSections.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray()),
					},
				["variations"] = new JsonArray(placement.Variations.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray()),
				["skinGuids"] = new JsonArray(placement.SkinGuids.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray()),
				["data"] = Node(placement.Data, 0, false),
			});
		}
		return new JsonObject
		{
			["count"] = gamedata.StaticPlacements.Count,
			["byContainer"] = JsonSerializer.SerializeToNode(byContainer),
			["items"] = items,
		};
	}

	/// <summary>
	/// The placement's own document tree, names and values exactly as decoded from the schema. Depth is
	/// capped at two levels for ordinary objects (their depth is uniform and the size is the placement
	/// count), but the whole <c>BezierPath</c> subtree is kept: the per-curve structure and any closure
	/// or interpolation attribute live below that point, and truncating it is what made those fields
	/// look absent.
	/// </summary>
	private static JsonNode? Node(AreaObjectDataNode? node, int depth, bool full)
	{
		if (node == null)
		{
			return null;
		}
		bool descendFully = full || node.Name == "BezierPath";
		JsonObject obj = new() { ["name"] = node.Name };
		if (node.Value != null)
		{
			obj["value"] = node.Value;
		}
		if (descendFully || depth < 2)
		{
			JsonArray children = new();
			foreach (AreaObjectDataNode child in node.Children)
			{
				children.Add(Node(child, depth + 1, descendFully));
			}
			obj["children"] = children;
		}
		else if (node.Children.Count > 0)
		{
			obj["childCount"] = node.Children.Count;
			obj["childNames"] = new JsonArray(node.Children.Select(c => (JsonNode?)JsonValue.Create(c.Name)).ToArray());
		}
		return obj;
	}

	private static JsonObject Diagnostics(IslandScene scene)
	{
		List<AreaObjectPlacement> placements = scene.GameData.StaticPlacements.ToList();
		List<string> repeated = placements
			.GroupBy(p => p.Guid, StringComparer.Ordinal)
			.Where(g => g.Key != null && g.Count() > 1)
			.Select(g => $"{g.Key} x{g.Count()}")
			.Take(50)
			.ToList();
		IReadOnlyList<WaterSpline> splines = scene.Water?.Splines ?? Array.Empty<WaterSpline>();
		List<string> unclassified = splines
			.Where(s => s.Kind == null)
			.Select(s => s.Guid ?? "(no guid)")
			.Take(50)
			.ToList();
		return new JsonObject
		{
			["placementsWithoutPosition"] = placements.Count(p => string.IsNullOrEmpty(p.Position)),
			["placementsWithoutConfig"] = placements.Count(p => string.IsNullOrEmpty(p.ConfigFilename)),
			["repeatedGuids"] = repeated.Count,
			["repeatedGuidSamples"] = new JsonArray(repeated.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray()),
			["splinesWithoutKind"] = splines.Count(s => s.Kind == null),
			["splinesWithoutKindSamples"] = new JsonArray(unclassified.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray()),
			["splinesWithoutWaterColor"] = splines.Count(s => s.Kind is "River" or "Lake" or "CoastLine" && s.WaterColorArgb == null),
			["knotsTotal"] = splines.Sum(s => s.Knots.Count),
			["malformedKnots"] = splines.Sum(s => s.MalformedKnots),
			["unknowns"] = new JsonArray(
				JsonValue.Create("knot closure / interpolation type: not decoded from the BezierCurve node"),
				JsonValue.Create("per-knot attributes beyond p/i/o/w: not decoded"),
				JsonValue.Create("GameObject splines with no water child: classified as non-water here, not proven to be roads"),
				JsonValue.Create("placement rotation: 'direction'/'orientation' are raw strings; no quaternion is derived")),
		};
	}

	private static JsonArray? Vec(System.Numerics.Vector3? value)
	{
		return value is { } v ? new JsonArray(v.X, v.Y, v.Z) : null;
	}

	/// <summary>Path segment immediately before <c>sessions</c>, the rule IslandGeometryAudit uses.</summary>
	private static string Region(string path)
	{
		string[] parts = path.Split('/');
		for (int i = 0; i < parts.Length - 1; i++)
		{
			if (parts[i].Equals("sessions", StringComparison.OrdinalIgnoreCase))
			{
				return i > 0 ? parts[i - 1] : "sessions";
			}
		}
		return parts.Length > 1 ? parts[^2] : "(no region)";
	}
}
