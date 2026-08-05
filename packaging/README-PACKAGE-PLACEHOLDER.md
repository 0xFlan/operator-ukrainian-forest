# Drag-and-drop package placeholders

The Git repository stores source, scripts, and placeholder manifests. A
release workflow stages this install-root-relative tree:

```text
<OPERATOR_INSTALL>/
  BepInEx/
    plugins/
      OperatorUkrainianForest/
        [COMPANION DLL] OperatorUkrainianForest.dll
    OperatorMods/
      community.ukrainian-forest/
        operator-map-package.json
        content/
          [DEPENDENCY ASSETBUNDLE] operator_ukrainian_forest
          [SCENE ASSETBUNDLE] operator_ukrainian_forest_scene
        media/
          [PREVIEW IMAGE] ukraine_forest_preview.jpg
        lighting/
          [RGBAHALF 32x32x32 LUT BYTES] AgX_Powerful_RGBAHalf_32.bytes
```

The two AssetBundles contain the built map objects. Their authorized authoring
inputs are represented under `source/runtime_bundle_project/Assets` by labels
such as `[PREFAB ASSET]`, `[TEXTURE SET]`, and `[TERRAIN DATA]`.

Do not put bracketed placeholder files in a release ZIP. Rebuild the two
bundles, compute their final byte lengths and SHA-256 values, update
`operator-map-package.json`, stage the exact files, and verify every staged
file and ZIP entry before publication.
