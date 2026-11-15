/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED: BezierPath:DeletePoint (0x1440d55db); memmove 0x145243590, end -= 0x3C, bounds, tessellate, tangents. */
  void sub_14227e4c0(void* arg1, int32_t arg2, char arg3)

{
    int64_t rdi = arg2;

    if (arg2 >= 0)
    {
        int64_t r8 = *(arg1 + 0x10);
        int64_t r10_1 = *(arg1 + 8);

        if (rdi < (r8 - r10_1) / 0x3c)
        {
            int128_t* rcx_1 = rdi * 0x3c + r10_1;
            sub_145243590(rcx_1, rcx_1 + 0x3c, r8 - (rcx_1 + 0x3c));
            *(arg1 + 0x10) -= 0x3c;
            int32_t zmm6[0x4];
            int128_t zmm7;
            int128_t zmm8;
            (&bezier_tessellate)(arg1, 0, nullptr, j_sub_14a3c40f0(arg1), zmm6, zmm7, zmm8);
        }
    }

    if (arg3)
    {
        sub_14227e690(arg1, rdi - 1);
        sub_14227e690(arg1, rdi);
    }
}
````
