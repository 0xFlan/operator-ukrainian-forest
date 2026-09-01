# Forest PVE AI geometry, sight, and search profile

## Purpose and evidence status

This page records the Ukrainian Forest PVE AI contract and distinguishes the
accepted 10-through-15 runtime evidence from the current offline 10-through-100
authoring candidate. The current source manifest is `0.3.25` and the companion
source is `0.4.23`. Previous live runs reached the detailed Forest world
contract, spawned 10 through 15 grounded enemies, and completed a 120-second
native navigation/sight window. They do not prove the new 100-enemy ceiling.

The profile affects only the PVE operation whose manifest contains it. The
Forest PVP operation omits the profile. Vanilla operations and other map
packages do not use these values.

## Measured world geometry

Do not tune AI from the visual TerrainData apron. The two rectangles have
different jobs:

| Region | X range | Z range | Size | Purpose |
| --- | ---: | ---: | ---: | --- |
| Playable collision boundary | `-35..35` | `-22..118` | `70 x 140 m` | Actors, navigation, and combat tuning. |
| TerrainData apron | `-47..47` | `-36..132` | `94 x 168 m` | Visual and collision continuity outside the wall. |

The playable diagonal is `156.52 m`. The sorted solo player candidate is
`Team1_Backup_Spawn_00`, approximately `(-7,12)`. The current source authors
240 ordinary PVE enemy candidates as a deterministic, staggered and
independently jittered 20-by-12 field. It covers:

```text
X = -31.164 .. 31.149
Z =  81.044 .. 115.670
minimum pre-A* planar separation = 2.485 m
```

The builder uses deterministic seed `0x71C0FFEE`. Distances from the solo
player candidate to all 240 ordinary enemy candidates are:

| Statistic | Distance |
| --- | ---: |
| Minimum | `69.08 m` |
| 25th percentile | `79.43 m` |
| Median | `88.30 m` |
| Mean | `88.57 m` |
| 75th percentile | `97.49 m` |
| Maximum | `109.92 m` |

These are horizontal world-space distances before live A* snapping. The
companion rechecks ordinary-marker names and positions after snapping and
fails readiness if the observed minimum is below `2.0 m`. The four HVT
markers remain separate and do not contribute to ordinary enemy capacity.

## Exact package profile

The PVE operation uses schema version 2 and this exact record:

```json
"pveAiProfile": {
  "id": "dense-forest-balanced-v1",
  "detectionRangeMeters": 45.0,
  "fieldOfViewDegrees": 90.0,
  "maximumEffectiveRangeMeters": -1.0,
  "wanderDistanceMeters": 38,
  "useComms": true,
  "counterSuppression": false
}
```

The values have these bounded effects:

| Field | Native destination | Reason |
| --- | --- | --- |
| `45 m` detection | `BrainAI.DetectionRange` and `EyesAI.DetectionRange` | It remains below the `69.08 m` nearest ordinary candidate from the sorted solo insertion before A* snapping. |
| `90 deg` FOV | `BrainAI.FOV` | It requires a meaningful forward cone while still allowing a searching contact to acquire a player. |
| `-1 m` effective range | No write | `RaidManager.ApplyBotSpawnSettings` treats `-1` as preserve-prefab. The profile does not invent a weapon engagement cap. |
| `38 m` wander | `BrainAI.WanderDistance` | It retains the accepted native search radius while allowing southern contacts to move into the central forest. Revalidate behavior at the expanded population. |
| communications enabled | `BrainAI.useComms` | A contact can alert its group through the shipped system. |
| counter-suppression disabled | `BrainAI.DoesCounterSuppression` | Forest AI does not receive the more aggressive suppression response. |

The implementation does not patch weapon spread, projectile damage, player
health, or global AI state. Native accuracy remains dependent on the selected
AI prefab, weapon, range, stance, visibility, and combat state.

## How search movement starts

Modded Operations writes `BotSpawnDetails.WanderDistance=38` before it calls
the shipped `RaidManager.ServerSpawnAI(false)` population path. The current
native `RaidManager.ApplyBotSpawnSettings` copies that marker value to
`BrainAI.WanderDistance` at offset `0x1C8`.

It also writes `BotSpawnDetails.idleState=Wander`. The native spawn method
copies marker offset `0x20` to `BrainAI.idleStates` offset `0x2D4`. The native
`BrainAI.UpdateStateMachine` reads `CurrentState` at offset `0x2D0`. For the
`Idle` state, substate `Idle` calls `Idle()`, substate `Wander` calls
`Wander(dt)`, and substate `Patrol` calls `Patrol(dt)`. A 38 m radius with the
default `Idle` substate does not move. This is the exact reason the rejected
0.3.19 runtime kept every Forest bot stationary for 120 seconds.

