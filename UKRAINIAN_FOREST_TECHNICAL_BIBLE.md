# Ukrainian Forest technical BIBLE

## 1. Scope

This document is the technical authority for the public source in this
repository. It records how the map package, Unity bundles, companion, and
Modded Operations framework work as one system.

Use these path tokens:

| Token | Meaning |
| --- | --- |
| `<REPOSITORY_ROOT>` | This repository. |
| `<OPERATOR_INSTALL>` | Directory that contains `OPERATOR.exe`. |
| `<UNITY_PROJECT>` | Local Unity `6000.3.8f1` authoring project. |
| `<AUTHORIZED_GAME_DATA>` | Authorized local extraction or source input. |
| `<PACKAGE_ROOT>` | Built `community.ukrainian-forest` package root. |

Do not put a private user name or drive path in a reusable document.

## 2. Ownership

Modded Operations owns Cerberus UI, verified bundle lifetime, exact scene
load, native-compatible player flow, PVE/PVP owners, restart, and teardown.
The Forest package owns data. The Forest companion owns only exact Forest
world reconstruction and validation.

The companion attribute is:

```csharp
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency("operator.modded-operations")]
```

`PluginGuid` is `operator.ukrainianforest`. `PluginName` is
`Operator Ukrainian Forest`. `PluginVersion` is `0.4.23`.

The companion activates only for scene
`Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity` and marker
`MAP_ID_community.ukrainian-forest.ukrainian-forest`.

## 3. Artifact identities

The private release package uses these exact names:

| Artifact | Purpose |
| --- | --- |
| `operator_ukrainian_forest` | 631,340,591-byte dependency bundle used by package `0.3.25`. |
| `operator_ukrainian_forest_scene` | 17,633,893-byte streamed scene bundle. |
| `ukraine_forest_preview.jpg` | Cerberus preparation and infiltration image. |
| `AgX_Powerful_RGBAHalf_32.bytes` | External 32x32x32 RGBAHalf LUT. |

The accepted dependency SHA-256 is
`64de83050b9239043fc2c230ba832474fbaa33b5d991855616ae777814ad63a0`.
The accepted scene SHA-256 is
`04dc5ac36ef3f0b1d1f1588050102201d1bc6736595e7ac684b45a07070a6f98`.

These hashes identify a private test artifact. They do not authorize its
public redistribution.

## 4. Unity authoring inputs

The root prefab is
`Assets/Maps/UkrainianForest/UkrainianForestMap.prefab`. The streamed scene is
`Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity`.

The builder is
[`BuildHillyUkrainianForestBundle.cs`](source/runtime_bundle_project/Assets/Editor/BuildHillyUkrainianForestBundle.cs).
The principal build command is the Unity menu item
`Operator Ukrainian Forest/Build Current Manual Layout`.

The builder creates two explicit `AssetBundleBuild` records. The dependency
record contains the root prefab, every collected native texture, three raw
pine material records, the PVP-map LUT, and the day-lighting payload. The
scene record contains only the standalone scene.

```csharp
new AssetBundleBuild {
    assetBundleName = "operator_ukrainian_forest",
    assetNames = assetNames.ToArray()
},
new AssetBundleBuild {
    assetBundleName = "operator_ukrainian_forest_scene",
    assetNames = new[] {
        "Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity"
    }
}
```

Build with `BuildAssetBundleOptions.StrictMode` and
`BuildTarget.StandaloneWindows64`.

## 5. Terrain

The playable wall is 70 m by 140 m. The native TerrainData visual apron is
94 m by 168 m. The terrain origin is `(-47,-2,-36)`. The vertical range is
32 m.

Unity can keep a TerrainData container path but omit the required native
payload from an external bundle. The builder therefore writes lossless
portable payloads:

- `UkrainianForest_ExpandedHeight_RG16.png`, 1025 by 1025, big-endian RG16;
- `UkrainianForest_ExpandedSurfaceWeights_RGB.png`, 1024 by 1024, RGB8.

The Forest companion method `RebuildAndBindRuntimeTerrain` loads both payloads,
creates a fresh `TerrainData`, calls `SetHeights(0,0,heights)`, calls
`SetAlphamaps(0,0,alphamaps)`, creates the three `TerrainLayer` objects, and
assigns the same data instance to `Terrain.terrainData` and
`TerrainCollider.terrainData`. The framework waits for the published world
contract before player handoff. Never bind different TerrainData instances to
rendering and collision.

