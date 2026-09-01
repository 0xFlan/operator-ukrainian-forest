# Spawns, navigation, and AI

## Marker ownership

The scene owns world transforms. The manifest owns only operation selection
and the `spawnSet` name. `infiltrations[].mapPositionX/Y` positions a UI icon.
It does not position an actor.

## PVE

The north player area ends at Z 15. The south enemy area starts at Z 80. The
map authoring candidate has 240 ordinary enemy markers and four separate HVT
markers. The companion rejects a marker outside the wall, within the two-meter
boundary clearance, off the A* graph, or far above/below the sampled terrain.
After snapping ordinary markers to live walkable nodes, it also fails closed
on duplicate names, duplicate planar positions, or less than 2.0 m planar
separation. HVT markers are not counted as ordinary enemy capacity.

The manifest declares `minEnemies=10` and `maxEnemies=60`. Modded Operations
uses the integer briefing slider to select the inclusive host count, carries
that exact confirmed value through restart, filters installed armed AI
prefabs, and calls the shipped raid spawn method. The absolute framework and
schema cap remains 100.

Manifest `0.3.21` also declares the fixed, PVE-only
`dense-forest-balanced-v1` profile. It uses 45 m detection, 90-degree FOV,
native-prefab maximum effective range, 38 m native wander, communications,
and no counter-suppression. See
[Forest PVE AI geometry, sight, and search profile](forest-pve-ai-geometry-and-sight.md)
for the measured marker distances, exact native writes, and live test matrix.

The map has one inactive `PVE_ExfilZone_00` marker at local
`(0.000,0.112,7.000)`. Its trigger covers both northern player insertion
groups. It stays locked until the shipped raid observes no live AI. The player
then returns to the same area for the native 15-second extraction. Read
[PVE completion, exfil, and ATAK](pve-completion-exfil-and-atak.md).

## PVP

The map has ten Team 1 markers in the north cluster and ten Team 2 markers in
the south cluster. The framework assigns one-based team values. It must supply
separate non-empty arrays to `PvpGameode`.

Test with two real peers. Verify the host and remote client on opposite sides.
Verify round death, score, freeze, respawn, and final operation end.

## Navigation graph

The companion creates one grid graph:

```text
name: MOD_UkrainianForest_RuntimeNavigation
dimensions: 66 x 136 nodes
node size: 1.00 m
center: (0,-2,48)
```

The graph is inset two meters from the complete playable wall. It does not
cover the 94 by 168 m visual terrain. The inset prevents nearest-node snapping
from moving an enemy beyond the wall clearance. Graph coverage outside bullet
walls would permit actors that cannot shoot each other.

The graph must exist and be scanned before native population release.
`RaidManager.GetValidSpawnPoint` at RVA `0x009DAC00` reads a candidate marker
position and calls `AstarPath.GetNearest(Vector3)` before it finishes marker
validation. Therefore, a missing `AstarPath.active` can throw from the native
spawn path even when every marker exists and is grounded. Do not replace that
path with manual AI instantiation. Publish the map-scoped A* service first,
then call the shipped `RaidManager.ServerSpawnAI(false)` method.

The graph service is not only `AstarPath`. In the extracted vanilla scene
`Assets/Scenes/level16.unity`, GameObject file ID `141959` is named
`Astar Navmesh` and contains both the `AstarPath` script (GUID
`1e4c63e1f2966ee0f81106971d67c21e`) and an enabled
`Pathfinding.RVO.RVOSimulator` (GUID
`22186c4d47c31b5848d7d9a4f063bae1`). Forest uses the same component
co-location. It first reuses a simulator on the new A* host, then reuses
`RVOSimulator.active`, and only then creates a new enabled simulator on the
host. A missing active simulator fails the navigation contract. Do not create
a separate transform-forcing movement loop.

The native wander selection uses the bot's current position and this graph.
The framework preserves `WanderTimer` and `Patience`, supplies a 38 m radius,
and sets the vanilla marker field `BotSpawnDetails.idleState` to `Wander` for
this profiled PVE operation. `RaidManager.ApplyBotSpawnSettings` copies that
field to `BrainAI.idleStates`. Without it, `BrainAI.UpdateStateMachine` calls
`Idle()` instead of `Wander(dt)`, and the radius has no effect. Contacts wait
before their first choice and can expand their search over repeated choices.

The shipped `BOT V2` hierarchy separates network ownership from navigation.
`BrainAI` is on root file ID `1709254077376921`. `AgentController` and the
enabled `FollowerEntity` are on child `SK_Insurgent_P8`, file ID
`1730242686860875`. Measure `brain.agent.position` when
`brain.agent.entityExists` is true. `brain.transform.position` is only a
registration/teardown fallback; using it as the main metric produces a false
stationary-bot result.

