/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED: BezierPath:CalculateApproximation (0x1440d5642) = XOR R8D,R8D; JMP 0x14227ebb0. Same function as bezier_func_0x1440d6400.c. */
  int64_t sub_1440d6400(void* arg1, char arg2, int32_t arg3[0x4] @ zmm0)

{
    int32_t zmm6[0x4];
    int128_t zmm7;
    int128_t zmm8;
    /* tailcall */
    return sub_14227ebb0(arg1, arg2, nullptr, arg3, zmm6, zmm7, zmm8);
}
````
