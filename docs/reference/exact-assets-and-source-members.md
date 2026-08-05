# Exact assets and source members

## Runtime source

[`OperatorUkrainianForestPlugin.cs`](../../source/runtime/OperatorUkrainianForestPlugin.cs)
contains these principal members:

| Member | Purpose |
| --- | --- |
| `ObserveLoadedScene` | Exact scene and marker gate. |
| `ProcessStandalonePackageScene` | Ordered standalone application. It enables Forest sight blockers before the applied state. |
| `ConfigureForestVegetationVisionBlockers` | Enables and verifies exactly 183 authored barberry `AI Collider` trigger children on `AI_VisionBlock`: 79 direct plus 104 perimeter. It does not synthesize blockers for the 91 Junipers that lack the native child. |
| `ApplyBundledNativeMaterialLibrary` | Resident shader and proxy binding. |
| `FindNativeMaterialShader` | Selects `BotD_Graph_Lit_TranslucentAlphaCutoff` for `Pine_Needle` and `SeedMesh_Tree_Bark` for both opaque pine slots. |
| `CopyBundleMaterialProperties` | Active proxy-to-resident texture transfer. It includes the exact `Normal_vegetation` and `mask_vegetation` destinations. |
| `ApplyNativePineOpaquePlantMaterialState` | Active current-build `pine_bark` and `Trunk_pine_var4` SeedMesh state. |
| `ApplyBundledRawPineMaterialState` | Rejected experimental parser. No active material-library call in `0.4.15`. |
| `LoadVerifiedRawPineMaterialAsset` | Rejected experiment support retained for forensic comparison. |
| `CopyCompleteRawPineProxyTextures` | Rejected experiment support; not the active `0.4.15` path. |
| `ApplyCompleteRawPineTransportOverrides` | Rejected experiment support; not the active `0.4.15` path. |
| `EnsureStandaloneNavigationGraph` | Map-owned A* graph. |
| `ApplyAuthoredTreeGrounding` | Reuse authoring datum after TerrainData bind. |
| `LogStandaloneWorldContract` | Exact Forest diagnostic. It writes `valid=True/False` from renderer, collider, marker, pine, and A* counts. Generic framework terrain and actor gates remain authoritative. |
| `ResetStandalonePlayerHandoffState` | Repeat-generation reset. |

Modded Operations member `ConfigureStandaloneBotDetails` consumes the
manifest `pveAiProfile`. Operator Mod API type
`ModdedPveAiProfileDefinition` owns its immutable values. The exact current
profile and native offset/RVA evidence are in
[Forest PVE AI geometry, sight, and search profile](../gameplay/forest-pve-ai-geometry-and-sight.md).

## Builder source

[`BuildHillyUkrainianForestBundle.cs`](../../source/runtime_bundle_project/Assets/Editor/BuildHillyUkrainianForestBundle.cs)
owns the exact scene, prefab, terrain payload, marker, foliage, hard-cover,
texture, material, bundle, and visual-QA construction.

[`ImportTargetedNativePineAssets.cs`](../../source/runtime_bundle_project/Assets/Editor/ImportTargetedNativePineAssets.cs)
owns the targeted pine import and preview gates.

## Root object names

| Name | Contract |
| --- | --- |
| `MOD_UkrainianForest_Runtime` | Runtime map root. |
| `MAP_ID_community.ukrainian-forest.ukrainian-forest` | Exact package/map marker. |
| `NATIVE_Ground_HillyTerrain` | Terrain and collider root. |
| `NATIVE_DIRECT_FOLIAGE` | 96 playable tree roots and direct understory. |
| `NATIVE_PERIMETER_FOREST` | Render-buffer foliage. |
| `NATIVE_MATERIAL_LIBRARY` | Inactive portable material templates. |
| `NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH` | Per-tree runtime grounding datum. |
| `AI Collider` | Barberry child with trigger `CapsuleCollider` on layer 18, `AI_VisionBlock`; 183 exact instances: 79 direct plus 104 perimeter. |

## Package paths

The exact public manifest is
[`operator-map-package.json`](../../source/operator_map_packages/community.ukrainian-forest/operator-map-package.json).
Private bundles, preview media, and LUT bytes are intentionally absent from
this repository.

For the complete construction chain, read
[Reproduce Ukrainian Forest from zero](../guides/reproduce-ukrainian-forest-from-zero.md).
