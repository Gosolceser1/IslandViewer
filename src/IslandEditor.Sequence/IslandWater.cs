using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;
using IslandEditor.Formats.FileDb;

namespace IslandEditor.Sequence;

/// <summary>
/// The island's own water data, read as shipped and not interpreted yet:
/// <list type="bullet">
/// <item><c>rd3d.data</c> <c>WaterInfos</c> and <c>WaterFlow</c> — a <c>width</c>×<c>height</c> grid
/// with a <c>map</c> payload (the engine looks <c>WaterInfos</c> up by FNV-1a hash
/// <c>0x145201038</c> in <c>FUN_141DBEEB0</c>, <c>docs/anno1800/ANNO1800-08-LOAD-SEQUENCE-STREAMING.md</c> §4);</item>
/// <item><c>gamedata.data</c> <c>GameSessionManager/WorldManager/Water</c> and <c>…/RiverGrid</c> —
/// an <c>x</c>×<c>y</c> grid with a <c>bits</c> payload;</item>
/// <item>every placed object carrying <c>BezierPath/Path/BezierCurve</c>, with the knot fields
/// <c>p</c>, <c>i</c>, <c>o</c>, <c>w</c> and the object's water child (<c>River</c>, <c>Lake</c>,
/// <c>CoastLine</c>) and its <c>WaterColor</c>.</item>
/// </list>
/// <see cref="WaterGrid.BytesPerCell"/> is measured from the payload length (4 for both maps on
/// <c>moderate_l_01_river_01</c>). The channel meaning is the shipped shader's
/// (<c>functions_water.fxh:45-63</c>): <c>WaterInfos</c> = depth / coast waves / beach-vs-cliff /
/// static foam, <c>WaterFlow</c> = flow direction X / flow direction Z / distance from the coast /
/// unused, both sampled at <c>positionWS.xz * cWaterInfoCoord</c>. The engine copies each 4-byte cell
/// unchanged (<c>141d191a3</c>/<c>141d191ae</c>) into a single-mip <c>RF_R8G8B8A8</c> texture
/// (format id 6, <c>141d19444</c>), and writes a cell per two world units (<c>sar eax,1</c>).
/// </summary>
public sealed record IslandWater(
	WaterGrid? Infos,
	WaterGrid? Flow,
	WaterGrid? WorldWater,
	WaterGrid? RiverGrid,
	IReadOnlyList<WaterSpline> Splines,
	IReadOnlyList<string> Waterfalls,
	WaterFieldReport? Fields = null)
{
	public const string InfosPath = "WaterInfos";
	public const string FlowPath = "WaterFlow";
	public const string WorldWaterPath = "GameSessionManager/WorldManager/Water";
	public const string RiverGridPath = "GameSessionManager/WorldManager/RiverGrid";

	/// <summary>The child tags that name an object's water role (the shipped gamedata tag names).</summary>
	public static readonly string[] WaterKinds = ["River", "Lake", "CoastLine"];

	/// <summary>The <c>WaterInfos</c> grid alone, for the renderer.</summary>
	public static WaterGrid? ReadInfos(FileDbDocument rd3d) => Grid(rd3d.Attributes, InfosPath, "width", "height", "map");

	public static IslandWater Read(FileDbDocument rd3d, GameDataTree gameData)
	{
		WaterFieldReport fields = Census(gameData.StaticPlacements);
		fields.Print();
		return new IslandWater(
			Grid(rd3d.Attributes, InfosPath, "width", "height", "map"),
			Grid(rd3d.Attributes, FlowPath, "width", "height", "map"),
			Grid(gameData.Attributes, WorldWaterPath, "x", "y", "bits"),
			Grid(gameData.Attributes, RiverGridPath, "x", "y", "bits"),
			ReadSplines(gameData.StaticPlacements),
			WaterfallReferences(gameData),
			fields);
	}

	/// <summary>The <c>BezierPath</c> children <see cref="ReadSplines"/> reads.</summary>
	private static readonly HashSet<string> ReadPathFields = new(StringComparer.Ordinal) { "Path" };

	/// <summary>The <c>BezierPath/Path</c> children <see cref="ReadSplines"/> reads.</summary>
	private static readonly HashSet<string> ReadCurveFields = new(StringComparer.Ordinal) { "BezierCurve" };

	/// <summary>The knot fields <see cref="ReadSplines"/> reads into <see cref="WaterKnot"/>.</summary>
	private static readonly HashSet<string> ReadKnotFields = new(StringComparer.Ordinal) { "p", "i", "o", "w", "u0" };

	/// <summary>The water-kind node fields <see cref="ReadSplines"/> reads into <see cref="WaterSpline"/> (both games).</summary>
	private static readonly HashSet<string> ReadKindFields = new(StringComparer.Ordinal)
	{
		"WaterColor", "Turbidity", "RenderFlags", "RenderOrder", "ScatterColor", "ColorDeep", "ColorShallow",
		"ScatterStrength", "WaveIntensity", "ViewDepth", "MaxFoamDepth", "ShallowDepth", "AbsorptionSmoothness",
		"AbsorptionShallow",
	};

	/// <summary>
	/// Every field under a placed object's <c>BezierPath</c> and water-kind child that
	/// <see cref="ReadSplines"/> does not read, counted per path (the first unread level; its
	/// children are not listed separately), plus the object shapes the reader would otherwise drop
	/// without a word: a water-kind child with no <c>BezierPath</c> (no spline is produced), more than
	/// one water-kind child (only the first is read), and a <c>WaterColor</c> text that does not parse.
	/// The key is <c>&lt;kind&gt;/&lt;path&gt;</c>, the kind being the water child's tag or
	/// <c>(no water child)</c> for a path object with none (work areas, plain BezierPath assets).
	/// </summary>
	internal static WaterFieldReport Census(IReadOnlyList<AreaObjectPlacement> placements)
	{
		Dictionary<string, int> unread = new(StringComparer.Ordinal);
		int withoutPath = 0, multipleKinds = 0, pathObjects = 0, nonWaterPaths = 0;
		List<string> unparsedColours = [];
		void Count(string key) => unread[key] = unread.GetValueOrDefault(key) + 1;
		foreach (AreaObjectPlacement placement in placements)
		{
			List<AreaObjectDataNode> kinds = placement.Data.Children.Where(child => WaterKinds.Contains(child.Name, StringComparer.Ordinal)).ToList();
			List<AreaObjectDataNode> paths = placement.Data.Children.Where(child => child.Name == "BezierPath").ToList();
			if (paths.Count == 0 && kinds.Count == 0)
			{
				continue;
			}
			string kind = kinds.Count == 0 ? "(no water child)" : kinds[0].Name;
			if (paths.Count == 0)
			{
				withoutPath++;
			}
			else
			{
				pathObjects++;
				if (kinds.Count == 0)
				{
					nonWaterPaths++;
				}
			}
			if (kinds.Count > 1)
			{
				multipleKinds++;
			}
			foreach (AreaObjectDataNode path in paths)
			{
				foreach (AreaObjectDataNode pathChild in path.Children)
				{
					if (!ReadPathFields.Contains(pathChild.Name))
					{
						Count($"{kind}/BezierPath/{pathChild.Name}");
						continue;
					}
					foreach (AreaObjectDataNode curveChild in pathChild.Children)
					{
						if (!ReadCurveFields.Contains(curveChild.Name))
						{
							Count($"{kind}/BezierPath/Path/{curveChild.Name}");
							continue;
						}
						foreach (AreaObjectDataNode knot in curveChild.Children)
						{
							foreach (AreaObjectDataNode field in knot.Children.Where(field => !ReadKnotFields.Contains(field.Name)))
							{
								Count($"{kind}/BezierPath/Path/BezierCurve/{knot.Name}/{field.Name}");
							}
						}
					}
				}
			}
			foreach (AreaObjectDataNode kindNode in kinds.Take(1))
			{
				foreach (AreaObjectDataNode field in kindNode.Children.Where(field => !ReadKindFields.Contains(field.Name)))
				{
					Count($"{kind}/{kindNode.Name}/{field.Name}");
				}
				string? colour = Child(kindNode, "WaterColor")?.Value;
				if (colour != null && ParseWaterColor(colour) == null)
				{
					unparsedColours.Add($"{kind} {placement.Guid}: '{colour}'");
				}
			}
		}
		return new WaterFieldReport(unread, pathObjects, nonWaterPaths, withoutPath, multipleKinds, unparsedColours);
	}

	private static WaterGrid? Grid(Func<string, IEnumerable<FileDbAttribute>> attributes, string path, string widthName, string heightName, string dataName)
	{
		byte[]? width = First(attributes(path + "/" + widthName));
		byte[]? height = First(attributes(path + "/" + heightName));
		List<byte> data = new();
		int chunks = 0;
		foreach (FileDbAttribute attribute in attributes(path + "/" + dataName))
		{
			data.AddRange(attribute.Content.ToArray());
			chunks++;
		}
		if (width == null && height == null && chunks == 0)
		{
			return null;
		}
		return new WaterGrid(path, Int(width), Int(height), data.ToArray(), chunks);
	}

	private static byte[]? First(IEnumerable<FileDbAttribute> attributes)
	{
		foreach (FileDbAttribute attribute in attributes)
		{
			return attribute.Content.ToArray();
		}
		return null;
	}

	private static int Int(byte[]? bytes)
	{
		return bytes is { Length: 4 } ? BinaryPrimitives.ReadInt32LittleEndian(bytes) : -1;
	}

	internal static List<WaterSpline> ReadSplines(IReadOnlyList<AreaObjectPlacement> placements)
	{
		List<WaterSpline> splines = new();
		foreach (AreaObjectPlacement placement in placements)
		{
			AreaObjectDataNode? path = Child(placement.Data, "BezierPath");
			if (path == null)
			{
				continue;
			}
			AreaObjectDataNode? kindNode = placement.Data.Children.FirstOrDefault(child => WaterKinds.Contains(child.Name, StringComparer.Ordinal));
			string? color = kindNode == null ? null : Child(kindNode, "WaterColor")?.Value;
			// Anno 117 ships the inland scatter colour as <ScatterColor> (three floats); the captured
			// cbInlandWater.cIWScatterColor equals that triple to 1e-7 (frame 21767, eid 8424, island
			// celtic_island_3rdparty_trader_02), which ties the document field to the shader constant.
			Vector3? scatterColor = kindNode == null ? null : Vec(Child(kindNode, "ScatterColor")?.Value);
			// Anno 117 ships the inland colours on the River/Lake node itself: <ColorDeep> /
			// <ColorShallow> (three floats each). CONFIRMED against the frame-12088 capture: the
			// captured cbInlandWater.cIWColorDeep (0.215686, 0.25098, 0.290196) and cIWColorShallow
			// (0.258824, 0.301961, 0.34902) equal this island's River node values to every shipped
			// digit, so these document fields ARE the shader constants — not the ambient <Water> block
			// and not the WaterInfos grid (both probed and excluded in earlier rounds).
			Vector3? colorDeep = kindNode == null ? null : Vec(Child(kindNode, "ColorDeep")?.Value);
			Vector3? colorShallow = kindNode == null ? null : Vec(Child(kindNode, "ColorShallow")?.Value);
			// The rest of the node's shipped surface terms, each a captured cbInlandWater constant when
			// the object declares it (ScatterStrength 0.1 matches amb_celtic_03's <ScatterStrength>).
			float? scatterStrength = kindNode == null ? null : Float(Child(kindNode, "ScatterStrength")?.Value);
			float? waveIntensity = kindNode == null ? null : Float(Child(kindNode, "WaveIntensity")?.Value);
			float? viewDepth = kindNode == null ? null : Float(Child(kindNode, "ViewDepth")?.Value);
			float? maxFoamDepth = kindNode == null ? null : Float(Child(kindNode, "MaxFoamDepth")?.Value);
			float? shallowDepth = kindNode == null ? null : Float(Child(kindNode, "ShallowDepth")?.Value);
			float? absorptionSmoothness = kindNode == null ? null : Float(Child(kindNode, "AbsorptionSmoothness")?.Value);
			float? absorptionShallow = kindNode == null ? null : Float(Child(kindNode, "AbsorptionShallow")?.Value);
			// The object's own surface terms (AUDIT-INLAND-WATER §1): Turbidity is the shader's
			// cInlandWaterTurbidity (258 of 521 rivers ship it; 0.5 on 160), RenderFlags/RenderOrder
			// are its draw state. Absent stays null, never a defaulted value.
			float? turbidity = kindNode == null ? null : FloatBits(Child(kindNode, "Turbidity")?.Value);
			int? renderFlags = kindNode == null ? null : Integer(Child(kindNode, "RenderFlags")?.Value);
			int? renderOrder = kindNode == null ? null : Integer(Child(kindNode, "RenderOrder")?.Value);
			List<WaterKnot> knots = new();
			int malformed = 0;
			foreach (AreaObjectDataNode curve in path.Children.Where(child => child.Name == "Path").SelectMany(p => p.Children).Where(child => child.Name == "BezierCurve"))
			{
				foreach (AreaObjectDataNode knot in curve.Children)
				{
					Vector3? p = Vec(Child(knot, "p")?.Value);
					if (p == null)
					{
						malformed++;
						continue;
					}
					knots.Add(new WaterKnot(
						p.Value,
						Vec(Child(knot, "i")?.Value),
						Vec(Child(knot, "o")?.Value),
						Float(Child(knot, "w")?.Value),
						Vec(Child(knot, "u0")?.Value)));
				}
			}
			splines.Add(new WaterSpline(
				placement.Guid,
				placement.Container,
				kindNode?.Name,
				ParseWaterColor(color),
				color,
				knots,
				malformed,
				turbidity,
				renderFlags,
				renderOrder,
				scatterColor,
				colorDeep,
				colorShallow,
				scatterStrength,
				waveIntensity,
				viewDepth,
				maxFoamDepth,
				shallowDepth,
				absorptionSmoothness,
				absorptionShallow));
		}
		return splines;
	}

	/// <summary>
	/// Every value under a placed object that names a waterfall: the object's
	/// <c>DynamicVariation/ConfigFilename</c> and any descendant value carrying <c>waterfall</c>
	/// (case-insensitive). Waterfalls are shipped as effect objects (<c>data/graphics/effects/water/
	/// waterfall_01.cfg</c> and its particle <c>.rdp</c> files), so an island that places one has to
	/// name it somewhere in its object document; this reports the names instead of assuming the
	/// effect exists because the asset does.
	/// </summary>
	public static IReadOnlyList<string> WaterfallReferences(GameDataTree gameData)
	{
		List<string> references = new();
		foreach (AreaObjectPlacement placement in gameData.StaticPlacements)
		{
			if (placement.ConfigFilename != null && ContainsWaterfall(placement.ConfigFilename))
			{
				references.Add(placement.ConfigFilename);
			}
			Collect(placement.Data, references);
		}
		return references;
	}

	private static void Collect(AreaObjectDataNode node, List<string> references)
	{
		if (node.Value != null && ContainsWaterfall(node.Value))
		{
			references.Add(node.Value);
		}
		foreach (AreaObjectDataNode child in node.Children)
		{
			Collect(child, references);
		}
	}

	private static bool ContainsWaterfall(string value)
	{
		return value.Contains("waterfall", StringComparison.OrdinalIgnoreCase);
	}

	private static AreaObjectDataNode? Child(AreaObjectDataNode node, string name)
	{
		return node.Children.FirstOrDefault(child => child.Name == name);
	}

	/// <summary>
	/// The object's <c>WaterColor</c> as ARGB (<c>0xAARRGGBB</c>). The text has two shipped forms, and
	/// which one appears is decided by the island schema, not by the value:
	/// <list type="bullet">
	/// <item>a decimal <c>Int32</c> (515 of 515 shipped River colours, e.g. <c>-16573390</c>) — the schema
	/// types <c>…/River/WaterColor</c> as <c>Int32</c>
	/// (<c>IslandEditor.Formats.FileDb.Schemas.Anno1800Island.GameData.xml:143/206</c>);</item>
	/// <item>8 hex digits (2 of 2 shipped Lake colours, <c>321C03FF</c>) — the schema has no entry for
	/// <c>…/Lake/WaterColor</c>, so the converter prints the field's raw bytes in file order
	/// (<c>FileDbXmlConverter.cs:64</c>, <c>Convert.ToHexString(content)</c>). Those bytes are the
	/// little-endian <c>Int32</c>: <c>32 1C 03 FF</c> = <c>0xFF031C32</c> = <c>-16573390</c>, which is
	/// exactly the River colour stored as decimal on both islands that carry the hex lake
	/// (<c>colony01_3rdparty04_01</c>, <c>scenario03_3rdparty04_01</c>), and alpha <c>FF</c> like all 515
	/// decimal colours. Reading the hex as a big-endian number (before 2026-11-25) gave
	/// <c>0x321C03FF</c>: alpha 0x32 and a pure blue RGB (0x1C, 0x03, 0xFF) instead of (0x03, 0x1C, 0x32).</item>
	/// </list>
	/// Anything else (no other form ships) is null; <see cref="Census"/> counts it as unparsed. An all-digit
	/// raw-byte dump would be read as decimal here; none ships (both hex values contain letters), and the
	/// root fix for that ambiguity is a schema entry for <c>Lake/WaterColor</c>.
	/// </summary>
	internal static int? ParseWaterColor(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		string value = text.Trim();
		if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int decimalValue))
		{
			return decimalValue;
		}
		if (value.Length == 8 && uint.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
		{
			return BinaryPrimitives.ReadInt32LittleEndian(Convert.FromHexString(value));
		}
		return null;
	}

	private static float? Float(string? text)
	{
		return text != null && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;
	}

	/// <summary>
	/// A float-valued river attribute that the document stores as the <b>IEEE-754 bit pattern</b> of the
	/// value in an <c>Int32</c> field (<c>Anno1800Island.GameData.xml:142</c>,
	/// <c>AreaObjectManager/EditorObject/objects/None/River/Turbidity Type="Int32"</c>). The shipped values
	/// are <c>1056964608</c> = <c>0x3F000000</c> = <b>0.5</b> and <c>1069547520</c> = <c>0x3FC00000</c> =
	/// <b>1.5</b> — the two turbidities the GPU capture binds (<c>cInlandWaterTurbidity</c> 0.5 on
	/// <c>colony01_c_01</c>, whose rivers store <c>1056964608</c>; <c>docs/anno1800/water/ANNO1800-WATER.md (old INLAND)</c> §3).
	/// A decimal parse would read <c>1.07e9</c> and saturate the shipped shore lerp
	/// (<c>water_inland_water.fx:1036</c>), so the bits are reinterpreted instead of scaled.
	/// </summary>
	private static float? FloatBits(string? text)
	{
		return text != null && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bits)
			? BitConverter.Int32BitsToSingle(bits)
			: null;
	}

	private static int? Integer(string? text)
	{
		return text != null && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : null;
	}

	private static Vector3? Vec(string? text)
	{
		if (text == null)
		{
			return null;
		}
		string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length != 3
			|| !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
			|| !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
			|| !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
		{
			return null;
		}
		return new Vector3(x, y, z);
	}
}

