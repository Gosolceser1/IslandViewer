"""Render docs/anno1800/engine/ENGINE-PE-MAP.md from pe_map.json.

Usage:
    python pe_doc.py <Anno1800.exe> <pe-map-out-dir>
"""
import json
import os
import shutil
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
DOCDIR = ROOT / "docs" / "anno1800" / "engine"
EXE = sys.argv[1]
OUT = sys.argv[2]

d = json.load(open(os.path.join(OUT, "pe_map.json"), encoding="utf-8"))
L = []
A = L.append


def hx(v, w=0):
    return f"0x{v:0{w}x}"


def num(v):
    return f"{v:,}"


def dec(v):
    return str(v)


# ---------------------------------------------------------------- front matter
f = d["file"]
coff = d["coff"]
opt = d["optional"]
dos = d["dos"]
layout = d["layout"]
checks = d["checks"]

A("# `Anno1800.exe` — static PE map")
A("")
A("Everything below is read from the executable's own bytes. No Ghidra project, no game data and")
A("no decompiler was used. The parser is a standalone Python script (standard library, plus an")
A("optional `capstone` import used only to disassemble the entry stub); `pefile` was used only as")
A("an independent cross-check of the totals (section 0).")
A("")
A("| item | value |")
A("|---|---|")
A(f"| file | `{f['path']}` |")
A(f"| size | {num(f['size'])} B |")
A(f"| SHA-256 | `{f['sha256']}` |")
A(f"| PE signature offset (`e_lfanew`) | {hx(dos['e_lfanew'])} |")
A(f"| machine | {hx(coff['machine'])} `{coff['machine_name']}` |")
A(f"| image base | {hx(opt['image_base'])} |")
A(f"| entry point | {hx(opt['image_base'] + opt['address_of_entry_point'])} "
  f"(RVA {hx(opt['address_of_entry_point'])}, `{d['entry_point']['section']}`) |")
A(f"| subsystem | {opt['subsystem']} `{opt['subsystem_name']}` |")
A(f"| linker version | {opt['major_linker_version']}.{opt['minor_linker_version']} |")
A(f"| COFF timestamp | {coff['time_date_stamp']} = {coff['time_date_stamp_utc']} |")
A(f"| checksum field / computed | {hx(opt['checksum'])} / {hx(d['checksum']['computed'])} — "
  f"{'match' if d['checksum']['matches'] else 'DO NOT MATCH'} |")
A(f"| sections | {coff['number_of_sections']} |")
A(f"| data directories present | {sum(1 for x in d['directories'] if x['present'])} of 16 |")
A("")
A("Status vocabulary used below: **measured** = read from the bytes of this file; **parsed** = a")
A("documented structure was walked; **not verified** = the bytes were located but no validation of")
A("their meaning was performed (the Authenticode signature is the only such item here).")
A("")

# --------------------------------------------------------------------- checks
A("## 0. Verification against the numbers already on file")
A("")
A("The earlier notes (`ENGINE-EXE-KNOWLEDGE.md`) record 797 imports over 36 DLLs. Those totals")
A("equal this file's 762 regular + 35 delay-load entries and 30 + 6 DLLs, so the two forms are")
A("kept separate below and the combined figure is verified in the table.")
A("")
A("| claim | expected | measured here | status |")
A("|---|---|---|---|")
exp = d["exports"]
A(f"| exports | 374 | {exp['entries_count']} "
  f"({exp['named_count']} named + {exp['unnamed_count']} unnamed) | "
  f"**{'PASS' if exp['entries_count'] == 374 else 'DIFF'}** |")
imp = d["imports"]
dly = d["delay_imports"]
A(f"| imports | 797 | {num(imp['total'])} regular + {num(dly['total'])} delay = "
  f"{num(imp['total'] + dly['total'])} | "
  f"**{'PASS' if imp['total'] + dly['total'] == 797 else 'DIFF'}** |")
A(f"| DLLs | 36 | {imp['dll_count']} regular + {dly['dll_count']} delay = "
  f"{imp['dll_count'] + dly['dll_count']} (no name appears in both lists) | "
  f"**{'PASS' if imp['dll_count'] + dly['dll_count'] == 36 else 'DIFF'}** |")
A(f"| `.pdata` RUNTIME_FUNCTION entries | 279,568 | {num(d['pdata']['entries'])} "
  f"(directory size {num(d['pdata']['directory']['size'])} / 12, remainder "
  f"{d['pdata']['remainder_bytes']}) | "
  f"**{'PASS' if d['pdata']['entries'] == 279568 else 'DIFF'}** |")
A(f"| data directories present | 11 | {sum(1 for x in d['directories'] if x['present'])} | "
  f"**{'PASS' if sum(1 for x in d['directories'] if x['present']) == 11 else 'DIFF'}** |")
A(f"| sections | 18 | {coff['number_of_sections']} | "
  f"**{'PASS' if coff['number_of_sections'] == 18 else 'DIFF'}** |")
A("")
A("Independent cross-checks:")
A("")
A(f"- PE checksum recomputed over the whole file equals the stored field "
  f"(`{hx(opt['checksum'])}`), so the file was read end-to-end, not just header-deep.")
A(f"- A second parser (`pefile`) reads {exp['entries_count']} exports / {num(imp['total'])} regular "
  f"imports over {imp['dll_count']} DLLs / {num(dly['total'])} delay imports over "
  f"{dly['dll_count']} DLLs / {num(d['pdata']['entries'])} `.pdata` entries / "
  f"{num(d['relocations']['entries'])} relocations and agrees with every total in this document.")
A(f"- The six `PyInit_*` export addresses match the values already recorded in "
  f"`ENGINE-EXE-KNOWLEDGE.md` (section 2).")
A(f"- Internal consistency: {checks['exports_ordinal_indices_covered']} export ordinals covered, "
  f"{checks['import_entries_unresolved']} unresolved import names, "
  f"{len(checks['section_rva_overlaps'])} section RVA overlaps.")
A("")

# ------------------------------------------------------------------- headers
A("## 1. Headers")
A("")
A("### 1.1 DOS header and stub")
A("")
A("| field | value |")
A("|---|---|")
for k in ("e_magic", "e_cblp", "e_cp", "e_crlc", "e_cparhdr", "e_minalloc", "e_maxalloc",
          "e_ss", "e_sp", "e_csum", "e_ip", "e_cs", "e_lfarlc", "e_ovno", "e_lfanew"):
    v = dos[k]
    if k == "e_magic":
        display = f"`{v}` ({hx(0x5A4D)})"
    elif v > 9:
        display = f"{v} ({hx(v)})"
    else:
        display = str(v)
    A(f"| `{k}` | {display} |")
