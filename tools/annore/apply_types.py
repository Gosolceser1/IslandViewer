"""
apply_types.py -- create and apply the confirmed Anno 1800 render data types with PyGhidra.

Target project (disposable, WRITABLE):
    <ANNO_PROJECT_ROOT or %TEMP%\\opencode\\annore>\\ghproj_renderers   (program Anno1800.exe)

What is created
    CEngineTier      0x58   embedded per-tier view/LOD settings
    float3           0x0C   x,y,z
    CEngineSettings  0x1B8  engine settings object (DAT_1462bc5e8)
    CAmbientSettings >=0xB6C ambient/water settings (lower bound = last known field end)
    CPass            0xF8   one render pass object
    CRenderEngine    >=0x400 PARTIAL: only the pass vector at +0x348 is evidenced

What is applied
    DAT_1462bc5e8        -> CEngineSettings *      (setter: FUN_141c34cd0 param_1, alloc 0x1B8)
    FUN_141c352e0 param1 -> CEngineSettings *
    FUN_141c423d0 param2 -> CPass *
    DAT_1462d7748        -> CRenderEngine *        (pass array at +0x348 becomes CPass **)

Rejected / skipped, with the evidence (see also the comments at each site)
    FUN_141c3f7b0 param1 is NOT CEngineSettings -- it is rd3d::CRenderEngine (writes +0x408,
        sizeof(CEngineSettings)=0x1B8, and separately allocates the settings at 0x141c3f7ff).
        Applying it produced fabricated fields, so it was reverted; --apply-3f7b0 re-tests it.
    FUN_141dab7f0 is `bool f(void)` (19 bytes, no parameters) -- nothing to type.
    CEngineSettings+0x40 "13-byte quality order" is contradicted by 0x141c427e8
        MOVSD XMM0,qword ptr [RDX + 0x40] (double) and 0x141c427ed MOV EAX,[RDX + 0x48]
        (dword); only those widths are modelled, under unknown_ names.

Every byte that is not backed by an instruction or the supplied field map stays undefined
and is named unknown_XX, per AGENTS.md ("unknown gaps stay undefined bytes").

Usage
    python apply_types.py                 # create + apply everything, save, decompile
    python apply_types.py --dry-run       # create + apply in memory, no save
    python apply_types.py --revert KEY    # revert one application (repeatable), save
    python apply_types.py --decomp ADDR.. # just decompile the given addresses
    python apply_types.py --status        # show what is currently applied
    python apply_types.py --apply-3f7b0   # re-test the rejected param_1 of 0x141c3f7b0
"""

import os
import sys

import ghidra_session as gs

# Paths are derived, never typed in (tools\PROJECT-AUDIT-TOOLS.md §3.1). install_dir() and
# project_root() honour ANNO_GHIDRA_INSTALL_DIR / GHIDRA_INSTALL_DIR and ANNO_PROJECT_ROOT, and
# install_dir() validates the candidate before returning it.
GHIDRA = gs.install_dir()
PROJ_DIR = os.environ.get("ANNO_TYPES_PROJECT_DIR") or os.path.join(gs.project_root(), "ghproj_renderers")
PROJ_NAME = os.environ.get("ANNO_TYPES_PROJECT") or "Anno1800"
# The addresses in this file are Anno 1800's; the program is overridable so the guard below can
# report "wrong game" instead of typing 1800 addresses into another executable's project.
PROGRAM = os.environ.get("ANNO_TYPES_PROGRAM") or "Anno1800.exe"

# setdefault, not assignment: a caller that already exported GHIDRA_INSTALL_DIR keeps their value.
os.environ.setdefault("GHIDRA_INSTALL_DIR", GHIDRA)
import pyghidra

pyghidra.start()

from ghidra.base.project import GhidraProject
from ghidra.util.task import ConsoleTaskMonitor
from ghidra.app.decompiler import DecompInterface
from ghidra.program.model.data import (
    StructureDataType,
    ArrayDataType,
    PointerDataType,
    FloatDataType,
    DoubleDataType,
    IntegerDataType,
    UnsignedIntegerDataType,
    ByteDataType,
    Undefined1DataType,
    Undefined8DataType,
    VoidDataType,
    CategoryPath,
    DataTypeConflictHandler,
)
from ghidra.program.model.pcode import HighFunctionDBUtil
from ghidra.program.model.pcode.HighFunctionDBUtil import ReturnCommitOption
from ghidra.program.model.symbol import SourceType

