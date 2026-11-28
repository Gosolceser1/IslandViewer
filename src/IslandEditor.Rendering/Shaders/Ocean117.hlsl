// Anno 117's ocean spectrum, integrated on the GPU.
//
// This is the same arithmetic as the CPU transcription in Rendering/OceanWaves117.cs, which is a
// line-for-line port of the shipped initialiser csInitWaveSpectrum (data/shaders/fx/ocean_simulation.fx
// :65-244), the H(t) product (:250-300) and the gradient pass (water_ocean.fx:766-831). Nothing here
// is the shipped bytecode: 117 ships .fxo only, and its cache names carry no .fx source MD5, so
// FxoFamily.Load resolves no variant for the shipped chain (see OceanWaves117). The algorithm below
// is the viewer's own transcription of those lines, moved to the GPU unchanged.
//
// WHY THE ARITHMETIC IS WRITTEN THIS WAY
//
// The gate for this port is equality with the CPU path at a fixed cWaveTime, so every expression is
// the CPU expression, in the same order, at the same precision:
//
//  - the phase is computed in double (double omega * double waveTime), and so are the four products
//    of H(t), exactly as OceanWaves117 does with Math.Sin/Math.Cos on a double phase. Only the final
//    store is a float, as the CPU's (float) cast is;
//  - the butterflies are float, in the CPU's operand order, and the module is compiled with IEEE
//    strictness (-Gis) so no multiply-add is contracted into an fma and no expression is reassociated.
//    The radix-2 DIT structure (bit-reversal permutation, then nine stages of one butterfly per
//    thread) is the CPU's, so the sum order is the same;
//  - the twiddle factors are uploaded, not recomputed: the CPU builds e^(i 2 pi k / 512) from a
//    double cos/sin and casts to float, and these tables carry those exact bits.
//
// The residual difference is therefore the double sin/cos implementation only, and the A/B
// diagnostic (ISLAND_OCEAN117_COMPARE=1) prints it as a max |delta| per map.
//
// GRID AND LAYOUT. The spectrum is 512^2 (FFT_MAP_SIZE, the shipped compile define). A mode's index
// is x * 512 + y with x the row and y the column (water_ocean.fx:1050-1051), i.e. texel
// (u = y, v = x). Every pass below uses p.x = column, p.y = row, and index = p.y * 512 + p.x.

cbuffer Ocean117Params : register(b0)
{
    float gWaveTime;        // cWaveTime (0.1 x scene seconds, OceanFftConstants.WaveTimeScale)
    float gChoppyScale;     // cChoppyScale = <OffshoreWaveChoppiness> (ocean_simulation.fx:594)
    float gInvDispScale;    // 1 / cDisplacementScale (1/256): the map stores metres / this
    float gSpacing;         // cOceanPatchLength / 512, metres per texel
    uint  gSourceEdge;      // mip reduction: edge of the level read
    uint  gDestEdge;        // mip reduction: edge of the level written
    uint  gDim;             // FFT_MAP_SIZE, 512
    uint  gLevel;           // mip reduction: the level written
};

StructuredBuffer<float2> gH0 : register(t0);       // H(0) per mode, metres, index x*512+y
StructuredBuffer<double> gOmega : register(t1);    // sqrt(g |k|) per mode, rad/s
StructuredBuffer<float2> gNormal : register(t2);   // unit wave vector (kx/|k|, kz/|k|) per mode
StructuredBuffer<float2> gTwiddle : register(t3);  // e^(i 2 pi k / 512), k < 256

Texture2DArray<float2> tComplexA : register(t4);   // 3 slices: height, dx, dz (complex)
Texture2DArray<float2> tComplexB : register(t5);
Texture2D<float> tRealH : register(t6);            // metres / cDisplacementScale
Texture2D<float> tRealDx : register(t7);
Texture2D<float> tRealDz : register(t8);
Texture2D<float4> tGradFloat[10] : register(t9);   // the reduction's float chain, one level each

RWTexture2DArray<float2> uComplexA : register(u0);
RWTexture2DArray<float2> uComplexB : register(u1);
RWTexture2D<float> uRealH : register(u2);
RWTexture2D<float> uRealDx : register(u3);
RWTexture2D<float> uRealDz : register(u4);
RWTexture2D<float4> uDisplacement : register(u5);  // cLargeWaveDisplacementMap
RWTexture2D<float4> uGradientFloat[10] : register(u6);  // the reduction's float chain
RWTexture2D<float4> uGradientHalf[10] : register(u16);  // cLargeWaveGradientMap, 10 mips

