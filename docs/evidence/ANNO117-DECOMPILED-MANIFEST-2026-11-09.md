# Anno 117 — BezierPath full dump manifest (2026-11-09)

Game: 117        Topic: decompiled
Status: current
Last verified: 2026-11-10 (mtime)
Supersedes: -        Superseded by: -

37 files, 2911 lines. Line 1 of each file gives address, role, status (CONFIRMED / INFERRED / OBSERVED / UNVERIFIED) and the instruction evidence. The doc that uses them: `docs/anno117/BEZIERPATH.md`.

| file | lines | status |
|---|---:|---|
| `bezier_approx_binary_search_0x14227fa30.c` | 27 | CONFIRMED |
| `bezier_approx_lookup_a_0x14a3cee00.c` | 30 | INFERRED |
| `bezier_approx_lookup_b_0x14a3cfcb0.c` | 30 | INFERRED |
| `bezier_curve_dtor_0x14227e220.c` | 14 | CONFIRMED |
| `bezier_curve_group_serialize_0x142c96f40.c` | 55 | CONFIRMED |
| `bezier_curve_make_shared_0x140e86880.c` | 31 | CONFIRMED |
| `bezier_curve_make_two_point_0x140e84dd0.c` | 14 | CONFIRMED |
| `bezier_path_component_ctor_0x14d885cc0.c` | 22 | CONFIRMED |
| `bezier_path_component_dtor_0x142c906f0.c` | 15 | CONFIRMED |
| `bezier_path_component_name_thunk_0x142c90750.c` | 25 | CONFIRMED |
| `bezier_path_component_serialize_Path_0x142c907a0.c` | 197 | CONFIRMED |
| `bezier_point_serialize_0x142280f20.c` | 81 | CONFIRMED |
| `bezier_points_serialize_0x14a3d0370.c` | 98 | CONFIRMED |
| `bezier_subdivide_0x14227fa80.c` | 322 | INFERRED |
| `bezier_u0_bracket_fetch_0x142280350.c` | 255 | CONFIRMED |
| `curve_map_find_or_insert_0x142d6db70.c` | 112 | OBSERVED |
| `curve_sampler_u0_lerp_0x143c68550.c` | 412 | CONFIRMED |
| `get_ApproximationPointCount_0x142cd47c0.c` | 10 | CONFIRMED |
| `get_CurvePointCount_0x142c8aa00.c` | 13 | CONFIRMED |
| `get_Length_0x14050eee0.c` | 10 | CONFIRMED |
| `get_Maximum_0x1428b9cd0.c` | 10 | CONFIRMED |
| `get_Minimum_0x14063e050.c` | 10 | CONFIRMED |
| `get_TangentScale_0x140be9a30.c` | 10 | CONFIRMED |
| `lua_BezierPath_call_ctor_0x1440e56e0.c` | 72 | INFERRED |
| `lua_bind_Closed_property_0x1440e0ef0.c` | 61 | CONFIRMED |
| `lua_wrap_AddPoint_0x1440f8400.c` | 63 | CONFIRMED |
| `lua_wrap_CalculateApproximation_0x1440f8720.c` | 26 | CONFIRMED |
| `lua_wrap_DeletePoint_0x1440f85d0.c` | 52 | CONFIRMED |
| `lua_wrap_GetApproximationDirection_0x1440f89a0.c` | 73 | CONFIRMED |
| `lua_wrap_GetApproximationPosition_0x1440f87a0.c` | 76 | CONFIRMED |
| `lua_wrap_Reset_0x1440f8320.c` | 41 | CONFIRMED |
| `lua_wrap_TangentScale_set_0x1440f8fc0.c` | 52 | CONFIRMED |
| `owner_ctor_vt14578b5c0_0x1433c3b00.c` | 68 | OBSERVED |
| `owner_ctor_vt1457d36c0_0x1436645b0.c` | 48 | OBSERVED |
| `owner_tessellate_plus_a8_0x14362a450.c` | 11 | OBSERVED |
| `race_track_path_build_0x143629700.c` | 180 | OBSERVED |
| `u0_sampler_caller_0x143c68060.c` | 285 | OBSERVED |