MONITOR = ConsoleTaskMonitor()

# ---------------------------------------------------------------------------
# struct construction helpers
# ---------------------------------------------------------------------------

F32 = FloatDataType()
U32 = UnsignedIntegerDataType()
I32 = IntegerDataType()
U8 = ByteDataType()
VOIDP = VoidDataType()  # used through PointerDataType below


def add(st, dt, name, comment=""):
    """StructureDataType.add always needs the 3-arg form."""
    return st.add(dt, name, comment)


def ptr(dtm, dt):
    """Pointer sized by the *program's* data organization (8 bytes here), not the
    standalone 32-bit default that plain PointerDataType() would use."""
    return PointerDataType(dt, dtm)


def newstruct(dtm, name):
    """StructureDataType must be tied to the program DTM, otherwise its components are
    packed with the standalone 32-bit data organization and every pointer becomes 4 bytes."""
    return StructureDataType(CategoryPath.ROOT, name, 0, dtm)


def pad(st, size, tag):
    """Fill `size` bytes with undefined bytes named unknown_<tag>."""
    if size <= 0:
        return
    add(st, ArrayDataType(Undefined1DataType(), size, -1), "unknown_%s" % tag,
           "unmapped bytes (no instruction evidence)")


def f32(st, off, name, comment=""):
    add(st, F32, name, comment)


def build_float3(dtm):
    st = newstruct(dtm, "float3")
    add(st, F32, "x")
    add(st, F32, "y")
    add(st, F32, "z")
    return dtm.addDataType(st, DataTypeConflictHandler.REPLACE_HANDLER)


def build_engine_tier(dtm):
    """CEngineTier, 0x58 -- supplied field map, embedded at CEngineSettings+0x90."""
    st = newstruct(dtm, "CEngineTier")
    add(st, F32, "ViewDistance", "map +0x00")
    add(st, F32, "ViewDistanceSquared", "map +0x04")
    add(st, F32, "ObjectViewDistance", "map +0x08")
    add(st, F32, "ObjectViewDistanceSquared", "map +0x0C")
    add(st, F32, "ClusterStartDistance", "map +0x10")
    add(st, F32, "ClusterStartDistanceSquared", "map +0x14")
    add(st, F32, "ClusterViewDistance", "map +0x18")
    add(st, F32, "ClusterViewDistanceSquared", "map +0x1C")
    add(st, F32, "TerrainCacheSizeFactor", "map +0x20")
    add(st, F32, "DClusterCacheSizeFactor", "map +0x24")
    add(st, F32, "MinimumObjectSizeInPixels", "map +0x28")
    add(st, F32, "PropFadeDistanceMultiplier", "map +0x2C")
    for i in range(5):
        add(st, F32, "LOD%d" % i, "map +%#04x" % (0x30 + 4 * i))
    for i in range(5):
        add(st, F32, "LOD%dSquared" % i, "map +%#04x" % (0x44 + 4 * i))
    return dtm.addDataType(st, DataTypeConflictHandler.REPLACE_HANDLER)


def build_engine_settings(dtm, tier, float3):
    """CEngineSettings, 0x1B8.  DAT_1462bc5e8 = new CEngineSettings (FUN_141c34cd0, alloc 0x1B8)."""
    st = newstruct(dtm, "CEngineSettings")
    pad(st, 0x40, "000")                                   # vtable + std::string name + unknown
    # The supplied map calls +0x40 a "13-byte quality order, element stride 0x18".  That is
    # contradicted by the code: 0x141c427e8 MOVSD XMM0,qword ptr [RDX + 0x40] reads a DOUBLE
    # and 0x141c427ed MOV EAX,dword ptr [RDX + 0x48] reads a DWORD.  The array was therefore
    # NOT applied; only the widths the instructions prove are set here, under unknown_ names.
    add(st, DoubleDataType(), "unknown_040", "map +0x40 tier array REJECTED: 8-byte double read at 0x141c427e8")
    add(st, I32, "unknown_048", "map +0x40 tier array REJECTED: dword read at 0x141c427ed")
    pad(st, 0x10, "04C")                                   # -> 0x5C
    add(st, I32, "rawQuality", "map +0x5C; ctor sets 0x7fffffff, FUN_141c35170 remaps it")
    pad(st, 0x30, "060")                                   # -> 0x90
    add(st, tier, "tier", "map +0x90: embedded tier, size 0x58")
    pad(st, 0x98, "0E8")                                   # -> 0x180
    add(st, I32, "effectiveQualityIndex", "map +0x180")
    pad(st, 0x14, "184")                                   # -> 0x198
    add(st, ptr(dtm, tier), "tierBegin", "map +0x198: vector<CEngineTier> begin, stride 0x58")
    add(st, ptr(dtm, tier), "tierEnd", "map +0x1A0: vector<CEngineTier> end")
    add(st, ptr(dtm, tier), "tierCap", "map +0x1A8: vector<CEngineTier> capacity")
    add(st, U32, "dirtyFlags", "map +0x1B0")
    pad(st, 0x04, "1B4")
    return dtm.addDataType(st, DataTypeConflictHandler.REPLACE_HANDLER)