The three runtime layers use these exact inputs:

| Layer | Diffuse | Normal | Mask | Tile X/Z | Normal scale |
| --- | --- | --- | --- | --- | --- |
| Grass | `Floor_Grass_BaseColor` | `Floor_Grass_Normal` | `GrassGreen_qheqG2_MaskMap` | `4.88/5.78` | `0.82` |
| Dirt | `Dirt_0` | `Floor_Grass_Normal` | `Aset_rock_granite_M_rgAsy_MaskMap` | `5.95/4.74` | `0.58` |
| Rock | `Floor_Rock_Gray_BaseColor` | `Floor_Rock_Gray_Normal` | `Aset_rock_granite_M_rgAsy_MaskMap` | `4.25/5.21` | `0.86` |

All three have metallic `0` and smoothness `0`. The inactive mesh fallback is
not the normal render path.

## 6. Foliage and tree placement

The playable direct set contains 96 complete LOD0 trees: 36 pines and 60
oaks. The accepted families are:

- `Pine_var10_LOD0.prefab`;
- `Pine_var11_LOD0.prefab`;
- `Oak_White_Desktop_Forest.prefab`;
- `Oak_White_Desktop_Field_4.prefab`;
- `Oak_White_Desktop_Field_5.prefab`.

The player-camera-rejected `pine_004` family is excluded. The map also uses
118 direct bushes, 3,600 complete native `Grass 3` clumps in 72 spatial
batches, 20 small rocks, 14 complete LOD0 boulders, three native sandbag
walls, 180 perimeter trees, and 156 perimeter bushes.

Every tree has one child named
`NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH`. Narrow pines use one sixth of the full
rendered LOD0 trunk span at the center surface sample. Broad oaks use the
oriented main-stem reference, add 0.25 m embed, and find the lowest terrain
contact across a 0.60 m through 2.00 m bounded lower-root footprint. The datum
stores that contact X/Z. The runtime samples terrain at the datum position,
not at the tree center. This rule prevents a cross-slope lift on repeat bind.

The authoring validator requires at least 75 percent of the complete rendered
tree above the sampled surface. The correction limit is 12 m. The user
accepted this family-aware grounding in a normal player camera on 2026-08-04.

## 7. Pine material transport and vanilla equivalence

An isolated authoring project cannot write a first-party shared-asset shader
pointer into a custom AssetBundle as if it were part of OPERATOR's own
`sharedassets21.assets`. The portable bundle therefore contains proxy
materials, the complete three-submesh pine meshes, the nine texture inputs,
and exact raw YAML records as `TextAsset` objects:

```text
assets/operatornativeassets/ukrainianpinecandidate/source/pine_needle.raw.yaml
assets/operatornativeassets/ukrainianpinecandidate/source/pine_bark.raw.yaml
assets/operatornativeassets/ukrainianpinecandidate/source/trunk_pine_var4.raw.yaml
```

The live material names are `Pine_Needle`, `pine_bark`, and
`Trunk_pine_var4`. The companion creates a fresh material with the resident
OPERATOR shader. It then copies portable textures and applies the audited
per-family material state.

`Pine_Needle` uses `Pine_leaves_4K`, `Pine_Leaves_normal`, and
`Pine_Leaves_Mask`. It uses alpha cutoff `0.6`. The importer must set
`mipMapsPreserveCoverage=true`, `alphaTestReferenceValue=0.6`, trilinear
filtering, and anisotropic level 16.

The current-build vanilla renderer order is fixed:

| Submesh | Material path ID | Material | External shader path ID | Compiled shader |
| ---: | ---: | --- | ---: | --- |
| `0` | `11` | `Pine_Needle` | `242` | `Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff` |
| `1` | `7` | `pine_bark` | `237` | `Shader Graphs/SeedMesh_Tree_Bark` |
| `2` | `14` | `Trunk_pine_var4` | `237` | `Shader Graphs/SeedMesh_Tree_Bark` |

The material and prefab records are in
`<OPERATOR_INSTALL>/OPERATOR_Data/sharedassets21.assets`. The compiled shader
records are in
`<OPERATOR_INSTALL>/OPERATOR_Data/globalgamemanagers.assets`. These path IDs
are evidence for the pinned build only. Re-audit after a game update.

