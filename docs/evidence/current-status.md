# Current evidence status

## Active source/build checkpoint

Forest companion `0.4.23` requires Modded Operations `0.3.33` and bundled
Operator Mod API `0.2.0-alpha.7`. Exact framework generations bypass the
companion's legacy player/raid/PVE ownership path; the companion validates
only Forest world/render/collision/navigation/marker state and publishes
readiness. The framework alone owns peer agreement, game mode, owner-local
player placement, the private 10..60 modded-PVE selector, native AI population,
completion, Restart, and teardown. Tier 1, vanilla operations/ranges, and PVP
remain untouched.

Frozen source-build companion identities:

```text
OperatorUkrainianForest.dll               330752  26C2F8E68036D5FBB3446B5B370DEA8744FB11A18466B7B47D288BBA8F9B413C
OperatorUkrainianForest.MelonLoader.dll   331264  8AE6BCD8D2E9359D1C628B01589F54C93C9A05E49063847F2F6A04DB06ECC559
```

The focused readiness suite passes `8/8`, the repository audit passes, and
both loader builds complete with zero warnings and errors. This is
`PROVEN-STATIC`. Separate real host/remote PVE evidence must still prove the
selected count, owner-local grounding, identical authoritative AI population
and movement, reciprocal combat, extraction, Restart, and teardown. The
historical accepted runtime evidence below must not be relabeled for these
bytes or for separate-PC online acceptance.

## Accepted release baseline

The current pair is:

```text
Forest companion=0.4.19
map manifest=0.3.21
required Modded Operations=0.3.30
required Operator Mod API=0.2.0-alpha.3
Unity authoring version=6000.3.8f1
```

The current rebuilt package contains this 60-enemy selectable contract:

```text
ordinary enemy candidates=240
authored X/Z extent=-31.164..31.149 / 81.044..115.670
authored minimum planar separation=2.485 m
briefing/package range=10..60
package cap=60
required post-A* minimum planar separation=2.000 m
```

The companion exact-scene gate expects all 240 ordinary markers plus four
separate HVT markers. It fails closed on duplicate ordinary names or planar
positions and repeats the 2 m spacing check after A* snapping. The accepted
release identities and 10-through-15 evidence below predate this source
candidate. They must not be relabeled as proof for the current DLLs or online
multiplayer.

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
| `content/operator_ukrainian_forest` | `631340591` | `64de83050b9239043fc2c230ba832474fbaa33b5d991855616ae777814ad63a0` |
| `content/operator_ukrainian_forest_scene` | `17633893` | `04dc5ac36ef3f0b1d1f1588050102201d1bc6736595e7ac684b45a07070a6f98` |
| `lighting/AgX_Powerful_RGBAHalf_32.bytes` | `262144` | `71352890a0560d680be154567e5e01cbd9b41fa0eb5997029ec7cedb3a42795f` |
| `media/ukraine_forest_preview.jpg` | `6385660` | `9d18a3abfa93b8b0f17a721f20731930a618b971f0b1cbd3fb97da3305ff4255` |

The two current bundles total `648974484` bytes. Load time depends on storage,
CPU, and cold-versus-warm cache state; the bundle identities above, not an old
single-machine timing, define this checkpoint.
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

- Unity rebuild and exact new dependency/scene bundle byte and SHA-256 capture.
- Exact-100 live A* acceptance with 100 grounded ordinary enemies, no silent
  truncation, acceptable frame time and memory, completion/extraction, native
  restart retention, and clean teardown.
- Host and remote-client PVP team-side, freeze, death, respawn, score, round,
  restart, and return lifecycle.