def build_ambient_settings(dtm, float3):
    """CAmbientSettings -- only the supplied offsets; size is a LOWER BOUND."""
    st = newstruct(dtm, "CAmbientSettings")
    pad(st, 0x6D4, "000")
    for i in range(4):
        add(st, float3, "lightDirection%d" % i, "map +%#05x" % (0x6D4 + 0x0C * i))
    pad(st, 0x42C, "704")                                  # -> 0xB30
    add(st, F32, "WaveAmplitude", "map +0xB30")
    pad(st, 0x10, "B34")                                   # -> 0xB44
    add(st, F32, "ViewDepth", "map +0xB44")
    pad(st, 0x0C, "B48")                                   # -> 0xB54
    add(st, float3, "WaterColorDeep", "map +0xB54")
    add(st, float3, "WaterColorShallow", "map +0xB60")
    return dtm.addDataType(st, DataTypeConflictHandler.REPLACE_HANDLER)


def build_pass(dtm):
    """CPass, 0xF8 -- one render pass object."""
    st = newstruct(dtm, "CPass")
    add(st, ptr(dtm, VoidDataType()), "vtable", "map +0x00")
    add(st, U32, "passId", "map +0x08 (param_2[1] in FUN_141c423d0)")
    add(st, U8, "managerIndex", "map +0x0C")
    add(st, U8, "hasWork", "map +0x0D (tested before the pass runs)")
    pad(st, 0x0A, "00E")                                   # -> 0x18
    add(st, ptr(dtm, VoidDataType()), "boundContext", "map +0x18 (param_2[3])")
    for i in range(4):
        add(st, ptr(dtm, VoidDataType()), "subObject%d" % i,
               "map +%#04x" % (0x20 + 8 * i))
    pad(st, 0x28, "040")                                   # -> 0x68
    for i, off in enumerate((0x68, 0xA0, 0xD8)):
        add(st, ptr(dtm, VoidDataType()), "vector%dBegin" % i, "map +%#04x" % off)
        add(st, ptr(dtm, VoidDataType()), "vector%dEnd" % i, "map +%#04x" % (off + 8))
        add(st, ptr(dtm, VoidDataType()), "vector%dCap" % i, "map +%#04x" % (off + 0x10))
        gap = {0x68: 0x20, 0xA0: 0x20, 0xD8: 0x00}[off]
        pad(st, gap, "%03X" % (off + 0x18))
    add(st, ptr(dtm, VoidDataType()), "mipEffect", "map +0xF0")
    return dtm.addDataType(st, DataTypeConflictHandler.REPLACE_HANDLER)


def build_render_engine(dtm, cpass):
    """CRenderEngine -- PARTIAL.  Only the pass vector at +0x348 is evidenced; everything
    else is unknown_XX.  Size 0x400 is a lower bound (highest evidenced offset is +0x3F8)."""
    st = newstruct(dtm, "CRenderEngine")
    pad(st, 0x348, "000")
    # std::vector<CPass*>: begin/end/cap are CPass **, not CPass * -- the element stride is 8,
    # evidence: (*(longlong *)(ctx + 0x350) - *(longlong *)(ctx + 0x348)) >> 3
    add(st, ptr(dtm, ptr(dtm, cpass)), "passBegin", "map +0x348: vector<CPass*> begin")
    add(st, ptr(dtm, ptr(dtm, cpass)), "passEnd", "map +0x350: vector<CPass*> end")
    add(st, ptr(dtm, ptr(dtm, cpass)), "passCap", "map +0x358: vector<CPass*> capacity")
    pad(st, 0xA0, "360")                                   # -> 0x400 (lower bound)
    return dtm.addDataType(st, DataTypeConflictHandler.REPLACE_HANDLER)


