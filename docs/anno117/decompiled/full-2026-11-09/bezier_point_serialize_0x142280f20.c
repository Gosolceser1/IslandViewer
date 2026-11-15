/* Anno 117 0x142280f20 bezier_point_serialize — CONFIRMED: per-point fields p +0x00, i +0x0C, o +0x18, d +0x24, w +0x2C (default 0), u0 +0x30 | Binary Ninja HLIL via MCP (all pages) (114 insns); see the doc that cites this file. */
---
tool: "bn_function_decompile"
function: "0x142280f20"
arch: "x86_64"
name: "sub_142280f20"
platform: "windows-x86_64"
language: "Pseudo C"
offset: 0
limit: 1000
count: 64
total: 64
nextOffset: null
truncated: false
needsUpdate: false
---

````bn-pseudoc
  int64_t sub_142280f20(void* arg1, int32_t* arg2, int32_t arg3[0x4] @ zmm6) __location("zmm0")

{
    char* const var_50 = &data_1454a2ddc;
    int32_t temp0 = __vxorps_xmmdq_xmmdq_xmmdq(arg3, arg3);
    double temp0_1 = __vmovsd_xmmdq_memq(4.9406564584124654e-324);
    float var_38[0x4] = 0xf50c43ef;
    int32_t var_68 = temp0;
    int32_t var_64 = temp0;
    int32_t var_60 = temp0;
    double var_28 = _mm256_cvtsd_f64(temp0_1);
    int32_t entry_zmm3[0x4];
    int32_t zmm3[0x4];
    int32_t zmm6_1;
    zmm3 = sub_1403fd8e0(arg1, &var_38, arg2, &var_68, entry_zmm3);
    float var_54 = var_38[1];
    void* const var_50_1 = &data_1454a2dd4;
    double temp0_3 = __vmovsd_xmmdq_memq(4.9406564584124654e-324);
    var_38 = 0xec0c35c4;
    var_68 = zmm6_1;
    int32_t var_64_1 = zmm6_1;
    int32_t var_60_1 = zmm6_1;
    double var_28_1 = _mm256_cvtsd_f64(temp0_3);
    int32_t zmm3_1[0x4];
    int32_t zmm6_2;
    zmm3_1 = sub_1403fd8e0(arg1, &var_38, &arg2[3], &var_68, zmm3);
    float var_54_1 = var_38[1];
    void* const var_50_2 = &data_1455c24d4;
    double temp0_5 = __vmovsd_xmmdq_memq(4.9406564584124654e-324);
    var_38 = 0xea0c329e;
    var_68 = zmm6_2;
    int32_t var_64_2 = zmm6_2;
    int32_t var_60_2 = zmm6_2;
    double var_28_2 = _mm256_cvtsd_f64(temp0_5);
    int32_t zmm3_2[0x4];
    float zmm6_3[0x4];
    zmm3_2 = sub_1403fd8e0(arg1, &var_38, &arg2[6], &var_68, zmm3_1);
    float var_54_2 = var_38[1];
    void* const var_50_3 = &data_14549c834;
    var_38 = 0xe10c2473;
    float temp0_7[0x4] = __vunpcklps_xmmdq_xmmdq_xmmdq(zmm6_3, zmm6_3);
    double var_28_3 = _mm256_cvtsd_f64(__vmovsd_xmmdq_memq(4.9406564584124654e-324));
    int32_t zmm3_3[0x4] = sub_1403fd630(arg1, &var_38, &arg2[9], temp0_7[0], zmm3_2);
    void* const var_50_4 = &data_14549c8e4;
    double temp0_10 = __vmovsd_xmmdq_memq(4.9406564584124654e-324);
    var_38 = 0xf20c3f36;
    double var_28_4 = _mm256_cvtsd_f64(temp0_10);
    int32_t zmm3_5[0x4];
    int32_t zmm6_4;
    zmm3_5 = sub_1403fd360(arg1, &var_38, &arg2[0xb], __vxorps_xmmdq_xmmdq_xmmdq(zmm3_3, zmm3_3));
    float var_54_3 = var_38[1];
    void* const var_50_5 = &data_1455c24d0;
    double temp0_13 = __vmovsd_xmmdq_memq(9.8813129168249309e-324);
    var_38 = 0x342a660;
    var_68 = zmm6_4;
    int32_t var_64_3 = zmm6_4;
    int32_t var_60_3 = zmm6_4;
    double var_28_5 = _mm256_cvtsd_f64(temp0_13);
    int512_t zmm6_6;
    zmm6_6 = arg3;
    return sub_1403fd8e0(arg1, &var_38, &arg2[0xc], &var_68, zmm3_5);
}
````
