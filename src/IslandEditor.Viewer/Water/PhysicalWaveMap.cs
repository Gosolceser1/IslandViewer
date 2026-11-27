using IslandEditor.Core.Games;

namespace IslandEditor.Viewer;

/// <summary>
/// One game's surf-simulation window (<c>csPhysicalWaves</c>): the map edge and the world size it
/// covers. The two games ship different windows, and the numbers are captured ones, not choices.
///
/// <para>
/// Anno 1800: <b>2048²</b> over <b>256 m</b>, stepped with <c>Dispatch(256,256,1)</c> at 8×8 threads —
/// both 1800 captures record that dispatch and their origins lie on the 0.125 m texel
/// (anno1800_frame100367 / frame125265, events 9801 / 9655).
/// </para>
/// <para>
/// Anno 117: <b>1440²</b> over <b>180 m</b> — the capture's <c>cSettings1</c> is exactly
/// (0, 0, 1/1440, 1/1440) and the dispatch is 180×180 groups at 8×8 threads (frame 12088's
/// <c>cSettings0.zw</c> = (180, 180)); the origin 1606.875, 1161.125 lies on the same 0.125 m grid.
/// So the texel is 0.125 m in both games and only the window (and therefore the group count) differs.
/// </para>
/// </summary>
public sealed record PhysicalWaveMap(int MapSize, float WorldSize, int ThreadGroups)
{
	/// <summary>World units per texel: 0.125 m in both games (<see cref="PhysicalWaveMap"/>).</summary>
	public float Texel => WorldSize / MapSize;

	/// <summary>Bytes of one R16G16B16A16_FLOAT map.</summary>
	public int MapBytes => MapSize * MapSize * 8;

	/// <summary>
	/// The ocean block's <c>cPhysicalWaves.z</c>: 1 / world size. It is **not** the surf shader's
	/// <c>cSettings1</c>, which is 1 / map edge (2048 on 1800, 1440 on 117 — the captured 117 value).
	/// </summary>
	public float InverseWorldSize => 1f / WorldSize;

	/// <summary>1800: 2048² over 256 m, 256×256 groups (both captures' dispatch).</summary>
	public static PhysicalWaveMap Anno1800 { get; } = new(2048, 256f, 256);

	/// <summary>117: 1440² over 180 m, 180×180 groups (cSettings1 = 1/1440, cSettings0.zw = 180,180).</summary>
	public static PhysicalWaveMap Anno117 { get; } = new(1440, 180f, 180);

	/// <summary>The window of <paramref name="game"/>; 1800 for anything that is not 117.</summary>
	public static PhysicalWaveMap For(GameId game) => game == GameId.Anno117 ? Anno117 : Anno1800;
}
