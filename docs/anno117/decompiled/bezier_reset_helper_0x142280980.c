/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): IMPRECISE name: resize(n) of the 0x3C-byte point vector (Reset passes 0). */
  uint64_t sub_142280980(int64_t* arg1, int64_t arg2)

{
    int128_t* rdi = arg1[1];
    int64_t r9 = *arg1;
    void* r8_1 = rdi - r9;
    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(-0x7777777777777777 * r8_1);
    rax = LOWQ(-0x7777777777777777 * r8_1);
    uint64_t result = (r8_1 + rdx) >> 5 >> 0x3f;
    int64_t rbp_2 = r8_1 / 0x3c;

    if (arg2 < rbp_2)
    {
        result = arg2 * 0x3c + r9;
        arg1[1] = result;
    }
    else if (arg2 > rbp_2)
    {
        int64_t rcx_1 = arg1[2] - r9;
        int64_t rax_3;
        int64_t rdx_1;
        rdx_1 = HIGHQ(-0x7777777777777777 * rcx_1);
        rax_3 = LOWQ(-0x7777777777777777 * rcx_1);
        result = (rdx_1 + rcx_1) >> 5 >> 0x3f;
        int64_t rdx_4 = rcx_1 / 0x3c;

        if (arg2 > rdx_4)
        {
            if (arg2 > 0x444444444444444)
            {
                sub_14038eb10();
                /* no return */
            }

            uint64_t rcx_3 = rdx_4 >> 1;
            int64_t rdi_1;

            if (rdx_4 <= 0x444444444444444 - rcx_3)
            {
                rdi_1 = rdx_4 + rcx_3;

                if (rdi_1 < arg2)
                    rdi_1 = arg2;
                else if (rdi_1 > 0x444444444444444)
                {
                    sub_140396940();
                    /* no return */
                }
            }
            else
                rdi_1 = 0x444444444444444;

            int128_t* rax_6 = sub_1403967e0(rdi_1 * 0x3c);

            if (arg2 != rbp_2)
                sub_145243c30(rbp_2 * 0x3c + rax_6, 0, (arg2 - rbp_2) * 0x3c);

            int32_t* rdx_7 = *arg1;
            sub_145243590(rax_6, rdx_7, arg1[1] - rdx_7);
            return j_sub_14a3d0c20(arg1, rax_6, arg2, rdi_1);
        }

        if (arg2 != rbp_2)
        {
            void* rbx_2 = (arg2 - rbp_2) * 0x3c;
            result = sub_145243c30(rdi, 0, rbx_2);
            rdi += rbx_2;
        }

        arg1[1] = rdi;
    }

    return result;
}
````