Both bark raw records set `_Covering_sm=0`, `_T_Snow_sm=0`, and
`_Covering_Height_Intensity=0`. They remain exact forensic evidence. They are
not a substitute for resolving the resident compiled shader.

Live `0.4.11` global bundle enumeration returned no raw assets. Live `0.4.12`
framework API calls also returned no raw assets and the fallback rendered all
branches white. Both methods are rejected for this pine path.

Forest `0.4.13` used `Shader Graphs/BotD_Graph_Lit` for both opaque slots. The
live log proved that shader selection, and the player camera showed white
trunks and branches. Direct vanilla inspection proved the method was wrong.

Forest `0.4.15` uses this exact selection code:

```csharp
if (name.Equals("pine_bark", StringComparison.OrdinalIgnoreCase) ||
    name.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase))
{
    return Shader.Find(NativeSeedMeshTreeBarkShaderName) ??
           Shader.Find(NativeOpaqueShaderName);
}
```

`SeedMesh_Tree_Bark` exposes `_MainTex`, `Normal_vegetation`, and
`mask_vegetation`. The companion copies the proxy normal and mask into those
exact destinations:

```csharp
CopyMaterialTexture(source, destination,
    "_NormalMap", "_NormalMap", "_BumpMap", "Normal_vegetation");
CopyMaterialTexture(source, destination,
    "_MaskMap", "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
```

It enables `_ASSET_TYPE_COMMON`, `_COVERING_POSITION_OBJECT_UV0`, and
`_UV_SET_UV0`. It disables `_NORMALMAPSPACE_TANGENT_SPACE` for this shader.
It restores the vanilla colours, render queues, sidedness, and SSR keyword
delta for `pine_bark` and `Trunk_pine_var4`.

The shader property table at `globalgamemanagers.assets` path ID `237` does
not declare `_Smoothness`, `_SmoothnessRemapMin`, or `_SmoothnessRemapMax`.
Those generic writes cannot control this graph. The active material controls
are:

| Property | Meaning | `pine_bark` | `Trunk_pine_var4` |
| --- | --- | ---: | ---: |
| `Vector1_DDCDCAD2` | Smoothness Remap | `1` | `0` |
| `Vector1_16F2F1E4` | AO Intensity | `0.186` | `0` |
| `Vector1_813F3AD6` | Thickness | `-1` | `0` |
| `_Wetness_sm` | Wetness | `0` | `0` |
| `_Vertex_AO_sm` | Vertex AO | `0` | `0` |
| `_cutoff` | Cutoff | `0.25` | `0.25` |

The runtime applies these names and values after it selects the resident
shader and binds `_MainTex`, `Normal_vegetation`, and `mask_vegetation`. This
order fixed the textured-but-glossy `0.4.14` result without inventing a matte
override that differs from vanilla.

The framework owns and unloads the 630 MB bundle. The companion does not call
`LoadFromFile` for a second copy. It does not use global loaded-bundle
enumeration as an ownership contract.

## 8. Spawn and gameplay contract

The current source candidate contains 289 mission markers:

- 20 team markers, 10 per side;
- 24 FFA markers;
- 240 ordinary PVE enemy candidates;
- four PVE HVT markers;
- one inactive `PVE_ExfilZone_00` transform with a trigger BoxCollider.

Team 1 and the PVE player side are north, at `z <= 15`. Team 2 and the PVE
enemy side are south, at `z >= 80`. All PVE enemy and HVT markers are inside
the 70 m by 140 m bullet-blocking wall with at least 2 m boundary clearance.
Ordinary enemy candidates use a deterministic jittered 20-by-12 field and
have a measured authored minimum planar separation of `2.485 m`. Runtime
readiness fails closed on duplicate ordinary names or positions and requires
at least `2.0 m` again after live A* snapping. HVT markers remain separate
from ordinary selectable capacity.

The companion creates `MOD_UkrainianForest_RuntimeNavigation`, a 66 by 136
grid with 1 m nodes and center `(0,-2,48)`. It snaps every PVE marker to a
valid node. A marker outside the playable volume moves under an
`INVALID_OUTSIDE_PLAYABLE_` quarantine name and cannot enter the spawn list.

The graph host also has one enabled `Pathfinding.RVO.RVOSimulator`. This
matches vanilla `level16`, where `AstarPath` and `RVOSimulator` are co-located
on `Astar Navmesh`. The shipped `BOT V2` keeps `BrainAI` on its stationary
network root and keeps `AgentController` plus enabled `FollowerEntity` on the
moving `SK_Insurgent_P8` child. Runtime movement evidence reads
`brain.agent.position`, not `brain.transform.position`.

