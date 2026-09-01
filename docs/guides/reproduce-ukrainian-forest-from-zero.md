# Reproduce Ukrainian Forest from zero

## 1. Result and scope

This procedure rebuilds the Ukrainian Forest package and map companion. It
also explains why each part exists. A reader does not need prior Unity or
OPERATOR modding experience.

Build Modded Operations first. Read its
`docs/architecture/full-operation-lifecycle.md` for the generic package,
player, PVE, PVP, failure, restart, and teardown owner.

| Item | Required value |
| --- | --- |
| OPERATOR Unity version | `6000.3.8f1` |
| Build target | `StandaloneWindows64` |
| Forest companion | `0.4.19` |
| Modded Operations | `0.3.30` |
| Operator Mod API Core | `0.2.0-alpha.3` |
| Dependency bundle | `operator_ukrainian_forest` |
| Scene bundle | `operator_ukrainian_forest_scene` |
| Scene path | `Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity` |
| Map ID | `community.ukrainian-forest.ukrainian-forest` |

Do not call a source candidate a release until the current evidence matrix
passes.

## 2. Basic terms

| Term | Meaning |
| --- | --- |
| Asset | A Unity mesh, texture, material, prefab, scene, or data object. |
| AssetBundle | A Unity runtime file that stores serialized assets. |
| Dependency bundle | The bundle with the map prefab, meshes, textures, and data. It contains no streamed scene. |
| Scene bundle | The bundle with the one streamed `.unity` scene. |
| Prefab | A saved GameObject hierarchy. |
| Mesh | Vertices, indices, submeshes, normals, tangents, UVs, and optional vertex colors. |
| Material | A shader selection, values, keywords, and texture references. |
| Shader | The compiled GPU program that reads material properties. |
| Path ID | An object identity inside one specific Unity asset file. |
| GUID | The project identity in a `.meta` file. It keeps Unity references stable. |
| Marker | A named Transform that supplies identity or a world position. |
| Companion | A BepInEx plugin for exact Forest-only reconstruction. |

## 3. Legal, path, and safety rules

Use only source assets that you are authorized to inspect and redistribute.
The maintainer reports direct modding and publication support from the
OPERATOR lead developer and technical director for this work.

Never put a user name, private drive, token, private log, or unrelated
extracted project in a public repository. Use these tokens:

```text
<OPERATOR_INSTALL>
<FOREST_REPOSITORY>
<UNITY_PROJECT>
<MODDED_OPERATIONS_DLL>
<PACKAGE_STAGE>
```

Do not replace an installed DLL while `OPERATOR.exe` runs.

## 4. Toolchain

Install:

1. Unity Hub and Unity Editor `6000.3.8f1` with Windows build support.
2. A current .NET SDK.
3. BepInEx IL2CPP in an authorized OPERATOR test installation.
4. Operator Mod API Core and Modded Operations.
5. AssetRipper or an equivalent Unity-serialization extraction tool.
6. A Unity asset inspector that prints path IDs, external pointers, renderer
   material order, and shader property tables.
7. Python 3 for the repository validator.
8. Git and a SHA-256 tool such as `Get-FileHash`.

AssetRipper reconstructs editable files. It is not the final authority for a
shader or runtime behavior. Compare an extracted object with its exact record
in the installed game.

## 5. Unity project

Open `source/runtime_bundle_project` as one Unity project with editor
`6000.3.8f1`. Its `ProjectSettings/ProjectVersion.txt`,
`Packages/manifest.json`, and `Packages/packages-lock.json` pin the editor and
package graph. Unity MCP is an optional authoring-control tool in that graph;
the emitted map has no MCP runtime dependency. If you create a clean project
instead, copy the complete `Assets`, `Packages`, and `ProjectSettings`
directories before you supply authorized assets.

Critical paths are:

```text
Assets/Editor/BuildHillyUkrainianForestBundle.cs
Assets/Editor/ImportTargetedNativePineAssets.cs
Assets/Maps/UkrainianForest/UkrainianForestMap.prefab
Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity
Assets/Maps/UkrainianForest/Terrain/RuntimePayload/
Assets/OperatorNativeAssets/
```

Keep every matching `.meta` file. A new GUID can make a mesh, texture, or
material visible in the Project window while an existing prefab reference is
null.

## 6. Inspect vanilla before import

