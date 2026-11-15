/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name: Luau table get by key (tag 0 nil, 3 number -> 0x144bf4c90, 5 string -> 0x144bf4d70, else hash). */
  void* sub_144bf4de0(void* arg1, int64_t* arg2, int32_t arg3[0x4] @ zmm0, int32_t arg4[0x4] @ zmm1)

{
    int32_t rax = *(arg2 + 0xc);

    if (!rax)
        return &data_1458f7328;

    if (rax == 3)
    {
        int32_t rdx_2 = *arg2;
        int32_t zmm0[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(arg3, arg3);
        zmm0[0] = rdx_2;
        double temp0_2 = *arg2;
        zmm0 - temp0_2;

        if (!FCMP_UO(zmm0, temp0_2) && !(zmm0 != temp0_2))
            /* tailcall */
            return sub_144bf4c90(arg1, rdx_2, arg4);
    }
    else if (rax == 5)
        /* tailcall */
        return sub_144bf4d70(arg1, *arg2);

    void* result_1 = sub_144bf3ce0(arg1, arg2);
    void* result = result_1;

    if (sub_144bf5410(result_1 + 0x10, arg2))
        return result;

    while (true)
    {
        int64_t rax_4 = *(result + 0x1c);

        if (!(rax_4 & 0xfffffff0))
            return &data_1458f7328;

        result += rax_4 >> 4 << 5;

        if (sub_144bf5410(result + 0x10, arg2))
            return result;
    }
}
````
