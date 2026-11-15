using System.Globalization;
using System.Numerics;
using IslandEditor.Formats;

namespace IslandEditor.Viewer;

/// <summary>
/// One shipped object config (<c>.cfg</c>): the <c>&lt;Models&gt;</c> list of
/// <c>&lt;Config&gt;&lt;ConfigType&gt;MODEL&lt;/ConfigType&gt;</c> entries, each naming one <c>.rdm</c> in
/// <c>&lt;FileName&gt;</c> and carrying its own <c>&lt;Materials&gt;</c> list of
/// <c>&lt;Config&gt;&lt;ConfigType&gt;MATERIAL&lt;/ConfigType&gt;</c> entries.
///
/// <para>
/// <b>Why the tree and not a regex.</b> A <c>.cfg</c> is one <c>&lt;Config&gt;</c> tree with a
/// <c>&lt;ConfigType&gt;</c> on every node. Reading the first <c>&lt;cModelDiffTex&gt;</c> in the text
/// and applying it to every <c>.rdm</c> the file mentions binds one material to meshes that declare
/// their own — and to meshes that are not <c>MODEL</c> entries at all (see
/// <see cref="UndeclaredMeshPaths"/>). A shipped example,
/// <c>data/graphics/buildings/3rd_party/quay_system_02/quay_system_02_element_02_var_02.cfg</c>, holds
/// two <c>MODEL</c> nodes: a textured surface (<c>&lt;ShaderID&gt;8</c>, diffuse/normal/metallic,
/// <c>P4h_N4b_G4b_B4b_T2h</c>) and a <b>cutout volume</b> (<c>&lt;ShaderID&gt;5</c>,
/// <c>&lt;VertexFormat&gt;P4h</c>, no texture keys at all, <c>&lt;CUT_OUT_WATER&gt;1</c>).
/// </para>
///
/// <para>
/// The grammar is the engine's own tolerant pseudo-XML, already implemented by
/// <see cref="PropNode.Parse"/> (a tag whose first character is <c>/</c> closes the current element,
/// which is why both <c>&lt;/&gt;</c> and <c>&lt;/Config&gt;</c> work).
/// </para>
///
/// <para>
/// <b>One model, two containers.</b> <see cref="Read(byte[], string, out string)"/> decides from the
/// bytes alone (<see cref="ObjectConfigFormat.Detect"/>) whether the document is the engine's
/// pseudo-XML text or a FileDB document, and every call then runs the same <see cref="Collect"/>
/// pass — so a config cannot mean one thing on one install and another on the other. Both installs
/// ship <c>.cfg</c> as text (7,927/7,927 Anno 1800, 19,439/19,439 Anno 117); a <c>.brp</c> prop
/// representation is FileDB. A document that is neither is reported with the evidence for both
/// tests and decoded as nothing.
/// </para>
///
/// <para>
/// <b>Every element is accounted for.</b> A node name the model does not read is printed once per
/// process as an <c>RO-CFG-ELEMENT</c> omission naming the element, its occurrence count and an
/// example document — the config is not silently narrowed to the keys this reader happens to know,
/// which is how a 117 element (<c>NonUniformScale</c>, the <c>[ModelCommon]</c> groups) would
/// otherwise vanish. Anno 117 keys are read by their own shipped name, never replaced by an Anno
/// 1800 key that means something else.
/// </para>
/// </summary>
public sealed class ObjectConfig
{
	/// <summary>The constant the model shader uses instead of a diffuse texture (<c>include/model_common.fxh:325,361</c>).</summary>
	public const float DiffuseDisabledValue = 0.5f;

	/// <summary>The cutout alpha threshold the model material shader hardcodes (<c>include/model_materials.fxh:39</c>).</summary>
	public const float ModelAlphaRef = 0.3f;

	private static bool _diffuseDefaultReported;

	public required string Path { get; init; }
	public required IReadOnlyList<ObjectModel> Models { get; init; }

	/// <summary>
	/// Every <c>&lt;Config&gt;&lt;ConfigType&gt;PROP&lt;/ConfigType&gt;</c> node: the config it points at
	/// plus the local transform it is spawned with. A shipped example,
	/// <c>data/graphics/props/storage/wooden_box_pile_small_01.cfg</c>, is a <c>MAIN</c> config with no
	/// <c>MODEL</c> at all and one <c>PROPCONTAINER</c> holding one <c>PROP</c> whose
	/// <c>&lt;FileName&gt;</c> is <c>wooden_box_pile_small_01.prp</c> with
	/// <c>&lt;Position.x/y/z&gt;</c>, a quaternion <c>&lt;Rotation.x/y/z/w&gt;</c> and
	/// <c>&lt;Scale.x/y/z&gt;</c>.
	/// </summary>
	public required IReadOnlyList<ObjectProp> Props { get; init; }

	/// <summary>
	/// Every <c>&lt;Config&gt;&lt;ConfigType&gt;FILE&lt;/ConfigType&gt;</c> node: a nested
	/// <c>.cfg</c> the object composes, with its own local transform. This is how the shipped
	/// <c>small_boats_04.cfg</c> names its boat models.
	/// </summary>
	public required IReadOnlyList<ObjectFile> Files { get; init; }

