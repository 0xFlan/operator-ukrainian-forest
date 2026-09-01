# Loading and ownership

## Sequence

```text
Core validates package closure
-> Modded Operations loads dependency bundles in manifest order
-> Modded Operations loads the scene bundle last
-> native Cerberus flow loads the exact streamed scene
-> Modded Operations calls shipped GameManagerNetwork.ShowLoadingScreen
-> Modded Operations reconstructs and binds the declared TerrainData
-> Modded Operations verifies player markers against walkable collision
-> Forest companion observes the exact map marker and shared TerrainData
-> Forest companion grounds trees and repairs materials, lighting, and A*
-> Modded Operations creates the player and PVE or PVP owner
```

The framework retains both bundles for the operation generation. It remains
the only unload owner. Modded Operations exposes
`LoadVerifiedMapDependencyAsset<T>` for bounded package assets, but Forest
`0.4.19` does not use that API in its active pine material path. Live `0.4.12`
testing returned no raw pine assets at that call site. The companion never
loads or unloads a second dependency bundle.

For package `0.3.21`, the dependency bundle is exactly `630326573` bytes and
the scene bundle is exactly `17613729` bytes. In the accepted combined-package
run, their loads took `23.270 s` and `0.807 s`; verified registration took
`24.148 s` total. The Confirm route joined existing selected-map prefetch and
waited `23.442 s` for the remaining work. Do not compare this cold, verified
647869804-byte load directly with a shipped scene whose dependencies are
already resident.

`CerberusNativeTabFix.FixRunner.OnSceneLoaded` calls
`ShowNativeLoadingScreenForPackageScene` immediately after it releases old
scene contracts and before `TryPrepareRuntimeTerrain`. That method uses the
shipped `GameManagerNetwork.ShowLoadingScreen()` body. On the pinned build,
the show RVA is `0x00916210` and the hide RVA is `0x0090E950`. The native
manager owns the later hide. The release diagnostic must record both
`LoadingScreen.activeSelf=True` and `activeInHierarchy=True`. Do not use
`LoadingScreenVisible`; its getter at RVA `0x0091A840` returns the private
`_hideLoadingScreenSoon` byte at offset `0x2A4`, not canvas visibility.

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

The exact release run must also show the shipped loading canvas on first
launch and restart before Forest preparation begins. If the portable brown
proxy remains visible after the world contract says `valid=True`, treat that
as a presentation failure. If the world contract reports portable/error
shaders or invalid TerrainData, treat it as a map reconstruction failure.
These are different faults and use different repairs.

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
