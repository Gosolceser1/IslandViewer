/* Generic compiled-enum extension: new char* table near the image, repoint every access site,
 * widen every bound. All sites are checked against the shipped bytes first; a mismatch on any
 * site skips the whole enum and is logged (no partial patch).
 * Evidence for every RVA below: Ghidra project ghproj (Anno1800.exe SHA-256 c323fd6b...),
 * site listing in docs/anno1800/modding/ENUM-EXTEND-2026-11-16.md. */
#define ENUM_SITE_RIP 1 /* LEA reg,[rip+disp32], 7 bytes, disp at +3 */
#define ENUM_SITE_IMG 2 /* [base+idx*8+disp32] with base = image base; rva = disp32 field */
#define ENUM_SITE_IMM8 3 /* imm8 of CMP; rva = imm byte; new value given */
#define ENUM_SITE_CAVE 4 /* [66|41] 83 /7 ib + Jcc (rel8 or 0F 8x rel32) at rva, len bytes;
                           rewritten as JMP cave: CMP with imm16/imm32, Jcc target, JMP back.
                           new_imm: 0 = loop bound (new_count), 1 = max index (new_count-1) */

typedef struct {
    int kind;
    uint32_t rva;      /* instruction start for RIP/IMM8-check, disp field for IMG */
    uint8_t len;       /* bytes to verify at rva */
    uint8_t expect[12];
    uint8_t imm_off;   /* IMM8: offset of the imm byte from rva */
    uint8_t new_imm;   /* IMM8: new bound */
} EnumSite;

typedef struct {
    const char *name;
    uint32_t table_rva;
    int old_count;
    int new_count;         /* 0x8000: values are u16 and read with MOVSX (0x142141a1b, 0x140e1d407) */
    int reserved_index;    /* -1, or an index kept as a placeholder name */
    const char *reserved_name;
    int first_mod_number;  /* name of the first new slot after vanilla (e.g. 21 -> "Mod21") */
    const EnumSite *sites;
    int site_count;
} EnumPatch;

/* UniqueType: table 0x1452c29f0, 38 names. 0x142141a65 CMP DX,0x26 -> "count" (0x145064a58),
 * so index 38 is the engine's own sentinel and stays reserved with that name. */
static const EnumSite UNIQUE_SITES[] = {
    { ENUM_SITE_IMG, 0x207ded3, 8, {0x48,0x8b,0xb4,0xc6,0xf0,0x29,0x2c,0x05}, 0, 0 },   /* FUN_14207de10 reader */
    { ENUM_SITE_CAVE, 0x207df56, 10, {0x41,0x83,0xfc,0x26,0x0f,0x82,0x70,0xff,0xff,0xff}, 0, 0 }, /* CMP R12D,0x26 ; JC */
    { ENUM_SITE_RIP, 0x21419b2, 7, {0x4c,0x8d,0x35,0x37,0x10,0x18,0x03}, 0, 0 },        /* FUN_142141950 name->value */
    { ENUM_SITE_CAVE, 0x21419d5, 5, {0x83,0xfb,0x26,0x72,0xe6}, 0, 0 },                  /* CMP EBX,0x26 ; JC */
    { ENUM_SITE_RIP, 0x2141a1f, 7, {0x48,0x8d,0x05,0xca,0x0f,0x18,0x03}, 0, 0 },        /* FUN_142141a00 value->name */
    { ENUM_SITE_CAVE, 0x2141a15, 6, {0x66,0x83,0xfa,0x25,0x77,0x26}, 0, 1 },             /* CMP DX,0x25 ; JA */
    { ENUM_SITE_RIP, 0x0e1d414, 7, {0x48,0x8d,0x05,0xd5,0x55,0x4a,0x04}, 0, 0 },        /* FUN_140e1cb90 writer */
    { ENUM_SITE_CAVE, 0x0e1d40b, 6, {0x66,0x83,0xf8,0x25,0x77,0x3a}, 0, 1 },             /* CMP AX,0x25 ; JA */
};

/* SocketScopeRadiusOverlapCategory: table 0x1452c3db0, 26 names, one access site. */
static const EnumSite SSROC_SITES[] = {
    { ENUM_SITE_IMG, 0x22995b8, 8, {0x48,0x8b,0xb4,0xc1,0xb0,0x3d,0x2c,0x05}, 0, 0 },   /* FUN_1422990b0 reader */
    { ENUM_SITE_CAVE, 0x2299641, 10, {0x41,0x83,0xfc,0x1a,0x0f,0x82,0x6a,0xff,0xff,0xff}, 0, 0 }, /* CMP R12D,0x1a ; JC */
};

static const EnumPatch ENUM_PATCHES[] = {
    { "uniquetype", 0x52c29f0, 38, 0x7ffe, 38, "count", 21, UNIQUE_SITES, (int)(sizeof(UNIQUE_SITES) / sizeof(UNIQUE_SITES[0])) },
    { "socketscope", 0x52c3db0, 26, 0x8000, -1, NULL, 21, SSROC_SITES, (int)(sizeof(SSROC_SITES) / sizeof(SSROC_SITES[0])) },
};
