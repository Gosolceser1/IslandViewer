/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG name: pushes an interned string (tag 5) from (ptr,len); no lookup. */
  char* sub_144be9730(char* arg1, char* arg2, void* arg3, int32_t arg4[0x4] @ zmm0, int32_t arg5[0x4] @ zmm1, int512_t arg6 @ zmm2)

{
    void* r9 = *(arg1 + 0x18);

    if (*(r9 + 0x48) >= *(r9 + 0x40))
        sub_144bf38e0(arg1, arg5, arg6, arg4);

    char rax_1 = arg1[1];

    if (rax_1 & 4)
    {
        void* rcx = *(arg1 + 0x18);
        arg1[1] = rax_1 & 0xfb;
        *(arg1 + 0x68) = *(rcx + 0x30);
        *(rcx + 0x30) = arg1;
    }

    char** rbx = *(arg1 + 8);
    char* result = sub_144bf6030(arg1, arg2, arg3);
    *rbx = result;
    *(rbx + 0xc) = 5;
    *(arg1 + 8) += 0x10;
    return result;
}
````