# ---------------------------------------------------------------------------
# application helpers
# ---------------------------------------------------------------------------

def A(prog, off):
    return prog.getAddressFactory().getDefaultAddressSpace().getAddress(off)


def apply_global_pointer(prog, dtm, addr_off, struct_dt, label):
    listing = prog.getListing()
    addr = A(prog, addr_off)
    dt = struct_dt if isinstance(struct_dt, Undefined8DataType) else ptr(dtm, struct_dt)
    listing.clearCodeUnits(addr, addr, False)
    d = listing.createData(addr, dt)
    print("APPLIED %-22s %#x -> %s  (%s)" % (label, addr_off, d.getDataType().getName(), addr))


def apply_param(prog, dec, func_off, index, dt, name, label):
    fm = prog.getFunctionManager()
    f = fm.getFunctionAt(A(prog, func_off))
    if f is None:
        print("SKIP %-22s no function at %#x" % (label, func_off))
        return False
    res = dec.decompileFunction(f, 180, MONITOR)
    if not res.decompileCompleted():
        print("SKIP %-22s decompile failed: %s" % (label, res.getErrorMessage()))
        return False
    hf = res.getHighFunction()
    lsm = hf.getLocalSymbolMap()
    if index >= lsm.getNumParams():
        print("SKIP %-22s %s has only %d decompiler params" % (label, f.getName(),
                                                               lsm.getNumParams()))
        return False
    # 1) let the decompiler's own parameter recovery write param_N with real storage
    HighFunctionDBUtil.commitParamsToDatabase(hf, False, ReturnCommitOption.NO_COMMIT,
                                              SourceType.USER_DEFINED)
    # 2) retype that DB parameter (HighSymbol has no setter reachable from JPype;
    #    the DB Parameter does)
    f2 = fm.getFunctionAt(A(prog, func_off))
    if index >= f2.getParameterCount():
        print("SKIP %-22s %s committed only %d params" % (label, f2.getName(),
                                                          f2.getParameterCount()))
        return False
    p = f2.getParameter(index)
    p.setDataType(dt, SourceType.USER_DEFINED)
    p.setName(name, SourceType.USER_DEFINED)
    got = fm.getFunctionAt(A(prog, func_off)).getParameter(index)
    print("APPLIED %-22s %s param%d -> %s %s  (%s)" %
          (label, f2.getName(), index, got.getName(), got.getDataType().getName(),
           got.getVariableStorage()))
    return True


def revert_param(prog, dec, func_off, index, label):
    fm = prog.getFunctionManager()
    f = fm.getFunctionAt(A(prog, func_off))
    if f is None:
        return
    if index < f.getParameterCount():
        p = f.getParameter(index)
        p.setDataType(Undefined8DataType(), SourceType.USER_DEFINED)
        p.setName("param_%d" % (index + 1), SourceType.USER_DEFINED)
    print("REVERTED %-21s %s param%d -> undefined8" % (label, f.getName(), index))


def decompile(prog, dec, func_off, lines=40):
    fm = prog.getFunctionManager()
    f = fm.getFunctionAt(A(prog, func_off))
    if f is None:
        print("NO FUNCTION at %#x" % func_off)
        return
    res = dec.decompileFunction(f, 180, MONITOR)
    if not res.decompileCompleted():
        print("DECOMP FAIL %#x %s" % (func_off, res.getErrorMessage()))
        return
    c = res.getDecompiledFunction().getC()
    print("=" * 78)
    print("// %#x  %s" % (func_off, f.getName()))
    print("\n".join(c.splitlines()[:lines]))


# ---------------------------------------------------------------------------
# main
# ---------------------------------------------------------------------------

