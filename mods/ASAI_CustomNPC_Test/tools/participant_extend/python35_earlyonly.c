/* python35.dll proxy: applies the participant-id extension at process start.
 * All Python exports are forwarded by python35.def to python35_orig.dll.
 */
#include <windows.h>
#include <stdint.h>
#include "patches_stage.h"
#include "python35_forward.h"
#include "enum_extend.h"

#define IDS PARTICIPANT_IDS
#define TABLE_BYTES ((SIZE_T)IDS * sizeof(uint64_t))
#ifndef LATE_DELAY_MS
#define LATE_DELAY_MS 20000
#endif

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

#define FA_TABLE_RVA 0x52d1fb0u
#define FA_LEA_RVA 0x2247590u
#define FA_BOUND_IMM_RVA 0x2247626u
#define FA_OLD 20
#define FA_NEW 64

static void patch_freearea(void)
{
    uint8_t *mem = (uint8_t *)VirtualAlloc(g_base + 0x21000000, FA_NEW * 8 + 2048,
                                           MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
    if (!mem)
        return;
    uint64_t *tbl = (uint64_t *)mem;
    char *names = (char *)(mem + FA_NEW * 8);
    SIZE_T off = 0;
    uint64_t *old = (uint64_t *)(g_base + FA_TABLE_RVA);
    for (int i = 0; i < FA_OLD; i++)
        tbl[i] = old[i];
    for (int i = FA_OLD; i < FA_NEW; i++) {
        int n = wsprintfA(names + off, "Mod%d", i - 9);
        tbl[i] = (uint64_t)(names + off);
        off += (SIZE_T)n + 1;
    }
    uint8_t *site = g_base + FA_LEA_RVA;
    int32_t disp = (int32_t)((int64_t)((uint8_t *)tbl - (site + 7)));
    patch_u32(site + 3, (uint32_t)disp);
    uint8_t *imm = g_base + FA_BOUND_IMM_RVA;
    DWORD oldp;
    if (VirtualProtect(imm, 1, PAGE_EXECUTE_READWRITE, &oldp)) {
        *imm = (uint8_t)FA_NEW;
        VirtualProtect(imm, 1, oldp, &oldp);
    }
    log_line("freearea done\r\n");
}

static void patch_u8(uint8_t *p, uint8_t v)
{
    DWORD old;
    if (VirtualProtect(p, 1, PAGE_EXECUTE_READWRITE, &old)) {
        *p = v;
        VirtualProtect(p, 1, old, &old);
    }
}

static uint8_t *alloc_near_size(SIZE_T total, int64_t first)
{
    static const int64_t deltas[] = { 0x21100000, 0x21200000, 0x22000000, 0x23000000, 0x12000000 };
    if (first) {
        uint8_t *p = (uint8_t *)VirtualAlloc(g_base + first, total, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
        if (p)
            return p;
    }
    for (int i = 0; i < (int)(sizeof(deltas) / sizeof(deltas[0])); i++) {
        uint8_t *p = (uint8_t *)VirtualAlloc(g_base + deltas[i], total, MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
        if (p)
            return p;
    }
    return NULL;
}

static uint8_t *g_cave;
static SIZE_T g_cave_used;
#define CAVE_BYTES 4096

/* Rewrite "[66|41] 83 /7 ib ; Jcc" as "JMP cave" where the cave holds the same CMP with a
 * full-width immediate, the same Jcc to the original target, and a JMP back. */
static BOOL emit_cave(uint8_t *site, int len, uint32_t imm)
{
    uint8_t *p = site;
    uint8_t prefix = 0;
    if (*p == 0x66 || *p == 0x41)
        prefix = *p++;
    if (p[0] != 0x83 || (p[1] & 0x38) != 0x38)
        return FALSE;
    uint8_t modrm = p[1];
    p += 3;
    uint8_t cc;
    uint8_t *target;
    if ((p[0] & 0xf0) == 0x70) {
        cc = p[0] & 0x0f;
        target = p + 2 + (int8_t)p[1];
        p += 2;
    } else if (p[0] == 0x0f && (p[1] & 0xf0) == 0x80) {
        cc = p[1] & 0x0f;
        target = p + 6 + *(int32_t *)(p + 2);
        p += 6;
    } else {
        return FALSE;
    }
    if ((int)(p - site) != len || len < 5)
        return FALSE;
    if (g_cave_used + 32 > CAVE_BYTES)
        return FALSE;
    uint8_t *c = g_cave + g_cave_used;
    uint8_t *q = c;
    if (prefix)
        *q++ = prefix;
    *q++ = 0x81;
    *q++ = modrm;
    if (prefix == 0x66) {
        if (imm > 0xffff)
            return FALSE;
        *(uint16_t *)q = (uint16_t)imm;
        q += 2;
    } else {
        *(uint32_t *)q = imm;
        q += 4;
    }
    *q++ = 0x0f;
    *q++ = (uint8_t)(0x80 | cc);
    *(int32_t *)q = (int32_t)(target - (q + 4));
    q += 4;
    *q++ = 0xe9;
    *(int32_t *)q = (int32_t)((site + len) - (q + 4));
    q += 4;
    g_cave_used += (SIZE_T)(q - c);
    DWORD old;
    if (!VirtualProtect(site, (SIZE_T)len, PAGE_EXECUTE_READWRITE, &old))
        return FALSE;
    site[0] = 0xe9;
    *(int32_t *)(site + 1) = (int32_t)(c - (site + 5));
    for (int i = 5; i < len; i++)
        site[i] = 0x90;
    VirtualProtect(site, (SIZE_T)len, old, &old);
    FlushInstructionCache(GetCurrentProcess(), site, (SIZE_T)len);
    return TRUE;
}

static void patch_enum(const EnumPatch *e)
{
    char msg[256];
    for (int i = 0; i < e->site_count; i++) {
        const EnumSite *st = &e->sites[i];
        if (memcmp(g_base + st->rva, st->expect, st->len) != 0) {
            wsprintfA(msg, "%s skip: bytes differ at rva 0x%x\r\n", e->name, st->rva);
            log_line(msg);
            return;
        }
    }
    SIZE_T total = (SIZE_T)e->new_count * 8 + (SIZE_T)e->new_count * 16 + 64;
    uint8_t *mem = alloc_near_size(total, 0);
    if (!mem) {
        wsprintfA(msg, "%s skip: no memory near image\r\n", e->name);
        log_line(msg);
        return;
    }
    int64_t rel = (int64_t)(mem - g_base);
    if (rel <= 0 || rel > 0x7ffffff0LL) {
        VirtualFree(mem, 0, MEM_RELEASE);
        wsprintfA(msg, "%s skip: table out of rel32 range\r\n", e->name);
        log_line(msg);
        return;
    }
    if (!g_cave) {
        static const int64_t cdeltas[] = { 0x21f00000, 0x22f00000, 0x13000000 };
        for (int i = 0; i < 3 && !g_cave; i++)
            g_cave = (uint8_t *)VirtualAlloc(g_base + cdeltas[i], CAVE_BYTES, MEM_RESERVE | MEM_COMMIT,
                                             PAGE_EXECUTE_READWRITE);
        if (!g_cave) {
            VirtualFree(mem, 0, MEM_RELEASE);
            wsprintfA(msg, "%s skip: no cave memory near image\r\n", e->name);
            log_line(msg);
            return;
        }
    }
    uint64_t *tbl = (uint64_t *)mem;
    char *names = (char *)(mem + (SIZE_T)e->new_count * 8);
    SIZE_T off = 0;
    uint64_t *old = (uint64_t *)(g_base + e->table_rva);
    for (int i = 0; i < e->old_count; i++)
        tbl[i] = old[i];
    int mod = e->first_mod_number;
    for (int i = e->old_count; i < e->new_count; i++) {
        int n;
        if (i == e->reserved_index)
            n = wsprintfA(names + off, "%s", e->reserved_name);
        else
            n = wsprintfA(names + off, "Mod%d", mod++);
        tbl[i] = (uint64_t)(names + off);
        off += (SIZE_T)n + 1;
    }
    for (int i = 0; i < e->site_count; i++) {
        const EnumSite *st = &e->sites[i];
        uint8_t *p = g_base + st->rva;
        if (st->kind == ENUM_SITE_RIP)
            patch_u32(p + 3, (uint32_t)(int32_t)((int64_t)((uint8_t *)tbl - (p + 7))));
        else if (st->kind == ENUM_SITE_IMG)
            patch_u32(p + 4, (uint32_t)(int32_t)rel);
        else if (st->kind == ENUM_SITE_IMM8)
            patch_u8(p + st->imm_off, st->new_imm);
        else if (st->kind == ENUM_SITE_CAVE) {
            uint32_t imm = st->new_imm ? (uint32_t)(e->new_count - 1) : (uint32_t)e->new_count;
            if (!emit_cave(p, st->len, imm)) {
                wsprintfA(msg, "%s cave FAILED at rva 0x%x\r\n", e->name, st->rva);
                log_line(msg);
            }
        }
    }
    wsprintfA(msg, "%s done: %d -> %d, table rva 0x%x, last Mod%d\r\n", e->name, e->old_count,
              e->new_count, (uint32_t)rel, mod - 1);
    log_line(msg);
}

#include "crash_trace.h"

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
    /* index 169 is the reserved trigger id: leave it safe, start at Mod170 */
    int n0 = wsprintfA(names + off, "invalid");
    g_table[169] = (uint64_t)(names + off);
    off += (SIZE_T)n0 + 1;
    for (uint32_t i = 170; i < IDS; i++) {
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
        patch_u32(g_base + IMM_EARLY[i].rva + IMM_EARLY[i].imm_off, 0xabu);
    /* FreeAreaType reverted to 20: its per-type record array is storage-bound
     * (20 records x 12 bytes), so names above 20 would read past it. */
    /* patch_freearea(); */
    /* participant-only build: enum patches disabled */
    return TRUE;
}

static DWORD WINAPI late_thread(LPVOID unused)
{
    (void)unused;
    Sleep(LATE_DELAY_MS);
    if (!g_base)
        return 0;
    /* early-only test: late guards disabled */
    /* for (int i = 0; i < IMM_LATE_COUNT; i++)
        patch_u32(g_base + IMM_LATE[i].rva + IMM_LATE[i].imm_off, 0xabu); */
    log_line("proxy late done\r\n");
    trace_marker("late stage done");
    return 0;
}

BOOL WINAPI DllMain(HMODULE module, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(module);
        g_base = (uint8_t *)GetModuleHandleW(NULL);
        AddVectoredExceptionHandler(1, crash_veh);
        trace_marker("trace armed");
        if (!build_table()) {
            log_line("proxy table fail\r\n");
            return TRUE;
        }
        log_line("proxy early done\r\n");
        CreateThread(NULL, 0, late_thread, NULL, 0, NULL);
    }
    return TRUE;
}
