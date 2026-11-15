/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED: grow/reallocate of the 0x3C-byte vector, max_size 0x444444444444444 = UINT64_MAX/60. */
  int256_t* sub_142280c80(int64_t* arg1, int32_t* arg2, int256_t* arg3)

{
    int64_t r8 = *arg1;
    int64_t rdx_4 = (arg1[1] - r8) / 0x3c;

    if (rdx_4 == 0x444444444444444)
    {
        sub_14038eb10();
        /* no return */
    }

    int64_t rdx_8 = (arg1[2] - r8) / 0x3c;
    uint64_t rcx_5 = rdx_8 >> 1;
    int64_t rbx;

    if (rdx_8 <= 0x444444444444444 - rcx_5)
    {
        int64_t rax_11 = rcx_5 + rdx_8;
        rbx = rdx_4 + 1;

        if (rax_11 >= rdx_4 + 1)
            rbx = rax_11;

        if (rbx > 0x444444444444444)
        {
            sub_140396940();
            /* no return */
        }
    }
    else
        rbx = 0x444444444444444;

    int128_t* rax_10 = sub_1403967e0(rbx * 0x3c);
    int256_t zmm0_1 = *arg3;
    int32_t rcx_7 = *(arg3 + 0x38);
    int128_t zmm1 = arg3[1];
    int256_t* result = (arg2 - r8) / 0x3c * 0x3c + rax_10;
    *result = zmm0_1;
    zmm0_1 = __vmovsd_xmmdq_memq(*(arg3 + 0x30));
    result[1] = zmm1;
    *(result + 0x30) = _mm256_cvtsd_f64(zmm0_1);
    *(result + 0x38) = rcx_7;
    int128_t* rcx_8 = rax_10;
    int64_t r8_1 = arg1[1];
    int32_t* rdx_9 = *arg1;
    void* r8_2;

    if (arg2 != r8_1)
    {
        _mm256_zeroupper();
        sub_145243590(rcx_8, rdx_9, arg2 - rdx_9);
        rcx_8 = result + 0x3c;
        r8_2 = arg1[1] - arg2;
        rdx_9 = arg2;
    }
    else
    {
        r8_2 = r8_1 - rdx_9;
        _mm256_zeroupper();
    }

    sub_145243590(rcx_8, rdx_9, r8_2);
    j_sub_14a3d0c20(arg1, rax_10, rdx_4 + 1, rbx);
    return result;
}
````
