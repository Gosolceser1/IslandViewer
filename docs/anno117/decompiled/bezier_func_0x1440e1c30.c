/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG class: FxLerp:SetEasingType (0x1440d453d), int at +0x14 (BEZIERPATH.md called it SetDuration). */
  void* sub_1440e1c30(void* arg1, int32_t arg2)

{
    if (!*(arg1 + 0x18))
        *(arg1 + 0x14) = arg2;

    return arg1;
}
````
