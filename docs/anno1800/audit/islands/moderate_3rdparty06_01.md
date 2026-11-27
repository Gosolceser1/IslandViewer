# Scale cross-reference — every shipped island

Game: 1800        Topic: island
Status: current
Last verified: 2026-11-07 (mtime)
Supersedes: -        Superseded by: -

- islands in the index: 301; audited: 301; failed to load: 0
- prop instances: 2,181,668; finite scale components: 6,545,004; non-finite instances (excluded from ranges): 0
- placement objects: 93,195; with a shipped scale: 45,813; without: 47,382; unparsable: 0

Sources: `rd3d.data` `Terrain/GridWidth`·`Terrain/UnitScale` and `PropGrid/Instances/None/Scale`;
`gamedata.data` `AreaObjectManager/*/objects/*/Mesh/Scale` (or `Prop/Scale`); mesh extents from
`.rdm` `meta+0x1C`/`meta+0x28` (`docs/anno1800/ANNO1800-04-RDM-MESH-SKELETON.md` §4.3). No value is typed in.

## Prop-scale distribution (all three axes of every finite instance)

| bucket | prop components | placement components |
|---|---:|---:|
| <0.5 | 182,138 | 10,778 |
| 0.5-0.9 | 1,557,968 | 46,947 |
| 0.9-1.1 | 1,854,153 | 37,327 |
| 1.1-2 | 2,925,535 | 32,405 |
| 2-4 | 24,246 | 7,657 |
| >=4 | 964 | 2,325 |

## Per-island ranges

- prop scale range over the whole population: -0.1359624 .. 36.3979
- prop scale mean over the whole population: 1.091548
- islands with every prop instance at unit scale: 0 of 287 islands that carry props
- islands with any prop scale outside [0.5, 2.0]: 280

## Scale against the island frame

`ws = GridWidth · UnitScale`. Pearson r is over islands, using the island's mean prop scale.

| pair | r | n |
|---|---:|---:|
| prop mean ~ ws | 0.101602 | 287 |
| prop mean ~ unitScale | n/a (constant or fewer than 3 islands) | — |
| prop mean ~ gridWidth | 0.101602 | 287 |
| placement mean ~ ws | -0.044112 | 261 |
| placement mean ~ unitScale | n/a (constant or fewer than 3 islands) | — |

### By world size

| ws | islands | prop instances | prop min | prop max | prop mean | placement mean |
|---:|---:|---:|---:|---:|---:|---:|
| 64 | 28 | 2,259 | 0.2750134 | 6.135561 | 1.084965 | 1.275473 |
| 128 | 105 | 62,097 | -0.1237781 | 11.98968 | 1.010455 | 1.209686 |
| 192 | 41 | 105,161 | 0.00134561 | 11.98968 | 0.9954306 | 1.210739 |
| 256 | 13 | 19,633 | 0.01884906 | 12.45788 | 0.9610757 | 1.1045 |
| 320 | 82 | 1,223,795 | -0.1359624 | 36.3979 | 1.079725 | 1.029038 |
| 384 | 29 | 544,694 | 0.00979038 | 11.98968 | 1.133364 | 1.063176 |
| 768 | 3 | 224,029 | 0.06941417 | 19.54024 | 1.133561 | 1.530408 |

### By unit scale

| unitScale | islands | ws values | prop mean | placement mean |
|---:|---:|---|---:|---:|
| 0.03125 | 301 | 64, 128, 192, 256, 320, 384, 768 | 1.091548 | 1.139523 |

## Islands with a prop scale outside [0.5, 2.0]

