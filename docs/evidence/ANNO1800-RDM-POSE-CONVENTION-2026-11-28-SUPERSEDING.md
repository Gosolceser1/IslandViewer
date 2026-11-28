# Anno 1800 — superseding note for the RDM pose-convention palette order (2026-11-28)

Game: **Anno 1800** only. This note supersedes **one line** of
`ANNO1800-RDM-POSE-CONVENTION-2026-11-28.md` (line 25), which states
`palette = inverse(rest) · pose`. Evidence files are immutable, so the old file is not edited.

The shipped order is **`palette = pose · inverse(rest)`**. The left product
(`inverse(rest) · pose`) stretches the hierarchical biped to 1.5 × 0.7 × 1.6 m; the shipped order keeps
0.14 × 0.63 × 0.23 m inside the mesh's 0.64 × 0.635 × 0.115 m bounds at the same rotation angle.
Measurement and method: `ANNO1800-PALETTE-ORDER-BIPED-2026-11-28.md`; doc: `ANNO1800-04` §7.4a and
`ANNO1800-03` §4.4g. The engine sampler `0x142399210` (w-negated frames) and the viewer `RdmPose.cs`
both use the shipped order; flat rigs are unchanged at the bind.
