namespace IslandEditor.Core.Games;

/// <summary>
/// Anno 1800 terrain settings (<c>[0x1462bc670]</c>) as <c>CreateTerrainSettings</c> <c>sub_141da4cb0</c> initialises them and
/// <c>DrawTerrainNode</c> <c>sub_141de4da0</c> uploads them as <c>cTrnRenderParams</c> = (s+0x38, 2 * s+0x3c, s+0x40, s+0x44):
/// normal-map intensity, parallax intensity, self-shadow intensity, self-shadow length. Read from Anno1800.exe; NaN when the
/// exe is not open or an instruction differs.
/// </summary>
public static class EngineTerrainSettings
{
	/// <summary><c>mov dword [rcx+0x38], imm</c> at 0x141da4d04.</summary>
	public static float NormalMapIntensity => EngineConstant.ImmediateFloat(0x141da4d04, "C74138", "TerrainNormalMapIntensity");

	/// <summary><c>mov dword [rcx+0x3c], imm</c> at 0x141da4d0b, doubled by <c>addss xmm0, xmm0</c> at 0x141de4f04 after the load at 0x141de4efa.</summary>
	public static float ParallaxIntensity =>
		EngineConstant.Is(0x141de4efa, "F30F10403C", "TerrainRenderParamsYLoad") && EngineConstant.Is(0x141de4f04, "F30F58C0", "TerrainRenderParamsYDouble")
			? 2f * EngineConstant.ImmediateFloat(0x141da4d0b, "C7413C", "TerrainParallaxIntensity")
			: float.NaN;

	/// <summary><c>mov dword [rcx+0x40], imm</c> at 0x141da4d12.</summary>
	public static float SelfShadowIntensity => EngineConstant.ImmediateFloat(0x141da4d12, "C74140", "TerrainSelfShadowIntensity");

	/// <summary><c>mov dword [rcx+0x44], imm</c> at 0x141da4d19.</summary>
	public static float SelfShadowLength => EngineConstant.ImmediateFloat(0x141da4d19, "C74144", "TerrainSelfShadowLength");
}
