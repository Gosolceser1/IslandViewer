# Every shipped water asset (Anno 1800)

Game: 1800        Topic: water
Status: current
Last verified: 2026-11-11 (mtime)
Supersedes: -        Superseded by: -

Generated from `docs/anno1800/water/data/water-assets-1800.csv`, which is the archive index
filtered by name for 13 water keywords: `water, ocean, wave, foam, shore, waterfall, river,
lake, splash, caustic, ripple, fft, reflection`. Nothing in the sweep is dropped here; the
groups below partition it.

Paths are the shipped names. A path can match several keywords; the CSV keeps all of them
(`keywords` column). Paths matching only because an **island** is called `…_river_01` are
separated into the last group, since those are island data, not a water asset.

## Totals

| family | files | bytes |
|---|---|---|
| texture | 20626 | 3,115,145,542 |
| other .ctt | 14712 | 988,230,520 |
| other .data | 96 | 837,344,503 |
| mesh | 7438 | 722,452,415 |
| effect .dds | 286 | 134,564,607 |
| other .a7m | 43 | 124,452,598 |
| effect .rdp | 62 | 7,882,763 |
| object | 766 | 6,008,933 |
| other .a7t | 10 | 1,612,469 |
| other .fc | 19 | 823,185 |
| shader.fx | 10 | 251,897 |
| other .a7te | 10 | 224,542 |
| other .a7minfo | 43 | 181,305 |
| effect .cfg | 42 | 173,892 |
| effect .bfg | 38 | 107,224 |
| other .brp | 97 | 47,304 |
| effect .rdm | 22 | 41,740 |
| effect .ifo | 42 | 37,720 |
| other .pyc | 3 | 28,176 |
| other .py | 3 | 27,627 |
| shader.fxh | 3 | 20,976 |
| other .a7tinfo | 10 | 12,582 |
| other  | 2 | 5,198 |
| document | 4 | 2,657 |
| other .portraitcamright | 2 | 264 |
| other .txt | 1 | 183 |
| other .portraitcamleft | 1 | 132 |
| other .portraitcam | 1 | 132 |

**44392 distinct paths.**

## Shader pipeline (13 file(s))

| bytes | path |
|---|---|
| 25,716 | `data/shaders/fx/model_planet_water.fx` |
| 27,826 | `data/shaders/fx/model_water.fx` |
| 8,408 | `data/shaders/fx/underwater.fx` |
| 15,477 | `data/shaders/fx/underwater_builder.fx` |
| 10,439 | `data/shaders/fx/water_cluster_flow.fx` |
| 33,491 | `data/shaders/fx/water_effects.fx` |
| 55,548 | `data/shaders/fx/water_inland_water.fx` |
| 57,960 | `data/shaders/fx/water_ocean.fx` |
| 13,423 | `data/shaders/fx/water_physical_waves.fx` |
| 3,609 | `data/shaders/fx/water_reflection.fx` |
| 1,508 | `data/shaders/include/constants_inland_water.fxh` |
| 2,775 | `data/shaders/include/constants_water.fxh` |
| 16,693 | `data/shaders/include/functions_water.fxh` |

## Effect documents (184 file(s))