The manifest declares 10 through 100 PVE enemies. The host chooses an integer
with the briefing slider, and Modded Operations carries that exact confirmed
value into the shipped `RaidManager.ServerSpawnAI(false)` path. It must reject
rather than truncate a request that exceeds the live valid ordinary-marker
count.

Package `0.3.25` uses schema version 2 and declares one PVE-only profile:

```text
id=dense-forest-balanced-v1
detectionRangeMeters=45
fieldOfViewDegrees=90
maximumEffectiveRangeMeters=-1
wanderDistanceMeters=38
useComms=true
counterSuppression=false
```

The current pre-A* solo player-to-enemy gap is 69.08 m minimum and 88.30 m
median. `BrainAI.Wander` preserves
its prefab-owned `WanderTimer * Patience` delay and chooses around the bot's
current position. Repeated native decisions can move contacts into the
central forest without an immediate mission-start rush.

Modded Operations records the delay product on the actual live bots after
`RaidManager.ServerSpawnAI(false)`. It then records read-only
snapshots at 0, 10, 30, 60, 90, and 120 seconds. The report includes movement
from the captured bot spawn, movement toward the captured player insertion,
`CurrentSeenTarget`, `CurrentState`, and one bot-eye-to-player linecast with
the live `EyesAI.DetectionLayerMask`. A layer-18 first hit is foliage geometry
evidence. It is not sufficient acquisition evidence without the native target
field and the physical camera test.

The companion also activates the inactive trigger `CapsuleCollider` child
named `AI Collider` on the installed `AI_VisionBlock` layer for 79 direct
barberry objects and 104 perimeter barberry objects. It requires all 183
before the Forest scene can publish its applied state. The scene contains 118
direct and 156 perimeter bush objects because their deterministic cycle is
Barberry 2, Barberry 3, then Juniper. The 39 direct plus 52 perimeter
Junipers, 91 total, do not ship an `AI Collider` child. The companion does not
create one. These triggers block
the shipped `EyesAI` linecast. They do not become movement walls, and the
current bullet mask excludes this layer. Read
[Forest PVE AI geometry, sight, and search profile](docs/gameplay/forest-pve-ai-geometry-and-sight.md)
for exact distances, code, native RVAs, offsets, and acceptance steps.

### PVE completion and northern extraction

The extraction root is `(0.000,0.112,7.000)`. It uses
`HeightAtExterior(0,7)+0.03` so its Y value matches the reconstructed
TerrainData and TerrainCollider. The exact current-build `level16` trigger is:

```text
center=(1.3259258,2.066852,1.6703243)
size=(25.236944,7.376298,15.531027)
horizontal x bounds=-11.2925462..13.9443978
horizontal z bounds=0.9048108..16.4358378
```

This trigger covers the Team 1 primary insertion group at `z=7` and backup
group at `z=12`. It is locked while the native AI population is nonzero.
After all enemies die, the player returns to this same northern area and uses
the shipped 15-second extraction timer.

Modded Operations `0.3.33` creates the one shipped `RaidManager` and
`ExfilZone`. It also reconstructs the exact current-build ATAK exfil marker
from resident installed resources. The Forest map owns only the marker
transform and BoxCollider. Read
[PVE completion, exfil, and ATAK](docs/gameplay/pve-completion-exfil-and-atak.md)
for the code, bundle record, runtime state sequence, ATAK resource identities,
and tests.

## 9. Lighting

The day and night branches use separate vanilla evidence. Do not combine their
values.

The map manifest selects `native-outdoor-v1`. Modded Operations `0.3.33` owns
the process-global sun, HDRP Volume, tonemapping, and NVG transaction for this
profile. Forest `0.4.23` owns scene reconstruction and the verified LUT file;
it does not add a second global Volume. This exact division of responsibility
prevents map-local and framework-local render state from racing during first
launch, repeat launch, or teardown.

The 11:00 donor is the closest installed wooded map,
`OPERATOR_Data/level11`, scene `PVP Woods Warehouse`. Its `Nice Sun` GameObject
path ID is `5150`; its Transform path ID is `14228`; its Light path ID is
`41512`. The exact day values are:

