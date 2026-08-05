# Foliage materials and pines

This page records the current-build method. It does not infer a shader from a
texture name. It first checks how the installed game renders the same prefab.

## Vanilla evidence

Use an authorized local OPERATOR installation as read-only evidence. In the
supported build, `OPERATOR_Data/sharedassets21.assets` contains the complete
pine prefabs, meshes, materials, textures, and renderer slot order.

| Vanilla object | Path ID | Required result |
| --- | ---: | --- |
| `Pine_var10` root GameObject | `754` | Root of the complete prefab graph. |
| `Pine_var11` root GameObject | `770` | Root of the complete prefab graph. |
| `Pine_var10_LOD0` Mesh | `286` | 22,963 vertices, 101,838 indices, three submeshes. |
| `Pine_var11_LOD0` Mesh | `291` | 23,151 vertices, 104,028 indices, three submeshes. |
| `Pine_Needle` Material | `11` | Renderer slot 0; shader external path ID `242`. |
| `pine_bark` Material | `7` | Renderer slot 1; shader external path ID `237`. |
| `Trunk_pine_var4` Material | `14` | Renderer slot 2; shader external path ID `237`. |

Resolve those external shader pointers in
`OPERATOR_Data/globalgamemanagers.assets`. The exact compiled names are:

| Shader path ID | Compiled shader name |
| ---: | --- |
| `242` | `Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff` |
| `237` | `Shader Graphs/SeedMesh_Tree_Bark` |

The opaque pine slots do **not** use `Shader Graphs/BotD_Graph_Lit`. That
incorrect substitution leaves the SeedMesh texture properties unbound and
produces white trunks and branches.

The vanilla root also has an `LODGroup` and
`BRGInstancedRenderer.BRGPrototypeExtraData`. The LOD0 child has
`FoliageRenormalizer.FoliageRenormalizerUtility`. The standalone bundle keeps
the complete LOD0 geometry and three-slot order. The Forest companion owns
portable runtime material reconstruction. It does not claim first-party BRG
serialization parity for a cross-project bundle.

## Authorized targeted import

[`ImportTargetedNativePineAssets.cs`](../../source/runtime_bundle_project/Assets/Editor/ImportTargetedNativePineAssets.cs)
imports authorized extracted input into
`Assets/OperatorNativeAssets/UkrainianPineCandidate`. It imports the complete
LOD0 mesh, not only the visible trunk.

The dependency bundle contains these exact texture assets:

| Renderer slot | Base or albedo | Normal | Mask |
| --- | --- | --- | --- |
| `Pine_Needle` | `Pine_leaves_4K` | `Pine_Leaves_normal` | `Pine_Leaves_Mask` |
| `pine_bark` | `Texture_Bark_pine_BaseColor1` | `Texture_Bark_pine_Normal` | `Texture_Bark_pine_MaskMap` |
| `Trunk_pine_var4` | `Trunk_var_4_basecolor` | `Trunk_var_4_normal` | `Trunk_var_4_Mask` |

`Pine_leaves_4K` is 4096 by 4096. Its importer enables mipmaps, sets
`mipMapsPreserveCoverage`, sets `alphaTestReferenceValue` to `0.6`, disables
streaming mipmaps, and uses anisotropy `16`. These controls preserve thin
needle coverage at player-camera distance.

## Runtime shader selection

[`OperatorUkrainianForestPlugin.cs`](../../source/runtime/OperatorUkrainianForestPlugin.cs)
defines both resident shader identities:

```csharp
private const string NativeFoliageShaderName =
    "Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff";
private const string NativeSeedMeshTreeBarkShaderName =
    "Shader Graphs/SeedMesh_Tree_Bark";
```

`FindNativeMaterialShader` must select by the exact source material name:

```csharp
if (name.Equals("pine_bark", StringComparison.OrdinalIgnoreCase) ||
    name.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase))
{
    return Shader.Find(NativeSeedMeshTreeBarkShaderName) ??
           Shader.Find(NativeOpaqueShaderName);
}
```