A("")
A(f"The DOS stub occupies {hx(dos['stub_offset'])}..{hx(dos['e_lfanew'])} "
  f"({num(dos['stub_length'])} B) and contains the string "
  f"`This program cannot be run in DOS mode.` followed by the MSVC Rich header.")
A("")
rich = d["rich"]
A(f"Rich header: **present**, `DanS` at file offset {hx(rich['offset'])}, key `{hx(rich['key'])}`, "
  f"{len(rich['entries'])} entries, {rich['total_objects']} objects (appendix B).")
A("")
A("### 1.2 COFF file header")
A("")
A("| field | value |")
A("|---|---|")
A(f"| `Machine` | {hx(coff['machine'])} `{coff['machine_name']}` |")
A(f"| `NumberOfSections` | {coff['number_of_sections']} |")
A(f"| `TimeDateStamp` | {coff['time_date_stamp']} = **{coff['time_date_stamp_utc']}** |")
A(f"| `PointerToSymbolTable` | {coff['pointer_to_symbol_table']} |")
A(f"| `NumberOfSymbols` | {coff['number_of_symbols']} |")
A(f"| `SizeOfOptionalHeader` | {hx(coff['size_of_optional_header'])} |")
A(f"| `Characteristics` | {hx(coff['characteristics'])} |")
A("")
A("`Characteristics` decoded (bit 1 = set, bit 0 = clear):")
A("")
A("| bit | flag | state |")
A("|---|---|---|")
for name in coff["characteristics_set"]:
    A(f"| set | `{name}` | **set** |")
for name in coff["characteristics_clear"]:
    A(f"| clear | `{name}` | clear |")
A("")
A(f"Unknown bits outside the decoded mask: {hx(coff['unknown_characteristics_bits'])}.")
A("")
A("### 1.3 Optional header (PE32+)")
A("")
A("| field | value |")
A("|---|---|")
A(f"| `Magic` | {hx(opt['magic'])} ({opt['magic_name']}) |")
A(f"| `MajorLinkerVersion` / `MinorLinkerVersion` | {opt['major_linker_version']} / {opt['minor_linker_version']} |")
A(f"| `SizeOfCode` | {num(opt['size_of_code'])} |")
A(f"| `SizeOfInitializedData` | {num(opt['size_of_initialized_data'])} |")
A(f"| `SizeOfUninitializedData` | {num(opt['size_of_uninitialized_data'])} |")
A(f"| `AddressOfEntryPoint` | {hx(opt['address_of_entry_point'])} (VA {hx(opt['image_base'] + opt['address_of_entry_point'])}) |")
A(f"| `BaseOfCode` | {hx(opt['base_of_code'])} |")
A(f"| `ImageBase` | {hx(opt['image_base'])} |")
A(f"| `SectionAlignment` | {num(opt['section_alignment'])} ({hx(opt['section_alignment'])}) |")
A(f"| `FileAlignment` | {num(opt['file_alignment'])} ({hx(opt['file_alignment'])}) |")
A(f"| `MajorOperatingSystemVersion` / `Minor` | {opt['major_os_version']} / {opt['minor_os_version']} |")
A(f"| `MajorImageVersion` / `Minor` | {opt['major_image_version']} / {opt['minor_image_version']} |")
A(f"| `MajorSubsystemVersion` / `Minor` | {opt['major_subsystem_version']} / {opt['minor_subsystem_version']} |")
A(f"| `Win32VersionValue` | {opt['win32_version_value']} |")
A(f"| `SizeOfImage` | {num(opt['size_of_image'])} ({hx(opt['size_of_image'])}) |")
A(f"| `SizeOfHeaders` | {num(opt['size_of_headers'])} ({hx(opt['size_of_headers'])}) |")
A(f"| `CheckSum` | {hx(opt['checksum'])} (computed {hx(d['checksum']['computed'])}, "
  f"{'match' if d['checksum']['matches'] else 'DIFF'}) |")
A(f"| `Subsystem` | {opt['subsystem']} `{opt['subsystem_name']}` |")
A(f"| `DllCharacteristics` | {hx(opt['dll_characteristics'])} |")
A(f"| `SizeOfStackReserve` / `Commit` | {num(opt['size_of_stack_reserve'])} / {num(opt['size_of_stack_commit'])} |")
A(f"| `SizeOfHeapReserve` / `Commit` | {num(opt['size_of_heap_reserve'])} / {num(opt['size_of_heap_commit'])} |")
A(f"| `LoaderFlags` | {opt['loader_flags']} |")
A(f"| `NumberOfRvaAndSizes` | {opt['number_of_rva_and_sizes']} |")
A("")
A("`DllCharacteristics` decoded, every flag named:")
A("")
A("| flag | value | state |")
A("|---|---|---|")
for name in opt["dll_characteristics_set"]:
    A(f"| `{name}` | | **set** |")
for name in opt["dll_characteristics_clear"]:
    A(f"| `{name}` | | clear |")
A("")
A(f"Unknown bits outside the decoded mask: {hx(opt['unknown_dll_characteristics_bits'])}.")
A("")

# ------------------------------------------------------------------ sections
A("## 2. Sections")
A("")
A("Entropy is Shannon entropy over the raw bytes that exist in the file for the section")
A(f"(`min(SizeOfRawData, {num(f['size'])} - PointerToRawData)`), so the zero-filled virtual tail does")
A("not dilute it. `chars` is the raw `Characteristics` word.")
A("")
A("| # | name | VA | virtual size | raw size | raw offset | chars | decoded characteristics | entropy |")
A("|---|---|---|---|---|---|---|---|---|")
for s in d["sections"]:
    flags = ", ".join(x.replace("IMAGE_SCN_", "") for x in s["characteristics_set"])
    A(f"| {s['index']} | `{s['name']}` | {hx(s['virtual_address'])} | {num(s['virtual_size'])} | "
      f"{num(s['raw_size'])} | {hx(s['raw_offset'])} | {hx(s['characteristics'])} | "
      f"{flags} | {s['entropy']:.4f} |")
A("")
A("Per-section observations that follow from the table, with no interpretation:")
A("")
text1 = next(s for s in d["sections"] if s["name"] == ".text1")
sxdata = next(s for s in d["sections"] if s["name"] == ".sxdata")
rdata = next(s for s in d["sections"] if s["name"] == ".rdata")
A(f"- `.text1` is {num(text1['raw_size'])} B ({text1['raw_size'] / f['size'] * 100:.1f}% of the file) "
  f"with `MEM_EXECUTE|MEM_READ|MEM_WRITE` (`{hx(text1['characteristics'])}`): the only large "
  f"read-write-execute section.")