| Control | Value |
| --- | ---: |
| Rotation quaternion | `(0.115319036,0.019461127,0.118037127,0.986098409)` |
| HDRP unit | `Lux` |
| Intensity | `30000` |
| Colour temperature | `5500 K` |
| Bounce intensity | `5` |
| Approximate source elevation | `12.88 degrees` |

The active day post controls come from
`sharedassets11.assets`, `Global Volume Profile 1`, path ID `198`:

| Component | Path ID | Active overrides applied by Modded Operations `0.3.33` |
| --- | ---: | --- |
| `Exposure` | `190` | Automatic Histogram; Center Weighted; fixed `10`; compensation `0`; limits `8.5..11`; adaptation `0.5/0.5`. |
| `Bloom` | `196` | quality `3`; threshold `0.9`; intensity `0.03`; scatter `0.893`; anamorphic `false`. |
| `ScreenSpaceLensFlare` | `186` | intensity `0.5`; streak intensity `1.55`; length `0.022`; orientation `0`; chromatic aberration `0.6`. |
| `Tonemapping` | `191` | External; full ACES `false`; `AgX - Powerful` LUT. |
| `ColorAdjustments` | `187` | post exposure `-0.3`; contrast `30`; hue `0`; saturation `-15`. |
| `WhiteBalance` | `197` | temperature `-3.6`; tint `-8.6`. |
| `LiftGammaGain` | `192` | lift W `0.00827304`; gamma W `-0.09100296`; gain W `0.09100296`. |
| `HDShadowSettings` | `202` | maximum distance `125`. |

The rejected framework day transplant paired with Forest `0.4.14` used
`level6/PVP map`: 52,241.375 lux,
bloom `0.359`, and screen-space lens flare `1`. The player saw a blinding sun
and amplified bark highlights. Modded Operations now preserves the target scene's
one native `Nice Sun` component chain but applies only the audited woods donor
values. It does not add a second day light.

The 02:00 path keeps the separately audited PVP-map moon and ambient
directional-light values. Modded Operations calls
`GameManager.instance.SetNVGColor(0)`, which selects white phosphor in the
pinned build. The 2026-08-04 repeat run accepted four-tube white phosphor,
world visibility outside the brighter ECOTI circle, `nightAmbient=True`, and
`whitePhosphor=True`.

The package ships the exact `AgX - Powerful` 32-cube RGBAHalf LUT. Its byte
count is 262,144. The package manifest verifies it before use.

## 10. Doors

Ukrainian Forest does not reconstruct a normal door at runtime. An OPERATOR
door is an authored complete prefab graph. The repository includes
[`ValidateDoorV2Prefab.cs`](source/runtime_bundle_project/Assets/Editor/ValidateDoorV2Prefab.cs)
for an authorized `_DoorV2_BASE.prefab` input. The source developer prefab is
not included.

The official source GUID is `803422c907641034e99a99778ef7d30b`. Its root is
`_DoorV2_BASE` with tag `Door`. It contains `DoorV2`, two `DoorHandleV2`, one
`DoorHitBox`, three `ShootableDoorPart`, `MilkRigidbodySync`, base
`MilkTransformSync`, `NetworkIdentity`, two `NodeLink2`, `NavmeshCut`, and
interaction objects. Preserve the complete graph as scene/prefab content.

## 11. Build and validation

Run these Unity menu commands in order when their input changes:

1. `Import Targeted Native Pine LOD0 Assets`.
2. `Validate Targeted Native Pine LOD0 Assets`.
3. `Build Current Manual Layout`.
4. `Verify Built Bundle Terrain Contract`.
5. `Verify Built Standalone Scene Contract`.
6. `Capture One Sixth Tree Grounding QA` after a grounding change.

Then run:

```powershell
python .\tools\validate_ukrainian_forest_bundle.py --output '<REPORT>.json'
```

Require `pass=true` and `errors=[]`. The static result is not player-camera
proof.

## 12. Release acceptance

Test first launch and repeat launch at `1100` and `0200`. Test PVE reciprocal
bullet damage, PVP host/client team sides, armory return, KIA restart, all pine
materials, all tree contacts, and archive-to-installed hashes. Do not use the
word `SUPPORTED` for a row that lacks physical live evidence.

## 13. Exact dependency-bundle closure

The emitted dependency bundle must contain these map-defining addresses:

| Address | Type and use |
| --- | --- |
| `assets/maps/ukrainianforest/ukrainianforestmap.prefab` | Root visual/gameplay prefab. |
| `assets/maps/ukrainianforest/terrain/runtimepayload/ukrainianforest_expandedheight_rg16.png` | Readable 1025 by 1025 lossless height payload. |
| `assets/maps/ukrainianforest/terrain/runtimepayload/ukrainianforest_expandedsurfaceweights_rgb.png` | Readable 1024 by 1024 three-layer weights. |
| `assets/maps/ukrainianforest/lighting/ukrainianforest_day.json` | Schema `2`; audited PVP Woods Warehouse daylight values. |
| `assets/operatornativeassets/texture3d/pvpmap_agx_powerful_lut.asset` | In-bundle PVP-map LUT form. |
| `assets/operatornativeassets/ukrainianpinecandidate/source/pine_needle.raw.yaml` | Needle forensic material record. |
| `assets/operatornativeassets/ukrainianpinecandidate/source/pine_bark.raw.yaml` | Bark forensic material record. |
| `assets/operatornativeassets/ukrainianpinecandidate/source/trunk_pine_var4.raw.yaml` | Main-trunk forensic material record. |

The bundle validator also requires the exact complete pine meshes:

| Mesh | Vertices | Indices | Submeshes | Minimum complete height |
| --- | ---: | ---: | ---: | ---: |
| `Pine_var10_LOD0` | `22,963` | `101,838` | `3` | `16.8 m` |
| `Pine_var11_LOD0` | `23,151` | `104,028` | `3` | `14.2 m` |

The complete scene/prefab validation expects 44 authored prefab metadata
markers and 244 standalone-scene PVE marker records. It rejects any renderer
with a null material, any playable tree outside the audited complete LOD0
family set, any legacy bare-pine family, and any dependency texture without
the required mip chain.

The Python validator is
[`validate_ukrainian_forest_bundle.py`](tools/validate_ukrainian_forest_bundle.py).
Its public repository root is derived from `__file__`; it must not contain an
author workstation path.

## 14. Exact runtime order

The active standalone generation follows this ownership order:

```text
Modded Operations verifies package file closure
-> loads operator_ukrainian_forest
-> loads operator_ukrainian_forest_scene
-> streams Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity
-> Modded Operations validates the exact scene and marker contract
-> Modded Operations calls shipped GameManagerNetwork.ShowLoadingScreen
-> Forest observes the exact scene path, MAP_ID marker, and authored world root
-> Forest activates exactly 183 authored AI_VisionBlock bush triggers
-> Forest repairs portable materials and selects highest playable LOD
-> Modded Operations TryPrepareRuntimeTerrain decodes the manifest payloads
-> Modded Operations binds one TerrainData to Terrain and TerrainCollider
-> Modded Operations ValidateWalkableGroundContract checks player markers
-> Modded Operations registers current-scene player markers and mode owner
-> Forest observes the shared final TerrainData
-> AlignStandaloneAuthoredTreesToTerrain
-> RepairNativeTerrainMaterials
-> EnsureStandaloneNavigationGraph
-> LogStandaloneWorldContract writes the exact Forest diagnostic
-> shipped player flow runs after the framework readiness barrier
-> shipped PVE or PVP actor flow runs after all players load
```

The supported native show method is at RVA `0x00916210`. It activates the
shipped loading canvas before terrain/material preparation closes the
additive-scene one-frame gap. The native hide method is at RVA `0x0090E950`
and remains owned by persistent `GameManagerNetwork`. Diagnose the canvas with
`LoadingScreen.activeSelf` and `activeInHierarchy`; the property named
`LoadingScreenVisible` returns `_hideLoadingScreenSoon` on this build.

`LogStandaloneWorldContract` is an exact diagnostic. It is not the generic
framework readiness owner. The framework fails closed on terrain, collision,
marker, and mode creation. PVE actor creation also waits for the native
all-players-loaded barrier and a bounded post-ready delay. A release must
still reject any run where the Forest diagnostic reports `valid=False`.

## 15. Exact PVE and PVP data

The scene declares:

| Marker family | Count | Owner |
| --- | ---: | --- |
| PVP Team 1 | `10` | North side, one-based team ID `1`. |
| PVP Team 2 | `10` | South side, one-based team ID `2`. |
| FFA | `24` | Native FFA-compatible positions. |
| PVE enemy | `240` | South/interior ordinary enemy candidates. |
| PVE HVT | `4` | HVT candidates. |
| PVE extraction | `1` | Northern Team 1/PVE insertion area. |

