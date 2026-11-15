// The ocean surface's vertex stage: vsWaterFFT, water_ocean.fx:83-226.
//
// This file is spliced into Water.hlsl at its "// @@WATER_PATCH_VS@@" marker by WaterPass.Compile, so
// the shipped vertex stage and the shipped pixel stage (psWaterFFT -> WaterPS) compile as ONE
// translation unit and share the declarations and helpers there: the Camera block b0, the water frame
// b1 (cbOceanFFT among it), cWaterInfoMap t40, the two small-wave volumes t41/t42, the FFT
// displacement and gradient maps t48..t50, cPerlinNoiseTex t51, the coarse height map t53, the surf
// maps t54..t56, and GetFFTWaveDisplacement / WaterInfo / PhysicalWaves / SampleTerrainHeight.
// Declaring any of those a second time here would be a second layout that could silently drift from
// the pixel stage's; the only thing this file declares is b2, which only the vertex stage reads.
//
// WHAT MOVED HERE. Until this change the sea had no vertex geometry to move: WaterPS reconstructed
// the shaded point per pixel from the scene depth and the eye ray and applied the FFT and surf
// displacements to that point (the old Water.hlsl:526-543, reported as RenderOmission
// RO-WATER-PATCH water.patch.displacement). Tessellation therefore changed the triangle count and
// the shading never saw it. The displacement is now applied here, per vertex, exactly where the
// engine applies it (:160, :175, :179), and WaterPS reads the interpolated PosWS (:190) - so the
// crest is geometry: a silhouette against the sky, a parallax across the surface and a reflected
// image that is the crest's own.
//
// WHAT DOES NOT MOVE. The wave NORMAL stays in the pixel stage (psWaterFFT :248-308): the shipped
// vertex stage computes no normal, and the gradient maps it samples are per-pixel filtered (auto-mip
// and the explicit detail gradients), which is what keeps the crest highlight on the crest and not
// on a vertex.
//
// cUVBase and the wave coordinate. The engine's :129 uses posLocal.xz, i.e. patch-local metres, and
// carries the patch's origin only into the perlin sample (:139-140, cUVBase). This port keeps
// cUVBase = 0 and uses the WORLD xz (WaterPass prints water.perlin.base, which establishes that the
// per-patch cUVBase telescopes into the world-anchored coordinate), because the displacement must be
// a single world field: two patches sharing an edge then displace that edge identically and the join
// cannot crack. World anchoring also makes cLocalEye unnecessary - the eye distance (:132-133) is
// the same world distance, the patch transform being a scale and a translation.
//
// Shipped sources, line by line:
//   :85-86   posLocal = MUL(float4(PositionOS.x, 0, PositionOS.y, 1), cMtxOceanLocal);
//            positionWS = MUL(posLocal, cMtxOceanWorld).xyz        -> posWS2
//   :129     uvCoords = posLocal.xz * cUVScale + cUVOffset          -> WaveCoords(world xz)
//   :96-105  the five-sample water-depth average (avgDist 25)
//   :107-113 wavesBlockedByBuildings = 1 - cPropBlurredVisibilityTex.a   (NOT REPRODUCED, see below)
//   :132-136 blendFactor from the eye distance, AbsPow 4
//   :139-145 the perlin height of the far field, * cDisplacementScale
//   :148     displacement = GetFFTWaveDisplacement(uvCoords, waterDepth, 0)
//   :151     displacement = lerp(float3(0, perlin, 0), displacement, blendFactor)
//   :154     terrainHeight = SampleTerrainHeightMap(positionWS + displacement)
//   :157     shallowFac = lerp(1.0, saturate(0.25 + (positionWS.y - terrainHeight) * 0.5), WaterInfos.b)
//   :160     posLocal.xyz += displacement.xyz * shallowFac * shallowFac
//   :164-183 physWaveHeight = AbsPow(ComputePhysicalWaves(...).x, 0.8) * 0.35; posLocal.y += it;
//            posLocal.xz += physWavesChoppiness * 0.5
//   :190-191 PosWS = MUL(posLocal, cMtxOceanWorld).xyz; Position = MUL(float4(PosWS, 1), cMtxViewProj)
//
// Not reproduced, printed as a RenderOmission by WaterPass.ReportPatchOmissions:
//   :107-113 cPropBlurredVisibilityTex (the blurred prop-visibility map) and its cTerrainSize: the
//            viewer has no such texture, and its only use is to damp the waves where buildings stand.
//            The neutral 1.0 (nothing blocks the waves) is used and the omission says so.
//   :115-126 cUnderwaterHeightMap: the engine re-writes WaterInfos.r from the underwater height so
//            hills under the sea show through. That map has no producer in the installation state the
//            viewer reads (the same omission the pixel stage has always carried).

// b2, 16 root-constant dwords: this patch's cMtxOceanLocal * cMtxOceanWorld (:85-86), rewritten per
// patch by WaterPass.DrawPatches from OceanPatch.LocalToWorld. Row-vector convention, like every
// other matrix in this viewer.
cbuffer OceanPatchMatrix : register(b2)
{
	row_major float4x4 oceanPatchLocalToWorld;
};

