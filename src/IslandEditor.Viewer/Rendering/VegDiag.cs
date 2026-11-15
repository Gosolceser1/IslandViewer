namespace IslandEditor.Viewer;

/// <summary>
/// The <c>--debug-veg &lt;mode&gt;</c> diagnostic: it isolates one stage of the prop/vegetation
/// shading chain so a wrong input can be told apart from a wrong formula. Every mode is a *viewer
/// diagnostic*, not game data: it changes what the shader outputs only when the flag is given, and
/// every mode prints what it does.
///
/// <para>
/// The modes are implemented in the viewer's own prop shader
/// (<c>Shaders/Prop.hlsl</c>, the <c>propAO.w</c> slot, which no shipped term reads) because a mode
/// has to branch *inside* the pixel shader. A Plant mesh that would otherwise draw with the shipped
/// <c>prop_plant</c> effect (<c>.fxo</c>) is therefore routed onto that shader for the run, and the
/// log says so: the shipped effect is a compiled blob with no diagnostic branch.
/// </para>
///
/// <para>
/// The chain it walks, in the order the shipped effects apply it
/// (<c>prop_plant.fx:563,578,483-490,486,611</c>):
/// texture → <c>GammaToLinear</c> → × material <c>cDiffuseColor</c> × placement colour →
/// × island terrain tint (with <c>cTerrainTintIntensity</c>) → sun-lit spot →
/// ambient (<c>EnvIrradiance × cLgtAmbient</c>) + sun (<c>PI × cLgtDiffuse × N·L × shadow</c>) →
/// glow (<c>cEmissiveColor</c>) → scattering.
/// </para>
/// </summary>
internal static class VegDiag
{
	/// <summary>What the prop shader's <c>propAO.w</c> carries this run. 0 = full shading, the shipped path.</summary>
	internal static readonly string[] ModeNames =
	[
		"full", "unlit", "diffuse", "material", "no-emissive", "no-tint", "direct", "ambient",
	];

	/// <summary>The mode index written to the shader; 0 when the flag was not given.</summary>
	internal static float ShaderMode { get; private set; }

	/// <summary>The mode as typed, for the log; null when the flag was not given.</summary>
	internal static string? Requested { get; private set; }

	internal static bool Active => Requested != null;

	/// <summary>True when the mode needs a branch inside the pixel shader, i.e. the shipped effect cannot express it.</summary>
	internal static bool NeedsShaderBranch => ShaderMode != 0f;

	/// <summary>Parses <c>--debug-veg</c>. An unknown name is refused, not ignored.</summary>
	internal static void Set(string? mode)
	{
		if (mode == null)
		{
			ShaderMode = 0f;
			Requested = null;
			return;
		}
		string name = mode.Trim().ToLowerInvariant();
		int index = Array.IndexOf(ModeNames, name);
		if (index < 0)
		{
			throw new ArgumentException($"--debug-veg needs one of {string.Join(", ", ModeNames)}, got '{mode}'");
		}
		Requested = name;
		ShaderMode = index;
		Print();
	}

	private static void Print()
	{
		string what = Requested switch
		{
			"unlit" => "albedo only: the final linear albedo (texture GammaToLinear x cDiffuseColor x placement colour x terrain tint x spot) with no ambient, sun, specular, glow or scattering term",
			"diffuse" => "the diffuse texture only: GammaToLinear(cPropDiffuseTex), with cDiffuseColor, the placement colour, the terrain tint and the spot forced to 1",
			"material" => "the texture x material/placement colour: cDiffuseColor and the instance colour applied, the terrain tint and the spot forced to 1",
			"no-emissive" => "the glow term removed (cEmissiveColor / normal.b), everything else as shipped",
			"no-tint" => "the island terrain tint removed (cTerrainTintIntensity 0), everything else as shipped",
			"direct" => "the sun term only: PI x cLgtDiffuse x N.L x shadow x sunAO, with the ambient/irradiance term removed",
			"ambient" => "the ambient term only: EnvIrradiance x cLgtAmbient x aoAmbient, with the sun term removed",
			_ => "full shading, the normal path (the flag then changes nothing)",
		};
		Console.WriteLine($"debug    --debug-veg {Requested}: {what}");
		if (NeedsShaderBranch)
		{
			Console.WriteLine("debug    --debug-veg: the shipped prop_plant .fxo has no diagnostic branch, so Plant meshes draw with the viewer's prop shader (Shaders/Prop.hlsl) for this run; the shading terms it applies are the ones listed in docs/audit/DELIVERY-VEGETATION-2026-11-12.md");
		}
	}
}
