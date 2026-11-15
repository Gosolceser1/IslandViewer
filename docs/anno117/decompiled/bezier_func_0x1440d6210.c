/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG class: Fx 'Duration' setter (0x1440d3a22 -> "Duration"), float at +8 (BEZIERPATH.md called it Factor). */
  int64_t sub_1440d6210(void* arg1, int32_t arg2 @ zmm1)

{
    if (!*(arg1 + 0x18))
        *(arg1 + 8) = arg2;
}
````