The current `BrainAI.Wander(float)` body is at RVA `0x008D7900`. It does not
select a search destination at spawn. It first waits until:

```text
wanderTime >= WanderTimer * Patience
```

It then performs the equivalent of:

```csharp
RandomNavSphere(agent.position, 5f, WanderDistance)
```

It sets the navigation destination and resets `wanderTime`. The search center
is the bot's current position. Repeated decisions can therefore expand the
search through the forest. Modded Operations changes only the `38 m` radius.
It preserves each native AI prefab's `WanderTimer` and `Patience`. This is the
reason the southern contacts do not all run north at mission start.

The framework does not assume that the serialized delay is positive. After
the native population call, it reads `WanderTimer * Patience` from the new
live Forest bots. It also records movement from each bot's initial position
at 0, 10, 30, 60, 90, and 120 seconds. `movedTowardInsertion` compares each
bot with the player's captured initial insertion position. It does not force a
destination and does not change native search behavior.

The diagnostic must sample `brain.agent.position` when the native entity
exists. The shipped `BOT V2` prefab puts `BrainAI` on root file ID
`1709254077376921`, but puts `AgentController` and the enabled
`Pathfinding.FollowerEntity` on child `SK_Insurgent_P8`, file ID
`1730242686860875`. `brain.transform.position` can remain fixed while the
native model/navigation child moves. A rejected test used the root and
reported a false `0.00 m`; the accepted test uses the controller position.

Forest also recreates the exact vanilla map navigation service shape. The
extracted `Assets/Scenes/level16.unity` GameObject file ID `141959`, named
`Astar Navmesh`, co-locates `AstarPath` and an enabled
`Pathfinding.RVO.RVOSimulator`. Forest method
`EnsureStandaloneNavigationGraph` now publishes the scanned map `AstarPath`
and reuses or creates that enabled co-located RVO simulator. The companion
does not move an AI transform. Native `FollowerEntity` remains the movement
owner.

## Native foliage sight occlusion

Range and FOV do not make foliage opaque. OPERATOR's current `EyesAI` uses
`Physics.Linecast` and `DetectionLayerMask=266689`. That mask contains Unity
layer 18, named `AI_VisionBlock`. Sight succeeds only when the first accepted
linecast hit resolves to the target root.

The same installed barberry prefabs used by the Forest already contain an
inactive child named `AI Collider`. The child has a trigger `CapsuleCollider`
and is authored on `AI_VisionBlock`. Ukrainian Forest does not synthesize a
new occlusion mesh. Companion method `ConfigureForestVegetationVisionBlockers`
restores that shipped prefab contract:

```csharp
if (node.name.Equals("AI Collider", StringComparison.OrdinalIgnoreCase) &&
    node.gameObject.layer == visionBlockLayer)
{
    var collider = node.GetComponent<CapsuleCollider>();
    collider.isTrigger = true;
    collider.enabled = true;
    node.gameObject.SetActive(true);
}
```

The scene has exactly 118 direct playable bushes and 156 perimeter bushes.
The placement cycle is Barberry 2, Barberry 3, then Juniper. Only the two
barberry prefabs ship the native inactive `AI Collider` child. This gives 79
direct plus 104 perimeter blockers, or 183 total. The other 91 bushes are
Junipers and receive no synthetic blocker. The companion calls
`Physics.SyncTransforms()` and rejects the exact Forest scene unless all 183
native blockers are found and active.
This happens in `ProcessStandalonePackageScene` before the map publishes its
applied state.

The colliders remain triggers. Layer 18 is not changed into a player movement
wall. The current bullet collision mask excludes layer 18. The repair
therefore blocks AI sight through dense barberry volume without creating
invisible ballistic or locomotion barriers.

## Exact native marker writes

The current `RaidManager.ApplyBotSpawnSettings` body is at RVA `0x009D9E30`.
The relevant marker and destination offsets are:

| Marker input | Marker offset | Native destination |
| --- | ---: | --- |
| `DetectionRange` | `0x30` | `BrainAI` offsets `0x1DC` and `0x200` |
| `FOV` | `0x38` | `BrainAI` offset `0x204` |
| `maxEffectiveRange` | `0x3C` | `BrainAI` offset `0x2FC`, except when value is `-1` |
| `useComms` | `0x40` | `BrainAI` offset `0x088` |
| `DoesCounterSuppression` | `0x41` | `BrainAI` offset `0x0C1` |
| `WanderDistance` | `0x44` | `BrainAI` offset `0x1C8`, except when value is `-1` |

The current native body does not read marker `DetectionTimeMultiplier` or
`HearingRange`. The framework initializes those fields to `1.0` and `20 m`
for the profile, but documentation must not claim that they affect this game
build.