// ---------------------------------------------------------------------------------------------
// H(t) and the three planes. ocean_simulation.fx:250-300:
//   h~(k,t) = h0(k) e^(i w t) + conj(h0(-k)) e^(-i w t)
//   height = h~, dx = -i kx/|k| h~, dz = -i kz/|k| h~   (the -i k h of :291-292)
// ---------------------------------------------------------------------------------------------
[numthreads(8, 8, 1)]
void csHt(uint3 tid : SV_DispatchThreadID)
{
    uint2 p = tid.xy;
    if (p.x >= gDim || p.y >= gDim)
    {
        return;
    }
    uint i = p.y * gDim + p.x;
    float2 h0k = gH0[i];
    // The mirror mode, ((512 - x) % 512, (512 - y) % 512) in the CPU's index space.
    uint2 m = uint2((gDim - p.x) % gDim, (gDim - p.y) % gDim);
    float2 h0mk = gH0[m.y * gDim + m.x];
    h0mk.y = -h0mk.y;                       // conj(h0(-k))

    double phase = gOmega[i] * (double)gWaveTime;
    // HLSL has no double-precision sin/cos (the intrinsic is float only), so the phase is rounded to
    // float at the call. That is the one place this chain cannot follow the CPU's double Math.Sin:
    // the products below stay in double, as the CPU's do, and the residual is measured by
    // ISLAND_OCEAN117_COMPARE=1.
    double s = (double)sin((float)phase);
    double c = (double)cos((float)phase);

    float ax = (float)((double)h0k.x * c - (double)h0k.y * s);
    float ay = (float)((double)h0k.x * s + (double)h0k.y * c);
    float bx = (float)((double)h0mk.x * c + (double)h0mk.y * s);
    float by = (float)((double)h0mk.x * -s + (double)h0mk.y * c);
    float2 ht = float2(ax + bx, ay + by);

    float2 n = gNormal[i];
    uComplexA[int3(p, 0)] = ht;
    uComplexA[int3(p, 1)] = float2(ht.y * n.x, -ht.x * n.x);
    uComplexA[int3(p, 2)] = float2(ht.y * n.y, -ht.x * n.y);
}

// ---------------------------------------------------------------------------------------------
// One 512-point inverse radix-2 DIT transform of one line, in groupshared memory. The CPU runs
// OceanWaves117.Fft: the same bit-reversal swaps, then nine stages with one butterfly per thread
// (thread t covers butterfly t of the stage), unnormalised, natural output order.
// ---------------------------------------------------------------------------------------------

groupshared float2 gLine[512];

void TransformLine(uint t)
{
    // Bit reversal over 9 bits: Size = 512 = 2^9 (OceanWaves117.Size).
    uint j = reversebits(t) >> 23;
    if (j > t)
    {
        float2 tmp = gLine[t];
        gLine[t] = gLine[j];
        gLine[j] = tmp;
    }
    GroupMemoryBarrierWithGroupSync();

    [unroll]
    for (uint blockSize = 2; blockSize <= 512; blockSize <<= 1)
    {
        uint halfBlock = blockSize >> 1;
        if (t < 256)
        {
            uint start = (t / halfBlock) * blockSize;
            uint k = t % halfBlock;
            uint a = start + k;
            uint b = a + halfBlock;
            float2 w = gTwiddle[k];
            float2 e = gLine[a];
            float2 o = gLine[b];
            float2 tw = float2(o.x * w.x - o.y * w.y, o.x * w.y + o.y * w.x);
            gLine[a] = float2(e.x + tw.x, e.y + tw.y);
            gLine[b] = float2(e.x - tw.x, e.y - tw.y);
        }
        GroupMemoryBarrierWithGroupSync();
    }
}

// Rows first (the CPU's x pass: the y axis within a row), three planes in one dispatch.
[numthreads(512, 1, 1)]
void csFftRow(uint3 gid : SV_GroupID, uint t : SV_GroupThreadID)
{
    uint plane = gid.x / gDim;
    uint row = gid.x % gDim;
    gLine[t] = tComplexA.Load(int4(t, row, plane, 0));
    GroupMemoryBarrierWithGroupSync();
    TransformLine(t);
    uComplexB[int3(t, row, plane)] = gLine[t];
}

// Then columns (the CPU's y pass).
[numthreads(512, 1, 1)]
void csFftColumn(uint3 gid : SV_GroupID, uint t : SV_GroupThreadID)
{
    uint plane = gid.x / gDim;
    uint row = gid.x % gDim;
    gLine[t] = tComplexB.Load(int4(row, t, plane, 0));
    GroupMemoryBarrierWithGroupSync();
    TransformLine(t);
    uComplexA[int3(row, t, plane)] = gLine[t];
}

