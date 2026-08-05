# Spawns, navigation, and AI

## Marker ownership

The scene owns world transforms. The manifest owns only operation selection
and the `spawnSet` name. `infiltrations[].mapPositionX/Y` positions a UI icon.
It does not position an actor.

## PVE

The north player area ends at Z 15. The south enemy area starts at Z 80. The
map has 32 enemy markers and four HVT markers. The companion rejects a marker
outside the wall, within the two-meter boundary clearance, off the A* graph,
or far above/below the sampled terrain.

The manifest declares `minEnemies=10` and `maxEnemies=15`. Modded Operations
selects the inclusive host count. It filters installed armed AI prefabs and
calls the shipped raid spawn method.

Manifest `0.3.18` also declares the fixed, PVE-only
`dense-forest-balanced-v1` profile. It uses 45 m detection, 90-degree FOV,
native-prefab maximum effective range, 38 m native wander, communications,
and no counter-suppression. See
[Forest PVE AI geometry, sight, and search profile](forest-pve-ai-geometry-and-sight.md)
for the measured marker distances, exact native writes, and live test matrix.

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
dimensions: 70 x 140 nodes
node size: 1.00 m
center: (0,-2,48)
```

The graph covers the playable wall, not the complete 94 by 168 m visual
terrain. Graph coverage outside bullet walls would permit actors that cannot
shoot each other.

The native wander selection uses the bot's current position and this graph.
The framework preserves `WanderTimer` and `Patience`, then supplies a 38 m
radius. Contacts wait before their first choice and can expand their search
over repeated choices.

## Foliage sight cover

The 118 direct and 156 perimeter barberry prefabs contain authored inactive
`AI Collider` trigger children on layer 18, `AI_VisionBlock`. The Forest
companion enables all 274. It fails its exact scene application if any are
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
maximum = 15
available standard markers = 32
```

The host count must be between 10 and 15 on every launch. It does not have to
be the same across a changed package identity.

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
