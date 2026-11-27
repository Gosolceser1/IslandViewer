# Storm / Phoenix module registry (name → id)

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

The engine builds a **155-entry `{ u32 id; u32 pad; char* name }` table** during static
initialisation and inserts every record into a hash map. Both the table and the bitmap are read
from `Anno1800.exe`; nothing here comes from a naming convention.

## Where it is built and consumed

| | |
|---|---|
| builder | `FUN_1400010b0` — `0x1400010b0`, `.pdata` body `0x1400010b0..0x140001f74` (3,780 B) |
| record array | 155 × 16 B at `rsp+0x20 … rsp+0x9d0` (end-exclusive; frame: `push rbp`; `lea rbp,[rsp-0x8d0]`; `sub rsp,0x9d0`; the insert call passes `lea r8,[rbp+0x8d0]` @ `0x140001f4e`) |
| consumer | `FUN_140073db0` — inserts each record into the map |
| hash | **FNV-1a 64 on the 4-byte id**: `h = (h ^ b) * 0x100000001b3`, basis `0xcbf29ce484222325` |
| map state | buckets `0x1462bd3a8`, sentinel `0x1462bd398`, bucket mask `0x1462bd3c0`, count `0x1462bd3a0`, load factor `0x1462bd390`, bucket count `0x1462bd3c8` |
| destructor | `0x144e738d0`, registered through `atexit` from `0x140001f6f` |

The builder writes each record as **id first, name second**:

```
0x1400010c1  c7 44 24 20 00 00 20 41   mov dword [rsp+0x20], 0x41200000   ; id  = Storm
0x1400010c9  48 8d 05 58 d6 04 05      lea rax, [rip+0x504d658]          ;     = 0x14504e728
0x1400010d0  48 89 44 24 28            mov qword [rsp+0x28], rax          ; name= "Storm"
```

so the record at a frame offset `off` is `{ id @ off, name @ off+8 }`, 16-byte stride.

## The map the builder fills — instruction level

The initializer does not only fill the record array; it sets the map up **by hand** before the
insert loop. Every field below is confirmed by the instruction that touches it:

| address | size | field | evidence |
|---|---:|---|---|
| `0x1462bd390` | 4 | max load factor `1.0f` | `movss xmm0,[0x14550d868]` (`0x3f800000`) @ `0x140001f25`, stored @ `0x140001f2d` |
| `0x1462bd398` | 8 | sentinel node pointer | `new(0x20)` @ `0x140001ee6`; `[rax]=rax`, `[rax+8]=rax` @ `0x140001eeb`/`0x140001eee`; stored @ `0x140001ef2` |
| `0x1462bd3a0` | 8 | entry count | read @ `0x140073eb3`; `count == 0x07ffffffffffffff` guard @ `0x140073e7d` |
| `0x1462bd3a8` | 8 | bucket array base | `mov rcx,[0x1462bd3a8]` @ `0x140073e46` |
| `0x1462bd3c0` | 8 | bucket mask `7` | `mov qword [0x1462bd3c0],7` @ `0x140001f0f`; `and rdx,[0x1462bd3c0]` @ `0x140073e3c` |
| `0x1462bd3c8` | 8 | bucket count `8` | `mov qword [0x1462bd3c8],8` @ `0x140001f1a` |

The array is created right after those stores by
`0x14005a420(&0x1462bd3a8, 0x10, sentinel)` @ `0x140001f48`: compare `(end-begin)>>3` with `n`
@ `0x14005a43f`, allocate `n*8` @ `0x14005a469`, fill **every qword** with the sentinel
@ `0x14005a4d0`. `0x10` qwords = 8 buckets of 16 bytes. The rehash path calls the same helper with
`2 * bucketcount` and then writes `mask = n-1`, `bucketcount = n`, so the argument really is a
qword count (corpus `chunk-00.c` 80185-80187 touches these same globals).

Buckets are **16-byte `{first @+0, last @+8}` pairs**, element `i` at `0x1462bd3a8 + 16*i`. That is
the index arithmetic, not an STL assumption:

```asm
0x140073e39  mov rdx, rbx                 ; hash
0x140073e3c  and rdx, [0x1462bd3c0]       ; & 7
0x140073e43  add rdx, rdx                 ; *2 qwords = 16-byte stride
0x140073e4d  mov rax, [rcx + rdx*8 + 8]   ; bucket.last
```

