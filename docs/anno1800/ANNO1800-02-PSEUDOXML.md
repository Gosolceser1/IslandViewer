# Anno 1800 — PseudoXML (`.cfg` `.prp` `.ifo` `.fc` `.rdp` `.a7me` `.a7te`)

Game: 1800        Topic: readers
Status: current — the ONE Anno 1800 PseudoXML index (written 2026-11-27)
Last verified: 2026-11-27
Supersedes: — (no older document had PseudoXML as its subject)
Primary elsewhere: `readers/ENGINE-READERS-CATALOG.md` §6.5 and §10 (live, deepseek). This file does not repeat
those sections; it states where each piece lives and what is still open. Fold the catalogue sections in here
once its owner agrees.
Ledger rows: `audit/ANNO1800-GAP-LEDGER.md` §1 "PseudoXML tag walker", "PseudoXML entity unescaping in the viewer"

## 1. What is known, and where the evidence is

| piece | state | evidence (summary) | primary |
|---|---|---|---|
| families and counts | **CONFIRMED** (data) | 11 families; `.ifo` 10,206 · `.cfg` 7,927 · `.prp` 3,405 · `.fc` 2,017 · `.rdp` 307 · `.a7me`/`.a7te` 351 · `.xml` 415 · `.html`/`.svg` 13 | catalogue §10, §10.4 |
| code cluster | **CONFIRMED** (location) | `0x14008a000–0x14008f000` | catalogue §10 |
| escape table | **CONFIRMED** (decompile, call arguments) | `0x14005cee0`: `& < > [ ]` → `&#38; &#60; &#62; &#91; &#93;`, one `FUN_1400505e0` call per pair | catalogue §10.1 |
| string-field accessor | **CONFIRMED** | `0x14008a830`; `+0x91` is the read/write direction flag, same convention as the FileDB accessor `0x140090960` | catalogue §10.2 |
| CDATA block | **CONFIRMED** (two methods: decompile + the C# `.rdp` decoder) | `CDATA[` (`0x145050a04`) + u32 length + payload + `]` (`0x14504d394`); arm `0x14008dfe0` | catalogue §6.5, §10.3 |
| grammar over the population | **CONFIRMED** (data) | 24,262 of 24,643 files parse (98.5 %); `.ifo`/`.cfg`/`.prp` 21,538/21,538; the 381 failures are binary payloads or real HTML/SVG | catalogue §10.4 |
| entity unescaping in the viewer | **NOT NEEDED** (data) | 0 of 7,927 `.cfg`, 3,405 `.prp`, 10,206 `.ifo`, 2,017 `.fc` contain `&#` (`SequenceCore --archive-grep`, 2026-11-27) | gap ledger §1 |
| engine tag/attribute walker | **OPEN** | writer side known (`0x14008b280`, `0x14008ce60`, `0x14008d290`, `0x14008e0c0`, `0x14008e6d0`, `0x14008e840`); read side converts through `0x14008a330`; viewer leads: tree builder `FUN_14008c860`, tokenizer `FUN_14008eb40` (`PropDescriptor.cs:510-528`), CDATA test `0x14008f00c CMP R15D,0x6` (`GameDocumentReader.cs:479`) | catalogue §10.5, gap ledger §1 |

## 2. Consumers

- `.cfg` object configs → [`ANNO1800-03-CFG-OBJECT-CONFIG.md`](ANNO1800-03-CFG-OBJECT-CONFIG.md) and the live
  dispatch doc `engine/ANNO1800-CFG-CONFIG-DISPATCH-2026-11-27.md`.
- `.prp` prop descriptors → [`ANNO1800-03-CFG-OBJECT-CONFIG.md`](ANNO1800-03-CFG-OBJECT-CONFIG.md) (material keys) and
  [`ANNO1800-12-PROPS-RENDER.md`](ANNO1800-12-PROPS-RENDER.md).
- `.ifo` / `.fc` / `.rdp` → [`ANNO1800-22-UNREAD-FORMATS-SOUND.md`](ANNO1800-22-UNREAD-FORMATS-SOUND.md) for what the viewer
  does not decode yet.

## O. Open

- The engine walker (above). Until it is pinned the viewer's PseudoXML parser is a data-derived parser,
  validated over the population (§1), not a port of the engine function.