PVE uses the north player side. The package declares `minEnemies=10` and
`maxEnemies=60`. The briefing slider selects one inclusive integer count;
the absolute framework/schema cap is also 100. Modded
Operations filters `GameManager.AllAITypes` to prefabs with `BrainAI`,
`NetworkIdentity`, `WeaponsAI.SpawnWeapon=true`, and a non-empty weapon list.
It passes these prefabs and the valid scene markers to a scene-owned
`RaidManager`, then calls `RaidManager.ServerSpawnAI(false)`.

Before that call, Modded Operations writes the selected schema-v2 profile to
every `BotSpawnDetails`. Current native `ApplyBotSpawnSettings` transfers
detection range, FOV, maximum effective range when not `-1`, communication,
counter-suppression, and wander distance when not `-1`. It does not consume
marker `DetectionTimeMultiplier` or `HearingRange` in the pinned build.

This shipped path is required because it calls owner-aware Mirror spawn before
it applies `BotSpawnDetails`. The rejected manual path could create bots whose
grenade damage worked while their firearm lifecycle did not.

PVP uses `StandalonePvpGameMode : PvpGameode`. The framework supplies separate
Team 1 and Team 2 arrays, round time `120`, maximum rounds `13`, rounds to win
`7`, and every native presentation/audio field that shipped round methods
read. Acceptance requires a host and a remote client. A host-only test cannot
prove prefab registration, opposing spawn sides, death, respawn, or score
replication.

## 16. Tree-grounding implementation

The authoring builder does not place all trees at one world Y. It creates the
complete placement batch, calculates the final X/Z position, samples the
terrain for that tree, and creates a renderer-free child named
`NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH`.

For pines, the reference span comes from the combined bark/trunk LOD0
submeshes. For broad oaks, it comes from the shipped oriented main-stem capsule
and a bounded downhill root-footprint sample. The accepted burial rule is one
sixth of that family-specific main-trunk reference. At runtime:

```csharp
var groundY = terrain.transform.position.y +
    terrain.SampleHeight(trunkGroundDatum.position);
var correction = groundY - trunkGroundDatum.position.y;
treeRoot.position += Vector3.up * correction;
```

The code also rejects a correction over `12 m` and protects a minimum
whole-renderer above-ground fraction of `0.75`. Visual QA must use a normal GPU
render and player/downhill viewpoints. A mathematical sample alone cannot
accept root contact on a cross-slope.

## 17. DoorV2 prefab evidence

The authorized developer `_DoorV2_BASE.prefab` and `.meta` establish that the
door is part of authored prefab content. Its source GUID is
`803422c907641034e99a99778ef7d30b`. Preserve that GUID only when the referenced
project assets and scripts are present and the import remains valid.

The developer audit identifies serialized fields that can be null or unused
without proving the prefab is broken:

- `DoorModelParent`, `DoorMask`, `navCutOpenSize`, and `navCutCloseSize` are
  read only by commented-out `DoorV2` blocks;
- `RivalDoorHandle` and `allowedDistanceToPlayerDamper` have no current reads;
- `GrabbedHandle` and `raycastTransform` are write-only in the audited code;
- `LatchCollider`, `HingeTopCollider`, and `HingeBottomCollider` are consumed
  by `SlapChargeExplosive`, not by `DoorV2` itself.

Do not fill a null field only because the Inspector shows null. First find an
active reader in the exact installed build. Preserve live fields such as
`NavMeshCut`, `canBlowup`, the dead-door block consumed by `DoorHandleV2`,
`DoorHitBox`, `ShootableDoorPart`, `MilkRigidbodySync`, base
`MilkTransformSync`, `NetworkIdentity`, `NodeLink2`, and interaction objects.

Run
[`ValidateDoorV2Prefab.cs`](source/runtime_bundle_project/Assets/Editor/ValidateDoorV2Prefab.cs)
on the imported authorized prefab. Treat a complete valid prefab as scene
content. Do not write a map-start script that spawns door pieces to compensate
for an incomplete authoring graph.

## 18. Nexus and GitHub release closure

The Forest-only Nexus archive extracts into `<OPERATOR_INSTALL>` and contains
exactly one DLL, its map companion, outside the data-only package root. The
complete convenience archive also contains Operator Mod API Core and OPERATOR:
Modded Operations.