def main(argv):
    dry = "--dry-run" in argv
    do_status = "--status" in argv
    do_decomp = "--decomp" in argv
    reverts = []
    for i, a in enumerate(argv):
        if a == "--revert" and i + 1 < len(argv):
            reverts.append(argv[i + 1])

    ro = dry or do_status or do_decomp
    proj = GhidraProject.openProject(PROJ_DIR, PROJ_NAME, ro)   # 3rd arg = readOnly
    prog = proj.openProgram("/", PROGRAM, ro)
    print("PROGRAM:", prog.getName(), "writable:", not ro)
    if prog.getName().lower() != "anno1800.exe":
        # Every address below is Anno 1800's. Applying them to another game would create types at
        # unrelated code, so this stops instead of guessing a 117 equivalent.
        print("NOT FOUND  apply_types.py carries Anno 1800 addresses; opened program is",
              prog.getName())
        proj.close()
        return 2
    dtm = prog.getDataTypeManager()
    dec = DecompInterface()
    dec.openProgram(prog)

    if do_status or do_decomp:
        for off in (0x1462bc5e8, 0x1462d7748):
            d = prog.getListing().getDataAt(A(prog, off))
            print("GLOBAL %#x -> %s" % (off, d.getDataType().getName() if d else "undefined"))
        if do_status:
            proj.close()
            return 0

    tx = prog.startTransaction("apply render types")
    try:
        if not (do_status or do_decomp):
            tier = build_engine_tier(dtm)
            f3 = build_float3(dtm)
            eng = build_engine_settings(dtm, tier, f3)
            amb = build_ambient_settings(dtm, f3)
            cpass = build_pass(dtm)
            rend = build_render_engine(dtm, cpass)
            for s in (tier, f3, eng, amb, cpass, rend):
                print("TYPE %-18s size=%#x  fields=%d" % (s.getName(), s.getLength(),
                                                          s.getNumComponents()))

            if reverts:
                for key in reverts:
                    if key == "engine_global":
                        apply_global_pointer(prog, dtm, 0x1462bc5e8, Undefined8DataType(), "engine_global")
                    elif key == "renderer_global":
                        apply_global_pointer(prog, dtm, 0x1462d7748, Undefined8DataType(), "renderer_global")
                    elif key == "param352e0":
                        revert_param(prog, dec, 0x141c352e0, 0, "param352e0")
                    elif key == "param3f7b0":
                        revert_param(prog, dec, 0x141c3f7b0, 0, "param3f7b0")
                    elif key == "param423d0":
                        revert_param(prog, dec, 0x141c423d0, 1, "param423d0")
                    else:
                        print("unknown revert key", key)
            else:
                apply_global_pointer(prog, dtm, 0x1462bc5e8, eng, "engine_global")
                apply_global_pointer(prog, dtm, 0x1462d7748, rend, "renderer_global")
                apply_param(prog, dec, 0x141c352e0, 0, ptr(dtm, eng), "settings", "param352e0")
                # NOT applied: param_1 of rd3d::CRenderEngine::Create (0x141c3f7b0) is NOT a
                # CEngineSettings.  It is the CRenderEngine: 0x141c3f7b3 *(undefined1 *)(param_1
                # + 0x81) = 0 writes +0x408, far past sizeof(CEngineSettings)=0x1B8, and
                # 0x141c3f7ff MOV ECX,0x1b8 allocates a *separate* CEngineSettings that
                # FUN_141c34cd0 constructs and stores into DAT_1462bc5e8.  Applying the struct
                # produced fabricated accesses such as
                #   *(byte *)((longlong)&(settings->tier).LOD4Squared + 1)   (really +0xE5)
                # so it was reverted.  Use --apply-3f7b0 to re-test it.
                if "--apply-3f7b0" in argv:
                    apply_param(prog, dec, 0x141c3f7b0, 0, ptr(dtm, eng), "settings", "param3f7b0")
                apply_param(prog, dec, 0x141c423d0, 1, ptr(dtm, cpass), "pass", "param423d0")
                # Removed: apply_param(..., 0x141dab7f0, ...). The docstring above (line 25) states
                # FUN_141dab7f0 is `bool f(void)` with no parameters, so the call only printed
                # "SKIP ... has only 0 decompiler params" and contradicted the file's own evidence.
    except Exception as e:
        print("ERROR:", type(e).__name__, e)
        prog.endTransaction(tx, False)
        proj.close()
        raise
    prog.endTransaction(tx, True)

    if not dry:
        proj.save(prog)

    print("---- decompile ----")
    for off in (0x141c352e0, 0x141c423d0):
        decompile(prog, dec, off, 60)

    proj.close()
    print("DONE")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
