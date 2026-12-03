# Anno 1800: full RDA archive scan (2026-12-02)

Scope: the 34 archives `maindata/data0.rda`..`data33.rda` of the Steam install (89 GB). Tools:
`tools/re-scan/rda_index.py` (directory-only index, seconds) and `tools/re-scan/rda_tag_census.py` (every XML-style tag
of every live text file). Outputs in `work/engine/scan/`: `rda-index.tsv`, `tag-census.tsv`, `skipped.tsv`.

## Archive layout facts (PROVEN by the scan)

- 1,076,562 directory entries. Block flags: 0 plain (459,123), 4 memory-resident (10,458), 8 deleted (606,981).
- A memory-resident block (flags & 4) keeps 16 bytes (u64 blob packed, u64 blob unpacked) before the block header; the
  directory ends there and the file blob sits before the directory; entry offsets are relative to the blob. Reading
  such a directory without the 16-byte shift cuts 16 bytes off every name (`data8.rda`: `phics/...`).
- The viewer's reader already handles both (`RdaDirectory.cs:89` memory-resident, `RdaFileSystem.cs:76` /
  `RdaMemberReader.cs` skip deleted entries); the fault was only in the first version of the scan tool.

## Text census

26,018 live text files (`.xml .cfg .prp .fxh .fx .rdp .ifo .fc .cdf`; highest archive wins, deleted blocks skipped),
all read (20,744 plain, 5,274 from memory-resident blobs), 11,882 distinct tags.

## Findings

| Item | Result | Consequence |
| --- | --- | --- |
| Source citations | 105 `data/...` paths cited in `src/`; every Anno 1800 one exists except `data/shaders/fx/terrain.fxh` | fixed to `data/shaders/include/terrain.fxh` (TerrainHeightPages.cs, TerrainNormals.cs). Remaining misses are Anno 117 paths, placeholders and `ocean_simulation.fx` (117). |
| `Turbidity` | in no 1800 text file | lake/river turbidity can only come from the binary island documents or the serializer default; text data has no value. |
| `AbsorptionShallow`, `ColorDeep`, `ColorShallow`, `ShallowDepth` | in no 1800 text file | Anno 117 vocabulary; an 1800 read of them never fires. |
| `WaterQuality` | only `<DefaultValue>100` in SeasonFeature asset 25690 (Scenario 02), `assetspc.xml` | supports `cWaterQuality` = 100 / [0x14550dde8] = 1 for that scenario; the general session default stays NOT FOUND. |
| `WindDirection` | 45 in WorldMapConfig 500475 and a MinimapScene text id; 7 ambient documents | world map only; the engine never reads the ambient one (sub_141c70b20). |
| `MaxSH` | 4-float `.rdp` header field in 35 of 307 files, read by the exe into the particle system +0x44 (string 0x14520e078) | DECODED: loader `0x141edac80` (`sub_141cef030`) writes +0x44 after zeroing it; the only `MaxSH` string reference is that loader and no particle code loads the system's +0x44; the shipped `GetSelfOcclusion` (functions_particle.fxh:312) is analytic (effect centre, extents, `cLgtDirection`) and ignores its `tickCoords`, and no particle cbuffer has an SH field. So `MaxSH` (with `T_Occlusion`) is baked data the shipped build never consumes. The viewer now reads it for parity (`WaterfallParticleSystem.MaxSH`) and shows it in Object Info. All 35 files carry Lighting 1 + SelfOcclusion 1; closing tags are `</>`. |
| Water effect tags | 96 tags in the 47 water/waterfall `.cfg/.rdp/.xml` files; all read by the viewer except `MaxSH` and `Sequences` | DECODED `Sequences`: a generic `.cfg` element (4,230 files), engine reader `0x141cc8330` (SequenceID, Looped, Speed, DisableEffects, RestartEffects; already in EngineConfigSchema, and ParticleGate uses SequenceID + TrackElements). All 9 shipped water/waterfall `.cfg` were read (memory-resident blobs included): 4 SEQUENCE blocks, all SequenceID 0, Speed 1, DisableEffects 0. The waterfalls loop (Looped 1, no tracks), so the viewer's always-looping age matches. The only non-looping ones are `splash_bird_vs_fish.cfg` / `splash_fish_vs_fish.cfg` (one track, 0..~1.85 s, played once); they are referenced only from the ambient animal settings in assets.xml (`<SplashFishVsFish>`, 26 references; that key points at the bird file), i.e. the runtime animal simulation, never an island placement, and no viewer run has drawn them. No change needed. |
