# Technique sets and passes — the engine's pass contract, and how the viewer adopts it

Game: 1800        Topic: engine
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

Status: **contract PROVEN from the binary; the viewer now uses it.** All five frame phases run through
`PassRegistry` as three technique sets (`frame.setup`, `frame.opaque`, `frame.post`), one set per
phase group — the shape the engine itself uses, since it wraps a single pass at a time. Build clean
(0 warnings), render smoke on `moderate_s_01` at 320×200 unchanged: 43 nodes, 3,985/4,007 props,
screenshot 104,461 B. §5 records exactly what changed and what is deliberately left for later.

Decompiles: `%TEMP%\opencode\passes\techniques.c` (1,019 lines, six functions).

---

## 1. The contract, in four functions

### 1.1 A technique set is an array of pass objects

`BeginTerrainTechniquePass 0x141cdd240`:

```
0x141cdd247  ctx  = *(*(TLS)+0x1560) + 0x28
0x141cdd24f  set  = *(ctx + 0x128)
0x141cdd252  if (index < (set->end - set->begin) >> 3)        ; set+0x30 / set+0x38 = pass* vector
0x141cdd26b  pass = set->begin[index]
0x141cdd2d0  ok   = pass->vtable[0x28](pass, a, b, c, d)      ; BEGIN
0x141cdd2e3  ctx+0x130 = pass                                 ; current pass
```

`EndTerrainTechniquePass 0x141cdd310`:

```
0x141cdd33f  pass = *(ctx + 0x130)
0x141cdd34e  pass->vtable[0x30]()                             ; END
0x141cdd353  ctx+0x130 = 0
0x141cdd35a  ctx+0x168 = 0
```

So a pass has exactly two slots that matter:

| slot | meaning | arguments |
|---|---|---|
| `vt[0x28]` | **Begin** | 4 opaque values, returns `bool` (success) |
| `vt[0x30]` | **End** | none |

and `Begin` returning false means "this pass did not start" — the current-pass pointer stays null.

### 1.2 Three techniques per set, looked up by name

`InitTerrainTechniques 0x141da4f80`:

```
0x141da4f8*  string_assign(&name, 0x1452001d0)     ; wide "data/shaders/include/constants_terrain.fxh"
0x141da4f9*  FindTechniqueSetByName(0x1462bc728, ctx+0x1a0, &name, 0, "", 0, ctx+0x20, 0)
0x141da4fc*  for (i = 0; i < 3; i++) RegisterTerrainTechnique(ctx, i)
```

`FindTechniqueSetByName 0x141e9b9b0` resolves a set by the effect-file name; `RegisterTerrainTechnique
0x141da5990` binds pass index `i` to the set. **The count 3 is a property of the set, not a constant
the caller should hardcode** — the loop bound is the shipped set size.

### 1.3 Submitting a scene group

`SubmitTerrainSceneGroup 0x141de4c10`:

```
0x141de4c13  if (ctx+0x80 == 0) return                       ; scene enabled
0x141de4c1a  groupRec = 0x1462bc670 + group*0x10
0x141de4c2a  if (groupRec+0x120 == 0) return                 ; group empty
             bind four textures through vt[0x10] on ctx+0x90/0x98/0xa0/0xa8
             ;   = the four baked arrays (diffuse, height, spec, normal)
0x141de4c5*  for (node in groupRec+0x118 list) DrawTerrainNode(ctx, node, nodeList, group, a)
```

So the unit of work is **one group, one list of nodes, four bound arrays** — exactly the shape a pass
needs, and exactly what the viewer currently inlines.

## 2. Why this is the "universal" seam

A pass is data plus two callbacks. Nothing in the contract knows what terrain is. Adding a shadow
cascade, a reflection group or a Z-pre pass is registering another pass object in the set — no renderer
edit. That is the mechanism the engine uses to run seven scene groups through one draw path.

## 3. What the viewer has instead

| engine concept | viewer today |
|---|---|
| technique set resolved by name | none |
| `Begin`/`End` around a pass | none |
| pass list iterated per frame | a linear sequence inside `Render` |
| group → node list → draw | `foreach (ResidentChunk …)` at `Dx12Viewer.cs:8458` |
| four baked arrays bound per group | bound once for the frame |

The frame sequence, with the anchors a patch would use:

```
8409  DrawShadowPass();            shadow cascade
8410  BakeFrame(screenshot);       terrain material bake
8453  SetPipelineState(_terrainPipeline); 8456..  foreach chunk  ->  terrain opaque
8479  DrawProps(...)               props
8542  DrawPostEffects()            bloom / combine / present
```

## 4. The interfaces to add (no behaviour change)

```csharp
interface IRenderPass
{
    bool Begin(in PassContext context);   // engine vt[0x28]; false = pass did not start
    void End();                           // engine vt[0x30]
}

sealed class TechniqueSet               // engine: ctx+0x128
{
    public string Name { get; }         // the effect-file name, e.g. constants_terrain.fxh
    public IReadOnlyList<IRenderPass> Passes { get; }   // engine: set+0x30/+0x38 vector
}

sealed class PassRegistry               // engine: FindTechniqueSetByName + RegisterTerrainTechnique
{
    public TechniqueSet? Find(string name);
    public void Register(string set, int index, IRenderPass pass);
    public bool Begin(string set, int index, in PassContext c);  // sets the current pass
    public void End();                                            // clears it
}
```

`PassContext` carries what `Begin` already receives implicitly today: the command list, the frame's
constant buffers, the view-projection and the group index. Nothing in it is a new game value.

## 5. What was applied, and what was not

Applied (`src/IslandEditor.Viewer/Passes/RenderPass.cs`, plus the three call sites in `Dx12Viewer`):

| set | passes | replaced |
|---|---|---|
| `frame.setup` | `shadow`, `terrain-bake` | `DrawShadowPass(); BakeFrame(screenshot);` |
| `frame.opaque` | `terrain`, `props`, `failure-markers` | the inline chunk loop + `DrawProps` + `DrawFailureMarkers` |
| `frame.post` | `bloom-combine` | `DrawPostEffects()` |

`PassRegistry.Run(set)` calls `Begin`/`End` per pass and keeps `CurrentSet`/`CurrentPass`, mirroring
`ctx+0x130`. Order inside each set is unchanged, so the frame is the same frame; the smoke run below
confirms it.

Deliberately **not** done yet, with the reason:

1. **`PassContext` does not exist.** `IRenderPass.Begin()` is parameterless and the passes are closures
   over the frame's locals. The engine passes four opaque values to `vt[0x28]`; adding them now would
   force every pass to take arguments it does not use. It becomes necessary when a pass is created
   outside `Render` (the bake pool, the shadow cascades).
2. **Each pass is still a closure, not a class.** Consequence: the set is rebuilt per frame (a handful of
   small allocations). Fine at this size; wrong once a pass must own state across frames.
3. **The terrain pass still reads `_chunks`/`_resident` from the viewer.** Moving the group walk behind
   an interface is step 3 of the original plan and belongs with the bake pool work, because the pool
   decides which nodes exist.

The point of the change is that step 3 is now a local edit to one pass, not a rewrite of the frame.


## 6. What this does not give you

The registry is the seam, not the feature. Universality still needs §1 (settings read from
`enginesettings`), §2 (a texture pool with the 763-slice budget and LRU eviction) and §3 (the proven
quadtree LOD rule) from the earlier plan. The registry is what lets those arrive without touching the
frame method again.