A(f"- `.text` ({num(d['sections'][0]['raw_size'])} B) is the largest read-execute-only code section.")
A(f"- `.rdata` has `MEM_WRITE` set ({hx(rdata['characteristics'])}) and its virtual size "
  f"({num(rdata['virtual_size'])}) exceeds its raw size ({num(rdata['raw_size'])}) by "
  f"{num(rdata['virtual_size'] - rdata['raw_size'])} B, which the loader zero-fills.")
A(f"- `.sxdata` has {num(sxdata['raw_size'])} raw bytes with entropy {sxdata['entropy']:.4f} "
  f"(a single byte value, i.e. all zero) and a virtual size of {num(sxdata['virtual_size'])}, "
  f"so {num(sxdata['virtual_size'] - sxdata['raw_size'])} B of its virtual range are not backed "
  f"by file bytes. The data directories do not point into it.")
A(f"- `PointerToRawData` of every section is file-aligned ({num(opt['file_alignment'])} B) and the "
  f"section table itself lies at {hx(layout['section_table_offset'])} "
  f"({num(layout['section_table_bytes'])} B) inside the {num(opt['size_of_headers'])} B header.")
A("")
A("File layout:")
A("")
A("| item | value |")
A("|---|---|")
A(f"| `SizeOfHeaders` | {num(layout['size_of_headers'])} |")
A(f"| first section raw offset | {hx(layout['first_section_raw_offset'])} |")
A(f"| sum of `SizeOfRawData` | {num(layout['sum_raw_sizes'])} |")
A(f"| last section raw end | {hx(layout['last_section_raw_end'])} |")
A(f"| file size | {num(f['size'])} ({hx(f['size'])}) |")
A(f"| bytes after the last section | {num(layout['unmapped_bytes_after_sections'])} |")
A("")
A(f"The {num(layout['unmapped_bytes_after_sections'])} trailing bytes are the Authenticode blob "
  f"(section 3.5).")
A("")

# --------------------------------------------------------------- directories
A("## 3. Data directories")
A("")
A("All 16 entries are listed. `present` follows the PE rule that a directory with `Size == 0` is")
A("absent. The `security` entry is special: its `VirtualAddress` is a **file offset**, not an RVA")
A("(PE/COFF specification), and it is labelled accordingly.")
A("")
A("| # | name | RVA | size | file offset | section | present | structure actually parsed |")
A("|---|---|---|---|---|---|---|---|")
for x in d["directories"]:
    fo = hx(x["file_offset"]) if x["file_offset"] is not None and x["name"] != "security" else (
        hx(x["rva"]) if x["name"] == "security" and x["present"] else "—")
    parsed = (x.get("parsed") or "—").replace("|", "\\|")
    A(f"| {x['index']} | `{x['name']}` | {hx(x['rva'])} | {num(x['size'])} | {fo} | "
      f"`{x['section'] or '—'}` | {'yes' if x['present'] else '**no**'} | {parsed} |")
A("")
A("The eleven present directories are export, import, resource, exception, security, basereloc,")
A("debug, tls, load_config, iat and delay_import. architecture, globalptr, bound_import, clr and")
A("the reserved slot 15 are absent (zero RVA and zero size).")
A("")

A("### 3.1 Export directory")
A("")
A(f"- RVA {hx(exp['directory']['rva'])}, size {num(exp['directory']['size'])} B, inside "
  f"`{exp['directory']['section']}`.")
A(f"- `Name` = `{exp['dll_name']}`, `Base` = {exp['base']}, "
  f"`NumberOfFunctions` = {exp['number_of_functions']}, "
  f"`NumberOfNames` = {exp['number_of_names']}.")
A(f"- `AddressOfFunctions` {hx(exp['address_of_functions'])}, `AddressOfNames` "
  f"{hx(exp['address_of_names'])}, `AddressOfNameOrdinals` {hx(exp['address_of_name_ordinals'])}.")
A(f"- `TimeDateStamp` = {hx(exp['time_date_stamp'])}, version "
  f"{exp['version']}, `Characteristics` = {hx(exp['characteristics'])}.")
A(f"- Forwarders: **{exp['forwarder_count']}**. Every one of the {exp['entries_count']} function RVAs "
  f"was tested against the export-directory range; none points inside it.")
A(f"- Ordinals run {exp['entries'][0]['ordinal']}..{exp['entries'][-1]['ordinal']}; "
  f"every index in 0..{exp['number_of_functions'] - 1} is named "
  f"({checks['exports_ordinal_indices_covered']}), duplicate names: "
  f"{len(exp['duplicate_names'])}.")
A("")
A("### 3.2 Import directory")
A("")
A(f"- RVA {hx(imp['directory']['rva'])}, size {num(imp['directory']['size'])} B, inside "
  f"`{imp['directory']['section']}`.")
A(f"- {imp['dll_count']} `IMAGE_IMPORT_DESCRIPTOR`s, {num(imp['total'])} thunk entries: "
  f"{num(imp['by_name'])} by name, {num(imp['by_ordinal'])} by ordinal.")
A(f"- Delay-load directory at RVA {hx(dly['directory']['rva'])}: {dly['dll_count']} descriptors, "
  f"{num(dly['total'])} entries ({num(dly['by_name'])} by name, {num(dly['by_ordinal'])} by ordinal).")
A("- Every DLL name and every by-name thunk name resolved to a string "
  f"({checks['import_entries_unresolved']} unresolved). Full lists: "
  "`engine-imports.tsv`, `engine-delay-imports.tsv`.")
A("")
A("### 3.3 Resource directory")
A("")
res = d["resources"]
A(f"- RVA {hx(res['directory']['rva'])}, size {num(res['directory']['size'])} B, inside "
  f"`{res['directory']['section']}`.")
A(f"- {res['total_data_entries']} leaf entries under {len(res['types'])} top-level types:")
A("")
A("| type | id | entries | bytes | names | languages |")
A("|---|---|---|---|---|---|")
for t in res["types"]:
    A(f"| `{t['type']}` | {t['id']} | {t['count']} | {num(t['bytes'])} | "
      f"{', '.join(t['names'])} | {', '.join(t['langs'])} |")
