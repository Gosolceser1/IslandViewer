/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED: duplicate of bezier_calculate_approximation_0x1440d6400.c (same function). */
  int64_t bezier_calculate_approximation(void* arg1, char arg2, int32_t arg3[0x4] @ zmm0)

{
    int32_t zmm6[0x4];
    int128_t zmm7;
    int128_t zmm8;
    /* tailcall */
    return (&bezier_tessellate)(arg1, arg2, nullptr, arg3, zmm6, zmm7, zmm8);
}
````