/// <summary>
/// What <see cref="IslandWater.Census"/> found that the spline reader does not carry: unread field paths
/// with their occurrence counts, and the object shapes that produce no or a partial spline.
/// </summary>
public sealed record WaterFieldReport(
	IReadOnlyDictionary<string, int> UnreadFields,
	int PathObjects,
	int NonWaterPathObjects,
	int WaterObjectsWithoutPath,
	int ObjectsWithSeveralWaterKinds,
	IReadOnlyList<string> UnparsedWaterColors)
{
	/// <summary>
	/// One line for the unread fields and one per dropped shape, each with its count. The unread fields
	/// carry no consumer in the shipped inland water shaders: the per-object constants are
	/// <c>cInlandWaterColor</c>/<c>Flags</c>/<c>Turbidity</c>/<c>HeightOffset</c>
	/// (<c>constants_inland_water.fxh:16-19</c>) and the vertex carries position, N/T/B, uv, the
	/// <c>u0</c> flow speeds and flags (<c>water_inland_water.fx:213-222</c>).
	/// </summary>
	public void Print()
	{
		if (UnreadFields.Count > 0)
		{
			Console.WriteLine($"RenderOmission  water reader: {UnreadFields.Values.Sum():N0} field occurrence(s) under BezierPath / River / Lake / CoastLine of {PathObjects:N0} path object(s) ({NonWaterPathObjects:N0} with no water child) are not read: "
				+ string.Join(", ", UnreadFields.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key} x{pair.Value:N0}"))
				+ " (IslandWater reads BezierCurve p/i/o/w/u0 and the kind node's surface terms; no inland shader constant or vertex input carries the rest, constants_inland_water.fxh:16-19, water_inland_water.fx:213-222)");
		}
		if (WaterObjectsWithoutPath > 0)
		{
			Console.WriteLine($"RenderOmission  water reader: {WaterObjectsWithoutPath:N0} River/Lake/CoastLine object(s) carry no BezierPath, so no spline is produced for them");
		}
		if (ObjectsWithSeveralWaterKinds > 0)
		{
			Console.WriteLine($"RenderOmission  water reader: {ObjectsWithSeveralWaterKinds:N0} object(s) carry more than one River/Lake/CoastLine child; only the first is read");
		}
		if (UnparsedWaterColors.Count > 0)
		{
			Console.WriteLine($"RenderOmission  water reader: {UnparsedWaterColors.Count:N0} WaterColor value(s) are neither a decimal Int32 nor 8 raw hex digits, so the object has no colour: {string.Join("; ", UnparsedWaterColors)}");
		}
	}
}

