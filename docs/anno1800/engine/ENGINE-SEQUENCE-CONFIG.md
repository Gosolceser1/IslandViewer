# Engine sequence: the remaining config files after boot

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Read-only analysis of `Anno1800.exe` in the private Ghidra project
`%TEMP%\opencode\annore\ghproj_cfg` (Ghidra 12.2 PUBLIC, image base `0x140000000`).
Every address below is a virtual address in the executable. Names such as
`LoadEngineSettings` were applied by this analysis and are annotations, not
evidence; the evidence is the address, the bytes/instruction and the decompiled
body at that address.

The starting point is the already-proven boot body. In this project Ghidra labels
`0x1400e0e18` as `boot_load_index_checksum_config`; the enclosing real entry is
`0x1400e0db0`, and `game_load_step` calls `0x1400e0db0` at `0x1400e1387`. The
boot body ends after `maindata/benchmark.rda` and contains no reference to any of
the five files below.

## 0. Method, and why the ordinary xref list is empty

`RefTo` on every string start below returns **no references**. The project's
Ghidra reference database does not contain data references for these literals,
so a normal "references to" query cannot find the readers.

The readers were found with a byte-level scan (`RipScan`) for x86-64
RIP-relative operands whose resolved target equals the string address. The scan
covered every executable block:

| Block | Range |
|---|---|
| `.text` | `0x140001000..0x144ec8fff` |
| `.text1` | `0x14682d000..0x159a29fff` |
| `.xdata`, `.udata`, `.xtls` | scanned as well, no hits |

The scan was validated against a known reference: it found the boot function's
own `checksum.db` load at `0x1400e0e7d` (target `0x1450551c8`), which is the
literal used by `boot_load_index_checksum_config`.

Targets scanned: `0x1451e4ac0`, `0x1451e4a60`, `0x145051220`, `0x1451f5710`,
`0x14520b4f0`, `0x1450e0d30`.

## 1. Result in one line

**Only `enginesettings` has a proven position: it is read immediately after
boot, before any of the other four files is referenced. The other four are read
by four separate, mostly command-driven paths. The binary contains no single
function that calls all five readers in sequence, so the order
`enginesettings -> ambientsettings -> material_sets -> prop_sets -> camera`
is NOT proven.**

## 2. Table

The `order` column states exactly what the binary proves. Rows 2-5 are listed in
the same order as the editor's `GameBootSequence.cs` only for readability; that
order is **not** evidence.

