# Anno 117 — public sources, and what they may be used for

Game: 117        Topic: reference
Status: current
Last verified: 2026-11-08 (mtime)
Supersedes: -        Superseded by: -

Status: **secondary sources only.** No address, offset, format field or engine behaviour is proven by
anything in this file. Each public claim is recorded with (a) the exact text, and (b) the local 117
artifact it agrees with or the open question it creates. The rules of `README.md` still apply: the 117
binary and the 117 shipped data are the authority.

---

## 0. Sources

| # | source | type | date | scope |
|---:|---|---|---|---|
| P1 | **"All Rays Lead to Rome: Next-Gen Graphics in 'Anno 117: Pax Romana'"**, Aaron Scherzinger, Ubisoft Mainz — GDC 2026, Visual Development track — <https://gdcvault.com/play/1035731/All-Rays-Lead-to-Rome> | conference talk, abstract public, tagged *free content* | 2026 | 117 renderer: ray tracing, object composition, terrain adaptation, LOD, procedural grass |
| P2 | **"DevBlog: Fire and Destruction – the job of a Technical Artist"**, Oliver Mertins, Ubisoft Mainz — <https://www.anno-union.com/devblog-fire-and-destruction-the-job-of-a-technical-artist/> | developer blog | 2026-05-21 | 117 vertex animation, destruction, "Empire Engine" naming |
| P3 | **"DevBlog: The Anno Engine"**, Ubisoft Mainz — <https://www.anno-union.com/devblog-the-anno-engine/> | developer blog | 2021-11-03 | series engine history; the engine has no official name |
| P4 | Wikipedia *Anno 117* and PCGamingWiki *Ubisoft Mainz* | community database | current | label "Empire Engine" |

The GDC talk's video/slides sit behind the Vault; only the abstract and the summary in Graphics
Programming Weekly 438 are textually public. **The talk itself was not watched and no slide content is
reproduced here.**

---

## 1. P1, verbatim abstract

> "As a builder game, Anno 117: Pax Romana faces a unique set of technical challenges when it comes to
> rendering its highly dynamic world. Visuals range from overlooking entire cities with giant
> amphitheaters and aqueducts to observing tiny details in the daily activities of residents in small
> settlements near foggy marshes. This session provides an overview of some key engine improvements that
> were made during the development of Anno 117 and the most important graphic features that helped shape
> the look of the game. In particular, it will cover a scalable raytracing implementation that is based
> on gathering hit feedback on the GPU to manage acceleration structures. This algorithm allows for
> large and highly dynamic scenes with many deformable meshes, even on consoles."

Graphics Programming Weekly 438 summarises the same talk as covering: objects built from **individual
subobjects layered together**, **meshes adapted to the terrain**, **interactions with the LOD system**,
**procedural grass generation**, and the **ray tracing integration**.

---

## 2. Where P1 agrees with a local 117 artifact

| # | P1 claim | local 117 artifact | verdict |
|---:|---|---|---|
| A1 | scalable **ray tracing** is a shipped feature | `07-EXECUTABLE.md`: `rd3d::CEffectFilePassFS::CreateRaytracingPipelineStateObject`; `06-SHADERS.md`: 8 families `pathtrace`, `probe_gi`, `raytrace_ao`, `raytrace_ao_denoise`, `raytrace_gi`, `raytrace_mesh_build`, `raytrace_reflections`, `raytrace_test` | agrees |
| A2 | ray tracing is **GPU hit-feedback driven** ("gathering hit feedback on the GPU to manage acceleration structures") | `05-CONFIG.md:717-718`: the settings block carries **`"Raytracing"` and `"FeedbackQualityLevel"` as adjacent options** | **strong agreement.** A user-facing "feedback quality" control only makes sense for a feedback-driven pipeline; the setting exists in the shipped config. |
| A3 | acceleration structures are rebuilt for **deformable meshes** | `06-SHADERS.md`: `raytrace_mesh_build` and `model_vat2/3` (vertex-animation textures) are shipped families | agrees; the mesh-build family is what a deformable/updated BLAS needs |
| A4 | objects are built from **layered subobjects** | `13-PROP-DESCRIPTOR.md`: 117 `.cfg` is the prop descriptor schema; `12-GAMEDATA.md`: element/attribute schema | agrees in shape; the descriptor is the shipped form of "subobject" |
| A5 | **meshes adapted to the terrain** and **LOD interaction** | `21-PORT-RENDER-RULES.md`, `22-SPLAT-ORDER-117.md` | agrees; the port rules already treat terrain adaptation as a hard requirement |

A2 is the useful one: public marketing language and a shipped XML option name independently point at
the same mechanism. It still proves nothing about the implementation — only that the mechanism is real
and user-visible.

---

## 3. New from P1 — open, verify in the 117 binary

| # | public observation | what would settle it |
|---:|---|---|
| O1 | acceleration-structure management is driven by **hit feedback gathered on the GPU** | a hit/feedback buffer and the AS-update dispatch in the 117 exe; look for the consumer of the `FeedbackQualityLevel` setting row |
| O2 | **procedural grass generation** (not just a `.cfg` prop set) | the grass shader/technique and the CPU side that emits its instances; compare with 1800's `ENGINE-VEGETATION.md` prop-set model (different game — re-derive) |
| O3 | "large and highly dynamic scenes with **many deformable meshes**, even on consoles" | the BLAS/TLAS rebuild cadence and the budget constants; consoles are out of scope for this repo |
| O4 | subobject **layering** order | the `.cfg` descriptor's layer/subobject ordering as the renderer consumes it (13-PROP-DESCRIPTOR.md gives the schema, not the draw order) |

---

## 4. Engine naming

- **Anno 117 is "Empire Engine"** (P2, P4). That name appears in developer and press material.
- **The series engine officially has no name** (P3, 2021): "Officially, our engine does not even have a
  name". This was written about the engine family that powers 1800; the 117 generation is the same
  lineage under a new marketing name.
- **Mislabel caution.** At least one outlet (en.gamegpu.com) states Anno 117 "is built on the Snowdrop
  Engine". That contradicts the developer (P2) and the community database (P4); Snowdrop is Ubisoft
  Massive's engine. Do not repeat it. The binary's own evidence is `rd3d::…` classes in `07-EXECUTABLE.md`.

---

## 5. What public sources do **not** establish

- any address, vtable, offset or field meaning in `Anno117.exe`;
- the acceleration-structure format or the hit-feedback encoding;
- the `.a7m`/`.a8m` island layout or the `.cfg` descriptor field semantics;
- whether any 1800 finding carries over — **it does not**; every 117 number is re-established in the 117
  binary (`AGENTS.md`, "Never carry a finding between games").

---

## 6. Use

1. A public claim is cited **only** next to a local artifact that already says the same thing (§2).
2. A public claim with no local artifact stays in §3 as an open item.
3. Closing an O-item: record address + proving line in the owning 117 document, then move the row to §2.