struct WaterPatchInput
{
	float3 position : POSITION;   // the shared 129x129 grid: patch-local metres, y = 0
};

WaterSurface WaterPatchVS(WaterPatchInput input)
{
	// :85-86. The two matrices are pre-multiplied on the CPU; the product is the same transform.
	float3 posWS2 = mul(float4(input.position, 1.0f), oceanPatchLocalToWorld).xyz;

	// :129. World-anchored (see the header): continuous across every patch join.
	float2 uvCoords = WaveCoords(posWS2.xz);

	// :91 + :96-105. The small/large wave-set blend of the FFT, averaged over 25 world units so the
	// transition between the two wave sets is not a seam.
	float4 info = WaterInfo(posWS2.xz);
	float waterDepth = 0.2f * (
		info.r
		+ WaterInfo(posWS2.xz + float2(0.0f, 25.0f)).r
		+ WaterInfo(posWS2.xz - float2(0.0f, 25.0f)).r
		+ WaterInfo(posWS2.xz + float2(25.0f, 0.0f)).r
		+ WaterInfo(posWS2.xz - float2(25.0f, 0.0f)).r);

	// :107-113. NOT REPRODUCED (RO-WATER-PATCH water.patch.visibilityblock): the neutral 1.0 means no
	// building damps the waves, which is what an unbound visibility map means.
	float wavesBlockedByBuildings = 1.0f;
	waterDepth *= wavesBlockedByBuildings;

	// :132-136. PATCH_BLEND_BEGIN/END are the shipped compile-time band, carried in waterBlend.xy from
	// cbOceanFFT's PatchBlendBegin/End (WaterPass.WriteConstants).
	float dist2D = length(posWS2.xz - cameraPosition.xz);
	float blendFactor = saturate((waterBlend.y - dist2D) / max(waterBlend.y - waterBlend.x, 1e-3f));
	blendFactor = AbsPow(blendFactor, 4.0f);

	// :139-145. The far-field perlin height, cUVBase = 0.
	float2 perlinCoords = uvCoords * waterPerlinA.w;
	float perlin = 0.0f;
	if (waterPerlinO.w > 0.5f)
	{
		perlin = perlinNoiseTex.SampleLevel(waterWrap, perlinCoords * waterPerlinO.x + waterBlend.zw, 0).w * waterPerlinA.x
			+ perlinNoiseTex.SampleLevel(waterWrap, perlinCoords * waterPerlinO.y + waterBlend.zw, 0).w * waterPerlinA.y
			+ perlinNoiseTex.SampleLevel(waterWrap, perlinCoords * waterPerlinO.z + waterBlend.zw, 0).w * waterPerlinA.z;
	}
	perlin *= waterWave.w * wavesBlockedByBuildings;   // :145, cDisplacementScale

	// :148. The two shipped small-wave volumes (t41/t42) plus the FFT's large-wave displacement map
	// (t48), blended by the wave-depth channel and scaled by cDisplacementScale. The shipped call
	// passes mipLevel 0 (:148) and this port's GetFFTWaveDisplacement samples level 0 unconditionally.
	float3 displacement = GetFFTWaveDisplacement(uvCoords, waterDepth);

	// :151. Fade to the distant perlin field inside PATCH_BLEND_BEGIN..END.
	displacement = lerp(float3(0.0f, perlin, 0.0f), displacement, blendFactor);

	// :153-157. The shallow-beach damping: no ocean waves on a beach the surf step owns. The height
	// sample uses the DISPLACED position, as the shipped line does.
	float terrainHeight = SampleTerrainHeight(posWS2 + displacement);
	float shallowFac = lerp(1.0f, saturate(0.25f + (posWS2.y - terrainHeight) * 0.5f), info.b);

	// :160.
	float3 posWS = posWS2 + displacement * shallowFac * shallowFac;

	// :164-183. The surf step's displacement. cPhysicalWavesMap0 is the read state (PhysicalWaves
	// picks the ping-pong side), the choppiness is the normals map's .zw (the same channel the pixel
	// stage used for this term before the move; the shipped line reads cPhysicalWavesMap1.zw and
	// water_physical_waves.fx writes that channel into both).
	if (waterPhysFlags.x > 0.5f)
	{
		float2 physUV = PhysicalCoords(posWS2.xz);
		float physWaveHeight = AbsPow(PhysicalWaves(physUV).x, 0.8f) * 0.35f;   // :169-170
		float2 choppiness = PhysicalNormals(physUV).zw;                        // :177
		posWS.y += physWaveHeight;                                             // :175
		posWS.xz += choppiness * 0.5f;                                         // :179
	}

	WaterSurface output;
	output.posWS = posWS;                                                // :190
	output.posWS2 = posWS2;                                              // :88
	output.position = mul(float4(posWS, 1.0f), viewProjection);           // :191
	return output;
}
