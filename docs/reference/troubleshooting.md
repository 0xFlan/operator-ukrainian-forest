# Troubleshooting

## Brown flat terrain

First decide whether the frame is a transient portable proxy or a persistent
world failure.

For a transient frame before readiness, verify the framework called
`ShowNativeLoadingScreenForPackageScene` at additive-scene entry. The exact
release log must show
`loadingScreenActiveSelf=True` and
`loadingScreenActiveInHierarchy=True` before Forest terrain or material
repair. On the pinned build, the shipped show RVA is `0x00916210` and the hide
RVA is `0x0090E950`. Do not use `LoadingScreenVisible` as a canvas test; its
getter at RVA `0x0091A840` reads `_hideLoadingScreenSoon` at offset `0x2A4`.

For a brown surface that remains after readiness, the native TerrainData did
not bind, the layer textures are absent, or the fallback mesh stayed active.
Verify both lossless payloads, all nine layer textures, terrain dimensions,
and shared Terrain/TerrainCollider data. Require
`portableOrErrorShaderRenderers=0` in the Forest world contract. Do not repair
a persistent TerrainData failure by extending the loading screen.

The accepted package `0.3.21` cold run took `23.270 s` for the 630326573-byte
dependency bundle and `0.807 s` for the scene bundle. A long verified read is
not by itself proof of a brown-world failure.

## Player below terrain on repeat launch

Verify that generation reset clears old player-handoff state. Verify that the
new TerrainData is ready before transfer. Verify current-scene markers and
discard old scene transforms.

## Enemies outside wall

Verify all PVE markers against the 70 by 140 m playable bounds and two-meter
clearance. Verify that the A* graph covers the wall, not the visual apron.
Quarantine invalid markers. Do not enlarge the bullet-blocking wall as an AI
repair.

## Enemies use grenades but cannot shoot

Verify direct line of sight, wall placement, armed AI prefab fields, and
navmesh positions. Test reciprocal bullets. Grenade damage is a separate
path.

## Pine lower trunk is white

First check the companion version. Forest `0.4.11`, `0.4.12`, and `0.4.13`
are rejected pine-material results. Do not load a second 630 MB bundle. The
mesh and all nine pine textures were byte-identical between the earlier and
current dependency bundles; another copy does not correct shader selection.

Inspect the live material audit. The exact required shader mapping is:

```text
Pine_Needle       -> Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff
pine_bark         -> Shader Graphs/SeedMesh_Tree_Bark
Trunk_pine_var4   -> Shader Graphs/SeedMesh_Tree_Bark
```

If either opaque slot reports `Shader Graphs/BotD_Graph_Lit`, the runtime used
the wrong vanilla shader family. Inspect `FindNativeMaterialShader` and
`ApplyNativePineOpaquePlantMaterialState`.

For the SeedMesh shader, verify `_MainTex`, `Normal_vegetation`, and
`mask_vegetation`. Verify `_ASSET_TYPE_COMMON`,
`_COVERING_POSITION_OBJECT_UV0`, and `_UV_SET_UV0`. Do not enable
`_NORMALMAPSPACE_TANGENT_SPACE`; that keyword is not part of the current-build
SeedMesh bark records.

Compare these values with the installed vanilla records before changing the
runtime again:

- `sharedassets21.assets` material path IDs `7` and `14`;
- their external shader pointer path ID `237`;
- `globalgamemanagers.assets` shader path ID `237`, compiled name
  `Shader Graphs/SeedMesh_Tree_Bark`.

## Pine bark is textured but glossy

Do not lower a generic `_Smoothness` value. Shader path ID `237` does not
declare `_Smoothness` or `_SmoothnessRemapMax`. Verify the active properties:

```text
pine_bark:
  Vector1_DDCDCAD2=1
  Vector1_16F2F1E4=0.186
  Vector1_813F3AD6=-1
Trunk_pine_var4:
  Vector1_DDCDCAD2=0
  Vector1_16F2F1E4=0
  Vector1_813F3AD6=0
both:
  _Wetness_sm=0
  _Vertex_AO_sm=0
  _cutoff=0.25
```

Also verify the active day volume. A `0.359` bloom intensity and 52,241.375-
lux sun identify the rejected `0.4.14` PVP-map day transplant. The `0.4.15`
day path must report the `PVP Woods Warehouse` donor, 30,000 lux, and bloom
`0.03`.

## Sun washes out the view

Verify that one directional `Nice Sun` owns the Forest scene. At 11:00, its
source must be `level11/PVP Woods Warehouse`, not `level6/PVP map`. Require:

- rotation `(0.115319036,0.019461127,0.118037127,0.986098409)`;
- intensity `30000` lux;
- colour temperature `5500` K;
- bounce intensity `5`;
- bloom threshold `0.9`, intensity `0.03`, scatter `0.893`;
- screen-space lens-flare intensity `0.5`, streak intensity `1.55`, and
  streak length `0.022`.

Do not add a second mod-owned directional light. Preserve the target scene's
native `Nice Sun` component chain and change only the audited values.

## Pine foliage is absent

Verify the `Pine_Needle` alpha texture and cutoff 0.6. Verify preserved mip
coverage, translucent-alpha-cutoff shader, double-sided state, queue 2450,
normal, mask, UV, vertex color, and LOD0 renderer material name.

Also verify that the renderer has three materials in vanilla order. The
needle geometry is submesh `0`. A bark material in slot `0` produces bare
branches even when its bark texture is valid.

## Tree floats on a cross-slope

Do not change the accepted one-sixth constants globally. Verify that a broad
oak datum stores the lowest bounded root-footprint X/Z and that runtime samples
the datum position. Use the downhill player-camera view.
