
  int64_t sub_14fb9ea80(int64_t* arg1, uint64_t arg2)

{
    (*(*arg1 + 0x18))();
    sub_140077d90(arg2, "CreatedInPathEditor", &arg1[2], 0);
    sub_140077d90(arg2, "TransformOnlyStartPoint", arg1 + 0x11, 0);

    if (sub_14008cbc0(arg2, "StartPositionDummyName"))
    {
        int64_t rcx_3 = arg1[3];
        arg1[3] = 0;

        if (rcx_3)
            j_j_free(rcx_3);

        sub_1420a1410(arg2, "StartPositionDummyName", &arg1[3]);
    }

    return 1;
}
````