/// <summary>A shipped water grid. <see cref="Width"/>/<see cref="Height"/> are -1 when the field is absent.</summary>
public sealed record WaterGrid(string Path, int Width, int Height, byte[] Data, int DataChunks)
{
	public long Cells => Width > 0 && Height > 0 ? (long)Width * Height : 0;

	/// <summary>Payload bytes per declared cell, measured; fractional for a bit field.</summary>
	public double BytesPerCell => Cells > 0 ? (double)Data.Length / Cells : 0;

	public int NonZeroBytes => Data.Count(value => value != 0);
}

/// <summary>
/// One knot of a shipped <c>BezierCurve</c>: position, in/out tangents, width and the <c>u0</c>
/// triple. The mesh rule is recovered from a GPU capture (docs: the inland-water audit): two vertices
/// per path point at <c>p ± (w/2)·perp</c>, where <c>w</c> is the full river width, and <c>u0</c> is
/// the three flow speeds (left shore, centre, right shore).
/// </summary>
public sealed record WaterKnot(Vector3 Position, Vector3? In, Vector3? Out, float? Width, Vector3? FlowSpeed = null);

/// <summary>A placed object's Bezier path and the water role its gamedata declares (null when none).</summary>
public sealed record WaterSpline(
	string? Guid,
	string? Container,
	string? Kind,
	int? WaterColorArgb,
	string? WaterColorText,
	IReadOnlyList<WaterKnot> Knots,
	int MalformedKnots,
	float? Turbidity = null,
	int? RenderFlags = null,
	int? RenderOrder = null,
	/// <summary>
	/// Anno 117's <c>River|Lake/ScatterColor</c> (three linear floats). 1800 objects carry an ARGB
	/// <c>WaterColor</c> instead; the 117 field matches the captured <c>cbInlandWater.cIWScatterColor</c>
	/// (frame 21767, eid 8424) and has no consumer in this build yet.
	/// </summary>
	Vector3? ScatterColor = null,
	/// <summary>
	/// Anno 117's <c>River/Lake/ColorDeep</c> — CONFIRMED to be the shader's
	/// <c>cbInlandWater.cIWColorDeep</c>: the frame-12088 capture holds (0.215686, 0.25098, 0.290196)
	/// and this island's River node stores 0.21568628 0.2509804 0.2901961. Null when the object
	/// declares none (the island's Lake node carries no colours), which is reported, never defaulted.
	/// </summary>
	Vector3? ColorDeep = null,
	/// <summary>
	/// Anno 117's <c>River/Lake/ColorShallow</c> — CONFIRMED to be <c>cbInlandWater.cIWColorShallow</c>
	/// (capture 0.258824, 0.301961, 0.34902 against the node's 0.25882354 0.3019608 0.34901962).
	/// </summary>
	Vector3? ColorShallow = null,
	/// <summary>117 <c>ScatterStrength</c>, the shader's <c>cIWScatterStrength</c> (0.1 here matches amb_celtic_03).</summary>
	float? ScatterStrength = null,
	/// <summary>117 <c>WaveIntensity</c>, a captured <c>cbInlandWater</c> surface term.</summary>
	float? WaveIntensity = null,
	/// <summary>117 <c>ViewDepth</c>.</summary>
	float? ViewDepth = null,
	/// <summary>117 <c>MaxFoamDepth</c>.</summary>
	float? MaxFoamDepth = null,
	/// <summary>117 <c>ShallowDepth</c>.</summary>
	float? ShallowDepth = null,
	/// <summary>117 <c>AbsorptionSmoothness</c>.</summary>
	float? AbsorptionSmoothness = null,
	/// <summary>117 <c>AbsorptionShallow</c> (the property serializer's +0x28, default 1); read for the shipped cbInlandWater block.</summary>
	float? AbsorptionShallow = null);