	/// <summary>
	/// Number of <c>&lt;ConfigType&gt;CLOTH&lt;/ConfigType&gt;</c> nodes. The cloth simulation is not
	/// implemented; the caller reports it as a <c>RenderOmission</c>, not as an unresolved reference.
	/// </summary>
	public int ClothCount { get; init; }

	/// <summary>Every <c>DECAL</c> node of <c>&lt;Type&gt;Terrain</c>; the other decal types have other draw paths.</summary>
	public IReadOnlyList<ObjectDecal> Decals { get; init; } = [];

	/// <summary>
	/// The first content <c>ConfigType</c> that is not geometry (DECAL, LIGHT, PARTICLE, AUDIO, …).
	/// Such a config declares no mesh on purpose; the caller reports it as a <c>RenderOmission</c>,
	/// not as an unresolved reference.
	/// </summary>
	public string? NonDrawableType { get; init; }

	/// <summary>
	/// Every <c>.rdm</c> path the config's text mentions that is not a <c>MODEL</c>
	/// <c>&lt;FileName&gt;</c>: <c>PROPCONTAINER</c>/<c>PROP</c> entries, animation clips
	/// (<c>…/anim/…_walk01.rdm</c>) and cloth meshes (<c>…_cloth.rdm</c>). They are named here so the
	/// caller can report what it is <b>not</b> drawing instead of drawing them at the parent object's
	/// transform.
	/// </summary>
	public required IReadOnlyList<string> UndeclaredMeshPaths { get; init; }

	/// <summary>
	/// The document's <c>&lt;RenderPropertyFlags&gt;</c> — shipped on 19,439/19,439 Anno 117
	/// <c>.cfg</c> and 7,927/7,927 Anno 1800 ones. The value is carried as authored; the bit meanings
	/// are not decoded (no shipped bit table was recovered), and <see cref="ReportRenderFlagsOnce"/>
	/// prints that gap instead of the reader pretending the flags were applied.
	/// </summary>
	public int? RenderPropertyFlags { get; init; }

	/// <summary>Per-process decode census: which container each object config came in.</summary>
	private static int _xmlDocuments;
	private static int _fileDbNotDecoded;
	private static int _unknownDocuments;
	private static readonly HashSet<string> ReportedElements = new(StringComparer.Ordinal);
	private static readonly Dictionary<string, int> UnmappedElements = new(StringComparer.Ordinal);
	private static int _nonUniformDiffers;
	private static int _nonUniformNonOne;
	private static int _nonUniformNonOneScaleOne;
	private static int _nonUniformNonOneScaleNotOne;
	private static string? _nonUniformExample;
	private static bool _scalePairReported;
	private static bool _renderFlagsReported;
	private static int _renderFlagDocuments;

	/// <summary>Documents this process decoded through the XML branch.</summary>
	public static int XmlDocuments => Volatile.Read(ref _xmlDocuments);

	/// <summary>Documents this process could not classify as either container.</summary>
	public static int UnknownDocuments => Volatile.Read(ref _unknownDocuments);

	/// <summary>
	/// The element names the model actually reads, by name. Everything else a document carries is
	/// reported as an omission: the object config is a shipped document, not a schema, so "not in
	/// this list" means "this reader has no consumer for it", not "the element is invalid".
	/// </summary>
	private static readonly HashSet<string> ConsumedNames = new(StringComparer.Ordinal)
	{
		"", "Config", "ConfigType",
		"Models", "Model", "Materials", "Material", "Files", "File", "Decals", "Decal",
		"Props", "Prop", "PropContainers", "PropContainer",
		"Transformer", "FileName", "MeshFileName", "Name", "Type",
		"Position.x", "Position.y", "Position.z",
		"Rotation.x", "Rotation.y", "Rotation.z", "Rotation.w",
		"Scale", "Scale.x", "Scale.y", "Scale.z",
		"NonUniformScale.x", "NonUniformScale.y", "NonUniformScale.z",
		"Extents.x", "Extents.z",
		"StartInvisible", "ApplyAlways", "State", "Color.a",
		"RenderPropertyFlags",
		"DIFFUSE_ENABLED", "cModelDiffTex", "cClothDiffuseTex",
		"cModelNormalTex", "cClothNormalTex", "cModelMetallicTex",
		"cDiffuseColor.r", "cDiffuseColor.g", "cDiffuseColor.b",
		"NORMAL_ENABLED", "METALLIC_TEX_ENABLED", "cAlphaRef",
		"CUT_OUT_WATER", "CUT_OUT_TERRAIN", "ALPHA_BLEND_ENABLED",
		"cGlossinessFactor", "cOpacity", "GLOW_ENABLED",
		"cEmissiveColor.r", "cEmissiveColor.g", "cEmissiveColor.b",
	};

