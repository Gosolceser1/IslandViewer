# Refactor notes — bugs seen and deliberately not fixed

Game: tool        Topic: process
Status: current
Last verified: 2026-11-15
Supersedes: -        Superseded by: -

Per the refactor brief, behaviour fixes are out of scope. Each entry is a lead with its evidence so a
later change can pick it up; none was acted on during the cleanup.

## 1. `staticSamplers` dead block — RESOLVED 2026-11-15

`src/IslandEditor.Viewer/Rendering/Dx12Viewer.Pipelines.cs` declared a 69-line sampler array that
was never read; the root signature is built from the inline samplers in
`TerrainRootSignatureDescription()`. Deleted under task-15: `git grep` showed the declaration was the
only occurrence, and the frame hashes stayed identical. `CreatePipeline` is now 64 lines.

## 2. Placement material-index findings are counted after the line that reports them

`src/IslandEditor.Viewer/PropModels.cs` prints the `material index: … N out of range` line and loops
over `materialIndexOutOfRange` **before** `LoadPlacements` runs (the placement loop appends to the same
list). Placement entries can therefore be missing from the printed list while the earlier count also
excludes them. Evidence: the print block precedes the `LoadPlacements(...)` call in `Load`. The fix is a
report-order change, so it is noted, not made.

## 3. `mods/` disappeared twice from the working tree

On 2026-11-15 the tracked `mods/` tree (91 files) was deleted from disk twice during the refactor,
with no process visible that referenced it; it was restored from `HEAD` both times. Cause unknown.
No code bug; recorded so the next session does not commit the deletion by accident.

## 4. Extracting a command adds one stack frame to crash diagnostics

The `--shader-audit` extraction (`ShaderAuditCommand`) keeps stdout and the exit code identical, but
a crash inside `ShaderAudit.Run` now prints `at IslandEditor.Sequence.ShaderAuditCommand.Run(...)`
between `Program.Main` and `ShaderAudit.Run`, and `Program.cs:line N` shifts because `Main` is 18
lines shorter. This is inherent to any method extraction and is accepted; it is not a behaviour
change in the command. Re-check only if a test or log consumer parses the stack text.