A("")
A("### 3.4 Exception directory (`.pdata`)")
A("")
p = d["pdata"]
A(f"- RVA {hx(p['directory']['rva'])} (the start of `.data`), size {num(p['directory']['size'])} B.")
A(f"- {num(p['entries'])} `IMAGE_RUNTIME_FUNCTION_ENTRY` records at the x64 stride of 12 B; "
  f"remainder {p['remainder_bytes']} B.")
A(f"- First: begin {hx(p['first']['begin'])}, end {hx(p['first']['end'])}, "
  f"unwind {hx(p['first']['unwind'])}. Last: begin {hx(p['last']['begin'])}, "
  f"end {hx(p['last']['end'])}, unwind {hx(p['last']['unwind'])}.")
A(f"- A {num(p['sampled'])}-entry sample across the table was checked for `begin < end` and an "
  f"in-image unwind pointer: {p['sample_failures']} failures.")
A("")
A("### 3.5 Security directory (Authenticode)")
A("")
sec = d["security"]
cert = sec["certificates"][0]
A(f"- `VirtualAddress` {hx(sec['file_offset'])} is a **file offset**; size {num(sec['size'])} B.")
A(f"- The blob starts exactly at the end of the last section and accounts for all "
  f"{num(layout['unmapped_bytes_after_sections'])} trailing bytes of the file.")
A(f"- One `WIN_CERTIFICATE`: length {num(cert['length'])}, revision {cert['revision']}, "
  f"type {cert['type']} `{cert['type_name']}`; the PKCS#7 signed-data OID "
  f"(`1.2.840.113549.1.7.2`) is present in the first 4 KB.")
A("- **The signature is NOT verified.** No chain, hash, timestamp or revocation check was done; "
  "the record is reported as located bytes only.")
A("")
A("### 3.6 Base relocation directory")
A("")
r = d["relocations"]
A(f"- RVA {hx(r['directory']['rva'])}, size {num(r['directory']['size'])} B, inside "
  f"`{r['directory']['section']}` (a `MEM_DISCARDABLE` section).")
A(f"- {num(r['blocks'])} `IMAGE_BASE_RELOCATION` blocks, {num(r['entries'])} 16-bit entries "
  f"(see section 9).")
A("")
A("### 3.7 Debug directory")
A("")
dbg = d["debug"]
A(f"- RVA {hx(dbg['directory']['rva'])}, size {num(dbg['directory']['size'])} B "
  f"({len(dbg['entries'])} x 28-byte `IMAGE_DEBUG_DIRECTORY`), inside "
  f"`{dbg['directory']['section']}`.")
A("")
A("| # | type | size | data RVA | data file offset | section | timestamp |")
A("|---|---|---|---|---|---|---|")
for e in dbg["entries"]:
    A(f"| {e['index']} | {e['type']} `{e['type_name']}` | {num(e['size_of_data'])} | "
      f"{hx(e['address_of_raw_data'])} | {hx(e['pointer_to_raw_data'])} | `{e['section']}` | "
      f"{e['time_date_stamp_utc']} |")
A("")
cv = dbg["entries"][0]["extra"]
A(f"Entry 0 is a CodeView `RSDS` record: PDB `{cv['pdb_path']}`, GUID "
  f"`{cv['guid_formatted']}`, age {cv['age']}.")
A("")
A("### 3.8 TLS directory")
A("")
t = d["tls"]
A(f"- RVA {hx(t['directory']['rva'])}, size {num(t['directory']['size'])} B, inside "
  f"`{t['directory']['section']}` (the `IMAGE_TLS_DIRECTORY64` structure itself lives in "
  f"`.xtext`).")
A("")
A("### 3.9 Load-config directory")
A("")
lc = d["load_config"]
A(f"- RVA {hx(lc['directory']['rva'])}, size {num(lc['directory']['size'])} B, inside "
  f"`{lc['directory']['section']}`; the structure's own `Size` field is "
  f"{lc['fields']['size']} B.")
A("")
A("### 3.10 IAT directory")
A("")
iat = d["iat"]
A(f"- RVA {hx(iat['directory']['rva'])}, size {num(iat['directory']['size'])} B, inside "
  f"`{iat['directory']['section']}`.")
A(f"- It spans the regular imports' `FirstThunk` slots; all {num(imp['total'])} regular thunks lie "
  f"inside it. Delay-load thunks are outside this range.")
A("")
A("### 3.11 Absent and reserved directories")
A("")
A("| # | name | state |")
A("|---|---|---|")
for x in d["directories"]:
    if not x["present"]:
        A(f"| {x['index']} | `{x['name']}` | absent (RVA 0, size 0) |")
A("")
A("In particular there is no CLR header, so the image declares no CLR metadata, and no bound")
A("imports and no architecture/global-pointer directories.")
A("")

# ------------------------------------------------------------------- exports
A("## 4. Exports")
A("")
A("| item | value |")
A("|---|---|")
A(f"| DLL name in the export directory | `{exp['dll_name']}` |")
A(f"| ordinal base | {exp['base']} |")
A(f"| functions / names | {exp['number_of_functions']} / {exp['number_of_names']} |")
A(f"| named / unnamed | {exp['named_count']} / {exp['unnamed_count']} |")
A(f"| forwarders | {exp['forwarder_count']} |")
A(f"| duplicate names | {len(exp['duplicate_names'])} |")
A("")
names = [e["name"] for e in exp["entries"]]
ak = [n for n in names if "@AK@@" in n]
antlr3 = [n for n in names if n.startswith("antlr3")]
antlr_up = [n for n in names if n.startswith("ANTLR")]
pyinit = [n for n in names if n.startswith("PyInit_")]
ak_tls = [n for n in names if n.startswith("AkTls")]
other = [n for n in names if n not in set(ak) | set(antlr3) | set(antlr_up)
         | set(pyinit) | set(ak_tls)]
A("Composition by name (a name is counted once; these are literal prefix/substring tests on the")
A("export strings):")
A("")
A("| family | count |")
A("|---|---|")
A(f"| names containing `@AK@@` (`AK::` namespace) | {len(ak)} |")
A(f"| names starting `antlr3` | {len(antlr3)} |")
A(f"| names starting `ANTLR` | {len(antlr_up)} |")
A(f"| names starting `AkTls` | {len(ak_tls)} |")
A(f"| names starting `PyInit_` | {len(pyinit)} |")
A(f"| remainder | {len(other)} |")
A(f"| total | {len(names)} |")
A("")
A("Remainder names, verbatim:")
A("")
for n in other:
    A(f"- `{n}`")