For each native object, record:

1. The owning `sharedassets*.assets` file.
2. The GameObject, mesh, material, and texture path IDs.
3. The renderer submesh-to-material order.
4. Each material external shader pointer.
5. The target shader path ID and compiled name.
6. Active shader properties, values, keywords, tags, and render queue.
7. `LODGroup`, collider, BRG, and helper-component ownership.

The selected pine evidence is:

| Owner file | Object | Path ID | Required fact |
| --- | --- | ---: | --- |
| `OPERATOR_Data/sharedassets21.assets` | `Pine_var10` root | `754` | Complete prefab root. |
| same | `Pine_var11` root | `770` | Complete prefab root. |
| same | `Pine_var10_LOD0` mesh | `286` | 22,963 vertices, 101,838 indices, three submeshes. |
| same | `Pine_var11_LOD0` mesh | `291` | 23,151 vertices, 104,028 indices, three submeshes. |
| same | `Pine_Needle` material | `11` | Slot 0, external shader path `242`. |
| same | `pine_bark` material | `7` | Slot 1, external shader path `237`. |
| same | `Trunk_pine_var4` material | `14` | Slot 2, external shader path `237`. |
| `OPERATOR_Data/globalgamemanagers.assets` | foliage shader | `242` | `Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff`. |
| same | bark shader | `237` | `Shader Graphs/SeedMesh_Tree_Bark`. |

Path `237` is external to `sharedassets21.assets`. Resolve it in its pointer
target file.

## 7. Import complete pine closure

Run the targeted pine importer. It writes under:

```text
Assets/OperatorNativeAssets/UkrainianPineCandidate/
```

Required outputs include:

```text
Prefabs/Pine_var10_LOD0.prefab
Prefabs/Pine_var11_LOD0.prefab
Materials/Pine_Needle.mat
Materials/pine_bark.mat
Materials/Trunk_pine_var4.mat
Source/Pine_Needle.raw.yaml
Source/pine_bark.raw.yaml
Source/Trunk_pine_var4.raw.yaml
```

Preserve all positions, indices, three submeshes, normals, tangents, UV0,
UV1, vertex colors, renderer-slot order, LOD0 transform, and trunk collision.
Do not import only a trunk. Do not merge the submeshes.

Required texture sets are:

| Slot | Base | Normal | Mask |
| --- | --- | --- | --- |
| `Pine_Needle` | `Pine_leaves_4K` | `Pine_Leaves_normal` | `Pine_Leaves_Mask` |
| `pine_bark` | `Texture_Bark_pine_BaseColor1` | `Texture_Bark_pine_Normal` | `Texture_Bark_pine_MaskMap` |
| `Trunk_pine_var4` | `Trunk_var_4_basecolor` | `Trunk_var_4_normal` | `Trunk_var_4_Mask` |

Import normal maps as normal data. Keep masks linear. Keep the needle alpha
channel. `ConfigureRuntimeTextureImporters` sets maximum size 4096,
compression quality 100, trilinear filtering, anisotropy 16, mipmaps on, and
streaming mipmaps off. For `Pine_leaves_4K.png`, it also sets
`mipMapsPreserveCoverage=true` and `alphaTestReferenceValue=0.6`. Without
alpha coverage, lower needles can disappear in smaller mip levels.

## 8. Portable bundle material method

The isolated project does not contain OPERATOR Shader Graph source. The
builder therefore creates portable material proxies and explicitly adds their
textures to the dependency bundle. It keeps exact material names in inactive
`NATIVE_MATERIAL_LIBRARY` objects.

The runtime sequence is:

```text
portable material and complete textures in dependency bundle
-> instantiate the map
-> Shader.Find(exact resident compiled name)
-> new Material(resident shader)
-> copy textures to exact resident property names
-> apply exact serialized state
-> assign the repaired material to the original renderer slot
```

Raw YAML records preserve evidence. They do not make an external shader
pointer portable.

## 9. Terrain and world sizes

| Region | X | Z | Use |
| --- | ---: | ---: | --- |
| Woodland core | 34 m | 96 m | Main combat composition. |
| Playable wall | 70 m | 140 m | Player, bullet, AI, and A* authority. |
| Native terrain apron | 94 m | 168 m | Continuous surface beyond the wall. |

The exterior render buffer adds 26 m on X and 30 m on Z. It is visual only.
Do not put an actor marker there.

