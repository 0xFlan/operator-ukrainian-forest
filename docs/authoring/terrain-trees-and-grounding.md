# Terrain, trees, and grounding

## Terrain dimensions

| Region | X | Z | Use |
| --- | --- | --- | --- |
| Woodland core | 34 m | 96 m | Main combat composition. |
| Playable wall | 70 m | 140 m | Player, bullet, and AI authority. |
| Native TerrainData apron | 94 m | 168 m | Continuous native surface beyond wall. |
| Exterior render buffer | Additional 26 m | Additional 30 m | Render only. |

Do not put an AI or player marker in the exterior render buffer.

## Grounding algorithm

`FindCompleteTreeSurfaceContact` treats pines and broad oaks differently.
For a pine, it returns the terrain sample at the tree center. For a broad oak,
it reads only LOD0 trunk-material submeshes. It limits root points to the lower
main-stem band. It measures a horizontal radius and clamps it to 0.60 through
2.00 m. It samples the root vertices and two 16-direction rings. It selects
the lowest surface result.

`AlignCompleteTreeRootContactToSurface` creates
`NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH`. The datum Y is:

```text
trunkMinimumY + referenceSpan * (1/6) + oakBias
```

`oakBias` is 0.25 m for `Oak_White_Desktop_*` and zero for pines. The datum X/Z
is the selected contact point. The root moves by `surfaceY - datumY`.

The runtime later calls:

```csharp
float groundY = terrain.SampleHeight(trunkGroundDatum.position)
              + terrain.transform.position.y;
float correction = groundY - trunkGroundDatum.position.y;
```

Do not replace `trunkGroundDatum.position` with `treeRoot.position`. That
change lifts a cross-slope oak back to its center sample.

## Visual proof

Run `Capture One Sixth Tree Grounding QA`. Inspect the six steepest oaks from
the downhill side. Then inspect the same contacts in a player-height in-game
camera. Numeric contact alone cannot show an exposed root gap or excessive
burial.


## Exact authoring constants

The builder defines:

```csharp
private const int TerrainHeightmapResolution = 1025;
private const int TerrainAlphamapResolution = 1024;
private const int TerrainDetailResolution = 512;
private const int TerrainDetailResolutionPerPatch = 16;
private const float TerrainHeightBaseY = -2f;
private const float TerrainHeightRange = 32f;
private const float CompleteTreeBuriedTrunkFraction = 1f / 6f;
private const float CompleteTreeMinimumAboveGroundFraction = 0.75f;
private const float BroadCrownOakAdditionalTerrainEmbed = 0.25f;
```

The one-sixth value is a datum on a measured trunk span. It is not one-sixth
of GameObject scale and not one-sixth of a crown renderer bound.

## Generic terrain owner

The manifest declares `runtimeTerrain`. Modded Operations
`TryPrepareRuntimeTerrain` loads the verified height, weight, and layer
textures. It creates one `TerrainData` and binds it to both components:

```csharp
terrain.terrainData = data;
collider.terrainData = data;
```

It disables `NATIVE_Ground_HillyTerrain_RenderFallback` after this bind. The
companion does not create a second standalone `TerrainData`. It waits for the
shared object and then performs exact tree and material work.

## Broad-oak contact method

`FindCompleteTreeSurfaceContact`:

1. selects only LOD0 trunk-material submeshes;
2. selects the lower main-stem vertex band;
3. measures and clamps root radius to 0.60 through 2.00 m;
4. samples retained vertices;
5. samples two rings with 16 directions each;
6. selects the lowest terrain contact.

The datum stores this X/Z. Sampling the tree root again loses the cross-slope
result.

## Runtime correction and fail-closed limits

`AlignStandaloneAuthoredTreesToTerrain` runs only after render and collision
share final `TerrainData`. It logs aligned, outside-terrain, rejected,
missing-datum, largest-correction, and minimum-above-ground values.

The playable-tree owner is `NATIVE_DIRECT_FOLIAGE`. The 180 exterior trees
have disabled colliders and use the deterministic exterior height function.
Do not project them onto the smaller playable terrain.

## Required visual acceptance

Use uphill, downhill, and slope-parallel player-height views. Reject a visible
air gap, excessive burial, a result that works only in the editor, or a result
that changes on second launch. The accepted levels do not authorize a future
global Y change. A mesh, scale, terrain, or datum change reopens the visual
gate.
