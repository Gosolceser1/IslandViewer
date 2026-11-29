namespace IslandEditor.Rendering.Passes;

/// <summary>
/// Dword offsets of the prop pass's 56-dword root-constant block (the <c>PropConstants</c> cbuffer at
/// <c>b0</c> in the prop shader source). One place for the layout, so the per-frame fill
/// (<c>BuildPropConstants</c>) and the per-draw fill cannot drift apart. A viewer layout, not game data.
/// </summary>
internal static class PropConstantLayout
{
	public const int Count = 56;

	public const int ViewProjection = 0;      // row-major float4x4
	public const int World = 16;              // per draw: the instance world matrix
	public const int DiffuseColour = 32;      // per draw: cDiffuseColor x instance colour (rgb)
	public const int AlphaRef = 35;           // per draw
	public const int LightDirection = 36;     // cLgtDirection (xyz), w unused
	public const int AmbientShare = 40;       // xyz
	public const int TerrainSkirtHeight = 43; // ambientShare.w, per draw: cNormalSkirtHeight (0 = off)
	public const int DiffuseShare = 44;       // xyz
	public const int EmissiveZ = 47;          // diffuseShare.w, per draw: linear cEmissiveColor.z
	public const int ToneMapX = 48;           // per frame: exposure; per draw: normal-map gloss encoding (0 = no cModelNormalTex)
	public const int TextureFlags = 49;       // toneMap.y: EncodeTextureFlags
	public const int TerrainRepetition = 50;  // toneMap.z: cTerrainTexRepetition (0 = ENABLE_TERRAIN_MATERIAL off)
	public const int TerrainFlags = 51;       // toneMap.w: bit0 tint, bit1 grit, bit2 adapt-to-terrain-normal
	public const int AdaptTerrainHeight = 52; // post.x: the terrain-adapt mode (see TerrainAdapt*), 0 = none
	public const int InstanceY = 53;          // post.y: the instance's world y
	public const int EmissiveX = 54;          // post.z
	public const int EmissiveY = 55;          // post.w

	/// <summary>No terrain adaptation: the vertex keeps its world Y.</summary>
	public const float TerrainAdaptNone = 0f;

	/// <summary><c>ADJUST_TO_TERRAIN_HEIGHT</c>: <c>y += h - objectY</c> (functions_terrain.fxh:295-303).</summary>
	public const float TerrainAdaptRelative = 1f;

	/// <summary>
	/// <c>ABSOLUTE_TERRAIN_ADAPTION</c>: <c>y = h + 0.01</c> (model_base.fxh:487-488). The value is the
	/// mode word Prop.hlsl and the shadow shader branch on; 2 and 3 are already the decal align modes and
	/// 4 the decal-grid mode, so the absolute arm is the next free value.
	/// </summary>
	public const float TerrainAdaptAbsolute = 5f;

	/// <summary>
	/// toneMap.y bit mask, read by <c>PropPS</c>: bit0 diffuse bound, bit1 metallic bound, bit2
	/// <c>GLOW_ENABLED</c> (which darkens the base colour even with a zero
	/// <c>cEmissiveColor</c>: <c>model_common.fxh:516</c>, <c>functions_lighting_base.fxh:178</c>).
	/// </summary>
	public static float EncodeTextureFlags(bool diffuse, bool metallic, bool glowEnabled) =>
		(diffuse ? 1f : 0f) + (metallic ? 2f : 0f) + (glowEnabled ? 4f : 0f);

	/// <summary>
	/// Added to <see cref="TextureFlags"/> for a dissolving instance: from bit 3, 1 + alpha in 1/255ths;
	/// bit 12 set when fading in (<c>cPropFadeType</c>). The viewer's root block has no free dword.
	/// </summary>
	public static float EncodeFade(float alpha, bool fadeIn) =>
		(8f * (1f + MathF.Round(Math.Clamp(alpha, 0f, 1f) * 255f))) + (fadeIn ? 4096f : 0f);
}
