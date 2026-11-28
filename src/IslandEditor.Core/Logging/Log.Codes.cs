using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Channels;

namespace IslandEditor.Core.Logging;

/// <summary>Code classification (omission / not-found codes), confidence and evidence recovery, and record keys. Pure.</summary>
public static partial class Log
{
	// ------------------------------------------------------------------ codes

	// Ordered: first match wins. Keep specific needles above general ones; paths such as
	// bucket_water_01/x.rdm contain "water", so "skinned mesh" must come first.
	private static readonly (string Needle, string Code)[] OmissionCodes =
	{
		// Specific needles (through "non-drawable"): checked over the head before the topic pass,
		// so "placement: ... no drawable mesh" is RO-NONDRAWABLE, not the topic's RO-PLACEMENT.
		("water displacement", "RO-WATER"),     // "displacement" contains "placement"
		("v-sync:",           "RO-VSYNC"),
		("msaa:",             "RO-MSAA"),
		("anti-aliasing:",    "RO-MSAA"),
		("mesh page",         "RO-MESH-PAGE"),  // topic is a path, so the topic pass never sees it
		("ambient field",     "RO-AMBIENT-FIELD"), // "post/lighting: N ambient field(s) are not in the document"
		("skinned mesh",      "RO-SKINNED"),
		("alpha reference",   "RO-ALPHAREF"),
		("DIFFUSE_ENABLED",   "RO-DIFFUSE-ENABLED"),
		("gloss and glow",    "RO-GLOSS-GLOW"),
		("metallic",          "RO-METALLIC-AO"),
		("start-invisible",   "RO-START-INVISIBLE"),
		("placement shading", "RO-PLACEMENT-SHADING"),
		("no drawable mesh",  "RO-NONDRAWABLE"),
		// Object-config model: an element the reader has no consumer for, and the 117 scale pair whose
		// pairing is inferred from the shipped values (ObjectConfig.cs). Specific: an element name such
		// as <cModelDiffTex> would otherwise be caught by the "material" topic needle.
		("object-config element", "RO-CFG-ELEMENT"),
		("object-config transform scale", "RO-CFG-SCALE"),
		("object-config render flags", "RO-CFG-RENDERFLAGS"),
		("prop terrain height", "RO-PROP-TERRAIN-HEIGHT"),
		("feedback actor",    "RO-FEEDBACK"),
		("island data:",      "RO-ISLAND-DATA"),
		("placement skinned", "RO-SKINNED"),
		("placement cloth",   "RO-CLOTH"),
		("cutout volume",     "RO-CUTOUT-VOLUME"),
		("non-drawable",      "RO-NONDRAWABLE"),
		// Content-census families (the island ships them; the viewer does not consume them).
		("audio",             "RO-AUDIO"),
		("particle",          "RO-PARTICLES"),
		("software rasterizer", "RO-SOFTWARE"),
		("terrain coverage",  "RO-TERRAIN-COVERAGE"),
		("terrain normals",   "RO-TERRAIN-NORMALS"),
		("water fft",         "RO-WATER-FFT"),
		("shadow",            "RO-SHADOW"),
		("bloom",             "RO-BLOOM"),
		("atmosphere",        "RO-ATMOSPHERE"),
		("flowers",           "RO-FLOWERS"),
		("cliff",             "RO-CLIFF"),
		("prop ",             "RO-PROP"),
		("sky ",              "RO-SKY"),
		("camera",            "RO-CAMERA"),
		("post ",             "RO-POST"),
		("placement",         "RO-PLACEMENT"),
		("terrain",           "RO-TERRAIN"),
		("tint",              "RO-TINT"),
		("material",          "RO-MATERIAL"),
		("water",             "RO-WATER"),
	};

	private static readonly (string Needle, string Code)[] NotFoundCodes =
	{
		// Object-config container detection: a document that is neither the engine's pseudo-XML nor a
		// FileDB document (ObjectConfigFormat.Detect). Specific so the path in the text cannot win.
		("object-config container", "NF-CFG-CONTAINER"),
		// A 117 .cfg MODEL names the authoring .fbx; its cooked sibling .rdm is absent from the install.
		("prop mesh", "NF-PROP-MESH"),
		// A constant the viewer computes but no reflected layout holds (Dx12Viewer.ShippedPlants.Set).
		("shipped constants", "NF-SHIPPED-CONSTANT"),
		("tint",      "NF-TINT"),
		("material",  "NF-MATERIAL"),
		("mesh page", "NF-MESH-PAGE"),
		("normal",    "NF-NORMAL-PAGE"),
		("height",    "NF-HEIGHT-PAGE"),
		("placement", "NF-PLACEMENT"),
	};