Insert (`0x140073db0`), per record:

1. `hash = FNV-1a 64` over the **4 key bytes** — four `movzx/xor/imul` pairs
   @ `0x140073e0a..0x140073e35`, basis `0xcbf29ce484222325` (`0x140073e00`), prime
   `0x100000001b3` (`0x140073ddb`).
2. Bucket chain walk; an existing key is `cmp [rax+0x10],[r14]` @ `0x140073e5b` (key lives at
   node`+0x10`). A duplicate is **skipped, not overwritten**: `0x140073e61` jumps to
   `0x140074008`, which only does `add r14,0x10` and continues the outer loop.
3. Otherwise `new(0x20)` @ `0x140073e9e`, and the whole 16-byte record is copied to node`+0x10`
   with `movups` @ `0x140073eab`; list links sit at node`+0`/`+8`.
4. `count++` @ `0x140073f9b`, stored to `0x1462bd3a0` @ `0x140073f9e`, after the node is spliced
   into the sentinel list (`0x140073fa5..0x140073faf`). When `(count+1)/bucket_count >
   max_load_factor` (`comiss` against `0x1462bd390` @ `0x140073f11`) the map calls the rehash
   `0x140074070` @ `0x140073f1a`, which regrows the array with `0x14005a420` and picks
   `ceilf((count+1)/max_load_factor)` buckets (`ceilf` = `0x14499c1dc`).

Destructor `0x144e738d0` (registered at `0x140001f6f` by `jmp 0x1443d5e74`, i.e. `atexit`):
destructs the bucket array (`0x14005a200(&0x1462bd3a8)`), walks the sentinel list freeing every
0x20-byte node, then frees the sentinel itself (`0x144e7391a`, size `0x20`).

*Inferred, not needed by the viewer:* the six fields are exactly an MSVC `std::unordered_map`
control block (`_Maxloadfactor`, `_List`, `_Mysize`, `_Vec`, `_Mask`, `_Maxidx`). The field
semantics above are what the instructions prove; the container name adds nothing to the data.

**Independent check.** The Ghidra corpus C for the same range
(`%TEMP%\opencode\corpus\all\chunk-00.c` 651-661 and 79957-80188) produces the same six fields, the
same 16-byte bucket stride, the same key offset `+0x10` and the same load-factor formula. Two
methods, same layout.

## Verification — two independent methods

**Third method added 2026-11-08: the machine code of the initializer, decoded end to end.**

`0x1400010b0` is the static initializer that builds the registry. It is a straight-line list of
`{ int32 id, char* name }` records, **stride `0x10`, id at `+0`, name at `+8`**:

```asm
1400010c1  mov dword ptr [rsp+0x20], 0x41200000   ; id
1400010c9  lea rax, [rip+0x504d658]                ; -> "Storm"
1400010d0  mov qword ptr [rsp+0x28], rax           ; name
1400010d5  mov dword ptr [rsp+0x30], 0x41800000   ; next record
```

Decoding all 155 stores and dereferencing every `lea` reproduces
`engine-phoenix-registry.tsv` exactly: **155 records, 155 ids in the TSV, 154 names matched textually,
and the one remaining (`0x41808000`) is a compiler CSE — its name is `[rbp+0x28] = rcx`, reusing the
pointer already loaded for the identical string `"Phoenix::Graffiti"` at `0x41800800`.** So the table is
**155/155 verified** against the binary.

### Two decompiler traps in this function (cost real time, do not repeat)

1. **Ten ids are rendered as `__builtin_strncpy` instead of hex.** The `imm32` bytes happen to be
   printable, so Binary Ninja prints a string copy. Decoded: `0x41202009`, `0x4120200a`, `0x41203009`,
   `0x4120300a`, `0x4120300d`, `0x41206009`, `0x4120600a`, `0x41207009`, `0x4120700a`, `0x4120700d`
   (e.g. `"\t  A"` = `09 20 20 41` = `0x41202009`). A grep of the pseudo-C for hex ids silently loses
   ten entries.
