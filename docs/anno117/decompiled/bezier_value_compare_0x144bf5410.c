/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED: table-key equality by tag (bool, lightuserdata, number, vector3, pointer). */
  uint64_t sub_144bf5410(int128_t* arg1, int64_t* arg2)

{
    int64_t* r8 = arg1;
    int32_t rax = *(arg1 + 0xc) & 0xf;

    if (rax != *(arg2 + 0xc))
        return 0;

    if (!rax)
        return 1;

    if (rax == 1)
    {
        int32_t rcx_1 = 0;
        rcx_1 = *r8 == *arg2;
        return rcx_1;
    }

    bool z_1;

    if (rax == 2)
    {
        if (*arg1 == *arg2)
        {
            z_1 = *(arg1 + 8) == arg2[1];
        label_144bf548a:

            if (z_1)
                return 1;
        }
    }
    else
    {
        bool p_1;

        if (rax == 3)
        {
            int128_t zmm0_2 = __vmovsd_xmmdq_memq(*arg1);
            double temp4_1 = *arg2;
            zmm0_2 - temp4_1;
            p_1 = FCMP_UO(zmm0_2, temp4_1);
            z_1 = zmm0_2 == temp4_1;
        label_144bf5475:

            if (!p_1)
                goto label_144bf548a;
        }
        else
        {
            if (rax != 4)
            {
                int32_t rcx = 0;
                rcx = *r8 == *arg2;
                return rcx;
            }

            float128 zmm0_1 = *arg1;
            float temp5_1 = *arg2;
            zmm0_1 - temp5_1;

            if (!FCMP_UO(zmm0_1, temp5_1) && !(zmm0_1 != temp5_1))
            {
                zmm0_1 = *(arg1 + 4);
                float temp6_1 = *(arg2 + 4);
                zmm0_1 - temp6_1;

                if (!FCMP_UO(zmm0_1, temp6_1) && !(zmm0_1 != temp6_1))
                {
                    zmm0_1 = *(arg1 + 8);
                    float temp7_1 = arg2[1];
                    zmm0_1 - temp7_1;
                    p_1 = FCMP_UO(zmm0_1, temp7_1);
                    z_1 = zmm0_1 == temp7_1;
                    goto label_144bf5475;
                }
            }
        }
    }
    return 0;
}
````
