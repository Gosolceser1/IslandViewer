# Engineering Standards — Anno 1800 Island Editor (C# 14 / .NET 10)

Game: tool        Topic: process
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Rules for anyone changing this codebase, human or agent. Sections are in priority order: when two rules conflict, the earlier one wins.

Discover the architecture by reading the code. Do not prescribe a structure, and do not rewrite working code to fit a preferred one.

## 1. Non-negotiables

1. **Game files and verified engine behavior are the source of truth.** Never invent offsets, dimensions, units or defaults to make something work.
2. **No silent data loss and no silent fallback.** Anything unknown, unsupported or missing is either preserved or reported with its location. A fallback that hides missing data is a bug.
3. **No false success.** A partially failed operation is never reported as successful, by the code or in your report.
4. **Evidence before claims.** "Builds", "tests pass" and "renders correctly" are stated only after running them. Say what you could not run and why.

## 2. Before you change anything

1. Read the code and all its callers, including CLI entry points and anything reached by reflection or configuration.
2. Check history (`git log`, `git blame`) for why it is the way it is. Odd code often encodes a game quirk.
3. Pin current behavior first. If no test covers it, write a characterization test or capture golden output (log summary, screenshot) before refactoring.
4. State the problem in one sentence: what is wrong, the consequence, the evidence. If you cannot, do not change it.
5. Make the smallest change that solves it. One concern per change. No drive-by renames, file moves or reformatting.

## 3. Game data and binary formats

- **Every format claim carries a status:** *verified* (say how: file, tool, engine function), *observed* (seen in samples, not proven) or *assumed*. Never write an assumption as a fact, in code comments or docs. Values that feed rendering declare their source (the provenance ledger exists for this).
- **Validate before use:** every offset, count, length and index is checked against the buffer. Size arithmetic (`count * stride`) uses `checked` or `long`. Endianness is stated, and reads go through `BinaryPrimitives` over spans.
- **Preserve unknowns.** Unknown fields are kept as raw bytes with their offset. Parsing then writing an unmodified file must be byte-identical, and a test proves it.
- **Errors name the file, the structure and the offset or node path.**
- **No hardcoded values the game data already provides.** A constant needs a cited source. Resolve the game install path from configuration, never from a literal.
- **Never commit game assets.**

## 4. Terrain, geometry and rendering

- State conventions where they are defined: units (world units vs terrain nodes), origin, handedness, axis order, row order, triangle winding. Put the unit in the name or doc comment.
- Each coordinate transform lives in one place. Before changing one, list its consumers (picking, overlays, placement, camera, screenshots) and re-verify each.
- Keep three layers apart: source-data interpretation, geometry processing, GPU rendering. The renderer does not parse, and the parser does not know about the GPU.
- Missing or misinterpreted data must stay visible: a typed log event plus an on-screen marker where one exists. Never substitute a default texture or flat terrain.
- Validate rendering changes against real game data and a reference. Run with the D3D12 debug layer where available and require zero validation errors.
- GPU resources: one owner each. Nothing is released while an in-flight frame can still reference it (check the fence).

## 5. Design decisions

- **Abstraction test:** add an interface, layer or pattern only to solve a named, present problem: two real implementations, a test seam you cannot get otherwise, or a dependency direction that must be inverted. Otherwise use the concrete type.
- **DRY:** remove duplication when copies must change together or on the third occurrence. Do not unify code that only looks alike.
- **Split a class** when you can name two unrelated reasons it changes. Size alone is not a reason.
- Prefer composition over inheritance. Parsed models are immutable (records, readonly structs). Mutable state has one clear owner. Add no new global mutable state.
- Dependencies point toward the data model. Core must not depend on Viewer or UI code. A cycle is a defect.

## 6. C# / .NET conventions

- SDK-style projects, nullable reference types on, warning-free build. Fix warnings at the cause. `#pragma` and `SuppressMessage` need a written reason and are rare.
- Use C# 14 features where they remove boilerplate (field-backed properties, extension members), never at the cost of clarity.
- `Span<T>`, pooling and avoiding copies belong in parsing and per-frame hot paths, justified by measurement. Everywhere else, clarity wins. Measure before optimizing, using stage timings or a profiler.
- Smallest access modifier that works. Consistent naming.

## 7. Async, threading and resources

- Use real async I/O. No `Task.Run` around async APIs, no `.Result` or `.Wait()`. Pass `CancellationToken` through the whole call chain.
- CPU-bound work (decode, composite) may run in parallel with a bounded degree.
- Never block the render or UI thread on I/O or long CPU work. UI and graphics calls stay on their owning thread.
- Shared mutable state has a documented owner and synchronization.
- Every `IDisposable`, native handle and GPU resource has one owner and is released deterministically, including on error paths.

## 8. Errors and diagnostics

- No empty `catch`, no swallowed exceptions. Catch only to handle or to add context (wrap with the inner exception). Rethrow with `throw;`.
- Distinguish in types and messages: invalid input, unsupported (valid but not implemented), corrupted data, internal bug.
- Expected failures such as a malformed file are results or diagnostics, not exceptions used as control flow.
- Log through the project's log. Inside `IslandEditor.Viewer`, `Console.WriteLine` is the log entry
  point: a shim in the viewer namespace forwards every call to `DebugLog` and records the call site
  and the interpolated template. The message prefixes (`RenderOmission`, `NOT FOUND`, `PASS`) are a
  contract: severity and module are derived from them, so do not rename one without updating
  `DebugLog.Classify`/`Attribute`.
