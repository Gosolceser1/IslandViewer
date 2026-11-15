/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED: BezierCurve property parser; offsets, defaults (1/6, 0.1, 0.001, 0xffff00ff) and FNV-1a name hashes 8/8. */
  int64_t sub_142ca4ab0(void* arg1, void* arg2)

{
    char const* const var_50 = "TangentScale";
    double zmm1 = __vmovsd_xmmdq_memq(5.9287877500949585e-323);
    int128_t var_78 = 0x126529b8;
    double var_68 = _mm256_cvtsd_f64(zmm1);
    sub_1403fd360(arg1, &var_78, arg2 + 0x20, 0x3e2aaaab);
    char const* const var_50_1 = "SegmentMinimum";
    double zmm1_2 = __vmovsd_xmmdq_memq(6.9169190417774516e-323);
    var_78 = 0x176a370a;
    double var_68_1 = _mm256_cvtsd_f64(zmm1_2);
    sub_1403fd360(arg1, &var_78, arg2 + 0x24, 0x3dcccccd);
    char const* const var_50_2 = "SegmentThreshold";
    double zmm1_4 = __vmovsd_xmmdq_memq(7.9050503334599447e-323);
    var_78 = 0x9a4cd221;
    double var_68_2 = _mm256_cvtsd_f64(zmm1_4);
    int32_t zmm3_5[0x4];
    int32_t zmm6[0x4];
    zmm3_5 = sub_1403fd360(arg1, &var_78, arg2 + 0x28, 0x3a83126f);
    int32_t temp0_6 = __vxorps_xmmdq_xmmdq_xmmdq(zmm6, zmm6);
    int32_t var_34;
    int32_t var_54 = var_34;
    char const* const var_50_3 = "Minimum";
    double zmm1_6 = __vmovsd_xmmdq_memq(3.4584595208887258e-323);
    int128_t var_38 = 0x1a238a97;
    var_78 = temp0_6;
    *(&var_78 + 4) = temp0_6;
    *(&var_78 + 8) = temp0_6;
    double var_28 = _mm256_cvtsd_f64(zmm1_6);
    int32_t zmm3_6[0x4];
    int32_t zmm6_2;
    zmm3_6 = sub_1403fd8e0(arg1, &var_38, arg2 + 0x50, &var_78, zmm3_5);
    int32_t var_54_1 = var_34;
    char const* const var_50_4 = "Maximum";
    double zmm1_8 = __vmovsd_xmmdq_memq(3.4584595208887258e-323);
    var_38 = 0xe2955e21;
    var_78 = zmm6_2;
    *(&var_78 + 4) = zmm6_2;
    *(&var_78 + 8) = zmm6_2;
    double var_28_1 = _mm256_cvtsd_f64(zmm1_8);
    sub_1403fd8e0(arg1, &var_38, arg2 + 0x5c, &var_78, zmm3_6);
    char const* const var_50_5 = "Closed";
    double var_28_2 = _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(2.9643938750474793e-323));
    var_38 = 0x3201cae5;
    sub_1403fd0d0(arg1, &var_38, arg2 + 0x2c, 0);
    char const* const var_50_6 = "BezierCurve";
    double zmm1_12 = __vmovsd_xmmdq_memq(5.434722104253712e-323);
    var_38 = 0xbe3851b9;
    double var_28_3 = _mm256_cvtsd_f64(zmm1_12);
    j_sub_14a3d0370(arg1, &var_38, arg2 + 8);
    char const* const var_50_7 = "PathColor";
    double zmm1_14 = __vmovsd_xmmdq_memq(4.4465908125712189e-323);
    var_38 = 0xaa5c7b59;
    double var_28_4 = _mm256_cvtsd_f64(zmm1_14);
    return sub_1403fcbb0(arg1, &var_38, arg2 + 0x30, 0xffff00ff);
}
````
