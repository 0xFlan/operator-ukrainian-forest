# Bundle and asset closure

## Why explicit asset lists are required

The isolated authoring project does not contain OPERATOR Shader Graph source.
Unity can retain a material texture reference in the editor but omit the
texture from a bundle dependency walk. The builder therefore collects every
texture used by every native renderer and adds each exact path to
`assetNames`.

The dependency list also adds these assets explicitly:

- `Assets/Maps/UkrainianForest/UkrainianForestMap.prefab`;
- `Assets/OperatorNativeAssets/UkrainianPineCandidate/Source/Pine_Needle.raw.yaml`;
- `Assets/OperatorNativeAssets/UkrainianPineCandidate/Source/pine_bark.raw.yaml`;
- `Assets/OperatorNativeAssets/UkrainianPineCandidate/Source/Trunk_pine_var4.raw.yaml`;
- `Assets/OperatorNativeAssets/Texture3D/PVPMap_AgX_Powerful_LUT.asset`;
- `Assets/Maps/UkrainianForest/Lighting/UkrainianForest_Day.json`.

## Texture import contract

`ConfigureRuntimeTextureImporters` sets a 4096 maximum, compression quality
100, trilinear filtering, and anisotropic level 16. For
`Pine_leaves_4K.png`, it also preserves alpha coverage at cutoff 0.6.

Do not resize an extracted normal map as color data. Keep the texture type,
sRGB state, alpha channel, wrap mode, and mip policy that the material expects.

## Scene split

The dependency bundle must return zero paths from `GetAllScenePaths`. The
scene bundle must contain exactly
`Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity` for this package.

## Manifest closure

The manifest lists the byte length and lowercase SHA-256 for each bundle,
preview, and LUT. Recalculate all entries after any payload change. Increase
the map package version. Never edit one declared file without changing its
identity record.


## Exact builder members

`BuildBundleFromExistingPrefab` is the final bundle entry point. It performs
this order:

```text
PreparePrefabForRuntimeMaterialPacking
-> EnsurePvpMapTonemapLutAsset
-> CreateOrReplaceLightingProfilePayload
-> collect explicit native texture paths
-> configure texture importers
-> create or replace the standalone scene
-> add raw pine records, LUT, and day payload
-> BuildPipeline.BuildAssetBundles
-> write build notes
```

The bundle map is:

```csharp
new AssetBundleBuild
{
    assetBundleName = "operator_ukrainian_forest",
    assetNames = assetNames.ToArray()
},
new AssetBundleBuild
{
    assetBundleName = "operator_ukrainian_forest_scene",
    assetNames = new[]
    {
        "Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity"
    }
}
```

The build uses `BuildAssetBundleOptions.StrictMode` and
`BuildTarget.StandaloneWindows64`.

## Why automatic dependency discovery was insufficient

The extracted materials keep texture references, but the isolated project
does not have OPERATOR Shader Graph source. Unity can omit a shader input from
the emitted dependency walk. A texture can remain visible in the Inspector and
still be absent from the bundle.

`CollectNativeTextureAssetPaths` walks renderer materials and their serialized
dependencies. The builder adds the exact paths to `assetNames`. For each
renderer, validate:

```text
Mesh.subMeshCount == Renderer.sharedMaterials.Length
slot 0 keeps its slot-0 material
slot 1 keeps its slot-1 material
slot 2 keeps its slot-2 material
every base, normal, and mask texture is in the dependency bundle
```

A texture filename in the project is not proof of bundle closure.

## Terrain payload closure

The dependency bundle includes:

```text
Assets/Maps/UkrainianForest/Terrain/RuntimePayload/
  UkrainianForest_ExpandedHeight_RG16.png
  UkrainianForest_ExpandedSurfaceWeights_RGB.png
```

Both numerical payloads must be readable. Height must be 1025 by 1025.
Weights must be 1024 by 1024. Each manifest terrain layer must resolve its
diffuse, normal, and mask texture from the same verified bundle.

## Lighting payload closure

The dependency bundle includes:

```text
Assets/Maps/UkrainianForest/Lighting/UkrainianForest_Day.json
Assets/OperatorNativeAssets/Texture3D/PVPMap_AgX_Powerful_LUT.asset
```

The JSON identifies `PVP Woods Warehouse`. The LUT is 32 by 32 by 32
RGBAHalf. Its package payload is exactly 262,144 bytes.

## Bundle inspection checklist

1. Require zero scene paths in the dependency bundle.
2. Require one exact scene path in the scene bundle.
3. Require the prefab, terrain payloads, raw pine records, day JSON, and LUT.
4. Require every texture used by every active renderer.
5. Count exact identity and spawn markers in the loaded scene.
6. Require inactive `NATIVE_Ground_HillyTerrain_RenderFallback`.
7. Require inactive `NATIVE_MATERIAL_LIBRARY`.
8. Require 36 playable pines with one three-submesh LOD0 renderer and three
   material slots.
9. Reject every playable or perimeter `pine_004_` object.

The full procedure is
[Reproduce Ukrainian Forest from zero](../guides/reproduce-ukrainian-forest-from-zero.md).