| order | literal | string address | loader function @ entry | call site | caller |
|---|---|---|---|---|---|
| **1 (proven first)** | `data/config/engine/enginesettings/default.xml` | `0x1451e4ac0` | `LoadEngineSettings` @ `0x141c3f7b0`; the actual reader is `ReadEngineSettingsXml` @ `0x141c35170` | `LEA RDX,[0x1451e4ac0]` at `0x141c3f83f`; `CALL 0x141c35170` at `0x141c3f858` | `CreateEngineSettingsConfig` @ `0x141c43a10` calls `LoadEngineSettings` at `0x141c43ac2`; `LoadEngineSettingsDocument` @ `0x1400e2320` calls `CreateEngineSettingsConfig` at `0x1400e2518`; `game_load_step` @ `0x1400e12e0` calls `LoadEngineSettingsDocument` through vtable slot 2 at `0x1400e14b6` |
| 1a (variant, same call site) | `data/config/engine/enginesettings/extended.xml` | `0x1451e4a60` | same `LoadEngineSettings` @ `0x141c3f7b0` | `LEA RAX,[0x1451e4a60]` at `0x141c3f838`; selected by `CMOVNZ RDX,RAX` at `0x141c3f846` | same as row 1 |
| **lazy, position not proven** | `data/config/engine/ambientsettings/` | `0x145051220` | `LoadAmbientSettingsDir` @ `0x141dfc590` (enumerates the directory with `FUN_1400c7800`, then loads each entry with `FUN_141dfcc80` / `FUN_141dfdb50`) | `LEA RDX,[0x145051220]` at `0x1403c052f`; `CALL 0x141dfc590` at `0x1403c054d`. Also `LEA RDX,[0x145051220]` at `0x14031d96a`; `CALL 0x141dfc590` at `0x14031d984` | `ReloadAmbientSettings` @ `0x1403bfc40`; `SetAmbientSettingsDir` @ `0x14031d960` is vtable `0x1450c2678` slot 1. Callers of `ReloadAmbientSettings`: `0x1403c4348`, `0x140455169`, `0x140455b03`, `0x14050a78c`, `0x14051d0e5`, `0x1405e3d64` |
| **lazy, position not proven** | `data/config/engine/material_sets/terra_01.xml` | `0x1451f5710` | `LoadMaterialSetTerra01` @ `0x141dd5f60` | `LEA RDX,[0x1451f5710]` at `0x141dd66b6`; path appended by `CALL 0x14004e6a0` at `0x141dd66d1` | `CreateMaterialSet` @ `0x141c63c20` calls it at `0x141c63ea9`; `CreateMaterialSet` is `case 0x84` of `ConfigCommandHandler` @ `0x141c46150`, call at `0x141c4b8ae` |
| 4a (second reader, same literal) | `data/config/engine/material_sets/terra_01.xml` | `0x1451f5710` | `CTerrainIsland::SerializeBinary` (default-material-set arm) @ `0x141dd6890` | `LEA RDX,[0x1451f5710]` at `0x141dd6ffb`; `CALL 0x14009da60` at `0x141dd7020` | called from `0x141dbe0d1` (`FUN_141dbdec0`) and `0x141dbefac` (`FUN_141dbeeb0`) |
| **lazy, position not proven** | `data/config/engine/prop_sets/prop_sets.xml` | `0x14520b4f0` | `LoadPropSets` @ `0x141e8ee40` | `LEA RDX,[0x14520b4f0]` at `0x141e8f777`; `CALL 0x14004e7f0` at `0x141e8f792`; `CALL 0x14007ae70` at `0x141e8f79c` | no direct caller; `LoadPropSets` is vtable `0x145206fd8` slot 3. The object is built by `CreatePropSetsConfig` @ `0x141e8e870`, called from `CreateConfigDocument` @ `0x141c3dd70`, `case 0xe`, at `0x141c3e175` |
| **NOT a proven read** | `data/config/game/camera.xml` | `0x1450e0d30` | `GetCameraConfigPath` @ `0x1408f1ff0` returns the literal as a fallback path | `LEA RDX,[0x1450e0d30]` at `0x1408f205d`; `CALL 0x140051850` at `0x1408f2067`. The non-fallback branch calls `FUN_140405750` at `0x1408f2056` | no direct caller; `GetCameraConfigPath` is vtable `0x1450e8ef8` slot 53. The object is built by `CreateCameraConfig` @ `0x1408ef680`, called from `ConfigCommandHandler2` @ `0x1402a4d80` at `0x1402a5088` |

## 3. The decompiled evidence

### 3.1 The proven startup position of `enginesettings`

`game_load_step` @ `0x1400e12e0` calls boot at `0x1400e1387`, then calls the
engine-settings document's load method through its vtable at `0x1400e14b6`
(`CALL qword ptr [RAX + 0x10]`). The decompiled body:

```c
uVar7 = boot_load_filedb_and_config(param_1);           // call at 0x1400e1387
if ((char)uVar7 != '\0') {
  FUN_1400df2d0(param_1);
  ...
  uVar7 = (**(code **)(*param_1 + 0x10))(param_1,abStackX_20);  // 0x1400e14b6
```

The object passed as `param_1` is the engine-settings document built in `main`:
`main` @ `0x14004ddb0` references `0x145054b38` at `0x14004de60` and passes the
object to `game_init` @ `0x1400de180`. `VtableInfo` on `0x145054b38` gives
slot 2 = `0x1400e2320`, so the indirect call at `0x1400e14b6` is
`LoadEngineSettingsDocument`.

`LoadEngineSettingsDocument` @ `0x1400e2320` then calls
`CreateEngineSettingsConfig` at `0x1400e2518`:

```c
uVar1 = FUN_141c43a10(_DAT_1462d6d58,param_2,auStack_f8,&uStack_190,&uStack_158);
```

`CreateEngineSettingsConfig` @ `0x141c43a10` creates the object and calls
`LoadEngineSettings` at `0x141c43ac2`:

```c
uVar2 = FUN_141c3f7b0(puVar1,param_3,param_4,param_5);
```

`LoadEngineSettings` @ `0x141c3f7b0` chooses `default.xml` or `extended.xml` and
reads it at `0x141c3f858`:

```c
puVar13 = &UNK_1451e4ac0;                 // data/config/engine/enginesettings/default.xml
if ((bVar1 & 2) != 0) {
  puVar13 = &UNK_1451e4a60;               // data/config/engine/enginesettings/extended.xml
}
uVar18 = FUN_140051850(&uStack_48,puVar13);
FUN_141c35170(uVar18,&uStack_48);          // ReadEngineSettingsXml, call at 0x141c3f858
```