| bytes | path |
|---|---|
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01.bfg` |
| 2,462 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01.cfg` |
| 907 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01.ifo` |
| 1,799 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01.rdp` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_medium.bfg` |
| 2,468 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_medium.cfg` |
| 907 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_medium.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_small.bfg` |
| 2,494 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_small.cfg` |
| 909 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_01_small.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02.bfg` |
| 2,490 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02.cfg` |
| 907 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02.ifo` |
| 1,799 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02.rdp` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_medium.bfg` |
| 2,321 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_medium.cfg` |
| 910 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_medium.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_small.bfg` |
| 2,482 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_small.cfg` |
| 909 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_02_small.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03.bfg` |
| 2,319 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03.cfg` |
| 907 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_medium.bfg` |
| 2,322 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_medium.cfg` |
| 909 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_medium.ifo` |
| 424 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_small.bfg` |
| 2,323 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_small.cfg` |
| 911 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_small.ifo` |
| 456 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_variation.bfg` |
| 3,430 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_variation.cfg` |
| 909 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_03_variation.ifo` |
| 3,160 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_mines.rdp` |
| 3,167 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_mines_medium.rdp` |
| 3,166 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_mines_small.rdp` |
| 3,736 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_quest.rdp` |
| 5,849 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_quest_multi.rdp` |
| 5,856 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_quest_multi_medium.rdp` |
| 5,855 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_quest_multi_small.rdp` |
| 2,045 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_quest_single.rdp` |
| 5,707 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_regular.rdp` |
| 3,766 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_regular_double.rdp` |
| 5,714 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_regular_medium.rdp` |
| 5,713 | `data/dlc01/graphics/effects/particles/sonar_radar/sonar_wave_regular_small.rdp` |
| 248 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_01.bfg` |
| 2,166 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_01.cfg` |
| 930 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_01.ifo` |
| 369,391 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_01.rdp` |
| 248 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_wide_01.bfg` |
| 2,171 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_wide_01.cfg` |
| 929 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_wide_01.ifo` |
| 640,759 | `data/dlc06/graphics/effects/street/irrigation_particle_effect/irrigation_fill_splash/irrigation_fill_splash_wide_01.rdp` |
| 17,136 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_channel_tripple_corner_bassin_01.bfg` |
| 14,180 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_channel_tripple_corner_bassin_01.cfg` |
| 867 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_channel_tripple_corner_bassin_01.ifo` |
| 4,992 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_water_plane_01.bfg` |
| 14,458 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_water_plane_01.cfg` |
| 863 | `data/dlc06/graphics/effects/street/irrigation_system_01/irrigation_water_plane_01.ifo` |
| 8,800 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_closed.bfg` |
| 3,936 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_closed.cfg` |
| 827 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_closed.ifo` |
| 8,800 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_open.bfg` |
| 3,945 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_open.cfg` |
| 867 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_closed_open.ifo` |
| 10,480 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_open_open.bfg` |
| 3,942 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_open_open.cfg` |
| 871 | `data/dlc06/graphics/effects/street/irrigation_system_01/water_blocker_wood_open_open.ifo` |
| 376 | `data/dlc06/graphics/effects/water/waterfall_01_darker.bfg` |
| 6,636 | `data/dlc06/graphics/effects/water/waterfall_01_darker.cfg` |
| 923 | `data/dlc06/graphics/effects/water/waterfall_01_darker.ifo` |
| 320 | `data/dlc11/graphics/effects/drop_good_markers/airship_water_decal_white_01.bfg` |
| 5,129 | `data/dlc11/graphics/effects/drop_good_markers/airship_water_decal_white_01.cfg` |
| 1,030 | `data/dlc11/graphics/effects/drop_good_markers/airship_water_decal_white_01.ifo` |
| 5,712 | `data/graphics/effects/animated/water_flow_plane.bfg` |
| 3,534 | `data/graphics/effects/animated/water_flow_plane.cfg` |
| 809 | `data/graphics/effects/animated/water_flow_plane.ifo` |
| 40,624 | `data/graphics/effects/animated/waterfall_01.bfg` |
| 6,302 | `data/graphics/effects/animated/waterfall_01.cfg` |
| 801 | `data/graphics/effects/animated/waterfall_01.ifo` |
| 240 | `data/graphics/effects/debris/splash01.bfg` |
| 1,406 | `data/graphics/effects/debris/splash01.cfg` |
| 882 | `data/graphics/effects/debris/splash01.ifo` |
| 240 | `data/graphics/effects/debris/splash02.bfg` |
| 1,406 | `data/graphics/effects/debris/splash02.cfg` |
| 882 | `data/graphics/effects/debris/splash02.ifo` |
| 240 | `data/graphics/effects/debris/splash03.bfg` |
| 1,406 | `data/graphics/effects/debris/splash03.cfg` |
| 882 | `data/graphics/effects/debris/splash03.ifo` |
| 240 | `data/graphics/effects/debris/splash04.bfg` |
| 1,406 | `data/graphics/effects/debris/splash04.cfg` |
| 881 | `data/graphics/effects/debris/splash04.ifo` |
| 240 | `data/graphics/effects/debris/splash05.bfg` |
| 1,406 | `data/graphics/effects/debris/splash05.cfg` |
| 882 | `data/graphics/effects/debris/splash05.ifo` |
| 344 | `data/graphics/effects/military/explosions/explosion_01_water.bfg` |
| 4,255 | `data/graphics/effects/military/explosions/explosion_01_water.cfg` |
| 879 | `data/graphics/effects/military/explosions/explosion_01_water.ifo` |
| 280 | `data/graphics/effects/military/explosions/water_impact_01.bfg` |
| 2,934 | `data/graphics/effects/military/explosions/water_impact_01.cfg` |
| 925 | `data/graphics/effects/military/explosions/water_impact_01.ifo` |
| 600 | `data/graphics/effects/military/projectiles/dropgood_parachute_water.bfg` |
| 12,919 | `data/graphics/effects/military/projectiles/dropgood_parachute_water.cfg` |
| 1,482 | `data/graphics/effects/military/projectiles/dropgood_parachute_water.ifo` |
| 744 | `data/graphics/effects/military/projectiles/dropgood_parachute_watermine.bfg` |
| 11,299 | `data/graphics/effects/military/projectiles/dropgood_parachute_watermine.cfg` |
| 1,478 | `data/graphics/effects/military/projectiles/dropgood_parachute_watermine.ifo` |
| 312 | `data/graphics/effects/misc/first_person_water_spray.bfg` |
| 4,916 | `data/graphics/effects/misc/first_person_water_spray.cfg` |
| 927 | `data/graphics/effects/misc/first_person_water_spray.ifo` |
| 1,189,013 | `data/graphics/effects/particles/fire_explosion/explosion_water_a7_01.rdp` |
| 102,335 | `data/graphics/effects/particles/fire_explosion/explosion_water_a7_01_02.rdp` |
| 6,595 | `data/graphics/effects/particles/fire_explosion/explosion_water_a7_01_flames.rdp` |
| 11,238 | `data/graphics/effects/particles/fire_explosion/explosion_water_a7_01_water.rdp` |
| 167,799 | `data/graphics/effects/particles/fire_explosion/hits_fragment/very_large_area_water_miss_01.rdp` |
| 32,152 | `data/graphics/effects/particles/fire_explosion/hits_fragment/very_large_area_water_miss_02.rdp` |
| 411,174 | `data/graphics/effects/particles/water/snow_flakes_slow_fall.rdp` |
| 109,410 | `data/graphics/effects/particles/water/water_effect.rdp` |
| 6,948 | `data/graphics/effects/particles/water/water_effect_animals_01.rdp` |
| 4,949 | `data/graphics/effects/particles/water/water_effect_animals_01_distortion.rdp` |
| 5,001 | `data/graphics/effects/particles/water/water_effect_animals_01_looped.rdp` |
| 551,634 | `data/graphics/effects/particles/water/water_effect_animals_02.rdp` |
| 468,748 | `data/graphics/effects/particles/water/water_fountain01.rdp` |
| 85,287 | `data/graphics/effects/particles/water/water_ship_walk_01.rdp` |
| 4,914 | `data/graphics/effects/particles/water/water_shot_miss_01.rdp` |
| 40,873 | `data/graphics/effects/particles/water/water_shot_miss_01_02.rdp` |
| 19,811 | `data/graphics/effects/particles/water/water_shot_miss_01_03.rdp` |
| 7,871 | `data/graphics/effects/particles/water/water_splash_01.rdp` |
| 77,548 | `data/graphics/effects/particles/water/water_splash_large_01.rdp` |
| 198,107 | `data/graphics/effects/particles/water/water_splash_large_we_01.rdp` |
| 14,862 | `data/graphics/effects/particles/water/water_spray_farms.rdp` |
| 19,699 | `data/graphics/effects/particles/water/water_spray_farms2.rdp` |
| 75,766 | `data/graphics/effects/particles/water/water_spray_farms2_p02.rdp` |
| 34,830 | `data/graphics/effects/particles/water/water_spray_farms_fog.rdp` |
| 3,498 | `data/graphics/effects/particles/water/water_wave_ship_move_01_loop.rdp` |
| 277,296 | `data/graphics/effects/particles/water/waterfall/waterfall_bottom_vapor.rdp` |
| 55,436 | `data/graphics/effects/particles/water/waterfall/waterfall_falling_white.rdp` |
| 48,574 | `data/graphics/effects/particles/water/waterfall/waterfall_falling_white_bottom.rdp` |
| 200,556 | `data/graphics/effects/particles/water/waterfall/waterfall_falling_white_middle.rdp` |
| 213,886 | `data/graphics/effects/particles/water/waterfall/waterfall_falling_white_top.rdp` |
| 76,573 | `data/graphics/effects/particles/water/waterfall/waterfall_hit_bottom.rdp` |
| 33,072 | `data/graphics/effects/particles/water/waterfall/waterfall_hit_bottom_02.rdp` |
| 76,573 | `data/graphics/effects/particles/water/waterfall/waterfall_hit_bottom_new.rdp` |
| 33,072 | `data/graphics/effects/particles/water/waterfall/waterfall_hit_bottom_new_02.rdp` |
| 50,295 | `data/graphics/effects/particles/water/waterfall/waterfall_stream_top.rdp` |
| 4,162 | `data/graphics/effects/particles/water/waterfall_bottom_flow.rdp` |
| 445,962 | `data/graphics/effects/particles/water/waterfall_bottom_foam.rdp` |
| 55,007 | `data/graphics/effects/particles/water/waterfall_bottom_fog.rdp` |
| 48,574 | `data/graphics/effects/particles/water/waterfall_falling_white_bottom_new.rdp` |
| 55,436 | `data/graphics/effects/particles/water/waterfall_falling_white_new.rdp` |
| 119,121 | `data/graphics/effects/particles/water/waterfall_foam.rdp` |
| 97,373 | `data/graphics/effects/particles/water/waterfall_foam_02.rdp` |
| 43,646 | `data/graphics/effects/particles/water/waterfall_foam_wave.rdp` |
| 265,094 | `data/graphics/effects/particles/water/waterfall_middle_spray.rdp` |
| 709,406 | `data/graphics/effects/particles/water/waterfall_top_spray.rdp` |
| 3,859 | `data/graphics/effects/underwater/underwater_grasspatch01.cfg` |
| 717 | `data/graphics/effects/underwater/underwater_grasspatch01.ifo` |
| 5,386 | `data/graphics/effects/underwater/underwater_stone01.cfg` |
| 717 | `data/graphics/effects/underwater/underwater_stone01.ifo` |
| 3,875 | `data/graphics/effects/underwater/underwater_stone02.cfg` |
| 717 | `data/graphics/effects/underwater/underwater_stone02.ifo` |
| 4,869 | `data/graphics/effects/underwater/underwater_stone03.cfg` |
| 717 | `data/graphics/effects/underwater/underwater_stone03.ifo` |
| 184 | `data/graphics/effects/water/snow.bfg` |
| 1,220 | `data/graphics/effects/water/snow.cfg` |
| 757 | `data/graphics/effects/water/snow.ifo` |
| 248 | `data/graphics/effects/water/splash_bird_vs_fish.bfg` |
| 1,637 | `data/graphics/effects/water/splash_bird_vs_fish.cfg` |
| 923 | `data/graphics/effects/water/splash_bird_vs_fish.ifo` |
| 280 | `data/graphics/effects/water/splash_fish_vs_fish.bfg` |
| 3,231 | `data/graphics/effects/water/splash_fish_vs_fish.cfg` |
| 932 | `data/graphics/effects/water/splash_fish_vs_fish.ifo` |
| 376 | `data/graphics/effects/water/waterfall_01.bfg` |
| 6,600 | `data/graphics/effects/water/waterfall_01.cfg` |
| 923 | `data/graphics/effects/water/waterfall_01.ifo` |
| 248 | `data/graphics/effects/water/waterfall_01_bttm.bfg` |
| 3,883 | `data/graphics/effects/water/waterfall_01_bttm.cfg` |
| 803 | `data/graphics/effects/water/waterfall_01_bttm.ifo` |
| 184 | `data/graphics/effects/water/waterfall_02_bttm.bfg` |
| 1,660 | `data/graphics/effects/water/waterfall_02_bttm.cfg` |
| 803 | `data/graphics/effects/water/waterfall_02_bttm.ifo` |
| 216 | `data/graphics/effects/water/waterfall_03_bttm.bfg` |
| 2,809 | `data/graphics/effects/water/waterfall_03_bttm.cfg` |
| 809 | `data/graphics/effects/water/waterfall_03_bttm.ifo` |
| 256,105 | `data/jp/graphics/effects/buildings/fireworks/fireworks_ship_water.rdp` |