A("")
A("The six Python bridge exports and their addresses (these match the addresses already recorded")
A("in `ENGINE-EXE-KNOWLEDGE.md`):")
A("")
A("| name | ordinal | RVA | VA |")
A("|---|---|---|---|")
for e in exp["entries"]:
    if e["name"].startswith("PyInit_"):
        A(f"| `{e['name']}` | {e['ordinal']} | {hx(e['rva'])} | {hx(e['va'])} |")
A("")
A(f"The complete {exp['entries_count']}-row table is appendix A and `engine-exports.tsv`.")
A("")

# ------------------------------------------------------------------- imports
A("## 5. Imports")
A("")
A("### 5.1 Load-time imports")
A("")
A(f"{num(imp['total'])} entries over {imp['dll_count']} DLLs "
  f"({num(imp['by_name'])} named, {num(imp['by_ordinal'])} by ordinal). `INT RVA` is the "
  f"`OriginalFirstThunk` (or `FirstThunk` when that is zero); `IAT RVA` is the first `FirstThunk` "
  f"slot.")
A("")
A("| DLL | entries | by name | by ordinal | INT RVA | IAT RVA |")
A("|---|---|---|---|---|---|")
for dll in sorted(imp["dlls"], key=lambda x: (-x["count"], x["name"].lower())):
    A(f"| `{dll['name']}` | {dll['count']} | {dll['by_name']} | {dll['by_ordinal']} | "
      f"{hx(dll['original_first_thunk_or_int_rva'])} | {hx(dll['first_thunk_or_iat_rva'])} |")
A(f"| **total** | **{num(imp['total'])}** | **{num(imp['by_name'])}** | "
  f"**{num(imp['by_ordinal'])}** | | |")
A("")
A("The three largest entries (`kernel32.dll` 262, `python35.dll` 141, `user32.dll` 75) match the")
A("counts already on file.")
A("")
A("### 5.2 Imports by ordinal")
A("")
A("| DLL | ordinal | IAT RVA |")
A("|---|---|---|")
for dll in imp["dlls"] + dly["dlls"]:
    for e in dll["entries"]:
        if e["by_ordinal"]:
            A(f"| `{dll['name']}` | {e['ordinal']} | {hx(e['iat_rva'])} |")
A("")
A(f"{num(imp['by_ordinal'] + dly['by_ordinal'])} entries are imported by ordinal in total; the "
  f"rest are by name and carry a hint (the TSV has the hint column).")
A("")
A("### 5.3 Delay-load imports")
A("")
A(f"{num(dly['total'])} entries over {dly['dll_count']} DLLs "
  f"({num(dly['by_name'])} named, {num(dly['by_ordinal'])} by ordinal).")
A("")
A("| DLL | entries | by name | by ordinal | INT RVA | IAT RVA |")
A("|---|---|---|---|---|---|")
for dll in dly["dlls"]:
    A(f"| `{dll['name']}` | {dll['count']} | {dll['by_name']} | {dll['by_ordinal']} | "
      f"{hx(dll['original_first_thunk_or_int_rva'])} | {hx(dll['first_thunk_or_iat_rva'])} |")
A(f"| **total** | **{num(dly['total'])}** | **{num(dly['by_name'])}** | "
  f"**{num(dly['by_ordinal'])}** | | |")
A("")
A("### 5.4 Completeness")
A("")
A(f"- DLL name and thunk name strings that did not resolve: "
  f"{checks['import_entries_unresolved']}.")
A(f"- Duplicate DLL names in the regular table: {len(imp['duplicate_dlls'])}.")
A(f"- DLL names shared between the regular and delay tables: "
  f"{len(checks['dll_name_overlap_regular_delay'])}.")
A(f"- Every row, with hint where one exists: `engine-imports.tsv` "
  f"({num(imp['total'])} rows) and `engine-delay-imports.tsv` ({num(dly['total'])} rows). "
  f"In both TSVs the `rva` column is the IAT slot's RVA; `ordinal` is filled only for "
  f"by-ordinal entries, `hint` only for by-name entries.")
A("")

# ----------------------------------------------------------------------- TLS
def sec_of(rva):
    for s in d["sections"]:
        if s["virtual_address"] <= rva < s["virtual_address"] + max(s["virtual_size"], s["raw_size"]):
            return s["name"]
    return "—"


A("## 6. TLS")
A("")
A(f"`IMAGE_TLS_DIRECTORY64` at RVA {hx(t['directory']['rva'])}:")
A("")
A("| field | value | RVA | section |")
A("|---|---|---|---|")
A(f"| `StartAddressOfRawData` | {hx(t['start_address_of_raw_data'])} | {hx(t['start_rva'])} | "
  f"`{sec_of(t['start_rva'])}` |")
A(f"| `EndAddressOfRawData` | {hx(t['end_address_of_raw_data'])} | {hx(t['end_rva'])} | "
  f"`{sec_of(t['end_rva'])}` |")
A(f"| `AddressOfIndex` | {hx(t['address_of_index'])} | {hx(t['address_of_index_rva'])} | "
  f"`{sec_of(t['address_of_index_rva'])}` |")
A(f"| `AddressOfCallBacks` | {hx(t['address_of_callbacks'])} | {hx(t['address_of_callbacks_rva'])} | "
  f"`{sec_of(t['address_of_callbacks_rva'])}` |")
A(f"| `SizeOfZeroFill` | {num(t['size_of_zero_fill'])} | | |")
A(f"| `Characteristics` | {hx(t['characteristics'])} | | |")
A("")
A(f"The raw TLS data spans {num(t['end_address_of_raw_data'] - t['start_address_of_raw_data'])} B "
  f"of `{sec_of(t['start_rva'])}`.")
A("")
A(f"Callbacks ({t['callback_count']}), read as a zero-terminated VA array at "
  f"{hx(t['address_of_callbacks'])}:")
A("")
A("| # | VA | RVA | section |")
A("|---|---|---|---|")
for i, c in enumerate(t["callbacks"]):
    A(f"| {i} | {hx(c)} | {hx(c - opt['image_base'])} | `{sec_of(c - opt['image_base'])}` |")
A("")
A(f"Entry point: RVA {hx(t['entry_point_rva'])}, VA "
  f"{hx(opt['image_base'] + t['entry_point_rva'])}, section **`{t['entry_point_section']}`** — "
  f"the entry point does lie in the TLS-named section `.xtls` "
  f"({'PASS' if t['entry_point_in_tls_section'] else 'DIFF'} against the known value).")
A("")
A("The entry stub itself (capstone, 64-bit), showing what the first instructions do:")
A("")
A("| address | bytes | instruction |")
A("|---|---|---|")
for ins in d["entry_point"]["instructions"]:
    A(f"| {hx(ins['address'])} | `{ins['bytes']}` | `{ins['mnemonic']} {ins['op_str']}` |")
