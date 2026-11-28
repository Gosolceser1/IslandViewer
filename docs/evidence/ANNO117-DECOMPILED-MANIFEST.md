# Anno 117 — BezierPath decompilation manifest

Game: 117        Topic: decompiled
Status: current
Last verified: 2026-11-09 (doc)
Supersedes: -        Superseded by: -

55 files, 12226 lines of decompiled code.

> **Verified 2026-11-09 (Anno 117)** — see [VERIFICATION-2026-11-09.md](ANNO117-DECOMPILED-VERIFICATION-2026-11-09.md).
> The file names are labels from the dump session, not established roles: of 55 labels **17
> CONFIRMED, 32 WRONG, 3 IMPRECISE, 3 UNVERIFIED**. Only about half of this set is BezierPath. The rest is the rdsdk **Fx** tween
> library (`Fx`, `FxLerp`, `FxLoop`, `FxCollection`, …) and the embedded **Luau** VM (table get/set,
> push closure/string, pseudo-index). Line 1 of every `.c` file now carries its verdict. This note is
> lost if `tools/annore/build_manifest.py` regenerates this file.

| file | lines |
|---|---:|
| `asset_schema_0x143b3a010.c` | 4288 |
| `assign_default_profile_0x14272c2e0.c` | 358 |
| `bezier_addpoint_0x14227e330.c` | 19 |
| `bezier_addpoint_helper_0x14227e570.c` | 8 |
| `bezier_addpoint_impl_0x14227e3b0.c` | 46 |
| `bezier_addpoint_post_0x14227ebb0.c` | 309 |
| `bezier_calculate_approximation_0x1440d6400.c` | 11 |
| `bezier_caller_0x1440d2f70.c` | 2310 |
| `bezier_curve_0x142ca4ab0.c` | 59 |
| `bezier_func_0x14227e4c0.c` | 30 |
| `bezier_func_0x14227f480.c` | 265 |
| `bezier_func_0x142281710.c` | 24 |
| `bezier_func_0x1422a12b0.c` | 28 |
| `bezier_func_0x143465fe0.c` | 7 |
| `bezier_func_0x1438b3220.c` | 7 |
| `bezier_func_0x143b64f7c.c` | 7 |
| `bezier_func_0x1440d6210.c` | 8 |
| `bezier_func_0x1440d6220.c` | 8 |
| `bezier_func_0x1440d6400.c` | 11 |
| `bezier_func_0x1440e1c30.c` | 10 |
| `bezier_func_0x1440e1c40.c` | 10 |
| `bezier_func_0x1440ea2f0.c` | 247 |
| `bezier_func_0x1440ea750.c` | 247 |
| `bezier_func_0x1440eabb0.c` | 247 |
| `bezier_func_0x1440eb010.c` | 247 |
| `bezier_func_0x1440eb470.c` | 247 |
| `bezier_func_0x1440eb8d0.c` | 247 |
| `bezier_func_0x1440ebd30.c` | 247 |
| `bezier_func_0x1440ec190.c` | 386 |
| `bezier_func_0x144e44140.c` | 25 |
| `bezier_func_0x144e44180.c` | 30 |
| `bezier_func_0x145242948.c` | 31 |
| `bezier_get_approximation_position_0x14a3c4d40.c` | 172 |
| `bezier_length_recompute_0x14a3c40f0.c` | 47 |
| `bezier_member_fetch_0x144be8a90.c` | 39 |
| `bezier_member_lookup_byname_0x144be9730.c` | 27 |
| `bezier_method_register2_0x144bea080.c` | 76 |
| `bezier_method_register_0x144be98c0.c` | 65 |
| `bezier_point_math_0x144bf4de0.c` | 45 |
| `bezier_props_register_0x142a71730.c` | 30 |
| `bezier_reader_0x1440e8370.c` | 386 |
| `bezier_reset_0x14227e2a0.c` | 28 |
| `bezier_reset_helper_0x142280980.c` | 78 |
| `bezier_resolve_helper2_0x140e7bef0.c` | 49 |
| `bezier_resolve_helper3_0x140e7bb40.c` | 227 |
| `bezier_resolve_helper_0x140e7d450.c` | 277 |
| `bezier_resolve_member_0x140e7d8d0.c` | 46 |
| `bezier_segment_0x14227e690.c` | 239 |
| `bezier_value_call2_0x140b93a00.c` | 40 |
| `bezier_value_call_0x140b940a0.c` | 62 |
| `bezier_value_compare_0x144bf5410.c` | 83 |
| `bezier_value_convert_0x144bf3ce0.c` | 53 |
| `bezier_value_type3_0x144bf4c90.c` | 43 |
| `bezier_value_type5_0x144bf4d70.c` | 22 |
| `bezier_vector_grow_0x142280c80.c` | 68 |
