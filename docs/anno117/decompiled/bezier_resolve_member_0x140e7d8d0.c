/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name: moves a stack-reference object, stores the name pointer, pops leftovers; no lookup. */
  int64_t* sub_140e7d8d0(int64_t* arg1, char* const arg2, int64_t* arg3)

{
    *arg1 = *arg3;
    int32_t rax = arg3[1];
    arg3[1] = 0;
    arg1[1] = rax;
    int32_t rax_1 = *(arg3 + 0xc);
    *(arg3 + 0xc) = 0;
    *(arg1 + 0xc) = rax_1;

    if (!arg2)
        arg2 = &data_14549cb45;

    arg1[2] = arg2;
    int32_t rcx_1 = arg3[1] - *(arg3 + 0xc);

    if (rcx_1 > 0)
    {
        void* rax_2 = *arg3;
        int32_t rcx_2 = ~rcx_1;

        if (rcx_2 >= 0)
        {
            int64_t r8 = *(rax_2 + 0x10);
            void* i = *(rax_2 + 8);
            int64_t r9_1 = rcx_2 * 2;

            for (; i < r8 + (r9_1 << 3); i = *(rax_2 + 8))
            {
                *(i + 0xc) = 0;
                *(rax_2 + 8) += 0x10;
                r8 = *(rax_2 + 0x10);
            }

            *(rax_2 + 8) = r8 + (r9_1 << 3);
            return arg1;
        }

        *(rax_2 + 8) += (rcx_2 + 1) << 4;
    }

    return arg1;
}
````
