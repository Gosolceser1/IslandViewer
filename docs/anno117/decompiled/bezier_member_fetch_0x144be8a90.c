/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name: Luau pseudo-index -> TValue* (-10002/-10001/-10000 = 0xffffd8ee/ef/f0, upvalues); no member fetch. */
  void* sub_144be8a90(void* arg1, int32_t arg2)

{
    if (arg2 == 0xffffd8ee)
    {
        void* rcx_2 = *(arg1 + 0x18);
        *(rcx_2 + 0xc80) = *(arg1 + 0x58);
        *(rcx_2 + 0xc8c) = 6;
        return *(arg1 + 0x18) + 0xc80;
    }

    if (arg2 == 0xffffd8ef)
    {
        void* rax_10 = *(arg1 + 0x20);
        void* rdx = *(arg1 + 0x18);
        int64_t rax_11;

        if (rax_10 != *(arg1 + 0x40))
            rax_11 = *(**(rax_10 + 8) + 0x10);
        else
            rax_11 = *(arg1 + 0x58);

        *(rdx + 0xc80) = rax_11;
        *(rdx + 0xc8c) = 6;
        return *(arg1 + 0x18) + 0xc80;
    }

    if (arg2 == 0xffffd8f0)
        return *(arg1 + 0x18) + 0xc90;

    void* r8_1 = **(*(arg1 + 0x20) + 8);

    if (0xffffd8ee - arg2 > *(r8_1 + 4))
        return &data_1458f7328;

    return ((0xffffd8ee - arg2 - 1 + 3) << 4) + r8_1;
}
````
