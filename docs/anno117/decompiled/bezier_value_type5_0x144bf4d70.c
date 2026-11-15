/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): CONFIRMED refined: get by STRING key (tag 5), bucket = hash(+0x10) & ((1<<lsizenode)-1). */
  int128_t* const sub_144bf4d70(void* arg1, void* arg2)

{
    int128_t* const result = ((((1 << *(arg1 + 6)) - 1) & *(arg2 + 0x10)) << 5) + *(arg1 + 0x20);

    while (true)
    {
        int64_t rdx = *(result + 0x1c);

        if ((rdx & 0xf) == 5 && result[1] == arg2)
            return result;

        if (!(rdx & 0xfffffff0))
            break;

        result = &result[(rdx >> 4) * 2];
    }

    return &data_1458f7328;
}
````