This happens **after** boot and **before** the next startup step at
`0x1400e153d` (`CALL 0x1400e1800`), which creates the command-dispatcher object.
No other target literal is referenced anywhere in `game_load_step`.

### 3.2 The 0x28-type loop inside `LoadEngineSettings` is not the orchestrator

`LoadEngineSettings` also builds and validates 40 sub-document objects in index
order:

```c
uVar6 = 0;
do {
  lVar8 = (**(code **)(*param_1 + 0x38))(param_1,uVar6 & 0xff);
  *plVar16 = lVar8;
  uVar6 = uVar6 + 1;
  plVar16 = plVar16 + 1;
} while ((int)uVar6 < 0x28);
...
do {
  if ((param_1[uVar6 + 0x1e] != 0) &&
     (cVar5 = (**(code **)(*(longlong *)param_1[uVar6 + 0x1e] + 0x10))(), ...)) {
    ...
  }
  uVar6 = uVar6 + 1;
} while ((int)uVar6 < 0x28);
```

This loop is tempting, but it does **not** read the five files:

* the second loop calls vtable slot 2 (`+0x10`) of each sub-object;
* for the prop object the primary vtable is `0x145207908`, whose slot 2 is
  `0x14006b010` (a stub), while `LoadPropSets` is slot 3 of the secondary vtable
  `0x145206fd8`;
* `LoadPropSets` therefore has no direct caller in `.text`/`.text1` (checked
  with `CallScan2` over both blocks).

So the loop creates and validates documents; it is not the reader for the four
lazy files.

### 3.3 Ambient settings are a directory load

`ReloadAmbientSettings` @ `0x1403bfc40`:

```c
FUN_140051850(&uStack_1c8,&UNK_145051220);   // data/config/engine/ambientsettings/
FUN_141dfc590(uVar12,&uStack_1c8);           // call at 0x1403c054d
```

`SetAmbientSettingsDir` @ `0x14031d960` is a two-line setter that does the same
at `0x14031d984`. `LoadAmbientSettingsDir` @ `0x141dfc590` is the actual
directory loader: it calls `FUN_1400c7800` to enumerate entries and then
`FUN_141dfcc80` / `FUN_141dfdb50` per entry. There is no single ambient file
literal; the prefix is the literal.

### 3.4 Material sets are command-driven

`ConfigCommandHandler` @ `0x141c46150`, `case 0x84`, calls `CreateMaterialSet`:

```c
uVar13 = *puStack_fa8;
uVar5  = *puStack_f98;
FUN_141c63c20(param_1,uVar5,uStack_fa0,uVar13);   // call at 0x141c4b8ae
```

`CreateMaterialSet` @ `0x141c63c20` builds the object and calls
`LoadMaterialSetTerra01` at `0x141c63ea9`:

```c
FUN_141dd5f60(puVar10,param_3);
```

`LoadMaterialSetTerra01` @ `0x141dd5f60`:

```c
uVar12 = FUN_140051850(auStack_78,&UNK_1451f5710);  // material_sets/terra_01.xml
```

The literal is a specific file, not a directory; `terra_01.xml` is the fallback
material set used by this path.

### 3.5 Prop sets are a virtual method of the prop-set object

`LoadPropSets` @ `0x141e8ee40`:

```c
FUN_140051850(&uStack_d0,&UNK_14520b4f0);   // prop_sets/prop_sets.xml
```

It is vtable `0x145206fd8` slot 3. The object is created by
`CreatePropSetsConfig` @ `0x141e8e870`, which is `case 0xe` of
`CreateConfigDocument` @ `0x141c3dd70` (call at `0x141c3e175`). `CallScan2` over
`.text`/`.text1` finds no direct call to `LoadPropSets`; it is reached through
the vtable.

### 3.6 `camera.xml` is a fallback path, not a proven read

`GetCameraConfigPath` @ `0x1408f1ff0`:

```c
FUN_140051850(param_2,&UNK_1450e0d30);   // data/config/game/camera.xml
return param_2;
```

The function first tries a live path via `FUN_140405750` at `0x1408f2056`; only
if that fails does it return the literal. It is vtable `0x1450e8ef8` slot 53.
The camera object is built by `CreateCameraConfig` @ `0x1408ef680`, called from
`ConfigCommandHandler2` @ `0x1402a4d80` at `0x1402a5088`. **No code that reads
the returned `camera.xml` path was found.**

## 4. What is proven

