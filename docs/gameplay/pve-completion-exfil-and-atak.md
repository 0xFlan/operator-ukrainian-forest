# Ukrainian Forest PVE completion, exfil, and ATAK

This document specifies Ukrainian Forest companion `0.4.19` and map package
`0.3.21`. It gives the exact authored data that OPERATOR: Modded Operations
`0.3.30` consumes.

## Player-facing flow

The PVE player starts on the northern Team 1 side. Ordinary enemies start in
the southern pockets. The extraction area is the same northern area as the
player insertion.

The operation uses this sequence:

1. Start at the northern insertion.
2. Move south and clear all ordinary enemies.
3. The shipped `RaidManager` unlocks extraction when the native live-AI
   population reaches zero.
4. Return to the northern insertion area.
5. Remain inside the extraction trigger for the shipped 15-second countdown.
6. Read the shipped Mission Successful After Action Report.
7. Select Continue to return to the Operation Room.

The extraction area is locked at mission start. A player who is in the area
at mission start cannot complete the operation.

## Source files

| Contract | Source |
| --- | --- |
| Scene construction and validation | `source/runtime_bundle_project/Assets/Editor/BuildHillyUkrainianForestBundle.cs` |
| Runtime terrain, materials, navigation, and map cleanup | `source/runtime/OperatorUkrainianForestPlugin.cs` |
| Package operations and bundle hashes | `source/operator_map_packages/community.ukrainian-forest/operator-map-package.json` |
| Generic PVE lifecycle and ATAK visual | Required dependency `operator-modded-operations`, `src/OperatorModdedOperations/CerberusNativeTabFix.cs` |

The Forest companion does not create `RaidManager`, `ExfilZone`, or ATAK UI
objects. Those objects are generic lifecycle concerns and remain in Modded
Operations.

## Exact authored extraction marker

`BuildHillyUkrainianForestBundle.cs` defines:

```csharp
private const string PveExfilMarkerName = "PVE_ExfilZone_00";
private const float PveExfilX = 0f;
private const float PveExfilZ = 7f;
private const float PveExfilCenterX = 1.3259258f;
private const float PveExfilCenterY = 2.066852f;
private const float PveExfilCenterZ = 1.6703243f;
private const float PveExfilSizeX = 25.236944f;
private const float PveExfilSizeY = 7.376298f;
private const float PveExfilSizeZ = 15.531027f;
```

The builder creates only scene data:

```csharp
var exfil = new GameObject(PveExfilMarkerName);
exfil.layer = 1;
exfil.transform.SetParent(mapRoot, false);
exfil.transform.localPosition = new Vector3(
    PveExfilX,
    HeightAtExterior(PveExfilX, PveExfilZ) + 0.03f,
    PveExfilZ);
exfil.transform.localRotation = Quaternion.identity;

var trigger = exfil.AddComponent<BoxCollider>();
trigger.isTrigger = true;
trigger.center = new Vector3(
    PveExfilCenterX,
    PveExfilCenterY,
    PveExfilCenterZ);
trigger.size = new Vector3(
    PveExfilSizeX,
    PveExfilSizeY,
    PveExfilSizeZ);
exfil.SetActive(false);
```

The emitted scene verifier records:

```text
pveExfilMarker=PVE_ExfilZone_00
position=(0.000, 0.112, 7.000)
triggerCenter=(1.325926, 2.066852, 1.670324)
triggerSize=(25.236940, 7.376298, 15.531030)
timerSeconds=15.0
source=installed-level16
```

Small printed differences in the last decimal places are float formatting.

## Why the builder uses `HeightAtExterior`

The map has a core height function and an exterior/native TerrainData height
function. The live collision surface comes from the reconstructed 94 m by
168 m TerrainData. A marker that uses only `HeightAt` can have the correct X/Z
coordinate and the wrong Y coordinate.

All standalone PVE enemy, HVT, and extraction markers therefore use:

```csharp
HeightAtExterior(x, z) + 0.03f
```

This rule applies even when the marker appears to be near the core. It keeps
the authored transform on the exact surface that the runtime TerrainCollider
uses.

The build validator recalculates the expected extraction Y and rejects any
difference greater than `0.01 m`:

```csharp
float expectedExfilSurfaceY =
    HeightAtExterior(PveExfilX, PveExfilZ) + 0.03f;
```

## Trigger placement and playable bounds

The local trigger has these horizontal bounds:

```text
minimum X = 0 + 1.3259258 - 25.236944 / 2 = -11.2925462
maximum X = 0 + 1.3259258 + 25.236944 / 2 =  13.9443978
minimum Z = 7 + 1.6703243 - 15.531027 / 2 =  0.9048108
maximum Z = 7 + 1.6703243 + 15.531027 / 2 = 16.4358378
```

The Team 1 primary markers are centered at local `z=7`. The Team 1 backup
markers are centered at local `z=12`. The trigger covers both insertion
groups. It remains inside the 70 m by 140 m bullet-blocking playable wall.

The build fails when any extraction bound is outside the traversable bounds:

```csharp
if (exfilMinX < TraversableTerrainMinX ||
    exfilMaxX > TraversableTerrainMaxX ||
    exfilMinZ < TraversableTerrainMinZ ||
    exfilMaxZ > TraversableTerrainMaxZ)
{
    throw new InvalidOperationException(...);
}
```

Do not move only the transform and leave the collider unmeasured. The collider
center is not zero, so the root coordinate is not the trigger center.

## Spawn and navigation separation

The operation has these authored records:

| Role | Count | Location rule |
| --- | ---: | --- |
| Team 1 and PVE player candidates | `10` | north, local `z <= 15` |
| Team 2 candidates | `10` | south, same side as the PVE enemy area |
| Ordinary PVE enemy candidates | `240` | deterministic 20-by-12 southern field, local `z >= 80` |
| PVE HVT candidates | `4` | south/interior |
| PVE extraction marker | `1` | north, root `(0,0.112,7)` |

The runtime navigation graph is inset from the playable wall. Its dimensions
are `66 m` by `136 m`. The two-meter inset prevents a nearest-node snap from
moving an actor beyond the bullet-blocking wall. The emitted world contract
requires all `244` PVE enemy/HVT markers to be grounded, contained, and on a
walkable graph node. Ordinary enemy markers additionally require unique names,
unique post-snap planar positions, and at least 2.0 m post-snap separation.
The four HVT markers remain outside the ordinary population-capacity count.

Extraction does not require a graph node. A player enters it through normal
character movement and the real physics trigger. Its complete BoxCollider
must still remain inside the playable wall.

## Package manifest records

The PVE operation in `operator-map-package.json` is:

```json
{
  "operationId": "community.ukrainian-forest.pve",
  "mode": "pve",
  "minPlayers": 1,
  "maxPlayers": 8,
  "minEnemies": 10,
  "maxEnemies": 60,
  "spawnSet": "forest-pve",
  "pveAiProfile": {
    "id": "dense-forest-balanced-v1",
    "detectionRangeMeters": 45.0,
    "fieldOfViewDegrees": 90.0,
    "maximumEffectiveRangeMeters": -1.0,
    "wanderDistanceMeters": 38,
    "useComms": true,
    "counterSuppression": false
  }
}
```

The manifest does not contain the extraction transform. Scene transforms and
colliders belong in the scene bundle. The manifest selects the operation,
scene, content bundle, image, time choices, spawn set, enemy range, and AI
profile.

Package `0.3.21` declares these exact bundle records:

| File | Bytes | SHA-256 |
| --- | ---: | --- |
| `content/operator_ukrainian_forest` | `631340591` | `64de83050b9239043fc2c230ba832474fbaa33b5d991855616ae777814ad63a0` |
| `content/operator_ukrainian_forest_scene` | `17633893` | `04dc5ac36ef3f0b1d1f1588050102201d1bc6736595e7ac684b45a07070a6f98` |

The framework verifies those byte counts and hashes before it loads the scene.

## Runtime lifecycle

At scene acceptance, Modded Operations finds `PVE_ExfilZone_00`. It copies the
transform and BoxCollider to the inactive Mirror game-mode template. On the
network spawn, it adopts the shipped `RaidManager` and `ExfilZone` components.

The runtime values are:

```text
OperationsManager game mode = StandardPVE
OperationsManager IsSimulation = false
RaidManager extraction time = 15 seconds
raid.exfilZones count after native AI population = 1
zone extraction available at start = false
global extraction available at start = false
```

The shipped raid owns the transition from all enemies dead to extraction
available. The framework does not poll enemy positions and does not use a
custom win screen.

## ATAK ownership

The Forest bundle does not include an ATAK exfil texture, mesh, or material.
Modded Operations reconstructs the current-build `level16` ATAK marker and
binds the resident vanilla `ExfilZone` texture.

The accepted runtime marker is:

```text
GameObject = ATAK Exfil Marker
layer = 17
mesh = Marker, 4 vertices, extents (9.6,5.4,0)
material = ExfilZone
shader = HDRP/Unlit
texture = ExfilZone, 512x512, DXT5
render queue = 2501
local scale = 0.65
```

`ExfilZone.ExfilMarker` keeps the object inactive until the shipped raid
unlocks extraction. It then appears at the northern insertion/extraction
position on ATAK.

This is the correct ownership split. A map package gives the world coordinate.
The generic framework gives every compatible map the same current-build ATAK
visual and activation behavior.

## Restart and teardown

On failure or a normal restart, the framework clears the old zone and global
occupant sets, extraction flags, deterministic Mirror prefab registration,
owned runtime mesh/material objects, and PVE singleton references. It keeps
the verified AssetBundles resident so the shipped Restart Operation route can
reload the exact same scene without another disk verification pass.

On success, teardown does not clear `GameManagerNetwork.SuccessfulOperation`.
The Operation Room needs that value after the Forest scene unloads.

The Forest companion separately releases its map generation, runtime terrain,
A* graph, foliage/material state, and player-handoff data when the Forest
scene unloads. Neither plugin removes state owned by the other plugin.

## Required tests

Run all tests with the release DLLs and the exact package bytes:

1. Start PVE at `1100`. Confirm that extraction is locked at insertion.
2. Exercise the briefing range, including exact 10 and exact 100. For the
   capacity run, kill all 60 enemies through normal weapon damage.
3. Confirm that the ATAK exfil icon activates at the north insertion.
4. Return north. Confirm a 15-second extraction countdown.
5. Confirm the Mission Successful After Action Report and Continue route.
6. Start PVE again. Confirm one player above terrain, one current PVE owner,
   the exact retained briefing count of grounded AI, and no
   `MAP LOADED !BUG!` loop.
7. Repeat at `0200` and confirm the same lifecycle.
8. Die and use the shipped Restart Operation control. Confirm that the player,
   exfil, AI, navigation graph, and ATAK marker belong to the new generation.

The private release evidence directories are:

```text
<workspace>/reports/observer_qa/forest_20260805_215437
<workspace>/reports/observer_qa/forest_20260805_220738
```

Both captured the native Mission Successful screen after the insertion-area
extraction at the former 10-through-15 range. A direct player test also
accepted that placement and flow. Neither directory proves exact-100 capacity;
the expanded run must add frame-time, memory, completion, restart, and teardown
evidence before release support is claimed.