2. **Frame-offset labels drift by one slot in the middle of the list.** BN labels an id that sits at
   `-0x668` as `var_678`, which pairs it with the *previous* record's name. Reading the listing naively
   produces a uniform off-by-one across all 155 rows — which is exactly the false 148-row "mismatch"
   that was produced and then withdrawn on 2026-11-08. The fix is to use the record layout from the
   instructions (`id` first), never the label arithmetic.

## Composition

| method | input | result |
|---|---|---|
| A. decompiler text | `session.decompile('1400010b0')`, pair each `uStack_<n> = 0x<id>` with the next `puStack_<n> = &UNK_<va>`, resolve the string bytes | 155 entries |
| B. machine code | Capstone over the `.pdata` body: 4-byte immediate stores = ids, 8-byte stores from `lea reg,[rip+str]` = names, frame-relative offsets normalised (`[rbp+d]` → `d+0x100`) | 155 entries |

**Agreement: 155/155 ids and 155/155 names.** (Method A initially mis-resolved the final
name because that store uses `uStack_10`, not `puStack_10`; the raw byte read at `0x14504fe98` is
`Storm::STORM_EAL_ID_DEBUG_DEFAULT`, which is what method B reports and what the TSV holds.)

The first two machine checks attempted earlier failed for a now-understood reason and their
apparent "shift by one" was an artefact: the stores are **RBP-relative**, not RSP-relative, and the
record layout is id-then-name. Both facts are visible in the instruction dump above.

## Composition

| family | entries |
|---|---:|
| Phoenix | 21 |
| Storm | 132 |
| root | 2 |
| **total** | **155** |

The 132 Storm entries are the engine's **EAL (engine abstraction layer) ids**, grouped by
id range:

| id prefix | group | entries |
|---|---|---:|
| `0x41201000` | GENERAL | 9 |
| `0x41202000` | ENGINE | 11 |
| `0x41203000` | OBJECT | 24 |
| `0x41204000` | SESSION | 9 |
| `0x41205000` | GROUP | 1 |
| `0x41206000` | PLAYER | 11 |
| `0x41207000` | PEER | 14 |
| `0x41208000` | VOICE | 12 |
| `0x41209000` | VIDEO | 7 |
| `0x4120a000` | TRANSPORT | 15 |
| `0x4120b000` | BANDWIDTH | 1 |
| `0x4120c000` | STREAMPACKER | 1 |
| `0x4120d000` | PUNCH | 3 |
| `0x4120e000` | RELAY | 3 |
| `0x4120f000` | CONTROLLERS | 1 |
| `0x41210000` | DOTNET | 1 |
| `0x41211000` | AAS | 1 |
| `0x41212000` | THREADPOOL | 2 |
| `0x41213000` | SERVERCOMMON | 1 |
| `0x41214000` | GRO | 1 |
| `0x412f8000` | TEST/SAMPLE/TOOL/DEBUG | 4 |

`Phoenix::Graffiti` appears twice (`0x41800800`, `0x41808000`) - both records exist, and the map
keys on the id, so both survive. `0x41800300 Phoenix::Rendering` is the subtree the renderer sits
under.

## The full table

`engine-phoenix-registry.tsv` holds the same data as columns
`order, frame_offset, id, name, string_address, family`.