The terrain contract is:

```text
heightmapResolution = 1025
alphamapResolution = 1024
detailResolution = 512
detailResolutionPerPatch = 16
size = (94, 32, 168)
originY = -2
```

The numerical payloads are:

```text
Assets/Maps/UkrainianForest/Terrain/RuntimePayload/
  UkrainianForest_ExpandedHeight_RG16.png
  UkrainianForest_ExpandedSurfaceWeights_RGB.png
```

Height encodes unsigned 16-bit data in R and G. Modded Operations decodes it
with:

```csharp
((sample.r << 8) | sample.g) / 65535f
```

Surface weights use R, G, and B for three terrain layers. The manifest must
declare every layer's diffuse, normal, mask, tile size, normal scale,
metallic, and smoothness.

The scene contains `NATIVE_Ground_HillyTerrain` and an inactive
`NATIVE_Ground_HillyTerrain_RenderFallback`. Modded Operations creates one
`TerrainData` and binds it to both `Terrain` and `TerrainCollider`. It then
disables the fallback mesh. Two active surfaces caused the flat brown plane
and under-map camera.

Use native grass, dirt, and rock layer texture sets. Keep terrain metallic at
zero and disable screen-space reflections for the matte ground contract.

## 10. Playable and exterior vegetation

The playable field has 96 complete LOD0 trees: 36 full-crown pines and 60
oaks. Exact prefab paths include:

```text
Assets/OperatorNativeAssets/UkrainianPineCandidate/Prefabs/Pine_var10_LOD0.prefab
Assets/OperatorNativeAssets/UkrainianPineCandidate/Prefabs/Pine_var11_LOD0.prefab
Assets/OperatorNativeAssets/GameObject/Oak_White_Desktop_Forest.prefab
Assets/OperatorNativeAssets/GameObject/Oak_White_Desktop_Field_4.prefab
Assets/OperatorNativeAssets/GameObject/Oak_White_Desktop_Field_5.prefab
```

The builder uses seed `20260807` for positions and `20260808` for yaw. It
fills a 5 by 10 coverage grid with rejection sampling, then fills remaining
slots. A trunk clears the footpath by 2.50 m and player spawns by 3.70 m.
Crowns can overlap. Trunks and colliders cannot block the path or spawn
pockets.

Current authored counts are:

| Object | Count | Rule |
| --- | ---: | --- |
| Direct bushes | 118 | Native barberry and juniper. Scale down only, 60 to 92 percent. |
| Ground-cover clumps | 3,600 | Native `Grass 3`. Scale 0.36 to 0.62. |
| Ground-cover batches | 72 | Six columns by twelve rows. Preserve material identity. |
| Small rocks | 20 | Complete Beach Boulder LOD0 at small scale. |
| Boulders | 14 | Complete Beach Boulder and Huge Layered Boulder. |
| Sandbag walls | 3 | Complete native straight and curved meshes. |
| Perimeter trees | 180 | Render buffer only. |
| Perimeter bushes | 156 | Render buffer only. Scale down 58 to 90 percent. |

Selected rock and boulder assets are:

```text
Assets/OperatorNativeAssets/Mesh/Aset_nature_rock_M_wdpmegm_00_LOD0.asset
Assets/OperatorNativeAssets/Material/Beach Boulder_wdpmegm.mat
Assets/OperatorNativeAssets/Mesh/Aset_rock_rough_XL_ujomfhrfa_LOD0.asset
Assets/OperatorNativeAssets/Material/Huge Layered Boulder_ujomfhrfa.mat
```

Selected sandbag meshes are `SM_Sandbags_Straight_01.asset`,
`SM_Sandbags_Curved_01.asset`, and `SM_Sandbags_Curved_02.asset`. The
builder samples mesh center and four bounds corners after yaw. It rejects a
ground span over 0.08 m and embeds the lowest mesh point by 0.04 m. It does
not flatten a terrain pad.

## 11. Slope-safe tree grounding

A constant world Y is invalid. A center-only terrain sample is also invalid
for a broad oak on a cross-slope.

The builder adds this renderer-free child to every complete tree:

```text
NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH
```

For a pine, the contact is the center terrain sample. For a broad oak,
`FindCompleteTreeSurfaceContact` selects LOD0 trunk submeshes, limits points
to the lower main stem, clamps root radius to 0.60 through 2.00 m, samples
root vertices and two 16-direction rings, and uses the lowest valid contact.