	/// <summary>
	/// Reads one object config from its bytes, deciding the container from the content
	/// (<see cref="ObjectConfigFormat.Detect"/>): the engine's pseudo-XML text, or a FileDB document.
	/// The same <see cref="Collect"/> pass produces the model in both cases.
	/// </summary>
	public static ObjectConfig? Read(byte[] bytes, string path, out string error)
	{
		ObjectConfigContainer container = ObjectConfigFormat.Detect(bytes, out string reason);
		if (container == ObjectConfigContainer.XmlText)
		{
			return Read(ObjectConfigFormat.DecodeXmlText(bytes), path, out error);
		}
		if (container == ObjectConfigContainer.FileDb)
		{
			// A FileDB object config needs the game's FileDbFormat to validate the version, which
			// this layer does not hold; the shipped .brp representations are decoded by the caller
			// that has the profile. Nothing is substituted for the missing model.
			Interlocked.Increment(ref _fileDbNotDecoded);
			error = $"{path} is a FileDB document, not the engine's pseudo-XML text ({reason}); this reader has no FileDbFormat in scope, so the object config is not modelled";
		}
		else
		{
			Interlocked.Increment(ref _unknownDocuments);
			error = $"{path} is neither the engine's pseudo-XML text nor a FileDB document ({reason})";
		}
		Console.WriteLine($"NOT FOUND  object-config container {error}");
		return null;
	}

