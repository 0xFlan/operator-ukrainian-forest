# Build, validate, package, and install

## Prepare the Unity project

1. Use Unity `6000.3.8f1`.
2. Put the builder under `Assets/Editor`.
3. Import only authorized game assets.
4. Preserve required `.meta` GUIDs.
5. Resolve all scripts before you open and save an authorized prefab.
6. Keep the source scene and prefab inactive objects that runtime needs.

## Build the map

Run `Operator Ukrainian Forest/Build Current Manual Layout`. The output
directory is `<UNITY_PROJECT>/Builds`. Require both
`operator_ukrainian_forest` and `operator_ukrainian_forest_scene`.

Run the terrain and scene contract menu validators. Then run the Python
validator from this repository. Record bundle byte counts and SHA-256.

## Update the manifest

Edit
`source/operator_map_packages/community.ukrainian-forest/operator-map-package.json`.
Update `version` and every changed `files[]` identity. Do not update the hash
without the byte count. Do not update the manifest without copying the exact
new payload.

## Build the companion

```powershell
dotnet build .\source\runtime\OperatorUkrainianForest.csproj `
  -c Release `
  -p:OperatorGameDir='<OPERATOR_INSTALL>' `
  -p:OperatorModdedOperationsDll='<MODDED_OPERATIONS_DLL>'
```

Require zero warnings and zero errors.

## Stage the Nexus archive

Create this archive root:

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

An end user extracts this root into `<OPERATOR_INSTALL>`. Do not add a private
absolute path to the archive.

## Deploy a test candidate

Close OPERATOR. Back up the installed framework DLL, companion DLL, manifest,
and bundles. Copy the staged files. Hash the installed files. Compare them
with the staged files and archives. Start the game only after all hashes
match.

## Live matrix

Test first and second launches at 1100 and 0200. Test single Confirm, player
spawn, movement, armory return, KIA restart, briefing selections at 10 and
100, exact-100 grounded PVE capacity without truncation, reciprocal firearm
damage, completion/extraction, restart retention, teardown, PVP team sides,
pine materials, tree contacts, frame time, memory, and log errors.


## First-time build order

A new maintainer must use this order:

1. Build and install Operator Mod API Core.
2. Build and install Modded Operations.
3. Create the Unity `6000.3.8f1` project.
4. Import authorized native assets with their `.meta` files.
5. Run the targeted pine import and asset audits.
6. Run `Build Current Manual Layout`.
7. Run both Unity bundle validators.
8. Run the Python validator.
9. Copy the exact emitted bundles into the package stage.
10. Recompute every changed byte length and SHA-256.
11. Build the Forest companion.
12. Create the drag-and-drop archive.
13. Verify stage, archive, and installed hashes while the game is closed.
14. Run the full physical lifecycle matrix.

Do not update the manifest from an output directory and then package a
different copy of a bundle.

## Exact build outputs

The Unity build must produce:

```text
<UNITY_PROJECT>/Builds/operator_ukrainian_forest
<UNITY_PROJECT>/Builds/operator_ukrainian_forest_scene
<UNITY_PROJECT>/Builds/operator_ukrainian_forest.build.txt
```

The companion build output is:

```text
source/runtime/bin/Release/OperatorUkrainianForest.dll
```

Record bytes and SHA-256 for all three release payloads before staging.

## Batch-mode note

The menu command is the authoritative entry point because it performs layout,
payload, scene, bundle, and note generation as one transaction. If you expose
a batch wrapper, the wrapper must call the same static builder member. It must
not duplicate part of the builder in a shell script.

## Installation verification

After copy, run `Get-FileHash` on each installed file. Compare it with the
stage. Also open the installed manifest and confirm that its file list matches
the installed bundle, preview, and LUT. A correct archive hash does not prove
that an old installed DLL was replaced.

The complete beginner procedure is
[Reproduce Ukrainian Forest from zero](reproduce-ukrainian-forest-from-zero.md).