For release `0.4.19`:

- companion source version: `0.4.19`;
- map manifest version: `0.3.21`;
- required Modded Operations version: `0.3.30`;
- required Operator Mod API version: `0.2.0-alpha.3`;
- dependency bundle SHA-256:
  `64de83050b9239043fc2c230ba832474fbaa33b5d991855616ae777814ad63a0`;
- scene bundle SHA-256:
  `04dc5ac36ef3f0b1d1f1588050102201d1bc6736595e7ac684b45a07070a6f98`;
- companion DLL: `298,496` bytes; SHA-256
  `85FC1478A8E04FDA37CB2CBAD08D26231F3C4ECABD6A5F19899484948A763E74`;
- Modded Operations DLL: `173,568` bytes; SHA-256
  `0B8BE9B55C36AFCA81BAB677C5D0720D89A3E2B0E5F25A60BD2FF81C4192349A`.
- Forest-only ZIP `OperatorUkrainianForestStandalone_v0.4.19.zip`:
  654,906,634 bytes; SHA-256
  `818F2B8E6A3340E2428E5E85D9EB856520E748C4ED9C2B2CDA172BDC905A6508`;
- complete convenience ZIP `OperatorUkrainianForestComplete_v0.4.20.zip`:
  655,898,350 bytes; SHA-256
  `B6FA4F79D1D6CFFAD6E279CAF186019B4DCBA86A043B57D15CDDE477BE1FA8A2`.

Both ZIPs passed complete 7-Zip integrity tests. All 11 Forest-only and all 60
complete-package checksum entries match their staged files. Closed-game deployment copied
the exact staged Core, framework, Forest companion, and map manifest bytes.
The installed dependency bundle, scene bundle, LUT, and preview hashes also
match the manifest. The Forest-only profile passed first-launch and native-
restart runtime verification.

Unity `6000.3.8f1` rebuilt both bundles from the current manual layout. The
in-editor terrain and standalone-scene gates passed. The external bundle
validator also passed with zero errors. These hashes identify the current
candidate. Local player-camera testing accepts first 11:00 launch, exact day
values, pine materials, tree contact, operation unload, Lone Wolf re-entry,
one-click repeat launch, above-terrain repeat spawn, the 10-to-15 PVE count
contract, the 02:00 white-phosphor render path, reciprocal PVE firearm play,
native enemy-clear extraction, ATAK activation, the success screen, and the
northern insertion-area exfil. The two-peer PVP round matrix remains a
separate acceptance gate.
Those accepted bundle hashes and live results predate the 240-marker / 100
selectable source candidate. Do not reuse them as evidence for the new bundle
or exact-100 runtime capacity. Rebuild identities must be measured after Unity
emits the new scene, and exact-100 frame-time, memory, completion, restart, and
teardown remain open.
The 2026-08-04 bounded test accepts same-process KIA restart: the native death
state and failure popup appeared, the real `RestartOperation` control loaded a
new Forest scene handle, one owned playable player returned, and 14 of 14
active Forest `BrainAI` instances were grounded within 0.03 m of Terrain.

The AI profile and 183-blocker activation are `PROVEN-RUNTIME` for the tested
first-run and native-restart scope. The exact-package runs created 12 and 10
native bots, moved 12 and 9, moved 4 and 4 toward insertion, and recorded
vegetation first-hit evidence. The large verified
bundle and complete drag-and-drop archives belong on a
GitHub Release or Nexus file page, not in normal Git history. Git contains the
original mod source, technical records, schemas, manifests without private
payload duplication, and validators. The maintainer reports explicit
community-modding and publication support from the OPERATOR lead developer
and technical director for these mod files. Keep third-party notices and the
stated authorization boundary with the release.

The complete beginner-to-release procedure is
[Reproduce Ukrainian Forest from zero](docs/guides/reproduce-ukrainian-forest-from-zero.md).
The public-source and omitted-asset contract is
[Source publication and asset placeholders](docs/reference/source-publication-and-asset-placeholders.md).
The exact compiled companion has a hash-pinned
[decompiled release snapshot](decompiled/README.md). Use the
[drag-and-drop package placeholder](packaging/README-PACKAGE-PLACEHOLDER.md)
to stage the Nexus and GitHub Release archive. Do not put bracketed placeholder
files in the archive.