## Water textures (286 file(s))

| bytes | path |
|---|---|
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_01_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_01_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_01_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_01_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_01_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_medium_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_medium_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_medium_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_medium_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_medium_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_small_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_small_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_small_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_small_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_mines_small_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_medium_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_medium_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_medium_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_medium_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_medium_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_small_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_small_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_small_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_small_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_quest_small_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_medium_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_medium_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_medium_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_medium_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_medium_diff_4.dds` |
| 1,398,276 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_small_diff_0.dds` |
| 349,700 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_small_diff_1.dds` |
| 87,556 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_small_diff_2.dds` |
| 22,020 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_small_diff_3.dds` |
| 5,636 | `data/dlc01/graphics/effects/particles/sonar_radar/maps/sonar_wave_02_regular_small_diff_4.dds` |
| 5,592,580 | `data/dlc11/graphics/effects/drop_good_markers/maps/water_01_inner_0.dds` |
| 1,398,276 | `data/dlc11/graphics/effects/drop_good_markers/maps/water_01_inner_1.dds` |
| 349,700 | `data/dlc11/graphics/effects/drop_good_markers/maps/water_01_inner_2.dds` |
| 349,700 | `data/graphics/effects/animated/still_water_flowmap_0.dds` |
| 87,556 | `data/graphics/effects/animated/still_water_flowmap_1.dds` |
| 22,020 | `data/graphics/effects/animated/still_water_flowmap_2.dds` |
| 5,636 | `data/graphics/effects/animated/still_water_flowmap_3.dds` |
| 1,540 | `data/graphics/effects/animated/still_water_flowmap_4.dds` |
| 349,700 | `data/graphics/effects/animated/waterfall_diff_0.dds` |
| 87,556 | `data/graphics/effects/animated/waterfall_diff_1.dds` |
| 22,020 | `data/graphics/effects/animated/waterfall_diff_2.dds` |
| 5,636 | `data/graphics/effects/animated/waterfall_diff_3.dds` |
| 1,540 | `data/graphics/effects/animated/waterfall_diff_4.dds` |
| 349,700 | `data/graphics/effects/animated/waterfall_flowmap02_0.dds` |
| 87,556 | `data/graphics/effects/animated/waterfall_flowmap02_1.dds` |
| 22,020 | `data/graphics/effects/animated/waterfall_flowmap02_2.dds` |
| 5,636 | `data/graphics/effects/animated/waterfall_flowmap02_3.dds` |
| 1,540 | `data/graphics/effects/animated/waterfall_flowmap02_4.dds` |
| 349,700 | `data/graphics/effects/animated/waterfall_flowmap_0.dds` |
| 87,556 | `data/graphics/effects/animated/waterfall_flowmap_1.dds` |
| 22,020 | `data/graphics/effects/animated/waterfall_flowmap_2.dds` |
| 5,636 | `data/graphics/effects/animated/waterfall_flowmap_3.dds` |
| 1,540 | `data/graphics/effects/animated/waterfall_flowmap_4.dds` |
| 349,700 | `data/graphics/effects/animated/waterfall_foam_0.dds` |
| 87,556 | `data/graphics/effects/animated/waterfall_foam_1.dds` |
| 22,020 | `data/graphics/effects/animated/waterfall_foam_2.dds` |
| 5,636 | `data/graphics/effects/animated/waterfall_foam_3.dds` |
| 1,540 | `data/graphics/effects/animated/waterfall_foam_4.dds` |
| 174,904 | `data/graphics/effects/animated/waterfall_mask_0.dds` |
| 43,832 | `data/graphics/effects/animated/waterfall_mask_1.dds` |
| 11,064 | `data/graphics/effects/animated/waterfall_mask_2.dds` |
| 2,872 | `data/graphics/effects/animated/waterfall_mask_3.dds` |
| 824 | `data/graphics/effects/animated/waterfall_mask_4.dds` |
| 174,904 | `data/graphics/effects/animated/waterplane_mask_0.dds` |
| 43,832 | `data/graphics/effects/animated/waterplane_mask_1.dds` |
| 11,064 | `data/graphics/effects/animated/waterplane_mask_2.dds` |
| 2,872 | `data/graphics/effects/animated/waterplane_mask_3.dds` |
| 824 | `data/graphics/effects/animated/waterplane_mask_4.dds` |
| 22,020 | `data/graphics/effects/cloth/clothripple01_1404_0.dds` |
| 5,636 | `data/graphics/effects/cloth/clothripple01_1404_1.dds` |
| 1,540 | `data/graphics/effects/cloth/clothripple01_1404_2.dds` |
| 516 | `data/graphics/effects/cloth/clothripple01_1404_3.dds` |
| 260 | `data/graphics/effects/cloth/clothripple01_1404_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_diff_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_diff_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_diff_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_diff_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_diff_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_norm_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_norm_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_norm_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_norm_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_02_norm_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_diff_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_diff_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_diff_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_diff_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_diff_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_norm_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_norm_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_norm_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_norm_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_03_norm_4.dds` |
| 1,398,276 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_diff_0.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_diff_1.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_diff_2.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_diff_3.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_diff_4.dds` |
| 1,398,276 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_norm_0.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_norm_1.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_norm_2.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_norm_3.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_04_norm_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_diff_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_diff_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_diff_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_diff_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_diff_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_norm_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_norm_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_norm_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_norm_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_05_norm_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_diff_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_diff_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_diff_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_diff_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_diff_4.dds` |
| 349,700 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_norm_0.dds` |
| 87,556 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_norm_1.dds` |
| 22,020 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_norm_2.dds` |
| 5,636 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_norm_3.dds` |
| 1,540 | `data/graphics/effects/decals/water_decals/maps/w_d_boards_floating_norm_4.dds` |
| 16,512 | `data/graphics/effects/environment/rainsplash.dds` |
| 1,048,704 | `data/graphics/effects/environment/rainsplash2_bump.dds` |
| 599,328 | `data/graphics/effects/environment/splash.dds` |
| 207,716 | `data/graphics/effects/environment/splash_0.dds` |
| 53,636 | `data/graphics/effects/environment/splash_1.dds` |
| 15,588 | `data/graphics/effects/environment/splash_2.dds` |
| 86,144 | `data/graphics/effects/inland_waters/ripples.dds` |
| 874,036 | `data/graphics/effects/particles/maps/animated/effects_particle_water_01_anim_0.dds` |
| 218,676 | `data/graphics/effects/particles/maps/animated/effects_particle_water_01_anim_1.dds` |
| 54,836 | `data/graphics/effects/particles/maps/animated/effects_particle_water_01_anim_2.dds` |
| 13,876 | `data/graphics/effects/particles/maps/animated/effects_particle_water_01_anim_3.dds` |
| 3,636 | `data/graphics/effects/particles/maps/animated/effects_particle_water_01_anim_4.dds` |
| 1,136,212 | `data/graphics/effects/particles/maps/animated/effects_particle_water_02_anim_0.dds` |
| 284,244 | `data/graphics/effects/particles/maps/animated/effects_particle_water_02_anim_1.dds` |
| 71,252 | `data/graphics/effects/particles/maps/animated/effects_particle_water_02_anim_2.dds` |
| 18,004 | `data/graphics/effects/particles/maps/animated/effects_particle_water_02_anim_3.dds` |
| 4,692 | `data/graphics/effects/particles/maps/animated/effects_particle_water_02_anim_4.dds` |
| 961,428 | `data/graphics/effects/particles/maps/animated/effects_particle_water_03_anim_0.dds` |
| 240,532 | `data/graphics/effects/particles/maps/animated/effects_particle_water_03_anim_1.dds` |
| 60,308 | `data/graphics/effects/particles/maps/animated/effects_particle_water_03_anim_2.dds` |
| 15,252 | `data/graphics/effects/particles/maps/animated/effects_particle_water_03_anim_3.dds` |
| 3,988 | `data/graphics/effects/particles/maps/animated/effects_particle_water_03_anim_4.dds` |
| 349,780 | `data/graphics/effects/particles/maps/animated/effects_particle_water_04_anim_0.dds` |
| 87,636 | `data/graphics/effects/particles/maps/animated/effects_particle_water_04_anim_1.dds` |
| 22,100 | `data/graphics/effects/particles/maps/animated/effects_particle_water_04_anim_2.dds` |
| 5,716 | `data/graphics/effects/particles/maps/animated/effects_particle_water_04_anim_3.dds` |
| 1,620 | `data/graphics/effects/particles/maps/animated/effects_particle_water_04_anim_4.dds` |
| 3,320,900 | `data/graphics/effects/particles/maps/animated/effects_particle_water_05_anim_0.dds` |
| 830,532 | `data/graphics/effects/particles/maps/animated/effects_particle_water_05_anim_1.dds` |
| 207,940 | `data/graphics/effects/particles/maps/animated/effects_particle_water_05_anim_2.dds` |
| 52,292 | `data/graphics/effects/particles/maps/animated/effects_particle_water_05_anim_3.dds` |
| 13,380 | `data/graphics/effects/particles/maps/animated/effects_particle_water_05_anim_4.dds` |
| 3,146,116 | `data/graphics/effects/particles/maps/animated/effects_particle_water_06_anim_0.dds` |
| 786,820 | `data/graphics/effects/particles/maps/animated/effects_particle_water_06_anim_1.dds` |
| 196,996 | `data/graphics/effects/particles/maps/animated/effects_particle_water_06_anim_2.dds` |
| 49,540 | `data/graphics/effects/particles/maps/animated/effects_particle_water_06_anim_3.dds` |
| 12,676 | `data/graphics/effects/particles/maps/animated/effects_particle_water_06_anim_4.dds` |
| 2,621,796 | `data/graphics/effects/particles/maps/animated/effects_particle_waterexplosion_new_01_anim_0.dds` |
| 655,716 | `data/graphics/effects/particles/maps/animated/effects_particle_waterexplosion_new_01_anim_1.dds` |
| 164,196 | `data/graphics/effects/particles/maps/animated/effects_particle_waterexplosion_new_01_anim_2.dds` |
| 41,316 | `data/graphics/effects/particles/maps/animated/effects_particle_waterexplosion_new_01_anim_3.dds` |
| 10,596 | `data/graphics/effects/particles/maps/animated/effects_particle_waterexplosion_new_01_anim_4.dds` |
| 874,036 | `data/graphics/effects/particles/maps/animated/effects_water_foam_01_0.dds` |
| 218,676 | `data/graphics/effects/particles/maps/animated/effects_water_foam_01_1.dds` |
| 54,836 | `data/graphics/effects/particles/maps/animated/effects_water_foam_01_2.dds` |
| 13,876 | `data/graphics/effects/particles/maps/animated/effects_water_foam_01_3.dds` |
| 3,636 | `data/graphics/effects/particles/maps/animated/effects_water_foam_01_4.dds` |
| 2,621,796 | `data/graphics/effects/particles/maps/animated/effects_water_splash_anim_01_0.dds` |
| 655,716 | `data/graphics/effects/particles/maps/animated/effects_water_splash_anim_01_1.dds` |
| 164,196 | `data/graphics/effects/particles/maps/animated/effects_water_splash_anim_01_2.dds` |
| 41,316 | `data/graphics/effects/particles/maps/animated/effects_water_splash_anim_01_3.dds` |
| 10,596 | `data/graphics/effects/particles/maps/animated/effects_water_splash_anim_01_4.dds` |
| 2,621,796 | `data/graphics/effects/particles/maps/animated/effects_water_splash_new_02_0.dds` |
| 655,716 | `data/graphics/effects/particles/maps/animated/effects_water_splash_new_02_1.dds` |
| 164,196 | `data/graphics/effects/particles/maps/animated/effects_water_splash_new_02_2.dds` |
| 41,316 | `data/graphics/effects/particles/maps/animated/effects_water_splash_new_02_3.dds` |
| 10,596 | `data/graphics/effects/particles/maps/animated/effects_water_splash_new_02_4.dds` |
| 349,700 | `data/graphics/effects/particles/maps/static_atlas/effects_particle_water_wavetex_01_0.dds` |
| 87,556 | `data/graphics/effects/particles/maps/static_atlas/effects_particle_water_wavetex_01_1.dds` |
| 22,020 | `data/graphics/effects/particles/maps/static_atlas/effects_particle_water_wavetex_01_2.dds` |
| 5,636 | `data/graphics/effects/particles/maps/static_atlas/effects_particle_water_wavetex_01_3.dds` |
| 1,540 | `data/graphics/effects/particles/maps/static_atlas/effects_particle_water_wavetex_01_4.dds` |
| 349,700 | `data/graphics/effects/underwater/terrain_part3_0.dds` |
| 87,556 | `data/graphics/effects/underwater/terrain_part3_1.dds` |
| 22,020 | `data/graphics/effects/underwater/terrain_part3_2.dds` |
| 5,636 | `data/graphics/effects/underwater/terrain_part3_3.dds` |
| 1,540 | `data/graphics/effects/underwater/terrain_part3_4.dds` |
| 22,020 | `data/graphics/effects/underwater/tint_partial02_part_0.dds` |
| 5,636 | `data/graphics/effects/underwater/tint_partial02_part_1.dds` |
| 1,540 | `data/graphics/effects/underwater/tint_partial02_part_2.dds` |
| 516 | `data/graphics/effects/underwater/tint_partial02_part_3.dds` |
| 260 | `data/graphics/effects/underwater/tint_partial02_part_4.dds` |
| 22,369,796 | `data/graphics/effects/underwater/underwater_heightmap_0.dds` |
| 5,592,580 | `data/graphics/effects/underwater/underwater_heightmap_1.dds` |
| 1,398,276 | `data/graphics/effects/underwater/underwater_heightmap_2.dds` |
| 349,700 | `data/graphics/effects/underwater/underwater_heightmap_3.dds` |
| 87,556 | `data/graphics/effects/underwater/underwater_heightmap_4.dds` |
| 87,556 | `data/graphics/effects/underwater/underwater_heightmap_eighth_part_0.dds` |
| 22,020 | `data/graphics/effects/underwater/underwater_heightmap_eighth_part_1.dds` |
| 5,636 | `data/graphics/effects/underwater/underwater_heightmap_eighth_part_2.dds` |
| 1,540 | `data/graphics/effects/underwater/underwater_heightmap_eighth_part_3.dds` |
| 516 | `data/graphics/effects/underwater/underwater_heightmap_eighth_part_4.dds` |
| 349,700 | `data/graphics/effects/underwater/underwater_heightmap_quarter_0.dds` |
| 87,556 | `data/graphics/effects/underwater/underwater_heightmap_quarter_1.dds` |
| 22,020 | `data/graphics/effects/underwater/underwater_heightmap_quarter_2.dds` |
| 5,636 | `data/graphics/effects/underwater/underwater_heightmap_quarter_3.dds` |
| 1,540 | `data/graphics/effects/underwater/underwater_heightmap_quarter_4.dds` |
| 349,700 | `data/graphics/effects/water/algae_0.dds` |
| 87,556 | `data/graphics/effects/water/algae_1.dds` |
| 22,020 | `data/graphics/effects/water/algae_2.dds` |
| 5,636 | `data/graphics/effects/water/algae_3.dds` |
| 1,540 | `data/graphics/effects/water/algae_4.dds` |
| 349,700 | `data/graphics/effects/water/algae_norm_0.dds` |
| 87,556 | `data/graphics/effects/water/algae_norm_1.dds` |
| 22,020 | `data/graphics/effects/water/algae_norm_2.dds` |
| 5,636 | `data/graphics/effects/water/algae_norm_3.dds` |
| 1,540 | `data/graphics/effects/water/algae_norm_4.dds` |
| 1,398,276 | `data/graphics/effects/water/beach_foam_0.dds` |
| 87,536 | `data/graphics/effects/water/caustics.dds` |
| 65,664 | `data/graphics/effects/water/coast_waves.dds` |
| 1,048,756 | `data/graphics/effects/water/duckweed_0.dds` |
| 262,324 | `data/graphics/effects/water/duckweed_1.dds` |
| 65,716 | `data/graphics/effects/water/duckweed_2.dds` |
| 16,564 | `data/graphics/effects/water/duckweed_3.dds` |
| 4,276 | `data/graphics/effects/water/duckweed_4.dds` |
| 1,048,756 | `data/graphics/effects/water/duckweed_norm_0.dds` |
| 262,324 | `data/graphics/effects/water/duckweed_norm_1.dds` |
| 65,716 | `data/graphics/effects/water/duckweed_norm_2.dds` |
| 16,564 | `data/graphics/effects/water/duckweed_norm_3.dds` |
| 4,276 | `data/graphics/effects/water/duckweed_norm_4.dds` |
| 349,700 | `data/graphics/effects/water/foam01_0.dds` |
| 1,398,276 | `data/graphics/effects/water/foam_0.dds` |
| 349,700 | `data/graphics/effects/water/foam_1.dds` |
| 87,556 | `data/graphics/effects/water/foam_2.dds` |
| 22,020 | `data/graphics/effects/water/foam_3.dds` |
| 5,636 | `data/graphics/effects/water/foam_4.dds` |
| 1,540 | `data/graphics/effects/water/foam_noise_0.dds` |
| 660 | `data/graphics/effects/water/foam_ramp_0.dds` |
| 65,664 | `data/graphics/effects/water/noise.dds` |
| 349,652 | `data/graphics/effects/water/particles_foam.dds` |
| 1,396,864 | `data/graphics/effects/water/particles_spray.dds` |
| 1,573,060 | `data/graphics/effects/water/particles_spray2_0.dds` |
| 348,288 | `data/graphics/effects/water/ripples.dds` |
| 349,780 | `data/graphics/effects/water/water_animated_0.dds` |
| 87,636 | `data/graphics/effects/water/water_animated_1.dds` |
| 22,100 | `data/graphics/effects/water/water_animated_2.dds` |
| 5,716 | `data/graphics/effects/water/water_animated_3.dds` |
| 1,620 | `data/graphics/effects/water/water_animated_4.dds` |
| 87,556 | `data/graphics/effects/water/water_plane_01_norm_0.dds` |
| 22,020 | `data/graphics/effects/water/water_plane_01_norm_1.dds` |
| 5,636 | `data/graphics/effects/water/water_plane_01_norm_2.dds` |
| 1,540 | `data/graphics/effects/water/water_plane_01_norm_3.dds` |
| 516 | `data/graphics/effects/water/water_plane_01_norm_4.dds` |
| 87,556 | `data/graphics/effects/water/water_plane_02_norm_0.dds` |
| 22,020 | `data/graphics/effects/water/water_plane_02_norm_1.dds` |
| 5,636 | `data/graphics/effects/water/water_plane_02_norm_2.dds` |
| 1,540 | `data/graphics/effects/water/water_plane_02_norm_3.dds` |
| 516 | `data/graphics/effects/water/water_plane_02_norm_4.dds` |
| 349,653 | `data/graphics/effects/water/waves_001_0.dds` |
| 1,398,229 | `data/graphics/effects/water/waves_002_0.dds` |
| 1,398,229 | `data/graphics/effects/water/waves_003_0.dds` |
| 12,583,060 | `data/graphics/effects/water/waves_small_xz.dds` |
| 12,583,060 | `data/graphics/effects/water/waves_small_y.dds` |

## Effect meshes (22 file(s))

- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/1x1_water_plane.rdm` (3,464 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/cutout_irrigation_channel_tripple_corner_bassin_01_lod0.rdm` (921 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/irrigation_channel_tripple_corner_bassin_01_lod0.rdm` (5,437 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/irrigation_system_water_plane_solid_lod0.rdm` (916 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_blocker_01_low002.rdm` (1,534 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_blocker_wood.rdm` (1,413 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_blocker_wood_big_lod0.rdm` (2,834 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_blocker_wood_lod0.rdm` (1,534 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_blocker_wood_side_lod0.rdm` (2,727 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_3way_01_lod0.rdm` (1,162 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_cross_01_lod0.rdm` (1,223 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_curv_01_lod0.rdm` (1,024 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_end_01_lod0.rdm` (885 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_long_01_lod0.rdm` (1,066 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_short_01_lod0.rdm` (887 B)
- `data/dlc06/graphics/effects/street/irrigation_system_01/rdm/water_irrigation_channel_single_01_lod0.rdm` (888 B)
- `data/graphics/effects/animated/waterfall_01.rdm` (1,748 B)
- `data/graphics/effects/animated/waterfall_foam_01.rdm` (1,272 B)
- `data/graphics/effects/decals/water_decals/rdm/water_decal_01.rdm` (3,402 B)
- `data/graphics/effects/decals/water_decals/rdm/water_decal_02.rdm` (1,617 B)
- `data/graphics/effects/water/fallin_water_plane.rdm` (1,039 B)
- `data/graphics/effects/water/prop_water_decal.rdm` (4,747 B)

## Island data matched by island name (41276 file(s))

These are `.ctt`/`.a7m`/`.rd3d.data` members of islands whose own name contains a water
keyword (`moderate_l_01_river_01`, …). They are not water assets in themselves; they are the
islands whose water the other files describe, and their per-island water is in
`water-islands-1800.csv`.

## Water-named documents (4)

- `data/config/engine/underwater/underwater.xml` (1,788 B)
- `data/dlc03/graphics/landscape/terrain/arctic/p_underwater_01.xml` (167 B)
- `data/graphics/landscape/terrain/moderate/m_underwater_01.xml` (354 B)
- `data/graphics/landscape/terrain/terra/t_underwater_01.xml` (348 B)
