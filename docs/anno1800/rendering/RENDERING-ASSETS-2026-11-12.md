# Rendering assets outside water (Anno 1800)

Game: 1800        Topic: rendering
Status: current
Last verified: 2026-11-12 (mtime)
Supersedes: -        Superseded by: -

Sweep of the archive index for 18 keywords — `tree, vegetation, foliage, plant, grass,
light, shadow, sun, sky, cloud, ambient, scattering, probe, particle, decal, fog, weather,
post` — partitioned by subsystem. One path can belong to several subsystems; the CSV keeps
every keyword that matched, so nothing is dropped or double-counted silently.

**17076 distinct paths.**

| subsystem | files | bytes |
|---|---|---|
| vegetation | 9028 | 1,350,243,332 |
| decals | 5995 | 1,011,408,069 |
| sky | 751 | 432,271,971 |
| particles | 831 | 319,744,996 |
| lighting | 1606 | 291,538,460 |
| post | 766 | 140,528,102 |
| fog | 91 | 8,602,731 |
| shadow | 267 | 5,004,651 |
| ambient | 218 | 711,526 |

## Shaders per subsystem

### ambient (7)

- `data/shaders/fx/ambient_ssao.fx` (14,293 B)
- `data/shaders/fx/probe_gi.fx` (6,416 B)
- `data/shaders/include/functions_scattering.fxh` (6,087 B)
- `data/shaders/include/constants_scattering.fxh` (1,477 B)
- `data/shaders/include/functions_ambient_occlusion.fxh` (1,024 B)
- `data/shaders/include/functions_probe.fxh` (894 B)
- `data/shaders/include/constants_probe.fxh` (403 B)

### decals (7)

- `data/shaders/fx/prop_decal_detail.fx` (23,014 B)
- `data/shaders/fx/decal_pbr.fx` (22,705 B)
- `data/shaders/fx/prop_decal.fx` (9,829 B)
- `data/shaders/fx/decal_terrain.fx` (8,679 B)
- `data/shaders/fx/decal_generate_detail.fx` (4,014 B)
- `data/shaders/fx/model_decal.fx` (3,659 B)
- `data/shaders/include/constants_decal.fxh` (843 B)

### lighting (7)

- `data/shaders/fx/light.fx` (44,201 B)
- `data/shaders/include/functions_lighting_base.fxh` (38,195 B)
- `data/shaders/include/functions_pbr_lighting.fxh` (16,410 B)
- `data/shaders/include/functions_light.fxh` (8,477 B)
- `data/shaders/include/functions_oren_nayar_lighting.fxh` (4,020 B)
- `data/shaders/include/functions_tree_lighting.fxh` (2,987 B)
- `data/shaders/include/constants_light.fxh` (2,335 B)

### particles (3)

- `data/shaders/fx/particle.fx` (45,993 B)
- `data/shaders/include/functions_particle.fxh` (32,442 B)
- `data/shaders/include/constants_particle.fxh` (4,386 B)

### post (25)

- `data/shaders/fx/prop_impostor.fx` (19,163 B)
- `data/shaders/fx/posteffect_aa_bloom.fx` (18,304 B)
- `data/shaders/fx/posteffect_lensflare.fx` (15,255 B)
- `data/shaders/fx/posteffect_vignette.fx` (15,003 B)
- `data/shaders/fx/posteffect_ssr.fx` (11,409 B)
- `data/shaders/fx/posteffect_snowdrift.fx` (9,624 B)
- `data/shaders/fx/posteffect_depth_of_field.fx` (9,235 B)
- `data/shaders/fx/posteffect_mirage.fx` (7,992 B)
- `data/shaders/fx/posteffect_worldend.fx` (7,374 B)
- `data/shaders/fx/posteffect_godrays.fx` (7,189 B)
- `data/shaders/fx/debug_post.fx` (6,576 B)
- `data/shaders/fx/model_impostor.fx` (6,172 B)
- `data/shaders/fx/posteffect_cas.fx` (6,010 B)
- `data/shaders/fx/posteffect_blur.fx` (5,838 B)
- `data/shaders/fx/posteffect_motionblur.fx` (5,695 B)
- `data/shaders/fx/posteffect_fisheye.fx` (4,224 B)
- `data/shaders/include/posteffect_dof_blur.fxh` (3,689 B)
- `data/shaders/fx/posteffect_radialblur.fx` (3,681 B)
- `data/shaders/fx/posteffect_debugview.fx` (3,589 B)
- `data/shaders/fx/posteffect_overdraw.fx` (3,013 B)
- `data/shaders/fx/posteffect_colorgrade.fx` (2,443 B)
- `data/shaders/fx/posteffect_colorize.fx` (2,107 B)
- `data/shaders/include/constants_posteffect.fxh` (2,024 B)
- `data/shaders/include/constants_impostor.fxh` (665 B)
- `data/shaders/include/functions_impostor.fxh` (262 B)

### shadow (3)

- `data/shaders/include/functions_shadow.fxh` (21,530 B)
- `data/shaders/fx/shadow.fx` (16,990 B)
- `data/shaders/include/constants_shadow.fxh` (4,224 B)

### sky (2)

- `data/shaders/fx/sky.fx` (9,047 B)
- `data/shaders/include/functions_sky.fxh` (4,237 B)

### vegetation (4)

- `data/shaders/fx/prop_plant.fx` (37,629 B)
- `data/shaders/fx/street.fx` (36,455 B)
- `data/shaders/include/functions_tree_lighting.fxh` (2,987 B)
- `data/shaders/fx/prop_grass.fx` (1,031 B)

## Full inventory

`data/rendering-assets-1800.csv` — one row per path: `path, bytes, family, subsystems, keywords`.
