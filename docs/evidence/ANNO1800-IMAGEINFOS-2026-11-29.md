# Anno 1800 — `imageinfos.dat`: key composition re-verified; the `+0x08` word stays UNKNOWN (2026-11-29, round 8)

Game: **Anno 1800** only. Source: shipped `maindata\*.rda` (`data/config/engine/imageinfos/imageinfos.dat`,
305,856 B in `data33.rda`) + `tools\Anno1800.exe.bndb` (`view_1`). Knowledge:
`docs/anno1800/ANNO1800-01-CONTAINERS-FILEDB.md` §8.5. This is evidence and is not edited later.

## 0. Verdict

1. **Key composition re-verified, not changed.** `FNV-1a64(full shipped path, forward slashes)` matched two
   known paths end to end in this session: `data/ui/credits/logo_bink.png` → key `dc6fe969679e8201`, and
   `data/ui/runtimepng/static_session_arctic.png` → key `91a2870e74ec078e`. Both resolve to real records.
2. **The `+0x08` word is still UNKNOWN.** It correlates with image width for most records but not all, and
   the only caller of `GetInfo` is a debug stub, so no consumer decides it. Recorded with the numbers, so
   the next pass does not repeat it.

## 1. File and record layout

The canonical file ships in `data21..data33.rda`, growing 244,032 → **305,856 B**; `data33.rda` holds the
newest copy: **9,558 × 32 B, no remainder**. Record = `u64 key` + six `u32`:

| file offset | field | value in sample |
|---|---|---|
| `+0x00` | key (FNV-1a64) | `15f68e895658d1af` |
| `+0x08` | **UNKNOWN** | `0x03F818E2` … |
| `+0x0C` | flags | `0x00404001` (all 9,558) |
| `+0x10` | DXGI format | 28 (8,875) / 88 (683) |
| `+0x14` | masked with `0xf0000000` by `GetInfo` | 0 in the samples |
| `+0x18` | byte size A | 404,368 |
| `+0x1C` | byte size B | equal to A in **9,558/9,558** |

`GetInfo 0x141fcdc60` computes the FNV-1a64 of the name (basis `0xcbf29ce484222325`, prime
`0x100000001b3`), looks it up in the buckets at `+0x10`/`+0x18`, returns `node + 0x18`, and synthesises a
default record when absent: payload `[0x40012, 0x404001, 0x1c, 0, 4, 4]`.

## 2. What was tried on `+0x08`

Anchor records (both matched by FNV-1a64):

| path | `+0x08` | `+0x18` |
|---|---|---|
| `data/ui/credits/logo_bink.png` | `0x01900002` (hi 400, lo 2) | 128,000 |
| `data/ui/runtimepng/static_session_arctic.png` | `0x10000002` (hi 4096, lo 2) | 4,194,304 |

Fit tests over all 9,558 records:

| hypothesis | fits |
|---|---|
| `size = (f8>>16) · height · 4` | **7,708** |
| `size = (f8>>16) · height · 2` | **8,365** |
| `size = (f8&0xffff) · height · 4` | 0 |
| `height == f8 & 0xffff` | 0 |

So the high half behaves like a width (the logo is 400·h·bpp = 128,000 for h ∈ {80,160}), but 1,193–1,850
records do not fit either bpp, e.g. `f8 = 0x03F818E2` (hi 1016, lo 6370) with size 404,368 →
1016 · 398 · 1 or 1016 · 199 · 2. The low half takes 594 distinct values and is not a height.

## 3. Why the consumer route is closed

`bn_function_callers 0x141fcdc60` returns exactly one caller, `sub_14421f370`, and that function is a debug
stub — it sets `arg_8 = 0x2a`, calls `sub_1443d81d4` and executes `breakpoint()`. There is no rendering
consumer reachable from `GetInfo` in this database, so the field cannot be named from use.

## 4. Documents

`ANNO1800-01` §8.5 is unchanged for the key composition (it was already CONFIRMED); the §N row
"imageinfos.dat key names" is misleading — the *key names* are done, the `+0x08` field is the open item.
The row is reworded accordingly.

## 5. Reproduce

```powershell
python -c "import sys; sys.path.insert(0,r'tools\annore'); import rda_v22_ref as r; b,e=r.read_rda(r'<game>\maindata\data33.rda'); x=[y for y in e if y['path'].endswith('imageinfos/imageinfos.dat')][0]; d=r.read_member(r'<game>\maindata\data33.rda', x); print(len(d), len(d)//32)"
python -I tools\annore\bn_step.py decompile 0x141fcdc60 120 --no-sync
python -I tools\annore\bn_step.py callers 0x141fcdc60 --no-sync
```
