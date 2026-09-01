using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the hilly Ukrainian forest map from the selected, locally extracted
/// OPERATOR assets.  Keeping the complete prefabs and their native texture
/// dependencies in the bundle avoids the fragile post-PVP source-scene stream
/// that previously left players with invisible foliage and flat fallback tint.
/// </summary>
public static class BuildHillyUkrainianForestBundle
{
    private const string PrefabPath = "Assets/Maps/UkrainianForest/UkrainianForestMap.prefab";
    private const string MeshPath = "Assets/Maps/UkrainianForest/Meshes/UkrainianForest_Hills.asset";
    private const string ExteriorMeshPath = "Assets/Maps/UkrainianForest/Meshes/UkrainianForest_ExteriorBuffer.asset";
    private const string DirtPatchMeshPath = "Assets/Maps/UkrainianForest/Meshes/UkrainianForest_DirtPatches.asset";
    private const string RockPatchMeshPath = "Assets/Maps/UkrainianForest/Meshes/UkrainianForest_RockPatches.asset";
    private const string TerrainDataPath = "Assets/Maps/UkrainianForest/Terrain/UkrainianForest_HillyTerrainData.asset";
    private const string TerrainLayerDirectory = "Assets/Maps/UkrainianForest/Terrain/Layers";
    // TerrainData is a binary native asset and Unity's AssetBundle output can
    // omit its loadable object even when its path appears in the container.
    // Carry these exact, linear payload textures so the player runtime can
    // recreate the same TerrainData before it transfers a player spawn.
    private const string TerrainRuntimePayloadDirectory = "Assets/Maps/UkrainianForest/Terrain/RuntimePayload";
    private const string TerrainHeightPayloadPath = TerrainRuntimePayloadDirectory + "/UkrainianForest_ExpandedHeight_RG16.png";
    private const string TerrainWeightsPayloadPath = TerrainRuntimePayloadDirectory + "/UkrainianForest_ExpandedSurfaceWeights_RGB.png";
    // These are shipped OPERATOR mask maps, not generated black/white
    // placeholders.  Terrain's InTerra shader reads their ORM/height
    // channels to keep grass and soil rough while preserving native blending.
    private const string ForestTerrainGrassMaskFileName = "GrassGreen_qheqG2_MaskMap.png";
    private const string ForestTerrainDirtMaskFileName = "Aset_rock_granite_M_rgAsy_MaskMap.png";
    private const string ForestTerrainRockMaskFileName = "Aset_rock_granite_M_rgAsy_MaskMap.png";
    private const string MaterialDirectory = "Assets/Maps/UkrainianForest/Materials";
    private const string RuntimeSafeMaterialDirectory = MaterialDirectory + "/RuntimeSafeNative";
    private const string TextureDirectory = "Assets/Maps/UkrainianForest/Textures";
    private const string NativeAssetRoot = "Assets/OperatorNativeAssets";
    // Exact 32^3 RGBAHalf external-tonemap LUT read from the installed PVP
    // map's VolumeProfile (`AgX - Powerful`, sharedassets3 path 1776). The
    // raw payload is retained as a binary source record; this builder turns
    // it into a native Unity Texture3D asset for the forest bundle.
    private const string PvpMapTonemapLutRawPath = NativeAssetRoot + "/Texture3D/AgX_Powerful_RGBAHalf_32.bytes";
    private const string PvpMapTonemapLutAssetPath = NativeAssetRoot + "/Texture3D/PVPMap_AgX_Powerful_LUT.asset";
    private const int PvpMapTonemapLutDimension = 32;
    private const int PvpMapTonemapLutByteCount = PvpMapTonemapLutDimension * PvpMapTonemapLutDimension * PvpMapTonemapLutDimension * 8;
    private const string NativeMaterialLibraryName = "NATIVE_MATERIAL_LIBRARY";
    private const string OutputDirectory = "Builds";
    private const string BundleName = "operator_ukrainian_forest";
    private const string StandaloneSceneBundleName = "operator_ukrainian_forest_scene";
    private const string StandaloneSceneDirectory = "Assets/Maps/UkrainianForest/Scenes";
    private const string StandaloneScenePath = StandaloneSceneDirectory + "/UkrainianForest.unity";
    private const string LightingDirectory = "Assets/Maps/UkrainianForest/Lighting";
    private const string DayLightingProfilePayloadPath = LightingDirectory + "/UkrainianForest_Day.json";
    private const string StandaloneMapId = "community.ukrainian-forest.ukrainian-forest";

    // Measured from the shipped PVP Office floor grid: 17 columns by 24 rows
    // of 2m tiles. Preserve its 34m width and double only its 48m length.
    private const float OfficePvpWidth = 34f;
    private const float OfficePvpLength = 48f;
    private const float MapWidth = OfficePvpWidth;
    private const float MapLength = OfficePvpLength * 2f;
    // The original Office-derived combat route remains 34m x 96m.  It now
    // sits inside an additional, collision-bearing foothill band so players
    // can climb partway up the boundary hills before meeting the map limit.
    // The remaining outer ring stays render-only, preserving a dense forest
    // horizon beyond the invisible boundary rather than exposing blank sky.
    private const float TraversableFoothillMarginX = 18f;
    private const float TraversableFoothillMarginZ = 22f;
    private const float TraversableTerrainMinX = -MapWidth * 0.5f - TraversableFoothillMarginX;
    private const float TraversableTerrainMaxX = MapWidth * 0.5f + TraversableFoothillMarginX;
    private const float TraversableTerrainMinZ = -TraversableFoothillMarginZ;
    private const float TraversableTerrainMaxZ = MapLength + TraversableFoothillMarginZ;
    private const float TraversableTerrainWidth = TraversableTerrainMaxX - TraversableTerrainMinX;
    private const float TraversableTerrainLength = TraversableTerrainMaxZ - TraversableTerrainMinZ;
    // AI/HVT roots need clearance from the inner faces of the invisible
    // physics/bullet wall.  The same value is mirrored by the exact-scene
    // runtime companion before it exposes markers to the generic operation
    // adapter.  A navigation graph covering scenery beyond this wall is not a
    // valid substitute for this containment contract.
    private const float PveMarkerBoundaryClearance = 2f;
    // The briefing may request at most 100 ordinary enemies. Keep a much
    // larger deterministic candidate pool so the live A* gate can reject
    // obstructed/off-graph points without silently lowering that request.
    private const int PveEnemySelectableMinimum = 10;
    private const int PveEnemySelectableMaximum = 60;
    private const int PveEnemyMarkerColumns = 20;
    private const int PveEnemyMarkerRows = 12;
    private const int PveEnemyMarkerCandidateCount =
        PveEnemyMarkerColumns * PveEnemyMarkerRows;
    private const float PveEnemyMarkerMinimumPlanarSeparation = 2f;
    private const float PveMarkerGroundOffset = 0.03f;
    // The map owns only the physical extraction placement. Modded Operations
    // turns this inactive contract marker into the shipped ExfilZone on its
    // network-owned StandardPVE bootstrap. The collider values are copied
    // exactly from the current-build level16 RaidManager exfil prefab.
    private const string PveExfilMarkerName = "PVE_ExfilZone_00";
    private const float PveExfilX = 0f;
    // The extraction trigger covers the same northern Team 1/PVE insertion
    // area authored by Team1 at z=7 and Team1_Backup at z=12. It stays locked
    // until the shipped RaidManager observes GameManager.allAI.Count == 0.
    private const float PveExfilZ = 7f;
    private const float PveExfilCenterX = 1.3259258f;
    private const float PveExfilCenterY = 2.066852f;
    private const float PveExfilCenterZ = 1.6703243f;
    private const float PveExfilSizeX = 25.236944f;
    private const float PveExfilSizeY = 7.376298f;
    private const float PveExfilSizeZ = 15.531027f;
    private const float PveExtractionSeconds = 15f;
    // Keep the player-facing wall at the 70m x 140m foothill boundary, but
    // continue the same native TerrainLayers behind it before the distant
    // render-only landscape begins.  That hides the otherwise visible
    // Terrain-to-mesh material handoff at the edge of play.
    private const float TerrainVisualApronX = 12f;
    private const float TerrainVisualApronZ = 14f;
    private const float NativeTerrainMinX = TraversableTerrainMinX - TerrainVisualApronX;
    private const float NativeTerrainMaxX = TraversableTerrainMaxX + TerrainVisualApronX;
    private const float NativeTerrainMinZ = TraversableTerrainMinZ - TerrainVisualApronZ;
    private const float NativeTerrainMaxZ = TraversableTerrainMaxZ + TerrainVisualApronZ;
    private const float NativeTerrainWidth = NativeTerrainMaxX - NativeTerrainMinX;
    private const float NativeTerrainLength = NativeTerrainMaxZ - NativeTerrainMinZ;
    // Preserve sub-quarter-metre height detail after extending the visual
    // TerrainData footprint.  This remains the contract consumed by
    // OPERATOR's TerrainBRGRegisterer.
    private const int TerrainHeightmapResolution = 1025;
    private const int TerrainAlphamapResolution = 1024;
    private const int TerrainDetailResolution = 512;
    private const int TerrainDetailResolutionPerPatch = 16;
    private const int TerrainFallbackXSegments = 376;
    private const int TerrainFallbackZSegments = 672;
    private const float TerrainHeightBaseY = -2f;
    private const float TerrainHeightRange = 32f;
    // Match the shipped outdoor Terrain quality contract. Terrain foliage is
    // disabled here, so these do not lower or replace any direct LOD0 grass,
    // tree, bush, rock, or prop representation.
    private const float TerrainHeightmapPixelError = 5f;
    private const float TerrainBasemapDistance = 1000f;
    private const float TerrainTreeDistance = 5000f;
    private const float TerrainTreeBillboardDistance = 50f;
    private const float TerrainDetailObjectDistance = 200f;
    // The render-only horizon starts beyond the native-terrain apron, leaving
    // a further forested visual buffer outside the gameplay wall.
    private const float ExteriorPaddingX = 56f;
    private const float ExteriorPaddingZ = 66f;
    private const int ExteriorTerrainXSegments = 292;
    private const int ExteriorTerrainZSegments = 456;
    // A complete LOD0 oak is 16-21m across in the extracted game data. Keep a
    // mixed canopy across the full 70m x 140m collision volume, including the
    // outer foothill edges.  The count is intentionally lower than a uniform
    // lawn of trees; rejection sampling keeps trunks clear while the wide
    // footprint prevents the old empty-edge silhouette.
    private const int DirectTreeCount = 96;
    private const float TreePlayableMarginX = 3.0f;
    private const float TreePlayableMarginZ = 3.0f;
    private const int TreeCoverageColumns = 5;
    private const int TreeCoverageRows = 10;
    private const int DirectBushCount = 118;
    // Bush placement cycles through two Barberry prefabs and one Juniper.
    // Only the original Barberry prefabs ship a dormant AI Collider child.
    private const int DirectBarberryVisionBlockerCount = 79;
    // Grass 3 is a 1.22m-tall clump at prefab scale.  Use many smaller
    // instances rather than a few player-height clumps so the floor reads as
    // short forest grass without obstructing first-person movement.
    private const int DirectGroundCoverCount = 3600;
    // Build-time spatial mesh batches preserve the native Grass 3 mesh,
    // material, UVs, vertex colors, and authored transforms while reducing
    // thousands of individual renderer submissions to small culling cells.
    // The cells are intentionally modest so the forest keeps useful spatial
    // culling instead of becoming one giant always-visible mesh.
    private const int GroundCoverBatchColumns = 6;
    private const int GroundCoverBatchRows = 12;
    private const string GroundCoverBatchDirectory = "Assets/Maps/UkrainianForest/Meshes/GroundCoverBatches";
    // Use fewer, complete small boulders rather than the old open granite
    // fragment mesh. This preserves visible 3D stone cover while reducing the
    // number of high-detail hard-surface renderers in the playable area.
    private const int DirectRockCount = 20;
    private const int DirectBoulderCount = 14;
    // Only naturally level sandbag positions are kept. Floating cover or a
    // visibly flattened terrain shelf is worse than slightly less cover, so
    // the builder validates the actual selected mesh footprint before placing
    // a wall directly on the authored hillside.
    private const int DirectSandbagCount = 3;
    private const float SandbagMaximumGroundSpan = 0.08f;
    private const float SandbagRootEmbedMeters = 0.04f;
    private const float FootpathHalfWidth = 1.35f;
    private const float TreeRootFootpathClearance = 2.50f;
    private const float TreeRootSpawnClearance = 3.70f;
    // Source pivots, whole-renderer minima, and hidden collider bottoms are not
    // trunk-grounding contracts. Compute the vertical bounds of only the LOD0
    // bark/trunk submeshes after final yaw and scale. The terrain must cross
    // the trunk at one sixth of that rendered trunk height, which leaves its
    // upper five sixths above the sampled slope. Store the exact datum as a renderer-free
    // child so the IL2CPP runtime never needs to read mesh vertex data.
    private const string CompleteTreeTrunkGroundDatumName =
        "NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH";
    private const string LegacyCompleteTreeTrunkGroundDatumName =
        "NATIVE_TRUNK_GROUND_DATUM_25_PERCENT";
    private const float CompleteTreeBuriedTrunkFraction = 1f / 6f;
    // Low root meshes and foliage cards can extend below the trunk minimum.
    // The trunk uses the exact five-sixths rule; this separate whole-renderer
    // gate only rejects a structurally over-buried complete tree.
    private const float CompleteTreeMinimumAboveGroundFraction = 0.75f;
    // The oak bark submesh includes the full spreading branch structure. Its
    // highest bark vertex is not the top of the main stem, so one sixth of the
    // full bark-submesh height buries several metres of visible oak. Use the
    // shipped oak's oriented main-stem capsule only as a length reference;
    // the actual ground datum still starts from the rendered LOD0 bark minimum.
    private const string BroadCrownOakNameToken = "Oak_White_Desktop_";
    private const float BroadCrownOakMinimumMainStemHeight = 4f;
    private const float BroadCrownOakMaximumMainStemHeight = 10f;
    // The physical 2026-08-04 player-camera test showed that the capsule-based
    // one-sixth oak rule leaves some spreading root geometry slightly above a
    // hill. Keep the small family bias, then place the datum at the lowest
    // sampled terrain contact across the lower LOD0 root footprint. A single
    // centre sample cannot represent a wide tree on a cross-slope. The narrow
    // pine rule already passes grounding visually and must not inherit this.
    private const float BroadCrownOakAdditionalTerrainEmbed = 0.25f;
    private const float BroadCrownOakMinimumRootContactRadius = 0.60f;
    private const float BroadCrownOakMaximumRootContactRadius = 2.00f;
    private const float HardCoverSpawnClearance = 3.25f;
    // Boulder roots are not tree trunks and both verified LOD0 variants have
    // compact collision hulls at their authored scale. A 3.8m center spacing
    // keeps them clear of a spawn, tree, sandbag, or another boulder without
    // forcing the dense forest to lose all of its natural stone cover.
    private const float BoulderMinimumPropClearance = 3.80f;
    private const float BoulderSpawnClearance = 3.80f;
    private const int PerimeterTreeCount = 180;
    private const int PerimeterBushCount = 156;
    private const int PerimeterBarberryVisionBlockerCount = 104;
    private const int ExpectedNativeVegetationVisionBlockerCount =
        DirectBarberryVisionBlockerCount + PerimeterBarberryVisionBlockerCount;
    // Bushes intentionally vary downward from their source prefab scale. A
    // multiplier never reaches 1, so this baseline and the editor utility
    // cannot enlarge a bush beyond the full-size instance the user already
    // had in the map.
    private const float DirectBushMinimumRelativeScale = 0.60f;
    private const float DirectBushMaximumRelativeScale = 0.92f;
    private const float PerimeterBushMinimumRelativeScale = 0.58f;
    private const float PerimeterBushMaximumRelativeScale = 0.90f;
    // PVP Office also ships a separate FFA controller with 24 `spawn` nodes.
    // Those are independent from the two ten-slot team spawn lists, so the
    // replacement map needs a one-for-one grounded marker set as well.
    private const int FfaSpawnCount = 24;
    private const int TeamSpawnCountPerSide = 10;
    private const float PvePlayerSideMaximumZ = 15f;
    private const float PveEnemySideMinimumZ = 80f;
    private static readonly int[] FfaSpawnIndices =
    {
        0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11,
        12, 13, 14, 15, 16, 17, 18, 19, 22, 23, 24, 25
    };
    // Woodland pockets replace the old two-column lane starts.  They are
    // irregular by design, but each remains clear of a mature trunk and the
    // narrow continuous footpath can still connect the two team clearings.
    private static readonly Vector2[] FfaSpawnRootPositions =
    {
        new Vector2(-11.82f, 17.23f), new Vector2(1.07f, 17.09f),
        new Vector2(-11.31f, 20.82f), new Vector2(-1.11f, 23.83f),
        new Vector2(4.70f, 30.31f), new Vector2(1.14f, 27.93f),
        new Vector2(7.94f, 34.24f), new Vector2(-0.12f, 32.61f),
        new Vector2(-0.87f, 37.77f), new Vector2(-6.35f, 38.40f),
        new Vector2(3.34f, 46.23f), new Vector2(7.08f, 45.06f),
        new Vector2(-8.42f, 49.07f), new Vector2(-0.01f, 52.43f),
        new Vector2(3.13f, 57.70f), new Vector2(6.38f, 54.78f),
        new Vector2(-3.32f, 60.24f), new Vector2(-5.16f, 63.66f),
        new Vector2(4.52f, 68.55f), new Vector2(-0.17f, 65.36f),
        new Vector2(0.00f, 73.85f), new Vector2(8.40f, 71.32f),
        new Vector2(2.89f, 78.54f), new Vector2(8.91f, 79.17f)
    };
    private static readonly Vector2[] TeamSpawnClusterCenters =
    {
        new Vector2(0f, 7f), new Vector2(-7f, 12f),
        new Vector2(0f, MapLength - 7f), new Vector2(7f, MapLength - 12f)
    };
    private static readonly Vector2[] TeamSpawnOffsets =
    {
        new Vector2(0f, 0f), new Vector2(-2.6f, 1.2f), new Vector2(2.6f, 1.2f),
        new Vector2(-1.8f, -1.6f), new Vector2(1.8f, -1.6f)
    };
    // Preserve the source game's full native texture detail in the playable
    // forest. The selected OPERATOR source maps top out at 4K; keep that
    // native ceiling rather than inheriting the 1K Standalone override that
    // AssetRipper's imported metadata carries by default.
    private const int RuntimeTextureMaxSize = 4096;
    // These settings deliberately favor visual fidelity over bundle size. The
    // game can still apply a player's global graphics setting, but this map
    // never pre-downsamples its own albedo, normal, mask, or terrain maps.
    private const int RuntimeTextureCompressionQuality = 100;
    private const int RuntimeTextureAnisoLevel = 16;
    private const string PineNeedleBaseColorFileName = "Pine_leaves_4K.png";
    private const float PineNeedleAlphaCoverageReference = 0.6f;
    private static readonly string[] PineRawMaterialStatePaths =
    {
        NativeAssetRoot + "/UkrainianPineCandidate/Source/Pine_Needle.raw.yaml",
        NativeAssetRoot + "/UkrainianPineCandidate/Source/pine_bark.raw.yaml",
        NativeAssetRoot + "/UkrainianPineCandidate/Source/Trunk_pine_var4.raw.yaml"
    };
    // Player-camera QA rejected the transported legacy pine_004 family: its
    // branch-card silhouette reads as a bare trunk in normal play even though
    // static mesh/material closure passes. Use the already-audited complete
    // native Pine_var10/11 LOD0 prefabs instead. Each carries a dense 23k-ish
    // vertex crown, three native submeshes/materials, and trunk collision.
    private const string FullCrownPine10PrefabPath = NativeAssetRoot + "/UkrainianPineCandidate/Prefabs/Pine_var10_LOD0.prefab";
    private const string FullCrownPine11PrefabPath = NativeAssetRoot + "/UkrainianPineCandidate/Prefabs/Pine_var11_LOD0.prefab";
    private static readonly string[] FullResolutionNativeTreePrefabPaths =
    {
        FullCrownPine10PrefabPath,
        NativeAssetRoot + "/GameObject/Oak_White_Desktop_Forest.prefab",
        FullCrownPine11PrefabPath,
        NativeAssetRoot + "/GameObject/Oak_White_Desktop_Field_4.prefab",
        NativeAssetRoot + "/GameObject/Oak_White_Desktop_Forest.prefab",
        NativeAssetRoot + "/GameObject/Oak_White_Desktop_Field_5.prefab"
    };
    // Cycle through every complete tree family present in this bundle so the
    // random root field is a real mixed forest instead of one repeated mesh.
    private static readonly string[] PlayableTreePrefabPaths = CreatePlayableTreePrefabPaths();
    // Preserve the three exact Pine_var10/11 material identities in the
    // inactive runtime library. The visible renderers use portable Standard
    // proxies in the external bundle, while the OPERATOR runtime binds these
    // names to the resident pine needle/bark shader contracts.
    private static readonly string[] AdditionalNativeMaterialPaths =
    {
        NativeAssetRoot + "/UkrainianPineCandidate/Materials/Pine_Needle.mat",
        NativeAssetRoot + "/UkrainianPineCandidate/Materials/pine_bark.mat",
        NativeAssetRoot + "/UkrainianPineCandidate/Materials/Trunk_pine_var4.mat"
    };
    private static readonly Vector2[] PlayableTreeRootPositions = CreatePlayableTreeRootPositions();
    private static readonly float[] PlayableTreeYawOffsets = CreatePlayableTreeYawOffsets();
    private static readonly string[] BushPrefabPaths =
    {
        NativeAssetRoot + "/GameObject/Bush_Barberry_Desktop_2.prefab",
        NativeAssetRoot + "/GameObject/Bush_Barberry_Desktop_3.prefab",
        NativeAssetRoot + "/GameObject/Juniper_Bush_01_Var4_baked_single.prefab"
    };
    private sealed class NativeBoulderVariant
    {
        public readonly string MeshPath;
        public readonly string MaterialPath;
        public readonly float MinimumScale;
        public readonly float MaximumScale;
        public readonly float EmbedMeters;

        public NativeBoulderVariant(string meshPath, string materialPath, float minimumScale, float maximumScale, float embedMeters)
        {
            MeshPath = meshPath;
            MaterialPath = materialPath;
            MinimumScale = minimumScale;
            MaximumScale = maximumScale;
            EmbedMeters = embedMeters;
        }
    }

    private sealed class GroundCoverBatchGroup
    {
        public readonly List<CombineInstance> Instances = new List<CombineInstance>();
        public Material Material;
        public int Column;
        public int Row;
    }

    private sealed class TreeGroundingRequest
    {
        public readonly GameObject Instance;
        public readonly float SurfaceY;

        public TreeGroundingRequest(GameObject instance, float surfaceY)
        {
            Instance = instance;
            SurfaceY = surfaceY;
        }
    }

    private sealed class NativeSandbagVariant
    {
        public readonly string Name;
        public readonly string MeshPath;
        public readonly Bounds SupportBounds;

        public NativeSandbagVariant(string name, string meshPath, Bounds supportBounds)
        {
            Name = name;
            MeshPath = meshPath;
            SupportBounds = supportBounds;
        }
    }

    private sealed class NativeSandbagPlacement
    {
        public readonly Vector2 Position;
        public readonly float Yaw;
        public readonly string VariantName;
        public readonly Bounds SupportBounds;

        public NativeSandbagPlacement(float x, float z, float yaw, string variantName, Bounds supportBounds)
        {
            Position = new Vector2(x, z);
            Yaw = yaw;
            VariantName = variantName;
            SupportBounds = supportBounds;
        }
    }

    // All three entries are complete native LOD0 sandbag meshes using the
    // same audited OPERATOR sandbag material.  Their bounds differ, so every
    // grounding/collider calculation below reads Mesh.bounds rather than
    // assuming the straight-wall footprint for a curved wall.
    private static readonly NativeSandbagVariant[] CompleteNativeSandbagVariants =
    {
        new NativeSandbagVariant(
            "Straight",
            NativeAssetRoot + "/Mesh/SM_Sandbags_Straight_01.asset",
            new Bounds(new Vector3(0f, 0.505261f, -0.1406635f), new Vector3(3.347828f, 1.06969606f, 0.651137f))),
        new NativeSandbagVariant(
            "Curved01",
            NativeAssetRoot + "/Mesh/SM_Sandbags_Curved_01.asset",
            new Bounds(new Vector3(0.16158003f, 0.49275753f, 0.204691f), new Vector3(2.5982618f, 1.069695f, 1.310352f))),
        new NativeSandbagVariant(
            "Curved02",
            NativeAssetRoot + "/Mesh/SM_Sandbags_Curved_02.asset",
            new Bounds(new Vector3(0.11505252f, 0.51634f, 0f), new Vector3(3.485321f, 1.137016f, 1.89265f)))
    };

    // These requests are selected from the deterministic forest pass, then
    // resolved to the nearest naturally level location that clears complete
    // tree roots, all 44 spawns, the narrow footpath, and other hard cover.
    // Their yaw is the prior deployed side-wall convention plus the requested
    // 90-degree turn and a small deterministic variation. No terrain support
    // pad is generated under a wall.
    private static readonly NativeSandbagPlacement[] RandomizedSandbagPlacements =
    {
        new NativeSandbagPlacement(13.00f, 16.00f, 18f, "Straight", CompleteNativeSandbagVariants[0].SupportBounds),
        new NativeSandbagPlacement(-6.00f, 26.25f, 165f, "Curved01", CompleteNativeSandbagVariants[1].SupportBounds),
        new NativeSandbagPlacement(11.00f, 42.00f, 345f, "Curved02", CompleteNativeSandbagVariants[2].SupportBounds)
    };

    // Each entry is a visually verified, complete native LOD0 boulder with
    // its matching HDRP material family. The wc0medv beach rock was removed
    // after isolated three-angle review exposed its bright lower-pad artifact;
    // retaining it would make a bad asset appear grounded only from a wide
    // gameplay view. Do not substitute Aset_rock_granite here: that medium
    // prop was the previous open/incomplete boulder source.
    private static readonly NativeBoulderVariant[] CompleteNativeBoulderVariants =
    {
        new NativeBoulderVariant(
            NativeAssetRoot + "/Mesh/Aset_nature_rock_M_wdpmegm_00_LOD0.asset",
            NativeAssetRoot + "/Material/Beach Boulder_wdpmegm.mat",
            1.60f, 2.70f, 0.10f),
        new NativeBoulderVariant(
            NativeAssetRoot + "/Mesh/Aset_rock_rough_XL_ujomfhrfa_LOD0.asset",
            NativeAssetRoot + "/Material/Huge Layered Boulder_ujomfhrfa.mat",
            0.28f, 0.44f, 0.12f)
    };

    // The medium granite mesh previously used for scattered rocks is open on
    // sides that are visible in a player-height view. Reuse the audited,
    // closed beach-boulder family at a smaller source scale instead of trying
    // to hide the incomplete mesh with material or culling changes.
    private static readonly NativeBoulderVariant CompleteNativeSmallRockVariant =
        new NativeBoulderVariant(
            NativeAssetRoot + "/Mesh/Aset_nature_rock_M_wdpmegm_00_LOD0.asset",
            NativeAssetRoot + "/Material/Beach Boulder_wdpmegm.mat",
            0.58f, 1.08f, 0.06f);

    [MenuItem("Operator Ukrainian Forest/Build Hilly Native Forest Bundle")]
    public static void Build()
    {
        Directory.CreateDirectory("Assets/Maps/UkrainianForest");
        Directory.CreateDirectory("Assets/Maps/UkrainianForest/Meshes");
        Directory.CreateDirectory("Assets/Maps/UkrainianForest/Terrain");
        Directory.CreateDirectory(TerrainLayerDirectory);
        Directory.CreateDirectory(TerrainRuntimePayloadDirectory);
        Directory.CreateDirectory(MaterialDirectory);
        Directory.CreateDirectory(TextureDirectory);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var root = new GameObject("UkrainianForestMap");
        // Unity TerrainData is the authoritative collision/surface data. The
        // hidden mesh is a strictly inert visual safety net: runtime enables
        // it only if the installed InTerra terrain shader is unavailable,
        // preventing a white/blank ground regression while native terrain
        // rehydration is being verified against the live game.
        var terrainFallbackMesh = CreateOrReplaceTerrainFallbackMesh();
        var terrainTextures = CreateOrReplaceNativeTerrainTextures();
        var terrainFallbackMaterial = CreateOrReplaceTerrainBlendMaterial(terrainTextures.BaseColor, terrainTextures.Normal);
        var terrainData = CreateOrReplaceNativeTerrainData();
        CreateOrReplaceRuntimeTerrainPayloads(terrainData);
        var terrainTemplate = RequireNativeTerrainTemplateMaterial();
        var exteriorMesh = CreateOrReplaceExteriorTerrainMesh();
        var exteriorTextures = CreateOrReplaceExteriorTerrainTextures();
        var exteriorMaterial = CreateOrReplaceTerrainBlendMaterial(
            exteriorTextures.BaseColor,
            exteriorTextures.Normal,
            "ForestTerrain_ExteriorNativeBlend");
        AddHillyGround(root.transform, terrainData, terrainTemplate, terrainFallbackMesh, terrainFallbackMaterial);
        AddExteriorTerrain(root.transform, exteriorMesh, exteriorMaterial);
        AddInvisibleBoundary(root.transform);
        AddDirectNativeFoliage(root.transform);
        AddExteriorNativeFoliage(root.transform);
        AddSpawnCluster(root.transform, "Team1", 0f, 7f, 0f);
        AddSpawnCluster(root.transform, "Team1_Backup", -7f, 12f, 8f);
        AddSpawnCluster(root.transform, "Team2", 0f, MapLength - 7f, 180f);
        AddSpawnCluster(root.transform, "Team2_Backup", 7f, MapLength - 12f, 188f);
        AddFfaSpawnMarkers(root.transform);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        if (prefab == null)
            throw new InvalidOperationException("Could not save Ukrainian forest prefab: " + PrefabPath);

        BuildBundleFromExistingPrefab(prefab, DirectTreeCount, DirectBushCount);
    }

    /// <summary>
    /// Packages the manually edited prefab without regenerating its terrain or
    /// placement transforms. Use this after moving or drag-dropping complete
    /// native prefabs in Unity.
    /// </summary>
    [MenuItem("Operator Ukrainian Forest/Build Current Manual Layout")]
    public static void BuildCurrentManualLayout()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
            throw new InvalidOperationException("Manual forest layout prefab is missing: " + PrefabPath);

        if (prefab.transform.Find("NATIVE_Ground_HillyTerrain") == null)
            throw new InvalidOperationException("Manual forest layout has no NATIVE_Ground_HillyTerrain TerrainData root.");

        var manualTerrain = prefab.transform.Find("NATIVE_Ground_HillyTerrain").GetComponent<Terrain>();
        if (manualTerrain == null || manualTerrain.terrainData == null)
            throw new InvalidOperationException("Manual forest layout has no readable TerrainData to package for runtime reconstruction.");
        CreateOrReplaceRuntimeTerrainPayloads(manualTerrain.terrainData);

        var direct = prefab.transform.Find("NATIVE_DIRECT_FOLIAGE");
        if (direct != null)
        {
            var trees = CountDirectNativePrefabs(direct, trees: true);
            var bushes = CountDirectNativePrefabs(direct, trees: false);
            if (trees == 0)
                throw new InvalidOperationException("Direct native forest layout has no full tree prefabs.");
            BuildBundleFromExistingPrefab(prefab, trees, bushes);
            return;
        }

