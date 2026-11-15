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
/// <c>0x145201038</c> in <c>FUN_141DBEEB0</c>, <c>docs/anno1800/engine/ENGINE-SEQUENCE-ISLANDS.md</c> §4);</item>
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
	IReadOnlyList<string> Waterfalls)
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
		return new IslandWater(
			Grid(rd3d.Attributes, InfosPath, "width", "height", "map"),
			Grid(rd3d.Attributes, FlowPath, "width", "height", "map"),
			Grid(gameData.Attributes, WorldWaterPath, "x", "y", "bits"),
			Grid(gameData.Attributes, RiverGridPath, "x", "y", "bits"),
			ReadSplines(gameData.StaticPlacements),
			WaterfallReferences(gameData));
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

	private static List<WaterSpline> ReadSplines(IReadOnlyList<AreaObjectPlacement> placements)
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
				renderOrder));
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
	/// The object's <c>WaterColor</c> as ARGB. The shipped documents write it in two forms: a decimal
	/// 32-bit value (e.g. <c>-16573390</c>) and an unprefixed hex string (e.g. <c>321C03FF</c>); a
	/// 6-digit hex value has no alpha and is given 0xFF. Accepting only decimal silently dropped every
	/// hex-coloured river/lake as "no colour".
	/// </summary>
	private static int? ParseWaterColor(string? text)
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
		if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
		{
			value = value[2..];
		}
		if ((value.Length == 6 || value.Length == 8)
			&& uint.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint hex))
		{
			return unchecked((int)(value.Length == 6 ? hex | 0xFF000000u : hex));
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
	/// <c>colony01_c_01</c>, whose rivers store <c>1056964608</c>; <c>docs/anno1800/water/INLAND.md</c> §3).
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
	int? RenderOrder = null);
