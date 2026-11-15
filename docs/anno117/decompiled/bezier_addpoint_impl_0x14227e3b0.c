/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED: appends a 0x3C-byte point, then bounds (0x14227e570) + tessellate (0x14227ebb0); returns index. */
  uint64_t sub_14227e3b0(void* arg1, double* arg2, double* arg3, double* arg4, double* arg5, int32_t arg6, double* arg7, char arg8)

{
    int32_t rax = arg2[1];
    int256_t zmm0;
    zmm0 = __vmovsd_xmmdq_memq(*arg2);
    int32_t var_40 = rax;
    int256_t* rdx = *(arg1 + 0x10);
    int32_t var_34 = arg3[1];
    int32_t rax_2 = arg4[1];
    double var_48 = _mm256_cvtsd_f64(zmm0);
    zmm0 = __vmovsd_xmmdq_memq(*arg3);
    double var_3c = _mm256_cvtsd_f64(zmm0);
    zmm0 = __vmovsd_xmmdq_memq(*arg4);
    double var_30 = _mm256_cvtsd_f64(zmm0);
    zmm0 = __vmovsd_xmmdq_memq(*arg5);
    int32_t var_1c = arg6;
    double var_24 = _mm256_cvtsd_f64(zmm0);
    double zmm2 = __vmovsd_xmmdq_memq(*arg7);
    int32_t rcx = arg7[1];
    double var_18 = _mm256_cvtsd_f64(zmm2);
    int32_t var_10 = rcx;

    if (rdx == *(arg1 + 0x18))
        sub_142280c80(arg1 + 8, rdx, &var_48);
    else
    {
        *rdx = var_48;
        rdx[1] = rax_2;
        *(rdx + 0x30) = _mm256_cvtsd_f64(zmm2);
        *(rdx + 0x38) = rcx;
        *(arg1 + 0x10) += 0x3c;
    }

    _mm256_zeroupper();
    int32_t zmm0_1[0x4] = j_sub_14a3c40f0(arg1);
    int32_t zmm6[0x4];
    int128_t zmm7;
    int128_t zmm8;

    if (arg8)
        sub_14227ebb0(arg1, 0, nullptr, zmm0_1, zmm6, zmm7, zmm8);
    return (*(arg1 + 0x10) - *(arg1 + 8)) / 0x3c - 1;
}
````
