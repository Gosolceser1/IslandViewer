/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG class: FxLoop:SetFxToLoop (0x1440d470f) (BEZIERPATH.md called it SetEasingType). */
  void* sub_144e44180(void* arg1, int64_t* arg2, int32_t arg3[0x4] @ zmm0)

{
    if (*(arg1 + 0x20))
    {
        void* rax_2 = (*(*arg2 + 0x18))(arg2);
        int32_t rcx_1 = *(arg1 + 0x28);
        *(arg1 + 0x20) = rax_2;

        if (rcx_1 <= 0xffffffff)
        {
            __builtin_strncpy(arg1 + 8, "(knN", 4);
            return arg1;
        }

        if (rax_2)
        {
            int32_t zmm0[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(arg3, arg3);
            zmm0[0] = rcx_1;
            *(arg1 + 8) = (zmm0 * *(rax_2 + 8))[0];
            return arg1;
        }

        *(arg1 + 8) = 0;
    }

    return arg1;
}
````