The datum is:

```text
trunkMinimumY + referenceSpan * (1 / 6) + oakBias
```

`oakBias` is 0.25 m for `Oak_White_Desktop_*` and zero for pines. At least
75 percent of the rendered tree must remain above terrain. Maximum correction
is 12 m.

After final `TerrainData` bind, the companion uses the stored datum X/Z:

```csharp
float groundY = terrain.SampleHeight(trunkGroundDatum.position)
              + terrain.transform.position.y;
float correction = groundY - trunkGroundDatum.position.y;
treeRoot.position += Vector3.up * correction;
```

Do not sample `treeRoot.position`. That regression lifted cross-slope oaks.
Run `Operator Ukrainian Forest/Capture One Sixth Tree Grounding QA`, inspect
the steepest trees from the downhill side, and repeat in a player-height game
camera.

## 12. Markers and gameplay layout

The scene must contain:

```text
MAP_ID_community.ukrainian-forest.ukrainian-forest
SPAWN_SET_<manifest-spawnSet>
```

PVE layout is:

```text
north player area: Z <= 15
south enemy area: Z >= 80
240 ordinary PVE_EnemySpawn_ candidates in a deterministic jittered 20x12 field
minimum pre-A* planar separation = 2.0 m (current deterministic result: 2.485 m)
4 HVT positions
manifest minEnemies = 10
manifest maxEnemies = 60
absolute framework/schema cap = 100
```

Keep HVT positions separate from ordinary population capacity. The builder
and emitted-scene verifier must reject the wrong ordinary count, duplicate or
unexpected names, non-grounded transforms, insufficient footprint coverage,
or any ordinary pair below 2.0 m. The runtime companion repeats uniqueness and
spacing validation after live A* snapping because node snapping can collapse
otherwise safe authored points.

PVP layout is:

```text
10 PVP_Team1_ markers in the north
10 PVP_Team2_ markers in the south
native Team 1 value = 1
native Team 2 value = 2
```

`infiltrations[].mapPositionX/Y` positions a two-dimensional briefing icon.
Scene marker transforms position three-dimensional actors. Do not mix these
coordinate systems.

## 13. Boundaries and navigation

The collision-only walls are:

```text
COL_Boundary_West
COL_Boundary_East
COL_Boundary_South
COL_Boundary_North
```

They are 60 m high and sit outside the playable band. Disable donor-map
boundaries and bullet redirectors.

The companion creates one grid graph:

```text
name = MOD_UkrainianForest_RuntimeNavigation
dimensions = 70 by 140 nodes
nodeSize = 1.00 m
center = (0, -2, 48)
```

The graph covers the playable wall, not the terrain apron or render buffer.
Every PVE marker must be in bounds, at least 2 m from a boundary, near sampled
terrain, and on a walkable graph node.

## 14. Exact pine runtime repair

Use these compiled shaders:

```text
Pine_Needle -> Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff
pine_bark -> Shader Graphs/SeedMesh_Tree_Bark
Trunk_pine_var4 -> Shader Graphs/SeedMesh_Tree_Bark
```

For bark slots, copy textures to properties the shader reads:

```csharp
CopyMaterialTexture(source, destination,
    "_MainTex", "_BaseColorMap", "_BaseMap", "_MainTex");
CopyMaterialTexture(source, destination,
    "_NormalMap", "_NormalMap", "_BumpMap", "Normal_vegetation");
CopyMaterialTexture(source, destination,
    "_MaskMap", "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
```

The correct shader and property mapping removed white trunks. The exact
hashed state removed the glossy result:

| Property | `pine_bark` | `Trunk_pine_var4` |
| --- | ---: | ---: |
| `Vector1_DDCDCAD2` | `1` | `0` |
| `Vector1_16F2F1E4` | `0.186` | `0` |
| `Vector1_813F3AD6` | `-1` | `0` |
| `_Wetness_sm` | `0` | `0` |
| `_Vertex_AO_sm` | `0` | `0` |
| `_cutoff` | `0.25` | `0.25` |

Use `_Color` values `(1,.9103774,.9103774,1)` for `pine_bark` and
`(.8867924,.8575115,.8575115,1)` for `Trunk_pine_var4`.

