/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name: pushes a light-userdata key below the value, then table set at index; no call. */
  int64_t sub_140b940a0(char* arg1, int32_t arg2, int64_t arg3, int32_t arg4[0x4] @ zmm1, int512_t arg5 @ zmm2)

{
    int32_t rdi = arg2;

    if (arg2 + 0x270f <= 0x270f)
        rdi = rdi + 1 + ((*(arg1 + 8) - *(arg1 + 0x10)) >> 4);

    int64_t rcx = *(arg1 + 8);

    if (((rcx - *(arg1 + 0x10)) >> 4) + 1 > 0x1f40)
    {
        sub_144beae20(arg1, "stack overflow (%s)", "not enough stack slots");
        /* no return */
    }

    if (*(arg1 + 0x28) - rcx <= 0x10)
        arg4 = j_sub_154f51e40(arg1, 1);

    void* rcx_2 = *(arg1 + 0x20);
    int64_t rax_11 = *(arg1 + 8) + 0x10;

    if (*(rcx_2 + 0x10) < rax_11)
        *(rcx_2 + 0x10) = rax_11;

    int64_t* rax_12 = *(arg1 + 8);
    *rax_12 = arg3;
    rax_12[1] = 0;
    *(rax_12 + 0xc) = 2;
    *(arg1 + 8) += 0x10;
    char rax_13 = arg1[1];

    if (rax_13 & 4)
    {
        void* rcx_3 = *(arg1 + 0x18);
        arg1[1] = rax_13 & 0xfb;
        *(arg1 + 0x68) = *(rcx_3 + 0x30);
        *(rcx_3 + 0x30) = arg1;
    }

    int128_t* rax_16 = *(arg1 + 8);
    int32_t (* r8)[0x4] = &rax_16[-2];

    if (rax_16 > r8)
    {
        int128_t* rcx_4 = &rax_16[-1];

        do
        {
            *rax_16 = *rcx_4;
            rax_16 -= 0x10;
            rcx_4 = &rcx_4[-1];
        } while (rax_16 > r8);
    }

    int32_t zmm0_2[0x4] = **(arg1 + 8);
    *r8 = zmm0_2;
    /* tailcall */
    return sub_144bea080(arg1, rdi, arg5, zmm0_2, arg4);
}
````