1. `enginesettings/default.xml` (`0x1451e4ac0`) is read at `0x141c3f858`, on the
   startup path
   `game_load_step 0x1400e12e0 -> vtable slot 2 at 0x1400e14b6 -> 0x1400e2320 -> 0x1400e2518 -> 0x141c43ac2 -> 0x141c3f858`,
   immediately after `boot_load_filedb_and_config` at `0x1400e1387`.
2. The `extended.xml` variant (`0x1451e4a60`) is selected at `0x141c3f846` on the
   same call path.
3. `ambientsettings/` (`0x145051220`) is passed to the directory loader
   `0x141dfc590` at `0x1403c054d` and `0x14031d984`.
4. `material_sets/terra_01.xml` (`0x1451f5710`) is used by
   `0x141dd5f60` at `0x141dd66b6` and by `0x141dd6890` at `0x141dd6ffb`; the
   first is reached from command `0x84` of `0x141c46150`.
5. `prop_sets/prop_sets.xml` (`0x14520b4f0`) is used by `0x141e8ee40` at
   `0x141e8f777`; that function is vtable `0x145206fd8` slot 3, and its object is
   type `0xe` in the factory `0x141c3dd70`.
6. `camera.xml` (`0x1450e0d30`) is the fallback return value of
   `0x1408f1ff0` at `0x1408f205d`; it is not proven to be read.

## 5. What is NOT FOUND

* A single function that calls the readers for all five files in a fixed
  sequence. `game_load_step` contains only the `enginesettings` call; the other
  readers are in separate subsystems (`0x1403bfc40` ambient, `0x141c63c20`
  material, `0x141e8ee40` prop, `0x1408f1ff0` camera) and are reached by
  command handlers or vtable slots.
* A direct caller of `LoadPropSets` @ `0x141e8ee40` or of
  `GetCameraConfigPath` @ `0x1408f1ff0` (`CallScan2` over `.text` and `.text1`).
* Any instruction that reads the `camera.xml` literal as a file path. The only
  code at the literal builds a fallback `std::wstring` at `0x1408f205d` and
  returns it.
* A proven order among `ambientsettings`, `material_sets`, `prop_sets` and
  `camera.xml`. Their positions depend on the config command stream and on
  vtable dispatch; the static call graph does not fix them.
* The order `enginesettings -> ambientsettings -> material_sets -> prop_sets ->
  camera` used by `IslandEditor.Sequence.GameBootSequence.cs` is
  therefore **not supported** by a binary call sequence. Only the first element
  of that order is proven.

## 6. Address index

| Item | Address |
|---|---|
| boot function | `0x1400e0db0` |
| boot call in `game_load_step` | `0x1400e1387` |
| engine-settings document vtable | `0x145054b38` (slot 2 = `0x1400e2320`) |
| engine-settings document load call | `0x1400e14b6` |
| `LoadEngineSettingsDocument` | `0x1400e2320` |
| `CreateEngineSettingsConfig` | `0x141c43a10` (call to loader at `0x141c43ac2`) |
| `LoadEngineSettings` | `0x141c3f7b0` |
| `ReadEngineSettingsXml` | `0x141c35170` (call at `0x141c3f858`) |
| `LoadAmbientSettingsDir` | `0x141dfc590` (call at `0x1403c054d`, `0x14031d984`) |
| `ReloadAmbientSettings` | `0x1403bfc40` |
| `SetAmbientSettingsDir` | `0x14031d960` |
| `LoadMaterialSetTerra01` | `0x141dd5f60` (literal at `0x141dd66b6`) |
| `CTerrainIsland::SerializeBinary` (default-material-set arm) | `0x141dd6890` (literal at `0x141dd6ffb`) |
| `CreateMaterialSet` | `0x141c63c20` (call at `0x141c63ea9`) |
| `ConfigCommandHandler` | `0x141c46150` (`case 0x84` at `0x141c4b8ae`) |
| `LoadPropSets` | `0x141e8ee40` (literal at `0x141e8f777`) |
| prop-set vtable | `0x145206fd8` (slot 3) |
| `CreatePropSetsConfig` | `0x141e8e870` (factory case `0xe` at `0x141c3e175`) |
| `GetCameraConfigPath` | `0x1408f1ff0` (literal at `0x1408f205d`) |
| camera vtable | `0x1450e8ef8` (slot 53) |
| `CreateCameraConfig` | `0x1408ef680` (call at `0x1402a5088`) |
| `ConfigCommandHandler2` | `0x1402a4d80` |