## Bundle and source identities

The AI change does not rebuild either Unity bundle. It changes the manifest,
Operator Mod API, Modded Operations DLL, and Forest companion DLL.

| Bundle | Bytes | SHA-256 |
| --- | ---: | --- |
| `operator_ukrainian_forest` | `631340591` | `64de83050b9239043fc2c230ba832474fbaa33b5d991855616ae777814ad63a0` |
| `operator_ukrainian_forest_scene` | `17633893` | `04dc5ac36ef3f0b1d1f1588050102201d1bc6736595e7ac684b45a07070a6f98` |

Principal source locations are:

| Source | Member or data |
| --- | --- |
| `source/operator_map_packages/community.ukrainian-forest/operator-map-package.json` | Schema v2 PVE profile; PVP intentionally omits it. |
| `source/runtime/OperatorUkrainianForestPlugin.cs` | `ProcessStandalonePackageScene` and `ConfigureForestVegetationVisionBlockers`. |
| Modded Operations `CerberusNativeTabFix.cs` | `ConfigureStandaloneBotDetails` and `raid.ServerSpawnAI(false)`. |
| Operator Mod API `ModdedOperationsPackageLoader.cs` | Versioned parsing, bounds, mode ownership, and immutable profile freeze. |
| `BuildHillyUkrainianForestBundle.cs` | Playable bounds, deterministic spawn pockets, and barberry prefab placement. |

## Required physical acceptance

Use a fresh game process. Test 11:00 and 02:00, then repeat the PVE operation
without restarting the process. Confirm all of these facts:

1. One Cerberus Confirm starts each run.
2. Ten through fifteen enemies spawn in the southern pockets.
3. No enemy detects or fires at the player from the initial north spawn.
4. Contacts begin searching only after their native wander delay.
5. Some contacts can enter the central forest over time.
6. Dense bushes break line of sight from both directions.
7. Thin gaps still permit believable visual acquisition and firearm damage.
8. Grenades and firearms can damage the player; player firearms can damage AI.
9. PVP spawns remain unchanged and have no PVE AI profile.
10. Quit, alive restart, KIA restart, and second launch retain the same result.

Expected log fragments are:

```text
aiProfile=dense-forest-balanced-v1(range=45.0m,fov=90.0,maxEffective=-1.0m,wander=38m,comms=True,counterSuppression=False)
Forest vegetation sight cover enabled: authored=183, activeInForestHierarchy=183, expected=183, layer=18:AI_VisionBlock.
Profiled PVE native AI contract: operation=community.ukrainian-forest.pve, profile=dense-forest-balanced-v1, source=<spawn|native-network-spawn>, brains=<10..60>, nativeInitialWanderDelay=<positiveMin>..<positiveMax>s, detection=45.0..45.0m, fov=90.0..90.0, wander=38..38m, idleWander=<N>/<N>, comms=<N>/<N>.
Profiled PVE AI snapshot: operation=community.ukrainian-forest.pve, profile=dense-forest-balanced-v1, scheduled=<0|10|30|60|90|120>s, elapsed=<T>s, live=<N>, moved>=1m=<N>, movedTowardInsertion>=5m=<N>, movementMean=<M>m, movementMax=<M>m, actualSeenTarget=<N>, sameMaskSightProbe(vegetation=<N>,other=<N>,clearOrPlayer=<N>), states=<stateCounts>.
```

The same-mask sight probe is geometry evidence. A vegetation count shows that
the bot-to-player segment first met layer 18. The native
`CurrentSeenTarget` count and physical behavior remain the acquisition
evidence. Do not accept a run from the synthetic linecast alone.

## Accepted two-run results

The accepted log contains all `0, 10, 30, 60, 90, 120` second snapshots for
both operation generations and the completion line for each generation.

| Generation | Live Forest AI | Native delay range | Moved at least 1 m at 120 s | Moved at least 5 m toward north insertion | Mean displacement | Maximum displacement |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Initial launch | `12` | `6.99..40.58 s` | `12` | `4` | `14.70 m` | `40.16 m` |
| Shipped restart | `10` | `9.04..42.12 s` | `9` | `4` | `23.73 m` | `46.87 m` |

At 10 seconds, the first generation had `1/12` bot displaced at least 1 m and
zero displaced 5 m toward insertion. At 30 seconds, `8/12` bots had moved and
zero were at least 5 m closer to insertion. This is a searching
population, not an immediate northbound rush. Both generations recorded
layer-18 vegetation as the first
hit of at least one live bot-to-player same-mask linecast. The repository
verifier accepted both generations with detection `45`, FOV `90`, wander
`38`, population `10..15`, positive native delay, search displacement, and
vegetation evidence.
