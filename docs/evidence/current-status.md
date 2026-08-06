# Current evidence status

## Release state

The current pair is:

```text
Forest companion=0.4.19
map manifest=0.3.21
required Modded Operations=0.3.22
required Operator Mod API=0.2.0-alpha.3
Unity authoring version=6000.3.8f1
```

The exact release artifacts are:

```text
OperatorUkrainianForest.dll
bytes=298496
sha256=85FC1478A8E04FDA37CB2CBAD08D26231F3C4ECABD6A5F19899484948A763E74
```

`OperatorUkrainianForestStandalone_v0.4.19.zip` is `654906634` bytes with
SHA-256
`818F2B8E6A3340E2428E5E85D9EB856520E748C4ED9C2B2CDA172BDC905A6508`.
`OperatorUkrainianForestComplete_v0.4.20.zip` is `655898350` bytes with
SHA-256
`B6FA4F79D1D6CFFAD6E279CAF186019B4DCBA86A043B57D15CDDE477BE1FA8A2`.

Both ZIPs passed complete 7-Zip integrity tests. Every internal checksum entry
matches its staged file. The Forest-only archive contains exactly one DLL:
`OperatorUkrainianForest.dll`. It does not contain Core, Modded Operations, a
QA driver, a log, a PDB, or a forced-scene control.

## Bundle and manifest closure

The external validator passed with zero errors. The manifest records match
the staged files:

| Package-relative file | Bytes | SHA-256 |
| --- | ---: | --- |
| `content/operator_ukrainian_forest` | `630326573` | `b58bf6c4e4bc7ddf4ad753f7496e3ca9a116c2aeb685428faeb8a83cc0c465a1` |
| `content/operator_ukrainian_forest_scene` | `17613729` | `0e67bee91488c9f66f28454d15a177d0eda2debf6a7944c625932b334f1712a8` |
| `lighting/AgX_Powerful_RGBAHalf_32.bytes` | `262144` | `71352890a0560d680be154567e5e01cbd9b41fa0eb5997029ec7cedb3a42795f` |
| `media/ukraine_forest_preview.jpg` | `6385660` | `9d18a3abfa93b8b0f17a721f20731930a618b971f0b1cbd3fb97da3305ff4255` |

The two bundles total `647940302` bytes. In the exact combined-package run,
the dependency bundle took `23.270 s`, the scene bundle took `0.807 s`, and
verified registration took `24.148 s` total. Confirm waited `22.119 s` for
the remaining selected-map work. This is expected verified content I/O.
Modded Operations prefetches only the selected map and enters the shipped
loading canvas before the additive scene can expose its portable proxy.

## Accepted world contract

First launch and native restart both produced the complete detailed forest.
The accepted world contract is:

```text
valid=True
transforms=7080
renderers=5533
activeRenderers=1931
portableOrErrorShaderRenderers=0
activeColliders=198
groundedPveMarkers=36/36
pveMarkersInsidePlayableBounds=36/36
fullCrownPlayablePines=36
invalidFullCrownPines=0
legacyBarePines=0
astarGraphs=1
pveMarkersOnGraph=36/36
```

The current graph is `66 m` by `136 m`, inset two meters from the complete
playable wall so nearest-node snapping cannot cross the wall.

The exact combined release package logged
`LoadingScreen.activeSelf=True` and `activeInHierarchy=True` before Forest
terrain/material preparation on first launch and native restart. Its captured
player frame shows the complete terrain, grass, trees, foliage, materials,
weapon, and sky. The brown-proxy presentation regression is closed for this
tested archive.

## Navigation and native bot movement

The companion creates or reuses one map-scoped `AstarPath`. It requires one
enabled, co-located `Pathfinding.RVO.RVOSimulator`, matching vanilla
`level16` and its `Astar Navmesh` GameObject.

The shipped `BOT V2` root owns `BrainAI` and `NetworkIdentity`. The moving
`SK_Insurgent_P8` child owns `AgentController` and enabled `FollowerEntity`.
Runtime movement is measured through `brain.agent.position`; the network-root
transform is not a valid movement metric.

## Forest-only PVE profile and foliage sight

Manifest `0.3.21` declares `dense-forest-balanced-v1` only for the PVE
operation:

```text
detection=45 m
FOV=90 degrees
maximum effective range=-1 (preserve native prefab)
wander=38 m
communications=true
counter suppression=false
population=10..15
```

The companion activates exactly 183 authored inactive `AI Collider` children
on layer 18 `AI_VisionBlock`: 79 direct and 104 perimeter barberry instances.
The other 91 bushes are Junipers. Their native prefab has no blocker child, so
the companion creates no synthetic blocker. All sight colliders remain
triggers and do not become movement or bullet walls.

The Forest `0.4.17` and Modded Operations `0.3.20` movement baseline completed
a first launch and shipped same-process restart. Both 120-second windows
passed the runtime verifier:

| Run | Native bots | Native delay | Moved at least 1 m | Moved at least 5 m toward insertion | Mean displacement | Maximum displacement | Vegetation evidence |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| First launch | 12 | `6.99..40.58 s` | 12 | 4 | `14.70 m` | `40.16 m` | present |
| Native restart | 10 | `9.04..42.12 s` | 9 | 4 | `23.73 m` | `46.87 m` | present |

The exact-package two-run log has SHA-256
`DD8F2B6DB569F12ADB14358C764ECDAFB0E8E07709D2CB2C81E6CF968B05713B`.
The smoke trace has SHA-256
`B33D745321F4A11F8272AEEA162531683D39185BF0574129B7524AA6452214E`.
The first-launch player-camera capture has SHA-256
`6823B4933ACA51BBB4C319D77EFDC8ACD4BDC910F5A3BF092A51993DF955692B`.
The restart capture has SHA-256
`D2CEAF125C2105D52F191FB596AEA78955618CAF1C47259FA1A6DDA82C7F1C9E`.

## Other accepted results

The pinned local build accepts:

- one physical Cerberus Confirm on first and repeat launch;
- above-terrain player spawn with camera, body, weapon, movement, and input;
- PVE population inside the 10-through-15 range and inside playable walls;
- all PVE markers grounded and on graph;
- family-aware one-sixth tree grounding with accepted oak contact;
- non-white, non-glossy pine bark and branches;
- green alpha-cutout pine needles;
- 30,000-lux PVP Woods Warehouse day lighting without the rejected sun wash;
- 02:00 four-tube white phosphor with terrain visible outside ECOTI;
- unload and Lone Wolf re-entry without an armory hallway hold;
- alive same-process restart without the `MAP LOADED !BUG!` loop; and
- KIA restart through the shipped Mission Failed UI, with one owned player and
  14 of 14 AI grounded within `0.03 m` of Terrain.
- one locked extraction marker at the northern insertion root
  `(0.000,0.112,7.000)`;
- native all-enemies-dead extraction unlock;
- exact current-build ATAK exfil-marker activation;
- physical 15-second extraction and the shipped Mission Successful After
  Action Report; and
- direct player acceptance of the insertion-area extraction placement.

## Rejected historical results

Forest `0.4.11` and `0.4.12` did not recover the required raw pine material
state. Forest `0.4.13` assigned the wrong opaque pine shader. Forest `0.4.14`
fixed the white surface but retained glossy values and the over-bright PVP-map
day donor. These versions are archived evidence, not current instructions.

## Open acceptance gates

- Host and remote-client PVP team-side, freeze, death, respawn, score, round,
  restart, and return lifecycle.
