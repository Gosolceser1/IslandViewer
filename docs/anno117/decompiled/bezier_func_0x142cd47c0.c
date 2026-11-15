
  int64_t sub_142cd47c0(void* arg1)

{
    int64_t rax;
    int64_t rdx;
    rdx = HIGHQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - *(arg1 + 0x38)));
    rax = LOWQ(0x2aaaaaaaaaaaaaab * (*(arg1 + 0x40) - *(arg1 + 0x38)));
    int64_t rdx_1 = rdx >> 2;
    return (rdx_1 >> 0x3f) + rdx_1;
}
````
