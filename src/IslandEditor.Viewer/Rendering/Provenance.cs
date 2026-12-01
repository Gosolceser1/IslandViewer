namespace IslandEditor.Viewer;

/// <summary>
/// Where an Object Info value came from. Every row of a click report carries one tag so a typed-in viewer value can
/// never pass for game data:
/// <list type="bullet">
/// <item><c>[GAME FILE]</c> parsed from the install's shipped files (island rd3d/.a7m, .tmc/.ctt pages, material set,
/// .dds, .fxo, ambient .xml) when the scene loaded, or re-read at the click.</item>
/// <item><c>[EXE]</c> read from the installed Anno1800.exe (GameExecutable / EngineConstant).</item>
/// <item><c>[GPU]</c> read back from a GPU resource at the click.</item>
/// <item><c>[VIEWER STATE]</c> the viewer's own runtime state (what it bound, selected or built) - live, but the
/// viewer's, not the engine's.</item>
/// <item><c>[VIEWER RULE]</c> a value or rule the viewer chose (no game source).</item>
/// <item><c>[LOG]</c> a load-time log line, not specific to the clicked point.</item>
/// </list>
/// </summary>
internal static class Provenance
{
	public const string GameFile = "[GAME FILE]";
	public const string Exe = "[EXE]";
	public const string Gpu = "[GPU]";
	public const string ViewerState = "[VIEWER STATE]";
	public const string ViewerRule = "[VIEWER RULE]";
	public const string LogLine = "[LOG]";

	/// <summary>Prop / placement click sections.</summary>
	public static readonly Dictionary<string, string> PropSources = new(StringComparer.Ordinal)
	{
		["PICK"] = ViewerState + " (ray against the viewer's instance bounds)",
		["SOURCE"] = GameFile + " (island document placement record)",
		["PLACEMENT LEDGER"] = ViewerState + " (the viewer's placement ledger)",
		["PLACEMENT"] = GameFile + " (island document placement record)",
		["DOCUMENT"] = GameFile + " (.cfg / .prp / .rdm read from the archive)",
		["MESH"] = GameFile + " (.rdm decoded)",
		["LOD LEVELS"] = GameFile + " (.rdm level files)",
		["LOD PATHS"] = GameFile + " (.rdm level files)",
		["MATERIAL RECORD"] = GameFile + " (.cfg / .prp MATERIAL)",
		["MODEL_WATER MATERIAL"] = GameFile + " (.cfg MATERIAL)",
		["MATERIAL"] = GameFile + " (.cfg / .prp MATERIAL)",
		["INSTANCES"] = ViewerState,
		["DELIVERY"] = ViewerState + " (reader / decoder / upload results of this run)",
		["ASSET VALUES"] = GameFile + " (assets.xml)",
		["ASSET"] = GameFile + " (assets.xml)",
		["CFG TREE"] = GameFile + " (.cfg text)",
		["MODEL PARTS"] = GameFile + " (.cfg MODELS)",
		["ATTACHMENTS"] = GameFile + " (.cfg)",
		["RENDER"] = ViewerState + " (pass / variant / LOD the viewer chose this frame)",
		["TEXTURES"] = ViewerState + " (GPU textures the viewer bound)",
		["PARTICLE STREAMS"] = GameFile + " (.rdp / .cfg PARTICLES)",
		["PARTS OF THIS PLACEMENT"] = ViewerState,
		["NEARBY"] = ViewerState,
		["GROUND"] = GameFile + " (MaterialIDs2 / GritMap2 under the object)",
		["LOG"] = LogLine,
	};

	/// <summary>Water click sections.</summary>
	public static readonly Dictionary<string, string> WaterSources = new(StringComparer.Ordinal)
	{
		["PICK"] = ViewerState + " (ray against the drawn water surfaces)",
		["PATCH"] = ViewerState + " (engine quadtree rebuilt by the viewer this frame, constants from Anno1800.exe)",
		["AMBIENT WATER"] = GameFile + " (ambient .xml Water block)",
		["FFT"] = GameFile + " (ambient .xml + exe constants)",
		["SPLINE"] = GameFile + " (island document River/Lake spline)",
		["PROPERTIES"] = GameFile + " (island document River/Lake properties)",
		["TECHNIQUE"] = GameFile + " (shipped .fxo)",
		["VARIANT"] = GameFile + " (shipped .fxo)",
		["CLUSTER FLOW"] = ViewerState + " (flow raster built by the viewer)",
		["WATER INFOS"] = GameFile + " (rd3d WaterInfos / WaterFlow)",
		["cbInlandWater"] = Gpu + " (upload buffer read back)",
		["SRV SLOTS"] = ViewerState + " (what the viewer bound)",
		["OCEAN SHADER INPUTS"] = ViewerState + " (what the engine ocean draw bound at its table write)",
		["OCEAN CONSTANTS"] = Gpu + " (uploaded this frame)",
		["SURF / STENCIL"] = ViewerState,
		["SIMULATION"] = ViewerState,
		["EFFECT"] = GameFile + " (.rdp / .cfg)",
		["VOLUME"] = GameFile + " (.rdp)",
		["PLACEMENTS"] = GameFile + " (island document)",
		["MATERIAL"] = GameFile + " (.cfg MATERIAL)",
		["TEXTURES"] = ViewerState + " (GPU textures the viewer bound)",
		["CUT-OUTS"] = GameFile + " (.cfg CUTOUT)",
		["LOG"] = LogLine,
	};

	private static readonly string[] All = [GameFile, Exe, Gpu, ViewerState, ViewerRule, LogLine, "[VIEWER", "[GPU"];

	/// <summary>
	/// Tags every value row of each section with the section's source, unless the row already names one.
	/// Sections not in <paramref name="bySection"/> are tagged <see cref="ViewerRule"/>: an untagged section is the
	/// viewer's until shown otherwise.
	/// </summary>
	public static List<InfoEntry> Tag(IReadOnlyList<InfoEntry> entries, IReadOnlyDictionary<string, string> bySection)
	{
		List<InfoEntry> result = new(entries.Count + 1);
		string section = "";
		string tag = ViewerRule;
		foreach (InfoEntry entry in entries)
		{
			if (entry.Kind == InfoLineKind.Section)
			{
				section = entry.Term;
				tag = bySection.FirstOrDefault(pair => section.StartsWith(pair.Key, StringComparison.Ordinal)).Value ?? ViewerRule;
				result.Add(entry);
				continue;
			}
			if (entry.Kind is InfoLineKind.Title or InfoLineKind.Tree || All.Any(known => entry.Value.Contains(known, StringComparison.Ordinal)))
			{
				result.Add(entry);
				continue;
			}
			result.Add(entry with { Value = $"{entry.Value} {tag}" });
		}
		return result;
	}
}
