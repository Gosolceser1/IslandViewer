# Participant id extension to 65,535 — runtime patch

Status: experimental, live-verified at memory level (2026-11-16). Game build:
Anno 1800 v18.4.1412158.165273, SHA-256 `c323fd6b…`.

## What it does

The engine ships a fixed `char*[169]` participant-name table at
`Anno1800.exe+0x506e1e0` (`0x14506e1e0` at the preferred base). The last 20 names are
`Mod1`…`Mod20`; the profile reader (`FUN_14233ca90`), the string mapper
(`FUN_142092440`) and both participant-creation paths compare the id against `0xa9`
(169), so a profile whose `ParticipantID` is not one of those 169 names is silently
mapped to `0xffff`.

`asai_extend.dll` replaces that table at runtime with a **65,535-entry** table
(ids `0`…`65,534`; `0xffff` remains the "none" sentinel):

* entries `0`…`168` keep the original pointers (all shipped identities, including
  `Mod1`…`Mod20`);
* entries `169`…`65,534` point to generated names `Mod169`…`Mod65534`;
* all code that read the old table now reads the new one:
  * **309** RIP-relative `lea` sites,
  * **72** image-base `mov reg,[base+index*8+0x506e1e0]` sites,
* **89** `cmp <id>, 0xa9` guards are widened to `0xffff` (imm32; no code growth),
  including the profile reader (`0x14233cdc7`), the mapper (`0x14209258a`),
  `CreateParticipant` (`0x1402655c0`) and `CreateParticipant_IfNecessary`
  (`0x1409b9840`).

The patch is applied in memory from an injected DLL. **No game file is modified.**
The `version.dll` proxy route does **not** work: the game accepts only the signed
system `version.dll` (a local unsigned proxy or even a dummy file makes it exit at
startup), so the DLL is loaded with `CreateRemoteThread(LoadLibraryW)` after the game
process starts.

## Live proof (read back from the running process)

After injection the process log (`%TEMP%\asai_participant_patch.log`) shows:

```
base=00007FF6F13C0000 table=00007FF7113C0000 rip=309 img=72 imm=89
```

`ReadProcessMemory` on that process:

```
table[0]     -> Human0
table[149]   -> Mod1
table[168]   -> Mod20
table[169]   -> Mod169
table[65534] -> Mod65534
reader cmp: 41 81 fd ff ff 00 00   (CMP R13D,0xFFFF)
rip site:   48 8d 0d fb 9c dd 1f   -> 0x7FF7113C0000 (the new table)
table[0] equals the old table's first pointer
```

So the engine's own reader now accepts ids `0`…`65,534`, and every table access
resolves to the extended table.

## Usage

```
# 1. start the game normally
Start-Process "steam://rungameid/916440"

# 2. wait until Anno1800.exe exists, then inject
powershell -ExecutionPolicy Bypass -File tools\participant_extend\inject.ps1
```

`inject.ps1` opens every `Anno1800` process, allocates the DLL path, and calls
`LoadLibraryW` in a remote thread. The DLL logs to `%TEMP%\asai_participant_patch.log`.
Close the game to remove the patch; nothing persists.

To use a new id, author a profile with `ParticipantID Mod500` (or any `ModN`,
N ≤ 65534) and put the same string in the roster's `<Participant>` entry. Without the
injection the id is rejected as before; with it the reader maps it to index 500.

## Scope and open point

* **Identity namespace**: 65,535 ids (65,386 moddable slots: 149…65,534).
* **Per-session count** is unchanged: the selection UI, the difficulty point budget
  and the AI/session participant count still decide how many rivals can exist at
  once. This patch removes the 169-name wall, not the session design cap.
* **End-to-end new-session test**: the profile with `ParticipantID Mod500` loaded and
  its card appeared in the competitor picker (asset system accepted the id); the
  session itself was not started because the picker's synthetic-input path is
  unreliable. Starting one sandbox by hand closes this.
* The one `cmp ...,0xa9` with an imm8 (`0x14233c63d`, `CMP EBX,0xa9`) was not patched;
  it is outside the two participant-id loops and was not proven to guard the table.

## Files

| file | role |
|---|---|
| `asai_extend.dll` | the patch DLL (x64, 109,056 bytes) |
| `inject.ps1` | remote-thread injector |
| `version.c`, `version.def` | DLL source (forwarders kept; not used as a proxy) |
| `patches.h` | the 309 + 72 + 89 patch sites |
| `patch_manifest.json` | site classification (RVA, instruction, offsets) |

The DLL is **build-specific**: the RVAs come from the exe above. Rebuild
`patches.h` with `gen_patches.py` (in the session work dir) for another build.

## Staged patch (2026-11-16, later)

Applying all 89 bound patches at DLL load crashes the game during
`CToolOneDataLoader::FinalizeLoad` (log ends after the build line). The table and the
access sites are not the problem: a staged build that patches

* table + 309 RIP sites + 72 image-base sites + the **two** bounds that belong to the
  profile reader (`0x233cdc8`) and the string mapper (`0x209258b`)

at load survives, and the game reaches a session. The other **87** `cmp id,0xa9` bounds
must be applied **after** the asset load; `asai_st2.dll` does that from a worker thread
10 s after injection.

Why the setup card could not be selected: the profile asset is parsed during load. If
the DLL is injected late (the original 15 s wait), `Mod500` is resolved against the old
169 table and becomes `0xffff`; the card still renders from the profile list, but the
participant is invalid, so the selection never commits. Injecting at process start
fixes the parse; the staged build is the one that survives it.

| build | patches | result |
|---|---|---|
| `asai_extend.dll` (full) | table + 309 + 72 + 89 at load | crashes during asset load |
| `asai_st1.dll` | table + 309 + 72 + 2 reader/mapper bounds | loads, reaches a session |
| `asai_st2.dll` | st1 at load + 87 bounds on a 10 s thread | built, not yet session-tested |

Use `inject_loop.ps1` (injects every new `Anno1800` process for 40 s) so the DLL lands
before the profile parse.