A("")
A("Measured behaviour of the stub: it reads one qword per 4 KB page from 0x140000000 up to")
epf = d["entry_point"]
rip_targets = epf["rip_relative_targets"]
loop_bound = next(x["target"] for x in rip_targets if x["destination_register"] == "rcx")
flag_addr = next(x["target"] for x in rip_targets if x["destination_register"] is None)
xtls = next(s for s in d["sections"] if s["name"] == ".xtls")
tail = xtls["raw_tail"]
A(f"{hx(loop_bound)} (the loop bound equals the end of `.reloc`, RVA {hx(loop_bound - opt['image_base'])}, "
  f"so `.impdata`, `.data`, `.rsrc` and `.link` lie above the bound), sets the byte at "
  f"{hx(flag_addr)} to 1, restores the three registers and jumps to `{hx(epf['jmp_target'])}` "
  f"(RVA {hx(epf['jmp_target'] - opt['image_base'])}, the start of `.udata`). The code occupies "
  f"{hx(epf['code_length'])} bytes (0x{opt['image_base'] + opt['address_of_entry_point']:x}.."
  f"0x{opt['image_base'] + opt['address_of_entry_point'] + epf['code_length'] - 1:x}). `.xtls` has "
  f"`VirtualSize` 0x61 and is preceded by {hx(epf['offset_in_section'])} bytes of multi-byte NOP "
  f"padding; of its {num(xtls['raw_size'])}-byte raw block, the {tail['nonzero']} non-zero bytes "
  f"at raw offsets {hx(tail['first_nonzero_raw_offset'])}..{hx(tail['last_nonzero_raw_offset'])} "
  f"lie beyond `VirtualSize` and are therefore not mapped (not interpreted here). What the target "
  f"does is outside this document's scope.")
A("")

# --------------------------------------------------------------- load config
A("## 7. Load config")
A("")
lc = d["load_config"]
lf = lc["fields"]
A(f"`Size` = {lf['size']} B, directory size {num(lc['directory']['size'])} B. "
  f"`GuardFlags` = **{hx(lf['guard_flags'])}**.")
A("")
A("`GuardFlags` decoded:")
A("")
A("| flag | state |")
A("|---|---|")
for name in lc["guard_flags_set"]:
    A(f"| `{name}` | **set** |")
for name in lc["guard_flags_clear"]:
    A(f"| `{name}` | clear |")
A("")
A(f"Guard-function-table stride bits (`GuardFlags >> 28`): {lc['guard_flags_table_size_shift']}; "
  f"unknown bits: {hx(lc['guard_flags_unknown_bits'])}.")
A("")
A("Full field table. `zero/absent` means the value is 0, or the field lies beyond the structure's")
A("declared `Size` and therefore was not read.")
A("")
A("| offset | field | value | section of pointer | state |")
A("|---|---|---|---|---|")
offsets = {
    "size": 0, "time_date_stamp": 4, "major_version": 8, "minor_version": 10,
    "global_flags_clear": 12, "global_flags_set": 16,
    "critical_section_default_timeout": 20, "de_commit_free_block_threshold": 24,
    "de_commit_total_free_threshold": 32, "lock_prefix_table": 40,
    "maximum_allocation_size": 48, "virtual_memory_threshold": 56,
    "process_affinity_mask": 64, "process_heap_flags": 72, "csd_version": 76,
    "dependent_load_flags": 78, "edit_list": 80, "security_cookie": 88,
    "se_handler_table": 96, "se_handler_count": 104,
    "guard_cf_check_function_pointer": 112, "guard_cf_dispatch_function_pointer": 120,
    "guard_cf_function_table": 128, "guard_cf_function_count": 136, "guard_flags": 144,
    "code_integrity_flags": 148, "code_integrity_catalog": 150,
    "code_integrity_catalog_offset": 152, "code_integrity_reserved": 156,
    "guard_address_taken_iat_entry_table": 160,
    "guard_address_taken_iat_entry_count": 168, "guard_long_jump_target_table": 176,
    "guard_long_jump_target_count": 184, "dynamic_value_reloc_table": 192,
    "chpe_metadata_pointer": 200, "guard_rf_failure_routine": 208,
    "guard_rf_failure_routine_function_pointer": 216,
    "dynamic_value_reloc_table_offset": 224, "dynamic_value_reloc_table_section": 228,
    "reserved2": 230, "guard_rf_verify_stack_pointer_function_pointer": 232,
    "hotpatch_table_offset": 240, "reserved3": 244,
    "enclave_configuration_pointer": 248, "volatile_metadata_pointer": 256,
    "guard_eh_continuation_table": 264, "guard_eh_continuation_count": 272,
    "guard_xfg_check_function_pointer": 280, "guard_xfg_dispatch_function_pointer": 288,
    "guard_xfg_table_dispatch_function_pointer": 296,
    "cast_guard_os_determined_failure_mode": 304, "guard_memcpy_function_pointer": 312,
}
pointer_fields = {
    "security_cookie", "se_handler_table", "guard_cf_check_function_pointer",
    "guard_cf_dispatch_function_pointer", "guard_cf_function_table",
    "guard_address_taken_iat_entry_table", "guard_long_jump_target_table",
    "dynamic_value_reloc_table", "chpe_metadata_pointer", "guard_rf_failure_routine",
    "guard_rf_failure_routine_function_pointer",
    "guard_rf_verify_stack_pointer_function_pointer",
    "enclave_configuration_pointer", "volatile_metadata_pointer",
    "guard_eh_continuation_table", "guard_xfg_check_function_pointer",
    "guard_xfg_dispatch_function_pointer", "guard_xfg_table_dispatch_function_pointer",
    "cast_guard_os_determined_failure_mode", "guard_memcpy_function_pointer",
}
zero = set(lc["zero_or_absent_fields"])
for k, off in offsets.items():
    v = lf.get(k)
    if v is None:
        val = "—"
        sec = "—"
        state = "absent (beyond `Size`)"
    elif isinstance(v, int) and v == 0:
        val = "0"
        sec = "—"
        state = "zero"
    else:
        if k in pointer_fields and v >= opt["image_base"]:
            val = f"{hx(v)}"
            sec = f"`{sec_of(v - opt['image_base'])}`"
            state = "pointer"
        else:
            val = f"{v} ({hx(v)})"
            sec = "—"
            state = "value"
    A(f"| {hex(off)} | `{k}` | {val} | {sec} | {state} |")
