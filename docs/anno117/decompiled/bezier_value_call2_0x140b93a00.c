/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name: pushes a light-userdata key (tag 2), table get at index, returns result tag; no call. */
  uint64_t sub_140b93a00(char* arg1, int32_t arg2, int64_t arg3, int32_t arg4[0x4] @ zmm0, int32_t arg5[0x4] @ zmm1)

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
    sub_144be9bb0(arg1, rdi, arg4, arg5);
    void* rax_14 = *(arg1 + 8) - 0x10;

    if (rax_14 != &data_1458f7328)
        return *(rax_14 + 0xc);

    return 0xffffffff;
}
````
