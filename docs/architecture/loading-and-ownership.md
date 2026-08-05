# Loading and ownership

## Sequence

```text
Core validates package closure
-> Modded Operations loads dependency bundles in manifest order
-> Modded Operations loads the scene bundle last
-> native Cerberus flow loads the exact streamed scene
-> Modded Operations reconstructs and binds the declared TerrainData
-> Modded Operations verifies player markers against walkable collision
-> Forest companion observes the exact map marker and shared TerrainData
-> Forest companion grounds trees and repairs materials, lighting, and A*
-> Modded Operations creates the player and PVE or PVP owner
```

The framework retains both bundles for the operation generation. It remains
the only unload owner. Modded Operations exposes
`LoadVerifiedMapDependencyAsset<T>` for bounded package assets, but Forest
`0.4.15` does not use that API in its active pine material path. Live `0.4.12`
testing returned no raw pine assets at that call site. The companion never
loads or unloads a second dependency bundle.

The framework does not implement Forest terrain equations, tree placement,
pine materials, or A* construction. Its generic `TryPrepareRuntimeTerrain`
creates `TerrainData` from manifest-declared payloads. It binds the same
object to `Terrain` and `TerrainCollider`. Its
`ValidateWalkableGroundContract` rejects an incoherent surface before player
creation. The companion then calls
`AlignStandaloneAuthoredTreesToTerrain` against that final object and writes
the Forest-only `LogStandaloneWorldContract` diagnostic.

## Readiness

The combined static and runtime release gate requires these items:

- exact map marker;
- Terrain and TerrainCollider share reconstructed TerrainData;
- no active renderer uses an error or portable fallback shader;
- all PVE markers are grounded, in bounds, and on the A* graph;
- 36 full-crown playable pines exist;
- zero legacy bare pines exist;
- the map-owned A* service has one valid graph.

The framework's terrain, marker, collision, and readiness checks prevent
actor creation before generic scene services are ready. The companion world
contract is an additional exact-Forest diagnostic. A release must reject a
run that logs `valid=False` even if the generic framework gate passed.

## Teardown

The companion clears its scene references, generated graph, experimental raw-
state caches, spawn holds, player-handoff state, and owned render objects. The framework
then restores process-global player and mode state and unloads its bundles.
Keep this order. A repeat launch must not use generation-one objects.

The complete construction and lifecycle references are
[Reproduce Ukrainian Forest from zero](../guides/reproduce-ukrainian-forest-from-zero.md)
and the Modded Operations
`docs/architecture/full-operation-lifecycle.md` page.
