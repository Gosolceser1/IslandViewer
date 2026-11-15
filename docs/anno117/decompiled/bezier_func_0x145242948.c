/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED behaviour: CRT sqrtf error path (NaN quiet, negative -> handler, else SQRTSS); the name is a BN library match. */
🌐  int64_t sqrtf(int32_t arg1 @ zmm0)

{
    int32_t result = arg1 & 0x7f800000;

    if (result != 0x7f800000)
    {
    label_1452429d5:
        result = TEST_BITD(arg1, 0x1f);

        if (!(result & arg1 & 0x7fffffff))
        {
            int512_t zmm0_1;
            zmm0_1 = __sqrtss_xmmss_memss(arg1, arg1);
            return result;
        }
    }
    else
    {
        if (arg1 & 0x7fffff)
            /* tailcall */
            return sub_144fc2628(arg1);

        if (arg1 >= 0)
            goto label_1452429d5;
    }

    return j_sub_15634d900("sqrtf", 5, 0xffc00000, 1, 8, 0x21, arg1, {0}, 1);
}
````
