using System.Globalization;
using System.Numerics;
using System.Text;
using IslandEditor.Core.Games;
using IslandEditor.Formats.Archive;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

internal static partial class Program
{
	/// <summary>
	/// <c>--veg-inventory &lt;gameFolder&gt; &lt;csv&gt;</c>: every vegetation prop the shipped islands
	/// place, in one pass over the whole corpus — not a sample. One row per (island, prop) that has at
	/// least one instance, plus a second CSV of the distinct model/material configurations.
	///
	/// <para>
	/// The rows are built from the same readers the renderer uses (<see cref="IslandSceneLoader"/> for
	/// the PropGrid, <see cref="PropScene.ResolveDescriptor"/> / <c>PropDescriptor</c> for the
	/// descriptor, <see cref="PropScene.ResolveTexture"/> for the texture) so the inventory describes
	/// what the viewer would actually draw rather than a parallel parse. A descriptor, mesh or texture
	/// that does not resolve is written as <c>NOT FOUND</c> in its own column, never as a blank.
	/// </para>
	///
	/// <para>
	/// A prop counts as vegetation when its <c>&lt;Type&gt;</c> is one of the engine's vegetation
	/// families (<c>Plant</c>, <c>Grass</c>, <c>Pebble</c>, <c>Arctic</c> —
	/// docs/anno1800/engine/ENGINE-VEGETATION.md §3.2) <b>or</b> its path is under
	/// <c>.../props/terrain_props/vegetation/</c>. Both rules are recorded in the <c>why</c> column, so
	/// a prop included only by path is visible as such.
	/// </para>
	/// </summary>
	private static int VegetationInventory(string gameFolder, string csvPath)
	{
		string maindata = Path.Combine(gameFolder, "maindata");
		if (!Directory.Exists(maindata))
		{
			maindata = gameFolder;
		}
		using GameFileDatabase database = GameFileDatabase.Open(maindata);
		RdaFileSystem index = RdaFileSystem.FromFileDatabase(database);
		using RdaFileSystemReader reader = index.OpenReader();
		ArchiveGameDataSource source = new(index, reader);
		GameInstall install = GameInstall.Detect(gameFolder);

		List<string> islands = index.Files
			.Select(file => file.Path)
			.Where(path => path.EndsWith(".a7m", StringComparison.OrdinalIgnoreCase))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Order(StringComparer.OrdinalIgnoreCase)
			.ToList();

		// Per (prop path, material index) aggregation over the whole corpus.
		Dictionary<string, ModelRow> models = new(StringComparer.OrdinalIgnoreCase);
		StringBuilder rows = new();
		rows.AppendLine(string.Join(',',
			"island", "region", "prop", "type", "why", "mesh", "meshPresent", "vertexFormat",
			"materialIndex", "materialCount", "diffuseDeclared", "diffuseResolved", "diffuseFormatSize",
			"normalDeclared", "normalPresent", "diffuseColor", "alphaRef", "shadowAlphaRef",
			"glow", "emissive", "emissiveAuthored", "doubleSided", "normalMapEnabled", "modelNormalEnabled",
			"metallicEnabled", "useTerrainTint", "tintIntensity", "boostTint", "coloursAuthored",
			"instances", "nonUnitColourInstances", "distinctColours", "adaptTerrainHeight",
			"sampleX", "sampleY", "sampleZ", "unresolved"));
		int decoded = 0;
		int failed = 0;
		List<string> failures = new();
		long vegetationInstances = 0;
		int islandRows = 0;

		foreach (string islandPath in islands)
		{
			IslandScene scene;
			try
			{
				scene = IslandSceneLoader.Load(install, index, reader, islandPath);
			}
			catch (Exception ex)
			{
				failed++;
				failures.Add($"{islandPath}\t{ex.GetType().Name}: {ex.Message}");
				continue;
			}
			decoded++;
			string region = Region(islandPath);
			string island = Path.GetFileNameWithoutExtension(islandPath);

			Dictionary<int, InstanceStats> perFile = new();
			foreach (IslandPropInstance instance in scene.PropInstances)
			{
				if (instance.FileIndex < 0 || instance.FileIndex >= scene.PropFiles.Count)
				{
					continue;
				}
				if (!perFile.TryGetValue(instance.FileIndex, out InstanceStats? stats))
				{
					stats = new InstanceStats();
					perFile[instance.FileIndex] = stats;
				}
				stats.Add(instance);
			}

			for (int i = 0; i < scene.PropFiles.Count; i++)
			{
				if (!perFile.TryGetValue(i, out InstanceStats? stats))
				{
					continue;
				}
				string declared = scene.PropFiles[i];
				string? descriptorPath = PropScene.ResolveDescriptor(source, declared, out string reason);
				if (descriptorPath == null || !descriptorPath.EndsWith(".prp", StringComparison.OrdinalIgnoreCase))
				{
					// A PropGrid prop with no .prp is not vegetation by either rule unless its path says
					// so; it is written with the reason so an unresolved reference is never silent.
					if (!LooksVegetation(declared))
					{
						continue;
					}
					rows.AppendLine(UnresolvedRow(island, region, declared, stats,
						"descriptor " + (descriptorPath == null ? reason : descriptorPath)));
					islandRows++;
					continue;
				}
				PropDescriptor? descriptor = PropDescriptor.Read(Encoding.UTF8.GetString(source.Read(descriptorPath)), descriptorPath, out string error);
				if (descriptor == null)
				{
					if (!LooksVegetation(declared))
					{
						continue;
					}
					rows.AppendLine(UnresolvedRow(island, region, declared, stats, $"{descriptorPath}: {error}"));
					islandRows++;
					continue;
				}
				bool vegetationFamily = IsVegetationType(descriptor.Type);
				bool vegetationPath = LooksVegetation(descriptorPath);
				if (!vegetationFamily && !vegetationPath)
				{
					continue;
				}
				string why = vegetationFamily && vegetationPath ? "type+path" : vegetationFamily ? "type" : "path";

				bool meshPresent = source.TryFind(descriptor.MeshFileName, out _);
				int numberOfMaterials = Math.Max(1, descriptor.Materials.Count);
				for (int m = 0; m < numberOfMaterials; m++)
				{
					PropMaterial material = descriptor.Materials.Count == 0 ? PropMaterial.Default : descriptor.Materials[m];
					string? diffuse = PropScene.ResolveTexture(source, material.DiffusePath);
					string? normal = PropScene.ResolveTexture(source, material.NormalPath);
					string textureFormat = "";
					if (diffuse != null)
					{
						// The header, not a decode: a BC7 page needs a D3D12 device to decode, and the
						// inventory runs without one. Format/size/levels are exactly what the upload reads.
						textureFormat = RawDds.TryParse(source.Read(diffuse), out RawDds? raw) && raw != null
							? $"{raw.Format} {raw.Width}x{raw.Height} {raw.Levels} mip(s)"
							: "header unreadable";
					}
					string key = descriptorPath + "|" + m.ToString(CultureInfo.InvariantCulture);
					if (!models.TryGetValue(key, out ModelRow? model))
					{
						model = new ModelRow
						{
							DescriptorPath = descriptorPath,
							Type = descriptor.Type,
							Mesh = descriptor.MeshFileName,
							MeshPresent = meshPresent,
							MaterialIndex = m,
							MaterialCount = descriptor.Materials.Count,
							DiffuseDeclared = material.DiffusePath ?? "",
							DiffuseResolved = diffuse,
							DiffuseFormat = textureFormat,
							NormalDeclared = material.NormalPath ?? "",
							NormalPresent = normal != null,
							DiffuseColor = material.DiffuseColor,
							AlphaRef = material.AlphaRef,
							ShadowAlphaRef = material.ShadowAlphaRef,
							Glow = material.Glow,
							// A material that declares no cEmissiveColor is written as NOT FOUND, not 2.0:
							// 2.0 is the model effect's declared default (model_materials.fxh:277-286), and
							// the model effect is not what a Plant material compiles.
							Emissive = material.Emissive,
							DoubleSided = material.DoubleSided,
							NormalMapEnabled = material.NormalMapEnabled,
							ModelNormalEnabled = material.ModelNormalEnabled,
							MetallicEnabled = material.MetallicEnabled,
							UseTerrainTint = descriptor.UseTerrainTint,
							TintIntensity = descriptor.TerrainTintIntensity,
							BoostTint = descriptor.BoostTerrainTint,
							ColoursAuthored = descriptor.Colors.Count,
						};
						models[key] = model;
					}
					model.Instances += stats.Count;
					model.Islands.Add(island);
					model.Colours.UnionWith(stats.Colours);
					model.NonUnitColour += stats.NonUnitColour;
					model.AdaptTerrainHeight += stats.AdaptTerrainHeight;
					rows.AppendLine(Row(island, region, declared, descriptor.Type, why, descriptor.MeshFileName,
						meshPresent ? "true" : "false", descriptor.VertexFormat,
						m.ToString(CultureInfo.InvariantCulture), descriptor.Materials.Count.ToString(CultureInfo.InvariantCulture),
						material.DiffusePath ?? "", diffuse ?? "NOT FOUND", textureFormat,
						material.NormalPath ?? "", normal != null ? "true" : "false",
						Format(material.DiffuseColor), Format(material.AlphaRef),
						material.ShadowAlphaRef is { } sar ? Format(sar) : "NOT FOUND",
						material.Glow ? "true" : "false",
						material.Emissive is { } authoredEmissive ? Format(authoredEmissive) : "NOT FOUND",
						material.Emissive is null ? "false" : "true",
						material.DoubleSided ? "true" : "false",
						material.NormalMapEnabled ? "true" : "false",
						material.ModelNormalEnabled ? "true" : "false",
						material.MetallicEnabled ? "true" : "false",
						descriptor.UseTerrainTint ? "true" : "false",
						Format(descriptor.TerrainTintIntensity),
						descriptor.BoostTerrainTint ? "true" : "false",
						descriptor.Colors.Count.ToString(CultureInfo.InvariantCulture),
						stats, ""));
					islandRows++;
				}
				vegetationInstances += stats.Count;
			}
		}

		Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(csvPath)) ?? ".");
		File.WriteAllText(csvPath, rows.ToString());
		string modelPath = Path.ChangeExtension(csvPath, ".models.csv");
		StringBuilder modelCsv = new();
		modelCsv.AppendLine(string.Join(',',
			"descriptor", "type", "mesh", "meshPresent", "materialIndex", "materialCount",
			"diffuseDeclared", "diffuseResolved", "diffuseFormatSize", "normalDeclared", "normalPresent",
			"diffuseColor", "alphaRef", "shadowAlphaRef", "glow", "emissive", "emissiveAuthored",
			"doubleSided", "normalMapEnabled", "modelNormalEnabled", "metallicEnabled",
			"useTerrainTint", "tintIntensity", "boostTint", "coloursAuthored",
			"islands", "instances", "nonUnitColourInstances", "distinctColours", "adaptTerrainHeight"));
		foreach (ModelRow model in models.Values.OrderBy(row => row.DescriptorPath, StringComparer.Ordinal).ThenBy(row => row.MaterialIndex))
		{
			modelCsv.AppendLine(string.Join(',',
				Quote(model.DescriptorPath), model.Type, Quote(model.Mesh), model.MeshPresent ? "true" : "false",
				model.MaterialIndex.ToString(CultureInfo.InvariantCulture), model.MaterialCount.ToString(CultureInfo.InvariantCulture),
				Quote(model.DiffuseDeclared), Quote(model.DiffuseResolved ?? "NOT FOUND"), model.DiffuseFormat,
				Quote(model.NormalDeclared), model.NormalPresent ? "true" : "false",
				Format(model.DiffuseColor), Format(model.AlphaRef),
				model.ShadowAlphaRef is { } shadow ? Format(shadow) : "NOT FOUND",
				model.Glow ? "true" : "false",
				model.Emissive is { } modelEmissive ? Format(modelEmissive) : "NOT FOUND",
				model.Emissive is null ? "false" : "true",
				model.DoubleSided ? "true" : "false",
				model.NormalMapEnabled ? "true" : "false",
				model.ModelNormalEnabled ? "true" : "false",
				model.MetallicEnabled ? "true" : "false",
				model.UseTerrainTint ? "true" : "false",
				Format(model.TintIntensity), model.BoostTint ? "true" : "false",
				model.ColoursAuthored.ToString(CultureInfo.InvariantCulture),
				model.Islands.Count.ToString(CultureInfo.InvariantCulture),
				model.Instances.ToString(CultureInfo.InvariantCulture),
				model.NonUnitColour.ToString(CultureInfo.InvariantCulture),
				model.Colours.Count.ToString(CultureInfo.InvariantCulture),
				model.AdaptTerrainHeight.ToString(CultureInfo.InvariantCulture)));
		}
		File.WriteAllText(modelPath, modelCsv.ToString());

		int missingMesh = models.Values.Count(row => !row.MeshPresent);
		int missingDiffuse = models.Values.Count(row => row.DiffuseResolved == null);
		int tinted = models.Values.Count(row => row.UseTerrainTint);
		int glowing = models.Values.Count(row => row.Glow);
		int emissiveAuthored = models.Values.Count(row => row.Emissive is not null);
		Console.WriteLine($"veg      {islands.Count:N0} island(s), {decoded:N0} decoded, {failed:N0} failed");
		Console.WriteLine($"veg      {models.Count:N0} distinct material configuration(s) over {models.Values.Select(row => row.DescriptorPath).Distinct(StringComparer.OrdinalIgnoreCase).Count():N0} descriptor(s), {vegetationInstances:N0} placement(s)");
		Console.WriteLine($"veg      mesh NOT FOUND {missingMesh:N0}, diffuse NOT FOUND {missingDiffuse:N0}, terrain-tinted {tinted:N0}, GLOW_ENABLED {glowing:N0}, cEmissiveColor authored {emissiveAuthored:N0}");
		Console.WriteLine($"veg      rows {islandRows:N0} -> {csvPath}");
		Console.WriteLine($"veg      model table -> {modelPath}");
		foreach (string failure in failures)
		{
			Console.WriteLine($"veg      FAILED {failure}");
		}
		return failed == 0 ? 0 : 1;
	}

	private static bool IsVegetationType(string type) =>
		type is "Plant" or "Grass" or "Pebble" or "Arctic";

	private static bool LooksVegetation(string path) =>
		path.Contains("/terrain_props/vegetation/", StringComparison.OrdinalIgnoreCase);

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
		return "other";
	}

	private static string Row(
		string island, string region, string prop, string type, string why, string mesh, string meshPresent,
		string vertexFormat, string materialIndex, string materialCount, string diffuseDeclared,
		string diffuseResolved, string diffuseFormat, string normalDeclared, string normalPresent,
		string diffuseColor, string alphaRef, string shadowAlphaRef, string glow, string emissive,
		string emissiveAuthored, string doubleSided, string normalMapEnabled, string modelNormalEnabled,
		string metallicEnabled, string useTerrainTint, string tintIntensity, string boostTint,
		string coloursAuthored, InstanceStats stats, string unresolved)
	{
		return string.Join(',',
			Quote(island), Quote(region), Quote(prop), Quote(type), Quote(why), Quote(mesh), meshPresent,
			Quote(vertexFormat), materialIndex, materialCount, Quote(diffuseDeclared), Quote(diffuseResolved),
			Quote(diffuseFormat), Quote(normalDeclared), normalPresent, diffuseColor, alphaRef, shadowAlphaRef,
			glow, emissive, emissiveAuthored, doubleSided, normalMapEnabled, modelNormalEnabled,
			metallicEnabled, useTerrainTint, tintIntensity, boostTint, coloursAuthored,
			stats.Count.ToString(CultureInfo.InvariantCulture),
			stats.NonUnitColour.ToString(CultureInfo.InvariantCulture),
			stats.Colours.Count.ToString(CultureInfo.InvariantCulture),
			stats.AdaptTerrainHeight.ToString(CultureInfo.InvariantCulture),
			Format(stats.SamplePosition.X), Format(stats.SamplePosition.Y), Format(stats.SamplePosition.Z),
			Quote(unresolved));
	}

	/// <summary>A row for a prop whose descriptor, mesh or material did not resolve: every field the reader could not read is <c>NOT FOUND</c>.</summary>
	private static string UnresolvedRow(string island, string region, string prop, InstanceStats stats, string unresolved) =>
		string.Join(',',
			Quote(island), Quote(region), Quote(prop), "NOT FOUND", "path", "NOT FOUND", "false", "",
			"-1", "0", "", "NOT FOUND", "", "", "false", "", "", "", "", "", "", "", "", "", "", "", "", "", "",
			stats.Count.ToString(CultureInfo.InvariantCulture),
			stats.NonUnitColour.ToString(CultureInfo.InvariantCulture),
			stats.Colours.Count.ToString(CultureInfo.InvariantCulture),
			stats.AdaptTerrainHeight.ToString(CultureInfo.InvariantCulture),
			Format(stats.SamplePosition.X), Format(stats.SamplePosition.Y), Format(stats.SamplePosition.Z),
			Quote(unresolved));

	private static string Format(float value) => value.ToString("0.######", CultureInfo.InvariantCulture);

	private static string Format(Vector3 value) =>
		FormattableString.Invariant($"{value.X:0.###} {value.Y:0.###} {value.Z:0.###}");

	private static string Quote(string value) =>
		value.Contains(',') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;

	/// <summary>The per-prop instance aggregates the renderer also needs: count, placement colours, sample position.</summary>
	private sealed class InstanceStats
	{
		public int Count;
		public int NonUnitColour;
		public int AdaptTerrainHeight;
		public Vector3 SamplePosition;
		public HashSet<Vector4> Colours = new();

		public void Add(IslandPropInstance instance)
		{
			if (Count == 0)
			{
				SamplePosition = new Vector3(instance.Position.X, instance.Position.Y, instance.Position.Z);
			}
			Count++;
			Colours.Add(instance.Color);
			if (instance.Color != Vector4.One)
			{
				NonUnitColour++;
			}
			if (instance.AdaptTerrainHeight)
			{
				AdaptTerrainHeight++;
			}
		}
	}

	private sealed class ModelRow
	{
		public required string DescriptorPath { get; init; }
		public required string Type { get; init; }
		public required string Mesh { get; init; }
		public required bool MeshPresent { get; init; }
		public required int MaterialIndex { get; init; }
		public required int MaterialCount { get; init; }
		public required string DiffuseDeclared { get; init; }
		public required string? DiffuseResolved { get; init; }
		public required string DiffuseFormat { get; init; }
		public required string NormalDeclared { get; init; }
		public required bool NormalPresent { get; init; }
		public required Vector3 DiffuseColor { get; init; }
		public required float AlphaRef { get; init; }
		public required float? ShadowAlphaRef { get; init; }
		public required bool Glow { get; init; }
		public required Vector3? Emissive { get; init; }
		public required bool DoubleSided { get; init; }
		public required bool NormalMapEnabled { get; init; }
		public required bool ModelNormalEnabled { get; init; }
		public required bool MetallicEnabled { get; init; }
		public required bool UseTerrainTint { get; init; }
		public required float TintIntensity { get; init; }
		public required bool BoostTint { get; init; }
		public required int ColoursAuthored { get; init; }
		public int Instances;
		public int NonUnitColour;
		public int AdaptTerrainHeight;
		public HashSet<Vector4> Colours = new();
		public HashSet<string> Islands = new(StringComparer.OrdinalIgnoreCase);
	}
}
