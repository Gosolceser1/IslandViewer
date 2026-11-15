/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG class: FxLoop:SetLoopCount (0x1440d4766); the "(knN" strncpy is a store of 1e9f (0x4e6e6b28) to +8. */
  void* sub_144e44140(void* arg1, int32_t arg2, int32_t arg3[0x4] @ zmm0)

{
    *(arg1 + 0x28) = arg2;

    if (arg2 <= 0xffffffff)
    {
        __builtin_strncpy(arg1 + 8, "(knN", 4);
        return arg1;
    }

    void* rax_1 = *(arg1 + 0x20);
    int32_t zmm0[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(arg3, arg3);

    if (rax_1)
    {
        zmm0[0] = arg2;
        zmm0 = zmm0 * *(rax_1 + 8);
    }

    *(arg1 + 8) = zmm0[0];
    return arg1;
}
````