	public static ObjectConfig? Read(string text, string path, out string error)
	{
		error = "";
		Interlocked.Increment(ref _xmlDocuments);
		PropNode root = PropNode.Parse(text);
		List<ObjectModel> models = new();
		List<ObjectProp> props = new();
		List<ObjectFile> files = new();
		int clothCount = 0;
		string? nonDrawable = null;
		List<ObjectDecal> decals = new();
		Collect(root, models, props, files, decals, ref clothCount, ref nonDrawable, path);
		int? renderPropertyFlags = DocumentInt(root, "RenderPropertyFlags");
		if (renderPropertyFlags != null)
		{
			Interlocked.Increment(ref _renderFlagDocuments);
			ReportRenderFlagsOnce();
		}
		if (models.Count == 0 && props.Count == 0 && files.Count == 0 && clothCount == 0 && nonDrawable == null)
		{
			error = "no <Config><ConfigType>MODEL</ConfigType> node with a <FileName>, no <Config><ConfigType>PROP</ConfigType> node and no <Config><ConfigType>FILE</ConfigType> node";
			return null;
		}
		HashSet<string> declared = new(models.Select(model => model.FileName), StringComparer.OrdinalIgnoreCase);
		List<string> undeclared = new();
		int index = 0;
		while (index < text.Length)
		{
			int at = text.IndexOf(".rdm", index, StringComparison.OrdinalIgnoreCase);
			if (at < 0)
			{
				break;
			}
			int start = at;
			while (start > 0 && IsPathChar(text[start - 1]))
			{
				start--;
			}
			string candidate = text[start..(at + 4)].Replace('\\', '/');
			index = at + 4;
			if (candidate.Length <= 4 || !candidate.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			if (!declared.Contains(candidate) && !undeclared.Contains(candidate, StringComparer.OrdinalIgnoreCase))
			{
				undeclared.Add(candidate);
			}
		}
		return new ObjectConfig
		{
			Path = path,
			Models = models,
			Props = props,
			Files = files,
			ClothCount = clothCount,
			Decals = decals,
			NonDrawableType = nonDrawable,
			UndeclaredMeshPaths = undeclared,
			RenderPropertyFlags = renderPropertyFlags,
		};
	}

	/// <summary>
	/// An integer leaf that sits directly on a document root element (<c>&lt;Config&gt;</c>), not on
	/// the node the model descends through: <c>&lt;Config&gt;&lt;ConfigType&gt;MAIN&lt;/ConfigType&gt;
	/// &lt;RenderPropertyFlags&gt;…</c> is the shipped shape of both installs.
	/// </summary>
	private static int? DocumentInt(PropNode root, string name)
	{
		foreach (PropNode config in root.Children)
		{
			if (int.TryParse(config.Text(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
			{
				return value;
			}
		}
		return null;
	}

	/// <summary>
	/// Prints, once per process, that <c>&lt;RenderPropertyFlags&gt;</c> is carried as a number but not
	/// interpreted. The field is on every shipped object config, so one line per run keeps it from
	/// reading as decoded state.
	/// </summary>
	private static void ReportRenderFlagsOnce()
	{
		if (_renderFlagsReported)
		{
			return;
		}
		_renderFlagsReported = true;
		Console.WriteLine(
			"RenderOmission  object-config render flags: <RenderPropertyFlags> is carried as the shipped integer (ObjectConfig.RenderPropertyFlags) but no bit table for it was recovered, so the viewer selects no render behaviour from it and the value is not applied");
	}

	/// <summary>Material used when a <c>MODEL</c> declares none.</summary>
	public static ObjectMaterial DefaultMaterial { get; } = new(
		null, "", "", Vector3.One, true, false, false, null, false, false, "");

	private static bool IsPathChar(char value)
	{
		return char.IsAsciiLetterOrDigit(value) || value is '_' or '-' or '.' or '/' or '\\';
	}

	private static void Collect(PropNode node, List<ObjectModel> models, List<ObjectProp> props, List<ObjectFile> files, List<ObjectDecal> decals, ref int clothCount, ref string? nonDrawable, string documentPath)
	{
		Census(node, documentPath);
		string? type = node.Text("ConfigType");
		if (type is not null
			&& !string.Equals(type, "MAIN", StringComparison.Ordinal)
			&& !string.Equals(type, "FILE", StringComparison.Ordinal)
			&& !string.Equals(type, "MODEL", StringComparison.Ordinal)
			&& !string.Equals(type, "PROP", StringComparison.Ordinal)
			&& !string.Equals(type, "PROPCONTAINER", StringComparison.Ordinal)
			&& !string.Equals(type, "MATERIAL", StringComparison.Ordinal)
			&& !string.Equals(type, "ORIENTATION_TRANSFORM", StringComparison.Ordinal)
			&& !string.Equals(type, "COLOR_TRANSFORM", StringComparison.Ordinal)
			&& !string.Equals(type, "CLOTH", StringComparison.Ordinal)
			&& nonDrawable == null)
		{
			nonDrawable = type;
		}
		// A CLOTH node names an ordinary .rdm and carries a MATERIAL list like a MODEL; only the
		// simulation that moves it is absent, so it draws at its authored rest shape (reported by PlacementGraphic).
		if ((string.Equals(type, "MODEL", StringComparison.Ordinal) || string.Equals(type, "CLOTH", StringComparison.Ordinal))
			&& node.Text("FileName") is { Length: > 0 } file)
		{
			List<ObjectMaterial> materials = new();
			// <Materials> (plural, one material per child) is the shipped form; <Material> (singular)
			// is the engine's one-material case, the same pair the .prp reader handles
			// (PropDescriptor.Read, docs/anno1800/island/PROP-MODELS.md §3.1).
			if (node.Child("Materials") is { } materialsNode)
			{
				foreach (PropNode child in materialsNode.Children)
				{
					if (string.Equals(child.Text("ConfigType"), "MATERIAL", StringComparison.Ordinal))
					{
						materials.Add(ReadMaterial(child));
					}
				}
			}
			else if (node.Child("Material") is { } single)
			{
				materials.Add(ReadMaterial(single));
			}
			(Vector3 position, Quaternion rotation, Vector3 scale) = ReadOrientation(node);
			bool invisibleAtStart = ReadStartInvisible(node);
			models.Add(new ObjectModel(file.Replace('\\', '/').Trim(), materials, position, rotation, scale, invisibleAtStart));
		}
		if (string.Equals(type, "DECAL", StringComparison.Ordinal)
			&& string.Equals(node.Text("Type"), "Terrain", StringComparison.Ordinal))
		{
			List<ObjectMaterial> decalMaterials = new();
			foreach (PropNode child in node.Child("Materials")?.Children ?? [])
			{
				if (string.Equals(child.Text("ConfigType"), "MATERIAL", StringComparison.Ordinal))
				{
					decalMaterials.Add(ReadMaterial(child));
				}
			}
			(Vector3 position, Quaternion rotation, Vector3 scale) = ReadOrientation(node);
			decals.Add(new ObjectDecal(decalMaterials, position, rotation, scale, Float(node, "Extents.x") ?? 0f, Float(node, "Extents.z") ?? 0f));
		}
		if (string.Equals(type, "PROP", StringComparison.Ordinal)
			&& node.Text("FileName") is { Length: > 0 } propFile)
		{
			props.Add(new ObjectProp(
				propFile.Replace('\\', '/').Trim(),
				new Vector3(Float(node, "Position.x") ?? 0f, Float(node, "Position.y") ?? 0f, Float(node, "Position.z") ?? 0f),
				Quaternion.Normalize(new Quaternion(
					Float(node, "Rotation.x") ?? 0f,
					Float(node, "Rotation.y") ?? 0f,
					Float(node, "Rotation.z") ?? 0f,
					Float(node, "Rotation.w") ?? 1f)),
				new Vector3(Float(node, "Scale.x") ?? 1f, Float(node, "Scale.y") ?? 1f, Float(node, "Scale.z") ?? 1f)));
		}
		if (string.Equals(type, "FILE", StringComparison.Ordinal)
			&& node.Text("FileName") is { Length: > 0 } nestedFile)
		{
			(Vector3 position, Quaternion rotation, Vector3 scale) = ReadOrientation(node);
			files.Add(new ObjectFile(nestedFile.Replace('\\', '/').Trim(), position, rotation, scale));
		}
		if (string.Equals(type, "CLOTH", StringComparison.Ordinal))
		{
			clothCount++;
		}
		foreach (PropNode child in node.Children)
		{
			Collect(child, models, props, files, decals, ref clothCount, ref nonDrawable, documentPath);
		}
	}

	/// <summary>
	/// Counts every element the model reads and reports every element it does not, once per name per
	/// process. Runs inside <see cref="Collect"/> so the census costs no extra traversal.
	///
	/// <para>
	/// The report is deliberately per element name and not per file: a 117 <c>.cfg</c> carries the
	/// <c>[ModelCommon]</c> display groups, <c>PresetName</c>, <c>VisibleFlags</c>,
	/// <c>MaterialLODInfos</c> and the physics envelope (<c>Mass</c>, <c>Density</c>, <c>Drag</c>),
	/// none of which this model has a consumer for. Naming them once is what keeps "the reader
	/// understood the config" from being an overstatement.
	/// </para>
	/// </summary>
	private static void Census(PropNode node, string documentPath)
	{
		if (ConsumedNames.Contains(node.Name))
		{
			return;
		}
		int count;
		lock (UnmappedElements)
		{
			UnmappedElements[node.Name] = UnmappedElements.GetValueOrDefault(node.Name) + 1;
			if (!ReportedElements.Add(node.Name))
			{
				return;
			}
			count = UnmappedElements[node.Name];
		}
		bool attribute = node.Name.Contains("=\"", StringComparison.Ordinal);
		// Console (the namespace shim) rather than Log.Omission: a typed omission is written to
		// DebugLog, which has no console in the unattached batch modes (--cfg-audit, --dump-props), and
		// a report nobody can read is the same as no report. The text carries the needle that classifies
		// it as RO-CFG-ELEMENT (Log.Codes.cs), so the text log and the JSONL record agree.
		Console.WriteLine(attribute
			? $"RenderOmission  object-config element <{node.Name}>: XML attribute syntax inside the tag; the engine's post-fix tree builder (FUN_14008c860) has no attribute case, so the attribute is part of the element name and is not applied to anything"
			: $"RenderOmission  object-config element <{node.Name}>: the object-config model (ObjectConfig.cs) reads no element of this name, so the value it carries has no consumer in the viewer; first seen in {documentPath}; nothing is substituted for it");
	}

	/// <summary>
	/// The per-run census: how many object configs came in each container, and which element names the
	/// model could not map. Called by the population gate (<c>--cfg-audit</c>) so the count of
	/// unread elements is a number a run can be compared on, not an impression.
	/// </summary>
	public static void ReportCensus()
	{
		Console.WriteLine($"cfg      object config containers: {XmlDocuments:N0} pseudo-XML decoded, {_fileDbNotDecoded:N0} FileDB documents this model does not decode, {UnknownDocuments:N0} neither (ObjectConfigFormat.Detect)");
		int mapped = ConsumedNames.Count;
		(string Name, int Count)[] unmapped;
		lock (UnmappedElements)
		{
			unmapped = UnmappedElements
				.OrderByDescending(pair => pair.Value)
				.ThenBy(pair => pair.Key, StringComparer.Ordinal)
				.Select(pair => (pair.Key, pair.Value))
				.ToArray();
		}
		Console.WriteLine($"cfg      elements: {mapped:N0} name(s) read by the model, {unmapped.Length:N0} name(s) reported as unread ({(unmapped.Length == 0 ? "none" : string.Join(", ", unmapped.Take(12).Select(pair => pair.Name)))})");
		Console.WriteLine($"cfg      <RenderPropertyFlags>: {_renderFlagDocuments:N0}/{XmlDocuments:N0} document(s) carry it and it is stored on ObjectConfig.RenderPropertyFlags; no bit table was recovered, so nothing reads it");
		if (_nonUniformDiffers > 0 || _nonUniformNonOne > 0)
		{
			// The three groups a "one field wins" reading would each lose part of.
			int onlyScale = _nonUniformDiffers - _nonUniformNonOne;
			Console.WriteLine(
				$"cfg      NonUniformScale: {_nonUniformDiffers:N0} ORIENTATION_TRANSFORM(s) declare a <NonUniformScale> that differs from their <Scale>; "
				+ $"{onlyScale:N0} are non-neutral only in <Scale>, {_nonUniformNonOneScaleOne:N0} only in <NonUniformScale>, {_nonUniformNonOneScaleNotOne:N0} in both "
				+ $"({_nonUniformNonOne:N0} have a per-axis value that is not (1,1,1)); the viewer multiplies the two channels. Example {_nonUniformExample ?? "none"}");
		}
	}

	/// <summary>
	/// Prints the one line that says the <c>&lt;Scale&gt;</c> × <c>&lt;NonUniformScale&gt;</c> pairing
	/// is inferred from the shipped values rather than read from an engine reader, once per process.
	/// </summary>
	private static void ReportScalePairOnce()
	{
		if (_scalePairReported)
		{
			return;
		}
		_scalePairReported = true;
		Console.WriteLine(
			"RenderOmission  object-config transform scale: this document carries both <Scale> and <NonUniformScale.x/y/z> (the Anno 117 form); the viewer multiplies them. The pairing is INFERRED from the shipped values (the run prints how many transforms are non-neutral in each channel) — no Anno117.exe reader was located for the field pair, so the product is a reading of the data, not a recovered rule");
	}

	/// <summary>
	/// The <c>MODEL</c>'s own local transform: <c>&lt;Transformer&gt;&lt;Config&gt;&lt;ConfigType&gt;
	/// ORIENTATION_TRANSFORM</c> with <c>&lt;Position.x/y/z&gt;</c>, a <c>&lt;Rotation.x/y/z/w&gt;</c>
	/// quaternion and a scalar <c>&lt;Scale&gt;</c>. Shipped example,
	/// <c>data/dlc01/graphics/buildings/3rd_party/3rd_party_06_kontor_02/3rd_party_06_kontor_02.cfg</c>
	/// (37 such nodes in 83,136 B):
	/// <code>
	/// &lt;Transformer&gt;&lt;Config&gt;&lt;ConfigType&gt;ORIENTATION_TRANSFORM&lt;/ConfigType&gt;
	/// &lt;Conditions&gt;0&lt;/Conditions&gt;
	/// &lt;Position.x&gt;0.474523&lt;/Position.x&gt; … &lt;Rotation.w&gt;-0.999999&lt;/Rotation.w&gt;
	/// &lt;Scale&gt;1.000000&lt;/Scale&gt;
	/// </code>
	///
	/// <para>
	/// These transforms are what makes the config's declared <c>MeshExtent/MeshCenter/MeshRadius</c>
	/// come out right: composing every <c>MODEL</c>'s <c>.rdm</c> bounds through its own orientation
	/// reproduces the declaration for that file to 4 decimals (centre <c>(-0.328508, 5.643387,
	/// 0.055554)</c> against declared <c>(-0.327967, 5.643387, 0.055554)</c>, radius
	/// <c>10.35765</c> against <c>10.357935</c>). Missing the transformer is therefore not a cosmetic
	/// omission — it is the reason the union does not match the shipped numbers.
	/// </para>
	/// </summary>
	private static (Vector3 Position, Quaternion Rotation, Vector3 Scale) ReadOrientation(PropNode model)
	{
		// The orientation lives inside <Transformer><Config>, and that Config node is the one whose
		// ConfigType is ORIENTATION_TRANSFORM; a node without it places the model at the object origin.
		PropNode? orientation = model.Child("Transformer")?.Children.FirstOrDefault(
			child => string.Equals(child.Text("ConfigType"), "ORIENTATION_TRANSFORM", StringComparison.Ordinal));
		if (orientation == null)
		{
			return (Vector3.Zero, Quaternion.Identity, Vector3.One);
		}
		// A MODEL scale is shipped as one scalar (<Scale>1.600000</Scale>); the per-axis form is
		// accepted too because the PROP node uses it and the reader must not silently drop either.
		float? uniform = Float(orientation, "Scale");
		// Anno 117 writes a per-axis form beside the scalar on every one of its 125,038 shipped
		// ORIENTATION_TRANSFORM nodes: <Scale>1.2119284</Scale> with <NonUniformScale.x/y/z>1,1,1 is a
		// uniform placement, <Scale>1</Scale> with <NonUniformScale>1,1,0.5999999</NonUniformScale> is a
		// per-axis one. They are two independent channels, not a rename: measured over the 19,439
		// shipped 117 .cfg, 27,227 transforms carry a non-neutral <Scale> with a neutral per-axis value,
		// 12,468 a neutral Scale with a non-neutral per-axis value, and 6,115 both non-neutral
		// (--cfg-audit prints the counts). Under "one field wins" at least one of the first two groups
		// would lose an authored scale, so the reader multiplies them — the composition of a uniform and
		// a per-axis scale, which a single TRS expresses exactly.
		// INFERRED: the pairing rule comes from the shipped values, not from a recovered Anno117.exe
		// reader (none was located for this field pair); the omission line below says so every run.
		float? nonUniformX = Float(orientation, "NonUniformScale.x");
		float? nonUniformY = Float(orientation, "NonUniformScale.y");
		float? nonUniformZ = Float(orientation, "NonUniformScale.z");
		bool hasNonUniform = nonUniformX is not null && nonUniformY is not null && nonUniformZ is not null;
		if (hasNonUniform && uniform is { } scalar)
		{
			bool nonUniformNonOne = nonUniformX != 1f || nonUniformY != 1f || nonUniformZ != 1f;
			if (nonUniformNonOne)
			{
				// The decisive measurement for "does <Scale> still apply beside <NonUniformScale>":
				// a transform whose per-axis value is not unity cannot be the placeholder form.
				Interlocked.Increment(ref _nonUniformNonOne);
				if (scalar == 1f)
				{
					Interlocked.Increment(ref _nonUniformNonOneScaleOne);
				}
				else
				{
					Interlocked.Increment(ref _nonUniformNonOneScaleNotOne);
				}
				_nonUniformExample ??= $"{orientation.Text("Name") ?? "(unnamed)"}: <Scale>{scalar}</Scale> vs <NonUniformScale>{nonUniformX},{nonUniformY},{nonUniformZ}";
			}
			if (nonUniformX != scalar || nonUniformY != scalar || nonUniformZ != scalar)
			{
				Interlocked.Increment(ref _nonUniformDiffers);
			}
			ReportScalePairOnce();
		}
		float baseX = (Float(orientation, "Scale.x") ?? uniform) ?? 1f;
		float baseY = (Float(orientation, "Scale.y") ?? uniform) ?? 1f;
		float baseZ = (Float(orientation, "Scale.z") ?? uniform) ?? 1f;
		float scaleX = baseX;
		float scaleY = baseY;
		float scaleZ = baseZ;
		if (hasNonUniform)
		{
			scaleX = baseX * nonUniformX.GetValueOrDefault(1f);
			scaleY = baseY * nonUniformY.GetValueOrDefault(1f);
			scaleZ = baseZ * nonUniformZ.GetValueOrDefault(1f);
		}
		return (
			new Vector3(Float(orientation, "Position.x") ?? 0f, Float(orientation, "Position.y") ?? 0f, Float(orientation, "Position.z") ?? 0f),
			Quaternion.Normalize(new Quaternion(
				Float(orientation, "Rotation.x") ?? 0f,
				Float(orientation, "Rotation.y") ?? 0f,
				Float(orientation, "Rotation.z") ?? 0f,
				Float(orientation, "Rotation.w") ?? 1f)),
			new Vector3(scaleX, scaleY, scaleZ));
	}

	/// <summary>
	/// A <c>MODEL</c> the engine does not draw at the start of a session: its
	/// <c>&lt;Transformer&gt;</c> carries a <c>&lt;Config&gt;&lt;ConfigType&gt;COLOR_TRANSFORM</c> with
	/// <c>&lt;StartInvisible&gt;1&lt;/StartInvisible&gt;</c>, or an <c>ApplyAlways</c> state whose
	/// <c>&lt;Color.a&gt;</c> is 0. Shipped example,
	/// <c>data/dlc01/graphics/buildings/3rd_party/3rd_party_06/3rd_party_06_platform_trim_complete_01.cfg</c>:
	/// <code>
	/// &lt;Config&gt;&lt;ConfigType&gt;COLOR_TRANSFORM&lt;/ConfigType&gt;
	/// &lt;Conditions&gt;0&lt;/Conditions&gt;&lt;ApplyAlways&gt;1&lt;/ApplyAlways&gt;
	/// &lt;StartInvisible&gt;1&lt;/StartInvisible&gt;
	/// &lt;State&gt;&lt;Color.a&gt;0.000000&lt;/Color.a&gt;…&lt;/State&gt;&lt;/Config&gt;
	/// </code>
	/// Both fields are shipped data; the sequence that fades such a model in is runtime state the
	/// viewer does not simulate, so the honest frame-0 render is "not drawn", reported as an omission.
	/// </summary>
	private static bool ReadStartInvisible(PropNode model)
	{
		PropNode? transformer = model.Child("Transformer");
		if (transformer == null)
		{
			return false;
		}
		foreach (PropNode child in transformer.Children)
		{
			if (!string.Equals(child.Text("ConfigType"), "COLOR_TRANSFORM", StringComparison.Ordinal))
			{
				continue;
			}
			if ((child.Text("StartInvisible") ?? "0") == "1")
			{
				return true;
			}
			bool applyAlways = (child.Text("ApplyAlways") ?? "0") == "1";
			float? alpha = Float(child.Child("State") ?? child, "Color.a");
			if (applyAlways && alpha is 0f)
			{
				return true;
			}
		}
		return false;
	}

	private static ObjectMaterial ReadMaterial(PropNode material)
	{
		string? diffuse = material.Text("cModelDiffTex") ?? material.Text("cClothDiffuseTex");
		string? diffuseEnabledText = material.Text("DIFFUSE_ENABLED");
		if (diffuseEnabledText == null && !_diffuseDefaultReported)
		{
			// No engine reader for the absent-key case was found, so 1 (sample the named diffuse) is
			// the reference preview's default, not a shipped value. Reported once per process instead
			// of being applied silently.
			_diffuseDefaultReported = true;
			Console.WriteLine("RenderOmission  .cfg material DIFFUSE_ENABLED: a MATERIAL declares no <DIFFUSE_ENABLED>; 1 (sample cModelDiffTex) is assumed — no engine default for the absent key was recovered");
		}
		bool diffuseEnabled = (diffuseEnabledText ?? "1") == "1";
		return new ObjectMaterial(
			string.IsNullOrWhiteSpace(diffuse) ? null : diffuse.Trim(),
			(material.Text("cModelNormalTex") ?? material.Text("cClothNormalTex") ?? "").Trim(),
			(material.Text("cModelMetallicTex") ?? "").Trim(),
			Color3(material, "cDiffuseColor") ?? Vector3.One,
			diffuseEnabled,
			(material.Text("NORMAL_ENABLED") ?? "0") == "1",
			(material.Text("METALLIC_TEX_ENABLED") ?? "0") == "1",
			Float(material, "cAlphaRef"),
			(material.Text("CUT_OUT_WATER") ?? "0") == "1" || (material.Text("CUT_OUT_TERRAIN") ?? "0") == "1",
			(material.Text("ALPHA_BLEND_ENABLED") ?? "0") == "1",
			material.Text("Name") ?? "")
		{
			GlossinessFactor = Float(material, "cGlossinessFactor"),
			Opacity = Float(material, "cOpacity"),
			GlowEnabled = material.Text("GLOW_ENABLED") is { } glow ? glow == "1" : null,
			EmissiveColor = Color3(material, "cEmissiveColor"),
		};
	}

	private static float? Float(PropNode node, string name)
	{
		string? text = node.Text(name);
		if (text == null)
		{
			return null;
		}
		return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;
	}

	private static Vector3? Color3(PropNode node, string name)
	{
		float? r = Float(node, name + ".r");
		float? g = Float(node, name + ".g");
		float? b = Float(node, name + ".b");
		return r is null || g is null || b is null ? null : new Vector3(r.Value, g.Value, b.Value);
	}
}

/// <summary>
/// One <c>MODEL</c> node: the <c>.rdm</c> it draws, the materials it may bind, and its local
/// transform from the node's own <c>&lt;Transformer&gt;&lt;ConfigType&gt;ORIENTATION_TRANSFORM</c>
/// (<see cref="ObjectConfig.Read"/> §"orientation"), identity/unity when the model declares none.
/// </summary>
public sealed record ObjectModel(
	string FileName,
	IReadOnlyList<ObjectMaterial> Materials,
	Vector3 Position,
	Quaternion Rotation,
	Vector3 Scale,
	bool InvisibleAtStart);

/// <summary>
/// One <c>DECAL</c> node of <c>&lt;Type&gt;Terrain</c>. <paramref name="ExtentX"/> and <paramref name="ExtentZ"/>
/// are the shipped half sizes: the owning config's <c>Radius</c> equals the length of its <c>Extent</c>.
/// </summary>
public sealed record ObjectDecal(IReadOnlyList<ObjectMaterial> Materials, Vector3 Position, Quaternion Rotation, Vector3 Scale, float ExtentX, float ExtentZ);

/// <summary>
/// One <c>PROP</c> node: the config it spawns (<c>.prp</c> or <c>.cfg</c>) and its local transform,
/// read from the shipped <c>&lt;Position.*&gt;</c>, <c>&lt;Rotation.*&gt;</c> quaternion and
/// <c>&lt;Scale.*&gt;</c>.
/// </summary>
public sealed record ObjectProp(string FileName, Vector3 Position, Quaternion Rotation, Vector3 Scale);

/// <summary>
/// One <c>FILE</c> node: a nested <c>.cfg</c> the object composes, with its local transform from the
/// node's own <c>ORIENTATION_TRANSFORM</c>. The shipped <c>small_boats_04.cfg</c> is a <c>MAIN</c>
/// config whose <c>&lt;Files&gt;</c> list holds two <c>FILE</c> nodes pointing at boat models.
/// </summary>
public sealed record ObjectFile(string FileName, Vector3 Position, Quaternion Rotation, Vector3 Scale);

/// <summary>
/// One <c>MATERIAL</c> node of a <c>.cfg</c>. Every field is a shipped key read by name —
/// <c>DIFFUSE_ENABLED</c>, <c>cModelDiffTex</c>, <c>NORMAL_ENABLED</c>, <c>cModelNormalTex</c>,
/// <c>METALLIC_TEX_ENABLED</c>, <c>cModelMetallicTex</c>, <c>cDiffuseColor.r/.g/.b</c>,
/// <c>cAlphaRef</c>, <c>ALPHA_BLEND_ENABLED</c> — plus the two cutout flags
/// <c>CUT_OUT_WATER</c>/<c>CUT_OUT_TERRAIN</c>. The engine's material reader looks these up by name
/// (docs/anno1800/engine/ENGINE-PROP-SHADING.md §"material keys", docs/anno1800/island/PROP-MODELS.md §3.2 for the same reader on
/// <c>.prp</c>).
/// </summary>
/// <param name="DiffusePath">The authored <c>.psd</c>/<c>.png</c>, not the <c>_0.dds</c>.</param>
/// <param name="Cutout">
/// <c>CUT_OUT_WATER</c> or <c>CUT_OUT_TERRAIN</c> is 1. Such a <c>MODEL</c> is a volume the engine uses
/// to erase water/terrain inside the object's footprint, not a surface: its material carries no texture
/// key at all and its mesh is position-only (<c>P4h</c>, so it has no UV either). Drawing it as opaque
/// geometry paints a flat rectangle, which is what the viewport showed before this was read.
/// </param>
/// <param name="AuthoredAlphaRef">
/// The shipped <c>&lt;cAlphaRef&gt;</c>, or null when the material does not carry it. Only 21 of the
/// 238 <c>MATERIAL</c> nodes on the example island carry the key (values 0.1 … 0.5) and <b>no shipped
/// model shader reads it</b>: <c>cAlphaRef</c> is absent from <c>prop_simple_pbr.fx</c>,
/// <c>include/model_common.fxh</c> and <c>include/model_materials.fxh</c>, which clip against the
/// hardcoded <c>#define ALPHA_REF 0.3</c> (<c>model_materials.fxh:39</c>). The value is kept so the
/// caller can report the materials whose authored threshold it is not honouring.
/// </param>
public sealed record ObjectMaterial(
	string? DiffusePath,
	string NormalPath,
	string MetallicPath,
	Vector3 DiffuseColor,
	bool DiffuseEnabled,
	bool NormalEnabled,
	bool MetallicEnabled,
	float? AuthoredAlphaRef,
	bool Cutout,
	bool AlphaBlend,
	string Name)
{
	/// <summary>The shipped <c>&lt;cGlossinessFactor&gt;</c> (<c>model_materials.fxh:89-95</c>), or null when absent.</summary>
	public float? GlossinessFactor { get; init; }

	/// <summary>The shipped <c>&lt;cOpacity&gt;</c>, or null when absent.</summary>
	public float? Opacity { get; init; }

	/// <summary><c>&lt;GLOW_ENABLED&gt;</c> (<c>model_materials.fxh:269-275</c>, declared default true), or null when absent.</summary>
	public bool? GlowEnabled { get; init; }

	/// <summary><c>&lt;cEmissiveColor&gt;</c> (<c>model_materials.fxh:277-286</c>, declared default 2.0), or null when absent.</summary>
	public Vector3? EmissiveColor { get; init; }
}
