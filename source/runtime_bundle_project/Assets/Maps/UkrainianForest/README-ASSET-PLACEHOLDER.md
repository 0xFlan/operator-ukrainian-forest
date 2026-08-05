# Forest authoring-output placeholders

The public repository keeps the complete authoring scripts but omits the
generated binary Unity assets. The bracketed labels describe each omitted
output. Do not create empty files with these names.

## Principal generated assets

`BuildHillyUkrainianForestBundle.Build` creates or replaces these exact paths:

```text
[PREFAB ASSET] Assets/Maps/UkrainianForest/UkrainianForestMap.prefab
[SCENE ASSET] Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity
[MESH ASSET] Assets/Maps/UkrainianForest/Meshes/UkrainianForest_Hills.asset
[MESH ASSET] Assets/Maps/UkrainianForest/Meshes/UkrainianForest_ExteriorBuffer.asset
[MESH ASSET] Assets/Maps/UkrainianForest/Meshes/UkrainianForest_DirtPatches.asset
[MESH ASSET] Assets/Maps/UkrainianForest/Meshes/UkrainianForest_RockPatches.asset
[TERRAIN DATA] Assets/Maps/UkrainianForest/Terrain/UkrainianForest_HillyTerrainData.asset
[RG16 HEIGHT IMAGE] Assets/Maps/UkrainianForest/Terrain/RuntimePayload/UkrainianForest_ExpandedHeight_RG16.png
[RGB WEIGHT IMAGE] Assets/Maps/UkrainianForest/Terrain/RuntimePayload/UkrainianForest_ExpandedSurfaceWeights_RGB.png
[DAY PROFILE JSON] Assets/Maps/UkrainianForest/Lighting/UkrainianForest_Day.json
```

The two runtime payload images are mandatory. The framework reconstructs the
loadable `TerrainData` from them before it transfers player or AI ownership.
The mesh terrain is an inactive render fallback. It is not the authoritative
collision surface.

## Generated terrain layers

The builder creates these three exact layer assets:

```text
[TERRAIN LAYER] Terrain/Layers/UkrainianForest_Grass.terrainlayer
[TERRAIN LAYER] Terrain/Layers/UkrainianForest_Dirt.terrainlayer
[TERRAIN LAYER] Terrain/Layers/UkrainianForest_Rock.terrainlayer
```

The grass, dirt, and rock layers keep separate base-color, normal, and mask
inputs. A flat color or an all-white mask is not an acceptable replacement.

## Generated terrain textures

The builder creates these exact texture assets below
`Assets/Maps/UkrainianForest/Textures/`:

```text
[TERRAIN BLEND IMAGE] UkrainianForest_ExpandedTerrainBlend.png
[TERRAIN NORMAL IMAGE] UkrainianForest_ExpandedTerrainNormal.png
[TERRAIN BLEND IMAGE] UkrainianForest_ExteriorTerrainBlend.png
[TERRAIN NORMAL IMAGE] UkrainianForest_ExteriorTerrainNormal.png
[TERRAIN BLEND IMAGE] UkrainianForest_NativeTerrainBlend.png
[TERRAIN NORMAL IMAGE] UkrainianForest_NativeTerrainNormal.png
```

## Generated ground-cover meshes

The current deterministic layout uses a `6 * 12` ground-cover grid. The build
creates 72 mesh assets with this inclusive name range:

```text
[GROUND-COVER MESH ASSETS]
Assets/Maps/UkrainianForest/Meshes/GroundCoverBatches/
  NATIVE_GROUND_COVER_BATCH_MESH_000.asset
  ...
  NATIVE_GROUND_COVER_BATCH_MESH_071.asset
```

These meshes preserve the source grass UVs, vertex colors, normals, tangents,
material identity, and deterministic transforms. They are not placeholder
planes.

## Generated materials

The builder creates map-owned terrain, track, boundary, trench, and
runtime-safe proxy materials below
`Assets/Maps/UkrainianForest/Materials/`. Runtime-safe native proxy names use
this deterministic pattern:

```text
[MAP MATERIAL ASSETS] Materials/*.mat
[RUNTIME-SAFE NATIVE MATERIAL PROXIES]
Materials/RuntimeSafeNative/NATIVE_PROXY_<SOURCE_NAME>_<SOURCE_KEY>.mat
```

The companion resolves those proxies to OPERATOR's resident shader contracts
at runtime. The generated proxy is portable bundle data. It is not permission
to replace the resident shader with Unity Standard during play.

## Build products

The Unity AssetBundle build writes these exact files below the project
`Builds/` directory:

```text
[DEPENDENCY ASSETBUNDLE] Builds/operator_ukrainian_forest
[SCENE ASSETBUNDLE] Builds/operator_ukrainian_forest_scene
```

Run the Unity structural validation and the external Python bundle validator
before you copy these files into a package. The final manifest byte counts and
SHA-256 values must come from the files that you actually stage.