| # | id | name |
|---:|---|---|
| 0 | `0x41200000` | `Storm` |
| 1 | `0x41800000` | `Phoenix` |
| 2 | `0x41800100` | `Phoenix::Databinding` |
| 3 | `0x41800200` | `Phoenix::String` |
| 4 | `0x41800300` | `Phoenix::Rendering` |
| 5 | `0x41800400` | `Phoenix::Effect` |
| 6 | `0x41800600` | `Phoenix::Widget` |
| 7 | `0x41800700` | `Phoenix::Animation` |
| 8 | `0x41800800` | `Phoenix::Graffiti` |
| 9 | `0x41800900` | `Phoenix::Scene` |
| 10 | `0x41800a00` | `Phoenix::Tools` |
| 11 | `0x41800b00` | `Phoenix::Event` |
| 12 | `0x41800c00` | `Phoenix::Profile` |
| 13 | `0x41800d00` | `Phoenix::Pool` |
| 14 | `0x41800e00` | `Phoenix::PoolManagement` |
| 15 | `0x41804000` | `Phoenix::Nest` |
| 16 | `0x41808000` | `Phoenix::Graffiti` |
| 17 | `0x4180c000` | `Phoenix::Atom` |
| 18 | `0x41810000` | `Phoenix::Libtess` |
| 19 | `0x41814000` | `Phoenix::Client` |
| 20 | `0x41818000` | `Phoenix::PWL` |
| 21 | `0x4181c000` | `Phoenix::UnitTests` |
| 22 | `0x41820000` | `Phoenix::PageAllocation` |
| 23 | `0x41201000` | `Storm::STORM_EAL_ID_GENERAL_DEFAULT` |
| 24 | `0x41201001` | `Storm::STORM_EAL_ID_GENERAL_TOUCH_BITS` |
| 25 | `0x41201002` | `Storm::STORM_EAL_ID_GENERAL_GUID` |
| 26 | `0x41201003` | `Storm::STORM_EAL_ID_GENERAL_SECURITY` |
| 27 | `0x41201004` | `Storm::STORM_EAL_ID_GENERAL_DNS_RESOLVER` |
| 28 | `0x41201005` | `Storm::STORM_EAL_ID_GENERAL_NETWORK_THREAD` |
| 29 | `0x41201006` | `Storm::STORM_EAL_ID_GENERAL_LOG_THREAD` |
| 30 | `0x41201007` | `Storm::STORM_EAL_ID_GENERAL_STRING` |
| 31 | `0x41201008` | `Storm::STORM_EAL_ID_GENERAL_TCALLOCATOR` |
| 32 | `0x41202000` | `Storm::STORM_EAL_ID_ENGINE_DEFAULT` |
| 33 | `0x41202001` | `Storm::STORM_EAL_ID_ENGINE_DYNAMIC_TYPE` |
| 34 | `0x41202002` | `Storm::STORM_EAL_ID_ENGINE_HANDLER_REF_ID` |
| 35 | `0x41202003` | `Storm::STORM_EAL_ID_ENGINE_EVENT_DISPATCHER` |
| 36 | `0x41202004` | `Storm::STORM_EAL_ID_ENGINE_ACTOR` |
| 37 | `0x41202005` | `Storm::STORM_EAL_ID_ENGINE_LOG` |
| 38 | `0x41202006` | `Storm::STORM_EAL_ID_ENGINE_STATE_MACHINE` |
| 39 | `0x41202007` | `Storm::STORM_EAL_ID_ENGINE_TIMER` |
| 40 | `0x41202008` | `Storm::STORM_EAL_ID_ENGINE_STATS` |
| 41 | `0x41202009` | `Storm::STORM_EAL_ID_ENGINE_CORE` |
| 42 | `0x4120200a` | `Storm::STORM_EAL_ID_ENGINE_DATA` |
| 43 | `0x41203000` | `Storm::STORM_EAL_ID_OBJECT_DEFAULT` |
| 44 | `0x41203001` | `Storm::STORM_EAL_ID_OBJECT_OBJECT` |
| 45 | `0x41203002` | `Storm::STORM_EAL_ID_OBJECT_OBJECT_ID` |
| 46 | `0x41203003` | `Storm::STORM_EAL_ID_OBJECT_LOOPBACK_EVENT` |
| 47 | `0x41203004` | `Storm::STORM_EAL_ID_OBJECT_LOOPBACK_DATA` |
| 48 | `0x41203005` | `Storm::STORM_EAL_ID_OBJECT_SERIALIZE_PEER` |
| 49 | `0x41203006` | `Storm::STORM_EAL_ID_OBJECT_SYNC_MEMENTO` |
| 50 | `0x41203007` | `Storm::STORM_EAL_ID_OBJECT_MASTER_ROLE_TRANSACTION` |
| 51 | `0x41203008` | `Storm::STORM_EAL_ID_OBJECT_PROXY` |
| 52 | `0x41203009` | `Storm::STORM_EAL_ID_OBJECT_PEER_GUID` |
| 53 | `0x4120300a` | `Storm::STORM_EAL_ID_OBJECT_PEER` |
| 54 | `0x4120300b` | `Storm::STORM_EAL_ID_OBJECT_PUBLISHED_CONNECTION` |
| 55 | `0x4120300c` | `Storm::STORM_EAL_ID_OBJECT_GROUP_HANDLER_INFO` |
| 56 | `0x4120300d` | `Storm::STORM_EAL_ID_OBJECT_AGENT` |
| 57 | `0x4120300e` | `Storm::STORM_EAL_ID_OBJECT_PROTOCOL_ENTRY` |
| 58 | `0x4120300f` | `Storm::STORM_EAL_ID_OBJECT_SIMULATION_CAMERA` |
| 59 | `0x41203010` | `Storm::STORM_EAL_ID_OBJECT_SESSION_DATA` |
| 60 | `0x41203011` | `Storm::STORM_EAL_ID_OBJECT_PEER_CHANNEL_PROTOCOL_ENTRY` |
| 61 | `0x41203012` | `Storm::STORM_EAL_ID_OBJECT_OBJECT_TYPE_REGISTRY` |
| 62 | `0x41203013` | `Storm::STORM_EAL_ID_OBJECT_OBJECT_GROUP_REGISTRY` |
| 63 | `0x41203014` | `Storm::STORM_EAL_ID_OBJECT_OBJECT_ROUTE` |
| 64 | `0x41203015` | `Storm::STORM_EAL_ID_OBJECT_SCAN_INFO` |
| 65 | `0x41203016` | `Storm::STORM_EAL_ID_OBJECT_LATENCY` |
| 66 | `0x41203017` | `Storm::STORM_EAL_ID_OBJECT_EVENT` |
| 67 | `0x41204000` | `Storm::STORM_EAL_ID_SESSION_DEFAULT` |
| 68 | `0x41204001` | `Storm::STORM_EAL_ID_SESSION_TICKET` |
| 69 | `0x41204002` | `Storm::STORM_EAL_ID_SESSION_SESSION` |
| 70 | `0x41204003` | `Storm::STORM_EAL_ID_SESSION_SESSION_INFO` |
| 71 | `0x41204004` | `Storm::STORM_EAL_ID_SESSION_SESSION_PEER` |
| 72 | `0x41204005` | `Storm::STORM_EAL_ID_SESSION_SESSION_PEER_INFO` |
| 73 | `0x41204006` | `Storm::STORM_EAL_ID_SESSION_SESSION_TABLE` |
| 74 | `0x41204007` | `Storm::STORM_EAL_ID_SESSION_SESSION_JOIN_ATTACHMENT` |
| 75 | `0x41204008` | `Storm::STORM_EAL_ID_SESSION_SESSION_STREAM_HANDLER` |
| 76 | `0x41205000` | `Storm::STORM_EAL_ID_GROUP_DEFAULT` |
| 77 | `0x41214000` | `Storm::STORM_EAL_ID_GRO_DEFAULT` |
| 78 | `0x41206000` | `Storm::STORM_EAL_ID_PLAYER_DEFAULT` |
| 79 | `0x41206001` | `Storm::STORM_EAL_ID_PLAYER_DESCRIPTOR` |
| 80 | `0x41206002` | `Storm::STORM_EAL_ID_PLAYER_PLAYER_DATA` |
| 81 | `0x41206003` | `Storm::STORM_EAL_ID_PLAYER_SESSION_DATA` |
| 82 | `0x41206004` | `Storm::STORM_EAL_ID_PLAYER_PLAYER_INFO` |
| 83 | `0x41206005` | `Storm::STORM_EAL_ID_PLAYER_SESSION_INFO` |
| 84 | `0x41206006` | `Storm::STORM_EAL_ID_PLAYER_FOLLOW_HOST_DATA` |
| 85 | `0x41206007` | `Storm::STORM_EAL_ID_PLAYER_ACCEPT_DATA` |
| 86 | `0x41206008` | `Storm::STORM_EAL_ID_PLAYER_REQUEST_OUT_DATA` |
| 87 | `0x41206009` | `Storm::STORM_EAL_ID_PLAYER_REQUEST_ADD_DATA` |
| 88 | `0x4120600a` | `Storm::STORM_EAL_ID_PLAYER_MESSAGE` |
| 89 | `0x41207000` | `Storm::STORM_EAL_ID_PEER_DEFAULT` |
| 90 | `0x41207001` | `Storm::STORM_EAL_ID_PEER_TRANSMISSION_HISTORY` |
| 91 | `0x41207002` | `Storm::STORM_EAL_ID_PEER_TRANSMISSION` |
| 92 | `0x41207003` | `Storm::STORM_EAL_ID_PEER_TRANSMISSION_ID` |
| 93 | `0x41207004` | `Storm::STORM_EAL_ID_PEER_TRANSMISSION_MESSAGE` |
| 94 | `0x41207005` | `Storm::STORM_EAL_ID_PEER_MESSAGE_DELIVERY_ENTRY` |
| 95 | `0x41207006` | `Storm::STORM_EAL_ID_PEER_MESSAGE_SORTER` |
| 96 | `0x41207007` | `Storm::STORM_EAL_ID_PEER_MESSAGE_PROXY` |
| 97 | `0x41207008` | `Storm::STORM_EAL_ID_PEER_MESSAGE_NET_ORDER` |
| 98 | `0x41207009` | `Storm::STORM_EAL_ID_PEER_PING_AGENT` |
| 99 | `0x4120700a` | `Storm::STORM_EAL_ID_PEER_PING_REQUEST` |
| 100 | `0x4120700b` | `Storm::STORM_EAL_ID_PEER_PROXY` |
| 101 | `0x4120700c` | `Storm::STORM_EAL_ID_PEER_REFRESH_RATE` |
| 102 | `0x4120700d` | `Storm::STORM_EAL_ID_PEER_TRANSMISSION_OBSERVER` |
| 103 | `0x41208000` | `Storm::STORM_EAL_ID_VOICE_DEFAULT` |
| 104 | `0x41208001` | `Storm::STORM_EAL_ID_VOICE_ENCODER` |
| 105 | `0x41208002` | `Storm::STORM_EAL_ID_VOICE_DECODER` |
| 106 | `0x41208003` | `Storm::STORM_EAL_ID_VOICE_CAPTURE` |
| 107 | `0x41208004` | `Storm::STORM_EAL_ID_VOICE_PLAYBACK` |
| 108 | `0x41208005` | `Storm::STORM_EAL_ID_VOICE_ENGINE` |
| 109 | `0x41208006` | `Storm::STORM_EAL_ID_VOICE_BUFFER` |
| 110 | `0x41208007` | `Storm::STORM_EAL_ID_VOICE_CONTROLLER` |
| 111 | `0x41208008` | `Storm::STORM_EAL_ID_VOICE_DEVICE` |
| 112 | `0x41208009` | `Storm::STORM_EAL_ID_VOICE_MANAGER` |
| 113 | `0x4120800a` | `Storm::STORM_EAL_ID_VOICE_TEXT_TO_SPEECH` |
| 114 | `0x4120800b` | `Storm::STORM_EAL_ID_VOICE_SPEECH_TO_TEXT` |
| 115 | `0x41209000` | `Storm::STORM_EAL_ID_VIDEO_DEFAULT` |
| 116 | `0x41209001` | `Storm::STORM_EAL_ID_VIDEO_ENCODER` |
| 117 | `0x41209002` | `Storm::STORM_EAL_ID_VIDEO_DECODER` |
| 118 | `0x41209003` | `Storm::STORM_EAL_ID_VIDEO_CAPTURE` |
| 119 | `0x41209004` | `Storm::STORM_EAL_ID_VIDEO_PLAYBACK` |
| 120 | `0x41209005` | `Storm::STORM_EAL_ID_VIDEO_ENGINE` |
| 121 | `0x41209006` | `Storm::STORM_EAL_ID_VIDEO_BUFFER` |
| 122 | `0x4120a000` | `Storm::STORM_EAL_ID_TRANSPORT_DEFAULT` |
| 123 | `0x4120a001` | `Storm::STORM_EAL_ID_TRANSPORT_IPADDRESS` |
| 124 | `0x4120a002` | `Storm::STORM_EAL_ID_TRANSPORT_PACKET` |
| 125 | `0x4120a003` | `Storm::STORM_EAL_ID_TRANSPORT_PEERDESCRIPTOR` |
| 126 | `0x4120a004` | `Storm::STORM_EAL_ID_TRANSPORT_NETWORK_MANAGER` |
| 127 | `0x4120a005` | `Storm::STORM_EAL_ID_TRANSPORT_TRANSPORT_MANAGER` |
| 128 | `0x4120a006` | `Storm::STORM_EAL_ID_TRANSPORT_LINK` |
| 129 | `0x4120a007` | `Storm::STORM_EAL_ID_TRANSPORT_SDA` |
| 130 | `0x4120a008` | `Storm::STORM_EAL_ID_TRANSPORT_CONNECTION` |
| 131 | `0x4120a009` | `Storm::STORM_EAL_ID_TRANSPORT_HANDLER_REF_ID` |
| 132 | `0x4120a00a` | `Storm::STORM_EAL_ID_TRANSPORT_ROUTING_PROTOCOL_MANAGER` |
| 133 | `0x4120a00b` | `Storm::STORM_EAL_ID_TRANSPORT_ROUTING_PROTOCOL_MESSAGE_HANDLER` |
| 134 | `0x4120a00c` | `Storm::STORM_EAL_ID_TRANSPORT_SOCKET` |
| 135 | `0x4120a00d` | `Storm::STORM_EAL_ID_TRANSPORT_EMULATOR` |
| 136 | `0x4120a00e` | `Storm::STORM_EAL_ID_TRANSPORT_LINK_MANAGER` |
| 137 | `0x4120b000` | `Storm::STORM_EAL_ID_BANDWIDTH_DEFAULT` |
| 138 | `0x4120c000` | `Storm::STORM_EAL_ID_STREAMPACKER_DEFAULT` |
| 139 | `0x4120d000` | `Storm::STORM_EAL_ID_PUNCH_DEFAULT` |
| 140 | `0x4120d001` | `Storm::STORM_EAL_ID_PUNCH_CLIENT` |
| 141 | `0x4120d002` | `Storm::STORM_EAL_ID_PUNCH_SERVER` |
| 142 | `0x4120e000` | `Storm::STORM_EAL_ID_RELAY_DEFAULT` |
| 143 | `0x4120e001` | `Storm::STORM_EAL_ID_RELAY_CLIENT` |
| 144 | `0x4120e002` | `Storm::STORM_EAL_ID_RELAY_SERVER` |
| 145 | `0x4120f000` | `Storm::STORM_EAL_ID_CONTROLLERS_DEFAULT` |
| 146 | `0x41210000` | `Storm::STORM_EAL_ID_DOTNET_DEFAULT` |
| 147 | `0x41211000` | `Storm::STORM_EAL_ID_AAS_DEFAULT` |
| 148 | `0x41212000` | `Storm::STORM_EAL_ID_THREADPOOL_BEGIN` |
| 149 | `0x41212200` | `Storm::STORM_EAL_ID_THREADPOOL_END` |
| 150 | `0x41213000` | `Storm::STORM_EAL_ID_SERVERCOMMON_DEFAULT` |
| 151 | `0x412f80d3` | `Storm::STORM_EAL_ID_TEST_DEFAULT` |
| 152 | `0x412f90d4` | `Storm::STORM_EAL_ID_SAMPLE_DEFAULT` |
| 153 | `0x412fa0d5` | `Storm::STORM_EAL_ID_TOOL_DEFAULT` |
| 154 | `0x412fb0d6` | `Storm::STORM_EAL_ID_DEBUG_DEFAULT` |

## Limits

- The ids are opaque 32-bit registry keys. The `0x4120n00m` / `0x4180n00m` shape is an
  observation, not a decoding rule; no consumer that interprets the bits has been read.
- `Storm` here is the *name in the table*. That it is Ubisoft's networking/EAL middleware is
  supported by the group names (`SESSION`, `PEER`, `TRANSPORT`, `RELAY`, `VOICE`, `VIDEO`), not by
  an external symbol.
- The builder is reached from static initialisation; nothing in this document depends on a
  running game.

## Reproduce

```
# A - decompiler text (needs the Ghidra project)
ghidra.ps1 --project ghproj_fxo py-query --expr "print(session.decompile('1400010b0')['code'])"
python tools\annore\re\phoenix_table.py Anno1800.exe phoenix_reg.c phoenix-table.tsv

# B - machine code (no Ghidra, reads the exe bytes)
python tools\annore\re\verify_phoenix_frame.py Anno1800.exe engine-phoenix-registry.tsv out.tsv
python tools\annore\re\render_registry_doc.py out.tsv
```
