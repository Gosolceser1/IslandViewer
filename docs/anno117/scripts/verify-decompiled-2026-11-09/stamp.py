# Replace the EMPTY first line of each Anno 117 decompiled dump with a one-line verification verdict.
# Line counts are unchanged, so MANIFEST.md stays correct. Refuses to touch a file whose line 1 is not
# empty (or already stamped by this script).
import os, sys
D = sys.argv[1]
TAG = "/* VERIFIED 2026-11-09 (Anno 117, ghproj_117 + shipped data; VERIFICATION-2026-11-09.md): "
V = {
 "asset_schema_0x143b3a010.c": "CONFIRMED: 1,058 string LEAs, all 1,058 are shipped XML tags. 'builder' role UNVERIFIED.",
 "assign_default_profile_0x14272c2e0.c": "CONFIRMED: only code ref to \"AssignDefaultProfile\" (0x14272c8b9); compares \"InheritedIndex\".",
 "bezier_addpoint_0x14227e330.c": "CONFIRMED: BezierPath:AddPoint (bound at 0x1440d5564), forwards to 0x14227e3b0.",
 "bezier_addpoint_helper_0x14227e570.c": "IMPRECISE name: JMP thunk to 0x14a3c40f0 = bounding-box recompute (also called by DeletePoint).",
 "bezier_addpoint_impl_0x14227e3b0.c": "CONFIRMED: appends a 0x3C-byte point, then bounds (0x14227e570) + tessellate (0x14227ebb0); returns index.",
 "bezier_addpoint_post_0x14227ebb0.c": "WRONG name 'addpoint_post': the tessellator (CalculateApproximation target); rebuilds the 24-byte array at +0x38, writes +0x2c and total length +0x68.",
 "bezier_calculate_approximation_0x1440d6400.c": "CONFIRMED: BezierPath:CalculateApproximation (0x1440d5642) = XOR R8D,R8D; JMP 0x14227ebb0. Same function as bezier_func_0x1440d6400.c.",
 "bezier_caller_0x1440d2f70.c": "WRONG scope: registers the whole rdsdk Luau namespace (EasingType, FxState, Fx, FxCallback ... FxRotate3D and BezierPath), not a BezierPath-only binding and not a caller.",
 "bezier_curve_0x142ca4ab0.c": "CONFIRMED: BezierCurve property parser; offsets, defaults (1/6, 0.1, 0.001, 0xffff00ff) and FNV-1a name hashes 8/8.",
 "bezier_func_0x14227e4c0.c": "CONFIRMED: BezierPath:DeletePoint (0x1440d55db); memmove 0x145243590, end -= 0x3C, bounds, tessellate, tangents.",
 "bezier_func_0x14227f480.c": "CONFIRMED: BezierPath:GetApproximationDirection (0x1440d5761).",
 "bezier_func_0x142281710.c": "WRONG class: FxCollection:Add (0x1440d4083 -> \"Add\"), not a BezierPath method (BEZIERPATH.md called it State).",
 "bezier_func_0x1422a12b0.c": "WRONG class: Fx 'Factor' setter (0x1440d398e -> \"Factor\"), not BezierPath (BEZIERPATH.md called it Update).",
 "bezier_func_0x143465fe0.c": "CONFIRMED: BezierPath TangentScale setter (0x1440d5902), VMOVSS [RCX+0x20],XMM1.",
 "bezier_func_0x1438b3220.c": "WRONG class: Fx:Update (0x1440d38ff -> \"Update\"), a vtable+0x10 jump (BEZIERPATH.md called it Stop).",
 "bezier_func_0x143b64f7c.c": "WRONG class: Fx:Play (0x1440d3793 -> \"Play\"), a vtable+0x8 jump.",
 "bezier_func_0x1440d6210.c": "WRONG class: Fx 'Duration' setter (0x1440d3a22 -> \"Duration\"), float at +8 (BEZIERPATH.md called it Factor).",
 "bezier_func_0x1440d6220.c": "WRONG class: Fx 'EasingType' setter (0x1440d3aef -> \"EasingType\"), int at +0x14; Fx, not BezierPath.",
 "bezier_func_0x1440d6400.c": "CONFIRMED: duplicate of bezier_calculate_approximation_0x1440d6400.c (same function).",
 "bezier_func_0x1440e1c30.c": "WRONG class: FxLerp:SetEasingType (0x1440d453d), int at +0x14 (BEZIERPATH.md called it SetDuration).",
 "bezier_func_0x1440e1c40.c": "WRONG class: FxLerp:SetDuration (0x1440d44e8), float at +8 (BEZIERPATH.md called it SetCallback).",
 "bezier_func_0x1440ea2f0.c": "WRONG: Luau class registrar for \"FxPingPong\" (same template as 0x1440e8370), not a BezierPath stub.",
 "bezier_func_0x1440ea750.c": "WRONG: Luau class registrar for \"FxModify\", not a BezierPath stub.",
 "bezier_func_0x1440eabb0.c": "WRONG: Luau class registrar for \"FxLoop\", not a BezierPath stub.",
 "bezier_func_0x1440eb010.c": "WRONG: Luau class registrar for \"FxLerp\", not a BezierPath stub.",
 "bezier_func_0x1440eb470.c": "WRONG: Luau class registrar for \"FxDelay\", not a BezierPath stub.",
 "bezier_func_0x1440eb8d0.c": "WRONG: Luau class registrar for \"FxCollection\", not a BezierPath stub.",
 "bezier_func_0x1440ebd30.c": "WRONG: Luau class registrar for \"FxCallback\", not a BezierPath stub.",
 "bezier_func_0x1440ec190.c": "WRONG: Luau class registrar for \"Fx\" (instruction-identical to 0x1440e8370 except name/len/hash), not a BezierPath stub.",
 "bezier_func_0x144e44140.c": "WRONG class: FxLoop:SetLoopCount (0x1440d4766); the \"(knN\" strncpy is a store of 1e9f (0x4e6e6b28) to +8.",
 "bezier_func_0x144e44180.c": "WRONG class: FxLoop:SetFxToLoop (0x1440d470f) (BEZIERPATH.md called it SetEasingType).",
 "bezier_func_0x145242948.c": "CONFIRMED behaviour: CRT sqrtf error path (NaN quiet, negative -> handler, else SQRTSS); the name is a BN library match.",
 "bezier_get_approximation_position_0x14a3c4d40.c": "CONFIRMED: BezierPath:GetApproximationPosition, bound as 0x14227f1e0 = JMP 0x14a3c4d40.",
 "bezier_length_recompute_0x14a3c40f0.c": "WRONG name: recomputes the AABB, +0x50 min / +0x5c max (FLT_MAX init, vminss/vmaxss over point xyz); no length.",
 "bezier_member_fetch_0x144be8a90.c": "WRONG name: Luau pseudo-index -> TValue* (-10002/-10001/-10000 = 0xffffd8ee/ef/f0, upvalues); no member fetch.",
 "bezier_member_lookup_byname_0x144be9730.c": "WRONG name: pushes an interned string (tag 5) from (ptr,len); no lookup.",
 "bezier_method_register2_0x144bea080.c": "WRONG name: table raw-set t[top-2]=top-1 at a stack index (readonly check, GC barrier, pop 2).",
 "bezier_method_register_0x144be98c0.c": "WRONG name: pushes a new C closure (tag 7) from (fn, debugname, nup, cont); registration is the following set.",
 "bezier_point_math_0x144bf4de0.c": "WRONG name: Luau table get by key (tag 0 nil, 3 number -> 0x144bf4c90, 5 string -> 0x144bf4d70, else hash).",
 "bezier_props_register_0x142a71730.c": "CONFIRMED: BezierPath property parser; 3 literals, lengths 0x13/0x17/0x16, targets +0x10/+0x11/+0x18.",
 "bezier_reader_0x1440e8370.c": "WRONG name: Luau class (usertype) registrar for \"BezierPath\", same template as 0x1440ec190 \"Fx\"; reads no asset data.",
 "bezier_reset_0x14227e2a0.c": "CONFIRMED + wider: BezierPath:Reset clears both vectors and restores ALL defaults (+0x20..+0x30, +0x50..+0x64).",
 "bezier_reset_helper_0x142280980.c": "IMPRECISE name: resize(n) of the 0x3C-byte point vector (Reset passes 0).",
 "bezier_resolve_helper2_0x140e7bef0.c": "UNVERIFIED role: Luau stack shuffling + light-userdata key 0xc1a for class setup; 'resolve' not shown.",
 "bezier_resolve_helper3_0x140e7bb40.c": "UNVERIFIED role: metatable setup using __index/__newindex/__metatable; 'resolve' not shown.",
 "bezier_resolve_helper_0x140e7d450.c": "UNVERIFIED role: builds the optional \"const \"-prefixed type name and the metatable; 'resolve' not shown.",
 "bezier_resolve_member_0x140e7d8d0.c": "WRONG name: moves a stack-reference object, stores the name pointer, pops leftovers; no lookup.",
 "bezier_segment_0x14227e690.c": "IMPRECISE name: per-point tangent update from neighbours (Closed wrap +0x2c, TangentScale +0x20).",
 "bezier_value_call2_0x140b93a00.c": "WRONG name: pushes a light-userdata key (tag 2), table get at index, returns result tag; no call.",
 "bezier_value_call_0x140b940a0.c": "WRONG name: pushes a light-userdata key below the value, then table set at index; no call.",
 "bezier_value_compare_0x144bf5410.c": "CONFIRMED: table-key equality by tag (bool, lightuserdata, number, vector3, pointer).",
 "bezier_value_convert_0x144bf3ce0.c": "WRONG name: hash main-position of a key (Murmur mix for numbers, 73856093/19349663/83492791 for vectors); no conversion.",
 "bezier_value_type3_0x144bf4c90.c": "WRONG meaning: tag 3 = NUMBER; get by integer key (array part key-1 < +8, else hash).",
 "bezier_value_type5_0x144bf4d70.c": "CONFIRMED refined: get by STRING key (tag 5), bucket = hash(+0x10) & ((1<<lsizenode)-1).",
 "bezier_vector_grow_0x142280c80.c": "CONFIRMED: grow/reallocate of the 0x3C-byte vector, max_size 0x444444444444444 = UINT64_MAX/60.",
}
missing = [f for f in sorted(os.listdir(D)) if f.endswith('.c') and f not in V]
extra = [f for f in V if not os.path.exists(os.path.join(D, f))]
if missing or extra:
    print("missing verdicts:", missing, "no such file:", extra); sys.exit(1)
for f, text in V.items():
    p = os.path.join(D, f)
    raw = open(p, 'rb').read()
    nl = raw.find(b'\n')
    first = raw[:nl].rstrip(b'\r')
    if first.startswith(TAG.encode()):
        first = b''  # re-stamp
    if first != b'':
        print("SKIP (line 1 not empty):", f); continue
    body = raw[nl:]
    eol = b'\r\n' if raw[nl - 1:nl] == b'\r' else b''
    new = (TAG + text + " */").encode('utf-8') + (raw[nl - 1:nl] if eol else b'') + body
    before = raw.count(b'\n'); after = new.count(b'\n')
    assert before == after, f
    open(p, 'wb').write(new)
print("stamped", len(V))
