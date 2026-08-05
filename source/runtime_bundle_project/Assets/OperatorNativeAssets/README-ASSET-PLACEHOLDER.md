# Authorized native-asset placeholders

This directory intentionally does not contain OPERATOR-owned binary assets.
The labels in brackets describe the omitted file type. They are not files and
they are not valid substitutes for the real authorized inputs.

## Targeted pine source closure

Put these files below
`Assets/OperatorNativeAssets/UkrainianPineCandidate/Source/`:

```text
[LOD0 GLB MESH] Pine_var10_LOD0.glb
[LOD0 GLB MESH] Pine_var11_LOD0.glb
[4096x4096 RGBA FOLIAGE IMAGE] Pine_leaves_4K.png
[LINEAR FOLIAGE MASK IMAGE] Pine_Leaves_Mask.png
[NORMAL MAP IMAGE] Pine_Leaves_normal.png
[SRGB BARK BASE-COLOR IMAGE] Texture_Bark_pine_BaseColor1.png
[LINEAR BARK MASK IMAGE] Texture_Bark_pine_MaskMap.png
[BARK NORMAL MAP IMAGE] Texture_Bark_pine_Normal.png
[SRGB TRUNK BASE-COLOR IMAGE] Trunk_var_4_basecolor.png
[LINEAR TRUNK MASK IMAGE] Trunk_var_4_Mask.png
[TRUNK NORMAL MAP IMAGE] Trunk_var_4_normal.png
[DECOMPILED MATERIAL YAML EVIDENCE] Pine_Needle.raw.yaml
[DECOMPILED MATERIAL YAML EVIDENCE] pine_bark.raw.yaml
[DECOMPILED MATERIAL YAML EVIDENCE] Trunk_pine_var4.raw.yaml
```

Run `ImportTargetedNativePineAssets.Import`. It creates these exact Unity
assets:

```text
[GENERATED MESH ASSET] UkrainianPineCandidate/Meshes/Pine_var10_LOD0.asset
[GENERATED MESH ASSET] UkrainianPineCandidate/Meshes/Pine_var11_LOD0.asset
[GENERATED MATERIAL] UkrainianPineCandidate/Materials/Pine_Needle.mat
[GENERATED MATERIAL] UkrainianPineCandidate/Materials/pine_bark.mat
[GENERATED MATERIAL] UkrainianPineCandidate/Materials/Trunk_pine_var4.mat
[GENERATED PREFAB ASSET] UkrainianPineCandidate/Prefabs/Pine_var10_LOD0.prefab
[GENERATED PREFAB ASSET] UkrainianPineCandidate/Prefabs/Pine_var11_LOD0.prefab
```

The importer must fail if one of the eleven mesh or texture inputs is absent.
Do not replace an absent texture with a white image. A white substitute can
pass a null-reference check and still produce the white-pine defect in the
game.

## Direct native prefab inputs

Put these prefabs below `Assets/OperatorNativeAssets/GameObject/`:

```text
[PREFAB ASSET] Oak_White_Desktop_Forest.prefab
[PREFAB ASSET] Oak_White_Desktop_Field_4.prefab
[PREFAB ASSET] Oak_White_Desktop_Field_5.prefab
[PREFAB ASSET] Bush_Barberry_Desktop_2.prefab
[PREFAB ASSET] Bush_Barberry_Desktop_3.prefab
[PREFAB ASSET] Juniper_Bush_01_Var4_baked_single.prefab
[PREFAB ASSET - PRIMARY] Grass 3.prefab
[PREFAB ASSET - FALLBACK] Grass Green LOD 3 Type 2.prefab
```

Each prefab is a serialized dependency graph. Supply its referenced LOD0 mesh,
material, texture, and `.meta` files at the paths encoded in that prefab. Keep
the original GUID in every `.meta` file. Do not flatten the dependency graph
and do not repair a missing reference with a new random GUID.

## Direct native mesh and material inputs

Put these assets at the exact paths below the native root:

```text
[MESH ASSET] Mesh/SM_Sandbags_Straight_01.asset
[MESH ASSET] Mesh/SM_Sandbags_Curved_01.asset
[MESH ASSET] Mesh/SM_Sandbags_Curved_02.asset
[MESH ASSET] Mesh/Aset_nature_rock_M_wdpmegm_00_LOD0.asset
[MESH ASSET] Mesh/Aset_rock_rough_XL_ujomfhrfa_LOD0.asset
[MATERIAL ASSET] Material/Beach Boulder_wdpmegm.mat
[MATERIAL ASSET] Material/Huge Layered Boulder_ujomfhrfa.mat
[MATERIAL ASSET - PRIMARY] Material/SandBag.mat
[MATERIAL ASSET - FALLBACK] Material/M_Sandbag.mat
[MATERIAL ASSET] Material/MixedGrass afghan.mat
[MATERIAL ASSET] Material/Terrain Shader.mat
```

The rock, sandbag, grass, and terrain materials also require all meshes and
textures referenced by their serialized GUIDs. Keep that transitive closure
under `Mesh/`, `Material/`, and `Texture2D/`.

## Direct terrain texture inputs

Put these images below `Assets/OperatorNativeAssets/Texture2D/`:

```text
[SRGB TERRAIN BASE-COLOR IMAGE] Floor_Grass_BaseColor.png
[SRGB TERRAIN BASE-COLOR IMAGE] Dirt_0.png
[SRGB TERRAIN BASE-COLOR IMAGE] Floor_Rock_Gray_BaseColor.png
[TERRAIN NORMAL MAP IMAGE] Floor_Grass_Normal.png
[TERRAIN NORMAL MAP IMAGE] Floor_Rock_Gray_Normal.png
[LINEAR TERRAIN MASK IMAGE] GrassGreen_qheqG2_MaskMap.png
[LINEAR TERRAIN MASK IMAGE] Aset_rock_granite_M_rgAsy_MaskMap.png
```

## External tonemap input

Put this exact raw payload below `Assets/OperatorNativeAssets/Texture3D/`:

```text
[RGBAHALF 32x32x32 LUT BYTES - 262144 BYTES] AgX_Powerful_RGBAHalf_32.bytes
```

`BuildHillyUkrainianForestBundle` creates
`Texture3D/PVPMap_AgX_Powerful_LUT.asset` from those bytes. The raw byte count
must be `32 * 32 * 32 * 8 = 262144`.

## Door research input

The outdoor Forest build does not place a door. The published door validator
expects this separate authorized research input when a maintainer runs it:

```text
[DOORV2 PREFAB ASSET] Assets/Prefabs/_DoorV2_BASE.prefab
[DOORV2 PREFAB META] Assets/Prefabs/_DoorV2_BASE.prefab.meta
```

The prefab owns its door objects. Do not add runtime door spawning. Preserve
the serialized component and child references. Read the door chapter before
you repair any null field.

## Required validation

Run the targeted pine validator before the map build. Then run the full bundle
builder and the external bundle validator. A missing authorized asset, a null
serialized dependency, a wrong GUID, or a wrong texture import mode is a build
failure. Do not create an empty Unity asset with an expected name.
