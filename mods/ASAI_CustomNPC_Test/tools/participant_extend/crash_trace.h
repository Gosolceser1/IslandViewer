/* In-process crash tracer (no debugger attached, nothing paused).
 * A first-chance vectored handler records every error-class exception (code >= 0xC0000000,
 * C++ throws excluded):
 * code, faulting RIP as module+RVA, access address, general registers and the first image
 * return addresses found on the stack. It never handles the exception (EXCEPTION_CONTINUE_SEARCH),
 * so the game behaves exactly as without it. Capped at TRACE_MAX records per process.
 * Output: %TEMP%\asai_crash_trace.log */
#define TRACE_MAX 64
static volatile LONG g_trace_count;

static char *hx(char *p, uint64_t v, int digits)
{
    static const char d[] = "0123456789abcdef";
    for (int i = digits - 1; i >= 0; i--)
        *p++ = d[(v >> (i * 4)) & 0xf];
    return p;
}

static char *put(char *p, const char *s)
{
    while (*s)
        *p++ = *s++;
    return p;
}

static char *put_addr(char *p, uint64_t a)
{
    uint64_t img = (uint64_t)g_base;
    if (g_base && a >= img && a < img + 0x20000000ull) {
        p = put(p, "exe+");
        return hx(p, a - img, 8);
    }
    HMODULE m = NULL;
    if (GetModuleHandleExA(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                           (LPCSTR)a, &m) && m) {
        char name[MAX_PATH];
        DWORD n = GetModuleFileNameA(m, name, MAX_PATH);
        const char *b = name;
        for (DWORD i = 0; i < n; i++)
            if (name[i] == '\\')
                b = name + i + 1;
        p = put(p, b);
        p = put(p, "+");
        return hx(p, a - (uint64_t)m, 8);
    }
    return hx(p, a, 16);
}

static void trace_write(const char *s, DWORD len)
{
    HANDLE h = CreateFileA("C:\\Users\\vadim\\AppData\\Local\\Temp\\asai_crash_trace.log", FILE_APPEND_DATA,
                           FILE_SHARE_READ | FILE_SHARE_WRITE, NULL, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
    if (h != INVALID_HANDLE_VALUE) {
        DWORD w;
        WriteFile(h, s, len, &w, NULL);
        CloseHandle(h);
    }
}

static LONG CALLBACK crash_veh(PEXCEPTION_POINTERS ep)
{
    DWORD code = ep->ExceptionRecord->ExceptionCode;
    /* 0xE06D7363 is a C++ throw; the game throws and catches these during load, so they are noise. */
    if (code < 0xC0000000u || code == 0xE06D7363u)
        return EXCEPTION_CONTINUE_SEARCH;
    if (InterlockedIncrement(&g_trace_count) > TRACE_MAX)
        return EXCEPTION_CONTINUE_SEARCH;
    char buf[2048];
    char *p = buf;
    CONTEXT *c = ep->ContextRecord;
    p = put(p, "pid ");
    p = hx(p, GetCurrentProcessId(), 5);
    p = put(p, " tid ");
    p = hx(p, GetCurrentThreadId(), 5);
    p = put(p, " code ");
    p = hx(p, code, 8);
    p = put(p, " rip ");
    p = put_addr(p, c->Rip);
    if (code == EXCEPTION_ACCESS_VIOLATION && ep->ExceptionRecord->NumberParameters >= 2) {
        p = put(p, ep->ExceptionRecord->ExceptionInformation[0] ? " write " : " read ");
        p = hx(p, ep->ExceptionRecord->ExceptionInformation[1], 16);
    }
    p = put(p, "\r\n  rax ");
    p = hx(p, c->Rax, 16); p = put(p, " rbx "); p = hx(p, c->Rbx, 16);
    p = put(p, " rcx "); p = hx(p, c->Rcx, 16); p = put(p, " rdx "); p = hx(p, c->Rdx, 16);
    p = put(p, "\r\n  rsi "); p = hx(p, c->Rsi, 16); p = put(p, " rdi "); p = hx(p, c->Rdi, 16);
    p = put(p, " rbp "); p = hx(p, c->Rbp, 16); p = put(p, " rsp "); p = hx(p, c->Rsp, 16);
    p = put(p, "\r\n  r8  "); p = hx(p, c->R8, 16); p = put(p, " r9  "); p = hx(p, c->R9, 16);
    p = put(p, " r10 "); p = hx(p, c->R10, 16); p = put(p, " r11 "); p = hx(p, c->R11, 16);
    p = put(p, "\r\n  r12 "); p = hx(p, c->R12, 16); p = put(p, " r13 "); p = hx(p, c->R13, 16);
    p = put(p, " r14 "); p = hx(p, c->R14, 16); p = put(p, " r15 "); p = hx(p, c->R15, 16);
    p = put(p, "\r\n  stack:");
    /* Return-address candidates: qwords on the stack that point into the exe image. */
    uint64_t *sp = (uint64_t *)c->Rsp;
    int found = 0;
    MEMORY_BASIC_INFORMATION mbi;
    if (VirtualQuery(sp, &mbi, sizeof(mbi))) {
        uint8_t *end = (uint8_t *)mbi.BaseAddress + mbi.RegionSize;
        for (int i = 0; i < 512 && found < 16 && (uint8_t *)(sp + i + 1) <= end; i++) {
            uint64_t v = sp[i];
            if (g_base && v > (uint64_t)g_base + 0x1000 && v < (uint64_t)g_base + 0x1a000000ull) {
                p = put(p, " ");
                p = put_addr(p, v);
                found++;
            }
        }
    }
    p = put(p, "\r\n");
    trace_write(buf, (DWORD)(p - buf));
    return EXCEPTION_CONTINUE_SEARCH;
}

static void trace_marker(const char *s)
{
    char buf[256];
    char *p = buf;
    p = put(p, "pid ");
    p = hx(p, GetCurrentProcessId(), 5);
    p = put(p, " ");
    p = put(p, s);
    p = put(p, "\r\n");
    trace_write(buf, (DWORD)(p - buf));
}
