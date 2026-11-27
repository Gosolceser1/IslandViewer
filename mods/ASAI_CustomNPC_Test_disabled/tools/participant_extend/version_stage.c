/* Staged participant extension: early table + reader/mapper bounds,
 * remaining creation/UI bounds deferred, because patching everything during
 * asset load crashes the game.
 */
#include <windows.h>
#include <stdint.h>
#include "patches_stage.h"

#ifndef LATE_DELAY_MS
#define LATE_DELAY_MS 10000
#endif

#define IDS PARTICIPANT_IDS
#define TABLE_BYTES ((SIZE_T)IDS * sizeof(uint64_t))

static void log_line(const char *s)
{
    HANDLE h = CreateFileA("C:\\Users\\vadim\\AppData\\Local\\Temp\\asai_participant_patch.log",
                           FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE, NULL,
                           OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
    if (h != INVALID_HANDLE_VALUE) {
        DWORD w;
        WriteFile(h, s, (DWORD)lstrlenA(s), &w, NULL);
        CloseHandle(h);
    }
}

static void patch_u32(uint8_t *p, uint32_t v)
{
    DWORD old;
    if (VirtualProtect(p, 4, PAGE_EXECUTE_READWRITE, &old)) {
        *(uint32_t *)p = v;
        VirtualProtect(p, 4, old, &old);
    }
}

static void *alloc_near(uint8_t *base)
{
    static const int64_t deltas[] = { 0x20000000, 0x30000000, 0x10000000,
                                      0x40000000, 0x08000000, 0x50000000 };
    SIZE_T total = TABLE_BYTES + (SIZE_T)IDS * 16 + 4096;
    for (int i = 0; i < (int)(sizeof(deltas) / sizeof(deltas[0])); i++) {
        void *p = VirtualAlloc(base + deltas[i], total, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
        if (p)
            return p;
    }
    return VirtualAlloc(NULL, total, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
}

static uint8_t *g_base;
static uint64_t *g_table;

static BOOL build_table(void)
{
    g_base = (uint8_t *)GetModuleHandleW(NULL);
    if (!g_base)
        return FALSE;
    uint64_t *old_table = (uint64_t *)(g_base + TABLE_RVA);
    void *mem = alloc_near(g_base);
    if (!mem)
        return FALSE;
    if ((int64_t)((uint8_t *)mem - g_base) > 0x7ffffff0LL ||
        (int64_t)((uint8_t *)mem - g_base) < -0x7ffffff0LL)
        return FALSE;
    g_table = (uint64_t *)mem;
    char *names = (char *)((uint8_t *)mem + TABLE_BYTES);
    SIZE_T off = 0;
    for (uint32_t i = 0; i < 169; i++)
        g_table[i] = old_table[i];
    for (uint32_t i = 169; i < IDS; i++) {
        int n = wsprintfA(names + off, "Mod%u", i);
        g_table[i] = (uint64_t)(names + off);
        off += (SIZE_T)n + 1;
    }
    for (int i = 0; i < RIP_COUNT; i++) {
        uint8_t *site = g_base + RIP_PATCHES[i].rva;
        int32_t disp = (int32_t)((int64_t)((uint8_t *)g_table - (site + RIP_PATCHES[i].insn_size)));
        patch_u32(site + RIP_PATCHES[i].disp_off, (uint32_t)disp);
    }
    for (int i = 0; i < IMG_COUNT; i++) {
        int32_t disp = (int32_t)((int64_t)((uint8_t *)g_table - g_base));
        patch_u32(g_base + IMG_PATCHES[i].rva, (uint32_t)disp);
    }
    for (int i = 0; i < IMM_EARLY_COUNT; i++)
        patch_u32(g_base + IMM_EARLY[i].rva + IMM_EARLY[i].imm_off, 0xffffu);
    return TRUE;
}

static DWORD WINAPI late_thread(LPVOID unused)
{
    (void)unused;
    Sleep(LATE_DELAY_MS);
    if (!g_base)
        return 0;
    for (int i = 0; i < IMM_LATE_COUNT; i++)
        patch_u32(g_base + IMM_LATE[i].rva + IMM_LATE[i].imm_off, 0xffffu);
    log_line("late done\r\n");
    return 0;
}

BOOL WINAPI DllMain(HMODULE module, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(module);
        if (!build_table()) {
            log_line("table fail\r\n");
            return TRUE;
        }
        log_line("early done\r\n");
#if LATE_DELAY_MS >= 0
        CreateThread(NULL, 0, late_thread, NULL, 0, NULL);
#endif
    }
    return TRUE;
}
