using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Numerics;
using IslandEditor.Sequence;

namespace IslandEditor.Viewer;

/// <summary>
/// The shipped per-model bounding info (<c>&lt;model&gt;.ifo</c>, text): <c>&lt;Info&gt;</c> with a
/// <c>&lt;BoundingBox&gt;</c> carrying <c>&lt;Name&gt;</c>, <c>&lt;Position&gt;</c> (xf/yf/zf),
/// <c>&lt;Rotation&gt;</c> (xf/yf/zf/wf quaternion) and <c>&lt;Extents&gt;</c> (xf/yf/zf).
///
/// <para>
/// Every shipped <c>.prp</c>/<c>.cfg</c> model has a same-stem <c>.ifo</c> companion (e.g.
/// <c>tree_fir_01_var0.ifo</c> 551 B beside <c>tree_fir_01_var0.prp</c>; <c>3rd_party_01.ifo</c>
/// 1,405 B beside its building set). The element names are the engine's own strings —
/// <c>BoundingBox</c> 0x145112900, <c>Extents</c> 0x1451129e0 — so the format is a shipped
/// document, not a viewer invention. Empty files (e.g. <c>dirt_decal_01.ifo</c> is
/// <c>&lt;Info&gt;&lt;/&gt;</c>) carry no bounds.
/// </para>
///
/// <para>
/// <c>Extents</c> are <b>half-extents</b>: on 105 of 105 compared Anno 1800 models they equal the
/// mesh half-extents exactly (2026-11-30, <c>RO-MODEL-INFO</c>), and match the full mesh extents in 0.
/// Which engine consumer reads them (selection, culling sphere, placement footprint are candidates) is
/// NOT traced, so the viewer reports them and does <b>not</b> substitute them for its own vertex-derived
/// <see cref="RdmMesh.BoundsMin"/>/<see cref="RdmMesh.BoundsMax"/>.
/// </para>
///
/// <para>
/// Anno 1800 only: every sample and the element-name strings (<c>BoundingBox</c> 0x145112900,
/// <c>Extents</c> 0x1451129e0) are Anno1800.exe. Anno 117 ships <c>.ifo</c> too (12,769 files) but its
/// content is not decoded; BN's string list does not index UTF-16, so a miss there is not absence.
/// </para>
/// </summary>
public sealed record ModelInfoBounds(Vector3 Position, Quaternion Rotation, Vector3 Extents, string Path)
{
	/// <summary>The companion document path for a model descriptor (<c>&lt;stem&gt;.ifo</c>).</summary>
	public static string CompanionPath(string descriptorPath)
	{
		int slash = descriptorPath.LastIndexOfAny(['/', '\\']);
		int dot = descriptorPath.LastIndexOf('.');
		return dot > slash ? descriptorPath[..dot] + ".ifo" : descriptorPath + ".ifo";
	}

	/// <summary>Reads the companion <c>.ifo</c>; null with a stated reason when absent or empty.</summary>
	public static ModelInfoBounds? Read(IGameDataSource source, string descriptorPath, out string status)
	{
		string path = CompanionPath(descriptorPath);
		if (!source.TryFind(path, out _))
		{
			status = "no .ifo companion";
			return null;
		}
		// The document is the engine's pseudo-XML (the same tree the .prp/.cfg reader builds with
		// FUN_14008c860: any tag whose first byte is '/' closes the current element, so both </> and
		// </Name> work). Parse it with that reader instead of regexes over the raw bytes.
		string text = Encoding.UTF8.GetString(source.Read(path));
		PropNode root = PropNode.Parse(text);
		PropNode? info = FindNode(root, "Info") ?? root;
		PropNode? box = FindNode(info, "BoundingBox");
		if (box == null)
		{
			status = "empty <Info> (no BoundingBox)";
			return null;
		}
		Vector3 position = Vector(box, "Position") ?? Vector3.Zero;
		Vector3 extents = Vector(box, "Extents") ?? Vector3.Zero;
		if (extents == Vector3.Zero && position == Vector3.Zero)
		{
			status = "BoundingBox without readable Position/Extents";
			return null;
		}
		Quaternion rotation = Quaternion.Identity;
		PropNode? rot = FindNode(box, "Rotation");
		if (rot != null && Float(rot, "xf") is float rx && Float(rot, "yf") is float ry && Float(rot, "zf") is float rz && Float(rot, "wf") is float rw)
		{
			rotation = new Quaternion(rx, ry, rz, rw);
		}
		status = path;
		return new ModelInfoBounds(position, rotation, extents, path);
	}

	/// <summary>Depth-first search for the first node with the given name (the tree may be nested).</summary>
	private static PropNode? FindNode(PropNode node, string name)
	{
		foreach (PropNode child in node.Children)
		{
			if (string.Equals(child.Name, name, StringComparison.Ordinal))
			{
				return child;
			}
			if (FindNode(child, name) is { } nested)
			{
				return nested;
			}
		}
		return null;
	}

	/// <summary>A vector node whose components are the pseudo-XML leaves <c>xf</c>/<c>yf</c>/<c>zf</c>.</summary>
	private static Vector3? Vector(PropNode parent, string name)
	{
		PropNode? node = FindNode(parent, name);
		if (node == null || Float(node, "xf") is not float x || Float(node, "yf") is not float y || Float(node, "zf") is not float z)
		{
			return null;
		}
		return new Vector3(x, y, z);
	}

	private static float? Float(PropNode parent, string name)
	{
		PropNode? leaf = FindNode(parent, name);
		return leaf != null && float.TryParse(leaf.Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : null;
	}	private static bool TryVector(string body, string element, out Vector3 value)
	{
		value = Vector3.Zero;
		Match match = Regex.Match(body, "<" + element + ">(?<body>.*?)</" + element + ">", RegexOptions.Singleline | RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			return false;
		}
		string inner = match.Groups["body"].Value;
		if (!TryFloat(inner, "xf", out float x) || !TryFloat(inner, "yf", out float y) || !TryFloat(inner, "zf", out float z))
		{
			return false;
		}
		value = new Vector3(x, y, z);
		return true;
	}

	private static bool TryFloat(string body, string element, out float value)
	{
		value = 0f;
		Match match = Regex.Match(body, "<" + element + ">(?<value>[^<]*)</>", RegexOptions.CultureInvariant);
		return match.Success && float.TryParse(match.Groups["value"].Value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
	}
}