| island | ws | prop instances | prop min | prop max | prop non-unit | distinct values |
|---|---:|---:|---:|---:|---:|---:|
| `data/dlc01/sessions/islands/pool/moderate_3rdparty06_01/moderate_3rdparty06_01.a7m` | 128 | 1,848 | 0.02652104 | 4.328751 | 1,628 | 1,424 |
| `data/dlc01/sessions/islands/pool/moderate_battlesite_01/moderate_battlesite_01.a7m` | 256 | 962 | 0.1813802 | 12.45788 | 806 | 678 |
| `data/dlc01/sessions/islands/pool/moderate_battlesite_02/moderate_battlesite_02.a7m` | 256 | 907 | 0.2223709 | 3.384791 | 866 | 848 |
| `data/dlc01/sessions/islands/pool/moderate_battlesite_03/moderate_battlesite_03.a7m` | 256 | 1,532 | 0.3300073 | 3.378569 | 1,121 | 1,064 |
| `data/dlc01/sessions/islands/pool/moderate_c_01/moderate_c_01.a7m` | 768 | 62,306 | 0.09621023 | 19.54024 | 60,942 | 60,187 |
| `data/dlc01/sessions/islands/pool/moderate_dst_01/moderate_dst_01.a7m` | 192 | 235 | 0.7006773 | 4.072675 | 235 | 235 |
| `data/dlc01/sessions/islands/pool/moderate_dst_02/moderate_dst_02.a7m` | 128 | 140 | 0.6178148 | 2.356641 | 139 | 140 |
| `data/dlc01/sessions/islands/pool/moderate_dst_03/moderate_dst_03.a7m` | 128 | 154 | 0.7038672 | 4.072675 | 153 | 154 |
| `data/dlc01/sessions/islands/pool/moderate_dst_04/moderate_dst_04.a7m` | 192 | 245 | 0.7006773 | 3.912306 | 243 | 243 |
| `data/dlc01/sessions/islands/pool/moderate_dst_05/moderate_dst_05.a7m` | 192 | 423 | 0.2612769 | 3.082507 | 415 | 416 |
| `data/dlc01/sessions/islands/pool/moderate_dst_06/moderate_dst_06.a7m` | 192 | 259 | 0.2591957 | 3.051576 | 250 | 245 |
| `data/dlc01/sessions/islands/pool/moderate_dst_07/moderate_dst_07.a7m` | 192 | 240 | 0.7006773 | 4.072675 | 236 | 237 |
| `data/dlc01/sessions/islands/pool/moderate_dst_08/moderate_dst_08.a7m` | 64 | 201 | 0.3442459 | 2.380759 | 58 | 57 |
| `data/dlc01/sessions/islands/pool/moderate_dst_09/moderate_dst_09.a7m` | 64 | 380 | 0.3380596 | 2.390753 | 267 | 247 |
| `data/dlc01/sessions/islands/pool/moderate_dst_10/moderate_dst_10.a7m` | 64 | 361 | 0.3574975 | 3.345804 | 203 | 186 |
| `data/dlc01/sessions/islands/pool/moderate_dst_11/moderate_dst_11.a7m` | 128 | 71 | 0.1809902 | 2.384984 | 66 | 61 |
| `data/dlc01/sessions/islands/pool/moderate_encounter_01/moderate_encounter_01.a7m` | 256 | 1,702 | 0.1809902 | 4.265754 | 1,680 | 1,516 |
| `data/dlc01/sessions/islands/pool/moderate_strandedsailor_01/moderate_strandedsailor_01.a7m` | 320 | 1,597 | 0.06710313 | 3.497896 | 1,557 | 1,524 |
| `data/dlc03/sessions/islands/pool/colony03_3rdparty09_01/colony03_3rdparty09_01.a7m` | 192 | 191 | 0.1684236 | 4.141282 | 79 | 56 |
| `data/dlc03/sessions/islands/pool/colony03_a01_01/colony03_a01_01.a7m` | 320 | 1,975 | 0.2765906 | 4.329283 | 1,971 | 1,855 |
| `data/dlc03/sessions/islands/pool/colony03_a01_02_mp/colony03_a01_02_mp.a7m` | 320 | 2,807 | 0.08520728 | 6.065228 | 2,771 | 2,644 |
| `data/dlc03/sessions/islands/pool/colony03_a01_02/colony03_a01_02.a7m` | 320 | 2,807 | 0.08520728 | 6.065228 | 2,771 | 2,644 |
| `data/dlc03/sessions/islands/pool/colony03_a01_03/colony03_a01_03.a7m` | 320 | 2,390 | 0.3284468 | 2.583554 | 2,382 | 2,251 |
| `data/dlc03/sessions/islands/pool/colony03_a01_04/colony03_a01_04.a7m` | 320 | 2,850 | 0.2091374 | 3.769506 | 2,839 | 2,722 |
| `data/dlc03/sessions/islands/pool/colony03_a01_05/colony03_a01_05.a7m` | 128 | 822 | 0.2906957 | 4.038627 | 813 | 751 |
| `data/dlc03/sessions/islands/pool/colony03_a01_06/colony03_a01_06.a7m` | 128 | 569 | 0.3787574 | 2.73578 | 561 | 524 |
| `data/dlc03/sessions/islands/pool/colony03_a01_07/colony03_a01_07.a7m` | 128 | 626 | 0.2632102 | 2.57851 | 626 | 583 |
| `data/dlc03/sessions/islands/pool/colony03_a01_08/colony03_a01_08.a7m` | 128 | 1,657 | 0.00635653 | 3.245516 | 1,646 | 1,575 |
| `data/dlc03/sessions/islands/pool/colony03_a02_01/colony03_a02_01.a7m` | 256 | 181 | 0.4042378 | 3.675417 | 181 | 177 |
| `data/dlc03/sessions/islands/pool/colony03_a02_02/colony03_a02_02.a7m` | 256 | 227 | 0.2562517 | 5.360828 | 225 | 220 |
| `data/dlc03/sessions/islands/pool/colony03_a02_03/colony03_a02_03.a7m` | 256 | 170 | 0.3758684 | 4.392426 | 170 | 166 |
| `data/dlc03/sessions/islands/pool/colony03_a02_04/colony03_a02_04.a7m` | 256 | 56 | 0.3375995 | 3.369685 | 54 | 50 |
| `data/dlc03/sessions/islands/pool/colony03_a03_01/colony03_a03_01.a7m` | 768 | 239 | 0.1470626 | 7.660494 | 236 | 159 |
| `data/dlc03/sessions/islands/pool/colony03_d_01/colony03_d_01.a7m` | 64 | 5 | 0.4252903 | 0.9709712 | 5 | 4 |
| `data/dlc03/sessions/islands/pool/colony03_d_03/colony03_d_03.a7m` | 64 | 6 | 0.3468283 | 0.8091369 | 6 | 5 |
| `data/dlc03/sessions/islands/pool/colony03_d_08/colony03_d_08.a7m` | 64 | 6 | 0.6455569 | 5.430603 | 6 | 5 |
| `data/dlc03/sessions/islands/pool/colony03_d_16/colony03_d_16.a7m` | 64 | 6 | 1.474615 | 2.582384 | 6 | 4 |
| `data/dlc03/sessions/islands/pool/colony03_d_17/colony03_d_17.a7m` | 64 | 10 | 1.024479 | 2.112693 | 10 | 4 |
| `data/dlc03/sessions/islands/pool/colony03_d_18/colony03_d_18.a7m` | 64 | 121 | 0.3951657 | 2.006737 | 83 | 60 |
| `data/dlc06/sessions/islands/pool/colony02_3rdparty10_01/colony02_3rdparty10_01.a7m` | 320 | 2,764 | 0.2342454 | 3.322902 | 2,575 | 2,408 |
| `data/dlc06/sessions/islands/pool/colony02_d_01/colony02_d_01.a7m` | 128 | 129 | 0.1461557 | 2.346653 | 102 | 102 |
| `data/dlc06/sessions/islands/pool/colony02_d_02/colony02_d_02.a7m` | 128 | 136 | 0.1150324 | 4.265826 | 114 | 111 |
| `data/dlc06/sessions/islands/pool/colony02_d_03/colony02_d_03.a7m` | 128 | 162 | 0.06418043 | 3.512995 | 141 | 128 |
| `data/dlc06/sessions/islands/pool/colony02_d_04/colony02_d_04.a7m` | 128 | 184 | -0.1237781 | 2.790573 | 177 | 169 |
| `data/dlc06/sessions/islands/pool/colony02_d_05/colony02_d_05.a7m` | 128 | 107 | 0.1535912 | 4.670283 | 85 | 85 |
| `data/dlc06/sessions/islands/pool/colony02_d_06/colony02_d_06.a7m` | 128 | 259 | 0.1121663 | 2.685128 | 229 | 223 |
| `data/dlc06/sessions/islands/pool/colony02_d_07/colony02_d_07.a7m` | 128 | 97 | 0.1408481 | 2.546865 | 87 | 87 |
| `data/dlc06/sessions/islands/pool/colony02_d_08/colony02_d_08.a7m` | 128 | 237 | 0.02599011 | 3.025285 | 215 | 209 |
| `data/dlc06/sessions/islands/pool/colony02_d_09/colony02_d_09.a7m` | 128 | 200 | 0.05412816 | 2.914672 | 173 | 172 |
| `data/dlc06/sessions/islands/pool/colony02_d_10/colony02_d_10.a7m` | 128 | 233 | 0.1121663 | 8.606647 | 210 | 207 |
| `data/dlc06/sessions/islands/pool/colony02_l_01/colony02_l_01.a7m` | 320 | 2,644 | 0.00102781 | 5.467779 | 2,335 | 2,254 |
| `data/dlc06/sessions/islands/pool/colony02_l_03/colony02_l_03.a7m` | 320 | 2,636 | 0.06301703 | 4.973324 | 2,370 | 2,217 |
| `data/dlc06/sessions/islands/pool/colony02_l_05/colony02_l_05.a7m` | 384 | 1,479 | 0.00979038 | 2.744521 | 1,303 | 1,200 |
| `data/dlc06/sessions/islands/pool/colony02_l_06/colony02_l_06.a7m` | 384 | 1,018 | 0.03641655 | 2.188854 | 939 | 878 |
| `data/dlc06/sessions/islands/pool/colony02_m_02/colony02_m_02.a7m` | 320 | 3,306 | -0.1359624 | 5.494115 | 3,055 | 2,770 |
| `data/dlc06/sessions/islands/pool/colony02_m_04/colony02_m_04.a7m` | 320 | 1,804 | 0.1408553 | 3.412499 | 1,697 | 1,636 |
| `data/dlc06/sessions/islands/pool/colony02_m_05/colony02_m_05.a7m` | 320 | 1,362 | 0.2695299 | 4.613721 | 1,177 | 1,106 |
| `data/dlc06/sessions/islands/pool/colony02_m_09/colony02_m_09.a7m` | 256 | 875 | 0.01884906 | 2.707886 | 727 | 668 |
| `data/dlc06/sessions/islands/pool/colony02_s_01/colony02_s_01.a7m` | 192 | 725 | 0.01125781 | 4.253742 | 664 | 616 |
| `data/dlc06/sessions/islands/pool/colony02_s_02/colony02_s_02.a7m` | 192 | 1,187 | 0.3302781 | 3.386582 | 1,119 | 1,048 |
| `data/dlc06/sessions/islands/pool/colony02_s_03/colony02_s_03.a7m` | 256 | 710 | 0.06351328 | 5.963996 | 648 | 622 |
| `data/dlc06/sessions/islands/pool/colony02_s_05/colony02_s_05.a7m` | 192 | 1,388 | 0.1202816 | 2.88877 | 1,321 | 1,296 |
| `data/dlc06/sessions/islands/pool/colony02_settlement_01/colony02_settlement_01.a7m` | 192 | 598 | 0.1292995 | 4.44742 | 563 | 514 |
| `data/dlc06/sessions/islands/pool/colony02_storyisland_01/colony02_storyisland_01.a7m` | 192 | 659 | 0.1838333 | 4.271189 | 376 | 259 |
| `data/dlc06/sessions/islands/pool/colony02_storyisland_02/colony02_storyisland_02.a7m` | 192 | 1,811 | 0.03588636 | 3.41486 | 1,207 | 435 |
| `data/dlc06/sessions/islands/pool/colony02_storyisland_03/colony02_storyisland_03.a7m` | 192 | 67 | 0.3531983 | 1.815254 | 48 | 44 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_d_01/scenario02_d_01.a7m` | 128 | 129 | 0.1461557 | 2.346653 | 102 | 102 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_d_02/scenario02_d_02.a7m` | 128 | 145 | 0.1150324 | 4.265826 | 123 | 120 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_d_03/scenario02_d_03.a7m` | 128 | 159 | 0.06418043 | 3.512995 | 137 | 125 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_d_05/scenario02_d_05.a7m` | 128 | 103 | 0.1535912 | 4.670283 | 81 | 81 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_d_06/scenario02_d_06.a7m` | 128 | 258 | 0.1121663 | 2.685128 | 228 | 222 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_d_07/scenario02_d_07.a7m` | 128 | 95 | 0.1408481 | 2.546865 | 85 | 85 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_d_08/scenario02_d_08.a7m` | 128 | 269 | 0.02599011 | 3.025285 | 247 | 241 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_d_09/scenario02_d_09.a7m` | 128 | 238 | 0.05412816 | 2.914672 | 209 | 209 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_d_10/scenario02_d_10.a7m` | 128 | 239 | 0.1121663 | 8.606647 | 216 | 207 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_d_11/scenario02_d_11.a7m` | 128 | 169 | -0.1237781 | 2.790573 | 155 | 147 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_l_01/scenario02_l_01.a7m` | 320 | 8,528 | 0.00102781 | 5.724916 | 8,187 | 7,999 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_s_01/scenario02_s_01.a7m` | 192 | 2,796 | 0.00134561 | 3.801639 | 2,738 | 2,694 |
| `data/dlc10/scenario02/sessions/islands/pool/scenario02_s_02/scenario02_s_02.a7m` | 192 | 2,327 | 0.00827816 | 2.600913 | 2,235 | 2,167 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_3rdparty04_01/scenario03_3rdparty04_01.a7m` | 256 | 5,649 | 0.10055 | 11.98968 | 5,220 | 4,901 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_01_aa/scenario03_d_01_aa.a7m` | 128 | 976 | 0.2056689 | 1.976867 | 501 | 464 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_01/scenario03_d_01.a7m` | 128 | 996 | 0.2056689 | 1.976867 | 522 | 490 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_02_aa/scenario03_d_02_aa.a7m` | 128 | 835 | 0.4180112 | 3.793169 | 811 | 739 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_02/scenario03_d_02.a7m` | 128 | 846 | 0.4180112 | 3.793169 | 826 | 751 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_03/scenario03_d_03.a7m` | 128 | 702 | 0.6317375 | 3.295237 | 698 | 689 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_04_aa/scenario03_d_04_aa.a7m` | 128 | 617 | 0.6139361 | 5.490276 | 236 | 178 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_04/scenario03_d_04.a7m` | 128 | 635 | 0.6139361 | 5.490276 | 261 | 193 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_05/scenario03_d_05.a7m` | 128 | 979 | 0.3087814 | 3.064738 | 975 | 964 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_07/scenario03_d_07.a7m` | 64 | 254 | 0.6134537 | 6.135561 | 249 | 201 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_09/scenario03_d_09.a7m` | 128 | 156 | 0.3381146 | 2.336306 | 152 | 149 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_10/scenario03_d_10.a7m` | 128 | 371 | 0.4265776 | 2.789551 | 367 | 364 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_11/scenario03_d_11.a7m` | 128 | 260 | 0.5093253 | 3.032683 | 252 | 251 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_12_aa/scenario03_d_12_aa.a7m` | 128 | 752 | 0.2555581 | 11.98968 | 728 | 703 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_12/scenario03_d_12.a7m` | 128 | 767 | 0.2555581 | 11.98968 | 751 | 729 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_13/scenario03_d_13.a7m` | 128 | 499 | 0.3384521 | 2.407727 | 487 | 471 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_14/scenario03_d_14.a7m` | 128 | 263 | 0.3347979 | 2.726651 | 259 | 249 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_15/scenario03_d_15.a7m` | 128 | 365 | 0.3316105 | 2.737082 | 356 | 350 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_16/scenario03_d_16.a7m` | 128 | 114 | 0.3546952 | 1.469516 | 112 | 112 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_18/scenario03_d_18.a7m` | 128 | 157 | 0.3310223 | 1.788186 | 155 | 155 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_19/scenario03_d_19.a7m` | 128 | 328 | 0.3316105 | 2.737082 | 318 | 314 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_20_aa/scenario03_d_20_aa.a7m` | 128 | 164 | 0.4956144 | 3.032683 | 148 | 149 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_d_20/scenario03_d_20.a7m` | 128 | 152 | 0.4956144 | 3.032683 | 148 | 149 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_l_04/scenario03_l_04.a7m` | 320 | 33,950 | 0.300435 | 36.3979 | 33,775 | 33,418 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_m_01/scenario03_m_01_river_01.a7m` | 320 | 12,449 | 0.2141518 | 8.423858 | 12,390 | 11,162 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_m_01/scenario03_m_01.a7m` | 320 | 9,293 | 0.3326403 | 8.423858 | 9,264 | 8,130 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_s_01/scenario03_s_01.a7m` | 192 | 3,297 | 0.3462304 | 1.984277 | 3,259 | 3,028 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_s_02/scenario03_s_02.a7m` | 192 | 4,160 | 0.1748742 | 4.251801 | 4,062 | 3,674 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_s_03/scenario03_s_03.a7m` | 192 | 3,589 | 0.1172624 | 3.147149 | 3,553 | 3,335 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_s_04/scenario03_s_04.a7m` | 192 | 7,646 | 0.05439782 | 3.165156 | 6,795 | 6,528 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_storyisland_01/scenario03_storyisland_01.a7m` | 128 | 828 | 0.2240213 | 11.98968 | 777 | 651 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_storyisland_02/scenario03_storyisland_02.a7m` | 128 | 872 | 0.05019786 | 3.793169 | 835 | 740 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_storyisland_03/scenario03_storyisland_03.a7m` | 192 | 3,039 | 0.3462304 | 1.984277 | 3,003 | 2,916 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_storyisland_04/scenario03_storyisland_04.a7m` | 192 | 3,345 | 0.1172624 | 3.147149 | 3,310 | 3,207 |
| `data/dlc11/scenario03/sessions/islands/pool/scenario03_storyisland_05/scenario03_storyisland_05.a7m` | 192 | 7,037 | 0.05439782 | 3.165156 | 6,188 | 6,058 |
| `data/dlc12/scenario04/sessions/islands/colony01/hub_island_01/hub_island_01.a7m` | 192 | 1,548 | 0.06138242 | 11.98968 | 1,490 | 1,322 |
| `data/dlc12/scenario04/sessions/islands/colony01/hub_island_02/hub_island_02.a7m` | 192 | 596 | 0.2046252 | 6.198182 | 553 | 457 |
| `data/dlc12/scenario04/sessions/islands/colony01/hub_island_03/hub_island_03.a7m` | 192 | 997 | 0.3488038 | 3.793169 | 889 | 739 |
| `data/dlc12/scenario04/sessions/islands/colony01/trader_island_01/trader_island_01.a7m` | 256 | 950 | 0.07234612 | 2.236109 | 491 | 187 |
| `data/dlc12/scenario04/sessions/islands/colony01/trader_island_02/trader_island_02.a7m` | 192 | 666 | 0.3316105 | 3.032683 | 567 | 545 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_c_01/colony01_c_01.a7m` | 768 | 161,484 | 0.06941417 | 8.406431 | 161,340 | 159,085 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_l_06/colony01_l_06_river_01.a7m` | 320 | 27,958 | 0.2749299 | 36.3979 | 27,838 | 27,493 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_l_06/colony01_l_06.a7m` | 320 | 28,366 | 0.3000052 | 36.3979 | 28,292 | 27,280 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_l_07/colony01_l_07_river_01.a7m` | 320 | 20,098 | 0.1485668 | 4.091783 | 20,040 | 19,333 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_l_07/colony01_l_07.a7m` | 320 | 20,485 | 0.2957387 | 4.091783 | 20,441 | 19,449 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_l_08/colony01_l_08_river_01.a7m` | 384 | 24,136 | 0.1411765 | 4.565381 | 24,076 | 23,228 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_l_08/colony01_l_08.a7m` | 384 | 24,032 | 0.1411765 | 4.565381 | 23,984 | 23,029 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_m_07/colony01_m_07_river_01.a7m` | 320 | 15,105 | 0.1409264 | 20.47049 | 14,748 | 14,543 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_m_07/colony01_m_07.a7m` | 320 | 14,571 | 0.1409264 | 20.47049 | 14,275 | 14,104 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_m_08/colony01_m_08_river_01.a7m` | 320 | 15,914 | 0.3000036 | 3.463296 | 15,853 | 15,505 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_m_08/colony01_m_08.a7m` | 320 | 16,162 | 0.09019608 | 3.463296 | 16,117 | 15,451 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_m_09/colony01_m_09_river_01.a7m` | 320 | 12,118 | 0.1803922 | 3.54134 | 12,076 | 11,819 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_m_09/colony01_m_09.a7m` | 320 | 12,406 | 0.1803922 | 3.54134 | 12,346 | 11,903 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_m_10/colony01_m_10_river_01.a7m` | 320 | 14,164 | 0.1485668 | 8.423858 | 14,105 | 13,640 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_m_10/colony01_m_10.a7m` | 320 | 14,652 | 0.3160678 | 8.423858 | 14,596 | 13,606 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_s_05/colony01_s_05.a7m` | 192 | 4,845 | 0.3083837 | 2.106076 | 4,834 | 4,811 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_s_06/colony01_s_06.a7m` | 192 | 7,825 | 0.3114648 | 4.424843 | 7,805 | 7,620 |
| `data/dlc12/sessions/islands/pool/colony01/colony01_s_07/colony01_s_07.a7m` | 192 | 3,374 | 0.2775308 | 3.154194 | 3,371 | 3,330 |
| `data/eoy21/sessions/islands/pool/colony01_dggj_01/colony01_dggj_01.a7m` | 128 | 979 | 0.3087814 | 3.064738 | 975 | 964 |
| `data/eoy21/sessions/islands/pool/colony01_dggj_04/colony01_dggj_04.a7m` | 128 | 670 | 0.01398998 | 9.183265 | 277 | 215 |
| `data/eoy21/sessions/islands/pool/colony01_dggj_06/colony01_dggj_06.a7m` | 128 | 156 | 0.3381146 | 2.336306 | 152 | 149 |
| `data/eoy21/sessions/islands/pool/colony01_dggj_08/colony01_dggj_08.a7m` | 128 | 846 | 0.4180112 | 3.793169 | 826 | 751 |
| `data/eoy21/sessions/islands/pool/colony01_dggj_09/colony01_dggj_09.a7m` | 128 | 24 | 0.7174651 | 3.076822 | 20 | 10 |
| `data/eoy21/sessions/islands/pool/colony01_dggj_10/colony01_dggj_10.a7m` | 128 | 773 | 0.2555581 | 11.98968 | 758 | 734 |
| `data/eoy21/sessions/islands/pool/colony01_dggj_11/colony01_dggj_11.a7m` | 128 | 7 | 0.3627285 | 1.33903 | 3 | 4 |
| `data/eoy21/sessions/islands/pool/ggj_l_01/ggj_l_01.a7m` | 384 | 26,022 | 0.07234612 | 4.089832 | 24,954 | 23,794 |
| `data/sessions/_benchmark/islands/benchmark_island/benchmark_island.a7m` | 320 | 13,547 | 0.1713247 | 4.194156 | 13,301 | 13,098 |
| `data/sessions/islands/campaign/colony01/chapter03/campaign_colony01_atoll_01/campaign_colony01_atoll_01.a7m` | 384 | 7,563 | 0.2046252 | 11.98968 | 7,323 | 5,628 |
| `data/sessions/islands/campaign/colony01/chapter03/campaign_colony01_burnt_island_01/campaign_colony01_burnt_island_01.a7m` | 192 | 1,727 | 0.1539384 | 3.668908 | 1,562 | 1,453 |
| `data/sessions/islands/campaign/colony01/chapter03/campaign_colony01_la_isla_01/campaign_colony01_la_isla_01.a7m` | 320 | 15,946 | 0.1485668 | 4.091783 | 15,851 | 15,138 |
| `data/sessions/islands/campaign/colony01/chapter03/campaign_colony01_prosperity_01/campaign_colony01_prosperity_01.a7m` | 320 | 12,990 | 0.3297376 | 4.740877 | 12,963 | 12,894 |
| `data/sessions/islands/campaign/colony01/prologue/campaign_colony01_prologue_deco/campaign_colony01_prologue_deco.a7m` | 384 | 13,592 | 0.5023799 | 2.519418 | 13,591 | 13,575 |
| `data/sessions/islands/campaign/colony01/prologue/campaign_colony01_prologue/campaign_colony01_prologue.a7m` | 320 | 25,961 | 0.09285087 | 5.760513 | 24,872 | 24,139 |
| `data/sessions/islands/campaign/moderate/chapter01/campaign_moderate_enemy01_01/campaign_moderate_enemy01_01.a7m` | 320 | 16,905 | 0.1713247 | 4.194156 | 16,729 | 16,522 |
| `data/sessions/islands/campaign/moderate/chapter01/campaign_moderate_player01_01/campaign_moderate_player01_01.a7m` | 320 | 17,954 | 0.08364464 | 4.899525 | 17,600 | 17,263 |
| `data/sessions/islands/campaign/moderate/chapter04/campaign_moderate_pyrphorians01/campaign_moderate_pyrphorians01.a7m` | 192 | 1,279 | 0.3407469 | 4.476401 | 1,272 | 1,025 |
| `data/sessions/islands/pool/colony01/colony01_3rdparty04_01/colony01_3rdparty04_01.a7m` | 256 | 5,712 | 0.10055 | 11.98968 | 5,271 | 4,944 |
| `data/sessions/islands/pool/colony01/colony01_3rdparty05_01/colony01_3rdparty05_01.a7m` | 128 | 3,986 | 0.1506816 | 3.04455 | 2,846 | 2,202 |
| `data/sessions/islands/pool/colony01/colony01_d_01/colony01_d_01.a7m` | 128 | 996 | 0.2056689 | 1.976867 | 522 | 490 |
| `data/sessions/islands/pool/colony01/colony01_d_02/colony01_d_02.a7m` | 128 | 846 | 0.4180112 | 3.793169 | 826 | 751 |
| `data/sessions/islands/pool/colony01/colony01_d_03/colony01_d_03.a7m` | 128 | 702 | 0.6317375 | 3.295237 | 698 | 689 |
| `data/sessions/islands/pool/colony01/colony01_d_04/colony01_d_04.a7m` | 128 | 635 | 0.6139361 | 5.490276 | 261 | 193 |
| `data/sessions/islands/pool/colony01/colony01_d_05/colony01_d_05.a7m` | 128 | 979 | 0.3087814 | 3.064738 | 975 | 964 |
| `data/sessions/islands/pool/colony01/colony01_d_06/colony01_d_06.a7m` | 128 | 237 | 0.310029 | 2.382568 | 235 | 236 |
| `data/sessions/islands/pool/colony01/colony01_d_07/colony01_d_07.a7m` | 64 | 254 | 0.6134537 | 6.135561 | 249 | 201 |
| `data/sessions/islands/pool/colony01/colony01_d_08/colony01_d_08.a7m` | 128 | 111 | 0.7000509 | 2.128231 | 111 | 111 |
| `data/sessions/islands/pool/colony01/colony01_d_09/colony01_d_09.a7m` | 128 | 156 | 0.3381146 | 2.336306 | 152 | 149 |
| `data/sessions/islands/pool/colony01/colony01_d_10/colony01_d_10.a7m` | 128 | 371 | 0.4265776 | 2.789551 | 367 | 364 |
| `data/sessions/islands/pool/colony01/colony01_d_11/colony01_d_11.a7m` | 128 | 260 | 0.5093253 | 3.032683 | 252 | 251 |
| `data/sessions/islands/pool/colony01/colony01_d_12/colony01_d_12.a7m` | 128 | 767 | 0.2555581 | 11.98968 | 751 | 729 |
| `data/sessions/islands/pool/colony01/colony01_d_13/colony01_d_13.a7m` | 128 | 499 | 0.3384521 | 2.407727 | 487 | 471 |
| `data/sessions/islands/pool/colony01/colony01_d_14/colony01_d_14.a7m` | 128 | 263 | 0.3347979 | 2.726651 | 259 | 249 |
| `data/sessions/islands/pool/colony01/colony01_d_15/colony01_d_15.a7m` | 128 | 365 | 0.3316105 | 2.737082 | 356 | 350 |
| `data/sessions/islands/pool/colony01/colony01_d_16/colony01_d_16.a7m` | 128 | 114 | 0.3546952 | 1.469516 | 112 | 112 |
| `data/sessions/islands/pool/colony01/colony01_d_18/colony01_d_18.a7m` | 128 | 157 | 0.3310223 | 1.788186 | 155 | 155 |
| `data/sessions/islands/pool/colony01/colony01_d_19/colony01_d_19.a7m` | 128 | 328 | 0.3316105 | 2.737082 | 318 | 314 |
| `data/sessions/islands/pool/colony01/colony01_d_20/colony01_d_20.a7m` | 128 | 152 | 0.4956144 | 3.032683 | 148 | 149 |
| `data/sessions/islands/pool/colony01/colony01_l_01/colony01_l_01_river_01.a7m` | 320 | 29,951 | 0.3000139 | 3.274712 | 29,699 | 29,373 |
| `data/sessions/islands/pool/colony01/colony01_l_01/colony01_l_01.a7m` | 320 | 29,713 | 0.3000139 | 3.274712 | 29,515 | 29,245 |
| `data/sessions/islands/pool/colony01/colony01_l_02/colony01_l_02_river_01.a7m` | 384 | 33,683 | 0.3000721 | 2.928007 | 33,314 | 32,834 |
| `data/sessions/islands/pool/colony01/colony01_l_02/colony01_l_02.a7m` | 384 | 32,424 | 0.3000721 | 2.519418 | 32,151 | 31,657 |
| `data/sessions/islands/pool/colony01/colony01_l_03/colony01_l_03_river_01.a7m` | 384 | 24,789 | 0.2778402 | 4.565381 | 24,719 | 24,083 |
| `data/sessions/islands/pool/colony01/colony01_l_03/colony01_l_03.a7m` | 384 | 24,204 | 0.2968206 | 4.565381 | 24,167 | 23,650 |
| `data/sessions/islands/pool/colony01/colony01_l_04/colony01_l_04_river_01.a7m` | 320 | 38,218 | 0.0627451 | 36.3979 | 37,965 | 36,168 |
| `data/sessions/islands/pool/colony01/colony01_l_04/colony01_l_04.a7m` | 320 | 37,871 | 0.0627451 | 36.3979 | 37,701 | 35,633 |
| `data/sessions/islands/pool/colony01/colony01_l_05/colony01_l_05_river_01.a7m` | 320 | 20,220 | 0.2775308 | 13.05367 | 20,165 | 19,758 |
| `data/sessions/islands/pool/colony01/colony01_l_05/colony01_l_05.a7m` | 320 | 20,694 | 0.2775308 | 13.05367 | 20,667 | 20,489 |
| `data/sessions/islands/pool/colony01/colony01_m_01/colony01_m_01_river_01.a7m` | 320 | 12,573 | 0.2141518 | 8.423858 | 12,517 | 12,170 |
| `data/sessions/islands/pool/colony01/colony01_m_01/colony01_m_01.a7m` | 320 | 12,296 | 0.3326403 | 8.423858 | 12,266 | 11,976 |
| `data/sessions/islands/pool/colony01/colony01_m_02/colony01_m_02_river_01.a7m` | 320 | 13,227 | 0.3297376 | 4.740877 | 13,200 | 13,122 |
| `data/sessions/islands/pool/colony01/colony01_m_02/colony01_m_02.a7m` | 320 | 13,586 | 0.3297376 | 3.148355 | 13,567 | 13,497 |
| `data/sessions/islands/pool/colony01/colony01_m_03/colony01_m_03_river_01.a7m` | 320 | 21,207 | 0.306959 | 3.463296 | 21,001 | 20,836 |
| `data/sessions/islands/pool/colony01/colony01_m_03/colony01_m_03.a7m` | 320 | 21,742 | 0.306959 | 3.463296 | 21,632 | 21,100 |
| `data/sessions/islands/pool/colony01/colony01_m_04/colony01_m_04_river_01.a7m` | 320 | 22,650 | 0.3000036 | 4.053913 | 22,554 | 21,975 |
| `data/sessions/islands/pool/colony01/colony01_m_04/colony01_m_04.a7m` | 320 | 22,002 | 0.3000036 | 4.053913 | 21,975 | 21,442 |
| `data/sessions/islands/pool/colony01/colony01_m_05/colony01_m_05_river_01.a7m` | 320 | 16,039 | 0.1485668 | 4.091783 | 15,944 | 15,218 |
| `data/sessions/islands/pool/colony01/colony01_m_05/colony01_m_05.a7m` | 320 | 15,866 | 0.2957387 | 4.091783 | 15,808 | 15,230 |
| `data/sessions/islands/pool/colony01/colony01_m_06/colony01_m_06_river_01.a7m` | 320 | 17,915 | 0.2557344 | 2.789337 | 17,715 | 17,578 |
| `data/sessions/islands/pool/colony01/colony01_m_06/colony01_m_06.a7m` | 320 | 17,767 | 0.2557344 | 2.789337 | 17,592 | 17,491 |
| `data/sessions/islands/pool/colony01/colony01_s_01/colony01_s_01.a7m` | 192 | 3,284 | 0.3462304 | 1.984277 | 3,248 | 3,160 |
| `data/sessions/islands/pool/colony01/colony01_s_02/colony01_s_02.a7m` | 192 | 4,446 | 0.1748742 | 4.251801 | 4,350 | 3,865 |
| `data/sessions/islands/pool/colony01/colony01_s_03/colony01_s_03.a7m` | 192 | 3,658 | 0.1172624 | 3.147149 | 3,623 | 3,520 |
| `data/sessions/islands/pool/colony01/colony01_s_04/colony01_s_04.a7m` | 192 | 7,705 | 0.05439782 | 3.165156 | 6,856 | 6,719 |
| `data/sessions/islands/pool/moderate/community_island/community_island_river_01.a7m` | 320 | 19,024 | 0.0627451 | 5.693935 | 18,664 | 18,597 |
| `data/sessions/islands/pool/moderate/community_island/community_island.a7m` | 320 | 19,727 | 0.2796575 | 5.693935 | 19,446 | 19,391 |
| `data/sessions/islands/pool/moderate/moderate_3rdparty02_01/moderate_3rdparty02_01.a7m` | 128 | 2,242 | 0.1809902 | 2.958353 | 2,090 | 1,028 |
| `data/sessions/islands/pool/moderate/moderate_3rdparty03_01/moderate_3rdparty03_01.a7m` | 192 | 3,991 | 0.1130627 | 3.918483 | 3,894 | 3,539 |
| `data/sessions/islands/pool/moderate/moderate_3rdparty07_01/moderate_3rdparty07_01.a7m` | 128 | 522 | 0.2700701 | 2.868886 | 482 | 320 |
| `data/sessions/islands/pool/moderate/moderate_3rdparty08_01/moderate_3rdparty08_01.a7m` | 128 | 1,471 | 0.03588636 | 5.052706 | 1,333 | 870 |
| `data/sessions/islands/pool/moderate/moderate_d_01/moderate_d_01.a7m` | 64 | 210 | 0.3471396 | 1.669186 | 170 | 153 |
| `data/sessions/islands/pool/moderate/moderate_d_02/moderate_d_02.a7m` | 64 | 216 | 0.5477484 | 2.025038 | 185 | 184 |
| `data/sessions/islands/pool/moderate/moderate_d_03/moderate_d_03.a7m` | 128 | 430 | 0.2873726 | 1.951606 | 397 | 378 |
| `data/sessions/islands/pool/moderate/moderate_d_04/moderate_d_04.a7m` | 64 | 202 | 0.2750134 | 2.427659 | 194 | 185 |
| `data/sessions/islands/pool/moderate/moderate_d_05/moderate_d_05.a7m` | 128 | 206 | 0.1809902 | 2.066896 | 203 | 201 |
| `data/sessions/islands/pool/moderate/moderate_d_06/moderate_d_06.a7m` | 128 | 297 | 0.3924405 | 2.950403 | 289 | 286 |
| `data/sessions/islands/pool/moderate/moderate_d_07/moderate_d_07.a7m` | 128 | 129 | 0.3426435 | 1.735463 | 124 | 124 |
| `data/sessions/islands/pool/moderate/moderate_d_08/moderate_d_08.a7m` | 128 | 210 | 0.4080627 | 1.932877 | 202 | 192 |
| `data/sessions/islands/pool/moderate/moderate_d_09/moderate_d_09.a7m` | 128 | 488 | 0.6501523 | 2.461176 | 449 | 448 |
| `data/sessions/islands/pool/moderate/moderate_d_11/moderate_d_11.a7m` | 128 | 432 | 0.452803 | 2.448139 | 430 | 431 |
| `data/sessions/islands/pool/moderate/moderate_d_12/moderate_d_12.a7m` | 128 | 82 | 0.4630617 | 1.430064 | 80 | 76 |
| `data/sessions/islands/pool/moderate/moderate_d_13/moderate_d_13.a7m` | 128 | 200 | 0.3739721 | 1.887293 | 194 | 192 |
| `data/sessions/islands/pool/moderate/moderate_d_14/moderate_d_14.a7m` | 128 | 154 | 0.3097494 | 1.776455 | 125 | 125 |
| `data/sessions/islands/pool/moderate/moderate_d_15/moderate_d_15.a7m` | 128 | 192 | 0.4190986 | 2.438652 | 190 | 189 |
| `data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01_river_01.a7m` | 384 | 16,851 | 0.246275 | 4.210763 | 16,721 | 16,639 |
| `data/sessions/islands/pool/moderate/moderate_l_01/moderate_l_01.a7m` | 384 | 17,213 | 0.3075096 | 3.847434 | 17,180 | 17,103 |
| `data/sessions/islands/pool/moderate/moderate_l_02/moderate_l_02_river_01.a7m` | 320 | 17,737 | 0.06666667 | 4.899525 | 17,429 | 17,208 |
| `data/sessions/islands/pool/moderate/moderate_l_02/moderate_l_02.a7m` | 320 | 18,487 | 0.2491546 | 4.899525 | 18,267 | 17,843 |
| `data/sessions/islands/pool/moderate/moderate_l_03/moderate_l_03_river_01.a7m` | 384 | 14,228 | 0.1567301 | 6.21308 | 14,134 | 14,061 |
| `data/sessions/islands/pool/moderate/moderate_l_03/moderate_l_03.a7m` | 384 | 14,798 | 0.2375578 | 2.950403 | 14,769 | 14,699 |
| `data/sessions/islands/pool/moderate/moderate_l_04/moderate_l_04_river_01.a7m` | 384 | 17,294 | 0.1424159 | 4.05445 | 17,241 | 17,140 |
| `data/sessions/islands/pool/moderate/moderate_l_04/moderate_l_04.a7m` | 384 | 17,353 | 0.3316716 | 4.05445 | 17,315 | 17,229 |
| `data/sessions/islands/pool/moderate/moderate_l_05/moderate_l_05_river_01.a7m` | 384 | 21,448 | 0.2117624 | 2.64449 | 21,244 | 21,092 |
| `data/sessions/islands/pool/moderate/moderate_l_05/moderate_l_05.a7m` | 384 | 21,553 | 0.2829871 | 2.64449 | 21,423 | 21,346 |
| `data/sessions/islands/pool/moderate/moderate_l_06/moderate_l_06_river_01.a7m` | 384 | 17,980 | 0.1886589 | 5.630818 | 17,942 | 16,757 |
| `data/sessions/islands/pool/moderate/moderate_l_06/moderate_l_06.a7m` | 384 | 18,193 | 0.1886589 | 3.022742 | 18,166 | 16,985 |
| `data/sessions/islands/pool/moderate/moderate_l_07/moderate_l_07_river_01.a7m` | 320 | 20,950 | 0.1710087 | 4.194156 | 20,830 | 20,723 |
| `data/sessions/islands/pool/moderate/moderate_l_07/moderate_l_07.a7m` | 320 | 21,614 | 0.1997436 | 4.194156 | 21,537 | 21,457 |
| `data/sessions/islands/pool/moderate/moderate_l_08/moderate_l_08_river_01.a7m` | 320 | 21,318 | 0.1794121 | 3.47684 | 21,151 | 21,045 |
| `data/sessions/islands/pool/moderate/moderate_l_08/moderate_l_08.a7m` | 320 | 21,945 | 0.2096949 | 3.47684 | 21,865 | 21,636 |
| `data/sessions/islands/pool/moderate/moderate_l_09/moderate_l_09_river_01.a7m` | 320 | 16,661 | 0.2091374 | 5.792477 | 16,552 | 16,454 |
| `data/sessions/islands/pool/moderate/moderate_l_09/moderate_l_09.a7m` | 320 | 17,407 | 0.2091374 | 3.769506 | 17,334 | 17,275 |
| `data/sessions/islands/pool/moderate/moderate_l_10/moderate_l_10_river_01.a7m` | 384 | 19,995 | 0.1651709 | 3.23461 | 19,768 | 19,623 |
| `data/sessions/islands/pool/moderate/moderate_l_10/moderate_l_10.a7m` | 384 | 21,626 | 0.1651709 | 3.23461 | 21,583 | 21,319 |
| `data/sessions/islands/pool/moderate/moderate_l_11/moderate_l_11_river_01.a7m` | 384 | 21,508 | 0.09803922 | 5.007632 | 21,258 | 20,829 |
| `data/sessions/islands/pool/moderate/moderate_l_11/moderate_l_11.a7m` | 384 | 22,525 | 0.2571444 | 5.007632 | 22,462 | 21,608 |
| `data/sessions/islands/pool/moderate/moderate_l_12/moderate_l_12_river_01.a7m` | 384 | 17,514 | 0.1642424 | 2.809997 | 16,526 | 16,367 |
| `data/sessions/islands/pool/moderate/moderate_l_12/moderate_l_12.a7m` | 384 | 17,605 | 0.1642424 | 2.809997 | 16,632 | 16,518 |
| `data/sessions/islands/pool/moderate/moderate_l_13/moderate_l_13_river_01.a7m` | 320 | 16,660 | 0.1478781 | 3.032902 | 15,600 | 15,536 |
| `data/sessions/islands/pool/moderate/moderate_l_13/moderate_l_13.a7m` | 320 | 17,112 | 0.2294182 | 3.032902 | 16,133 | 16,081 |
| `data/sessions/islands/pool/moderate/moderate_l_14/moderate_l_14_river_01.a7m` | 384 | 16,668 | 0.0627451 | 8.242051 | 16,224 | 16,021 |
| `data/sessions/islands/pool/moderate/moderate_l_14/moderate_l_14.a7m` | 384 | 17,400 | 0.3340037 | 2.646043 | 17,111 | 16,966 |
| `data/sessions/islands/pool/moderate/moderate_m_01/moderate_m_01_river_01.a7m` | 320 | 11,434 | 0.0627451 | 2.566765 | 11,152 | 11,080 |
| `data/sessions/islands/pool/moderate/moderate_m_01/moderate_m_01.a7m` | 320 | 11,692 | 0.3305027 | 2.566765 | 11,438 | 11,364 |
| `data/sessions/islands/pool/moderate/moderate_m_02/moderate_m_02_river_01.a7m` | 320 | 9,165 | 0.0627451 | 2.299692 | 8,971 | 8,861 |
| `data/sessions/islands/pool/moderate/moderate_m_02/moderate_m_02.a7m` | 320 | 9,092 | 0.1333333 | 2.299692 | 8,958 | 8,849 |
| `data/sessions/islands/pool/moderate/moderate_m_03/moderate_m_03_river_01.a7m` | 320 | 10,675 | 0.07941412 | 3.15972 | 10,642 | 10,593 |
| `data/sessions/islands/pool/moderate/moderate_m_03/moderate_m_03.a7m` | 320 | 10,885 | 0.07941412 | 3.15972 | 10,860 | 10,824 |
| `data/sessions/islands/pool/moderate/moderate_m_04/moderate_m_04_river_01.a7m` | 320 | 11,447 | 0.08235294 | 6.065228 | 11,370 | 11,312 |
| `data/sessions/islands/pool/moderate/moderate_m_04/moderate_m_04.a7m` | 320 | 11,637 | 0.09411766 | 6.065228 | 11,598 | 11,550 |
| `data/sessions/islands/pool/moderate/moderate_m_05/moderate_m_05_river_01.a7m` | 320 | 12,336 | 0.1083302 | 4.573957 | 12,288 | 12,192 |
| `data/sessions/islands/pool/moderate/moderate_m_05/moderate_m_05.a7m` | 320 | 12,349 | 0.2460894 | 4.573957 | 12,329 | 12,247 |
| `data/sessions/islands/pool/moderate/moderate_m_06/moderate_m_06_river_01.a7m` | 320 | 12,801 | 0.2630502 | 3.599335 | 12,701 | 12,604 |
| `data/sessions/islands/pool/moderate/moderate_m_06/moderate_m_06.a7m` | 320 | 13,147 | 0.2630502 | 3.29186 | 13,099 | 12,999 |
| `data/sessions/islands/pool/moderate/moderate_m_07/moderate_m_07_river_01.a7m` | 320 | 10,816 | 0.09019608 | 3.657254 | 10,711 | 10,636 |
| `data/sessions/islands/pool/moderate/moderate_m_07/moderate_m_07.a7m` | 320 | 11,294 | 0.1903692 | 3.657254 | 11,266 | 11,107 |
| `data/sessions/islands/pool/moderate/moderate_m_08/moderate_m_08_river_01.a7m` | 320 | 11,156 | 0.06666667 | 2.295488 | 9,398 | 9,074 |
| `data/sessions/islands/pool/moderate/moderate_m_08/moderate_m_08.a7m` | 320 | 11,308 | 0.08235294 | 2.295488 | 9,584 | 9,282 |
| `data/sessions/islands/pool/moderate/moderate_m_09/moderate_m_09_river_01.a7m` | 320 | 10,773 | 0.0627451 | 3.375552 | 10,687 | 10,615 |
| `data/sessions/islands/pool/moderate/moderate_m_09/moderate_m_09.a7m` | 320 | 11,145 | 0.0627451 | 3.375552 | 11,089 | 10,862 |
| `data/sessions/islands/pool/moderate/moderate_s_01/moderate_s_01.a7m` | 128 | 2,692 | 0.09019353 | 3.162157 | 2,677 | 2,670 |
| `data/sessions/islands/pool/moderate/moderate_s_02/moderate_s_02.a7m` | 192 | 3,181 | 0.3381113 | 3.106709 | 3,161 | 3,127 |
| `data/sessions/islands/pool/moderate/moderate_s_03/moderate_s_03.a7m` | 192 | 3,969 | 0.1804778 | 2.869065 | 3,940 | 3,922 |
| `data/sessions/islands/pool/moderate/moderate_s_04/moderate_s_04.a7m` | 128 | 2,627 | 0.2340506 | 2.110569 | 2,611 | 2,600 |
| `data/sessions/islands/pool/moderate/moderate_s_05/moderate_s_05.a7m` | 128 | 1,618 | 0.1719172 | 2.432301 | 1,517 | 1,512 |
| `data/sessions/islands/pool/moderate/moderate_s_06/moderate_s_06.a7m` | 192 | 3,022 | 0.209098 | 2.43728 | 2,985 | 2,979 |
| `data/sessions/islands/pool/moderate/moderate_s_07/moderate_s_07.a7m` | 128 | 2,365 | 0.1448446 | 2.746622 | 1,235 | 1,046 |
| `data/sessions/islands/pool/moderate/moderate_s_08/moderate_s_08.a7m` | 128 | 1,279 | 0.3311625 | 2.132597 | 1,173 | 1,158 |
| `data/sessions/islands/pool/moderate/moderate_s_09/moderate_s_09.a7m` | 128 | 2,262 | 0.3315439 | 2.708538 | 2,239 | 2,122 |
| `data/sessions/islands/pool/moderate/moderate_s_10/moderate_s_10.a7m` | 192 | 3,784 | 0.2020486 | 3.302943 | 3,762 | 3,751 |
| `data/sessions/islands/pool/moderate/moderate_s_11/moderate_s_11.a7m` | 128 | 2,749 | 0.2087429 | 2.979642 | 2,733 | 2,705 |
| `data/sessions/islands/pool/moderate/moderate_s_12/moderate_s_12.a7m` | 128 | 1,645 | 0.3166895 | 3.07376 | 1,627 | 1,616 |

## Prop world size — bounds × instance scale

The 5 prop file(s) that occur on the most islands, selected by measured occurrence.
`height` = `(boundsMax.y − boundsMin.y) · |scale.y|`; `footprint` = the larger of the X and Z extents.

### `data/graphics/props/terrain_props/vegetation/water/underwater_plant_02.prp`

- islands: 253; instances: 133,396; distinct scale values: 58,430
- mesh: `data/graphics/props/terrain_props/vegetation/water/rdm/plant_underwater_moderate_02_lod0.rdm`
- mesh extent (`meta+0x1C`/`+0x28`): (1.525879, 0.7096405, 1.378418) WS
- height WS: min 0.01422127 p25 0.4428823 median 0.6121565 p75 0.8292679 mean 0.6432734 max 4.892806
- footprint WS: min 0.03057877 median 1.316378 mean 1.383358 max 10.52058
- height / ws: min 0.0001111 mean 0.00231511 max 0.01865249
- distinct world heights: 58,412 across 133,396 instance(s) — the world size is not constant, so the per-instance scale changes the world size
- max/min height ratio: 344.0484

Most frequent scales for this prop:

| scale | instances | height WS | footprint WS |
|---|---:|---:|---:|
| 1|1|1 | 4,391 | 0.7096405 | 1.525879 |
| 0.8|0.8|0.8 | 2,144 | 0.5677124 | 1.220703 |
| 0.95|0.95|0.95 | 60 | 0.6741585 | 1.449585 |
| 0.9025|0.9025|0.9025 | 31 | 0.6404505 | 1.377106 |
| 0.7737809|0.7737809|0.7737809 | 17 | 0.5491062 | 1.180696 |
| 0.84|0.84|0.84 | 14 | 0.596098 | 1.281738 |
| 0.8819999|0.8819999|0.8819999 | 14 | 0.6259028 | 1.345825 |
| 0.8145062|0.8145062|0.8145062 | 13 | 0.5780066 | 1.242838 |

World-height distribution (equal-width buckets over the measured min..max):

| height WS from | to | instances |
|---:|---:|---:|
| 0.01422127 | 0.8273187 | 99,815 |
| 0.8273187 | 1.640416 | 33,530 |
| 1.640416 | 2.453513 | 42 |
| 2.453513 | 3.266611 | 6 |
| 3.266611 | 4.079708 | 1 |
| 4.079708 | 4.892806 | 2 |

The same prop against each island frame it occurs in:

| ws | instances | mean height WS | mean height / ws |
|---:|---:|---:|---:|
| 64 | 469 | 0.670219 | 0.01047217 |
| 128 | 11,276 | 0.6613152 | 0.00516653 |
| 192 | 11,601 | 0.6674151 | 0.00347612 |
| 256 | 3,266 | 0.6456187 | 0.00252195 |
| 320 | 65,839 | 0.6602284 | 0.00206321 |
| 384 | 37,631 | 0.5932483 | 0.00154492 |
| 768 | 3,314 | 0.72245 | 0.00094069 |

### `data/graphics/props/terrain_props/vegetation/water/underwater_plant_01.prp`

- islands: 199; instances: 83,038; distinct scale values: 32,155
- mesh: `data/graphics/props/terrain_props/vegetation/water/rdm/plant_underwater_moderate_01_lod0.rdm`
- mesh extent (`meta+0x1C`/`+0x28`): (0.6315918, 1.141724, 0.5318604) WS
- height WS: min 0.0033785 p25 0.7643792 median 1.093769 p75 1.381704 mean 1.090869 max 12.09507
- footprint WS: min 0.00186896 median 0.6050637 mean 0.6027673 max 5.09656
- height / ws: min 0.0000176 mean 0.00380636 max 0.125344
- distinct world heights: 32,154 across 83,038 instance(s) — the world size is not constant, so the per-instance scale changes the world size
- max/min height ratio: 3580.012

Most frequent scales for this prop:

| scale | instances | height WS | footprint WS |
|---|---:|---:|---:|
| 1|1|1 | 7,042 | 1.141724 | 0.6315918 |
| 0.95|0.95|0.95 | 84 | 1.084637 | 0.6000122 |
| 0.9025|0.9025|0.9025 | 70 | 1.030406 | 0.5700116 |
| 0.8673387|0.8673387|0.8673387 | 42 | 0.9902611 | 0.547804 |
| 0.857375|0.857375|0.857375 | 40 | 0.9788852 | 0.541511 |
| 0.6288474|0.6288474|0.6288474 | 38 | 0.71797 | 0.3971749 |
| 0.8145062|0.8145062|0.8145062 | 37 | 0.929941 | 0.5144355 |
| 0.806241|0.806241|0.806241 | 34 | 0.9205045 | 0.5092152 |

World-height distribution (equal-width buckets over the measured min..max):

| height WS from | to | instances |
|---:|---:|---:|
| 0.0033785 | 2.018661 | 82,946 |
| 2.018661 | 4.033943 | 69 |
| 4.033943 | 6.049225 | 12 |
| 6.049225 | 8.064508 | 4 |
| 8.064508 | 10.07979 | 2 |
| 10.07979 | 12.09507 | 5 |

The same prop against each island frame it occurs in:

| ws | instances | mean height WS | mean height / ws |
|---:|---:|---:|---:|
| 64 | 445 | 1.206216 | 0.01884712 |
| 128 | 5,673 | 1.018328 | 0.00795569 |
| 192 | 4,620 | 1.028241 | 0.00535542 |
| 256 | 770 | 0.9791707 | 0.00382489 |
| 320 | 53,627 | 1.096754 | 0.00342736 |
| 384 | 17,288 | 1.114609 | 0.00290263 |
| 768 | 615 | 1.106336 | 0.00144054 |

### `data/graphics/props/terrain_props/vegetation/bushes/bush_jungle_01_large.prp`

- islands: 115; instances: 21,341; distinct scale values: 11,454
- mesh: `data/graphics/props/terrain_props/vegetation/bushes/rdm/bush_jungle_large_01_lod0.rdm`
- mesh extent (`meta+0x1C`/`+0x28`): (2.049316, 0.4437485, 2.393555) WS
- height WS: min 0.07665017 p25 0.3203393 median 0.429809 p75 0.5694392 mean 0.4662219 max 5.289978
- footprint WS: min 0.4134468 median 2.319522 mean 2.441834 max 28.53385
- height / ws: min 0.00026951 mean 0.00124875 max 0.02125155
- distinct world heights: 11,454 across 21,341 instance(s) — the world size is not constant, so the per-instance scale changes the world size
- max/min height ratio: 69.01456

Most frequent scales for this prop:

| scale | instances | height WS | footprint WS |
|---|---:|---:|---:|
| 1.2|1.2|1.2 | 808 | 0.5324982 | 2.872266 |
| 1|1|1 | 342 | 0.4437485 | 2.393555 |
| 0.8511176|0.8511176|0.8511176 | 55 | 0.3776821 | 2.037196 |
| 0.7567534|0.7567534|0.7567534 | 40 | 0.3358082 | 1.811331 |
| 1.39494|1.39494|1.39494 | 34 | 0.6190026 | 3.338866 |
| 0.7419657|0.7419657|0.7419657 | 31 | 0.3292462 | 1.775936 |
| 0.6064585|0.6064585|0.6064585 | 30 | 0.2691151 | 1.451592 |
| 0.7082799|0.7082799|0.7082799 | 30 | 0.3142981 | 1.695307 |

World-height distribution (equal-width buckets over the measured min..max):

| height WS from | to | instances |
|---:|---:|---:|
| 0.07665017 | 0.945538 | 20,485 |
| 0.945538 | 1.814426 | 809 |
| 1.814426 | 2.683314 | 39 |
| 2.683314 | 3.552202 | 3 |
| 3.552202 | 4.42109 | 4 |
| 4.42109 | 5.289978 | 1 |

The same prop against each island frame it occurs in:

| ws | instances | mean height WS | mean height / ws |
|---:|---:|---:|---:|
| 64 | 18 | 0.6171371 | 0.00964277 |
| 128 | 1,407 | 0.335686 | 0.00262255 |
| 192 | 1,095 | 0.3885404 | 0.00202365 |
| 256 | 448 | 0.2012198 | 0.00078601 |
| 320 | 8,800 | 0.4385888 | 0.00137059 |
| 384 | 2,932 | 0.4002128 | 0.00104222 |
| 768 | 6,641 | 0.5899141 | 0.00076812 |

### `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_17.prp`

- islands: 115; instances: 2,979; distinct scale values: 827
- mesh: `data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate17_lod0.rdm`
- mesh extent (`meta+0x1C`/`+0x28`): (8.154297, 6.297852, 4.222656) WS
- height WS: min 0.1390069 p25 2.649195 median 6.297852 p75 10.03057 mean 8.571937 max 90.40013
- footprint WS: min 0.2544717 median 8.154297 mean 10.80341 max 108.4775
- height / ws: min 0.0004344 mean 0.02887524 max 0.4182456
- distinct world heights: 784 across 2,979 instance(s) — the world size is not constant, so the per-instance scale changes the world size
- max/min height ratio: 650.3286

Most frequent scales for this prop:

| scale | instances | height WS | footprint WS |
|---|---:|---:|---:|
| 1|1|1 | 714 | 6.297852 | 8.154297 |
| 1.530323|1.90283|1 | 14 | 11.98374 | 12.47871 |
| 1.361992|1.361992|1.361992 | 12 | 8.577623 | 11.10609 |
| 1.734017|1.734017|1.734017 | 12 | 10.92058 | 14.13969 |
| 0.2555581|0.2555581|0.2555581 | 10 | 1.609467 | 2.083896 |
| 0.4499613|0.4499613|0.4499613 | 10 | 2.83379 | 3.669118 |
| 0.5585052|0.5585052|0.5585052 | 10 | 3.517383 | 4.554217 |
| 0.5683797|0.5683797|0.5683797 | 10 | 3.579571 | 4.634737 |

World-height distribution (equal-width buckets over the measured min..max):

| height WS from | to | instances |
|---:|---:|---:|
| 0.1390069 | 15.18253 | 2,514 |
| 15.18253 | 30.22605 | 359 |
| 30.22605 | 45.26957 | 77 |
| 45.26957 | 60.31309 | 12 |
| 60.31309 | 75.35661 | 13 |
| 75.35661 | 90.40013 | 4 |

The same prop against each island frame it occurs in:

| ws | instances | mean height WS | mean height / ws |
|---:|---:|---:|---:|
| 64 | 8 | 17.83012 | 0.2785956 |
| 128 | 276 | 5.945217 | 0.04644701 |
| 192 | 210 | 7.127752 | 0.03712371 |
| 256 | 354 | 4.063268 | 0.01587214 |
| 320 | 1,553 | 9.448601 | 0.02952688 |
| 384 | 366 | 7.768272 | 0.02022987 |
| 768 | 212 | 15.56693 | 0.02026944 |

### `data/graphics/props/terrain_props/rocks/rocks_jungle/rock_jungle_19.prp`

- islands: 115; instances: 1,675; distinct scale values: 473
- mesh: `data/graphics/props/terrain_props/rocks/rocks_moderate/rdm/rock_moderate19_lod0.rdm`
- mesh extent (`meta+0x1C`/`+0x28`): (3.68457, 4.882812, 2.755859) WS
- height WS: min 0.198638 p25 4.882812 median 5.022329 p75 11.72435 mean 10.21753 max 136.2272
- footprint WS: min 0.3207473 median 4.944233 mean 8.100028 max 133.033
- height / ws: min 0.00079571 mean 0.03642374 max 1.008689
- distinct world heights: 454 across 1,675 instance(s) — the world size is not constant, so the per-instance scale changes the world size
- max/min height ratio: 685.8062

Most frequent scales for this prop:

| scale | instances | height WS | footprint WS |
|---|---:|---:|---:|
| 1|1|1 | 541 | 4.882812 | 3.68457 |
| 1.339053|1.339053|1.339053 | 18 | 6.538344 | 4.933835 |
| 1.729739|1.729739|1.729739 | 14 | 8.445993 | 6.373346 |
| 1.309571|1.309571|1.309571 | 10 | 6.39439 | 4.825207 |
| 1.385259|0.8868822|1.385259 | 10 | 4.33048 | 5.104084 |
| 2.743215|2.743215|2.743215 | 10 | 13.3946 | 10.10757 |
| 1|0.7671022|1 | 8 | 3.745616 | 3.68457 |
| 2.100034|2.100034|2.100034 | 8 | 10.25407 | 7.737721 |

World-height distribution (equal-width buckets over the measured min..max):

| height WS from | to | instances |
|---:|---:|---:|
| 0.198638 | 22.87006 | 1,520 |
| 22.87006 | 45.54149 | 124 |
| 45.54149 | 68.21291 | 19 |
| 68.21291 | 90.88434 | 4 |
| 90.88434 | 113.5558 | 5 |
| 113.5558 | 136.2272 | 3 |

The same prop against each island frame it occurs in:

| ws | instances | mean height WS | mean height / ws |
|---:|---:|---:|---:|
| 64 | 12 | 27.04681 | 0.4226064 |
| 128 | 141 | 8.323888 | 0.06503037 |
| 192 | 124 | 8.750346 | 0.04557472 |
| 256 | 84 | 9.129482 | 0.03566204 |
| 320 | 974 | 9.087636 | 0.02839886 |
| 384 | 210 | 14.86587 | 0.0387132 |
| 768 | 130 | 13.77711 | 0.01793895 |

## Scale values the gamedata carries

| scale | islands carrying it |
|---|---:|
| 1|1|1 | 41 |
| 0.5|0.5|0.5 | 30 |
| 1.5|1.5|1.5 | 14 |
| 0.55|0.55|0.55 | 10 |
| 0.6877481|0.6877481|0.6877481 | 9 |
| 0.8605747|0.8605747|0.8605747 | 9 |
| 1.132037|1.132037|1.132037 | 9 |
| 0.2362948|0.2362948|0.2362948 | 7 |
| 0.3221144|0.3221144|0.3221144 | 7 |
| 0.4686342|0.4686342|0.4686342 | 7 |
| 0.480602|0.480602|0.480602 | 7 |
| 0.5203856|0.5203856|0.5203856 | 7 |
| 0.5980273|0.5980273|0.5980273 | 7 |
| 0.6210996|0.6210996|0.6210996 | 7 |
| 0.6345146|0.6345146|0.6345146 | 7 |
| 0.6354961|0.6354961|0.6354961 | 7 |
| 0.6408158|0.6408158|0.6408158 | 7 |
| 0.6610819|0.6610819|0.6610819 | 7 |
| 0.6613117|0.6613117|0.6613117 | 7 |
| 0.6699826|0.6699826|0.6699826 | 7 |
| 0.6743205|0.6743205|0.6743205 | 7 |
| 0.6865293|0.6865293|0.6865293 | 7 |
| 0.6965168|0.6965168|0.6965168 | 7 |
| 0.7|0.7|0.7 | 7 |
| 0.7001148|0.7001148|0.7001148 | 7 |

21,148 further distinct scale value(s) are not listed here; the CSV's `gamedataScaleValues` column carries the full set per island.

`placementInstances` in the CSV counts every object the island's `gamedata.data` carries; the range and
`placementNonUnit` cover only the objects that actually ship a `<Mesh><Scale>` or `<Prop><Scale>`. An
object without one uses the engine's own `Vector3.One` (`IslandGameObject.Read`, `Floats.Scale ?? 1`) and
is counted separately: 47,382 object(s) on this population.

## The hex text form and the shipped reader

626 of 45,813 scaled placement(s) ship their scale as a raw 24-hex-digit
FileDB float3 payload instead of decimal text. The XML converter writes those bytes in file
order (little-endian), so `0000803F0000803F0000803F` is `1.0 1.0 1.0`. The shipped
`IslandPlacementAssets.TryParseHexFloats` assembles each 8-digit group big-endian, so it reads
that identity payload as `2.35e-41` (printed as `0` in a `0.######` format). 0 of the
hex-form placements therefore decode differently from the bytes the game ships. The audit decodes
them little-endian for every number above; the shipped reader is unchanged.
