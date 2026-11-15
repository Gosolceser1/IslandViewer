/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): UNVERIFIED role: Luau stack shuffling + light-userdata key 0xc1a for class setup; 'resolve' not shown. */
  int64_t sub_140e7bef0(int64_t* arg1, char* arg2, int32_t arg3)

{
    int32_t zmm0[0x4];
    int32_t zmm1[0x4];
    int512_t zmm2;
    zmm0 = sub_140e7d450(arg1, arg2, 0, arg3);
    int32_t zmm1_1[0x4];
    int512_t zmm2_1;
    zmm1_1 = sub_144be9d00(*arg1, 0, 0, zmm0, zmm1, zmm2);
    int32_t zmm1_2[0x4];
    int512_t zmm2_2;
    zmm1_2 = sub_140b940a0(*arg1, 0xfffffffe, 0x5e7, zmm1_1, zmm2_1);
    void* r8 = *arg1;
    char rax = *(r8 + 1);

    if (rax & 4)
    {
        void* rcx_2 = *(r8 + 0x18);
        *(r8 + 1) = rax & 0xfb;
        *(r8 + 0x68) = *(rcx_2 + 0x30);
        *(rcx_2 + 0x30) = r8;
    }

    int128_t* rax_3 = *(r8 + 8);
    *rax_3 = rax_3[-2];
    *(r8 + 8) += 0x10;
    int32_t zmm1_3[0x4];
    int512_t zmm2_3;
    zmm1_3 = sub_140b940a0(*arg1, 0xfffffffe, 0xc07, zmm1_2, zmm2_2);
    void* rdx = *arg1;
    char rax_4 = *(rdx + 1);

    if (rax_4 & 4)
    {
        void* rcx_4 = *(rdx + 0x18);
        *(rdx + 1) = rax_4 & 0xfb;
        *(rdx + 0x68) = *(rcx_4 + 0x30);
        *(rcx_4 + 0x30) = rdx;
    }

    int128_t* rax_7 = *(rdx + 8);
    *rax_7 = rax_7[-1];
    *(rdx + 8) += 0x10;
    /* tailcall */
    return sub_140b940a0(*arg1, 0xfffffffd, 0xc1a, zmm1_3, zmm2_3);
}
````
