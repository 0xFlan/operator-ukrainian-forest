# OPERATOR: Ukrainian Forest

This repository contains the original source and technical record for the
Ukrainian Forest standalone map companion. The map uses OPERATOR: Modded
Operations for Cerberus presentation, verified package loading, player flow,
PVE, PVP, restart, and teardown.

Related public projects:

- [Required OPERATOR: Modded Operations framework](https://github.com/0xFlan/operator-modded-operations)
- [OPERATOR map-modding guide and reusable skill](https://github.com/0xFlan/operator-map-modding-guide)

The repository source tree does not store the 630 MB dependency bundle as a
normal Git blob. Authorized release archives belong on the GitHub Releases
page. Supply authorized source assets in a local Unity project when you rebuild
the bundle. Read the [technical BIBLE](UKRAINIAN_FOREST_TECHNICAL_BIBLE.md)
before you build.

## Pinned source state

| Component | Version |
| --- | --- |
| Forest companion | `0.4.23` (BepInEx and MelonLoader variants) |
| Map package manifest | `0.3.25` |
| Required Modded Operations | `0.3.33` |
| Required Operator Mod API | `0.2.0-alpha.7` |
| Unity authoring version | `6000.3.8f1` |

The tree-grounding method has player-camera acceptance. Live testing rejected
pine-material companions `0.4.11`, `0.4.12`, and `0.4.13`. Read-only
comparison with the installed vanilla prefab proved that the opaque bark slots
use `Shader Graphs/SeedMesh_Tree_Bark`, not `Shader Graphs/BotD_Graph_Lit`.
Companion `0.4.14` proved the shader and texture mapping and removed the white
surface failure. Live testing rejected its generic smoothness audit and its
over-bright PVP-map daylight transplant. Companion `0.4.15` uses the actual
hashed `SeedMesh_Tree_Bark` controls. Modded Operations `0.3.30` applies the
installed `PVP Woods Warehouse` `native-outdoor-v1` daylight contract selected
by the map manifest. Local live testing accepts textured non-glossy trunks,
green alpha-cutout foliage, the day profile, unload, repeat launch, player
grounding, and 02:00 white-phosphor NVG behavior. Companion `0.4.19` also
restores the exact 183 authored native barberry sight blockers: 79 direct and
104 perimeter. The other 91 bushes are Junipers that do not contain the
native blocker child. Manifest `0.3.21` contains the Forest-only
`dense-forest-balanced-v1` PVE profile: 45 m detection,
90-degree FOV, preserved native weapon range, 38 m delayed native wander,
communications on, and counter-suppression off. Two complete first-launch and
restart runtime windows accept 12 and 10 native bots,
positive native search delays, movement, movement toward insertion, and
authored foliage sight obstruction. The Forest companion also creates the
vanilla co-located `AstarPath` and enabled `RVOSimulator` services required by
the shipped `FollowerEntity` movement child. Package `0.3.21` also places the
single locked PVE extraction trigger over the northern Team 1/PVE insertion.
After the native live-AI population reaches zero, the player returns north,
uses the 15-second shipped extraction timer, sees the exact current-build ATAK
exfil marker, and receives the shipped Mission Successful After Action Report.
The current package exposes a private 10-through-60 briefing range and authors
240 deterministic, terrain-grounded ordinary enemy candidates with at least
2 m planar separation. The companion repeats uniqueness and spacing checks
after live A* snapping. Sixty is an opt-in native-AI stress setting; offline
capacity checks are not a promise of identical end-user performance.

For exact framework generations, companion `0.4.23` is validation-only: it
prepares and validates Forest terrain, materials, collision, navigation, and
markers, then publishes readiness. Modded Operations `0.3.33` is the sole
owner of peer agreement, runtime game mode, player placement, enemy-count
selection, native AI population, completion, Restart, and teardown. The legacy
companion runtime path is explicitly bypassed for that exact generation, so it
cannot duplicate players, AI, or networking. The 10..60 selector exists only
on the private modded-PVE operation clone and does not modify Tier 1, vanilla
operation arrays/ranges, or PVP.
Read
[Forest PVE AI geometry, sight, and search profile](docs/gameplay/forest-pve-ai-geometry-and-sight.md)
and
[PVE completion, exfil, and ATAK](docs/gameplay/pve-completion-exfil-and-atak.md)
and
[current status](docs/evidence/current-status.md) before release.

## Repository map

| Path | Purpose |
| --- | --- |
| `source/runtime` | Shared source for isolated BepInEx and MelonLoader companions. |
| `decompiled` | Hash-pinned decompiler snapshots of release DLLs. |
| `packaging` | Drag-and-drop release-layout placeholders. |
| `source/runtime_bundle_project/Assets/Editor` | Exact Unity authoring and validation tools. |
| `source/operator_map_packages` | Manifest without private payload files. |
| `schemas/operator-map-package-v2.schema.json` | Exact closed schema used by manifest `0.3.25`. |
| `tools/validate_ukrainian_forest_bundle.py` | Emitted-bundle and source validator. |
| `docs` | Exact construction, asset, runtime, and test procedures. |

Start with
[Reproduce Ukrainian Forest from zero](docs/guides/reproduce-ukrainian-forest-from-zero.md)
if you have no prior Unity or OPERATOR modding experience. It identifies the
exact source assets, path IDs, bundle names, authoring constants, runtime
members, serialized material values, lighting donor records, build commands,
and full operation acceptance sequence.

The repository publishes complete mod and authoring source. Large or
authorized binary inputs are represented by explicit placeholder manifests.
Read
[Source publication and asset placeholders](docs/reference/source-publication-and-asset-placeholders.md).
The [decompiled release snapshot](decompiled/README.md) verifies the current
compiled companion surface. The
[package placeholder](packaging/README-PACKAGE-PLACEHOLDER.md) specifies the
exact Nexus and GitHub Release archive layout.

## Build the companion

```powershell
dotnet build .\source\runtime\OperatorUkrainianForest.csproj `
  -c Release `
  -p:OperatorLoader=BepInEx `
  -p:OperatorGameDir='<OPERATOR_INSTALL>' `
  -p:OperatorModdedOperationsDll='<MODDED_OPERATIONS_DLL>'

dotnet build .\source\runtime\OperatorUkrainianForest.csproj `
  -c Release `
  -p:OperatorLoader=MelonLoader `
  -p:OperatorGameDir='<OPERATOR_INSTALL>' `
  -p:OperatorModdedOperationsDll='<MODDED_OPERATIONS_MELONLOADER_DLL>'
```

## Nexus install layout

The standalone Forest archive must extract directly into
`<OPERATOR_INSTALL>`:

```text
<OPERATOR_INSTALL>/
  BepInEx/
    plugins/
      OperatorUkrainianForest/
        OperatorUkrainianForest.dll
  Mods/
    OperatorUkrainianForest.MelonLoader.dll
  OperatorMods/
    community.ukrainian-forest/
      operator-map-package.json
      content/operator_ukrainian_forest
      content/operator_ukrainian_forest_scene
      media/ukraine_forest_preview.jpg
      lighting/AgX_Powerful_RGBAHalf_32.bytes
```

One dual-loader archive may contain both entries, but only the matching active
loader executes its companion. Never activate BepInEx and MelonLoader in the
same install. The `OperatorMods` package is shared by either loader.

Install OPERATOR: Modded Operations separately, or use a complete convenience
archive that contains both products.

## Legal boundary

The maintainer reports direct community-modding and publication support from
the OPERATOR lead developer and technical director for this process and these
mod files. The MIT License covers original code and documentation. It does not
relicense OPERATOR, Unity, BepInEx, MelonLoader, Mirror, A* Pathfinding Project, or third-
party content. Release assets must stay inside that stated authorization.
