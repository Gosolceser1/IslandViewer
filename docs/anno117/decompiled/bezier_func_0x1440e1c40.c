/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG class: FxLerp:SetDuration (0x1440d44e8), float at +8 (BEZIERPATH.md called it SetCallback). */
  void* sub_1440e1c40(void* arg1, int32_t arg2 @ zmm1)

{
    if (!*(arg1 + 0x18))
        *(arg1 + 8) = arg2;

    return arg1;
}
````
