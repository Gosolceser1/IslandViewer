/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG class: Fx 'EasingType' setter (0x1440d3aef -> "EasingType"), int at +0x14; Fx, not BezierPath. */
  int64_t sub_1440d6220(void* arg1, int32_t arg2)

{
    if (!*(arg1 + 0x18))
        *(arg1 + 0x14) = arg2;
}
````
