# Anno 1800 — the install directory as evidence: no runtime `.rda` writes, `checksum.db` confirmed (2026-11-29, round 4)

Game: **Anno 1800** only. Method: scan the directory of the analysed executable
(`C:\Program Files (x86)\Steam\steamapps\common\Anno 1800`) and verify what the shipped files say; the
salt constant was read from `tools\Anno1800.exe.bndb` (`view_1`). This is evidence and is not edited later.

## 0. Verdict

1. **The shipping game does not write `.rda`.** Every one of the 42 archives is dated `2026-11-08
   10:47:24` (the install); nothing in `maindata` is newer. The game has run since (it wrote
   `data\sysinfo.txt` on 2026-11-28), `mods\` is empty, and `logs\` holds two 0-byte files. So the RDA
   writer resolved in §2.1a is SDK/tool plumbing in this installation, not a runtime feature.
2. **`checksum.db` is confirmed end to end** against the shipped bytes:
   `lowercase_hex(md5(lowercase_hex(md5(file.db)) + "\r\n" + SALT))` reproduces the 32-byte file exactly.
   The salt is the 32 ASCII bytes at `0x145055158`. §3.1's formula is therefore correct, and the §O item
   that still listed `checksum.db` as "not decompiled" was stale.

## 1. Directory scan

```
Install: C:\Program Files (x86)\Steam\steamapps\common\Anno 1800
Bin\Win64\Anno1800.exe   430,808,600 B   2026-11-26 20:39
maindata\file.db         589,185,296 B   2026-11-08 10:47:24
maindata\checksum.db              32 B   2026-11-08 10:48:11
maindata\*.rda                    42 files, all 2026-11-08 10:47:24
    data0..data33.rda (38) + de_de0, en_us0, fr_fr0, ru_ru0
mods\                    empty
logs\                    client_crash_reporter.txt 0 B, game_starter_log.txt 0 B
data\sysinfo.txt         87,554 B   2026-11-28 08:49   <- the game ran and writes here
```

Query used for "newer": `Get-ChildItem -Recurse -Filter *.rda | Where-Object LastWriteTime -gt 2026-11-09`
→ **0 results**.

Interpretation, stated narrowly: on this installation and this run history, no `.rda` was created or
modified by the game. It does not prove that no build can ever call the writer; it does close the
practical question for the shipping product, and it matches the code reading (the writer is the generic
"resource file" serializer behind `CInOutBinary::WriteToFile`).

## 2. `checksum.db` — measured, not quoted

Salt, read from the analysed database:

```
mem 0x145055158 32
35 34 34 33 30 38 33 33 36 38 63 39 62 65 33 33  5443083368c9be33
62 35 30 65 33 66 64 62 33 61 38 66 61 32 38 37  b50e3fdb3a8fa287
```

Computation against the shipped files:

```
inner  = md5(file.db)                                    = 4e72cc883480ea26b719089537dd6981
outer  = md5(inner_hex + "\r\n" + salt)                  = 5c95022cd1c0dc28055f03187bc14774
checksum.db                                              = 5c95022cd1c0dc28055f03187bc14774
MATCH
```

`checksum.db` is 32 ASCII hex characters with no header, so "layout" is: the file *is* the digest.

## 3. What this changes

- `ANNO1800-01` §2.1a: the reachability bullet now states the measured answer instead of "not claimed".
- `ANNO1800-01` §O: the `checksum.db` item is removed (confirmed in §3.1 and re-verified here); the RDA
  item now records the runtime answer.

## 4. Reproduce

```powershell
$g='C:\Program Files (x86)\Steam\steamapps\common\Anno 1800'
Get-ChildItem $g -Recurse -Filter *.rda | Where-Object LastWriteTime -gt [datetime]'2026-11-09'
Get-Content $g\maindata\checksum.db
python -I tools\annore\bn_step.py mem 0x145055158 32
python -c "import hashlib; inner=hashlib.md5(open(r'$g\maindata\file.db','rb').read()).hexdigest(); print(hashlib.md5((inner+'\r\n'+'5443083368c9be33b50e3fdb3a8fa287').encode()).hexdigest())"
```