	/// <summary>
	/// Matches the message's topic first (text before the first ": " or " - ", e.g. "water" or
	/// "sky cloud box"), then the first <see cref="CodeScanLimit"/> characters. Without the topic
	/// pass, "water: ... 64^2 sky scattering cube" was coded RO-SKY.
	/// </summary>
	private static string Match((string Needle, string Code)[] table, string body, string fallback, int specific = 0)
	{
		string head = body.Length > CodeScanLimit ? body[..CodeScanLimit] : body;
		if (specific > 0 && Scan(table[..specific], head) is { } exact)
		{
			return exact;
		}
		int colon = body.IndexOf(": ", StringComparison.Ordinal);
		int dash = body.IndexOf(" - ", StringComparison.Ordinal);
		int cut = colon < 0 ? dash : dash < 0 ? colon : Math.Min(colon, dash);
		if (cut > 0 && cut <= 48)
		{
			string? topic = Scan(table, body[..cut]);
			if (topic != null)
			{
				return topic;
			}
		}
		return Scan(table, head) ?? fallback;
	}

	private static string? Scan((string Needle, string Code)[] table, string head)
	{
		foreach (var (needle, code) in table)
		{
			if (head.Contains(needle, StringComparison.OrdinalIgnoreCase))
			{
				return code;
			}
		}
		return null;
	}

	private static readonly int SpecificOmissionCodes =
		Array.FindIndex(OmissionCodes, entry => entry.Needle == "non-drawable") + 1;

	internal static string OmissionCode(string body) => Match(OmissionCodes, body, "RO-OTHER", SpecificOmissionCodes);
	internal static string NotFoundCode(string body) => Match(NotFoundCodes, body, "NF-OTHER");

	/// <summary>Stable code for a legacy text line, or null for ordinary output.</summary>
	internal static string? CodeFor(string text)
	{
		if (text.StartsWith("RenderOmission", StringComparison.Ordinal))
		{
			return OmissionCode(text["RenderOmission".Length..].TrimStart(' ', '-'));
		}
		if (text.StartsWith("NOT FOUND", StringComparison.Ordinal))
		{
			return NotFoundCode(text["NOT FOUND".Length..].TrimStart());
		}
		return null;
	}

	// ------------------------------------------------------------------ confidence / evidence recovery

	// Long hex only (>= 8 digits) so struct offsets like root+0x0C stay out; shader file:line; docs sections.
	// The docs alternative allows subdirectories: since the 2026-11-14 reorganisation citations look like
	// `docs/anno1800/water/ANNO1800-WATER.md` (old OCEAN), and the old `docs/[\w-]+\.md` silently dropped every one of them.
	private static readonly Regex EvidenceRx = new(
		@"0x[0-9a-fA-F]{8,}|\b[\w./-]+\.(?:fxh?|hlsli?):\d+(?:-\d+)?|docs/[\w./-]+\.md(?: §[\d.]+)?",
		RegexOptions.Compiled | RegexOptions.CultureInvariant);

	// Phrases the omission texts already use for each state. A plain "X is not implemented" stays
	// null: that is a known gap, not a claim about the engine, and has no confidence to report.
	private static readonly string[] InferredPhrases =
		{ "INFERRED", "is inferred", "are inferred", "is assumed", "are assumed" };
	private static readonly string[] UnknownPhrases =
		{ "UNKNOWN", "not recovered", "no recovered", "not proven", "not located", "was not located",
		  "no engine reader", "no producer", "not found (", "were not read", "is unavailable", "are unavailable",
		  "state is unavailable", "no engine default" };

	internal static string? LegacyConfidence(string text)
	{
		if (InferredPhrases.Any(p => text.Contains(p, StringComparison.Ordinal))) return "INFERRED";
		if (UnknownPhrases.Any(p => text.Contains(p, StringComparison.Ordinal))) return "UNKNOWN";
		if (text.Contains("verified at 0x", StringComparison.Ordinal)) return "VERIFIED";
		return null;
	}

	internal static string[]? LegacyEvidence(string text)
	{
		MatchCollection matches = EvidenceRx.Matches(text);
		if (matches.Count == 0)
		{
			return null;
		}
		return matches.Select(m => m.Value).Distinct(StringComparer.Ordinal).ToArray();
	}

	/// <summary>Stable key: file, member and an FNV-1a hash of the whole normalized template.</summary>
	private static string Key(string file, string member, string template)
	{
		ulong hash = 1469598103934665603UL;
		foreach (char c in template)
		{
			hash ^= c;
			hash *= 1099511628211UL;
		}
		return $"{Path.GetFileName(file)}:{member}:{hash:x16}";
	}
}