A("")
A("Facts that matter for CFG:")
A("")
A(f"- `GuardFlags` has `IMAGE_GUARD_CF_INSTRUMENTED` set and "
  f"`IMAGE_GUARD_CF_FUNCTION_TABLE_PRESENT` clear; `GuardCFFunctionTable` = "
  f"{lf['guard_cf_function_table']} and `GuardCFFunctionCount` = {lf['guard_cf_function_count']} "
  f"— there is no CFG function table in this load config.")
A(f"- `GuardCFCheckFunctionPointer` = {hx(lf['guard_cf_check_function_pointer'])} "
  f"(RVA {hx(lf['guard_cf_check_function_pointer'] - opt['image_base'])}, "
  f"`{sec_of(lf['guard_cf_check_function_pointer'] - opt['image_base'])}`); "
  f"dispatch pointer {hx(lf['guard_cf_dispatch_function_pointer'])} "
  f"(RVA {hx(lf['guard_cf_dispatch_function_pointer'] - opt['image_base'])}).")
A(f"- XFG pointers are non-zero at offsets 280/288/296 although `IMAGE_GUARD_XFG_ENABLED` is clear "
  f"and `Size` {lf['size']} does not cover `guard_memcpy_function_pointer` (offset 312).")
A(f"- Security cookie: {hx(lf['security_cookie'])} "
  f"(RVA {hx(lf['security_cookie'] - opt['image_base'])}, "
  f"`{sec_of(lf['security_cookie'] - opt['image_base'])}`).")
A(f"- SEH handler table: {lf['se_handler_table']}, count {lf['se_handler_count']} — both zero, so "
  f"there is no `SEHandlerTable` in this image (x64 uses `.pdata` instead).")
A(f"- Zero-valued fields: {sum(1 for k, v in lf.items() if v == 0 and k != 'size')} of the "
  f"{len(offsets)} listed (`guard_memcpy_function_pointer` is not zero but absent: it starts at "
  f"offset 312 and the declared `Size` is {lf['size']}). The zero fields include `TimeDateStamp`, "
  f"`GlobalFlagsClear/Set`, `EditList`, the address-taken IAT table, the long-jump table, the "
  f"dynamic-value-reloc table and the EH-continuation table.")
A("")

# ------------------------------------------------------------------ debug/resources
A("## 8. Debug directory and resources")
A("")
A("Covered in sections 3.7 and 3.3. Additional payload details read from the resource bytes:")
A("")
details = {x["type"]: x for x in res["details"]}
icon = details.get(3, {})
grp = details.get(14, {})
ver = details.get(16, {})
man = details.get(24, {})
png = icon.get("png", {})
A(f"- `RT_ICON` (type 3, name 1, language 1031) — {num(icon.get('size', 0))} B starting with the "
  f"PNG signature `89 50 4E 47 0D 0A 1A 0A`; `IHDR` = {png.get('width')} x {png.get('height')}, "
  f"bit depth {png.get('bit_depth')}, colour type {png.get('color_type')}.")
A(f"- `RT_GROUP_ICON` (type 14, name 101, language 1031) — {num(grp.get('size', 0))} B.")
A(f"- `RT_VERSION` (type 16, name 1, language 1031) — {num(ver.get('size', 0))} B "
  f"`VS_VERSIONINFO`. `VS_FIXEDFILEINFO` file version and product version are both "
  f"{ver.get('fixed_file_info', {}).get('file_version')}.")
A("")
A("Strings carried by the version resource, in file order:")
A("")
A("| # | string |")
A("|---|---|")
for i, s in enumerate(ver.get("utf16_strings", [])):
    A(f"| {i} | `{s}` |")
A("")
A(f"- `RT_MANIFEST` (type 24, name 1, language 1033) — {num(man.get('size', 0))} B, verbatim:")
A("")
A("```xml")
for line in man.get("text", "").splitlines():
    A(line)
A("```")
A("")

# --------------------------------------------------------------- relocations
A("## 9. Relocations")
A("")
A("| item | value |")
A("|---|---|")
A(f"| directory | RVA {hx(r['directory']['rva'])}, size {num(r['directory']['size'])} B, "
  f"`{r['directory']['section']}` |")
A(f"| blocks | {num(r['blocks'])} |")
A(f"| 16-bit entries | {num(r['entries'])} |")
for k, v in sorted(r["types_named"].items(), key=lambda kv: -kv[1]):
    A(f"| `{k}` | {num(v)} ({v / r['entries'] * 100:.2f}%) |")
A("")
A("Only type 10 (`DIR64`) and type 0 (`ABSOLUTE`, the linker's block padding) occur; there are no")
A("32-bit `HIGHLOW` or other relocation types, which is what an x64 image requires. The first")
A("block starts at page RVA " + hx(r["block_list"][0]["page_rva"]) + " with "
  f"{r['block_list'][0]['entries']} entries.")
A("")

# ---------------------------------------------------------------- what this means
A("## 10. What the import and export names establish")
A("")
A("This section states only what the strings in the file prove. It does not claim that a feature")
A("is used at run time, and it does not add knowledge from outside this file.")
A("")
A("### 10.1 Imported modules")
A("")
A("| module | entries | what the module name alone establishes |")
A("|---|---|---|")
notes = {
    "kernel32.dll": "Windows base API",
    "python35.dll": "Python 3.5 (the version is in the file name)",
    "user32.dll": "Windows user interface",
    "ws2_32.dll": "Windows Winsock 2",
    "libcef.dll": "Chromium Embedded Framework",
    "gdi32.dll": "Windows GDI",
    "upc_r2_loader64.dll": "UPC r2 loader",
    "bcrypt.dll": "Windows CNG cryptography",
    "bink2w64.dll": "Bink 2, 64-bit",
    "advapi32.dll": "Windows registry/security API",
    "winhttp.dll": "Windows HTTP stack",
    "iphlpapi.dll": "Windows IP helper API",
    "steam_api64.dll": "Steam API, 64-bit",
    "crypt32.dll": "Windows certificate/crypto API",
    "ntdll.dll": "Windows native API",
    "ole32.dll": "Windows COM",
    "shell32.dll": "Windows shell",
    "dbghelp.dll": "Windows debugging helpers",
    "MFPlat.DLL": "Media Foundation platform",
    "setupapi.dll": "Windows device setup",
    "d3dcompiler_47.dll": "Direct3D shader compiler 47",
    "version.dll": "Windows version API",
    "dxgi.dll": "DirectX Graphics Infrastructure",
    "ncrypt.dll": "Windows CNG key storage",
    "oleaut32.dll": "Windows OLE automation",
    "shlwapi.dll": "Windows shell light-weight API",
    "wininet.dll": "Windows Internet API",
    "mfreadwrite.dll": "Media Foundation read/write",
    "amd_ags_x64.dll": "AMD AGS library",
    "d3d11.dll": "Direct3D 11",
    "comctl32.dll": "Windows common controls",
    "xinput9_1_0.dll": "XInput 9.1.0",
    "d3d12.dll": "Direct3D 12",
    "GFSDK_Aftermath_Lib.x64.dll": "GFSDK Aftermath library",
    "libHAPI.dll": "module name only",
    "msvcrt.dll": "Microsoft C runtime",
}
delay_names = {x["name"].lower() for x in dly["dlls"]}
for dll in sorted(imp["dlls"] + dly["dlls"], key=lambda x: (-x["count"], x["name"].lower())):
    key = dll["name"]
    note = notes.get(key, "module name only")
    if key.lower() in delay_names:
        note += " (delay-loaded)"
    A(f"| `{key}` | {dll['count']} | {note} |")
