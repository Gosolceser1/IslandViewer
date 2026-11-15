/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG class: Fx 'Factor' setter (0x1440d398e -> "Factor"), not BezierPath (BEZIERPATH.md called it Update). */
  int64_t sub_1422a12b0(int64_t* arg1, uint64_t arg2[0x2] @ zmm1, int32_t arg3[0x4] @ zmm0)

{
    int32_t temp0 = arg1[3];

    if (!temp0)
        (*(*arg1 + 0x20))();

    int32_t zmm1[0x4] = arg1[1];
    int32_t zmm0[0x4] = __vxorps_xmmdq_xmmdq_xmmdq(arg3, arg3);
    __vcomiss_xmmd_xmmd(zmm1[0], zmm0[0]);
    int32_t zmm2[0x4] = zmm1 * arg2[0];
    *(arg1 + 0xc) = zmm2[0];
    arg1[3] = 3;

    if (temp0 <= 0)
        zmm1 = 0x3f800000;
    else
        zmm1 = zmm2 / zmm1[0];

    int32_t zmm8[0x4];
    int32_t zmm0_1 = sub_1422838b0(*(arg1 + 0x14), zmm1, zmm2, zmm0, arg2, zmm8);
    int64_t rax_2 = *arg1;
    arg1[2] = zmm0_1;
❓    /* jump -> *(rax_2 + 0x28) */
}
````
