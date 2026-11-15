/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED: BezierPath property parser; 3 literals, lengths 0x13/0x17/0x16, targets +0x10/+0x11/+0x18. */
  int64_t sub_142a71730(int64_t* arg1, void* arg2)

{
    (*(*arg1 + 0x18))();
    int64_t var_10 = 0x13;
    char const* const var_18 = "CreatedInPathEditor";
    sub_140405620(arg2, &var_18, &arg1[2], 0);
    int64_t var_10_1 = 0x17;
    var_18 = "TransformOnlyStartPoint";
    sub_140405620(arg2, &var_18, arg1 + 0x11, 0);
    int64_t var_10_2 = 0x16;
    var_18 = "StartPositionDummyName";

    if (sub_140431520(arg2, &var_18))
    {
        int64_t rcx_3 = arg1[3];
        arg1[3] = 0;

        if (rcx_3)
            j_j_free(rcx_3);

        var_18 = "StartPositionDummyName";
        int64_t var_10_3 = 0x16;
        sub_14279da10(arg2, &var_18, &arg1[3]);
    }

    return 1;
}
````