        var slots = prefab.transform.Find("NATIVE_FOREST_SLOTS");
        if (slots == null)
            throw new InvalidOperationException("Manual forest layout has neither NATIVE_DIRECT_FOLIAGE nor NATIVE_FOREST_SLOTS.");
        var treeSlots = CountSlots(slots, "NATIVE_TREE_SLOT_");
        var understorySlots = CountSlots(slots, "NATIVE_UNDERSTORY_SLOT_");
        if (treeSlots == 0)
            throw new InvalidOperationException("Manual forest layout has no tree placement slots.");
        BuildBundleFromExistingPrefab(prefab, treeSlots, understorySlots);
    }

    /// <summary>
    /// Preserves the current manual layout and changes only complete-tree Y
    /// placement. Narrow pines sample the authored surface at the trunk
    /// center. Broad-crown oaks find the lowest terrain contact across a
    /// bounded LOD0 lower-root footprint, which prevents a cross-slope root
    /// gap. Exterior trees use the same rule against the deterministic
    /// foothill surface. The method then rebuilds both bundles.
    /// </summary>
    [MenuItem("Operator Ukrainian Forest/Re-ground Existing Trees To One Sixth And Build")]
    public static void RegroundExistingTreesToOneSixthAndBuild()
    {
        var prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (prefabRoot == null)
            throw new InvalidOperationException("Manual forest layout prefab is missing: " + PrefabPath);

        try
        {
            var terrainRoot = prefabRoot.transform.Find("NATIVE_Ground_HillyTerrain");
            var terrain = terrainRoot == null ? null : terrainRoot.GetComponent<Terrain>();
            if (terrain == null || terrain.terrainData == null)
                throw new InvalidOperationException("Manual forest layout has no readable TerrainData for tree grounding.");

            var directRoot = prefabRoot.transform.Find("NATIVE_DIRECT_FOLIAGE");
            var perimeterRoot = prefabRoot.transform.Find("NATIVE_PERIMETER_FOREST");
            if (directRoot == null || perimeterRoot == null)
                throw new InvalidOperationException("Manual forest layout is missing its playable or exterior foliage root.");

            var playableTrees = directRoot.Cast<Transform>()
                .Where(child => child != null && child.name.StartsWith("NATIVE_TREE_", StringComparison.Ordinal))
                .ToArray();
            var perimeterTrees = perimeterRoot.Cast<Transform>()
                .Where(child => child != null && child.name.StartsWith("NATIVE_PERIMETER_TREE_", StringComparison.Ordinal))
                .ToArray();
            if (playableTrees.Length != DirectTreeCount || perimeterTrees.Length != PerimeterTreeCount)
            {
                throw new InvalidOperationException(
                    "Tree grounding migration requires the complete authored tree set. playable=" +
                    playableTrees.Length + ", perimeter=" + perimeterTrees.Length + ".");
            }

            Physics.SyncTransforms();
            foreach (var tree in playableTrees)
            {
                var centerSurfaceY = terrain.SampleHeight(tree.position) + terrain.transform.position.y;
                var surfaceContact = FindCompleteTreeSurfaceContact(
                    tree.gameObject,
                    centerSurfaceY,
                    point => terrain.SampleHeight(point) + terrain.transform.position.y);
                AlignCompleteTreeRootContactToSurface(tree.gameObject, surfaceContact);
            }
            foreach (var tree in perimeterTrees)
            {
                var local = prefabRoot.transform.InverseTransformPoint(tree.position);
                var localSurface = new Vector3(local.x, HeightAtExterior(local.x, local.z), local.z);
                var centerSurfaceY = prefabRoot.transform.TransformPoint(localSurface).y;
                var surfaceContact = FindCompleteTreeSurfaceContact(
                    tree.gameObject,
                    centerSurfaceY,
                    point =>
                    {
                        var sampleLocal = prefabRoot.transform.InverseTransformPoint(point);
                        return prefabRoot.transform.TransformPoint(new Vector3(
                            sampleLocal.x,
                            HeightAtExterior(sampleLocal.x, sampleLocal.z),
                            sampleLocal.z)).y;
                    });
                AlignCompleteTreeRootContactToSurface(tree.gameObject, surfaceContact);
            }
            Physics.SyncTransforms();

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            Debug.Log(
                "Migrated complete tree grounding: narrow pine=center-sampled one sixth of rendered LOD0 trunk; " +
                "broad-crown oak=lowest bounded LOD0 root-footprint contact plus one sixth of native oriented main-stem reference plus " +
                BroadCrownOakAdditionalTerrainEmbed.ToString("F2", CultureInfo.InvariantCulture) +
                "m embed; playable=" + playableTrees.Length + ", perimeter=" + perimeterTrees.Length + ".");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        BuildCurrentManualLayout();
    }

    /// <summary>
    /// Renders the six steepest playable tree contacts from the downhill side.
    /// This is a visual QA gate for root contact, not a replacement for the
    /// in-game player-camera test. The capture uses simple unlit diagnostic
    /// colours so broken source shaders cannot hide the geometry relationship.
    /// </summary>
    [MenuItem("Operator Ukrainian Forest/Capture One Sixth Tree Grounding QA")]
    public static void CaptureOneSixthTreeGroundingVisualQa()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException(
                "Tree grounding visual QA requires a real graphics device. Run Unity batch mode without -nographics.");

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
            throw new InvalidOperationException("Manual forest layout prefab is missing: " + PrefabPath);

        var outputDirectory = Path.GetFullPath("Builds/TreeGroundingQA");
        Directory.CreateDirectory(outputDirectory);
        foreach (var staleCapture in Directory.GetFiles(outputDirectory, "hill_tree_*.png"))
            File.Delete(staleCapture);
        var staleReport = Path.Combine(outputDirectory, "tree-grounding-visual-qa.txt");
        if (File.Exists(staleReport)) File.Delete(staleReport);
        var instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            throw new InvalidOperationException("Could not instantiate the forest prefab for visual tree QA.");

        Material groundMaterial = null;
        Material barkMaterial = null;
        Material foliageMaterial = null;
        GameObject cameraRoot = null;
        RenderTexture renderTarget = null;
        Texture2D snapshot = null;
        try
        {
            var terrainTransform = instance.transform.Find("NATIVE_Ground_HillyTerrain");
            var terrain = terrainTransform == null ? null : terrainTransform.GetComponent<Terrain>();
            var directRoot = instance.transform.Find("NATIVE_DIRECT_FOLIAGE");
            if (terrain == null || terrain.terrainData == null || directRoot == null)
                throw new InvalidOperationException("Forest visual tree QA requires the live TerrainData and direct foliage root.");

            Physics.SyncTransforms();
            var candidates = directRoot.Cast<Transform>()
                .Where(tree => tree != null && tree.name.StartsWith("NATIVE_TREE_", StringComparison.Ordinal))
                .Where(tree => tree.name.IndexOf(BroadCrownOakNameToken, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(tree =>
                {
                    var local = tree.position - terrain.transform.position;
                    var normalizedX = Mathf.Clamp01(local.x / terrain.terrainData.size.x);
                    var normalizedZ = Mathf.Clamp01(local.z / terrain.terrainData.size.z);
                    var surfaceY = terrain.SampleHeight(tree.position) + terrain.transform.position.y;
                    var slope = terrain.terrainData.GetSteepness(normalizedX, normalizedZ);
                    return new { Tree = tree, CenterSurfaceY = surfaceY, Slope = slope, Normal = terrain.terrainData.GetInterpolatedNormal(normalizedX, normalizedZ) };
                })
                .OrderByDescending(candidate => candidate.Slope)
                .Take(6)
                .ToArray();
            if (candidates.Length != 6)
                throw new InvalidOperationException("Forest visual tree QA could not select six playable hill oaks.");

            var shader = Shader.Find("Unlit/Color");
            if (shader == null)
                throw new InvalidOperationException("Unity's Unlit/Color shader is unavailable for visual tree QA.");
            groundMaterial = new Material(shader) { name = "QA_Terrain", color = new Color(0.30f, 0.43f, 0.21f, 1f) };
            barkMaterial = new Material(shader) { name = "QA_Bark", color = new Color(0.29f, 0.16f, 0.075f, 1f) };
            foliageMaterial = new Material(shader) { name = "QA_Foliage", color = new Color(0.10f, 0.30f, 0.11f, 1f) };

            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                if (renderer != null) renderer.enabled = false;
            terrain.enabled = false;

            cameraRoot = new GameObject("QA_TreeGroundingCamera");
            var camera = cameraRoot.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            var qaBackgroundColor = new Color(0.56f, 0.68f, 0.79f, 1f);
            camera.backgroundColor = qaBackgroundColor;
            camera.fieldOfView = 46f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 80f;
            renderTarget = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            renderTarget.Create();
            camera.targetTexture = renderTarget;
            snapshot = new Texture2D(1280, 720, TextureFormat.RGB24, false);

            var report = new List<string>
            {
                "treeGroundingVisualQa=family-aware trunk datum with slope-aware oak root-footprint contact",
                "oakAdditionalTerrainEmbedMeters=" + BroadCrownOakAdditionalTerrainEmbed.ToString("F2", CultureInfo.InvariantCulture),
                "oakRootContactRadiusMeters=" + BroadCrownOakMinimumRootContactRadius.ToString("F2", CultureInfo.InvariantCulture) + ".." + BroadCrownOakMaximumRootContactRadius.ToString("F2", CultureInfo.InvariantCulture),
                "camera=downhill player-height contact view",
                "selection=six steepest playable broad-crown oak positions",
                "graphicsDevice=" + SystemInfo.graphicsDeviceType
            };
            for (var index = 0; index < candidates.Length; index++)
            {
                var candidate = candidates[index];
                var tree = candidate.Tree;
                var datum = tree.Find(CompleteTreeTrunkGroundDatumName);
                if (datum == null)
                    throw new InvalidOperationException("Visual QA tree has no one-sixth trunk datum: " + tree.name);
                var datumSurfaceY = terrain.SampleHeight(datum.position) + terrain.transform.position.y;
                if (Mathf.Abs(datum.position.y - datumSurfaceY) > 0.001f)
                {
                    throw new InvalidOperationException(
                        "Visual QA tree datum is not on its stored root-footprint terrain contact: " + tree.name +
                        ", delta=" + (datum.position.y - datumSurfaceY).ToString("F4", CultureInfo.InvariantCulture) + "m.");
                }
                if (!TryGetCompleteTreeTrunkBounds(tree.gameObject, out var trunkMinimumY, out var trunkMaximumY) ||
                    !TryGetTreeGroundingReferenceSpan(
                        tree.gameObject,
                        trunkMaximumY - trunkMinimumY,
                        out var groundingReferenceSpan,
                        out var groundingReferenceRule))
                {
                    throw new InvalidOperationException(
                        "Visual QA tree has no family-aware grounding span: " + tree.name);
                }

                var treeRenderers = tree.GetComponentsInChildren<Renderer>(true);
                foreach (var renderer in treeRenderers)
                {
                    if (renderer == null) continue;
                    var sourceMaterials = renderer.sharedMaterials;
                    var qaMaterials = new Material[sourceMaterials.Length];
                    for (var materialIndex = 0; materialIndex < qaMaterials.Length; materialIndex++)
                    {
                        qaMaterials[materialIndex] = IsCompleteTreeTrunkMaterial(sourceMaterials[materialIndex])
                            ? barkMaterial
                            : foliageMaterial;
                    }
                    renderer.sharedMaterials = qaMaterials;
                    renderer.enabled = true;
                }
                foreach (var lodGroup in tree.GetComponentsInChildren<LODGroup>(true))
                    if (lodGroup != null) lodGroup.ForceLOD(0);

                var patch = CreateTreeGroundingQaTerrainPatch(terrain, tree.position, 7f, 32, groundMaterial);
                var downhill = new Vector3(candidate.Normal.x, 0f, candidate.Normal.z);
                if (downhill.sqrMagnitude < 0.0001f)
                    downhill = Vector3.back;
                downhill.Normalize();
                var cameraXZ = tree.position + downhill * 5.25f;
                var cameraGroundY = terrain.SampleHeight(cameraXZ) + terrain.transform.position.y;
                camera.transform.position = new Vector3(cameraXZ.x, cameraGroundY + 1.55f, cameraXZ.z);
                camera.transform.LookAt(new Vector3(tree.position.x, candidate.CenterSurfaceY + 0.70f, tree.position.z));

                camera.Render();
                var previousActive = RenderTexture.active;
                RenderTexture.active = renderTarget;
                snapshot.ReadPixels(new Rect(0f, 0f, renderTarget.width, renderTarget.height), 0, 0);
                snapshot.Apply();
                RenderTexture.active = previousActive;
                var background = (Color32)qaBackgroundColor;
                var nonBackgroundPixels = 0;
                foreach (var pixel in snapshot.GetPixels32())
                {
                    if (Mathf.Abs(pixel.r - background.r) > 2 ||
                        Mathf.Abs(pixel.g - background.g) > 2 ||
                        Mathf.Abs(pixel.b - background.b) > 2)
                        nonBackgroundPixels++;
                }
                var minimumVisiblePixels = snapshot.width * snapshot.height / 20;
                if (nonBackgroundPixels < minimumVisiblePixels)
                {
                    throw new InvalidOperationException(
                        "Tree grounding visual QA rendered an empty frame for " + tree.name +
                        ": nonBackgroundPixels=" + nonBackgroundPixels +
                        ", required=" + minimumVisiblePixels + ".");
                }
                var fileName = "hill_tree_" + (index + 1).ToString("00") + "_" +
                    Regex.Replace(tree.name, "[^A-Za-z0-9_.-]", "_") + ".png";
                File.WriteAllBytes(Path.Combine(outputDirectory, fileName), snapshot.EncodeToPNG());
                report.Add(
                    fileName + " | tree=" + tree.name +
                    " | x=" + tree.position.x.ToString("F3", CultureInfo.InvariantCulture) +
                    " | z=" + tree.position.z.ToString("F3", CultureInfo.InvariantCulture) +
                    " | centerSurfaceY=" + candidate.CenterSurfaceY.ToString("F3", CultureInfo.InvariantCulture) +
                    " | datumContactX=" + datum.position.x.ToString("F3", CultureInfo.InvariantCulture) +
                    " | datumContactZ=" + datum.position.z.ToString("F3", CultureInfo.InvariantCulture) +
                    " | datumSurfaceY=" + datumSurfaceY.ToString("F3", CultureInfo.InvariantCulture) +
                    " | slopeCompensation=" + (candidate.CenterSurfaceY - datumSurfaceY).ToString("F3", CultureInfo.InvariantCulture) +
                    " | oneSixthDatumY=" + datum.position.y.ToString("F3", CultureInfo.InvariantCulture) +
                    " | fullRenderedBarkHeight=" +
                    (trunkMaximumY - trunkMinimumY).ToString("F3", CultureInfo.InvariantCulture) +
                    " | groundingReferenceSpan=" +
                    groundingReferenceSpan.ToString("F3", CultureInfo.InvariantCulture) +
                    " | groundingReferenceRule=" + groundingReferenceRule +
                    " | nonBackgroundPixels=" + nonBackgroundPixels +
                    " | slopeDegrees=" + candidate.Slope.ToString("F2", CultureInfo.InvariantCulture));

                UnityEngine.Object.DestroyImmediate(patch);
                foreach (var renderer in treeRenderers)
                    if (renderer != null) renderer.enabled = false;
            }
            File.WriteAllLines(Path.Combine(outputDirectory, "tree-grounding-visual-qa.txt"), report.ToArray());
            Debug.Log("Captured one-sixth hill-tree visual QA: " + outputDirectory);
        }
        finally
        {
            if (cameraRoot != null)
            {
                var camera = cameraRoot.GetComponent<Camera>();
                if (camera != null) camera.targetTexture = null;
            }
            if (snapshot != null) UnityEngine.Object.DestroyImmediate(snapshot);
            if (renderTarget != null) UnityEngine.Object.DestroyImmediate(renderTarget);
            if (cameraRoot != null) UnityEngine.Object.DestroyImmediate(cameraRoot);
            if (groundMaterial != null) UnityEngine.Object.DestroyImmediate(groundMaterial);
            if (barkMaterial != null) UnityEngine.Object.DestroyImmediate(barkMaterial);
            if (foliageMaterial != null) UnityEngine.Object.DestroyImmediate(foliageMaterial);
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }

    private static GameObject CreateTreeGroundingQaTerrainPatch(
        Terrain terrain,
        Vector3 center,
        float radius,
        int segments,
        Material material)
    {
        var root = new GameObject("QA_LocalTerrainPatch");
        var verticesPerSide = segments + 1;
        var vertices = new Vector3[verticesPerSide * verticesPerSide];
        var triangles = new int[segments * segments * 6];
        for (var z = 0; z <= segments; z++)
        {
            for (var x = 0; x <= segments; x++)
            {
                var worldX = center.x - radius + (2f * radius * x / segments);
                var worldZ = center.z - radius + (2f * radius * z / segments);
                var sample = new Vector3(worldX, 0f, worldZ);
                var worldY = terrain.SampleHeight(sample) + terrain.transform.position.y;
                vertices[z * verticesPerSide + x] = new Vector3(worldX, worldY, worldZ);
            }
        }
        var triangleIndex = 0;
        for (var z = 0; z < segments; z++)
        {
            for (var x = 0; x < segments; x++)
            {
                var lowerLeft = z * verticesPerSide + x;
                var upperLeft = (z + 1) * verticesPerSide + x;
                triangles[triangleIndex++] = lowerLeft;
                triangles[triangleIndex++] = upperLeft;
                triangles[triangleIndex++] = lowerLeft + 1;
                triangles[triangleIndex++] = lowerLeft + 1;
                triangles[triangleIndex++] = upperLeft;
                triangles[triangleIndex++] = upperLeft + 1;
            }
        }
        var mesh = new Mesh { name = "QA_LocalTerrainPatchMesh" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        root.AddComponent<MeshRenderer>().sharedMaterial = material;
        return root;
    }

    /// <summary>
    /// Loads the emitted AssetBundle back through the same Unity runtime that
    /// built it and verifies the Terrain/TerrainCollider recovery contract.
    /// Unity serializes TerrainData as a separately addressable binary asset;
    /// the player loader must explicitly bind it after prefab instantiation.
    /// Do not rely on a container listing alone: generic bundle parsers can
    /// misreport TerrainData's binary height/detail payloads. This check is
    /// the gate before a player-side deployment.
    /// </summary>
    [MenuItem("Operator Ukrainian Forest/Verify Built Bundle Terrain Contract")]
    public static void VerifyBuiltBundleTerrainContract()
    {
        var bundlePath = Path.GetFullPath(Path.Combine(OutputDirectory, BundleName));
        var reportPath = bundlePath + ".terrain-verify.txt";
        if (File.Exists(reportPath))
            File.Delete(reportPath);
        if (!File.Exists(bundlePath))
            throw new FileNotFoundException("Built Ukrainian forest AssetBundle is missing.", bundlePath);

        var bundle = AssetBundle.LoadFromFile(bundlePath);
        if (bundle == null)
            throw new InvalidOperationException("Unity could not load the built Ukrainian forest AssetBundle: " + bundlePath);

        GameObject prefab = null;
        GameObject instance = null;
        TerrainData runtimeTerrainData = null;
        try
        {
            prefab = bundle.LoadAsset<GameObject>("UkrainianForestMap");
            if (prefab == null)
            {
                foreach (var candidate in bundle.LoadAllAssets<GameObject>())
                {
                    if (candidate != null && string.Equals(candidate.name, "UkrainianForestMap", StringComparison.Ordinal))
                    {
                        prefab = candidate;
                        break;
                    }
                }
            }
            if (prefab == null)
                throw new InvalidOperationException("Built AssetBundle does not expose the UkrainianForestMap prefab.");

            runtimeTerrainData = CreateRuntimeTerrainDataFromBundle(bundle);

            instance = UnityEngine.Object.Instantiate(prefab);
            var ground = instance.transform.Find("NATIVE_Ground_HillyTerrain");
            if (ground == null)
                throw new InvalidOperationException("Built AssetBundle lost the NATIVE_Ground_HillyTerrain root.");
            // Do not use ?? here. A stripped Unity component can be a live
            // CLR wrapper around a destroyed native object; Unity's == null
            // detects that state whereas the CLR null-coalescing operator
            // does not. This exact distinction is the prior sky-spawn fault.
            var terrain = ground.GetComponent<Terrain>();
            if (terrain == null)
                terrain = ground.gameObject.AddComponent<Terrain>();
            var collider = ground.GetComponent<TerrainCollider>();
            if (collider == null)
                collider = ground.gameObject.AddComponent<TerrainCollider>();

            // The same explicit reconstruction/binding is applied by the
            // BepInEx loader. It prevents a null TerrainData reference from
            // producing the historical white/no-ground spawn regression.
            terrain.terrainData = runtimeTerrainData;
            collider.terrainData = runtimeTerrainData;
            terrain.drawTreesAndFoliage = false;

            var data = terrain.terrainData;
            if (data == null || collider.terrainData != data ||
                Mathf.Abs(data.size.x - NativeTerrainWidth) > 0.01f ||
                Mathf.Abs(data.size.z - NativeTerrainLength) > 0.01f ||
                data.heightmapResolution != TerrainHeightmapResolution ||
                data.alphamapResolution != TerrainAlphamapResolution ||
                data.terrainLayers == null || data.terrainLayers.Length != 3)
            {
                throw new InvalidOperationException(
                    "Built TerrainData contract differs from authored native visual apron: size=" + data.size +
                    ", heightmap=" + data.heightmapResolution + ", alphamap=" + data.alphamapResolution +
                    ", layers=" + (data.terrainLayers == null ? 0 : data.terrainLayers.Length) + ".");
            }
            if (terrain.drawTreesAndFoliage)
                throw new InvalidOperationException("Built terrain unexpectedly enables Unity foliage; OPERATOR TerrainBRGRegisterer must own TerrainData details/trees.");

            var fallback = ground.Find("NATIVE_Ground_HillyTerrain_RenderFallback");
            if (fallback == null || fallback.gameObject.activeSelf || fallback.GetComponent<Collider>() != null)
                throw new InvalidOperationException("Built terrain fallback must remain inactive and non-colliding until an explicit runtime terrain-shader failure.");

            var message =
                "Built Ukrainian forest TerrainData contract verified: size=" + data.size +
                ", heightmap=" + data.heightmapResolution + ", alphamap=" + data.alphamapResolution +
                ", layers=" + data.terrainLayers.Length + ", collider=true, fallbackInactive=true.";
            File.WriteAllText(
                reportPath,
                "status=pass" + Environment.NewLine +
                "dynamicTerrainRebuild=true" + Environment.NewLine +
                "terrainSize=" + data.size.x.ToString("0.###", CultureInfo.InvariantCulture) + "x" +
                data.size.z.ToString("0.###", CultureInfo.InvariantCulture) + Environment.NewLine +
                "playerAccessibleBoundary=" + TraversableTerrainWidth.ToString("0.###", CultureInfo.InvariantCulture) + "x" +
                TraversableTerrainLength.ToString("0.###", CultureInfo.InvariantCulture) + Environment.NewLine +
                "terrainVisualApron=" + TerrainVisualApronX.ToString("0.###", CultureInfo.InvariantCulture) + "x" +
                TerrainVisualApronZ.ToString("0.###", CultureInfo.InvariantCulture) + Environment.NewLine +
                "heightmapResolution=" + data.heightmapResolution + Environment.NewLine +
                "alphamapResolution=" + data.alphamapResolution + Environment.NewLine +
                "terrainLayers=" + data.terrainLayers.Length + Environment.NewLine +
                "terrainCollider=true" + Environment.NewLine +
                "fallbackInactive=true" + Environment.NewLine);
            Debug.Log(message);
        }
        finally
        {
            if (instance != null)
                UnityEngine.Object.DestroyImmediate(instance);
            if (runtimeTerrainData != null)
                UnityEngine.Object.DestroyImmediate(runtimeTerrainData);
            bundle.Unload(false);
        }
    }

    private static TerrainData CreateRuntimeTerrainDataFromBundle(AssetBundle bundle)
    {
        if (bundle == null)
            throw new InvalidOperationException("Cannot reconstruct TerrainData from a null AssetBundle.");
        var heightPayload = RequireBundleTexture(bundle, TerrainHeightPayloadPath);
        var weightsPayload = RequireBundleTexture(bundle, TerrainWeightsPayloadPath);
        if (heightPayload.width != heightPayload.height || heightPayload.width < 2 ||
            weightsPayload.width != weightsPayload.height || weightsPayload.width < 2)
        {
            throw new InvalidOperationException(
                "Runtime terrain payload dimensions are invalid. height=" + heightPayload.width + "x" + heightPayload.height +
                ", weights=" + weightsPayload.width + "x" + weightsPayload.height + ".");
        }

        var terrainData = new TerrainData
        {
            name = "MOD_UkrainianForest_RuntimeTerrainData",
            heightmapResolution = heightPayload.width,
            alphamapResolution = weightsPayload.width,
            baseMapResolution = 2048,
            size = new Vector3(NativeTerrainWidth, TerrainHeightRange, NativeTerrainLength)
        };
        terrainData.SetDetailResolution(TerrainDetailResolution, TerrainDetailResolutionPerPatch);

        var encodedHeights = heightPayload.GetPixels32();
        var heights = new float[heightPayload.height, heightPayload.width];
        for (var z = 0; z < heightPayload.height; z++)
        {
            for (var x = 0; x < heightPayload.width; x++)
            {
                var sample = encodedHeights[z * heightPayload.width + x];
                heights[z, x] = ((sample.r << 8) | sample.g) / 65535f;
            }
        }
        terrainData.SetHeights(0, 0, heights);

        var grass = RequireBundleTexture(bundle, NativeAssetRoot + "/Texture2D/Floor_Grass_BaseColor.png");
        var dirt = RequireBundleTexture(bundle, NativeAssetRoot + "/Texture2D/Dirt_0.png");
        var rock = RequireBundleTexture(bundle, NativeAssetRoot + "/Texture2D/Floor_Rock_Gray_BaseColor.png");
        var grassNormal = RequireBundleTexture(bundle, NativeAssetRoot + "/Texture2D/Floor_Grass_Normal.png");
        var rockNormal = RequireBundleTexture(bundle, NativeAssetRoot + "/Texture2D/Floor_Rock_Gray_Normal.png");
        terrainData.terrainLayers = new[]
        {
            CreateRuntimeTerrainLayer("MOD_UkrainianForest_Grass", grass, grassNormal, RequireReadableNativeTexture(ForestTerrainGrassMaskFileName), new Vector2(4.88f, 5.78f), 0.82f),
            CreateRuntimeTerrainLayer("MOD_UkrainianForest_Dirt", dirt, grassNormal, RequireReadableNativeTexture(ForestTerrainDirtMaskFileName), new Vector2(5.95f, 4.74f), 0.58f),
            CreateRuntimeTerrainLayer("MOD_UkrainianForest_Rock", rock, rockNormal, RequireReadableNativeTexture(ForestTerrainRockMaskFileName), new Vector2(4.25f, 5.21f), 0.86f)
        };

        var encodedWeights = weightsPayload.GetPixels32();
        var alphamaps = new float[weightsPayload.height, weightsPayload.width, 3];
        for (var z = 0; z < weightsPayload.height; z++)
        {
            for (var x = 0; x < weightsPayload.width; x++)
            {
                var sample = encodedWeights[z * weightsPayload.width + x];
                var grassWeight = sample.r / 255f;
                var dirtWeight = sample.g / 255f;
                var rockWeight = sample.b / 255f;
                var sum = grassWeight + dirtWeight + rockWeight;
                if (sum <= 0.00001f)
                {
                    grassWeight = 1f;
                    dirtWeight = 0f;
                    rockWeight = 0f;
                }
                else
                {
                    grassWeight /= sum;
                    dirtWeight /= sum;
                    rockWeight /= sum;
                }
                alphamaps[z, x, 0] = grassWeight;
                alphamaps[z, x, 1] = dirtWeight;
                alphamaps[z, x, 2] = rockWeight;
            }
        }
        terrainData.SetAlphamaps(0, 0, alphamaps);
        terrainData.wavingGrassStrength = 0.12f;
        terrainData.wavingGrassAmount = 0.18f;
        terrainData.wavingGrassSpeed = 0.55f;
        return terrainData;
    }

    private static Texture2D RequireBundleTexture(AssetBundle bundle, string assetPath)
    {
        var texture = bundle.LoadAsset<Texture2D>(assetPath);
        if (texture == null)
            throw new InvalidOperationException("Built AssetBundle is missing required runtime terrain texture: " + assetPath);
        if (!texture.isReadable)
            throw new InvalidOperationException("Built runtime terrain payload texture is not readable: " + assetPath);
        return texture;
    }

    private static TerrainLayer CreateRuntimeTerrainLayer(
        string name,
        Texture2D diffuse,
        Texture2D normal,
        Texture2D mask,
        Vector2 tileSize,
        float normalScale)
    {
        return new TerrainLayer
        {
            name = name,
            diffuseTexture = diffuse,
            normalMapTexture = normal,
            maskMapTexture = mask,
            tileSize = tileSize,
            tileOffset = Vector2.zero,
            normalScale = normalScale,
            metallic = 0f,
            smoothness = 0f
        };
    }

    /// <summary>
    /// Replaces only the generated ground/boundary presentation of an existing
    /// editable map with the expanded TerrainData foothill implementation.
    /// Complete trees, bushes, rocks, sandbags, grass, artist-added roots,
    /// and every spawn marker are left in place. Use this migration instead of
    /// a baseline Build() once an artist has started drag-and-drop placement.
    /// </summary>
    [MenuItem("Operator Ukrainian Forest/Migrate Manual Layout to Expanded Terrain and Build")]
    public static void MigrateCurrentManualLayoutToExpandedTerrainAndBuild()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (root == null)
                throw new InvalidOperationException("Manual forest layout prefab is missing: " + PrefabPath);

            Directory.CreateDirectory("Assets/Maps/UkrainianForest/Terrain");
            Directory.CreateDirectory(TerrainLayerDirectory);
            Directory.CreateDirectory(MaterialDirectory);
            Directory.CreateDirectory(TextureDirectory);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            RemoveImmediateChildrenWithExactNames(
                root.transform,
                "NATIVE_Ground_HillyTerrain",
                "NATIVE_Exterior_ForestedFoothills");
            RemoveImmediateChildrenWithPrefix(root.transform, "COL_Boundary_");

            var fallbackMesh = CreateOrReplaceTerrainFallbackMesh();
            var textures = CreateOrReplaceNativeTerrainTextures();
            var fallbackMaterial = CreateOrReplaceTerrainBlendMaterial(textures.BaseColor, textures.Normal);
            var terrainData = CreateOrReplaceNativeTerrainData();
            CreateOrReplaceRuntimeTerrainPayloads(terrainData);
            var terrainTemplate = RequireNativeTerrainTemplateMaterial();
            var exteriorMesh = CreateOrReplaceExteriorTerrainMesh();
            var exteriorTextures = CreateOrReplaceExteriorTerrainTextures();
            var exteriorMaterial = CreateOrReplaceTerrainBlendMaterial(
                exteriorTextures.BaseColor,
                exteriorTextures.Normal,
                "ForestTerrain_ExteriorNativeBlend");
            AddHillyGround(root.transform, terrainData, terrainTemplate, fallbackMesh, fallbackMaterial);
            AddExteriorTerrain(root.transform, exteriorMesh, exteriorMaterial);
            AddInvisibleBoundary(root.transform);

            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (saved == null)
                throw new InvalidOperationException("Could not save expanded-terrain manual Ukrainian forest prefab.");
            AssetDatabase.SaveAssets();
            Debug.Log(
                "Migrated existing manual forest layout to expanded native TerrainData without regenerating foliage or spawns: " +
                "player boundary=" + TraversableTerrainWidth.ToString("0.0", CultureInfo.InvariantCulture) + "m x " +
                TraversableTerrainLength.ToString("0.0", CultureInfo.InvariantCulture) + "m, native visual terrain=" +
                NativeTerrainWidth.ToString("0.0", CultureInfo.InvariantCulture) + "m x " +
                NativeTerrainLength.ToString("0.0", CultureInfo.InvariantCulture) + "m.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        BuildCurrentManualLayout();
    }

    /// <summary>
    /// Replaces only generated hard-surface props in the current editable
    /// prefab, then packages it. Complete tree/bush roots and every manual
    /// placement transform are preserved verbatim. Use this targeted repair
    /// instead of the baseline Build() after an artist has begun layout work.
    /// </summary>
    [MenuItem("Operator Ukrainian Forest/Repair Boulders and Slope-Safe Sandbags, Then Build Manual Layout")]
    public static void RepairHardSurfacePropsAndBuildCurrentManualLayout()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var direct = root.transform.Find("NATIVE_DIRECT_FOLIAGE");
            if (direct == null)
                throw new InvalidOperationException("Manual forest layout has no NATIVE_DIRECT_FOLIAGE root.");

            // Intentionally scoped to generated hard props. Do not regenerate
            // terrain, trees, bushes, grass, perimeter dressing, spawns, or
            // artist-added assets with a different name.
            RemoveImmediateChildrenWithPrefix(direct, "NATIVE_BOULDER_");
            RemoveImmediateChildrenWithPrefix(direct, "NATIVE_SANDBAG_");

            var occupiedTreeRoots = CollectCompleteTreeRootPositions(direct);
            CollectImmediateRootPositionsWithPrefix(direct, "NATIVE_ROCK_", occupiedTreeRoots);
            var sandbagCount = AddDirectSandbags(direct, occupiedTreeRoots);
            var boulderRandom = new System.Random(20260730);
            var boulderCount = AddDirectBoulders(direct, boulderRandom, occupiedTreeRoots);
            if (boulderCount != DirectBoulderCount || sandbagCount != DirectSandbagCount)
                throw new InvalidOperationException(
                    "Hard-surface repair did not create its required props. boulders=" + boulderCount +
                    ", sandbags=" + sandbagCount + ".");

            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (saved == null)
                throw new InvalidOperationException("Could not save repaired manual Ukrainian forest prefab.");
            AssetDatabase.SaveAssets();
            Debug.Log(
                "Repaired generated hard surfaces without touching manual foliage: boulders=" + boulderCount +
                ", slopeSafeSandbags=" + sandbagCount + ".");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        // Reload and package only after the targeted prefab save completes.
        BuildCurrentManualLayout();
    }

    /// <summary>
    /// Replaces only this map's generated direct dressing and spawn markers
    /// with the dense-central-forest layout.  Artist-dragged roots without a
    /// NATIVE_* generated name remain untouched.  TerrainData and its visual
    /// fallback are rebuilt together because the old broad-road flattening is
    /// no longer part of the collision contract.
    /// </summary>
    [MenuItem("Operator Ukrainian Forest/Densify Central Native Forest and Randomize Sandbag Cover, Then Build")]
    public static void DensifyCentralForestAndBuildCurrentManualLayout()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (root == null)
                throw new InvalidOperationException("Manual forest layout prefab is missing: " + PrefabPath);

            Directory.CreateDirectory("Assets/Maps/UkrainianForest/Terrain");
            Directory.CreateDirectory(TerrainLayerDirectory);
            Directory.CreateDirectory(MaterialDirectory);
            Directory.CreateDirectory(TextureDirectory);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            RebuildGeneratedGroundAndBoundary(root.transform);
            // Preserve artist-authored perimeter additions, but rebuild every
            // deterministic NATIVE_PERIMETER_* child. Regrounding alone would
            // retain a visually rejected tree family from an older build.
            RebuildGeneratedPerimeterFoliage(root.transform);

            var direct = root.transform.Find("NATIVE_DIRECT_FOLIAGE");
            if (direct == null)
                throw new InvalidOperationException("Manual forest layout has no NATIVE_DIRECT_FOLIAGE root.");

            // Keep only artist-authored roots. Every removed name is emitted
            // deterministically by this builder, so a later build can never
            // leave an old sparse-lane prop behind in the dense layout.
            foreach (var prefix in new[]
            {
                "NATIVE_TREE_", "NATIVE_BUSH_", "NATIVE_GRASS_", "NATIVE_ROCK_",
                "NATIVE_BOULDER_", "NATIVE_SANDBAG_", "NATIVE_GROUND_COVER_BATCH"
            })
            {
                RemoveImmediateChildrenWithPrefix(direct, prefix);
            }

            // Reserve the curated hard-cover clearings before the dense tree
            // field is sampled.  A 96-tree canopy can otherwise consume every
            // valid sandbag candidate even though the cover itself is still
            // clear of the path and spawn pockets.  The tree sampler receives
            // the resulting sandbag roots below, so the two generated layers
            // remain mutually clear.
            var coverOccupied = CollectCompleteTreeRootPositions(direct);
            var sandbagCount = AddDirectSandbags(direct, coverOccupied);
            var treeOccupied = new List<Vector2>(coverOccupied);
            var treeCount = AddDirectPlayableTrees(direct, treeOccupied);
            var random = new System.Random(20260804);
            var boulderCount = AddDirectBoulders(direct, random, coverOccupied);
            var bushOccupied = new List<Vector2>(coverOccupied);
            var bushCount = AddDirectPrefabInstances(
                direct, random, "NATIVE_BUSH_", BushPrefabPaths, DirectBushCount,
                FootpathHalfWidth + 0.35f, 1.35f, 0.045f,
                DirectBushMinimumRelativeScale, DirectBushMaximumRelativeScale,
                bushOccupied, allowNearExisting: false);
            var grassCount = AddDirectGroundCover(direct, random, bushOccupied);
            var rockCount = AddDirectRocks(direct, random, coverOccupied);
            if (treeCount != DirectTreeCount || bushCount != DirectBushCount ||
                grassCount != DirectGroundCoverCount || rockCount != DirectRockCount ||
                boulderCount != DirectBoulderCount || sandbagCount != DirectSandbagCount)
            {
                throw new InvalidOperationException(
                    "Dense forest regeneration did not create its required generated content. trees=" + treeCount +
                    ", bushes=" + bushCount + ", grass=" + grassCount + ", rocks=" + rockCount +
                    ", boulders=" + boulderCount + ", sandbags=" + sandbagCount + ".");
            }

            // Marker positions must be rebuilt from the same HeightAt function
            // as the newly emitted TerrainData.  This prevents an old marker
            // coordinate from surviving above a changed collision hill.
            RemoveImmediateChildrenWithPrefix(root.transform, "Team1");
            RemoveImmediateChildrenWithPrefix(root.transform, "Team2");
            RemoveImmediateChildrenWithPrefix(root.transform, "FFA_Spawn_");
            AddSpawnCluster(root.transform, "Team1", 0f, 7f, 0f);
            AddSpawnCluster(root.transform, "Team1_Backup", -7f, 12f, 8f);
            AddSpawnCluster(root.transform, "Team2", 0f, MapLength - 7f, 180f);
            AddSpawnCluster(root.transform, "Team2_Backup", 7f, MapLength - 12f, 188f);
            AddFfaSpawnMarkers(root.transform);

            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (saved == null)
                throw new InvalidOperationException("Could not save dense central Ukrainian forest prefab.");
            AssetDatabase.SaveAssets();
            Debug.Log(
                "Densified central native forest: trees=" + treeCount + ", bushes=" + bushCount +
                ", grass=" + grassCount + ", rocks=" + rockCount + ", boulders=" + boulderCount +
                ", slopeSafeRandomizedSandbags=" + sandbagCount + ".");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        BuildCurrentManualLayout();
    }

    /// <summary>
    /// Replaces only deterministic perimeter trees/bushes after a native tree
    /// family is rejected by player-camera QA. Artist-authored perimeter roots,
    /// direct foliage, TerrainData, cover, and every spawn remain untouched.
    /// </summary>
    [MenuItem("Operator Ukrainian Forest/Replace Generated Perimeter Foliage, Then Build")]
    public static void ReplaceGeneratedPerimeterFoliageAndBuildCurrentManualLayout()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            if (root == null)
                throw new InvalidOperationException("Manual forest layout prefab is missing: " + PrefabPath);
            RebuildGeneratedPerimeterFoliage(root.transform);
            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (saved == null)
                throw new InvalidOperationException("Could not save full-crown perimeter forest prefab.");
            AssetDatabase.SaveAssets();
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        BuildCurrentManualLayout();
    }

    /// <summary>
    /// Fast preflight for the authored randomized cover set. It intentionally
    /// uses the same full-mesh slope, spawn, path, and root-spacing method as
    /// the real builder without rewriting terrain, prefab, or bundle assets.
    /// </summary>
    [MenuItem("Operator Ukrainian Forest/Validate Curated Sandbag Clearings")]
    public static void ValidateCuratedSandbagClearings()
    {
        if (RandomizedSandbagPlacements.Length != DirectSandbagCount)
            throw new InvalidOperationException("Curated sandbag count does not match DirectSandbagCount.");

        var occupied = new List<Vector2>(PlayableTreeRootPositions);
        foreach (var placement in RandomizedSandbagPlacements)
        {
            var variant = CompleteNativeSandbagVariants.Single(candidate =>
                string.Equals(candidate.Name, placement.VariantName, StringComparison.Ordinal));
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(variant.MeshPath);
            if (mesh == null)
                throw new InvalidOperationException("Curated sandbag mesh is missing: " + variant.MeshPath);
            if (!TryResolveSlopeSafeSandbagPlacement(
                    new Vector3(placement.Position.x, placement.Position.y, placement.Yaw),
                    mesh,
                    occupied,
                    out var grounded,
                    out var span))
            {
                throw new InvalidOperationException("Curated sandbag preflight rejected " + placement.Position + ".");
            }
            var drift = new Vector2(grounded.x - placement.Position.x, grounded.z - placement.Position.y).magnitude;
            occupied.Add(new Vector2(grounded.x, grounded.z));
            Debug.Log(
                "Validated naturally grounded native sandbag " + placement.VariantName +
                " requested=" + placement.Position + ", resolved=" + grounded +
                ", drift=" + drift.ToString("0.###") + "m, support span=" + span.ToString("0.###") + "m.");
        }

        var scratch = new GameObject("__BoulderPreflightScratch");
        try
        {
            var boulderCount = AddDirectBoulders(scratch.transform, new System.Random(20260804), occupied);
            if (boulderCount != DirectBoulderCount)
                throw new InvalidOperationException("Dense-forest boulder preflight count is " + boulderCount + ", expected " + DirectBoulderCount + ".");
            Debug.Log("Validated dense-forest complete native boulder count=" + boulderCount + ".");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(scratch);
        }
    }

    private static void RebuildGeneratedGroundAndBoundary(Transform root)
    {
        RemoveImmediateChildrenWithExactNames(
            root,
            "NATIVE_Ground_HillyTerrain",
            "NATIVE_Exterior_ForestedFoothills");
        RemoveImmediateChildrenWithPrefix(root, "COL_Boundary_");

        var fallbackMesh = CreateOrReplaceTerrainFallbackMesh();
        var textures = CreateOrReplaceNativeTerrainTextures();
        var fallbackMaterial = CreateOrReplaceTerrainBlendMaterial(textures.BaseColor, textures.Normal);
        var terrainData = CreateOrReplaceNativeTerrainData();
        CreateOrReplaceRuntimeTerrainPayloads(terrainData);
        var terrainTemplate = RequireNativeTerrainTemplateMaterial();
        var exteriorMesh = CreateOrReplaceExteriorTerrainMesh();
        var exteriorTextures = CreateOrReplaceExteriorTerrainTextures();
        var exteriorMaterial = CreateOrReplaceTerrainBlendMaterial(
            exteriorTextures.BaseColor,
            exteriorTextures.Normal,
            "ForestTerrain_ExteriorNativeBlend");
        AddHillyGround(root, terrainData, terrainTemplate, fallbackMesh, fallbackMaterial);
        AddExteriorTerrain(root, exteriorMesh, exteriorMaterial);
        AddInvisibleBoundary(root);
    }

    private static void RegroundGeneratedPerimeterFoliage(Transform root)
    {
        var perimeter = root == null ? null : root.Find("NATIVE_PERIMETER_FOREST");
        if (perimeter == null)
            return;

        var trees = 0;
        var bushes = 0;
        foreach (Transform child in perimeter)
        {
            var position = child.localPosition;
            if (child.name.StartsWith("NATIVE_PERIMETER_TREE_", StringComparison.Ordinal))
            {
                child.localPosition = new Vector3(
                    position.x,
                    HeightAtExterior(position.x, position.z) - 0.15f,
                    position.z);
                trees++;
            }
            else if (child.name.StartsWith("NATIVE_PERIMETER_BUSH_", StringComparison.Ordinal))
            {
                child.localPosition = new Vector3(
                    position.x,
                    HeightAtExterior(position.x, position.z) - 0.05f,
                    position.z);
                bushes++;
            }
        }

        if (trees != PerimeterTreeCount || bushes != PerimeterBushCount)
        {
            throw new InvalidOperationException(
                "Generated perimeter foliage count differs from its terrain-grounding contract. trees=" + trees +
                ", bushes=" + bushes + ".");
        }
        Debug.Log("Re-grounded generated perimeter foliage to rebuilt foothills: trees=" + trees + ", bushes=" + bushes + ".");
    }

    private static void RemoveImmediateChildrenWithPrefix(Transform parent, string prefix)
    {
        if (parent == null)
            return;
        for (var index = parent.childCount - 1; index >= 0; index--)
        {
            var child = parent.GetChild(index);
            if (child != null && child.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
    }

    private static void RemoveImmediateChildrenWithExactNames(Transform parent, params string[] names)
    {
        if (parent == null || names == null || names.Length == 0)
            return;
        for (var index = parent.childCount - 1; index >= 0; index--)
        {
            var child = parent.GetChild(index);
            if (child != null && names.Any(name => string.Equals(child.name, name, StringComparison.OrdinalIgnoreCase)))
                UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
    }

    private static System.Collections.Generic.List<Vector2> CollectCompleteTreeRootPositions(Transform parent)
    {
        var roots = new System.Collections.Generic.List<Vector2>();
        if (parent == null)
            return roots;
        foreach (Transform child in parent)
        {
            if (child == null)
                continue;
            var name = child.name ?? string.Empty;
            if (!name.StartsWith("NATIVE_TREE_", StringComparison.OrdinalIgnoreCase) &&
                name.IndexOf("oak", StringComparison.OrdinalIgnoreCase) < 0 &&
                name.IndexOf("pine", StringComparison.OrdinalIgnoreCase) < 0 &&
                name.IndexOf("tree", StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            // The focused sharedassets21 pines are deliberately LOD0-only
            // roots: they retain their full source mesh rather than carrying
            // an unsafe LOD1/2 fallback.  Treat a renderer/mesh root as a
            // complete tree alongside conventional LODGroup prefabs so a
            // later hard-surface repair cannot place a boulder through one.
            if (!HasCompleteNativeVisual(child))
                continue;
            roots.Add(new Vector2(child.localPosition.x, child.localPosition.z));
        }
        return roots;
    }

    private static void CollectImmediateRootPositionsWithPrefix(
        Transform parent,
        string prefix,
        System.Collections.Generic.List<Vector2> occupied)
    {
        if (parent == null || occupied == null)
            return;
        foreach (Transform child in parent)
        {
            if (child != null && child.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                occupied.Add(new Vector2(child.localPosition.x, child.localPosition.z));
        }
    }

    private static bool HasCompleteNativeVisual(Transform candidate)
    {
        if (candidate == null)
            return false;
        if (candidate.GetComponentInChildren<LODGroup>(true) != null)
            return true;
        return candidate.GetComponentInChildren<MeshFilter>(true) != null &&
               candidate.GetComponentInChildren<MeshRenderer>(true) != null;
    }

    /// <summary>
    /// Applies one deterministic, downward-only size variation to existing
    /// complete bush roots in the editable map.  It deliberately does not
    /// touch their position, yaw, terrain embed, child hierarchy, materials,
    /// or any tree/grass/rock/sandbag.  Run it once before the manual-layout
    /// build when a hand-authored layout should retain its current placement.
    /// </summary>
    [MenuItem("Operator Ukrainian Forest/Randomize Existing Bushes Smaller Only")]
    public static void RandomizeExistingBushesSmallerOnly()
    {
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var direct = root.transform.Find("NATIVE_DIRECT_FOLIAGE");
            var perimeter = root.transform.Find("NATIVE_PERIMETER_FOREST");
            var random = new System.Random(20260729);
            var directChanged = RandomizeExistingBushChildren(
                direct,
                random,
                DirectBushMinimumRelativeScale,
                DirectBushMaximumRelativeScale);
            var perimeterChanged = RandomizeExistingBushChildren(
                perimeter,
                random,
                PerimeterBushMinimumRelativeScale,
                PerimeterBushMaximumRelativeScale);
            if (directChanged + perimeterChanged == 0)
                throw new InvalidOperationException("No direct or perimeter complete native bush roots were found in the editable forest prefab.");

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log(
                "Applied deterministic smaller-only native bush variation: direct=" + directChanged +
                ", perimeter=" + perimeterChanged +
                ", directScale=" + DirectBushMinimumRelativeScale.ToString("0.00", CultureInfo.InvariantCulture) + ".." +
                DirectBushMaximumRelativeScale.ToString("0.00", CultureInfo.InvariantCulture) +
                ", perimeterScale=" + PerimeterBushMinimumRelativeScale.ToString("0.00", CultureInfo.InvariantCulture) + ".." +
                PerimeterBushMaximumRelativeScale.ToString("0.00", CultureInfo.InvariantCulture) + ".");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static int RandomizeExistingBushChildren(
        Transform parent,
        System.Random random,
        float minimumRelativeScale,
        float maximumRelativeScale)
    {
        if (parent == null)
            return 0;
        ValidateDownwardOnlyScaleRange(minimumRelativeScale, maximumRelativeScale, parent.name);

        var changed = 0;
        foreach (Transform child in parent)
        {
            var name = child.name ?? string.Empty;
            // Generated roots have the NATIVE_* prefix. The native family
            // names retain support for bushes manually dragged into either
            // authoring root, without touching a nested branch/leaf child.
            var isBush = name.StartsWith("NATIVE_BUSH_", StringComparison.OrdinalIgnoreCase) ||
                         name.StartsWith("NATIVE_PERIMETER_BUSH_", StringComparison.OrdinalIgnoreCase) ||
                         name.IndexOf("Bush_Barberry", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         name.IndexOf("Juniper_Bush", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isBush)
                continue;

            var relativeScale = Mathf.Lerp(minimumRelativeScale, maximumRelativeScale, (float)random.NextDouble());
            child.localScale = child.localScale * relativeScale;
            changed++;
        }
        return changed;
    }

    private static void BuildBundleFromExistingPrefab(GameObject prefab, int treeSlotCount, int understorySlotCount)
    {
        PreparePrefabForRuntimeMaterialPacking();
        EnsurePvpMapTonemapLutAsset();
        CreateOrReplaceLightingProfilePayload();
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceSynchronousImport);
        prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
            throw new InvalidOperationException("Could not reload prepared Ukrainian forest prefab: " + PrefabPath);
        var importer = AssetImporter.GetAtPath(PrefabPath);
        // Do not rely on Unity's shader dependency discovery here.  The
        // extracted OPERATOR foliage materials retain valid texture bindings,
        // but their original HDRP/SpeedTree shaders do not exist in this
        // isolated authoring project.  Unity then omits their maps from the
        // bundle and the live game can only render grey opaque cards.  Build
        // an explicit bundle map that contains every texture used by a native
        // renderer material, so the runtime HDRP-material repair has real
        // albedo, alpha, normal and mask maps to copy.
        if (!string.IsNullOrEmpty(importer.assetBundleName))
        {
            importer.assetBundleName = string.Empty;
            importer.SaveAndReimport();
        }

        var texturePaths = CollectNativeTextureAssetPaths(prefab);
        ConfigureRuntimeTextureImporters(texturePaths);
        CreateOrReplaceStandaloneScene(prefab);
        var assetNames = new List<string> { PrefabPath };
        assetNames.AddRange(texturePaths);
        // Portable proxies cannot serialize an unavailable OPERATOR Shader
        // Graph. Ship the complete AssetRipper YAML state as TextAssets so the
        // exact-build runtime can apply it to a fresh resident material before
        // it overlays the proxy textures.
        foreach (var rawMaterialStatePath in PineRawMaterialStatePaths)
        {
            if (AssetDatabase.LoadAssetAtPath<TextAsset>(rawMaterialStatePath) == null)
                throw new InvalidOperationException(
                    "Required raw pine material TextAsset is missing: " + rawMaterialStatePath);
            assetNames.Add(rawMaterialStatePath);
        }
        assetNames.Add(PvpMapTonemapLutAssetPath);
        assetNames.Add(DayLightingProfilePayloadPath);

        Directory.CreateDirectory(OutputDirectory);
        var manifest = BuildPipeline.BuildAssetBundles(
            OutputDirectory,
            new[]
            {
                new AssetBundleBuild
                {
                    assetBundleName = BundleName,
                    assetNames = assetNames.ToArray()
                },
                new AssetBundleBuild
                {
                    assetBundleName = StandaloneSceneBundleName,
                    assetNames = new[] { StandaloneScenePath }
                }
            },
            BuildAssetBundleOptions.StrictMode,
            BuildTarget.StandaloneWindows64);
        if (manifest == null)
            throw new InvalidOperationException("Unity AssetBundle build returned no manifest.");

        File.WriteAllText(
            Path.Combine(OutputDirectory, BundleName + ".build.txt"),
            "bundle=" + BundleName + Environment.NewLine +
            "sceneBundle=" + StandaloneSceneBundleName + Environment.NewLine +
            "scenePath=" + StandaloneScenePath + Environment.NewLine +
            "standaloneScene=true; owns map world root, collision, a serialized directional-sun fallback, verified PVP-Woods-derived day profile and PVP-map LUT payloads for the exact-build adapter, package metadata markers, and authored PVP/PVE spawn-set markers" + Environment.NewLine +
            "prefab=UkrainianForestMap" + Environment.NewLine +
            "layout=34m wide x 96m long dense woodland core with a narrow winding footpath; 70m wide x 140m long player-accessible hilly boundary with 18m/22m traversable foothill margin; 94m wide x 168m long native TerrainData visual apron extending 12m/14m beyond the invisible wall" + Environment.NewLine +
            "terrain=Unity Terrain/TerrainCollider; lossless runtime TerrainData reconstruction from 1025 RG16 height and 1024 RGB surface-weight payloads before spawn transfer; native InTerra terrain-template contract; continuous native OPERATOR grass, dirt, rock, and normal layers with mask-backed zero-metallic matte response, ordinary alphamap gradient, and SSR disabled; inactive same-height mesh fallback only for failed runtime terrain-shader rehydration" + Environment.NewLine +
            "exterior=render-only 26m/30m forested visual buffer beyond the native TerrainData apron; exterior mesh begins only after the shared native TerrainLayer handoff" + Environment.NewLine +
            "nativeTrees=" + treeSlotCount + Environment.NewLine +
            "nativeBushes=" + understorySlotCount + Environment.NewLine +
            "nativeBushScale=deterministic downward-only: direct 60-92% of current source scale; perimeter 58-90% of current source scale" + Environment.NewLine +
            "nativeTreesMixed=96 complete LOD0 native families; deterministic stratified irregular field mixes Oak_White_Forest, Oak_White_Field_4, Oak_White_Field_5, full-crown Pine_var10_LOD0, and full-crown Pine_var11_LOD0 with full random yaw; 36 playable pines and 60 playable oaks; player-camera-rejected pine_004 excluded from playable/perimeter roots; outer playable edges are occupied without rows; original alpha, normal, mask, UV0+UV1, and vertex-color closure" + Environment.NewLine +
            "pineMaterialState=complete Pine_Needle.raw.yaml, pine_bark.raw.yaml, and Trunk_pine_var4.raw.yaml forensic TextAssets; runtime resolves BotD_Graph_Lit_TranslucentAlphaCutoff and SeedMesh_Tree_Bark by exact compiled name, binds exact texture properties, and applies the active hashed SeedMesh controls; only transport-unsafe Pine_Needle procedural wind/pivot displacement is disabled" + Environment.NewLine +
            "treeGrounding=276 renderer-free NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH children; every datum starts from the final-world LOD0 pine_bark/Trunk_pine_var4 or Bark_Mat/Bark_2_Mat bounds; narrow pine uses a center-sampled full rendered trunk span with no added bias; broad-crown Oak_White uses the shipped oriented main-stem capsule as its length reference, samples the lowest terrain contact across a bounded 0.60m..2.00m LOD0 lower-root footprint, and receives a 0.25m additional embed proven necessary by the player camera; the datum stores that contact X/Z so runtime Terrain sampling cannot lift the tree back to its center; at least 75% of the complete rendered tree remains above terrain; 12m maximum correction; runtime reuses datum after TerrainData bind" + Environment.NewLine +
            "nativeGroundCover=3600 complete native Grass 3 clumps; deterministic clustered grass/dirt/rock density; 0.36-0.62 source scale; spatialBatches=72 6x12 material-preserving culling cells with source clump roots retained but renderers disabled" + Environment.NewLine +
            "nativeRocks=20 complete small Beach Boulder wdpmegm LOD0 instances; open granite mesh excluded" + Environment.NewLine +
            "nativeBoulders=14; isolated-visual-QA-passed complete LOD0 Beach Boulder wdpmegm and Huge Layered Boulder ujomfhrfa assets" + Environment.NewLine +
            "nativeSandbags=3 deterministic randomized complete LOD0 straight/curved native walls; all rotated 90 degrees from the prior deployed orientation; no terrain support pads; full mesh-bounds natural-grade, collider bounds, spawn, footpath, and hard-cover clearance validated" + Environment.NewLine +
            "perimeterNativeTrees=" + PerimeterTreeCount + Environment.NewLine +
            "perimeterNativeBushes=" + PerimeterBushCount + Environment.NewLine +
            "nativeTextureAssets=" + texturePaths.Count + Environment.NewLine +
            "dayLighting=exact level11 PVP Woods Warehouse Nice Sun and active Global Volume Profile 1 controls; 30000 lux; 5500K; bloom .03; screen-space lens flare .5; external AgX - Powerful 32x32x32 RGBAHalf LUT from PVP map; night remains a separate audited PVP-map branch" + Environment.NewLine +
            "nativeTextureDetail=4K native ceiling; maximum-quality compression; trilinear filtering; 16x anisotropic filtering" + Environment.NewLine +
            "spawnMarkers=289; team=20; ffa=24; pveEnemy=240; pveEnemySelectable=10-60; absoluteEnemyCap=60; pveHvt=4; pveExfil=1; Team 1 owns the normal PVE-player side at z<=15; Team 2 owns the PVE-enemy side at z>=80; every ordinary PVE enemy candidate is terrain-grounded and separated by at least 2m in the 70m x 140m bullet-blocking playable wall; the 240-candidate pool does not prove that 60 points survive live A* validation; the Team 1/PVE insertion area is also the locked StandardPVE extraction area and uses the current-build level16 BoxCollider contract with a 15-second native timer" + Environment.NewLine +
            "unity=6000.3.8f1" + Environment.NewLine +
            "assetSource=selected local OPERATOR assets; complete prefabs and textures packaged for reliable private local testing" + Environment.NewLine);
        AssetDatabase.Refresh();
        // The report is an emitted-artifact gate, not optional editor
        // bookkeeping. Refresh it immediately after every bundle build so a
        // stale result cannot validate an older terrain footprint.
        VerifyBuiltBundleTerrainContract();
        VerifyBuiltStandaloneSceneContract();
        Debug.Log("Operator Ukrainian Forest hilly native-forest bundle built: " + Path.GetFullPath(Path.Combine(OutputDirectory, BundleName)));
    }

    private static void CreateOrReplaceStandaloneScene(GameObject prefab)
    {
        if (prefab == null)
            throw new ArgumentNullException(nameof(prefab));

        Directory.CreateDirectory(StandaloneSceneDirectory);
        Directory.CreateDirectory(LightingDirectory);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var mapRoot = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
        if (mapRoot == null)
            throw new InvalidOperationException("Could not instantiate the Forest prefab into its standalone scene.");
        mapRoot.name = "MOD_UkrainianForest_Runtime";
        AddStandalonePveSpawnMarkers(mapRoot.transform);

        var metadata = new GameObject("MODDED_MAP_METADATA");
        SceneManager.MoveGameObjectToScene(metadata, scene);
        AddInactiveContractMarker(metadata.transform, "MAP_ID_" + StandaloneMapId);
        AddInactiveContractMarker(metadata.transform, "SCENE_CONTRACT_STANDALONE_V1");
        AddInactiveContractMarker(metadata.transform, "SPAWN_SET_forest-pvp");
        AddInactiveContractMarker(metadata.transform, "SPAWN_SET_forest-pve");
        AddInactiveContractMarker(metadata.transform, "PVE_ENEMY_RANGE_10_60");
        AddInactiveContractMarker(metadata.transform, "PVE_STANDARD_EXTRACTION_15_SECONDS");

        var environment = new GameObject("MOD_UkrainianForest_OutdoorEnvironment");
        SceneManager.MoveGameObjectToScene(environment, scene);
        AddInactiveContractMarker(environment.transform, "RENDER_PROFILE_NATIVE_OUTDOOR_V1");
        AddInactiveContractMarker(environment.transform, "PVP_MAP_LUT_AgX_Powerful_32_RGBAHalf");
        AddInactiveContractMarker(environment.transform, "DAY_PROFILE_PVP_WOODS_WAREHOUSE");
        AddInactiveContractMarker(environment.transform, "SUN_LUX_30000");

        var sunRoot = new GameObject("Nice Sun");
        SceneManager.MoveGameObjectToScene(sunRoot, scene);
        sunRoot.transform.rotation = new Quaternion(
            0.115319036f,
            0.019461127f,
            0.118037127f,
            0.986098409f);
        var sun = sunRoot.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Color.white;
        sun.useColorTemperature = true;
        sun.colorTemperature = 5500f;
        // The isolated authoring project intentionally contains no HDRP
        // assemblies. Keep a visible standard-light fallback in the scene;
        // the exact-build adapter consumes the package-owned profile payload,
        // adds HDAdditionalLightData, switches to Lux, and installs the full
        // Volume before exposing gameplay.
        sun.intensity = 1f;
        sun.bounceIntensity = 5f;
        sun.shadows = LightShadows.Soft;
        sun.shadowResolution = LightShadowResolution.VeryHigh;
        sun.shadowStrength = 1f;
        sun.shadowBias = 0.05f;
        sun.shadowNormalBias = 0.4f;
        sun.shadowNearPlane = 0.2f;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Skybox;

        if (!EditorSceneManager.SaveScene(scene, StandaloneScenePath, saveAsCopy: false))
            throw new InvalidOperationException("Could not save standalone Forest scene: " + StandaloneScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(StandaloneScenePath, ImportAssetOptions.ForceSynchronousImport);
    }

    private static void AddInactiveContractMarker(Transform parent, string name)
    {
        var marker = new GameObject(name);
        marker.transform.SetParent(parent, false);
        marker.SetActive(false);
    }

    private static void AddStandalonePveSpawnMarkers(Transform mapRoot)
    {
        if (mapRoot == null)
            throw new ArgumentNullException(nameof(mapRoot));

        RemoveImmediateChildrenWithPrefix(mapRoot, "PVE_EnemySpawn_");
        RemoveImmediateChildrenWithPrefix(mapRoot, "PVE_HVTSpawn_");
        RemoveImmediateChildrenWithPrefix(mapRoot, "PVE_ExfilZone_");
        var hvtPockets = new[]
        {
            new Vector2(-20f, 109f), new Vector2(20f, 109f)
        };
        AddStandalonePveEnemyMarkerSet(mapRoot);
        AddStandalonePveMarkerSet(
            mapRoot,
            "PVE_HVTSpawn_",
            hvtPockets,
            4,
            0x4A17BEEF);

        var exfil = new GameObject(PveExfilMarkerName);
        exfil.layer = 1;
        exfil.transform.SetParent(mapRoot, false);
        exfil.transform.localPosition = new Vector3(
            PveExfilX,
            HeightAtExterior(PveExfilX, PveExfilZ) + PveMarkerGroundOffset,
            PveExfilZ);
        exfil.transform.localRotation = Quaternion.identity;
        var trigger = exfil.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(
            PveExfilCenterX,
            PveExfilCenterY,
            PveExfilCenterZ);
        trigger.size = new Vector3(
            PveExfilSizeX,
            PveExfilSizeY,
            PveExfilSizeZ);
        exfil.SetActive(false);

        float minimumSeparation = ValidatePveEnemyMarkerSet(mapRoot);
        Debug.Log(
            "Authored Forest ordinary PVE enemy candidates: count=" +
            PveEnemyMarkerCandidateCount + ", selectable=" +
            PveEnemySelectableMinimum + "-" + PveEnemySelectableMaximum +
            ", minimumPlanarSeparation=" +
            minimumSeparation.ToString("F3", CultureInfo.InvariantCulture) + "m.");
    }

    private static void AddStandalonePveEnemyMarkerSet(Transform mapRoot)
    {
        if (PveEnemyMarkerCandidateCount < PveEnemySelectableMaximum * 2)
        {
            throw new InvalidOperationException(
                "Forest PVE enemy authoring requires a candidate pool at least twice the selectable maximum.");
        }

        // A staggered, independently jittered 20x12 field gives every part of
        // the southern enemy-side footprint representation without creating
        // coincident starts or a visible perfect row. The pitch/jitter bounds
        // retain more than 2m clearance even before the verifier checks every
        // serialized pair.
        const float firstColumnX = -30.4f;
        const float columnPitch = 3.2f;
        const float rowStagger = 0.35f;
        const float maximumXJitter = 0.42f;
        const float firstRowZ = 81.3f;
        const float rowPitch = 3.1f;
        const float maximumZJitter = 0.28f;
        var random = new System.Random(0x71C0FFEE);
        var index = 0;
        for (var row = 0; row < PveEnemyMarkerRows; row++)
        {
            float stagger = (row & 1) == 0 ? -rowStagger : rowStagger;
            for (var column = 0; column < PveEnemyMarkerColumns; column++)
            {
                float x = firstColumnX + column * columnPitch + stagger +
                    ((float)random.NextDouble() * 2f - 1f) * maximumXJitter;
                float z = firstRowZ + row * rowPitch +
                    ((float)random.NextDouble() * 2f - 1f) * maximumZJitter;
                if (!IsInsidePveMarkerFootprint(x, z) || z < PveEnemySideMinimumZ)
                {
                    throw new InvalidOperationException(
                        "PVE enemy candidate " + index.ToString("D3", CultureInfo.InvariantCulture) +
                        " is outside the southern playable authoring footprint: (" +
                        x.ToString("F3", CultureInfo.InvariantCulture) + ", " +
                        z.ToString("F3", CultureInfo.InvariantCulture) + ").");
                }

                var marker = new GameObject(
                    "PVE_EnemySpawn_" + index.ToString("D3", CultureInfo.InvariantCulture));
                marker.transform.SetParent(mapRoot, false);
                marker.transform.localPosition = new Vector3(
                    x,
                    HeightAtExterior(x, z) + PveMarkerGroundOffset,
                    z);
                marker.transform.localRotation = Quaternion.Euler(
                    0f,
                    (index * 137f + (float)random.NextDouble() * 31f) % 360f,
                    0f);
                marker.SetActive(false);
                index++;
            }
        }
    }

    private static void AddStandalonePveMarkerSet(
        Transform mapRoot,
        string prefix,
        IReadOnlyList<Vector2> pockets,
        int count,
        int seed)
    {
        var random = new System.Random(seed);
        for (var index = 0; index < count; index++)
        {
            Vector2 pocket = pockets[index % pockets.Count];
            int ring = index / pockets.Count;
            float angle = (float)(random.NextDouble() * Math.PI * 2.0);
            float radius = 1.5f + Math.Min(ring, 5) * 1.15f +
                (float)random.NextDouble() * 1.25f;
            float x = pocket.x + Mathf.Cos(angle) * radius;
            float z = pocket.y + Mathf.Sin(angle) * radius;
            if (!IsInsidePveMarkerFootprint(x, z))
                throw new InvalidOperationException(
                    prefix + index.ToString("00") + " is outside the playable wall clearance: (" +
                    x.ToString("F2", CultureInfo.InvariantCulture) + ", " +
                    z.ToString("F2", CultureInfo.InvariantCulture) + ").");
            var marker = new GameObject(prefix + index.ToString("00"));
            marker.transform.SetParent(mapRoot, false);
            marker.transform.localPosition = new Vector3(
                x,
                HeightAtExterior(x, z) + PveMarkerGroundOffset,
                z);
            marker.transform.localRotation = Quaternion.Euler(
                0f,
                (index * 137f) % 360f,
                0f);
            marker.SetActive(false);
        }
    }

    private static float ValidatePveEnemyMarkerSet(Transform mapRoot)
    {
        if (mapRoot == null)
            throw new ArgumentNullException(nameof(mapRoot));

        var markers = mapRoot.Cast<Transform>()
            .Where(child => child.name.StartsWith("PVE_EnemySpawn_", StringComparison.Ordinal))
            .OrderBy(child => child.name, StringComparer.Ordinal)
            .ToArray();
        if (markers.Length != PveEnemyMarkerCandidateCount)
        {
            throw new InvalidOperationException(
                "Forest scene requires exactly " + PveEnemyMarkerCandidateCount +
                " ordinary PVE enemy candidates; found " + markers.Length + ".");
        }

        var expectedNames = new HashSet<string>(
            Enumerable.Range(0, PveEnemyMarkerCandidateCount).Select(
                index => "PVE_EnemySpawn_" + index.ToString("D3", CultureInfo.InvariantCulture)),
            StringComparer.Ordinal);
        float minimumX = float.PositiveInfinity;
        float maximumX = float.NegativeInfinity;
        float minimumZ = float.PositiveInfinity;
        float maximumZ = float.NegativeInfinity;
        for (var index = 0; index < markers.Length; index++)
        {
            Transform marker = markers[index];
            if (!expectedNames.Remove(marker.name))
            {
                throw new InvalidOperationException(
                    "Forest scene contains an unexpected or duplicate ordinary PVE marker name: " +
                    marker.name + ".");
            }
            if (marker.gameObject.activeSelf)
            {
                throw new InvalidOperationException(
                    "Ordinary PVE enemy candidate must remain inactive until runtime ownership: " +
                    marker.name + ".");
            }

            Vector3 local = marker.localPosition;
            if (float.IsNaN(local.x) || float.IsInfinity(local.x) ||
                float.IsNaN(local.y) || float.IsInfinity(local.y) ||
                float.IsNaN(local.z) || float.IsInfinity(local.z))
            {
                throw new InvalidOperationException(
                    "Ordinary PVE enemy candidate has a non-finite transform: " + marker.name + ".");
            }
            if (!IsInsidePveMarkerFootprint(local.x, local.z) ||
                local.z < PveEnemySideMinimumZ)
            {
                throw new InvalidOperationException(
                    "Ordinary PVE enemy candidate is outside the southern playable footprint: " +
                    marker.name + " at " + local + ".");
            }
            float expectedY = HeightAtExterior(local.x, local.z) + PveMarkerGroundOffset;
            if (Mathf.Abs(local.y - expectedY) > 0.001f)
            {
                throw new InvalidOperationException(
                    "Ordinary PVE enemy candidate is not terrain-grounded: " + marker.name +
                    ", actualY=" + local.y.ToString("F6", CultureInfo.InvariantCulture) +
                    ", expectedY=" + expectedY.ToString("F6", CultureInfo.InvariantCulture) + ".");
            }

            minimumX = Mathf.Min(minimumX, local.x);
            maximumX = Mathf.Max(maximumX, local.x);
            minimumZ = Mathf.Min(minimumZ, local.z);
            maximumZ = Mathf.Max(maximumZ, local.z);
        }
        if (expectedNames.Count != 0)
        {
            throw new InvalidOperationException(
                "Forest scene is missing ordinary PVE enemy marker names: " +
                string.Join(", ", expectedNames.Take(4).ToArray()) + ".");
        }
        if (minimumX > -30f || maximumX < 30f ||
            minimumZ > 82f || maximumZ < 114f)
        {
            throw new InvalidOperationException(
                "Ordinary PVE enemy candidates do not cover the authored southern enemy-side footprint: " +
                "x=" + minimumX.ToString("F3", CultureInfo.InvariantCulture) + ".." +
                maximumX.ToString("F3", CultureInfo.InvariantCulture) + ", z=" +
                minimumZ.ToString("F3", CultureInfo.InvariantCulture) + ".." +
                maximumZ.ToString("F3", CultureInfo.InvariantCulture) + ".");
        }

        float minimumSeparation = float.PositiveInfinity;
        for (var leftIndex = 0; leftIndex < markers.Length; leftIndex++)
        {
            Vector3 left = markers[leftIndex].localPosition;
            for (var rightIndex = leftIndex + 1; rightIndex < markers.Length; rightIndex++)
            {
                Vector3 right = markers[rightIndex].localPosition;
                float deltaX = left.x - right.x;
                float deltaZ = left.z - right.z;
                float separation = Mathf.Sqrt(deltaX * deltaX + deltaZ * deltaZ);
                minimumSeparation = Mathf.Min(minimumSeparation, separation);
                if (separation + 0.0001f < PveEnemyMarkerMinimumPlanarSeparation)
                {
                    throw new InvalidOperationException(
                        "Ordinary PVE enemy candidates violate the " +
                        PveEnemyMarkerMinimumPlanarSeparation.ToString("F1", CultureInfo.InvariantCulture) +
                        "m planar separation contract: " + markers[leftIndex].name + " and " +
                        markers[rightIndex].name + " are " +
                        separation.ToString("F3", CultureInfo.InvariantCulture) + "m apart.");
                }
            }
        }
        return minimumSeparation;
    }

    private static void CreateOrReplaceLightingProfilePayload()
    {
        Directory.CreateDirectory(LightingDirectory);
        File.WriteAllLines(
            DayLightingProfilePayloadPath,
            new[]
            {
                "{",
                "  \"schemaVersion\": 2,",
                "  \"source\": \"installed level11 PVP Woods Warehouse Nice Sun and sharedassets11 Global Volume Profile 1 active records\",",
                "  \"sun\": { \"lux\": 30000, \"temperatureKelvin\": 5500, \"bounceIntensity\": 5, \"rotation\": [0.115319036, 0.019461127, 0.118037127, 0.986098409] },",
                "  \"sky\": { \"type\": \"PhysicallyBased\", \"aerosolDensity\": 0.18, \"windOrientation\": 18, \"windSpeed\": 14 },",
                "  \"exposure\": { \"mode\": \"AutomaticHistogram\", \"metering\": \"CenterWeighted\", \"fixed\": 10, \"compensation\": 0, \"limitMin\": 8.5, \"limitMax\": 11, \"adaptDarkToLight\": 0.5, \"adaptLightToDark\": 0.5 },",
                "  \"tonemapping\": { \"mode\": \"External\", \"fullACES\": false, \"lutAsset\": \"assets/operatornativeassets/texture3d/pvpmap_agx_powerful_lut.asset\" },",
                "  \"bloom\": { \"quality\": 3, \"intensity\": 0.03, \"threshold\": 0.9, \"scatter\": 0.893, \"anamorphic\": false },",
                "  \"lensFlare\": { \"intensity\": 0.5, \"streaksIntensity\": 1.55, \"streaksLength\": 0.022, \"streaksOrientation\": 0, \"chromaticAberrationIntensity\": 0.6 },",
                "  \"colorAdjustments\": { \"postExposure\": -0.3, \"contrast\": 30, \"hue\": 0, \"saturation\": -15 },",
                "  \"whiteBalance\": { \"temperature\": -3.6, \"tint\": -8.6 },",
                "  \"shadows\": { \"maxDistance\": 125 },",
                "  \"liftGammaGain\": { \"lift\": [1, 1, 1, 0.00827304], \"gamma\": [1, 1, 1, -0.09100296], \"gain\": [1, 1, 1, 0.09100296] }",
                "}"
            });
        AssetDatabase.ImportAsset(DayLightingProfilePayloadPath, ImportAssetOptions.ForceSynchronousImport);
        if (AssetDatabase.LoadAssetAtPath<TextAsset>(DayLightingProfilePayloadPath) == null)
            throw new InvalidOperationException("Could not import Forest HDRP lighting profile payload.");
    }

    [MenuItem("Operator Ukrainian Forest/Verify Built Standalone Scene Contract")]
    public static void VerifyBuiltStandaloneSceneContract()
    {
        var assetBundlePath = Path.GetFullPath(Path.Combine(OutputDirectory, BundleName));
        var bundlePath = Path.GetFullPath(Path.Combine(OutputDirectory, StandaloneSceneBundleName));
        var reportPath = bundlePath + ".scene-verify.txt";
        if (File.Exists(reportPath))
            File.Delete(reportPath);
        if (!File.Exists(assetBundlePath))
            throw new FileNotFoundException("Built Forest dependency bundle is missing.", assetBundlePath);
        if (!File.Exists(bundlePath))
            throw new FileNotFoundException("Built standalone Forest scene bundle is missing.", bundlePath);

        var assetBundle = AssetBundle.LoadFromFile(assetBundlePath);
        if (assetBundle == null)
            throw new InvalidOperationException("Unity could not load the Forest dependency bundle.");
        var sceneBundle = AssetBundle.LoadFromFile(bundlePath);
        if (sceneBundle == null)
        {
            assetBundle.Unload(unloadAllLoadedObjects: false);
            throw new InvalidOperationException("Unity could not load the standalone Forest scene bundle.");
        }
        try
        {
            var dependencyAssetNames = assetBundle.GetAllAssetNames();
            var payloadAssetName = DayLightingProfilePayloadPath.ToLowerInvariant();
            var lutAssetName = PvpMapTonemapLutAssetPath.ToLowerInvariant();
            if (!dependencyAssetNames.Contains(payloadAssetName, StringComparer.OrdinalIgnoreCase) ||
                !dependencyAssetNames.Contains(lutAssetName, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Forest dependency bundle lost its package-owned lighting payload or exact PVP-map LUT.");
            }
            var lightingPayload = assetBundle.LoadAsset<TextAsset>(payloadAssetName);
            if (lightingPayload == null ||
                !lightingPayload.text.Contains("\"lux\": 30000") ||
                !lightingPayload.text.Contains("\"intensity\": 0.03") ||
                !lightingPayload.text.Contains(PvpMapTonemapLutAssetPath.ToLowerInvariant()))
            {
                throw new InvalidOperationException("Forest dependency bundle lighting payload is incomplete.");
            }

            var scenePaths = sceneBundle.GetAllScenePaths();
            if (scenePaths.Length != 1 ||
                !string.Equals(scenePaths[0], StandaloneScenePath, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Standalone scene bundle must expose exactly " + StandaloneScenePath + ".");
            }

            var dependencies = AssetDatabase.GetDependencies(StandaloneScenePath, recursive: true);
            var required = new[] { PrefabPath };
            foreach (var asset in required)
            {
                if (!dependencies.Contains(asset, StringComparer.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Standalone scene lost required dependency: " + asset);
            }

            var sourceScene = EditorSceneManager.OpenScene(StandaloneScenePath, OpenSceneMode.Single);
            var roots = sourceScene.GetRootGameObjects();
            var mapRoot = roots.FirstOrDefault(root => root.name == "MOD_UkrainianForest_Runtime");
            var metadata = roots.FirstOrDefault(root => root.name == "MODDED_MAP_METADATA");
            var environment = roots.FirstOrDefault(root => root.name == "MOD_UkrainianForest_OutdoorEnvironment");
            var sun = roots.FirstOrDefault(root => root.name == "Nice Sun");
            if (mapRoot == null || metadata == null || environment == null || sun == null)
                throw new InvalidOperationException("Standalone Forest scene is missing an owned root contract.");
            if (mapRoot.transform.Find("NATIVE_Ground_HillyTerrain") == null ||
                mapRoot.GetComponentsInChildren<Collider>(true).Length == 0)
                throw new InvalidOperationException("Standalone Forest scene lost terrain/collision ownership.");
            int aiVisionBlockLayer = LayerMask.NameToLayer("AI_VisionBlock");
            int nativeVegetationVisionBlockers = mapRoot
                .GetComponentsInChildren<Transform>(true)
                .Count(child =>
                    child != null &&
                    child.name.Equals("AI Collider", StringComparison.OrdinalIgnoreCase) &&
                    child.gameObject.layer == aiVisionBlockLayer &&
                    child.GetComponent<CapsuleCollider>() != null);
            if (aiVisionBlockLayer != 18 ||
                nativeVegetationVisionBlockers != ExpectedNativeVegetationVisionBlockerCount)
            {
                throw new InvalidOperationException(
                    "Standalone Forest scene must retain exactly " +
                    ExpectedNativeVegetationVisionBlockerCount +
                    " original Barberry AI Collider children on layer 18 AI_VisionBlock; found=" +
                    nativeVegetationVisionBlockers + ", resolvedLayer=" + aiVisionBlockLayer + ".");
            }
            int pveEnemyMarkers = mapRoot.transform.Cast<Transform>()
                .Count(child => child.name.StartsWith("PVE_EnemySpawn_", StringComparison.Ordinal));
            int pveHvtMarkers = mapRoot.transform.Cast<Transform>()
                .Count(child => child.name.StartsWith("PVE_HVTSpawn_", StringComparison.Ordinal));
            if (pveEnemyMarkers != PveEnemyMarkerCandidateCount || pveHvtMarkers != 4)
                throw new InvalidOperationException("Standalone Forest scene lost its authored PVE spawn markers.");
            float pveEnemyMinimumPlanarSeparation = ValidatePveEnemyMarkerSet(mapRoot.transform);
            var pveExfilMarkers = mapRoot.transform.Cast<Transform>()
                .Where(child => child.name.StartsWith("PVE_ExfilZone_", StringComparison.Ordinal))
                .ToArray();
            if (pveExfilMarkers.Length != 1 ||
                !string.Equals(
                    pveExfilMarkers[0].name,
                    PveExfilMarkerName,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Standalone Forest scene requires exactly one " +
                    PveExfilMarkerName + " marker.");
            }
            Transform pveExfilMarker = pveExfilMarkers[0];
            BoxCollider pveExfilTrigger = pveExfilMarker.GetComponent<BoxCollider>();
            Vector3 expectedExfilCenter = new Vector3(
                PveExfilCenterX,
                PveExfilCenterY,
                PveExfilCenterZ);
            Vector3 expectedExfilSize = new Vector3(
                PveExfilSizeX,
                PveExfilSizeY,
                PveExfilSizeZ);
            if (pveExfilTrigger == null || !pveExfilTrigger.isTrigger ||
                pveExfilMarker.gameObject.layer != 1 ||
                Vector3.Distance(pveExfilTrigger.center, expectedExfilCenter) > 0.0001f ||
                Vector3.Distance(pveExfilTrigger.size, expectedExfilSize) > 0.0001f)
            {
                throw new InvalidOperationException(
                    "Standalone Forest PVE extraction lost the current-build " +
                    "level16 trigger contract.");
            }
            Vector3 exfilLocal = pveExfilMarker.localPosition;
            float expectedExfilSurfaceY =
                HeightAtExterior(PveExfilX, PveExfilZ) + PveMarkerGroundOffset;
            if (Mathf.Abs(exfilLocal.x - PveExfilX) > 0.0001f ||
                Mathf.Abs(exfilLocal.y - expectedExfilSurfaceY) > 0.01f ||
                Mathf.Abs(exfilLocal.z - PveExfilZ) > 0.0001f)
            {
                throw new InvalidOperationException(
                    "Standalone Forest PVE extraction root is not grounded on " +
                    "the authored exterior TerrainData surface: actual=" +
                    exfilLocal.ToString("F6") + ", expectedY=" +
                    expectedExfilSurfaceY.ToString("F6", CultureInfo.InvariantCulture) + ".");
            }
            float exfilMinX = exfilLocal.x + pveExfilTrigger.center.x -
                pveExfilTrigger.size.x * 0.5f;
            float exfilMaxX = exfilLocal.x + pveExfilTrigger.center.x +
                pveExfilTrigger.size.x * 0.5f;
            float exfilMinZ = exfilLocal.z + pveExfilTrigger.center.z -
                pveExfilTrigger.size.z * 0.5f;
            float exfilMaxZ = exfilLocal.z + pveExfilTrigger.center.z +
                pveExfilTrigger.size.z * 0.5f;
            if (exfilMinX < TraversableTerrainMinX ||
                exfilMaxX > TraversableTerrainMaxX ||
                exfilMinZ < TraversableTerrainMinZ ||
                exfilMaxZ > TraversableTerrainMaxZ)
            {
                throw new InvalidOperationException(
                    "Standalone Forest PVE extraction trigger extends outside " +
                    "the bullet-blocking playable wall: x=" + exfilMinX + ".." +
                    exfilMaxX + ", z=" + exfilMinZ + ".." + exfilMaxZ + ".");
            }
            var teamOneMarkers = mapRoot.transform.Cast<Transform>()
                .Where(child => child.name.StartsWith("Team1_Spawn_", StringComparison.Ordinal) ||
                                child.name.StartsWith("Team1_Backup_Spawn_", StringComparison.Ordinal))
                .ToArray();
            var teamTwoMarkers = mapRoot.transform.Cast<Transform>()
                .Where(child => child.name.StartsWith("Team2_Spawn_", StringComparison.Ordinal) ||
                                child.name.StartsWith("Team2_Backup_Spawn_", StringComparison.Ordinal))
                .ToArray();
            if (teamOneMarkers.Length != TeamSpawnCountPerSide ||
                teamTwoMarkers.Length != TeamSpawnCountPerSide)
            {
                throw new InvalidOperationException(
                    "Standalone Forest scene requires exactly ten authored markers per PVP team.");
            }
            if (teamOneMarkers.Any(marker => marker.localPosition.z > PvePlayerSideMaximumZ))
            {
                throw new InvalidOperationException(
                    "Standalone Forest Team 1 markers must stay on the normal PVE-player side.");
            }
            if (teamTwoMarkers.Any(marker => marker.localPosition.z < PveEnemySideMinimumZ))
            {
                throw new InvalidOperationException(
                    "Standalone Forest Team 2 markers must stay on the PVE-enemy side.");
            }
            foreach (var marker in mapRoot.transform.Cast<Transform>().Where(child =>
                         child.name.StartsWith("PVE_EnemySpawn_", StringComparison.Ordinal) ||
                         child.name.StartsWith("PVE_HVTSpawn_", StringComparison.Ordinal)))
            {
                var local = marker.localPosition;
                if (!IsInsidePveMarkerFootprint(local.x, local.z))
                    throw new InvalidOperationException(
                        "Standalone Forest scene contains a PVE marker outside the playable wall clearance: " +
                        marker.name + " at " + local + ".");
            }
            if (sun.GetComponent<Light>()?.type != LightType.Directional ||
                environment.transform.Find("RENDER_PROFILE_NATIVE_OUTDOOR_V1") == null ||
                environment.transform.Find("PVP_MAP_LUT_AgX_Powerful_32_RGBAHalf") == null ||
                environment.transform.Find("DAY_PROFILE_PVP_WOODS_WAREHOUSE") == null ||
                environment.transform.Find("SUN_LUX_30000") == null)
                throw new InvalidOperationException("Standalone Forest scene lost lighting payload ownership metadata.");
            if (metadata.transform.Find("SCENE_CONTRACT_STANDALONE_V1") == null ||
                metadata.transform.Find("SPAWN_SET_forest-pvp") == null ||
                metadata.transform.Find("SPAWN_SET_forest-pve") == null ||
                metadata.transform.Find("PVE_ENEMY_RANGE_10_60") == null ||
                metadata.transform.Find("PVE_STANDARD_EXTRACTION_15_SECONDS") == null)
                throw new InvalidOperationException("Standalone Forest scene lost package/spawn-set metadata.");

            File.WriteAllText(
                reportPath,
                "sceneBundle=" + StandaloneSceneBundleName + Environment.NewLine +
                "scenePath=" + scenePaths[0] + Environment.NewLine +
                "mapRoot=" + mapRoot.name + Environment.NewLine +
                "colliders=" + mapRoot.GetComponentsInChildren<Collider>(true).Length + Environment.NewLine +
                "nativeBarberryVisionBlockers=" + nativeVegetationVisionBlockers +
                    "; direct=" + DirectBarberryVisionBlockerCount +
                    "; perimeter=" + PerimeterBarberryVisionBlockerCount +
                    "; layer=18:AI_VisionBlock" + Environment.NewLine +
                "directionalLight=Nice Sun (serialized fallback)" + Environment.NewLine +
                "runtimeRenderProfile=native-outdoor-v1 (explicit scene marker)" + Environment.NewLine +
                "lightingPayload=" + DayLightingProfilePayloadPath + Environment.NewLine +
                "tonemapLut=" + PvpMapTonemapLutAssetPath + Environment.NewLine +
                "spawnSets=forest-pvp,forest-pve" + Environment.NewLine +
                "team1Markers=" + teamOneMarkers.Length +
                    "; pvePlayerSideZMaximum=" + PvePlayerSideMaximumZ.ToString("F1", CultureInfo.InvariantCulture) + Environment.NewLine +
                "team2Markers=" + teamTwoMarkers.Length +
                    "; pveEnemySideZMinimum=" + PveEnemySideMinimumZ.ToString("F1", CultureInfo.InvariantCulture) + Environment.NewLine +
                "pveEnemyMarkers=" + pveEnemyMarkers +
                    "; selectableRange=" + PveEnemySelectableMinimum + "-" + PveEnemySelectableMaximum +
                    "; absoluteCap=" + PveEnemySelectableMaximum +
                    "; terrainGrounded=true" +
                    "; minimumPlanarSeparation=" +
                    pveEnemyMinimumPlanarSeparation.ToString("F3", CultureInfo.InvariantCulture) + "m" + Environment.NewLine +
                "pveHvtMarkers=" + pveHvtMarkers + Environment.NewLine +
                "pveExfilMarker=" + pveExfilMarker.name +
                    "; position=" + exfilLocal.ToString("F3") +
                    "; triggerCenter=" + pveExfilTrigger.center.ToString("F6") +
                    "; triggerSize=" + pveExfilTrigger.size.ToString("F6") +
                    "; timerSeconds=" + PveExtractionSeconds.ToString("F1", CultureInfo.InvariantCulture) +
                    "; source=installed-level16" + Environment.NewLine +
                "standalone=true" + Environment.NewLine);
        }
        finally
        {
            sceneBundle.Unload(unloadAllLoadedObjects: false);
            assetBundle.Unload(unloadAllLoadedObjects: false);
        }
    }

    private static Texture3D EnsurePvpMapTonemapLutAsset()
    {
        AssetDatabase.ImportAsset(PvpMapTonemapLutRawPath, ImportAssetOptions.ForceSynchronousImport);
        if (!File.Exists(PvpMapTonemapLutRawPath))
            throw new FileNotFoundException("The extracted PVP-map AgX LUT payload is missing.", PvpMapTonemapLutRawPath);
        var raw = File.ReadAllBytes(PvpMapTonemapLutRawPath);
        if (raw.Length != PvpMapTonemapLutByteCount)
            throw new InvalidOperationException(
                "PVP-map AgX LUT payload is " + raw.Length + " bytes; expected " + PvpMapTonemapLutByteCount +
                " for a " + PvpMapTonemapLutDimension + "^3 RGBAHalf Texture3D.");

        var texture = AssetDatabase.LoadAssetAtPath<Texture3D>(PvpMapTonemapLutAssetPath);
        if (texture == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PvpMapTonemapLutAssetPath) ?? NativeAssetRoot);
            texture = new Texture3D(
                PvpMapTonemapLutDimension,
                PvpMapTonemapLutDimension,
                PvpMapTonemapLutDimension,
                TextureFormat.RGBAHalf,
                mipChain: false)
            {
                name = "PVPMap_AgX_Powerful_LUT",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 0
            };
            AssetDatabase.CreateAsset(texture, PvpMapTonemapLutAssetPath);
        }
        else if (texture.width != PvpMapTonemapLutDimension || texture.height != PvpMapTonemapLutDimension ||
                 texture.depth != PvpMapTonemapLutDimension || texture.format != TextureFormat.RGBAHalf)
        {
            throw new InvalidOperationException(
                "Existing PVP-map tonemap LUT has an unexpected shape/format: " +
                texture.width + "x" + texture.height + "x" + texture.depth + " " + texture.format + ".");
        }

        // Unity 6000 exposes Texture3D.SetPixelData rather than the
        // Texture2D-style LoadRawTextureData overload.  The source payload is
        // already exactly one 32^3 RGBAHalf mip in Unity's native byte order.
        texture.SetPixelData(raw, mipLevel: 0);
        texture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        EditorUtility.SetDirty(texture);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(PvpMapTonemapLutAssetPath, ImportAssetOptions.ForceSynchronousImport);
        return texture;
    }

    private static void PreparePrefabForRuntimeMaterialPacking()
    {
        Directory.CreateDirectory(RuntimeSafeMaterialDirectory);
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var previousLibrary = root.transform.Find(NativeMaterialLibraryName);
            if (previousLibrary != null)
                UnityEngine.Object.DestroyImmediate(previousLibrary.gameObject);
            // A previously packed prefab already points at proxy assets, so
            // walking only its current renderer materials cannot refresh a
            // proxy after its native source contract changes. Rebuild the
            // targeted Pine_var10/11 proxies explicitly before the renderer
            // pass; their existing asset identities remain stable.
            foreach (var path in AdditionalNativeMaterialPaths)
            {
                var source = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (source == null)
                    throw new InvalidOperationException("Required targeted native pine material is missing: " + path);
                CreateOrReplaceRuntimeSafeMaterialProxy(source);
            }
            var proxies = new Dictionary<Material, Material>();
            var changed = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var materialChanged = false;
                for (var index = 0; index < materials.Length; index++)
                {
                    var original = materials[index];
                    if (!NeedsRuntimeSafeMaterialProxy(original))
                        continue;

                    if (!proxies.TryGetValue(original, out var proxy))
                    {
                        proxy = CreateOrReplaceRuntimeSafeMaterialProxy(original);
                        proxies[original] = proxy;
                    }

                    if (proxy != null && materials[index] != proxy)
                    {
                        materials[index] = proxy;
                        materialChanged = true;
                        changed++;
                    }
                }

                if (materialChanged)
                    renderer.sharedMaterials = materials;
            }

            var libraryCount = AddNativeMaterialLibrary(root.transform);
            // Save even when all renderer references were already proxies: the
            // inactive library carries the original serialized OPERATOR
            // Material property tables for the runtime shader repair.
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("Native forest runtime-safe material packing: replacements=" + changed + ", proxies=" + proxies.Count + ", rawMaterialLibrary=" + libraryCount + ".");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static int AddNativeMaterialLibrary(Transform parent)
    {
        var library = new GameObject(NativeMaterialLibraryName);
        library.transform.SetParent(parent, false);
        // A MeshRenderer serializes its material references even without a
        // visible mesh.  Keeping this root inactive makes it a dependency
        // library, never scene geometry.
        library.AddComponent<MeshFilter>();
        var renderer = library.AddComponent<MeshRenderer>();
        var directMaterialDirectory = NativeAssetRoot + "/Material";
        var materials = new List<Material>();
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { directMaterialDirectory }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path) ||
                !string.Equals(Path.GetDirectoryName(path)?.Replace('\\', '/'), directMaterialDirectory, StringComparison.OrdinalIgnoreCase))
                continue;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null || material.name.StartsWith("NATIVE_PROXY_", StringComparison.OrdinalIgnoreCase))
                continue;
            materials.Add(material);
        }
        // Targeted LOD0 pine materials deliberately live beside their source
        // mesh/texture closure instead of polluting the bulk extracted
        // material folder. Keep those exact source records in the inactive
        // runtime library too; the player-side shader repair uses their names
        // to apply the measured pine needle/bark/trunk BotD profiles.
        foreach (var path in AdditionalNativeMaterialPaths)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
                throw new InvalidOperationException("Required targeted native pine material is missing: " + path);
            if (!materials.Contains(material))
                materials.Add(material);
        }
        materials.Sort((left, right) => string.Compare(left.name, right.name, StringComparison.OrdinalIgnoreCase));
        renderer.sharedMaterials = materials.ToArray();
        library.SetActive(false);
        return materials.Count;
    }

    private static bool NeedsRuntimeSafeMaterialProxy(Material material)
    {
        if (material == null)
            return false;
        var path = AssetDatabase.GetAssetPath(material);
        if (string.IsNullOrEmpty(path) || !path.StartsWith(NativeAssetRoot, StringComparison.OrdinalIgnoreCase))
            return false;
        return !material.name.StartsWith("NATIVE_PROXY_", StringComparison.OrdinalIgnoreCase);
    }

    private static Material CreateOrReplaceRuntimeSafeMaterialProxy(Material source)
    {
        var sourcePath = AssetDatabase.GetAssetPath(source);
        var sourceKey = Hash128.Compute(sourcePath).ToString().Substring(0, 10);
        var sourceName = SanitizeAssetName(source.name);
        var path = RuntimeSafeMaterialDirectory + "/NATIVE_PROXY_" + sourceName + "_" + sourceKey + ".mat";
        var shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Transparent Cutout") ?? Shader.Find("Unlit/Texture");
        if (shader == null)
            throw new InvalidOperationException("No Unity-compatible shader is available for native material proxy " + source.name + ".");

        var proxy = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (proxy == null)
        {
            proxy = new Material(shader);
            AssetDatabase.CreateAsset(proxy, path);
        }
        else
        {
            proxy.shader = shader;
        }

        proxy.name = "NATIVE_PROXY_" + source.name;
        var baseColor = FirstTexture(source, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap");
        var normal = FirstTexture(source, "_NormalMap", "_BumpMap", "_NormalMapOS", "_BentNormalMap");
        var mask = FirstTexture(source, "_MaskMap", "_MetallicGlossMap");
        var scotsPineBranch = source.name.Equals("branches_BakedWind_25m", StringComparison.OrdinalIgnoreCase);
        var scotsPineTrunk = source.name.Equals("trunk_noDisplacement_BakedWind_25m", StringComparison.OrdinalIgnoreCase);
        proxy.SetTexture("_MainTex", baseColor);
        proxy.SetTexture("_BumpMap", normal);
        proxy.SetTexture("_MetallicGlossMap", mask);
        // Standard cannot serialize OPERATOR's custom _ThicknessMap or
        // _HeightMap property names.  For the two mature Scots-pine records
        // only, retain their exact texture references in portable Standard
        // slots that do serialize. The runtime recognises these named
        // profiles and restores them to the live BotD properties; the proxy
        // itself is never the final in-game material.
        if (scotsPineBranch)
        {
            proxy.SetTexture("_EmissionMap", FirstTexture(source, "_ThicknessMap"));
            proxy.SetColor("_EmissionColor", Color.black);
        }
        if (scotsPineTrunk)
            proxy.SetTexture("_ParallaxMap", FirstTexture(source, "_HeightMap"));
        if (normal != null)
        {
            proxy.EnableKeyword("_NORMALMAP");
            proxy.SetFloat("_BumpScale", Mathf.Max(0.01f, GetSerializedMaterialFloat(
                source,
                "_NormalScale",
                GetMaterialFloat(source, "_BumpScale", 1f))));
        }
        else
            proxy.DisableKeyword("_NORMALMAP");

        // Missing-shader imports report their tint as black, but the original
        // YAML still contains the authored HDRP base colour.  Preserve that
        // value in the Standard proxy so the runtime HDRP repair can recreate
        // the official material's foliage tint instead of flattening every
        // leaf card to neutral white.
        proxy.SetColor("_Color", GetSerializedMaterialColor(
            source,
            "_BaseColor",
            GetSerializedMaterialColor(source, "_Color", Color.white)));
        proxy.SetFloat("_Glossiness", GetSerializedMaterialFloat(
            source,
            "_Smoothness",
            GetSerializedMaterialFloat(
                source,
                "_Glossiness",
                GetMaterialFloat(source, "_Glossiness", 0.28f))));
        proxy.SetFloat("_Metallic", GetSerializedMaterialFloat(
            source,
            "_Metallic",
            GetMaterialFloat(source, "_Metallic", 0f)));

        if (NeedsFoliageCutout(source))
        {
            proxy.SetFloat("_Mode", 1f);
            // The imported shader can no longer enumerate HDRP properties,
            // but the extracted .mat remains readable YAML. Preserve each
            // original leaf/card cutoff instead of flattening all foliage to
            // one generic value; this is what keeps oak, pine, grass and bush
            // silhouettes looking like their in-game versions.
            proxy.SetFloat("_Cutoff", GetSerializedMaterialFloat(
                source,
                "_AlphaCutoff",
                GetSerializedMaterialFloat(source, "_Cutoff", GetMaterialFloat(source, "_Cutoff", 0.38f))));
            proxy.SetOverrideTag("RenderType", "TransparentCutout");
            proxy.renderQueue = 2450;
            proxy.EnableKeyword("_ALPHATEST_ON");
        }
        else
        {
            proxy.SetFloat("_Mode", 0f);
            proxy.SetOverrideTag("RenderType", "Opaque");
            proxy.renderQueue = -1;
            proxy.DisableKeyword("_ALPHATEST_ON");
        }

        EditorUtility.SetDirty(proxy);
        return proxy;
    }

    private static Texture FirstTexture(Material material, params string[] properties)
    {
        foreach (var property in properties)
        {
            // The raw material YAML is the authoritative reference.  A
            // missing-shader import can return a same-named duplicate texture
            // from Material.GetTexture even when the serialized native GUID
            // points to a different normal/mask asset.  That was observed on
            // MixedGrass and silently replaced its native normal map. Prefer
            // the exact serialized binding, then use the live material only
            // as a fallback for ordinary Unity-authored materials.
            var serializedTexture = GetSerializedMaterialTexture(material, property);
            if (serializedTexture != null)
                return serializedTexture;
            try
            {
                var texture = material.GetTexture(property);
                if (texture != null)
                    return texture;
            }
            catch
            {
                // Extracted HDRP materials can expose their serialized maps
                // while rejecting unrelated shader-property queries. Fall
                // through to the YAML binding below rather than losing the
                // map when the authoring project does not have OPERATOR's
                // custom foliage shader installed.
            }

        }
        return null;
    }

    private static Texture GetSerializedMaterialTexture(Material material, string property)
    {
        var path = material == null ? null : AssetDatabase.GetAssetPath(material);
        if (string.IsNullOrEmpty(path) || !File.Exists(path) || string.IsNullOrEmpty(property))
            return null;
        try
        {
            // The extracted material YAML still has the original texture GUID
            // even when Unity imports its custom game shader as an error
            // shader. Material.GetTexture then returns null for legitimate
            // properties such as Oak_White_Desktop_Forest_Mat._NormalMap.
            // Resolve the exact serialized reference so the Standard proxy and
            // the later HDRP runtime repair retain the source normal/mask map.
            var text = File.ReadAllText(path);
            var pattern = @"(?ms)^\s*" + Regex.Escape(property) + @":\s*\r?\n\s*m_Texture:\s*\{[^}]*\bguid:\s*([0-9a-fA-F]{32})";
            var match = Regex.Match(text, pattern);
            if (!match.Success)
                return null;
            var texturePath = AssetDatabase.GUIDToAssetPath(match.Groups[1].Value);
            if (string.IsNullOrEmpty(texturePath))
                return null;
            var texture = AssetDatabase.LoadAssetAtPath<Texture>(texturePath);
            if (texture != null)
                return texture;
            // Some extracted PNGs have a valid GUID before Unity has created
            // their import artifact because no surviving proxy referenced them
            // in a previous build. Force that one source map to import, then
            // retry instead of silently emitting a null normal-map binding.
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            texture = AssetDatabase.LoadAssetAtPath<Texture>(texturePath);
            if (texture == null)
                Debug.LogWarning("Serialized native texture GUID resolved but could not load after import: " + texturePath + " for " + property + " on " + path + ".");
            return texture;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Could not resolve serialized native texture " + property + " from " + path + ": " + ex.Message);
            return null;
        }
    }

    private static float GetMaterialFloat(Material material, string property, float fallback)
    {
        try { return material.GetFloat(property); }
        catch { return fallback; }
    }

    private static float GetSerializedMaterialFloat(Material material, string property, float fallback)
    {
        var path = material == null ? null : AssetDatabase.GetAssetPath(material);
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return fallback;
        try
        {
            foreach (var line in File.ReadLines(path))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("- ", StringComparison.Ordinal))
                    trimmed = trimmed.Substring(2).TrimStart();
                if (!trimmed.StartsWith(property + ":", StringComparison.Ordinal))
                    continue;
                var value = trimmed.Substring(property.Length + 1).Trim();
                if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                    return parsed;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Could not read native material property " + property + " from " + path + ": " + ex.Message);
        }
        return fallback;
    }

    private static Color GetSerializedMaterialColor(Material material, string property, Color fallback)
    {
        var path = material == null ? null : AssetDatabase.GetAssetPath(material);
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return fallback;
        try
        {
            foreach (var line in File.ReadLines(path))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("- ", StringComparison.Ordinal))
                    trimmed = trimmed.Substring(2).TrimStart();
                if (!trimmed.StartsWith(property + ":", StringComparison.Ordinal))
                    continue;
                var value = trimmed.Substring(property.Length + 1).Trim();
                if (!value.StartsWith("{", StringComparison.Ordinal) || !value.EndsWith("}", StringComparison.Ordinal))
                    continue;
                var color = fallback;
                var parsedAnyChannel = false;
                foreach (var part in value.Substring(1, value.Length - 2).Split(','))
                {
                    var pair = part.Split(new[] { ':' }, 2);
                    if (pair.Length != 2)
                        continue;
                    if (!float.TryParse(pair[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var channel))
                        continue;
                    switch (pair[0].Trim())
                    {
                        case "r": color.r = channel; parsedAnyChannel = true; break;
                        case "g": color.g = channel; parsedAnyChannel = true; break;
                        case "b": color.b = channel; parsedAnyChannel = true; break;
                        case "a": color.a = channel; parsedAnyChannel = true; break;
                    }
                }
                if (parsedAnyChannel)
                    return color;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Could not read native material color " + property + " from " + path + ": " + ex.Message);
        }
        return fallback;
    }

    private static Color GetMaterialColor(Material material, string property, Color fallback)
    {
        try { return material.GetColor(property); }
        catch { return fallback; }
    }

    private static bool NeedsFoliageCutout(Material material)
    {
        var name = material == null ? string.Empty : material.name ?? string.Empty;
        // OPERATOR uses Pine/BakedWind naming on both foliage cards and
        // opaque bark/trunk meshes. The transport material must preserve that
        // distinction so no opaque pine submesh spends even one frame on a
        // cutout queue before the live-game shader repair runs.
        if (name.IndexOf("Bark", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Trunk", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Stump", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        return name.IndexOf("Branch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Billboard", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Pine", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Oak", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Leaf", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Grass", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("Juniper", StringComparison.OrdinalIgnoreCase) >= 0 ||
               name.IndexOf("BakedWind", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string SanitizeAssetName(string name)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars())
            name = name.Replace(invalid, '_');
        return name.Replace(' ', '_');
    }

    private static List<string> CollectNativeTextureAssetPaths(GameObject prefab)
    {
        var texturePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var materialPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
        {
            foreach (var material in renderer.sharedMaterials)
            {
                if (material == null)
                    continue;

                var materialPath = AssetDatabase.GetAssetPath(material);
                if (string.IsNullOrEmpty(materialPath) || !materialPaths.Add(materialPath))
                    continue;

                // GetDependencies sees serialized m_SavedProperties even when
                // the source shader imported as InternalErrorShader.  The
                // direct property scan is retained as a safety net for Unity
                // versions that do not expose those links through the normal
                // dependency graph.
                foreach (var dependency in AssetDatabase.GetDependencies(materialPath, true))
                    AddTextureAssetPath(dependency, texturePaths);

                foreach (var property in new[]
                {
                    "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap",
                    "_NormalMap", "_BumpMap", "_MaskMap", "_MetallicGlossMap",
                    "_DetailMap", "_DetailAlbedoMap", "_EmissionMap", "_ThicknessMap",
                    "_HeightMap", "_BentNormalMap"
                })
                {
                    try
                    {
                        var texture = material.GetTexture(property);
                        if (texture != null)
                            AddTextureAssetPath(AssetDatabase.GetAssetPath(texture), texturePaths);
                    }
                    catch
                    {
                        // Invalid source shaders can reject a queried property;
                        // the serialized-dependency pass above remains valid.
                    }
                }
            }
        }

        // TerrainData does not expose its TerrainLayer textures through a
        // MeshRenderer. Include the full serialized terrain dependency graph
        // explicitly so the native grass/dirt/rock layers and their normals
        // cannot be stripped from the bundle when their InTerra shader is
        // unavailable in this isolated Unity authoring project.
        foreach (var terrain in prefab.GetComponentsInChildren<Terrain>(true))
        {
            if (terrain == null)
                continue;
            var terrainDataPath = terrain.terrainData == null ? string.Empty : AssetDatabase.GetAssetPath(terrain.terrainData);
            if (!string.IsNullOrEmpty(terrainDataPath))
            {
                foreach (var dependency in AssetDatabase.GetDependencies(terrainDataPath, true))
                    AddTextureAssetPath(dependency, texturePaths);
            }
            var template = terrain.materialTemplate;
            var templatePath = template == null ? string.Empty : AssetDatabase.GetAssetPath(template);
            if (!string.IsNullOrEmpty(templatePath) && materialPaths.Add(templatePath))
            {
                foreach (var dependency in AssetDatabase.GetDependencies(templatePath, true))
                    AddTextureAssetPath(dependency, texturePaths);
            }
        }

        // Unity can list TerrainData in an AssetBundle manifest while omitting
        // its native object at load time. These data textures are explicit
        // bundle roots, not inferred shader dependencies, so the BepInEx
        // loader can deterministically reconstruct the authored terrain.
        foreach (var payloadPath in new[] { TerrainHeightPayloadPath, TerrainWeightsPayloadPath })
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(payloadPath) == null)
                throw new InvalidOperationException("Runtime terrain payload is missing: " + payloadPath);
            texturePaths.Add(payloadPath);
        }

        if (texturePaths.Count == 0)
            throw new InvalidOperationException("No native material textures were found for the direct forest bundle.");

        var ordered = texturePaths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToList();
        Debug.Log("Native forest texture packaging: materials=" + materialPaths.Count + ", textures=" + ordered.Count + ".");
        return ordered;
    }

    private static void AddTextureAssetPath(string path, ISet<string> destination)
    {
        if (string.IsNullOrEmpty(path))
            return;
        if (AssetDatabase.LoadAssetAtPath<Texture>(path) != null)
            destination.Add(path);
    }

    private static void ConfigureRuntimeTextureImporters(IEnumerable<string> texturePaths)
    {
        var updated = 0;
        foreach (var path in texturePaths)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                continue;

            // These are numerical TerrainData payloads. Their importer is
            // deliberately linear, point-sampled, readable and uncompressed;
            // never fold them into the visual-texture quality pass below.
            if (IsRuntimeTerrainPayloadPath(path))
            {
                ConfigureRuntimeTerrainPayloadImporter(path);
                continue;
            }

            // Do not downsample a bundled game texture.  The highest selected
            // native source resolution is 4K, including foliage alpha cards,
            // bark, rocks, sandbags, and terrain source maps.
            var maximumSize = path.StartsWith(TextureDirectory, StringComparison.OrdinalIgnoreCase)
                ? 4096
                : RuntimeTextureMaxSize;
            // The pine atlas alpha is almost entirely binary and its needles
            // are only a few texels wide. Ordinary generated mips average
            // those texels below the native 0.6 cutout, so the sparsest lower
            // crown cards disappear first. Preserve the source silhouette's
            // alpha coverage across the mip chain, matching the live cutout.
            var preservePineNeedleCoverage = string.Equals(
                Path.GetFileName(path),
                PineNeedleBaseColorFileName,
                StringComparison.OrdinalIgnoreCase);
            var platform = importer.GetPlatformTextureSettings("Standalone");
            var needsUpdate = importer.maxTextureSize != maximumSize ||
                               importer.textureCompression != TextureImporterCompression.CompressedHQ ||
                               importer.compressionQuality != RuntimeTextureCompressionQuality ||
                               !importer.mipmapEnabled ||
                               importer.streamingMipmaps ||
                               importer.filterMode != FilterMode.Trilinear ||
                               importer.anisoLevel != RuntimeTextureAnisoLevel ||
                               (preservePineNeedleCoverage &&
                                (!importer.mipMapsPreserveCoverage ||
                                 Math.Abs(importer.alphaTestReferenceValue - PineNeedleAlphaCoverageReference) > 0.0001f)) ||
                               (!platform.overridden ||
                                platform.maxTextureSize != maximumSize ||
                                platform.textureCompression != TextureImporterCompression.CompressedHQ ||
                                platform.compressionQuality != RuntimeTextureCompressionQuality);
            if (!needsUpdate)
                continue;

            importer.maxTextureSize = maximumSize;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.compressionQuality = RuntimeTextureCompressionQuality;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = RuntimeTextureAnisoLevel;
            if (preservePineNeedleCoverage)
            {
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = PineNeedleAlphaCoverageReference;
            }
            platform.name = "Standalone";
            platform.overridden = true;
            platform.maxTextureSize = maximumSize;
            platform.textureCompression = TextureImporterCompression.CompressedHQ;
            platform.compressionQuality = RuntimeTextureCompressionQuality;
            platform.crunchedCompression = false;
            importer.SetPlatformTextureSettings(platform);
            importer.SaveAndReimport();
            updated++;
        }

        if (updated > 0)
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("Native forest runtime texture settings: updated=" + updated + ", maxSize=" + RuntimeTextureMaxSize + ", compressionQuality=" + RuntimeTextureCompressionQuality + ", trilinear=true, aniso=" + RuntimeTextureAnisoLevel + ".");
    }

    private static int CountSlots(Transform root, string prefix)
    {
        var count = 0;
        foreach (var candidate in root.GetComponentsInChildren<Transform>(true))
        {
            if (candidate != root && candidate.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                count++;
        }
        return count;
    }

    private static int CountDirectNativePrefabs(Transform root, bool trees)
    {
        var count = 0;
        for (var index = 0; index < root.childCount; index++)
        {
            var candidate = root.GetChild(index);
            if (candidate == null)
                continue;
            var name = candidate.name;
            var looksLikeTree = name.StartsWith("NATIVE_TREE_", StringComparison.OrdinalIgnoreCase) ||
                                name.IndexOf("oak", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                name.IndexOf("pine", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                name.IndexOf("tree", StringComparison.OrdinalIgnoreCase) >= 0;
            var looksLikeBush = name.StartsWith("NATIVE_BUSH_", StringComparison.OrdinalIgnoreCase) ||
                                name.IndexOf("bush", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 name.IndexOf("barberry", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 name.IndexOf("juniper", StringComparison.OrdinalIgnoreCase) >= 0;
            if (((trees && looksLikeTree) || (!trees && looksLikeBush)) && HasCompleteNativeVisual(candidate))
                count++;
        }
        return count;
    }

    private static Mesh CreateOrReplaceTerrainFallbackMesh()
    {
        if (AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath) != null)
            AssetDatabase.DeleteAsset(MeshPath);

        var vertexCount = (TerrainFallbackXSegments + 1) * (TerrainFallbackZSegments + 1);
        var vertices = new Vector3[vertexCount];
        var uvs = new Vector2[vertexCount];
        var triangles = new List<int>(TerrainFallbackXSegments * TerrainFallbackZSegments * 6);
        for (var z = 0; z <= TerrainFallbackZSegments; z++)
        {
            var normalizedZ = z / (float)TerrainFallbackZSegments;
            var worldZ = Mathf.Lerp(NativeTerrainMinZ, NativeTerrainMaxZ, normalizedZ);
            for (var x = 0; x <= TerrainFallbackXSegments; x++)
            {
                var normalizedX = x / (float)TerrainFallbackXSegments;
                var worldX = Mathf.Lerp(NativeTerrainMinX, NativeTerrainMaxX, normalizedX);
                var index = z * (TerrainFallbackXSegments + 1) + x;
                vertices[index] = new Vector3(worldX, HeightAtExterior(worldX, worldZ), worldZ);
                uvs[index] = new Vector2(normalizedX, normalizedZ);
            }
        }

        for (var z = 0; z < TerrainFallbackZSegments; z++)
        {
            for (var x = 0; x < TerrainFallbackXSegments; x++)
            {
                var a = z * (TerrainFallbackXSegments + 1) + x;
                var b = a + 1;
                var c = a + TerrainFallbackXSegments + 1;
                var d = c + 1;
                triangles.Add(a);
                triangles.Add(c);
                triangles.Add(b);
                triangles.Add(b);
                triangles.Add(c);
                triangles.Add(d);
            }
        }

        var mesh = new Mesh
        {
            name = "UkrainianForest_ExpandedTerrain_RenderFallback",
            indexFormat = IndexFormat.UInt32,
            vertices = vertices,
            uv = uvs,
            triangles = triangles.ToArray()
        };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, MeshPath);
        return mesh;
    }

    private static TerrainData CreateOrReplaceNativeTerrainData()
    {
        if (AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataPath) != null)
            AssetDatabase.DeleteAsset(TerrainDataPath);

        var data = new TerrainData
        {
            name = "UkrainianForest_ExpandedHills_TerrainData",
            heightmapResolution = TerrainHeightmapResolution,
            alphamapResolution = TerrainAlphamapResolution,
            baseMapResolution = 2048,
            size = new Vector3(NativeTerrainWidth, TerrainHeightRange, NativeTerrainLength)
        };
        data.SetDetailResolution(TerrainDetailResolution, TerrainDetailResolutionPerPatch);

        var heights = new float[TerrainHeightmapResolution, TerrainHeightmapResolution];
        for (var z = 0; z < TerrainHeightmapResolution; z++)
        {
            var worldZ = Mathf.Lerp(NativeTerrainMinZ, NativeTerrainMaxZ, z / (float)(TerrainHeightmapResolution - 1));
            for (var x = 0; x < TerrainHeightmapResolution; x++)
            {
                var worldX = Mathf.Lerp(NativeTerrainMinX, NativeTerrainMaxX, x / (float)(TerrainHeightmapResolution - 1));
                heights[z, x] = Mathf.Clamp01((HeightAtExterior(worldX, worldZ) - TerrainHeightBaseY) / TerrainHeightRange);
            }
        }
        data.SetHeights(0, 0, heights);

        var grass = RequireReadableNativeTexture("Floor_Grass_BaseColor.png");
        var dirt = RequireReadableNativeTexture("Dirt_0.png");
        var rock = RequireReadableNativeTexture("Floor_Rock_Gray_BaseColor.png");
        var grassNormal = RequireReadableNativeTexture("Floor_Grass_Normal.png");
        var rockNormal = RequireReadableNativeTexture("Floor_Rock_Gray_Normal.png");
        data.terrainLayers = new[]
        {
            CreateOrReplaceTerrainLayer("UkrainianForest_Grass", grass, grassNormal, RequireReadableNativeTexture(ForestTerrainGrassMaskFileName), new Vector2(4.88f, 5.78f), 0.82f),
            CreateOrReplaceTerrainLayer("UkrainianForest_Dirt", dirt, grassNormal, RequireReadableNativeTexture(ForestTerrainDirtMaskFileName), new Vector2(5.95f, 4.74f), 0.58f),
            CreateOrReplaceTerrainLayer("UkrainianForest_Rock", rock, rockNormal, RequireReadableNativeTexture(ForestTerrainRockMaskFileName), new Vector2(4.25f, 5.21f), 0.86f)
        };

        var alphamaps = new float[TerrainAlphamapResolution, TerrainAlphamapResolution, 3];
        for (var z = 0; z < TerrainAlphamapResolution; z++)
        {
            var worldZ = Mathf.Lerp(NativeTerrainMinZ, NativeTerrainMaxZ, z / (float)(TerrainAlphamapResolution - 1));
            for (var x = 0; x < TerrainAlphamapResolution; x++)
            {
                var worldX = Mathf.Lerp(NativeTerrainMinX, NativeTerrainMaxX, x / (float)(TerrainAlphamapResolution - 1));
                var weights = GetSurfaceBlendWeights(worldX, worldZ, true);
                alphamaps[z, x, 0] = weights.x;
                alphamaps[z, x, 1] = weights.y;
                alphamaps[z, x, 2] = weights.z;
            }
        }
        data.SetAlphamaps(0, 0, alphamaps);
        data.wavingGrassStrength = 0.12f;
        data.wavingGrassAmount = 0.18f;
        data.wavingGrassSpeed = 0.55f;
        AssetDatabase.CreateAsset(data, TerrainDataPath);
        AssetDatabase.SaveAssets();
        return data;
    }

    /// <summary>
    /// Exports the exact authored TerrainData samples to runtime-readable,
    /// lossless linear textures.  The height map stores one normalized sample
    /// in R/G as an unsigned 16-bit integer; the surface map stores the three
    /// normalized TerrainLayer weights in RGB.  Do not make these sRGB,
    /// compressed, mipmapped, or non-readable: they are data, not art.
    /// </summary>
    private static void CreateOrReplaceRuntimeTerrainPayloads(TerrainData data)
    {
        if (data == null)
            throw new InvalidOperationException("Cannot export a null TerrainData runtime payload.");
        Directory.CreateDirectory(TerrainRuntimePayloadDirectory);

        var heightResolution = data.heightmapResolution;
        if (heightResolution < 2)
            throw new InvalidOperationException("TerrainData has an invalid heightmap resolution for runtime export: " + heightResolution + ".");
        var heights = data.GetHeights(0, 0, heightResolution, heightResolution);
        var heightPixels = new Color32[heightResolution * heightResolution];
        for (var z = 0; z < heightResolution; z++)
        {
            for (var x = 0; x < heightResolution; x++)
            {
                var encoded = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(heights[z, x]) * 65535f), 0, 65535);
                heightPixels[z * heightResolution + x] = new Color32(
                    (byte)(encoded >> 8),
                    (byte)(encoded & 0xff),
                    0,
                    255);
            }
        }
        WriteRuntimeTerrainPayloadTexture(TerrainHeightPayloadPath, heightResolution, heightResolution, heightPixels);

        var alphaResolution = data.alphamapResolution;
        var layerCount = data.alphamapLayers;
        if (alphaResolution < 2 || layerCount < 3)
        {
            throw new InvalidOperationException(
                "TerrainData has an invalid surface blend payload. alphaResolution=" + alphaResolution +
                ", layers=" + layerCount + ".");
        }
        var alphamaps = data.GetAlphamaps(0, 0, alphaResolution, alphaResolution);
        var weightPixels = new Color32[alphaResolution * alphaResolution];
        for (var z = 0; z < alphaResolution; z++)
        {
            for (var x = 0; x < alphaResolution; x++)
            {
                var grass = Mathf.Clamp01(alphamaps[z, x, 0]);
                var dirt = Mathf.Clamp01(alphamaps[z, x, 1]);
                var rock = Mathf.Clamp01(alphamaps[z, x, 2]);
                var sum = grass + dirt + rock;
                if (sum <= 0.00001f)
                {
                    grass = 1f;
                    dirt = 0f;
                    rock = 0f;
                }
                else
                {
                    grass /= sum;
                    dirt /= sum;
                    rock /= sum;
                }
                weightPixels[z * alphaResolution + x] = new Color32(
                    (byte)Mathf.Clamp(Mathf.RoundToInt(grass * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(dirt * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(rock * 255f), 0, 255),
                    255);
            }
        }
        WriteRuntimeTerrainPayloadTexture(TerrainWeightsPayloadPath, alphaResolution, alphaResolution, weightPixels);
        Debug.Log(
            "Exported lossless runtime TerrainData payloads: height=" + heightResolution + " RG16, surface=" +
            alphaResolution + " RGB, layers=" + layerCount + ".");
    }

    private static void WriteRuntimeTerrainPayloadTexture(string assetPath, int width, int height, Color32[] pixels)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
        {
            name = Path.GetFileNameWithoutExtension(assetPath),
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        try
        {
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            File.WriteAllBytes(Path.GetFullPath(assetPath), texture.EncodeToPNG());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(texture);
        }

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        ConfigureRuntimeTerrainPayloadImporter(assetPath);
        var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        if (imported == null || imported.width != width || imported.height != height)
        {
            throw new InvalidOperationException(
                "Runtime terrain payload did not import at its authored resolution: " + assetPath +
                ", expected=" + width + "x" + height + ", actual=" +
                (imported == null ? "<null>" : imported.width + "x" + imported.height) + ".");
        }
    }

    private static void ConfigureRuntimeTerrainPayloadImporter(string assetPath)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
            throw new InvalidOperationException("Runtime terrain payload has no TextureImporter: " + assetPath);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = false;
        importer.alphaIsTransparency = false;
        // Heightmaps are deliberately 513x513.  Unity's default NPOT import
        // policy can silently rescale that to 512x512, which destroys the
        // one-to-one TerrainData contract required by runtime reconstruction.
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.isReadable = true;
        importer.mipmapEnabled = false;
        importer.streamingMipmaps = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.filterMode = FilterMode.Point;
        importer.anisoLevel = 0;
        importer.maxTextureSize = 2048;
        var platform = importer.GetPlatformTextureSettings("Standalone");
        platform.overridden = true;
        platform.maxTextureSize = 2048;
        platform.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SetPlatformTextureSettings(platform);
        importer.SaveAndReimport();
    }

    private static bool IsRuntimeTerrainPayloadPath(string path)
    {
        return string.Equals(path, TerrainHeightPayloadPath, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(path, TerrainWeightsPayloadPath, StringComparison.OrdinalIgnoreCase);
    }

    private static TerrainLayer CreateOrReplaceTerrainLayer(
        string name,
        Texture2D diffuse,
        Texture2D normal,
        Texture2D mask,
        Vector2 tileSize,
        float normalScale)
    {
        var path = TerrainLayerDirectory + "/" + name + ".terrainlayer";
        var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (layer == null)
        {
            layer = new TerrainLayer { name = name };
            AssetDatabase.CreateAsset(layer, path);
        }
        layer.diffuseTexture = diffuse;
        layer.normalMapTexture = normal;
        layer.maskMapTexture = mask;
        layer.tileSize = tileSize;
        layer.tileOffset = Vector2.zero;
        layer.normalScale = normalScale;
        layer.metallic = 0f;
        layer.smoothness = 0f;
        EditorUtility.SetDirty(layer);
        return layer;
    }

    private static Material RequireNativeTerrainTemplateMaterial()
    {
        var path = NativeAssetRoot + "/Material/Terrain Shader.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
            throw new InvalidOperationException("Required native InTerra terrain material is missing: " + path);
        return material;
    }

    private static Mesh CreateOrReplaceExteriorTerrainMesh()
    {
        if (AssetDatabase.LoadAssetAtPath<Mesh>(ExteriorMeshPath) != null)
            AssetDatabase.DeleteAsset(ExteriorMeshPath);

        var minX = -MapWidth * 0.5f - ExteriorPaddingX;
        var maxX = MapWidth * 0.5f + ExteriorPaddingX;
        var minZ = -ExteriorPaddingZ;
        var maxZ = MapLength + ExteriorPaddingZ;
        var vertexCount = (ExteriorTerrainXSegments + 1) * (ExteriorTerrainZSegments + 1);
        var vertices = new Vector3[vertexCount];
        var uvs = new Vector2[vertexCount];
        var triangles = new List<int>(ExteriorTerrainXSegments * ExteriorTerrainZSegments * 6);

        for (var z = 0; z <= ExteriorTerrainZSegments; z++)
        {
            var normalizedZ = z / (float)ExteriorTerrainZSegments;
            var worldZ = Mathf.Lerp(minZ, maxZ, normalizedZ);
            for (var x = 0; x <= ExteriorTerrainXSegments; x++)
            {
                var normalizedX = x / (float)ExteriorTerrainXSegments;
                var worldX = Mathf.Lerp(minX, maxX, normalizedX);
                var index = z * (ExteriorTerrainXSegments + 1) + x;
                vertices[index] = new Vector3(worldX, HeightAtExterior(worldX, worldZ), worldZ);
                uvs[index] = new Vector2(normalizedX, normalizedZ);
            }
        }

        // Leave an exact central hole for the native visual TerrainData
        // apron. The shared boundary vertices use the same height and
        // world-space blend functions, so the outer render-only buffer meets
        // it without a seam or z-fighting behind the gameplay wall.
        for (var z = 0; z < ExteriorTerrainZSegments; z++)
        {
            for (var x = 0; x < ExteriorTerrainXSegments; x++)
            {
                var worldX = Mathf.Lerp(minX, maxX, (x + 0.5f) / ExteriorTerrainXSegments);
                var worldZ = Mathf.Lerp(minZ, maxZ, (z + 0.5f) / ExteriorTerrainZSegments);
                if (IsInsideNativeTerrainRenderFootprint(worldX, worldZ))
                    continue;

                var a = z * (ExteriorTerrainXSegments + 1) + x;
                var b = a + 1;
                var c = a + ExteriorTerrainXSegments + 1;
                var d = c + 1;
                triangles.Add(a);
                triangles.Add(c);
                triangles.Add(b);
                triangles.Add(b);
                triangles.Add(c);
                triangles.Add(d);
            }
        }

        var mesh = new Mesh
        {
            name = "UkrainianForest_ExteriorBuffer_r1",
            indexFormat = IndexFormat.UInt32,
            vertices = vertices,
            uv = uvs,
            triangles = triangles.ToArray()
        };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, ExteriorMeshPath);
        return mesh;
    }

    private static Mesh CreateOrReplaceSurfacePatchMesh(string path, string meshName, SurfacePatch patch)
    {
        return CreateOrReplaceSurfaceMesh(path, meshName, patch, 0.006f);
    }

    private static Mesh CreateOrReplaceSurfaceMesh(string path, string meshName, SurfacePatch patch, float verticalOffset)
    {
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
            AssetDatabase.DeleteAsset(path);

        var vertexCount = (TerrainFallbackXSegments + 1) * (TerrainFallbackZSegments + 1);
        var vertices = new Vector3[vertexCount];
        var uvs = new Vector2[vertexCount];
        var triangles = new System.Collections.Generic.List<int>(TerrainFallbackXSegments * TerrainFallbackZSegments * 6);
        var halfWidth = MapWidth * 0.5f;

        for (var z = 0; z <= TerrainFallbackZSegments; z++)
        {
            var normalizedZ = z / (float)TerrainFallbackZSegments;
            var worldZ = normalizedZ * MapLength;
            for (var x = 0; x <= TerrainFallbackXSegments; x++)
            {
                var normalizedX = x / (float)TerrainFallbackXSegments;
                var worldX = normalizedX * MapWidth - halfWidth;
                var index = z * (TerrainFallbackXSegments + 1) + x;
                vertices[index] = new Vector3(worldX, HeightAt(worldX, worldZ) + verticalOffset, worldZ);
                // The native terrain blend is baked in map space, so use one
                // uninterrupted UV rectangle rather than a tiled grid of hard
                // colored patch cells.
                uvs[index] = new Vector2(normalizedX, normalizedZ);
            }
        }

        for (var z = 0; z < TerrainFallbackZSegments; z++)
        {
            for (var x = 0; x < TerrainFallbackXSegments; x++)
            {
                var normalizedX = (x + 0.5f) / TerrainFallbackXSegments;
                var normalizedZ = (z + 0.5f) / TerrainFallbackZSegments;
                var worldX = normalizedX * MapWidth - halfWidth;
                var worldZ = normalizedZ * MapLength;
                if (patch != SurfacePatch.Grass && GetSurfacePatch(worldX, worldZ) != patch)
                    continue;
                var a = z * (TerrainFallbackXSegments + 1) + x;
                var b = a + 1;
                var c = a + TerrainFallbackXSegments + 1;
                var d = c + 1;
                triangles.Add(a);
                triangles.Add(c);
                triangles.Add(b);
                triangles.Add(b);
                triangles.Add(c);
                triangles.Add(d);
            }
        }

        var mesh = new Mesh
        {
            name = meshName,
            indexFormat = IndexFormat.UInt32,
            vertices = vertices,
            uv = uvs,
            triangles = triangles.ToArray()
        };
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static void AddHillyGround(
        Transform parent,
        TerrainData terrainData,
        Material terrainTemplate,
        Mesh fallbackMesh,
        Material fallbackMaterial)
    {
        var ground = new GameObject("NATIVE_Ground_HillyTerrain");
        ground.transform.SetParent(parent, false);
        ground.transform.localPosition = new Vector3(NativeTerrainMinX, TerrainHeightBaseY, NativeTerrainMinZ);

        var terrain = ground.AddComponent<Terrain>();
        terrain.terrainData = terrainData;
        terrain.materialTemplate = terrainTemplate;
        terrain.drawInstanced = true;
        terrain.drawTreesAndFoliage = false;
        terrain.heightmapPixelError = TerrainHeightmapPixelError;
        terrain.basemapDistance = TerrainBasemapDistance;
        terrain.treeDistance = TerrainTreeDistance;
        terrain.treeBillboardDistance = TerrainTreeBillboardDistance;
        terrain.detailObjectDistance = TerrainDetailObjectDistance;
        terrain.detailObjectDensity = 1f;
        terrain.shadowCastingMode = ShadowCastingMode.On;

        var terrainCollider = ground.AddComponent<TerrainCollider>();
        terrainCollider.terrainData = terrainData;

        // Keep a same-height, inactive MeshRenderer under the terrain root.
        // It has no collider and is never simultaneously active with the
        // native Terrain. Runtime can enable it only after logging a failed
        // native terrain-material rehydration, avoiding the previous blank
        // ground failure without changing collision or spawn grounding.
        var fallback = AddGroundSurface(
            ground.transform,
            "NATIVE_Ground_HillyTerrain_RenderFallback",
            fallbackMesh,
            fallbackMaterial);
        // The fallback mesh stores world-space vertices so it can match the
        // old source precisely. Counter the Terrain root's local origin
        // before keeping it inactive beneath that root.
        fallback.transform.localPosition = new Vector3(-NativeTerrainMinX, -TerrainHeightBaseY, -NativeTerrainMinZ);
        fallback.SetActive(false);
    }

    private static void AddExteriorTerrain(Transform parent, Mesh mesh, Material terrainMaterial)
    {
        var exterior = AddGroundSurface(parent, "NATIVE_Exterior_ForestedFoothills", mesh, terrainMaterial);
        // The buffer is deliberately render-only.  It provides a continuous
        // distant landscape, while the inner boundary colliders still define
        // the fair 34m x 96m playable area.
        var renderer = exterior.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static GameObject AddGroundSurface(Transform parent, string name, Mesh mesh, Material material)
    {
        var ground = new GameObject(name);
        ground.transform.SetParent(parent, false);
        var filter = ground.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        var renderer = ground.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.On;
        renderer.receiveShadows = true;
        return ground;
    }

    private sealed class TerrainTextureSet
    {
        public Texture2D BaseColor;
        public Texture2D Normal;
    }

    private static TerrainTextureSet CreateOrReplaceNativeTerrainTextures()
    {
        // The fallback mesh uses a high-resolution world-space bake across
        // the full native visual-terrain apron. The normal runtime path
        // renders the individual native TerrainLayers directly, preserving
        // their 4K tiled detail instead of turning the ground into a blurred
        // single image.
        return BakeTerrainTextureSet(
            "UkrainianForest_ExpandedTerrainBlend",
            "UkrainianForest_ExpandedTerrainNormal",
            NativeTerrainMinX,
            NativeTerrainMaxX,
            NativeTerrainMinZ,
            NativeTerrainMaxZ,
            2048,
            4096,
            true);
    }

    private static TerrainTextureSet CreateOrReplaceExteriorTerrainTextures()
    {
        // The exterior buffer is visible from the whole playable route, so it
        // receives the same 4K vertical texture fidelity as the main ground
        // instead of the previous lower-resolution horizon bake.
        return BakeTerrainTextureSet(
            "UkrainianForest_ExteriorTerrainBlend",
            "UkrainianForest_ExteriorTerrainNormal",
            -MapWidth * 0.5f - ExteriorPaddingX,
            MapWidth * 0.5f + ExteriorPaddingX,
            -ExteriorPaddingZ,
            MapLength + ExteriorPaddingZ,
            2048,
            4096,
            true);
    }

    private static TerrainTextureSet BakeTerrainTextureSet(
        string baseName,
        string normalName,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        int width,
        int height,
        bool exterior)
    {
        // Every visible ground pixel comes from OPERATOR's extracted source
        // textures.  The normal layer is blended from the game's grass and
        // rock normal maps; dirt uses the grass micro-normal rather than a
        // procedurally invented material.
        var grass = RequireReadableNativeTexture("Floor_Grass_BaseColor.png");
        var dirt = RequireReadableNativeTexture("Dirt_0.png");
        var rock = RequireReadableNativeTexture("Floor_Rock_Gray_BaseColor.png");
        var grassNormal = RequireReadableNativeTexture("Floor_Grass_Normal.png");
        var rockNormal = RequireReadableNativeTexture("Floor_Rock_Gray_Normal.png");
        var basePixels = new Color[width * height];

        for (var y = 0; y < height; y++)
        {
            var worldZ = Mathf.Lerp(minZ, maxZ, y / (float)(height - 1));
            for (var x = 0; x < width; x++)
            {
                var worldX = Mathf.Lerp(minX, maxX, x / (float)(width - 1));
                var weights = GetSurfaceBlendWeights(worldX, worldZ, exterior);
                var grassColor = SampleNativeTexture(grass, worldX, worldZ, 0.205f, 0.173f);
                var dirtColor = SampleNativeTexture(dirt, worldX + 13.1f, worldZ - 7.8f, 0.168f, 0.211f);
                var rockColor = SampleNativeTexture(rock, worldX - 4.7f, worldZ + 11.4f, 0.235f, 0.192f);
                basePixels[y * width + x] = grassColor * weights.x + dirtColor * weights.y + rockColor * weights.z;
            }
        }

        var baseColor = WriteTerrainTexture(baseName, basePixels, width, height, false);
        // The main bake is 2048 x 4096. Release its managed pixel buffer
        // before allocating the normal bake so the Unity CLI build remains
        // comfortably below the editor's memory ceiling.
        basePixels = null;
        GC.Collect();
        var normalPixels = new Color[width * height];
        for (var y = 0; y < height; y++)
        {
            var worldZ = Mathf.Lerp(minZ, maxZ, y / (float)(height - 1));
            for (var x = 0; x < width; x++)
            {
                var worldX = Mathf.Lerp(minX, maxX, x / (float)(width - 1));
                var weights = GetSurfaceBlendWeights(worldX, worldZ, exterior);
                var grassSample = SampleNativeTexture(grassNormal, worldX, worldZ, 0.205f, 0.173f);
                var rockSample = SampleNativeTexture(rockNormal, worldX - 4.7f, worldZ + 11.4f, 0.235f, 0.192f);
                normalPixels[y * width + x] = BlendTerrainNormal(grassSample, rockSample, weights);
            }
        }

        var normal = WriteTerrainTexture(normalName, normalPixels, width, height, true);
        return new TerrainTextureSet { BaseColor = baseColor, Normal = normal };
    }

    private static Texture2D WriteTerrainTexture(string name, Color[] pixels, int width, int height, bool normalMap)
    {
        var generated = new Texture2D(width, height, TextureFormat.RGBA32, false, !normalMap)
        {
            name = name
        };
        generated.SetPixels(pixels);
        generated.Apply(false, false);
        var path = TextureDirectory + "/" + name + ".png";
        File.WriteAllBytes(path, generated.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(generated);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normalMap;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.compressionQuality = RuntimeTextureCompressionQuality;
            importer.streamingMipmaps = false;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = RuntimeTextureAnisoLevel;
            importer.SaveAndReimport();
        }
        var result = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (result == null)
            throw new InvalidOperationException("Could not import baked native terrain texture: " + path);
        return result;
    }

    private static Color BlendTerrainNormal(Color grassSample, Color rockSample, Vector3 weights)
    {
        var grass = DecodeNormal(grassSample);
        // Dirt has no separate extracted normal in this asset set.  Retaining
        // a softened native grass normal keeps the brown dirt tactile without
        // fabricating an unrelated texture.
        var dirt = Vector3.Normalize(Vector3.Lerp(Vector3.forward, grass, 0.62f));
        var rock = DecodeNormal(rockSample);
        var blended = grass * weights.x + dirt * weights.y + rock * weights.z;
        if (blended.sqrMagnitude < 0.0001f)
            blended = Vector3.forward;
        blended.Normalize();
        return new Color(blended.x * 0.5f + 0.5f, blended.y * 0.5f + 0.5f, blended.z * 0.5f + 0.5f, 1f);
    }

    private static Vector3 DecodeNormal(Color sample)
    {
        var normal = new Vector3(sample.r * 2f - 1f, sample.g * 2f - 1f, sample.b * 2f - 1f);
        return normal.sqrMagnitude < 0.0001f ? Vector3.forward : normal.normalized;
    }

    private static Material CreateOrReplaceTerrainBlendMaterial(Texture2D blend, Texture2D normal, string materialName = "ForestTerrain_NativeBlend")
    {
        var path = MaterialDirectory + "/" + materialName + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Unlit/Texture");
        if (shader == null)
            throw new InvalidOperationException("No compatible shader is available for the native terrain blend.");
        if (material == null)
        {
            material = new Material(shader) { name = "ForestTerrain_NativeBlend" };
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }
        if (material.HasProperty("_BaseColorMap")) material.SetTexture("_BaseColorMap", blend);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", blend);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", blend);
        if (normal != null)
        {
            if (material.HasProperty("_NormalMap")) material.SetTexture("_NormalMap", normal);
            if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normal);
            if (material.HasProperty("_NormalScale")) material.SetFloat("_NormalScale", 0.82f);
            if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 0.82f);
            material.EnableKeyword("_NORMALMAP");
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0f);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0f);
        if (material.HasProperty("_SmoothnessRemapMin")) material.SetFloat("_SmoothnessRemapMin", 0f);
        if (material.HasProperty("_SmoothnessRemapMax")) material.SetFloat("_SmoothnessRemapMax", 0f);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        if (material.HasProperty("_MetallicRemapMin")) material.SetFloat("_MetallicRemapMin", 0f);
        if (material.HasProperty("_MetallicRemapMax")) material.SetFloat("_MetallicRemapMax", 0f);
        if (material.HasProperty("_ReceivesSSR")) material.SetFloat("_ReceivesSSR", 0f);
        if (material.HasProperty("_GlossyReflections")) material.SetFloat("_GlossyReflections", 0f);
        if (material.HasProperty("_SpecularHighlights")) material.SetFloat("_SpecularHighlights", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D RequireReadableNativeTexture(string fileName)
    {
        var path = NativeAssetRoot + "/Texture2D/" + fileName;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null)
            throw new InvalidOperationException("Required native OPERATOR texture is missing: " + path);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && !importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        if (texture == null || !texture.isReadable)
            throw new InvalidOperationException("Could not make native texture readable: " + path);
        return texture;
    }

    private static Color SampleNativeTexture(Texture2D texture, float worldX, float worldZ, float scaleX, float scaleZ)
    {
        return texture.GetPixelBilinear(Mathf.Repeat(worldX * scaleX, 1f), Mathf.Repeat(worldZ * scaleZ, 1f));
    }

    private static Vector3 GetSurfaceBlendWeights(float x, float z, bool exterior = false)
    {
        var broadNoise =
            Mathf.Sin(x * 0.43f + z * 0.19f) * 0.46f +
            Mathf.Sin(x * 0.17f - z * 0.51f) * 0.31f +
            Mathf.Cos(x * 0.71f + z * 0.37f) * 0.23f;
        var detailNoise =
            Mathf.Sin(x * 1.31f - z * 0.83f) * 0.15f +
            Mathf.Cos(x * 0.91f + z * 1.17f) * 0.12f;
        var noise = broadNoise + detailNoise;
        const float sample = 0.35f;
        var slope = Mathf.Sqrt(
            Mathf.Pow((SurfaceHeightAt(x + sample, z, exterior) - SurfaceHeightAt(x - sample, z, exterior)) / (sample * 2f), 2f) +
            Mathf.Pow((SurfaceHeightAt(x, z + sample, exterior) - SurfaceHeightAt(x, z - sample, exterior)) / (sample * 2f), 2f));
        var surfaceHeight = SurfaceHeightAt(x, z, exterior);
        // Start with a grass-led forest floor. Dirt increases gradually over
        // the foothills and exposed rock stays limited to genuinely steep,
        // high ground; neither material can form a hard ring at a boundary.
        var rock = SmoothThreshold(0.78f, 1.18f, slope) * SmoothThreshold(-0.05f, 0.58f, noise) * 0.18f;
        rock += SmoothThreshold(5.50f, 6.40f, surfaceHeight) * SmoothThreshold(0.12f, 0.70f, noise) * 0.10f;
        var foothillBlend = 0f;
        if (exterior)
        {
            var edge = ExteriorDistance(x, z);
            // Blend over 24m from the Office-derived core instead of turning
            // dirt on at a single contour. This exact world-space function is
            // shared by TerrainData and the distant exterior texture bake.
            foothillBlend = SmoothThreshold(4f, 28f, edge);
            rock += foothillBlend * SmoothThreshold(0.82f, 1.45f, slope) * 0.26f;
            rock = Mathf.Min(0.42f, rock);
        }
        else
        {
            rock = Mathf.Min(0.14f, rock);
        }
        // Use a broad smoothstep signal for the soil field rather than a
        // linear/clamped threshold.  The old linear alpha changed quickly at
        // the grass/dirt contour, which read as a sharp painted ring even
        // though the samples were mathematically continuous.  The overlapping
        // ranges below leave both native layers visible through a wide blend
        // band while keeping dirt dominant on the foothills.
        var dirtNoise = SmoothThreshold(-1.05f, 1.05f, noise);
        var coreDirt = Mathf.Lerp(0.24f, 0.43f, dirtNoise);
        var foothillDirt = Mathf.Lerp(0.34f, 0.56f, dirtNoise);
        var dirt = Mathf.Lerp(coreDirt, foothillDirt, foothillBlend);
        dirt += SmoothThreshold(0.42f, 0.94f, slope) * Mathf.Lerp(0.04f, 0.14f, foothillBlend);
        dirt *= 1f - rock;
        var grass = Mathf.Max(0.001f, 1f - dirt - rock);
        var total = grass + dirt + rock;
        return new Vector3(grass / total, dirt / total, rock / total);
    }

    private static float SurfaceHeightAt(float x, float z, bool exterior)
    {
        return exterior ? HeightAtExterior(x, z) : HeightAt(x, z);
    }

    private static float SmoothThreshold(float edge0, float edge1, float value)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, value));
    }

    private static void AddDirectNativeFoliage(Transform parent)
    {
        var foliageRoot = new GameObject("NATIVE_DIRECT_FOLIAGE");
        foliageRoot.transform.SetParent(parent, false);
        var random = new System.Random(20260727);
        // Place complete, measured LOD0 trees first.  Boulders and bushes
        // then yield to their trunks instead of pushing a tree into a spawn
        // zone or letting a boulder intersect its grounded base.
        var treeOccupied = new System.Collections.Generic.List<Vector2>();
        var treeCount = AddDirectPlayableTrees(foliageRoot.transform, treeOccupied);
        var coverOccupied = new System.Collections.Generic.List<Vector2>(treeOccupied);
        var sandbagCount = AddDirectSandbags(foliageRoot.transform, coverOccupied);
        var boulderCount = AddDirectBoulders(foliageRoot.transform, random, coverOccupied);
        var bushOccupied = new System.Collections.Generic.List<Vector2>(coverOccupied);
        var bushCount = AddDirectPrefabInstances(
            foliageRoot.transform, random, "NATIVE_BUSH_", BushPrefabPaths, DirectBushCount,
            FootpathHalfWidth + 0.35f, 1.35f, 0.045f, DirectBushMinimumRelativeScale, DirectBushMaximumRelativeScale,
            bushOccupied, allowNearExisting: false);
        var grassCount = AddDirectGroundCover(foliageRoot.transform, random, bushOccupied);
        var rockCount = AddDirectRocks(foliageRoot.transform, random, coverOccupied);
        Debug.Log("Created direct native OPERATOR dressing: trees=" + treeCount + ", bushes=" + bushCount + ", grass=" + grassCount + ", rocks=" + rockCount + ", boulders=" + boulderCount + ", sandbags=" + sandbagCount + ".");
    }

    private static void AddExteriorNativeFoliage(Transform parent)
    {
        var exteriorRoot = new GameObject("NATIVE_PERIMETER_FOREST");
        exteriorRoot.transform.SetParent(parent, false);
        PopulateGeneratedPerimeterFoliage(exteriorRoot.transform);
    }

    private static void RebuildGeneratedPerimeterFoliage(Transform parent)
    {
        if (parent == null)
            throw new ArgumentNullException(nameof(parent));
        var exteriorRoot = parent.Find("NATIVE_PERIMETER_FOREST");
        if (exteriorRoot == null)
        {
            var created = new GameObject("NATIVE_PERIMETER_FOREST");
            created.transform.SetParent(parent, false);
            exteriorRoot = created.transform;
        }
        RemoveImmediateChildrenWithPrefix(exteriorRoot, "NATIVE_PERIMETER_TREE_");
        RemoveImmediateChildrenWithPrefix(exteriorRoot, "NATIVE_PERIMETER_BUSH_");
        PopulateGeneratedPerimeterFoliage(exteriorRoot);
    }

    private static void PopulateGeneratedPerimeterFoliage(Transform exteriorRoot)
    {
        if (exteriorRoot == null)
            throw new ArgumentNullException(nameof(exteriorRoot));
        var random = new System.Random(20260728);
        var occupied = new List<Vector2>();
        var trees = AddExteriorPrefabInstances(
            exteriorRoot.transform,
            random,
            "NATIVE_PERIMETER_TREE_",
            FullResolutionNativeTreePrefabPaths,
            PerimeterTreeCount,
            // These are scenery-only full source trees outside the collision
            // wall. A 6.5m root spacing creates the requested closed forest
            // edge/canopy while avoiding a partially generated perimeter.
            6.5f,
            0.15f,
            1f,
            1f,
            occupied,
            false);
        var bushes = AddExteriorPrefabInstances(
            exteriorRoot.transform,
            random,
            "NATIVE_PERIMETER_BUSH_",
            BushPrefabPaths,
            PerimeterBushCount,
            1.25f,
            0.05f,
            PerimeterBushMinimumRelativeScale,
            PerimeterBushMaximumRelativeScale,
            occupied,
            false);
        Debug.Log("Created exterior native forest buffer: trees=" + trees + ", bushes=" + bushes + ".");
    }

    private static int AddExteriorPrefabInstances(
        Transform parent,
        System.Random random,
        string prefix,
        string[] prefabPaths,
        int target,
        float minimumSeparation,
        float embedMeters,
        float minimumRelativeScale,
        float maximumRelativeScale,
        List<Vector2> occupied,
        bool allowNearExisting)
    {
        var prefabs = new List<GameObject>();
        foreach (var path in prefabPaths)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                throw new InvalidOperationException("Required exterior native prefab is missing: " + path);
            prefabs.Add(prefab);
        }
        ValidateDownwardOnlyScaleRange(minimumRelativeScale, maximumRelativeScale, prefix);

        var placed = 0;
        var attempts = 0;
        var pendingTreeGrounding = new List<TreeGroundingRequest>();
        while (placed < target && attempts++ < target * 140)
        {
            GetExteriorPerimeterPosition(random, out var x, out var z);
            if (ExteriorDistance(x, z) < 1.25f ||
                (!allowNearExisting && IsTooCloseToExistingSlot(occupied, x, z, minimumSeparation)))
                continue;

            var prefab = prefabs[placed % prefabs.Count];
            var instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (instance == null)
                throw new InvalidOperationException("Could not instantiate exterior native prefab: " + prefab.name);
            RemoveMissingNativeScripts(instance);
            instance.name = prefix + placed.ToString("000") + "_" + prefab.name;
            instance.transform.localPosition = new Vector3(x, HeightAtExterior(x, z) - embedMeters, z);
            instance.transform.localRotation = Quaternion.Euler(0f, Mathf.Lerp(0f, 360f, (float)random.NextDouble()), 0f);
            // Preserve each source root's authored proportions. Perimeter
            // trees receive 1..1; bushes receive a deterministic downward
            // variation only, never an enlargement beyond their source size.
            var sourceScale = instance.transform.localScale;
            var relativeScale = Mathf.Lerp(minimumRelativeScale, maximumRelativeScale, (float)random.NextDouble());
            instance.transform.localScale = sourceScale * relativeScale;
            if (prefix == "NATIVE_PERIMETER_TREE_")
                pendingTreeGrounding.Add(new TreeGroundingRequest(instance, HeightAtExterior(x, z)));
            // Perimeter instances are scenery only, so their original
            // colliders are disabled and the dedicated inner walls remain the
            // consistent gameplay boundary.
            if (prefix != "NATIVE_PERIMETER_TREE_")
                DisableExteriorColliders(instance);
            occupied.Add(new Vector2(x, z));
            placed++;
        }
        if (placed != target)
            throw new InvalidOperationException("Could not place all exterior native prefabs. Requested=" + target + ", placed=" + placed + ", prefix=" + prefix);

        if (pendingTreeGrounding.Count > 0)
        {
            // Refresh all final tree transforms in one broadphase pass. A
            // per-tree SyncTransforms call repeatedly rebuilds the 1025x1025
            // terrain broadphase and makes a deterministic authoring build
            // unnecessarily slow.
            Physics.SyncTransforms();
            foreach (var request in pendingTreeGrounding)
            {
                var surfaceContact = FindCompleteTreeSurfaceContact(
                    request.Instance,
                    request.SurfaceY,
                    point => HeightAtExterior(point.x, point.z));
                AlignCompleteTreeRootContactToSurface(request.Instance, surfaceContact);
                DisableExteriorColliders(request.Instance);
            }
            Physics.SyncTransforms();
        }
        return placed;
    }

    private static void GetExteriorPerimeterPosition(System.Random random, out float x, out float z)
    {
        var side = random.Next(4);
        // Bias depth toward the actual playable boundary.  Two or three rows
        // of trees/bushes stay visible from inside the map, while farther
        // instances climb the foothills and remove the blank-sky horizon.
        var depthT = Mathf.Pow((float)random.NextDouble(), 1.75f);
        // The biggest complete oak reaches about 14.7m from its root when
        // yawed.  Start the exterior tree ring far enough beyond the wall
        // that no highest-detail crown reaches into the player/spawn lane.
        var sideDepth = 6.5f + (ExteriorPaddingX - 8f) * depthT;
        var endDepth = 14f + (ExteriorPaddingZ - 16f) * depthT;
        switch (side)
        {
            case 0:
                x = -MapWidth * 0.5f - sideDepth;
                z = Mathf.Lerp(-ExteriorPaddingZ + 2f, MapLength + ExteriorPaddingZ - 2f, (float)random.NextDouble());
                return;
            case 1:
                x = MapWidth * 0.5f + sideDepth;
                z = Mathf.Lerp(-ExteriorPaddingZ + 2f, MapLength + ExteriorPaddingZ - 2f, (float)random.NextDouble());
                return;
            case 2:
                x = Mathf.Lerp(-MapWidth * 0.5f - ExteriorPaddingX + 2f, MapWidth * 0.5f + ExteriorPaddingX - 2f, (float)random.NextDouble());
                z = -endDepth;
                return;
            default:
                x = Mathf.Lerp(-MapWidth * 0.5f - ExteriorPaddingX + 2f, MapWidth * 0.5f + ExteriorPaddingX - 2f, (float)random.NextDouble());
                z = MapLength + endDepth;
                return;
        }
    }

    private static void DisableExteriorColliders(GameObject instance)
    {
        foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
            collider.enabled = false;
    }

    private static string[] CreatePlayableTreePrefabPaths()
    {
        // Three of eight deterministic slots are full-crown pines. The pines
        // remain interleaved with all three oak families, producing a mixed
        // canopy without letting one conifer material dominate the live view.
        var families = new[]
        {
            FullCrownPine10PrefabPath,
            NativeAssetRoot + "/GameObject/Oak_White_Desktop_Forest.prefab",
            NativeAssetRoot + "/GameObject/Oak_White_Desktop_Field_4.prefab",
            FullCrownPine11PrefabPath,
            NativeAssetRoot + "/GameObject/Oak_White_Desktop_Field_5.prefab",
            NativeAssetRoot + "/GameObject/Oak_White_Desktop_Forest.prefab",
            FullCrownPine10PrefabPath,
            NativeAssetRoot + "/GameObject/Oak_White_Desktop_Field_4.prefab"
        };
        var result = new string[DirectTreeCount];
        for (var i = 0; i < result.Length; i++)
            result[i] = families[(i * 5 + 2) % families.Length];
        return result;
    }

    private static Vector2[] CreatePlayableTreeRootPositions()
    {
        return CreatePlayableTreeRootPositions(null);
    }

    private static Vector2[] CreatePlayableTreeRootPositions(
        System.Collections.Generic.List<Vector2> reserved)
    {
        var result = new List<Vector2>(DirectTreeCount);
        var random = new System.Random(20260807);
        var minX = TraversableTerrainMinX + TreePlayableMarginX;
        var maxX = TraversableTerrainMaxX - TreePlayableMarginX;
        var minZ = TraversableTerrainMinZ + TreePlayableMarginZ;
        var maxZ = TraversableTerrainMaxZ - TreePlayableMarginZ;
        var attempts = 0;
        // Seed one or more candidates in every broad coverage cell first.
        // This is still rejection-sampled and fully deterministic, but it
        // makes the outer left/right and north/south edges visibly occupied
        // instead of allowing a pure random draw to leave a blank border.
        for (var row = 0; row < TreeCoverageRows && result.Count < DirectTreeCount; row++)
        {
            for (var column = 0; column < TreeCoverageColumns && result.Count < DirectTreeCount; column++)
            {
                var cellMinX = Mathf.Lerp(minX, maxX, column / (float)TreeCoverageColumns);
                var cellMaxX = Mathf.Lerp(minX, maxX, (column + 1) / (float)TreeCoverageColumns);
                var cellMinZ = Mathf.Lerp(minZ, maxZ, row / (float)TreeCoverageRows);
                var cellMaxZ = Mathf.Lerp(minZ, maxZ, (row + 1) / (float)TreeCoverageRows);
                var placedInCell = false;
                for (var cellAttempt = 0; cellAttempt < 48 && !placedInCell; cellAttempt++)
                {
                    var x = Mathf.Lerp(cellMinX + 0.8f, cellMaxX - 0.8f, (float)random.NextDouble());
                    var z = Mathf.Lerp(cellMinZ + 0.8f, cellMaxZ - 0.8f, (float)random.NextDouble());
                    if (IsTreeGameplayClearing(x, z, TreeRootFootpathClearance) ||
                        IsNearAnyPlayerSpawn(x, z, TreeRootSpawnClearance) ||
                        (reserved != null && IsTooCloseToExistingSlot(reserved, x, z, 4.05f)) ||
                        IsTooCloseToExistingSlot(result, x, z, 4.05f))
                        continue;
                    result.Add(new Vector2(x, z));
                    placedInCell = true;
                }
            }
        }
        // Fill the remaining quota across the same expanded bounds.  The
        // coverage pass guarantees edges; this pass restores natural spacing
        // and avoids a visible grid from the coverage cells.
        while (result.Count < DirectTreeCount && attempts++ < DirectTreeCount * 1800)
        {
            var x = Mathf.Lerp(minX, maxX, (float)random.NextDouble());
            var z = Mathf.Lerp(minZ, maxZ, (float)random.NextDouble());
            if (IsTreeGameplayClearing(x, z, TreeRootFootpathClearance) ||
                IsNearAnyPlayerSpawn(x, z, TreeRootSpawnClearance) ||
                (reserved != null && IsTooCloseToExistingSlot(reserved, x, z, 4.05f)) ||
                IsTooCloseToExistingSlot(result, x, z, 4.05f))
                continue;
            result.Add(new Vector2(x, z));
        }
        if (result.Count != DirectTreeCount)
            throw new InvalidOperationException(
                "Could not generate the irregular playable tree field. Requested=" + DirectTreeCount + ", placed=" + result.Count + ".");
        return result.ToArray();
    }

    private static float[] CreatePlayableTreeYawOffsets()
    {
        var result = new float[DirectTreeCount];
        var random = new System.Random(20260808);
        for (var i = 0; i < result.Length; i++)
            result[i] = Mathf.Lerp(0f, 360f, (float)random.NextDouble());
        return result;
    }

    private static int AddDirectPlayableTrees(
        Transform parent,
        System.Collections.Generic.List<Vector2> occupied)
    {
        if (PlayableTreeRootPositions.Length != DirectTreeCount ||
            PlayableTreeYawOffsets.Length != DirectTreeCount ||
            PlayableTreePrefabPaths.Length != DirectTreeCount)
            throw new InvalidOperationException(
                "Playable native-tree layout count does not match DirectTreeCount. positions=" +
                PlayableTreeRootPositions.Length + ", yaws=" + PlayableTreeYawOffsets.Length +
                ", prefabs=" + PlayableTreePrefabPaths.Length + ", expected=" + DirectTreeCount);

        var prefabs = new List<GameObject>();
        foreach (var path in PlayableTreePrefabPaths)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                throw new InvalidOperationException("Required full LOD0 playable tree prefab is missing: " + path);
            prefabs.Add(prefab);
        }

        // When hard cover has already been reserved, regenerate the same
        // deterministic rejection-sampled field around those reservations.
        // This keeps full tree roots clear of sandbags as well as the path and
        // spawn pockets, without falling back to rows or a visible lattice.
        var rootPositions = occupied != null && occupied.Count > 0
            ? CreatePlayableTreeRootPositions(occupied)
            : PlayableTreeRootPositions;
        var placed = 0;
        var pendingTreeGrounding = new List<TreeGroundingRequest>();
        foreach (var position in rootPositions)
        {
            var prefab = prefabs[placed];
            // Forest density may allow crowns to overlap the walking view,
            // but the native trunk/collider must remain outside the narrow
            // continuous footpath and every actual spawn envelope.
            if (IsTreeGameplayClearing(position.x, position.y, TreeRootFootpathClearance) ||
                IsNearAnyPlayerSpawn(position.x, position.y, TreeRootSpawnClearance) ||
                IsTooCloseToExistingSlot(occupied, position.x, position.y, 4f))
            {
                throw new InvalidOperationException(
                    "Full LOD0 tree placement is not safe for the footpath, spawn, or root spacing: " +
                    prefab.name + " at " + position + ".");
            }

            // The authored ordering couples each complete source prefab to a
            // measured root slot. No random scale or runtime procedural tree
            // generation can change trunk collision/crown clearance.
            var instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (instance == null)
                throw new InvalidOperationException("Could not instantiate direct native tree: " + prefab.name);
            RemoveMissingNativeScripts(instance);
            instance.name = "NATIVE_TREE_" + placed.ToString("000") + "_" + prefab.name;
            instance.transform.localPosition = new Vector3(position.x, HeightAt(position.x, position.y) - 0.12f, position.y);
            // Full random yaw breaks the repeated branch-card silhouette and
            // lets the mixed native tree families read as a forest instead of
            // a pair of wall-facing rows. Root clearances above protect the
            // walkable path; crowns may naturally overlap its view.
            instance.transform.localRotation = Quaternion.Euler(0f, PlayableTreeYawOffsets[placed], 0f);
            instance.transform.localScale = Vector3.one;
            pendingTreeGrounding.Add(new TreeGroundingRequest(
                instance,
                HeightAt(position.x, position.y)));
            occupied.Add(position);
            placed++;
        }

        // Refresh all final transforms once, ground the complete batch, then
        // publish the corrected collider positions in one second pass.
        Physics.SyncTransforms();
        foreach (var request in pendingTreeGrounding)
        {
            var surfaceContact = FindCompleteTreeSurfaceContact(
                request.Instance,
                request.SurfaceY,
                point => HeightAt(point.x, point.z));
            AlignCompleteTreeRootContactToSurface(request.Instance, surfaceContact);
        }
        Physics.SyncTransforms();
        return placed;
    }

    private static Vector3 FindCompleteTreeSurfaceContact(
        GameObject instance,
        float centerSurfaceY,
        Func<Vector3, float> sampleSurfaceY)
    {
        if (instance == null)
            throw new ArgumentNullException(nameof(instance));
        if (sampleSurfaceY == null)
            throw new ArgumentNullException(nameof(sampleSurfaceY));

        var center = instance.transform.position;
        var bestContact = new Vector3(center.x, centerSurfaceY, center.z);
        if (instance.name.IndexOf(BroadCrownOakNameToken, StringComparison.OrdinalIgnoreCase) < 0)
            return bestContact;

        if (!TryGetCompleteTreeTrunkBounds(instance, out var trunkMinimumY, out var trunkMaximumY))
            return bestContact;
        var trunkHeight = trunkMaximumY - trunkMinimumY;
        if (!TryGetTreeGroundingReferenceSpan(
                instance,
                trunkHeight,
                out var groundingReferenceSpan,
                out _))
            return bestContact;

        // Only vertices in the lower main-stem/root band can define a ground
        // footprint. Branches in the same bark submesh must not enlarge it.
        var lowerRootBandMaximumY = trunkMinimumY + Mathf.Min(2f, groundingReferenceSpan * 0.35f);
        var rootPoints = new List<Vector3>();
        var primaryRenderers = new List<Renderer>();
        var lodGroup = instance.GetComponentInChildren<LODGroup>(true);
        if (lodGroup != null)
        {
            var lods = lodGroup.GetLODs();
            if (lods != null && lods.Length > 0 && lods[0].renderers != null)
                primaryRenderers.AddRange(lods[0].renderers);
        }
        if (primaryRenderers.Count == 0)
            primaryRenderers.AddRange(instance.GetComponentsInChildren<Renderer>(true));

        foreach (var renderer in primaryRenderers)
        {
            if (renderer == null)
                continue;
            var meshFilter = renderer.GetComponent<MeshFilter>();
            var mesh = meshFilter != null ? meshFilter.sharedMesh : null;
            if (mesh == null || !mesh.isReadable)
                continue;
            var vertices = mesh.vertices;
            var materials = renderer.sharedMaterials;
            var slotCount = Mathf.Min(mesh.subMeshCount, materials != null ? materials.Length : 0);
            for (var slot = 0; slot < slotCount; slot++)
            {
                if (!IsCompleteTreeTrunkMaterial(materials[slot]))
                    continue;
                var indices = mesh.GetIndices(slot);
                foreach (var index in indices)
                {
                    if (index < 0 || index >= vertices.Length)
                        continue;
                    var world = renderer.transform.TransformPoint(vertices[index]);
                    if (world.y <= lowerRootBandMaximumY &&
                        !float.IsNaN(world.x) && !float.IsInfinity(world.x) &&
                        !float.IsNaN(world.z) && !float.IsInfinity(world.z))
                    {
                        rootPoints.Add(world);
                    }
                }
            }
        }

        var measuredRadius = BroadCrownOakMinimumRootContactRadius;
        foreach (var point in rootPoints)
        {
            var horizontalDistance = Vector2.Distance(
                new Vector2(center.x, center.z),
                new Vector2(point.x, point.z));
            measuredRadius = Mathf.Max(measuredRadius, horizontalDistance);
        }
        var contactRadius = Mathf.Clamp(
            measuredRadius,
            BroadCrownOakMinimumRootContactRadius,
            BroadCrownOakMaximumRootContactRadius);

        // Sample actual low root vertices within the bounded footprint, plus
        // two closed rings. The rings prevent sparse mesh indexing from
        // missing the downhill side between root lobes.
        foreach (var point in rootPoints)
        {
            var horizontalDistance = Vector2.Distance(
                new Vector2(center.x, center.z),
                new Vector2(point.x, point.z));
            if (horizontalDistance > contactRadius + 0.001f)
                continue;
            var sampledY = sampleSurfaceY(point);
            if (sampledY < bestContact.y)
                bestContact = new Vector3(point.x, sampledY, point.z);
        }
        const int directionCount = 16;
        for (var ring = 1; ring <= 2; ring++)
        {
            var radius = contactRadius * ring * 0.5f;
            for (var direction = 0; direction < directionCount; direction++)
            {
                var angle = direction * Mathf.PI * 2f / directionCount;
                var point = new Vector3(
                    center.x + Mathf.Cos(angle) * radius,
                    center.y,
                    center.z + Mathf.Sin(angle) * radius);
                var sampledY = sampleSurfaceY(point);
                if (sampledY < bestContact.y)
                    bestContact = new Vector3(point.x, sampledY, point.z);
            }
        }

        return bestContact;
    }

    private static void AlignCompleteTreeRootContactToSurface(GameObject instance, Vector3 surfaceContact)
    {
        if (instance == null)
            throw new ArgumentNullException(nameof(instance));
        var surfaceY = surfaceContact.y;

        // Callers synchronize the complete placement batch after final
        // position, yaw, and scale. World renderer bounds can otherwise keep
        // an earlier transform result; perimeter foothills can exceed 20m and
        // expose that stale-origin error immediately.

        var renderers = instance.GetComponentsInChildren<Renderer>(true);
        var foundRenderedHeight = false;
        var renderedMinimumY = float.PositiveInfinity;
        var renderedMaximumY = float.NegativeInfinity;
        foreach (var renderer in renderers)
        {
            if (renderer == null || renderer.sharedMaterial == null)
                continue;
            var bounds = renderer.bounds;
            if (float.IsNaN(bounds.min.y) || float.IsInfinity(bounds.min.y) ||
                float.IsNaN(bounds.max.y) || float.IsInfinity(bounds.max.y))
                continue;
            renderedMinimumY = Mathf.Min(renderedMinimumY, bounds.min.y);
            renderedMaximumY = Mathf.Max(renderedMaximumY, bounds.max.y);
            foundRenderedHeight = true;
        }
        var renderedHeight = renderedMaximumY - renderedMinimumY;
        if (!foundRenderedHeight || renderedHeight <= 0.25f)
            throw new InvalidOperationException(
                "Complete tree has no valid renderer height for root-contact validation: " + instance.name);

        if (!TryGetCompleteTreeTrunkBounds(instance, out var trunkMinimumY, out var trunkMaximumY))
            throw new InvalidOperationException(
                "Complete tree has no readable LOD0 bark/trunk submesh bounds: " + instance.name);
        var trunkHeight = trunkMaximumY - trunkMinimumY;
        if (trunkHeight <= 0.25f)
            throw new InvalidOperationException(
                "Complete tree has an invalid rendered trunk height: " + instance.name);
        if (!TryGetTreeGroundingReferenceSpan(
                instance,
                trunkHeight,
                out var groundingReferenceSpan,
                out var groundingReferenceRule))
        {
            throw new InvalidOperationException(
                "Complete tree has no valid family-aware grounding reference span: " + instance.name);
        }

        var previousDatum = instance.transform.Find(CompleteTreeTrunkGroundDatumName);
        if (previousDatum != null)
            UnityEngine.Object.DestroyImmediate(previousDatum.gameObject);
        var legacyDatum = instance.transform.Find(LegacyCompleteTreeTrunkGroundDatumName);
        if (legacyDatum != null)
            UnityEngine.Object.DestroyImmediate(legacyDatum.gameObject);
        var datumRoot = new GameObject(CompleteTreeTrunkGroundDatumName);
        datumRoot.transform.SetParent(instance.transform, true);
        var oakAdditionalEmbed =
            instance.name.IndexOf(BroadCrownOakNameToken, StringComparison.OrdinalIgnoreCase) >= 0
                ? BroadCrownOakAdditionalTerrainEmbed
                : 0f;
        datumRoot.transform.position = new Vector3(
            surfaceContact.x,
            trunkMinimumY + groundingReferenceSpan * CompleteTreeBuriedTrunkFraction +
            oakAdditionalEmbed,
            surfaceContact.z);

        // Move the family-aware datum onto this tree's own sampled surface.
        // Pine uses the exact one-sixth rule. Broad-crown oak keeps its native
        // main-stem one-sixth reference and receives the additional 0.25m
        // contact bias proven necessary by the normal player camera.
        var correction = surfaceY - datumRoot.transform.position.y;
        if (Mathf.Abs(correction) > 12f)
            throw new InvalidOperationException(
                "Complete tree one-sixth trunk correction exceeds the 12m authoring limit: " +
                instance.name + ", correction=" + correction.ToString("F3", CultureInfo.InvariantCulture));

        var renderedAboveGround = renderedMaximumY + correction - surfaceY;
        var aboveGroundFraction = renderedAboveGround / renderedHeight;
        if (float.IsNaN(aboveGroundFraction) || float.IsInfinity(aboveGroundFraction) ||
            aboveGroundFraction < CompleteTreeMinimumAboveGroundFraction)
        {
            throw new InvalidOperationException(
                "Complete tree would have less than 75% of its rendered height above terrain: " +
                instance.name + ", aboveGroundFraction=" +
                aboveGroundFraction.ToString("F4", CultureInfo.InvariantCulture) +
                ", renderedHeight=" + renderedHeight.ToString("F3", CultureInfo.InvariantCulture) + "m.");
        }
        instance.transform.position += Vector3.up * correction;

        var groundedDatumY = datumRoot.transform.position.y;
        var groundingReferenceAboveGroundFraction =
            (trunkMinimumY + groundingReferenceSpan + correction - surfaceY) /
            groundingReferenceSpan;
        var expectedGroundingReferenceAboveGroundFraction =
            1f - CompleteTreeBuriedTrunkFraction -
            oakAdditionalEmbed / groundingReferenceSpan;
        if (Mathf.Abs(groundedDatumY - surfaceY) > 0.001f ||
            Mathf.Abs(groundingReferenceAboveGroundFraction -
                expectedGroundingReferenceAboveGroundFraction) > 0.001f)
            throw new InvalidOperationException(
                "Complete tree family-aware trunk datum did not reach the terrain: " +
                instance.name + ", groundedDatumY=" +
                groundedDatumY.ToString("F4", CultureInfo.InvariantCulture) +
                "m, groundingReferenceRule=" + groundingReferenceRule +
                ", groundingReferenceSpan=" +
                groundingReferenceSpan.ToString("F3", CultureInfo.InvariantCulture) +
                "m, additionalTerrainEmbed=" +
                oakAdditionalEmbed.ToString("F3", CultureInfo.InvariantCulture) +
                "m, groundingReferenceAboveGroundFraction=" +
                groundingReferenceAboveGroundFraction.ToString("F4", CultureInfo.InvariantCulture) +
                ", expected=" +
                expectedGroundingReferenceAboveGroundFraction.ToString("F4", CultureInfo.InvariantCulture) + ".");
    }

    private static bool TryGetTreeGroundingReferenceSpan(
        GameObject instance,
        float fullRenderedBarkHeight,
        out float groundingReferenceSpan,
        out string groundingReferenceRule)
    {
        groundingReferenceSpan = fullRenderedBarkHeight;
        groundingReferenceRule = "full-rendered-bark-trunk";
        if (instance == null || fullRenderedBarkHeight <= 0f)
            return false;
        if (instance.name.IndexOf(BroadCrownOakNameToken, StringComparison.OrdinalIgnoreCase) < 0)
            return true;

        var bestMainStemHeight = 0f;
        foreach (var capsule in instance.GetComponentsInChildren<CapsuleCollider>(true))
        {
            if (capsule == null || capsule.height <= 0f || capsule.radius <= 0f)
                continue;
            var axis = capsule.direction == 0
                ? Vector3.right
                : (capsule.direction == 1 ? Vector3.up : Vector3.forward);
            var perpendicularA = capsule.direction == 0 ? Vector3.up : Vector3.right;
            var perpendicularB = capsule.direction == 2 ? Vector3.up : Vector3.forward;
            var worldAxis = capsule.transform.TransformVector(axis);
            var axisScale = worldAxis.magnitude;
            if (axisScale <= 0.0001f)
                continue;
            var worldAxisDirection = worldAxis / axisScale;
            var radiusScale = Mathf.Max(
                capsule.transform.TransformVector(perpendicularA).magnitude,
                capsule.transform.TransformVector(perpendicularB).magnitude);
            var cylinderLength = Mathf.Max(0f, capsule.height - 2f * capsule.radius) * axisScale;
            var verticalSpan =
                Mathf.Abs(worldAxisDirection.y) * cylinderLength +
                2f * capsule.radius * radiusScale;
            if (verticalSpan >= BroadCrownOakMinimumMainStemHeight &&
                verticalSpan <= BroadCrownOakMaximumMainStemHeight)
            {
                bestMainStemHeight = Mathf.Max(bestMainStemHeight, verticalSpan);
            }
        }
        if (bestMainStemHeight <= 0f || bestMainStemHeight > fullRenderedBarkHeight)
            return false;

        groundingReferenceSpan = bestMainStemHeight;
        groundingReferenceRule = "native-oak-main-stem-length-from-oriented-capsule";
        return true;
    }

    private static bool TryGetCompleteTreeTrunkBounds(
        GameObject instance,
        out float trunkMinimumY,
        out float trunkMaximumY)
    {
        trunkMinimumY = float.PositiveInfinity;
        trunkMaximumY = float.NegativeInfinity;
        var found = false;
        var primaryRenderers = new List<Renderer>();
        var lodGroup = instance.GetComponentInChildren<LODGroup>(true);
        if (lodGroup != null)
        {
            var lods = lodGroup.GetLODs();
            if (lods != null && lods.Length > 0 && lods[0].renderers != null)
                primaryRenderers.AddRange(lods[0].renderers);
        }
        if (primaryRenderers.Count == 0)
            primaryRenderers.AddRange(instance.GetComponentsInChildren<Renderer>(true));

        foreach (var renderer in primaryRenderers)
        {
            if (renderer == null)
                continue;
            var meshFilter = renderer.GetComponent<MeshFilter>();
            var mesh = meshFilter != null ? meshFilter.sharedMesh : null;
            if (mesh == null || !mesh.isReadable)
                continue;
            var vertices = mesh.vertices;
            var materials = renderer.sharedMaterials;
            var slotCount = Mathf.Min(mesh.subMeshCount, materials != null ? materials.Length : 0);
            for (var slot = 0; slot < slotCount; slot++)
            {
                if (!IsCompleteTreeTrunkMaterial(materials[slot]))
                    continue;
                var indices = mesh.GetIndices(slot);
                foreach (var index in indices)
                {
                    if (index < 0 || index >= vertices.Length)
                        continue;
                    var worldY = renderer.transform.TransformPoint(vertices[index]).y;
                    if (float.IsNaN(worldY) || float.IsInfinity(worldY))
                        continue;
                    trunkMinimumY = Mathf.Min(trunkMinimumY, worldY);
                    trunkMaximumY = Mathf.Max(trunkMaximumY, worldY);
                    found = true;
                }
            }
        }
        return found && trunkMaximumY > trunkMinimumY;
    }

    private static bool IsCompleteTreeTrunkMaterial(Material material)
    {
        if (material == null || string.IsNullOrEmpty(material.name))
            return false;
        var name = material.name.ToLowerInvariant();
        return name.Contains("pine_bark") ||
               name.Contains("trunk_pine") ||
               name.Contains("bark_mat") ||
               name.Contains("bark_2_mat");
    }

    private static int AddDirectPrefabInstances(
        Transform parent,
        System.Random random,
        string prefix,
        string[] prefabPaths,
        int target,
        float laneHalfWidth,
        float minimumSeparation,
        float embedMeters,
        float minimumRelativeScale,
        float maximumRelativeScale,
        System.Collections.Generic.List<Vector2> occupied,
        bool allowNearExisting)
    {
        var prefabs = new System.Collections.Generic.List<GameObject>();
        foreach (var path in prefabPaths)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                throw new InvalidOperationException("Required direct native prefab is missing: " + path);
            prefabs.Add(prefab);
        }
        ValidateDownwardOnlyScaleRange(minimumRelativeScale, maximumRelativeScale, prefix);

        var placed = 0;
        var attempts = 0;
        var halfWidth = MapWidth * 0.5f - 2.3f;
        while (placed < target && attempts++ < target * 120)
        {
            var x = Mathf.Lerp(-halfWidth, halfWidth, (float)random.NextDouble());
            var z = Mathf.Lerp(4.5f, MapLength - 4.5f, (float)random.NextDouble());
            if (IsGameplayClearing(x, z, laneHalfWidth) ||
                IsNearAnyPlayerSpawn(x, z, 1.80f) ||
                (!allowNearExisting && IsTooCloseToExistingSlot(occupied, x, z, minimumSeparation)))
                continue;

            var prefab = prefabs[placed % prefabs.Count];
            var instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (instance == null)
                throw new InvalidOperationException("Could not instantiate direct native prefab: " + prefab.name);
            RemoveMissingNativeScripts(instance);
            instance.name = prefix + placed.ToString("000") + "_" + prefab.name;
            instance.transform.localPosition = new Vector3(x, HeightAt(x, z) - embedMeters, z);
            instance.transform.localRotation = Quaternion.Euler(0f, Mathf.Lerp(0f, 360f, (float)random.NextDouble()), 0f);
            // Retain the complete native prefab and its aspect ratio. The
            // bush multiplier is below 1.0 by contract, so a varied bush can
            // be smaller but can never become larger than its current source
            // scale or be turned into a tree-sized prop.
            var sourceScale = instance.transform.localScale;
            var relativeScale = Mathf.Lerp(minimumRelativeScale, maximumRelativeScale, (float)random.NextDouble());
            instance.transform.localScale = sourceScale * relativeScale;
            occupied.Add(new Vector2(x, z));
            placed++;
        }
        if (placed != target)
            throw new InvalidOperationException("Could not place all direct native prefabs. Requested=" + target + ", placed=" + placed + ", prefix=" + prefix);
        return placed;
    }

    private static void ValidateDownwardOnlyScaleRange(float minimumRelativeScale, float maximumRelativeScale, string prefix)
    {
        if (minimumRelativeScale <= 0f || maximumRelativeScale < minimumRelativeScale || maximumRelativeScale > 1f)
        {
            throw new InvalidOperationException(
                "Native prefab scale range must be positive, ordered, and no greater than source scale. prefix=" + prefix +
                ", range=" + minimumRelativeScale.ToString("0.###", CultureInfo.InvariantCulture) + ".." +
                maximumRelativeScale.ToString("0.###", CultureInfo.InvariantCulture));
        }
    }

    private static int AddDirectGroundCover(Transform parent, System.Random random, System.Collections.Generic.List<Vector2> occupied)
    {
        var grassPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NativeAssetRoot + "/GameObject/Grass 3.prefab") ??
                          AssetDatabase.LoadAssetAtPath<GameObject>(NativeAssetRoot + "/GameObject/Grass Green LOD 3 Type 2.prefab");
        // Grass 3's extracted prefab points at a game-only material GUID that
        // cannot resolve in this authoring project. Assign the exact raw
        // MixedGrass material explicitly before material packing so every
        // instance has a real proxy/material dependency in the bundle.
        var grassMaterial = AssetDatabase.LoadAssetAtPath<Material>(NativeAssetRoot + "/Material/MixedGrass afghan.mat");
        if (grassPrefab == null || grassMaterial == null)
        {
            Debug.LogWarning("Native grass-clump prefab or exact MixedGrass material is unavailable; the terrain still uses the genuine Floor_Grass texture.");
            return 0;
        }
        var placed = 0;
        var attempts = 0;
        var halfWidth = MapWidth * 0.5f - 1.6f;
        while (placed < DirectGroundCoverCount && attempts++ < DirectGroundCoverCount * 100)
        {
            var x = Mathf.Lerp(-halfWidth, halfWidth, (float)random.NextDouble());
            var z = Mathf.Lerp(2.5f, MapLength - 2.5f, (float)random.NextDouble());
            // Official OPERATOR maps do not distribute every terrain detail
            // uniformly. Their BRG terrain-detail system is denser over grass
            // patches, thins it across dirt, and leaves rock shoulders mostly
            // exposed. Mirror that visual layering with complete native
            // grass-clump prefabs while retaining a little growth in the
            // central route so it reads as an overgrown clearing, not a road.
            if (!ShouldPlaceNativeGroundCover(x, z, random))
                continue;
            var instance = PrefabUtility.InstantiatePrefab(grassPrefab, parent) as GameObject;
            if (instance == null)
                continue;
            RemoveMissingNativeScripts(instance);
            instance.name = "NATIVE_GRASS_" + placed.ToString("000");
            instance.transform.localPosition = new Vector3(x, HeightAt(x, z) + 0.015f, z);
            instance.transform.localRotation = Quaternion.Euler(0f, Mathf.Lerp(0f, 360f, (float)random.NextDouble()), 0f);
            // Grass 3 is 1.22m at prefab scale. Keep every clump below that
            // native source height, but use a fuller 0.36..0.62 variation so
            // the 34m x 96m forest floor reads continuously vegetated at
            // player height without turning into waist-high brush.
            instance.transform.localScale = Vector3.one * Mathf.Lerp(0.36f, 0.62f, (float)random.NextDouble());
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                if (materials == null || materials.Length == 0)
                {
                    renderer.sharedMaterial = grassMaterial;
                    continue;
                }
                var repaired = false;
                for (var materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    if (materials[materialIndex] != null)
                        continue;
                    materials[materialIndex] = grassMaterial;
                    repaired = true;
                }
                if (repaired)
                    renderer.sharedMaterials = materials;
            }
            placed++;
        }
        if (placed != DirectGroundCoverCount)
            throw new InvalidOperationException(
                "Could not place all clustered native grass clumps. Requested=" + DirectGroundCoverCount + ", placed=" + placed);
        BuildDirectGroundCoverBatches(parent);
        return placed;
    }

    private static void BuildDirectGroundCoverBatches(Transform parent)
    {
        if (parent == null)
            return;

        var grassRoots = new List<Transform>();
        foreach (Transform candidate in parent)
        {
            if (candidate != null && candidate.name.StartsWith("NATIVE_GRASS_", StringComparison.OrdinalIgnoreCase))
                grassRoots.Add(candidate);
        }
        if (grassRoots.Count == 0)
            return;

        Directory.CreateDirectory(GroundCoverBatchDirectory);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var groups = new Dictionary<string, GroundCoverBatchGroup>(StringComparer.Ordinal);
        var minX = -MapWidth * 0.5f;
        var maxX = MapWidth * 0.5f;
        var minZ = 0f;
        var maxZ = MapLength;
        var columnWidth = (maxX - minX) / GroundCoverBatchColumns;
        var rowLength = (maxZ - minZ) / GroundCoverBatchRows;

        foreach (var grassRoot in grassRoots)
        {
            foreach (var filter in grassRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter == null || filter.sharedMesh == null || filter.sharedMesh.subMeshCount == 0)
                    continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null)
                    continue;
                var materials = renderer.sharedMaterials;
                var localPosition = filter.transform.position;
                var column = Mathf.Clamp(Mathf.FloorToInt((localPosition.x - minX) / columnWidth), 0, GroundCoverBatchColumns - 1);
                var row = Mathf.Clamp(Mathf.FloorToInt((localPosition.z - minZ) / rowLength), 0, GroundCoverBatchRows - 1);
                for (var subMesh = 0; subMesh < filter.sharedMesh.subMeshCount; subMesh++)
                {
                    var material = materials != null && subMesh < materials.Length ? materials[subMesh] : null;
                    if (material == null)
                        continue;
                    var key = column.ToString(CultureInfo.InvariantCulture) + ":" + row.ToString(CultureInfo.InvariantCulture) + ":" + material.GetInstanceID().ToString(CultureInfo.InvariantCulture);
                    if (!groups.TryGetValue(key, out var group))
                    {
                        group = new GroundCoverBatchGroup { Column = column, Row = row, Material = material };
                        groups.Add(key, group);
                    }
                    group.Instances.Add(new CombineInstance
                    {
                        mesh = filter.sharedMesh,
                        subMeshIndex = subMesh,
                        transform = filter.transform.localToWorldMatrix
                    });
                }
            }
        }
        if (groups.Count == 0)
            return;

        var batchRoot = new GameObject("NATIVE_GROUND_COVER_BATCH");
        batchRoot.transform.SetParent(parent, false);
        batchRoot.isStatic = true;
        var batchIndex = 0;
        foreach (var group in groups.Values.OrderBy(value => value.Row).ThenBy(value => value.Column).ThenBy(value => value.Material.name, StringComparer.Ordinal))
        {
            var combined = new Mesh
            {
                name = "NATIVE_GROUND_COVER_BATCH_MESH_" + batchIndex.ToString("000", CultureInfo.InvariantCulture),
                indexFormat = IndexFormat.UInt32
            };
            combined.CombineMeshes(group.Instances.ToArray(), true, true, false);
            if (combined.vertexCount == 0)
            {
                UnityEngine.Object.DestroyImmediate(combined);
                continue;
            }
            var assetPath = GroundCoverBatchDirectory + "/" + combined.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(combined, assetPath);
                existing = combined;
            }
            else
            {
                EditorUtility.CopySerialized(combined, existing);
                UnityEngine.Object.DestroyImmediate(combined);
            }
            var batch = new GameObject("NATIVE_GROUND_COVER_BATCH_" + batchIndex.ToString("000", CultureInfo.InvariantCulture));
            batch.transform.SetParent(batchRoot.transform, false);
            var meshFilter = batch.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = existing;
            var meshRenderer = batch.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = group.Material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.On;
            meshRenderer.receiveShadows = true;
            meshRenderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            meshRenderer.allowOcclusionWhenDynamic = true;
            batch.isStatic = true;
            batchIndex++;
        }

        // Keep the original complete prefab roots serialized for provenance,
        // transform inspection, and the explicit debug bypass flag. Their
        // renderers are disabled in the normal bundle because each exact
        // source mesh now has one equivalent material-preserving batch.
        foreach (var grassRoot in grassRoots)
        {
            foreach (var renderer in grassRoot.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Built spatial native ground-cover batches: sourceRoots=" + grassRoots.Count + ", batches=" + batchIndex + ", cellGrid=" + GroundCoverBatchColumns + "x" + GroundCoverBatchRows + ", source mesh/material/UV/vertex-color closure preserved.");
    }

    private static bool ShouldPlaceNativeGroundCover(float x, float z, System.Random random)
    {
        var patch = GetSurfacePatch(x, z);
        var density = patch == SurfacePatch.Grass ? 0.92f :
                      patch == SurfacePatch.Dirt ? 0.58f : 0.12f;
        // Two low-frequency layers create visible grass-rich and grass-thin
        // areas, like a terrain-detail density map, without blocky cells or
        // repeating authored rows. This is deliberately deterministic so a
        // rebuild preserves the investigated layout.
        var cluster =
            Mathf.Sin(x * 0.37f + z * 0.21f) * 0.21f +
            Mathf.Cos(x * 0.18f - z * 0.44f) * 0.16f +
            Mathf.Sin(x * 0.69f + z * 0.12f) * 0.08f;
        density *= Mathf.Clamp(0.64f + cluster, 0.35f, 1.0f);
        var distanceFromFootpath = Mathf.Abs(x - LaneCenterAt(z));
        // Keep the route legible at ankle height, but leave it fully grown:
        // thinning only inside the 1.35m walking corridor avoids recreating a
        // road-shaped stripe through the middle of the forest.
        if (distanceFromFootpath < FootpathHalfWidth + 0.15f)
            density *= 0.94f;
        return (float)random.NextDouble() <= Mathf.Clamp01(density);
    }

    private static int AddDirectRocks(Transform parent, System.Random random, System.Collections.Generic.List<Vector2> occupied)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(CompleteNativeSmallRockVariant.MeshPath);
        var material = AssetDatabase.LoadAssetAtPath<Material>(CompleteNativeSmallRockVariant.MaterialPath);
        if (mesh == null || material == null)
        {
            Debug.LogWarning("Complete native small-rock mesh or material is unavailable; the terrain still contains the game rock texture.");
            return 0;
        }
        if (mesh.vertexCount <= 0 || mesh.subMeshCount <= 0 || mesh.bounds.size.sqrMagnitude < 0.01f)
            throw new InvalidOperationException("Native small-rock mesh is not a complete renderable LOD0 asset: " + CompleteNativeSmallRockVariant.MeshPath);
        var placed = 0;
        var attempts = 0;
        var halfWidth = MapWidth * 0.5f - 2.4f;
        while (placed < DirectRockCount && attempts++ < DirectRockCount * 60)
        {
            var x = Mathf.Lerp(-halfWidth, halfWidth, (float)random.NextDouble());
            var z = Mathf.Lerp(5f, MapLength - 5f, (float)random.NextDouble());
            if (IsGameplayClearing(x, z, FootpathHalfWidth + 0.75f) ||
                IsNearAnyPlayerSpawn(x, z, 2.40f) ||
                IsTooCloseToExistingSlot(occupied, x, z, 2.4f))
                continue;
            var rock = new GameObject("NATIVE_ROCK_" + placed.ToString("000"));
            rock.transform.SetParent(parent, false);
            rock.transform.localPosition = new Vector3(x, HeightAt(x, z) - CompleteNativeSmallRockVariant.EmbedMeters, z);
            rock.transform.localRotation = Quaternion.Euler(
                Mathf.Lerp(-8f, 8f, (float)random.NextDouble()),
                Mathf.Lerp(0f, 360f, (float)random.NextDouble()),
                Mathf.Lerp(-8f, 8f, (float)random.NextDouble()));
            rock.transform.localScale = Vector3.one * Mathf.Lerp(
                CompleteNativeSmallRockVariant.MinimumScale,
                CompleteNativeSmallRockVariant.MaximumScale,
                (float)random.NextDouble());
            rock.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = rock.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            rock.AddComponent<MeshCollider>().sharedMesh = mesh;
            occupied.Add(new Vector2(x, z));
            placed++;
        }
        return placed;
    }

    private static int AddDirectBoulders(Transform parent, System.Random random, System.Collections.Generic.List<Vector2> occupied)
    {
        var variants = new List<(Mesh Mesh, Material Material, NativeBoulderVariant Definition)>();
        foreach (var definition in CompleteNativeBoulderVariants)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(definition.MeshPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(definition.MaterialPath);
            if (mesh == null || material == null)
                throw new InvalidOperationException(
                    "Required complete native boulder asset is unavailable. mesh=" + definition.MeshPath +
                    ", material=" + definition.MaterialPath);
            if (mesh.vertexCount <= 0 || mesh.subMeshCount <= 0 || mesh.bounds.size.sqrMagnitude < 0.01f)
                throw new InvalidOperationException("Native boulder mesh is not a complete renderable LOD0 asset: " + definition.MeshPath);
            variants.Add((mesh, material, definition));
        }

        var placed = 0;
        var attempts = 0;
        var halfWidth = MapWidth * 0.5f - 2.8f;
        // The dense-center layout intentionally excludes mature trunks, real
        // spawn pockets, and the winding footpath. Keep those safety envelopes
        // intact and give deterministic placement a larger search budget
        // rather than accepting an unsafe fourteenth boulder.
        while (placed < DirectBoulderCount && attempts++ < DirectBoulderCount * 500)
        {
            var x = Mathf.Lerp(-halfWidth, halfWidth, (float)random.NextDouble());
            var z = Mathf.Lerp(8f, MapLength - 8f, (float)random.NextDouble());
            if (IsGameplayClearing(x, z, FootpathHalfWidth + 1.15f) ||
                IsNearAnyPlayerSpawn(x, z, BoulderSpawnClearance) ||
                IsTooCloseToExistingSlot(occupied, x, z, BoulderMinimumPropClearance))
                continue;

            var variant = variants[placed % variants.Count];

            var boulder = new GameObject("NATIVE_BOULDER_" + placed.ToString("000"));
            boulder.transform.SetParent(parent, false);
            // Every selected LOD0 boulder has an authored bottom surface.
            // Embed that bottom a few centimeters into the sampled hill so it
            // reads as grounded from every slope/view angle rather than as a
            // floating prop or a clipped half-mesh.
            boulder.transform.localPosition = new Vector3(x, HeightAt(x, z) - variant.Definition.EmbedMeters, z);
            boulder.transform.localRotation = Quaternion.Euler(
                Mathf.Lerp(-7f, 7f, (float)random.NextDouble()),
                Mathf.Lerp(0f, 360f, (float)random.NextDouble()),
                Mathf.Lerp(-7f, 7f, (float)random.NextDouble()));
            var scale = Mathf.Lerp(variant.Definition.MinimumScale, variant.Definition.MaximumScale, (float)random.NextDouble());
            boulder.transform.localScale = new Vector3(scale * Mathf.Lerp(0.92f, 1.08f, (float)random.NextDouble()), scale, scale * Mathf.Lerp(0.92f, 1.08f, (float)random.NextDouble()));
            boulder.AddComponent<MeshFilter>().sharedMesh = variant.Mesh;
            var renderer = boulder.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = variant.Material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            boulder.AddComponent<MeshCollider>().sharedMesh = variant.Mesh;
            occupied.Add(new Vector2(x, z));
            placed++;
        }
        if (placed != DirectBoulderCount)
            throw new InvalidOperationException("Could not place all native boulders. Requested=" + DirectBoulderCount + ", placed=" + placed);
        return placed;
    }

    private static int AddDirectSandbags(
        Transform parent,
        System.Collections.Generic.List<Vector2> occupied)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(NativeAssetRoot + "/Material/SandBag.mat") ??
                       AssetDatabase.LoadAssetAtPath<Material>(NativeAssetRoot + "/Material/M_Sandbag.mat");
        if (material == null)
        {
            Debug.LogWarning("Native sandbag material is unavailable.");
            return 0;
        }

        var variants = new List<(NativeSandbagVariant Definition, Mesh Mesh)>();
        foreach (var definition in CompleteNativeSandbagVariants)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(definition.MeshPath);
            if (mesh == null || mesh.vertexCount <= 0 || mesh.subMeshCount <= 0 || mesh.bounds.size.sqrMagnitude < 0.01f)
                throw new InvalidOperationException("Required complete native LOD0 sandbag mesh is unavailable: " + definition.MeshPath);
            if ((mesh.bounds.center - definition.SupportBounds.center).sqrMagnitude > 0.000001f ||
                (mesh.bounds.size - definition.SupportBounds.size).sqrMagnitude > 0.000001f)
            {
                throw new InvalidOperationException(
                    "Recorded full native sandbag support bounds no longer match the selected mesh: " + definition.MeshPath);
            }
            variants.Add((definition, mesh));
        }

        if (RandomizedSandbagPlacements.Length != DirectSandbagCount)
            throw new InvalidOperationException("Randomized native sandbag placement count does not match DirectSandbagCount.");

        var count = 0;
        foreach (var placement in RandomizedSandbagPlacements)
        {
            var variant = variants.Single(candidate =>
                string.Equals(candidate.Definition.Name, placement.VariantName, StringComparison.Ordinal));
            var request = new Vector3(placement.Position.x, placement.Position.y, placement.Yaw);
            if (!TryResolveSlopeSafeSandbagPlacement(
                    request,
                    variant.Mesh,
                    occupied,
                    out var groundedPosition,
                    out var groundSpan))
            {
                throw new InvalidOperationException(
                    "Curated randomized sandbag clearing failed its spawn-safe, footpath-safe, or full-footprint slope-safe gate at " +
                    placement.Position + ".");
            }

            var sandbag = new GameObject(
                "NATIVE_SANDBAG_" + count.ToString("000") + "_" + variant.Definition.Name);
            sandbag.transform.SetParent(parent, false);
            sandbag.transform.localPosition = groundedPosition;
            sandbag.transform.localRotation = Quaternion.Euler(0f, placement.Yaw, 0f);
            sandbag.AddComponent<MeshFilter>().sharedMesh = variant.Mesh;
            var renderer = sandbag.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            var collider = sandbag.AddComponent<BoxCollider>();
            // Mesh.bounds includes the authored local offset as well as every
            // complete branch of a curved wall, unlike the old generic box.
            collider.center = variant.Mesh.bounds.center;
            collider.size = variant.Mesh.bounds.size;
            occupied.Add(new Vector2(groundedPosition.x, groundedPosition.z));
            Debug.Log(
                "Placed curated randomized slope-safe " + variant.Definition.Name + " sandbag " + sandbag.name +
                " at " + groundedPosition + " with sampled ground span=" +
                groundSpan.ToString("0.###") + "m.");
            count++;
        }
        if (count != DirectSandbagCount)
            throw new InvalidOperationException(
                "Randomized slope-safe sandbag placement changed unexpectedly. Requested=" + DirectSandbagCount + ", placed=" + count + ".");
        return count;
    }

    private static bool TryResolveSlopeSafeSandbagPlacement(
        Vector3 requestedPlacement,
        Mesh mesh,
        System.Collections.Generic.List<Vector2> occupied,
        out Vector3 groundedPosition,
        out float groundSpan)
    {
        groundedPosition = Vector3.zero;
        groundSpan = float.PositiveInfinity;
        var requestedX = requestedPlacement.x;
        var requestedZ = requestedPlacement.y;
        var yaw = requestedPlacement.z;
        var bounds = mesh.bounds;
        var candidateFound = false;
        var bestScore = float.PositiveInfinity;
        // The old compact search depended on a terrain support pad. Search the
        // complete playable forest instead, so each request can relocate to a
        // real naturally level patch rather than changing the hillside under
        // the cover. The score preserves the requested distribution whenever
        // more than one natural clearing is valid.
        var minimumX = -MapWidth * 0.5f + 2f;
        var maximumX = MapWidth * 0.5f - 2f;
        for (var x = minimumX; x <= maximumX; x += 0.5f)
        {
            for (var z = 3f; z <= MapLength - 3f; z += 0.5f)
            {
                if (IsGameplayClearing(x, z, FootpathHalfWidth + 0.75f) ||
                    IsNearAnyPlayerSpawn(x, z, HardCoverSpawnClearance) ||
                    IsTooCloseToExistingSlot(occupied, x, z, 4.1f))
                {
                    continue;
                }

                SampleSandbagGround(x, z, yaw, bounds, out var minimumGround, out var maximumGround);
                var span = maximumGround - minimumGround;
                if (span > SandbagMaximumGroundSpan)
                    continue;

                var distance = Mathf.Sqrt((x - requestedX) * (x - requestedX) + (z - requestedZ) * (z - requestedZ));
                var score = distance + span * 0.05f;
                if (candidateFound && score >= bestScore)
                    continue;

                candidateFound = true;
                bestScore = score;
                groundSpan = span;
                // The root is derived from the actual lowest local mesh point
                // rather than a hard-coded straight-wall vertex. This embeds
                // the entire underside below the minimum sampled hill height
                // for straight and both curved complete native variants.
                groundedPosition = new Vector3(
                    x,
                    minimumGround - bounds.min.y - SandbagRootEmbedMeters,
                    z);
            }
        }
        return candidateFound;
    }

    private static void SampleSandbagGround(
        float x,
        float z,
        float yaw,
        Bounds bounds,
        out float minimumGround,
        out float maximumGround)
    {
        var rotation = Quaternion.Euler(0f, yaw, 0f);
        minimumGround = float.PositiveInfinity;
        maximumGround = float.NegativeInfinity;
        var samples = new[]
        {
            new Vector2(bounds.center.x, bounds.center.z),
            new Vector2(bounds.min.x, bounds.min.z),
            new Vector2(bounds.min.x, bounds.max.z),
            new Vector2(bounds.max.x, bounds.min.z),
            new Vector2(bounds.max.x, bounds.max.z)
        };
        foreach (var sample in samples)
        {
            var worldOffset = rotation * new Vector3(sample.x, 0f, sample.y);
            var height = HeightAt(x + worldOffset.x, z + worldOffset.z);
            minimumGround = Mathf.Min(minimumGround, height);
            maximumGround = Mathf.Max(maximumGround, height);
        }
    }

    private static void RemoveMissingNativeScripts(GameObject root)
    {
        // AssetRipper faithfully preserves game MonoBehaviour references. The
        // scripts themselves are not part of this authoring project, so strip
        // only missing components before serializing a standalone private
        // bundle. MeshRenderer, LODGroup, colliders, meshes and materials stay
        // intact.
        foreach (var node in root.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(node.gameObject);
    }

    private static void AddInvisibleBoundary(Transform parent)
    {
        // Boundary collision now sits at the outer edge of the real hilly
        // TerrainData. Players may enter the 18m/22m foothill band and climb
        // its lower half, while the remaining terrain/forest ring continues
        // beyond the wall to hide the edge from every gameplay view.
        const float wallHeight = 60f;
        const float wallCenterY = 26f;
        var centerX = (TraversableTerrainMinX + TraversableTerrainMaxX) * 0.5f;
        var centerZ = (TraversableTerrainMinZ + TraversableTerrainMaxZ) * 0.5f;
        AddBoundaryCollider(parent, "COL_Boundary_West", new Vector3(TraversableTerrainMinX - 0.8f, wallCenterY, centerZ), new Vector3(1.6f, wallHeight, TraversableTerrainLength + 4f));
        AddBoundaryCollider(parent, "COL_Boundary_East", new Vector3(TraversableTerrainMaxX + 0.8f, wallCenterY, centerZ), new Vector3(1.6f, wallHeight, TraversableTerrainLength + 4f));
        AddBoundaryCollider(parent, "COL_Boundary_South", new Vector3(centerX, wallCenterY, TraversableTerrainMinZ - 0.8f), new Vector3(TraversableTerrainWidth + 4f, wallHeight, 1.6f));
        AddBoundaryCollider(parent, "COL_Boundary_North", new Vector3(centerX, wallCenterY, TraversableTerrainMaxZ + 0.8f), new Vector3(TraversableTerrainWidth + 4f, wallHeight, 1.6f));
    }

    private static void AddBoundaryCollider(Transform parent, string name, Vector3 center, Vector3 size)
    {
        var boundary = new GameObject(name);
        boundary.transform.SetParent(parent, false);
        boundary.transform.localPosition = center;
        var collider = boundary.AddComponent<BoxCollider>();
        collider.size = size;
    }

    private static void AddNativeFoliageSlots(Transform parent)
    {
        var slotRoot = new GameObject("NATIVE_FOREST_SLOTS");
        slotRoot.transform.SetParent(parent, false);
        var random = new System.Random(20260727);
        var treeCount = AddSlots(slotRoot.transform, random, "NATIVE_TREE_SLOT_", DirectTreeCount, 0.9f, 1.35f, 3.8f, 2.7f);
        var understoryCount = AddSlots(slotRoot.transform, random, "NATIVE_UNDERSTORY_SLOT_", DirectBushCount, 0.55f, 1.1f, 1.5f, 1.25f);
        slotRoot.SetActive(false);
        Debug.Log("Created native forest placement slots: trees=" + treeCount + ", understory=" + understoryCount + ".");
    }

    private static int AddSlots(Transform parent, System.Random random, string prefix, int target, float minScale, float maxScale, float laneHalfWidth, float minimumSeparation)
    {
        var placed = 0;
        var attempts = 0;
        var occupied = new System.Collections.Generic.List<Vector2>();
        var halfWidth = MapWidth * 0.5f - 2.5f;
        while (placed < target && attempts++ < target * 80)
        {
            var x = Mathf.Lerp(-halfWidth, halfWidth, (float)random.NextDouble());
            var z = Mathf.Lerp(4f, MapLength - 4f, (float)random.NextDouble());
            if (IsGameplayClearing(x, z, laneHalfWidth) || IsTooCloseToExistingSlot(occupied, x, z, minimumSeparation))
                continue;

            var slot = new GameObject(prefix + placed.ToString("0000"));
            slot.transform.SetParent(parent, false);
            slot.transform.localPosition = new Vector3(x, HeightAt(x, z), z);
            slot.transform.localRotation = Quaternion.Euler(0f, Mathf.Lerp(0f, 360f, (float)random.NextDouble()), 0f);
            var scale = Mathf.Lerp(minScale, maxScale, (float)random.NextDouble());
            slot.transform.localScale = Vector3.one * scale;
            slot.SetActive(false);
            occupied.Add(new Vector2(x, z));
            placed++;
        }
        if (placed != target)
            throw new InvalidOperationException("Could not place all forest slots. Requested=" + target + ", placed=" + placed);
        return placed;
    }

    private static bool IsTooCloseToExistingSlot(System.Collections.Generic.List<Vector2> occupied, float x, float z, float minimumSeparation)
    {
        var minimumDistanceSquared = minimumSeparation * minimumSeparation;
        foreach (var existing in occupied)
        {
            var deltaX = existing.x - x;
            var deltaZ = existing.y - z;
            if (deltaX * deltaX + deltaZ * deltaZ < minimumDistanceSquared)
                return true;
        }
        return false;
    }

    private static bool IsNearAnyPlayerSpawn(float x, float z, float clearance)
    {
        var clearanceSquared = clearance * clearance;
        foreach (var spawn in FfaSpawnRootPositions)
        {
            var deltaX = spawn.x - x;
            var deltaZ = spawn.y - z;
            if (deltaX * deltaX + deltaZ * deltaZ < clearanceSquared)
                return true;
        }
        foreach (var center in TeamSpawnClusterCenters)
        {
            foreach (var offset in TeamSpawnOffsets)
            {
                var deltaX = center.x + offset.x - x;
                var deltaZ = center.y + offset.y - z;
                if (deltaX * deltaX + deltaZ * deltaZ < clearanceSquared)
                    return true;
            }
        }
        return false;
    }

    private static bool IsGameplayClearing(float x, float z, float laneHalfWidth)
    {
        // The winding footpath and its two team-clearance zones keep the
        // dense forest walkable. Callers supply their own footprint: a low
        // bush can approach more closely than a complete native tree trunk.
        var center = LaneCenterAt(z);
        if (Mathf.Abs(x - center) < laneHalfWidth)
            return true;
        if (z < 14f || z > MapLength - 14f)
            return true;
        return false;
    }

    private static bool IsTreeGameplayClearing(float x, float z, float laneHalfWidth)
    {
        // Trees may occupy the expanded foothill bands at the playable ends.
        // Only the winding route is a global trunk exclusion; spawn pockets
        // remain protected by IsNearAnyPlayerSpawn at the call sites.
        return Mathf.Abs(x - LaneCenterAt(z)) < laneHalfWidth;
    }

    private static float LaneCenterAt(float z)
    {
        // A small organic wandering path connects the team clearings. It is
        // deliberately not a wide central road and fades back to the exact
        // team-spawn centers near each end of the map.
        var southFade = SmoothThreshold(12f, 17f, z);
        var northFade = 1f - SmoothThreshold(79f, 84f, z);
        var amplitude = Mathf.Min(southFade, northFade);
        return (1.65f * Mathf.Sin((z - 17f) * 0.54f) + 0.45f * Mathf.Sin(z * 0.16f)) * amplitude;
    }

    private static void AddSpawnCluster(Transform parent, string prefix, float x, float z, float yaw)
    {
        for (var i = 0; i < TeamSpawnOffsets.Length; i++)
        {
            var spawnX = x + TeamSpawnOffsets[i].x;
            var spawnZ = z + TeamSpawnOffsets[i].y;
            var marker = new GameObject(prefix + "_Spawn_" + i.ToString("00"));
            marker.transform.SetParent(parent, false);
            // Keep the marker effectively on the collision surface.  A tiny
            // clearance avoids numerical penetration without putting a player
            // visibly in the air above the hill mesh.
            marker.transform.localPosition = new Vector3(spawnX, HeightAt(spawnX, spawnZ) + 0.03f, spawnZ);
            marker.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            marker.SetActive(false);
        }
    }

    private static void AddFfaSpawnMarkers(Transform parent)
    {
        if (FfaSpawnRootPositions.Length != FfaSpawnCount || FfaSpawnIndices.Length != FfaSpawnCount)
            throw new InvalidOperationException("FFA woodland-spawn layout does not match the Office FFA marker count.");
        // Every marker corresponds to an actual Office `spawn` / `spawn_#`
        // transform.  The locations are woodland pockets rather than a
        // repetitive lane column, and each is sampled against the same
        // collision terrain as team starts.
        for (var ordinal = 0; ordinal < FfaSpawnCount; ordinal++)
        {
            var index = FfaSpawnIndices[ordinal];
            var location = FfaSpawnRootPositions[ordinal];
            var x = location.x;
            var z = location.y;
            var marker = new GameObject("FFA_Spawn_" + index.ToString("00"));
            marker.transform.SetParent(parent, false);
            marker.transform.localPosition = new Vector3(x, HeightAt(x, z) + 0.03f, z);
            marker.transform.localRotation = Quaternion.Euler(0f, ordinal % 2 == 0 ? 0f : 180f, 0f);
            marker.SetActive(false);
        }
    }

    private static float HeightAt(float x, float z)
    {
        return HeightAtWithoutSandbagSupportPads(x, z);
    }

    private static float HeightAtWithoutSandbagSupportPads(float x, float z)
    {
        var rolling =
            Mathf.Sin(z * 0.14f + x * 0.08f) * 0.72f +
            Mathf.Sin(x * 0.31f - z * 0.075f) * 0.42f +
            Mathf.Cos(z * 0.23f) * 0.24f;
        var hills =
            Gaussian(x + 8f, z - 23f, 8f, 13f) * 3.2f +
            Gaussian(x - 7f, z - 47f, 9f, 16f) * 3.8f +
            Gaussian(x + 9f, z - 72f, 8f, 14f) * 3.3f;
        var edge = Mathf.Clamp01((Mathf.Abs(x) - 13f) / 4f);
        var raisedEdges = edge * edge * 0.85f;
        var height = rolling + hills + raisedEdges;

        var footpathCenter = LaneCenterAt(z);
        var distanceFromFootpath = Mathf.Abs(x - footpathCenter);
        var footpathFlatten = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.0f, 2.25f, distanceFromFootpath));
        // A footpath needs only a light local smoothing. The old 8m-wide 78%
        // flattening read as an artificial road and is intentionally removed.
        height = Mathf.Lerp(height, height * 0.62f, footpathFlatten);
        var spawnFlatten = Mathf.Max(
            1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 14f, z)),
            1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 14f, MapLength - z)));
        height = Mathf.Lerp(height, 0f, spawnFlatten * 0.95f);
        return Mathf.Clamp(height, -0.8f, 6.5f);
    }

    private static float ApplySandbagSupportPads(float x, float z, float height)
    {
        foreach (var placement in RandomizedSandbagPlacements)
        {
            var bounds = placement.SupportBounds;
            var relativeX = x - placement.Position.x;
            var relativeZ = z - placement.Position.y;
            // Nearly every terrain/grass sample is far outside a tiny pad.
            // Use a conservative *radial* early-out: the prior axis-aligned
            // test was not valid after a curved/straight wall had been yawed,
            // allowing some grass on the feathered edge to sample the old
            // hillside and float by a few centimetres.  The circle encloses
            // every rotated mesh-bound support rectangle plus its 0.6m fade.
            var supportRadius = Mathf.Sqrt(
                Mathf.Pow(Mathf.Abs(bounds.center.x) + bounds.extents.x, 2f) +
                Mathf.Pow(Mathf.Abs(bounds.center.z) + bounds.extents.z, 2f)) + 0.60f;
            if (relativeX * relativeX + relativeZ * relativeZ > supportRadius * supportRadius)
            {
                continue;
            }
            var radians = placement.Yaw * Mathf.Deg2Rad;
            var cosine = Mathf.Cos(radians);
            var sine = Mathf.Sin(radians);
            var localX = cosine * relativeX - sine * relativeZ;
            var localZ = sine * relativeX + cosine * relativeZ;
            var outsideX = Mathf.Max(0f, Mathf.Abs(localX - bounds.center.x) - bounds.extents.x);
            var outsideZ = Mathf.Max(0f, Mathf.Abs(localZ - bounds.center.z) - bounds.extents.z);
            // The actual mesh AABB is completely flat-supported. A short
            // 0.6m smooth feather beyond it lets the local grade rejoin the
            // hillside naturally, so these are hidden support pads—not roads.
            var influence = 1f - SmoothThreshold(0f, 0.60f, Mathf.Max(outsideX, outsideZ));
            if (influence <= 0f)
                continue;
            var supportHeight = HeightAtWithoutSandbagSupportPads(placement.Position.x, placement.Position.y);
            height = Mathf.Lerp(height, supportHeight, influence);
        }
        return height;
    }

    private static bool IsInsideTraversableTerrainFootprint(float x, float z)
    {
        return x > TraversableTerrainMinX && x < TraversableTerrainMaxX &&
               z > TraversableTerrainMinZ && z < TraversableTerrainMaxZ;
    }

    private static bool IsInsidePveMarkerFootprint(float x, float z)
    {
        return x >= TraversableTerrainMinX + PveMarkerBoundaryClearance &&
               x <= TraversableTerrainMaxX - PveMarkerBoundaryClearance &&
               z >= TraversableTerrainMinZ + PveMarkerBoundaryClearance &&
               z <= TraversableTerrainMaxZ - PveMarkerBoundaryClearance;
    }

    private static bool IsInsideNativeTerrainRenderFootprint(float x, float z)
    {
        return x > NativeTerrainMinX && x < NativeTerrainMaxX &&
               z > NativeTerrainMinZ && z < NativeTerrainMaxZ;
    }

    private static float ExteriorDistance(float x, float z)
    {
        var horizontal = Mathf.Max(0f, Mathf.Abs(x) - MapWidth * 0.5f);
        var south = Mathf.Max(0f, -z);
        var north = Mathf.Max(0f, z - MapLength);
        var longitudinal = Mathf.Max(south, north);
        return Mathf.Sqrt(horizontal * horizontal + longitudinal * longitudinal);
    }

    private static float HeightAtExterior(float x, float z)
    {
        var clampedX = Mathf.Clamp(x, -MapWidth * 0.5f, MapWidth * 0.5f);
        var clampedZ = Mathf.Clamp(z, 0f, MapLength);
        var baseHeight = HeightAt(clampedX, clampedZ);
        var distance = ExteriorDistance(x, z);
        if (distance < 0.001f)
            return baseHeight;

        // Foothills begin gently at the playable edge, then turn into a
        // visibly steeper forested ridge.  This gives players a believable
        // horizon while the inner colliders remain the actual map boundary.
        var rise = Mathf.Pow(distance, 1.42f) * 0.125f;
        var ridge =
            Mathf.Sin(x * 0.19f + z * 0.11f) * 0.78f +
            Mathf.Cos(x * 0.07f - z * 0.17f) * 0.52f;
        ridge *= SmoothThreshold(2f, 13f, distance);
        var outerCrown = SmoothThreshold(18f, 37f, distance) *
                         (1.2f + Mathf.Sin(x * 0.13f - z * 0.09f) * 0.6f);
        return baseHeight + rise + ridge + outerCrown;
    }

    private static SurfacePatch GetSurfacePatch(float x, float z)
    {
        // The runtime mask is intentionally identical to the Unity authoring
        // scene: grass remains dominant, dirt is broken into organic islands,
        // and rock stays on steeper shoulders/crowns instead of becoming a road.
        var broadNoise =
            Mathf.Sin(x * 0.43f + z * 0.19f) * 0.46f +
            Mathf.Sin(x * 0.17f - z * 0.51f) * 0.31f +
            Mathf.Cos(x * 0.71f + z * 0.37f) * 0.23f;
        var detailNoise =
            Mathf.Sin(x * 1.31f - z * 0.83f) * 0.15f +
            Mathf.Cos(x * 0.91f + z * 1.17f) * 0.12f;
        var patchNoise = broadNoise + detailNoise;
        var sample = 0.35f;
        var slope = Mathf.Sqrt(
            Mathf.Pow((HeightAt(x + sample, z) - HeightAt(x - sample, z)) / (sample * 2f), 2f) +
            Mathf.Pow((HeightAt(x, z + sample) - HeightAt(x, z - sample)) / (sample * 2f), 2f));
        var hillHeight = HeightAt(x, z);
        if ((slope > 0.54f && patchNoise > -0.16f) || (hillHeight > 4.2f && patchNoise > 0.34f))
            return SurfacePatch.Rock;
        if (patchNoise > 0.43f && slope < 0.72f)
            return SurfacePatch.Dirt;
        return SurfacePatch.Grass;
    }

    private static float Gaussian(float x, float z, float radiusX, float radiusZ)
    {
        return Mathf.Exp(-((x * x) / (radiusX * radiusX) + (z * z) / (radiusZ * radiusZ)) * 2.1f);
    }

    private enum SurfacePatch
    {
        Grass,
        Dirt,
        Rock
    }

    private static Material MakeMaterial(string name, Color color, float roughness, float metallic)
    {
        var materialPath = MaterialDirectory + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        var shader = Shader.Find("HDRP/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
        if (shader == null)
            throw new InvalidOperationException("No compatible Unity material shader is available.");
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, materialPath);
        }
        else
        {
            material.shader = shader;
        }
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Roughness")) material.SetFloat("_Roughness", roughness);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 1f - roughness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(material);
        return material;
    }
}