`SeedMesh_Tree_Bark` does not declare `_Smoothness`,
`_SmoothnessRemapMin`, `_SmoothnessRemapMax`, or `_BaseColor`. Writing
these generic names does nothing. `Pine_Needle` stays alpha-cutout,
double-sided, render queue 2450, and cutoff 0.6.

## 15. Vanilla-like day lighting

The accepted comparable source is installed `PVP Woods Warehouse` content in
`sharedassets11.assets`:

| Record | Path ID | Exact value |
| --- | ---: | --- |
| `Nice Sun` GameObject | `5150` | Static light owner. |
| Transform | `14228` | quaternion `(0.115319036,0.019461127,0.118037127,0.986098409)`. |
| Light | `41512` | 30,000 lux, 5,500 K, bounce 5. |
| `Global Volume Profile 1` | `198` | Wooded-map post-process owner. |

The source elevation is about 12.88 degrees. The day Volume uses:

| Override | Active values |
| --- | --- |
| Exposure path `190` | AutomaticHistogram, CenterWeighted, fixed 10, compensation 0, limits 8.5 to 11, adaptation 0.5/0.5. |
| Bloom path `196` | quality 3, threshold 0.9, intensity 0.03, scatter 0.893. |
| Lens flare path `186` | intensity 0.5, streak intensity 1.55, length 0.022, orientation 0, chromatic aberration 0.6. |
| Tonemapping path `191` | External, full ACES false, exact AgX Powerful LUT. |
| Color adjustments path `187` | post exposure -0.3, contrast 30, hue 0, saturation -15. |
| White balance path `197` | temperature -3.6, tint -8.6. |
| Lift/gamma/gain path `192` | lift W .00827304, gamma W -.09100296, gain W .09100296. |
| HD shadow path `202` | maximum distance 125. |

The rejected donor used 52,241.375 lux, 6,727 K, bloom 0.359, and lens flare
1. It made the sun blinding. Reproduce the complete comparable-map light and
Volume contract. Do not adjust only lux.

Bundle assets are:

```text
Assets/Maps/UkrainianForest/Lighting/UkrainianForest_Day.json
Assets/OperatorNativeAssets/Texture3D/PVPMap_AgX_Powerful_LUT.asset
```

The LUT is 32 by 32 by 32 RGBAHalf, or 262,144 bytes. Keep the 0200 night
branch separate from the day profile.

## 16. Framework and companion order

Modded Operations reconstructs the declared terrain first. The companion
waits until `Terrain`, `TerrainCollider`, and one shared non-null
`TerrainData` exist. `ProcessStandalonePackageScene` then runs:

```text
RepairBundleMaterials
-> ForcePlayableFoliageHighestDetail
-> AlignStandaloneAuthoredTreesToTerrain
-> RepairNativeTerrainMaterials
-> Physics.SyncTransforms
-> EnsureStandaloneNavigationGraph
-> publish current Forest scene references
-> ground an invalid early player root if required
-> LogStandaloneWorldContract
```

The older donor-overlay route remains as rejected forensic history. The
active companion does not open Cerberus, start an operation, create generic
players, or spawn generic AI. Modded Operations owns those actions.

## 17. Build and validate both bundles

Run:

```text
Operator Ukrainian Forest/Build Current Manual Layout
```

The builder uses `BuildAssetBundleOptions.StrictMode` and
`BuildTarget.StandaloneWindows64`. It creates:

```csharp
new AssetBundleBuild
{
    assetBundleName = "operator_ukrainian_forest",
    assetNames = dependencyAssets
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

Outputs are:

```text
<UNITY_PROJECT>/Builds/operator_ukrainian_forest
<UNITY_PROJECT>/Builds/operator_ukrainian_forest_scene
```

The dependency bundle must return zero `GetAllScenePaths` entries. The scene
bundle must return exactly the declared scene path.

Run:

```text
Operator Ukrainian Forest/Verify Built Bundle Terrain Contract
Operator Ukrainian Forest/Verify Built Standalone Scene Contract
```

Then run:

```powershell
python .\tools\validate_ukrainian_forest_bundle.py
```

Require terrain payloads and layers, identity markers, PVE/PVP markers,
full-crown pine count and slots, zero legacy bare pines, PVP Woods lighting
identity, and manifest file closure.

## 18. Manifest and briefing image

Edit:

```text
source/operator_map_packages/community.ukrainian-forest/operator-map-package.json
```

It declares:

```text
content/operator_ukrainian_forest
content/operator_ukrainian_forest_scene
media/ukraine_forest_preview.jpg
lighting/AgX_Powerful_RGBAHalf_32.bytes
```

After any change, calculate:

```powershell
$item = Get-Item -LiteralPath '<FILE>'
$hash = Get-FileHash -Algorithm SHA256 -LiteralPath $item.FullName
$item.Length
$hash.Hash.ToLowerInvariant()
```

Update `files[].bytes`, `files[].sha256`, and package version. To change the
briefing image, replace the JPEG or PNG, update `previewImage` if the name
changed, close its length and hash, and restart the game. The same verified
image appears in preparation, fullscreen, and infiltration views. The end
user cannot browse to an arbitrary local picture from the laptop.

## 19. Build companion and stage archive

Run:

```powershell
dotnet build .\source\runtime\OperatorUkrainianForest.csproj `
  -c Release `
  -p:OperatorGameDir='<OPERATOR_INSTALL>' `
  -p:OperatorModdedOperationsDll='<MODDED_OPERATIONS_DLL>'
```

Require zero warnings and errors. Stage this drag-and-drop root:

```text
BepInEx/
  plugins/OperatorUkrainianForest/OperatorUkrainianForest.dll
  OperatorMods/community.ukrainian-forest/
    operator-map-package.json
    content/operator_ukrainian_forest
    content/operator_ukrainian_forest_scene
    media/ukraine_forest_preview.jpg
    lighting/AgX_Powerful_RGBAHalf_32.bytes
```

Do not add another top-level folder. The end user extracts this root into
`<OPERATOR_INSTALL>`. Install Modded Operations separately or use a clearly
named combined convenience archive.

## 20. Full live acceptance

In a fresh process:

1. Start PVE at 1100 with one physical Confirm.
2. Verify exact scene, player position, camera, input, and movement.
3. Inspect steep pine and oak contacts at player height.
4. Inspect lower and upper pine needles.
5. Reject white, flat, wet, or glossy pine surfaces.
6. Face sun and shade. Compare exposure and flare with vanilla wooded maps.
7. Verify the briefing selector at 10 and 100, then prove exactly 100 grounded
   ordinary enemies on live A* without truncation.
8. Verify reciprocal direct bullet damage.
9. Leave to the armory. Verify grounded position and movement.
10. Launch again. Reject under-map spawn and `MAP LOADED !BUG!` loops.
11. Test alive restart and Mission Failed restart separately.
12. Test 0200 white-phosphor NVG and soft readable ambient light.
13. Test PVP with host and remote client. Verify Team 1 north, Team 2 south,
    bullet damage, death, score, round respawn, and operation end.

The 240-marker Unity layout is only an offline capacity candidate. Do not call
the 100-enemy setting supported until the exact-100 run also passes frame-time,
memory, completion/extraction, restart, and teardown checks.

Keep tested DLL, bundle, manifest, and archive hashes with the evidence.

## 21. Diagnose by owner

| Failure | First owner to inspect |
| --- | --- |
| Package absent | Core schema, path, byte, and hash validation. |
| Preview wrong | Package image closure, then Modded Operations binding. |
| First Confirm does nothing | Modded Operations captured laptop and prefetch handoff. |
| Flat plane or under-map player | Manifest terrain data and framework reconstruction. |
| Tree floats or sinks | Builder datum and companion final-terrain grounding. |
| Pine is white | Exact shader and resident property mapping. |
| Pine is glossy | Hashed SeedMesh state, mask, AO, and wetness. |
| Sun is blinding | PVP Woods sun and complete Volume profile. |
| AI outside wall | Scene markers and graph bounds. |
| Grenades work but bullets do not | Framework shipped `RaidManager.ServerSpawnAI(false)` route. |
| Teams use the same side | Team marker names and one-based arrays. |
| Restart loops | Framework Mirror ID teardown. |
| Armory player floats | Framework identity-conditional global restoration. |

Use `PROVEN-STATIC`, `PROVEN-RUNTIME`, `SUPPORTED`, and `REJECTED-LIVE`
exactly. A compile does not prove rendering. Non-null texture fields do not
prove the player-camera result. One peer does not prove PVP.
