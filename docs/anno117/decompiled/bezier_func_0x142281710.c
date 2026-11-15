/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): WRONG class: FxCollection:Add (0x1440d4083 -> "Add"), not a BezierPath method (BEZIERPATH.md called it State). */
  void* sub_142281710(void* arg1, int64_t* arg2, int32_t arg3[0x4] @ zmm0, int32_t arg4[0x4] @ zmm1)

{
    if (arg2)
    {
        int64_t rax_2 = (*(*arg2 + 0x18))(arg2);
        int64_t* rdx = *(arg1 + 0x28);
        int64_t arg_10 = rax_2;

        if (rdx == *(arg1 + 0x30))
            arg3 = sub_1403fb110(arg1 + 0x20, rdx, &arg_10);
        else
        {
            *rdx = rax_2;
            *(arg1 + 0x28) += 8;
        }

        sub_142281ba0(arg1, arg4, arg3);
    }

    return arg1;
}
````
