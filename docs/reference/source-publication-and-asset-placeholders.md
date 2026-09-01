# Source publication and asset placeholders

## Complete mod source

The repository publishes the complete readable Forest companion and authoring
logic:

```text
source/runtime/OperatorUkrainianForestPlugin.cs
source/runtime/NativeAssetBundleLoader.cs
source/runtime/OperatorUkrainianForest.csproj
source/runtime_bundle_project/Assets/Editor/BuildHillyUkrainianForestBundle.cs
source/runtime_bundle_project/Assets/Editor/ImportTargetedNativePineAssets.cs
source/runtime_bundle_project/Assets/Editor/ValidateDoorV2Prefab.cs
tools/validate_ukrainian_forest_bundle.py
tools/audit_pvp_map_volume_profile.py
```

The release DLL and bundles are products of these files and authorized local
asset inputs. No Forest behavior is intentionally hidden in a DLL-only source
drop.

The Unity source project also publishes `Packages/manifest.json`,
`Packages/packages-lock.json`, `ProjectSettings/ProjectVersion.txt`, and
`ProjectSettings/EditorBuildSettings.asset`. These files pin Unity
`6000.3.8f1`, the package graph, and the AssetBundle-pipeline setting. Unity
MCP was an authoring-control tool. The built map has no MCP runtime dependency.

## Decompiled release companion

`decompiled/release-0.4.19` is ILSpy `10.1.1.8388` output from the exact
298,496-byte companion DLL with SHA-256
`85FC1478A8E04FDA37CB2CBAD08D26231F3C4ECABD6A5F19899484948A763E74`.
It is verification evidence for the compiled release. It is not the edit
source. The previous `0.4.17`, `0.4.16`, and `0.4.15` snapshots are in
`decompiled/archive`. Regenerate
the current snapshot after every final companion rebuild.

## Installed-game research

The companion depends on current-build installed shader and asset contracts.
The documentation publishes exact owner files, path IDs, material names,
shader compiled names, property values, scene object names, and runtime source
members. It does not label an AssetRipper reconstruction as original game
source.

For pine reconstruction, start with:

```text
sharedassets21.assets path 11 -> Pine_Needle
sharedassets21.assets path 7  -> pine_bark
sharedassets21.assets path 14 -> Trunk_pine_var4
globalgamemanagers.assets path 242 -> translucent alpha-cutout shader
globalgamemanagers.assets path 237 -> SeedMesh tree-bark shader
```

For day lighting, start with `sharedassets11.assets` paths `5150`, `14228`,
`41512`, and Volume-profile path `198`. The map manifest selects the named
`native-outdoor-v1` contract. Modded Operations `0.3.30`, not the map
companion, applies that process-global Volume. This ownership prevents two
plugins from racing to replace exposure, tonemapping, bloom, and lens flare.

## Omitted asset placeholders

The repository contains these placeholder manifests:

```text
source/runtime_bundle_project/Assets/OperatorNativeAssets/README-ASSET-PLACEHOLDER.md
source/runtime_bundle_project/Assets/Maps/UkrainianForest/README-ASSET-PLACEHOLDER.md
source/operator_map_packages/community.ukrainian-forest/content/README-ASSET-PLACEHOLDER.md
source/operator_map_packages/community.ukrainian-forest/media/README-ASSET-PLACEHOLDER.md
source/operator_map_packages/community.ukrainian-forest/lighting/README-ASSET-PLACEHOLDER.md
```

The placeholders use labels such as:

```text
[AUTHORIZED PREFAB ASSET]
[AUTHORIZED TEXTURE SET]
[DEPENDENCY ASSETBUNDLE]
[SCENE ASSETBUNDLE]
[PREVIEW IMAGE]
[RGBAHALF 32x32x32 LUT BYTES]
```

The native-input placeholder gives every direct active prefab, mesh, material,
terrain texture, targeted-pine source file, LUT, and door-research path. The
map-output placeholder gives every principal generated asset, all three
TerrainLayers, all six generated terrain textures, the 72 ground-cover mesh
name range, and both AssetBundle names. These are path contracts, not examples.
If a prefab refers to more files by GUID, its full transitive mesh, material,
texture, and `.meta` closure is also required at the serialized paths.

A placeholder is documentation. Do not rename it to the expected binary name.
The builder and package validator must fail until the real authorized input is
present.

## Why binary assets are omitted from Git history

Large bundles make normal Git review and clone operations unreliable. Some
inputs are OPERATOR-owned or third-party content. The source tree therefore
records exact expected paths and contracts. Authorized compiled release
payloads belong on a GitHub Release or Nexus file page.

Do not put a fake zero-byte bundle in the package. Core will reject its byte
length and SHA-256. Do not put a placeholder image into a release manifest.

## Reproduction chain

A maintainer performs:

```text
supply authorized local assets at documented Unity paths
-> run targeted import and structural validation
-> build deterministic prefab, scene, payloads, and bundles
-> run Unity and Python validators
-> compute bundle bytes and SHA-256
-> update manifest and package version
-> build companion from published source
-> stage drag-and-drop archive
-> verify stage/archive/install hashes
-> run physical acceptance
```

Read
`docs/guides/reproduce-ukrainian-forest-from-zero.md` for every step.

## Publication audit

Before push:

1. Run a PII scan for account names, private drives, private screenshots, and
   log paths.
2. Confirm that ignored `bin` and `obj` outputs are not tracked.
3. Confirm that omitted assets are represented by placeholder documentation.
4. Confirm that the manifest does not claim placeholder files.
5. Confirm that every source file required to build the mod is tracked.
6. Confirm that native evidence cites owner file and path ID.
7. Confirm that release binaries are attached to a release, not normal Git
   history, unless repository policy explicitly permits the small mod DLL.
8. Confirm that the decompiled snapshot identifies the final DLL hash and tool
   version.