## Foliage sight cover

The 118 direct and 156 perimeter bush objects use the deterministic prefab
cycle `Bush_Barberry_Desktop_2`, `Bush_Barberry_Desktop_3`, then
`Juniper_Bush_01_Var4_baked_single`. Both barberry prefabs contain an authored
inactive `AI Collider` trigger child on layer 18, `AI_VisionBlock`. Juniper
does not. Therefore, the exact contract is 79 direct plus 104 perimeter
blockers, for 183 total. The other 91 objects are Junipers. The Forest
companion enables all 183 and creates no synthetic Juniper blocker. It fails
its exact scene application if any native blocker is
missing or inactive. The triggers participate in the shipped `EyesAI`
linecast. They do not form movement walls, and the current bullet mask does
not include layer 18.

## Firearm acceptance

Grenade damage is not sufficient. Place player and AI on valid nodes inside
the same wall. Verify reciprocal direct line of sight. Verify that enemy
bullets hit and damage the player and that player bullets hit and damage the
enemy.


## Framework scene gate

`ValidateStandaloneSceneContract` requires the exact map marker, selected
spawn-set marker, compatible player markers, PVE and PVP marker families, and
a directional-light route. `TryPrepareRuntimeTerrain` and
`ValidateWalkableGroundContract` then require coherent ground before the
framework registers spawn points.

## Player creation and repeat spawn

`ConfigureStandalonePlayerSpawnContract` creates current-scene `SpawnPoint`
components. It captures:

```text
GameManager.SpawnPointsInScene
GameManager.instance.Pspawns
GameManager.instance.PnextSpawnIndex
GameManager.instance.RandomSpawns
```

It sets `PnextSpawnIndex=0` and `RandomSpawns=false`. The first owned request
calls `PlayerMaster.SpawnPlayer()` so the shipped `ClientSpawnBS`, camera,
input, locomotion, and network route run. A bounded generated-command recovery
is allowed only after 300 frames and only if request one produced no new
player object.

A second operation generation clears player request, completion, assignment,
and marker caches. It creates new current-scene `SpawnPoint` objects. It does
not reuse generation-one transforms.

## Exact PVE population

`TrySpawnStandalonePveEnemies` validates the manifest range and marker count.
It accepts only a persistent `GameManager.AllAITypes` prefab with root
`BrainAI`, root `NetworkIdentity`, `WeaponsAI.SpawnWeapon=true`, and a
non-empty weapon list.

It creates one scene-owned `RaidManager` and calls:

```csharp
raid.ServerSpawnAI(false);
```

Native inspection proved that this body calls
`NetworkServer.Spawn(bot, GameManager.instance.gameObject)` before it applies
`BotSpawnDetails`. The previous manual route omitted the required owner.
Grenades worked, but the firearm damage lifecycle did not. Direct reciprocal
bullet damage is therefore a separate release gate.

## PVE count selection

The manifest range is inclusive. The host chooses one deterministic count.
Clients do not choose another count. For this map:

```text
minimum = 10
maximum = 100
available ordinary candidates = 240
minimum authored planar separation = 2.485 m
minimum required post-A* planar separation = 2.000 m
```

The host count must be between 10 and 100 on every launch and cannot exceed
the number of ordinary candidates that survive live A* validation. The
240-marker source layout is an offline capacity candidate, not proof that a
100-AI operation is stable. Exact-100 spawning, frame time, memory, completion,
restart, and teardown still require live evidence.

## Exact PVP owner

`StandalonePvpGameMode : PvpGameode` owns the current PVP lifecycle. The
framework supplies Team 1 and Team 2 arrays, audio, clip arrays, timers, score
text, results, animators, fade names, outcome text, round count, win count,
and round time.

The native team values are one-based. Team 1 uses north and Team 2 uses south.
A host-only test cannot prove the mapping. Test a host and one remote client,
then verify death, score, round respawn, and final operation end.

## Failure, restart, and return

`StandalonePveGameMode : InfiltrationManager` supplies the singleton and raid
timer that persistent `GameManagerNetwork.FailOperation` reads. The framework
advances `NetworkRaidTimer` only after all players load. The shipped game owns
Mission Failed and Restart Operation UI.

On scene unload, the framework restores spawn globals only if they still
point to operation-owned values. It removes the exact Mirror asset ID and
spawn handler. It keeps verified map bundles resident for shipped restart.
Leaving to the armory must restore normal armory spawn behavior. Restart must
create a fresh scene generation without a new cold bundle load.

See the framework
`docs/architecture/full-operation-lifecycle.md` for the complete code path.
