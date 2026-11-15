/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name: table raw-set t[top-2]=top-1 at a stack index (readonly check, GC barrier, pop 2). */
  char* sub_144bea080(char* arg1, int32_t arg2, int512_t arg3 @ zmm2, int32_t arg4[0x4] @ zmm0, int32_t arg5[0x4] @ zmm1)

{
    int64_t* rbx;
    int128_t* const rdi_2;

    if (arg2 > 0)
    {
        rbx = &arg1[8];
        rdi_2 = *(arg1 + 0x10) - 0x10 + (arg2 << 4);

        if (rdi_2 >= *rbx)
            rdi_2 = &data_1458f7328;
    }
    else if (arg2 <= 0xffffd8f0)
    {
        rdi_2 = sub_144be8a90(arg1, arg2);
        rbx = &arg1[8];
    }
    else
    {
        rbx = &arg1[8];
        rdi_2 = (arg2 << 4) + *rbx;
    }

    void* rbp = *rdi_2;

    if (*(rbp + 4))
    {
        sub_144bec800(arg1);
        /* no return */
    }

    void* r15 = *rbx;
    char* result;
    int32_t zmm1[0x4];
    result = sub_144bf4de0(rbp, r15 - 0x20, arg4, arg5);
    *(rbp + 3) = 0;

    if (result == &data_1458f7328)
        result = sub_144bf4ee0(arg1, rbp, r15 - 0x20, zmm1, arg3);

    *result = *(r15 - 0x10);
    void* rdx_4 = *rbx;

    if (*(rdx_4 - 4) >= 5)
    {
        void* r8_2 = *rdi_2;
        result = *(r8_2 + 1);

        if (result & 4)
        {
            char* rdx_5 = *(rdx_4 - 0x10);

            if (rdx_5[1] & 3)
            {
                void* rcx_2 = *(arg1 + 0x18);

                if (*(rcx_2 + 0x21) != 2)
                {
                    *(r8_2 + 1) = result & 0xfb;
                    result = *(rcx_2 + 0x30);
                    *(r8_2 + 0x28) = result;
                    *(rcx_2 + 0x30) = r8_2;
                }
                else
                    result = sub_144bf25d0(rcx_2, rdx_5);
            }
        }
    }

    *rbx -= 0x20;
    return result;
}
````