// ---------------------------------------------------------------------------------------------
// The three planes out of the transform, scaled, and the displacement map
// (water_ocean.fx:1197-1212 OceanFFTWrapUp). cChoppyScale pinches the horizontal planes only
// (:594); every stored value is metres / cDisplacementScale so the surface's own multiply
// (water_ocean.fx:148) returns metres.
// ---------------------------------------------------------------------------------------------
[numthreads(8, 8, 1)]
void csField(uint3 tid : SV_DispatchThreadID)
{
    uint2 p = tid.xy;
    if (p.x >= gDim || p.y >= gDim)
    {
        return;
    }
    float k = gChoppyScale * gInvDispScale;
    float hv = uComplexA[int3(p, 0)].x * gInvDispScale;
    float dxv = uComplexA[int3(p, 1)].x * k;
    float dzv = uComplexA[int3(p, 2)].x * k;
    uRealH[p] = hv;
    uRealDx[p] = dxv;
    uRealDz[p] = dzv;
    uDisplacement[p] = float4(dxv, hv, dzv, 1.0);
}

// ---------------------------------------------------------------------------------------------
// Level 0 of the gradient: the central differences csOceanGradients takes (water_ocean.fx:766-831),
// then the 2x2 Jacobian fold. Both differences wrap, as the CPU's wrap tables do.
// ---------------------------------------------------------------------------------------------
[numthreads(8, 8, 1)]
void csGradient(uint3 tid : SV_DispatchThreadID)
{
    uint2 p = tid.xy;
    if (p.x >= gDim || p.y >= gDim)
    {
        return;
    }
    uint xp = (p.x + 1) % gDim;              // column + 1
    uint xm = (p.x + gDim - 1) % gDim;
    uint yp = (p.y + 1) % gDim;              // row + 1
    uint ym = (p.y + gDim - 1) % gDim;
    float two = 2.0 * gSpacing;

    float gx = -(tRealH.Load(int3(p.x, yp, 0)) - tRealH.Load(int3(p.x, ym, 0))) / two;
    float gz = -(tRealH.Load(int3(xp, p.y, 0)) - tRealH.Load(int3(xm, p.y, 0))) / two;
    float jxx = 1.0 + gChoppyScale * (tRealDx.Load(int3(p.x, yp, 0)) - tRealDx.Load(int3(p.x, ym, 0))) / two;
    float jzz = 1.0 + gChoppyScale * (tRealDz.Load(int3(xp, p.y, 0)) - tRealDz.Load(int3(xm, p.y, 0))) / two;
    float jxz = gChoppyScale * (tRealDx.Load(int3(xp, p.y, 0)) - tRealDx.Load(int3(xm, p.y, 0))) / two;
    float jzx = gChoppyScale * (tRealDz.Load(int3(p.x, yp, 0)) - tRealDz.Load(int3(p.x, ym, 0))) / two;

    float trace = jxx + jzz;
    float diff = jxx - jzz;
    float eigenvalue = 0.5 * (trace - sqrt(diff * diff + 4.0 * jxz * jzx));
    float4 value = float4(gx, gz, 0.0, max(0.0, 1.0 - eigenvalue));
    uGradientFloat[0][p] = value;
    uGradientHalf[0][p] = value;
}

// ---------------------------------------------------------------------------------------------
// Mip reduction: a 2x2 box average of the level below (generate_mips.fx, the reduction
// csOceanGradients' mip chain uses), clamped at the edge exactly as the CPU's min(source - 1, ..).
// The float chain feeds the next level so the reduction keeps full precision; the half map is the
// product the surface samples.
// ---------------------------------------------------------------------------------------------
[numthreads(8, 8, 1)]
void csMip(uint3 tid : SV_DispatchThreadID)
{
    uint2 p = tid.xy;
    if (p.x >= gDestEdge || p.y >= gDestEdge)
    {
        return;
    }
    uint src = gSourceEdge;
    float4 sum = float4(0.0, 0.0, 0.0, 0.0);
    [unroll]
    for (uint dy = 0; dy < 2; dy++)
    {
        [unroll]
        for (uint dx = 0; dx < 2; dx++)
        {
            uint sx = min(src - 1, p.x * 2 + dx);
            uint sy = min(src - 1, p.y * 2 + dy);
            sum += tGradFloat[gLevel - 1].Load(int3(sx, sy, 0));
        }
    }
    float4 value = sum / 4.0;
    uGradientFloat[gLevel][p] = value;
    uGradientHalf[gLevel][p] = value;
}