The fallback exists only to produce a diagnosable result if the supported
shader is absent. A release gate must reject a live log that reports the
fallback for either bark slot.

## Exact texture-property mapping

`CopyBundleMaterialProperties` creates a fresh material with the resident
shader. It then copies portable proxy textures into the names exposed by that
shader. For the opaque pine slots, the exact SeedMesh properties are:

```csharp
CopyMaterialTexture(source, destination,
    "_MainTex", "_BaseColorMap", "_BaseMap", "_MainTex");
CopyMaterialTexture(source, destination,
    "_NormalMap", "_NormalMap", "_BumpMap", "Normal_vegetation");
CopyMaterialTexture(source, destination,
    "_MaskMap", "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
```

Do not stop at `_NormalMap` or `_MaskMap`. Those generic names are useful on
the source proxy but are not the active normal and mask inputs of
`SeedMesh_Tree_Bark`.

## Exact opaque pine state

`ApplyNativePineOpaquePlantMaterialState` restores the current-build state.
The compiled shader property table is authoritative. Shader path ID `237`
declares these surface inputs:

| Shader Graph reference | Inspector description | `pine_bark` path `7` | `Trunk_pine_var4` path `14` |
| --- | --- | ---: | ---: |
| `_Color` | Base tint | `(1,.9103774,.9103774,1)` | `(.8867924,.8575115,.8575115,1)` |
| `_MainTex` | Base texture | `Texture_Bark_pine_BaseColor1` | `Trunk_var_4_basecolor` |
| `Normal_vegetation` | Normal texture | `Texture_Bark_pine_Normal` | `Trunk_var_4_normal` |
| `Normal_intensity_vegetation` | Normal intensity | `1` | `1` |
| `mask_vegetation` | Packed mask | `Texture_Bark_pine_MaskMap` | `Trunk_var_4_Mask` |
| `Vector1_DDCDCAD2` | Smoothness Remap | `1` | `0` |
| `Vector1_16F2F1E4` | AO Intensity | `0.186` | `0` |
| `Vector1_813F3AD6` | Thickness | `-1` | `0` |
| `_Wetness_sm` | Wetness | `0` | `0` |
| `_Vertex_AO_sm` | Vertex AO | `0` | `0` |
| `_cutoff` | Cutoff | `0.25` | `0.25` |

`SeedMesh_Tree_Bark` does not declare `_Smoothness`,
`_SmoothnessRemapMin`, `_SmoothnessRemapMax`, or `_BaseColor`. A call guarded
by `Material.HasProperty` does nothing for those names. Do not accept a runtime
audit that reports only generic smoothness fields.

The exact active writes are:

```csharp
SetMaterialFloat(destination, "Vector1_DDCDCAD2", trunk ? 0f : 1f);
SetMaterialFloat(destination, "Vector1_16F2F1E4", trunk ? 0f : 0.186f);
SetMaterialFloat(destination, "Vector1_813F3AD6", trunk ? 0f : -1f);
SetMaterialFloat(destination, "_Wetness_sm", 0f);
SetMaterialFloat(destination, "_Vertex_AO_sm", 0f);
SetMaterialFloat(destination, "_cutoff", 0.25f);
```

The remaining important common values are:

```csharp
SetMaterialFloat(destination, "Normal_intensity_vegetation", 1f);
SetMaterialFloat(destination, "Wind_vegetation_sm", 1f);
SetMaterialFloat(destination, "_Wind_Multiply_sm", 1f);
SetMaterialFloat(destination, "_ASSET_TYPE", 0f);
SetMaterialFloat(destination, "_COVERING_POSITION", 0f);
SetMaterialFloat(destination, "_UV_SET", 0f);
SetMaterialFloat(destination, "_Covering_sm", 0f);
SetMaterialFloat(destination, "_T_Snow_sm", 0f);

SetMaterialKeyword(destination, "_ASSET_TYPE_COMMON", true);
SetMaterialKeyword(destination, "_COVERING_POSITION_OBJECT_UV0", true);
SetMaterialKeyword(destination, "_UV_SET_UV0", true);
SetMaterialKeyword(destination, "_NORMALMAPSPACE_TANGENT_SPACE", false);
```

