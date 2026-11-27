/* version.dll proxy for Anno 1800: extend the participant id table to 65,535.
 * Stage 0 = log only, 1 = table + access sites, 2 = bounds too.
 */
#include <windows.h>
#include <stdint.h>
#include "patches.h"

#ifndef STAGE
#define STAGE 2
#endif

#define IDS PARTICIPANT_IDS
#define TABLE_BYTES ((SIZE_T)IDS * sizeof(uint64_t))

static HMODULE g_sys_version;
static FARPROC g_p_size, g_p_info, g_p_query;

static void load_system_version(void)
{
    if (g_sys_version)
        return;
    g_sys_version = LoadLibraryW(L"C:\\Windows\\System32\\version.dll");
    if (!g_sys_version)
        return;
    g_p_size = GetProcAddress(g_sys_version, "GetFileVersionInfoSizeA");
    g_p_info = GetProcAddress(g_sys_version, "GetFileVersionInfoA");
    g_p_query = GetProcAddress(g_sys_version, "VerQueryValueA");
}

DWORD WINAPI fwd_GetFileVersionInfoSizeA(LPCSTR name, LPDWORD handle)
{
    load_system_version();
    if (!g_p_size)
        return 0;
    return ((DWORD(WINAPI *)(LPCSTR, LPDWORD))g_p_size)(name, handle);
}

BOOL WINAPI fwd_GetFileVersionInfoA(LPCSTR name, DWORD handle, DWORD len, LPVOID data)
{
    load_system_version();
    if (!g_p_info)
        return FALSE;
    return ((BOOL(WINAPI *)(LPCSTR, DWORD, DWORD, LPVOID))g_p_info)(name, handle, len, data);
}

BOOL WINAPI fwd_VerQueryValueA(LPCVOID block, LPCSTR sub, LPVOID *out, PUINT len)
{
    load_system_version();
    if (!g_p_query)
        return FALSE;
    return ((BOOL(WINAPI *)(LPCVOID, LPCSTR, LPVOID *, PUINT))g_p_query)(block, sub, out, len);
}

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

static void patch_game(void)
{
    log_line("attach\r\n");
    uint8_t *base = (uint8_t *)GetModuleHandleW(NULL);
    if (!base) {
        log_line("no base\r\n");
        return;
    }
    if (STAGE < 1)
        return;

    uint64_t *old_table = (uint64_t *)(base + TABLE_RVA);
    void *mem = alloc_near(base);
    if (!mem) {
        log_line("no mem\r\n");
        return;
    }
    if ((int64_t)((uint8_t *)mem - base) > 0x7ffffff0LL ||
        (int64_t)((uint8_t *)mem - base) < -0x7ffffff0LL) {
        log_line("mem too far\r\n");
        return;
    }

    uint64_t *table = (uint64_t *)mem;
    char *names = (char *)((uint8_t *)mem + TABLE_BYTES);
    SIZE_T off = 0;

    for (uint32_t i = 0; i < 169; i++)
        table[i] = old_table[i];
    for (uint32_t i = 169; i < IDS; i++) {
        int n = wsprintfA(names + off, "Mod%u", i);
        table[i] = (uint64_t)(names + off);
        off += (SIZE_T)n + 1;
    }

    for (int i = 0; i < RIP_COUNT; i++) {
        uint8_t *site = base + RIP_PATCHES[i].rva;
        int32_t disp = (int32_t)((int64_t)((uint8_t *)table - (site + RIP_PATCHES[i].insn_size)));
        patch_u32(site + RIP_PATCHES[i].disp_off, (uint32_t)disp);
    }
    for (int i = 0; i < IMG_COUNT; i++) {
        int32_t disp = (int32_t)((int64_t)((uint8_t *)table - base));
        patch_u32(base + IMG_PATCHES[i].rva, (uint32_t)disp);
    }

    if (STAGE < 2)
        return;
    for (int i = 0; i < IMM_COUNT; i++)
        patch_u32(base + IMM_PATCHES[i].rva + IMM_PATCHES[i].imm_off, 0xffffu);

    char msg[256];
    wsprintfA(msg, "done base=%p table=%p rip=%d img=%d imm=%d\r\n",
              base, table, RIP_COUNT, IMG_COUNT, IMM_COUNT);
    log_line(msg);
}

BOOL WINAPI DllMain(HMODULE module, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(module);
        patch_game();
    }
    return TRUE;
}
