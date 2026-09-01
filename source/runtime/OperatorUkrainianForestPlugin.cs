using System;
using System.Collections.Generic;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using OperatorGroceryStore;
using OperatorModAPI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using UnityEngine.Events;
using UnityEngine.UI;
#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
using GridGraph = Il2CppPathfinding.GridGraph;
using NavGraph = Il2CppPathfinding.NavGraph;
using NNConstraint = Il2CppPathfinding.NNConstraint;
using NumNeighbours = Il2CppPathfinding.NumNeighbours;
using RVOSimulator = Il2CppPathfinding.RVO.RVOSimulator;
#else
using TMPro;
using GridGraph = Pathfinding.GridGraph;
using NavGraph = Pathfinding.NavGraph;
using NNConstraint = Pathfinding.NNConstraint;
using NumNeighbours = Pathfinding.NumNeighbours;
using RVOSimulator = Pathfinding.RVO.RVOSimulator;
#endif

namespace OperatorUkrainianForest;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency("operator.modded-operations", "0.3.33")]
[BepInDependency("operator.modapi", "0.2.0-alpha.7")]
public sealed class OperatorUkrainianForestPlugin : BasePlugin
{
    public const string PluginGuid = "operator.ukrainianforest";
    public const string PluginName = "Operator Ukrainian Forest";
    public const string PluginVersion = "0.4.23";
    private const string RuntimeReadyMarkerName =
        "MODDED_OPERATIONS_RUNTIME_CONTRACT_READY";
    private const string RuntimeFailureMarkerName =
        "MODDED_OPERATIONS_RUNTIME_CONTRACT_FAILED";
    private const string RetiredRuntimeMarkerPrefix =
        "MOD_UKRAINIAN_FOREST_RETIRED_RUNTIME_CONTRACT_MARKER_";
    private const string StandaloneNavigationGraphName =
        "MOD_UkrainianForest_RuntimeNavigation";
    private const int StandaloneNavigationReleaseAuditFrames = 120;

    private const int PvpTemplateSceneIndex = 30;
    private const int PveTemplateSceneIndex = 14;
    // The shipped PVP Office FFA controller exposes `spawn` plus
    // `spawn_1`..`spawn_19` and `spawn_22`..`spawn_25`: 24 real nodes.
    private const int OfficeFfaSpawnCount = 24;
    // These values intentionally mirror the authored bundle's spawn layout.
    // They exist only during the brief period before the large forest bundle
    // has instantiated.  They let the original Office spawn transforms point
    // at grounded forest coordinates from the first network spawn instead of
    // leaving the local player at the Office's authored Y=100 positions.
    private const float ForestPlayableLength = 96f;
    private const int PreMapFallbackFfaSpawnIndex = 5;
    private const float PreMapSpawnClearance = 0.03f;
    // Private, capture-only layer used to render one exact asset against a
    // solid background.  It is never assigned during normal gameplay.
    private const int PrivateAssetReviewLayer = 29;
    private const int PrivateReviewLayer = 30;
    private const string ForestSourceScene = "Afghanistan V2 Day";
    // Only the explicit private comparison mode loads this scene, additively
    // and briefly, to clone an actually resident OPERATOR material contract.
    // PVP Woods Warehouse was inspected and supplied no usable terrain/tree
    // material templates, so it must not be treated as the foliage source.
    // Afghanistan owns the matching oak materials.  Normal play never loads
    // either source scene; it uses the bundled textures plus audited profiles.
    private static readonly string[] DirectNativeMaterialSourceScenes =
    {
        ForestSourceScene
    };
    private const string TrenchSourceScene = "TrenchMap";
    private const string MapRootName = "MOD_UkrainianForest_Runtime";
    private const string StandaloneScenePath = "Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity";
    private const string StandaloneMapMarker = "MAP_ID_community.ukrainian-forest.ukrainian-forest";
    private const string StandaloneMapId = "community.ukrainian-forest.ukrainian-forest";
    private const string NativeMaterialLibraryName = "NATIVE_MATERIAL_LIBRARY";
    private const string ForestPrefabAssetName = "assets/maps/ukrainianforest/ukrainianforestmap.prefab";
    // These TextAssets are the complete serialized material-state records for
    // the transported Pine_var10/11 LOD0 family. The portable proxy materials
    // supply textures. These records supply the resident Shader Graph's exact
    // keywords, tags, disabled passes, render queue, floats, and vectors.
    private const string PineNeedleRawMaterialAssetName =
        "assets/operatornativeassets/ukrainianpinecandidate/source/pine_needle.raw.yaml";
    private const string PineBarkRawMaterialAssetName =
        "assets/operatornativeassets/ukrainianpinecandidate/source/pine_bark.raw.yaml";
    private const string PineTrunkRawMaterialAssetName =
        "assets/operatornativeassets/ukrainianpinecandidate/source/trunk_pine_var4.raw.yaml";
    // Unity can omit a TerrainData native object from an AssetBundle while
    // retaining its path in the bundle container. The builder therefore
    // serializes these exact linear payloads and the live map binds a fresh
    // TerrainData before any spawn handoff or terrain sampling occurs.
    private const string ForestTerrainHeightPayloadAssetName = "assets/maps/ukrainianforest/terrain/runtimepayload/ukrainianforest_expandedheight_rg16.png";
    private const string ForestTerrainWeightsPayloadAssetName = "assets/maps/ukrainianforest/terrain/runtimepayload/ukrainianforest_expandedsurfaceweights_rgb.png";
    private const string ForestTerrainGrassDiffuseAssetName = "assets/operatornativeassets/texture2d/floor_grass_basecolor.png";
    private const string ForestTerrainDirtDiffuseAssetName = "assets/operatornativeassets/texture2d/dirt_0.png";
    private const string ForestTerrainRockDiffuseAssetName = "assets/operatornativeassets/texture2d/floor_rock_gray_basecolor.png";
    private const string ForestTerrainGrassNormalAssetName = "assets/operatornativeassets/texture2d/floor_grass_normal.png";
    private const string ForestTerrainRockNormalAssetName = "assets/operatornativeassets/texture2d/floor_rock_gray_normal.png";
    // Native OPERATOR mask maps. Their ORM/height channels are the missing
    // TerrainLayer contract that keeps the grass/soil surface rough.
    private const string ForestTerrainGrassMaskAssetName = "assets/operatornativeassets/texture2d/grassgreen_qheqg2_maskmap.png";
    private const string ForestTerrainDirtMaskAssetName = "assets/operatornativeassets/texture2d/aset_rock_granite_m_rgasy_maskmap.png";
    private const string ForestTerrainRockMaskAssetName = "assets/operatornativeassets/texture2d/aset_rock_granite_m_rgasy_maskmap.png";
    // Exact external-tonemapper LUT from the installed PVP map's Global
    // VolumeProfile: sharedassets3 / `AgX - Powerful`, 32^3 RGBAHalf.  The
    // builder packages the source bytes as a Texture3D so the forest profile
    // can use the same color transform rather than an editor approximation.
    private const string ForestPvpMapTonemapLutAssetName = "assets/operatornativeassets/texture3d/pvpmap_agx_powerful_lut.asset";
    private const int ForestPvpMapTonemapLutDimension = 32;
    // The invisible gameplay wall remains inside this larger native terrain
    // footprint. The visual apron keeps TerrainLayers active beyond the wall
    // before the render-only distant landscape begins.
    private const float ForestTerrainMinimumX = -47f;
    private const float ForestTerrainMinimumZ = -36f;
    private const float ForestTerrainWidth = 94f;
    private const float ForestTerrainLength = 168f;
    // The terrain extends behind the four invisible walls as a visual apron.
    // Native AI may only navigate and spawn inside the authoritative 70x140m
    // playable volume. Graph coverage over the 94x168m scenery footprint is
    // insufficient because the walls also block bullets and bot/player LOS.
    private const float ForestPlayableMinimumX = -35f;
    private const float ForestPlayableMaximumX = 35f;
    private const float ForestPlayableMinimumZ = -22f;
    private const float ForestPlayableMaximumZ = 118f;
    private const float ForestPlayableBoundaryWidth = ForestPlayableMaximumX - ForestPlayableMinimumX;
    // The deterministic bush cycle is Barberry 2, Barberry 3, Juniper. Only
    // the two original OPERATOR Barberry prefabs contain the dormant child
    // named "AI Collider" on AI_VisionBlock. The Juniper prefab has no such
    // native contract and must not receive a generated substitute.
    private const int ForestPlayableBarberrySightBlockers = 79;
    private const int ForestPerimeterBarberrySightBlockers = 104;
    private const int ForestExpectedVegetationSightBlockers =
        ForestPlayableBarberrySightBlockers + ForestPerimeterBarberrySightBlockers;
    private const float ForestPlayableBoundaryLength = ForestPlayableMaximumZ - ForestPlayableMinimumZ;
    private const float ForestPveMarkerBoundaryClearance = 2f;
    private const int ForestEnemyMarkerCount = 240;
    // Native RaidManager.CanSpawn uses a one-metre radius. Requiring two
    // metres after A* snapping prevents distinct authored candidates from
    // collapsing into an overlapping spawn pair.
    private const float ForestEnemyMarkerMinimumPlanarSeparation = 2f;
    private const float ForestPveMarkerMaximumSnapDistance = 16f;
    private const float ForestPveMarkerAlternativeProbeStep = 1f;
    private const int ForestHvtMarkerCount = 4;
    private const float ForestTerrainBaseY = -2f;
    private const float ForestTerrainHeightRange = 32f;
    private const int ForestTerrainHeightmapResolution = 1025;
    private const int ForestTerrainAlphamapResolution = 1024;
    private const int ForestTerrainDetailResolution = 512;
    private const int ForestTerrainDetailResolutionPerPatch = 16;
    // Grass, dirt, and exposed rock should stay fully rough. The installed
    // terrain template defaults to a smooth HDRP remap range unless it is
    // explicitly overridden after runtime TerrainData reconstruction.
    private const float ForestTerrainSurfaceSmoothness = 0f;
    // Match the audited official outdoor Terrain quality rather than forcing
    // the custom terrain to a substantially more expensive mesh-error budget.
    // Direct map foliage remains its authored LOD0 path; Terrain foliage is
    // disabled, so these values do not substitute lower-detail grass models.
    private const float ForestTerrainHeightmapPixelError = 5f;
    private const float ForestTerrainBasemapDistance = 1000f;
    private const float ForestTerrainTreeDistance = 5000f;
    private const float ForestTerrainTreeBillboardDistance = 50f;
    private const float ForestTerrainDetailObjectDistance = 200f;
    private const int ForestTerrainSurfaceAuditSettleFrames = 180;
    // These are the actual shaders reported by the installed OPERATOR forest
    // materials. Generic HDRP/Lit remains a last-resort fallback only.
    private const string NativeOpaqueShaderName = "Shader Graphs/BotD_Graph_Lit";
    private const string NativeFoliageShaderName = "Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff";
    // Pine_var10/11 do not use BotD_Graph_Lit for their two opaque slots.
    // The exact current-build prefab records in sharedassets21 bind both
    // `pine_bark` and `Trunk_pine_var4` to globalgamemanagers shader path 237,
    // whose compiled name is Shader Graphs/SeedMesh_Tree_Bark. Selecting the
    // BotD opaque graph leaves this shader's _MainTex, Normal_vegetation, and
    // mask_vegetation inputs unbound and renders the trunks/branches white.
    private const string NativeSeedMeshTreeBarkShaderName = "Shader Graphs/SeedMesh_Tree_Bark";
    private const string NativeBookOfTheDeadImpostorShaderName = "Shader Graphs/Book Of The Dead HemiOctahedral Impostor";
    private const string NativeHdrpLitShaderName = "HDRP/Lit";
    private const string NativeLitTemplateShaderName = "MilkShaders/Lit-Template";
    // Do not assume VectorTimeOfDay owns every shipped map: source audits of
    // PVP Office and Afghanistan both found an authored static `Nice Sun`
    // HDRP rig and no serialized VectorTimeOfDay/SunSettings instance. When
    // an active controller genuinely owns the target scene's SunLight, it is
    // authoritative and receives SetTimeOfDay.  For the static PVP Office
    // path, retain that exact root/component chain and give it the audited
    // high-day values from the shipped `PVP Woods Warehouse` scene. It is the
    // closest installed vanilla wooded-map lighting donor. That scene stores
    // no literal clock value, so call this an official high-day profile rather
    // than falsely claiming a serialized 11:00 timestamp.
    private const float ForestTimeOfDayHours = 11f;
    private const string OfficialStaticSunName = "Nice Sun";
    private const string OfficialHighDaySunSourceScene = "PVP Woods Warehouse";
    private const float OfficialHighDaySunElevationDegrees = 12.88f;
    private const float OfficialHighDaySunLux = 30000f;
    private const float OfficialHighDaySunColorTemperatureKelvin = 5500f;
    private const float OfficialHighDaySunBounceIntensity = 5f;
    // Exact serialized local rotation of level11/PVP Woods Warehouse/Nice Sun
    // in the installed 2026-07-28 build. It is deliberately a Quaternion
    // instead of a hand-picked Euler approximation so roll/azimuth stay exact.
    private static readonly Quaternion OfficialHighDaySunRotation = new Quaternion(
        0.115319036f, 0.019461127f, 0.118037127f, 0.986098409f);
    // The installed PVP-map night scene (level7) uses a low-lux moon light
    // plus a shadowless directional ambient light. These values are read from
    // that shipped scene, not invented as a generic blue tint. They are used
    // only when the target Office scene has its static Nice Sun owner and no
    // live VectorTimeOfDay controller to update both lights itself.
    private const float OfficialNightMoonLux = 40f;
    private const float OfficialNightMoonColorTemperatureKelvin = 9754f;
    private static readonly Quaternion OfficialNightMoonRotation = new Quaternion(
        0.11686850f, 0.63860989f, -0.67745668f, 0.34579131f);
    private const float OfficialNightAmbientLux = 3500f;
    private const float OfficialNightAmbientColorTemperatureKelvin = 6570f;
    private static readonly Quaternion OfficialNightAmbientRotation = new Quaternion(
        0.96095735f, 0.14374454f, 0.22723518f, -0.06528974f);
    // Never load a bundle from a SceneManager callback.  At that point Unity is
    // still activating the scene and an AssetBundle request can deadlock when a
    // caller reads its asset synchronously.
    private const int MapApplyDelayFrames = 8;
    // Keep the fallback grounding pass alive through PVP's late network/player
    // initialization. The direct MovePlayerToSpawn hook below remains active
    // for every later respawn; this window covers the solo-host path where
    // that method is not consistently invoked.
    // Keep the fallback active for five minutes.  A solo host can create its
    // networked player after the Office game-mode has completed its first
    // spawn-list refresh, so a short post-load window is not enough.
    private const int SpawnSafetyFrameWindow = 18000;
    // Spawn remapping is a safety net for late network initialization, not a
    // per-frame gameplay system.  Keep the correction window, but give the
    // physics and reflection-heavy discovery work enough time between passes
    // that walking is not interrupted by repeated SyncTransforms calls.
    private const int SpawnSafetyRepairIntervalFrames = 45;
    private const int SpawnSafetyGlobalControllerScanIntervalFrames = 180;
    private const int PveEnemyMinimum = 10;
    private const int PveEnemyMaximum = 15;
    private const int PveEnemySpawnPointCount = 12;
    private const int PveSetupDelayFrames = 300;
    private const int PveSpawnVerificationFrames = 180;
    // Character Movement Fundamentals resolves a newly teleported controller
    // against the ground on the next physics step. Keep the corrected player
    // at the terrain point for a short period and clear accumulated fall
    // velocity so the old Office Y=100 fall cannot win that race.
    private const int SpawnGroundHoldFrames = 60;
    // A source scene is only used to recover an exact live material contract.
    // Give HDRP enough rendered frames after that additive scene is released
    // before taking a private QA capture; VolumeManager otherwise still has
    // the source scene's exposure stack for one or more frames.
    private const int NativeMaterialSourceLightingSettleFrames = 90;
    private const int AstarPostLoadDelayFrames = 180;
    private const float PrefabLoadTimeoutSeconds = 20f;
    private const int OperationPrefetchPollFrameInterval = 15;
    private const int NativeFoliageInstancesPerTick = 12;
    private const int NativeForestRequestDelayFrames = 120;
    // Afghanistan V2 Day contains tens of thousands of individual foliage
    // objects.  A representative native palette is enough for the authored
    // slots; scanning every object would turn source-scene discovery into a
    // visible gameplay hitch.
    private const int NativeFoliagePaletteSearchLimit = 2048;
    private const float NativeTreeMinimumRendererHeight = 4.0f;
    private const float NativeUnderstoryMaximumRendererHeight = 4.5f;
    private const int NativeFoliageMaximumRenderersPerSource = 32;
    private const float NativeFoliageMaximumGroundCorrection = 8.0f;
    private const string AuthoredTreeTrunkGroundDatumName =
        "NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH";
    private const float AuthoredTreeBuriedTrunkFraction = 1f / 6f;
    // Low root meshes and foliage cards can extend below the trunk minimum.
    // The authored datum still keeps exactly five sixths of the trunk above.
    private const float AuthoredTreeMinimumAboveGroundFraction = 0.75f;
    private const float AuthoredTreeMaximumGroundCorrection = 12.0f;
    private const string NativeForestLayoutFileName = "native_forest_layout.json";

    private ManualLogSource log;
    private GameObject mapRoot;
    private GameObject ownedLegacyMapRoot;
    private AssetBundle bundle;
    // Modded Operations owns the standalone dependency-bundle lifetime. The
    // Forest companion borrows raw material TextAssets through its verified
    // map-asset API and never takes unload ownership.
    private readonly Dictionary<string, RawNativeMaterialState> rawNativeMaterialStates =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<int> completeRawPineMaterialInstanceIds = new();
    private readonly HashSet<string> rawNativeMaterialLoadFailures =
        new(StringComparer.OrdinalIgnoreCase);
    private Texture3D pvpMapTonemapLut;
    private bool pvpMapTonemapLutLoadAttempted;
    private TerrainData runtimeForestTerrainData;
    private bool applied;
    private bool forestRequested;
    private bool forestDressed;
    private bool trenchRequested;
    private Scene mapDestinationScene;
    private AsyncOperation forestLoadOperation;
    private AsyncOperation trenchLoadOperation;
    private AssetBundleCreateRequest bundleLoadRequest;
    private AssetBundleRequest prefabLoadRequest;
    // A 588 MB map prefab can take several seconds to deserialize after PVP
    // Office becomes visible. Observe OPERATOR's published operation scene
    // from the established scheduler, then adopt the request only after the
    // Office destination scene is live. Nothing is instantiated or reparented
    // while the operation is still transitioning.
    private AssetBundle forestPrefabPrefetchBundle;
    private AssetBundleRequest forestPrefabPrefetchRequest;
    private bool forestPrefabPrefetchQueued;
    private string forestPrefabPrefetchSource;
    private float forestPrefabPrefetchStartedAt = -1f;
    private bool forestPrefabPrefetchStallLogged;
    private bool forestPrefabPrefetchReadyLogged;
    private Type operationPrefetchOperationsType;
    private bool operationPrefetchOperationsTypeResolved;
    private int operationPrefetchNextProbeFrame;
    private string operationPrefetchLastSceneName;
    private bool mapLoadInProgress;
    private GameObject updateDriverObject;
    private ForestUpdateDriver updateDriver;
    private Action ownedDriverTick;
    private bool sceneLoadedCallbackSubscribed;
    private bool sceneUnloadedCallbackSubscribed;
    private bool stopping = true;
    private bool driverTickObserved;
    // The game can invoke more than one of the patched owners in a single
    // Unity frame (and HDRP can also issue a frame-render callback).  Keep
    // the scheduler idempotent so spawn holds and private QA counters advance
    // in real rendered frames rather than once per patched component.
    private int lastDriverTickFrame = -1;
    private int lastFrameRenderingFrame = -1;
    private static OperatorUkrainianForestPlugin instance;
    // AccessTools.TypeByName scans every loaded generated assembly. Unity's
    // interop CoreModule has a couple of intentionally-unloadable generated
    // helper types, so doing that scan in the long-lived spawn safety loop
    // emits hundreds of Harmony warnings and performs needless reflection.
    // GameManager's generated wrapper type is process-stable; resolve it
    // once, then continue to resolve only its live singleton instance.
    private static Type gameManagerInteropType;
    private static bool gameManagerInteropTypeResolved;
    private HarmonyLib.Harmony harmony;
    private bool forceSceneRequested = false;
    private int forcedSceneIndex = -1;
    private int forcedSceneDelayFrames = -1;
    private bool forcedSceneLoadAttempted;
    private UnityAction<Scene, LoadSceneMode> sceneLoadedCallback;
    private UnityAction<Scene> sceneUnloadedCallback;
    private readonly List<GameObject> lifecycleOwnedRuntimeMarkers = new();
    private readonly Dictionary<int, Material> lifecycleOwnedRuntimeMaterials = new();
    private int lastObservedSceneHandle = int.MinValue;
    private string lastObservedSceneName;
    private string lastLoadedSceneSignature;
    private Transform pendingAstarMap;
    private int astarRetryFrames;
    private int astarInitialDelayFrames;
    private bool privateOverviewCameraEnabled;
    private Camera privateReviewCamera;
    private Camera privateProbeCamera;
    private RenderTexture privateProbeRenderTarget;
    private bool privateProbeRenderCapturePending;
    private int privateGroundReviewFrames = -1;
    private bool privateBoulderViewsCaptured;
    private bool privateSandbagGroundViewsCaptured;
    // PVP and FFA wire their spawn lists late in scene activation. Keep the
    // grounded marker mapping alive through the player-network spawn window
    // so Office's original Y=100 nodes cannot win a race after the forest
    // prefab is instantiated.
    private int spawnSafetyFramesRemaining;
    private CharacterController spawnGroundHoldController;
    // OPERATOR's current player hierarchy is not guaranteed to carry a
    // CharacterController.  Keep the authoritative local-player transform as
    // the hold target too, so network-created PlayerController V3 roots are
    // protected even when CMF has not been attached beneath them yet.
    private Transform spawnGroundHoldTransform;
    private Vector3 spawnGroundHoldPosition;
    private Quaternion spawnGroundHoldRotation;
    private int spawnGroundHoldFrames;
    private bool nativeLocalSpawnMoveRequested;
    private int redirectedSpawnCount;
    private int spawnSafetyLocalRootDiagnostics;
    private int lastSpawnSafetyGlobalControllerScanFrame = -1;
    private bool pveSetupQueued;
    private bool pveSetupAttempted;
    private bool pveFallbackSpawnAttempted;
    private int pveSetupNextFrame;
    private int pveSpawnVerificationFrame = -1;
    private int pveEnemyCount;
    private bool forestGameplayReady;
    private bool deferredForestPveAllPlayersLoaded;
    private bool releasingForestPveAllPlayersLoaded;
    private bool nativeRaidPveConfigured;
    private bool nativeRaidPveSpawnRequested;
    private bool nativeRaidDonorCleanupRequested;
    private bool nativeRaidForestSpawnInvocation;
    private int suppressedNativeRaidSpawnCalls;
    private readonly List<Transform> pveEnemySpawnMarkers = new List<Transform>(PveEnemySpawnPointCount);
    // Cerberus integration is intentionally local UI composition.  The
    // stock operation catalog is populated by the host and is not a safe
    // network mutation point, so the mod adds a deterministic Modded Ops tab
    // and launches through OperationsManager's mode-aware custom-operation path.
    private const int ModdedUiProbeIntervalFrames = 120;
    private const string ModdedUiRootName = "MOD_UkrainianForest_Cerberus";
    private const string ModdedForestOperationMapId = "UKRAINE_FOREST";
    private const string ModdedForestSceneName = "PVP_Office";
    // PVP_Office has no PvE InfiltrationManager. Georgia 1 Day is used only
    // as the hidden native PvE controller host; its world is replaced by the
    // Forest before the deferred infiltration is released.
    private const string ModdedForestPveSceneName = "Georgia 1 Day";
    private sealed class ModdedCerberusUiState
    {
        public int LaptopInstanceId;
        public int SceneHandle;
        public Component Laptop;
        public GameObject LaptopObject;
        public Transform ContentParent;
        public GameObject Root;
        public GameObject Home;
        public GameObject Briefing;
        public GameObject Tab;
        public Button TabButton;
        public Button PvpButton;
        public Button PveButton;
        public Button DayButton;
        public Button NightButton;
        public Button LaunchButton;
        public Button BackButton;
        public TextMeshProUGUI BriefingText;
        public TextMeshProUGUI StatusText;
        public TextMeshProUGUI VariantText;
        public Image PreviewImage;
        public bool Night;
        public bool Pve;
    }

    private readonly struct StandaloneValidationResult
    {
        private StandaloneValidationResult(bool succeeded, string reason)
        {
            Succeeded = succeeded;
            Reason = reason ?? string.Empty;
        }

        public bool Succeeded { get; }
        public string Reason { get; }

        public static StandaloneValidationResult Success(string reason) =>
            new StandaloneValidationResult(true, reason);

        public static StandaloneValidationResult Failure(string reason) =>
            new StandaloneValidationResult(false, reason);
    }

    private readonly Dictionary<int, ModdedCerberusUiState> moddedUiStates =
        new Dictionary<int, ModdedCerberusUiState>();
    private readonly Dictionary<int, string> moddedUiCandidateDiagnostics =
        new Dictionary<int, string>();
    private Texture2D moddedUiPreviewTexture;
    private Sprite moddedUiPreviewSprite;
    private int moddedUiNextProbeFrame;
    private string moddedUiLastProbeDiagnostic;
    private bool moddedOperationPending;
    private bool moddedOperationPve;
    private float moddedOperationTimeHours = ForestTimeOfDayHours;
    private int moddedOperationRequestFrame = -1;
    // A renderer-free set of temporary collision pads is created at the same
    // deterministic spawn heights before the AssetBundle finishes loading.
    // This prevents a direct network-root placement from falling or presenting
    // the Office sky while the real hilly terrain is still being read.
    private GameObject preMapSpawnSupportRoot;
    private bool preMapOfficeSpawnAnchorsPrimed;
    private int preMapOfficeSpawnAnchorCount;
    private int preMapSkyRootRedirectCount;
    private int preMapSpawnSafetyNextFrame;
    private int gameModeSpawnHandoffCount;
    private bool mapApplyQueued;
    private Scene queuedMapDestinationScene;
    private int mapApplyQueuedAtFrame = -1;
    private float prefabLoadStartedAt = -1f;
    private bool prefabLoadStallLogged;
    private int mapLoadFailedSceneHandle = int.MinValue;
    private readonly List<GameObject> nativeTreeSources = new List<GameObject>(96);
    private readonly List<GameObject> nativeUnderstorySources = new List<GameObject>(64);
    private readonly Dictionary<string, GameObject> nativeTreeSourcesByKey = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GameObject> nativeUnderstorySourcesByKey = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
    private readonly List<GameObject> nativeSandbagSources = new List<GameObject>(16);
    private readonly Dictionary<string, GameObject> nativeSandbagSourcesByKey = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
    private readonly List<NativeFoliagePlacement> nativeFoliagePlacements = new List<NativeFoliagePlacement>(2048);
    private GameObject nativeFoliageRoot;
    private Scene nativeFoliageSourceScene;
    private Scene nativeSandbagSourceScene;
    private bool nativeFoliageBuildInProgress;
    private bool nativeFoliageWaitingForSandbags;
    private int nativeFoliageSlotIndex;
    private int nativeFoliageColliders;
    private int nativeFoliageGroundAligned;
    private int nativeFoliageRejectedByGroundAlignment;
    private float nativeFoliageLargestGroundCorrection;
    private bool nativeFoliageUsesManualLayout;
    private int nativeFoliageMatchedManualSources;
    private int nativeFoliageMissingManualSources;
    private bool nativeForestRequestQueued;
    private int nativeForestRequestDelayFrames;
    // Direct bundle materials start as portable Standard proxies.  After the
    // map is in the PVP scene, replace each proxy with a clone of the exact
    // resident OPERATOR material instead of approximating leaf-card alpha,
    // wind and normal-map state from a name heuristic.
    private bool directNativeMaterialRebindPending;
    private bool directNativeMaterialSourceLoading;
    private int directNativeMaterialLightingSettleFrames;
    private int directNativeMaterialSourceIndex;
    private int directNativeMaterialSourceDelayFrames;
    // Private-only.  The user observed foliage which was correct for a few
    // loads and later regressed, so record the final live material contract at
    // three points after map construction.  This detects a late overwrite
    // instead of assuming the source texture or mesh is at fault.
    private int foliageContractAuditNextFrame;
    private int foliageContractAuditPass;
    // Private-only live terrain audit. It intentionally waits until terrain
    // reconstruction, material repair, and the outdoor Volume installation
    // have all completed, then records the actual InTerra/TerrainLayer state.
    private int terrainSurfaceAuditNextFrame;
    private int standaloneSceneHandle;
    private int standaloneApplyNotBeforeFrame = -1;
    private int standaloneTerrainDeadlineFrame = -1;
    private bool standaloneMaterialsApplied;
    private bool standaloneTreeGroundingApplied;
    private bool standaloneVisionBlockersApplied;
    private NavGraph standaloneNavigationGraph;
    private AstarPath standaloneNavigationOwner;
    private int standaloneNavigationOwnerInstanceId;
    private string standaloneNavigationSemanticName;
    private int standaloneNavigationGeneration;
    private int standaloneNavigationGenerationCounter;
    private int standaloneNavigationRemoveAttemptCount;
    private int standaloneNavigationReleaseAuditDeadlineFrame = -1;
    private int standaloneNavigationReleaseAuditNextFrame = -1;
    private bool standaloneNavigationReleaseAuditExpired;
    private string standaloneNavigationReleaseAuditReason;
    private int pendingStandaloneReplacementSceneHandle;
    private LoadSceneMode pendingStandaloneReplacementMode;
    private GameObject standaloneAstarHost;
    private bool standaloneAstarHostDestroyRequested;
    private RVOSimulator standaloneRvoSimulator;
    private RVOSimulator ownedStandaloneRvoSimulator;
    private bool standaloneRvoDestroyRequested;
    public override void Load()
    {
        stopping = true;
        string requiredLoader =
#if MELONLOADER
            "melonloader";
#else
            "bepinex";
#endif
        if (!string.Equals(OperatorApi.LoaderKind, requiredLoader, StringComparison.Ordinal))
        {
            Log.LogError("Ukrainian Forest refused the duplicate or missing loader host; Core owner=" +
                OperatorApi.LoaderKind + ", required=" + requiredLoader + ".");
            return;
        }

        log = Log;
        if (instance != null && !ReferenceEquals(instance, this))
        {
            log.LogError("Ukrainian Forest refused to replace a live plugin instance.");
            return;
        }
        if (ForestUpdateDriver.Tick != null)
        {
            log.LogError("Ukrainian Forest refused to replace a live update-driver callback.");
            return;
        }
        instance = this;
        try
        {
            RuntimeTypeRegistrationResult typeRegistration =
                OperatorApi.RegisterIl2CppType(typeof(ForestUpdateDriver));
            if (typeRegistration is not RuntimeTypeRegistrationResult.Registered and
                not RuntimeTypeRegistrationResult.AlreadyRegistered)
                throw new InvalidOperationException("Forest driver IL2CPP registration failed: " + typeRegistration + ".");
            ownedDriverTick = OnDriverTick;
            ForestUpdateDriver.Tick = ownedDriverTick;
            updateDriverObject = new GameObject("MOD_UkrainianForest_PackageRuntime");
            UnityEngine.Object.DontDestroyOnLoad(updateDriverObject);
            updateDriver = updateDriverObject.AddComponent<ForestUpdateDriver>();
        }
        catch (Exception ex)
        {
            log.LogError("Could not create forest update driver: " + ex);
        }
        sceneLoadedCallback = DelegateSupport.ConvertDelegate<UnityAction<Scene, LoadSceneMode>>(
            new Action<Scene, LoadSceneMode>(OnSceneLoaded));
        SceneManager.sceneLoaded += sceneLoadedCallback;
        sceneLoadedCallbackSubscribed = true;
        sceneUnloadedCallback = DelegateSupport.ConvertDelegate<UnityAction<Scene>>(
            new Action<Scene>(OnSceneUnloaded));
        SceneManager.sceneUnloaded += sceneUnloadedCallback;
        sceneUnloadedCallbackSubscribed = true;
        stopping = false;
        log.LogInfo($"{PluginName} {PluginVersion} loaded; standalone package-scene material, terrain, collision, and navigation validation registered.");
    }

    public override bool Unload()
    {
        // This is the first write by design. Every managed callback and Harmony
        // entry observes the gate before any owned Unity state is released.
        stopping = true;
        var residues = new List<string>();
        AttemptUnloadStep(residues, "callbacks", DetachLifecycleCallbacksForUnload);
        AttemptUnloadStep(residues, "markers", RetireRuntimeMarkersForUnload);
        AttemptUnloadStep(residues, "navigation", ReleaseNavigationForUnload);
        AttemptUnloadStep(residues, "materials", ReleaseMaterialsForUnload);
        AttemptUnloadStep(residues, "scene", ReleaseSceneStateForUnload);
        AttemptUnloadStep(residues, "global", ReleaseGlobalStateForUnload);

        if (residues.Count == 0)
        {
            log?.LogInfo("Ukrainian Forest unload completed with zero owned runtime residues.");
            return true;
        }

        log?.LogError("Ukrainian Forest unload incomplete; restart OPERATOR before changing mods. residues=[" +
                      string.Join(";", residues) + "].");
        return false;
    }

    private void AttemptUnloadStep(
        List<string> residues,
        string domain,
        Func<string> action)
    {
        try
        {
            string residue = action();
            if (!string.IsNullOrEmpty(residue))
                residues.Add(domain + ":" + residue);
        }
        catch (Exception ex)
        {
            residues.Add(domain + ":exception=" + ex.GetType().Name + ":" + ex.Message);
        }
    }

    private string DetachLifecycleCallbacksForUnload()
    {
        var residues = new List<string>();
        if (sceneLoadedCallbackSubscribed)
        {
            try
            {
                SceneManager.sceneLoaded -= sceneLoadedCallback;
                sceneLoadedCallbackSubscribed = false;
            }
            catch (Exception ex)
            {
                residues.Add("sceneLoaded=" + ex.GetType().Name);
            }
        }
        if (!sceneLoadedCallbackSubscribed)
            sceneLoadedCallback = null;

        if (sceneUnloadedCallbackSubscribed)
        {
            try
            {
                SceneManager.sceneUnloaded -= sceneUnloadedCallback;
                sceneUnloadedCallbackSubscribed = false;
            }
            catch (Exception ex)
            {
                residues.Add("sceneUnloaded=" + ex.GetType().Name);
            }
        }
        if (!sceneUnloadedCallbackSubscribed)
            sceneUnloadedCallback = null;
        return string.Join(",", residues);
    }

    private string RetireRuntimeMarkersForUnload()
    {
        var residues = new List<string>();
        var exactScenes = FindExactStandaloneForestScenesForUnload();
        if (exactScenes.Count > 1)
            residues.Add("exact-scene-count=" + exactScenes.Count);

        foreach (Scene scene in exactScenes)
        {
            foreach (Transform ready in FindExactSceneTransforms(scene, RuntimeReadyMarkerName))
            {
                if (ready != null && ready.gameObject != null &&
                    !lifecycleOwnedRuntimeMarkers.Any(marker =>
                        ReferenceEquals(marker, ready.gameObject)))
                {
                    // RuntimeReadyMarkerName is a reserved companion contract.
                    // Adopt every exact-scene instance for synchronous retirement,
                    // even when another producer created it.
                    lifecycleOwnedRuntimeMarkers.Add(ready.gameObject);
                }
            }
        }

        for (int index = lifecycleOwnedRuntimeMarkers.Count - 1; index >= 0; index--)
        {
            GameObject marker = lifecycleOwnedRuntimeMarkers[index];
            if ((UnityEngine.Object)marker == null)
            {
                lifecycleOwnedRuntimeMarkers.RemoveAt(index);
                continue;
            }
            try
            {
                marker.name = RetiredRuntimeMarkerPrefix + "UNLOAD_" +
                    index.ToString(CultureInfo.InvariantCulture);
                UnityEngine.Object.DestroyImmediate(marker);
                if ((UnityEngine.Object)marker == null)
                    lifecycleOwnedRuntimeMarkers.RemoveAt(index);
                else
                    residues.Add("owned-marker-still-alive=" + index);
            }
            catch (Exception ex)
            {
                residues.Add("owned-marker=" + index + ":" + ex.GetType().Name);
            }
        }

        foreach (Scene scene in exactScenes)
        {
            try
            {
                int readyCount = FindExactSceneTransforms(scene, RuntimeReadyMarkerName).Count;
                if (readyCount != 0)
                {
                    residues.Add("active-scene-ready-markers=" + readyCount);
                    continue;
                }

                List<Transform> failureMarkers = FindExactSceneTransforms(
                    scene,
                    RuntimeFailureMarkerName);
                if (failureMarkers.Count == 1)
                    continue;

                int retiredIndex = 0;
                foreach (Transform stale in failureMarkers)
                {
                    if (stale == null)
                        continue;
                    stale.name = RetiredRuntimeMarkerPrefix + "UNLOAD_FAILURE_" +
                        retiredIndex.ToString(CultureInfo.InvariantCulture);
                    retiredIndex++;
                }

                var failureMarker = new GameObject(RuntimeFailureMarkerName);
                // Record ownership before the scene move so an exception cannot
                // orphan a live object in the persistent/default scene.
                lifecycleOwnedRuntimeMarkers.Add(failureMarker);
                SceneManager.MoveGameObjectToScene(failureMarker, scene);
                int finalReadyCount = FindExactSceneTransforms(
                    scene,
                    RuntimeReadyMarkerName).Count;
                int finalFailureCount = FindExactSceneTransforms(
                    scene,
                    RuntimeFailureMarkerName).Count;
                if (finalReadyCount != 0 || finalFailureCount != 1)
                {
                    residues.Add("active-scene-terminal-ambiguous=ready" +
                        finalReadyCount + ",failure" + finalFailureCount);
                    continue;
                }

                // The verified terminal is now the scene/framework contract,
                // not an owned companion residue. Reference equality prevents
                // transferring any pre-existing or foreign marker accidentally.
                int ownedTerminalIndex = lifecycleOwnedRuntimeMarkers.FindIndex(
                    marker => ReferenceEquals(marker, failureMarker));
                if (ownedTerminalIndex >= 0)
                    lifecycleOwnedRuntimeMarkers.RemoveAt(ownedTerminalIndex);
                else
                    residues.Add("failure-terminal-transfer-lost");
            }
            catch (Exception ex)
            {
                residues.Add("active-scene-terminal=" + ex.GetType().Name);
            }
        }

        foreach (Scene scene in exactScenes)
        {
            int readyCount = FindExactSceneTransforms(scene, RuntimeReadyMarkerName).Count;
            int failureCount = FindExactSceneTransforms(scene, RuntimeFailureMarkerName).Count;
            if (readyCount != 0)
                residues.Add("active-scene-ready-markers=" + readyCount);
            if (failureCount != 1)
                residues.Add("active-scene-failure-markers=" + failureCount);
        }
        if (lifecycleOwnedRuntimeMarkers.Count != 0)
            residues.Add("owned-runtime-markers=" + lifecycleOwnedRuntimeMarkers.Count);
        return string.Join(",", residues.Distinct(StringComparer.Ordinal));
    }

    private List<Scene> FindExactStandaloneForestScenesForUnload()
    {
        var scenes = new List<Scene>();
        Scene tracked = FindLoadedSceneByHandle(standaloneSceneHandle);
        if (IsExactStandaloneForestScene(tracked))
            scenes.Add(tracked);
        if (IsExactStandaloneForestScene(mapDestinationScene) &&
            !scenes.Any(scene => scene.handle == mapDestinationScene.handle))
        {
            scenes.Add(mapDestinationScene);
        }
        if (IsExactStandaloneForestScene(queuedMapDestinationScene) &&
            !scenes.Any(scene => scene.handle == queuedMapDestinationScene.handle))
        {
            scenes.Add(queuedMapDestinationScene);
        }
        for (int index = 0; index < SceneManager.sceneCount; index++)
        {
            Scene candidate = SceneManager.GetSceneAt(index);
            if (IsExactStandaloneForestScene(candidate) &&
                !scenes.Any(scene => scene.handle == candidate.handle))
            {
                scenes.Add(candidate);
            }
        }
        return scenes.OrderBy(scene => scene.handle).ToList();
    }

    private string ReleaseMaterialsForUnload()
    {
        var residues = new List<string>();
        foreach (int instanceId in lifecycleOwnedRuntimeMaterials.Keys.ToArray())
        {
            Material material = lifecycleOwnedRuntimeMaterials[instanceId];
            if (material == null)
            {
                lifecycleOwnedRuntimeMaterials.Remove(instanceId);
                continue;
            }
            try
            {
                UnityEngine.Object.DestroyImmediate(material);
                if (material == null)
                    lifecycleOwnedRuntimeMaterials.Remove(instanceId);
                else
                    residues.Add("material-still-alive=" + instanceId);
            }
            catch (Exception ex)
            {
                residues.Add("material=" + instanceId + ":" + ex.GetType().Name);
            }
        }
        completeRawPineMaterialInstanceIds.Clear();
        rawNativeMaterialStates.Clear();
        rawNativeMaterialLoadFailures.Clear();
        if (lifecycleOwnedRuntimeMaterials.Count != 0)
            residues.Add("owned-materials=" + lifecycleOwnedRuntimeMaterials.Count);
        return string.Join(",", residues);
    }

    private string ReleaseNavigationForUnload()
    {
        var residues = new List<string>();
        TryReleaseStandaloneNavigationState(
            "plugin unload",
            synchronous: true,
            residues);
        return string.Join(",", residues.Distinct(StringComparer.Ordinal));
    }

    private void DestroyOwnedUnityObjectForUnload<T>(
        ref T ownedObject,
        string label,
        List<string> residues) where T : UnityEngine.Object
    {
        if ((UnityEngine.Object)ownedObject == null)
        {
            ownedObject = null;
            return;
        }
        try
        {
            UnityEngine.Object.DestroyImmediate(ownedObject);
            if ((UnityEngine.Object)ownedObject == null)
                ownedObject = null;
            else
                residues.Add(label + "-still-alive");
        }
        catch (Exception ex)
        {
            residues.Add(label + "=" + ex.GetType().Name);
        }
    }

    private string ReleaseSceneStateForUnload()
    {
        var residues = new List<string>();
        standaloneApplyNotBeforeFrame = -1;
        standaloneTerrainDeadlineFrame = -1;
        pendingStandaloneReplacementSceneHandle = 0;
        pendingStandaloneReplacementMode = default;
        mapApplyQueued = false;
        mapLoadInProgress = false;
        forestGameplayReady = false;
        pveSetupQueued = false;
        deferredForestPveAllPlayersLoaded = false;
        releasingForestPveAllPlayersLoaded = false;
        nativeForestRequestQueued = false;
        directNativeMaterialRebindPending = false;
        directNativeMaterialSourceLoading = false;

        DestroyOwnedUnityObjectForUnload(ref preMapSpawnSupportRoot,
            "pre-map-support", residues);
        DestroyOwnedUnityObjectForUnload(ref nativeFoliageRoot,
            "native-foliage-root", residues);
        bool mapRootWasOwned = ReferenceEquals(mapRoot, ownedLegacyMapRoot);
        DestroyOwnedUnityObjectForUnload(ref ownedLegacyMapRoot,
            "legacy-map-root", residues);
        if (mapRoot == null || mapRootWasOwned ||
            IsExactStandaloneForestScene(mapRoot.scene))
        {
            mapRoot = null;
        }

        if (privateReviewCamera != null)
        {
            GameObject reviewRoot = privateReviewCamera.gameObject;
            DestroyOwnedUnityObjectForUnload(ref reviewRoot,
                "private-review-camera", residues);
            if (reviewRoot == null)
            {
                privateReviewCamera = null;
                privateProbeCamera = null;
            }
        }
        if (privateProbeRenderTarget != null)
        {
            try
            {
                privateProbeRenderTarget.Release();
            }
            catch (Exception ex)
            {
                residues.Add("private-probe-release=" + ex.GetType().Name);
            }
            DestroyOwnedUnityObjectForUnload(ref privateProbeRenderTarget,
                "private-probe-target", residues);
        }

        foreach (int stateId in moddedUiStates.Keys.ToArray())
        {
            ModdedCerberusUiState state = moddedUiStates[stateId];
            if (state == null || state.Root == null)
            {
                moddedUiStates.Remove(stateId);
                continue;
            }
            GameObject root = state.Root;
            DestroyOwnedUnityObjectForUnload(ref root, "ui-root=" + stateId, residues);
            if (root == null)
                moddedUiStates.Remove(stateId);
        }
        DestroyOwnedUnityObjectForUnload(ref moddedUiPreviewSprite,
            "ui-preview-sprite", residues);
        DestroyOwnedUnityObjectForUnload(ref moddedUiPreviewTexture,
            "ui-preview-texture", residues);
        DestroyOwnedUnityObjectForUnload(ref runtimeForestTerrainData,
            "runtime-terrain-data", residues);

        bool mapRequestInFlight =
            (bundleLoadRequest != null && !bundleLoadRequest.isDone) ||
            (prefabLoadRequest != null && !prefabLoadRequest.isDone);
        if (mapRequestInFlight)
            residues.Add("map-bundle-request-in-flight");
        else
            ReleaseForestBundleForUnload(ref bundle, "map-bundle", residues);
        bool prefetchRequestInFlight = forestPrefabPrefetchRequest != null &&
            !forestPrefabPrefetchRequest.isDone;
        if (prefetchRequestInFlight)
            residues.Add("prefetch-request-in-flight");
        else
            ReleaseForestBundleForUnload(ref forestPrefabPrefetchBundle,
                "prefetch-bundle", residues);
        if (bundleLoadRequest != null && !bundleLoadRequest.isDone)
            residues.Add("bundle-request-in-flight");
        else
            bundleLoadRequest = null;
        if (prefabLoadRequest != null && !prefabLoadRequest.isDone)
            residues.Add("prefab-request-in-flight");
        else
            prefabLoadRequest = null;
        if (forestPrefabPrefetchRequest != null && !forestPrefabPrefetchRequest.isDone)
            residues.Add("prefetch-request-in-flight");
        else
            forestPrefabPrefetchRequest = null;
        if (forestLoadOperation != null && !forestLoadOperation.isDone)
            residues.Add("forest-scene-load-in-flight");
        else
            forestLoadOperation = null;
        if (trenchLoadOperation != null && !trenchLoadOperation.isDone)
            residues.Add("trench-scene-load-in-flight");
        else
            trenchLoadOperation = null;

        ReleaseOwnedSourceSceneForUnload(ref nativeFoliageSourceScene,
            "foliage-source-scene", residues);
        ReleaseOwnedSourceSceneForUnload(ref nativeSandbagSourceScene,
            "sandbag-source-scene", residues);
        ResetStandalonePlayerHandoffFieldsForUnload();
        if (moddedUiStates.Count != 0)
            residues.Add("ui-roots=" + moddedUiStates.Count);
        if (residues.Count == 0)
        {
            standaloneSceneHandle = 0;
            mapDestinationScene = default;
            queuedMapDestinationScene = default;
            standaloneMaterialsApplied = false;
            standaloneTreeGroundingApplied = false;
            standaloneVisionBlockersApplied = false;
        }
        return string.Join(",", residues.Distinct(StringComparer.Ordinal));
    }

    private void ReleaseForestBundleForUnload(
        ref AssetBundle ownedBundle,
        string label,
        List<string> residues)
    {
        if (ownedBundle == null)
        {
            ownedBundle = null;
            return;
        }
        try
        {
            ownedBundle.Unload(false);
            ownedBundle = null;
        }
        catch (Exception ex)
        {
            residues.Add(label + "=" + ex.GetType().Name);
        }
    }

    private void ReleaseOwnedSourceSceneForUnload(
        ref Scene ownedScene,
        string label,
        List<string> residues)
    {
        if (!ownedScene.IsValid() || !ownedScene.isLoaded)
        {
            ownedScene = default;
            return;
        }
        try
        {
            AsyncOperation operation = SceneManager.UnloadSceneAsync(ownedScene);
            if (operation == null)
                residues.Add(label + "-unload-refused");
            else if (!operation.isDone)
                residues.Add(label + "-unload-pending");
            else
                ownedScene = default;
        }
        catch (Exception ex)
        {
            residues.Add(label + "=" + ex.GetType().Name);
        }
    }

    private void ResetStandalonePlayerHandoffFieldsForUnload()
    {
        spawnGroundHoldController = null;
        spawnGroundHoldTransform = null;
        spawnGroundHoldFrames = 0;
        spawnSafetyFramesRemaining = 0;
        spawnSafetyLocalRootDiagnostics = 0;
        lastSpawnSafetyGlobalControllerScanFrame = -1;
        nativeLocalSpawnMoveRequested = false;
        redirectedSpawnCount = 0;
        preMapSkyRootRedirectCount = 0;
        preMapSpawnSafetyNextFrame = 0;
        pveEnemySpawnMarkers.Clear();
        pendingAstarMap = null;
        astarRetryFrames = 0;
        astarInitialDelayFrames = 0;
    }

    private string ReleaseGlobalStateForUnload()
    {
        var residues = new List<string>();
        if (harmony != null)
        {
            try
            {
                harmony.UnpatchSelf();
                harmony = null;
            }
            catch (Exception ex)
            {
                residues.Add("harmony=" + ex.GetType().Name);
            }
        }

        if (ownedDriverTick != null)
        {
            if (ReferenceEquals(ForestUpdateDriver.Tick, ownedDriverTick))
            {
                ForestUpdateDriver.Tick = null;
                ownedDriverTick = null;
            }
            else if (ForestUpdateDriver.Tick == null)
            {
                ownedDriverTick = null;
            }
            else
            {
                residues.Add("driver-tick-foreign-owner");
            }
        }

        if (updateDriverObject != null)
        {
            if (updateDriver != null && updateDriver.gameObject != updateDriverObject)
            {
                residues.Add("driver-component-ownership-mismatch");
            }
            else
            {
                DestroyOwnedUnityObjectForUnload(ref updateDriverObject,
                    "update-driver", residues);
                if (updateDriverObject == null)
                    updateDriver = null;
            }
        }
        else
        {
            updateDriverObject = null;
            updateDriver = null;
        }

        if (ReferenceEquals(instance, this))
            instance = null;
        else if (instance != null)
            residues.Add("plugin-instance-foreign-owner");

        ResetManagedLifecycleFlagsForUnload();
        if (sceneLoadedCallbackSubscribed || sceneUnloadedCallbackSubscribed)
            residues.Add("scene-callback-remains");
        if (ownedDriverTick != null)
            residues.Add("owned-driver-tick-remains");
        if (updateDriverObject != null || updateDriver != null)
            residues.Add("owned-update-driver-remains");
        if (ReferenceEquals(instance, this))
            residues.Add("owned-plugin-instance-remains");
        return string.Join(",", residues.Distinct(StringComparer.Ordinal));
    }

    private void ResetManagedLifecycleFlagsForUnload()
    {
        driverTickObserved = false;
        lastDriverTickFrame = -1;
        lastFrameRenderingFrame = -1;
        applied = false;
        forestRequested = false;
        forestDressed = false;
        trenchRequested = false;
    }

    private void InstallGameManagerTickPatch()
    {
        try
        {
            harmony = new HarmonyLib.Harmony(PluginGuid);
            var postfix = typeof(ForestHarmonyHooks).GetMethod(nameof(ForestHarmonyHooks.GameManagerTick));
            var patched = new HashSet<MethodBase>();
            // A normal OPERATOR launch has no GameManager/player owner until
            // an operation begins. The prior scheduler therefore did not run
            // at the menu and the private full-operation test could never
            // reach OperationsManager. Patch stable game-owned operation and
            // network update owners as well as gameplay/player owners. Do
            // not patch ApplicationSplashScreen.Update: on the current
            // IL2CPP build its earliest splash invocation exits before a
            // managed postfix can log, so it is not a safe scheduler source.
            // All names are resolved dynamically so a game update that
            // removes one simply leaves it unpatched.
            var typeNames = new[]
            {
                "OperationsManager", "NetworkManagerVectorGames",
                "GameManager", "GameManagerNetwork", "PvpGameode", "MasterController", "PlayerMaster"
            };
            // A single concrete Update is enough for the per-frame scheduler.
            // Avoid inherited Mirror LateUpdate wrappers: Harmony correctly
            // reports those as non-declared methods and they add no reliable
            // clock for this task.
            var methodNames = new[] { "Update", "CallUpdate" };
            var tickPatches = 0;
            foreach (var typeName in typeNames)
            {
                var type = string.Equals(typeName, "GameManager", StringComparison.Ordinal)
                    ? ResolveGameManagerInteropType()
                    : ResolveLoadedTypeByExactName(typeName);
                if (type == null)
                    continue;
                foreach (var methodName in methodNames)
                {
                    var method = AccessTools.Method(type, methodName);
                    if (method == null || !patched.Add(method))
                        continue;
                    harmony.Patch(method, postfix: new HarmonyMethod(postfix));
                    tickPatches++;
                    log.LogInfo($"Forest tick patch installed: {typeName}.{methodName}.");
                }
            }
            // PVP's team/FFA lists are only an input to the real avatar move.
            // Rewrite that final move as well, otherwise a late list refresh
            // can put a player back on PVP Office's authored Y=100 markers
            // after those marker transforms were grounded.
            var gameManagerType = ResolveGameManagerInteropType();
            var movePlayerToSpawn = gameManagerType == null
                ? null
                : AccessTools.Method(gameManagerType, "MovePlayerToSpawn", new[] { typeof(Vector3), typeof(Quaternion) });
            var movePrefix = typeof(ForestHarmonyHooks).GetMethod(nameof(ForestHarmonyHooks.MovePlayerToSpawnPrefix));
            if (movePlayerToSpawn != null && movePrefix != null && patched.Add(movePlayerToSpawn))
            {
                harmony.Patch(movePlayerToSpawn, prefix: new HarmonyMethod(movePrefix));
                log.LogInfo("Forest spawn hook installed: GameManager.MovePlayerToSpawn(Vector3, Quaternion).");
            }
            else
            {
                log.LogWarning("Forest spawn hook unavailable: GameManager.MovePlayerToSpawn(Vector3, Quaternion) was not found; using the long-lived CharacterController fallback.");
            }

            // Some solo-host flows choose a Transform and apply it directly
            // without reliably reaching MovePlayerToSpawn.  Return one of our
            // grounded map markers from the selection methods themselves, so
            // the Office Y=100 transforms cannot enter that path at all.
            var selectorPostfix = typeof(ForestHarmonyHooks).GetMethod(nameof(ForestHarmonyHooks.SpawnSelectorPostfix));
            if (gameManagerType != null && selectorPostfix != null)
            {
                var selectorPatches = 0;
                foreach (var selectorName in new[] { "nextSpawnPosition", "BestFFASpawn", "nextSpawnPositionRandom" })
                {
                    var selector = AccessTools.Method(gameManagerType, selectorName);
                    if (selector == null || !patched.Add(selector))
                        continue;
                    harmony.Patch(selector, postfix: new HarmonyMethod(selectorPostfix));
                    selectorPatches++;
                }
                if (selectorPatches > 0)
                    log.LogInfo("Forest spawn-selector hooks installed: " + selectorPatches + ".");
            }

            // SceneManager.sceneLoaded subscribers run in registration order.
            // On a host, GameManager can have registered its own callback
            // before this plugin, so our ordinary scene callback alone could
            // arrive after the game has cached the Office Y=100 markers. Run
            // the exact same idempotent handoff as a prefix to the game's own
            // callback. This is deliberately a marker/pad transfer only; it
            // never force-loads a scene or bypasses OPERATOR's operation flow.
            var gameManagerScenePrefix = typeof(ForestHarmonyHooks).GetMethod(nameof(ForestHarmonyHooks.GameManagerSceneLoadedPrefix));
            var gameManagerSceneLoaded = gameManagerType == null
                ? null
                : AccessTools.Method(gameManagerType, "OnSceneLoaded", new[] { typeof(Scene), typeof(LoadSceneMode) });
            if (gameManagerSceneLoaded != null && gameManagerScenePrefix != null && patched.Add(gameManagerSceneLoaded))
            {
                harmony.Patch(gameManagerSceneLoaded, prefix: new HarmonyMethod(gameManagerScenePrefix));
                log.LogInfo("Forest spawn handoff hook installed: GameManager.OnSceneLoaded(Scene, LoadSceneMode).");
            }

            // GameManager.MovePlayerToSpawn is the clean final move seam, but
            // the installed StandardPVP and FFA controllers also own their
            // first-round and respawn paths. Re-prime/retransfer the same
            // grounded marker contract immediately before those game-owned
            // spawn phases. Every hook is guarded to PVP Office and is
            // idempotent, so normal maps are untouched and later respawns
            // cannot reintroduce Office's cached Y=100 inputs.
            var gameModeSpawnPrefix = typeof(ForestHarmonyHooks).GetMethod(nameof(ForestHarmonyHooks.GameModeSpawnPrefix));
            var gameModeSpawnMethods = new Dictionary<string, string[]>
            {
                ["PvpGameode"] = new[]
                {
                    "Server_AllPlayersLoaded", "StartNewRound", "WaitForStartRound",
                    "RespawnPlayers", "WaitForRespawnPlayers"
                },
                ["FFA"] = new[]
                {
                    "Server_AllPlayersLoaded", "StartGame", "RespawnPlayers",
                    "SpawnSinglePlayer", "RespawnTimer"
                },
                ["InfiltrationManager"] = new[]
                {
                    "Server_StartInfil", "MovePlayersToSpawn",
                    "SpawnHelicopter", "SpawnVehicleV2", "StartInfil"
                }
            };
            var gameModeSpawnPatches = 0;
            if (gameModeSpawnPrefix != null)
            {
                foreach (var gameModeEntry in gameModeSpawnMethods)
                {
                    var gameModeType = ResolveLoadedTypeByExactName(gameModeEntry.Key);
                    if (gameModeType == null)
                        continue;
                    foreach (var spawnMethodName in gameModeEntry.Value)
                    {
                        var spawnMethod = AccessTools.Method(gameModeType, spawnMethodName);
                        if (spawnMethod == null || !patched.Add(spawnMethod))
                            continue;
                        harmony.Patch(spawnMethod, prefix: new HarmonyMethod(gameModeSpawnPrefix));
                        gameModeSpawnPatches++;
                    }
                }
            }
            if (gameModeSpawnPatches > 0)
                log.LogInfo("Forest game-mode spawn-handoff hooks installed: " + gameModeSpawnPatches + ".");

            // Georgia's PvE controller can receive the native all-loaded
            // signal while the Forest bundle is still deserializing.  If its
            // original method runs at that point, RaidManager consumes the
            // donor scene's spawn points and the operation later contains no
            // enemies in the replacement world.  Defer this one server-owned
            // transition only for the modded Forest PvE operation, then
            // release the same native method after the terrain and authored
            // RaidManager spawn objects have been transferred.
            var infiltrationType = ResolveLoadedTypeByExactName("InfiltrationManager");
            var infiltrationAllLoaded = infiltrationType == null
                ? null
                : AccessTools.Method(infiltrationType, "Server_AllPlayersLoaded", Type.EmptyTypes);
            var infiltrationAllLoadedPrefix = typeof(ForestHarmonyHooks).GetMethod(
                nameof(ForestHarmonyHooks.InfiltrationServerAllPlayersLoadedPrefix));
            if (infiltrationAllLoaded != null && infiltrationAllLoadedPrefix != null &&
                patched.Add(infiltrationAllLoaded))
            {
                harmony.Patch(infiltrationAllLoaded, prefix: new HarmonyMethod(infiltrationAllLoadedPrefix));
                log.LogInfo("Forest PvE readiness hook installed: InfiltrationManager.Server_AllPlayersLoaded().");
            }

            // RaidManager.OnStartServer schedules its own delayed population
            // closures. Those can run before the replacement bundle is ready,
            // creating invisible Georgia-space bots. Gate only the two final
            // server spawn methods and only while this modded PvE operation is
            // active. The Forest calls them once itself after its grounded
            // authored points have been transferred.
            var raidType = ResolveLoadedTypeByExactName("RaidManager");
            var raidSpawnPrefix = typeof(ForestHarmonyHooks).GetMethod(
                nameof(ForestHarmonyHooks.NativeRaidSpawnPrefix));
            var raidSpawnPatches = 0;
            if (raidType != null && raidSpawnPrefix != null)
            {
                foreach (var raidSpawnMethod in new[]
                         {
                             AccessTools.Method(raidType, "ServerSpawnAI", new[] { typeof(bool) }),
                             AccessTools.Method(raidType, "ServerSpawnHVTs", Type.EmptyTypes)
                         })
                {
                    if (raidSpawnMethod == null || !patched.Add(raidSpawnMethod))
                        continue;
                    harmony.Patch(raidSpawnMethod, prefix: new HarmonyMethod(raidSpawnPrefix));
                    raidSpawnPatches++;
                }
            }
            if (raidSpawnPatches > 0)
                log.LogInfo("Forest PvE RaidManager donor-spawn gates installed: " + raidSpawnPatches + ".");

            // The first network player object can appear after GameManager's
            // cached spawn-list pass and can briefly have no
            // CharacterController.  The installed PlayerMaster and
            // PlayerNetworking APIs expose four exact late handoff seams:
            // server-side object assignment, the client spawn RPC that can
            // apply LastSpawnPoint after that assignment, the target RPC that
            // finalizes local ownership, and PlayerNetworking.OnStartClient.
            // Observe all four as postfixes, check Mirror ownership, and
            // ground only the local network root. This closes the ordering
            // where an earlier correction is overwritten by RPCSpawnPlayer's
            // Office Y=100 transform before the generic safety scan sees a
            // controller beneath it.
            var networkPlayerReadyPostfix = typeof(ForestHarmonyHooks).GetMethod(nameof(ForestHarmonyHooks.NetworkPlayerObjectReadyPostfix));
            var networkPlayerReadyPatches = 0;
            if (networkPlayerReadyPostfix != null)
            {
                var playerMasterType = ResolveLoadedTypeByExactName("PlayerMaster");
                foreach (var playerMasterMethodName in new[]
                         {
                             "SetPlayerSpawnedObject", "RPCSpawnPlayer", "OnPlayerObjectSet"
                         })
                {
                    var playerMasterMethod = playerMasterType == null
                        ? null
                        : AccessTools.Method(playerMasterType, playerMasterMethodName);
                    if (playerMasterMethod == null || !patched.Add(playerMasterMethod))
                        continue;
                    harmony.Patch(playerMasterMethod, postfix: new HarmonyMethod(networkPlayerReadyPostfix));
                    networkPlayerReadyPatches++;
                }

                var playerNetworkingType = ResolveLoadedTypeByExactName("PlayerNetworking");
                var playerNetworkingStart = playerNetworkingType == null
                    ? null
                    : AccessTools.Method(playerNetworkingType, "OnStartClient", Type.EmptyTypes);
                if (playerNetworkingStart != null && patched.Add(playerNetworkingStart))
                {
                    harmony.Patch(playerNetworkingStart, postfix: new HarmonyMethod(networkPlayerReadyPostfix));
                    networkPlayerReadyPatches++;
                }
            }
            if (networkPlayerReadyPatches > 0)
                log.LogInfo("Forest late-network-player grounding hooks installed: " + networkPlayerReadyPatches + ".");
            if (tickPatches == 0)
                log.LogWarning("No game-owned scheduler methods were found; using the injected update driver and render hooks only.");
            else
                log.LogInfo("Forest scheduler sources installed: " + tickPatches + ".");
        }
        catch (Exception ex)
        {
            log.LogError("Could not install GameManager tick patch: " + ex);
        }
    }

    private void OnDriverTick()
    {
        if (stopping)
            return;
        if (HasAlreadyProcessedUnityFrame(ref lastDriverTickFrame))
            return;
        if (!driverTickObserved)
        {
            driverTickObserved = true;
            log?.LogInfo("Forest package runtime driver is ticking.");
        }
        if (!ProcessStandaloneNavigationReleaseAudit())
            return;
        ProcessStandalonePackageScene();
    }

    private static bool HasAlreadyProcessedUnityFrame(ref int lastProcessedFrame)
    {
        var frame = Time.frameCount;
        if (frame == lastProcessedFrame)
            return true;
        lastProcessedFrame = frame;
        return false;
    }

    private void TryLoadPrivateForceScene()
    {
        if (!forceSceneRequested || forcedSceneLoadAttempted || forcedSceneIndex < 0 || forcedSceneDelayFrames < 0)
            return;
        if (forcedSceneDelayFrames-- > 0)
            return;

        forcedSceneLoadAttempted = true;
        try
        {
            // SceneManager.LoadScene during ApplicationSplashScreen can fault
            // inside UnityPlayer before the game has initialized its scene
            // services. The private visual harness is diagnostic only, so
            // wait for a real render/update window then use Unity's async
            // path. This must never run in a normal player session.
            var operation = SceneManager.LoadSceneAsync(forcedSceneIndex, LoadSceneMode.Single);
            if (operation == null)
                log?.LogError("Private force-scene async request returned null for index " + forcedSceneIndex + ".");
            else
                log?.LogInfo("Private force-scene async request started for scene index " + forcedSceneIndex + ".");
        }
        catch (Exception ex)
        {
            log?.LogError("Private force-scene async request failed: " + ex.Message);
        }
    }

    internal static void GameManagerTick()
    {
        var owner = instance;
        if (owner != null && !owner.stopping)
            owner.OnDriverTick();
    }

    internal static void RewritePlayerSpawn(ref Vector3 position, ref Quaternion rotation)
    {
        var owner = instance;
        if (owner != null && !owner.stopping)
            owner.RewritePlayerSpawnPosition(ref position, ref rotation);
    }

    internal static void RewriteSelectedSpawn(ref Transform selectedSpawn)
    {
        var owner = instance;
        if (owner != null && !owner.stopping)
            owner.RewriteSelectedSpawnTransform(ref selectedSpawn);
    }

    internal static void PrepareGameManagerSceneSpawn(Scene scene)
    {
        var owner = instance;
        if (owner != null && !owner.stopping)
            owner.PrepareGameModeSpawnPath("GameManager.OnSceneLoaded", scene);
    }

    internal static void PrepareGameModeSpawnPath()
    {
        var owner = instance;
        if (owner != null && !owner.stopping)
            owner.PrepareGameModeSpawnPath("PvpGameode/FFA spawn phase", default);
    }

    internal static bool AllowInfiltrationServerAllPlayersLoaded()
    {
        var owner = instance;
        return owner == null || owner.stopping ||
            owner.AllowInfiltrationServerAllPlayersLoadedInstance();
    }

    internal static bool AllowNativeRaidSpawn()
    {
        var owner = instance;
        return owner == null || owner.stopping || owner.AllowNativeRaidSpawnInstance();
    }

    internal static void GroundLateNetworkPlayerObject(object networkOwner)
    {
        var owner = instance;
        if (owner != null && !owner.stopping)
            owner.GroundLateNetworkPlayerObjectInstance(networkOwner);
    }

    private string ModDirectory => Path.Combine(Paths.PluginPath, "OperatorUkrainianForest");
    private string BundlePath => Path.Combine(ModDirectory, "operator_ukrainian_forest");

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (stopping)
            return;
        if (!IsExactStandaloneForestScene(scene))
            return;
        if (pendingStandaloneReplacementSceneHandle != 0)
        {
            QueueStandaloneReplacementScene(scene, mode);
            return;
        }

        if (!ReleaseStandaloneNavigation("replacement Forest scene load"))
        {
            QueueStandaloneReplacementScene(scene, mode);
            return;
        }
        BeginStandaloneSceneGeneration(scene, mode);
    }

    private void BeginStandaloneSceneGeneration(Scene scene, LoadSceneMode mode)
    {
        ResetStandalonePlayerHandoffState(clearDestinationScene: false);
        standaloneSceneHandle = scene.handle;
        mapDestinationScene = scene;
        applied = false;
        forestGameplayReady = false;
        standaloneApplyNotBeforeFrame = Time.frameCount + 1;
        standaloneTerrainDeadlineFrame = Time.frameCount + 600;
        standaloneMaterialsApplied = false;
        standaloneTreeGroundingApplied = false;
        standaloneVisionBlockersApplied = false;
        completeRawPineMaterialInstanceIds.Clear();
        rawNativeMaterialLoadFailures.Clear();
        mapRoot = null;
        var inheritedFailures = FindExactSceneTransforms(
            scene,
            RuntimeFailureMarkerName);
        if (inheritedFailures.Count != 0)
        {
            RejectStandalonePackageScene(
                scene,
                "scene arrived with pre-existing companion failure marker count=" +
                inheritedFailures.Count);
            return;
        }
        var unvalidatedReadyMarkers = FindExactSceneTransforms(
            scene,
            RuntimeReadyMarkerName);
        for (var markerIndex = 0; markerIndex < unvalidatedReadyMarkers.Count; markerIndex++)
        {
            var marker = unvalidatedReadyMarkers[markerIndex];
            if (marker != null)
            {
                marker.name = RetiredRuntimeMarkerPrefix + "UNVALIDATED_" +
                    markerIndex.ToString(CultureInfo.InvariantCulture);
            }
        }
        log?.LogInfo("Forest package scene observed through the native operation load: path=" +
                     scene.path + ", mode=" + mode + ", applyFrame=" +
                     standaloneApplyNotBeforeFrame +
                     ", retiredUnvalidatedReadyMarkers=" +
                     unvalidatedReadyMarkers.Count + ".");
    }

    private void QueueStandaloneReplacementScene(Scene scene, LoadSceneMode mode)
    {
        if (pendingStandaloneReplacementSceneHandle == 0)
        {
            pendingStandaloneReplacementSceneHandle = scene.handle;
            pendingStandaloneReplacementMode = mode;
            log?.LogWarning("Forest replacement scene queued until the prior navigation generation has an exact disposition: handle=" +
                            scene.handle + ".");
            return;
        }
        if (pendingStandaloneReplacementSceneHandle == scene.handle)
            return;

        TryPublishStandaloneRuntimeContractMarker(scene, ready: false, out _);
        log?.LogError("Forest refused an additional replacement scene while navigation cleanup is pending: queuedHandle=" +
                      pendingStandaloneReplacementSceneHandle + ", refusedHandle=" + scene.handle + ".");
    }

    private bool TryActivatePendingStandaloneReplacement()
    {
        if (pendingStandaloneReplacementSceneHandle == 0)
            return true;
        var scene = FindLoadedSceneByHandle(pendingStandaloneReplacementSceneHandle);
        if (!IsExactStandaloneForestScene(scene))
        {
            log?.LogWarning("Forest discarded a queued replacement scene which unloaded before navigation cleanup completed: handle=" +
                            pendingStandaloneReplacementSceneHandle + ".");
            pendingStandaloneReplacementSceneHandle = 0;
            pendingStandaloneReplacementMode = default;
            return true;
        }

        LoadSceneMode mode = pendingStandaloneReplacementMode;
        pendingStandaloneReplacementSceneHandle = 0;
        pendingStandaloneReplacementMode = default;
        BeginStandaloneSceneGeneration(scene, mode);
        return true;
    }

    private void OnSceneUnloaded(Scene scene)
    {
        if (stopping)
            return;
        if (scene.handle == pendingStandaloneReplacementSceneHandle)
        {
            pendingStandaloneReplacementSceneHandle = 0;
            pendingStandaloneReplacementMode = default;
            log?.LogInfo("Forest queued replacement scene unloaded before activation; pending generation cleared.");
            return;
        }
        if (scene.handle != standaloneSceneHandle)
            return;
        bool navigationReleased = ReleaseStandaloneNavigation("Forest scene unload");
        ResetStandalonePlayerHandoffState(clearDestinationScene: true);
        standaloneSceneHandle = 0;
        standaloneApplyNotBeforeFrame = -1;
        standaloneTerrainDeadlineFrame = -1;
        standaloneMaterialsApplied = false;
        standaloneTreeGroundingApplied = false;
        standaloneVisionBlockersApplied = false;
        forestGameplayReady = false;
        completeRawPineMaterialInstanceIds.Clear();
        rawNativeMaterialLoadFailures.Clear();
        mapRoot = null;
        log?.LogInfo("Forest package scene unloaded; package runtime state released, navigationReleased=" +
                     navigationReleased + ".");
    }

    private void ResetStandalonePlayerHandoffState(bool clearDestinationScene)
    {
        // The local network player survives an additive operation scene. A
        // ground hold which retains the old Forest transform after that scene
        // unloads pins the armory player in mid-air. Every scene generation
        // therefore owns a fresh, bounded handoff state.
        spawnGroundHoldController = null;
        spawnGroundHoldTransform = null;
        spawnGroundHoldFrames = 0;
        spawnSafetyFramesRemaining = 0;
        spawnSafetyLocalRootDiagnostics = 0;
        lastSpawnSafetyGlobalControllerScanFrame = -1;
        nativeLocalSpawnMoveRequested = false;
        redirectedSpawnCount = 0;
        preMapSkyRootRedirectCount = 0;
        preMapSpawnSafetyNextFrame = 0;
        ReleasePreMapSpawnSupport();
        if (clearDestinationScene)
        {
            applied = false;
            mapDestinationScene = default;
        }
    }

    private static bool IsStandaloneForestScene(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded)
            return false;
        if (!string.IsNullOrEmpty(scene.path) &&
            string.Equals(scene.path, StandaloneScenePath, StringComparison.OrdinalIgnoreCase))
            return true;
        return string.Equals(
            scene.name,
            Path.GetFileNameWithoutExtension(StandaloneScenePath),
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsExactStandaloneForestScene(Scene scene)
    {
        return scene.IsValid() && scene.isLoaded &&
            !string.IsNullOrWhiteSpace(scene.path) &&
            string.Equals(
                scene.path,
                StandaloneScenePath,
                StringComparison.Ordinal);
    }

    private bool IsFrameworkOwnedStandaloneGeneration()
    {
        if (standaloneSceneHandle == 0)
            return false;
        return IsExactStandaloneForestScene(FindLoadedSceneByHandle(standaloneSceneHandle));
    }

    private void ProcessStandalonePackageScene()
    {
        if (standaloneSceneHandle == 0 || standaloneApplyNotBeforeFrame < 0 ||
            Time.frameCount < standaloneApplyNotBeforeFrame)
            return;

        var scene = FindLoadedSceneByHandle(standaloneSceneHandle);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            standaloneApplyNotBeforeFrame = -1;
            log?.LogError("Forest package runtime lost its exact scene generation before readiness could be decided.");
            return;
        }
        if (!IsExactStandaloneForestScene(scene))
        {
            standaloneApplyNotBeforeFrame = -1;
            log?.LogError("Forest package runtime refused to publish a companion marker for non-exact scene path '" +
                          scene.path + "'; expected '" + StandaloneScenePath + "'.");
            return;
        }

        try
        {
            PrepareStandalonePackageScene(scene);
        }
        catch (Exception ex)
        {
            RejectStandalonePackageScene(
                scene,
                "unhandled readiness exception " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private void PrepareStandalonePackageScene(Scene scene)
    {
        if (!HasExactSceneTransform(scene, StandaloneMapMarker))
        {
            RejectStandalonePackageScene(
                scene,
                "missing exact map ownership marker '" + StandaloneMapMarker + "'");
            return;
        }

        if (mapRoot == null)
        {
            mapRoot = scene.GetRootGameObjects().FirstOrDefault(root =>
                root != null && string.Equals(root.name, MapRootName, StringComparison.Ordinal));
            if (mapRoot == null)
            {
                RejectStandalonePackageScene(
                    scene,
                    "missing authored world root '" + MapRootName + "'");
                return;
            }
        }
        if (mapRoot.scene.handle != scene.handle)
        {
            RejectStandalonePackageScene(
                scene,
                "authored world root belongs to scene handle=" + mapRoot.scene.handle +
                " instead of exact handle=" + scene.handle);
            return;
        }

        if (!standaloneVisionBlockersApplied)
        {
            if (!ConfigureForestVegetationVisionBlockers(mapRoot.transform))
            {
                RejectStandalonePackageScene(
                    scene,
                    "authored AI vegetation sight blockers are incomplete");
                return;
            }
            standaloneVisionBlockersApplied = true;
        }

        if (!standaloneMaterialsApplied)
        {
            RepairBundleMaterials(mapRoot);
            ForcePlayableFoliageHighestDetail(mapRoot.transform);
            standaloneMaterialsApplied = true;
        }

        var terrain = mapRoot.transform.Find("NATIVE_Ground_HillyTerrain")?.GetComponent<Terrain>();
        var terrainCollider = mapRoot.transform.Find("NATIVE_Ground_HillyTerrain")?.GetComponent<TerrainCollider>();
        if (terrain == null || terrainCollider == null || terrain.terrainData == null ||
            terrainCollider.terrainData != terrain.terrainData)
        {
            if (Time.frameCount <= standaloneTerrainDeadlineFrame)
                return;
            RejectStandalonePackageScene(
                scene,
                "timed out waiting for one shared TerrainData on Terrain and TerrainCollider");
            return;
        }

        if (!standaloneTreeGroundingApplied)
        {
            AlignStandaloneAuthoredTreesToTerrain(terrain);
            standaloneTreeGroundingApplied = true;
        }
        RepairNativeTerrainMaterials(mapRoot);
        Physics.SyncTransforms();
        var navigationResult = EnsureStandaloneNavigationGraph(terrain);
        if (!navigationResult.Succeeded)
        {
            RejectStandalonePackageScene(scene, navigationResult.Reason);
            return;
        }
        var worldResult = ValidateStandaloneWorldContract(scene, mapRoot);
        if (!worldResult.Succeeded)
        {
            RejectStandalonePackageScene(scene, worldResult.Reason);
            return;
        }

        // Publish this exact standalone scene generation to the shared spawn
        // hooks only after TerrainData, collision, map-owned navigation, RVO,
        // materials, and every authored active or inactive PVE marker pass.
        mapDestinationScene = scene;
        applied = true;
        forestGameplayReady = true;
        spawnSafetyFramesRemaining = Math.Max(
            spawnSafetyFramesRemaining,
            SpawnSafetyFrameWindow);
        spawnSafetyLocalRootDiagnostics = 0;
        nativeLocalSpawnMoveRequested = false;
        // Modded Operations owns player placement and every PVE population for
        // exact package scenes. The companion publishes only world readiness;
        // it must never move a network player or configure/spawn RaidManager AI.
        if (!TryPublishStandaloneRuntimeContractMarker(
                scene,
                ready: true,
                out string markerError))
        {
            RejectStandalonePackageScene(
                scene,
                "ready marker publication failed: " + markerError);
            return;
        }
        standaloneApplyNotBeforeFrame = -1;
        log?.LogInfo(
            "Forest exact package-scene runtime contract READY: scene=" + scene.path +
            ", marker=" + RuntimeReadyMarkerName +
            ", navigation=" + navigationResult.Reason +
            ", world=" + worldResult.Reason + ".");
    }

    private void RejectStandalonePackageScene(Scene scene, string reason)
    {
        applied = false;
        forestGameplayReady = false;
        standaloneApplyNotBeforeFrame = -1;
        standaloneTerrainDeadlineFrame = -1;
        ReleaseStandaloneNavigation("exact package-scene readiness failure");
        var published = TryPublishStandaloneRuntimeContractMarker(
            scene,
            ready: false,
            out string markerError);
        log?.LogError(
            "Forest exact package-scene runtime contract FAILED: scene=" + scene.path +
            ", reason=" + reason +
            ", marker=" + RuntimeFailureMarkerName +
            ", markerPublished=" + published +
            (string.IsNullOrEmpty(markerError) ? "." : ", markerError=" + markerError + "."));
    }

    private void AlignStandaloneAuthoredTreesToTerrain(Terrain terrain)
    {
        if (terrain == null || terrain.terrainData == null || mapRoot == null)
            return;

        // Refresh final world bounds after the additive scene and the
        // reconstructed TerrainData finish their transform changes. A stale
        // bound can otherwise retain the prefab's earlier world position.
        Physics.SyncTransforms();

        var aligned = 0;
        var outsideTerrain = 0;
        var rejected = 0;
        var missingTrunkDatums = 0;
        var largestCorrection = 0f;
        // Runtime re-grounding owns the 96 collision-enabled playable trees.
        // The 180 render-only perimeter trees have disabled colliders and are
        // grounded once by the deterministic Unity builder against
        // HeightAtExterior. Do not replace their exterior-height contract with
        // the playable Terrain.
        var foliageRoots = new[]
        {
            mapRoot.transform.Find("NATIVE_DIRECT_FOLIAGE")
        };
        var minimumAboveGroundFraction = 1f;
        foreach (var foliageRoot in foliageRoots)
        {
            if (foliageRoot == null)
                continue;
            // IL2CPP's Transform enumerator can yield Il2CppSystem.Object on a
            // later additive-scene generation. Index-based traversal returns
            // the typed Transform and is repeat-launch safe.
            for (var childIndex = 0; childIndex < foliageRoot.childCount; childIndex++)
            {
                var treeRoot = foliageRoot.GetChild(childIndex);
                if (treeRoot == null ||
                    !treeRoot.name.StartsWith("NATIVE_TREE_", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var local = treeRoot.position - terrain.transform.position;
                var size = terrain.terrainData.size;
                if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z)
                {
                    outsideTerrain++;
                    continue;
                }

                var renderers = treeRoot.GetComponentsInChildren<Renderer>(true);
                var hasRenderedHeight = false;
                var renderedMinimumY = float.MaxValue;
                var renderedMaximumY = float.MinValue;
                foreach (var renderer in renderers)
                {
                    if (renderer == null || renderer.sharedMaterial == null)
                        continue;
                    var bounds = renderer.bounds;
                    if (float.IsNaN(bounds.min.y) || float.IsInfinity(bounds.min.y) ||
                        float.IsNaN(bounds.max.y) || float.IsInfinity(bounds.max.y))
                        continue;
                    hasRenderedHeight = true;
                    renderedMinimumY = Math.Min(renderedMinimumY, bounds.min.y);
                    renderedMaximumY = Math.Max(renderedMaximumY, bounds.max.y);
                }
                var renderedHeight = renderedMaximumY - renderedMinimumY;
                if (!hasRenderedHeight || renderedHeight <= 0.25f)
                {
                    rejected++;
                    log?.LogError("Forest rejected tree grounding because its renderer height is invalid: " + treeRoot.name + ".");
                    continue;
                }

                // The Unity builder derives this renderer-free child from the
                // LOD0 bark/trunk submesh vertices, after final yaw and scale.
                // Its Y coordinate is exactly one sixth from the rendered trunk
                // minimum to its maximum. Collider bottoms and whole-tree
                // renderer minima are deliberately not part of this contract.
                var trunkGroundDatum = treeRoot.Find(AuthoredTreeTrunkGroundDatumName);
                if (trunkGroundDatum == null)
                {
                    missingTrunkDatums++;
                    rejected++;
                    log?.LogError("Forest rejected tree grounding because its authored one-sixth trunk datum is missing: " +
                        treeRoot.name + ".");
                    continue;
                }
                // The datum X/Z stores the authored root-footprint contact.
                // For wide oaks on a cross-slope this is the lowest bounded
                // terrain sample beneath the lower LOD0 roots, not the trunk
                // centre. Sampling the centre here would lift those oaks back
                // into the exact player-camera defect the builder corrected.
                var groundY = terrain.SampleHeight(trunkGroundDatum.position) +
                    terrain.transform.position.y;
                var correction = groundY - trunkGroundDatum.position.y;
                if (float.IsNaN(correction) || float.IsInfinity(correction) ||
                    Math.Abs(correction) > AuthoredTreeMaximumGroundCorrection)
                {
                    rejected++;
                    log?.LogError("Forest rejected tree grounding because its one-sixth trunk correction is invalid: " +
                        treeRoot.name + ", correction=" + correction.ToString("F3") + "m.");
                    continue;
                }
                var renderedAboveGround = renderedMaximumY + correction - groundY;
                var aboveGroundFraction = renderedAboveGround / renderedHeight;
                if (float.IsNaN(aboveGroundFraction) || float.IsInfinity(aboveGroundFraction) ||
                    aboveGroundFraction < AuthoredTreeMinimumAboveGroundFraction)
                {
                    rejected++;
                    log?.LogError("Forest rejected tree grounding because less than 75% of its rendered height would remain above terrain: " +
                        treeRoot.name + ", aboveGroundFraction=" + aboveGroundFraction.ToString("F4") + ".");
                    continue;
                }
                treeRoot.position += Vector3.up * correction;
                var groundedDatumY = trunkGroundDatum.position.y;
                if (Math.Abs(groundedDatumY - groundY) > 0.001f)
                {
                    rejected++;
                    treeRoot.position -= Vector3.up * correction;
                    log?.LogError("Forest rejected tree grounding because its one-sixth trunk datum did not reach the terrain: " +
                        treeRoot.name + ".");
                    continue;
                }
                aligned++;
                largestCorrection = Math.Max(largestCorrection, Math.Abs(correction));
                minimumAboveGroundFraction = Math.Min(minimumAboveGroundFraction, aboveGroundFraction);
            }
        }
        Physics.SyncTransforms();
        log?.LogInfo(
            "Forest authored family-aware one-sixth main-trunk grounding applied after TerrainData bind: aligned=" +
            aligned + ", outsideTerrain=" + outsideTerrain + ", rejected=" + rejected +
            ", missingTrunkDatums=" + missingTrunkDatums +
            ", buriedTrunkFraction=" + AuthoredTreeBuriedTrunkFraction.ToString("F2") +
            ", minimumAboveGroundFraction=" + minimumAboveGroundFraction.ToString("F4") +
            ", largestCorrection=" + largestCorrection.ToString("F2") + "m.");
    }

    private static Transform[] GetAuthoredPveMarkers(GameObject root)
    {
        if (root == null)
            return Array.Empty<Transform>();
        // Include inactive HVT/utility markers. Their authored activation is
        // mode-specific, but their geometry contract is still valid whenever
        // the exact Forest A* graph covers the marker.
        return root.GetComponentsInChildren<Transform>(true)
            .Where(marker => marker != null &&
                (marker.name.StartsWith("PVE_EnemySpawn_", StringComparison.OrdinalIgnoreCase) ||
                 marker.name.StartsWith("PVE_HVTSpawn_", StringComparison.OrdinalIgnoreCase)))
            .ToArray();
    }

    private static bool TryValidateOrdinaryEnemyMarkerSpacing(
        Transform[] enemyMarkers,
        out float minimumPlanarSeparation,
        out string failure)
    {
        minimumPlanarSeparation = 0f;
        var failures = new List<string>();
        if (enemyMarkers == null)
        {
            failure = "markerArray=null";
            return false;
        }

        var orderedMarkers = enemyMarkers
            .Where(marker => marker != null)
            .OrderBy(marker => marker.name, StringComparer.Ordinal)
            .ThenBy(marker => marker.position.x)
            .ThenBy(marker => marker.position.z)
            .ToArray();
        if (orderedMarkers.Length != enemyMarkers.Length)
        {
            failures.Add("nullMarkers=" +
                (enemyMarkers.Length - orderedMarkers.Length));
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var duplicateNames = new List<string>();
        var nonFiniteMarkers = new List<string>();
        foreach (var marker in orderedMarkers)
        {
            if (!names.Add(marker.name))
                duplicateNames.Add(marker.name);
            Vector3 position = marker.position;
            if (float.IsNaN(position.x) || float.IsInfinity(position.x) ||
                float.IsNaN(position.y) || float.IsInfinity(position.y) ||
                float.IsNaN(position.z) || float.IsInfinity(position.z))
            {
                nonFiniteMarkers.Add(marker.name);
            }
        }
        if (duplicateNames.Count != 0)
        {
            failures.Add("duplicateNames=" +
                string.Join("|", duplicateNames.Take(4)));
        }
        if (nonFiniteMarkers.Count != 0)
        {
            failures.Add("nonFiniteMarkers=" +
                string.Join("|", nonFiniteMarkers.Take(4)));
        }

        float observedMinimum = float.PositiveInfinity;
        string closestPair = string.Empty;
        for (var leftIndex = 0; leftIndex < orderedMarkers.Length; leftIndex++)
        {
            Vector3 left = orderedMarkers[leftIndex].position;
            for (var rightIndex = leftIndex + 1;
                 rightIndex < orderedMarkers.Length;
                 rightIndex++)
            {
                Vector3 right = orderedMarkers[rightIndex].position;
                float deltaX = left.x - right.x;
                float deltaZ = left.z - right.z;
                float separation = Mathf.Sqrt(
                    deltaX * deltaX + deltaZ * deltaZ);
                if (separation >= observedMinimum)
                    continue;
                observedMinimum = separation;
                closestPair = orderedMarkers[leftIndex].name + "|" +
                    orderedMarkers[rightIndex].name;
            }
        }

        if (!float.IsPositiveInfinity(observedMinimum))
            minimumPlanarSeparation = observedMinimum;
        if (orderedMarkers.Length < 2)
        {
            failures.Add("insufficientMarkersForSpacing=" +
                orderedMarkers.Length);
        }
        else if (observedMinimum <= 0.0001f)
        {
            failures.Add("duplicatePosition=" + closestPair);
        }
        if (orderedMarkers.Length >= 2 &&
            observedMinimum + 0.0001f <
                ForestEnemyMarkerMinimumPlanarSeparation)
        {
            failures.Add(
                "minimumPlanarSeparation=" +
                observedMinimum.ToString("F3", CultureInfo.InvariantCulture) +
                "m<" +
                ForestEnemyMarkerMinimumPlanarSeparation.ToString(
                    "F1",
                    CultureInfo.InvariantCulture) +
                "m;closest=" + closestPair);
        }

        failure = string.Join(";", failures);
        return failures.Count == 0;
    }

    private static bool TryAcceptWalkableMarkerCandidate(
        AstarPath astar,
        Terrain terrain,
        Vector3 authoredPosition,
        Vector3 probePosition,
        IReadOnlyList<Vector3> reservedEnemyPositions,
        bool enforceEnemySpacing,
        out Vector3 nodeCenter,
        out float horizontalSnapDistance)
    {
        nodeCenter = default;
        horizontalSnapDistance = 0f;
        if (astar == null || terrain == null)
            return false;

        var nearest = astar.GetNearest(probePosition, NNConstraint.Walkable);
        if (nearest.node == null)
            return false;
        var candidate = (Vector3)nearest.node.position;
        float snapDistance = Vector2.Distance(
            new Vector2(authoredPosition.x, authoredPosition.z),
            new Vector2(candidate.x, candidate.z));
        if (snapDistance > ForestPveMarkerMaximumSnapDistance + 0.0001f ||
            !IsInsideForestPlayableBounds(
                candidate,
                terrain,
                ForestPveMarkerBoundaryClearance))
        {
            return false;
        }

        if (enforceEnemySpacing && reservedEnemyPositions != null)
        {
            for (var index = 0; index < reservedEnemyPositions.Count; index++)
            {
                Vector3 reserved = reservedEnemyPositions[index];
                float deltaX = candidate.x - reserved.x;
                float deltaZ = candidate.z - reserved.z;
                float separation = Mathf.Sqrt(deltaX * deltaX + deltaZ * deltaZ);
                if (separation + 0.0001f < ForestEnemyMarkerMinimumPlanarSeparation)
                    return false;
            }
        }

        nodeCenter = candidate;
        horizontalSnapDistance = snapDistance;
        return true;
    }

    private static bool TryResolveWalkableMarkerPosition(
        AstarPath astar,
        Terrain terrain,
        Vector3 authoredPosition,
        IReadOnlyList<Vector3> reservedEnemyPositions,
        bool enforceEnemySpacing,
        out Vector3 nodeCenter,
        out float horizontalSnapDistance,
        out float alternativeProbeRadius)
    {
        nodeCenter = default;
        horizontalSnapDistance = 0f;
        alternativeProbeRadius = 0f;

        int maximumRing = Mathf.CeilToInt(
            ForestPveMarkerMaximumSnapDistance /
            ForestPveMarkerAlternativeProbeStep);
        for (var ring = 0; ring <= maximumRing; ring++)
        {
            if (ring == 0)
            {
                if (TryAcceptWalkableMarkerCandidate(
                        astar,
                        terrain,
                        authoredPosition,
                        authoredPosition,
                        reservedEnemyPositions,
                        enforceEnemySpacing,
                        out nodeCenter,
                        out horizontalSnapDistance))
                {
                    return true;
                }
                continue;
            }

            float radius = ring * ForestPveMarkerAlternativeProbeStep;
            for (var xStep = -ring; xStep <= ring; xStep++)
            {
                float offsetX = xStep * ForestPveMarkerAlternativeProbeStep;
                var nearProbe = new Vector3(
                    authoredPosition.x + offsetX,
                    authoredPosition.y,
                    authoredPosition.z - radius);
                if (TryAcceptWalkableMarkerCandidate(
                        astar,
                        terrain,
                        authoredPosition,
                        nearProbe,
                        reservedEnemyPositions,
                        enforceEnemySpacing,
                        out nodeCenter,
                        out horizontalSnapDistance))
                {
                    alternativeProbeRadius = radius;
                    return true;
                }

                var farProbe = new Vector3(
                    authoredPosition.x + offsetX,
                    authoredPosition.y,
                    authoredPosition.z + radius);
                if (TryAcceptWalkableMarkerCandidate(
                        astar,
                        terrain,
                        authoredPosition,
                        farProbe,
                        reservedEnemyPositions,
                        enforceEnemySpacing,
                        out nodeCenter,
                        out horizontalSnapDistance))
                {
                    alternativeProbeRadius = radius;
                    return true;
                }
            }

            for (var zStep = -ring + 1; zStep <= ring - 1; zStep++)
            {
                float offsetZ = zStep * ForestPveMarkerAlternativeProbeStep;
                var leftProbe = new Vector3(
                    authoredPosition.x - radius,
                    authoredPosition.y,
                    authoredPosition.z + offsetZ);
                if (TryAcceptWalkableMarkerCandidate(
                        astar,
                        terrain,
                        authoredPosition,
                        leftProbe,
                        reservedEnemyPositions,
                        enforceEnemySpacing,
                        out nodeCenter,
                        out horizontalSnapDistance))
                {
                    alternativeProbeRadius = radius;
                    return true;
                }

                var rightProbe = new Vector3(
                    authoredPosition.x + radius,
                    authoredPosition.y,
                    authoredPosition.z + offsetZ);
                if (TryAcceptWalkableMarkerCandidate(
                        astar,
                        terrain,
                        authoredPosition,
                        rightProbe,
                        reservedEnemyPositions,
                        enforceEnemySpacing,
                        out nodeCenter,
                        out horizontalSnapDistance))
                {
                    alternativeProbeRadius = radius;
                    return true;
                }
            }
        }
        return false;
    }

    private StandaloneValidationResult EnsureStandaloneNavigationGraph(Terrain terrain)
    {
        try
        {
            if (!ReleaseStandaloneNavigation("navigation graph rebuild"))
            {
                return StandaloneValidationResult.Failure(
                    "navigation validation blocked: prior owned navigation generation is not yet disposed");
            }

            AstarPath.FindAstarPath();
            var astar = AstarPath.active;
            if (astar == null)
            {
                standaloneAstarHost = new GameObject("MOD_UkrainianForest_AstarPath");
                if (mapRoot != null)
                    standaloneAstarHost.transform.SetParent(mapRoot.transform, false);
                astar = standaloneAstarHost.AddComponent<AstarPath>();
                AstarPath.FindAstarPath();
                if (AstarPath.active != null)
                    astar = AstarPath.active;
                log?.LogInfo("Forest package created the native map-scoped AstarPath service required by the standalone scene.");
            }
            if (astar == null || astar.data == null)
            {
                ReleaseStandaloneNavigation("failed AstarPath initialization");
                return StandaloneValidationResult.Failure(
                    "navigation validation failed: native AstarPath did not initialize");
            }

            // Every inspected vanilla operation scene co-locates an enabled
            // RVOSimulator with its AstarPath component. FollowerEntity can
            // create an ECS entity and resolve a path without that service,
            // but its local-avoidance movement stage does not advance the
            // character root. Preserve the vanilla service contract instead
            // of forcing bot transforms or writing custom movement code.
            var astarHost = astar.gameObject;
            standaloneRvoSimulator = astarHost == null
                ? null
                : astarHost.GetComponent<RVOSimulator>();
            if (standaloneRvoSimulator == null && RVOSimulator.active != null)
            {
                standaloneRvoSimulator = RVOSimulator.active;
                log?.LogInfo("Forest package reused the active native RVOSimulator required by FollowerEntity movement.");
            }
            if (standaloneRvoSimulator == null && astarHost != null)
            {
                standaloneRvoSimulator = astarHost.AddComponent<RVOSimulator>();
                ownedStandaloneRvoSimulator = standaloneRvoSimulator;
                log?.LogInfo("Forest package created the vanilla co-located RVOSimulator required by FollowerEntity movement.");
            }
            if (standaloneRvoSimulator == null ||
                !standaloneRvoSimulator.isActiveAndEnabled)
            {
                ReleaseStandaloneNavigation("failed RVOSimulator initialization");
                return StandaloneValidationResult.Failure(
                    "navigation validation failed: no active native RVOSimulator");
            }

            var terrainData = terrain == null ? null : terrain.terrainData;
            if (terrainData == null)
            {
                return StandaloneValidationResult.Failure(
                    "navigation validation failed: reconstructed TerrainData is unavailable");
            }

            const float nodeSize = 1f;
            var size = terrainData.size;
            var navigationWidth = ForestPlayableBoundaryWidth -
                ForestPveMarkerBoundaryClearance * 2f;
            var navigationLength = ForestPlayableBoundaryLength -
                ForestPveMarkerBoundaryClearance * 2f;
            var width = Mathf.CeilToInt(navigationWidth / nodeSize);
            var depth = Mathf.CeilToInt(navigationLength / nodeSize);
            int navigationOwnerInstanceId = astar.GetInstanceID();
            int navigationGeneration = standaloneNavigationGenerationCounter + 1;
            string navigationSemanticName = StandaloneNavigationGraphName +
                "_OWNER_" + navigationOwnerInstanceId.ToString(CultureInfo.InvariantCulture) +
                "_GEN_" + navigationGeneration.ToString(CultureInfo.InvariantCulture);
            var nativeGraph = astar.data.AddGraph(Il2CppType.Of<GridGraph>());
            if (nativeGraph == null)
            {
                return StandaloneValidationResult.Failure(
                    "navigation validation failed: native AddGraph returned null");
            }
            standaloneNavigationGenerationCounter = navigationGeneration;
            standaloneNavigationGeneration = navigationGeneration;
            standaloneNavigationOwner = astar;
            standaloneNavigationOwnerInstanceId = navigationOwnerInstanceId;
            standaloneNavigationGraph = nativeGraph;
            standaloneNavigationRemoveAttemptCount = 0;
            standaloneNavigationSemanticName = navigationSemanticName;
            nativeGraph.name = standaloneNavigationSemanticName;
            var graph = nativeGraph == null ? null : nativeGraph.TryCast<GridGraph>();
            if (graph == null)
            {
                ReleaseStandaloneNavigation("incompatible navigation graph type");
                return StandaloneValidationResult.Failure(
                    "navigation validation failed: native graph was not a GridGraph");
            }

            graph.center = terrain.transform.position + new Vector3(
                ForestPlayableMinimumX - ForestTerrainMinimumX + ForestPlayableBoundaryWidth * 0.5f,
                0f,
                ForestPlayableMinimumZ - ForestTerrainMinimumZ + ForestPlayableBoundaryLength * 0.5f);
            graph.rotation = Vector3.zero;
            graph.aspectRatio = 1f;
            graph.isometricAngle = 0f;
            graph.SetDimensions(width, depth, nodeSize);
            graph.maxSlope = 55f;
            graph.maxStepHeight = 0.65f;
            graph.erodeIterations = 1;
            graph.neighbours = NumNeighbours.Eight;
            graph.cutCorners = false;

            graph.collision.use2D = false;
            graph.collision.heightCheck = true;
            graph.collision.unwalkableWhenNoGround = true;
            graph.collision.fromHeight = Mathf.Max(64f, size.y + 16f);
            graph.collision.thickRaycast = false;
            graph.collision.collisionCheck = true;
            graph.collision.diameter = 0.7f;
            graph.collision.height = 1.6f;
            graph.collision.collisionOffset = 0.8f;

            // The portable bundle cannot author OPERATOR layer masks. During
            // the blocking graph scan, isolate only this Terrain as the height
            // source while leaving the forest props available as obstacles.
            // Restore the live layer before the rendered frame continues.
            const int terrainScanLayer = 30;
            var originalTerrainLayer = terrain.gameObject.layer;
            graph.collision.heightMask = 1 << terrainScanLayer;
            graph.collision.mask = ~(1 << terrainScanLayer);
            try
            {
                terrain.gameObject.layer = terrainScanLayer;
                Physics.SyncTransforms();
                astar.Scan(graph);
            }
            finally
            {
                terrain.gameObject.layer = originalTerrainLayer;
                Physics.SyncTransforms();
            }
            var snappedMarkerCount = 0;
            var rejectedMarkerCount = 0;
            var rejectedMarkers = new List<string>();
            var maximumMarkerSnapDistance = 0f;
            var maximumMarkerVerticalCorrection = 0f;
            var maximumAlternativeProbeRadius = 0f;
            var reassignedEnemyMarkerCount = 0;
            var authoredPveMarkers = GetAuthoredPveMarkers(mapRoot)
                .OrderBy(marker => marker.name.StartsWith(
                    "PVE_EnemySpawn_",
                    StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(marker => marker.name, StringComparer.Ordinal)
                .ToArray();
            var ordinaryEnemyMarkers = authoredPveMarkers
                .Where(marker => marker.name.StartsWith(
                    "PVE_EnemySpawn_",
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();
            var reservedEnemyPositions = new List<Vector3>(ordinaryEnemyMarkers.Length);
            var enemyMarkerCount = ordinaryEnemyMarkers.Length;
            var hvtMarkerCount = authoredPveMarkers.Count(marker =>
                marker.name.StartsWith("PVE_HVTSpawn_", StringComparison.OrdinalIgnoreCase));
            foreach (var marker in authoredPveMarkers)
            {
                if (!IsInsideForestPlayableBounds(
                        marker.position,
                        terrain,
                        ForestPveMarkerBoundaryClearance))
                {
                    var originalName = marker.name;
                    marker.name = "INVALID_OUTSIDE_PLAYABLE_" + originalName;
                    rejectedMarkerCount++;
                    rejectedMarkers.Add(originalName + ":outsidePlayableWall");
                    continue;
                }
                bool ordinaryEnemy = marker.name.StartsWith(
                    "PVE_EnemySpawn_",
                    StringComparison.OrdinalIgnoreCase);
                Vector3 authoredPosition = marker.position;
                if (!TryResolveWalkableMarkerPosition(
                        astar,
                        terrain,
                        authoredPosition,
                        reservedEnemyPositions,
                        ordinaryEnemy,
                        out Vector3 nodeCenter,
                        out float snapDistance,
                        out float alternativeProbeRadius))
                {
                    rejectedMarkerCount++;
                    rejectedMarkers.Add(marker.name + ":noSeparatedWalkableNodeWithin" +
                        ForestPveMarkerMaximumSnapDistance.ToString("F0", CultureInfo.InvariantCulture) + "m");
                    continue;
                }
                maximumMarkerVerticalCorrection = Mathf.Max(
                    maximumMarkerVerticalCorrection,
                    Mathf.Abs(authoredPosition.y - nodeCenter.y));
                marker.position = nodeCenter + Vector3.up * 0.03f;
                if (ordinaryEnemy)
                {
                    reservedEnemyPositions.Add(nodeCenter);
                    if (alternativeProbeRadius > 0f)
                        reassignedEnemyMarkerCount++;
                }
                snappedMarkerCount++;
                maximumMarkerSnapDistance = Mathf.Max(maximumMarkerSnapDistance, snapDistance);
                maximumAlternativeProbeRadius = Mathf.Max(
                    maximumAlternativeProbeRadius,
                    alternativeProbeRadius);
            }
            Physics.SyncTransforms();
            var markerCount = authoredPveMarkers.Length;
            var markerCountOnGraph = authoredPveMarkers.Count(marker =>
                astar.IsPointOnNavmesh(marker.position));
            var enemyMarkerSpacingValid =
                TryValidateOrdinaryEnemyMarkerSpacing(
                    ordinaryEnemyMarkers,
                    out float postSnapEnemyMinimumPlanarSeparation,
                    out string enemyMarkerSpacingFailure);
            var ownedGraphCount = 0;
            var residentGraphs = astar.graphs;
            if (residentGraphs != null)
            {
                for (var graphIndex = 0; graphIndex < residentGraphs.Length; graphIndex++)
                {
                    var residentGraph = residentGraphs[graphIndex];
                    if (residentGraph != null && string.Equals(
                            residentGraph.name,
                            graph.name,
                            StringComparison.Ordinal))
                    {
                        ownedGraphCount++;
                    }
                }
            }
            var astarServiceSceneHandle = astarHost == null
                ? 0
                : (int)astarHost.scene.handle;
            var navigationFailures = new List<string>();
            if (enemyMarkerCount != ForestEnemyMarkerCount)
                navigationFailures.Add("enemyMarkers=" + enemyMarkerCount);
            if (hvtMarkerCount != ForestHvtMarkerCount)
                navigationFailures.Add("hvtMarkers=" + hvtMarkerCount);
            if (rejectedMarkerCount != 0)
                navigationFailures.Add("rejectedMarkers=" + rejectedMarkerCount);
            if (snappedMarkerCount != markerCount)
                navigationFailures.Add("snappedMarkers=" + snappedMarkerCount + "/" + markerCount);
            if (markerCountOnGraph != markerCount)
                navigationFailures.Add("markersOnGraph=" + markerCountOnGraph + "/" + markerCount);
            if (!enemyMarkerSpacingValid)
            {
                navigationFailures.Add(
                    "enemyMarkerSpacing=" + enemyMarkerSpacingFailure);
            }
            if (standaloneNavigationGraph == null || ownedGraphCount != 1)
                navigationFailures.Add("ownedGraphs=" + ownedGraphCount);
            if (standaloneRvoSimulator == null ||
                !standaloneRvoSimulator.isActiveAndEnabled)
            {
                navigationFailures.Add("rvoInactive");
            }
            log?.LogInfo(
                "Forest package navigation graph scanned: graph=" + graph.name +
                ", nodes=" + width + "x" + depth +
                ", nodeSize=" + nodeSize.ToString("F2") +
                ", center=" + graph.center +
                ", snappedPveMarkers=" + snappedMarkerCount +
                ", rejectedPveMarkers=" + rejectedMarkerCount +
                ", maximumHorizontalSnapDistance=" + maximumMarkerSnapDistance.ToString("F2") +
                ", maximumVerticalCorrection=" + maximumMarkerVerticalCorrection.ToString("F2") +
                ", reassignedEnemyMarkers=" + reassignedEnemyMarkerCount +
                ", maximumAlternativeProbeRadius=" + maximumAlternativeProbeRadius.ToString("F2") +
                ", postSnapEnemyMinimumPlanarSeparation=" +
                    postSnapEnemyMinimumPlanarSeparation.ToString("F3", CultureInfo.InvariantCulture) + "m" +
                ", playableBounds=" + ForestPlayableBoundaryWidth.ToString("F0") + "x" + ForestPlayableBoundaryLength.ToString("F0") +
                ", pveMarkersOnGraph=" + markerCountOnGraph + "/" + markerCount +
                (rejectedMarkers.Count == 0
                    ? "."
                    : ", rejected=[" + string.Join(",", rejectedMarkers) + "]."));
            if (navigationFailures.Count != 0)
            {
                return StandaloneValidationResult.Failure(
                    "navigation validation failed [" +
                    string.Join(",", navigationFailures) + "]");
            }
            return StandaloneValidationResult.Success(
                "graph=" + graph.name +
                ", nodes=" + width + "x" + depth +
                ", markersOnGraph=" + markerCountOnGraph + "/" + markerCount +
                ", postSnapEnemyMinimumPlanarSeparation=" +
                    postSnapEnemyMinimumPlanarSeparation.ToString("F3", CultureInfo.InvariantCulture) + "m" +
                ", inactiveMarkersIncluded=true, rvoActive=true" +
                ", astarServiceSceneHandle=" + astarServiceSceneHandle);
        }
        catch (Exception ex)
        {
            ReleaseStandaloneNavigation("failed navigation graph creation");
            return StandaloneValidationResult.Failure(
                "navigation validation threw " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private bool ReleaseStandaloneNavigation(string reason)
    {
        var residues = new List<string>();
        bool complete;
        try
        {
            complete = TryReleaseStandaloneNavigationState(
                reason,
                synchronous: false,
                residues);
        }
        catch (Exception ex)
        {
            residues.Add("release-state=" + ex.GetType().Name);
            complete = false;
        }
        if (!complete)
        {
            ScheduleStandaloneNavigationReleaseAudit(reason);
            log?.LogWarning("Forest navigation release remains pending: reason=" + reason +
                            ", residues=[" + string.Join(",", residues.Distinct(StringComparer.Ordinal)) + "].");
        }
        return complete;
    }

    private bool TryReleaseStandaloneNavigationState(
        string reason,
        bool synchronous,
        List<string> residues)
    {
        NormalizeDisposedStandaloneNavigationObjects();
        var graphResidues = new List<string>();
        bool graphReleased = TryReleaseStandaloneNavigationGraph(reason, graphResidues);

        // A map-scoped AstarPath host is ours to retire even when its graph
        // wrapper refuses removal. Its destruction is allowed to complete on
        // the next frame, but the graph identity and owner are retained until
        // a full enumeration proves that no exact-generation survivor exists.
        if (!graphReleased && standaloneAstarHost != null)
            RequestStandaloneAstarHostDestruction(synchronous, reason, residues);

        NormalizeDisposedStandaloneNavigationObjects();
        if (!graphReleased && synchronous)
        {
            // DestroyImmediate can remove the owning AstarPath and its graph in
            // this call. Audit only; never issue a second RemoveGraph here.
            graphReleased = TryVerifyStandaloneNavigationGraphAbsent(
                reason + " post-host-destruction audit",
                graphResidues);
        }

        if (graphReleased)
        {
            RequestStandaloneOwnedRvoDestruction(synchronous, reason, residues);
            RequestStandaloneAstarHostDestruction(synchronous, reason, residues);
        }

        NormalizeDisposedStandaloneNavigationObjects();
        if (!graphReleased)
            residues.AddRange(graphResidues);
        bool complete = graphReleased && standaloneAstarHost == null &&
            ownedStandaloneRvoSimulator == null;
        if (complete)
        {
            standaloneRvoSimulator = null;
            ClearStandaloneNavigationReleaseAudit();
        }
        else
        {
            if (!graphReleased)
                residues.Add("owned-graph-generation-remains");
            if (standaloneAstarHost != null)
                residues.Add("owned-astar-host-remains");
            if (ownedStandaloneRvoSimulator != null)
                residues.Add("owned-rvo-remains");
        }
        return complete;
    }

    private bool TryReleaseStandaloneNavigationGraph(string reason, List<string> residues)
    {
        bool hasRecordedOwnership = standaloneNavigationGraph != null ||
            !ReferenceEquals(standaloneNavigationOwner, null) ||
            standaloneNavigationOwnerInstanceId != 0 ||
            standaloneNavigationGeneration != 0 ||
            !string.IsNullOrEmpty(standaloneNavigationSemanticName);
        if (!hasRecordedOwnership)
            return true;
        if (standaloneNavigationOwnerInstanceId == 0 ||
            standaloneNavigationGeneration <= 0 ||
            string.IsNullOrEmpty(standaloneNavigationSemanticName))
        {
            residues.Add("graph-identity-ambiguous");
            return false;
        }

        bool exactOwnerSurvivor = false;
        if (standaloneNavigationRemoveAttemptCount > 0)
        {
            if (!TryCountStandaloneOwnedGraphSurvivors(
                    out int priorSurvivorCount,
                    out exactOwnerSurvivor,
                    out string priorEnumerationError))
            {
                residues.Add("graph-enumeration=" + priorEnumerationError);
                return false;
            }
            if (priorSurvivorCount == 0)
            {
                ClearStandaloneNavigationGraphOwnership(reason);
                return true;
            }
        }

        AstarPath exactOwner = standaloneNavigationOwner;
        bool exactOwnerReferencePresent = !ReferenceEquals(exactOwner, null);
        bool exactOwnerUnityLive = exactOwnerReferencePresent &&
            (UnityEngine.Object)exactOwner != null;
        if (exactOwnerUnityLive)
        {
            int liveOwnerInstanceId;
            bool liveOwnerInstanceIdRead = true;
            try
            {
                liveOwnerInstanceId = exactOwner.GetInstanceID();
            }
            catch (Exception ex)
            {
                residues.Add("graph-owner-id=" + ex.GetType().Name);
                liveOwnerInstanceId = 0;
                liveOwnerInstanceIdRead = false;
            }
            if (liveOwnerInstanceIdRead &&
                liveOwnerInstanceId != standaloneNavigationOwnerInstanceId)
            {
                residues.Add("graph-owner-instance-mismatch");
                return false;
            }
            else if (liveOwnerInstanceIdRead && standaloneNavigationGraph != null &&
                     standaloneNavigationRemoveAttemptCount < 2 &&
                     (standaloneNavigationRemoveAttemptCount == 0 || exactOwnerSurvivor))
            {
                bool removalCallStarted = false;
                try
                {
                    var exactOwnerData = exactOwner.data;
                    if (exactOwnerData == null)
                    {
                        residues.Add("graph-owner-data-unavailable");
                    }
                    else
                    {
                        standaloneNavigationRemoveAttemptCount++;
                        removalCallStarted = true;
                        bool removed = exactOwnerData.RemoveGraph(standaloneNavigationGraph);
                        log?.LogInfo("Forest package navigation graph removal attempted: reason=" + reason +
                                     ", owner=" + standaloneNavigationOwnerInstanceId +
                                     ", generation=" + standaloneNavigationGeneration +
                                     ", attempt=" + standaloneNavigationRemoveAttemptCount +
                                     ", removed=" + removed + ".");
                    }
                }
                catch (Exception ex)
                {
                    // The native call may have removed the graph before it
                    // threw. Never repeat blindly; enumerate below, and a
                    // later single retry requires an exact-owner survivor.
                    residues.Add((removalCallStarted ? "graph-remove=" : "graph-owner-data=") +
                                 ex.GetType().Name);
                }
            }
        }

        return TryVerifyStandaloneNavigationGraphAbsent(reason, residues);
    }

    private bool TryCountStandaloneOwnedGraphSurvivors(
        out int survivorCount,
        out bool exactOwnerSurvivor,
        out string error)
    {
        survivorCount = 0;
        exactOwnerSurvivor = false;
        error = string.Empty;
        try
        {
            bool ownerReferencePresent = !ReferenceEquals(standaloneNavigationOwner, null);
            bool ownerProvenUnityNull = ownerReferencePresent &&
                (UnityEngine.Object)standaloneNavigationOwner == null;
            bool exactOwnerObserved = false;
            var services = Resources.FindObjectsOfTypeAll<AstarPath>();
            for (var serviceIndex = 0; serviceIndex < services.Length; serviceIndex++)
            {
                var service = services[serviceIndex];
                if (service == null)
                    continue;
                int serviceInstanceId = service.GetInstanceID();
                if (serviceInstanceId == standaloneNavigationOwnerInstanceId)
                    exactOwnerObserved = true;
                var graphs = service.graphs;
                if (graphs == null)
                    continue;
                for (var graphIndex = 0; graphIndex < graphs.Length; graphIndex++)
                {
                    var resident = graphs[graphIndex];
                    if (resident == null)
                        continue;
                    bool exactReference = standaloneNavigationGraph != null &&
                        ReferenceEquals(resident, standaloneNavigationGraph);
                    bool exactSemanticIdentity = string.Equals(
                        resident.name,
                        standaloneNavigationSemanticName,
                        StringComparison.Ordinal);
                    if (exactReference || exactSemanticIdentity)
                    {
                        survivorCount++;
                        if (serviceInstanceId == standaloneNavigationOwnerInstanceId)
                            exactOwnerSurvivor = true;
                    }
                }
            }
            if (!exactOwnerObserved && !ownerProvenUnityNull)
            {
                error = ownerReferencePresent
                    ? "live-owner-not-enumerated"
                    : "owner-reference-missing-without-disposal-proof";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.GetType().Name;
            return false;
        }
    }

    private bool TryVerifyStandaloneNavigationGraphAbsent(
        string reason,
        List<string> residues)
    {
        if (!TryCountStandaloneOwnedGraphSurvivors(
                out int survivorCount,
                out _,
                out string enumerationError))
        {
            residues.Add("graph-enumeration=" + enumerationError);
            return false;
        }
        if (survivorCount != 0)
        {
            residues.Add("owned-graph-survivors=" + survivorCount);
            return false;
        }
        ClearStandaloneNavigationGraphOwnership(reason);
        return true;
    }

    private void ClearStandaloneNavigationGraphOwnership(string reason)
    {
        log?.LogInfo("Forest package navigation graph disposition verified: reason=" + reason +
                     ", owner=" + standaloneNavigationOwnerInstanceId +
                     ", generation=" + standaloneNavigationGeneration +
                     ", exactSurvivors=0.");
        standaloneNavigationGraph = null;
        standaloneNavigationOwner = null;
        standaloneNavigationOwnerInstanceId = 0;
        standaloneNavigationSemanticName = null;
        standaloneNavigationGeneration = 0;
        standaloneNavigationRemoveAttemptCount = 0;
    }

    private void RequestStandaloneOwnedRvoDestruction(
        bool synchronous,
        string reason,
        List<string> residues)
    {
        if (ownedStandaloneRvoSimulator == null)
            return;
        try
        {
            if (standaloneAstarHost != null &&
                ownedStandaloneRvoSimulator.gameObject == standaloneAstarHost)
            {
                return;
            }
        }
        catch (Exception ex)
        {
            residues.Add("owned-rvo-owner=" + ex.GetType().Name);
            return;
        }
        if (standaloneRvoDestroyRequested && !synchronous)
            return;
        try
        {
            if (synchronous)
                UnityEngine.Object.DestroyImmediate(ownedStandaloneRvoSimulator);
            else
                UnityEngine.Object.Destroy(ownedStandaloneRvoSimulator);
            standaloneRvoDestroyRequested = true;
            log?.LogInfo("Forest owned RVOSimulator destruction requested: reason=" + reason +
                         ", synchronous=" + synchronous + ".");
        }
        catch (Exception ex)
        {
            residues.Add("owned-rvo-destroy=" + ex.GetType().Name);
        }
    }

    private void RequestStandaloneAstarHostDestruction(
        bool synchronous,
        string reason,
        List<string> residues)
    {
        if (standaloneAstarHost == null ||
            (standaloneAstarHostDestroyRequested && !synchronous))
        {
            return;
        }
        try
        {
            if (synchronous)
                UnityEngine.Object.DestroyImmediate(standaloneAstarHost);
            else
                UnityEngine.Object.Destroy(standaloneAstarHost);
            standaloneAstarHostDestroyRequested = true;
            log?.LogInfo("Forest package map-scoped AstarPath destruction requested: reason=" +
                         reason + ", synchronous=" + synchronous + ".");
        }
        catch (Exception ex)
        {
            residues.Add("astar-host-destroy=" + ex.GetType().Name);
        }
    }

    private void NormalizeDisposedStandaloneNavigationObjects()
    {
        if ((UnityEngine.Object)standaloneAstarHost == null)
        {
            standaloneAstarHost = null;
            standaloneAstarHostDestroyRequested = false;
        }
        if ((UnityEngine.Object)ownedStandaloneRvoSimulator == null)
        {
            ownedStandaloneRvoSimulator = null;
            standaloneRvoDestroyRequested = false;
        }
        if ((UnityEngine.Object)standaloneRvoSimulator == null)
            standaloneRvoSimulator = null;
    }

    private void ScheduleStandaloneNavigationReleaseAudit(string reason)
    {
        if (standaloneNavigationReleaseAuditDeadlineFrame >= 0)
            return;
        if (stopping)
        {
            log?.LogError("Forest navigation release cannot schedule a retry while unloading; " +
                          "restart OPERATOR before changing mods. reason=" + reason + ".");
            return;
        }
        standaloneNavigationReleaseAuditReason = reason;
        standaloneNavigationReleaseAuditNextFrame = Time.frameCount + 1;
        standaloneNavigationReleaseAuditDeadlineFrame =
            Time.frameCount + StandaloneNavigationReleaseAuditFrames;
        standaloneNavigationReleaseAuditExpired = false;
    }

    private bool ProcessStandaloneNavigationReleaseAudit()
    {
        if (standaloneNavigationReleaseAuditDeadlineFrame < 0)
            return TryActivatePendingStandaloneReplacement();
        if (standaloneNavigationReleaseAuditExpired)
            return false;
        if (Time.frameCount < standaloneNavigationReleaseAuditNextFrame)
            return false;

        var residues = new List<string>();
        bool complete;
        try
        {
            complete = TryReleaseStandaloneNavigationState(
                standaloneNavigationReleaseAuditReason ?? "bounded release audit",
                synchronous: false,
                residues);
        }
        catch (Exception ex)
        {
            residues.Add("audit-state=" + ex.GetType().Name);
            complete = false;
        }
        if (complete)
        {
            return TryActivatePendingStandaloneReplacement();
        }
        if (Time.frameCount >= standaloneNavigationReleaseAuditDeadlineFrame)
        {
            standaloneNavigationReleaseAuditExpired = true;
            log?.LogError("Forest navigation release audit expired; replacement remains blocked and " +
                          "restart OPERATOR is required. reason=" + standaloneNavigationReleaseAuditReason +
                          ", residues=[" + string.Join(",", residues.Distinct(StringComparer.Ordinal)) + "].");
            var scene = FindLoadedSceneByHandle(standaloneSceneHandle);
            if (IsExactStandaloneForestScene(scene))
            {
                TryPublishStandaloneRuntimeContractMarker(
                    scene,
                    ready: false,
                    out _);
            }
            return false;
        }
        standaloneNavigationReleaseAuditNextFrame = Time.frameCount + 1;
        return false;
    }

    private void ClearStandaloneNavigationReleaseAudit()
    {
        standaloneNavigationReleaseAuditDeadlineFrame = -1;
        standaloneNavigationReleaseAuditNextFrame = -1;
        standaloneNavigationReleaseAuditExpired = false;
        standaloneNavigationReleaseAuditReason = null;
    }

    private static Scene FindLoadedSceneByHandle(int handle)
    {
        for (var index = 0; index < SceneManager.sceneCount; index++)
        {
            var scene = SceneManager.GetSceneAt(index);
            if (scene.handle == handle)
                return scene;
        }
        return default;
    }

    private static bool HasExactSceneTransform(Scene scene, string exactName)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var candidate in root.GetComponentsInChildren<Transform>(true))
            {
                if (candidate != null && string.Equals(candidate.name, exactName, StringComparison.Ordinal))
                    return true;
            }
        }
        return false;
    }

    private static List<Transform> FindExactSceneTransforms(
        Scene scene,
        string exactName)
    {
        var matches = new List<Transform>();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(exactName))
            return matches;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root == null)
                continue;
            foreach (var candidate in root.GetComponentsInChildren<Transform>(true))
            {
                if (candidate != null &&
                    string.Equals(candidate.name, exactName, StringComparison.Ordinal))
                {
                    matches.Add(candidate);
                }
            }
        }
        return matches;
    }

    private bool TryPublishStandaloneRuntimeContractMarker(
        Scene scene,
        bool ready,
        out string error)
    {
        error = string.Empty;
        if (!IsExactStandaloneForestScene(scene))
        {
            error = "marker owner was not the exact declared scene path '" +
                StandaloneScenePath + "'";
            return false;
        }

        try
        {
            var readyMarkers = FindExactSceneTransforms(scene, RuntimeReadyMarkerName);
            var failureMarkers = FindExactSceneTransforms(scene, RuntimeFailureMarkerName);
            var failureWins = ready && failureMarkers.Count != 0;
            var desiredMarkerName = ready && !failureWins
                ? RuntimeReadyMarkerName
                : RuntimeFailureMarkerName;

            // Marker names are the framework-visible contract. Retire every
            // stale or duplicate instance synchronously before publishing one
            // new scene-root marker. Renaming is immediate, unlike Destroy,
            // so the framework can never observe an ambiguous two-marker
            // transition in this exact scene generation.
            var retiredIndex = 0;
            foreach (var stale in readyMarkers.Concat(failureMarkers))
            {
                if (stale == null)
                    continue;
                stale.name = RetiredRuntimeMarkerPrefix +
                    retiredIndex.ToString(CultureInfo.InvariantCulture);
                retiredIndex++;
            }

            var marker = new GameObject(desiredMarkerName);
            SceneManager.MoveGameObjectToScene(marker, scene);
            lifecycleOwnedRuntimeMarkers.Add(marker);
            var finalReadyCount = FindExactSceneTransforms(
                scene,
                RuntimeReadyMarkerName).Count;
            var finalFailureCount = FindExactSceneTransforms(
                scene,
                RuntimeFailureMarkerName).Count;
            var exactTerminalMarker = ready && !failureWins
                ? finalReadyCount == 1 && finalFailureCount == 0
                : finalReadyCount == 0 && finalFailureCount == 1;
            if (!exactTerminalMarker)
            {
                error = "terminal marker verification was ambiguous: ready=" +
                    finalReadyCount + ", failure=" + finalFailureCount;
                return false;
            }
            if (failureWins)
            {
                error = "a pre-existing failure marker won over requested readiness";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.GetType().Name + ": " + ex.Message;
            return false;
        }
    }

    private StandaloneValidationResult ValidateStandaloneWorldContract(
        Scene scene,
        GameObject root)
    {
        try
        {
            return EvaluateStandaloneWorldContract(scene, root);
        }
        catch (Exception ex)
        {
            return StandaloneValidationResult.Failure(
                "world validation threw " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private StandaloneValidationResult EvaluateStandaloneWorldContract(
        Scene scene,
        GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        var activeRenderers = renderers.Where(renderer => renderer != null && renderer.enabled &&
            renderer.gameObject.activeInHierarchy).ToArray();
        var portableShaderRenderers = activeRenderers.Count(renderer =>
        {
            var material = renderer.sharedMaterial;
            var shaderName = material == null || material.shader == null ? string.Empty : material.shader.name;
            return shaderName.Equals("Standard", StringComparison.OrdinalIgnoreCase) ||
                   shaderName.Equals("Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase);
        });
        var shaderCounts = activeRenderers
            .GroupBy(renderer => renderer.sharedMaterial == null || renderer.sharedMaterial.shader == null
                ? "<null>"
                : renderer.sharedMaterial.shader.name)
            .OrderByDescending(group => group.Count())
            .Take(12)
            .Select(group => group.Key + "=" + group.Count());
        var colliders = root.GetComponentsInChildren<Collider>(true)
            .Where(collider => collider != null && collider.enabled &&
                collider.gameObject.activeInHierarchy && !collider.isTrigger)
            .ToArray();
        var terrain = root.GetComponentInChildren<Terrain>(true);
        var allTransforms = root.GetComponentsInChildren<Transform>(true);
        var authoredPveMarkers = GetAuthoredPveMarkers(root);
        var enemyMarkers = authoredPveMarkers
            .Where(marker => marker.name.StartsWith("PVE_EnemySpawn_", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var hvtMarkers = authoredPveMarkers
            .Where(marker => marker.name.StartsWith("PVE_HVTSpawn_", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var enemyMarkerSpacingValid =
            TryValidateOrdinaryEnemyMarkerSpacing(
                enemyMarkers,
                out float postSnapEnemyMinimumPlanarSeparation,
                out string enemyMarkerSpacingFailure);
        var quarantinedPveMarkers = allTransforms
            .Where(marker => marker != null && marker.name.StartsWith("INVALID_OUTSIDE_PLAYABLE_PVE_", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var allPveMarkers = authoredPveMarkers.Concat(quarantinedPveMarkers).ToArray();
        var fullCrownPlayablePines = allTransforms
            .Where(candidate => candidate != null &&
                candidate.name.StartsWith("NATIVE_TREE_", StringComparison.OrdinalIgnoreCase) &&
                (candidate.name.Contains("Pine_var10_LOD0", StringComparison.OrdinalIgnoreCase) ||
                 candidate.name.Contains("Pine_var11_LOD0", StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        var legacyBarePines = allTransforms
            .Where(candidate => candidate != null &&
                (candidate.name.StartsWith("NATIVE_TREE_", StringComparison.OrdinalIgnoreCase) ||
                 candidate.name.StartsWith("NATIVE_PERIMETER_TREE_", StringComparison.OrdinalIgnoreCase)) &&
                candidate.name.Contains("pine_004_", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var invalidFullCrownPines = fullCrownPlayablePines.Count(candidate =>
            !candidate.GetComponentsInChildren<MeshRenderer>(true).Any(renderer =>
                renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy &&
                renderer.sharedMaterials != null && renderer.sharedMaterials.Length == 3 &&
                renderer.GetComponent<MeshFilter>() != null &&
                renderer.GetComponent<MeshFilter>().sharedMesh != null &&
                renderer.GetComponent<MeshFilter>().sharedMesh.subMeshCount == 3));
        var pveMarkersInsidePlayableBounds = terrain == null
            ? 0
            : allPveMarkers.Count(marker => IsInsideForestPlayableBounds(
                marker.position,
                terrain,
                ForestPveMarkerBoundaryClearance));
        var groundedPveMarkers = 0;
        foreach (var marker in allPveMarkers)
        {
            var ray = new Ray(marker.position + Vector3.up * 0.5f, Vector3.down);
            foreach (var collider in colliders)
            {
                if (!collider.Raycast(ray, out _, 1f))
                    continue;
                groundedPveMarkers++;
                break;
            }
        }

        AstarPath.FindAstarPath();
        var astar = AstarPath.active;
        var graphCount = astar == null || astar.graphs == null ? 0 : astar.graphs.Length;
        var pveMarkersOnGraph = astar == null
            ? 0
            : allPveMarkers.Count(marker => astar.IsPointOnNavmesh(marker.position));
        var ownedGraphCount = 0;
        if (astar != null && astar.graphs != null)
        {
            for (var graphIndex = 0; graphIndex < astar.graphs.Length; graphIndex++)
            {
                var residentGraph = astar.graphs[graphIndex];
                if (residentGraph != null && standaloneNavigationGraph != null &&
                    string.Equals(
                        residentGraph.name,
                        standaloneNavigationGraph.name,
                        StringComparison.Ordinal))
                {
                    ownedGraphCount++;
                }
            }
        }
        var terrainCollider = terrain == null
            ? null
            : terrain.GetComponent<TerrainCollider>();
        var rvoActive = standaloneRvoSimulator != null &&
            standaloneRvoSimulator.isActiveAndEnabled;
        var astarServiceSceneHandle = astar == null || astar.gameObject == null
            ? 0
            : (int)astar.gameObject.scene.handle;
        var failures = new List<string>();
        if (!IsExactStandaloneForestScene(scene))
            failures.Add("scenePathMismatch");
        if (root == null || root.scene.handle != scene.handle ||
            !string.Equals(root.name, MapRootName, StringComparison.Ordinal))
        {
            failures.Add("worldRootOwnershipMismatch");
        }
        if (terrain == null || terrain.terrainData == null || terrainCollider == null ||
            terrainCollider.terrainData != terrain.terrainData)
        {
            failures.Add("terrainCollisionMismatch");
        }
        if (activeRenderers.Length < 1000)
            failures.Add("activeRenderers=" + activeRenderers.Length);
        if (portableShaderRenderers != 0)
            failures.Add("portableOrErrorShaders=" + portableShaderRenderers);
        if (colliders.Length == 0)
            failures.Add("activeColliders=0");
        if (enemyMarkers.Length != ForestEnemyMarkerCount)
            failures.Add("enemyMarkers=" + enemyMarkers.Length);
        if (hvtMarkers.Length != ForestHvtMarkerCount)
            failures.Add("hvtMarkers=" + hvtMarkers.Length);
        if (!enemyMarkerSpacingValid)
            failures.Add("enemyMarkerSpacing=" + enemyMarkerSpacingFailure);
        if (quarantinedPveMarkers.Length != 0)
            failures.Add("quarantinedMarkers=" + quarantinedPveMarkers.Length);
        if (pveMarkersInsidePlayableBounds != allPveMarkers.Length)
        {
            failures.Add("markersInBounds=" + pveMarkersInsidePlayableBounds +
                "/" + allPveMarkers.Length);
        }
        if (groundedPveMarkers != allPveMarkers.Length)
            failures.Add("groundedMarkers=" + groundedPveMarkers + "/" + allPveMarkers.Length);
        if (fullCrownPlayablePines.Length != 36)
            failures.Add("fullCrownPines=" + fullCrownPlayablePines.Length);
        if (invalidFullCrownPines != 0)
            failures.Add("invalidFullCrownPines=" + invalidFullCrownPines);
        if (legacyBarePines.Length != 0)
            failures.Add("legacyBarePines=" + legacyBarePines.Length);
        if (standaloneNavigationGraph == null || ownedGraphCount != 1)
            failures.Add("ownedAstarGraphs=" + ownedGraphCount);
        if (!rvoActive)
            failures.Add("rvoInactive");
        if (pveMarkersOnGraph != allPveMarkers.Length)
            failures.Add("markersOnGraph=" + pveMarkersOnGraph + "/" + allPveMarkers.Length);
        var valid = failures.Count == 0;
        var message = "Forest package world contract: valid=" + valid +
                      ", scene=" + scene.path +
                      ", transforms=" + root.GetComponentsInChildren<Transform>(true).Length +
                      ", renderers=" + renderers.Length +
                      ", activeRenderers=" + activeRenderers.Length +
                      ", portableOrErrorShaderRenderers=" + portableShaderRenderers +
                      ", activeColliders=" + colliders.Length +
                      ", groundedPveMarkers=" + groundedPveMarkers + "/" + allPveMarkers.Length +
                      ", pveMarkersInsidePlayableBounds=" + pveMarkersInsidePlayableBounds + "/" + allPveMarkers.Length +
                      ", enemyMarkers=" + enemyMarkers.Length +
                      ", postSnapEnemyMinimumPlanarSeparation=" +
                          postSnapEnemyMinimumPlanarSeparation.ToString("F3", CultureInfo.InvariantCulture) + "m" +
                      ", hvtMarkers=" + hvtMarkers.Length +
                      ", quarantinedPveMarkers=" + quarantinedPveMarkers.Length +
                      ", fullCrownPlayablePines=" + fullCrownPlayablePines.Length +
                      ", invalidFullCrownPines=" + invalidFullCrownPines +
                      ", legacyBarePines=" + legacyBarePines.Length +
                      ", astarGraphs=" + graphCount +
                      ", ownedAstarGraphs=" + ownedGraphCount +
                      ", astarServiceSceneHandle=" + astarServiceSceneHandle +
                      ", rvoActive=" + rvoActive +
                      ", pveMarkersOnGraph=" + pveMarkersOnGraph + "/" + allPveMarkers.Length +
                      ", shaders=[" + string.Join(",", shaderCounts) + "]" +
                      (failures.Count == 0
                          ? "."
                          : ", failures=[" + string.Join(",", failures) + "].");
        if (valid)
            log?.LogInfo(message);
        else
            log?.LogError(message);
        if (allPveMarkers.Length > 0 && pveMarkersOnGraph != allPveMarkers.Length)
            log?.LogError("Forest PVE navigation contract is incomplete: authored enemy/HVT markers are grounded by physics but are not covered by a resident A* graph.");
        if (allPveMarkers.Length > 0 && pveMarkersInsidePlayableBounds != allPveMarkers.Length)
            log?.LogError("Forest PVE containment contract failed: one or more enemy/HVT markers are outside the bullet-blocking playable wall clearance and were quarantined from the generic operation adapter.");
        if (!valid)
        {
            return StandaloneValidationResult.Failure(
                "world validation failed [" + string.Join(",", failures) + "]");
        }
        return StandaloneValidationResult.Success(
            "renderers=" + activeRenderers.Length +
            ", colliders=" + colliders.Length +
            ", markersOnGraph=" + pveMarkersOnGraph + "/" + allPveMarkers.Length +
            ", postSnapEnemyMinimumPlanarSeparation=" +
                postSnapEnemyMinimumPlanarSeparation.ToString("F3", CultureInfo.InvariantCulture) + "m" +
            ", inactiveMarkersIncluded=true");
    }

    private static bool IsInsideForestPlayableBounds(
        Vector3 worldPosition,
        Terrain terrain,
        float clearance)
    {
        if (terrain == null)
            return false;
        var terrainOrigin = terrain.transform.position;
        var localX = worldPosition.x - terrainOrigin.x + ForestTerrainMinimumX;
        var localZ = worldPosition.z - terrainOrigin.z + ForestTerrainMinimumZ;
        return localX >= ForestPlayableMinimumX + clearance &&
               localX <= ForestPlayableMaximumX - clearance &&
               localZ >= ForestPlayableMinimumZ + clearance &&
               localZ <= ForestPlayableMaximumZ - clearance;
    }

    private void OnActiveSceneChanged(Scene previous, Scene current)
    {
        log?.LogInfo($"Active scene changed: previous={previous.name} ({previous.buildIndex}), current={current.name} ({current.buildIndex}).");
        if (IsForestTemplateScene(current) && ShouldUseForestForCurrentOperation())
            PrimeOfficeSpawnAnchorsBeforeMapLoad(current);
        ObserveActiveScene();
    }

    private void PrepareGameModeSpawnPath(string source, Scene preferredScene)
    {
        if (IsFrameworkOwnedStandaloneGeneration())
            return;
        // This method is called from the game's own scene and game-mode spawn
        // methods. It intentionally performs no scene load, no operation
        // launch, and no network-object creation. Its sole job is to ensure
        // OPERATOR is about to read grounded forest markers rather than the
        // PVP Office template's cached Y=100 transforms.
        var template = preferredScene.IsValid() && preferredScene.isLoaded
            ? preferredScene
            : FindLoadedTemplateScene();
        if (!IsForestTemplateScene(template))
            return;
        if (!ShouldUseForestForCurrentOperation())
            return;

        PrimeOfficeSpawnAnchorsBeforeMapLoad(template);
        var handoffNumber = ++gameModeSpawnHandoffCount;
        if (mapRoot == null && IsStandaloneForestScene(template))
        {
            mapRoot = template.GetRootGameObjects().FirstOrDefault(root =>
                root != null && string.Equals(root.name, MapRootName, StringComparison.Ordinal));
            if (mapRoot != null)
                mapDestinationScene = template;
        }
        var forestReady = mapRoot != null &&
                          mapDestinationScene.IsValid() && mapDestinationScene.isLoaded &&
                          mapDestinationScene.handle == template.handle &&
                          HasReadyStandaloneTerrain(mapRoot.transform);
        if (!forestReady)
        {
            if (handoffNumber <= 8)
            {
                log?.LogInfo(
                    "Game-mode spawn handoff prepared pre-map Office anchors: source=" + source +
                    ", anchors=" + preMapOfficeSpawnAnchorCount + ".");
            }
            return;
        }

        // The map is now present. Transfer the live game-mode inputs again at
        // the exact spawn phase so a late PvpGameode/FFA list refresh cannot
        // restore Office-space positions between the original scene callback
        // and the avatar creation coroutine.
        TransferSpawns(template, mapRoot.transform, logResult: false);
        spawnSafetyFramesRemaining = Math.Max(spawnSafetyFramesRemaining, SpawnSafetyFrameWindow);
        var grounded = GroundAirbornePlayerControllers(mapRoot.transform);
        if (handoffNumber <= 12 || grounded > 0)
        {
            log?.LogInfo(
                "Game-mode spawn handoff applied: source=" + source +
                ", anchors=" + preMapOfficeSpawnAnchorCount +
                ", groundedExistingPlayers=" + grounded +
                ", mapReady=true.");
        }
    }

    private bool AllowInfiltrationServerAllPlayersLoadedInstance()
    {
        if (IsFrameworkOwnedStandaloneGeneration())
            return true;
        if (releasingForestPveAllPlayersLoaded)
            return true;
        if (!ShouldUseForestForCurrentOperation() || !IsPveModeEnabled())
            return true;

        var template = FindLoadedTemplateScene();
        if (!IsForestTemplateScene(template))
            return true;

        if (!forestGameplayReady || mapRoot == null)
        {
            if (!deferredForestPveAllPlayersLoaded)
            {
                deferredForestPveAllPlayersLoaded = true;
                log?.LogInfo(
                    "Forest PvE deferred InfiltrationManager.Server_AllPlayersLoaded until the replacement terrain and RaidManager points are ready.");
            }
            return false;
        }

        PrepareNativeRaidManagerForForest(mapRoot.transform, requestSpawn: false);
        return true;
    }

    private bool AllowNativeRaidSpawnInstance()
    {
        if (IsFrameworkOwnedStandaloneGeneration())
            return true;
        if (!ShouldUseForestForCurrentOperation() || !IsPveModeEnabled())
            return true;
        if (nativeRaidForestSpawnInvocation)
            return true;

        suppressedNativeRaidSpawnCalls++;
        if (suppressedNativeRaidSpawnCalls <= 6)
        {
            log?.LogInfo(
                "Forest PvE suppressed a Georgia RaidManager population call until the grounded north-Forest points are released; call=" +
                suppressedNativeRaidSpawnCalls + ".");
        }
        return false;
    }

    private void ReleaseDeferredForestPveAllPlayersLoaded()
    {
        if (!deferredForestPveAllPlayersLoaded || releasingForestPveAllPlayersLoaded ||
            !forestGameplayReady || mapRoot == null)
        {
            return;
        }

        var infiltrationType = ResolveLoadedTypeByExactName("InfiltrationManager");
        var infiltration = infiltrationType == null
            ? null
            : ReadReflectedMember(infiltrationType, null, "instance");
        var allPlayersLoaded = infiltrationType == null
            ? null
            : AccessTools.Method(infiltrationType, "Server_AllPlayersLoaded", Type.EmptyTypes);
        if (infiltration == null || allPlayersLoaded == null)
        {
            log?.LogWarning(
                "Forest PvE could not release the deferred all-loaded transition because the live InfiltrationManager instance was unavailable.");
            return;
        }

        try
        {
            if (!PrepareNativeRaidManagerForForest(mapRoot.transform, requestSpawn: false))
                return;
            releasingForestPveAllPlayersLoaded = true;
            deferredForestPveAllPlayersLoaded = false;
            allPlayersLoaded.Invoke(infiltration, null);
            log?.LogInfo(
                "Forest PvE released the deferred native all-loaded transition after the replacement world and RaidManager points were ready.");
        }
        catch (Exception ex)
        {
            deferredForestPveAllPlayersLoaded = true;
            log?.LogError(
                "Forest PvE failed to release InfiltrationManager.Server_AllPlayersLoaded: " +
                ex.GetType().Name + ": " + ex.Message);
        }
        finally
        {
            releasingForestPveAllPlayersLoaded = false;
        }
    }

    private void GroundLateNetworkPlayerObjectInstance(object networkOwner)
    {
        if (networkOwner == null || !IsOwnedNetworkPlayerObject(networkOwner))
            return;

        // PlayerMaster.SetPlayerSpawnedObject receives a PlayerMaster. Its
        // PlayerSpawnedObject points at the same PlayerNetworking root whose
        // OnStartClient hook also reaches this method. Resolve that explicit
        // handoff first; fall back to the supplied object only for the
        // PlayerNetworking hook.
        var playerObject = ReadReflectedMember(networkOwner.GetType(), networkOwner, "PlayerSpawnedObject") ?? networkOwner;
        var playerRoot = ExtractGameObject(playerObject);
        if (playerRoot == null || !playerRoot.activeInHierarchy)
            return;

        var template = FindLoadedTemplateScene();
        if (!IsForestTemplateScene(template))
            return;
        if (!ShouldUseForestForCurrentOperation())
            return;

        var standaloneTemplate = IsStandaloneForestScene(template);
        var forestReady = applied && mapRoot != null &&
                          mapDestinationScene.IsValid() && mapDestinationScene.isLoaded &&
                          mapDestinationScene.handle == template.handle &&
                          HasReadyStandaloneTerrain(mapRoot.transform);
        Vector3 target;
        Quaternion rotation;
        Transform marker = null;
        if (!forestReady)
        {
            // A standalone package scene owns its final terrain and spawn
            // markers. Never move its player to the donor Office fallback
            // while the package scene is still publishing TerrainData. The
            // bounded post-readiness rescue below will ground the owned root
            // after the exact Terrain/TerrainCollider pair is coherent.
            if (standaloneTemplate)
                return;
            PrimeOfficeSpawnAnchorsBeforeMapLoad(template);
            GetPreMapFfaSpawnPose(PreMapFallbackFfaSpawnIndex, out target, out rotation);
        }
        else
        {
            var candidates = CollectSpawnSafetyMarkers(mapRoot.transform);
            marker = FindClosestSpawnMarker(candidates, playerRoot.transform.position, null);
            if (marker == null)
                return;
            target = GetGroundedSpawnPosition(mapRoot.transform, marker);
            rotation = marker.rotation;
            spawnSafetyFramesRemaining = Math.Max(spawnSafetyFramesRemaining, SpawnSafetyFrameWindow);
        }

        var current = playerRoot.transform.position;
        // A normal grounded owner can enter both postfixed methods. Move only
        // a root which is materially above or below the chosen Forest marker;
        // the PvE donor's stock infiltration can otherwise leave the local
        // player beneath its terrain before the replacement handoff.
        if (current.y >= target.y - 1.5f && current.y <= target.y + 8f)
            return;

        try
        {
            playerRoot.transform.SetPositionAndRotation(target, rotation);
            ClearPlayerFallVelocity(playerRoot.transform);
            Physics.SyncTransforms();
            var smoothSyncTeleports = NotifySmoothSyncOwnedTeleport(playerRoot.transform);
            BeginSpawnGroundHold(playerRoot.transform, target, rotation);
            log?.LogInfo(
                "Late network-player spawn guard moved owned root from=" + current +
                ", to=" + target +
                ", marker=" + (marker == null ? "pre-map fallback" : marker.name) +
                ", forestReady=" + forestReady +
                ", smoothSyncTeleports=" + smoothSyncTeleports + ".");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Late network-player spawn guard could not ground the owned root: " + ex.Message);
        }
    }

    private static bool IsOwnedNetworkPlayerObject(object candidate)
    {
        // Mirror.NetworkBehaviour exposes `isOwned` in the installed build;
        // keep `hasAuthority` as a compatibility fallback for an older
        // generated wrapper. A missing/false flag must never move a remote
        // player or bot.
        var type = candidate.GetType();
        foreach (var memberName in new[] { "isOwned", "hasAuthority" })
        {
            var value = ReadReflectedMember(type, candidate, memberName);
            if (value is bool owned)
                return owned;
        }
        return false;
    }

    private static bool IsForestTemplateScene(Scene scene)
    {
        return scene.IsValid() &&
               (scene.buildIndex == PvpTemplateSceneIndex ||
                scene.buildIndex == PveTemplateSceneIndex ||
                scene.name.Equals(ModdedForestPveSceneName, StringComparison.OrdinalIgnoreCase) ||
                scene.name.Contains("PVP_Office", StringComparison.OrdinalIgnoreCase) ||
                (scene.name.Contains("PVP", StringComparison.OrdinalIgnoreCase) &&
                 scene.name.Contains("Office", StringComparison.OrdinalIgnoreCase)));
    }

    private static bool IsForestHostOperationSceneName(string sceneName)
    {
        return !string.IsNullOrWhiteSpace(sceneName) &&
               (sceneName.Equals(ModdedForestPveSceneName, StringComparison.OrdinalIgnoreCase) ||
                sceneName.Equals(ModdedForestSceneName, StringComparison.OrdinalIgnoreCase) ||
                (sceneName.Contains("PVP", StringComparison.OrdinalIgnoreCase) &&
                 sceneName.Contains("Office", StringComparison.OrdinalIgnoreCase)));
    }

    private void PrimeOfficeSpawnAnchorsBeforeMapLoad(Scene scene)
    {
        if (!IsForestTemplateScene(scene) || preMapOfficeSpawnAnchorsPrimed)
            return;

        try
        {
            var supportPositions = CollectPreMapSpawnPositions();
            EnsurePreMapSpawnSupport(scene, supportPositions);

            var moved = 0;
            moved += PrimeOfficeTeamSpawnAnchors(scene, "Team 1 Spawns", cluster: 0);
            moved += PrimeOfficeTeamSpawnAnchors(scene, "Team 2 Spawns", cluster: 2);
            moved += PrimeOfficeFfaSpawnAnchors(scene);
            if (moved <= 0)
                return;

            Physics.SyncTransforms();
            preMapOfficeSpawnAnchorsPrimed = true;
            preMapOfficeSpawnAnchorCount = moved;
            log?.LogInfo(
                "Pre-map spawn handoff primed " + moved +
                " Office anchors onto grounded forest coordinates; temporary invisible support pads=" +
                supportPositions.Count + ".");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Pre-map Office spawn handoff could not prime: " + ex.Message);
        }
    }

    private static List<Vector3> CollectPreMapSpawnPositions()
    {
        var positions = new List<Vector3>(44);
        for (var cluster = 0; cluster < 4; cluster++)
        {
            for (var slot = 0; slot < 5; slot++)
            {
                GetPreMapTeamSpawnPose(cluster, slot, out var position, out _);
                positions.Add(position);
            }
        }

        for (var ordinal = 0; ordinal < OfficeFfaSpawnCount; ordinal++)
        {
            GetPreMapFfaSpawnPoseFromOrdinal(ordinal, out var position, out _);
            positions.Add(position);
        }
        return positions;
    }

    private void EnsurePreMapSpawnSupport(Scene scene, List<Vector3> supportPositions)
    {
        if (preMapSpawnSupportRoot != null)
            return;

        preMapSpawnSupportRoot = new GameObject("MOD_PreMapSpawnSupport");
        SceneManager.MoveGameObjectToScene(preMapSpawnSupportRoot, scene);
        for (var i = 0; i < supportPositions.Count; i++)
        {
            var pad = new GameObject("MOD_PreMapSpawnPad_" + i.ToString("00"));
            pad.transform.SetParent(preMapSpawnSupportRoot.transform, false);
            pad.transform.position = supportPositions[i];
            var collider = pad.AddComponent<BoxCollider>();
            // The top face is 3 cm below the authored marker. This matches the
            // final terrain clearance without putting a controller in the air.
            collider.center = new Vector3(0f, -0.15f, 0f);
            collider.size = new Vector3(5.6f, 0.24f, 5.6f);
        }
    }

    private void ReleasePreMapSpawnSupport()
    {
        if (preMapSpawnSupportRoot != null)
            UnityEngine.Object.Destroy(preMapSpawnSupportRoot);
        preMapSpawnSupportRoot = null;
    }

    private static int PrimeOfficeTeamSpawnAnchors(Scene scene, string rootName, int cluster)
    {
        var template = FindTransform(scene, rootName);
        if (template == null)
            return 0;

        var destinations = new List<Transform>(10);
        foreach (var child in template.GetComponentsInChildren<Transform>(true))
        {
            if (child.parent == template && child.name.StartsWith("Spawn Point", StringComparison.OrdinalIgnoreCase))
                destinations.Add(child);
        }
        destinations.Sort((a, b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));

        var moved = 0;
        for (var i = 0; i < destinations.Count && i < 10; i++)
        {
            // The Office has one ten-slot list per team. The first five map to
            // the primary cluster and the next five to its backup cluster.
            GetPreMapTeamSpawnPose(cluster + (i < 5 ? 0 : 1), i % 5, out var position, out var rotation);
            destinations[i].SetPositionAndRotation(position, rotation);
            moved++;
        }
        return moved;
    }

    private static int PrimeOfficeFfaSpawnAnchors(Scene scene)
    {
        var template = FindTransform(scene, "FFA GAME MODE");
        if (template == null)
            return 0;

        var moved = 0;
        foreach (var child in template.GetComponentsInChildren<Transform>(true))
        {
            if (child.parent != template)
                continue;
            var ordinal = GetPreMapFfaOrdinal(GetFfaSpawnIndex(child.name));
            if (ordinal < 0)
                continue;
            GetPreMapFfaSpawnPoseFromOrdinal(ordinal, out var position, out var rotation);
            child.SetPositionAndRotation(position, rotation);
            moved++;
        }
        return moved;
    }

    private static int GetPreMapFfaOrdinal(int spawnIndex)
    {
        if (spawnIndex >= 0 && spawnIndex <= 19)
            return spawnIndex;
        return spawnIndex >= 22 && spawnIndex <= 25 ? spawnIndex - 2 : -1;
    }

    private static void GetPreMapTeamSpawnPose(int cluster, int slot, out Vector3 position, out Quaternion rotation)
    {
        var baseX = 0f;
        var baseZ = 7f;
        var yaw = 0f;
        switch (cluster)
        {
            case 1:
                baseX = -7f;
                baseZ = 12f;
                yaw = 8f;
                break;
            case 2:
                baseZ = ForestPlayableLength - 7f;
                yaw = 180f;
                break;
            case 3:
                baseX = 7f;
                baseZ = ForestPlayableLength - 12f;
                yaw = 188f;
                break;
        }

        var offset = slot switch
        {
            1 => new Vector2(-2.6f, 1.2f),
            2 => new Vector2(2.6f, 1.2f),
            3 => new Vector2(-1.8f, -1.6f),
            4 => new Vector2(1.8f, -1.6f),
            _ => Vector2.zero
        };
        var x = baseX + offset.x;
        var z = baseZ + offset.y;
        position = new Vector3(x, PreMapForestHeightAt(x, z) + PreMapSpawnClearance, z);
        rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private static void GetPreMapFfaSpawnPose(int spawnIndex, out Vector3 position, out Quaternion rotation)
    {
        var ordinal = GetPreMapFfaOrdinal(spawnIndex);
        if (ordinal < 0)
            ordinal = GetPreMapFfaOrdinal(PreMapFallbackFfaSpawnIndex);
        GetPreMapFfaSpawnPoseFromOrdinal(ordinal, out position, out rotation);
    }

    private static void GetPreMapFfaSpawnPoseFromOrdinal(int ordinal, out Vector3 position, out Quaternion rotation)
    {
        ordinal = Mathf.Clamp(ordinal, 0, OfficeFfaSpawnCount - 1);
        var row = ordinal / 2;
        var z = Mathf.Lerp(6f, ForestPlayableLength - 6f, row / 11f);
        var laneCenter = PreMapLaneCenterAt(z);
        var x = laneCenter + (ordinal % 2 == 0 ? -2.1f : 2.1f);
        position = new Vector3(x, PreMapForestHeightAt(x, z) + PreMapSpawnClearance, z);
        rotation = Quaternion.Euler(0f, ordinal % 2 == 0 ? 0f : 180f, 0f);
    }

    private static float PreMapLaneCenterAt(float z)
    {
        return 2.4f * Mathf.Sin(z * 0.11f) + 0.9f * Mathf.Sin(z * 0.24f);
    }

    private static float PreMapForestHeightAt(float x, float z)
    {
        var rolling =
            Mathf.Sin(z * 0.14f + x * 0.08f) * 0.72f +
            Mathf.Sin(x * 0.31f - z * 0.075f) * 0.42f +
            Mathf.Cos(z * 0.23f) * 0.24f;
        var hills =
            PreMapGaussian(x + 8f, z - 23f, 8f, 13f) * 3.2f +
            PreMapGaussian(x - 7f, z - 47f, 9f, 16f) * 3.8f +
            PreMapGaussian(x + 9f, z - 72f, 8f, 14f) * 3.3f;
        var edge = Mathf.Clamp01((Mathf.Abs(x) - 13f) / 4f);
        var height = rolling + hills + edge * edge * 0.85f;
        var laneFlatten = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.8f, 8f, Mathf.Abs(x - PreMapLaneCenterAt(z))));
        height = Mathf.Lerp(height, height * 0.22f, laneFlatten);
        var spawnFlatten = Mathf.Max(
            1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 14f, z)),
            1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 14f, ForestPlayableLength - z)));
        return Mathf.Clamp(Mathf.Lerp(height, 0f, spawnFlatten * 0.95f), -0.8f, 6.5f);
    }

    private static float PreMapGaussian(float x, float z, float radiusX, float radiusZ)
    {
        return Mathf.Exp(-((x * x) / (radiusX * radiusX) + (z * z) / (radiusZ * radiusZ)) * 2.1f);
    }

    private void ApplyMap(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded)
        {
            log?.LogWarning("Forest map apply skipped because the target scene is invalid or unloaded.");
            return;
        }
        applied = true;
        mapLoadInProgress = true;
        mapDestinationScene = scene;
        log.LogInfo($"Forest map target scene: name={scene.name}, index={scene.buildIndex}, handle={scene.handle}.");
        if (!File.Exists(BundlePath))
        {
            log.LogError("Forest bundle is missing: " + BundlePath);
            applied = false;
            mapLoadInProgress = false;
            return;
        }

        if (TryAdoptForestPrefabPrefetch())
        {
            // When operation preparation finished the request early, consume
            // it now that the real PVP Office destination exists. Polling is
            // still non-blocking if deserialization is not complete yet.
            PollMapLoad();
            return;
        }

        // Unity 6's managed AssetBundle wrapper loses the path at the ABI
        // boundary.  Invoke the generated native MethodInfo instead, then read
        // AssetBundleCreateRequest.assetBundle to force its synchronous
        // completion.  This follows the runtime path documented by the updated
        // Operator toolkit and is intentionally run after scene activation.
        {
            bundle = NativeAssetBundleLoader.LoadFromFile(BundlePath, out var syncDiagnostic);
            log.LogInfo("Forest raw bundle load: " +
                        (string.IsNullOrWhiteSpace(syncDiagnostic) ? "native MethodInfo path" : syncDiagnostic));
            if (bundle == null)
            {
                log.LogError("Forest raw AssetBundle load failed: " + syncDiagnostic);
                FailMapLoad();
                return;
            }

            var syncPrefabName = FindForestPrefabName(bundle);
            if (syncPrefabName == null)
            {
                log.LogError("Forest bundle has no UkrainianForestMap prefab.");
                FailMapLoad();
                return;
            }

            // A private force-scene launch has no normal operation/network
            // lifetime and tears PVP Office down immediately after activation.
            // Keep the established synchronous probe only for that visual test;
            // user-facing scene loads always use the non-blocking request below.
            if (forcedSceneIndex >= 0)
            {
                var testPrefab = NativeAssetBundleLoader.LoadGameObject(bundle, syncPrefabName, out var testDiagnostic);
                log.LogInfo("Private force-scene prefab probe: " +
                            (string.IsNullOrWhiteSpace(testDiagnostic) ? "completed" : testDiagnostic));
                if (testPrefab == null)
                {
                    log.LogError("Private force-scene prefab probe failed: " + testDiagnostic);
                    FailMapLoad();
                    return;
                }
                ApplyLoadedPrefab(testPrefab);
                return;
            }

            // Start the generated async asset request, but do not read
            // AssetBundleRequest.asset until it reports isDone.  Accessing the
            // property immediately is the path that leaves normal PVP scene
            // activation stuck after the bundle itself has opened.
            prefabLoadRequest = NativeAssetBundleLoader.LoadGameObjectAsync(bundle, syncPrefabName, out var prefabDiagnostic);
            log.LogInfo("Forest prefab load started: " +
                        (string.IsNullOrWhiteSpace(prefabDiagnostic) ? "native async path" : prefabDiagnostic));
            if (prefabLoadRequest == null)
            {
                log.LogError("Forest prefab load could not start: " + prefabDiagnostic);
                FailMapLoad();
                return;
            }
            prefabLoadStartedAt = Time.realtimeSinceStartup;
            prefabLoadStallLogged = false;
            return;
        }
    }

    private void PollMapLoad()
    {
        if (!mapLoadInProgress)
            return;

        if (bundleLoadRequest != null)
        {
            if (!bundleLoadRequest.isDone)
                return;
            bundle = bundleLoadRequest.assetBundle;
            bundleLoadRequest = null;
            if (bundle == null)
            {
                log.LogError("Forest AssetBundle request completed with a null bundle.");
                FailMapLoad();
                return;
            }
            log.LogInfo("Forest bundle request completed.");

            var prefabName = FindForestPrefabName(bundle);
            if (prefabName == null)
            {
                log.LogError("Forest bundle has no UkrainianForestMap prefab.");
                FailMapLoad();
                return;
            }

            prefabLoadRequest = NativeAssetBundleLoader.LoadGameObjectAsync(bundle, prefabName, out var assetDiagnostic);
            log.LogInfo("Forest prefab load started: " + (string.IsNullOrWhiteSpace(assetDiagnostic) ? "native async path" : assetDiagnostic));
            if (prefabLoadRequest == null)
            {
                log.LogError("Forest prefab load could not start: " + assetDiagnostic);
                FailMapLoad();
                return;
            }
            return;
        }

        if (prefabLoadRequest == null)
            return;

        if (!prefabLoadRequest.isDone)
        {
            var elapsed = prefabLoadStartedAt < 0f
                ? 0f
                : Math.Max(0f, Time.realtimeSinceStartup - prefabLoadStartedAt);
            if (!prefabLoadStallLogged && elapsed >= 5f)
            {
                prefabLoadStallLogged = true;
                log.LogWarning($"Forest prefab request is still pending after {elapsed:F1}s; leaving Operator's scene activation unblocked while it completes.");
            }
            if (elapsed >= PrefabLoadTimeoutSeconds)
            {
                log.LogError($"Forest prefab request exceeded the {PrefabLoadTimeoutSeconds:F0}s safety timeout; retaining the stock PVP Office scene.");
                FailMapLoad();
            }
            return;
        }

        var asset = prefabLoadRequest.asset;
        prefabLoadRequest = null;
        prefabLoadStartedAt = -1f;
        prefabLoadStallLogged = false;
        if (asset == null)
        {
            log.LogError("Forest prefab request completed with a null asset.");
            FailMapLoad();
            return;
        }

        var assetPointer = IL2CPP.Il2CppObjectBaseToPtr(asset);
        if (assetPointer == IntPtr.Zero)
        {
            log.LogError("Forest prefab request returned an object with a null native pointer.");
            FailMapLoad();
            return;
        }

        var prefab = new GameObject(assetPointer);
        ApplyLoadedPrefab(prefab);
    }

    private void ObserveOperationPrefabPrefetch()
    {
        if (forcedSceneIndex >= 0 || applied || mapLoadInProgress ||
            Time.frameCount < operationPrefetchNextProbeFrame)
        {
            return;
        }

        // This is deliberately a passive, low-frequency read of the field
        // OPERATOR publishes after selecting an operation. The former
        // StartOperation/CMD/Debug Harmony prefixes produced a native
        // UnityPlayer access violation during menu startup, so no method is
        // patched here.
        operationPrefetchNextProbeFrame = Time.frameCount + OperationPrefetchPollFrameInterval;
        if (!operationPrefetchOperationsTypeResolved)
        {
            operationPrefetchOperationsTypeResolved = true;
            operationPrefetchOperationsType = AccessTools.TypeByName("OperationsManager");
        }
        var operationsType = operationPrefetchOperationsType;
        if (operationsType == null)
            return;

        var singleton = ReadReflectedMember(operationsType, null, "singleton");
        if (singleton == null)
            return;
        var sceneValue = ReadReflectedMember(singleton.GetType(), singleton, "currentScene");
        var sceneName = sceneValue as string ?? sceneValue?.ToString();
        if (string.Equals(sceneName, operationPrefetchLastSceneName, StringComparison.OrdinalIgnoreCase))
            return;
        operationPrefetchLastSceneName = sceneName;
        if (IsForestHostOperationSceneName(sceneName) && ShouldUseForestForCurrentOperation())
            QueueForestPrefabPrefetch(sceneName, "OperationsManager.currentScene poll");
    }

    private void QueueForestPrefabPrefetch(string sceneName, string source)
    {
        if (forcedSceneIndex >= 0 ||
            !IsForestHostOperationSceneName(sceneName) ||
            !ShouldUseForestForCurrentOperation() ||
            applied || mapLoadInProgress ||
            forestPrefabPrefetchQueued ||
            forestPrefabPrefetchRequest != null ||
            forestPrefabPrefetchBundle != null)
        {
            return;
        }

        forestPrefabPrefetchQueued = true;
        forestPrefabPrefetchSource = source;
        log?.LogInfo("Forest prefab prefetch queued: source=" + source + ", scene=" + sceneName + ".");
    }

    private void ProcessForestPrefabPrefetch()
    {
        if (forestPrefabPrefetchQueued)
        {
            forestPrefabPrefetchQueued = false;
            if (applied || mapLoadInProgress ||
                forestPrefabPrefetchRequest != null || forestPrefabPrefetchBundle != null)
            {
                return;
            }

            if (!File.Exists(BundlePath))
            {
                log?.LogWarning("Forest prefab prefetch skipped because the bundle is missing: " + BundlePath);
                forestPrefabPrefetchSource = null;
                return;
            }

            var preloadBundle = NativeAssetBundleLoader.LoadFromFile(BundlePath, out var bundleDiagnostic);
            if (preloadBundle == null)
            {
                log?.LogWarning("Forest prefab prefetch could not open the bundle: " + bundleDiagnostic);
                forestPrefabPrefetchSource = null;
                return;
            }

            var prefabName = FindForestPrefabName(preloadBundle);
            if (prefabName == null)
            {
                log?.LogWarning("Forest prefab prefetch found no UkrainianForestMap prefab.");
                try { preloadBundle.Unload(false); }
                catch (Exception ex) { log?.LogWarning("Forest prefetch bundle unload warning: " + ex.Message); }
                forestPrefabPrefetchSource = null;
                return;
            }

            var request = NativeAssetBundleLoader.LoadGameObjectAsync(preloadBundle, prefabName, out var assetDiagnostic);
            if (request == null)
            {
                log?.LogWarning("Forest prefab prefetch could not start: " + assetDiagnostic);
                try { preloadBundle.Unload(false); }
                catch (Exception ex) { log?.LogWarning("Forest prefetch bundle unload warning: " + ex.Message); }
                forestPrefabPrefetchSource = null;
                return;
            }

            forestPrefabPrefetchBundle = preloadBundle;
            forestPrefabPrefetchRequest = request;
            forestPrefabPrefetchStartedAt = Time.realtimeSinceStartup;
            forestPrefabPrefetchStallLogged = false;
            forestPrefabPrefetchReadyLogged = false;
            log?.LogInfo("Forest prefab prefetch started: source=" +
                         (string.IsNullOrWhiteSpace(forestPrefabPrefetchSource) ? "unknown" : forestPrefabPrefetchSource) +
                         ", " +
                         (string.IsNullOrWhiteSpace(assetDiagnostic) ? "native async path" : assetDiagnostic) + ".");
        }

        if (forestPrefabPrefetchRequest == null)
            return;

        var elapsed = forestPrefabPrefetchStartedAt < 0f
            ? 0f
            : Math.Max(0f, Time.realtimeSinceStartup - forestPrefabPrefetchStartedAt);
        if (!forestPrefabPrefetchRequest.isDone)
        {
            if (!forestPrefabPrefetchStallLogged && elapsed >= 5f)
            {
                forestPrefabPrefetchStallLogged = true;
                log?.LogInfo($"Forest prefab prefetch is still pending after {elapsed:F1}s; PVP Office activation remains independent.");
            }
            if (elapsed >= PrefabLoadTimeoutSeconds)
            {
                log?.LogWarning($"Forest prefab prefetch exceeded the {PrefabLoadTimeoutSeconds:F0}s safety timeout; a later PVP Office load may retry normally.");
                CancelForestPrefabPrefetch("prefetch safety timeout");
            }
            return;
        }

        if (!forestPrefabPrefetchReadyLogged)
        {
            forestPrefabPrefetchReadyLogged = true;
            log?.LogInfo($"Forest prefab prefetch ready after {elapsed:F1}s; awaiting PVP Office.");
        }
    }

    private bool TryAdoptForestPrefabPrefetch()
    {
        if (forestPrefabPrefetchBundle == null || forestPrefabPrefetchRequest == null)
            return false;

        var elapsed = forestPrefabPrefetchStartedAt < 0f
            ? 0f
            : Math.Max(0f, Time.realtimeSinceStartup - forestPrefabPrefetchStartedAt);
        var source = string.IsNullOrWhiteSpace(forestPrefabPrefetchSource)
            ? "unknown"
            : forestPrefabPrefetchSource;
        bundle = forestPrefabPrefetchBundle;
        prefabLoadRequest = forestPrefabPrefetchRequest;
        forestPrefabPrefetchBundle = null;
        forestPrefabPrefetchRequest = null;
        forestPrefabPrefetchQueued = false;
        forestPrefabPrefetchSource = null;
        forestPrefabPrefetchStartedAt = -1f;
        forestPrefabPrefetchStallLogged = false;
        forestPrefabPrefetchReadyLogged = false;
        // The request may have spent much of the operation preparation in
        // flight. Give its final PVP-side wait the normal safety window.
        prefabLoadStartedAt = Time.realtimeSinceStartup;
        prefabLoadStallLogged = false;
        log?.LogInfo($"Forest prefab prefetch adopted by PVP Office: source={source}, elapsed={elapsed:F1}s, done={prefabLoadRequest.isDone}.");
        return true;
    }

    private void CancelForestPrefabPrefetch(string reason)
    {
        var prefetchBundle = forestPrefabPrefetchBundle;
        var hadPrefetch = forestPrefabPrefetchQueued ||
                          forestPrefabPrefetchRequest != null ||
                          prefetchBundle != null;
        forestPrefabPrefetchQueued = false;
        forestPrefabPrefetchRequest = null;
        forestPrefabPrefetchBundle = null;
        forestPrefabPrefetchSource = null;
        forestPrefabPrefetchStartedAt = -1f;
        forestPrefabPrefetchStallLogged = false;
        forestPrefabPrefetchReadyLogged = false;
        if (prefetchBundle != null)
        {
            try { prefetchBundle.Unload(false); }
            catch (Exception ex) { log?.LogWarning("Forest prefetch bundle unload warning: " + ex.Message); }
        }
        if (hadPrefetch)
            log?.LogInfo("Forest prefab prefetch cancelled: " + reason + ".");
    }

    private string FindForestPrefabName(AssetBundle sourceBundle)
    {
        if (sourceBundle == null)
            return null;
        // The bundle validator asserts this exact, normalized Unity asset name.
        // Avoid GetAllAssetNames during a live scene activation: it adds another
        // native traversal to the critical loading path for no useful discovery.
        return ForestPrefabAssetName;
    }

    private void ApplyLoadedPrefab(GameObject prefab)
    {
        if (prefab == null)
        {
            log.LogError("Forest prefab was null before instantiation.");
            FailMapLoad();
            return;
        }

        mapRoot = UnityEngine.Object.Instantiate(prefab);
        if (mapRoot == null)
        {
            log.LogError("Forest prefab instantiated as null.");
            FailMapLoad();
            return;
        }
        mapLoadInProgress = false;
        ownedLegacyMapRoot = mapRoot;
        forestGameplayReady = false;
        mapRoot.name = MapRootName;
        privateBoulderViewsCaptured = false;
        privateSandbagGroundViewsCaptured = false;
        var destination = mapDestinationScene;
        if (!destination.IsValid() || !destination.isLoaded)
            destination = FindLoadedTemplateScene();
        if (!destination.IsValid() || !destination.isLoaded)
        {
            log.LogError("Forest prefab completed but no loaded PVP destination scene exists.");
            FailMapLoad();
            return;
        }
        mapDestinationScene = destination;
        if (mapRoot.scene.handle != destination.handle)
            SceneManager.MoveGameObjectToScene(mapRoot, destination);
        try
        {
            if (!RebuildAndBindRuntimeTerrain(mapRoot))
            {
                // Never transfer an Office Y=100 marker onto a map whose
                // collision-bearing TerrainData failed to reconstruct. The
                // stock PVP scene remains usable and the pre-map pad stays
                // alive until the failure path releases it.
                mapRoot.SetActive(false);
                FailMapLoad();
                return;
            }
            LogMapPlacementDiagnostics(mapRoot, destination);
            PositionPrivateOverviewCamera(mapRoot);
            RepairBundleMaterials(mapRoot);
            RepairNativeTerrainMaterials(mapRoot);
            if (IsFoliageContractAuditEnabled())
            {
                foliageContractAuditPass = 0;
                foliageContractAuditNextFrame = Time.frameCount + 1;
            }
            var bundleShipsDirectNativeFoliage = mapRoot.transform.Find("NATIVE_DIRECT_FOLIAGE") != null;
            // Slot-only bundles need a best-effort live-game material pass.
            // A direct bundle already contains real game textures and has just
            // been shader-repaired above; rebinding it to an unresolved source
            // material would undo that repair and return flat placeholder
            // colors.
            if (!bundleShipsDirectNativeFoliage)
                ApplyNativeGroundMaterial(default);
            TransferSpawns(destination, mapRoot.transform);
            ForcePlayableFoliageHighestDetail(mapRoot.transform);
            ConfigureForestVegetationVisionBlockers(mapRoot.transform);
            ConfigureNativeTerrainBrgGrassAudit(mapRoot.transform);
            BatchDirectGroundCover(mapRoot.transform);
            spawnSafetyFramesRemaining = SpawnSafetyFrameWindow;
            spawnSafetyLocalRootDiagnostics = 0;
            nativeLocalSpawnMoveRequested = false;
            pveSetupQueued = IsPveModeEnabled();
            pveSetupAttempted = false;
            pveFallbackSpawnAttempted = false;
            pveSetupNextFrame = Time.frameCount + PveSetupDelayFrames;
            pveSpawnVerificationFrame = -1;
            pveEnemyCount = 0;
            pveEnemySpawnMarkers.Clear();
            nativeRaidPveConfigured = false;
            nativeRaidPveSpawnRequested = false;
            nativeRaidDonorCleanupRequested = false;
            nativeRaidForestSpawnInvocation = false;
            suppressedNativeRaidSpawnCalls = 0;
            // The temporary pad is intentionally retained until the actual
            // terrain collider exists and the source marker handoff has been
            // completed. Ground any direct network root once against that real
            // terrain before removing the pre-map support.
            var immediateGroundedPlayers = GroundAirbornePlayerControllers(mapRoot.transform);
            ReleasePreMapSpawnSupport();
            if (immediateGroundedPlayers > 0)
                log?.LogInfo("Forest terrain handoff grounded pre-map local players=" + immediateGroundedPlayers + ".");
            DisableTemplateStaticGeometry(destination, mapRoot.transform);
            DisableTemplateBoundaryRedirectors(destination, mapRoot.transform);
            ConfigureCollisionOnlyForestBoundaries(mapRoot.transform);
            ConfigureOutdoorLighting(mapRoot.transform, destination);
            if (IsForestTerrainSurfaceAuditEnabled())
                terrainSurfaceAuditNextFrame = Time.frameCount + ForestTerrainSurfaceAuditSettleFrames;
            QueueAstarRefresh(mapRoot.transform);
            forestGameplayReady = true;
            // The standalone package scene owns the stricter deterministic
            // navigation/world gate and must be the only publisher there.
            // Retain this marker only for the legacy prefab replacement path.
            if (!IsExactStandaloneForestScene(mapDestinationScene))
                PublishRuntimeContractMarker(mapRoot, RuntimeReadyMarkerName);
            if (IsPveModeEnabled())
            {
                PrepareNativeRaidManagerForForest(mapRoot.transform, requestSpawn: false);
                ReleaseDeferredForestPveAllPlayersLoaded();
            }
            log.LogInfo($"Ukrainian forest hilly terrain applied: renderers={mapRoot.GetComponentsInChildren<Renderer>(true).Length}, colliders={mapRoot.GetComponentsInChildren<Collider>(true).Length}.");

            if (bundleShipsDirectNativeFoliage)
            {
                if (IsDirectNativeMaterialTemplateRebindEnabled())
                {
                    BeginDirectNativeMaterialRebind();
                    log.LogInfo("Direct native foliage bundle detected: queued private native-material-template experiment.");
                }
                else
                {
                    log.LogInfo("Direct native foliage bundle detected: using original game meshes/textures with audited per-material BotD profiles; no reference map is loaded into the playable scene.");
                }
            }
            else if (IsNativeDressingEnabled())
            {
                QueueNativeForestLoad();
            }
            else
            {
                log.LogInfo("Native forest dressing is disabled by disable_native_dressing.flag or OPERATOR_UKRAINIAN_FOREST_NATIVE_DRESSING=0.");
            }
            CapturePrivateReviewCameraNow();
        }
        catch (Exception ex)
        {
            log.LogError("Forest post-load setup failed; the stock PVP scene remains available: " + ex);
            FailMapLoad();
        }
    }

    private void PublishRuntimeContractMarker(
        GameObject owner,
        string markerName)
    {
        if (owner == null || string.IsNullOrEmpty(markerName) ||
            owner.transform.Find(markerName) != null)
        {
            return;
        }

        var marker = new GameObject(markerName);
        marker.transform.SetParent(owner.transform, false);
        lifecycleOwnedRuntimeMarkers.Add(marker);
    }

    private void PublishRuntimeContractMarker(
        Scene ownerScene,
        string markerName)
    {
        if (!ownerScene.IsValid() || !ownerScene.isLoaded ||
            string.IsNullOrEmpty(markerName))
        {
            return;
        }

        foreach (var root in ownerScene.GetRootGameObjects())
        {
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                if (node != null &&
                    string.Equals(node.name, markerName, StringComparison.Ordinal))
                {
                    return;
                }
            }
        }

        var marker = new GameObject(markerName);
        SceneManager.MoveGameObjectToScene(marker, ownerScene);
        lifecycleOwnedRuntimeMarkers.Add(marker);
    }

    private bool ConfigureForestVegetationVisionBlockers(Transform forestRoot)
    {
        if (forestRoot == null)
            return false;

        var visionBlockLayer = LayerMask.NameToLayer("AI_VisionBlock");
        if (visionBlockLayer < 0)
        {
            log?.LogWarning("Forest vegetation sight cover was not enabled because OPERATOR exposes no AI_VisionBlock layer.");
            return false;
        }

        var authored = 0;
        var active = 0;
        foreach (var node in forestRoot.GetComponentsInChildren<Transform>(true))
        {
            if (node == null ||
                !node.name.Equals("AI Collider", StringComparison.OrdinalIgnoreCase) ||
                node.gameObject.layer != visionBlockLayer)
                continue;

            var collider = node.GetComponent<CapsuleCollider>();
            if (collider == null)
                continue;

            authored++;
            // The original OPERATOR barberry assets carry a CapsuleCollider
            // child on the dedicated AI_VisionBlock layer, but the extracted
            // prefab stores that child inactive. Restore only that authored
            // vision contract. It remains a trigger, so it does not become a
            // movement wall; ballistics and vanilla scenes are not rewritten.
            collider.isTrigger = true;
            collider.enabled = true;
            node.gameObject.SetActive(true);
            if (node.gameObject.activeInHierarchy)
                active++;
        }

        if (authored > 0)
        {
            Physics.SyncTransforms();
            log?.LogInfo(
                $"Forest vegetation sight cover enabled: authored={authored}, activeInForestHierarchy={active}, expected={ForestExpectedVegetationSightBlockers}, layer={visionBlockLayer}:AI_VisionBlock.");
            return authored == ForestExpectedVegetationSightBlockers && active == authored;
        }
        log?.LogWarning("Forest vegetation contains no authored AI Collider children to enable.");
        return false;
    }

    private void LogMapPlacementDiagnostics(GameObject root, Scene destination)
    {
        try
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var bounds = new Bounds(root.transform.position, Vector3.zero);
            for (var i = 0; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            var camera = Camera.main;
            var cameraText = camera == null
                ? "<none>"
                : $"{camera.name} pos={camera.transform.position} forward={camera.transform.forward} cullingMask={camera.cullingMask}";
            var rendererText = renderers.Length == 0
                ? "<none>"
                : $"{renderers[0].gameObject.name},enabled={renderers[0].enabled},active={renderers[0].gameObject.activeInHierarchy},layer={renderers[0].gameObject.layer},material={(renderers[0].sharedMaterial == null ? "<null>" : renderers[0].sharedMaterial.name)}";
            var children = new List<string>(8);
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root.transform || child.childCount != 0) continue;
                if (children.Count >= 8) break;
                children.Add($"{child.name}@{child.position}");
            }
            log?.LogInfo($"Forest placement: rootPos={root.transform.position}, active={root.activeInHierarchy}, boundsCenter={bounds.center}, boundsSize={bounds.size}, destination={destination.name}, camera={cameraText}, firstRenderer={rendererText}, leafSample={string.Join(";", children)}.");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Forest placement diagnostics failed: " + ex.Message);
        }
    }

    private void PositionPrivateOverviewCamera(GameObject root)
    {
        if (forcedSceneIndex < 0)
            return;
        try
        {
            // Private forced-scene probes are visual QA only.  Keep the camera
            // above the full 20–33m native canopy rather than inside it, so a
            // capture can reveal foliage alpha/color, scale, tree grounding,
            // playable lanes and hilly terrain at the same time.
            var useTreeCloseupReview = IsPrivateTreeCloseupReviewEnabled();
            var useGroundReviewView = privateGroundReviewFrames >= 0;
            var usePlayerHeightReview = string.Equals(
                Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_GROUND_VIEW"),
                "1",
                StringComparison.OrdinalIgnoreCase);
            Vector3 overviewPosition;
            Vector3 overviewTarget;
            string closeupTreeName;
            if (useTreeCloseupReview && TryGetPrivateTreeCloseupPose(root, out overviewPosition, out overviewTarget, out closeupTreeName))
            {
                // The close-up is deliberately placed in the playable lane,
                // facing a complete direct LOD0 tree.  It makes alpha-card
                // background, trunk shading, canopy depth, and human-scale
                // placement reviewable at asset level without modifying play.
            }
            else
            {
                closeupTreeName = string.Empty;
                overviewPosition = root.transform.TransformPoint(usePlayerHeightReview
                    ? new Vector3(0f, 2.35f, 13f)
                    : (useGroundReviewView ? new Vector3(0f, 26f, -58f) : new Vector3(0f, 44f, -22f)));
                overviewTarget = root.transform.TransformPoint(usePlayerHeightReview
                    ? new Vector3(0.7f, 3.0f, 37f)
                    : (useGroundReviewView ? new Vector3(1.5f, 2.5f, 34f) : new Vector3(0f, 4f, 52f)));
            }
            SetLayerRecursively(root.transform, PrivateReviewLayer);
            if (privateReviewCamera == null)
            {
                var reviewRoot = new GameObject("MOD_PrivateForestReviewCamera");
                reviewRoot.transform.SetParent(root.transform, false);
                privateReviewCamera = reviewRoot.AddComponent<Camera>();
                // HDRP only submits cameras that carry its additional camera
                // data.  The normal PVP camera has this component already;
                // add the same native pipeline component to the private
                // review camera so it renders an actual forest frame.
                reviewRoot.AddComponent<HDAdditionalCameraData>();
                privateReviewCamera.clearFlags = CameraClearFlags.SolidColor;
                privateReviewCamera.backgroundColor = new Color(0.19f, 0.31f, 0.43f, 1f);
                privateReviewCamera.fieldOfView = 58f;
                privateReviewCamera.nearClipPlane = 0.1f;
                privateReviewCamera.farClipPlane = 500f;
                privateReviewCamera.depth = 100f;
                privateReviewCamera.cullingMask = 1 << PrivateReviewLayer;
            }
            privateReviewCamera.fieldOfView = useTreeCloseupReview ? 46f : 58f;
            privateReviewCamera.transform.position = overviewPosition;
            privateReviewCamera.transform.LookAt(overviewTarget);
            privateReviewCamera.enabled = true;
            privateProbeCamera = privateReviewCamera;

            // Disable the forced PVP/player cameras.  Their death and weapon
            // overlays obscure the forest even though the map itself loaded;
            // the standalone review camera above has no gameplay post effects.
            var cameras = Camera.allCameras;
            foreach (var camera in cameras)
                if (camera != null && camera != privateReviewCamera) camera.enabled = false;
            // The title/menu canvas survives the artificial force-scene boot.
            // Hide it only for this private visual probe so that the capture
            // reflects the generated forest instead of a menu overlay.
            var hiddenCanvases = 0;
            foreach (var canvas in Resources.FindObjectsOfTypeAll<Canvas>())
            {
                if (canvas == null || !canvas.enabled) continue;
                canvas.enabled = false;
                hiddenCanvases++;
            }
            if (!privateOverviewCameraEnabled)
            {
                privateOverviewCameraEnabled = true;
                // ScreenCapture is queued by Unity for the end of this frame,
                // after HDRP has drawn the relocated overview camera.  Request
                // it here rather than waiting for another game tick: a forced
                // PVP scene may tear down immediately after activation.
                RequestPrivateProbeScreenshot();
                var cameraStates = new List<string>(cameras.Length + 1);
                foreach (var camera in cameras)
                    if (camera != null) cameraStates.Add($"{camera.name}:enabled={camera.enabled}:pos={camera.transform.position}:depth={camera.depth}:target={(camera.targetTexture == null ? "screen" : "texture")}");
                cameraStates.Add($"{privateReviewCamera.name}:enabled={privateReviewCamera.enabled}:pos={privateReviewCamera.transform.position}:depth={privateReviewCamera.depth}:target={(privateReviewCamera.targetTexture == null ? "screen" : "texture")}");
                log?.LogInfo((useTreeCloseupReview
                        ? "Private LOD0 tree close-up camera positioned for visual validation; tree=" + closeupTreeName
                        : "Private overview camera positioned over the forest blockout for visual validation") +
                    "; hiddenCanvases=" + hiddenCanvases + ": " + string.Join(";", cameraStates));
            }
        }
        catch (Exception ex)
        {
            log?.LogWarning("Private overview camera positioning failed: " + ex.Message);
        }
    }

    private bool IsPrivateTreeCloseupReviewEnabled()
    {
        return forcedSceneIndex >= 0 &&
               File.Exists(Path.Combine(ModDirectory, "qa_tree_closeup.flag"));
    }

    private bool IsPrivateBoulderViewsEnabled()
    {
        return forcedSceneIndex >= 0 &&
               (string.Equals(
                    Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_BOULDER_VIEWS"),
                    "1",
                    StringComparison.OrdinalIgnoreCase) ||
                File.Exists(Path.Combine(ModDirectory, "qa_boulder_views.flag")));
    }

    private bool IsPrivateSandbagGroundViewsEnabled()
    {
        return forcedSceneIndex >= 0 &&
               (string.Equals(
                    Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_SANDBAG_GROUND"),
                    "1",
                    StringComparison.OrdinalIgnoreCase) ||
                File.Exists(Path.Combine(ModDirectory, "qa_sandbag_ground.flag")));
    }

    private static bool TryGetPrivateTreeCloseupPose(
        GameObject root,
        out Vector3 position,
        out Vector3 target,
        out string treeName)
    {
        position = Vector3.zero;
        target = Vector3.forward;
        treeName = string.Empty;
        if (root == null)
            return false;

        var directFoliage = root.transform.Find("NATIVE_DIRECT_FOLIAGE");
        if (directFoliage == null)
            return false;

        Transform selected = null;
        for (var childIndex = 0; childIndex < directFoliage.childCount; childIndex++)
        {
            var candidate = directFoliage.GetChild(childIndex);
            if (candidate != null && candidate.name.StartsWith("NATIVE_TREE_000", StringComparison.OrdinalIgnoreCase))
            {
                selected = candidate;
                break;
            }
        }
        if (selected == null)
        {
            for (var childIndex = 0; childIndex < directFoliage.childCount; childIndex++)
            {
                var candidate = directFoliage.GetChild(childIndex);
                if (candidate != null && candidate.name.StartsWith("NATIVE_TREE_", StringComparison.OrdinalIgnoreCase))
                {
                    selected = candidate;
                    break;
                }
            }
        }
        if (selected == null)
            return false;

        var haveBounds = false;
        var bounds = new Bounds();
        foreach (var renderer in selected.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null)
                continue;
            if (!haveBounds)
            {
                bounds = renderer.bounds;
                haveBounds = true;
            }
            else
                bounds.Encapsulate(renderer.bounds);
        }

        var treeOrigin = selected.position;
        var canopyHeight = haveBounds ? Mathf.Clamp(bounds.size.y, 12f, 28f) : 20f;
        var crownRadius = haveBounds
            ? Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), 5.5f, 11f)
            : 8f;
        // Tree 000 is on the left edge of the lane.  Approach from its open
        // route-facing side rather than from the dense exterior forest wall.
        var laneDirection = treeOrigin.x <= root.transform.position.x ? Vector3.right : Vector3.left;
        var lateralDistance = Mathf.Clamp(crownRadius * 1.9f, 13.5f, 19f);
        position = treeOrigin + laneDirection * lateralDistance + new Vector3(0f, canopyHeight * 0.30f, -5.5f);
        target = treeOrigin + Vector3.up * (canopyHeight * 0.52f);
        treeName = selected.name;
        return true;
    }

    private static void SetLayerRecursively(Transform root, int layer)
    {
        if (root == null)
            return;
        root.gameObject.layer = layer;
        foreach (var node in root.GetComponentsInChildren<Transform>(true))
            if (node != null) node.gameObject.layer = layer;
    }

    private bool IsOfficialForestReferenceProbeEnabled()
    {
        return forcedSceneIndex >= 0 &&
               (string.Equals(
                    Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_OFFICIAL_REFERENCE"),
                    "1",
                    StringComparison.OrdinalIgnoreCase) ||
                File.Exists(Path.Combine(ModDirectory, "qa_official_reference.flag")));
    }

    private bool IsOfficialForestMaterialAuditEnabled()
    {
        return forcedSceneIndex >= 0 &&
               (string.Equals(
                    Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_OFFICIAL_MATERIAL_AUDIT"),
                    "1",
                    StringComparison.OrdinalIgnoreCase) ||
                File.Exists(Path.Combine(ModDirectory, "qa_official_material_audit.flag")));
    }

    private bool IsOfficialForestEnvironmentAuditEnabled()
    {
        return forcedSceneIndex >= 0 &&
               (string.Equals(
                    Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_OFFICIAL_ENVIRONMENT_AUDIT"),
                    "1",
                    StringComparison.OrdinalIgnoreCase) ||
                File.Exists(Path.Combine(ModDirectory, "qa_official_environment_audit.flag")));
    }

    private bool IsForestTerrainSurfaceAuditEnabled()
    {
        // Normal-session diagnostic only. This is deliberately separate from
        // the forced-scene probes: a player/game camera is required to decide
        // whether the terrain has the reported grazing-angle sheen or blend
        // discontinuity.
        return string.Equals(
                   Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_TERRAIN_SURFACE_AUDIT"),
                   "1",
                   StringComparison.OrdinalIgnoreCase) ||
               File.Exists(Path.Combine(ModDirectory, "terrain_surface_audit.flag"));
    }

    private void LogOfficialForestMaterialAudit(Scene sourceScene)
    {
        try
        {
            var entries = new List<string>();
            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (material == null || !IsOfficialForestMaterialName(material.name))
                    continue;
                var shader = material.shader;
                var shaderName = shader == null ? "<null>" : shader.name;
                var shaderFindable = shader != null && Shader.Find(shaderName) != null;
                entries.Add(
                    material.name +
                    " | shader=" + shaderName +
                    " | shaderFindable=" + shaderFindable +
                    " | " + DescribeAuditTexture(material, "_BaseColorMap") +
                    " | " + DescribeAuditTexture(material, "_NormalMap") +
                    " | " + DescribeAuditTexture(material, "_MaskMap") +
                    " | " + DescribeAuditFloat(material, "_NormalScale") +
                    " | " + DescribeAuditFloat(material, "_AlphaCutoff") +
                    " | " + DescribeAuditFloat(material, "_Alpha_Cutoff_Far") +
                    " | " + DescribeAuditFloat(material, "_Alpha_Cutoff_Far_Distance") +
                    " | " + DescribeAuditFloat(material, "_TransmissionEnable") +
                    " | " + DescribeAuditFloat(material, "_ANIM") +
                    " | " + DescribeAuditFloat(material, "_WIND_BRANCH1") +
                    " | " + DescribeAuditFloat(material, "_TreeAO"));
            }
            entries.Sort(StringComparer.OrdinalIgnoreCase);
            log?.LogInfo("Official forest material audit: scene=" + sourceScene.name + ", matched=" + entries.Count + ".");
            foreach (var entry in entries)
                log?.LogInfo("Official material: " + entry);
            LogTerrainSurfaceAudit(sourceScene, null, "official-source");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Official forest material audit failed: " + ex);
        }
    }

    private static bool IsOfficialForestMaterialName(string name)
    {
        return ContainsAny(
            name ?? string.Empty,
            "Oak_White", "Bark_Mat", "Bark_2_Mat", "branches_BakedWind",
            "Bush_Barberry", "Juniper_Bush", "MixedGrass", "FlatRock_01", "SandBag");
    }

    private static string DescribeAuditTexture(Material material, string property)
    {
        try
        {
            if (material == null || !material.HasProperty(property))
                return property + "=<absent>";
            var texture = material.GetTexture(property);
            return property + "=" + (texture == null ? "<null>" : texture.name);
        }
        catch
        {
            return property + "=<unreadable>";
        }
    }

    private static string DescribeAuditFloat(Material material, string property)
    {
        try
        {
            return material != null && material.HasProperty(property)
                ? property + "=" + material.GetFloat(property).ToString("F3")
                : property + "=<absent>";
        }
        catch
        {
            return property + "=<unreadable>";
        }
    }

    private void ProcessForestTerrainSurfaceAudit()
    {
        if (!IsForestTerrainSurfaceAuditEnabled())
        {
            terrainSurfaceAuditNextFrame = 0;
            return;
        }
        if (mapRoot == null || terrainSurfaceAuditNextFrame <= 0 ||
            Time.frameCount < terrainSurfaceAuditNextFrame)
            return;

        terrainSurfaceAuditNextFrame = 0;
        LogTerrainSurfaceAudit(mapDestinationScene, mapRoot.transform, "custom-settled");
    }

    // This remains read-only. It is intentionally useful both for a private
    // official-scene capture and for the normal custom-map session, so the
    // real InTerra/TerrainLayer contract can be compared instead of guessed
    // from source constants or an editor preview.
    private void LogTerrainSurfaceAudit(Scene scene, Transform preferredRoot, string scope)
    {
        try
        {
            var terrains = new List<Terrain>();
            if (preferredRoot != null)
            {
                foreach (var terrain in preferredRoot.GetComponentsInChildren<Terrain>(true))
                    if (terrain != null) terrains.Add(terrain);
            }
            else if (scene.IsValid() && scene.isLoaded)
            {
                foreach (var sceneRoot in scene.GetRootGameObjects())
                {
                    foreach (var terrain in sceneRoot.GetComponentsInChildren<Terrain>(true))
                        if (terrain != null) terrains.Add(terrain);
                }
            }

            log?.LogInfo(
                "Terrain surface audit: scope=" + scope +
                ", scene=" + (scene.IsValid() ? scene.name : "<invalid>") +
                ", terrains=" + terrains.Count +
                ", InTerraGlobals=[" + DescribeInTerraGlobalState() + "].");

            Texture2D customWeightPayload = null;
            if (preferredRoot != null && bundle != null)
                customWeightPayload = NativeAssetBundleLoader.LoadTexture2D(bundle, ForestTerrainWeightsPayloadAssetName, out _);

            foreach (var terrain in terrains)
            {
                var data = terrain.terrainData;
                var material = terrain.materialTemplate;
                var fallback = terrain.transform.Find("NATIVE_Ground_HillyTerrain_RenderFallback");
                var layers = data == null ? null : data.terrainLayers;
                var layerDescriptions = new List<string>();
                if (layers != null)
                {
                    for (var index = 0; index < layers.Length; index++)
                        layerDescriptions.Add(DescribeTerrainLayerForAudit(layers[index], index));
                }

                log?.LogInfo(
                    "Terrain surface audit terrain: root=" + GetTransformHierarchyPath(terrain.transform) +
                    ", enabled=" + terrain.enabled +
                    ", materialType=" + terrain.materialType +
                    ", drawInstanced=" + terrain.drawInstanced +
                    ", drawTreesAndFoliage=" + terrain.drawTreesAndFoliage +
                    ", heightmapPixelError=" + terrain.heightmapPixelError.ToString("F3") +
                    ", basemapDistance=" + terrain.basemapDistance.ToString("F3") +
                    ", fallback=" + (fallback == null ? "<absent>" : "active=" + fallback.gameObject.activeSelf + ",enabled=" + DescribeFallbackRendererEnabled(fallback)) +
                    ", size=" + (data == null ? "<null>" : data.size.ToString()) +
                    ", heightmap=" + (data == null ? 0 : data.heightmapResolution) +
                    ", alphamap=" + (data == null ? 0 : data.alphamapResolution) +
                    ", layerCount=" + (layers == null ? 0 : layers.Length) +
                    ", maskBackedHeightBlend=" + HasCompleteTerrainLayerMaskContract(data) +
                    ", material=[" + DescribeTerrainMaterialForAudit(material) + "]" +
                    ", layers=[" + string.Join("; ", layerDescriptions) + "].");

                if (customWeightPayload != null && data != null)
                {
                    log?.LogInfo(
                        "Terrain surface audit weights: core=" + DescribeTerrainWeightPayloadSample(terrain, customWeightPayload, 0f, 48f) +
                        ", westWall=" + DescribeTerrainWeightPayloadSample(terrain, customWeightPayload, -34f, 48f) +
                        ", eastWall=" + DescribeTerrainWeightPayloadSample(terrain, customWeightPayload, 34f, 48f) +
                        ", southWall=" + DescribeTerrainWeightPayloadSample(terrain, customWeightPayload, 0f, -21f) +
                        ", northWall=" + DescribeTerrainWeightPayloadSample(terrain, customWeightPayload, 0f, 117f) +
                        ", westApron=" + DescribeTerrainWeightPayloadSample(terrain, customWeightPayload, -46.9f, 48f) +
                        ", eastApron=" + DescribeTerrainWeightPayloadSample(terrain, customWeightPayload, 46.9f, 48f) +
                        ", southApron=" + DescribeTerrainWeightPayloadSample(terrain, customWeightPayload, 0f, -35.9f) +
                        ", northApron=" + DescribeTerrainWeightPayloadSample(terrain, customWeightPayload, 0f, 131.9f) + ".");
                }
            }
        }
        catch (Exception ex)
        {
            log?.LogWarning("Terrain surface audit failed: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static string DescribeFallbackRendererEnabled(Transform fallback)
    {
        if (fallback == null)
            return "<absent>";
        var renderer = fallback.GetComponent<Renderer>();
        return renderer == null ? "<no-renderer>" : renderer.enabled.ToString();
    }

    private static string DescribeTerrainLayerForAudit(TerrainLayer layer, int index)
    {
        if (layer == null)
            return "layer" + index + "=<null>";
        return "layer" + index + "=" + layer.name +
               "{diffuse=" + DescribeTerrainTexture(layer.diffuseTexture) +
               ",normal=" + DescribeTerrainTexture(layer.normalMapTexture) +
               ",mask=" + DescribeTerrainTexture(layer.maskMapTexture) +
               ",tile=" + layer.tileSize +
               ",offset=" + layer.tileOffset +
               ",normalScale=" + layer.normalScale.ToString("F3") +
               ",metallic=" + layer.metallic.ToString("F3") +
               ",smoothness=" + layer.smoothness.ToString("F3") + "}";
    }

    private static string DescribeTerrainTexture(Texture texture)
    {
        return texture == null ? "<null>" : texture.name;
    }

    private static string DescribeTerrainMaterialForAudit(Material material)
    {
        if (material == null)
            return "<null>";
        var values = new List<string>
        {
            "name=" + material.name,
            "shader=" + (material.shader == null ? "<null>" : material.shader.name),
            "queue=" + material.renderQueue
        };
        var floatProperties = new[]
        {
            "_Smoothness", "_SmoothnessRemapMin", "_SmoothnessRemapMax",
            "_Metallic", "_MetallicRemapMin", "_MetallicRemapMax",
            "_ReceivesSSR", "_GlossyReflections", "_SpecularHighlights",
            "_EnableHeightBlend", "_HeightmapBlending", "_HeightTransition",
            "_Distance_HeightTransition", "_EnableInstancedPerPixelNormal",
            "_NormalScale", "_TerrainColorTintStrenght", "_TerrainNormalTintStrenght",
            "_MipMapLevel", "_Terrain_Parallax", "_TessellationFactor",
            "_TessellationFactorMinDistance", "_TessellationFactorMaxDistance"
        };
        foreach (var property in floatProperties)
            values.Add(DescribeAuditFloat(material, property));
        var textureProperties = new[]
        {
            "_TerrainColorTintTexture", "_TerrainNormalTintTexture", "_TrackDetailTexture", "_TrackDetailNormalTexture"
        };
        foreach (var property in textureProperties)
            values.Add(DescribeAuditTexture(material, property));
        var keywordStates = new[]
        {
            "_TERRAIN_DISTANCEBLEND", "_TERRAIN_BLEND_HEIGHT", "_TERRAIN_INSTANCED_PERPIXEL_NORMAL", "_TESSELLATION_PHONG"
        };
        foreach (var keyword in keywordStates)
            values.Add(keyword + "=" + material.IsKeywordEnabled(keyword));
        values.Add("surfaceInputs=[" + DescribeTerrainMaterialSurfaceInputsForAudit(material) + "]");
        values.Add("surfaceKeywords=[" + DescribeTerrainMaterialSurfaceKeywordsForAudit(material) + "]");
        return string.Join(", ", values);
    }

    // InTerra exposes several version-specific surface controls that are not
    // shared by HDRP/Lit.  The normal-session audit must report the live
    // material's actual shader inputs rather than infer its roughness contract
    // from the handful of generic HDRP names we already write above.  This is
    // read-only and runs only behind terrain_surface_audit.flag (or its env
    // switch), so it cannot change the player's ground rendering.
    private static string DescribeTerrainMaterialSurfaceInputsForAudit(Material material)
    {
        if (material == null || material.shader == null)
            return "<unavailable>";

        var values = new List<string>();
        try
        {
            var shader = material.shader;
            for (var index = 0; index < shader.GetPropertyCount(); index++)
            {
                var property = shader.GetPropertyName(index);
                if (!IsTerrainSurfaceAuditPropertyName(property))
                    continue;
                values.Add(DescribeTerrainMaterialSurfaceInputForAudit(material, property, shader.GetPropertyType(index).ToString()));
            }
        }
        catch (Exception ex)
        {
            values.Add("<enumeration-failed:" + ex.GetType().Name + ">");
        }
        return values.Count == 0 ? "<none>" : string.Join("; ", values);
    }

    private static string DescribeTerrainMaterialSurfaceInputForAudit(Material material, string property, string propertyType)
    {
        try
        {
            switch (propertyType)
            {
                case "Texture":
                    return property + ":" + propertyType + "=" + DescribeTerrainTexture(material.GetTexture(property));
                case "Color":
                    return property + ":" + propertyType + "=" + material.GetColor(property);
                case "Vector":
                    return property + ":" + propertyType + "=" + material.GetVector(property);
                default:
                    return property + ":" + propertyType + "=" + material.GetFloat(property).ToString("F3");
            }
        }
        catch
        {
            return property + ":" + propertyType + "=<unreadable>";
        }
    }

    private static string DescribeTerrainMaterialSurfaceKeywordsForAudit(Material material)
    {
        if (material == null)
            return "<unavailable>";
        try
        {
            var keywords = material.shaderKeywords;
            if (keywords == null || keywords.Length == 0)
                return "<none>";
            var values = new List<string>();
            foreach (var keyword in keywords)
            {
                if (IsTerrainSurfaceAuditPropertyName(keyword))
                    values.Add(keyword);
            }
            return values.Count == 0 ? "<none>" : string.Join("; ", values);
        }
        catch
        {
            return "<unreadable>";
        }
    }

    private static bool IsTerrainSurfaceAuditPropertyName(string value)
    {
        return ContainsAny(
            value ?? string.Empty,
            "smooth", "rough", "gloss", "spec", "metal", "ssr", "reflect",
            "wet", "puddle", "rain", "mask", "height", "blend", "normal",
            "tess", "terrain", "layer", "parallax", "ao");
    }

    private static string DescribeInTerraGlobalState()
    {
        var values = new List<string>();
        var properties = new[]
        {
            "_InTerra_GlobalWetness", "_InTerra_GlobalPuddles", "_InTerra_GlobalRaindropRipples"
        };
        foreach (var property in properties)
        {
            try
            {
                values.Add(property + "=" + Shader.GetGlobalFloat(property).ToString("F3"));
            }
            catch
            {
                values.Add(property + "=<unreadable>");
            }
        }
        return string.Join(", ", values);
    }

    private static string DescribeTerrainWeightPayloadSample(Terrain terrain, Texture2D payload, float worldX, float worldZ)
    {
        if (terrain == null || terrain.terrainData == null || payload == null)
            return "<unavailable>";
        var terrainPosition = terrain.transform.position;
        var terrainSize = terrain.terrainData.size;
        if (terrainSize.x <= 0f || terrainSize.z <= 0f)
            return "<invalid-terrain-size>";
        var u = Mathf.Clamp01((worldX - terrainPosition.x) / terrainSize.x);
        var v = Mathf.Clamp01((worldZ - terrainPosition.z) / terrainSize.z);
        var sample = payload.GetPixelBilinear(u, v);
        var total = sample.r + sample.g + sample.b;
        if (total <= 0.00001f)
            return "(" + worldX.ToString("F1") + "," + worldZ.ToString("F1") + ")=<empty>";
        return "(" + worldX.ToString("F1") + "," + worldZ.ToString("F1") + ")=" +
               "g" + (sample.r / total).ToString("F3") +
               "/d" + (sample.g / total).ToString("F3") +
               "/r" + (sample.b / total).ToString("F3");
    }

    private void LogOfficialForestEnvironmentAudit(Scene sourceScene)
    {
        try
        {
            LogOfficialLightingOwnershipAudit(sourceScene);
            var volumeCount = 0;
            foreach (var volume in Resources.FindObjectsOfTypeAll<Volume>())
            {
                if (volume == null || volume.gameObject == null ||
                    volume.gameObject.scene.handle != sourceScene.handle)
                    continue;
                volumeCount++;
                // Prefer the authored shared profile. Calling Volume.profile
                // can manufacture an instance clone, which is useful for
                // mutation but weakens a source-map audit: this diagnostic
                // needs to report the actual shipped override values first.
                var profile = volume.sharedProfile ?? volume.profile;
                var componentDescriptions = new List<string>();
                if (profile != null && profile.components != null)
                {
                    foreach (var component in profile.components)
                    {
                        if (component == null)
                            continue;
                        componentDescriptions.Add(DescribeOfficialVolumeComponent(component));
                    }
                }
                componentDescriptions.Sort(StringComparer.OrdinalIgnoreCase);
                log?.LogInfo(
                    "Official environment volume: name=" + volume.name +
                    ", global=" + volume.isGlobal +
                    ", priority=" + volume.priority.ToString("F3") +
                    ", weight=" + volume.weight.ToString("F3") +
                    ", profile=" + (profile == null ? "<null>" : profile.name) +
                    ", components=[" + string.Join("; ", componentDescriptions) + "].");
            }

            var fogCount = 0;
            foreach (var fog in Resources.FindObjectsOfTypeAll<LocalVolumetricFog>())
            {
                if (fog == null || fog.gameObject == null ||
                    fog.gameObject.scene.handle != sourceScene.handle)
                    continue;
                fogCount++;
                var parameters = fog.parameters;
                log?.LogInfo(
                    "Official local volumetric fog: name=" + fog.name +
                    ", position=" + fog.transform.position +
                    ", scale=" + fog.transform.lossyScale +
                    ", size=" + parameters.size +
                    ", albedo=" + parameters.albedo +
                    ", meanFreePath=" + parameters.meanFreePath.ToString("F3") +
                    ", anisotropy=" + parameters.anisotropy.ToString("F3") +
                    ", distanceFade=" + parameters.distanceFadeStart.ToString("F3") + "->" + parameters.distanceFadeEnd.ToString("F3") +
                    ", positiveFade=" + parameters.positiveFade +
                    ", negativeFade=" + parameters.negativeFade + ".");
            }

            var lights = new List<string>();
            foreach (var light in Resources.FindObjectsOfTypeAll<Light>())
            {
                if (light == null || light.gameObject == null ||
                    light.gameObject.scene.handle != sourceScene.handle)
                    continue;
                var hd = light.GetComponent<HDAdditionalLightData>();
                if (light.type != LightType.Directional && hd == null)
                    continue;
                lights.Add(
                    light.name +
                    " type=" + light.type +
                    " intensity=" + light.intensity.ToString("F3") +
                    " color=" + light.color +
                    " shadows=" + light.shadows +
                    (hd == null
                        ? string.Empty
                        : " hdUnit=" + hd.lightUnit +
                          " hdIntensity=" + hd.intensity.ToString("F3") +
                          " hdVolumetricDimmer=" + hd.volumetricDimmer.ToString("F3") +
                          " hdAngularDiameter=" + hd.angularDiameter.ToString("F3")));
            }
            lights.Sort(StringComparer.OrdinalIgnoreCase);
            log?.LogInfo(
                "Official environment audit complete: scene=" + sourceScene.name +
                ", volumes=" + volumeCount +
                ", localVolumetricFog=" + fogCount +
                ", directionalOrHdLights=" + lights.Count + ".");
            foreach (var light in lights)
                log?.LogInfo("Official environment light: " + light + ".");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Official forest environment audit failed: " + ex);
        }
    }

    // Private-source diagnostic only. This deliberately records ownership
    // rather than assigning it: it distinguishes a real map sun root from
    // legacy/weather types which happen to exist in the installed codebase.
    private void LogOfficialLightingOwnershipAudit(Scene sourceScene)
    {
        var controllerEntries = new List<string>();
        var weatherEntries = new List<string>();
        foreach (var component in Resources.FindObjectsOfTypeAll<Component>())
        {
            if (component == null || component.gameObject == null ||
                component.gameObject.scene.handle != sourceScene.handle)
                continue;
            var typeName = component.GetType().FullName ?? component.GetType().Name ?? string.Empty;
            var gameObjectName = component.gameObject.name ?? string.Empty;
            if (typeName.IndexOf("VectorTimeOfDay", StringComparison.OrdinalIgnoreCase) >= 0 ||
                typeName.IndexOf("SunSettings", StringComparison.OrdinalIgnoreCase) >= 0 ||
                typeName.IndexOf("StaticLightingSky", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gameObjectName.Equals(OfficialStaticSunName, StringComparison.OrdinalIgnoreCase))
            {
                controllerEntries.Add(
                    "type=" + typeName + ", object=" + gameObjectName +
                    ", active=" + component.gameObject.activeInHierarchy +
                    ", hierarchy=" + GetTransformHierarchyPath(component.transform));
            }
            if (typeName.IndexOf("Weather", StringComparison.OrdinalIgnoreCase) >= 0 ||
                typeName.IndexOf("Rain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                typeName.IndexOf("Sandstorm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gameObjectName.IndexOf("Weather", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gameObjectName.IndexOf("Rain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gameObjectName.IndexOf("Sandstorm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                gameObjectName.IndexOf("DustStorm", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                weatherEntries.Add(
                    "type=" + typeName + ", object=" + gameObjectName +
                    ", active=" + component.gameObject.activeInHierarchy +
                    ", hierarchy=" + GetTransformHierarchyPath(component.transform));
            }
        }
        controllerEntries.Sort(StringComparer.OrdinalIgnoreCase);
        weatherEntries.Sort(StringComparer.OrdinalIgnoreCase);
        log?.LogInfo(
            "Official lighting-owner audit: scene=" + sourceScene.name +
            ", controllers=" + controllerEntries.Count +
            ", weatherOnlyCandidates=" + weatherEntries.Count + ".");
        foreach (var entry in controllerEntries)
            log?.LogInfo("Official lighting-owner component: " + entry + ".");
        foreach (var entry in weatherEntries)
            log?.LogInfo("Official weather/non-solar component: " + entry + ".");

        foreach (var root in sourceScene.GetRootGameObjects())
        {
            foreach (var light in root.GetComponentsInChildren<Light>(true))
            {
                if (light == null || light.type != LightType.Directional ||
                    !string.Equals(light.gameObject.name, OfficialStaticSunName, StringComparison.OrdinalIgnoreCase))
                    continue;
                var hd = light.GetComponent<HDAdditionalLightData>();
                var solarElevation = Mathf.Asin(Mathf.Clamp(-light.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                log?.LogInfo(
                    "Official static sun audit: object=" + light.gameObject.name +
                    ", hierarchy=" + GetTransformHierarchyPath(light.transform) +
                    ", rotation=" + light.transform.rotation.eulerAngles +
                    ", solarElevation=" + solarElevation.ToString("F3") +
                    ", intensity=" + light.intensity.ToString("F3") +
                    ", colorTemperature=" + light.colorTemperature.ToString("F1") +
                    ", shadows=" + light.shadows +
                    ", components=[" + DescribeNativeLightComponentChain(light.gameObject) + "]" +
                    (hd == null
                        ? string.Empty
                        : ", hdUnit=" + hd.lightUnit +
                          ", hdIntensity=" + hd.intensity.ToString("F3") +
                          ", hdVolumetricDimmer=" + hd.volumetricDimmer.ToString("F3") +
                          ", hdAngularDiameter=" + hd.angularDiameter.ToString("F3")) + ".");
            }
        }
    }

    private static string GetTransformHierarchyPath(Transform transform)
    {
        if (transform == null)
            return "<null>";
        var names = new List<string>();
        for (var current = transform; current != null; current = current.parent)
            names.Add(current.name ?? "<unnamed>");
        names.Reverse();
        return string.Join("/", names);
    }

    private static string DescribeOfficialVolumeComponent(VolumeComponent component)
    {
        try
        {
            var parameters = DescribeOfficialVolumeParameters(component);
            var exposure = component.TryCast<Exposure>();
            if (exposure != null)
                return "Exposure(active=" + exposure.active +
                       ", mode=" + exposure.mode.value +
                       ", fixed=" + exposure.fixedExposure.value.ToString("F3") +
                       ", compensation=" + exposure.compensation.value.ToString("F3") +
                       ", parameters=[" + parameters + "])";
            var tonemapping = component.TryCast<Tonemapping>();
            if (tonemapping != null)
                return "Tonemapping(active=" + tonemapping.active +
                       ", mode=" + tonemapping.mode.value +
                       ", fullACES=" + tonemapping.useFullACES.value +
                       ", parameters=[" + parameters + "])";
            var bloom = component.TryCast<Bloom>();
            if (bloom != null)
                return "Bloom(active=" + bloom.active +
                       ", intensity=" + bloom.intensity.value.ToString("F3") +
                       ", threshold=" + bloom.threshold.value.ToString("F3") +
                       ", scatter=" + bloom.scatter.value.ToString("F3") +
                       ", parameters=[" + parameters + "])";
            var flare = component.TryCast<ScreenSpaceLensFlare>();
            if (flare != null)
                return "ScreenSpaceLensFlare(active=" + flare.active +
                       ", intensity=" + flare.intensity.value.ToString("F3") +
                       ", bloomMip=" + flare.bloomMip.value.ToString("F3") +
                       ", parameters=[" + parameters + "])";
            var color = component.TryCast<ColorAdjustments>();
            if (color != null)
                return "ColorAdjustments(active=" + color.active +
                       ", postExposure=" + color.postExposure.value.ToString("F3") +
                       ", contrast=" + color.contrast.value.ToString("F3") +
                       ", saturation=" + color.saturation.value.ToString("F3") +
                       ", parameters=[" + parameters + "])";
            var whiteBalance = component.TryCast<WhiteBalance>();
            if (whiteBalance != null)
                return "WhiteBalance(active=" + whiteBalance.active +
                       ", temperature=" + whiteBalance.temperature.value.ToString("F3") +
                       ", tint=" + whiteBalance.tint.value.ToString("F3") +
                       ", parameters=[" + parameters + "])";
            return component.GetType().Name + "(active=" + component.active +
                   ", parameters=[" + parameters + "])";
        }
        catch
        {
            return component.GetType().Name + "(unreadable)";
        }
    }

    // AssetRipper can identify a Volume component but may not reconstruct its
    // HDRP-derived fields. This private source-scene audit records every live
    // VolumeParameter alongside overrideState, so a later forest change can
    // distinguish an actively authored PVP control from an inert stored
    // default. It is intentionally read-only and only runs under the existing
    // private official-environment audit switch.
    private static string DescribeOfficialVolumeParameters(VolumeComponent component)
    {
        if (component == null)
            return "<null>";

        try
        {
            var values = new List<string>();
            var fields = component.GetType().GetFields(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (var field in fields)
            {
                if (field == null || field.IsStatic)
                    continue;
                VolumeParameter parameter = null;
                try
                {
                    parameter = field.GetValue(component) as VolumeParameter;
                }
                catch
                {
                    // A stripped/generated field can be present in reflection
                    // metadata without exposing a readable wrapper. Keep the
                    // rest of the profile audit useful in that case.
                }
                if (parameter == null)
                    continue;

                object value = null;
                try
                {
                    var valueProperty = parameter.GetType().GetProperty(
                        "value", BindingFlags.Instance | BindingFlags.Public);
                    value = valueProperty == null ? null : valueProperty.GetValue(parameter, null);
                }
                catch
                {
                    value = "<unreadable>";
                }
                values.Add(field.Name + "={override=" + parameter.overrideState +
                           ", value=" + DescribeOfficialVolumeParameterValue(value) + "}");
            }
            values.Sort(StringComparer.Ordinal);
            return values.Count == 0 ? "<no-readable-parameters>" : string.Join(", ", values);
        }
        catch
        {
            return "<parameter-audit-failed>";
        }
    }

    private static string DescribeOfficialVolumeParameterValue(object value)
    {
        if (value == null)
            return "<null>";
        try
        {
            if (value is UnityEngine.Object unityObject)
                return unityObject == null
                    ? "<destroyed>"
                    : unityObject.GetType().Name + ":" + (unityObject.name ?? "<unnamed>");
            var text = value.ToString() ?? "<null>";
            return text.Length <= 160 ? text : text.Substring(0, 157) + "...";
        }
        catch
        {
            return "<unreadable>";
        }
    }

    private void CaptureOfficialForestReference(Scene sourceScene)
    {
        if (!IsOfficialForestReferenceProbeEnabled())
            return;

        GameObject cameraRoot = null;
        Camera camera = null;
        var usingResidentCamera = false;
        RenderTexture originalCameraTarget = null;
        CameraClearFlags originalClearFlags = CameraClearFlags.Skybox;
        Color originalBackgroundColor = Color.black;
        float originalFieldOfView = 60f;
        float originalNearClipPlane = 0.3f;
        float originalFarClipPlane = 1000f;
        int originalCullingMask = -1;
        Vector3 originalCameraPosition = default;
        Quaternion originalCameraRotation = Quaternion.identity;
        RenderTexture target = null;
        Texture2D snapshot = null;
        var previousTarget = RenderTexture.active;
        try
        {
            // A normal Renderer/LODGroup probe is useful for authoring
            // projects, but it is deliberately not the only source of truth:
            // OPERATOR's shipped forest is normally rendered through its
            // BatchRendererGroup pipeline. Those trees have no ordinary
            // GameObject Renderer for us to find. Prefer a real renderer when
            // one exists and otherwise render a terrain-framed official scene
            // so the reference capture still shows native BRG foliage.
            var generatedTrees = FindRoot(sourceScene, "TREES_GENERATED");
            var bounds = default(Bounds);
            var rendererCount = 0;
            var materialNames = string.Empty;
            Transform tree = null;
            var selectedBatchedTree = false;
            if (generatedTrees != null)
                tree = FindOfficialForestReferenceTree(generatedTrees.transform, out bounds, out rendererCount, out materialNames);
            if (tree == null && generatedTrees != null)
            {
                // Afghanistan's normal vegetation path can remove ordinary
                // Renderer components after it hands the tree instances to
                // BRG.  The remaining `Tree` components still carry an
                // authoritative world position, which lets this private
                // camera frame actual native foliage instead of the centre
                // of an entire terrain tile.
                tree = FindOfficialForestReferenceBatchedTree(
                    generatedTrees.transform,
                    out bounds,
                    out materialNames);
                selectedBatchedTree = tree != null;
            }
            Terrain referenceTerrain = null;
            string targetName;
            if (tree != null)
            {
                if (!selectedBatchedTree)
                {
                    foreach (var group in tree.GetComponentsInChildren<LODGroup>(true))
                        if (group != null) group.ForceLOD(0);
                }
                targetName = selectedBatchedTree ? "BRG " + tree.name : tree.name;
            }
            else
            {
                if (!TryFindOfficialForestReferenceTerrain(sourceScene, out referenceTerrain, out bounds))
                {
                    log?.LogWarning(
                        "Official forest reference probe found no ordinary tree renderer and no usable source terrain. " +
                        "The official map may be using a BRG-only terrain setup.");
                    return;
                }
                rendererCount = 0;
                materialNames = "native BRG foliage (terrain-framed capture)";
                targetName = "BRG foliage near " + referenceTerrain.name;
            }

            // BRG registers its vegetation draw work against OPERATOR's
            // resident HDRP cameras. A newly-created Camera can render the
            // terrain but not the BRG foliage, which makes a false visual
            // comparison. In this private capture-only mode, temporarily
            // reuse the game camera and restore every mutated property below.
            camera = FindOfficialForestReferenceCamera(sourceScene);
            if (camera != null)
            {
                usingResidentCamera = true;
                originalCameraTarget = camera.targetTexture;
                originalClearFlags = camera.clearFlags;
                originalBackgroundColor = camera.backgroundColor;
                originalFieldOfView = camera.fieldOfView;
                originalNearClipPlane = camera.nearClipPlane;
                originalFarClipPlane = camera.farClipPlane;
                originalCullingMask = camera.cullingMask;
                originalCameraPosition = camera.transform.position;
                originalCameraRotation = camera.transform.rotation;
            }
            else
            {
                cameraRoot = new GameObject("MOD_OfficialForestReferenceCamera");
                SceneManager.MoveGameObjectToScene(cameraRoot, sourceScene);
                camera = cameraRoot.AddComponent<Camera>();
                cameraRoot.AddComponent<HDAdditionalCameraData>();
            }
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.19f, 0.31f, 0.43f, 1f);
            camera.fieldOfView = 58f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 500f;
            camera.cullingMask = -1;

            // Stay at character height and far enough away to see the real
            // official foliage silhouette rather than clipping the camera
            // through the source tree's own leaf cards. For BRG vegetation,
            // the source terrain provides the same ground-framed viewpoint.
            var horizontal = new Vector3(0.73f, 0f, -0.68f).normalized;
            var distance = tree != null
                ? Mathf.Max(8f, Mathf.Max(bounds.size.x, bounds.size.z) * 1.35f)
                : Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * 0.055f, 30f, 65f);
            var position = bounds.center - horizontal * distance;
            var lookTarget = bounds.center + Vector3.up * Mathf.Clamp(bounds.size.y * 0.13f, 1.5f, 4.5f);
            if (tree != null)
            {
                position.y = bounds.min.y + Mathf.Clamp(bounds.size.y * 0.16f, 1.8f, 3.2f);
            }
            else
            {
                var cameraGround = referenceTerrain.SampleHeight(position) + referenceTerrain.transform.position.y;
                var targetGround = referenceTerrain.SampleHeight(bounds.center) + referenceTerrain.transform.position.y;
                position.y = cameraGround + 2.0f;
                lookTarget = new Vector3(bounds.center.x, targetGround + 4.0f, bounds.center.z);
            }
            camera.transform.position = position;
            camera.transform.LookAt(lookTarget);

            target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32)
            {
                name = "MOD_OfficialForestReferenceCapture"
            };
            target.Create();
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            snapshot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            snapshot.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            snapshot.Apply();
            var path = Path.Combine(ModDirectory, "private_official_forest_reference.png");
            File.WriteAllBytes(path, ImageConversion.EncodeToPNG(snapshot));
            log?.LogInfo(
                "Official forest reference screenshot saved: " + path +
                "; target=" + targetName +
                "; residentCamera=" + usingResidentCamera +
                "; camera=" + camera.name +
                "; renderers=" + rendererCount +
                "; bounds=" + bounds +
                "; materials=" + materialNames + ".");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Official forest reference probe failed: " + ex.Message);
        }
        finally
        {
            RenderTexture.active = previousTarget;
            if (usingResidentCamera && camera != null)
            {
                camera.targetTexture = originalCameraTarget;
                camera.clearFlags = originalClearFlags;
                camera.backgroundColor = originalBackgroundColor;
                camera.fieldOfView = originalFieldOfView;
                camera.nearClipPlane = originalNearClipPlane;
                camera.farClipPlane = originalFarClipPlane;
                camera.cullingMask = originalCullingMask;
                camera.transform.position = originalCameraPosition;
                camera.transform.rotation = originalCameraRotation;
            }
            if (snapshot != null)
                UnityEngine.Object.Destroy(snapshot);
            if (target != null)
                UnityEngine.Object.Destroy(target);
            if (cameraRoot != null)
                UnityEngine.Object.Destroy(cameraRoot);
        }
    }

    private static Camera FindOfficialForestReferenceCamera(Scene sourceScene)
    {
        var main = Camera.main;
        if (IsUsableOfficialReferenceCamera(main))
            return main;

        Camera sourceSceneCamera = null;
        Camera fallback = null;
        foreach (var candidate in Resources.FindObjectsOfTypeAll<Camera>())
        {
            if (!IsUsableOfficialReferenceCamera(candidate))
                continue;
            if (candidate.gameObject.scene.handle == sourceScene.handle)
                sourceSceneCamera = candidate;
            if (fallback == null)
                fallback = candidate;
        }
        return sourceSceneCamera ?? fallback;
    }

    private static bool IsUsableOfficialReferenceCamera(Camera candidate)
    {
        if (candidate == null || candidate.gameObject == null ||
            !candidate.enabled || !candidate.gameObject.activeInHierarchy ||
            candidate.targetTexture != null)
            return false;
        var identity = candidate.name ?? string.Empty;
        return !ContainsAny(identity, "Preview", "Reflection", "Scope", "UI", "MOD_");
    }

    private static Transform FindOfficialForestReferenceTree(
        Transform sourceRoot,
        out Bounds selectedBounds,
        out int selectedRendererCount,
        out string selectedMaterials)
    {
        selectedBounds = default;
        selectedRendererCount = 0;
        selectedMaterials = string.Empty;
        Transform selected = null;
        var selectedScore = int.MinValue;
        var inspected = 0;
        foreach (var candidate in sourceRoot.GetComponentsInChildren<Transform>(true))
        {
            if (candidate == sourceRoot || inspected++ >= NativeFoliagePaletteSearchLimit * 2)
                break;
            var group = candidate.GetComponent<LODGroup>();
            if (group == null)
                continue;
            var renderers = candidate.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0 || renderers.Length > NativeFoliageMaximumRenderersPerSource)
                continue;
            var hasBounds = false;
            var bounds = new Bounds();
            var identity = candidate.name ?? string.Empty;
            var materials = new List<string>();
            foreach (var renderer in renderers)
            {
                if (renderer == null)
                    continue;
                if (!hasBounds)
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                    bounds.Encapsulate(renderer.bounds);
                var material = renderer.sharedMaterial;
                if (material != null)
                {
                    identity += " " + material.name;
                    if (materials.Count < 4 && !materials.Contains(material.name))
                        materials.Add(material.name);
                }
            }
            if (!hasBounds || bounds.size.y < NativeTreeMinimumRendererHeight || bounds.size.y > 45f)
                continue;
            var score = 0;
            if (ContainsAny(identity, "Oak", "White")) score += 10000;
            if (ContainsAny(identity, "Tree", "Pine", "Birch", "Fir", "Spruce", "Cedar")) score += 1500;
            score += Mathf.RoundToInt(bounds.size.y * 10f);
            if (score <= selectedScore)
                continue;
            selectedScore = score;
            selected = candidate;
            selectedBounds = bounds;
            selectedRendererCount = renderers.Length;
            selectedMaterials = string.Join(",", materials);
        }
        return selected;
    }

    private static Transform FindOfficialForestReferenceBatchedTree(
        Transform sourceRoot,
        out Bounds selectedBounds,
        out string selectedDescription)
    {
        selectedBounds = default;
        selectedDescription = string.Empty;
        if (sourceRoot == null)
            return null;

        Transform selected = null;
        var selectedScore = int.MinValue;
        Transform fallback = null;
        var fallbackScore = int.MinValue;
        // Do not use GetComponentsInChildren here. Its depth-first traversal
        // can exhaust the private probe limit inside the first generated
        // assembly and never reach another tree instance. Afghanistan keeps
        // its authored BRG-ready instances directly below TREES_GENERATED.
        for (var i = 0; i < sourceRoot.childCount; i++)
        {
            var candidate = sourceRoot.GetChild(i);
            if (candidate == null)
                continue;
            var identity = candidate.name ?? string.Empty;
            if (candidate.childCount > NativeFoliageMaximumRenderersPerSource)
                continue;

            // The generated tree component's transform is the instance
            // origin.  Its visual data lives in BRG rather than an ordinary
            // Renderer, so use the known official oak scale only for the
            // private camera framing bounds; it does not modify the map.
            var score = 0;
            if (ContainsAny(identity, "Oak", "White")) score += 10000;
            if (ContainsAny(identity, "Tree", "Pine", "Birch", "Fir", "Spruce", "Cedar")) score += 1500;
            var radialDistance = new Vector2(candidate.position.x, candidate.position.z).magnitude;
            score -= Mathf.RoundToInt(radialDistance * 0.01f);
            if (fallback == null || score > fallbackScore)
            {
                fallback = candidate;
                fallbackScore = score;
            }
            if (!ContainsAny(identity, "Oak", "White", "Tree", "Pine", "Birch", "Fir", "Spruce", "Cedar"))
                continue;
            if (score <= selectedScore)
                continue;
            selectedScore = score;
            selected = candidate;
            selectedBounds = new Bounds(
                candidate.position + Vector3.up * 4.5f,
                new Vector3(8.5f, 9f, 8.5f));
            selectedDescription = "native BRG direct tree instance; renderers are intentionally not resident";
        }
        if (selected == null && fallback != null)
        {
            selected = fallback;
            selectedBounds = new Bounds(
                fallback.position + Vector3.up * 4.5f,
                new Vector3(8.5f, 9f, 8.5f));
            selectedDescription = "native BRG direct vegetation fallback; renderers are intentionally not resident";
        }
        return selected;
    }

    private static bool TryFindOfficialForestReferenceTerrain(Scene sourceScene, out Terrain selectedTerrain, out Bounds selectedBounds)
    {
        selectedTerrain = null;
        selectedBounds = default;
        var selectedArea = 0f;
        foreach (var terrain in Resources.FindObjectsOfTypeAll<Terrain>())
        {
            if (terrain == null || terrain.gameObject == null || terrain.terrainData == null)
                continue;
            if (terrain.gameObject.scene.handle != sourceScene.handle)
                continue;
            var size = terrain.terrainData.size;
            if (size.x < 20f || size.z < 20f)
                continue;
            var area = size.x * size.z;
            if (area <= selectedArea)
                continue;
            selectedArea = area;
            selectedTerrain = terrain;
            selectedBounds = new Bounds(
                terrain.transform.position + new Vector3(size.x * 0.5f, size.y * 0.5f, size.z * 0.5f),
                size);
        }
        return selectedTerrain != null;
    }

    private void FailMapLoad()
    {
        var failureScene = mapDestinationScene;
        if (!failureScene.IsValid() || !failureScene.isLoaded)
            failureScene = FindLoadedTemplateScene();
        if (IsExactStandaloneForestScene(failureScene))
        {
            if (!TryPublishStandaloneRuntimeContractMarker(
                    failureScene,
                    ready: false,
                    out string exactFailureMarkerError))
            {
                log?.LogError(
                    "Forest legacy failure path could not normalize the exact package-scene failure marker: " +
                    exactFailureMarkerError + ".");
            }
        }
        else if (failureScene.IsValid() && failureScene.isLoaded)
            PublishRuntimeContractMarker(failureScene, RuntimeFailureMarkerName);
        else if (mapRoot != null)
            PublishRuntimeContractMarker(mapRoot, RuntimeFailureMarkerName);
        CancelForestPrefabPrefetch("map load failure");
        CancelNativeForestBuild(unloadSourceScene: true);
        nativeForestRequestQueued = false;
        nativeForestRequestDelayFrames = 0;
        directNativeMaterialRebindPending = false;
        directNativeMaterialSourceLoading = false;
        directNativeMaterialLightingSettleFrames = 0;
        directNativeMaterialSourceIndex = 0;
        directNativeMaterialSourceDelayFrames = 0;
        if (mapDestinationScene.IsValid())
            mapLoadFailedSceneHandle = mapDestinationScene.handle;
        mapLoadInProgress = false;
        forestGameplayReady = false;
        deferredForestPveAllPlayersLoaded = false;
        releasingForestPveAllPlayersLoaded = false;
        nativeRaidPveConfigured = false;
        nativeRaidPveSpawnRequested = false;
        nativeRaidDonorCleanupRequested = false;
        nativeRaidForestSpawnInvocation = false;
        suppressedNativeRaidSpawnCalls = 0;
        applied = false;
        mapDestinationScene = default;
        mapApplyQueued = false;
        queuedMapDestinationScene = default;
        mapApplyQueuedAtFrame = -1;
        bundleLoadRequest = null;
        prefabLoadRequest = null;
        prefabLoadStartedAt = -1f;
        prefabLoadStallLogged = false;
        pendingAstarMap = null;
        astarRetryFrames = 0;
        astarInitialDelayFrames = 0;
        ReleaseRuntimeForestTerrainData();
        if (bundle != null)
        {
            try { bundle.Unload(false); }
            catch (Exception ex) { log.LogWarning("Forest bundle failure unload warning: " + ex.Message); }
            bundle = null;
        }
    }

    private void ReleaseRuntimeForestTerrainData()
    {
        if (runtimeForestTerrainData == null)
            return;
        try
        {
            UnityEngine.Object.Destroy(runtimeForestTerrainData);
        }
        catch (Exception ex)
        {
            log?.LogWarning("Runtime TerrainData release warning: " + ex.Message);
        }
        runtimeForestTerrainData = null;
    }

    private bool IsNativeDressingEnabled()
    {
        var environment = Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_NATIVE_DRESSING");
        if (string.Equals(environment, "0", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(environment, "false", StringComparison.OrdinalIgnoreCase))
            return false;
        return !File.Exists(Path.Combine(ModDirectory, "disable_native_dressing.flag"));
    }

    private bool IsDirectNativeMaterialTemplateRebindEnabled()
    {
        // This remains an explicit private diagnostic only.  Loading another
        // scene to obtain Material objects can mutate OPERATOR's global HDRP
        // sky/exposure state, so the playable map uses the audited profiles
        // and its copied original game textures by default. Steam starts the
        // game through a child process, which does not inherit a shell
        // environment variable reliably; the colocated flag makes this
        // diagnostic reproducible through the normal Steam launch path.
        return string.Equals(
                   Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_NATIVE_MATERIAL_TEMPLATES"),
                   "1",
                   StringComparison.OrdinalIgnoreCase) ||
               File.Exists(Path.Combine(ModDirectory, "native_material_templates.flag"));
    }

    private bool IsNativeTerrainBrgGrassAuditEnabled()
    {
        // Keep the first native TerrainBRG conversion opt-in until it has a
        // normal player-camera PVP pass. The ordinary release path retains
        // the fully working direct native grass roots. This audit path builds
        // the exact TerrainData detail/prototype contract used by OPERATOR's
        // TerrainBRGRegisterer without silently replacing grass in a user
        // session before the renderer has been observed on a real camera.
        return File.Exists(Path.Combine(ModDirectory, "native_brg_grass_audit.flag"));
    }

    private bool IsFoliageContractAuditEnabled()
    {
        // This switch is strictly diagnostic. It only writes concise material
        // state to BepInEx\LogOutput.log and never changes an asset, renderer,
        // player, or map layout.
        return File.Exists(Path.Combine(ModDirectory, "foliage_contract_audit.flag"));
    }

    private bool IsSynchronousBundleTestEnabled()
    {
        return File.Exists(Path.Combine(ModDirectory, "sync_bundle.flag"));
    }

    private int ReadForcedSceneFlag()
    {
        try
        {
            for (var i = 0; i < 100; i++)
            {
                if (File.Exists(Path.Combine(ModDirectory, "force_scene_" + i + ".flag")))
                    return i;
            }
        }
        catch (Exception ex)
        {
            log?.LogWarning("Could not inspect force-scene flags: " + ex.Message);
        }
        return -1;
    }

    private void RequestNativeScene(string sceneName, ref bool requested)
    {
        if (requested || SceneManager.GetSceneByName(sceneName).isLoaded)
            return;
        requested = true;
        try
        {
            var operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (sceneName.Equals(ForestSourceScene, StringComparison.OrdinalIgnoreCase))
                forestLoadOperation = operation;
            else
                trenchLoadOperation = operation;
            if (operation == null)
            {
                requested = false;
                log.LogError("Unity returned a null load operation for native source scene: " + sceneName);
                return;
            }
            log.LogInfo("Requested native source scene: " + sceneName);
        }
        catch (Exception ex)
        {
            log.LogError("Could not request native source scene " + sceneName + ": " + ex);
        }
    }

    private void BeginDirectNativeMaterialRebind()
    {
        if (mapRoot == null || directNativeMaterialRebindPending)
            return;

        // A few shared world materials can already be resident when Office is
        // entered. Use those immediately, then load the proven source scene
        // for the remaining grass and bush templates.
        var resident = RebindDirectMaterialsFromResidentAssets(default, out var residentTemplates, out var residentReplacements, out var residentNames);
        if (resident > 0)
        {
            log?.LogInfo(
                "Direct native material rebind from resident assets: templates=" + residentTemplates +
                ", replacements=" + residentReplacements +
                ", materials=" + residentNames + ".");
        }

        directNativeMaterialRebindPending = true;
        directNativeMaterialSourceLoading = false;
        directNativeMaterialSourceIndex = 0;
        // Do not delay a visual repair behind gameplay: this only begins after
        // the map has fully instantiated and all spawn markers were moved.
        directNativeMaterialSourceDelayFrames = 0;
    }

    private void ProcessDirectNativeMaterialRebind()
    {
        if (!directNativeMaterialRebindPending || directNativeMaterialSourceLoading || mapRoot == null)
            return;
        if (directNativeMaterialSourceIndex >= DirectNativeMaterialSourceScenes.Length)
        {
            FinishDirectNativeMaterialRebind();
            return;
        }
        if (directNativeMaterialSourceDelayFrames > 0)
        {
            directNativeMaterialSourceDelayFrames--;
            return;
        }

        var sceneName = DirectNativeMaterialSourceScenes[directNativeMaterialSourceIndex];
        var loaded = SceneManager.GetSceneByName(sceneName);
        if (loaded.IsValid() && loaded.isLoaded)
        {
            CompleteDirectNativeMaterialSource(loaded, unloadWhenComplete: false);
            return;
        }

        try
        {
            var operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (operation == null)
            {
                log?.LogWarning("Could not request native material source scene " + sceneName + "; continuing with the exact-profile fallback.");
                directNativeMaterialSourceIndex++;
                return;
            }
            directNativeMaterialSourceLoading = true;
            log?.LogInfo("Requested native material source scene: " + sceneName + ".");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Could not request native material source scene " + sceneName + ": " + ex.Message);
            directNativeMaterialSourceIndex++;
        }
    }

    private bool TryProcessDirectNativeMaterialSource(Scene scene)
    {
        if (!directNativeMaterialRebindPending || !scene.IsValid() ||
            directNativeMaterialSourceIndex < 0 || directNativeMaterialSourceIndex >= DirectNativeMaterialSourceScenes.Length)
            return false;
        if (!scene.name.Equals(DirectNativeMaterialSourceScenes[directNativeMaterialSourceIndex], StringComparison.OrdinalIgnoreCase))
            return false;

        directNativeMaterialSourceLoading = false;
        CompleteDirectNativeMaterialSource(scene, unloadWhenComplete: true);
        return true;
    }

    private void CompleteDirectNativeMaterialSource(Scene sourceScene, bool unloadWhenComplete)
    {
        var sourceName = directNativeMaterialSourceIndex >= 0 && directNativeMaterialSourceIndex < DirectNativeMaterialSourceScenes.Length
            ? DirectNativeMaterialSourceScenes[directNativeMaterialSourceIndex]
            : sourceScene.name;
        // An additive source scene can render for one frame between
        // sceneLoaded and the later unload call. Suppress only its
        // presentation owners before inspecting its resident Materials so a
        // diagnostic material clone can never introduce a second sun, source
        // volume, camera, or reflection probe into the playable forest.
        // Disabling these components does not invalidate Material assets.
        SuppressNativeMaterialSourcePresentation(sourceScene);
        RebindDirectMaterialsFromResidentAssets(sourceScene, out var templates, out var replacementCount, out var replacementNames);
        log?.LogInfo(
            "Native material source processed: scene=" + sourceName +
            ", usableTemplates=" + templates +
            ", replacements=" + replacementCount +
            ", materials=" + replacementNames + ".");

        directNativeMaterialSourceIndex++;
        directNativeMaterialSourceLoading = false;
        var shouldUnloadSource = unloadWhenComplete && sourceScene.IsValid() && sourceScene.isLoaded &&
                                 (!mapDestinationScene.IsValid() || sourceScene.handle != mapDestinationScene.handle);
        if (shouldUnloadSource)
        {
            // Source volumes are global HDRP state, not part of the material
            // clone.  Remove their lights/probes/volumes before the next render
            // and then unload the scene; otherwise Afghanistan's exposure can
            // bleach the PVP forest even though all cloned textures are valid.
            // Delay the review capture until its high-exposure source volume
            // has actually left the HDRP stack.
            UnloadSourceScene(sourceScene);
        }
        if (directNativeMaterialSourceIndex >= DirectNativeMaterialSourceScenes.Length)
            FinishDirectNativeMaterialRebind(captureReview: !shouldUnloadSource);
    }

    private static bool IsDirectNativeMaterialSourceScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return false;
        foreach (var sourceName in DirectNativeMaterialSourceScenes)
        {
            if (sceneName.Equals(sourceName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void FinishDirectNativeMaterialRebind(bool captureReview = true)
    {
        if (!directNativeMaterialRebindPending)
            return;
        directNativeMaterialRebindPending = false;
        directNativeMaterialSourceLoading = false;
        // Retake the private player-height capture after the exact game
        // materials, rather than the portable proxies, are on the renderers.
        if (captureReview)
            CapturePrivateReviewCameraNow();
        log?.LogInfo("Direct native material-template rebind complete; source scenes were released and the high-detail map remains active.");
    }

    private int RebindDirectMaterialsFromResidentAssets(Scene preferredSourceScene, out int templateCount, out int replacementCount, out string replacementNames)
    {
        templateCount = 0;
        replacementCount = 0;
        replacementNames = "<none>";
        if (mapRoot == null)
            return 0;

        var renderers = mapRoot.GetComponentsInChildren<Renderer>(true);
        var requiredNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var renderer in renderers)
        {
            if (renderer == null)
                continue;
            foreach (var material in renderer.sharedMaterials)
            {
                var originalName = GetOriginalNativeMaterialName(material == null ? null : material.name);
                if (!string.IsNullOrEmpty(originalName))
                    requiredNames.Add(originalName);
            }
        }
        if (requiredNames.Count == 0)
            return 0;

        var templates = new Dictionary<string, List<Material>>(StringComparer.OrdinalIgnoreCase);
        // The bundle's NATIVE_MATERIAL_LIBRARY is intentionally retained in
        // memory so its textures survive AssetBundle.Unload(false). It carries
        // raw names such as "MixedGrass afghan", which made a global resource
        // scan accidentally select that imported fallback before the real
        // source-scene material. Exclude every material owned by this map and
        // insert source-scene renderer materials first.
        var mapMaterialIds = new HashSet<int>();
        foreach (var renderer in renderers)
        {
            if (renderer == null)
                continue;
            foreach (var material in renderer.sharedMaterials)
                if (material != null)
                    mapMaterialIds.Add(material.GetInstanceID());
        }
        var sourceCandidates = 0;
        // A material contract alone is not enough to prove that an extracted
        // grass prefab is the same native rendering unit. During the explicit
        // source-template diagnostic, record the actual OPERATOR renderer /
        // mesh pair that owns MixedGrass so the editable bundle can be
        // compared against real source geometry rather than guessed at.
        var mixedGrassSourceDiagnostics = new List<string>();
        if (preferredSourceScene.IsValid() && preferredSourceScene.isLoaded)
        {
            if (IsDirectNativeMaterialTemplateRebindEnabled())
                LogNativeTerrainVegetationSource(preferredSourceScene);
            try
            {
                foreach (var root in preferredSourceScene.GetRootGameObjects())
                {
                    foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    {
                        if (renderer == null)
                            continue;
                        foreach (var material in renderer.sharedMaterials)
                        {
                            if (material != null &&
                                material.name.Equals("MixedGrass afghan", StringComparison.OrdinalIgnoreCase) &&
                                mixedGrassSourceDiagnostics.Count < 12)
                            {
                                Mesh mesh = null;
                                if (renderer is SkinnedMeshRenderer skinnedRenderer)
                                    mesh = skinnedRenderer.sharedMesh;
                                else
                                {
                                    var filter = renderer.GetComponent<MeshFilter>();
                                    if (filter != null)
                                        mesh = filter.sharedMesh;
                                }
                                var componentNames = new List<string>();
                                foreach (var component in renderer.GetComponents<Component>())
                                {
                                    if (component == null)
                                        continue;
                                    var componentName = component.GetType().FullName ?? component.GetType().Name;
                                    if (!componentNames.Contains(componentName))
                                        componentNames.Add(componentName);
                                }
                                mixedGrassSourceDiagnostics.Add(
                                    "object=" + renderer.gameObject.name +
                                    ",renderer=" + renderer.GetType().FullName +
                                    ",mesh=" + (mesh == null ? "<none>" : mesh.name + "/v" + mesh.vertexCount) +
                                    ",bounds=" + renderer.bounds.size +
                                    ",components=" + string.Join(",", componentNames));
                            }
                            if (!IsUsableNativeMaterialTemplate(material, requiredNames, mapMaterialIds))
                                continue;
                            AddNativeMaterialTemplate(templates, material);
                            sourceCandidates++;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                log?.LogWarning("Could not enumerate native source-scene material templates: " + ex.Message);
            }
        }
        try
        {
            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (!IsUsableNativeMaterialTemplate(material, requiredNames, mapMaterialIds))
                    continue;
                AddNativeMaterialTemplate(templates, material);
            }
        }
        catch (Exception ex)
        {
            log?.LogWarning("Could not enumerate resident OPERATOR material templates: " + ex.Message);
            return 0;
        }

        templateCount = templates.Count;
        if (templateCount == 0)
            return 0;

        var clonedByTemplate = new Dictionary<int, Material>();
        var replacedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var contractAudits = new List<string>();
        foreach (var renderer in renderers)
        {
            if (renderer == null)
                continue;
            var materials = renderer.sharedMaterials;
            var changed = false;
            for (var index = 0; index < materials.Length; index++)
            {
                var source = materials[index];
                var originalName = GetOriginalNativeMaterialName(source == null ? null : source.name);
                if (string.IsNullOrEmpty(originalName) || !templates.TryGetValue(originalName, out var candidates))
                    continue;

                Material template = null;
                foreach (var candidate in candidates)
                {
                    if (NativeMaterialTemplateMatches(source, candidate))
                    {
                        template = candidate;
                        break;
                    }
                }
                if (template == null)
                    continue;

                var templateId = template.GetInstanceID();
                if (!clonedByTemplate.TryGetValue(templateId, out var clone) || clone == null)
                {
                    if (contractAudits.Count < 6)
                    {
                        contractAudits.Add(
                            originalName + "[fallback=" + DescribeNativeMaterialContract(source) +
                            ",source=" + DescribeNativeMaterialContract(template) + "]");
                    }
                    clone = OwnRuntimeMaterial(new Material(template)
                    {
                        name = "MOD_NATIVE_TEMPLATE_" + template.name
                    });
                    clonedByTemplate[templateId] = clone;
                }
                if (materials[index] == clone)
                    continue;
                materials[index] = clone;
                changed = true;
                replacementCount++;
                replacedNames.Add(template.name);
            }
            if (changed)
                renderer.sharedMaterials = materials;
        }

        replacementNames = replacedNames.Count == 0 ? "<none>" : string.Join(",", replacedNames);
        if (contractAudits.Count > 0)
            log?.LogInfo("Exact native material contract audit: " + string.Join("; ", contractAudits));
        if (preferredSourceScene.IsValid() && preferredSourceScene.isLoaded)
        {
            if (mixedGrassSourceDiagnostics.Count > 0)
                log?.LogInfo("Native MixedGrass renderer/mesh audit: " + string.Join("; ", mixedGrassSourceDiagnostics));
            log?.LogInfo("Exact native material source candidates: scene=" + preferredSourceScene.name + ", rendererSlots=" + sourceCandidates + ", uniqueTemplates=" + templateCount + ".");
        }
        return replacementCount;
    }

    // Native foliage in current OPERATOR maps is often emitted by
    // TerrainBRGRegisterer / BatchRendererGroup rather than a Renderer-owned
    // GameObject. This private audit records the real TerrainData prototype
    // closure and the registerer's serialized/runtime contract before any
    // authoring change is made. It intentionally does not mutate the source
    // terrain, clone its data, or run outside the private native-material
    // diagnostic switch.
    private void LogNativeTerrainVegetationSource(Scene sourceScene)
    {
        try
        {
            var terrainEntries = new List<string>();
            foreach (var terrain in Resources.FindObjectsOfTypeAll<Terrain>())
            {
                if (terrain == null || terrain.gameObject == null || terrain.gameObject.scene.handle != sourceScene.handle)
                    continue;
                var data = terrain.terrainData;
                if (data == null)
                {
                    terrainEntries.Add(terrain.name + "[terrainData=<null>]");
                    continue;
                }

                var componentNames = new List<string>();
                var brgContracts = new List<string>();
                foreach (var component in terrain.GetComponents<Component>())
                {
                    if (component == null)
                        continue;
                    var componentName = component.GetType().FullName ?? component.GetType().Name;
                    if (!componentNames.Contains(componentName))
                        componentNames.Add(componentName);
                    if (string.Equals(componentName, "BRGInstancedRenderer.TerrainBRGRegisterer", StringComparison.Ordinal))
                        brgContracts.Add(DescribeTerrainBrgRegistererContract(component));
                }

                var details = data.detailPrototypes;
                var detailEntries = new List<string>();
                for (var detailIndex = 0; details != null && detailIndex < details.Length; detailIndex++)
                {
                    var prototype = details[detailIndex];
                    if (prototype == null)
                        continue;
                    var prefab = prototype.prototype;
                    var texture = prototype.prototypeTexture;
                    var prototypeRenderers = prefab == null
                        ? Array.Empty<Renderer>()
                        : prefab.GetComponentsInChildren<Renderer>(true);
                    var rendererClosure = new List<string>();
                    foreach (var renderer in prototypeRenderers)
                    {
                        if (renderer == null || rendererClosure.Count >= 4)
                            continue;
                        Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                        var materialNames = new List<string>();
                        foreach (var material in renderer.sharedMaterials)
                        {
                            if (material != null && materialNames.Count < 3)
                                materialNames.Add(material.name);
                        }
                        rendererClosure.Add(
                            renderer.gameObject.name + "/" + renderer.GetType().Name +
                            ":mesh=" + (mesh == null ? "<none>" : mesh.name + "/v" + mesh.vertexCount) +
                            ",materials=" + (materialNames.Count == 0 ? "<none>" : string.Join(",", materialNames)));
                    }
                    detailEntries.Add(
                        detailIndex + ":prefab=" + (prefab == null ? "<null>" : prefab.name) +
                        ",texture=" + (texture == null ? "<null>" : texture.name) +
                        ",meshMode=" + prototype.usePrototypeMesh +
                        ",size=" + prototype.minWidth.ToString("F2") + ".." + prototype.maxWidth.ToString("F2") +
                        "x" + prototype.minHeight.ToString("F2") + ".." + prototype.maxHeight.ToString("F2") +
                        ",align=" + prototype.alignToGround.ToString("F2") +
                        ",jitter=" + prototype.positionJitter.ToString("F2") +
                        ",renderers=" + (rendererClosure.Count == 0 ? "<none>" : string.Join("|", rendererClosure)));
                }

                var trees = data.treePrototypes;
                var treeEntries = new List<string>();
                for (var treeIndex = 0; trees != null && treeIndex < trees.Length; treeIndex++)
                {
                    var prototype = trees[treeIndex];
                    if (prototype == null)
                        continue;
                    var prefab = prototype.prefab;
                    treeEntries.Add(
                        treeIndex + ":prefab=" + (prefab == null ? "<null>" : prefab.name) +
                        ",bend=" + prototype.bendFactor.ToString("F2") +
                        ",navMeshLod=" + prototype.navMeshLod);
                }

                terrainEntries.Add(
                    terrain.name +
                    "[size=" + data.size +
                    ",detail=" + data.detailWidth + "x" + data.detailHeight +
                    ",detailResolution=" + data.detailResolution + "/" + data.detailResolutionPerPatch +
                    ",detailPrototypes=" + (details == null ? 0 : details.Length) +
                    ",treePrototypes=" + (trees == null ? 0 : trees.Length) +
                    ",treeInstances=" + data.treeInstanceCount +
                    ",components=" + string.Join(",", componentNames) +
                    ",terrainBrg=" + (brgContracts.Count == 0 ? "<none>" : string.Join("|", brgContracts)) +
                    ",detailClosure=" + (detailEntries.Count == 0 ? "<none>" : string.Join(";", detailEntries)) +
                    ",treeClosure=" + (treeEntries.Count == 0 ? "<none>" : string.Join(";", treeEntries)) + "]");
            }
            log?.LogInfo(
                "Native terrain vegetation audit: scene=" + sourceScene.name +
                ",terrains=" + terrainEntries.Count +
                ",entries=" + (terrainEntries.Count == 0 ? "<none>" : string.Join(" || ", terrainEntries)) + ".");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Native terrain vegetation audit failed for " + sourceScene.name + ": " + ex.Message);
        }
    }

    private static string DescribeTerrainBrgRegistererContract(Component registerer)
    {
        if (registerer == null)
            return "<null>";
        var type = registerer.GetType();
        // The first six names are authoring/configuration controls; the
        // remaining values prove that the game's renderer initialized its
        // detail/tree path on the currently resident source terrain. Do not
        // assume defaults or copy an unobserved streaming policy into a
        // custom map.
        var memberNames = new[]
        {
            "disableBuiltInRendering", "snapCrossfadeOnStart", "detailChunkSize",
            "preservePrototypeLayers", "useStreaming", "useUnityTransforms",
            "_detailDistance", "_detailResolution", "_detailResolutionPerPatch",
            "_detailsInitialized", "_cachedRelevantLayerCount", "_useCoverageMode",
            "_totalLoadedDetailInstances", "_patchCount", "_patchWorldSize",
            "_patchWorldSizeZ", "treeChunkSize", "_treesRegistered", "_totalTreeInstances"
        };
        var values = new List<string>(memberNames.Length);
        foreach (var memberName in memberNames)
            values.Add(memberName + "=" + DescribeBrgAuditValue(ReadReflectedMember(type, registerer, memberName)));
        return type.FullName + "{" + string.Join(",", values) + "}";
    }

    private static string DescribeBrgAuditValue(object value)
    {
        if (value == null)
            return "<unreadable>";
        if (value is float floatValue)
            return floatValue.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        if (value is double doubleValue)
            return doubleValue.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        if (value is Vector3 vector)
            return "(" + vector.x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                   "," + vector.y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) +
                   "," + vector.z.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ")";
        return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "<unreadable>";
    }

    private static bool IsUsableNativeMaterialTemplate(Material material, HashSet<string> requiredNames, HashSet<int> mapMaterialIds)
    {
        return material != null && material.shader != null &&
               !mapMaterialIds.Contains(material.GetInstanceID()) &&
               requiredNames.Contains(material.name) &&
               !material.name.StartsWith("MOD_", StringComparison.OrdinalIgnoreCase);
    }

    private static void AddNativeMaterialTemplate(Dictionary<string, List<Material>> templates, Material material)
    {
        if (!templates.TryGetValue(material.name, out var entries))
        {
            entries = new List<Material>(2);
            templates[material.name] = entries;
        }
        foreach (var existing in entries)
            if (existing == material)
                return;
        entries.Add(material);
    }

    private static string DescribeNativeMaterialContract(Material material)
    {
        if (material == null)
            return "<null>";
        var fields = new[]
        {
            "_AlphaCutoff", "_AlphaCutoffEnable", "_Alpha_Cutoff_Far", "_Alpha_Cutoff_Far_Distance",
            "_SurfaceType", "_BlendMode", "_ZWrite", "_CullMode", "_CullModeForward",
            "_DoubleSidedEnable", "_DoubleSidedNormalMode", "_MaterialTypeMask", "_RenderQueueType",
            "_UseShadowThreshold", "_SupportDecals", "_Colour_Brightness", "_TransmissionEnable"
        };
        var values = new List<string>(fields.Length + 6);
        foreach (var field in fields)
        {
            if (material.HasProperty(field))
                values.Add(field + "=" + material.GetFloat(field).ToString("0.###"));
        }
        values.Add("queue=" + material.renderQueue);
        values.Add("tag=" + material.GetTag("RenderType", false, "<none>"));
        values.Add("alphaTest=" + material.IsKeywordEnabled("_ALPHATEST_ON"));
        values.Add("doubleSided=" + material.IsKeywordEnabled("_DOUBLESIDED_ON"));
        return string.Join(",", values);
    }

    private void SuppressNativeMaterialSourcePresentation(Scene sourceScene)
    {
        if (!sourceScene.IsValid() || !sourceScene.isLoaded)
            return;
        var volumes = 0;
        var lights = 0;
        var cameras = 0;
        var probes = 0;
        try
        {
            foreach (var root in sourceScene.GetRootGameObjects())
            {
                foreach (var volume in root.GetComponentsInChildren<Volume>(true))
                {
                    if (volume == null || !volume.enabled)
                        continue;
                    volume.enabled = false;
                    volumes++;
                }
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    if (light == null || !light.enabled)
                        continue;
                    light.enabled = false;
                    lights++;
                }
                foreach (var camera in root.GetComponentsInChildren<Camera>(true))
                {
                    if (camera == null || !camera.enabled)
                        continue;
                    camera.enabled = false;
                    cameras++;
                }
                foreach (var probe in root.GetComponentsInChildren<ReflectionProbe>(true))
                {
                    if (probe == null || !probe.enabled)
                        continue;
                    probe.enabled = false;
                    probes++;
                }
            }
            log?.LogInfo(
                "Native material source presentation suppressed before unload: scene=" + sourceScene.name +
                ", volumes=" + volumes + ", lights=" + lights + ", cameras=" + cameras + ", reflectionProbes=" + probes + ".");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Could not suppress native material source presentation: " + ex.Message);
        }
    }

    private static string GetOriginalNativeMaterialName(string materialName)
    {
        if (string.IsNullOrEmpty(materialName))
            return null;
        var name = materialName;
        const string templatePrefix = "MOD_NATIVE_TEMPLATE_";
        if (name.StartsWith(templatePrefix, StringComparison.OrdinalIgnoreCase))
            return name.Substring(templatePrefix.Length);
        // The first repair stage replaces each bundle proxy with an instance
        // from NATIVE_MATERIAL_LIBRARY.  Those instances deliberately carry a
        // different prefix from the source proxy so they are easy to audit in
        // a live game.  The exact-source rebinder must still recover the
        // original OPERATOR material identity here; otherwise it sees no
        // required names, reports zero usable templates and leaves foliage on
        // the reconstructed fallback instead of the resident game material.
        const string libraryPrefix = "MOD_NATIVE_LIBRARY_";
        if (name.StartsWith(libraryPrefix, StringComparison.OrdinalIgnoreCase))
            return name.Substring(libraryPrefix.Length);
        if (name.StartsWith("MOD_", StringComparison.OrdinalIgnoreCase))
            name = name.Substring("MOD_".Length);
        const string proxyPrefix = "NATIVE_PROXY_";
        return name.StartsWith(proxyPrefix, StringComparison.OrdinalIgnoreCase)
            ? name.Substring(proxyPrefix.Length)
            : null;
    }

    private static bool NativeMaterialTemplateMatches(Material source, Material template)
    {
        if (source == null || template == null || template.shader == null)
            return false;
        var sourceBase = FindFirstMaterialTexture(source, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap");
        var templateBase = FindFirstMaterialTexture(template, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap");
        return sourceBase != null && templateBase != null &&
               sourceBase.name.Equals(templateBase.name, StringComparison.OrdinalIgnoreCase);
    }

    private void QueueNativeForestLoad()
    {
        if (forestRequested || forestDressed || nativeForestRequestQueued)
            return;
        nativeForestRequestQueued = true;
        nativeForestRequestDelayFrames = forcedSceneIndex >= 0 ? 0 : NativeForestRequestDelayFrames;
        log.LogInfo($"Native Afghanistan forest queued after {nativeForestRequestDelayFrames} rendered frames so PVP Office can finish initializing first.");
    }

    private void ProcessNativeForestLoad()
    {
        if (!nativeForestRequestQueued)
            return;
        if (mapRoot == null)
        {
            nativeForestRequestQueued = false;
            nativeForestRequestDelayFrames = 0;
            return;
        }
        if (nativeForestRequestDelayFrames > 0)
        {
            nativeForestRequestDelayFrames--;
            return;
        }

        nativeForestRequestQueued = false;
        var loaded = SceneManager.GetSceneByName(ForestSourceScene);
        if (loaded.IsValid() && loaded.isLoaded)
        {
            if (!forestDressed)
                DressNativeForest(loaded);
            return;
        }
        RequestNativeScene(ForestSourceScene, ref forestRequested);
    }

    private void DressNativeForest(Scene sourceScene)
    {
        if (mapRoot == null)
        {
            log.LogWarning("Native forest finished after the destination map was unloaded; discarding source scene.");
            UnloadSourceScene(sourceScene);
            return;
        }
        var sourceRoot = FindRoot(sourceScene, "TREES_GENERATED");
        if (sourceRoot == null)
        {
            log.LogError("Native forest scene did not expose TREES_GENERATED.");
            UnloadSourceScene(sourceScene);
            return;
        }

        CollectNativeFoliageSources(sourceRoot.transform);
        CollectNativeSandbagSources(sourceScene);
        if (nativeTreeSources.Count == 0)
        {
            log.LogError("Native forest scene exposed no cloneable tree sources.");
            UnloadSourceScene(sourceScene);
            return;
        }
        if (nativeUnderstorySources.Count == 0)
            nativeUnderstorySources.AddRange(nativeTreeSources);

        nativeFoliagePlacements.Clear();
        nativeFoliageUsesManualLayout = TryLoadManualNativeForestLayout(nativeFoliagePlacements, out var manualLayoutDetail);
        if (!nativeFoliageUsesManualLayout)
        {
            var slotRoot = mapRoot.transform.Find("NATIVE_FOREST_SLOTS");
            if (slotRoot == null)
            {
                log.LogError("Hilly forest bundle has no NATIVE_FOREST_SLOTS root.");
                UnloadSourceScene(sourceScene);
                return;
            }
            foreach (var slot in slotRoot.GetComponentsInChildren<Transform>(true))
            {
                if (slot == slotRoot)
                    continue;
                var isTree = slot.name.StartsWith("NATIVE_TREE_SLOT_", StringComparison.OrdinalIgnoreCase);
                var isUnderstory = slot.name.StartsWith("NATIVE_UNDERSTORY_SLOT_", StringComparison.OrdinalIgnoreCase);
                if (!isTree && !isUnderstory)
                    continue;
                nativeFoliagePlacements.Add(new NativeFoliagePlacement
                {
                    Kind = isUnderstory ? NativePlacementKind.Understory : NativePlacementKind.Tree,
                    LocalPosition = mapRoot.transform.InverseTransformPoint(slot.position),
                    LocalRotation = Quaternion.Inverse(mapRoot.transform.rotation) * slot.rotation,
                    LocalScale = slot.localScale,
                    SourceKey = null
                });
            }
            manualLayoutDetail = "generated bundle placement slots";
        }
        if (nativeFoliagePlacements.Count == 0)
        {
            log.LogError("Hilly forest has no native foliage placements. Add trees in the Unity authoring scene or rebuild the bundle slots.");
            UnloadSourceScene(sourceScene);
            return;
        }

        ApplyNativeGroundMaterial(sourceScene);
        HideNativeSourceScene(sourceScene);
        if (nativeFoliageRoot != null)
            UnityEngine.Object.Destroy(nativeFoliageRoot);
        nativeFoliageRoot = new GameObject("NATIVE_AfghanistanForest_Foliage");
        nativeFoliageRoot.transform.SetParent(mapRoot.transform, false);
        nativeFoliageSourceScene = sourceScene;
        nativeFoliageSlotIndex = 0;
        nativeFoliageColliders = 0;
        nativeFoliageGroundAligned = 0;
        nativeFoliageRejectedByGroundAlignment = 0;
        nativeFoliageLargestGroundCorrection = 0f;
        nativeFoliageMatchedManualSources = 0;
        nativeFoliageMissingManualSources = 0;
        forestDressed = true;
        var needsSandbags = nativeFoliagePlacements.Exists(placement => placement.Kind == NativePlacementKind.Sandbag);
        log.LogInfo($"Native forest source prepared: treeSources={nativeTreeSources.Count}, understorySources={nativeUnderstorySources.Count}, sandbagSources={nativeSandbagSources.Count}, placements={nativeFoliagePlacements.Count}, layout={manualLayoutDetail}. Streaming {NativeFoliageInstancesPerTick} instances per tick.");
        if (needsSandbags && nativeSandbagSources.Count == 0)
        {
            nativeFoliageWaitingForSandbags = true;
            log.LogInfo("Manual layout contains sandbags; requesting TrenchMap to obtain complete installed-game sandbag prefabs before placement streaming begins.");
            RequestNativeScene(TrenchSourceScene, ref trenchRequested);
            return;
        }
        BeginNativeFoliageBuild();
    }

    private void CollectNativeFoliageSources(Transform sourceRoot)
    {
        nativeTreeSources.Clear();
        nativeUnderstorySources.Clear();
        nativeTreeSourcesByKey.Clear();
        nativeUnderstorySourcesByKey.Clear();
        var knownNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var inspected = 0;
        for (var i = 0; i < sourceRoot.childCount; i++)
        {
            if (inspected++ >= NativeFoliagePaletteSearchLimit ||
                (nativeTreeSources.Count >= 96 && nativeUnderstorySources.Count >= 48))
                break;
            TryAddNativeFoliageSource(sourceRoot.GetChild(i), knownNames);
        }

        // Some native maps nest their individual tree instances one layer below
        // a biome/group object. Fall back to the full hierarchy only when the
        // direct source list did not give us a usable palette.
        if (nativeTreeSources.Count < 8)
        {
            foreach (var candidate in sourceRoot.GetComponentsInChildren<Transform>(true))
            {
                if (inspected++ >= NativeFoliagePaletteSearchLimit * 2)
                    break;
                if (candidate != sourceRoot)
                    TryAddNativeFoliageSource(candidate, knownNames);
                if (nativeTreeSources.Count >= 96 && nativeUnderstorySources.Count >= 48)
                    break;
            }
        }

        if (nativeTreeSources.Count == 0 && nativeUnderstorySources.Count > 0)
            log.LogWarning("Native foliage scan found only short understory candidates; refusing to substitute them for full-height trees.");
    }

    private void CollectNativeSandbagSources(Scene sourceScene)
    {
        nativeSandbagSources.Clear();
        nativeSandbagSourcesByKey.Clear();
        var knownKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var inspected = 0;
        foreach (var root in sourceScene.GetRootGameObjects())
        {
            foreach (var candidate in root.GetComponentsInChildren<Transform>(true))
            {
                if (inspected++ >= NativeFoliagePaletteSearchLimit * 6 || nativeSandbagSources.Count >= 24)
                    break;
                var filter = candidate == null ? null : candidate.GetComponent<MeshFilter>();
                var mesh = filter == null ? null : filter.sharedMesh;
                if (mesh == null || !ContainsAny((candidate.name ?? string.Empty) + " " + (mesh.name ?? string.Empty), "Sandbag", "SandBag"))
                    continue;
                TryAddNativeSandbagSource(FindNativeSandbagAssemblyRoot(candidate), knownKeys);
            }
            if (inspected >= NativeFoliagePaletteSearchLimit * 6 || nativeSandbagSources.Count >= 24)
                break;
        }
        if (nativeSandbagSources.Count > 0)
            log.LogInfo("Native sandbag source scan: sources=" + nativeSandbagSources.Count + ".");
    }

    private static Transform FindNativeSandbagAssemblyRoot(Transform candidate)
    {
        var current = candidate;
        for (var depth = 0; current != null && depth < 6; depth++)
        {
            if (current.GetComponent<LODGroup>() != null)
                return current;
            current = current.parent;
        }
        return candidate;
    }

    private void TryAddNativeSandbagSource(Transform candidate, HashSet<string> knownKeys)
    {
        if (candidate == null || candidate.gameObject == null)
            return;
        var renderers = candidate.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0 || renderers.Length > NativeFoliageMaximumRenderersPerSource)
            return;
        var key = BuildNativeFoliageSourceKey(candidate.gameObject);
        if (string.IsNullOrWhiteSpace(key) || !knownKeys.Add(key))
            return;
        var hasSandbagMesh = false;
        foreach (var renderer in renderers)
        {
            if (renderer == null)
                continue;
            var filter = renderer.GetComponent<MeshFilter>();
            var mesh = filter == null ? null : filter.sharedMesh;
            if (mesh != null && ContainsAny(mesh.name, "Sandbag", "SandBag"))
            {
                hasSandbagMesh = true;
                break;
            }
        }
        if (!hasSandbagMesh)
            return;
        nativeSandbagSources.Add(candidate.gameObject);
        RegisterNativeFoliageSource(nativeSandbagSourcesByKey, key, candidate.gameObject);
    }

    private void BeginNativeFoliageBuild()
    {
        nativeFoliageWaitingForSandbags = false;
        if (nativeFoliagePlacements.Count == 0)
        {
            nativeFoliageBuildInProgress = false;
            return;
        }
        nativeFoliageBuildInProgress = true;
    }

    private void TryAddNativeFoliageSource(Transform candidate, HashSet<string> knownNames)
    {
        if (candidate == null || candidate.gameObject == null)
            return;
        var name = candidate.name ?? string.Empty;
        var isTreeName = ContainsAny(name, "Tree", "Poplar", "Pine", "Oak", "Birch", "Fir", "Spruce", "Cedar");
        var isUnderstoryName = ContainsAny(name, "Bush", "Barberry", "Shrub", "Plant", "Foliage", "Grass", "Fern");
        if (!isTreeName && !isUnderstoryName)
            return;
        // A biome/group parent can contain hundreds of plants.  It is not a
        // reusable tree prefab, and cloning it caused the earlier low, bushy
        // results.  Restrict the palette to individual visual assemblies.
        if (candidate.childCount > NativeFoliageMaximumRenderersPerSource)
            return;
        var renderers = candidate.GetComponentsInChildren<Renderer>(true);
        var rendererCount = renderers.Length;
        if (rendererCount == 0 || rendererCount > NativeFoliageMaximumRenderersPerSource)
            return;

        var hasBounds = false;
        var bounds = new Bounds();
        for (var i = 0; i < renderers.Length; i++)
        {
            var renderer = renderers[i];
            if (renderer == null)
                continue;
            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }
        if (!hasBounds)
            return;

        var rendererHeight = bounds.size.y;
        var sourceKey = BuildNativeFoliageSourceKey(candidate.gameObject);
        var signature = string.IsNullOrWhiteSpace(sourceKey)
            ? name + ":" + rendererCount + ":" + Mathf.RoundToInt(rendererHeight * 10f)
            : sourceKey;
        if (!knownNames.Add(signature))
            return;

        if (isTreeName && rendererHeight >= NativeTreeMinimumRendererHeight)
        {
            if (nativeTreeSources.Count < 128)
            {
                nativeTreeSources.Add(candidate.gameObject);
                RegisterNativeFoliageSource(nativeTreeSourcesByKey, sourceKey, candidate.gameObject);
            }
            return;
        }

        if (isUnderstoryName && rendererHeight <= NativeUnderstoryMaximumRendererHeight)
        {
            if (nativeUnderstorySources.Count < 64)
            {
                nativeUnderstorySources.Add(candidate.gameObject);
                RegisterNativeFoliageSource(nativeUnderstorySourcesByKey, sourceKey, candidate.gameObject);
            }
        }
    }

    private bool TryLoadManualNativeForestLayout(List<NativeFoliagePlacement> target, out string detail)
    {
        detail = "no manual layout file";
        var layoutPath = Path.Combine(ModDirectory, NativeForestLayoutFileName);
        if (!File.Exists(layoutPath))
            return false;
        try
        {
            var json = File.ReadAllText(layoutPath);
            var document = JsonSerializer.Deserialize<ForestLayoutDocument>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            if (document == null || document.version != 1 || document.placements == null)
            {
                log.LogWarning("Manual forest layout is invalid or uses an unsupported version; retaining the generated bundle slots.");
                return false;
            }

            var skipped = 0;
            foreach (var entry in document.placements)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.sourceKey) ||
                    !IsFinite(entry.positionX) || !IsFinite(entry.positionY) || !IsFinite(entry.positionZ) ||
                    !IsFinite(entry.rotationX) || !IsFinite(entry.rotationY) || !IsFinite(entry.rotationZ) ||
                    !IsFinite(entry.scaleX) || !IsFinite(entry.scaleY) || !IsFinite(entry.scaleZ) ||
                    entry.scaleX <= 0.01f || entry.scaleY <= 0.01f || entry.scaleZ <= 0.01f ||
                    entry.scaleX > 10f || entry.scaleY > 10f || entry.scaleZ > 10f)
                {
                    skipped++;
                    continue;
                }
                target.Add(new NativeFoliagePlacement
                {
                    Kind = ParseNativePlacementKind(entry.placementKind, entry.isUnderstory),
                    LocalPosition = new Vector3(entry.positionX, entry.positionY, entry.positionZ),
                    LocalRotation = Quaternion.Euler(entry.rotationX, entry.rotationY, entry.rotationZ),
                    LocalScale = new Vector3(entry.scaleX, entry.scaleY, entry.scaleZ),
                    SourceKey = entry.sourceKey.Trim()
                });
            }
            if (target.Count == 0)
            {
                log.LogWarning("Manual forest layout contained no usable placements; retaining the generated bundle slots.");
                return false;
            }
            detail = "manual Unity layout " + Path.GetFileName(layoutPath) + " (accepted=" + target.Count + ", skipped=" + skipped + ")";
            return true;
        }
        catch (Exception ex)
        {
            target.Clear();
            log.LogWarning("Could not read manual forest layout; retaining the generated bundle slots: " + ex.Message);
            return false;
        }
    }

    private GameObject ResolveNativeFoliageSource(NativeFoliagePlacement placement, List<GameObject> fallbackSources, int placementIndex)
    {
        if (!string.IsNullOrWhiteSpace(placement.SourceKey))
        {
            var keyedSources = placement.Kind == NativePlacementKind.Sandbag
                ? nativeSandbagSourcesByKey
                : placement.Kind == NativePlacementKind.Understory
                    ? nativeUnderstorySourcesByKey
                    : nativeTreeSourcesByKey;
            if (keyedSources.TryGetValue(placement.SourceKey, out var keyedSource) && keyedSource != null)
            {
                nativeFoliageMatchedManualSources++;
                return keyedSource;
            }
            nativeFoliageMissingManualSources++;
        }
        var sourceIndex = (int)(((uint)(placementIndex * 1103515245 + 12345)) % (uint)fallbackSources.Count);
        return fallbackSources[sourceIndex];
    }

    private static NativePlacementKind ParseNativePlacementKind(string value, bool isUnderstory)
    {
        if (string.Equals(value, "sandbag", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "sandbags", StringComparison.OrdinalIgnoreCase))
            return NativePlacementKind.Sandbag;
        if (string.Equals(value, "understory", StringComparison.OrdinalIgnoreCase) || isUnderstory)
            return NativePlacementKind.Understory;
        return NativePlacementKind.Tree;
    }

    private static void RegisterNativeFoliageSource(Dictionary<string, GameObject> target, string sourceKey, GameObject source)
    {
        if (string.IsNullOrWhiteSpace(sourceKey) || source == null || target.ContainsKey(sourceKey))
            return;
        target.Add(sourceKey, source);
    }

    private static string BuildNativeFoliageSourceKey(GameObject source)
    {
        if (source == null)
            return null;
        var tokens = new List<string>();
        foreach (var renderer in source.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null)
                continue;
            var meshFilter = renderer.GetComponent<MeshFilter>();
            var mesh = meshFilter == null ? null : meshFilter.sharedMesh;
            var skinned = renderer as SkinnedMeshRenderer;
            if (mesh == null && skinned != null)
                mesh = skinned.sharedMesh;
            var token = NormalizeNativeFoliageToken(mesh == null ? renderer.name : mesh.name);
            if (!string.IsNullOrWhiteSpace(token))
                tokens.Add(token);
        }
        if (tokens.Count == 0)
            return null;
        tokens.Sort(StringComparer.Ordinal);
        return "opmesh-v1-" + Fnv1a32(string.Join("|", tokens)).ToString("X8");
    }

    private static uint Fnv1a32(string value)
    {
        unchecked
        {
            var hash = 2166136261u;
            foreach (var character in value)
            {
                hash ^= character;
                hash *= 16777619u;
            }
            return hash;
        }
    }

    private static string NormalizeNativeFoliageToken(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;
        var buffer = new char[value.Length];
        var count = 0;
        foreach (var character in value)
            if (char.IsLetterOrDigit(character)) buffer[count++] = char.ToLowerInvariant(character);
        return new string(buffer, 0, count);
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private void ApplyNativeGroundMaterial(Scene sourceScene)
    {
        var grassMaterial = FindNativeSurfaceMaterial(sourceScene, NativeSurfaceKind.Grass);
        var dirtMaterial = FindNativeSurfaceMaterial(sourceScene, NativeSurfaceKind.Dirt);
        var rockMaterial = FindNativeSurfaceMaterial(sourceScene, NativeSurfaceKind.Rock);
        var grassRebound = 0;
        var dirtRebound = 0;
        var rockRebound = 0;
        foreach (var renderer in mapRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null)
                continue;
            var name = renderer.gameObject.name ?? string.Empty;
            if (name.Contains("NATIVE_Ground_HillyTerrain", StringComparison.OrdinalIgnoreCase))
            {
                if (grassMaterial == null)
                    continue;
                renderer.sharedMaterial = grassMaterial;
                grassRebound++;
            }
            else if (name.Contains("NATIVE_Ground_DirtPatches", StringComparison.OrdinalIgnoreCase))
            {
                if (dirtMaterial == null)
                    continue;
                renderer.sharedMaterial = dirtMaterial;
                dirtRebound++;
            }
            else if (name.Contains("NATIVE_Ground_RockPatches", StringComparison.OrdinalIgnoreCase))
            {
                if (rockMaterial == null)
                    continue;
                renderer.sharedMaterial = rockMaterial;
                rockRebound++;
            }
        }
        log.LogInfo(
            "Native forest surface materials applied: " +
            "grass=" + DescribeNativeSurfaceMaterial(grassMaterial) + " (renderers=" + grassRebound + "), " +
            "dirt=" + DescribeNativeSurfaceMaterial(dirtMaterial) + " (renderers=" + dirtRebound + "), " +
            "rock=" + DescribeNativeSurfaceMaterial(rockMaterial) + " (renderers=" + rockRebound + ").");
    }

    private static Material FindNativeSurfaceMaterial(Scene sourceScene, NativeSurfaceKind kind)
    {
        Material best = null;
        var bestScore = int.MinValue;
        if (sourceScene.IsValid() && sourceScene.isLoaded)
        {
            foreach (var root in sourceScene.GetRootGameObjects())
            {
                foreach (var terrain in root.GetComponentsInChildren<Terrain>(true))
                {
                    if (terrain != null && terrain.materialTemplate != null)
                        ConsiderNativeSurfaceMaterial(terrain.gameObject.name, terrain.materialTemplate, kind == NativeSurfaceKind.Grass ? 10000 : 800, kind, ref best, ref bestScore);
                }
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null || renderer.sharedMaterial == null)
                        continue;
                    var material = renderer.sharedMaterial;
                    var identity = (renderer.gameObject.name ?? string.Empty) + " " + (material.name ?? string.Empty);
                    ConsiderNativeSurfaceMaterial(identity, material, 0, kind, ref best, ref bestScore);
                }
            }
        }

        // World materials are often held by BRG/Terrain data rather than a
        // regular Renderer.  They are still resident at runtime, so search the
        // loaded material set after the source-scene pass.  Exact OPERATOR
        // names win decisively over generic assets or the bundle fallbacks.
        try
        {
            foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (material == null)
                    continue;
                ConsiderNativeSurfaceMaterial(material.name ?? string.Empty, material, 0, kind, ref best, ref bestScore);
            }
        }
        catch
        {
            // A source-scene material is still a safe fallback if a future
            // IL2CPP build rejects a global resource enumeration.
        }
        return bestScore > 0 ? best : null;
    }

    private static void ConsiderNativeSurfaceMaterial(string identity, Material material, int terrainBonus, NativeSurfaceKind kind, ref Material best, ref int bestScore)
    {
        if (material == null)
            return;
        var materialName = material.name ?? string.Empty;
        var text = (identity ?? string.Empty) + " " + materialName + " " + (material.shader == null ? string.Empty : material.shader.name);
        var score = terrainBonus;
        if (ContainsAny(text, "Road", "Asphalt", "Tarmac", "Pavement", "Concrete", "Track", "Sidewalk", "Impact", "Decal", "Dust", "Smoke")) score -= 5000;
        if (ContainsAny(text, "Tree", "Bush", "Leaf", "Bark", "Foliage", "Trunk")) score -= 2000;
        switch (kind)
        {
            case NativeSurfaceKind.Grass:
                if (materialName.Equals("Floor_Grass", StringComparison.OrdinalIgnoreCase)) score += 20000;
                if (ContainsAny(text, "Grass", "Forest", "Meadow", "GroundCover")) score += 1200;
                if (ContainsAny(text, "Terrain", "Landscape", "Heightmap")) score += 700;
                if (ContainsAny(text, "Ground")) score += 90;
                break;
            case NativeSurfaceKind.Dirt:
                if (materialName.Equals("DirtRocks", StringComparison.OrdinalIgnoreCase)) score += 20000;
                if (ContainsAny(text, "Dirt", "Mud", "Soil", "Earth", "Gravel", "Land")) score += 1200;
                if (ContainsAny(text, "Terrain", "Ground")) score += 160;
                break;
            case NativeSurfaceKind.Rock:
                if (materialName.Equals("Floor_Rock_Gray", StringComparison.OrdinalIgnoreCase)) score += 20000;
                if (ContainsAny(text, "Rock", "Stone", "Granite", "Cliff", "Boulder")) score += 1200;
                if (ContainsAny(text, "Terrain", "Ground")) score += 120;
                break;
        }
        if (score <= bestScore)
            return;
        best = material;
        bestScore = score;
    }

    private static string DescribeNativeSurfaceMaterial(Material material)
    {
        return material == null
            ? "<bundle fallback>"
            : material.name + "/" + (material.shader == null ? "<null shader>" : material.shader.name);
    }

    private static void HideNativeSourceScene(Scene sourceScene)
    {
        foreach (var root in sourceScene.GetRootGameObjects())
            if (root != null) root.SetActive(false);
    }

    private void BuildNativeFoliageBatch()
    {
        if (!nativeFoliageBuildInProgress)
            return;
        if (mapRoot == null || nativeFoliageRoot == null)
        {
            CancelNativeForestBuild(unloadSourceScene: true);
            return;
        }

        var end = Math.Min(nativeFoliageSlotIndex + NativeFoliageInstancesPerTick, nativeFoliagePlacements.Count);
        while (nativeFoliageSlotIndex < end)
        {
            var slotIndex = nativeFoliageSlotIndex++;
            var placement = nativeFoliagePlacements[slotIndex];
            var isUnderstory = placement.Kind == NativePlacementKind.Understory;
            var isSandbag = placement.Kind == NativePlacementKind.Sandbag;
            var sources = isSandbag
                ? nativeSandbagSources
                : isUnderstory
                    ? nativeUnderstorySources
                    : nativeTreeSources;
            if (!isSandbag && sources.Count == 0)
                sources = nativeTreeSources;
            if (sources.Count == 0)
                continue;

            var source = ResolveNativeFoliageSource(placement, sources, slotIndex);
            if (source == null)
                continue;
            var clone = UnityEngine.Object.Instantiate(source);
            if (clone == null)
                continue;
            clone.name = (isSandbag ? "NATIVE_Sandbag_" : isUnderstory ? "NATIVE_Understory_" : "NATIVE_ForestTree_") + slotIndex.ToString("0000");
            if (mapDestinationScene.IsValid() && clone.scene.handle != mapDestinationScene.handle)
                SceneManager.MoveGameObjectToScene(clone, mapDestinationScene);
            clone.transform.SetParent(nativeFoliageRoot.transform, false);
            clone.transform.localPosition = placement.LocalPosition;
            clone.transform.localRotation = placement.LocalRotation;
            clone.transform.localScale = Vector3.Scale(clone.transform.localScale, placement.LocalScale);
            // The exact Office-width map uses a deliberately bounded tree
            // count, so every full tree can receive a trunk collider without
            // the collision cost of the old 1,400-slot blockout.
            PrepareNativeFoliageClone(clone, !isSandbag && !isUnderstory, isSandbag);
            clone.SetActive(true);
            if (!AlignNativeFoliageCloneToGround(clone, mapRoot.transform.TransformPoint(placement.LocalPosition).y))
            {
                UnityEngine.Object.Destroy(clone);
                continue;
            }
        }

        if (nativeFoliageSlotIndex < nativeFoliagePlacements.Count)
            return;

        nativeFoliageBuildInProgress = false;
        var sourceScene = nativeFoliageSourceScene;
        nativeFoliageSourceScene = default;
        var sandbagSourceScene = nativeSandbagSourceScene;
        nativeSandbagSourceScene = default;
        var sourceCount = nativeTreeSources.Count + nativeUnderstorySources.Count + nativeSandbagSources.Count;
        var instanceCount = nativeFoliagePlacements.Count;
        nativeTreeSources.Clear();
        nativeUnderstorySources.Clear();
        nativeTreeSourcesByKey.Clear();
        nativeUnderstorySourcesByKey.Clear();
        nativeSandbagSources.Clear();
        nativeSandbagSourcesByKey.Clear();
        nativeFoliagePlacements.Clear();
        log.LogInfo($"Native forest dressing complete: sourcePalette={sourceCount}, instances={instanceCount}, layout={(nativeFoliageUsesManualLayout ? "manual" : "generated")}, matchedManualSources={nativeFoliageMatchedManualSources}, missingManualSources={nativeFoliageMissingManualSources}, trunkColliders={nativeFoliageColliders}, groundAligned={nativeFoliageGroundAligned}, rejectedByGroundAlignment={nativeFoliageRejectedByGroundAlignment}, largestGroundCorrection={nativeFoliageLargestGroundCorrection:F2}m.");
        if (sourceScene.IsValid() && sourceScene.isLoaded)
            UnloadSourceScene(sourceScene);
        if (sandbagSourceScene.IsValid() && sandbagSourceScene.isLoaded && sandbagSourceScene.handle != sourceScene.handle)
            UnloadSourceScene(sandbagSourceScene);
    }

    private bool AlignNativeFoliageCloneToGround(GameObject clone, float groundY)
    {
        var hasBounds = false;
        var lowest = float.MaxValue;
        foreach (var renderer in clone.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null)
                continue;
            hasBounds = true;
            lowest = Math.Min(lowest, renderer.bounds.min.y);
        }
        if (!hasBounds || float.IsNaN(lowest) || float.IsInfinity(lowest))
        {
            nativeFoliageRejectedByGroundAlignment++;
            return false;
        }

        var correction = groundY - lowest;
        if (float.IsNaN(correction) || float.IsInfinity(correction) || Math.Abs(correction) > NativeFoliageMaximumGroundCorrection)
        {
            nativeFoliageRejectedByGroundAlignment++;
            return false;
        }
        clone.transform.position += Vector3.up * correction;
        nativeFoliageGroundAligned++;
        nativeFoliageLargestGroundCorrection = Math.Max(nativeFoliageLargestGroundCorrection, Math.Abs(correction));
        return true;
    }

    private void PrepareNativeFoliageClone(GameObject clone, bool addTreeCollision, bool addSandbagCollision)
    {
        foreach (var renderer in clone.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null) continue;
            renderer.lightmapIndex = -1;
            renderer.realtimeLightmapIndex = -1;
        }
        foreach (var behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true))
            if (behaviour != null) behaviour.enabled = false;
        foreach (var light in clone.GetComponentsInChildren<Light>(true))
            if (light != null) light.enabled = false;
        foreach (var audio in clone.GetComponentsInChildren<AudioSource>(true))
            if (audio != null) audio.enabled = false;
        foreach (var collider in clone.GetComponentsInChildren<Collider>(true))
            if (collider != null) collider.enabled = false;
        if (!addTreeCollision && !addSandbagCollision)
            return;

        if (addTreeCollision)
        {
            var trunk = clone.GetComponent<CapsuleCollider>();
            if (trunk == null)
                trunk = clone.AddComponent<CapsuleCollider>();
            trunk.center = new Vector3(0f, 2.4f, 0f);
            trunk.radius = 0.34f;
            trunk.height = 4.8f;
            trunk.enabled = true;
            nativeFoliageColliders++;
        }
        if (addSandbagCollision)
            AddNativeSandbagCollider(clone);
    }

    private void AddNativeSandbagCollider(GameObject clone)
    {
        var hasBounds = false;
        var bounds = new Bounds();
        foreach (var renderer in clone.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null)
                continue;
            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }
        if (!hasBounds)
            return;
        var collider = clone.GetComponent<BoxCollider>();
        if (collider == null)
            collider = clone.AddComponent<BoxCollider>();
        collider.center = clone.transform.InverseTransformPoint(bounds.center);
        var localSize = clone.transform.InverseTransformVector(bounds.size);
        collider.size = new Vector3(Math.Abs(localSize.x), Math.Abs(localSize.y), Math.Abs(localSize.z));
        collider.enabled = true;
        nativeFoliageColliders++;
    }

    private void CancelNativeForestBuild(bool unloadSourceScene)
    {
        nativeFoliageBuildInProgress = false;
        var sourceScene = nativeFoliageSourceScene;
        nativeFoliageSourceScene = default;
        var sandbagSourceScene = nativeSandbagSourceScene;
        nativeSandbagSourceScene = default;
        nativeFoliageSlotIndex = 0;
        nativeFoliageColliders = 0;
        nativeFoliageGroundAligned = 0;
        nativeFoliageRejectedByGroundAlignment = 0;
        nativeFoliageLargestGroundCorrection = 0f;
        nativeFoliageUsesManualLayout = false;
        nativeFoliageMatchedManualSources = 0;
        nativeFoliageMissingManualSources = 0;
        nativeFoliageWaitingForSandbags = false;
        trenchRequested = false;
        nativeTreeSources.Clear();
        nativeUnderstorySources.Clear();
        nativeTreeSourcesByKey.Clear();
        nativeUnderstorySourcesByKey.Clear();
        nativeSandbagSources.Clear();
        nativeSandbagSourcesByKey.Clear();
        nativeFoliagePlacements.Clear();
        nativeFoliageRoot = null;
        if (unloadSourceScene && sourceScene.IsValid() && sourceScene.isLoaded)
            UnloadSourceScene(sourceScene);
        if (unloadSourceScene && sandbagSourceScene.IsValid() && sandbagSourceScene.isLoaded && sandbagSourceScene.handle != sourceScene.handle)
            UnloadSourceScene(sandbagSourceScene);
    }

    private void DressNativeTrenches(Scene sourceScene)
    {
        if (mapRoot == null || !nativeFoliageWaitingForSandbags)
        {
            log.LogInfo("TrenchMap source finished without a pending manual sandbag request; discarding source scene.");
            UnloadSourceScene(sourceScene);
            return;
        }

        CollectNativeSandbagSources(sourceScene);
        nativeFoliageWaitingForSandbags = false;
        trenchRequested = false;
        if (nativeSandbagSources.Count == 0)
        {
            var removed = nativeFoliagePlacements.RemoveAll(placement => placement.Kind == NativePlacementKind.Sandbag);
            log.LogWarning("TrenchMap exposed no complete native sandbag source; skipped " + removed + " manual sandbag placements instead of substituting tree or bush assets.");
            UnloadSourceScene(sourceScene);
        }
        else
        {
            HideNativeSourceScene(sourceScene);
            nativeSandbagSourceScene = sourceScene;
            log.LogInfo("TrenchMap supplied complete native sandbag sources=" + nativeSandbagSources.Count + ".");
        }
        BeginNativeFoliageBuild();
    }

    private static void DisableNonVisualComponents(GameObject root)
    {
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null) continue;
            // Clones should use the destination scene's directional light and
            // probes, not stale lightmap indices from the source scene.
            renderer.lightmapIndex = -1;
            renderer.realtimeLightmapIndex = -1;
        }
        foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            if (behaviour != null) behaviour.enabled = false;
        foreach (var collider in root.GetComponentsInChildren<Collider>(true))
            if (collider != null) collider.enabled = false;
    }

    private void UnloadSourceScene(Scene sourceScene)
    {
        try { SceneManager.UnloadSceneAsync(sourceScene); }
        catch (Exception ex) { log.LogWarning("Could not unload native source scene " + sourceScene.name + ": " + ex.Message); }
    }

    private Material OwnRuntimeMaterial(Material material)
    {
        if (material != null)
            lifecycleOwnedRuntimeMaterials[material.GetInstanceID()] = material;
        return material;
    }

    private void RepairBundleMaterials(GameObject instance)
    {
        // The bundle is authored outside OPERATOR's installed project, so its
        // serialized shader references cannot be trusted in the player. Use
        // the installed game's own BotD shader graphs whenever they are
        // present, then fall back to HDRP/Lit only if a future game build no
        // longer exposes them. The old tint-only repair path was the source
        // of the flat green/brown/blue placeholder patches.
        var fallback = Shader.Find(NativeHdrpLitShaderName) ??
                       FindSceneShader(instance.transform) ??
                       Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
        var repaired = 0;
        var uniqueSources = 0;
        var sourceBaseTextures = 0;
        var repairedBaseTextures = 0;
        var foliageSources = 0;
        var nativeShaderMaterials = 0;
        string firstSourceShader = null;
        string firstFinalShader = null;
        var repairedMaterials = new Dictionary<int, Material>();
        var firstPassBindingAudit = new List<string>();
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (IsNativeMaterialLibraryRenderer(renderer))
                continue;
            var materials = renderer.sharedMaterials;
            for (var i = 0; i < materials.Length; i++)
            {
                var source = materials[i];
                if (source == null) continue;
                var sourceId = source.GetInstanceID();
                if (!repairedMaterials.TryGetValue(sourceId, out var material) || material == null)
                {
                    uniqueSources++;
                    if (FindFirstMaterialTexture(source, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap") != null)
                        sourceBaseTextures++;
                    if (IsFoliageMaterial(source))
                        foliageSources++;
                    var shader = source.shader == null ? null : Shader.Find(source.shader.name);
                    var nativeShader = FindNativeMaterialShader(source);
                    var materialShader = nativeShader ?? fallback ?? shader;
                    material = OwnRuntimeMaterial(
                        materialShader == null ? new Material(source) : new Material(materialShader));
                    if (nativeShader != null)
                        nativeShaderMaterials++;
                    CopyBundleMaterialProperties(source, material);
                    if (firstPassBindingAudit.Count < 16)
                    {
                        var sourceTint = ReadMaterialColor(source, "_Color", Color.magenta);
                        var repairedTint = ReadMaterialColor(material, "_BaseColor", Color.magenta);
                        firstPassBindingAudit.Add(
                            source.name +
                            "[sourceShader=" + (source.shader == null ? "<null>" : source.shader.name) +
                            ",sourceTint=" + sourceTint +
                            ",repairedTint=" + repairedTint + "]");
                    }
                    if (FindFirstMaterialTexture(material, "_BaseColorMap", "_BaseMap", "_MainTex") != null)
                        repairedBaseTextures++;
                    material.name = "MOD_" + source.name;
                    repairedMaterials[sourceId] = material;
                }
                if (repaired == 0)
                {
                    firstSourceShader = source.shader == null ? "<null>" : source.shader.name;
                    firstFinalShader = material.shader == null ? "<null>" : material.shader.name;
                }
                repaired++;
                materials[i] = material;
            }
            renderer.sharedMaterials = materials;
        }
        var libraryRebound = ApplyBundledNativeMaterialLibrary(instance, out var libraryTemplates, out var libraryNames);
        if (firstPassBindingAudit.Count > 0)
            log?.LogInfo("First-pass material binding audit: " + string.Join("; ", firstPassBindingAudit));
        log?.LogInfo($"Forest material repair: materials={repaired}, unique={uniqueSources}, sourceBaseTextures={sourceBaseTextures}, repairedBaseTextures={repairedBaseTextures}, foliageSources={foliageSources}, nativeShaderMaterials={nativeShaderMaterials}, libraryTemplates={libraryTemplates}, libraryRebound={libraryRebound}, libraryMaterials={libraryNames}, fallbackShader={(fallback == null ? "<null>" : fallback.name)}, firstSourceShader={firstSourceShader ?? "<none>"}, firstFinalShader={firstFinalShader ?? "<none>"}.");
    }

    // Reconstruct the map's terrain from lossless payload textures. Unity 6
    // can list an authored TerrainData asset in a bundle manifest but return a
    // null Terrain.terrainData after prefab instantiation. Building it here
    // before any spawn transfer makes the collision and SampleHeight contract
    // explicit, stable, and independent of that serialization edge case.
    private bool RebuildAndBindRuntimeTerrain(GameObject instance)
    {
        if (instance == null || bundle == null)
        {
            log?.LogError("Runtime TerrainData reconstruction requires both a map instance and loaded AssetBundle.");
            return false;
        }
        var ground = instance.transform.Find("NATIVE_Ground_HillyTerrain");
        if (ground == null)
        {
            log?.LogError("Runtime TerrainData reconstruction could not find NATIVE_Ground_HillyTerrain.");
            return false;
        }

        try
        {
            ReleaseRuntimeForestTerrainData();
            var heightPayload = LoadRequiredForestTerrainTexture(ForestTerrainHeightPayloadAssetName, requireReadable: true);
            var weightsPayload = LoadRequiredForestTerrainTexture(ForestTerrainWeightsPayloadAssetName, requireReadable: true);
            if (heightPayload == null || weightsPayload == null)
                return false;
            if (heightPayload.width != ForestTerrainHeightmapResolution || heightPayload.height != ForestTerrainHeightmapResolution ||
                weightsPayload.width != ForestTerrainAlphamapResolution || weightsPayload.height != ForestTerrainAlphamapResolution)
            {
                log?.LogError(
                    "Runtime TerrainData payload dimensions do not match the authored contract. height=" + heightPayload.width + "x" + heightPayload.height +
                    ", weights=" + weightsPayload.width + "x" + weightsPayload.height + ".");
                return false;
            }

            var grass = LoadRequiredForestTerrainTexture(ForestTerrainGrassDiffuseAssetName, requireReadable: false);
            var dirt = LoadRequiredForestTerrainTexture(ForestTerrainDirtDiffuseAssetName, requireReadable: false);
            var rock = LoadRequiredForestTerrainTexture(ForestTerrainRockDiffuseAssetName, requireReadable: false);
            var grassNormal = LoadRequiredForestTerrainTexture(ForestTerrainGrassNormalAssetName, requireReadable: false);
            var rockNormal = LoadRequiredForestTerrainTexture(ForestTerrainRockNormalAssetName, requireReadable: false);
            var grassMask = LoadRequiredForestTerrainTexture(ForestTerrainGrassMaskAssetName, requireReadable: false);
            var dirtMask = LoadRequiredForestTerrainTexture(ForestTerrainDirtMaskAssetName, requireReadable: false);
            var rockMask = LoadRequiredForestTerrainTexture(ForestTerrainRockMaskAssetName, requireReadable: false);
            if (grass == null || dirt == null || rock == null || grassNormal == null || rockNormal == null ||
                grassMask == null || dirtMask == null || rockMask == null)
                return false;

            var data = new TerrainData
            {
                name = "MOD_UkrainianForest_RuntimeTerrainData",
                heightmapResolution = ForestTerrainHeightmapResolution,
                alphamapResolution = ForestTerrainAlphamapResolution,
                baseMapResolution = 2048,
                size = new Vector3(ForestTerrainWidth, ForestTerrainHeightRange, ForestTerrainLength)
            };
            data.SetDetailResolution(ForestTerrainDetailResolution, ForestTerrainDetailResolutionPerPatch);

            var encodedHeights = heightPayload.GetPixels32();
            // TerrainData's IL2CPP bindings expose these rank-2/rank-3
            // arguments as Il2CppObjectBase, not managed CLR arrays.  Build
            // real IL2CPP multidimensional float arrays so the native terrain
            // implementation receives the exact shape it expects.
            var heights = AllocateIl2CppFloatArray(
                ForestTerrainHeightmapResolution,
                ForestTerrainHeightmapResolution);
            var heightSamples = heights.AsSpan();
            for (var z = 0; z < ForestTerrainHeightmapResolution; z++)
            {
                for (var x = 0; x < ForestTerrainHeightmapResolution; x++)
                {
                    var sample = encodedHeights[z * ForestTerrainHeightmapResolution + x];
                    heightSamples[z * ForestTerrainHeightmapResolution + x] =
                        ((sample.r << 8) | sample.g) / 65535f;
                }
            }
            data.SetHeights(0, 0, heights);

            var terrainLayers = new Il2CppReferenceArray<TerrainLayer>(3);
            terrainLayers[0] = CreateRuntimeTerrainLayer("MOD_UkrainianForest_Grass", grass, grassNormal, grassMask, new Vector2(4.88f, 5.78f), 0.82f);
            terrainLayers[1] = CreateRuntimeTerrainLayer("MOD_UkrainianForest_Dirt", dirt, grassNormal, dirtMask, new Vector2(5.95f, 4.74f), 0.58f);
            terrainLayers[2] = CreateRuntimeTerrainLayer("MOD_UkrainianForest_Rock", rock, rockNormal, rockMask, new Vector2(4.25f, 5.21f), 0.86f);
            data.terrainLayers = terrainLayers;

            var encodedWeights = weightsPayload.GetPixels32();
            var alphamaps = AllocateIl2CppFloatArray(
                ForestTerrainAlphamapResolution,
                ForestTerrainAlphamapResolution,
                3);
            var alphaSamples = alphamaps.AsSpan();
            for (var z = 0; z < ForestTerrainAlphamapResolution; z++)
            {
                for (var x = 0; x < ForestTerrainAlphamapResolution; x++)
                {
                    var sample = encodedWeights[z * ForestTerrainAlphamapResolution + x];
                    var grassWeight = sample.r / 255f;
                    var dirtWeight = sample.g / 255f;
                    var rockWeight = sample.b / 255f;
                    var total = grassWeight + dirtWeight + rockWeight;
                    if (total <= 0.00001f)
                    {
                        grassWeight = 1f;
                        dirtWeight = 0f;
                        rockWeight = 0f;
                    }
                    else
                    {
                        grassWeight /= total;
                        dirtWeight /= total;
                        rockWeight /= total;
                    }
                    var sampleOffset = ((z * ForestTerrainAlphamapResolution) + x) * 3;
                    alphaSamples[sampleOffset] = grassWeight;
                    alphaSamples[sampleOffset + 1] = dirtWeight;
                    alphaSamples[sampleOffset + 2] = rockWeight;
                }
            }
            data.SetAlphamaps(0, 0, alphamaps);
            data.wavingGrassStrength = 0.12f;
            data.wavingGrassAmount = 0.18f;
            data.wavingGrassSpeed = 0.55f;

            // A bundle can retain a managed wrapper for a stripped Terrain
            // component. Unity's overloaded == detects that native-null
            // wrapper; ?? does not, and would reintroduce the sky-spawn path.
            var terrain = ground.GetComponent<Terrain>();
            if (terrain == null)
                terrain = ground.gameObject.AddComponent<Terrain>();
            var terrainCollider = ground.GetComponent<TerrainCollider>();
            if (terrainCollider == null)
                terrainCollider = ground.gameObject.AddComponent<TerrainCollider>();
            ground.position = new Vector3(ForestTerrainMinimumX, ForestTerrainBaseY, ForestTerrainMinimumZ);
            terrain.terrainData = data;
            terrainCollider.terrainData = data;
            terrain.materialType = Terrain.MaterialType.Custom;
            terrain.drawInstanced = true;
            terrain.drawTreesAndFoliage = false;
            terrain.heightmapPixelError = ForestTerrainHeightmapPixelError;
            terrain.basemapDistance = ForestTerrainBasemapDistance;
            terrain.treeDistance = ForestTerrainTreeDistance;
            terrain.treeBillboardDistance = ForestTerrainTreeBillboardDistance;
            terrain.detailObjectDistance = ForestTerrainDetailObjectDistance;
            terrain.detailObjectDensity = 1f;
            terrain.Flush();
            Physics.SyncTransforms();
            runtimeForestTerrainData = data;
            log?.LogInfo(
                "Runtime TerrainData reconstructed and bound before spawn handoff: root=" + ground.name +
                ", size=" + data.size + ", heightmap=" + data.heightmapResolution +
                ", alphamap=" + data.alphamapResolution + ", layers=" + data.terrainLayers.Length +
                ", colliderBound=" + (terrainCollider.terrainData == data) + ".");
            return true;
        }
        catch (Exception ex)
        {
            log?.LogError("Runtime TerrainData reconstruction failed: " + ex);
            ReleaseRuntimeForestTerrainData();
            return false;
        }
    }

    private Texture2D LoadRequiredForestTerrainTexture(string assetName, bool requireReadable)
    {
        var texture = NativeAssetBundleLoader.LoadTexture2D(bundle, assetName, out var diagnostic);
        if (texture == null)
        {
            log?.LogError("Required runtime terrain texture could not be loaded: " + assetName + "; " + diagnostic);
            return null;
        }
        if (requireReadable && !texture.isReadable)
        {
            log?.LogError("Required numerical terrain payload is not readable: " + assetName + ".");
            return null;
        }
        return texture;
    }

    private Texture3D LoadPvpMapTonemapLut()
    {
        // The bundle stays resident for the life of the active forest map, so
        // cache one verified native Texture3D wrapper.  Do not retry a failed
        // load every frame/map callback: a missing or incompatible LUT is a
        // build/runtime diagnostic, not a reason to churn the AssetBundle API.
        if (pvpMapTonemapLut != null)
            return pvpMapTonemapLut;
        if (pvpMapTonemapLutLoadAttempted)
            return null;

        pvpMapTonemapLutLoadAttempted = true;
        var texture = NativeAssetBundleLoader.LoadTexture3D(bundle, ForestPvpMapTonemapLutAssetName, out var diagnostic);
        if (texture == null)
        {
            log?.LogWarning("PVP-map external tonemap LUT could not be loaded; HDRP will use the explicit non-parity ACES fallback. asset=" +
                            ForestPvpMapTonemapLutAssetName + "; " + diagnostic);
            return null;
        }
        if (texture.width != ForestPvpMapTonemapLutDimension ||
            texture.height != ForestPvpMapTonemapLutDimension ||
            texture.depth != ForestPvpMapTonemapLutDimension)
        {
            log?.LogWarning("PVP-map external tonemap LUT has an unexpected shape: " +
                            texture.width + "x" + texture.height + "x" + texture.depth +
                            "; expected " + ForestPvpMapTonemapLutDimension + "^3. HDRP will use the explicit non-parity ACES fallback.");
            return null;
        }

        pvpMapTonemapLut = texture;
        log?.LogInfo("Loaded exact PVP-map external tonemap LUT: name=" + texture.name +
                     ", size=" + texture.width + "x" + texture.height + "x" + texture.depth +
                     ", format=" + texture.format + ", mips=" + texture.mipmapCount + ".");
        return pvpMapTonemapLut;
    }

    private static TerrainLayer CreateRuntimeTerrainLayer(
        string name,
        Texture2D diffuse,
        Texture2D normal,
        Texture2D mask,
        Vector2 tileSize,
        float normalScale)
    {
        var layer = new TerrainLayer
        {
            name = name,
            diffuseTexture = diffuse,
            normalMapTexture = normal,
            maskMapTexture = mask,
            tileSize = tileSize,
            tileOffset = Vector2.zero,
            normalScale = normalScale,
            metallic = 0f,
            smoothness = ForestTerrainSurfaceSmoothness
        };
        return layer;
    }

    // Unity's generated IL2CPP TerrainData bindings intentionally use
    // Il2CppObjectBase for rank-2/rank-3 arrays.  Il2CppStructArray<T> is
    // normally a rank-1 convenience wrapper, but its pointer/span view is
    // valid for the contiguous data section of a native multi-dimensional
    // array too.  Allocate the native rank explicitly, then fill it linearly.
    private static unsafe Il2CppStructArray<float> AllocateIl2CppFloatArray(params int[] dimensions)
    {
        if (dimensions == null || dimensions.Length < 2 || dimensions.Length > 3)
            throw new ArgumentOutOfRangeException(nameof(dimensions), "Terrain payload arrays must be rank 2 or 3.");

        var lengths = new ulong[dimensions.Length];
        var lowerBounds = new ulong[dimensions.Length];
        for (var i = 0; i < dimensions.Length; i++)
        {
            if (dimensions[i] <= 0)
                throw new ArgumentOutOfRangeException(nameof(dimensions), "Terrain payload dimensions must be positive.");
            lengths[i] = (ulong)dimensions[i];
        }

        // Derive the primitive float class from an interop-created float[] so
        // this remains correct across the game's generated interop versions.
        var floatArrayProbe = new Il2CppStructArray<float>(1);
        var floatClass = IL2CPP.il2cpp_class_get_element_class(floatArrayProbe.ObjectClass);
        var arrayClass = IL2CPP.il2cpp_array_class_get(floatClass, (uint)dimensions.Length);
        if (arrayClass == IntPtr.Zero)
            throw new InvalidOperationException("Could not resolve the IL2CPP float[,,] array class for terrain reconstruction.");

        IntPtr arrayPointer;
        fixed (ulong* lengthsPointer = lengths)
        fixed (ulong* lowerBoundsPointer = lowerBounds)
        {
            arrayPointer = IL2CPP.il2cpp_array_new_full(
                arrayClass,
                ref lengthsPointer[0],
                ref lowerBoundsPointer[0]);
        }
        if (arrayPointer == IntPtr.Zero)
            throw new InvalidOperationException("IL2CPP failed to allocate a native terrain payload array.");
        return new Il2CppStructArray<float>(arrayPointer);
    }

    private static unsafe Il2CppStructArray<int> AllocateIl2CppIntArray(params int[] dimensions)
    {
        if (dimensions == null || dimensions.Length != 2)
            throw new ArgumentOutOfRangeException(nameof(dimensions), "Terrain detail arrays must be rank 2.");

        var lengths = new ulong[dimensions.Length];
        var lowerBounds = new ulong[dimensions.Length];
        for (var i = 0; i < dimensions.Length; i++)
        {
            if (dimensions[i] <= 0)
                throw new ArgumentOutOfRangeException(nameof(dimensions), "Terrain detail dimensions must be positive.");
            lengths[i] = (ulong)dimensions[i];
        }

        // Use an interop-created int[] for the same reason as the float
        // terrain payload allocator above: the generated binding exposes a
        // native Il2CppObjectBase, not a managed CLR int[,].
        var intArrayProbe = new Il2CppStructArray<int>(1);
        var intClass = IL2CPP.il2cpp_class_get_element_class(intArrayProbe.ObjectClass);
        var arrayClass = IL2CPP.il2cpp_array_class_get(intClass, (uint)dimensions.Length);
        if (arrayClass == IntPtr.Zero)
            throw new InvalidOperationException("Could not resolve the IL2CPP int[,] array class for TerrainData details.");

        IntPtr arrayPointer;
        fixed (ulong* lengthsPointer = lengths)
        fixed (ulong* lowerBoundsPointer = lowerBounds)
        {
            arrayPointer = IL2CPP.il2cpp_array_new_full(
                arrayClass,
                ref lengthsPointer[0],
                ref lowerBoundsPointer[0]);
        }
        if (arrayPointer == IntPtr.Zero)
            throw new InvalidOperationException("IL2CPP failed to allocate a native terrain detail array.");
        return new Il2CppStructArray<int>(arrayPointer);
    }

    // Generated Unity IL2CPP bindings expose the non-generic GameObject
    // overloads with Il2CppSystem.Type, while Harmony returns a managed
    // System.Type for a game component discovered by name.  Invoke Unity's
    // generated generic overload instead of attempting an unsafe type
    // conversion; this keeps dynamic BRG discovery inside the normal
    // Component API contract.
    private static Component GetOrAddComponentByManagedType(
        GameObject gameObject,
        Type componentType,
        out bool added)
    {
        added = false;
        if (gameObject == null)
            throw new ArgumentNullException(nameof(gameObject));
        if (componentType == null)
            throw new ArgumentNullException(nameof(componentType));

        MethodInfo getComponent = null;
        MethodInfo addComponent = null;
        foreach (var method in typeof(GameObject).GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!method.IsGenericMethodDefinition || method.GetGenericArguments().Length != 1 ||
                method.GetParameters().Length != 0)
                continue;
            if (method.Name == "GetComponent")
                getComponent ??= method;
            else if (method.Name == "AddComponent")
                addComponent ??= method;
        }

        if (getComponent == null || addComponent == null)
            throw new MissingMethodException("Generated GameObject generic component APIs are unavailable.");

        var existing = getComponent.MakeGenericMethod(componentType).Invoke(gameObject, null) as Component;
        if (existing != null)
            return existing;

        var created = addComponent.MakeGenericMethod(componentType).Invoke(gameObject, null) as Component;
        if (created == null)
            throw new InvalidOperationException("Unity returned no component from AddComponent<" + componentType.FullName + ">().");
        added = true;
        return created;
    }

    // The official outdoor terrain path is TerrainData detail prototypes
    // consumed by BRGInstancedRenderer.TerrainBRGRegisterer. Direct grass
    // roots remain the default release implementation until a player-camera
    // audit verifies this exact native route. The opt-in audit derives its
    // detail-density map from the existing 3,600 authored grass placements,
    // preserving the artist-approved clusters rather than synthesising a new
    // procedural layout.
    private void ConfigureNativeTerrainBrgGrassAudit(Transform map)
    {
        if (!IsNativeTerrainBrgGrassAuditEnabled() || map == null)
            return;

        var ground = map.Find("NATIVE_Ground_HillyTerrain");
        var terrain = ground == null ? null : ground.GetComponent<Terrain>();
        var terrainData = terrain == null ? null : terrain.terrainData;
        var foliageRoot = map.Find("NATIVE_DIRECT_FOLIAGE");
        if (terrain == null || terrainData == null || foliageRoot == null)
        {
            log?.LogWarning("Native TerrainBRG grass audit was requested but the terrain/detail source root is unavailable.");
            return;
        }

        var grassRoots = new List<Transform>();
        foreach (var candidate in foliageRoot.GetComponentsInChildren<Transform>(true))
        {
            if (candidate == null || candidate == foliageRoot ||
                !candidate.name.StartsWith("NATIVE_GRASS_", StringComparison.OrdinalIgnoreCase))
                continue;
            grassRoots.Add(candidate);
        }
        if (grassRoots.Count == 0)
        {
            log?.LogWarning("Native TerrainBRG grass audit found no complete NATIVE_GRASS roots; leaving the direct grass route unchanged.");
            return;
        }

        var registererType = AccessTools.TypeByName("BRGInstancedRenderer.TerrainBRGRegisterer");
        if (registererType == null)
        {
            log?.LogWarning("Native TerrainBRG grass audit could not resolve BRGInstancedRenderer.TerrainBRGRegisterer in this game build.");
            return;
        }

        GameObject prototypeRoot = null;
        Component registerer = null;
        var addedRegisterer = false;
        try
        {
            // A DetailPrototype expects an unscaled complete source assembly.
            // Grass 3's root carries the artist's per-instance scale, so clone
            // the full native root, restore source scale, and keep it inactive
            // as a renderer/material closure for the BRG signature builder.
            prototypeRoot = UnityEngine.Object.Instantiate(grassRoots[0].gameObject);
            prototypeRoot.name = "MOD_BRGTerrainDetailPrototype_Grass";
            prototypeRoot.transform.SetParent(ground, false);
            prototypeRoot.transform.localPosition = new Vector3(0f, -1000f, 0f);
            prototypeRoot.transform.localRotation = Quaternion.identity;
            prototypeRoot.transform.localScale = Vector3.one;
            foreach (var collider in prototypeRoot.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (var group in prototypeRoot.GetComponentsInChildren<LODGroup>(true))
            {
                group.animateCrossFading = false;
                group.ForceLOD(0);
            }
            prototypeRoot.SetActive(false);

            var detailPrototype = new DetailPrototype
            {
                prototype = prototypeRoot,
                prototypeTexture = null,
                minWidth = 0.36f,
                maxWidth = 0.62f,
                minHeight = 0.36f,
                maxHeight = 0.62f,
                noiseSeed = 1063308182,
                noiseSpread = 4.5f,
                density = 0.5f,
                healthyColor = new Color(0.2627451f, 0.9764706f, 0.16470589f, 1f),
                dryColor = new Color(0.8039216f, 0.7372549f, 0.101960786f, 1f),
                renderMode = DetailRenderMode.VertexLit,
                usePrototypeMesh = true,
                useInstancing = true,
                useDensityScaling = true,
                alignToGround = 1f,
                positionJitter = 0f,
                targetCoverage = 1f
            };
            var detailPrototypes = new Il2CppReferenceArray<DetailPrototype>(1);
            detailPrototypes[0] = detailPrototype;
            terrainData.detailPrototypes = detailPrototypes;

            var detailWidth = terrainData.detailWidth;
            var detailHeight = terrainData.detailHeight;
            if (detailWidth < 2 || detailHeight < 2)
                throw new InvalidOperationException("Runtime TerrainData has an invalid detail resolution " + detailWidth + "x" + detailHeight + ".");
            var density = AllocateIl2CppIntArray(detailHeight, detailWidth);
            var densitySamples = density.AsSpan();
            var populatedCells = 0;
            var maximumCellDensity = 0;
            foreach (var grassRoot in grassRoots)
            {
                var local = terrain.transform.InverseTransformPoint(grassRoot.position);
                var x = Mathf.Clamp(Mathf.FloorToInt(local.x / terrainData.size.x * detailWidth), 0, detailWidth - 1);
                var z = Mathf.Clamp(Mathf.FloorToInt(local.z / terrainData.size.z * detailHeight), 0, detailHeight - 1);
                var offset = z * detailWidth + x;
                if (densitySamples[offset] == 0)
                    populatedCells++;
                densitySamples[offset] = Math.Min(16, densitySamples[offset] + 1);
                maximumCellDensity = Math.Max(maximumCellDensity, densitySamples[offset]);
            }
            terrainData.SetDetailLayer(0, 0, 0, density);
            terrainData.RefreshPrototypes();
            terrain.detailObjectDistance = 200f; // audited Afghanistan outdoor value; covers this whole map.
            terrain.detailObjectDensity = 1f;
            terrain.drawTreesAndFoliage = false;

            registerer = GetOrAddComponentByManagedType(terrain.gameObject, registererType, out addedRegisterer);
            if (registerer == null)
                throw new InvalidOperationException("Unity did not create the TerrainBRGRegisterer component.");
            if (registerer is Behaviour behaviour)
                behaviour.enabled = false;
            var configuredTerrain = TryWriteReflectedMember(registererType, registerer, "_terrain", terrain);
            var configuredData = TryWriteReflectedMember(registererType, registerer, "_terrainData", terrainData);
            var configuredBuiltIn = TryWriteReflectedMember(registererType, registerer, "disableBuiltInRendering", true);
            if (!configuredTerrain || !configuredData || !configuredBuiltIn)
                throw new InvalidOperationException(
                    "TerrainBRGRegisterer did not expose its required terrain/data/disableBuiltInRendering members. " +
                    "terrain=" + configuredTerrain + ", data=" + configuredData + ", builtIn=" + configuredBuiltIn + ".");
            if (registerer is Behaviour enabledBehaviour)
                enabledBehaviour.enabled = true;
            var refresh = AccessTools.Method(registererType, "Refresh", Type.EmptyTypes);
            if (refresh == null)
                throw new MissingMethodException(registererType.FullName, "Refresh");
            refresh.Invoke(registerer, null);

            // Do not deactivate the direct grass here. A loaded, player-camera
            // audit must first prove BRG draw submission/material state. The
            // temporary visual overlap is intentional and confined to the
            // private audit flag; a successful replacement phase will hide
            // direct roots only after that evidence exists.
            log?.LogInfo(
                "Native TerrainBRG grass audit configured: directGrassRoots=" + grassRoots.Count +
                ", detailResolution=" + detailWidth + "x" + detailHeight +
                ", populatedCells=" + populatedCells + ", maxCellDensity=" + maximumCellDensity +
                ", prototype=" + prototypeRoot.name +
                ", directGrassRetained=true pending player-camera BRG proof.");
        }
        catch (Exception ex)
        {
            if (addedRegisterer && registerer != null)
                UnityEngine.Object.Destroy(registerer);
            if (prototypeRoot != null)
                UnityEngine.Object.Destroy(prototypeRoot);
            log?.LogWarning("Native TerrainBRG grass audit failed safely; direct grass remains authoritative. " + ex.Message);
        }
    }

    // Terrain is not a Renderer, so the ordinary bundle-material pass above
    // cannot repair its custom InTerra material template. Recreate that one
    // material from the installed shader and leave all TerrainLayer blending
    // on the actual TerrainData. If the shader is absent, use only the
    // bundled same-height fallback MeshRenderer; collision remains Terrain.
    private void RepairNativeTerrainMaterials(GameObject instance)
    {
        if (instance == null)
            return;
        var terrainCount = 0;
        var repaired = 0;
        var fallbackActivated = 0;
        foreach (var terrain in instance.GetComponentsInChildren<Terrain>(true))
        {
            if (terrain == null || terrain.terrainData == null)
                continue;
            terrainCount++;
            var shader = FindInstalledTerrainShader();
            var fallback = terrain.transform.Find("NATIVE_Ground_HillyTerrain_RenderFallback");
            if (shader == null)
            {
                if (fallback != null)
                {
                    fallback.gameObject.SetActive(true);
                    fallbackActivated++;
                }
                terrain.enabled = false;
                log?.LogError(
                    "Native Terrain renderer disabled because neither installed InTerra nor HDRP/TerrainLit was found; " +
                    "enabled the same-height render fallback while retaining TerrainCollider. root=" + terrain.name + ".");
                continue;
            }

            // Keep the serialized native Terrain Shader material as the
            // starting point. Constructing a blank Material(shader) loses
            // InTerra's saved terrain surface contract (including hidden
            // roughness/specular inputs); the generic SetFloat calls below
            // then silently become no-ops for those inputs. Clone the bundle's
            // original template first, switch it to the resident game shader,
            // and only then apply the forest-specific matte state.
            var sourceTemplate = terrain.materialTemplate;
            Material material = null;
            if (sourceTemplate != null)
            {
                try
                {
                    material = OwnRuntimeMaterial(new Material(sourceTemplate)
                    {
                        name = "MOD_NATIVE_TERRAIN_TEMPLATE_" + terrain.name
                    });
                    material.shader = shader;
                }
                catch (Exception ex)
                {
                    log?.LogWarning("Native Terrain template clone failed; falling back to a resident shader material: " + ex.Message);
                    if (material != null)
                        UnityEngine.Object.Destroy(material);
                    material = null;
                }
            }
            if (material == null)
            {
                material = OwnRuntimeMaterial(new Material(shader)
                {
                    name = "MOD_NATIVE_TERRAIN_TEMPLATE_" + terrain.name
                });
            }
            var maskBackedHeightBlend = HasCompleteTerrainLayerMaskContract(terrain.terrainData);
            ConfigureNativeTerrainMaterialState(material, maskBackedHeightBlend);
            terrain.materialType = Terrain.MaterialType.Custom;
            terrain.materialTemplate = material;
            terrain.drawInstanced = true;
            terrain.heightmapPixelError = ForestTerrainHeightmapPixelError;
            terrain.basemapDistance = ForestTerrainBasemapDistance;
            terrain.treeDistance = ForestTerrainTreeDistance;
            terrain.treeBillboardDistance = ForestTerrainTreeBillboardDistance;
            terrain.detailObjectDistance = ForestTerrainDetailObjectDistance;
            terrain.detailObjectDensity = 1f;
            // TerrainBRGRegisterer is attached only after the detail/tree
            // prototype migration. Until then the direct authoring roots are
            // the sole vegetation render path, so built-in Terrain foliage
            // remains disabled and cannot duplicate it.
            terrain.drawTreesAndFoliage = false;
            terrain.enabled = true;
            terrain.Flush();
            if (fallback != null)
                fallback.gameObject.SetActive(false);
            repaired++;

            var layers = terrain.terrainData.terrainLayers;
            var layerDescriptions = new List<string>();
            if (layers != null)
            {
                foreach (var layer in layers)
                {
                    if (layer == null)
                        continue;
                    layerDescriptions.Add(
                        layer.name + "[diffuse=" + (layer.diffuseTexture == null ? "<null>" : layer.diffuseTexture.name) +
                        ",normal=" + (layer.normalMapTexture == null ? "<null>" : layer.normalMapTexture.name) +
                        ",mask=" + (layer.maskMapTexture == null ? "<null>" : layer.maskMapTexture.name) +
                        ",tile=" + layer.tileSize + "]");
                }
            }
            log?.LogInfo(
                "Native Terrain material rehydrated: root=" + terrain.name +
                ", shader=" + shader.name +
                ", size=" + terrain.terrainData.size +
                ", heightmap=" + terrain.terrainData.heightmapResolution +
                ", alphamap=" + terrain.terrainData.alphamapResolution +
                ", heightBlend=" + (maskBackedHeightBlend ? "mask-backed" : "disabled-no-layer-masks") +
                ", layers=[" + string.Join("; ", layerDescriptions) + "].");
        }
        if (terrainCount > 0)
            log?.LogInfo("Native Terrain material pass complete: terrains=" + terrainCount + ", rehydrated=" + repaired + ", fallbackActivated=" + fallbackActivated + ".");
    }

    private static Shader FindInstalledTerrainShader()
    {
        const string tessellation = "InTerra/HDRP Tessellation/Terrain (Lit with Features) 2023.1 or Heigher";
        const string regular = "InTerra/HDRP/Terrain (Lit with Features) 2023.1 or Heigher";
        var shader = Shader.Find(tessellation) ?? Shader.Find(regular) ?? Shader.Find("HDRP/TerrainLit");
        if (shader != null)
            return shader;
        try
        {
            foreach (var candidate in Resources.FindObjectsOfTypeAll<Shader>())
            {
                if (candidate == null || string.IsNullOrEmpty(candidate.name))
                    continue;
                if (candidate.name.Equals(tessellation, StringComparison.OrdinalIgnoreCase) ||
                    candidate.name.Equals(regular, StringComparison.OrdinalIgnoreCase) ||
                    candidate.name.Equals("HDRP/TerrainLit", StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }
        }
        catch
        {
            // The caller already has a render-safe fallback mesh if a future
            // build rejects global Shader resource enumeration.
        }
        return null;
    }

    private static bool HasCompleteTerrainLayerMaskContract(TerrainData terrainData)
    {
        if (terrainData == null || terrainData.terrainLayers == null || terrainData.terrainLayers.Length == 0)
            return false;
        foreach (var layer in terrainData.terrainLayers)
        {
            if (layer == null || layer.maskMapTexture == null)
                return false;
        }
        return true;
    }

    private static void ConfigureNativeTerrainMaterialState(Material material, bool enableMaskBackedHeightBlend)
    {
        if (material == null)
            return;
        // Keep the native mask maps available for the TerrainLayer material,
        // but use the authored alphamap weights as the sole surface selector.
        // InTerra height blending can turn a small mask-height difference into
        // a visually abrupt grass/dirt edge even when the alpha payload is
        // continuous.  Ordinary alphamap interpolation gives the requested
        // gradual gradient and retains the native diffuse/normal detail.
        enableMaskBackedHeightBlend = false;
        if (material.HasProperty("_EnableHeightBlend")) material.SetFloat("_EnableHeightBlend", 0f);
        if (material.HasProperty("_HeightmapBlending")) material.SetFloat("_HeightmapBlending", 0f);
        SetMaterialKeyword(material, "_TERRAIN_BLEND_HEIGHT", false);
        if (material.HasProperty("_EnableInstancedPerPixelNormal")) material.SetFloat("_EnableInstancedPerPixelNormal", 1f);
        // Terrain layers are earth/grass, not a wet glossy sheet.  The
        // previous template clone restored a .5 smoothness remap and enabled
        // SSR/glossy/specular responses after the bundle material pass, which
        // reintroduced the reflective ground seen in the live map.
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", ForestTerrainSurfaceSmoothness);
        if (material.HasProperty("_SmoothnessRemapMin")) material.SetFloat("_SmoothnessRemapMin", 0f);
        if (material.HasProperty("_SmoothnessRemapMax")) material.SetFloat("_SmoothnessRemapMax", ForestTerrainSurfaceSmoothness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        if (material.HasProperty("_MetallicRemapMin")) material.SetFloat("_MetallicRemapMin", 0f);
        if (material.HasProperty("_MetallicRemapMax")) material.SetFloat("_MetallicRemapMax", 0f);
        if (material.HasProperty("_ReceivesSSR")) material.SetFloat("_ReceivesSSR", 0f);
        if (material.HasProperty("_GlossyReflections")) material.SetFloat("_GlossyReflections", 0f);
        if (material.HasProperty("_SpecularHighlights")) material.SetFloat("_SpecularHighlights", 0f);
        if (material.HasProperty("_HeightTransition")) material.SetFloat("_HeightTransition", 30f);
        if (material.HasProperty("_Distance_HeightTransition")) material.SetFloat("_Distance_HeightTransition", 29.4f);
        if (material.HasProperty("_MipMapLevel")) material.SetFloat("_MipMapLevel", -5f);
        if (material.HasProperty("_TerrainColorTintStrenght")) material.SetFloat("_TerrainColorTintStrenght", 0f);
        if (material.HasProperty("_TerrainNormalTintStrenght")) material.SetFloat("_TerrainNormalTintStrenght", 0f);
        material.EnableKeyword("_TERRAIN_DISTANCEBLEND");
        material.EnableKeyword("_TERRAIN_INSTANCED_PERPIXEL_NORMAL");
        if (material.shader != null && material.shader.name.IndexOf("Tessellation", StringComparison.OrdinalIgnoreCase) >= 0)
            material.EnableKeyword("_TESSELLATION_PHONG");
        material.renderQueue = 2225;
    }

    private static bool IsNativeMaterialLibraryRenderer(Renderer renderer)
    {
        for (var current = renderer == null ? null : renderer.transform; current != null; current = current.parent)
        {
            if (current.name.Equals(NativeMaterialLibraryName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private sealed class RawNativeMaterialState
    {
        public string Name = string.Empty;
        public string AssetName = string.Empty;
        public int RenderQueue = -1;
        public readonly List<string> ValidKeywords = new();
        public readonly List<string> InvalidKeywords = new();
        public readonly Dictionary<string, string> Tags = new(StringComparer.Ordinal);
        public readonly List<string> DisabledPasses = new();
        public readonly Dictionary<string, float> Floats = new(StringComparer.Ordinal);
        public readonly Dictionary<string, Vector4> Vectors = new(StringComparer.Ordinal);
    }

    private enum RawMaterialYamlSection
    {
        None,
        ValidKeywords,
        InvalidKeywords,
        Tags,
        DisabledPasses,
        Floats,
        Vectors
    }

    private static bool IsCompleteRawPineMaterialName(string materialName)
    {
        return materialName.Equals("Pine_Needle", StringComparison.OrdinalIgnoreCase) ||
               materialName.Equals("pine_bark", StringComparison.OrdinalIgnoreCase) ||
               materialName.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetCompleteRawPineMaterialAssetName(string materialName)
    {
        if (materialName.Equals("Pine_Needle", StringComparison.OrdinalIgnoreCase))
            return PineNeedleRawMaterialAssetName;
        if (materialName.Equals("pine_bark", StringComparison.OrdinalIgnoreCase))
            return PineBarkRawMaterialAssetName;
        if (materialName.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase))
            return PineTrunkRawMaterialAssetName;
        return null;
    }

    private void ApplyBundledRawPineMaterialState(string materialName, Material destination)
    {
        if (destination == null || !IsCompleteRawPineMaterialName(materialName))
            return;

        var assetName = GetCompleteRawPineMaterialAssetName(materialName);
        if (string.IsNullOrEmpty(assetName))
        {
            LogRawPineMaterialLoadFailureOnce(
                materialName,
                "raw material asset name is unavailable");
            return;
        }

        if (!rawNativeMaterialStates.TryGetValue(materialName, out var state))
        {
            try
            {
                var rawAsset = LoadVerifiedRawPineMaterialAsset(assetName);
                if (rawAsset == null || string.IsNullOrWhiteSpace(rawAsset.text))
                {
                    LogRawPineMaterialLoadFailureOnce(
                        materialName,
                        "TextAsset is absent or empty: " + assetName);
                    return;
                }
                state = ParseRawNativeMaterialState(rawAsset.text, assetName);
                if (!state.Name.Equals(materialName, StringComparison.OrdinalIgnoreCase) ||
                    state.Floats.Count == 0 || state.Vectors.Count == 0 ||
                    state.ValidKeywords.Count == 0 || state.RenderQueue < 0)
                {
                    LogRawPineMaterialLoadFailureOnce(
                        materialName,
                        "raw state is incomplete or names a different material: " + assetName);
                    return;
                }
                rawNativeMaterialStates[materialName] = state;
            }
            catch (Exception ex)
            {
                LogRawPineMaterialLoadFailureOnce(
                    materialName,
                    "could not load or parse " + assetName + ": " + ex.Message);
                return;
            }
        }

        try
        {
            // A fresh resident material can carry shader-default keywords.
            // Clear them before enabling the exact serialized valid set.
            var currentKeywords = destination.shaderKeywords;
            if (currentKeywords != null)
            {
                foreach (var keyword in currentKeywords)
                    if (!string.IsNullOrEmpty(keyword)) destination.DisableKeyword(keyword);
            }
            foreach (var keyword in state.InvalidKeywords)
                destination.DisableKeyword(keyword);

            var appliedFloats = 0;
            foreach (var pair in state.Floats)
            {
                try
                {
                    // Generated Shader Graph inputs can be serialized even
                    // when HasProperty does not expose them through interop.
                    destination.SetFloat(pair.Key, pair.Value);
                    appliedFloats++;
                }
                catch
                {
                    // A later game build can remove a generated input. The
                    // exact-build validator and live audit expose that drift.
                }
            }

            var appliedVectors = 0;
            foreach (var pair in state.Vectors)
            {
                try
                {
                    // Unity serializes Color and Vector shader values in the
                    // same r/g/b/a YAML table. SetVector preserves all four
                    // components without guessing the Shader Graph UI type.
                    destination.SetVector(pair.Key, pair.Value);
                    appliedVectors++;
                }
                catch
                {
                    // See the float handling above.
                }
            }

            foreach (var keyword in state.ValidKeywords)
                destination.EnableKeyword(keyword);
            foreach (var pair in state.Tags)
                destination.SetOverrideTag(pair.Key, pair.Value);
            foreach (var pass in state.DisabledPasses)
                destination.SetShaderPassEnabled(pass, false);
            destination.renderQueue = state.RenderQueue;
            completeRawPineMaterialInstanceIds.Add(destination.GetInstanceID());

            log?.LogInfo(
                "Complete raw pine material state applied: material=" + materialName +
                ", asset=" + assetName +
                ", floats=" + appliedFloats + "/" + state.Floats.Count +
                ", vectors=" + appliedVectors + "/" + state.Vectors.Count +
                ", validKeywords=" + state.ValidKeywords.Count +
                ", invalidKeywords=" + state.InvalidKeywords.Count +
                ", tags=" + state.Tags.Count +
                ", disabledPasses=" + state.DisabledPasses.Count +
                ", renderQueue=" + state.RenderQueue + ".");
        }
        catch (Exception ex)
        {
            LogRawPineMaterialLoadFailureOnce(
                materialName,
                "could not apply complete raw state: " + ex.Message);
        }
    }

    private TextAsset LoadVerifiedRawPineMaterialAsset(string assetName)
    {
        if (string.IsNullOrWhiteSpace(assetName))
            return null;

        // The legacy overlay path still assigns its directly owned bundle.
        // Standalone maps must borrow assets through Modded Operations because
        // that framework owns, verifies, retains, and eventually unloads every
        // package dependency bundle.
        if (bundle != null)
        {
            try
            {
                var legacyAsset = bundle.LoadAsset<TextAsset>(assetName);
                if (legacyAsset != null)
                    return legacyAsset;
            }
            catch
            {
                // Continue to the verified standalone owner below.
            }
        }

        var verifiedAsset = global::CerberusNativeTabFix
            .LoadVerifiedMapDependencyAsset<TextAsset>(StandaloneMapId, assetName);
        if (verifiedAsset != null)
            log?.LogInfo(
                "Borrowed verified Forest dependency asset from Modded Operations: " +
                assetName + ".");
        return verifiedAsset;
    }

    private void LogRawPineMaterialLoadFailureOnce(string materialName, string reason)
    {
        if (!rawNativeMaterialLoadFailures.Add(materialName ?? "<null>"))
            return;
        log?.LogError(
            "Complete raw pine material state FAILED for " + materialName +
            ": " + reason + ". The pine visual contract is not valid.");
    }

    private static RawNativeMaterialState ParseRawNativeMaterialState(string yaml, string assetName)
    {
        if (string.IsNullOrWhiteSpace(yaml))
            throw new InvalidDataException("Raw material YAML is empty.");

        var state = new RawNativeMaterialState { AssetName = assetName ?? string.Empty };
        var section = RawMaterialYamlSection.None;
        var lines = yaml.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("%", StringComparison.Ordinal) ||
                trimmed.StartsWith("---", StringComparison.Ordinal))
                continue;

            if (trimmed.Equals("m_ValidKeywords:", StringComparison.Ordinal))
            {
                section = RawMaterialYamlSection.ValidKeywords;
                continue;
            }
            if (trimmed.Equals("m_InvalidKeywords:", StringComparison.Ordinal))
            {
                section = RawMaterialYamlSection.InvalidKeywords;
                continue;
            }
            if (trimmed.Equals("stringTagMap:", StringComparison.Ordinal))
            {
                section = RawMaterialYamlSection.Tags;
                continue;
            }
            if (trimmed.Equals("disabledShaderPasses:", StringComparison.Ordinal))
            {
                section = RawMaterialYamlSection.DisabledPasses;
                continue;
            }
            if (trimmed.Equals("m_Floats:", StringComparison.Ordinal))
            {
                section = RawMaterialYamlSection.Floats;
                continue;
            }
            if (trimmed.Equals("m_Colors:", StringComparison.Ordinal))
            {
                section = RawMaterialYamlSection.Vectors;
                continue;
            }
            if (trimmed.StartsWith("m_BuildTextureStacks:", StringComparison.Ordinal))
            {
                section = RawMaterialYamlSection.None;
                continue;
            }
            if (trimmed.StartsWith("m_Name:", StringComparison.Ordinal))
            {
                state.Name = ValueAfterFirstColon(trimmed);
                section = RawMaterialYamlSection.None;
                continue;
            }
            if (trimmed.StartsWith("m_CustomRenderQueue:", StringComparison.Ordinal))
            {
                if (!int.TryParse(
                        ValueAfterFirstColon(trimmed),
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out state.RenderQueue))
                    throw new InvalidDataException("Invalid m_CustomRenderQueue in " + assetName + ".");
                section = RawMaterialYamlSection.None;
                continue;
            }

            if (section == RawMaterialYamlSection.ValidKeywords ||
                section == RawMaterialYamlSection.InvalidKeywords ||
                section == RawMaterialYamlSection.DisabledPasses)
            {
                if (!trimmed.StartsWith("- ", StringComparison.Ordinal))
                {
                    section = RawMaterialYamlSection.None;
                    continue;
                }
                var value = trimmed.Substring(2).Trim();
                if (value.Length == 0)
                    continue;
                if (section == RawMaterialYamlSection.ValidKeywords)
                    state.ValidKeywords.Add(value);
                else if (section == RawMaterialYamlSection.InvalidKeywords)
                    state.InvalidKeywords.Add(value);
                else
                    state.DisabledPasses.Add(value);
                continue;
            }

            if (section == RawMaterialYamlSection.Tags)
            {
                if (trimmed == "{}")
                    continue;
                if (!TrySplitYamlPair(trimmed, out var key, out var value))
                {
                    section = RawMaterialYamlSection.None;
                    continue;
                }
                state.Tags[key] = value;
                continue;
            }

            if (section == RawMaterialYamlSection.Floats)
            {
                if (!TrySplitYamlPair(trimmed, out var key, out var value) ||
                    !float.TryParse(
                        value,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out var parsed))
                {
                    section = RawMaterialYamlSection.None;
                    continue;
                }
                state.Floats[key] = parsed;
                continue;
            }

            if (section == RawMaterialYamlSection.Vectors)
            {
                if (!TrySplitYamlPair(trimmed, out var key, out var value) ||
                    !TryParseYamlVector(value, out var parsed))
                {
                    section = RawMaterialYamlSection.None;
                    continue;
                }
                state.Vectors[key] = parsed;
            }
        }
        return state;
    }

    private static string ValueAfterFirstColon(string value)
    {
        var separator = value.IndexOf(':');
        return separator < 0 ? string.Empty : value.Substring(separator + 1).Trim().Trim('"');
    }

    private static bool TrySplitYamlPair(string value, out string key, out string pairValue)
    {
        key = string.Empty;
        pairValue = string.Empty;
        var separator = value.IndexOf(':');
        if (separator <= 0)
            return false;
        key = value.Substring(0, separator).Trim();
        pairValue = value.Substring(separator + 1).Trim();
        return key.Length > 0;
    }

    private static bool TryParseYamlVector(string value, out Vector4 vector)
    {
        vector = Vector4.zero;
        var body = value.Trim();
        if (!body.StartsWith("{", StringComparison.Ordinal) ||
            !body.EndsWith("}", StringComparison.Ordinal))
            return false;
        body = body.Substring(1, body.Length - 2);
        var components = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        foreach (var component in body.Split(','))
        {
            if (!TrySplitYamlPair(component.Trim(), out var key, out var scalar) ||
                !float.TryParse(
                    scalar,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out var parsed))
                return false;
            components[key] = parsed;
        }
        if (!components.TryGetValue("r", out var r) ||
            !components.TryGetValue("g", out var g) ||
            !components.TryGetValue("b", out var b) ||
            !components.TryGetValue("a", out var a))
            return false;
        vector = new Vector4(r, g, b, a);
        return true;
    }

    private static void CopyCompleteRawPineProxyTextures(Material source, Material destination)
    {
        CopyMaterialTexture(source, destination, "_BaseColorMap", "_BaseColorMap", "_BaseMap", "_MainTex");
        CopyMaterialTexture(source, destination, "_BaseMap", "_BaseColorMap", "_BaseMap", "_MainTex");
        CopyMaterialTexture(source, destination, "_MainTex", "_BaseColorMap", "_BaseMap", "_MainTex");
        CopyMaterialTexture(source, destination, "_AlbedoMap", "_BaseColorMap", "_BaseMap", "_MainTex");
        CopyMaterialTexture(source, destination, "_NormalMap", "_NormalMap", "_BumpMap", "Normal_vegetation");
        CopyMaterialTexture(source, destination, "_BumpMap", "_NormalMap", "_BumpMap", "Normal_vegetation");
        CopyMaterialTexture(source, destination, "_MaskMap", "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
        CopyMaterialTexture(source, destination, "_MetallicGlossMap", "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
    }

    private static void ApplyCompleteRawPineTransportOverrides(string materialName, Material destination)
    {
        if (destination == null ||
            !materialName.Equals("Pine_Needle", StringComparison.OrdinalIgnoreCase))
            return;

        // Pine_Needle's source _ANIM=3 variant expects the original prefab's
        // procedural branch/pivot payload. The exported GLB preserves its UV,
        // normal, tangent, colour, and alpha-card geometry, but not that
        // hierarchy. Freeze only displacement inputs; retain every surface,
        // alpha, lighting, culling, tag, queue, and pass value from the raw
        // material record.
        SetMaterialFloatEvenIfHidden(destination, "_ANIM", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_EnableWind", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_UseWind", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_EnableMotionVectorForVertexAnimation", 0f);
        SetMaterialFloatEvenIfHidden(destination, "wind_vegetation", 0f);
        SetMaterialFloatEvenIfHidden(destination, "wind_speed_vegetation", 0f);
        SetMaterialFloatEvenIfHidden(destination, "bend_vegetation", 0f);
        SetMaterialFloatEvenIfHidden(destination, "turbulence_vegetation", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_WindElasticityLvl0", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_WindElasticityLvl1", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_WindElasticityLvlB", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_WindFlutterElasticity", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_WindFlutterPeriodScale", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_WindFlutterPhase", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_WindFlutterScale", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_WindRangeLvl0", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_WindRangeLvl1", 0f);
        SetMaterialFloatEvenIfHidden(destination, "_WindRangeLvlB", 0f);
        SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", false);
        SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", false);
        SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", false);
    }

    private int ApplyBundledNativeMaterialLibrary(GameObject instance, out int templateCount, out string reboundNames)
    {
        templateCount = 0;
        reboundNames = "<none>";
        if (instance == null)
            return 0;
        var library = instance.transform.Find(NativeMaterialLibraryName);
        if (library == null)
            return 0;

        var templatesByName = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        foreach (var renderer in library.GetComponentsInChildren<Renderer>(true))
        {
            foreach (var raw in renderer.sharedMaterials)
            {
                if (raw == null || string.IsNullOrEmpty(raw.name) || templatesByName.ContainsKey(raw.name))
                    continue;
                var shader = FindNativeMaterialShader(raw);
                if (shader == null)
                    continue;
                try
                {
                    // Start from the shader resident in the player's build,
                    // then copy the raw OPERATOR record into that material.
                    // Constructing from the imported raw asset first is not
                    // reliable: Unity has already substituted its missing
                    // authoring shader with Standard and can carry Standard's
                    // defaults forward when the shader is switched later.
                    // CopyPropertiesFromMaterial performs the transfer after
                    // the destination property layout is the live BotD/HDRP
                    // layout, retaining hidden Shader Graph inputs as well.
                    var live = OwnRuntimeMaterial(new Material(shader)
                    {
                        name = "MOD_NATIVE_LIBRARY_" + raw.name
                    });
                    // Imported custom OPERATOR materials become
                    // Hidden/InternalErrorShader inside an external Unity
                    // project. Copying that error material into a live BotD
                    // material erases the native render-state defaults without
                    // recovering its unavailable saved properties. Preserve a
                    // real source only; the proxy textures plus the exact
                    // per-family contract below reconstruct error-shader
                    // records deterministically.
                    if (raw.shader != null &&
                        !raw.shader.name.Equals("Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase))
                        live.CopyPropertiesFromMaterial(raw);
                    live.shader = shader;
                    // Keep the player-approved 0.4.8 pine profile. The later
                    // complete-raw-state experiment failed live lookup and its
                    // fallback changed all pine branch surfaces to white.
                    // Raw records remain validation evidence, but they are not
                    // applied to a fresh runtime Shader Graph material.
                    templatesByName[raw.name] = live;
                }
                catch (Exception ex)
                {
                    log?.LogWarning("Could not clone bundled native material " + raw.name + ": " + ex.Message);
                }
            }
        }

        templateCount = templatesByName.Count;
        if (templateCount == 0)
            return 0;
        var replaced = 0;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var initializedTemplates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var bindings = new List<string>();
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (IsNativeMaterialLibraryRenderer(renderer))
                continue;
            var materials = renderer.sharedMaterials;
            var changed = false;
            for (var index = 0; index < materials.Length; index++)
            {
                var originalName = GetOriginalNativeMaterialName(materials[index] == null ? null : materials[index].name);
                if (string.IsNullOrEmpty(originalName) || !templatesByName.TryGetValue(originalName, out var template))
                    continue;

                // The renderer currently holds the runtime-safe Standard
                // proxy. It is the authoritative, readable path to the
                // bundled base/normal/mask textures and authored tint. Layer
                // those known-good bindings over the raw record once per
                // native material, while the raw record preserves all of the
                // non-proxy Shader Graph state (notably grass AlphaClip).
                if (initializedTemplates.Add(originalName))
                {
                    // The Standard proxy is intentionally neutral when its
                    // source shader cannot expose _BaseColor. Do not let that
                    // fallback white erase the foliage tint already recovered
                    // from the original serialized BotD material record.
                    var serializedNativeTint = ReadMaterialColor(template, "_BaseColor", Color.white);
                    CopyBundleMaterialProperties(materials[index], template);
                    if (IsFoliageMaterial(template) && IsMeaningfulNativeFoliageTint(serializedNativeTint))
                    {
                        if (template.HasProperty("_BaseColor")) template.SetColor("_BaseColor", serializedNativeTint);
                        if (template.HasProperty("_Color")) template.SetColor("_Color", serializedNativeTint);
                    }
                    if (bindings.Count < 16)
                        bindings.Add(DescribeBundledNativeMaterialBinding(originalName, template));
                }
                materials[index] = template;
                changed = true;
                replaced++;
                names.Add(originalName);
            }
            if (changed)
                renderer.sharedMaterials = materials;
        }

        reboundNames = names.Count == 0 ? "<none>" : string.Join(",", names);
        if (bindings.Count > 0)
            log?.LogInfo("Native material library binding audit: " + string.Join("; ", bindings));
        return replaced;
    }

    private static bool IsMeaningfulNativeFoliageTint(Color color)
    {
        // White is the Standard fallback for material records whose original
        // custom Shader Graph was not present in the Unity authoring project.
        // Keep genuine authored tints (grass/oak/barberry/juniper) but leave
        // neutral bark, rocks and other legitimate white-tinted materials
        // alone.
        return color.r >= 0f && color.g >= 0f && color.b >= 0f && color.a > 0f &&
               (Math.Abs(color.r - 1f) > 0.015f || Math.Abs(color.g - 1f) > 0.015f || Math.Abs(color.b - 1f) > 0.015f);
    }

    private static string DescribeBundledNativeMaterialBinding(string sourceName, Material material)
    {
        if (material == null)
            return sourceName + "=<null>";
        var baseTexture = FindFirstMaterialTexture(material, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap");
        var normalTexture = FindFirstMaterialTexture(material, "_NormalMap", "_BumpMap", "Normal_vegetation");
        var maskTexture = FindFirstMaterialTexture(material, "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
        var baseColor = material.HasProperty("_BaseColor")
            ? material.GetColor("_BaseColor")
            : ReadMaterialColor(material, "_Color", Color.white);
        var cutoff = material.HasProperty("_AlphaCutoff") ? material.GetFloat("_AlphaCutoff") : -1f;
        return sourceName +
               "[shader=" + (material.shader == null ? "<null>" : material.shader.name) +
               ",base=" + (baseTexture == null ? "<null>" : baseTexture.name) +
               ",normal=" + (normalTexture == null ? "<null>" : normalTexture.name) +
               ",mask=" + (maskTexture == null ? "<null>" : maskTexture.name) +
               ",tint=" + baseColor +
               ",cutoff=" + cutoff.ToString("0.###") +
               ",queue=" + material.renderQueue +
               ",alphaTest=" + material.IsKeywordEnabled("_ALPHATEST_ON") +
               ",doubleSided=" + material.IsKeywordEnabled("_DOUBLESIDED_ON") + "]";
    }

    private void ProcessFoliageContractAudit()
    {
        if (!IsFoliageContractAuditEnabled())
        {
            foliageContractAuditNextFrame = 0;
            foliageContractAuditPass = 0;
            return;
        }
        if (mapRoot == null || foliageContractAuditNextFrame <= 0 || Time.frameCount < foliageContractAuditNextFrame)
            return;

        var phase = foliageContractAuditPass == 0
            ? "frame+1"
            : foliageContractAuditPass == 1 ? "frame+180" : "frame+900";
        LogFoliageContractAudit(phase);
        foliageContractAuditPass++;
        if (foliageContractAuditPass == 1)
            foliageContractAuditNextFrame = Time.frameCount + 180;
        else if (foliageContractAuditPass == 2)
            foliageContractAuditNextFrame = Time.frameCount + 720;
        else
            foliageContractAuditNextFrame = 0;
    }

    // Captures the material which was serialized in the bundle's hidden
    // library alongside the material actually assigned to playable foliage.
    // Comparing both after several rendered frames tells us whether a game
    // system overwrote the contract after it was initially correct.
    private void LogFoliageContractAudit(string phase)
    {
        if (mapRoot == null)
            return;
        try
        {
            var rawByName = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var liveByName = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            foreach (var renderer in mapRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null)
                    continue;
                var inLibrary = IsNativeMaterialLibraryRenderer(renderer);
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material == null)
                        continue;
                    var originalName = inLibrary
                        ? material.name
                        : GetOriginalNativeMaterialName(material.name) ?? material.name;
                    if (string.IsNullOrEmpty(originalName))
                        continue;
                    if (!IsFoliageMaterial(material) && !ContainsAny(originalName, "Oak", "Bush", "Grass", "Juniper", "Barberry", "Leaf", "Branch", "Bark", "Trunk", "Stump"))
                        continue;
                    if (inLibrary)
                    {
                        if (!rawByName.ContainsKey(originalName))
                            rawByName[originalName] = material;
                    }
                    else if (!liveByName.ContainsKey(originalName))
                    {
                        liveByName[originalName] = material;
                    }
                }
            }

            // The hidden library intentionally contains unused source records
            // (including billboards).  Audit only materials that are actually
            // bound to a playable renderer so this private log remains a
            // focused live-versus-raw comparison rather than a multi-megabyte
            // dump that obscures the spawn and load evidence.
            var names = new List<string>(liveByName.Keys);
            names.Sort(StringComparer.OrdinalIgnoreCase);

            var rows = new List<string>();
            foreach (var name in names)
            {
                rawByName.TryGetValue(name, out var raw);
                liveByName.TryGetValue(name, out var live);
                rows.Add(name + "{raw=" + DescribeFoliageRuntimeMaterial(raw) + ",live=" + DescribeFoliageRuntimeMaterial(live) + "}");
            }
            log?.LogInfo(
                "Foliage contract audit: phase=" + phase +
                ", liveMaterials=" + liveByName.Count +
                ", rawLibraryMaterials=" + rawByName.Count +
                ", entries=" + (rows.Count == 0 ? "<none>" : string.Join("; ", rows)) + ".");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Foliage contract audit failed: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static string DescribeFoliageRuntimeMaterial(Material material)
    {
        if (material == null)
            return "<null>";
        var fields = new[]
        {
            "_AlphaCutoff", "_Alpha_Cutoff_Far", "_AlphaCutoffEnable", "_DoubleSidedEnable",
            "_DoubleSidedNormalMode", "_MaterialTypeMask", "_SurfaceType", "_BlendMode", "_ZWrite",
            "_CullMode", "_CullModeForward", "_ZTestGBuffer", "_ZTestTransparent", "_RenderQueueType",
            "_TransparentDepthPrepassEnable", "_TransparentWritingMotionVec", "_NormalMapKwToggle",
            "_ExtraMapKwToggle", "_NormalScale", "_Colour_Brightness", "_TransmissionEnable",
            "_TransmissionScale", "_DiffusionProfile", "_Thickness", "_SubsurfaceMask", "_TransmissionMask",
            "_Smoothness", "_MetallicRemapMax", "_SmoothnessRemapMax", "_ANIM",
            "Vector1_DDCDCAD2", "Vector1_16F2F1E4", "Vector1_813F3AD6",
            "_Wetness_sm", "_Vertex_AO_sm", "_cutoff"
        };
        var values = new List<string>(fields.Length);
        foreach (var field in fields)
            values.Add(field + "=" + (material.HasProperty(field)
                ? material.GetFloat(field).ToString("0.###")
                : "<absent>"));

        var baseTexture = FindFirstMaterialTexture(material, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap");
        var normalTexture = FindFirstMaterialTexture(material, "_NormalMap", "_BumpMap", "Normal_vegetation");
        var maskTexture = FindFirstMaterialTexture(material, "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
        var keywords = new[]
        {
            "_ALPHATEST_ON", "_DOUBLESIDED_ON", "_NORMALMAPSPACE_TANGENT_SPACE",
            "_ANIM_PROCEDURAL_BRANCH", "_ANIM_SINGLE_PIVOT_COLOR", "_ANIM_HIERARCHY_PIVOT",
            "_MATERIAL_FEATURE_TRANSMISSION", "_DISABLE_DECALS", "_USE_VERTEX_COLOR_AO_G"
        };
        var keywordValues = new List<string>(keywords.Length);
        foreach (var keyword in keywords)
            keywordValues.Add(keyword + "=" + material.IsKeywordEnabled(keyword));

        return "id=" + material.GetInstanceID() +
               ",shader=" + (material.shader == null ? "<null>" : material.shader.name) +
               ",base=" + DescribeFoliageAuditTexture(baseTexture) +
               ",normal=" + DescribeFoliageAuditTexture(normalTexture) +
               ",mask=" + DescribeFoliageAuditTexture(maskTexture) +
               ",tint=" + (material.HasProperty("_Color")
                   ? material.GetColor("_Color").ToString()
                   : material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor").ToString() : "<absent>") +
               ",queue=" + material.renderQueue +
               ",passes=[MOTIONVECTORS=" + material.GetShaderPassEnabled("MOTIONVECTORS") +
               ",TransparentDepthPrepass=" + material.GetShaderPassEnabled("TransparentDepthPrepass") +
               ",TransparentDepthPostpass=" + material.GetShaderPassEnabled("TransparentDepthPostpass") +
               ",TransparentBackface=" + material.GetShaderPassEnabled("TransparentBackface") +
               "]" +
               ",keywords=[" + string.Join(",", keywordValues) + "]" +
               ",values=[" + string.Join(",", values) + "]";
    }

    private static string DescribeFoliageAuditTexture(Texture texture)
    {
        if (texture == null)
            return "<null>";
        var detail = texture.name + "#" + texture.GetInstanceID() + "/" + texture.width + "x" + texture.height;
        if (texture is Texture2D texture2D)
            detail += "/" + texture2D.format + "/mips=" + texture2D.mipmapCount;
        return detail;
    }

    private static Shader FindNativeMaterialShader(Material source)
    {
        // Shader.Find is deliberately performed at runtime. It binds the
        // exact shader graph shipped with the player's installed OPERATOR
        // build rather than serializing an editor-project GUID into the
        // external asset bundle.
        var name = GetNativeMaterialProfileName(source);
        // Exact vanilla Pine_var10/11 LOD0 renderer contract:
        // slot 0 Pine_Needle -> BotD translucent alpha-cutoff;
        // slots 1/2 pine_bark and Trunk_pine_var4 -> SeedMesh_Tree_Bark.
        // Do this before the general foliage/opaque classification so the two
        // bark slots cannot fall through to BotD_Graph_Lit.
        if (name.Equals("pine_bark", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase))
        {
            return Shader.Find(NativeSeedMeshTreeBarkShaderName) ??
                   Shader.Find(NativeOpaqueShaderName);
        }
        // These native boulders are authored for HDRP/Lit, not the Book of
        // the Dead rock graph. Rebinding them as BotD caused the wrong
        // material inputs and made their high-detail mesh look flat or vanish
        // from grazing angles. Keep the original material family per asset.
        if (ContainsAny(name, "SandBag", "Floor_Rock", "Beach Boulder", "Huge Layered Boulder"))
            return Shader.Find(NativeHdrpLitShaderName) ?? Shader.Find(NativeOpaqueShaderName);
        // The granite mesh carries a matching MilkShaders/Lit-Template record
        // with detail-map values. It is deliberately not paired with
        // FlatRock_01's BotD material.
        if (name.Contains("Aset_rock_granite", StringComparison.OrdinalIgnoreCase))
            return Shader.Find(NativeLitTemplateShaderName) ?? Shader.Find(NativeHdrpLitShaderName) ?? Shader.Find(NativeOpaqueShaderName);
        if (IsOctahedralImpostorMaterial(source))
        {
            // LOD0 is forced for this map, but retain the real far-LOD shader
            // for users who later choose to restore native LOD behaviour.
            return Shader.Find(NativeBookOfTheDeadImpostorShaderName) ?? Shader.Find(NativeFoliageShaderName);
        }
        var requested = IsFoliageMaterial(source) ? NativeFoliageShaderName : NativeOpaqueShaderName;
        return Shader.Find(requested);
    }

    private void CopyBundleMaterialProperties(Material source, Material destination)
    {
        if (source == null || destination == null)
            return;

        var sourceProfileName = GetNativeMaterialProfileName(source);
        var transportedPineOpaque =
            sourceProfileName.Equals("pine_bark", StringComparison.OrdinalIgnoreCase) ||
            sourceProfileName.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase);
        if (completeRawPineMaterialInstanceIds.Contains(destination.GetInstanceID()) &&
            IsCompleteRawPineMaterialName(sourceProfileName))
        {
            // Do not overwrite the complete raw state with generic foliage or
            // opaque-plant defaults. The proxy is authoritative only for the
            // portable texture objects and their scale/offset. Then freeze the
            // one procedural branch mode that depends on prefab pivot data the
            // reconstructed GLB transport does not contain.
            CopyCompleteRawPineProxyTextures(source, destination);
            ApplyCompleteRawPineTransportOverrides(sourceProfileName, destination);
            return;
        }
        var scotsPineBranch = IsScotsPineBranchMaterial(sourceProfileName);
        var scotsPineTrunk = IsScotsPineTrunkMaterial(sourceProfileName);

        CopyMaterialColor(source, destination, "_BaseColor", "_BaseColor", "_Color");
        // Standard proxies only expose _Color. BotD exposes both _BaseColor
        // and a legacy/default-white _Color alias, so never let that alias
        // overwrite the actual authored BotD tint on a second repair pass.
        if (!source.HasProperty("_BaseColor"))
            CopyMaterialColor(source, destination, "_Color", "_BaseColor", "_Color");
        CopyMaterialFloat(source, destination, "_Smoothness", "_Smoothness");
        CopyMaterialFloat(source, destination, "_Glossiness", "_Smoothness");
        CopyMaterialFloat(source, destination, "_Metallic", "_Metallic");
        CopyMaterialFloat(source, destination, "_Roughness", "_Roughness");
        CopyMaterialFloat(source, destination, "_NormalScale", "_NormalScale", "_BumpScale");
        // Standard proxy materials preserve the original native normal scale
        // in _BumpScale. The previous repair only queried _NormalScale, which
        // silently flattened normal intensity when moving to the BotD shader.
        CopyMaterialFloat(source, destination, "_BumpScale", "_NormalScale", "_BumpScale");

        // Source paths cover both the extracted OPERATOR materials and the
        // common Unity Standard/SpeedTree aliases.  Destination aliases make
        // this work across HDRP versions used by the shipped game.
        CopyMaterialTexture(source, destination, "_BaseColorMap", "_BaseColorMap", "_BaseMap", "_MainTex");
        CopyMaterialTexture(source, destination, "_BaseMap", "_BaseColorMap", "_BaseMap", "_MainTex");
        CopyMaterialTexture(source, destination, "_MainTex", "_BaseColorMap", "_BaseMap", "_MainTex");
        CopyMaterialTexture(source, destination, "_AlbedoMap", "_BaseColorMap", "_BaseMap", "_MainTex");
        if (transportedPineOpaque)
        {
            // The installed SeedMesh_Tree_Bark shader exposes the native names
            // Normal_vegetation and mask_vegetation. Keep the generic aliases
            // for audit/tool compatibility, but always bind the exact vanilla
            // destinations used by sharedassets21 materials 7 and 14.
            CopyMaterialTexture(source, destination, "_NormalMap", "_NormalMap", "_BumpMap", "Normal_vegetation");
            CopyMaterialTexture(source, destination, "_BumpMap", "_NormalMap", "_BumpMap", "Normal_vegetation");
            CopyMaterialTexture(source, destination, "_MaskMap", "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
            CopyMaterialTexture(source, destination, "_MetallicGlossMap", "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
        }
        else
        {
            CopyMaterialTexture(source, destination, "_NormalMap", "_NormalMap", "_BumpMap", "Normal_vegetation");
            CopyMaterialTexture(source, destination, "_BumpMap", "_NormalMap", "_BumpMap", "Normal_vegetation");
            CopyMaterialTexture(source, destination, "_MaskMap", "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
            CopyMaterialTexture(source, destination, "_MetallicGlossMap", "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
        }
        CopyMaterialTexture(source, destination, "_DetailMap", "_DetailMap", "_DetailAlbedoMap");
        CopyMaterialTexture(source, destination, "_DetailAlbedoMap", "_DetailMap", "_DetailAlbedoMap");
        CopyMaterialTexture(source, destination, "_HeightMap", "_HeightMap");
        CopyMaterialTexture(source, destination, "_BentNormalMap", "_BentNormalMap");
        // The mature Scots-pine proxy stores maps Standard cannot natively
        // serialize in cargo slots.  Restore them to the actual live BotD
        // properties rather than treating the thickness map as emissive.
        if (scotsPineBranch)
            CopyMaterialTexture(source, destination, "_EmissionMap", "_ThicknessMap");
        else
            CopyMaterialTexture(source, destination, "_EmissionMap", "_EmissionMap");
        if (scotsPineTrunk)
            CopyMaterialTexture(source, destination, "_ParallaxMap", "_HeightMap");

        // The standalone proxy stores the original HDRP _BaseColor in its
        // Standard _Color slot.  Use that authored tint (oak and barberry are
        // deliberately not pure white), while still rejecting the all-black
        // value emitted by older missing-shader proxies.
        if (FindFirstMaterialTexture(source, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap") != null)
        {
            var authoredTint = source.HasProperty("_BaseColor")
                ? ReadMaterialColor(source, "_BaseColor", Color.white)
                : ReadMaterialColor(source, "_Color", Color.white);
            if (authoredTint.r < 0.01f && authoredTint.g < 0.01f && authoredTint.b < 0.01f)
                authoredTint = Color.white;
            if (destination.HasProperty("_BaseColor")) destination.SetColor("_BaseColor", authoredTint);
            if (destination.HasProperty("_Color")) destination.SetColor("_Color", authoredTint);
        }

        // Native normal maps are bundled alongside every base map. Explicitly
        // enable them after moving from Standard proxy materials to
        // OPERATOR's live BotD shader graph, otherwise trunks, rocks,
        // sandbags, bushes and terrain can all collapse into flat diffuse
        // surfaces.
        if (FindFirstMaterialTexture(source, "_NormalMap", "_BumpMap", "_BentNormalMap") != null)
        {
            destination.EnableKeyword("_NORMALMAP");
            destination.EnableKeyword("_NORMALMAPSPACE_TANGENT_SPACE");
            if (destination.HasProperty("_EnableNormalMap")) destination.SetFloat("_EnableNormalMap", 1f);
            if (destination.HasProperty("_NormalScale") && destination.GetFloat("_NormalScale") <= 0f)
                destination.SetFloat("_NormalScale", 0.82f);
            if (destination.HasProperty("_BumpScale") && destination.GetFloat("_BumpScale") <= 0f)
                destination.SetFloat("_BumpScale", 0.82f);
        }

        var octahedralImpostor = IsOctahedralImpostorMaterial(source);
        var alphaCutout = (source.HasProperty("_AlphaCutoffEnable") && source.GetFloat("_AlphaCutoffEnable") > 0.5f) ||
                           IsFoliageMaterial(source) || octahedralImpostor;
        if (alphaCutout)
        {
            CopyMaterialFloat(source, destination, "_AlphaCutoff", "_AlphaCutoff");
            CopyMaterialFloat(source, destination, "_Cutoff", "_AlphaCutoff");
            if (destination.HasProperty("_AlphaCutoffEnable")) destination.SetFloat("_AlphaCutoffEnable", 1f);
            if (destination.HasProperty("_AlphaCutoff"))
            {
                var cutoff = source.HasProperty("_AlphaCutoff") ? source.GetFloat("_AlphaCutoff") : 0f;
                if (cutoff <= 0f && source.HasProperty("_Cutoff")) cutoff = source.GetFloat("_Cutoff");
                destination.SetFloat("_AlphaCutoff", cutoff > 0f ? cutoff : 0.38f);
            }
            // The HemiOctahedral impostor is an opaque-cull far-LOD contract;
            // every real leaf/grass card is a two-sided TransparentCutout
            // contract. Do not apply the latter's culling state to the former.
            if (octahedralImpostor)
                ApplyNativeImpostorMaterialState(source, destination);
            else
                ApplyNativeFoliageMaterialState(source, destination);
            // OPERATOR deliberately uses 2450 for ground grass and 2475 for
            // tree/bush cards.  Flattening both to one queue can make nearby
            // leaf planes sort as opaque rectangles against the grass.
            destination.renderQueue = GetNativeFoliageRenderQueue(source);
            SetMaterialKeyword(destination, "_DOUBLESIDED_ON", !octahedralImpostor);
            destination.EnableKeyword("_ALPHATEST_ON");
        }
        else if (IsOpaqueNativePlantMaterial(sourceProfileName))
        {
            // Tree bark is not a generic HDRP opaque prop.  OPERATOR's oak
            // trunks/branches carry the same baked canopy-normal / vertex-AO
            // data as their leaf cards, but under the opaque BotD shader.
            // Rehydrate that distinct contract from the matching raw bark
            // records instead of leaving a fresh material at HDRP defaults.
            ApplyNativeOpaquePlantMaterialState(source, destination);
        }
        else if (IsNativeHdrpLitOpaquePropMaterial(sourceProfileName))
        {
            // These props use the game's HDRP/Lit family, not the BotD
            // foliage family.  External-bundle imports retain their texture
            // maps but lose the serialized HDRP render queue, displacement,
            // mask remaps, and stencil state.  A live capture proved the
            // result was incorrectly at queue 2000 while the game's matching
            // records are 2225. Rehydrate the exact per-asset contract so
            // rocks and sandbags are not pale, flat, or angle-dependent.
            ApplyNativeHdrpLitOpaquePropMaterialState(source, destination);
        }
        else if (sourceProfileName.Contains("ForestTerrain", StringComparison.OrdinalIgnoreCase))
        {
            // Dirt and grass are also naturally matte. This prevents the
            // terrain blend from reading as a pale reflective sheet.
            if (destination.HasProperty("_Smoothness")) destination.SetFloat("_Smoothness", ForestTerrainSurfaceSmoothness);
            if (destination.HasProperty("_SmoothnessRemapMin")) destination.SetFloat("_SmoothnessRemapMin", ForestTerrainSurfaceSmoothness);
            if (destination.HasProperty("_SmoothnessRemapMax")) destination.SetFloat("_SmoothnessRemapMax", ForestTerrainSurfaceSmoothness);
            if (destination.HasProperty("_Metallic")) destination.SetFloat("_Metallic", 0f);
            if (destination.HasProperty("_MetallicRemapMin")) destination.SetFloat("_MetallicRemapMin", 0f);
            if (destination.HasProperty("_MetallicRemapMax")) destination.SetFloat("_MetallicRemapMax", 0f);
            if (destination.HasProperty("_ReceivesSSR")) destination.SetFloat("_ReceivesSSR", 0f);
            if (destination.HasProperty("_GlossyReflections")) destination.SetFloat("_GlossyReflections", 0f);
            if (destination.HasProperty("_SpecularHighlights")) destination.SetFloat("_SpecularHighlights", 0f);
        }
    }

    private static bool IsFoliageMaterial(Material material)
    {
        var name = GetNativeMaterialProfileName(material);
        // Do not classify a material from the word "BakedWind" alone.  The
        // official game uses that suffix on both alpha-tested leaf/branch
        // cards and opaque bark/trunk meshes.  Sending the latter through the
        // translucent-alpha-cutoff shader is a material-contract violation.
        if (IsOctahedralImpostorMaterial(material) || IsOpaqueNativePlantMaterial(name))
            return false;
        return ContainsAny(
            name,
            "Tree", "Pine", "Oak", "Bush", "Leaf", "Grass", "Meadow", "Foliage", "Juniper", "Barberry",
            "Branch", "Billboard", "BakedWind");
    }

    private static bool IsOctahedralImpostorMaterial(Material material)
    {
        var name = GetNativeMaterialProfileName(material);
        return name.Contains("Octahedral Impostor", StringComparison.OrdinalIgnoreCase);
    }

    // Runtime-safe bundle materials are deliberately named NATIVE_PROXY_* so
    // a later source-material repair can identify them. Profile selection
    // must use the original material identity: otherwise
    // NATIVE_PROXY_Pine_Needle misses Pine_Needle's exact alpha-cutoff, wind,
    // and translucency state even though its alpha texture is correct.
    private static string GetNativeMaterialProfileName(Material material)
    {
        var name = material == null ? string.Empty : material.name ?? string.Empty;
        var original = GetOriginalNativeMaterialName(name);
        if (!string.IsNullOrEmpty(original))
            return original;
        if (name.StartsWith("MOD_", StringComparison.OrdinalIgnoreCase))
            name = name.Substring("MOD_".Length);
        return name;
    }

    private static bool IsOpaqueNativePlantMaterial(string name)
    {
        return ContainsAny(name ?? string.Empty, "Bark", "Trunk", "Stump");
    }

    private static bool IsScotsPineBranchMaterial(string name)
    {
        return string.Equals(name, "branches_BakedWind_25m", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsScotsPineTrunkMaterial(string name)
    {
        return string.Equals(name, "trunk_noDisplacement_BakedWind_25m", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNativeHdrpLitOpaquePropMaterial(string name)
    {
        return ContainsAny(
            name ?? string.Empty,
            "Beach Boulder", "Huge Layered Boulder", "SandBag", "M_Sandbag");
    }

    private static void ApplyNativeHdrpLitOpaquePropMaterialState(Material source, Material destination)
    {
        if (source == null || destination == null)
            return;

        var name = GetNativeMaterialProfileName(source);
        var beachSmall = name.Contains("Beach Boulder_wc0medv", StringComparison.OrdinalIgnoreCase);
        var beachLarge = name.Contains("Beach Boulder_wdpmegm", StringComparison.OrdinalIgnoreCase);
        var layeredBoulder = name.Contains("Huge Layered Boulder_ujomfhrfa", StringComparison.OrdinalIgnoreCase);
        var sandbag = ContainsAny(name, "SandBag", "M_Sandbag");

        // Values below are copied from the matching OPERATOR serialized HDRP
        // materials in OperatorNativeAssets/Material.  Keep this explicit:
        // imported records become Hidden/InternalErrorShader in an external
        // Unity project, so CopyPropertiesFromMaterial cannot preserve these
        // otherwise-hidden HDRP inputs at runtime.
        var aoMin = beachSmall ? 0.79315704f : beachLarge ? 0.32141f : layeredBoulder ? 0.48280334f : 0f;
        var aoMax = beachSmall ? 0.844479f : beachLarge ? 0.38828412f : layeredBoulder ? 0.5846854f : 1f;
        var metallic = layeredBoulder ? 0f : 1f;
        var metallicMin = beachSmall ? 0.07516849f : layeredBoulder ? 0.06748864f : 0f;
        var metallicMax = beachSmall ? 0.15500262f : layeredBoulder ? 0.64438677f : 1f;
        var smoothness = layeredBoulder ? 0.056f : 0.5f;
        var smoothnessMin = layeredBoulder ? 0.29591176f : 0f;
        var smoothnessMax = beachSmall ? 0.19202381f : beachLarge ? 0.07030946f : layeredBoulder ? 0.31960726f : 0.237f;
        var displacementMode = sandbag ? 0f : 2f;
        var hasHeightMap = !sandbag;

        SetMaterialFloat(destination, "_SurfaceType", 0f);
        SetMaterialFloat(destination, "_BlendMode", 0f);
        SetMaterialFloat(destination, "_ZWrite", 1f);
        SetMaterialFloat(destination, "_SrcBlend", 1f);
        SetMaterialFloat(destination, "_DstBlend", 0f);
        SetMaterialFloat(destination, "_AlphaSrcBlend", 1f);
        SetMaterialFloat(destination, "_AlphaDstBlend", 0f);
        SetMaterialFloat(destination, "_CullMode", 2f);
        SetMaterialFloat(destination, "_CullModeForward", 2f);
        SetMaterialFloat(destination, "_OpaqueCullMode", 2f);
        SetMaterialFloat(destination, "_TransparentCullMode", 2f);
        SetMaterialFloat(destination, "_DoubleSidedEnable", 0f);
        SetMaterialFloat(destination, "_DoubleSidedGIMode", 0f);
        SetMaterialFloat(destination, "_DoubleSidedNormalMode", 1f);
        SetMaterialVector(destination, "_DoubleSidedConstants", new Vector4(1f, 1f, -1f, 0f));
        SetMaterialFloat(destination, "_RenderQueueType", 1f);
        SetMaterialFloat(destination, "_MaterialID", 1f);
        SetMaterialFloat(destination, "_AlphaCutoffEnable", 0f);
        SetMaterialFloat(destination, "_AlphaCutoff", 0.5f);
        SetMaterialFloat(destination, "_AlphaCutoffShadow", 0.5f);
        SetMaterialFloat(destination, "_AlphaCutoffPrepass", 0.5f);
        SetMaterialFloat(destination, "_AlphaCutoffPostpass", 0.5f);
        SetMaterialFloat(destination, "_UseShadowThreshold", 0f);
        SetMaterialFloat(destination, "_ZTestDepthEqualForOpaque", 3f);
        SetMaterialFloat(destination, "_ZTestGBuffer", 4f);
        SetMaterialFloat(destination, "_ZTestTransparent", 4f);
        SetMaterialFloat(destination, "_StencilRef", 0f);
        SetMaterialFloat(destination, "_StencilRefDepth", 8f);
        SetMaterialFloat(destination, "_StencilRefGBuffer", 10f);
        SetMaterialFloat(destination, "_StencilRefMV", 40f);
        SetMaterialFloat(destination, "_StencilWriteMask", 6f);
        SetMaterialFloat(destination, "_StencilWriteMaskDepth", 9f);
        SetMaterialFloat(destination, "_StencilWriteMaskGBuffer", 15f);
        SetMaterialFloat(destination, "_StencilWriteMaskMV", 41f);
        SetMaterialFloat(destination, "_SupportDecals", 1f);
        SetMaterialFloat(destination, "_ReceivesSSR", 1f);
        SetMaterialFloat(destination, "_ReceivesSSRTransparent", 0f);
        SetMaterialFloat(destination, "_EnableFogOnTransparent", 1f);
        SetMaterialFloat(destination, "_EnableBlendModePreserveSpecularLighting", 1f);
        SetMaterialFloat(destination, "_TransparentDepthPrepassEnable", 0f);
        SetMaterialFloat(destination, "_TransparentDepthPostpassEnable", 0f);
        SetMaterialFloat(destination, "_TransparentWritingMotionVec", 0f);
        SetMaterialFloat(destination, "_TransparentBackfaceEnable", 0f);
        SetMaterialFloat(destination, "_TransparentZWrite", 0f);
        SetMaterialFloat(destination, "_DepthOffsetEnable", 0f);
        SetMaterialFloat(destination, "_NormalMapSpace", 0f);
        SetMaterialFloat(destination, "_NormalScale", 1f);
        SetMaterialFloat(destination, "_BumpScale", 1f);
        SetMaterialFloat(destination, "_AORemapMin", aoMin);
        SetMaterialFloat(destination, "_AORemapMax", aoMax);
        SetMaterialFloat(destination, "_Metallic", metallic);
        SetMaterialFloat(destination, "_MetallicRemapMin", metallicMin);
        SetMaterialFloat(destination, "_MetallicRemapMax", metallicMax);
        SetMaterialFloat(destination, "_Smoothness", smoothness);
        SetMaterialFloat(destination, "_SmoothnessRemapMin", smoothnessMin);
        SetMaterialFloat(destination, "_SmoothnessRemapMax", smoothnessMax);
        SetMaterialFloat(destination, "_GlossMapScale", sandbag ? 0.237f : 1f);
        SetMaterialFloat(destination, "_SpecularOcclusionMode", 1f);
        SetMaterialFloat(destination, "_SpecularAAScreenSpaceVariance", 0.1f);
        SetMaterialFloat(destination, "_SpecularAAThreshold", 0.2f);
        SetMaterialFloat(destination, "_EnergyConservingSpecularColor", 1f);
        SetMaterialFloat(destination, "_Ior", 1.5f);
        SetMaterialFloat(destination, "_DisplacementMode", displacementMode);
        SetMaterialFloat(destination, "_DisplacementLockObjectScale", hasHeightMap ? 1f : 0f);
        SetMaterialFloat(destination, "_DisplacementLockTilingScale", hasHeightMap ? 1f : 0f);
        SetMaterialFloat(destination, "_HeightAmplitude", sandbag ? 0.02f : 0f);
        SetMaterialFloat(destination, "_HeightCenter", sandbag ? 0.5f : 1f);
        SetMaterialFloat(destination, "_HeightMin", -1f);
        SetMaterialFloat(destination, "_HeightMax", 1f);
        SetMaterialFloat(destination, "_HeightTessAmplitude", 2f);
        SetMaterialFloat(destination, "_HeightTessCenter", 0.5f);
        SetMaterialFloat(destination, "_HeightPoMAmplitude", sandbag ? 2f : 0f);
        SetMaterialFloat(destination, "_PPDMinSamples", 5f);
        SetMaterialFloat(destination, "_PPDMaxSamples", 15f);
        SetMaterialFloat(destination, "_PPDLodThreshold", 5f);
        SetMaterialFloat(destination, "_PPDPrimitiveLength", 1f);
        SetMaterialFloat(destination, "_PPDPrimitiveWidth", 1f);
        SetMaterialFloat(destination, "_TransmissionEnable", 1f);
        SetMaterialFloat(destination, "_TransmissionMask", 1f);
        SetMaterialFloat(destination, "_SubsurfaceMask", 1f);
        SetMaterialFloat(destination, "_Thickness", 1f);
        SetMaterialFloat(destination, "_EmissiveIntensity", 1f);
        SetMaterialFloat(destination, "_EmissiveIntensityUnit", 0f);
        SetMaterialFloat(destination, "_UseEmissiveIntensity", 0f);
        SetMaterialFloat(destination, "_EmissiveColorMode", 1f);
        SetMaterialFloat(destination, "_EmissiveExposureWeight", 1f);
        SetMaterialColor(destination, "_BaseColor", sandbag
            ? new Color(0.6320754f, 0.6320754f, 0.6320754f, 1f)
            : Color.white);
        SetMaterialColor(destination, "_Color", sandbag
            ? new Color(0.6320754f, 0.6320754f, 0.6320754f, 1f)
            : Color.white);
        SetMaterialColor(destination, "_EmissionColor", Color.white);
        SetMaterialColor(destination, "_EmissiveColor", new Color(0f, 0f, 0f, 1f));
        SetMaterialColor(destination, "_EmissiveColorLDR", new Color(0f, 0f, 0f, 1f));

        // Match m_ValidKeywords and disabledShaderPasses from the exact game
        // records. The opaque depth/GBuffer passes must own these props; they
        // must not fall back to an HDRP transparent/default pass family.
        SetMaterialKeyword(destination, "_ALPHATEST_ON", false);
        SetMaterialKeyword(destination, "_DOUBLESIDED_ON", false);
        SetMaterialKeyword(destination, "_MASKMAP", true);
        SetMaterialKeyword(destination, "_NORMALMAP", true);
        SetMaterialKeyword(destination, "_NORMALMAP_TANGENT_SPACE", true);
        SetMaterialKeyword(destination, "_DISABLE_SSR_TRANSPARENT", true);
        SetMaterialKeyword(destination, "_DISPLACEMENT_LOCK_TILING_SCALE", hasHeightMap);
        SetMaterialKeyword(destination, "_HEIGHTMAP", hasHeightMap);
        SetMaterialKeyword(destination, "_PIXEL_DISPLACEMENT", hasHeightMap);
        SetMaterialKeyword(destination, "_PIXEL_DISPLACEMENT_LOCK_OBJECT_SCALE", hasHeightMap);
        destination.renderQueue = 2225;
        destination.SetOverrideTag("RenderType", "Opaque");
        destination.SetShaderPassEnabled("TransparentDepthPrepass", false);
        destination.SetShaderPassEnabled("TransparentDepthPostpass", false);
        destination.SetShaderPassEnabled("TransparentBackface", false);
        destination.SetShaderPassEnabled("RayTracingPrepass", false);
        destination.SetShaderPassEnabled("MOTIONVECTORS", false);
        destination.SetShaderPassEnabled("DistortionVectors", false);
    }

    private static int GetNativeFoliageRenderQueue(Material source)
    {
        var name = GetNativeMaterialProfileName(source);
        // Pine_Needle is authored at the same 2450 alpha-cutout queue as
        // ground grass, not the 2475 broadleaf/bush queue. This source value
        // matters where its dense card clusters overlap grass and branches.
        return ContainsAny(name, "Grass", "Meadow", "Pine_Needle") ? 2450 : 2475;
    }

    private static void ApplyNativeFoliageMaterialState(Material source, Material destination)
    {
        var name = GetNativeMaterialProfileName(source);
        var billboard = ContainsAny(name, "Billboard", "Impostor");
        var grass = ContainsAny(name, "Grass", "Meadow");
        var barberry = name.Contains("Barberry", StringComparison.OrdinalIgnoreCase);
        var juniper = name.Contains("Juniper", StringComparison.OrdinalIgnoreCase);
        var oak = name.Contains("Oak_White", StringComparison.OrdinalIgnoreCase);
        var branch = name.Contains("branches", StringComparison.OrdinalIgnoreCase);
        var pineNeedle = name.Equals("Pine_Needle", StringComparison.OrdinalIgnoreCase);

        // Portable Standard proxies only retain their base, normal, mask and
        // near-cutoff values.  Reconstruct the rest from the exact extracted
        // OPERATOR material contracts.  These are intentionally profiles, not
        // generic "foliage defaults": grass, oak, juniper and branches use
        // different wind modes, alpha thresholds and vertex-AO settings.
        var cutoff = ReadProxyCutoff(source, 0.38f);
        var alphaFar = cutoff;
        var normalScale = 1f;
        var metallicRemapMax = 0f;
        var smoothnessRemapMax = 0f;
        var smoothness = 0f;
        var aoRemapMin = 0f;
        var vertexAoStrength = 0f;
        var useVertexAo = false;
        var colourBrightness = 0f;
        var animationMode = 3f;
        var transmissionScale = 1f;
        var thickness = 0f;
        var subsurfaceMask = 0f;
        var transmissionMask = 0f;
        var diffusionProfile = 2.6486764f;
        var diffusionProfileHash = 2.9353838f;
        var materialId = 1f;
        var doubleSidedNormalMode = billboard ? 1f : 2f;
        var doubleSidedGiMode = grass ? 3f : 0f;
        var normalFlip = 0f;
        // These values are part of the BotD shader's serialized material
        // contract, not cosmetic editor metadata. A fresh Material(shader)
        // defaults to material-type mask 2 and the HDLitShader tag; official
        // alpha cards instead use type 32/34 and TransparentCutout. Leaving
        // those defaults intact is what makes RGB atlas backgrounds render as
        // opaque rectangles even with a valid alpha channel and cutoff.
        var materialTypeMask = (barberry || oak) ? 34f : 32f;
        var supportDecals = grass ? 0f : 1f;
        var transparentDepthPrepass = grass ? 1f : 0f;
        var transparentWritingMotionVectors = grass ? 1f : 0f;

        if (grass)
        {
            // MixedGrass afghan: generic profile code previously enabled
            // vertex AO that this card texture does not use, and rendered it
            // at the bush queue.  Those two deviations are visible as the
            // opaque blue-grey rectangles reported in the map.
            cutoff = 0.5f;
            alphaFar = 0.5f;
            normalScale = 1f;
            metallicRemapMax = 1f;
            smoothnessRemapMax = 0.5f;
            smoothness = 0.576f;
            colourBrightness = 0.195f;
            doubleSidedNormalMode = 3f;
            thickness = 0.93f;
            subsurfaceMask = 1f;
            transmissionMask = 1f;
        }
        else if (barberry)
        {
            cutoff = 0.15f;
            alphaFar = 0.15f;
            metallicRemapMax = 1f;
            smoothnessRemapMax = 0.5f;
            aoRemapMin = 0.75f;
            vertexAoStrength = 0.85f;
            useVertexAo = true;
            transmissionScale = 1f;
            materialId = 5f;
        }
        else if (juniper)
        {
            cutoff = 0.569f;
            alphaFar = 0.5f;
            normalScale = 2.5f;
            smoothnessRemapMax = 0.2f;
            smoothness = 1f;
            vertexAoStrength = 0.3f;
            useVertexAo = true;
            animationMode = 1f;
            normalFlip = 1f;
            thickness = 1.5f;
            subsurfaceMask = 1f;
            diffusionProfile = 3.28339f;
            diffusionProfileHash = 3.8956573f;
        }
        else if (oak)
        {
            cutoff = 0.178f;
            alphaFar = 0.245f;
            metallicRemapMax = 0.409f;
            smoothnessRemapMax = 0.43f;
            vertexAoStrength = 1f;
            useVertexAo = true;
            transmissionScale = 4f;
        }
        else if (pineNeedle)
        {
            // Values are transcribed from OPERATOR's shipped
            // `Pine_Needle` record in sharedassets21. Unlike generic
            // broadleaf cards it uses a 0.6 near cutoff, a 0.5 far cutoff,
            // vertex-green AO, its own diffusion profile, and the 2450
            // alpha-test queue. Keeping the source profile prevents either
            // opaque atlas rectangles or the washed-out, sparse-looking
            // fallback foliage produced by generic BotD defaults.
            cutoff = 0.6f;
            alphaFar = 0.5f;
            metallicRemapMax = 1f;
            smoothnessRemapMax = 0.696f;
            smoothness = 0.5f;
            vertexAoStrength = 0.3f;
            useVertexAo = true;
            thickness = 1f;
            subsurfaceMask = 1f;
            diffusionProfile = 2.1780818f;
            diffusionProfileHash = 2.1780818f;
            doubleSidedGiMode = 1f;
            supportDecals = 0f;
            transparentDepthPrepass = 1f;
            transparentWritingMotionVectors = 0f;
            // The two mod-owned pine LOD0s are reconstructed from exported
            // mesh streams rather than loaded as their original serialized
            // tree prefab. Live gameplay proved that enabling the source
            // material's procedural-branch variant on that transport
            // displaces needle cards into long spikes. Preserve the complete
            // native Pine_Needle surface contract, but keep only these cloned
            // Forest material instances static until the original prefab's
            // packed wind/pivot contract can be transported intact.
            animationMode = 0f;
        }
        else if (branch)
        {
            // The 25m branch atlas is a separate official material with a
            // lower normal strength and a 0.5 cutoff.  The regular branch
            // material uses hierarchy-pivot wind and a 0.35 cutoff.
            var branch25m = name.Contains("25m", StringComparison.OrdinalIgnoreCase);
            cutoff = branch25m ? 0.5f : 0.35f;
            alphaFar = 0.5f;
            normalScale = branch25m ? 1f : 5f;
            metallicRemapMax = branch25m ? 1f : 0f;
            animationMode = IsScotsPineBranchMaterial(name) ? 0f : 2f;
            vertexAoStrength = 1f;
            normalFlip = 1f;
            if (branch25m)
            {
                // Exact `branches_BakedWind_25m` delta: it is a two-sided
                // alpha-card material with a real thickness map, but it does
                // not enable the green-channel vertex-AO keyword used by the
                // oak family. Its source profile is distinct from generic
                // branches and avoids the pale/sparse fallback crown.
                thickness = 1f;
                subsurfaceMask = 1f;
                diffusionProfile = 3.28339f;
                diffusionProfileHash = 3.8956573f;
                useVertexAo = false;
            }
        }

        SetMaterialFloat(destination, "_CullModeForward", 0f);
        SetMaterialFloat(destination, "_CullMode", 0f);
        // The native BotD foliage records explicitly set this hidden HDRP
        // property in addition to the shader keyword.  The keyword alone is
        // insufficient when the material began life as a Standard proxy:
        // HDRP can retain its default one-sided render-state and expose card
        // backs/atlas background incorrectly.
        SetMaterialFloat(destination, "_DoubleSidedEnable", 1f);
        SetMaterialFloat(destination, "_DoubleSidedGIMode", doubleSidedGiMode);
        SetMaterialFloat(destination, "_ZWrite", 1f);
        SetMaterialFloat(destination, "_SurfaceType", 0f);
        SetMaterialFloat(destination, "_BlendMode", 0f);
        SetMaterialFloat(destination, "_SrcBlend", 1f);
        SetMaterialFloat(destination, "_DstBlend", 0f);
        SetMaterialFloat(destination, "_AlphaSrcBlend", 1f);
        SetMaterialFloat(destination, "_AlphaDstBlend", 0f);
        SetMaterialFloat(destination, "_RenderQueueType", 1f);
        SetMaterialFloat(destination, "_MaterialTypeMask", materialTypeMask);
        // Native alpha cards render a depth prepass, then use Equal for their
        // GBuffer pass and LessEqual for the transparent fallback. Fresh BotD
        // materials default to the opposite values. That divergence is a
        // known cause of full-card artifacts even with _ALPHATEST_ON and a
        // valid alpha-bearing texture, so restore the shipped values exactly.
        SetMaterialFloat(destination, "_ZTestDepthEqualForOpaque", 3f);
        SetMaterialFloat(destination, "_ZTestGBuffer", 3f);
        SetMaterialFloat(destination, "_ZTestTransparent", 4f);
        SetMaterialFloat(destination, "_TransparentCullMode", 2f);
        SetMaterialFloat(destination, "_OpaqueCullMode", 2f);
        SetMaterialFloat(destination, "_UseShadowThreshold", 0f);
        SetMaterialFloat(destination, "_SupportDecals", supportDecals);
        SetMaterialFloat(destination, "_TransparentDepthPrepassEnable", transparentDepthPrepass);
        SetMaterialFloat(destination, "_TransparentDepthPostpassEnable", 0f);
        SetMaterialFloat(destination, "_TransparentWritingMotionVec", transparentWritingMotionVectors);
        SetMaterialFloat(destination, "_EnableFogOnTransparent", 1f);
        SetMaterialFloat(destination, "_EnableBlendModePreserveSpecularLighting", 1f);
        SetMaterialFloat(destination, "_ReceivesSSR", 1f);
        SetMaterialFloat(destination, "_ReceivesSSRTransparent", 0f);
        SetMaterialFloat(destination, "_ExcludeFromTUAndAA", 0f);
        SetMaterialFloat(destination, "_AlphaCutoffEnable", 1f);
        SetMaterialFloat(destination, "_AlphaCutoff", cutoff);
        SetMaterialFloat(destination, "_Alpha_Cutoff_Far", alphaFar);
        SetMaterialFloat(destination, "_Alpha_Cutoff_Far_Distance", 15f);
        // The installed BotD graph consumes _AlphaCutoff. AssetRipper also
        // serializes legacy editor-only names (AlphaClip / _AlphaClipThreshold)
        // that are not shader inputs in OPERATOR; setting those names cannot
        // enable clipping. The real cutoff and material-type mask above are
        // the authoritative runtime contract.
        SetMaterialFloat(destination, "_AlphaCutoffShadow", 0.5f);
        SetMaterialFloat(destination, "_AlphaCutoffPrepass", 0.5f);
        SetMaterialFloat(destination, "_AlphaCutoffPostpass", 0.5f);
        SetMaterialFloat(destination, "_DoubleSidedNormalMode", doubleSidedNormalMode);
        SetMaterialVector(destination, "_DoubleSidedConstants", billboard
            ? new Vector4(1f, 1f, -1f, 0f)
            : new Vector4(1f, 1f, 1f, 0f));
        SetMaterialFloat(destination, "_CullModeNormalFlip", normalFlip);
        SetMaterialFloat(destination, "_AORemapMin", billboard ? 1f : aoRemapMin);
        SetMaterialFloat(destination, "_AORemapMax", 1f);
        SetMaterialFloat(destination, "_MetallicRemapMin", 0f);
        SetMaterialFloat(destination, "_ANIM", animationMode);
        SetMaterialFloat(destination, "_TransmissionEnable", 1f);
        SetMaterialFloat(destination, "_TransmissionScale", transmissionScale);
        SetMaterialFloat(destination, "_TransmissionMask", transmissionMask);
        SetMaterialFloat(destination, "_SubsurfaceMask", subsurfaceMask);
        SetMaterialFloat(destination, "_Thickness", thickness);
        SetMaterialFloat(destination, "_DiffusionProfile", diffusionProfile);
        SetMaterialFloat(destination, "_DiffusionProfileHash", diffusionProfileHash);
        SetMaterialFloat(destination, "_NormalScale", normalScale);
        SetMaterialFloat(destination, "_NormalMapKwToggle", grass ? 0f : 1f);
        SetMaterialFloat(destination, "_ExtraMapKwToggle", FindFirstMaterialTexture(source, "_MaskMap", "_MetallicGlossMap") == null ? 0f : 1f);
        SetMaterialFloat(destination, "_NatureRendererInstancing", (barberry || oak) ? 1f : 0f);
        SetMaterialFloat(destination, "_TreeAO", 1f);
        SetMaterialFloat(destination, "_Vertex_AO_Strength", vertexAoStrength);
        SetMaterialFloat(destination, "_USE_VERTEX_COLOR_AO_G", useVertexAo ? 1f : 0f);
        SetMaterialFloat(destination, "_Colour_Brightness", colourBrightness);
        SetMaterialFloat(destination, "_MaterialID", materialId);
        SetMaterialFloat(destination, "_MetallicRemapMax", metallicRemapMax);
        SetMaterialFloat(destination, "_SmoothnessRemapMax", smoothnessRemapMax);
        SetMaterialFloat(destination, "_Smoothness", smoothness);
        ApplyNativeFoliageColourProfile(name, destination);
        SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", animationMode == 3f);
        SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", animationMode == 1f);
        SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", animationMode == 2f);
        destination.EnableKeyword("_NORMALMAPSPACE_TANGENT_SPACE");
        SetMaterialKeyword(destination, "_USE_VERTEX_COLOR_AO_G", useVertexAo);
        SetMaterialKeyword(destination, "_MATERIAL_FEATURE_TRANSMISSION", barberry);
        SetMaterialKeyword(destination, "_DISABLE_DECALS", grass);
        destination.EnableKeyword("_DETAILMODE_OFF");
        destination.EnableKeyword("_DISABLE_SSR_TRANSPARENT");
        destination.SetOverrideTag("RenderType", "TransparentCutout");
        destination.SetOverrideTag("MotionVector", "User");
        SetNativeFoliageShaderPasses(destination);
        if (oak)
            ApplyNativeOakLeafMaterialState(name, destination);
        else if (pineNeedle)
            ApplyNativePineNeedleMaterialState(destination);
        else if (IsScotsPineBranchMaterial(name))
            ApplyNativeScotsPineBranchMaterialState(destination);
    }

    private static void ApplyNativeOakLeafMaterialState(string materialName, Material destination)
    {
        if (destination == null)
            return;

        // The oak cards are authored as a canopy system, rather than generic
        // cutout quads.  These values are the complete tree-only delta from
        // the extracted `Oak_White_Desktop_*_Mat` records.  In particular,
        // they preserve the renormalized-mesh vertex AO and the per-variant
        // hierarchy wind parameters; a fresh BotD material lacks both.
        var field4 = (materialName ?? string.Empty).Contains("Field_4", StringComparison.OrdinalIgnoreCase);
        SetMaterialFloat(destination, "_Diffusion_Profile", 2.6486764f);
        SetMaterialFloat(destination, "_ExtraMapKwToggle", 1f);
        SetMaterialFloat(destination, "_NormalMapKwToggle", 1f);
        SetMaterialFloat(destination, "_Normal_Strength", 1f);
        SetMaterialFloat(destination, "_Shadow_Strength_Multiplier", 0.75f);
        SetMaterialFloat(destination, "_Smoothness_Max", 0.3f);
        SetMaterialFloat(destination, "_Smoothness_Min", 0f);
        SetMaterialFloat(destination, "_Thickness_Multiplier", 1f);
        SetMaterialFloat(destination, "_THICKNESSISAO", 0f);
        SetMaterialFloat(destination, "_TRANSMISSIONISAO", 0f);
        SetMaterialFloat(destination, "_TransmissionIsAo", 0f);
        SetMaterialFloat(destination, "_TranslucentFrenselMinRemap", 0.5f);
        SetMaterialFloat(destination, "_TranslucentFrenselStrength", 1f);
        SetMaterialFloat(destination, "_Tree12Width", 10f);
        SetMaterialFloat(destination, "_TreeAO", 1f);
        SetMaterialFloat(destination, "_TreeAO2", 2.4f);
        SetMaterialFloat(destination, "_TreeAOBias", 0.1f);
        SetMaterialFloat(destination, "_TreeAOBias2", 0.35f);
        SetMaterialFloat(destination, "_TreeDO", 7.5f);
        SetMaterialFloat(destination, "_TreeDO2", 5f);
        SetMaterialFloat(destination, "_TreeDOBias", 0f);
        SetMaterialFloat(destination, "_TreeDOBias2", 0f);
        SetMaterialFloat(destination, "_USE_TRANSPARENT_SHADOWS", 0f);
        SetMaterialFloat(destination, "_UseDithering", 0f);
        SetMaterialFloat(destination, "_WIND_BRANCH1", 1f);
        SetMaterialFloat(destination, "_WIND_BRANCH2", 1f);
        SetMaterialFloat(destination, "_WIND_RIPPLE", 1f);
        SetMaterialFloat(destination, "_WIND_SHARED", 1f);
        SetMaterialFloat(destination, "_WIND_SHIMMER", 1f);
        SetMaterialFloat(destination, "_WindElasticityLvl0", 1.03f);
        SetMaterialFloat(destination, "_WindElasticityLvl1", 1.62f);
        SetMaterialFloat(destination, "_WindElasticityLvlB", field4 ? 0.044f : 0.1f);
        SetMaterialFloat(destination, "_WindFakeSingleObjectPivot", 0f);
        SetMaterialFloat(destination, "_WindFlutterElasticity", field4 ? 0.201f : 0.304f);
        SetMaterialFloat(destination, "_WindFlutterPeriodScale", field4 ? 3f : 0.47f);
        SetMaterialFloat(destination, "_WindFlutterPhase", field4 ? 150f : 23.9f);
        SetMaterialFloat(destination, "_WindFlutterScale", field4 ? 0.5f : 0.197f);
        SetMaterialFloat(destination, "_WindRangeLvl0", 5.88f);
        SetMaterialFloat(destination, "_WindRangeLvl1", 0.99f);
        SetMaterialFloat(destination, "_WindRangeLvlB", field4 ? 26.5f : 23.9f);
    }

    private static void ApplyNativePineNeedleMaterialState(Material destination)
    {
        if (destination == null)
            return;

        // Exact non-default delta from the shipped `Pine_Needle` material.
        // The imported bundle intentionally contains a portable Standard
        // proxy, so these hidden BotD Shader Graph inputs must be rebuilt only
        // after the live game's foliage shader has been selected.
        SetMaterialFloat(destination, "_DiffusionProfile", 2.1780818f);
        SetMaterialFloat(destination, "_Diffusion_Profile", 2.1780818f);
        SetMaterialFloat(destination, "_DiffusionProfileHash", 2.1780818f);
        SetMaterialFloat(destination, "_ExtraMapKwToggle", 1f);
        SetMaterialFloat(destination, "_NormalMapKwToggle", 1f);
        SetMaterialFloat(destination, "_Shadow_Strength_Multiplier", 0.9f);
        SetMaterialFloat(destination, "_Thickness_Multiplier", 0.5f);
        SetMaterialFloat(destination, "_THICKNESSISAO", 0f);
        SetMaterialFloat(destination, "_TreeAO", 1f);
        SetMaterialFloat(destination, "_TreeAO2", 2.4f);
        SetMaterialFloat(destination, "_TreeAOBias", 0.1f);
        SetMaterialFloat(destination, "_TreeAOBias2", 0.35f);
        SetMaterialFloat(destination, "_TreeDO", 7.5f);
        SetMaterialFloat(destination, "_TreeDO2", 5f);
        SetMaterialFloat(destination, "_TreeDOBias", 0f);
        SetMaterialFloat(destination, "_TreeDOBias2", 0f);
        SetMaterialFloat(destination, "_UseDithering", 0.1f);
        SetMaterialFloat(destination, "_WindElasticityLvl0", 0.52f);
        SetMaterialFloat(destination, "_WindElasticityLvl1", 0.25f);
        SetMaterialFloat(destination, "_WindElasticityLvlB", 0.071f);
        SetMaterialFloat(destination, "_WindFakeSingleObjectPivot", 0f);
        SetMaterialFloat(destination, "_WindFlutterElasticity", 0.5f);
        SetMaterialFloat(destination, "_WindFlutterPeriodScale", 0.833f);
        SetMaterialFloat(destination, "_WindFlutterPhase", 39.7f);
        SetMaterialFloat(destination, "_WindFlutterScale", 0.026f);
        SetMaterialFloat(destination, "_WindRangeLvl0", 5.08f);
        SetMaterialFloat(destination, "_WindRangeLvl1", 2.26f);
        SetMaterialFloat(destination, "_WindRangeLvlB", 23.6f);
    }

    private static void ApplyNativeScotsPineBranchMaterialState(Material destination)
    {
        if (destination == null)
            return;

        // Complete non-default contract transcribed from OPERATOR's
        // `branches_BakedWind_25m` record. The texture maps are copied before
        // this profile runs; this method restores the shader graph state that
        // an external Standard proxy cannot retain.
        SetMaterialFloat(destination, "_DiffusionProfile", 3.28339f);
        SetMaterialFloat(destination, "_Diffusion_Profile", 3.28339f);
        SetMaterialFloat(destination, "_DiffusionProfileHash", 3.8956573f);
        SetMaterialFloat(destination, "_ExtraMapKwToggle", 1f);
        SetMaterialFloat(destination, "_NormalMapKwToggle", 1f);
        SetMaterialFloat(destination, "_Shadow_Strength_Multiplier", 0.65f);
        SetMaterialFloat(destination, "_Thickness_Multiplier", 1f);
        SetMaterialFloat(destination, "_THICKNESSISAO", 0f);
        SetMaterialFloat(destination, "_SSSAndTransmissionType", 2f);
        SetMaterialFloat(destination, "_TreeAO", 1f);
        SetMaterialFloat(destination, "_TreeAO2", 2.4f);
        SetMaterialFloat(destination, "_TreeAOBias", 0.1f);
        SetMaterialFloat(destination, "_TreeAOBias2", 0.35f);
        SetMaterialFloat(destination, "_TreeDO", 7.5f);
        SetMaterialFloat(destination, "_TreeDO2", 5f);
        SetMaterialFloat(destination, "_TreeDOBias", 0f);
        SetMaterialFloat(destination, "_USETREEOCCLUSION", 1f);
        SetMaterialFloat(destination, "_UseTreeOcclusion", 0f);
        SetMaterialFloat(destination, "_UseDithering", 0f);
        // `_EnableWind` is an independent HDRP foliage-graph selector. The
        // transported materials retain value 4 even when `_ANIM` and its
        // keywords are disabled, so leaving it set still evaluates baked
        // pivot data that the reconstructed LOD0 mesh cannot safely consume.
        // Zero the selector and every displacement amplitude for this one
        // mod-owned material contract; surface shading remains unchanged.
        SetMaterialFloat(destination, "_EnableWind", 0f);
        SetMaterialFloat(destination, "_UseWind", 0f);
        SetMaterialFloat(destination, "_EnableMotionVectorForVertexAnimation", 0f);
        SetMaterialFloat(destination, "_DisplacementMode", 0f);
        SetMaterialFloat(destination, "_HeightAmplitude", 0f);
        SetMaterialFloat(destination, "_WindElasticityLvl0", 0f);
        SetMaterialFloat(destination, "_WindElasticityLvl1", 0f);
        SetMaterialFloat(destination, "_WindElasticityLvlB", 0f);
        SetMaterialFloat(destination, "_WindFakeSingleObjectPivot", 0f);
        SetMaterialFloat(destination, "_WindFlutterElasticity", 0f);
        SetMaterialFloat(destination, "_WindFlutterPeriodScale", 0f);
        SetMaterialFloat(destination, "_WindFlutterPhase", 0f);
        SetMaterialFloat(destination, "_WindFlutterScale", 0f);
        SetMaterialFloat(destination, "_WindHeightIntensity", 0f);
        SetMaterialFloat(destination, "_WindHeightScale", 0f);
        SetMaterialFloat(destination, "_WindHeightSpeed", 0f);
        SetMaterialFloat(destination, "_WindInnerRadius", 0f);
        SetMaterialFloat(destination, "_WindRadiusIntensity", 0f);
        SetMaterialFloat(destination, "_WindRadiusSpeed", 0f);
        SetMaterialFloat(destination, "_WindRangeLvl0", 0f);
        SetMaterialFloat(destination, "_WindRangeLvl1", 0f);
        SetMaterialFloat(destination, "_WindRangeLvlB", 0f);
        SetMaterialFloat(destination, "_WindRangeRadius", 0f);
        // pine_004_01/02 are externally reconstructed LOD0 transports. The
        // live player-camera audit showed their hierarchy-pivot shader
        // variant stretching branch cards across the screen. Keep their
        // exact native surface parameters but do not run prefab-authored wind
        // animation on mesh instances that no longer carry that full prefab
        // contract.
        SetMaterialFloat(destination, "_ANIM", 0f);
        SetMaterialKeyword(destination, "_ALPHATEST_ON", true);
        SetMaterialKeyword(destination, "_DOUBLESIDED_ON", true);
        SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", false);
        SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", false);
        SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", false);
        SetMaterialKeyword(destination, "_USE_VERTEX_COLOR_AO_G", false);
        SetMaterialKeyword(destination, "_USETREEOCCLUSION", true);
    }

    private static void ApplyNativeOpaquePlantMaterialState(Material source, Material destination)
    {
        if (source == null || destination == null)
            return;

        var name = GetNativeMaterialProfileName(source);
        if (IsScotsPineTrunkMaterial(name))
        {
            ApplyNativeScotsPineTrunkMaterialState(destination);
            return;
        }
        if (name.Equals("pine_bark", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase))
        {
            ApplyNativePineOpaquePlantMaterialState(name, destination);
            return;
        }
        var bark2 = name.Contains("Bark_2", StringComparison.OrdinalIgnoreCase);
        // Exact `Bark_Mat` / `Bark_2_Mat` values from OPERATOR's serialized
        // BotD records.  Those materials use the opaque shader but retain
        // foliage-style hierarchy pivot, bent canopy normals, and baked green
        // vertex AO.  They are intentionally not alpha-test materials.
        var metallicRemapMax = bark2 ? 0.532f : 0.601f;
        var smoothnessRemapMax = bark2 ? 0.138f : 0.283f;
        var vertexAoStrength = bark2 ? 0.69f : 1f;
        var windElasticityLevelB = bark2 ? 0.372f : 0.2f;
        var windRangeLevelB = bark2 ? 23.4f : 0.4f;
        var windFlutterScale = bark2 ? 0.5f : 0.026f;

        SetMaterialFloat(destination, "_SurfaceType", 0f);
        SetMaterialFloat(destination, "_BlendMode", 0f);
        SetMaterialFloat(destination, "_ZWrite", 1f);
        SetMaterialFloat(destination, "_SrcBlend", 1f);
        SetMaterialFloat(destination, "_DstBlend", 0f);
        SetMaterialFloat(destination, "_AlphaSrcBlend", 1f);
        SetMaterialFloat(destination, "_AlphaDstBlend", 0f);
        SetMaterialFloat(destination, "_CullMode", 0f);
        SetMaterialFloat(destination, "_CullModeForward", 0f);
        SetMaterialFloat(destination, "_OpaqueCullMode", 2f);
        SetMaterialFloat(destination, "_TransparentCullMode", 2f);
        SetMaterialFloat(destination, "_DoubleSidedEnable", 1f);
        SetMaterialFloat(destination, "_DoubleSidedGIMode", 0f);
        SetMaterialFloat(destination, "_DoubleSidedNormalMode", 0f);
        SetMaterialVector(destination, "_DoubleSidedConstants", new Vector4(-1f, -1f, -1f, 0f));
        SetMaterialFloat(destination, "_MaterialTypeMask", 34f);
        SetMaterialFloat(destination, "_RenderQueueType", 1f);
        SetMaterialFloat(destination, "_ZTestDepthEqualForOpaque", 3f);
        SetMaterialFloat(destination, "_ZTestGBuffer", 4f);
        SetMaterialFloat(destination, "_ZTestTransparent", 4f);
        SetMaterialFloat(destination, "_UseShadowThreshold", 0f);
        SetMaterialFloat(destination, "_SupportDecals", 1f);
        SetMaterialFloat(destination, "_EnableFogOnTransparent", 1f);
        SetMaterialFloat(destination, "_EnableBlendModePreserveSpecularLighting", 1f);
        SetMaterialFloat(destination, "_ReceivesSSR", 1f);
        SetMaterialFloat(destination, "_ReceivesSSRTransparent", 0f);
        SetMaterialFloat(destination, "_ExcludeFromTUAndAA", 0f);
        SetMaterialFloat(destination, "_AlphaCutoffEnable", 0f);
        SetMaterialFloat(destination, "_AlphaCutoff", 0f);
        SetMaterialFloat(destination, "_Alpha_Cutoff_Far", 0f);
        SetMaterialFloat(destination, "_TransparentDepthPrepassEnable", 0f);
        SetMaterialFloat(destination, "_TransparentDepthPostpassEnable", 0f);
        SetMaterialFloat(destination, "_TransparentWritingMotionVec", 0f);
        SetMaterialFloat(destination, "_MaterialID", 1f);
        SetMaterialFloat(destination, "_NormalScale", 1f);
        SetMaterialFloat(destination, "_NormalMapKwToggle", 1f);
        SetMaterialFloat(destination, "_ExtraMapKwToggle", 1f);
        SetMaterialFloat(destination, "_NatureRendererInstancing", 1f);
        SetMaterialFloat(destination, "_AORemapMin", 0f);
        SetMaterialFloat(destination, "_AORemapMax", 1f);
        SetMaterialFloat(destination, "_MetallicRemapMin", 0f);
        SetMaterialFloat(destination, "_MetallicRemapMax", metallicRemapMax);
        SetMaterialFloat(destination, "_SmoothnessRemapMin", 0f);
        SetMaterialFloat(destination, "_SmoothnessRemapMax", smoothnessRemapMax);
        SetMaterialFloat(destination, "_Smoothness", 0f);
        SetMaterialFloat(destination, "_Diffusion_Profile", 2.6486764f);
        SetMaterialFloat(destination, "_TreeAO", 1f);
        SetMaterialFloat(destination, "_TreeAO2", 2.4f);
        SetMaterialFloat(destination, "_TreeAOBias", 0.1f);
        SetMaterialFloat(destination, "_TreeAOBias2", 0.35f);
        SetMaterialFloat(destination, "_TreeDO", 7.5f);
        SetMaterialFloat(destination, "_TreeDO2", 5f);
        SetMaterialFloat(destination, "_TreeDOBias", 0f);
        SetMaterialFloat(destination, "_TreeDOBias2", 0f);
        SetMaterialFloat(destination, "_Vertex_AO_Strength", vertexAoStrength);
        SetMaterialFloat(destination, "_USE_VERTEX_COLOR_AO_G", 1f);
        SetMaterialFloat(destination, "_TransmissionEnable", 1f);
        SetMaterialFloat(destination, "_TransmissionScale", 0f);
        SetMaterialFloat(destination, "_Thickness", 0f);
        SetMaterialFloat(destination, "_ANIM", 2f);
        SetMaterialFloat(destination, "_WindElasticityLvl0", 0.096f);
        SetMaterialFloat(destination, "_WindElasticityLvl1", 0.06f);
        SetMaterialFloat(destination, "_WindElasticityLvlB", windElasticityLevelB);
        SetMaterialFloat(destination, "_WindFakeSingleObjectPivot", bark2 ? 1f : 0f);
        SetMaterialFloat(destination, "_WindFlutterElasticity", 0.5f);
        SetMaterialFloat(destination, "_WindFlutterPeriodScale", 0.823f);
        SetMaterialFloat(destination, "_WindFlutterPhase", 21.2f);
        SetMaterialFloat(destination, "_WindFlutterScale", windFlutterScale);
        SetMaterialFloat(destination, "_WindRangeLvl0", 1.5f);
        SetMaterialFloat(destination, "_WindRangeLvl1", 0.6f);
        SetMaterialFloat(destination, "_WindRangeLvlB", windRangeLevelB);
        SetMaterialColor(destination, "_Bark_Color_Tint", bark2
            ? new Color(0.8867924f, 0.8867924f, 0.8867924f, 1f)
            : new Color(0.8862745f, 0.8862745f, 0.8862745f, 1f));
        destination.renderQueue = 2225;
        destination.DisableKeyword("_ALPHATEST_ON");
        SetMaterialKeyword(destination, "_DOUBLESIDED_ON", true);
        SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", false);
        SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", false);
        SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", true);
        SetMaterialKeyword(destination, "_NORMALMAPSPACE_TANGENT_SPACE", true);
        SetMaterialKeyword(destination, "_USE_VERTEX_COLOR_AO_G", true);
        SetMaterialKeyword(destination, "_MATERIAL_FEATURE_TRANSMISSION", false);
        SetMaterialKeyword(destination, "_DETAILMODE_OFF", true);
        SetMaterialKeyword(destination, "_DISABLE_SSR_TRANSPARENT", true);
        destination.SetOverrideTag("MotionVector", "User");
        SetNativeFoliageShaderPasses(destination);
    }

    private static void ApplyNativeScotsPineTrunkMaterialState(Material destination)
    {
        if (destination == null)
            return;

        // Exact opaque counterpart to branches_BakedWind_25m. This trunk is
        // deliberately single-sided and opaque at queue 2225; classifying it
        // as a generic double-sided oak bark or alpha foliage card changes
        // its silhouette at grazing angles and disconnects the crown.
        SetMaterialFloat(destination, "_SurfaceType", 0f);
        SetMaterialFloat(destination, "_BlendMode", 0f);
        SetMaterialFloat(destination, "_ZWrite", 1f);
        SetMaterialFloat(destination, "_SrcBlend", 1f);
        SetMaterialFloat(destination, "_DstBlend", 0f);
        SetMaterialFloat(destination, "_AlphaSrcBlend", 1f);
        SetMaterialFloat(destination, "_AlphaDstBlend", 0f);
        SetMaterialFloat(destination, "_CullMode", 2f);
        SetMaterialFloat(destination, "_CullModeForward", 2f);
        SetMaterialFloat(destination, "_OpaqueCullMode", 2f);
        SetMaterialFloat(destination, "_TransparentCullMode", 2f);
        SetMaterialFloat(destination, "_DoubleSidedEnable", 0f);
        SetMaterialFloat(destination, "_DoubleSidedGIMode", 0f);
        SetMaterialFloat(destination, "_DoubleSidedNormalMode", 1f);
        SetMaterialVector(destination, "_DoubleSidedConstants", new Vector4(1f, 1f, -1f, 0f));
        SetMaterialFloat(destination, "_MaterialTypeMask", 2f);
        SetMaterialFloat(destination, "_RenderQueueType", 1f);
        SetMaterialFloat(destination, "_MaterialID", 1f);
        SetMaterialFloat(destination, "_ZTestDepthEqualForOpaque", 3f);
        SetMaterialFloat(destination, "_ZTestGBuffer", 4f);
        SetMaterialFloat(destination, "_ZTestTransparent", 4f);
        SetMaterialFloat(destination, "_AlphaCutoffEnable", 0f);
        SetMaterialFloat(destination, "_AlphaCutoff", 0f);
        SetMaterialFloat(destination, "_Alpha_Cutoff_Far", 0f);
        SetMaterialFloat(destination, "_NormalScale", 1f);
        SetMaterialFloat(destination, "_NormalMapKwToggle", 1f);
        SetMaterialFloat(destination, "_ExtraMapKwToggle", 1f);
        SetMaterialFloat(destination, "_AORemapMin", 0f);
        SetMaterialFloat(destination, "_AORemapMax", 1f);
        SetMaterialFloat(destination, "_Metallic", 0f);
        SetMaterialFloat(destination, "_MetallicRemapMin", 0f);
        SetMaterialFloat(destination, "_MetallicRemapMax", 0f);
        SetMaterialFloat(destination, "_Smoothness", 0f);
        SetMaterialFloat(destination, "_SmoothnessRemapMin", 0f);
        SetMaterialFloat(destination, "_SmoothnessRemapMax", 0f);
        SetMaterialFloat(destination, "_DiffusionProfile", 2.6486764f);
        SetMaterialFloat(destination, "_Diffusion_Profile", 2.6486764f);
        SetMaterialFloat(destination, "_DiffusionProfileHash", 0f);
        SetMaterialFloat(destination, "_TransmissionEnable", 1f);
        SetMaterialFloat(destination, "_SubsurfaceMask", 1f);
        SetMaterialFloat(destination, "_Thickness", 1f);
        SetMaterialFloat(destination, "_SSSAndTransmissionType", 0f);
        SetMaterialFloat(destination, "_SupportDecals", 1f);
        SetMaterialFloat(destination, "_TransparentDepthPrepassEnable", 0f);
        SetMaterialFloat(destination, "_TransparentDepthPostpassEnable", 0f);
        SetMaterialFloat(destination, "_TransparentWritingMotionVec", 0f);
        SetMaterialFloat(destination, "_Vertex_AO_Strength", 1f);
        SetMaterialFloat(destination, "_USE_VERTEX_COLOR_AO_G", 0f);
        // The reconstructed pine_004 meshes no longer carry the complete
        // serialized hierarchy consumed by this material's pivot animation.
        // Enabling it deforms the opaque trunk into sharp flowing triangles.
        // Freeze only the mod-owned Scots-pine instances; all HDRP bark
        // textures, normals, mask maps, culling and lighting stay native.
        SetMaterialFloat(destination, "_ANIM", 0f);
        SetMaterialFloat(destination, "_USETREEOCCLUSION", 0f);
        SetMaterialFloat(destination, "_UseTreeOcclusion", 0f);
        SetMaterialFloat(destination, "_DisplacementMode", 0f);
        SetMaterialFloat(destination, "_HeightAmplitude", 0f);
        SetMaterialFloat(destination, "_HeightCenter", 0.4f);
        SetMaterialFloat(destination, "_HeightMin", -1f);
        SetMaterialFloat(destination, "_HeightMax", 1f);
        SetMaterialFloat(destination, "_EnableWind", 0f);
        SetMaterialFloat(destination, "_UseWind", 0f);
        SetMaterialFloat(destination, "_EnableMotionVectorForVertexAnimation", 0f);
        SetMaterialFloat(destination, "_WindElasticityLvl0", 0f);
        SetMaterialFloat(destination, "_WindElasticityLvl1", 0f);
        SetMaterialFloat(destination, "_WindElasticityLvlB", 0f);
        SetMaterialFloat(destination, "_WindFakeSingleObjectPivot", 0f);
        SetMaterialFloat(destination, "_WindFlutterElasticity", 0f);
        SetMaterialFloat(destination, "_WindFlutterPeriodScale", 0f);
        SetMaterialFloat(destination, "_WindFlutterPhase", 0f);
        SetMaterialFloat(destination, "_WindFlutterScale", 0f);
        SetMaterialFloat(destination, "_WindHeightIntensity", 0f);
        SetMaterialFloat(destination, "_WindHeightScale", 0f);
        SetMaterialFloat(destination, "_WindHeightSpeed", 0f);
        SetMaterialFloat(destination, "_WindInnerRadius", 0f);
        SetMaterialFloat(destination, "_WindRadiusIntensity", 0f);
        SetMaterialFloat(destination, "_WindRadiusSpeed", 0f);
        SetMaterialFloat(destination, "_WindRangeLvl0", 0f);
        SetMaterialFloat(destination, "_WindRangeLvl1", 0f);
        SetMaterialFloat(destination, "_WindRangeLvlB", 0f);
        SetMaterialFloat(destination, "_WindRangeRadius", 0f);
        destination.renderQueue = 2225;
        destination.SetOverrideTag("RenderType", "Opaque");
        destination.SetOverrideTag("MotionVector", "User");
        SetMaterialKeyword(destination, "_ALPHATEST_ON", false);
        SetMaterialKeyword(destination, "_DOUBLESIDED_ON", false);
        SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", false);
        SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", false);
        SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", false);
        SetMaterialKeyword(destination, "_NORMALMAPSPACE_TANGENT_SPACE", true);
        SetMaterialKeyword(destination, "_USE_VERTEX_COLOR_AO_G", false);
        SetMaterialKeyword(destination, "_DETAILMODE_OFF", true);
        SetMaterialKeyword(destination, "_DISABLE_SSR_TRANSPARENT", true);
        SetNativeFoliageShaderPasses(destination);
    }

    private static void ApplyNativePineOpaquePlantMaterialState(string materialName, Material destination)
    {
        if (destination == null)
            return;

        var trunk = materialName.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase);
        // Source values from sharedassets21's `pine_bark` and
        // `Trunk_pine_var4` records. The trunk is genuinely double-sided and
        // uses the game HDRP opaque queue (2225); bark is single-sided at
        // queue 2000. Treating both as an oak bark profile was visibly wrong
        // at grazing angles and can make the crown appear disconnected.
        SetMaterialFloat(destination, "_SurfaceType", 0f);
        SetMaterialFloat(destination, "_BlendMode", 0f);
        SetMaterialFloat(destination, "_ZWrite", 1f);
        SetMaterialFloat(destination, "_SrcBlend", 1f);
        SetMaterialFloat(destination, "_DstBlend", 0f);
        SetMaterialFloat(destination, "_AlphaSrcBlend", 1f);
        SetMaterialFloat(destination, "_AlphaDstBlend", 0f);
        SetMaterialFloat(destination, "_CullMode", trunk ? 0f : 2f);
        SetMaterialFloat(destination, "_CullModeForward", trunk ? 0f : 2f);
        SetMaterialFloat(destination, "_OpaqueCullMode", 2f);
        SetMaterialFloat(destination, "_TransparentCullMode", 2f);
        SetMaterialFloat(destination, "_DoubleSidedEnable", trunk ? 1f : 0f);
        SetMaterialFloat(destination, "_DoubleSidedGIMode", 0f);
        SetMaterialFloat(destination, "_DoubleSidedNormalMode", 1f);
        SetMaterialVector(destination, "_DoubleSidedConstants", new Vector4(1f, 1f, -1f, 0f));
        SetMaterialFloat(destination, "_MaterialTypeMask", 2f);
        SetMaterialFloat(destination, "_RenderQueueType", 1f);
        SetMaterialFloat(destination, "_MaterialID", 1f);
        SetMaterialFloat(destination, "_ZTestDepthEqualForOpaque", 3f);
        SetMaterialFloat(destination, "_ZTestGBuffer", 4f);
        SetMaterialFloat(destination, "_ZTestTransparent", 4f);
        SetMaterialFloat(destination, "_AlphaCutoffEnable", 0f);
        SetMaterialFloat(destination, "_AlphaCutoff", 0.5f);
        SetMaterialFloat(destination, "_Alpha_Cutoff_Far", 0f);
        SetMaterialFloat(destination, "_NormalScale", trunk ? 0.8f : 1f);
        SetMaterialFloat(destination, "Normal_intensity_vegetation", 1f);
        SetMaterialFloat(destination, "Wind_vegetation_sm", 1f);
        SetMaterialFloat(destination, "_Wind_Multiply_sm", 1f);
        SetMaterialFloat(destination, "_ASSET_TYPE", 0f);
        SetMaterialFloat(destination, "_COVERING_POSITION", 0f);
        SetMaterialFloat(destination, "_UV_SET", 0f);
        SetMaterialFloat(destination, "_Covering_sm", 0f);
        SetMaterialFloat(destination, "_T_Snow_sm", 0f);
        SetMaterialFloat(destination, "_NormalMapKwToggle", 1f);
        SetMaterialFloat(destination, "_ExtraMapKwToggle", 1f);
        SetMaterialFloat(destination, "_AORemapMin", 0f);
        SetMaterialFloat(destination, "_AORemapMax", 1f);
        SetMaterialFloat(destination, "_Metallic", 0f);
        SetMaterialFloat(destination, "_MetallicRemapMin", 0f);
        SetMaterialFloat(destination, "_MetallicRemapMax", 0f);
        // SeedMesh_Tree_Bark does not declare the generic HDRP `_Smoothness`
        // or `_SmoothnessRemap*` properties. Its compiled Shader Graph exposes
        // these exact hashed properties instead. Copy their direct values from
        // sharedassets21 material paths 7 (`pine_bark`) and 14
        // (`Trunk_pine_var4`). Generic smoothness writes are ignored by this
        // shader and allowed the mask highlight to look artificially glossy.
        SetMaterialFloat(destination, "Vector1_DDCDCAD2", trunk ? 0f : 1f);       // Smoothness Remap
        SetMaterialFloat(destination, "Vector1_16F2F1E4", trunk ? 0f : 0.186f);  // AO Intensity
        SetMaterialFloat(destination, "Vector1_813F3AD6", trunk ? 0f : -1f);     // Thickness
        SetMaterialFloat(destination, "_Wetness_sm", 0f);
        SetMaterialFloat(destination, "_Vertex_AO_sm", 0f);
        SetMaterialFloat(destination, "_cutoff", 0.25f);
        SetMaterialFloat(destination, "_TransmissionEnable", 1f);
        SetMaterialFloat(destination, "_SubsurfaceMask", 1f);
        SetMaterialFloat(destination, "_Thickness", 1f);
        SetMaterialFloat(destination, "_DiffusionProfile", 0f);
        SetMaterialFloat(destination, "_Diffusion_Profile", 0f);
        SetMaterialFloat(destination, "_DiffusionProfileHash", trunk ? 0f : 3.5648174f);
        SetMaterialFloat(destination, "_SupportDecals", trunk ? 1f : 0f);
        SetMaterialFloat(destination, "_ReceivesSSR", trunk ? 1f : 0f);
        SetMaterialFloat(destination, "_ReceivesSSRTransparent", 0f);
        SetMaterialFloat(destination, "_TransparentDepthPrepassEnable", 0f);
        SetMaterialFloat(destination, "_TransparentDepthPostpassEnable", 0f);
        SetMaterialFloat(destination, "_TransparentWritingMotionVec", 0f);
        SetMaterialFloat(destination, "_DisplacementMode", trunk ? 3f : 0f);
        SetMaterialFloat(destination, "_HeightAmplitude", trunk ? 0.08f : 0.02f);
        SetMaterialFloat(destination, "_HeightCenter", trunk ? 0f : 0.5f);
        SetMaterialFloat(destination, "_HeightMin", trunk ? 0f : -1f);
        SetMaterialFloat(destination, "_HeightMax", trunk ? 8f : 1f);
        SetMaterialVector(destination, "_Tilling", new Vector4(1f, 1f, 0f, 0f));
        SetMaterialVector(destination, "_Offset", Vector4.zero);
        SetMaterialVector(destination, "_Covering_Tiling", new Vector4(1f, 1f, 0f, 0f));
        SetMaterialColor(destination, "_Covering_Color", new Color(1f, 1f, 1f, 0f));
        var nativeColor = trunk
            ? new Color(0.8867924f, 0.8575115f, 0.8575115f, 1f)
            : new Color(1f, 0.9103774f, 0.9103774f, 1f);
        SetMaterialColor(destination, "_BaseColor", trunk ? nativeColor : Color.white);
        SetMaterialColor(destination, "_Color", nativeColor);
        destination.renderQueue = trunk ? 2225 : 2000;
        destination.SetOverrideTag("RenderType", string.Empty);
        destination.SetOverrideTag("MotionVector", "User");
        destination.DisableKeyword("_ALPHATEST_ON");
        SetMaterialKeyword(destination, "_DOUBLESIDED_ON", trunk);
        SetMaterialKeyword(destination, "_ASSET_TYPE_COMMON", true);
        SetMaterialKeyword(destination, "_COVERING_POSITION_OBJECT_UV0", true);
        SetMaterialKeyword(destination, "_UV_SET_UV0", true);
        SetMaterialKeyword(destination, "_NORMALMAPSPACE_TANGENT_SPACE", false);
        SetMaterialKeyword(destination, "_USE_VERTEX_COLOR_AO_G", false);
        SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", false);
        SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", false);
        SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", false);
        SetMaterialKeyword(destination, "_DETAILMODE_OFF", false);
        SetMaterialKeyword(destination, "_DISABLE_DECALS", !trunk);
        SetMaterialKeyword(destination, "_DISABLE_SSR", !trunk);
        SetMaterialKeyword(destination, "_DISABLE_SSR_TRANSPARENT", true);
        SetNativeFoliageShaderPasses(destination);
    }

    private static void ApplyNativeFoliageColourProfile(string materialName, Material destination)
    {
        // These values are read from the extracted, matching OPERATOR
        // materials. Imported missing-shader records can expose these colors
        // as black or omit the hidden Shader Graph inputs entirely; leaving
        // the default state produces the blue-grey grass and black barberry
        // seen in the broken map even when the alpha cards are clipping.
        if (destination == null)
            return;

        if (ContainsAny(materialName, "Grass", "Meadow"))
        {
            var baseColor = new Color(0.6392157f, 0.6274510f, 0.47843137f, 1f);
            SetMaterialColor(destination, "_BaseColor", baseColor);
            SetMaterialColor(destination, "_Color", baseColor);
            SetMaterialColor(destination, "_Color_Boost", new Color(0.57123655f, 0.6392157f, 0.47843137f, 1f));
            return;
        }

        if (materialName.IndexOf("Barberry", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            var baseColor = materialName.IndexOf("Desktop_3", StringComparison.OrdinalIgnoreCase) >= 0
                ? new Color(0.6941050f, 0.74509805f, 0.49803922f, 1f)
                : new Color(0.63048244f, 0.7433963f, 0.49793524f, 1f);
            SetMaterialColor(destination, "_BaseColor", baseColor);
            SetMaterialColor(destination, "_Color", baseColor);
            SetMaterialColor(destination, "_Leaf_Color_Gradient", new Color(0.5693546f, 0.7283019f, 0.5098113f, 1f));
            SetMaterialColor(destination, "_Leaf_Color_Tint", new Color(0.8692243f, 0.93962264f, 0.71446776f, 1f));
            SetMaterialColor(destination, "_HueVariationColor", new Color(1f, 0.74288446f, 0f, 0.20784314f));
            return;
        }

        if (materialName.IndexOf("Oak_White", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            var baseColor = new Color(0.7404413f, 0.83396226f, 0.4830687f, 1f);
            SetMaterialColor(destination, "_BaseColor", baseColor);
            SetMaterialColor(destination, "_Color", baseColor);
            SetMaterialColor(destination, "_Leaf_Color_Gradient", new Color(0.56123555f, 0.6037736f, 0.5268779f, 1f));
            SetMaterialColor(destination, "_Leaf_Color_Tint", new Color(0.809573f, 0.8773585f, 0.7738964f, 1f));
            SetMaterialColor(destination, "_HueVariationColor", new Color(1f, 0.89411765f, 0f, 0.5803922f));
            return;
        }

        if (materialName.Equals("Pine_Needle", StringComparison.OrdinalIgnoreCase))
        {
            var baseColor = new Color(0.7929441f, 0.8773585f, 0.6994037f, 1f);
            SetMaterialColor(destination, "_BaseColor", baseColor);
            SetMaterialColor(destination, "_Color", baseColor);
            SetMaterialColor(destination, "_Color_Boost", Color.white);
            return;
        }

        if (IsScotsPineBranchMaterial(materialName))
        {
            var baseColor = new Color(0.8784314f, 1f, 0.7764706f, 1f);
            SetMaterialColor(destination, "_BaseColor", baseColor);
            SetMaterialColor(destination, "_Color", baseColor);
            SetMaterialColor(destination, "_Color_Boost", Color.white);
            return;
        }

        if (materialName.IndexOf("Juniper", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            SetMaterialColor(destination, "_BaseColor", Color.white);
            SetMaterialColor(destination, "_Color", Color.white);
            SetMaterialColor(destination, "_Color_Boost", Color.white);
        }
    }

    private static void ApplyNativeImpostorMaterialState(Material source, Material destination)
    {
        var cutoff = ReadProxyCutoff(source, 0.2f);
        SetMaterialFloat(destination, "_AlphaCutoffEnable", 1f);
        SetMaterialFloat(destination, "_AlphaCutoff", cutoff);
        SetMaterialFloat(destination, "_SurfaceType", 0f);
        SetMaterialFloat(destination, "_BlendMode", 0f);
        SetMaterialFloat(destination, "_ZWrite", 1f);
        SetMaterialFloat(destination, "_CullMode", 2f);
        SetMaterialFloat(destination, "_CullModeForward", 2f);
        SetMaterialFloat(destination, "_DoubleSidedEnable", 0f);
        SetMaterialFloat(destination, "_DoubleSidedNormalMode", 2f);
        SetMaterialFloat(destination, "_RenderQueueType", 1f);
        SetMaterialFloat(destination, "_MaterialTypeMask", 2f);
        SetMaterialFloat(destination, "_MaterialID", 5f);
        SetMaterialFloat(destination, "_UseShadowThreshold", 1f);
        SetMaterialFloat(destination, "_SupportDecals", 0f);
        SetMaterialFloat(destination, "_DepthOffsetEnable", 1f);
        SetMaterialFloat(destination, "_TransmissionEnable", 1f);
        destination.EnableKeyword("_ALPHATEST_ON");
        destination.EnableKeyword("_DEPTHOFFSET_ON");
        destination.EnableKeyword("_DISABLE_DECALS");
        destination.EnableKeyword("_DISABLE_SSR");
        destination.EnableKeyword("_DISABLE_SSR_TRANSPARENT");
        destination.EnableKeyword("_MATERIAL_FEATURE_TRANSMISSION");
        destination.SetOverrideTag("RenderType", "TransparentCutout");
        destination.SetOverrideTag("MotionVector", "User");
        SetNativeFoliageShaderPasses(destination);
    }

    private static void SetNativeFoliageShaderPasses(Material material)
    {
        if (material == null)
            return;
        // Match the pass-disable list retained by the shipped cutout materials.
        // The opaque alpha-test pass owns depth, so the transparent pre/post
        // passes must not paint the atlas background a second time.
        material.SetShaderPassEnabled("MOTIONVECTORS", false);
        material.SetShaderPassEnabled("TransparentDepthPostpass", false);
        material.SetShaderPassEnabled("TransparentBackface", false);
        material.SetShaderPassEnabled("RayTracingPrepass", false);
        material.SetShaderPassEnabled("TransparentDepthPrepass", false);
    }

    private static float ReadProxyCutoff(Material material, float fallback)
    {
        if (material == null)
            return fallback;
        try
        {
            if (material.HasProperty("_AlphaCutoff") && material.GetFloat("_AlphaCutoff") > 0f)
                return material.GetFloat("_AlphaCutoff");
            if (material.HasProperty("_Cutoff") && material.GetFloat("_Cutoff") > 0f)
                return material.GetFloat("_Cutoff");
        }
        catch
        {
            // The profile fallback remains valid for missing-shader proxies.
        }
        return fallback;
    }

    private static void SetMaterialKeyword(Material material, string keyword, bool enabled)
    {
        if (material == null || string.IsNullOrEmpty(keyword))
            return;
        if (enabled)
            material.EnableKeyword(keyword);
        else
            material.DisableKeyword(keyword);
    }

    private static void SetMaterialFloat(Material material, string property, float value)
    {
        if (material != null && material.HasProperty(property))
            material.SetFloat(property, value);
    }

    private static void SetMaterialColor(Material material, string property, Color value)
    {
        if (material != null && material.HasProperty(property))
            material.SetColor(property, value);
    }

    private static void SetMaterialFloatEvenIfHidden(Material material, string property, float value)
    {
        if (material == null || string.IsNullOrEmpty(property))
            return;
        try
        {
            // Shader Graph retains several generated inputs in its material
            // serialization without advertising them through HasProperty.
            // SetFloat still writes the matching property ID when present.
            material.SetFloat(property, value);
        }
        catch
        {
            // A future game build may remove a hidden input; the regular
            // _AlphaCutoff fallback above remains valid in that case.
        }
    }

    private static void SetMaterialVector(Material material, string property, Vector4 value)
    {
        if (material != null && material.HasProperty(property))
            material.SetVector(property, value);
    }

    private static Color ReadMaterialColor(Material material, string property, Color fallback)
    {
        try
        {
            return material != null && material.HasProperty(property)
                ? material.GetColor(property)
                : fallback;
        }
        catch
        {
            return fallback;
        }
    }

    private static void CopyMaterialColor(Material source, Material destination, string sourceProperty, params string[] destinationProperties)
    {
        // Unity returns a default white colour for an unknown property on
        // several Shader Graph materials instead of throwing. Without this
        // guard, the second (library) repair pass queries BotD's legacy
        // _Color alias and silently overwrites the correctly copied
        // _BaseColor tint with white.
        if (source == null || !source.HasProperty(sourceProperty))
            return;
        Color value;
        try { value = source.GetColor(sourceProperty); }
        catch { return; }
        foreach (var destinationProperty in destinationProperties)
            if (destination.HasProperty(destinationProperty)) destination.SetColor(destinationProperty, value);
    }

    private static void CopyMaterialFloat(Material source, Material destination, string sourceProperty, params string[] destinationProperties)
    {
        float value;
        try { value = source.GetFloat(sourceProperty); }
        catch { return; }
        foreach (var destinationProperty in destinationProperties)
            if (destination.HasProperty(destinationProperty)) destination.SetFloat(destinationProperty, value);
    }

    private static void CopyMaterialTexture(Material source, Material destination, string sourceProperty, params string[] destinationProperties)
    {
        Texture texture;
        Vector2 scale;
        Vector2 offset;
        try
        {
            // Material data imported from a different Unity project can retain
            // valid serialized maps even when its original shader is absent.
            // Query the stored property directly instead of rejecting it based
            // on the unavailable source shader's property table.
            texture = source.GetTexture(sourceProperty);
            scale = source.GetTextureScale(sourceProperty);
            offset = source.GetTextureOffset(sourceProperty);
        }
        catch
        {
            return;
        }
        if (texture == null)
            return;
        foreach (var destinationProperty in destinationProperties)
        {
            if (!destination.HasProperty(destinationProperty))
                continue;
            destination.SetTexture(destinationProperty, texture);
            destination.SetTextureScale(destinationProperty, scale);
            destination.SetTextureOffset(destinationProperty, offset);
        }
    }

    private static Texture FindFirstMaterialTexture(Material material, params string[] properties)
    {
        if (material == null)
            return null;
        foreach (var property in properties)
        {
            try
            {
                var texture = material.GetTexture(property);
                if (texture != null)
                    return texture;
            }
            catch
            {
                // Cross-project materials can retain serialized bindings even
                // when their original shader property table is unavailable.
            }
        }
        return null;
    }

    private static Shader FindSceneShader(Transform replacementRoot)
    {
        try
        {
            foreach (var root in replacementRoot.gameObject.scene.GetRootGameObjects())
            {
                if (root == replacementRoot.gameObject) continue;
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    var material = renderer == null ? null : renderer.sharedMaterial;
                    if (material != null && material.shader != null)
                        return material.shader;
                }
            }
        }
        catch
        {
            // Shader discovery is best-effort; the known Unity shader names
            // remain the fallback for a scene with no authored renderers.
        }
        return null;
    }

    private void ForcePlayableFoliageHighestDetail(Transform map)
    {
        var directFoliage = map == null ? null : map.Find("NATIVE_DIRECT_FOLIAGE");
        var perimeterFoliage = map == null ? null : map.Find("NATIVE_PERIMETER_FOREST");
        if (directFoliage == null && perimeterFoliage == null)
            return;
        var groups = 0;
        var directRoots = 0;
        var perimeterRoots = 0;
        var foliageRoots = new[] { directFoliage, perimeterFoliage };
        foreach (var foliageRoot in foliageRoots)
        {
            if (foliageRoot == null)
                continue;
            var isPerimeter = foliageRoot == perimeterFoliage;
            foreach (var instance in foliageRoot.GetComponentsInChildren<Transform>(true))
            {
                // Immediate children are complete authored prefab roots.  Do
                // not require an automatic NATIVE_* name here: a person can
                // drag an official tree/bush prefab into this root in Unity
                // and it must receive the same LOD0 treatment after packing.
                var isDirectRoot = !isPerimeter && instance.parent == directFoliage;
                var isPerimeterRoot = isPerimeter && instance.parent == perimeterFoliage;
                if (!isDirectRoot && !isPerimeterRoot)
                    continue;
                if (isPerimeterRoot)
                    perimeterRoots++;
                else
                    directRoots++;
                foreach (var group in instance.GetComponentsInChildren<LODGroup>(true))
                {
                    if (group == null)
                        continue;
                    // Release the temporary runtime LOD override.  The prior
                    // implementation forced every tree and bush to LOD0,
                    // which made the whole forest render at maximum geometry
                    // while walking and defeated the authored culling budget.
                    // -1 restores the official LODGroup selection: nearby
                    // foliage remains full detail, while distant foliage uses
                    // its authored mesh/billboard and culling distances.
                    group.ForceLOD(-1);
                    groups++;
                }
            }
        }
        log?.LogInfo("Native forest content restored to authored LOD/culling: directRoots=" + directRoots + ", perimeterRoots=" + perimeterRoots + ", LODGroups=" + groups + ".");
    }

    private void BatchDirectGroundCover(Transform map)
    {
        if (map == null)
            return;

        var prebatched = map.Find("NATIVE_GROUND_COVER_BATCH") ??
                         map.Find("NATIVE_DIRECT_FOLIAGE/NATIVE_GROUND_COVER_BATCH");
        if (prebatched != null)
        {
            var bypass = File.Exists(Path.Combine(ModDirectory, "disable_static_grass_batch.flag"));
            prebatched.gameObject.SetActive(!bypass);
            var directForBypass = map.Find("NATIVE_DIRECT_FOLIAGE");
            if (directForBypass != null)
            {
                foreach (var candidate in directForBypass.GetComponentsInChildren<Transform>(true))
                {
                    if (candidate == null || candidate.parent != directForBypass ||
                        !candidate.name.StartsWith("NATIVE_GRASS_", StringComparison.OrdinalIgnoreCase))
                        continue;
                    foreach (var renderer in candidate.GetComponentsInChildren<Renderer>(true))
                        renderer.enabled = bypass;
                }
            }
            log?.LogInfo(
                "Native ground cover uses build-time spatial batches; renderer submissions are reduced without changing native mesh/material/texture fidelity. " +
                (bypass ? "disable_static_grass_batch.flag enabled the serialized source clumps for comparison." : "Source clump renderers remain serialized but disabled."));
            return;
        }

        if (File.Exists(Path.Combine(ModDirectory, "disable_static_grass_batch.flag")))
            return;

        var directFoliage = map.Find("NATIVE_DIRECT_FOLIAGE");
        if (directFoliage == null || map.Find("NATIVE_STATIC_GROUND_COVER") != null)
            return;

        var grassRoots = new List<Transform>();
        foreach (var candidate in directFoliage.GetComponentsInChildren<Transform>(true))
        {
            if (candidate != null && candidate.parent == directFoliage &&
                candidate.name.StartsWith("NATIVE_GRASS_", StringComparison.OrdinalIgnoreCase))
            {
                grassRoots.Add(candidate);
            }
        }
        if (grassRoots.Count == 0)
            return;

        var batchRoot = new GameObject("NATIVE_STATIC_GROUND_COVER");
        batchRoot.transform.SetParent(map, false);
        var rendererCount = 0;
        try
        {
            foreach (var grassRoot in grassRoots)
            {
                grassRoot.SetParent(batchRoot.transform, true);
                grassRoot.gameObject.isStatic = true;
                foreach (var renderer in grassRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null)
                        continue;
                    renderer.gameObject.isStatic = true;
                    rendererCount++;
                }
            }
            batchRoot.isStatic = true;
            StaticBatchingUtility.Combine(batchRoot);
            log?.LogInfo(
                "Native ground cover static batch applied: roots=" + grassRoots.Count +
                ", renderers=" + rendererCount +
                ", material/mesh/LOD0 content unchanged. Create disable_static_grass_batch.flag to bypass this optimization.");
        }
        catch (Exception ex)
        {
            foreach (var grassRoot in grassRoots)
            {
                if (grassRoot != null)
                    grassRoot.SetParent(directFoliage, true);
            }
            UnityEngine.Object.Destroy(batchRoot);
            log?.LogWarning("Native ground-cover static batching failed; original direct grass remains active. " + ex.Message);
        }
    }

    private void ConfigureOutdoorLighting(Transform map, Scene scene)
    {
        // A map can be reapplied while a PVP mode finishes its scene setup.
        // Remove only prior mod-owned presentation roots before assigning the
        // authoritative game sun; otherwise an old fallback can survive and
        // become the second directional light reported by players.
        RemovePreviousForestLightingArtifacts(map);

        // Resolve the *target scene's* owner before suppressing template
        // lights. An installed VectorTimeOfDay type is not proof it drives
        // this map: both inspected reference scenes instead use a static
        // Nice Sun with HDRP, on-demand-shadow, directional-resolution, and
        // lens-flare components on the same root.
        var nativeTimeControllers = TrySetForestTimeOfDay(scene, out var nativeSun, out var nativeSunData);
        var owner = nativeSun == null ? null : "OPERATOR VectorTimeOfDay";
        var componentChain = string.Empty;
        if (nativeSun == null && TryFindOfficialStaticSun(scene, out nativeSun, out nativeSunData, out componentChain))
            owner = "OPERATOR static Nice Sun";
        var staticSunProfileApplied = nativeSun != null && nativeTimeControllers == 0 &&
                                          ApplyOfficialHighDayStaticSunProfile(scene, nativeSun, nativeSunData);
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root == map.gameObject) continue;
            foreach (var light in root.GetComponentsInChildren<Light>(true))
            {
                if (light == null || light == nativeSun || light.name.Contains("Flashlight", StringComparison.OrdinalIgnoreCase))
                    continue;
                light.enabled = false;
            }
            foreach (var volume in root.GetComponentsInChildren<Volume>(true))
                if (volume != null) volume.enabled = false;
        }

        ConfigureForestOutdoorEnvironment(map);
        if (nativeSun != null)
        {
            // Do not overwrite rotation, colour, Lux intensity, shadow data,
            // or HDRP properties. A real VectorTimeOfDay owns those values
            // after SetTimeOfDay; a static Nice Sun owns its serialized map
            // values and attached shadow/lens-flare component chain.
            nativeSun.enabled = true;
            if (nativeSunData != null)
                nativeSunData.enabled = true;
            if (moddedOperationTimeHours < 6f && nativeTimeControllers == 0 && staticSunProfileApplied)
                CreateOfficialNightAmbient(map);
            RenderSettings.sun = nativeSun;
            var requestedClock = moddedOperationTimeHours < 6f ? "02:00" : "11:00";
            var timeDescription = nativeTimeControllers > 0
                ? "requestedTime=" + requestedClock + " applied by the active VectorTimeOfDay owner"
                : staticSunProfileApplied
                    ? "requestedTime=" + requestedClock + " represented by the audited static vanilla wooded-map day / PVP-map night light profile"
                    : "requestedTime=" + requestedClock + " deferred because this official map uses a scene-authored static solar rig";
            log?.LogInfo(
                "Forest outdoor lighting configured: owner=" + owner + ", " + timeDescription +
                ", sun=" + nativeSun.name + ", scene=" + nativeSun.gameObject.scene.name +
                ", hdrpData=" + (nativeSunData != null) + ", nativeTimeControllers=" + nativeTimeControllers +
                ", staticSunProfile=" + staticSunProfileApplied +
                (string.IsNullOrEmpty(componentChain) ? string.Empty : ", components=[" + componentChain + "]") + ".");
            return;
        }

        // A future game build could remove both known native ownership paths.
        // In that exceptional case provide exactly one, clearly logged HDRP
        // fallback so the map stays playable. This is not parity evidence and
        // must never be treated as the official scene sun. The night branch
        // still uses the separately audited PVP-map night ambient reference.
        var fallbackSun = CreateFallbackForestSun(map);
        if (moddedOperationTimeHours < 6f)
            CreateOfficialNightAmbient(map);
        RenderSettings.sun = fallbackSun;
        log?.LogWarning(
            "Forest outdoor lighting fallback active: neither target-scene VectorTimeOfDay/SunLight nor official Nice Sun was available; " +
            "created one non-parity MOD_UkrainianForest_FallbackSun from the official " + OfficialHighDaySunSourceScene +
            "/Nice Sun high-day Lux/rotation sample, elevation=" + OfficialHighDaySunElevationDegrees + ".");
    }

    private static void RemovePreviousForestLightingArtifacts(Transform map)
    {
        if (map == null)
            return;
        for (var index = map.childCount - 1; index >= 0; index--)
        {
            var child = map.GetChild(index);
            if (child == null)
                continue;
            var name = child.name ?? string.Empty;
            if (!string.Equals(name, "MOD_UkrainianForest_Sun", StringComparison.Ordinal) &&
                !string.Equals(name, "MOD_UkrainianForest_SkyFill", StringComparison.Ordinal) &&
                !string.Equals(name, "MOD_UkrainianForest_FallbackSun", StringComparison.Ordinal) &&
                !string.Equals(name, "MOD_UkrainianForest_NightAmbient", StringComparison.Ordinal) &&
                !string.Equals(name, "MOD_UkrainianForest_OutdoorEnvironment", StringComparison.Ordinal))
                continue;
            child.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(child.gameObject);
        }
    }

    private Light CreateFallbackForestSun(Transform map)
    {
        var night = moddedOperationTimeHours < 6f;
        var sun = new GameObject("MOD_UkrainianForest_FallbackSun");
        sun.transform.SetParent(map, false);
        sun.transform.rotation = night ? OfficialNightMoonRotation : OfficialHighDaySunRotation;
        var lightComponent = sun.AddComponent<Light>();
        lightComponent.type = LightType.Directional;
        lightComponent.color = Color.white;
        lightComponent.useColorTemperature = true;
        lightComponent.colorTemperature = night ? OfficialNightMoonColorTemperatureKelvin : OfficialHighDaySunColorTemperatureKelvin;
        lightComponent.intensity = night ? OfficialNightMoonLux : OfficialHighDaySunLux;
        lightComponent.bounceIntensity = night ? 1f : OfficialHighDaySunBounceIntensity;
        lightComponent.shadows = LightShadows.Soft;
        lightComponent.shadowResolution = LightShadowResolution.VeryHigh;
        lightComponent.shadowStrength = 1f;
        lightComponent.shadowBias = 0.05f;
        lightComponent.shadowNormalBias = 0.4f;

        // This matches OPERATOR's shipped `Nice Sun` HDRP Lux contract. It
        // exists only when the verified native owner cannot be discovered.
        var hdSun = sun.AddComponent<HDAdditionalLightData>();
        hdSun.lightUnit = LightUnit.Lux;
        hdSun.intensity = night ? OfficialNightMoonLux : OfficialHighDaySunLux;
        hdSun.volumetricDimmer = 1f;
        hdSun.angularDiameter = 0.5f;
        return lightComponent;
    }

    private bool ApplyOfficialHighDayStaticSunProfile(Scene targetScene, Light nativeSun, HDAdditionalLightData nativeSunData)
    {
        // This migration is intentionally limited to the replacement scene.
        // A static sun in another operation remains authored by that map and
        // must not be mutated merely because the forest plugin is installed.
        if (nativeSun == null || nativeSun.gameObject == null ||
            !IsForestTemplateScene(targetScene) ||
            nativeSun.gameObject.scene.handle != targetScene.handle ||
            !string.Equals(nativeSun.gameObject.name, OfficialStaticSunName, StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            // Preserve the PVP Office root's real HDRP, lens-flare,
            // OnDemandShadowMapUpdate, and DirectionalLightResolution
            // components. Only apply values that were read directly from the
            // shipped high-day PVP Woods Warehouse Nice Sun record.
            var night = moddedOperationTimeHours < 6f;
            nativeSun.transform.rotation = night
                ? OfficialNightMoonRotation
                : OfficialHighDaySunRotation;
            nativeSun.color = Color.white;
            nativeSun.useColorTemperature = true;
            nativeSun.colorTemperature = night ? OfficialNightMoonColorTemperatureKelvin : OfficialHighDaySunColorTemperatureKelvin;
            nativeSun.intensity = night ? OfficialNightMoonLux : OfficialHighDaySunLux;
            nativeSun.bounceIntensity = night ? 1f : OfficialHighDaySunBounceIntensity;
            nativeSun.shadows = LightShadows.Soft;
            nativeSun.shadowStrength = 1f;
            nativeSun.shadowBias = 0.05f;
            nativeSun.shadowNormalBias = 0.4f;
            nativeSun.shadowNearPlane = 0.2f;
            if (nativeSunData != null)
            {
                nativeSunData.lightUnit = LightUnit.Lux;
                nativeSunData.intensity = night ? OfficialNightMoonLux : OfficialHighDaySunLux;
            }
            RefreshOfficialStaticSunShadowContracts(nativeSun.gameObject);
            return true;
        }
        catch (Exception ex)
        {
            log?.LogWarning("Could not apply the official static vanilla sun profile: " + ex.Message);
            return false;
        }
    }

    private Light CreateOfficialNightAmbient(Transform map)
    {
        if (map == null)
            return null;
        var existing = map.Find("MOD_UkrainianForest_NightAmbient");
        if (existing != null)
        {
            var existingLight = existing.GetComponent<Light>();
            if (existingLight != null)
            {
                existingLight.enabled = true;
                return existingLight;
            }
            UnityEngine.Object.Destroy(existing.gameObject);
        }

        var root = new GameObject("MOD_UkrainianForest_NightAmbient");
        root.transform.SetParent(map, false);
        root.transform.rotation = OfficialNightAmbientRotation;
        var light = root.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = Color.white;
        light.useColorTemperature = true;
        light.colorTemperature = OfficialNightAmbientColorTemperatureKelvin;
        light.intensity = OfficialNightAmbientLux;
        light.bounceIntensity = 1f;
        light.shadows = LightShadows.None;
        light.shadowStrength = 0f;
        var hd = root.AddComponent<HDAdditionalLightData>();
        hd.lightUnit = LightUnit.Lux;
        hd.intensity = OfficialNightAmbientLux;
        hd.volumetricDimmer = 1f;
        log?.LogInfo("Forest official static night ambient created: lux=" +
                     OfficialNightAmbientLux + ", temperature=" +
                     OfficialNightAmbientColorTemperatureKelvin + ".");
        return light;
    }

    private void RefreshOfficialStaticSunShadowContracts(GameObject sunRoot)
    {
        if (sunRoot == null)
            return;
        var refreshed = 0;
        try
        {
            // These exact helpers live on the shipped PVP Office Nice Sun
            // root. They amortise shadow updates, so changing rotation without
            // invoking them can leave a stale shadow direction for multiple
            // frames. Use reflection to remain compatible with a game update
            // that removes either helper type.
            foreach (var component in sunRoot.GetComponents<Component>())
            {
                if (component == null)
                    continue;
                var type = component.GetType();
                var methodName = type.Name.Equals("OnDemandShadowMapUpdate", StringComparison.Ordinal)
                    ? "UpdateShadowMap"
                    : type.Name.Equals("DirectionalLightResolution", StringComparison.Ordinal)
                        ? "SetShadowResolution"
                        : null;
                if (methodName == null)
                    continue;
                var refresh = AccessTools.Method(type, methodName, Type.EmptyTypes);
                if (refresh == null)
                    continue;
                refresh.Invoke(component, null);
                refreshed++;
            }
            log?.LogInfo("Official static Nice Sun shadow contracts refreshed: components=" + refreshed + ".");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Could not refresh the official static Nice Sun shadow contract: " + ex.Message);
        }
    }

    private void ConfigureForestOutdoorEnvironment(Transform map)
    {
        if (map == null)
            return;
        try
        {
            // The static vanilla Global Volume records were decoded directly
            // from the installed build. Day uses the closest wooded-map donor,
            // level11/PVP Woods Warehouse/Global Volume Profile 1. Night keeps
            // the separately audited PVP-map night presentation. Load the
            // shared external LUT before creating overrides; if unavailable,
            // keep the fallback explicit and non-parity.
            var pvpMapTonemapLut = LoadPvpMapTonemapLut();
            var night = moddedOperationTimeHours < 6f;
            var environment = new GameObject("MOD_UkrainianForest_OutdoorEnvironment");
            environment.transform.SetParent(map, false);
            var volume = environment.AddComponent<Volume>();
            volume.isGlobal = true;
            // The shipped global game stack lives around 100000. Keep the
            // forest environment above map presentation volumes, but below
            // OPERATOR's optic/thermal emergency volumes (10M+) so gameplay
            // overlays and scopes retain their own authoritative settings.
            volume.priority = 500000f;
            volume.weight = 1f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "MOD_UkrainianForest_OutdoorEnvironment_Profile";
            volume.sharedProfile = profile;

            // PVP Office's volumes are tuned for an enclosed building and are
            // deliberately disabled above. Recreate only the outdoor HDRP
            // fundamentals needed by native leaf/grass materials, instead of
            // inheriting the office's color/exposure stack.
            var visual = profile.Add<VisualEnvironment>(true);
            visual.skyType.Override((int)SkyType.PhysicallyBased);
            visual.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            visual.renderingSpace.Override(RenderingSpace.Camera);
            visual.windOrientation.Override(18f);
            visual.windSpeed.Override(14f);

            var sky = profile.Add<PhysicallyBasedSky>(true);
            sky.type.Override(PhysicallyBasedSkyModel.EarthSimple);
            sky.atmosphericScattering.Override(true);
            sky.aerosolDensity.Override(0.18f);
            sky.groundTint.Override(new Color(0.13f, 0.105f, 0.075f, 1f));
            sky.horizonTint.Override(new Color(0.96f, 0.98f, 1f, 1f));
            sky.zenithTint.Override(new Color(0.84f, 0.91f, 1f, 1f));

            // Directly decoded source controls. `m_OverrideState` precedes
            // `m_Value` in each scalar VolumeParameter. Apply only source
            // parameters whose override bit is true. This prevents stored but
            // inactive defaults from becoming new Forest behavior.
            var exposure = profile.Add<Exposure>(false);
            exposure.mode.Override(ExposureMode.AutomaticHistogram);
            exposure.meteringMode.Override(MeteringMode.CenterWeighted);
            exposure.fixedExposure.Override(night ? 8.32f : 10f);
            exposure.compensation.Override(night ? -1.35f : 0f);
            exposure.limitMin.Override(night ? 11.660274f : 8.5f);
            exposure.limitMax.Override(night ? 12.358905f : 11f);
            exposure.adaptationSpeedDarkToLight.Override(night ? 3f : 0.5f);
            exposure.adaptationSpeedLightToDark.Override(night ? 3f : 0.5f);

            var tonemapping = profile.Add<Tonemapping>(false);
            if (pvpMapTonemapLut != null)
            {
                tonemapping.mode.Override(TonemappingMode.External);
                tonemapping.useFullACES.Override(night);
                tonemapping.lutTexture.Override(pvpMapTonemapLut);
            }
            else
            {
                // A valid HDRP fallback is preferable to an External mode
                // with a null LUT. The warning is emitted by the loader.
                tonemapping.mode.Override(TonemappingMode.ACES);
                tonemapping.useFullACES.Override(night);
            }

            var bloom = profile.Add<Bloom>(false);
            // PVP Woods uses only 0.03 bloom. The old PVP-map transplant used
            // 0.359 and made the sun and restored bark highlights bloom nearly
            // twelve times harder than the closest vanilla wooded map.
            bloom.quality.Override(3);
            bloom.intensity.Override(night ? 0.359f : 0.03f);
            bloom.threshold.Override(0.900f);
            bloom.scatter.Override(night ? 0.866f : 0.893f);
            bloom.anamorphic.Override(night);
            if (night)
            {
                bloom.m_Resolution.Override(BloomResolution.Half);
                bloom.m_HighQualityPrefiltering.Override(false);
                bloom.m_HighQualityFiltering.Override(false);
            }

            var lensFlare = profile.Add<ScreenSpaceLensFlare>(false);
            lensFlare.intensity.Override(night ? 1f : 0.5f);
            lensFlare.streaksIntensity.Override(night ? 1f : 1.55f);
            lensFlare.streaksLength.Override(night ? 0.091f : 0.022f);
            if (!night)
            {
                lensFlare.streaksOrientation.Override(0f);
                lensFlare.chromaticAbberationIntensity.Override(0.6f);
            }

            var colorAdjustments = profile.Add<ColorAdjustments>(false);
            colorAdjustments.postExposure.Override(night ? -1.05f : -0.3f);
            colorAdjustments.contrast.Override(30f);
            colorAdjustments.hueShift.Override(0f);
            colorAdjustments.saturation.Override(night ? -22f : -15f);

            var whiteBalance = profile.Add<WhiteBalance>(false);
            whiteBalance.temperature.Override(night ? 10f : -3.6f);
            whiteBalance.tint.Override(night ? 10f : -8.6f);

            // Direct PVP-map IndirectLightingController record: only the
            // three multiplier parameters are overridden. Its diffuse value
            // is 2.0, not the generic/default 1.0 used by the old forest
            // compatibility profile; the two layer-mask values remain
            // inherited because their static profile override state is false.
            if (night)
            {
                var indirect = profile.Add<IndirectLightingController>(false);
                indirect.indirectDiffuseLightingMultiplier.Override(2f);
                indirect.reflectionLightingMultiplier.Override(1f);
                indirect.reflectionProbeIntensityMultiplier.Override(1f);
            }

            // The shipped PVP map's HDShadowSettings has only these two
            // active overrides: a 200m maximum shadow distance and first
            // directional-cascade split .05. Keep all other shadow values
            // inherited instead of guessing at a full weather/quality stack.
            var shadowSettings = profile.Add<HDShadowSettings>(false);
            shadowSettings.maxShadowDistance.Override(night ? 200f : 125f);
            if (night)
                shadowSettings.cascadeShadowSplit0.Override(0.05f);

            // These post-color vectors are non-default in the shipped PVP
            // volume and are direct raw-profile values. Their vector override
            // state is true for all three Lift/Gamma/Gain parameters.
            var liftGammaGain = profile.Add<LiftGammaGain>(false);
            liftGammaGain.lift.Override(new Vector4(1f, 1f, 1f, night ? 0.018338092f : 0.00827304f));
            liftGammaGain.gamma.Override(new Vector4(1f, 1f, 1f, night ? -0.11919764f : -0.09100296f));
            liftGammaGain.gain.Override(new Vector4(1f, 1f, 1f, night ? 0.045845274f : 0.09100296f));

            // PVP maps actively override shadows and midtones only. Keep its
            // highlights and luminance-limit parameters inherited, matching
            // the serialized override-state rather than force-applying their
            // stored default values from a standalone profile object.
            if (night)
            {
                var shadowsMidtonesHighlights = profile.Add<ShadowsMidtonesHighlights>(false);
                shadowsMidtonesHighlights.shadows.Override(new Vector4(0.95f, 0.99583334f, 1f, 0f));
                shadowsMidtonesHighlights.midtones.Override(new Vector4(0.95f, 0.98416668f, 1f, 0f));
            }

            log?.LogInfo("Forest HDRP vanilla " + (night ? "PVP-map night" : "PVP Woods Warehouse day") + " profile configured: lut=" +
                          (pvpMapTonemapLut != null ? pvpMapTonemapLut.name : "<ACES fallback>") +
                          (night
                              ? ", bloom=High/.900/.359/.866/anamorphic/Half, lensFlare=1/streaks1/.091, color=-1.05/30/-22, whiteBalance=10/10, exposureLimits=11.660274-12.358905, indirectDiffuse=2, shadowDistance=200."
                              : ", bloom=High/.900/.030/.893, lensFlare=.5/streaks1.55/.022, color=-.3/30/-15, whiteBalance=-3.6/-8.6, exposureLimits=8.5-11, shadowDistance=125."));
        }
        catch (Exception ex)
        {
            // The directional light still supplies a playable fallback on a
            // future game build that strips a particular HDRP volume type.
            log?.LogWarning("Could not create the forest HDRP outdoor environment: " + ex.Message);
        }
    }

    private int TrySetForestTimeOfDay(Scene targetScene, out Light nativeSun, out HDAdditionalLightData nativeSunData)
    {
        nativeSun = null;
        nativeSunData = null;
        try
        {
            // Interop inspection of the installed game verifies this exact
            // singleton, SetTimeOfDay(float), SunLight, and SunData contract.
            // Only use it when the controller and its resolved SunLight own
            // this target scene. That excludes legacy weather/persistent
            // objects and prefab copies from becoming a second sun owner.
            var timeOfDayType = AccessTools.TypeByName("VectorTimeOfDay");
            var singleton = timeOfDayType == null ? null : ReadReflectedMember(timeOfDayType, null, "singleton");
            if (singleton is Component singletonController &&
                TryApplyForestTimeOfDay(singletonController, targetScene, moddedOperationTimeHours, out nativeSun, out nativeSunData))
                return 1;

            // Compatibility fallback for a game revision that keeps the same
            // component name but changes the singleton member. Select only a
            // component that is active in the target scene; never update every
            // resource or a weather controller from another map.
            foreach (var component in Resources.FindObjectsOfTypeAll<Component>())
            {
                if (component == null || !string.Equals(component.GetType().Name, "VectorTimeOfDay", StringComparison.Ordinal))
                    continue;
                if (component.gameObject == null || !component.gameObject.scene.IsValid() ||
                    component.gameObject.scene.handle != targetScene.handle || !component.gameObject.activeInHierarchy)
                    continue;
                if (TryApplyForestTimeOfDay(component, targetScene, moddedOperationTimeHours, out nativeSun, out nativeSunData))
                    return 1;
            }
        }
        catch (Exception ex)
        {
            log?.LogWarning("Forest time-of-day controller probe failed: " + ex.Message);
        }
        return 0;
    }

    private static bool TryApplyForestTimeOfDay(
        Component controller,
        Scene targetScene,
        float timeOfDayHours,
        out Light nativeSun,
        out HDAdditionalLightData nativeSunData)
    {
        nativeSun = null;
        nativeSunData = null;
        if (controller == null)
            return false;
        var controllerType = controller.GetType();
        nativeSun = ReadReflectedMember(controllerType, controller, "SunLight") as Light;
        if (nativeSun == null || nativeSun.gameObject == null ||
            nativeSun.gameObject.scene.handle != targetScene.handle)
        {
            nativeSun = null;
            return false;
        }
        var setter = AccessTools.Method(controllerType, "SetTimeOfDay", new[] { typeof(float) });
        if (setter == null)
        {
            nativeSun = null;
            return false;
        }
        setter.Invoke(controller, new object[] { timeOfDayHours });
        nativeSunData = ReadReflectedMember(controllerType, controller, "SunData") as HDAdditionalLightData;
        if (nativeSunData == null && nativeSun != null)
            nativeSunData = nativeSun.GetComponent<HDAdditionalLightData>();
        return true;
    }

    private static bool TryFindOfficialStaticSun(
        Scene targetScene,
        out Light nativeSun,
        out HDAdditionalLightData nativeSunData,
        out string componentChain)
    {
        nativeSun = null;
        nativeSunData = null;
        componentChain = string.Empty;
        if (!targetScene.IsValid() || !targetScene.isLoaded)
            return false;
        foreach (var root in targetScene.GetRootGameObjects())
        {
            foreach (var light in root.GetComponentsInChildren<Light>(true))
            {
                if (light == null || light.gameObject == null || light.type != LightType.Directional ||
                    !string.Equals(light.gameObject.name, OfficialStaticSunName, StringComparison.OrdinalIgnoreCase))
                    continue;
                nativeSun = light;
                nativeSunData = light.GetComponent<HDAdditionalLightData>();
                componentChain = DescribeNativeLightComponentChain(light.gameObject);
                return true;
            }
        }
        return false;
    }

    private static string DescribeNativeLightComponentChain(GameObject root)
    {
        if (root == null)
            return string.Empty;
        var names = new List<string>();
        foreach (var component in root.GetComponents<Component>())
        {
            if (component == null)
                continue;
            var name = component.GetType().FullName ?? component.GetType().Name;
            if (!string.IsNullOrEmpty(name))
                names.Add(name);
        }
        names.Sort(StringComparer.Ordinal);
        return string.Join("; ", names);
    }

    private bool IsAstarRefreshEnabled()
    {
        // Never rescan OPERATOR's entire A* graph merely because the selected
        // mission is PVE. The Forest hierarchy has thousands of colliders;
        // feeding their aggregate bounds to UpdateGraphs + FlushGraphUpdates
        // can consume double-digit gigabytes and hold the native loading
        // screen indefinitely. Keep the experiment explicit until the map
        // ships authored graph data or a proven bounded graph update.
        var environment = Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_REFRESH_ASTAR");
        if (string.Equals(environment, "1", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(environment, "true", StringComparison.OrdinalIgnoreCase))
            return true;
        // OPERATOR's live modes do not normally rescan A* graphs. Keep this
        // expensive operation behind an explicitly experimental opt-in so a
        // dense forest cannot hold either PVP or PVE scene activation.
        return File.Exists(Path.Combine(ModDirectory, "experimental_refresh_astar.flag"));
    }

    private bool IsPveModeEnabled()
    {
        // A Cerberus selection is authoritative for this operation. This
        // lets the combined UI expose both PvP and PvE even when the optional
        // legacy pve_mode.flag is present in the separate PvE archive.
        if (moddedOperationPending)
            return moddedOperationPve;
        var environment = Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_PVE");
        return string.Equals(environment, "1", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(environment, "true", StringComparison.OrdinalIgnoreCase) ||
               File.Exists(Path.Combine(ModDirectory, "pve_mode.flag"));
    }

    private void RefreshAstarNavigation(Transform map)
    {
        if (!IsAstarRefreshEnabled())
        {
            log?.LogInfo("A* refresh disabled; set OPERATOR_UKRAINIAN_FOREST_REFRESH_ASTAR=1 only for the navigation experiment.");
            return;
        }

        try
        {
            AstarPath.FindAstarPath();
            var astar = AstarPath.active;
            if (astar == null)
            {
                ScheduleAstarRetry(map, "AstarPath.active is null");
                return;
            }

            if (astar.graphs == null || astar.graphs.Length == 0)
            {
                ScheduleAstarRetry(map, "AstarPath.active has no graphs yet");
                return;
            }

            var colliders = map.GetComponentsInChildren<Collider>(true);
            if (colliders.Length == 0)
            {
                log?.LogWarning("A* refresh requested but the map has no colliders.");
                return;
            }

            var bounds = colliders[0].bounds;
            for (var i = 1; i < colliders.Length; i++)
                bounds.Encapsulate(colliders[i].bounds);
            bounds.Expand(2f);

            var graphsBefore = astar.graphs == null ? 0 : astar.graphs.Length;
            astar.UpdateGraphs(bounds);
            astar.FlushGraphUpdates();

            var sample = map.position;
            var navmeshSample = astar.IsPointOnNavmesh(sample);
            var spawnCount = 0;
            var spawnOnGraph = 0;
            foreach (var transform in map.GetComponentsInChildren<Transform>(true))
            {
                if (!transform.name.Contains("_Spawn_", StringComparison.OrdinalIgnoreCase))
                    continue;
                spawnCount++;
                if (astar.IsPointOnNavmesh(transform.position))
                    spawnOnGraph++;
            }
            pendingAstarMap = null;
            astarRetryFrames = 0;
            log?.LogInfo($"A* refresh completed: graphs={graphsBefore}, boundsCenter={bounds.center}, boundsSize={bounds.size}, centerOnNavmesh={navmeshSample}, spawnPointsOnGraph={spawnOnGraph}/{spawnCount}.");
        }
        catch (Exception ex)
        {
            log?.LogWarning("A* refresh failed: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private void ScheduleAstarRetry(Transform map, string reason)
    {
        pendingAstarMap = map;
        astarInitialDelayFrames = 0;
        astarRetryFrames = Math.Max(astarRetryFrames, 300);
        log?.LogWarning($"A* refresh deferred: {reason}; retrying for up to {astarRetryFrames} rendered frames.");
    }

    private void QueueAstarRefresh(Transform map)
    {
        if (!IsAstarRefreshEnabled())
        {
            log?.LogInfo("A* refresh disabled; set OPERATOR_UKRAINIAN_FOREST_REFRESH_ASTAR=1 only for the navigation experiment.");
            return;
        }

        pendingAstarMap = map;
        astarInitialDelayFrames = Math.Max(astarInitialDelayFrames, AstarPostLoadDelayFrames);
        astarRetryFrames = Math.Max(astarRetryFrames, 300);
        log?.LogInfo($"A* refresh queued after {astarInitialDelayFrames} rendered frames so it cannot hold PVP scene activation.");
    }

    private void ProcessPveMode()
    {
        if (IsFrameworkOwnedStandaloneGeneration())
            return;
        if (!IsPveModeEnabled() || !pveSetupQueued || mapRoot == null)
            return;

        if (!pveSetupAttempted)
        {
            if (Time.frameCount < pveSetupNextFrame)
                return;
            pveSetupAttempted = true;
            pveSpawnVerificationFrame = Time.frameCount + PveSpawnVerificationFrames;
            ConfigureNativePveMode(mapRoot.transform);
            return;
        }

        if (Time.frameCount < pveSpawnVerificationFrame)
            return;

        var activeEnemies = ReadNativeEnemyCount();
        var expectedMinimum = Math.Max(1, Math.Min(PveEnemyMinimum, pveEnemySpawnMarkers.Count));
        if (activeEnemies >= expectedMinimum)
        {
            pveEnemyCount = activeEnemies;
            pveSetupQueued = false;
            log?.LogInfo(
                "Native forest PvE verified server-owned RaidManager AI count=" + activeEnemies +
                ", expectedMinimum=" + expectedMinimum + ".");
            return;
        }

        if (!pveFallbackSpawnAttempted && activeEnemies == 0)
        {
            pveFallbackSpawnAttempted = true;
            pveSpawnVerificationFrame = Time.frameCount + PveSpawnVerificationFrames;
            if (PrepareNativeRaidManagerForForest(mapRoot.transform, requestSpawn: true, forceSpawnRequest: true))
            {
                log?.LogWarning(
                    "Forest PvE saw only " + activeEnemies + " live AI after the first native window; " +
                    "reissued the shipped RaidManager respawn path once.");
            }
            else
            {
                pveSetupQueued = false;
                log?.LogError(
                    "Forest PvE could not reissue the native RaidManager spawn path; no legacy WaveSurvival or BotSpawner component was created.");
            }
            return;
        }

        if (activeEnemies > 0)
        {
            pveEnemyCount = activeEnemies;
            pveSetupQueued = false;
            log?.LogError(
                "Forest PvE native population registered only " + activeEnemies +
                " AI (expected at least " + expectedMinimum +
                "); refusing to duplicate a partially live server-owned population.");
            return;
        }

        pveEnemyCount = activeEnemies;
        pveSetupQueued = false;
        log?.LogError(
            "Forest PvE RaidManager verification failed after one bounded retry: liveAI=" + activeEnemies +
            ", expectedMinimum=" + expectedMinimum + ".");
    }

    private void ConfigureNativePveMode(Transform map)
    {
        if (map == null)
            return;

        if (!PrepareNativeRaidManagerForForest(map, requestSpawn: false))
        {
            pveSetupAttempted = false;
            pveSetupNextFrame = Time.frameCount + 60;
            log?.LogWarning(
                "Forest PvE has not yet bound the shipped RaidManager; retrying after its native singleton initializes.");
            return;
        }

        ReleaseDeferredForestPveAllPlayersLoaded();
        var nativeFlowEnemies = ReadNativeEnemyCount();
        if (nativeFlowEnemies > 0)
        {
            // A pre-existing population was created from Georgia's original
            // coordinates before the final RaidManager gates became active.
            // Never count those invisible/off-map bots as a valid Forest
            // population. Destroy that one contaminated donor batch through
            // GameManager's shipped host-side cleanup and wait for its
            // OnDestroy unregister work before releasing Forest points.
            if (!nativeRaidDonorCleanupRequested)
            {
                nativeRaidDonorCleanupRequested = true;
                if (!TryDestroyNativeDonorAi())
                {
                    pveSetupQueued = false;
                    log?.LogError(
                        "Forest PvE found " + nativeFlowEnemies +
                        " donor-scene AI but could not invoke GameManager's native cleanup; refusing to add a duplicate Forest population.");
                    return;
                }

                pveSetupAttempted = false;
                pveSetupNextFrame = Time.frameCount + 60;
                log?.LogWarning(
                    "Forest PvE removed a premature Georgia-space AI batch (count=" + nativeFlowEnemies +
                    ") and will release one grounded north-Forest batch after native unregister completes.");
                return;
            }

            pveSetupQueued = false;
            log?.LogError(
                "Forest PvE donor cleanup did not unregister all AI after the bounded wait; remaining=" +
                nativeFlowEnemies + ". No duplicate population was spawned.");
            return;
        }
        if (!PrepareNativeRaidManagerForForest(map, requestSpawn: true))
        {
            pveSetupAttempted = false;
            pveSetupNextFrame = Time.frameCount + 60;
            log?.LogWarning(
                "Forest PvE configured native spawn points but the server respawn request was not ready; retrying.");
        }
    }

    private bool TryDestroyNativeDonorAi()
    {
        try
        {
            var gameManagerType = ResolveGameManagerInteropType();
            var gameManager = gameManagerType == null
                ? null
                : ReadReflectedMember(gameManagerType, null, "instance");
            if (gameManagerType == null || gameManager == null)
                return false;

            var destroy = AccessTools.Method(gameManagerType, "DebugDestroyAllAiNonCheat", Type.EmptyTypes) ??
                          AccessTools.Method(gameManagerType, "DebugDestroyAllAi", Type.EmptyTypes);
            if (destroy == null)
                return false;
            destroy.Invoke(gameManager, null);
            return true;
        }
        catch (Exception ex)
        {
            log?.LogError(
                "Forest PvE native donor cleanup failed: " + ex.GetType().Name + ": " + ex.Message);
            return false;
        }
    }

    private bool PrepareNativeRaidManagerForForest(
        Transform map,
        bool requestSpawn,
        bool forceSpawnRequest = false)
    {
        if (map == null || !forestGameplayReady || !IsPveModeEnabled() ||
            !ShouldUseForestForCurrentOperation())
        {
            return false;
        }

        var raidType = ResolveLoadedTypeByExactName("RaidManager");
        var raid = raidType == null ? null : ReadReflectedMember(raidType, null, "singleton");
        if (raidType == null || raid == null)
        {
            log?.LogWarning("Forest PvE is waiting for the Georgia RaidManager singleton.");
            return false;
        }

        if (!nativeRaidPveConfigured)
        {
            BuildPveEnemySpawnMarkers(map, raidType, raid);
            if (pveEnemySpawnMarkers.Count == 0)
            {
                log?.LogError(
                    "Forest PvE found RaidManager but no authored botSpawnPoints/BotSpawnDetails objects to transfer.");
                return false;
            }

            var random = new System.Random(unchecked(0x5F3759DF ^ map.GetInstanceID()));
            var requestedCount = random.Next(PveEnemyMinimum, PveEnemyMaximum + 1);
            pveEnemyCount = Math.Min(requestedCount, pveEnemySpawnMarkers.Count);
            ConfigureOperationsManagerForPve();

            var gameManagerType = ResolveGameManagerInteropType();
            var gameManager = gameManagerType == null
                ? null
                : ReadReflectedMember(gameManagerType, null, "instance");
            if (gameManager == null)
            {
                log?.LogWarning("Forest PvE is waiting for GameManager.instance before configuring bot counts.");
                return false;
            }

            var hvtSpawnPoints = ReadReflectedListItems(
                ReadReflectedMember(raidType, raid, "hvtSpawnPoints"));
            var hvtCount = RepositionNativeRaidSpawnObjects(map, hvtSpawnPoints, hvt: true);
            TryWriteReflectedMember(gameManagerType, gameManager, "botAmount", pveEnemyCount);
            TryWriteReflectedMember(gameManagerType, gameManager, "botHVTAmount", hvtCount > 0 ? 1 : 0);
            TryWriteReflectedMember(gameManagerType, gameManager, "RandomSpawns", true);

            // Georgia supplies the real network-owned content director and
            // prefab pools. Its world-space encounter systems must not later
            // reintroduce donor-scene IEDs, vehicles, or reinforcements into
            // the replacement map.
            TryWriteReflectedMember(raidType, raid, "spawnVehicleAI", false);
            TryWriteReflectedMember(raidType, raid, "hasIEDs", false);
            TryWriteReflectedMember(raidType, raid, "hasReinforcements", false);
            TryWriteReflectedMember(raidType, raid, "timedBackup", false);

            nativeRaidPveConfigured = true;
            log?.LogInfo(
                "Forest PvE transferred Georgia RaidManager authored spawn objects: standard=" +
                pveEnemySpawnMarkers.Count + ", hvt=" + hvtCount +
                ", requestedStandardAI=" + pveEnemyCount + ".");
        }

        if (!requestSpawn)
            return true;
        if (nativeRaidPveSpawnRequested && !forceSpawnRequest)
            return true;
        return RequestNativeRaidManagerSpawn(raidType, raid);
    }

    private bool RequestNativeRaidManagerSpawn(Type raidType, object raid)
    {
        if (raidType == null || raid == null)
            return false;

        var isServer = ReadReflectedMember(raid.GetType(), raid, "isServer");
        if (isServer is bool server && !server)
        {
            log?.LogWarning("Forest PvE refused to spawn AI from a non-server RaidManager instance.");
            return false;
        }

        try
        {
            var spawn = AccessTools.Method(raidType, "ServerSpawnAI", new[] { typeof(bool) });
            if (spawn == null)
                return false;

            var gameManagerType = ResolveGameManagerInteropType();
            var gameManager = gameManagerType == null
                ? null
                : ReadReflectedMember(gameManagerType, null, "instance");
            var hvtCount = gameManager == null
                ? 0
                : ReadReflectedMember(gameManagerType, gameManager, "botHVTAmount");
            nativeRaidForestSpawnInvocation = true;
            spawn.Invoke(raid, new object[] { false });
            if (hvtCount is int count && count > 0)
                AccessTools.Method(raidType, "ServerSpawnHVTs", Type.EmptyTypes)?.Invoke(raid, null);

            nativeRaidPveSpawnRequested = true;
            log?.LogInfo(
                "Forest PvE released exactly one shipped server-owned RaidManager population batch; standardTarget=" +
                pveEnemyCount + ", hvtTarget=" + hvtCount + ".");
            return true;
        }
        catch (Exception ex)
        {
            log?.LogError(
                "Forest PvE RaidManager spawn request failed: " + ex.GetType().Name + ": " + ex.Message);
            return false;
        }
        finally
        {
            nativeRaidForestSpawnInvocation = false;
        }
    }

    private void ConfigureOperationsManagerForPve()
    {
        try
        {
            var operationsType = AccessTools.TypeByName("OperationsManager");
            var singleton = operationsType == null ? null : ReadReflectedMember(operationsType, null, "singleton");
            if (operationsType == null || singleton == null)
            {
                log?.LogWarning("Native forest PvE could not resolve OperationsManager.singleton; RaidManager setup will be retried without changing a vanilla operation.");
                return;
            }

            var modeType = AccessTools.TypeByName("OperationsManager+GameMode");
            object pveMode = null;
            if (modeType != null && modeType.IsEnum)
                pveMode = Enum.Parse(modeType, "StandardPVE", ignoreCase: true);
            if (pveMode != null)
            {
                TryWriteReflectedMember(operationsType, singleton, "CurrentGameMode", pveMode);
                TryWriteReflectedMember(operationsType, singleton, "NetworkCurrentGameMode", pveMode);
            }
            TryWriteReflectedMember(operationsType, singleton, "IsPVP", false);
            TryWriteReflectedMember(operationsType, singleton, "HVTSpawnIsRandom", true);
            AccessTools.Method(operationsType, "AssignTeamsPVE", Type.EmptyTypes)?.Invoke(singleton, null);
            log?.LogInfo("Native forest PvE set OperationsManager to StandardPVE and assigned all joined operators to the PvE team.");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Native forest PvE OperationsManager setup failed: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private void BuildPveEnemySpawnMarkers(Transform map, Type raidType, object raid)
    {
        pveEnemySpawnMarkers.Clear();
        if (map == null || raidType == null || raid == null)
            return;

        var donorPoints = ReadReflectedListItems(
            ReadReflectedMember(raidType, raid, "botSpawnPoints"));
        RepositionNativeRaidSpawnObjects(map, donorPoints, hvt: false);
    }

    private int RepositionNativeRaidSpawnObjects(Transform map, List<object> donorPoints, bool hvt)
    {
        if (map == null || donorPoints == null || donorPoints.Count == 0)
            return 0;

        // Preserve Georgia's scene-authored GameObjects and BotSpawnDetails
        // components; only their world poses change. RaidManager can then run
        // its normal GetValidSpawnPoint/ApplyBotSpawnSettings path instead of
        // receiving transform-only objects that lack the native bot contract.
        var standardPockets = new[]
        {
            new Vector2(-31f, 107f), new Vector2(-18f, 123f),
            new Vector2(18f, 123f), new Vector2(31f, 107f)
        };
        var hvtPockets = new[]
        {
            new Vector2(-28f, 125f), new Vector2(28f, 125f)
        };
        var random = new System.Random(hvt ? 0x4A17BEEF : 0x71C0FFEE);
        var moved = 0;
        for (var index = 0; index < donorPoints.Count; index++)
        {
            var point = ExtractGameObject(donorPoints[index]);
            if (point == null)
                continue;

            var pockets = hvt ? hvtPockets : standardPockets;
            var pocket = pockets[index % pockets.Length];
            var ring = index / pockets.Length;
            var angle = (float)(random.NextDouble() * Math.PI * 2.0);
            var radius = 1.5f + Math.Min(ring, 5) * 1.15f + (float)random.NextDouble() * 1.25f;
            var x = pocket.x + Mathf.Cos(angle) * radius;
            var z = pocket.y + Mathf.Sin(angle) * radius;
            point.transform.position = new Vector3(x, map.position.y + 40f, z);
            point.transform.rotation = Quaternion.Euler(0f, (index * 137f) % 360f, 0f);
            point.transform.position = GetGroundedSpawnPosition(map, point.transform);
            point.SetActive(true);
            if (!hvt)
                pveEnemySpawnMarkers.Add(point.transform);
            moved++;
        }
        Physics.SyncTransforms();
        return moved;
    }

    private int ReadNativeEnemyCount()
    {
        try
        {
            var gameManagerType = ResolveGameManagerInteropType();
            var gameManager = gameManagerType == null ? null : ReadReflectedMember(gameManagerType, null, "instance");
            var allAi = gameManager == null ? null : ReadReflectedMember(gameManagerType, gameManager, "allAI");
            if (allAi == null)
                return 0;
            var count = ReadReflectedMember(allAi.GetType(), allAi, "Count");
            return count is int value ? value : 0;
        }
        catch
        {
            return 0;
        }
    }

    private void OnFrameRendering()
    {
        if (HasAlreadyProcessedUnityFrame(ref lastFrameRenderingFrame))
            return;
        // OPERATOR: Modded Operations is the only Cerberus and launch owner.
        // The old map-local ProcessModdedCerberusUi/DebugStartOperation route
        // remains below only as rejected forensic history and is unreachable.
        // Re-enabling it creates a second selector and bypasses verified exact-
        // scene loading, captured laptop ownership, and framework teardown.
        ObserveActiveScene();
        ObserveOperationPrefabPrefetch();
        ProcessForestPrefabPrefetch();
        ProcessQueuedMapApply();
        ProcessPreMapSpawnSafety();
        PollMapLoad();
        TryLoadPrivateForceScene();
        if (mapRoot != null)
        {
            PositionPrivateOverviewCamera(mapRoot);
            ProcessSpawnSafetyRepair();
            ProcessPveMode();
            if (privateGroundReviewFrames > 0 && --privateGroundReviewFrames == 0)
                CapturePrivateGroundReviewCamera();
            if (directNativeMaterialLightingSettleFrames > 0 && --directNativeMaterialLightingSettleFrames == 0)
            {
                CapturePrivateReviewCameraNow();
                log?.LogInfo("Native material source lighting settle complete; captured the restored PVP HDRP review.");
            }
            ProcessDirectNativeMaterialRebind();
            ProcessNativeForestLoad();
            BuildNativeFoliageBatch();
            ProcessFoliageContractAudit();
            ProcessForestTerrainSurfaceAudit();
        }
        if (pendingAstarMap == null || astarRetryFrames <= 0)
            return;
        if (astarInitialDelayFrames > 0)
        {
            astarInitialDelayFrames--;
            return;
        }
        astarRetryFrames--;
        if (astarRetryFrames == 0)
        {
            log?.LogWarning("A* refresh retry window expired; map is playable only for modes that do not require bot navigation.");
            pendingAstarMap = null;
            return;
        }
        if (AstarPath.active != null && AstarPath.active.graphs != null && AstarPath.active.graphs.Length > 0)
            RefreshAstarNavigation(pendingAstarMap);
    }

    private void RequestPrivateProbeScreenshot()
    {
        // Off-screen capture is an optional diagnostic.  Normal private
        // visual probes keep the camera on the game display so the renderer
        // follows the exact same path as play.
        if (!string.Equals(Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_OFFSCREEN_CAPTURE"), "1", StringComparison.OrdinalIgnoreCase))
            return;
        if (forcedSceneIndex < 0 || privateProbeCamera == null)
            return;
        try
        {
            privateProbeRenderTarget = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32)
            {
                name = "MOD_PrivateForestProbeCapture"
            };
            privateProbeRenderTarget.Create();
            privateProbeCamera.targetTexture = privateProbeRenderTarget;
            privateProbeRenderCapturePending = true;
            log?.LogInfo("Private in-engine forest probe off-screen capture armed.");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Private in-engine forest off-screen capture setup failed: " + ex.Message);
        }
    }

    private void CapturePrivateReviewCameraNow()
    {
        if (forcedSceneIndex < 0 || privateReviewCamera == null)
            return;

        RenderTexture target = null;
        Texture2D snapshot = null;
        var originalTarget = privateReviewCamera.targetTexture;
        var previousTarget = RenderTexture.active;
        try
        {
            target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32)
            {
                name = "MOD_PrivateForestReviewCapture"
            };
            target.Create();
            privateReviewCamera.targetTexture = target;
            privateReviewCamera.Render();
            RenderTexture.active = target;
            snapshot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            snapshot.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            snapshot.Apply();
            var path = Path.Combine(
                ModDirectory,
                IsPrivateTreeCloseupReviewEnabled() ? "private_tree_review.png" : "private_forest_review.png");
            File.WriteAllBytes(path, ImageConversion.EncodeToPNG(snapshot));
            log?.LogInfo("Private HDRP forest review camera screenshot saved: " + path);
            UnityEngine.Object.Destroy(snapshot);
            snapshot = null;
            // Let the private camera render a few real HDRP frames from the
            // oblique view before capturing it; per-frame exposure history is
            // not advanced by repeated Camera.Render calls in one frame.
            privateGroundReviewFrames = 30;
            log?.LogInfo("Private HDRP ground review scheduled after 30 settled render frames.");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Private HDRP forest review camera capture failed: " + ex.Message);
        }
        finally
        {
            RenderTexture.active = previousTarget;
            if (privateReviewCamera != null)
                privateReviewCamera.targetTexture = originalTarget;
            if (snapshot != null)
                UnityEngine.Object.Destroy(snapshot);
            if (target != null)
                UnityEngine.Object.Destroy(target);
        }
    }

    private void CapturePrivateGroundReviewCamera()
    {
        if (forcedSceneIndex < 0 || privateReviewCamera == null)
            return;

        RenderTexture target = null;
        Texture2D snapshot = null;
        var originalTarget = privateReviewCamera.targetTexture;
        var previousTarget = RenderTexture.active;
        try
        {
            target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32)
            {
                name = "MOD_PrivateForestGroundReviewCapture"
            };
            target.Create();
            privateReviewCamera.targetTexture = target;
            privateReviewCamera.Render();
            RenderTexture.active = target;
            snapshot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            snapshot.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            snapshot.Apply();
            var path = Path.Combine(
                ModDirectory,
                IsPrivateTreeCloseupReviewEnabled() ? "private_tree_settled_review.png" : "private_forest_ground_review.png");
            File.WriteAllBytes(path, ImageConversion.EncodeToPNG(snapshot));
            log?.LogInfo("Private HDRP forest settled ground-review screenshot saved: " + path);
            CapturePrivateBoulderMultiAngleReview();
            CapturePrivateSandbagGroundReview();
        }
        catch (Exception ex)
        {
            log?.LogWarning("Private HDRP forest settled ground-review capture failed: " + ex.Message);
        }
        finally
        {
            privateGroundReviewFrames = -1;
            RenderTexture.active = previousTarget;
            if (privateReviewCamera != null)
                privateReviewCamera.targetTexture = originalTarget;
            if (snapshot != null)
                UnityEngine.Object.Destroy(snapshot);
            if (target != null)
                UnityEngine.Object.Destroy(target);
        }
    }

    private void CapturePrivateBoulderMultiAngleReview()
    {
        if (privateBoulderViewsCaptured || forcedSceneIndex < 0 || privateReviewCamera == null || mapRoot == null)
            return;
        if (!IsPrivateBoulderViewsEnabled())
            return;

        var boulders = new List<Renderer>();
        foreach (var renderer in mapRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer != null && renderer.gameObject.name.StartsWith("NATIVE_BOULDER_", StringComparison.OrdinalIgnoreCase))
                boulders.Add(renderer);
        }
        if (boulders.Count == 0)
        {
            log?.LogWarning("Boulder multi-angle QA requested, but no direct boulder renderers were found.");
            return;
        }

        privateBoulderViewsCaptured = true;
        var originalPosition = privateReviewCamera.transform.position;
        var originalRotation = privateReviewCamera.transform.rotation;
        var originalTarget = privateReviewCamera.targetTexture;
        var originalCullingMask = privateReviewCamera.cullingMask;
        var previousTarget = RenderTexture.active;
        var captured = 0;
        try
        {
            // The first three deterministic placements cycle through the
            // three full LOD0 boulder families. Render each from three sides
            // at gameplay height so an open, one-sided, or wrongly culled
            // mesh cannot pass solely because it looked correct head-on.
            for (var boulderIndex = 0; boulderIndex < Math.Min(3, boulders.Count); boulderIndex++)
            {
                var boulder = boulders[boulderIndex];
                var bounds = boulder.bounds;
                // The normal forced-scene overview puts every map object on
                // PrivateReviewLayer.  Move only this exact renderer to a
                // second private layer and cull everything else.  A nearby
                // hill, tree, or bush can otherwise obscure the boulder and
                // create a false conclusion about its mesh completeness.
                var originalLayer = boulder.gameObject.layer;
                boulder.gameObject.layer = PrivateAssetReviewLayer;
                privateReviewCamera.cullingMask = 1 << PrivateAssetReviewLayer;
                var material = boulder.sharedMaterial;
                log?.LogInfo(
                    "Boulder QA isolated target=" + boulder.gameObject.name +
                    ", material=" + (material == null ? "<null>" : material.name) +
                    ", shader=" + (material == null || material.shader == null ? "<null>" : material.shader.name) +
                    ", bounds=" + bounds);
                var distance = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z) * 3.8f, 3.0f, 15.0f);
                try
                {
                    for (var view = 0; view < 3; view++)
                    {
                        var radians = (view * 120f + 25f) * Mathf.Deg2Rad;
                        var horizontal = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
                        var position = bounds.center + horizontal * distance;
                        position.y = bounds.center.y + Mathf.Clamp(distance * 0.42f, 1.2f, 5.5f);
                        privateReviewCamera.transform.position = position;
                        privateReviewCamera.transform.LookAt(bounds.center + Vector3.up * Mathf.Max(0.35f, bounds.extents.y * 0.15f));

                        RenderTexture target = null;
                        Texture2D snapshot = null;
                        try
                        {
                            target = new RenderTexture(960, 720, 24, RenderTextureFormat.ARGB32)
                            {
                                name = "MOD_PrivateBoulderMultiAngleCapture"
                            };
                            target.Create();
                            privateReviewCamera.targetTexture = target;
                            privateReviewCamera.Render();
                            RenderTexture.active = target;
                            snapshot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                            snapshot.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
                            snapshot.Apply();
                            var fileName = "private_boulder_" + boulderIndex.ToString("00") + "_view_" + view.ToString("00") + ".png";
                            File.WriteAllBytes(Path.Combine(ModDirectory, fileName), ImageConversion.EncodeToPNG(snapshot));
                            captured++;
                        }
                        finally
                        {
                            RenderTexture.active = previousTarget;
                            privateReviewCamera.targetTexture = originalTarget;
                            if (snapshot != null)
                                UnityEngine.Object.Destroy(snapshot);
                            if (target != null)
                                UnityEngine.Object.Destroy(target);
                        }
                    }
                }
                finally
                {
                    boulder.gameObject.layer = originalLayer;
                    privateReviewCamera.cullingMask = originalCullingMask;
                }
            }
            log?.LogInfo("Boulder multi-angle QA saved " + captured + " captures for " + Math.Min(3, boulders.Count) + " complete LOD0 boulder variants.");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Boulder multi-angle QA capture failed: " + ex.Message);
        }
        finally
        {
            RenderTexture.active = previousTarget;
            if (privateReviewCamera != null)
            {
                privateReviewCamera.targetTexture = originalTarget;
                privateReviewCamera.transform.position = originalPosition;
                privateReviewCamera.transform.rotation = originalRotation;
                privateReviewCamera.cullingMask = originalCullingMask;
            }
        }
    }

    private void CapturePrivateSandbagGroundReview()
    {
        if (privateSandbagGroundViewsCaptured || forcedSceneIndex < 0 || privateReviewCamera == null || mapRoot == null)
            return;
        if (!IsPrivateSandbagGroundViewsEnabled())
            return;

        var sandbags = new List<Renderer>();
        foreach (var renderer in mapRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer != null && renderer.gameObject.name.StartsWith("NATIVE_SANDBAG_", StringComparison.OrdinalIgnoreCase))
                sandbags.Add(renderer);
        }
        var groundRoot = mapRoot.transform.Find("NATIVE_Ground_HillyTerrain");
        var groundRenderer = groundRoot == null ? null : groundRoot.GetComponentInChildren<Renderer>(true);
        if (sandbags.Count == 0 || groundRenderer == null)
        {
            log?.LogWarning(
                "Sandbag ground QA requested, but required renderer was missing. sandbags=" + sandbags.Count +
                ", ground=" + (groundRenderer == null ? "<null>" : groundRenderer.gameObject.name));
            return;
        }

        privateSandbagGroundViewsCaptured = true;
        var originalPosition = privateReviewCamera.transform.position;
        var originalRotation = privateReviewCamera.transform.rotation;
        var originalTarget = privateReviewCamera.targetTexture;
        var originalCullingMask = privateReviewCamera.cullingMask;
        var previousTarget = RenderTexture.active;
        var originalGroundLayer = groundRenderer.gameObject.layer;
        var captured = 0;
        try
        {
            // Render one exact cover wall plus the actual collision terrain.
            // This intentionally excludes trees/bushes, which makes ground
            // contact, embed depth, and long-axis orientation reviewable at
            // asset level rather than hidden in a wide forest overview.
            groundRenderer.gameObject.layer = PrivateAssetReviewLayer;
            privateReviewCamera.cullingMask = 1 << PrivateAssetReviewLayer;
            for (var index = 0; index < sandbags.Count; index++)
            {
                var sandbag = sandbags[index];
                var originalLayer = sandbag.gameObject.layer;
                sandbag.gameObject.layer = PrivateAssetReviewLayer;
                try
                {
                    var bounds = sandbag.bounds;
                    var faceDirection = sandbag.transform.forward;
                    var position = bounds.center + faceDirection * 5.2f + Vector3.up * 1.8f;
                    privateReviewCamera.transform.position = position;
                    privateReviewCamera.transform.LookAt(bounds.center + Vector3.up * 0.32f);

                    RenderTexture target = null;
                    Texture2D snapshot = null;
                    try
                    {
                        target = new RenderTexture(960, 720, 24, RenderTextureFormat.ARGB32)
                        {
                            name = "MOD_PrivateSandbagGroundCapture"
                        };
                        target.Create();
                        privateReviewCamera.targetTexture = target;
                        privateReviewCamera.Render();
                        RenderTexture.active = target;
                        snapshot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                        snapshot.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
                        snapshot.Apply();
                        var fileName = "private_sandbag_" + index.ToString("00") + "_ground.png";
                        File.WriteAllBytes(Path.Combine(ModDirectory, fileName), ImageConversion.EncodeToPNG(snapshot));
                        captured++;
                    }
                    finally
                    {
                        RenderTexture.active = previousTarget;
                        privateReviewCamera.targetTexture = originalTarget;
                        if (snapshot != null)
                            UnityEngine.Object.Destroy(snapshot);
                        if (target != null)
                            UnityEngine.Object.Destroy(target);
                    }
                }
                finally
                {
                    sandbag.gameObject.layer = originalLayer;
                }
            }
            log?.LogInfo("Sandbag ground QA saved " + captured + " close-range terrain-contact captures.");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Sandbag ground QA capture failed: " + ex.Message);
        }
        finally
        {
            RenderTexture.active = previousTarget;
            groundRenderer.gameObject.layer = originalGroundLayer;
            if (privateReviewCamera != null)
            {
                privateReviewCamera.targetTexture = originalTarget;
                privateReviewCamera.transform.position = originalPosition;
                privateReviewCamera.transform.rotation = originalRotation;
                privateReviewCamera.cullingMask = originalCullingMask;
            }
        }
    }

    private void OnEndFrameRendering()
    {
        if (!privateProbeRenderCapturePending || privateProbeRenderTarget == null)
            return;

        privateProbeRenderCapturePending = false;
        Texture2D snapshot = null;
        var previousTarget = RenderTexture.active;
        try
        {
            RenderTexture.active = privateProbeRenderTarget;
            snapshot = new Texture2D(privateProbeRenderTarget.width, privateProbeRenderTarget.height, TextureFormat.RGB24, false);
            snapshot.ReadPixels(new Rect(0f, 0f, privateProbeRenderTarget.width, privateProbeRenderTarget.height), 0, 0);
            snapshot.Apply();
            var path = Path.Combine(ModDirectory, "private_forest_probe.png");
            File.WriteAllBytes(path, ImageConversion.EncodeToPNG(snapshot));
            log?.LogInfo("Private in-engine forest probe screenshot saved: " + path);
        }
        catch (Exception ex)
        {
            log?.LogWarning("Private in-engine forest off-screen capture failed: " + ex.Message);
        }
        finally
        {
            RenderTexture.active = previousTarget;
            if (privateProbeCamera != null)
                privateProbeCamera.targetTexture = null;
            if (snapshot != null)
                UnityEngine.Object.Destroy(snapshot);
            if (privateProbeRenderTarget != null)
                UnityEngine.Object.Destroy(privateProbeRenderTarget);
            privateProbeRenderTarget = null;
        }
    }

    private void ProcessModdedCerberusUi()
    {
        // The Cerberus laptop lives in the menu/lobby flow, not in the
        // forest operation. Avoid a global component scan while players are
        // walking the map, where frame pacing matters most.
        if (mapRoot != null)
            return;
        if (Time.frameCount < moddedUiNextProbeFrame)
            return;
        moddedUiNextProbeFrame = Time.frameCount + ModdedUiProbeIntervalFrames;

        var laptopType = ResolveMissionLaptopType();
        if (laptopType == null)
        {
            LogModdedUiProbeDiagnostic("MissionLaptop type was not found in the loaded interop assemblies.", true);
            return;
        }

        var typedCandidates = FindMissionLaptopComponents(laptopType);
        var liveLaptopIds = new HashSet<int>();
        foreach (var candidate in typedCandidates)
        {
            if (candidate == null || candidate.gameObject == null)
                continue;
            var scene = candidate.gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded)
                continue;

            var instanceId = candidate.GetInstanceID();
            liveLaptopIds.Add(instanceId);
            moddedUiStates.TryGetValue(instanceId, out var state);
            LogModdedCerberusCandidate(candidate, state);

            var contentParent = ResolveModdedCerberusContentParent(candidate);
            var stateIsCurrent = state != null && state.LaptopObject == candidate.gameObject &&
                state.SceneHandle == scene.handle && state.Root != null &&
                state.ContentParent == contentParent && state.Root.transform.parent == contentParent;
            if (!stateIsCurrent && state != null)
            {
                DestroyModdedCerberusUiState(state, "owner or hierarchy changed");
                moddedUiStates.Remove(instanceId);
                state = null;
            }
            if (state == null && contentParent != null)
                BuildModdedCerberusUi(candidate, contentParent);
        }

        foreach (var instanceId in new List<int>(moddedUiStates.Keys))
        {
            if (liveLaptopIds.Contains(instanceId))
                continue;
            DestroyModdedCerberusUiState(moddedUiStates[instanceId], "MissionLaptop no longer loaded");
            moddedUiStates.Remove(instanceId);
            moddedUiCandidateDiagnostics.Remove(instanceId);
        }

        LogModdedUiProbeDiagnostic("MissionLaptop probe type=" + (laptopType.FullName ?? laptopType.Name) +
            ", matchingComponents=" + typedCandidates.Count + ", attachedPages=" + moddedUiStates.Count + ".",
            moddedUiStates.Count == 0);
    }

    private static Transform ResolveModdedCerberusContentParent(Component laptop)
    {
        if (laptop == null || laptop.gameObject == null)
            return null;
        var laptopType = laptop.GetType();
        var activeTab = ReadReflectedMember(laptopType, laptop, "ActiveOperationsTab") as GameObject;
        if (activeTab != null && activeTab.transform.parent != null)
            return activeTab.transform.parent;
        var canvasObject = ExtractGameObject(ReadReflectedMember(laptopType, laptop, "osCanvas"));
        if (canvasObject != null)
            return canvasObject.transform;
        var windowObject = ExtractGameObject(ReadReflectedMember(laptopType, laptop, "CerebusWindow"));
        return windowObject == null ? laptop.gameObject.transform : windowObject.transform;
    }

    private static List<Component> FindMissionLaptopComponents(Type laptopType)
    {
        var result = new List<Component>(4);
        if (laptopType == null)
            return result;
        try
        {
            // Do not call FindObjectsOfTypeAll<Component>() here. In the
            // current IL2CPP build that generic bridge can hand back a
            // MissionLaptop-typed proxy for an unrelated Component, which is
            // why the previous probe attached to EventSystem/Text/Casing
            // objects instead of the actual laptop. The Type overload asks
            // Unity for native MissionLaptop instances first.
            MethodInfo findAll = null;
            foreach (var method in typeof(Resources).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (method.Name == "FindObjectsOfTypeAll" && method.IsGenericMethodDefinition &&
                    method.GetGenericArguments().Length == 1 && method.GetParameters().Length == 0)
                {
                    findAll = method;
                    break;
                }
            }
            if (findAll == null)
                return result;
            var typedObjects = findAll.MakeGenericMethod(laptopType).Invoke(null, null) as IEnumerable;
            if (typedObjects == null)
                return result;
            foreach (var raw in typedObjects)
            {
                if (raw is Component component && !result.Contains(component))
                {
                    result.Add(component);
                    continue;
                }
                var gameObject = ExtractGameObject(raw);
                var typedComponent = GetExistingComponentByManagedType(gameObject, laptopType);
                if (typedComponent != null && !result.Contains(typedComponent))
                    result.Add(typedComponent);
            }
        }
        catch
        {
            // A game revision without the Type overload simply leaves the
            // list empty; the caller logs the unresolved probe state rather
            // than risking the old untyped scan.
        }
        return result;
    }

    private static Component GetExistingComponentByManagedType(GameObject gameObject, Type componentType)
    {
        if (gameObject == null || componentType == null)
            return null;
        MethodInfo getComponent = null;
        foreach (var method in typeof(GameObject).GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.Name == "GetComponent" && method.IsGenericMethodDefinition &&
                method.GetGenericArguments().Length == 1 && method.GetParameters().Length == 0)
            {
                getComponent = method;
                break;
            }
        }
        return getComponent?.MakeGenericMethod(componentType).Invoke(gameObject, null) as Component;
    }

    private static Type ResolveMissionLaptopType()
    {
        // Harmony's short-name lookup is not reliable for generated IL2CPP
        // proxies. Resolve both the observed global name and the documented
        // Il2Cpp namespace without AccessTools.TypeByName: that API enumerates
        // every generated assembly and produces a visible loading hitch plus
        // CoreModule TypeLoadException warnings on this game build.
        return ResolveLoadedTypeByExactName("MissionLaptop", "Il2Cpp.MissionLaptop");
    }

    private static Type ResolveLoadedTypeByExactName(params string[] typeNames)
    {
        if (typeNames == null || typeNames.Length == 0)
            return null;
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            foreach (var typeName in typeNames)
            {
                if (string.IsNullOrEmpty(typeName))
                    continue;
                try
                {
                    var resolved = assembly.GetType(typeName, throwOnError: false, ignoreCase: false);
                    if (resolved != null)
                        return resolved;
                }
                catch
                {
                    // A few Unity-generated assemblies reject exact type
                    // lookup while the domain is still warming up. Continue
                    // without enumerating their type tables.
                }
            }
        }
        return null;
    }

    private void LogModdedUiProbeDiagnostic(string message, bool warning)
    {
        if (string.Equals(moddedUiLastProbeDiagnostic, message, StringComparison.Ordinal))
            return;
        moddedUiLastProbeDiagnostic = message;
        if (warning)
            log?.LogWarning("Cerberus Modded Ops UI probe: " + message);
        else
            log?.LogInfo("Cerberus Modded Ops UI probe: " + message);
    }

    private void LogModdedCerberusCandidate(Component laptop, ModdedCerberusUiState state)
    {
        if (laptop == null || laptop.gameObject == null)
            return;
        var laptopType = laptop.GetType();
        var scene = laptop.gameObject.scene;
        var canvasObject = ExtractGameObject(ReadReflectedMember(laptopType, laptop, "osCanvas"));
        var windowObject = ExtractGameObject(ReadReflectedMember(laptopType, laptop, "CerebusWindow"));
        var raycaster = ReadReflectedMember(laptopType, laptop, "uiRaycaster") as Behaviour;
        var raycasterObject = ExtractGameObject(raycaster);
        var activeTab = ReadReflectedMember(laptopType, laptop, "ActiveOperationsTab") as GameObject;
        var page = state == null ? null : state.Root;
        var diagnostic = "id=" + laptop.GetInstanceID() +
            ", path=" + GetTransformHierarchyPath(laptop.transform) +
            ", scene=" + scene.name + "#" + scene.handle + ", loaded=" + scene.isLoaded +
            ", laptop=" + DescribeUiObjectActivity(laptop.gameObject) +
            ", osCanvas=" + DescribeUiObjectActivity(canvasObject) +
            ", CerebusWindow=" + DescribeUiObjectActivity(windowObject) +
            ", uiRaycaster=" + (raycaster == null ? "null" :
                "enabled=" + raycaster.enabled + ", owner=" + DescribeUiObjectActivity(raycasterObject)) +
            ", ActiveOperationsTab=" + DescribeUiObjectActivity(activeTab) +
            ", pageParent=" + (page == null || page.transform.parent == null
                ? "null" : GetTransformHierarchyPath(page.transform.parent)) +
            ", page=" + DescribeUiObjectActivity(page);
        var instanceId = laptop.GetInstanceID();
        if (moddedUiCandidateDiagnostics.TryGetValue(instanceId, out var previous) &&
            string.Equals(previous, diagnostic, StringComparison.Ordinal))
            return;
        moddedUiCandidateDiagnostics[instanceId] = diagnostic;
        log?.LogInfo("Cerberus MissionLaptop candidate: " + diagnostic + ".");
    }

    private static string DescribeUiObjectActivity(GameObject gameObject)
    {
        return gameObject == null
            ? "null"
            : "activeSelf=" + gameObject.activeSelf + ", activeInHierarchy=" + gameObject.activeInHierarchy +
              ", path=" + GetTransformHierarchyPath(gameObject.transform);
    }

    private void RemoveModdedCerberusUiForScene(int sceneHandle)
    {
        foreach (var instanceId in new List<int>(moddedUiStates.Keys))
        {
            var state = moddedUiStates[instanceId];
            if (state == null || state.SceneHandle != sceneHandle)
                continue;
            DestroyModdedCerberusUiState(state, "scene unloaded");
            moddedUiStates.Remove(instanceId);
            moddedUiCandidateDiagnostics.Remove(instanceId);
        }
    }

    private void DestroyModdedCerberusUiState(ModdedCerberusUiState state, string reason)
    {
        if (state == null)
            return;
        if (state.Tab != null && state.Tab.name == "MODDED_OPS_TAB")
            UnityEngine.Object.Destroy(state.Tab);
        if (state.Root != null)
            UnityEngine.Object.Destroy(state.Root);
        log?.LogInfo("Cerberus Modded Ops UI state removed: laptopId=" + state.LaptopInstanceId +
            ", sceneHandle=" + state.SceneHandle + ", reason=" + reason + ".");
    }

    private void BuildModdedCerberusUi(Component laptop, Transform parent)
    {
        if (laptop == null || laptop.gameObject == null || parent == null)
            return;
        ModdedCerberusUiState state = null;
        try
        {
            var laptopType = laptop.GetType();
            var canvasObject = ExtractGameObject(ReadReflectedMember(laptopType, laptop, "osCanvas"));
            var activeTab = ReadReflectedMember(laptopType, laptop, "ActiveOperationsTab") as GameObject;
            state = new ModdedCerberusUiState
            {
                LaptopInstanceId = laptop.GetInstanceID(),
                SceneHandle = laptop.gameObject.scene.handle,
                Laptop = laptop,
                LaptopObject = laptop.gameObject,
                ContentParent = parent
            };

            // Build the page before exposing any tab. Every page is a direct
            // child of the same content parent as its owning laptop's native
            // Active Operations page. The native-tab companion resolves only
            // this direct child; no global object-name lookup participates.
            state.Root = CreateUiObject(ModdedUiRootName, parent);
            SetFullStretch(state.Root.GetComponent<RectTransform>());
            var rootImage = state.Root.AddComponent<Image>();
            rootImage.color = new Color(0.015f, 0.022f, 0.028f, 0.985f);
            rootImage.raycastTarget = true;

            state.Home = CreateUiObject("MODDED_HOME", state.Root.transform);
            SetFullStretch(state.Home.GetComponent<RectTransform>());
            BuildModdedHomePage(state, state.Home.transform);

            state.Briefing = CreateUiObject("MODDED_BRIEFING", state.Root.transform);
            SetFullStretch(state.Briefing.GetComponent<RectTransform>());
            BuildModdedBriefingPage(state, state.Briefing.transform);
            state.Briefing.SetActive(false);
            state.Root.SetActive(false);

            state.TabButton = TryCloneNativeCerberusTabButton(state, laptopType, laptop);
            if (state.TabButton == null)
            {
                // Last-resort compatibility path. The installed native-tab
                // companion normally replaces this with a shipped DreamOS
                // PanelButton under the same MissionLaptop owner.
                state.TabButton = CreateUiButton(parent, "MODDED_OPS_TAB_BUTTON", "MODDED OPERATIONS",
                    new Vector2(0.68f, 0.86f), new Vector2(0.96f, 0.97f),
                    () => ShowModdedCerberusHome(state));
            }
            LogModdedUiProbeDiagnostic("attached to " + parent.name + "; osCanvas=" + (canvasObject != null) +
                ", nativeActiveTab=" + (activeTab != null) + ", nativePanelButton=" +
                (state.TabButton != null && state.TabButton.gameObject.name == "MODDED_OPS_TAB") +
                ", laptopId=" + state.LaptopInstanceId + ".", false);

            // Keep the official pages available after the modded tab is used.
            AddNativeTabHideListener(activeTab, state);
            AddNativeTabHideListener(
                ReadReflectedMember(laptopType, laptop, "SimulationOperationsTab") as GameObject, state);

            moddedUiStates[state.LaptopInstanceId] = state;
            log?.LogInfo("Cerberus Modded Ops UI attached: laptopId=" + state.LaptopInstanceId +
                ", owner=" + GetTransformHierarchyPath(laptop.transform) +
                ", pageParent=" + GetTransformHierarchyPath(parent) +
                ", Ukraine Forest PvP/PvE with day/night mission briefing.");
        }
        catch (Exception ex)
        {
            log?.LogWarning("Cerberus Modded Ops UI could not be attached: " + ex.GetType().Name + ": " + ex.Message);
            DestroyModdedCerberusUiState(state, "construction failed");
        }
    }

    private Button TryCloneNativeCerberusTabButton(ModdedCerberusUiState state, Type laptopType, Component laptop)
    {
        try
        {
            var manager = ReadReflectedMember(laptopType, laptop, "cerberusWindowPanelManager");
            if (manager == null)
            {
                log?.LogWarning("Native Cerberus PanelButton clone skipped: cerberusWindowPanelManager was null.");
                return null;
            }
            var managerType = manager.GetType();
            var panelList = ReadReflectedMember(managerType, manager, "panels");
            var panels = ReadReflectedListItems(panelList);
            if (panels.Count == 0)
            {
                log?.LogWarning("Native Cerberus PanelButton clone skipped: WindowPanelManager.panels was empty or could not be read (type=" +
                    (panelList == null ? "null" : panelList.GetType().FullName) + ").");
                return null;
            }
            var managerObject = ExtractGameObject(manager);
            log?.LogInfo("Cerberus native panel list discovered: count=" + panels.Count + ", manager=" +
                (managerObject == null ? manager.GetType().Name : managerObject.name) + ".");
            var panelButtonType = ResolveLoadedTypeByExactName("Michsky.DreamOS.PanelButton");
            var panelItemType = ResolveLoadedTypeByExactName(
                "Michsky.DreamOS.WindowPanelManager/PanelItem",
                "Michsky.DreamOS.WindowPanelManager+PanelItem");
            GameObject activeOperationsButton = null;
            var panelButtonCandidates = new List<GameObject>(panels.Count);
            foreach (var panel in panels)
            {
                if (panel == null)
                    continue;
                var panelType = panelItemType ?? panel.GetType();
                var nativeButtonObject = ExtractGameObject(ReadReflectedMember(panelType, panel, "panelButton"));
                log?.LogInfo("Cerberus native panel probe: valueType=" + panel.GetType().FullName +
                    ", contractType=" + panelType.FullName + ", buttonResolved=" + (nativeButtonObject != null) + ".");
                if (nativeButtonObject == null || nativeButtonObject.transform.parent == null)
                    continue;
                var panelName = Convert.ToString(ReadReflectedMember(panelType, panel, "panelName"));
                log?.LogInfo("Cerberus native panel item: name='" + panelName + "', button='" + nativeButtonObject.name +
                    "', parent='" + nativeButtonObject.transform.parent.name + "'.");
                panelButtonCandidates.Add(nativeButtonObject);
                if (panelName.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    panelName.IndexOf("simulation", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    nativeButtonObject.name.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    nativeButtonObject.name.IndexOf("simulation", StringComparison.OrdinalIgnoreCase) >= 0)
                    AddNativeTabHideListener(nativeButtonObject, state);
                if (activeOperationsButton == null &&
                    (panelName.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     nativeButtonObject.name.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0))
                    activeOperationsButton = nativeButtonObject;
            }

            // Prefer the official Active Operations tab as the visual template;
            // this keeps the typography, selected-state animation, and sizing
            // identical to the shipped Cerberus strip. If a game revision
            // changes the panel labels, the first native panel remains a safe
            // style-compatible fallback.
            foreach (var nativeButtonObject in panelButtonCandidates)
            {
                if (nativeButtonObject == null || nativeButtonObject.transform.parent == null)
                    continue;
                var isActiveTemplate = nativeButtonObject == activeOperationsButton;
                if (!isActiveTemplate && activeOperationsButton != null)
                    continue;
                var clone = UnityEngine.Object.Instantiate(nativeButtonObject, nativeButtonObject.transform.parent);
                if (clone == null)
                    continue;
                clone.name = "MODDED_OPS_TAB";
                clone.SetActive(true);
                foreach (var label in clone.GetComponentsInChildren<TMP_Text>(true))
                    label.text = "MODDED OPERATIONS";

                var nativePanelButton = panelButtonType == null
                    ? null
                    : GetExistingComponentByManagedType(clone, panelButtonType);
                if (nativePanelButton != null)
                {
                    TryWriteReflectedMember(nativePanelButton.GetType(), nativePanelButton, "buttonText", "MODDED OPERATIONS");
                    TryWriteReflectedMember(nativePanelButton.GetType(), nativePanelButton, "useLocalization", false);
                    TryWriteReflectedMember(nativePanelButton.GetType(), nativePanelButton, "useCustomText", true);
                    var onClick = ReadReflectedMember(nativePanelButton.GetType(), nativePanelButton, "onClick") as UnityEvent;
                    onClick?.RemoveAllListeners();
                    onClick?.AddListener(ToUnityAction(() => ShowModdedCerberusHome(state)));
                }
                // PanelButton's serialized targetButton can be a referenced
                // component rather than a child of the cloned GameObject.
                // Prefer that official hit target and only fall back to a
                // child search for older DreamOS prefabs.
                var targetButton = nativePanelButton == null
                    ? null
                    : ReadReflectedMember(nativePanelButton.GetType(), nativePanelButton, "targetButton") as Button;
                if (targetButton == null)
                    targetButton = clone.GetComponentInChildren<Button>(true);
                if (targetButton == null)
                {
                    UnityEngine.Object.Destroy(clone);
                    continue;
                }
                targetButton.onClick.RemoveAllListeners();
                targetButton.onClick.AddListener(ToUnityAction(() => ShowModdedCerberusHome(state)));
                targetButton.interactable = true;
                if (nativePanelButton != null)
                {
                    TryWriteReflectedMember(nativePanelButton.GetType(), nativePanelButton, "isInteractable", true);
                    TryInvokeReflectedMethod(nativePanelButton.GetType(), nativePanelButton, "UpdateUI");
                }
                if (activeOperationsButton != null && activeOperationsButton.transform.parent == clone.transform.parent)
                    clone.transform.SetSiblingIndex(activeOperationsButton.transform.GetSiblingIndex());
                state.Tab = clone;
                log?.LogInfo("Cerberus Modded Ops cloned native DreamOS PanelButton for laptopId=" +
                    state.LaptopInstanceId + " and inserted immediately before Active Operations.");
                return targetButton;
            }
        }
        catch (Exception ex)
        {
            log?.LogWarning("Native Cerberus PanelButton clone failed: " + ex.GetType().Name + ": " + ex.Message);
        }
        return null;
    }

    private static List<object> ReadReflectedListItems(object list)
    {
        var result = new List<object>();
        if (list == null)
            return result;

        // Il2CppSystem.Collections.Generic.List<T> is not guaranteed to
        // implement System.Collections.IEnumerable through the generated
        // proxy, so do not rely on an `as IEnumerable` cast here.
        try
        {
            if (list is IEnumerable enumerable)
            {
                foreach (var item in enumerable)
                    if (item != null)
                        result.Add(item);
                if (result.Count > 0)
                    return result;
            }
        }
        catch
        {
            // Fall through to the reflected Count/indexer path below. Some
            // IL2CPP proxies expose IEnumerable but throw from GetEnumerator.
        }

        try
        {
            var listType = list.GetType();
            var countValue = ReadReflectedMember(listType, list, "Count");
            if (!(countValue is int count) || count <= 0)
                return result;

            var indexer = listType.GetProperty("Item", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var getter = indexer?.GetGetMethod(true) ?? AccessTools.Method(listType, "get_Item", new[] { typeof(int) });
            if (getter == null)
                return result;

            for (var index = 0; index < count; index++)
            {
                var item = getter.Invoke(list, new object[] { index });
                if (item != null)
                    result.Add(item);
            }
        }
        catch
        {
            // The caller reports the empty-list contract failure and keeps
            // the documented raw-button fallback for an incompatible build.
        }
        return result;
    }

    private void BuildModdedHomePage(ModdedCerberusUiState state, Transform parent)
    {
        CreateUiText(parent, "MODDED_HEADER", "MODDED OPERATIONS", 28f, Color.white,
            new Vector2(0.06f, 0.84f), new Vector2(0.94f, 0.97f), TextAlignmentOptions.Left);
        CreateUiText(parent, "MODDED_SUBHEADER", "UKRAINE FOREST // SELECT OPERATION", 13f,
            new Color(0.62f, 0.75f, 0.82f, 1f), new Vector2(0.06f, 0.77f), new Vector2(0.94f, 0.85f),
            TextAlignmentOptions.Left);
        state.PvpButton = CreateUiButton(parent, "UKRAINE_FOREST_PVP", "UKRAINE FOREST PVP",
            new Vector2(0.08f, 0.48f), new Vector2(0.48f, 0.69f),
            () => ShowModdedBriefing(state, false));
        state.PveButton = CreateUiButton(parent, "UKRAINE_FOREST_PVE", "UKRAINE FOREST PVE",
            new Vector2(0.52f, 0.48f), new Vector2(0.92f, 0.69f),
            () => ShowModdedBriefing(state, true));
        var note = CreateUiText(parent, "MODDED_NOTE",
            "Both variants are included in this Modded Operations page. Each player must have the same forest mod installed for a networked operation.",
            12f, new Color(0.64f, 0.69f, 0.72f, 1f), new Vector2(0.08f, 0.2f), new Vector2(0.92f, 0.39f),
            TextAlignmentOptions.Center);
        note.enableWordWrapping = true;
    }

    private void BuildModdedBriefingPage(ModdedCerberusUiState state, Transform parent)
    {
        CreateUiText(parent, "MODDED_BRIEFING_HEADER", "SITUATION REPORT", 24f, Color.white,
            new Vector2(0.05f, 0.89f), new Vector2(0.95f, 0.98f), TextAlignmentOptions.Left);
        state.VariantText = CreateUiText(parent, "MODDED_VARIANT", "UKRAINE FOREST PVP",
            16f, new Color(0.72f, 0.88f, 0.94f, 1f), new Vector2(0.05f, 0.82f), new Vector2(0.55f, 0.9f),
            TextAlignmentOptions.Left);
        var previewObject = CreateUiObject("MODDED_PREVIEW", parent);
        SetAnchoredRect(previewObject.GetComponent<RectTransform>(), new Vector2(0.05f, 0.43f), new Vector2(0.43f, 0.80f), Vector2.zero, Vector2.zero);
        state.PreviewImage = previewObject.AddComponent<Image>();
        state.PreviewImage.color = new Color(0.10f, 0.16f, 0.12f, 1f);
        LoadModdedPreviewImage();
        if (moddedUiPreviewSprite != null)
            state.PreviewImage.sprite = moddedUiPreviewSprite;
        state.BriefingText = CreateUiText(parent, "MODDED_SITREP", string.Empty, 13f,
            new Color(0.86f, 0.9f, 0.91f, 1f), new Vector2(0.47f, 0.45f), new Vector2(0.95f, 0.80f),
            TextAlignmentOptions.TopLeft);
        state.BriefingText.enableWordWrapping = true;
        CreateUiText(parent, "MODDED_TIME_LABEL", "MAP TIME", 12f,
            new Color(0.62f, 0.75f, 0.82f, 1f), new Vector2(0.05f, 0.32f), new Vector2(0.30f, 0.40f),
            TextAlignmentOptions.Left);
        state.DayButton = CreateUiButton(parent, "MODDED_DAY", "DAY 1100",
            new Vector2(0.05f, 0.22f), new Vector2(0.27f, 0.32f),
            () => SetModdedMissionTime(state, false));
        state.NightButton = CreateUiButton(parent, "MODDED_NIGHT", "NIGHT 0200",
            new Vector2(0.29f, 0.22f), new Vector2(0.51f, 0.32f),
            () => SetModdedMissionTime(state, true));
        state.LaunchButton = CreateUiButton(parent, "MODDED_LAUNCH", "START OPERATION",
            new Vector2(0.64f, 0.22f), new Vector2(0.95f, 0.32f),
            () => LaunchModdedOperation(state));
        state.BackButton = CreateUiButton(parent, "MODDED_BACK", "BACK",
            new Vector2(0.05f, 0.08f), new Vector2(0.22f, 0.17f),
            () => ShowModdedCerberusHome(state));
        state.StatusText = CreateUiText(parent, "MODDED_STATUS", string.Empty, 11f,
            new Color(0.95f, 0.76f, 0.45f, 1f), new Vector2(0.25f, 0.08f), new Vector2(0.95f, 0.17f),
            TextAlignmentOptions.Left);
    }

    private void AddNativeTabHideListener(GameObject tab, ModdedCerberusUiState state)
    {
        if (tab == null || state == null)
            return;
        var button = tab.GetComponentInChildren<Button>(true);
        button?.onClick.AddListener(ToUnityAction(() => HideModdedCerberusUi(state)));
    }

    private static bool IsModdedCerberusUiStateUsable(ModdedCerberusUiState state)
    {
        return state != null && state.Laptop != null && state.LaptopObject != null &&
            state.ContentParent != null && state.Root != null &&
            state.Root.transform.parent == state.ContentParent;
    }

    private void ShowModdedCerberusHome(ModdedCerberusUiState state)
    {
        if (!IsModdedCerberusUiStateUsable(state))
            return;
        state.Root.SetActive(true);
        state.Home?.SetActive(true);
        state.Briefing?.SetActive(false);
        SetNativeCerberusListsActive(state, false);
        log?.LogInfo("Cerberus Modded Ops home opened: laptopId=" + state.LaptopInstanceId +
            ", frame=" + Time.frameCount + ", pageActiveSelf=" + state.Root.activeSelf +
            ", pageActiveInHierarchy=" + state.Root.activeInHierarchy + ".");
    }

    private void ShowModdedBriefing(ModdedCerberusUiState state, bool pve)
    {
        if (!IsModdedCerberusUiStateUsable(state))
            return;
        state.Pve = pve;
        state.Night = false;
        state.Root.SetActive(true);
        state.Home?.SetActive(false);
        state.Briefing?.SetActive(true);
        SetNativeCerberusListsActive(state, false);
        if (state.VariantText != null)
            state.VariantText.text = pve ? "UKRAINE FOREST PVE" : "UKRAINE FOREST PVP";
        if (state.BriefingText != null)
        {
            state.BriefingText.text = pve
                ? "SITREP // Forest pursuit\n\nOperators deploy together on the southern edge of a dense Ukrainian forest. Ten to fifteen hostile contacts are seeded in playable northern pockets, then search south in small groups. Hold the team together, clear the forest, and reach the extraction route.\n\nAll players use one cooperative team. Enemy navigation is bounded to the bullet-blocking playable volume."
                : "SITREP // Forest contact\n\nTwo teams enter opposite sides of the Ukrainian forest. Grounded team markers are distributed through the playable area for a fair PvP fight, with no Office-map trigger or fallback spawn. Use the terrain, tree lines, and dirt lanes to break contact.\n\nAll players must run the same mod build for synchronized operation metadata and map geometry.";
        }
        SetModdedMissionTime(state, false);
        if (state.StatusText != null)
            state.StatusText.text = "Select a time of day, then start the operation.";
    }

    private static void SetModdedMissionTime(ModdedCerberusUiState state, bool night)
    {
        if (!IsModdedCerberusUiStateUsable(state))
            return;
        state.Night = night;
        if (state.DayButton != null)
            SetUiButtonTint(state.DayButton, !night);
        if (state.NightButton != null)
            SetUiButtonTint(state.NightButton, night);
        if (state.StatusText != null)
            state.StatusText.text = night ? "NIGHT 0200 selected." : "DAY 1100 selected.";
    }

    private static void HideModdedCerberusUi(ModdedCerberusUiState state)
    {
        if (!IsModdedCerberusUiStateUsable(state))
            return;
        state.Root.SetActive(false);
        SetNativeCerberusListsActive(state, true);
    }

    private static void SetNativeCerberusListsActive(ModdedCerberusUiState state, bool active)
    {
        if (state == null || state.Laptop == null)
            return;
        var type = state.Laptop.GetType();
        SetLaptopMemberActive(type, state.Laptop, "ActiveOperationsList", active);
        SetLaptopMemberActive(type, state.Laptop, "SimulationOperationList", active);
        if (active)
        {
            SetLaptopMemberActive(type, state.Laptop, "TargetPackageParent", true);
            SetLaptopMemberActive(type, state.Laptop, "opBoardParent", true);
        }
    }

    private static void SetLaptopMemberActive(Type type, object owner, string memberName, bool active)
    {
        var gameObject = ExtractGameObject(ReadReflectedMember(type, owner, memberName));
        if (gameObject != null)
            gameObject.SetActive(active);
    }

    private void LaunchModdedOperation(ModdedCerberusUiState state)
    {
        if (!IsModdedCerberusUiStateUsable(state))
            return;
        moddedOperationPve = state.Pve;
        moddedOperationTimeHours = state.Night ? 2f : ForestTimeOfDayHours;
        moddedOperationPending = true;
        moddedOperationRequestFrame = Time.frameCount;
        if (state.StatusText != null)
            state.StatusText.text = "Preparing " + (moddedOperationPve ? "PVE" : "PVP") + " forest operation...";

        try
        {
            var operationsType = AccessTools.TypeByName("OperationsManager");
            var singleton = operationsType == null ? null : ReadReflectedMember(operationsType, null, "singleton");
            if (operationsType == null || singleton == null)
            {
                if (state.StatusText != null)
                    state.StatusText.text = "OperationsManager is not ready. Open the laptop after the lobby has initialized.";
                return;
            }

            var modeType = AccessTools.TypeByName("OperationsManager+GameMode") ??
                           AccessTools.TypeByName("OperationsManager/GameMode");
            if (modeType == null)
                throw new TypeLoadException("OperationsManager.GameMode");
            var modeName = moddedOperationPve ? "StandardPVE" : "StandardPVP";
            var modeValue = Enum.Parse(modeType, modeName, ignoreCase: true);
            var hostSceneName = GetModdedForestHostSceneName(moddedOperationPve);
            PrepareNativeModdedOperationLaunch(operationsType, singleton, modeValue, hostSceneName);
            var start = AccessTools.Method(operationsType, "DebugStartOperation", new[]
            {
                typeof(string), typeof(string), modeType
            });
            if (start == null)
                throw new MissingMethodException("OperationsManager.DebugStartOperation");
            start.Invoke(singleton, new object[]
            {
                hostSceneName,
                string.Empty,
                modeValue
            });
            if (state.StatusText != null)
                state.StatusText.text = "Operation sent. Waiting for the forest scene to load...";
            log?.LogInfo("Cerberus Modded Ops launched " + (moddedOperationPve ? "Ukraine Forest PvE" : "Ukraine Forest PvP") +
                         " at " + (state.Night ? "0200" : "1100") + " from laptopId=" +
                         state.LaptopInstanceId + ".");
        }
        catch (Exception ex)
        {
            if (state.StatusText != null)
                state.StatusText.text = "Operation launch failed: " + ex.GetType().Name;
            log?.LogWarning("Cerberus Modded Ops launch failed: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static string GetModdedForestHostSceneName(bool pve)
    {
        return pve ? ModdedForestPveSceneName : ModdedForestSceneName;
    }

    private void PrepareNativeModdedOperationLaunch(Type operationsType, object singleton, object modeValue,
        string hostSceneName)
    {
        // DebugStartOperation is OPERATOR's only native custom-operation entry
        // point which transports the selected GameMode to the server. The
        // six-argument StartOperation route omits that mode and enters the
        // ordinary lobby-readiness barrier, where an offline custom PVE launch
        // waits forever for other players. Keep all writes on this mod-owned
        // callback; official vanilla operation buttons remain untouched.
        TryWriteReflectedMember(operationsType, singleton, "currentScene", hostSceneName);
        TryWriteReflectedMember(operationsType, singleton, "InfiltrationName", string.Empty);
        TryWriteReflectedMember(operationsType, singleton, "activeAchievementName", ModdedForestOperationMapId);
        TryWriteReflectedMember(operationsType, singleton, "CurrentGameMode", modeValue);
        TryWriteReflectedMember(operationsType, singleton, "NetworkCurrentGameMode", modeValue);
    }

    private void LoadModdedPreviewImage()
    {
        if (moddedUiPreviewSprite != null)
            return;
        var path = Path.Combine(ModDirectory, "ukraine_forest_preview.png");
        if (!File.Exists(path))
            return;
        try
        {
            var bytes = File.ReadAllBytes(path);
            moddedUiPreviewTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true)
            {
                name = "MOD_UkrainianForest_Preview"
            };
            if (!ImageConversion.LoadImage(moddedUiPreviewTexture, bytes, markNonReadable: false))
                return;
            moddedUiPreviewTexture.wrapMode = TextureWrapMode.Clamp;
            moddedUiPreviewSprite = Sprite.Create(moddedUiPreviewTexture,
                new Rect(0f, 0f, moddedUiPreviewTexture.width, moddedUiPreviewTexture.height),
                new Vector2(0.5f, 0.5f), 100f);
        }
        catch (Exception ex)
        {
            log?.LogWarning("Forest Cerberus preview image could not be loaded: " + ex.Message);
        }
    }

    private static GameObject CreateUiObject(string name, Transform parent)
    {
        var gameObject = new GameObject(name);
        gameObject.AddComponent<RectTransform>();
        gameObject.transform.SetParent(parent, false);
        return gameObject;
    }

    private static void SetFullStretch(RectTransform rect)
    {
        if (rect == null)
            return;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private static void SetAnchoredRect(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
    {
        if (rect == null)
            return;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        rect.localScale = Vector3.one;
    }

    private static TextMeshProUGUI CreateUiText(Transform parent, string name, string text, float size, Color color,
        Vector2 min, Vector2 max, TextAlignmentOptions alignment)
    {
        var gameObject = CreateUiObject(name, parent);
        SetAnchoredRect(gameObject.GetComponent<RectTransform>(), min, max, Vector2.zero, Vector2.zero);
        var label = gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        label.enableWordWrapping = true;
        if (TMP_Settings.defaultFontAsset != null)
            label.font = TMP_Settings.defaultFontAsset;
        return label;
    }

    private static Button CreateUiButton(Transform parent, string name, string text, Vector2 min, Vector2 max, Action action)
    {
        var gameObject = CreateUiObject(name, parent);
        SetAnchoredRect(gameObject.GetComponent<RectTransform>(), min, max, Vector2.zero, Vector2.zero);
        var image = gameObject.AddComponent<Image>();
        image.color = new Color(0.10f, 0.22f, 0.27f, 1f);
        var button = gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(ToUnityAction(action));
        var label = CreateUiText(gameObject.transform, "LABEL", text, 12f, Color.white,
            Vector2.zero, Vector2.one, TextAlignmentOptions.Center);
        label.enableWordWrapping = false;
        return button;
    }

    private static UnityAction ToUnityAction(Action action)
    {
        return DelegateSupport.ConvertDelegate<UnityAction>(action);
    }

    private static void SetUiButtonTint(Button button, bool selected)
    {
        if (button == null)
            return;
        var image = button.targetGraphic as Image;
        if (image != null)
            image.color = selected ? new Color(0.16f, 0.46f, 0.34f, 1f) : new Color(0.10f, 0.22f, 0.27f, 1f);
    }

    private bool ShouldUseForestForCurrentOperation()
    {
        if (forcedSceneIndex >= 0)
            return true;
        if (moddedOperationPending)
            return true;
        var operationsType = AccessTools.TypeByName("OperationsManager");
        var singleton = operationsType == null ? null : ReadReflectedMember(operationsType, null, "singleton");
        if (singleton == null || operationsType == null)
            return false;
        foreach (var memberName in new[] { "operationMapID", "currentScene", "InfiltrationName", "activeAchievementName" })
        {
            var value = ReadReflectedMember(operationsType, singleton, memberName);
            if (value != null && value.ToString().IndexOf("UKRAINE_FOREST", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        var info = ReadReflectedMember(operationsType, singleton, "currentOpInfo");
        return info != null && info.ToString().IndexOf("Ukraine Forest", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void ObserveActiveScene()
    {
        var active = SceneManager.GetActiveScene();
        if (!active.IsValid())
            return;
        if (active.handle != lastObservedSceneHandle)
        {
            lastObservedSceneHandle = active.handle;
            lastObservedSceneName = active.name;
            log?.LogInfo($"Active scene observed: name={active.name}, index={active.buildIndex}, loaded={active.isLoaded}, handle={active.handle}.");
        }
        var template = FindLoadedTemplateScene();
        if (!applied && !mapLoadInProgress && template.IsValid() && ShouldUseForestForCurrentOperation())
        {
            QueueMapApply(template);
        }
    }

    private void QueueMapApply(Scene scene)
    {
        if (mapApplyQueued || applied || mapLoadInProgress || !scene.IsValid() || !scene.isLoaded)
            return;
        if (scene.handle == mapLoadFailedSceneHandle)
            return;

        if (forcedSceneIndex >= 0)
        {
            log?.LogInfo("Private force-scene test detected; applying the isolated visual probe immediately.");
            ApplyMap(scene);
            return;
        }

        if (!ShouldUseForestForCurrentOperation())
            return;

        queuedMapDestinationScene = scene;
        mapApplyQueued = true;
        mapApplyQueuedAtFrame = Time.frameCount;
        log?.LogInfo($"Loaded PVP Office detected; queuing Ukrainian forest map after {MapApplyDelayFrames} rendered frames.");
    }

    private void ProcessQueuedMapApply()
    {
        if (!mapApplyQueued)
            return;
        if (Time.frameCount - mapApplyQueuedAtFrame < MapApplyDelayFrames)
            return;

        var scene = queuedMapDestinationScene;
        mapApplyQueued = false;
        queuedMapDestinationScene = default;
        mapApplyQueuedAtFrame = -1;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            log?.LogWarning("Queued Ukrainian forest map load was discarded because PVP Office unloaded before activation completed.");
            return;
        }
        if (scene.handle == mapLoadFailedSceneHandle)
            return;

        log?.LogInfo("PVP Office activation settled; beginning Ukrainian forest bundle load.");
        ApplyMap(scene);
    }

    private Scene FindLoadedTemplateScene()
    {
        var count = SceneManager.sceneCount;
        var entries = new List<string>(count);
        Scene match = default;
        for (var i = 0; i < count; i++)
        {
            try
            {
                var scene = SceneManager.GetSceneAt(i);
                entries.Add($"{scene.handle}:{scene.name}:{scene.buildIndex}:{scene.isLoaded}");
                if (!scene.IsValid() || !scene.isLoaded)
                    continue;
                if (IsForestTemplateScene(scene))
                    match = scene;
            }
            catch (Exception ex)
            {
                log?.LogWarning("Loaded-scene enumeration warning: " + ex.Message);
            }
        }
        var signature = string.Join("|", entries);
        if (!string.Equals(signature, lastLoadedSceneSignature, StringComparison.Ordinal))
        {
            lastLoadedSceneSignature = signature;
            log?.LogInfo("Loaded scene set: " + (entries.Count == 0 ? "<none>" : string.Join("; ", entries)));
        }
        return match;
    }

    private void TransferSpawns(Scene scene, Transform map, bool logResult = true)
    {
        Physics.SyncTransforms();
        var team1 = TransferTeamSpawns(scene, map, "Team 1 Spawns", "Team1");
        var team2 = TransferTeamSpawns(scene, map, "Team 2 Spawns", "Team2");
        var ffa = TransferFfaSpawns(scene, map);
        if (logResult)
            log?.LogInfo($"Grounded spawn remap: team1={team1}/10, team2={team2}/10, ffa={ffa}/{OfficeFfaSpawnCount}.");
    }

    private static int TransferTeamSpawns(Scene scene, Transform map, string templateRootName, string prefix)
    {
        var template = FindTransform(scene, templateRootName);
        if (template == null) return 0;
        var destinations = new List<Transform>(10);
        foreach (var child in template.GetComponentsInChildren<Transform>(true))
            if (child.parent == template && child.name.StartsWith("Spawn Point", StringComparison.OrdinalIgnoreCase)) destinations.Add(child);
        destinations.Sort((a, b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
        var moved = 0;
        for (var i = 0; i < destinations.Count && i < 10; i++)
        {
            var marker = FindMarker(map, prefix + (i < 5 ? "_Spawn_" : "_Backup_Spawn_") + (i % 5).ToString("00"));
            if (marker == null)
                continue;
            destinations[i].SetPositionAndRotation(GetGroundedSpawnPosition(map, marker), marker.rotation);
            moved++;
        }
        return moved;
    }

    private static int TransferFfaSpawns(Scene scene, Transform map)
    {
        var template = FindTransform(scene, "FFA GAME MODE");
        if (template == null) return 0;
        var destinations = new List<Transform>(26);
        foreach (var child in template.GetComponentsInChildren<Transform>(true))
        {
            if (child.parent != template || GetFfaSpawnIndex(child.name) < 0)
                continue;
            destinations.Add(child);
        }
        destinations.Sort((a, b) => GetFfaSpawnIndex(a.name).CompareTo(GetFfaSpawnIndex(b.name)));
        var moved = 0;
        foreach (var destination in destinations)
        {
            var marker = FindMarker(map, "FFA_Spawn_" + GetFfaSpawnIndex(destination.name).ToString("00"));
            if (marker == null)
                continue;
            destination.SetPositionAndRotation(GetGroundedSpawnPosition(map, marker), marker.rotation);
            moved++;
        }
        return moved;
    }

    private static int GetFfaSpawnIndex(string name)
    {
        if (string.Equals(name, "spawn", StringComparison.OrdinalIgnoreCase))
            return 0;
        const string prefix = "spawn_";
        if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            !int.TryParse(name.Substring(prefix.Length), out var index) || index < 0 || index > 25)
            return -1;
        return index;
    }

    private static Transform FindMarker(Transform map, string markerName)
    {
        if (map == null)
            return null;
        if (map.name.Equals(markerName, StringComparison.OrdinalIgnoreCase))
            return map;
        foreach (var child in map.GetComponentsInChildren<Transform>(true))
            if (child.name.Equals(markerName, StringComparison.OrdinalIgnoreCase))
                return child;
        return null;
    }

    private void ProcessPreMapSpawnSafety()
    {
        if (IsFrameworkOwnedStandaloneGeneration())
            return;
        // The primary fix is to move the Office's source marker transforms
        // before OPERATOR creates the player. This second, short-lived guard
        // covers the observed direct-network-root path that bypasses
        // MovePlayerToSpawn entirely. It is active only while the real forest
        // terrain has not yet been instantiated.
        if (mapRoot != null || Time.frameCount < preMapSpawnSafetyNextFrame)
            return;

        var template = FindLoadedTemplateScene();
        if (!IsForestTemplateScene(template))
            return;
        if (!ShouldUseForestForCurrentOperation())
            return;

        PrimeOfficeSpawnAnchorsBeforeMapLoad(template);
        preMapSpawnSafetyNextFrame = Time.frameCount + 5;
        GetPreMapFfaSpawnPose(PreMapFallbackFfaSpawnIndex, out var target, out var rotation);
        var localPlayers = GetGameManagerLocalPlayers();
        foreach (var localPlayer in localPlayers)
        {
            if (localPlayer == null || !localPlayer.activeInHierarchy)
                continue;
            var current = localPlayer.transform.position;
            if (Mathf.Abs(current.y - target.y) <= 8f)
                continue;

            try
            {
                localPlayer.transform.SetPositionAndRotation(target, rotation);
                ClearPlayerFallVelocity(localPlayer.transform);
                Physics.SyncTransforms();
                var smoothSyncTeleports = NotifySmoothSyncOwnedTeleport(localPlayer.transform);
                if (++preMapSkyRootRedirectCount <= 4)
                {
                    log?.LogInfo(
                        "Pre-map sky-spawn guard moved local root from=" + current +
                        ", to=" + target +
                        ", smoothSyncTeleports=" + smoothSyncTeleports + ".");
                }
            }
            catch (Exception ex)
            {
                log?.LogWarning("Pre-map sky-spawn guard could not move the local root: " + ex.Message);
            }
        }
    }

    private static Vector3 GetGroundedSpawnPosition(Transform map, Transform marker)
    {
        if (map == null || marker == null)
            return marker == null ? Vector3.zero : marker.position;
        var terrain = map.Find("NATIVE_Ground_HillyTerrain");
        var unityTerrain = terrain == null ? null : terrain.GetComponent<Terrain>();
        if (unityTerrain != null && unityTerrain.terrainData != null)
        {
            // Terrain.SampleHeight is available as soon as TerrainData is
            // assigned, before the physics scene has necessarily published a
            // TerrainCollider. This closes the old first-spawn race that could
            // leave a player at an Office Y=100 marker in the sky.
            var markerPosition = marker.position;
            var sampledY = unityTerrain.SampleHeight(markerPosition) + unityTerrain.transform.position.y;
            return new Vector3(markerPosition.x, sampledY + 0.03f, markerPosition.z);
        }
        var terrainCollider = terrain == null ? null : terrain.GetComponent<Collider>();
        if (terrainCollider == null)
            return marker.position;

        var rayOrigin = marker.position + Vector3.up * 12f;
        foreach (var hit in Physics.RaycastAll(rayOrigin, Vector3.down, 28f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == terrainCollider)
                return hit.point + Vector3.up * 0.03f;
        }
        // The baked marker itself is already sampled from the exact terrain
        // height. Falling back preserves a grounded spawn even if Unity has not
        // yet published the new MeshCollider to the physics scene this frame.
        return marker.position;
    }

    private static bool HasReadyStandaloneTerrain(Transform map)
    {
        if (map == null)
            return false;
        var terrainRoot = map.Find("NATIVE_Ground_HillyTerrain");
        var terrain = terrainRoot == null ? null : terrainRoot.GetComponent<Terrain>();
        var collider = terrainRoot == null ? null : terrainRoot.GetComponent<TerrainCollider>();
        return terrain != null && collider != null && terrain.terrainData != null &&
            collider.terrainData == terrain.terrainData;
    }

    private void RewritePlayerSpawnPosition(ref Vector3 position, ref Quaternion rotation)
    {
        if (IsFrameworkOwnedStandaloneGeneration())
            return;
        if (!applied || mapRoot == null || !mapDestinationScene.IsValid() || !mapDestinationScene.isLoaded)
        {
            // Before the bundle exists, the original Office's spawn vectors are
            // still Y=100 unless the scene-level anchor prime won the exact
            // race. Intercept this final move too, so a network spawn can
            // never deliberately target the sky during that load window.
            if (ShouldUseForestForCurrentOperation() && position.y > 32f)
            {
                var template = FindLoadedTemplateScene();
                if (IsForestTemplateScene(template))
                {
                    PrimeOfficeSpawnAnchorsBeforeMapLoad(template);
                    GetPreMapFfaSpawnPose(PreMapFallbackFfaSpawnIndex, out position, out rotation);
                    if (++preMapSkyRootRedirectCount <= 4)
                    {
                        log?.LogInfo(
                            "Pre-map MovePlayerToSpawn redirect replaced Office100 with=" + position +
                            ".");
                    }
                }
            }
            return;
        }
        var map = mapRoot.transform;
        var candidates = CollectForestSpawnMarkers(map);
        if (candidates.Count == 0)
            return;

        // PVP Office's original scene markers all sit at Y=100. If a late
        // game-mode refresh passes one of those untouched vectors, prefer the
        // matching team-side marker in the forest. For an already-remapped
        // vector, retain its nearest forest marker instead.
        var sourceWasOfficeSkyMarker = position.y > 32f;
        Transform chosen = null;
        if (IsPveModeEnabled())
        {
            // PvE keeps every operator in the south clearing.  This gives the
            // native enemy AI one coherent player team and prevents a second
            // client from being assigned to a distant PvP side marker.
            chosen = FindMarker(map, "Team1_Spawn_00");
        }
        else if (sourceWasOfficeSkyMarker)
        {
            var teamPrefix = position.x + position.z >= 0f ? "Team1_" : "Team2_";
            chosen = FindClosestSpawnMarker(candidates, position, teamPrefix);
        }
        chosen ??= FindClosestSpawnMarker(candidates, position, null);
        if (chosen == null)
            return;

        Physics.SyncTransforms();
        var grounded = GetGroundedSpawnPosition(map, chosen);
        position = grounded;
        rotation = chosen.rotation;
        spawnSafetyFramesRemaining = Math.Max(spawnSafetyFramesRemaining, SpawnSafetyFrameWindow);
        redirectedSpawnCount++;
        if (redirectedSpawnCount <= 8)
        {
            log?.LogInfo(
                "Spawn redirect: sourceY=" + (sourceWasOfficeSkyMarker ? "Office100" : "live") +
                ", marker=" + chosen.name +
                ", destination=" + grounded +
                ", redirectCount=" + redirectedSpawnCount + ".");
        }
    }

    private void RewriteSelectedSpawnTransform(ref Transform selectedSpawn)
    {
        if (IsFrameworkOwnedStandaloneGeneration())
            return;
        if (!applied || mapRoot == null || !mapDestinationScene.IsValid() || !mapDestinationScene.isLoaded)
        {
            var template = FindLoadedTemplateScene();
            if (IsForestTemplateScene(template) && ShouldUseForestForCurrentOperation())
                PrimeOfficeSpawnAnchorsBeforeMapLoad(template);
            return;
        }

        var map = mapRoot.transform;
        if (selectedSpawn != null && IsTransformInside(selectedSpawn, map))
            return;
        var candidates = CollectForestSpawnMarkers(map);
        if (candidates.Count == 0)
            return;

        Transform chosen = null;
        if (selectedSpawn != null)
        {
            if (IsPveModeEnabled())
                chosen = FindMarker(map, "Team1_Spawn_00");
            // FFA's authored nodes keep their `spawn`/`spawn_N` names even
            // after the scene has refreshed its lists, so retain that exact
            // marker rather than relying on proximity alone.
            var ffaIndex = GetFfaSpawnIndex(selectedSpawn.name);
            if (ffaIndex >= 0)
                chosen = FindMarker(map, "FFA_Spawn_" + ffaIndex.ToString("00"));

            var teamPrefix = DetectSelectedSpawnTeam(selectedSpawn);
            // Preserve the game's authored team/backup slot identity.  A
            // nearest-marker fallback can put two networked players on the
            // same side when the Office selector hands us a cloned transform
            // whose position is near the middle of the forest.  The direct
            // child order is stable across clients and maps 1:1 to the ten
            // serialized Team1/Team2 markers.
            chosen ??= FindExactTeamSpawnMarker(selectedSpawn, map);
            if (chosen == null && string.IsNullOrEmpty(teamPrefix) && selectedSpawn.position.y > 32f)
                teamPrefix = selectedSpawn.position.x + selectedSpawn.position.z >= 0f ? "Team1_" : "Team2_";
            chosen ??= FindClosestSpawnMarker(candidates, selectedSpawn.position, teamPrefix);
            chosen ??= FindClosestSpawnMarker(candidates, selectedSpawn.position, null);
        }
        if (IsPveModeEnabled())
            chosen ??= FindMarker(map, "Team1_Spawn_00");
        chosen ??= FindMarker(map, "FFA_Spawn_00");
        chosen ??= candidates[0];
        if (chosen == null)
            return;

        selectedSpawn = chosen;
        spawnSafetyFramesRemaining = Math.Max(spawnSafetyFramesRemaining, SpawnSafetyFrameWindow);
        if (redirectedSpawnCount < 8)
            log?.LogInfo("Spawn selector redirect: marker=" + chosen.name + ".");
    }

    private static string DetectSelectedSpawnTeam(Transform selectedSpawn)
    {
        for (var current = selectedSpawn; current != null; current = current.parent)
        {
            if (ContainsAny(current.name, "Team 1", "Team1"))
                return "Team1_";
            if (ContainsAny(current.name, "Team 2", "Team2"))
                return "Team2_";
        }
        return null;
    }

    private static Transform FindExactTeamSpawnMarker(Transform selectedSpawn, Transform map)
    {
        if (selectedSpawn == null || map == null)
            return null;

        string prefix = null;
        Transform teamRoot = null;
        for (var current = selectedSpawn.parent; current != null && current != map.parent; current = current.parent)
        {
            if (current.name.IndexOf("Team 1 Spawns", StringComparison.OrdinalIgnoreCase) >= 0 ||
                current.name.IndexOf("Team1 Spawns", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                prefix = "Team1";
                teamRoot = current;
                break;
            }
            if (current.name.IndexOf("Team 2 Spawns", StringComparison.OrdinalIgnoreCase) >= 0 ||
                current.name.IndexOf("Team2 Spawns", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                prefix = "Team2";
                teamRoot = current;
                break;
            }
        }
        if (teamRoot == null || string.IsNullOrEmpty(prefix))
            return null;

        var destinations = new List<Transform>(10);
        foreach (var child in teamRoot.GetComponentsInChildren<Transform>(true))
        {
            if (child.parent == teamRoot && child.name.StartsWith("Spawn Point", StringComparison.OrdinalIgnoreCase))
                destinations.Add(child);
        }
        destinations.Sort((a, b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
        var index = destinations.IndexOf(selectedSpawn);
        if (index < 0 || index >= 10)
            return null;

        var markerName = prefix + (index < 5 ? "_Spawn_" : "_Backup_Spawn_") + (index % 5).ToString("00");
        return FindMarker(map, markerName);
    }

    private static bool IsTransformInside(Transform child, Transform possibleAncestor)
    {
        for (var current = child; current != null; current = current.parent)
            if (current == possibleAncestor)
                return true;
        return false;
    }

    private static List<Transform> CollectForestSpawnMarkers(Transform map)
    {
        var candidates = new List<Transform>(46);
        if (map == null)
            return candidates;
        foreach (var marker in map.GetComponentsInChildren<Transform>(true))
        {
            if (marker.name.StartsWith("FFA_Spawn_", StringComparison.OrdinalIgnoreCase) ||
                marker.name.StartsWith("Team1_", StringComparison.OrdinalIgnoreCase) ||
                marker.name.StartsWith("Team2_", StringComparison.OrdinalIgnoreCase))
                candidates.Add(marker);
        }
        return candidates;
    }

    private static Transform FindClosestSpawnMarker(List<Transform> candidates, Vector3 origin, string requiredPrefix)
    {
        Transform closest = null;
        var closestDistance = float.MaxValue;
        foreach (var marker in candidates)
        {
            if (marker == null || (!string.IsNullOrEmpty(requiredPrefix) &&
                                   !marker.name.StartsWith(requiredPrefix, StringComparison.OrdinalIgnoreCase)))
                continue;
            var delta = marker.position - origin;
            var distance = delta.x * delta.x + delta.z * delta.z;
            if (distance >= closestDistance)
                continue;
            closestDistance = distance;
            closest = marker;
        }
        return closest;
    }

    private void ProcessSpawnSafetyRepair()
    {
        if (IsFrameworkOwnedStandaloneGeneration())
            return;
        if (spawnSafetyFramesRemaining <= 0 || mapRoot == null || !mapDestinationScene.IsValid() || !mapDestinationScene.isLoaded)
            return;
        MaintainSpawnGroundHold();
        spawnSafetyFramesRemaining--;
        if (spawnSafetyFramesRemaining % SpawnSafetyRepairIntervalFrames != 0)
            return;
        TransferSpawns(mapDestinationScene, mapRoot.transform, logResult: false);
        var groundedCharacters = GroundAirbornePlayerControllers(mapRoot.transform);
        if (groundedCharacters > 0)
            log?.LogInfo("Spawn safety repair grounded airborne player controllers=" + groundedCharacters + ".");
    }

    private int GroundAirbornePlayerControllers(Transform map)
    {
        var candidates = CollectSpawnSafetyMarkers(map);
        if (candidates.Count == 0)
            return 0;

        var moved = 0;
        var processed = new HashSet<int>();
        var localPlayers = GetGameManagerLocalPlayers();
        foreach (var localPlayer in localPlayers)
        {
            if (spawnSafetyLocalRootDiagnostics++ < 3)
            {
                log?.LogInfo(
                    "Spawn safety discovered GameManager local root=" + localPlayer.name +
                    ", position=" + localPlayer.transform.position +
                    ", controllers=" + localPlayer.GetComponentsInChildren<CharacterController>(true).Length + ".");
            }
            // The live solo-host trace shows the authoritative local root as
            // PlayerController V3(Clone), positioned at the Office Y=100
            // sky marker, with zero CharacterControllers in its hierarchy.
            // Correct that known-local root directly before looking for the
            // optional CMF controller below.
            moved += TryGroundAirborneLocalPlayerRoot(localPlayer, candidates, map);
            foreach (var controller in localPlayer.GetComponentsInChildren<CharacterController>(true))
                moved += TryGroundAirbornePlayerController(controller, candidates, map, knownLocalPlayer: true, processed);
            var parentController = localPlayer.GetComponentInParent<CharacterController>();
            moved += TryGroundAirbornePlayerController(parentController, candidates, map, knownLocalPlayer: true, processed);
        }

        // The local player is normally kept in a persistent networking scene,
        // not under the loaded PVP Office root.  Only fall back to Unity's
        // global controller scan when GameManager has not published a local
        // player, or at a sparse diagnostic interval.  FindObjectsOfTypeAll
        // walks every loaded controller (including AI and inactive objects),
        // so doing it every safety tick was a major source of walking hitches.
        var shouldGlobalScan = localPlayers.Count == 0 ||
                               lastSpawnSafetyGlobalControllerScanFrame < 0 ||
                               Time.frameCount - lastSpawnSafetyGlobalControllerScanFrame >= SpawnSafetyGlobalControllerScanIntervalFrames;
        if (!shouldGlobalScan)
            return moved;

        lastSpawnSafetyGlobalControllerScanFrame = Time.frameCount;
        foreach (var controller in Resources.FindObjectsOfTypeAll<CharacterController>())
        {
            if (controller == null || !LooksLikePlayer(controller.transform))
                continue;
            moved += TryGroundAirbornePlayerController(controller, candidates, map, knownLocalPlayer: false, processed);
        }
        return moved;
    }

    private List<Transform> CollectSpawnSafetyMarkers(Transform map)
    {
        var candidates = CollectForestSpawnMarkers(map);
        if (!IsPveModeEnabled())
            return candidates;
        return candidates.Where(marker => marker != null &&
                marker.name.StartsWith("Team1_", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private int TryGroundAirborneLocalPlayerRoot(GameObject localPlayer, List<Transform> candidates, Transform map)
    {
        if (localPlayer == null || !localPlayer.activeInHierarchy)
            return 0;

        var playerTransform = localPlayer.transform;
        var current = playerTransform.position;
        var closest = FindClosestSpawnMarker(candidates, current, null);
        if (closest == null)
            return 0;
        var target = GetGroundedSpawnPosition(map, closest);
        // A boundary hill is a valid playable surface.  This repair path is
        // intentionally limited to the known Office sky handoff, not a
        // generic "higher than the nearest marker" correction.  Without the
        // absolute sky threshold, a player walking up the east/south foothill
        // can be mistaken for an airborne spawn and moved back to a marker.
        var clearlyInvalidVerticalSpawn = current.y > 48f ||
            current.y > target.y + 32f ||
            current.y < target.y - 2f;
        if (!clearlyInvalidVerticalSpawn)
            return 0;

        try
        {
            // Use the game's own coroutine first. It updates the game-owned
            // local-player state that direct transform movement alone can
            // otherwise lose to Mirror/SmoothSync on its next network tick.
            var nativeMoveStarted = false;
            if (!nativeLocalSpawnMoveRequested)
            {
                nativeMoveStarted = TryStartNativeLocalPlayerMove(target, closest.rotation);
                nativeLocalSpawnMoveRequested = nativeMoveStarted;
            }

            // The coroutine runs on a later frame. Move the known local root
            // immediately as well, so no frame can present the player in the
            // sky and so the short ground hold has a concrete transform to
            // protect during the network-spawn race.
            playerTransform.SetPositionAndRotation(target, closest.rotation);
            ClearPlayerFallVelocity(playerTransform);
            Physics.SyncTransforms();
            var smoothSyncTeleports = NotifySmoothSyncOwnedTeleport(playerTransform);
            // This root has no CharacterController in the observed live
            // hierarchy, so do not retain a stale controller from an earlier
            // spawn while holding the authoritative transform in place.
            spawnGroundHoldController = null;
            BeginSpawnGroundHold(playerTransform, target, closest.rotation);
            log?.LogInfo(
                "Spawn safety repair moved GameManager local root from=" + current +
                ", to=" + target +
                ", marker=" + closest.name +
                ", nativeMoveStarted=" + nativeMoveStarted +
                ", smoothSyncTeleports=" + smoothSyncTeleports + ".");
            return 1;
        }
        catch (Exception ex)
        {
            log?.LogWarning("Spawn safety repair could not move the GameManager local root: " + ex.Message);
            return 0;
        }
    }

    private bool TryStartNativeLocalPlayerMove(Vector3 target, Quaternion rotation)
    {
        try
        {
            var gameManagerType = ResolveGameManagerInteropType();
            var gameManager = gameManagerType == null ? null : ReadReflectedMember(gameManagerType, null, "instance");
            var movePlayerToSpawn = gameManagerType == null
                ? null
                : AccessTools.Method(gameManagerType, "MovePlayerToSpawn", new[] { typeof(Vector3), typeof(Quaternion) });
            if (gameManager == null || movePlayerToSpawn == null || !(gameManager is MonoBehaviour owner))
                return false;

            var routine = movePlayerToSpawn.Invoke(gameManager, new object[] { target, rotation }) as Il2CppSystem.Collections.IEnumerator;
            if (routine == null)
                return false;
            owner.StartCoroutine(routine);
            return true;
        }
        catch (Exception ex)
        {
            log?.LogWarning("Spawn safety could not start GameManager.MovePlayerToSpawn: " + ex.Message);
            return false;
        }
    }

    private int TryGroundAirbornePlayerController(
        CharacterController controller,
        List<Transform> candidates,
        Transform map,
        bool knownLocalPlayer,
        HashSet<int> processed)
    {
        if (controller == null || !controller.gameObject.activeInHierarchy)
            return 0;
        var id = controller.GetInstanceID();
        if (!processed.Add(id))
            return 0;

        var current = controller.transform.position;
        var closest = FindClosestSpawnMarker(candidates, current, null);
        if (closest == null)
            return 0;
        var planarDelta = closest.position - current;
        if (!knownLocalPlayer && planarDelta.x * planarDelta.x + planarDelta.z * planarDelta.z > 4900f)
            return 0;
        var target = GetGroundedSpawnPosition(map, closest);
        // PVP Office leaves can contain old doors/floors at its original
        // Y=100 marker height. Those colliders made the previous safety pass
        // treat a player in the sky as "supported" and skip the correction.
        // A clearly sky-high controller must always be grounded to a forest
        // marker; the supporting-ground probe is only meaningful near the
        // playable terrain.
        var clearlyInvalidVerticalSpawn = current.y > 48f ||
            current.y > target.y + 32f ||
            current.y < target.y - 2f;
        // Do not relocate a controller merely because it is several metres
        // above the closest marker: that is normal on the hilly boundary.
        // Only the original Office sky-spawn state is eligible for this
        // safety repair.  Physical boundary contact is handled by the
        // collision-only BoxColliders and never by spawn transfer.
        if (!clearlyInvalidVerticalSpawn)
            return 0;

        try
        {
            var wasEnabled = controller.enabled;
            controller.enabled = false;
            controller.transform.SetPositionAndRotation(target, closest.rotation);
            controller.enabled = wasEnabled;
            ClearPlayerFallVelocity(controller);
            Physics.SyncTransforms();
            var smoothSyncTeleports = NotifySmoothSyncOwnedTeleport(controller.transform);
            BeginSpawnGroundHold(controller, target, closest.rotation);
            log?.LogInfo(
                "Spawn safety repair moved " + (knownLocalPlayer ? "GameManager.myPlayer" : "candidate player") +
                " from=" + current + ", to=" + target + ", marker=" + closest.name +
                ", smoothSyncTeleports=" + smoothSyncTeleports + ".");
            return 1;
        }
        catch (Exception ex)
        {
            log?.LogWarning("Spawn safety repair could not move a player controller: " + ex.Message);
            return 0;
        }
    }

    private void BeginSpawnGroundHold(CharacterController controller, Vector3 target, Quaternion rotation)
    {
        if (controller == null)
            return;
        spawnGroundHoldController = controller;
        BeginSpawnGroundHold(controller.transform, target, rotation);
    }

    private void BeginSpawnGroundHold(Transform playerTransform, Vector3 target, Quaternion rotation)
    {
        if (playerTransform == null)
            return;
        spawnGroundHoldTransform = playerTransform;
        spawnGroundHoldPosition = target;
        spawnGroundHoldRotation = rotation;
        spawnGroundHoldFrames = SpawnGroundHoldFrames;
    }

    private void MaintainSpawnGroundHold()
    {
        if (spawnGroundHoldFrames <= 0 || spawnGroundHoldTransform == null)
        {
            spawnGroundHoldController = null;
            spawnGroundHoldTransform = null;
            spawnGroundHoldFrames = 0;
            return;
        }
        try
        {
            var controller = spawnGroundHoldController;
            var playerTransform = spawnGroundHoldTransform;
            var current = playerTransform.position;
            if ((current - spawnGroundHoldPosition).sqrMagnitude > 0.0001f)
            {
                var hasController = controller != null;
                var wasEnabled = hasController && controller.enabled;
                if (hasController)
                    controller.enabled = false;
                playerTransform.SetPositionAndRotation(spawnGroundHoldPosition, spawnGroundHoldRotation);
                if (hasController)
                    controller.enabled = wasEnabled;
            }
            ClearPlayerFallVelocity(playerTransform);
            // SmoothSync owns the replicated player transform. Refresh the
            // owner-side teleport at the end of the brief hold, after CMF has
            // performed its grounding physics step.
            if (spawnGroundHoldFrames == 1)
                NotifySmoothSyncOwnedTeleport(playerTransform);
            spawnGroundHoldFrames--;
        }
        catch
        {
            spawnGroundHoldController = null;
            spawnGroundHoldTransform = null;
            spawnGroundHoldFrames = 0;
        }
    }

    private static void ClearPlayerFallVelocity(CharacterController controller)
    {
        ClearPlayerFallVelocity(controller == null ? null : controller.transform);
    }

    private static void ClearPlayerFallVelocity(Transform playerTransform)
    {
        if (playerTransform == null)
            return;
        try
        {
            var body = playerTransform.GetComponentInParent<Rigidbody>() ?? playerTransform.GetComponentInChildren<Rigidbody>(true);
            if (body == null)
                return;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        catch
        {
            // A player can be changing hierarchy during network spawn. The
            // transform/SmoothSync correction remains valid if its Rigidbody
            // is not resident on this particular frame.
        }
    }

    private static bool HasSupportingGround(CharacterController controller, Vector3 current)
    {
        var rayOrigin = current + Vector3.up * 0.25f;
        foreach (var hit in Physics.RaycastAll(rayOrigin, Vector3.down, 4.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider == null || hit.collider == controller || IsTransformInside(hit.collider.transform, controller.transform))
                continue;
            return true;
        }
        return false;
    }

    private static int NotifySmoothSyncOwnedTeleport(Transform playerTransform)
    {
        if (playerTransform == null)
            return 0;
        var root = playerTransform.root;
        if (root == null)
            return 0;
        var notified = 0;
        foreach (var component in root.GetComponentsInChildren<Component>(true))
        {
            if (component == null)
                continue;
            var componentType = component.GetType();
            if (!string.Equals(componentType.FullName, "Smooth.SmoothSyncMirror", StringComparison.Ordinal))
                continue;
            try
            {
                var teleport = AccessTools.Method(componentType, "teleportOwnedObjectFromOwner", Type.EmptyTypes);
                if (teleport == null)
                    continue;
                teleport.Invoke(component, null);
                notified++;
            }
            catch
            {
                // A remote proxy can be resident before GameManager publishes
                // the local object.  It has no ownership to teleport; leave it
                // untouched and continue looking for the local mirror.
            }
        }
        return notified;
    }

    private static List<GameObject> GetGameManagerLocalPlayers()
    {
        var players = new List<GameObject>();
        try
        {
            var gameManagerType = ResolveGameManagerInteropType();
            if (gameManagerType == null)
                return players;
            var gameManager = ReadReflectedMember(gameManagerType, null, "instance");
            if (gameManager == null)
                return players;

            // `myPlayer` is not the only local-avatar handle in OPERATOR.
            // Depending on the Mirror spawn race, GameManager can publish the
            // networking/controller root first. Resolve each known local root
            // and deduplicate them before searching for CharacterControllers.
            // Interop inspection of the installed GameManager exposes these
            // three local-avatar handles. `myPlayerMaster` is owned by the
            // PlayerMaster type, not GameManager; probing it on every spawn
            // safety tick only produces Harmony reflection warnings.
            foreach (var memberName in new[] { "myPlayer", "myPlayerNetworking", "myPlayerController" })
            {
                var root = ExtractGameObject(ReadReflectedMember(gameManagerType, gameManager, memberName));
                if (root == null || players.Exists(existing => existing == root))
                    continue;
                players.Add(root);
            }
        }
        catch
        {
            // The generic CharacterController fallback remains active if a
            // game update renames one of these generated interop members.
        }
        return players;
    }

    private static Type ResolveGameManagerInteropType()
    {
        if (gameManagerInteropTypeResolved)
            return gameManagerInteropType;
        gameManagerInteropTypeResolved = true;
        gameManagerInteropType = ResolveLoadedTypeByExactName("GameManager");
        return gameManagerInteropType;
    }

    private static object ReadReflectedMember(Type type, object owner, string memberName)
    {
        if (type == null || string.IsNullOrEmpty(memberName))
            return null;
        try
        {
            var property = AccessTools.Property(type, memberName);
            if (property != null)
                return property.GetValue(owner);
            var field = AccessTools.Field(type, memberName);
            if (field != null)
                return field.GetValue(owner);
            var getter = AccessTools.Method(type, "get_" + memberName, Type.EmptyTypes);
            return getter?.Invoke(owner, null);
        }
        catch
        {
            return null;
        }
    }

    private static bool TryInvokeReflectedMethod(Type type, object owner, string methodName)
    {
        if (type == null || string.IsNullOrEmpty(methodName))
            return false;
        try
        {
            var method = AccessTools.Method(type, methodName, Type.EmptyTypes);
            if (method == null)
                return false;
            method.Invoke(owner, null);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryWriteReflectedMember(Type type, object owner, string memberName, object value)
    {
        if (type == null || string.IsNullOrEmpty(memberName))
            return false;
        try
        {
            var property = AccessTools.Property(type, memberName);
            if (property != null && property.CanWrite)
            {
                property.SetValue(owner, value);
                return true;
            }
            var field = AccessTools.Field(type, memberName);
            if (field != null)
            {
                field.SetValue(owner, value);
                return true;
            }
            foreach (var setter in AccessTools.GetDeclaredMethods(type))
            {
                if (!string.Equals(setter.Name, "set_" + memberName, StringComparison.Ordinal) ||
                    setter.GetParameters().Length != 1)
                    continue;
                setter.Invoke(owner, new[] { value });
                return true;
            }
        }
        catch
        {
            // The caller logs the complete contract failure and keeps the
            // established direct renderer path intact.
        }
        return false;
    }

    private static GameObject ExtractGameObject(object candidate)
    {
        if (candidate == null)
            return null;
        if (candidate is GameObject gameObject)
            return gameObject;
        if (candidate is Component component)
            return component.gameObject;
        if (candidate is Transform transform)
            return transform.gameObject;
        try
        {
            return AccessTools.Property(candidate.GetType(), "gameObject")?.GetValue(candidate) as GameObject;
        }
        catch
        {
            return null;
        }
    }

    private static bool LooksLikePlayer(Transform transform)
    {
        for (var current = transform; current != null; current = current.parent)
        {
            if (ContainsAny(current.name, "Player", "Operator", "Character", "CMF", "Master", "Networking", "Walker"))
                return true;
        }
        return false;
    }

    private void DisableTemplateStaticGeometry(Scene scene, Transform replacementRoot)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root == replacementRoot.gameObject) continue;
            var keepGameplayRoot = ContainsAny(root.name, "Spawn", "Cinemachine", "Player", "Weapon", "Camera", "Network", "Trigger", "UI", "Canvas", "Hitbox", "Audio", "Manager", "Controller", "Astar", "NavMesh");
            var disabledRenderers = 0;
            var disabledColliders = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!keepGameplayRoot || LooksLikeTemplateStatic(renderer.gameObject.name))
                {
                    if (renderer.enabled) disabledRenderers++;
                    renderer.enabled = false;
                }
            }
            foreach (var collider in root.GetComponentsInChildren<Collider>(true))
            {
                if (!keepGameplayRoot || LooksLikeTemplateStatic(collider.gameObject.name))
                {
                    if (collider.enabled) disabledColliders++;
                    collider.enabled = false;
                }
            }
            log?.LogInfo($"Template cleanup root={root.name}, keepGameplayRoot={keepGameplayRoot}, disabledRenderers={disabledRenderers}, disabledColliders={disabledColliders}.");
        }
    }

    private void DisableTemplateBoundaryRedirectors(Scene scene, Transform replacementRoot)
    {
        if (!scene.IsValid() || !scene.isLoaded)
            return;

        // Keep ordinary gameplay triggers (objectives, exfil, hitboxes, and
        // audio) intact.  Only a component whose own object/type explicitly
        // identifies an out-of-bounds, kill-volume, return-to-spawn, or edge
        // teleport controller is eligible for this narrow cleanup.  The
        // forest's physical wall is supplied by its own BoxColliders below.
        var disabled = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root == null || root == replacementRoot.gameObject)
                continue;
            foreach (var component in root.GetComponentsInChildren<Component>(true))
            {
                if (component == null)
                    continue;
                var identity = (component.gameObject == null ? string.Empty : component.gameObject.name) +
                               " " + (component.GetType().FullName ?? component.GetType().Name);
                if (!ContainsAny(
                        identity,
                        "OutOfBounds", "Out Of Bounds", "KillZone", "KillVolume",
                        "ReturnToSpawn", "Return Spawn", "RespawnZone", "RespawnVolume",
                        "TeleportToSpawn", "Teleport To Spawn", "EdgeLimit", "MapLimit"))
                    continue;

                if (component is Collider collider)
                {
                    if (collider.enabled)
                    {
                        collider.enabled = false;
                        disabled++;
                    }
                }
                else if (component is Behaviour behaviour && behaviour.enabled)
                {
                    behaviour.enabled = false;
                    disabled++;
                }
            }
        }
        log?.LogInfo("Template boundary redirector cleanup disabled components=" + disabled + ".");
    }

    private void ConfigureCollisionOnlyForestBoundaries(Transform forestRoot)
    {
        if (forestRoot == null)
            return;

        var wallCount = 0;
        var colliderCount = 0;
        foreach (var child in forestRoot.GetComponentsInChildren<Transform>(true))
        {
            if (child == null || !child.name.StartsWith("COL_Boundary_", StringComparison.OrdinalIgnoreCase))
                continue;
            wallCount++;
            foreach (var collider in child.GetComponentsInChildren<Collider>(true))
            {
                if (collider == null)
                    continue;
                collider.enabled = true;
                collider.isTrigger = false;
                colliderCount++;
            }
        }
        log?.LogInfo(
            "Forest boundary contract: collisionOnly=true, triggerColliders=0, walls=" + wallCount +
            ", colliders=" + colliderCount + ", spawnRedirect=false.");
    }

    private static bool LooksLikeTemplateStatic(string name)
    {
        return !ContainsAny(name, "Spawn", "Cinemachine", "Player", "Weapon", "Camera", "Network", "Trigger", "UI", "Canvas", "Hitbox");
    }

    private sealed class NativeFoliagePlacement
    {
        public NativePlacementKind Kind;
        public Vector3 LocalPosition;
        public Quaternion LocalRotation;
        public Vector3 LocalScale;
        public string SourceKey;
    }

    private enum NativePlacementKind
    {
        Tree,
        Understory,
        Sandbag
    }

    private enum NativeSurfaceKind
    {
        Grass,
        Dirt,
        Rock
    }

    private sealed class ForestLayoutDocument
    {
        public int version { get; set; }
        public ForestLayoutEntry[] placements { get; set; }
    }

    private sealed class ForestLayoutEntry
    {
        public string sourceKey { get; set; }
        public bool isUnderstory { get; set; }
        public string placementKind { get; set; }
        public float positionX { get; set; }
        public float positionY { get; set; }
        public float positionZ { get; set; }
        public float rotationX { get; set; }
        public float rotationY { get; set; }
        public float rotationZ { get; set; }
        public float scaleX { get; set; }
        public float scaleY { get; set; }
        public float scaleZ { get; set; }
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects()) if (root.name.Equals(name, StringComparison.OrdinalIgnoreCase)) return root;
        return null;
    }

    private static GameObject FindFirstNamed(Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                if (transform.name.Equals(name, StringComparison.OrdinalIgnoreCase) && transform.GetComponentsInChildren<Renderer>(true).Length > 0) return transform.gameObject;
        return null;
    }

    private static Transform FindTransform(Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name.Equals(name, StringComparison.OrdinalIgnoreCase)) return root.transform;
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                if (transform.name.Equals(name, StringComparison.OrdinalIgnoreCase)) return transform;
        }
        return null;
    }

    private static bool ContainsAny(string value, params string[] needles)
    {
        foreach (var needle in needles) if ((value ?? string.Empty).Contains(needle, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}

public sealed class ForestUpdateDriver : MonoBehaviour
{
    public static Action Tick;

    public ForestUpdateDriver(IntPtr ptr) : base(ptr) { }

    public ForestUpdateDriver() : base(ClassInjector.DerivedConstructorPointer<ForestUpdateDriver>())
    {
        ClassInjector.DerivedConstructorBody(this);
    }

    public void Update()
    {
        Tick?.Invoke();
    }
}

internal static class ForestHarmonyHooks
{
    public static void GameManagerTick()
    {
        OperatorUkrainianForestPlugin.GameManagerTick();
    }

    public static void MovePlayerToSpawnPrefix(ref Vector3 position, ref Quaternion rotation)
    {
        OperatorUkrainianForestPlugin.RewritePlayerSpawn(ref position, ref rotation);
    }

    public static void SpawnSelectorPostfix(ref Transform __result)
    {
        OperatorUkrainianForestPlugin.RewriteSelectedSpawn(ref __result);
    }

    public static void GameManagerSceneLoadedPrefix(Scene scene, LoadSceneMode mode)
    {
        OperatorUkrainianForestPlugin.PrepareGameManagerSceneSpawn(scene);
    }

    public static void GameModeSpawnPrefix()
    {
        OperatorUkrainianForestPlugin.PrepareGameModeSpawnPath();
    }

    public static bool InfiltrationServerAllPlayersLoadedPrefix()
    {
        return OperatorUkrainianForestPlugin.AllowInfiltrationServerAllPlayersLoaded();
    }

    public static bool NativeRaidSpawnPrefix()
    {
        return OperatorUkrainianForestPlugin.AllowNativeRaidSpawn();
    }

    public static void NetworkPlayerObjectReadyPostfix(object __instance)
    {
        OperatorUkrainianForestPlugin.GroundLateNetworkPlayerObject(__instance);
    }
}