- New code uses the typed form: `Log.Omission(code, key, text, confidence, evidence...)`,
  `Log.NotFound(code, key, text, level, items...)`, `Log.Defaulted(code, key, text, count)` and
  `Log.Info(key, text)`. The key is stable per call site; the code groups the finding
  (`RO-WATER-FFT`, `NF-TINT`); confidence is `Verified`/`Inferred`/`Unknown` and evidence lists the
  address, shader line or docs section.
- Expected engine defaults (a missing `<Scale>` the engine itself replaces with 1) are
  `Log.Defaulted`, never `NotFound`. Missing data that is tolerated is `NotFound(..., "Warning")`.
- Assert invariants with `Log.Check(name, ok, detail)` and record numbers that baseline diffs should
  catch with `Log.Metric(name, value, min, max)`; a value on a bound is flagged automatically.
- Record outputs with `Log.Output(name, path)` (SHA-256) and the final state with
  `Log.SetResult("ok" | "crashed" | ...)`. A multi-island process calls `Log.BeginIsland(name)`.
- Every run writes `events.jsonl` (camelCase), `run.json` and `summary.json` under
  `%LOCALAPPDATA%\IslandEditor\log\runs\<session>\`; `--no-event-log` keeps only the text log. The
  summary carries result, wall time, metrics, failed invariants, output hashes, counts by
  kind/code/confidence and the stage table.
- The text log prints every line (`Log.TextCap`, default 0 = no cap; a positive cap prints a
  `collapse suppressed N more lines like: ...` footer). The JSONL keeps every record, its queue is
  unbounded, and the exit path waits for the writer. `trace.tsv` in the run folder lists every
  asset lookup, read, texture level, decode and prop upload/instance, unbuffered.
- Time any stage that can exceed ~100 ms with `using (Log.Time("tint.composite")) { ... }`. A
  measured hotspot without a stage name is a missing instrument, not a finding.
- `--debug-device` enables the D3D12 debug layer and drains `ID3D12InfoQueue`; each message is a
  log line keyed `d3d12:<MessageID>`. If the environment cannot create a device with the layer, the
  reason is printed and **validation did not run** - never report a validation gate as passed when
  the layer was not active.
- A crash writes `crash-<session>.log` (exception, CLI, last entries) next to the log and flushes
  the JSONL channel.

## 9. Testing

- Test behavior, not compilation: success, failure and boundary cases.
- **Parsers:** truncated, zero-length, oversized-count and malformed inputs fail safely with a located error. Unmodified files round-trip byte-identically. Spot-check against real game files.
- **Geometry:** assert units and orientation with known reference points (a known island corner maps to a known world position).
- **Rendering:** compare a reference island's screenshot to a stored baseline with tolerance. Also diff the log summary: no omission or not-found keys that are absent from the baseline.
- **Async:** test cancellation and concurrent access.
- Every bug fix ships with a test that fails without it.
- Tests that need the game install skip explicitly with a stated reason when it is absent. They never pass vacuously.

### Measuring a shader change (measured 2026-11-15)

Shaders are loaded from the **built** copy, not from `src/…/Shaders`. Editing a `.hlsl` and running an
already-built `IslandViewer.exe` measures the old bytecode, so both arms of an A/B are identical and
the change looks inert. Measured: three arms of `DistanceCluster.hlsl` (hemisphere ambient, irradiance
ambient, and a red-ambient probe) all produced MD5 `91D5CC409A2F4830D4229FCD78312DE9`; after
`dotnet build … -c Release` the same three sources produced `18AA467C…`, `91D5CC40…` and
`3317A9FE…`.

So: **build before every measured arm**, and prove the arm differs before reading any number — set the
term to a conspicuous value (red ambient, black albedo) and check that the frame MD5 changes. A
comparison whose two arms share a hash is a null result, not evidence. `--warmup 1` is required too:
the first frame after a build is not stable.

## 10. Documentation

- Docs match the code. Fix or delete stale docs in the same change.
- Document why (quirks, non-obvious decisions), not what the code already says.
- Format documentation uses the verified / observed / assumed tags with their sources.
- Audits and reports cite `file:line` for each claim.

## 11. Definition of done

Each item is backed by evidence, not assertion:

- [ ] The problem is stated and solved.
- [ ] The affected solution builds with no new warnings.
- [ ] Relevant tests pass, including a new test for the changed behavior.
- [ ] The affected workflow ran on real game data (command and result recorded).
- [ ] Parsing or rendering changes: log and screenshot baselines diffed, no unexplained differences.
- [ ] `events.jsonl` diffed against the baseline: no new `omission` or `notfound` key.
- [ ] `--debug-device` run on the affected workflow: zero ERROR/CORRUPTION, or the reason the debug
      layer could not run is recorded and the gate is **not** reported as passed.
- [ ] Docs updated.
- [ ] The diff was reviewed and contains no unrelated changes.

## 12. Reporting

End every task with: what changed and why (a short paragraph), the commands run and their results, what was not verified and why, and open risks. If the right fix is larger than the request, or you are blocked, say so instead of silently widening scope or working around it.

## Build and verify

```powershell
dotnet build                 # from the solution root; warnings are failures
dotnet test
dotnet src\IslandEditor.Viewer\bin\Debug\net10.0-windows\IslandViewer.dll "<game path>" <island> --screenshot out.png --size 1280x720
```