`pine_bark` is single-sided, uses render queue `2000`, uses colour
`(1.0, 0.9103774, 0.9103774, 1.0)`, and enables `_DISABLE_SSR`.
`Trunk_pine_var4` is double-sided, uses render queue `2225`, and uses colour
`(0.8867924, 0.8575115, 0.8575115, 1.0)`. Both materials clear the
`RenderType` override because the vanilla records have no `RenderType` tag.

## Needle state

`Pine_Needle` remains on the translucent alpha-cutout shader. It uses render
queue `2450`, alpha test cutoff `0.6`, double-sided rendering, and the leaf
base/normal/mask set. Do not replace it with the SeedMesh bark shader. Do not
remove the alpha channel or generate opaque needle textures.

The runtime disables only transport-unsafe procedural pivot/wind behavior
that depends on hierarchy data absent from the GLB transport. It does not
disable the alpha-cutout foliage surface.

## Raw material records

The bundle also contains these readable forensic records:

- `assets/operatornativeassets/ukrainianpinecandidate/source/pine_needle.raw.yaml`;
- `assets/operatornativeassets/ukrainianpinecandidate/source/pine_bark.raw.yaml`;
- `assets/operatornativeassets/ukrainianpinecandidate/source/trunk_pine_var4.raw.yaml`.

They document serialized source state and allow exact comparison. They are not
a substitute for selecting a compiled shader that exists in the running game.
A custom AssetBundle cannot safely serialize a first-party shader pointer as
if it were part of `sharedassets21.assets`; the companion must resolve the
resident shader by its exact compiled name.

## Regression history

- Companion `0.4.11` tried global bundle enumeration for raw records. The
  framework owned the verified bundle, and the required assets were not found.
- Companion `0.4.12` tried the framework dependency-asset API. The live path
  still did not return the three records and its fallback made all branches
  white.
- Companion `0.4.13` restored generic texture aliases but assigned
  `Shader Graphs/BotD_Graph_Lit` to both opaque slots. A direct comparison with
  `sharedassets21.assets` proved that this shader family was wrong.
- Companion `0.4.14` assigned shader path-ID-equivalent resident shaders and
  bound the SeedMesh texture properties. Live testing confirmed that the white
  surface failure was gone, then exposed glossy highlights under its overly
  bright transplanted day profile.
- Companion `0.4.15` applies the active hashed SeedMesh controls and the
  closest vanilla wooded-map lighting contract. Static build and bundle
  validation pass. Player-camera acceptance remains a separate release gate
  until recorded in `docs/evidence/current-status.md`.

## Required verification

Check all of these items in one fresh process:

1. The material audit reports `Pine_Needle` on
   `BotD_Graph_Lit_TranslucentAlphaCutoff`.
2. It reports `pine_bark` on `SeedMesh_Tree_Bark`.
3. It reports `Trunk_pine_var4` on `SeedMesh_Tree_Bark`.
4. The base, normal, and mask bindings are non-null for all three slots.
5. `pine_bark` reports `Vector1_DDCDCAD2=1`,
   `Vector1_16F2F1E4=.186`, and `Vector1_813F3AD6=-1`.
6. `Trunk_pine_var4` reports those three values as `0`.
7. Both opaque slots report `_Wetness_sm=0`, `_Vertex_AO_sm=0`, and
   `_cutoff=.25`.
8. Needles remain visible on lower and upper branches.
9. No trunk or branch surface is white or wet/glossy from the near player
   camera.
10. Repeat the check after leaving the operation and starting it again.

Log evidence alone cannot accept a rendering fix. Use the player camera and
retain a screenshot or video for the tested binary identity.
