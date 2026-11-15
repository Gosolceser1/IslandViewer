/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name: pushes a new C closure (tag 7) from (fn, debugname, nup, cont); registration is the following set. */
  char** sub_144be98c0(char* arg1, int64_t arg2, int64_t arg3, int32_t arg4, int32_t arg5[0x4] @ zmm0, int32_t arg6[0x4] @ zmm1, int512_t arg7 @ zmm2, int64_t arg8)

{
    int64_t rsi = arg4;
    void* rcx = *(arg1 + 0x18);

    if (*(rcx + 0x48) >= *(rcx + 0x40))
    {
        sub_144bf38e0(arg1, arg6, arg7, arg5);
        rcx = *(arg1 + 0x18);
    }

    char rax_1 = arg1[1];

    if (rax_1 & 4)
    {
        arg1[1] = rax_1 & 0xfb;
        *(arg1 + 0x68) = *(rcx + 0x30);
        *(rcx + 0x30) = arg1;
    }

    void* rax_4 = *(arg1 + 0x20);
    int64_t rbp;

    if (rax_4 != *(arg1 + 0x40))
        rbp = *(**(rax_4 + 8) + 0x10);
    else
        rbp = *(arg1 + 0x58);

    char* rax_6 = sub_144bf6cb0(arg1, (rsi + 3) << 4, arg1[4]);
    int64_t rdi_1 = rsi << 4;
    char rdx_2 = *(*(arg1 + 0x18) + 0x20);
    *rax_6 = 7;
    rax_6[1] = rdx_2 & 3;
    rax_6[2] = arg1[4];
    rax_6[3] = 1;
    *(rax_6 + 0x10) = rbp;
    rax_6[4] = rsi;
    *(rax_6 + 5) = 0x14;
    *(rax_6 + 0x18) = arg2;
    *(rax_6 + 0x20) = arg8;
    *(rax_6 + 0x28) = arg3;
    *(arg1 + 8) -= rdi_1;

    if (rsi)
    {
        int32_t i;

        do
        {
            rdi_1 -= 0x10;
            *(rdi_1 + rax_6 + 0x30) = *(rdi_1 + *(arg1 + 8));
            i = rsi;
            rsi = rsi - 1;
        } while (i != 1);
    }

    char** result = *(arg1 + 8);
    *result = rax_6;
    *(result + 0xc) = 7;
    *(arg1 + 8) += 0x10;
    return result;
}
````