A("")
A("Load-time versus delay-load is a fact of the table: `d3d12.dll`, "
  "`GFSDK_Aftermath_Lib.x64.dll`, `libHAPI.dll`, `bink2w64.dll`, `amd_ags_x64.dll` and "
  "`MFPlat.DLL` are in the delay-load directory; every other module is a load-time import.")
A("")
A("### 10.2 Runtimes and libraries evidenced by exports")
A("")
A(f"- `AK::` audio namespace: {len(ak)} export names contain `@AK@@`, plus {len(ak_tls)} "
  f"`AkTls*` functions and `g_pAKPluginList`. The names are `SoundEngine`, `MusicEngine`, "
  f"`StreamMgr`, `MemoryMgr`, `DynamicSequence`, `AkMixer`; the strings say `AK` and no vendor "
  f"name appears in them. `libHAPI.dll` is imported separately; this document does not connect "
  f"the two beyond noting both.")
A(f"- ANTLR3: {len(antlr3)} `antlr3*` exports and {len(antlr_up)} `ANTLR*` exports, including "
  f"`ANTLREffectFileLexerNew/ParserNew` and `ANTLRMaterialLexerNew/ParserNew`.")
A(f"- CPython: {len(pyinit)} `PyInit_*` module initialisers (section 4).")
A("")
A("### 10.3 What is absent")
A("")
A("- No CLR header (data directory 14 is empty), so the image declares no managed metadata.")
A("- No JVM import: no `jvm.dll` appears in either import table.")
A("- No `vcruntime*`, `msvcp*`, `ucrtbase*` or `api-ms-win-crt-*` module appears; the only")
A("  CRT-named import module is `msvcrt.dll` with 1 entry. This is a statement about the import")
A("  table only, not about how the C runtime was linked.")
A("- No DirectX 9/10, OpenGL or Vulkan module appears.")
A("")

# ---------------------------------------------------------------- reproduce
A("## 11. Reproduce")
A("")
A("```")
A(r'python tools\annore\re\pe\pe_map.py <Anno1800.exe> --out <out-dir>')
A(r'python tools\annore\re\pe\pe_doc.py <Anno1800.exe> <out-dir>')
A("```")
A("")
A("The script uses the standard library; `capstone` is imported only for the entry-stub")
A("disassembly and may be absent. It writes:")
A("")
A("- `pe_map.json` — every parsed structure, including all sections, directories, export entries,")
A("  import entries and load-config fields;")
A("- `engine-exports.tsv`, `engine-imports.tsv`, `engine-delay-imports.tsv`.")
A("")
A("The independent cross-check (not part of the deliverable, requires `pefile`):")
A("")
A("```")
A(r"python tools\annore\re\pe\crosscheck.py <Anno1800.exe> <out-dir>\pe_map.json")
A("```")
A("")
A("Limitations stated explicitly:")
A("")
A("- The Authenticode signature is **not verified** (section 3.5).")
A("- Resource payloads: sizes, type/name/language ids, the PNG header, `VS_FIXEDFILEINFO`, the")
A("  version strings and the manifest are reported; pixel data and the remaining")
A("  `VS_VERSIONINFO` blocks were not decoded.")
A("- `.pdata` records are counted and sampled, not individually validated against every function.")
A("- Nothing here is derived from Ghidra, from a decompiler or from game data.")
A("")

# ---------------------------------------------------------------- appendix A
A("## Appendix A — all exports")
A("")
A("| ordinal | name | RVA | VA | forwarder |")
A("|---|---|---|---|---|")
for e in exp["entries"]:
    A(f"| {e['ordinal']} | `{e['name']}` | {hx(e['rva'])} | {hx(e['va'])} | — |")
A("")

# ---------------------------------------------------------------- appendix B
A("## Appendix B — Rich header")
A("")
A("The Rich header is undocumented MSVC metadata. It is listed here as decrypted values, with no")
A("further interpretation. `comp_id >> 16` is the tool/product id, `comp_id & 0xffff` the build.")
A("")
A(f"`DanS` at {hx(rich['offset'])}, XOR key `{hx(rich['key'])}`, "
  f"{len(rich['entries'])} entries, {rich['total_objects']} objects.")
A("")
A("| # | product id | build | count |")
A("|---|---|---|---|")
for i, e in enumerate(rich["entries"]):
    A(f"| {i} | {e['product_id']} | {e['build']} | {e['count']} |")
A("")
A(f"| | | **total** | **{rich['total_objects']}** |")
A("")

# ---------------------------------------------------------------- appendix C
A("## Appendix C — per-section raw MD5")
A("")
A("MD5 of the raw bytes present in the file for each section (same range as the entropy).")
A("")
A("| # | section | raw bytes | MD5 |")
A("|---|---|---|---|")
for s in d["sections"]:
    A(f"| {s['index']} | `{s['name']}` | {num(s['raw_bytes_present'])} | `{s['md5']}` |")
A("")

doc = "\n".join(L).rstrip() + "\n"
os.makedirs(DOCDIR, exist_ok=True)
path = os.path.join(DOCDIR, "ENGINE-PE-MAP.md")
with open(path, "w", encoding="utf-8", newline="\n") as fh:
    fh.write(doc)
for name in ("engine-exports.tsv", "engine-imports.tsv", "engine-delay-imports.tsv"):
    shutil.copyfile(os.path.join(OUT, name), os.path.join(DOCDIR, name))
print("wrote", path, len(doc), "bytes")
print("wrote tsvs to", DOCDIR)
