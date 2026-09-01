using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using BepInEx;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem.Collections;
using Il2CppSystem.Collections.Generic;
using OperatorGroceryStore;
using Pathfinding;
using Pathfinding.RVO;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OperatorUkrainianForest;

[BepInPlugin("operator.ukrainianforest", "Operator Ukrainian Forest", "0.4.19")]
[BepInDependency("operator.modded-operations", "0.3.22")]
public sealed class OperatorUkrainianForestPlugin : BasePlugin
{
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

	private sealed class RawNativeMaterialState
	{
		public string Name = string.Empty;

		public string AssetName = string.Empty;

		public int RenderQueue = -1;

		public readonly List<string> ValidKeywords = new List<string>();

		public readonly List<string> InvalidKeywords = new List<string>();

		public readonly Dictionary<string, string> Tags = new Dictionary<string, string>(StringComparer.Ordinal);

		public readonly List<string> DisabledPasses = new List<string>();

		public readonly Dictionary<string, float> Floats = new Dictionary<string, float>(StringComparer.Ordinal);

		public readonly Dictionary<string, Vector4> Vectors = new Dictionary<string, Vector4>(StringComparer.Ordinal);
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

	public const string PluginGuid = "operator.ukrainianforest";

	public const string PluginName = "Operator Ukrainian Forest";

	public const string PluginVersion = "0.4.19";

	private const int PvpTemplateSceneIndex = 30;

	private const int PveTemplateSceneIndex = 14;

	private const int OfficeFfaSpawnCount = 24;

	private const float ForestPlayableLength = 96f;

	private const int PreMapFallbackFfaSpawnIndex = 5;

	private const float PreMapSpawnClearance = 0.03f;

	private const int PrivateAssetReviewLayer = 29;

	private const int PrivateReviewLayer = 30;

	private const string ForestSourceScene = "Afghanistan V2 Day";

	private static readonly string[] DirectNativeMaterialSourceScenes = new string[1] { "Afghanistan V2 Day" };

	private const string TrenchSourceScene = "TrenchMap";

	private const string MapRootName = "MOD_UkrainianForest_Runtime";

	private const string StandaloneScenePath = "Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity";

	private const string StandaloneMapMarker = "MAP_ID_community.ukrainian-forest.ukrainian-forest";

	private const string StandaloneMapId = "community.ukrainian-forest.ukrainian-forest";

	private const string NativeMaterialLibraryName = "NATIVE_MATERIAL_LIBRARY";

	private const string ForestPrefabAssetName = "assets/maps/ukrainianforest/ukrainianforestmap.prefab";

	private const string PineNeedleRawMaterialAssetName = "assets/operatornativeassets/ukrainianpinecandidate/source/pine_needle.raw.yaml";

	private const string PineBarkRawMaterialAssetName = "assets/operatornativeassets/ukrainianpinecandidate/source/pine_bark.raw.yaml";

	private const string PineTrunkRawMaterialAssetName = "assets/operatornativeassets/ukrainianpinecandidate/source/trunk_pine_var4.raw.yaml";

	private const string ForestTerrainHeightPayloadAssetName = "assets/maps/ukrainianforest/terrain/runtimepayload/ukrainianforest_expandedheight_rg16.png";

	private const string ForestTerrainWeightsPayloadAssetName = "assets/maps/ukrainianforest/terrain/runtimepayload/ukrainianforest_expandedsurfaceweights_rgb.png";

	private const string ForestTerrainGrassDiffuseAssetName = "assets/operatornativeassets/texture2d/floor_grass_basecolor.png";

	private const string ForestTerrainDirtDiffuseAssetName = "assets/operatornativeassets/texture2d/dirt_0.png";

	private const string ForestTerrainRockDiffuseAssetName = "assets/operatornativeassets/texture2d/floor_rock_gray_basecolor.png";

	private const string ForestTerrainGrassNormalAssetName = "assets/operatornativeassets/texture2d/floor_grass_normal.png";

	private const string ForestTerrainRockNormalAssetName = "assets/operatornativeassets/texture2d/floor_rock_gray_normal.png";

	private const string ForestTerrainGrassMaskAssetName = "assets/operatornativeassets/texture2d/grassgreen_qheqg2_maskmap.png";

	private const string ForestTerrainDirtMaskAssetName = "assets/operatornativeassets/texture2d/aset_rock_granite_m_rgasy_maskmap.png";

	private const string ForestTerrainRockMaskAssetName = "assets/operatornativeassets/texture2d/aset_rock_granite_m_rgasy_maskmap.png";

	private const string ForestPvpMapTonemapLutAssetName = "assets/operatornativeassets/texture3d/pvpmap_agx_powerful_lut.asset";

	private const int ForestPvpMapTonemapLutDimension = 32;

	private const float ForestTerrainMinimumX = -47f;

	private const float ForestTerrainMinimumZ = -36f;

	private const float ForestTerrainWidth = 94f;

	private const float ForestTerrainLength = 168f;

	private const float ForestPlayableMinimumX = -35f;

	private const float ForestPlayableMaximumX = 35f;

	private const float ForestPlayableMinimumZ = -22f;

	private const float ForestPlayableMaximumZ = 118f;

	private const float ForestPlayableBoundaryWidth = 70f;

	private const int ForestPlayableBarberrySightBlockers = 79;

	private const int ForestPerimeterBarberrySightBlockers = 104;

	private const int ForestExpectedVegetationSightBlockers = 183;

	private const float ForestPlayableBoundaryLength = 140f;

	private const float ForestPveMarkerBoundaryClearance = 2f;

	private const int ForestEnemyMarkerCount = 32;

	private const int ForestHvtMarkerCount = 4;

	private const float ForestTerrainBaseY = -2f;

	private const float ForestTerrainHeightRange = 32f;

	private const int ForestTerrainHeightmapResolution = 1025;

	private const int ForestTerrainAlphamapResolution = 1024;

	private const int ForestTerrainDetailResolution = 512;

	private const int ForestTerrainDetailResolutionPerPatch = 16;

	private const float ForestTerrainSurfaceSmoothness = 0f;

	private const float ForestTerrainHeightmapPixelError = 5f;

	private const float ForestTerrainBasemapDistance = 1000f;

	private const float ForestTerrainTreeDistance = 5000f;

	private const float ForestTerrainTreeBillboardDistance = 50f;

	private const float ForestTerrainDetailObjectDistance = 200f;

	private const int ForestTerrainSurfaceAuditSettleFrames = 180;

	private const string NativeOpaqueShaderName = "Shader Graphs/BotD_Graph_Lit";

	private const string NativeFoliageShaderName = "Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff";

	private const string NativeSeedMeshTreeBarkShaderName = "Shader Graphs/SeedMesh_Tree_Bark";

	private const string NativeBookOfTheDeadImpostorShaderName = "Shader Graphs/Book Of The Dead HemiOctahedral Impostor";

	private const string NativeHdrpLitShaderName = "HDRP/Lit";

	private const string NativeLitTemplateShaderName = "MilkShaders/Lit-Template";

	private const float ForestTimeOfDayHours = 11f;

	private const string OfficialStaticSunName = "Nice Sun";

	private const string OfficialHighDaySunSourceScene = "PVP Woods Warehouse";

	private const float OfficialHighDaySunElevationDegrees = 12.88f;

	private const float OfficialHighDaySunLux = 30000f;

	private const float OfficialHighDaySunColorTemperatureKelvin = 5500f;

	private const float OfficialHighDaySunBounceIntensity = 5f;

	private static readonly Quaternion OfficialHighDaySunRotation = new Quaternion(0.115319036f, 0.019461127f, 0.11803713f, 0.9860984f);

	private const float OfficialNightMoonLux = 40f;

	private const float OfficialNightMoonColorTemperatureKelvin = 9754f;

	private static readonly Quaternion OfficialNightMoonRotation = new Quaternion(0.1168685f, 0.6386099f, -0.6774567f, 0.3457913f);

	private const float OfficialNightAmbientLux = 3500f;

	private const float OfficialNightAmbientColorTemperatureKelvin = 6570f;

	private static readonly Quaternion OfficialNightAmbientRotation = new Quaternion(0.96095735f, 0.14374454f, 0.22723518f, -0.06528974f);

	private const int MapApplyDelayFrames = 8;

	private const int SpawnSafetyFrameWindow = 18000;

	private const int SpawnSafetyRepairIntervalFrames = 45;

	private const int SpawnSafetyGlobalControllerScanIntervalFrames = 180;

	private const int PveEnemyMinimum = 10;

	private const int PveEnemyMaximum = 15;

	private const int PveEnemySpawnPointCount = 12;

	private const int PveSetupDelayFrames = 300;

	private const int PveSpawnVerificationFrames = 180;

	private const int SpawnGroundHoldFrames = 60;

	private const int NativeMaterialSourceLightingSettleFrames = 90;

	private const int AstarPostLoadDelayFrames = 180;

	private const float PrefabLoadTimeoutSeconds = 20f;

	private const int OperationPrefetchPollFrameInterval = 15;

	private const int NativeFoliageInstancesPerTick = 12;

	private const int NativeForestRequestDelayFrames = 120;

	private const int NativeFoliagePaletteSearchLimit = 2048;

	private const float NativeTreeMinimumRendererHeight = 4f;

	private const float NativeUnderstoryMaximumRendererHeight = 4.5f;

	private const int NativeFoliageMaximumRenderersPerSource = 32;

	private const float NativeFoliageMaximumGroundCorrection = 8f;

	private const string AuthoredTreeTrunkGroundDatumName = "NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH";

	private const float AuthoredTreeBuriedTrunkFraction = 1f / 6f;

	private const float AuthoredTreeMinimumAboveGroundFraction = 0.75f;

	private const float AuthoredTreeMaximumGroundCorrection = 12f;

	private const string NativeForestLayoutFileName = "native_forest_layout.json";

	private ManualLogSource log;

	private GameObject mapRoot;

	private AssetBundle bundle;

	private readonly Dictionary<string, RawNativeMaterialState> rawNativeMaterialStates = new Dictionary<string, RawNativeMaterialState>(StringComparer.OrdinalIgnoreCase);

	private readonly HashSet<int> completeRawPineMaterialInstanceIds = new HashSet<int>();

	private readonly HashSet<string> rawNativeMaterialLoadFailures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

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

	private bool driverTickObserved;

	private int lastDriverTickFrame = -1;

	private int lastFrameRenderingFrame = -1;

	private static OperatorUkrainianForestPlugin instance;

	private static Type gameManagerInteropType;

	private static bool gameManagerInteropTypeResolved;

	private Harmony harmony;

	private bool forceSceneRequested;

	private int forcedSceneIndex = -1;

	private int forcedSceneDelayFrames = -1;

	private bool forcedSceneLoadAttempted;

	private UnityAction<Scene, LoadSceneMode> sceneLoadedCallback;

	private UnityAction<Scene> sceneUnloadedCallback;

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

	private int spawnSafetyFramesRemaining;

	private CharacterController spawnGroundHoldController;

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

	private readonly List<Transform> pveEnemySpawnMarkers = new List<Transform>(12);

	private const int ModdedUiProbeIntervalFrames = 120;

	private const string ModdedUiRootName = "MOD_UkrainianForest_Cerberus";

	private const string ModdedForestOperationMapId = "UKRAINE_FOREST";

	private const string ModdedForestSceneName = "PVP_Office";

	private const string ModdedForestPveSceneName = "Georgia 1 Day";

	private readonly Dictionary<int, ModdedCerberusUiState> moddedUiStates = new Dictionary<int, ModdedCerberusUiState>();

	private readonly Dictionary<int, string> moddedUiCandidateDiagnostics = new Dictionary<int, string>();

	private Texture2D moddedUiPreviewTexture;

	private Sprite moddedUiPreviewSprite;

	private int moddedUiNextProbeFrame;

	private string moddedUiLastProbeDiagnostic;

	private bool moddedOperationPending;

	private bool moddedOperationPve;

	private float moddedOperationTimeHours = 11f;

	private int moddedOperationRequestFrame = -1;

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

	private bool directNativeMaterialRebindPending;

	private bool directNativeMaterialSourceLoading;

	private int directNativeMaterialLightingSettleFrames;

	private int directNativeMaterialSourceIndex;

	private int directNativeMaterialSourceDelayFrames;

	private int foliageContractAuditNextFrame;

	private int foliageContractAuditPass;

	private int terrainSurfaceAuditNextFrame;

	private int standaloneSceneHandle;

	private int standaloneApplyNotBeforeFrame = -1;

	private int standaloneTerrainDeadlineFrame = -1;

	private bool standaloneMaterialsApplied;

	private bool standaloneTreeGroundingApplied;

	private bool standaloneVisionBlockersApplied;

	private NavGraph standaloneNavigationGraph;

	private GameObject standaloneAstarHost;

	private RVOSimulator standaloneRvoSimulator;

	private string ModDirectory => Path.Combine(Paths.PluginPath, "OperatorUkrainianForest");

	private string BundlePath => Path.Combine(ModDirectory, "operator_ukrainian_forest");

	public override void Load()
	{
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Expected O, but got Unknown
		//IL_00d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00df: Expected O, but got Unknown
		log = ((BasePlugin)this).Log;
		instance = this;
		try
		{
			ClassInjector.RegisterTypeInIl2Cpp<ForestUpdateDriver>();
			ForestUpdateDriver.Tick = OnDriverTick;
			updateDriverObject = new GameObject("MOD_UkrainianForest_PackageRuntime");
			Object.DontDestroyOnLoad((Object)(object)updateDriverObject);
			updateDriverObject.AddComponent<ForestUpdateDriver>();
		}
		catch (Exception ex)
		{
			log.LogError((object)("Could not create forest update driver: " + ex));
		}
		sceneLoadedCallback = DelegateSupport.ConvertDelegate<UnityAction<Scene, LoadSceneMode>>((Delegate)new Action<Scene, LoadSceneMode>(OnSceneLoaded));
		SceneManager.sceneLoaded += sceneLoadedCallback;
		sceneUnloadedCallback = DelegateSupport.ConvertDelegate<UnityAction<Scene>>((Delegate)new Action<Scene>(OnSceneUnloaded));
		SceneManager.sceneUnloaded += sceneUnloadedCallback;
		ManualLogSource obj = log;
		bool flag = default(bool);
		BepInExInfoLogInterpolatedStringHandler val = new BepInExInfoLogInterpolatedStringHandler(102, 2, ref flag);
		if (flag)
		{
			((BepInExLogInterpolatedStringHandler)val).AppendFormatted<string>("Operator Ukrainian Forest");
			((BepInExLogInterpolatedStringHandler)val).AppendLiteral(" ");
			((BepInExLogInterpolatedStringHandler)val).AppendFormatted<string>("0.4.19");
			((BepInExLogInterpolatedStringHandler)val).AppendLiteral(" loaded; standalone package-scene material, terrain, collision, and navigation validation registered.");
		}
		obj.LogInfo(val);
	}

	private void InstallGameManagerTickPatch()
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Expected O, but got Unknown
		//IL_0212: Unknown result type (might be due to invalid IL or missing references)
		//IL_0220: Expected O, but got Unknown
		//IL_0108: Unknown result type (might be due to invalid IL or missing references)
		//IL_0115: Expected O, but got Unknown
		//IL_0127: Unknown result type (might be due to invalid IL or missing references)
		//IL_012e: Expected O, but got Unknown
		//IL_0390: Unknown result type (might be due to invalid IL or missing references)
		//IL_039e: Expected O, but got Unknown
		//IL_02ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_02db: Expected O, but got Unknown
		//IL_05df: Unknown result type (might be due to invalid IL or missing references)
		//IL_05ed: Expected O, but got Unknown
		//IL_0506: Unknown result type (might be due to invalid IL or missing references)
		//IL_0514: Expected O, but got Unknown
		//IL_06b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_06be: Expected O, but got Unknown
		//IL_0799: Unknown result type (might be due to invalid IL or missing references)
		//IL_07a6: Expected O, but got Unknown
		//IL_0810: Unknown result type (might be due to invalid IL or missing references)
		//IL_081d: Expected O, but got Unknown
		try
		{
			harmony = new Harmony("operator.ukrainianforest");
			MethodInfo method = typeof(ForestHarmonyHooks).GetMethod("GameManagerTick");
			HashSet<MethodBase> hashSet = new HashSet<MethodBase>();
			string[] array = new string[7] { "OperationsManager", "NetworkManagerVectorGames", "GameManager", "GameManagerNetwork", "PvpGameode", "MasterController", "PlayerMaster" };
			string[] array2 = new string[2] { "Update", "CallUpdate" };
			int num = 0;
			string[] array3 = array;
			bool flag = default(bool);
			foreach (string text in array3)
			{
				Type type = (string.Equals(text, "GameManager", StringComparison.Ordinal) ? ResolveGameManagerInteropType() : ResolveLoadedTypeByExactName(text));
				if (type == null)
				{
					continue;
				}
				string[] array4 = array2;
				foreach (string text2 in array4)
				{
					MethodInfo methodInfo = AccessTools.Method(type, text2, (Type[])null, (Type[])null);
					if (!(methodInfo == null) && hashSet.Add(methodInfo))
					{
						harmony.Patch((MethodBase)methodInfo, (HarmonyMethod)null, new HarmonyMethod(method), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
						num++;
						ManualLogSource obj = log;
						BepInExInfoLogInterpolatedStringHandler val = new BepInExInfoLogInterpolatedStringHandler(31, 2, ref flag);
						if (flag)
						{
							((BepInExLogInterpolatedStringHandler)val).AppendLiteral("Forest tick patch installed: ");
							((BepInExLogInterpolatedStringHandler)val).AppendFormatted<string>(text);
							((BepInExLogInterpolatedStringHandler)val).AppendLiteral(".");
							((BepInExLogInterpolatedStringHandler)val).AppendFormatted<string>(text2);
							((BepInExLogInterpolatedStringHandler)val).AppendLiteral(".");
						}
						obj.LogInfo(val);
					}
				}
			}
			Type type2 = ResolveGameManagerInteropType();
			MethodInfo methodInfo2 = ((type2 == null) ? null : AccessTools.Method(type2, "MovePlayerToSpawn", new Type[2]
			{
				typeof(Vector3),
				typeof(Quaternion)
			}, (Type[])null));
			MethodInfo method2 = typeof(ForestHarmonyHooks).GetMethod("MovePlayerToSpawnPrefix");
			if (methodInfo2 != null && method2 != null && hashSet.Add(methodInfo2))
			{
				harmony.Patch((MethodBase)methodInfo2, new HarmonyMethod(method2), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				log.LogInfo((object)"Forest spawn hook installed: GameManager.MovePlayerToSpawn(Vector3, Quaternion).");
			}
			else
			{
				log.LogWarning((object)"Forest spawn hook unavailable: GameManager.MovePlayerToSpawn(Vector3, Quaternion) was not found; using the long-lived CharacterController fallback.");
			}
			MethodInfo method3 = typeof(ForestHarmonyHooks).GetMethod("SpawnSelectorPostfix");
			if (type2 != null && method3 != null)
			{
				int num2 = 0;
				array3 = new string[3] { "nextSpawnPosition", "BestFFASpawn", "nextSpawnPositionRandom" };
				foreach (string text3 in array3)
				{
					MethodInfo methodInfo3 = AccessTools.Method(type2, text3, (Type[])null, (Type[])null);
					if (!(methodInfo3 == null) && hashSet.Add(methodInfo3))
					{
						harmony.Patch((MethodBase)methodInfo3, (HarmonyMethod)null, new HarmonyMethod(method3), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
						num2++;
					}
				}
				if (num2 > 0)
				{
					log.LogInfo((object)("Forest spawn-selector hooks installed: " + num2 + "."));
				}
			}
			MethodInfo method4 = typeof(ForestHarmonyHooks).GetMethod("GameManagerSceneLoadedPrefix");
			MethodInfo methodInfo4 = ((type2 == null) ? null : AccessTools.Method(type2, "OnSceneLoaded", new Type[2]
			{
				typeof(Scene),
				typeof(LoadSceneMode)
			}, (Type[])null));
			if (methodInfo4 != null && method4 != null && hashSet.Add(methodInfo4))
			{
				harmony.Patch((MethodBase)methodInfo4, new HarmonyMethod(method4), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				log.LogInfo((object)"Forest spawn handoff hook installed: GameManager.OnSceneLoaded(Scene, LoadSceneMode).");
			}
			MethodInfo method5 = typeof(ForestHarmonyHooks).GetMethod("GameModeSpawnPrefix");
			Dictionary<string, string[]> dictionary = new Dictionary<string, string[]>();
			dictionary["PvpGameode"] = new string[5] { "Server_AllPlayersLoaded", "StartNewRound", "WaitForStartRound", "RespawnPlayers", "WaitForRespawnPlayers" };
			dictionary["FFA"] = new string[5] { "Server_AllPlayersLoaded", "StartGame", "RespawnPlayers", "SpawnSinglePlayer", "RespawnTimer" };
			dictionary["InfiltrationManager"] = new string[5] { "Server_StartInfil", "MovePlayersToSpawn", "SpawnHelicopter", "SpawnVehicleV2", "StartInfil" };
			Dictionary<string, string[]> dictionary2 = dictionary;
			int num3 = 0;
			if (method5 != null)
			{
				foreach (KeyValuePair<string, string[]> item in dictionary2)
				{
					Type type3 = ResolveLoadedTypeByExactName(item.Key);
					if (type3 == null)
					{
						continue;
					}
					array3 = item.Value;
					foreach (string text4 in array3)
					{
						MethodInfo methodInfo5 = AccessTools.Method(type3, text4, (Type[])null, (Type[])null);
						if (!(methodInfo5 == null) && hashSet.Add(methodInfo5))
						{
							harmony.Patch((MethodBase)methodInfo5, new HarmonyMethod(method5), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
							num3++;
						}
					}
				}
			}
			if (num3 > 0)
			{
				log.LogInfo((object)("Forest game-mode spawn-handoff hooks installed: " + num3 + "."));
			}
			Type type4 = ResolveLoadedTypeByExactName("InfiltrationManager");
			MethodInfo methodInfo6 = ((type4 == null) ? null : AccessTools.Method(type4, "Server_AllPlayersLoaded", Type.EmptyTypes, (Type[])null));
			MethodInfo method6 = typeof(ForestHarmonyHooks).GetMethod("InfiltrationServerAllPlayersLoadedPrefix");
			if (methodInfo6 != null && method6 != null && hashSet.Add(methodInfo6))
			{
				harmony.Patch((MethodBase)methodInfo6, new HarmonyMethod(method6), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
				log.LogInfo((object)"Forest PvE readiness hook installed: InfiltrationManager.Server_AllPlayersLoaded().");
			}
			Type type5 = ResolveLoadedTypeByExactName("RaidManager");
			MethodInfo method7 = typeof(ForestHarmonyHooks).GetMethod("NativeRaidSpawnPrefix");
			int num4 = 0;
			if (type5 != null && method7 != null)
			{
				MethodInfo[] array5 = new MethodInfo[2]
				{
					AccessTools.Method(type5, "ServerSpawnAI", new Type[1] { typeof(bool) }, (Type[])null),
					AccessTools.Method(type5, "ServerSpawnHVTs", Type.EmptyTypes, (Type[])null)
				};
				foreach (MethodInfo methodInfo7 in array5)
				{
					if (!(methodInfo7 == null) && hashSet.Add(methodInfo7))
					{
						harmony.Patch((MethodBase)methodInfo7, new HarmonyMethod(method7), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
						num4++;
					}
				}
			}
			if (num4 > 0)
			{
				log.LogInfo((object)("Forest PvE RaidManager donor-spawn gates installed: " + num4 + "."));
			}
			MethodInfo method8 = typeof(ForestHarmonyHooks).GetMethod("NetworkPlayerObjectReadyPostfix");
			int num5 = 0;
			if (method8 != null)
			{
				Type type6 = ResolveLoadedTypeByExactName("PlayerMaster");
				array3 = new string[3] { "SetPlayerSpawnedObject", "RPCSpawnPlayer", "OnPlayerObjectSet" };
				foreach (string text5 in array3)
				{
					MethodInfo methodInfo8 = ((type6 == null) ? null : AccessTools.Method(type6, text5, (Type[])null, (Type[])null));
					if (!(methodInfo8 == null) && hashSet.Add(methodInfo8))
					{
						harmony.Patch((MethodBase)methodInfo8, (HarmonyMethod)null, new HarmonyMethod(method8), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
						num5++;
					}
				}
				Type type7 = ResolveLoadedTypeByExactName("PlayerNetworking");
				MethodInfo methodInfo9 = ((type7 == null) ? null : AccessTools.Method(type7, "OnStartClient", Type.EmptyTypes, (Type[])null));
				if (methodInfo9 != null && hashSet.Add(methodInfo9))
				{
					harmony.Patch((MethodBase)methodInfo9, (HarmonyMethod)null, new HarmonyMethod(method8), (HarmonyMethod)null, (HarmonyMethod)null, (HarmonyMethod)null);
					num5++;
				}
			}
			if (num5 > 0)
			{
				log.LogInfo((object)("Forest late-network-player grounding hooks installed: " + num5 + "."));
			}
			if (num == 0)
			{
				log.LogWarning((object)"No game-owned scheduler methods were found; using the injected update driver and render hooks only.");
			}
			else
			{
				log.LogInfo((object)("Forest scheduler sources installed: " + num + "."));
			}
		}
		catch (Exception ex)
		{
			log.LogError((object)("Could not install GameManager tick patch: " + ex));
		}
	}

	private void OnDriverTick()
	{
		if (HasAlreadyProcessedUnityFrame(ref lastDriverTickFrame))
		{
			return;
		}
		if (!driverTickObserved)
		{
			driverTickObserved = true;
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)"Forest package runtime driver is ticking.");
			}
		}
		ProcessStandalonePackageScene();
	}

	private static bool HasAlreadyProcessedUnityFrame(ref int lastProcessedFrame)
	{
		int frameCount = Time.frameCount;
		if (frameCount == lastProcessedFrame)
		{
			return true;
		}
		lastProcessedFrame = frameCount;
		return false;
	}

	private void TryLoadPrivateForceScene()
	{
		if (!forceSceneRequested || forcedSceneLoadAttempted || forcedSceneIndex < 0 || forcedSceneDelayFrames < 0 || forcedSceneDelayFrames-- > 0)
		{
			return;
		}
		forcedSceneLoadAttempted = true;
		try
		{
			if (SceneManager.LoadSceneAsync(forcedSceneIndex, (LoadSceneMode)0) == null)
			{
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogError((object)("Private force-scene async request returned null for index " + forcedSceneIndex + "."));
				}
			}
			else
			{
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogInfo((object)("Private force-scene async request started for scene index " + forcedSceneIndex + "."));
				}
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogError((object)("Private force-scene async request failed: " + ex.Message));
			}
		}
	}

	internal static void GameManagerTick()
	{
		instance?.OnDriverTick();
	}

	internal static void RewritePlayerSpawn(ref Vector3 position, ref Quaternion rotation)
	{
		instance?.RewritePlayerSpawnPosition(ref position, ref rotation);
	}

	internal static void RewriteSelectedSpawn(ref Transform selectedSpawn)
	{
		instance?.RewriteSelectedSpawnTransform(ref selectedSpawn);
	}

	internal static void PrepareGameManagerSceneSpawn(Scene scene)
	{
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		instance?.PrepareGameModeSpawnPath("GameManager.OnSceneLoaded", scene);
	}

	internal static void PrepareGameModeSpawnPath()
	{
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		instance?.PrepareGameModeSpawnPath("PvpGameode/FFA spawn phase", default(Scene));
	}

	internal static bool AllowInfiltrationServerAllPlayersLoaded()
	{
		return instance?.AllowInfiltrationServerAllPlayersLoadedInstance() ?? true;
	}

	internal static bool AllowNativeRaidSpawn()
	{
		return instance?.AllowNativeRaidSpawnInstance() ?? true;
	}

	internal static void GroundLateNetworkPlayerObject(object networkOwner)
	{
		instance?.GroundLateNetworkPlayerObjectInstance(networkOwner);
	}

	private unsafe void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		if (IsStandaloneForestScene(scene))
		{
			ReleaseStandaloneNavigationGraph("replacement Forest scene load");
			ReleaseStandaloneAstarHost("replacement Forest scene load");
			ResetStandalonePlayerHandoffState(clearDestinationScene: false);
			standaloneSceneHandle = SceneHandle.op_Implicit(((Scene)(ref scene)).handle);
			mapDestinationScene = scene;
			applied = false;
			standaloneApplyNotBeforeFrame = Time.frameCount + 1;
			standaloneTerrainDeadlineFrame = Time.frameCount + 600;
			standaloneMaterialsApplied = false;
			standaloneTreeGroundingApplied = false;
			standaloneVisionBlockersApplied = false;
			completeRawPineMaterialInstanceIds.Clear();
			rawNativeMaterialLoadFailures.Clear();
			mapRoot = null;
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Forest package scene observed through the native operation load: path=" + ((Scene)(ref scene)).path + ", mode=" + ((object)(*(LoadSceneMode*)(&mode))/*cast due to constrained. prefix*/).ToString() + ", applyFrame=" + standaloneApplyNotBeforeFrame + "."));
			}
		}
	}

	private void OnSceneUnloaded(Scene scene)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		if (!(((Scene)(ref scene)).handle != SceneHandle.op_Implicit(standaloneSceneHandle)))
		{
			ReleaseStandaloneNavigationGraph("Forest scene unload");
			ReleaseStandaloneAstarHost("Forest scene unload");
			ResetStandalonePlayerHandoffState(clearDestinationScene: true);
			standaloneSceneHandle = 0;
			standaloneApplyNotBeforeFrame = -1;
			standaloneTerrainDeadlineFrame = -1;
			standaloneMaterialsApplied = false;
			standaloneTreeGroundingApplied = false;
			standaloneVisionBlockersApplied = false;
			completeRawPineMaterialInstanceIds.Clear();
			rawNativeMaterialLoadFailures.Clear();
			mapRoot = null;
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)"Forest package scene unloaded; package runtime state released.");
			}
		}
	}

	private void ResetStandalonePlayerHandoffState(bool clearDestinationScene)
	{
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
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
			mapDestinationScene = default(Scene);
		}
	}

	private static bool IsStandaloneForestScene(Scene scene)
	{
		if (!((Scene)(ref scene)).IsValid() || !((Scene)(ref scene)).isLoaded)
		{
			return false;
		}
		if (!string.IsNullOrEmpty(((Scene)(ref scene)).path) && string.Equals(((Scene)(ref scene)).path, "Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		return string.Equals(((Scene)(ref scene)).name, Path.GetFileNameWithoutExtension("Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity"), StringComparison.OrdinalIgnoreCase);
	}

	private void ProcessStandalonePackageScene()
	{
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_0208: Unknown result type (might be due to invalid IL or missing references)
		//IL_0209: Unknown result type (might be due to invalid IL or missing references)
		//IL_0277: Unknown result type (might be due to invalid IL or missing references)
		if (standaloneSceneHandle == 0 || standaloneApplyNotBeforeFrame < 0 || Time.frameCount < standaloneApplyNotBeforeFrame)
		{
			return;
		}
		Scene scene = FindLoadedSceneByHandle(standaloneSceneHandle);
		if (!IsStandaloneForestScene(scene))
		{
			return;
		}
		if (!HasExactSceneTransform(scene, "MAP_ID_community.ukrainian-forest.ukrainian-forest"))
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogError((object)"Forest package runtime rejected a scene without its exact map ownership marker: MAP_ID_community.ukrainian-forest.ukrainian-forest.");
			}
			standaloneApplyNotBeforeFrame = -1;
			return;
		}
		if ((Object)(object)mapRoot == (Object)null)
		{
			mapRoot = ((IEnumerable<GameObject>)((Scene)(ref scene)).GetRootGameObjects()).FirstOrDefault((GameObject root) => (Object)(object)root != (Object)null && string.Equals(((Object)root).name, "MOD_UkrainianForest_Runtime", StringComparison.Ordinal));
			if ((Object)(object)mapRoot == (Object)null)
			{
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogError((object)"Forest package runtime could not find its authored world root MOD_UkrainianForest_Runtime.");
				}
				standaloneApplyNotBeforeFrame = -1;
				return;
			}
		}
		if (!standaloneVisionBlockersApplied)
		{
			if (!ConfigureForestVegetationVisionBlockers(mapRoot.transform))
			{
				ManualLogSource obj3 = log;
				if (obj3 != null)
				{
					obj3.LogError((object)"Forest package runtime rejected the exact scene because its authored AI vegetation sight blockers are incomplete.");
				}
				standaloneApplyNotBeforeFrame = -1;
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
		Transform obj4 = mapRoot.transform.Find("NATIVE_Ground_HillyTerrain");
		Terrain val = ((obj4 != null) ? ((Component)obj4).GetComponent<Terrain>() : null);
		Transform obj5 = mapRoot.transform.Find("NATIVE_Ground_HillyTerrain");
		TerrainCollider val2 = ((obj5 != null) ? ((Component)obj5).GetComponent<TerrainCollider>() : null);
		if ((Object)(object)val == (Object)null || (Object)(object)val2 == (Object)null || (Object)(object)val.terrainData == (Object)null || (Object)(object)val2.terrainData != (Object)(object)val.terrainData)
		{
			if (Time.frameCount > standaloneTerrainDeadlineFrame)
			{
				ManualLogSource obj6 = log;
				if (obj6 != null)
				{
					obj6.LogError((object)"Forest package runtime timed out waiting for the generic loader to bind one shared TerrainData to render and collision.");
				}
				standaloneApplyNotBeforeFrame = -1;
			}
			return;
		}
		if (!standaloneTreeGroundingApplied)
		{
			AlignStandaloneAuthoredTreesToTerrain(val);
			standaloneTreeGroundingApplied = true;
		}
		RepairNativeTerrainMaterials(mapRoot);
		Physics.SyncTransforms();
		EnsureStandaloneNavigationGraph(val);
		mapDestinationScene = scene;
		applied = true;
		spawnSafetyFramesRemaining = Math.Max(spawnSafetyFramesRemaining, 18000);
		spawnSafetyLocalRootDiagnostics = 0;
		nativeLocalSpawnMoveRequested = false;
		int num = GroundAirbornePlayerControllers(mapRoot.transform);
		if (num > 0)
		{
			ManualLogSource obj7 = log;
			if (obj7 != null)
			{
				obj7.LogInfo((object)("Forest standalone readiness grounded invalid player roots=" + num + "."));
			}
		}
		LogStandaloneWorldContract(scene, mapRoot);
		standaloneApplyNotBeforeFrame = -1;
	}

	private void AlignStandaloneAuthoredTreesToTerrain(Terrain terrain)
	{
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00da: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0106: Unknown result type (might be due to invalid IL or missing references)
		//IL_010d: Unknown result type (might be due to invalid IL or missing references)
		//IL_016e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0173: Unknown result type (might be due to invalid IL or missing references)
		//IL_0177: Unknown result type (might be due to invalid IL or missing references)
		//IL_018a: Unknown result type (might be due to invalid IL or missing references)
		//IL_019d: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_03cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_03dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_03e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0409: Unknown result type (might be due to invalid IL or missing references)
		//IL_040e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0415: Unknown result type (might be due to invalid IL or missing references)
		//IL_041a: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)terrain == (Object)null || (Object)(object)terrain.terrainData == (Object)null || (Object)(object)mapRoot == (Object)null)
		{
			return;
		}
		Physics.SyncTransforms();
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		float val = 0f;
		Transform[] obj = new Transform[1] { mapRoot.transform.Find("NATIVE_DIRECT_FOLIAGE") };
		float val2 = 1f;
		Transform[] array = (Transform[])(object)obj;
		foreach (Transform val3 in array)
		{
			if ((Object)(object)val3 == (Object)null)
			{
				continue;
			}
			for (int j = 0; j < val3.childCount; j++)
			{
				Transform child = val3.GetChild(j);
				if ((Object)(object)child == (Object)null || !((Object)child).name.StartsWith("NATIVE_TREE_", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				Vector3 val4 = child.position - ((Component)terrain).transform.position;
				Vector3 size = terrain.terrainData.size;
				if (val4.x < 0f || val4.z < 0f || val4.x > size.x || val4.z > size.z)
				{
					num2++;
					continue;
				}
				Il2CppArrayBase<Renderer> componentsInChildren = ((Component)child).GetComponentsInChildren<Renderer>(true);
				bool flag = false;
				float num5 = float.MaxValue;
				float num6 = float.MinValue;
				foreach (Renderer item in componentsInChildren)
				{
					if (!((Object)(object)item == (Object)null) && !((Object)(object)item.sharedMaterial == (Object)null))
					{
						Bounds bounds = item.bounds;
						if (!float.IsNaN(((Bounds)(ref bounds)).min.y) && !float.IsInfinity(((Bounds)(ref bounds)).min.y) && !float.IsNaN(((Bounds)(ref bounds)).max.y) && !float.IsInfinity(((Bounds)(ref bounds)).max.y))
						{
							flag = true;
							num5 = Math.Min(num5, ((Bounds)(ref bounds)).min.y);
							num6 = Math.Max(num6, ((Bounds)(ref bounds)).max.y);
						}
					}
				}
				float num7 = num6 - num5;
				if (!flag || num7 <= 0.25f)
				{
					num3++;
					ManualLogSource obj2 = log;
					if (obj2 != null)
					{
						obj2.LogError((object)("Forest rejected tree grounding because its renderer height is invalid: " + ((Object)child).name + "."));
					}
					continue;
				}
				Transform val5 = child.Find("NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH");
				if ((Object)(object)val5 == (Object)null)
				{
					num4++;
					num3++;
					ManualLogSource obj3 = log;
					if (obj3 != null)
					{
						obj3.LogError((object)("Forest rejected tree grounding because its authored one-sixth trunk datum is missing: " + ((Object)child).name + "."));
					}
					continue;
				}
				float num8 = terrain.SampleHeight(val5.position) + ((Component)terrain).transform.position.y;
				float num9 = num8 - val5.position.y;
				if (float.IsNaN(num9) || float.IsInfinity(num9) || Math.Abs(num9) > 12f)
				{
					num3++;
					ManualLogSource obj4 = log;
					if (obj4 != null)
					{
						obj4.LogError((object)("Forest rejected tree grounding because its one-sixth trunk correction is invalid: " + ((Object)child).name + ", correction=" + num9.ToString("F3") + "m."));
					}
					continue;
				}
				float num10 = (num6 + num9 - num8) / num7;
				if (float.IsNaN(num10) || float.IsInfinity(num10) || num10 < 0.75f)
				{
					num3++;
					ManualLogSource obj5 = log;
					if (obj5 != null)
					{
						obj5.LogError((object)("Forest rejected tree grounding because less than 75% of its rendered height would remain above terrain: " + ((Object)child).name + ", aboveGroundFraction=" + num10.ToString("F4") + "."));
					}
					continue;
				}
				child.position += Vector3.up * num9;
				if (Math.Abs(val5.position.y - num8) > 0.001f)
				{
					num3++;
					child.position -= Vector3.up * num9;
					ManualLogSource obj6 = log;
					if (obj6 != null)
					{
						obj6.LogError((object)("Forest rejected tree grounding because its one-sixth trunk datum did not reach the terrain: " + ((Object)child).name + "."));
					}
				}
				else
				{
					num++;
					val = Math.Max(val, Math.Abs(num9));
					val2 = Math.Min(val2, num10);
				}
			}
		}
		Physics.SyncTransforms();
		ManualLogSource obj7 = log;
		if (obj7 != null)
		{
			obj7.LogInfo((object)("Forest authored family-aware one-sixth main-trunk grounding applied after TerrainData bind: aligned=" + num + ", outsideTerrain=" + num2 + ", rejected=" + num3 + ", missingTrunkDatums=" + num4 + ", buriedTrunkFraction=" + (1f / 6f).ToString("F2") + ", minimumAboveGroundFraction=" + val2.ToString("F4") + ", largestCorrection=" + val.ToString("F2") + "m."));
		}
	}

	private void EnsureStandaloneNavigationGraph(Terrain terrain)
	{
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0024: Expected O, but got Unknown
		//IL_01d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0274: Unknown result type (might be due to invalid IL or missing references)
		//IL_0288: Unknown result type (might be due to invalid IL or missing references)
		//IL_028d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0299: Unknown result type (might be due to invalid IL or missing references)
		//IL_032e: Unknown result type (might be due to invalid IL or missing references)
		//IL_03aa: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_070f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0714: Unknown result type (might be due to invalid IL or missing references)
		//IL_0480: Unknown result type (might be due to invalid IL or missing references)
		//IL_066f: Unknown result type (might be due to invalid IL or missing references)
		//IL_04cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_0513: Unknown result type (might be due to invalid IL or missing references)
		//IL_0518: Unknown result type (might be due to invalid IL or missing references)
		//IL_051d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0521: Unknown result type (might be due to invalid IL or missing references)
		//IL_052d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0537: Unknown result type (might be due to invalid IL or missing references)
		//IL_053c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0543: Unknown result type (might be due to invalid IL or missing references)
		//IL_054a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0594: Unknown result type (might be due to invalid IL or missing references)
		//IL_059e: Unknown result type (might be due to invalid IL or missing references)
		//IL_05b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_05b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_05c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_05c5: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			AstarPath.FindAstarPath();
			AstarPath val = AstarPath.active;
			if ((Object)(object)val == (Object)null)
			{
				standaloneAstarHost = new GameObject("MOD_UkrainianForest_AstarPath");
				if ((Object)(object)mapRoot != (Object)null)
				{
					standaloneAstarHost.transform.SetParent(mapRoot.transform, false);
				}
				val = standaloneAstarHost.AddComponent<AstarPath>();
				AstarPath.FindAstarPath();
				if ((Object)(object)AstarPath.active != (Object)null)
				{
					val = AstarPath.active;
				}
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogInfo((object)"Forest package created the native map-scoped AstarPath service required by the standalone scene.");
				}
			}
			if ((Object)(object)val == (Object)null || val.data == null)
			{
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogError((object)"Forest navigation graph could not be created because the native AstarPath service did not initialize.");
				}
				ReleaseStandaloneAstarHost("failed AstarPath initialization");
				return;
			}
			GameObject gameObject = ((Component)val).gameObject;
			standaloneRvoSimulator = (((Object)(object)gameObject == (Object)null) ? null : gameObject.GetComponent<RVOSimulator>());
			if ((Object)(object)standaloneRvoSimulator == (Object)null && (Object)(object)RVOSimulator.active != (Object)null)
			{
				standaloneRvoSimulator = RVOSimulator.active;
				ManualLogSource obj3 = log;
				if (obj3 != null)
				{
					obj3.LogInfo((object)"Forest package reused the active native RVOSimulator required by FollowerEntity movement.");
				}
			}
			if ((Object)(object)standaloneRvoSimulator == (Object)null && (Object)(object)gameObject != (Object)null)
			{
				standaloneRvoSimulator = gameObject.AddComponent<RVOSimulator>();
				ManualLogSource obj4 = log;
				if (obj4 != null)
				{
					obj4.LogInfo((object)"Forest package created the vanilla co-located RVOSimulator required by FollowerEntity movement.");
				}
			}
			if ((Object)(object)standaloneRvoSimulator == (Object)null || !((Behaviour)standaloneRvoSimulator).isActiveAndEnabled)
			{
				ManualLogSource obj5 = log;
				if (obj5 != null)
				{
					obj5.LogError((object)"Forest navigation graph could not be accepted because no active native RVOSimulator is available.");
				}
				ReleaseStandaloneAstarHost("failed RVOSimulator initialization");
				return;
			}
			ReleaseStandaloneNavigationGraph("navigation graph rebuild");
			TerrainData val2 = (((Object)(object)terrain == (Object)null) ? null : terrain.terrainData);
			if ((Object)(object)val2 == (Object)null)
			{
				ManualLogSource obj6 = log;
				if (obj6 != null)
				{
					obj6.LogError((object)"Forest navigation graph could not be created because the reconstructed TerrainData is unavailable.");
				}
				return;
			}
			Vector3 size = val2.size;
			float num = 136f;
			int num2 = Mathf.CeilToInt(66f / 1f);
			int num3 = Mathf.CeilToInt(num / 1f);
			NavGraph val3 = val.data.AddGraph(Il2CppType.Of<GridGraph>());
			GridGraph val4 = ((val3 == null) ? null : ((Il2CppObjectBase)val3).TryCast<GridGraph>());
			if (val4 == null)
			{
				ManualLogSource obj7 = log;
				if (obj7 != null)
				{
					obj7.LogError((object)"Forest navigation graph creation returned a graph that could not be cast to the native GridGraph wrapper.");
				}
				if (val3 != null)
				{
					val.data.RemoveGraph(val3);
				}
				return;
			}
			standaloneNavigationGraph = (NavGraph)(object)val4;
			((NavGraph)val4).name = "MOD_UkrainianForest_RuntimeNavigation";
			val4.center = ((Component)terrain).transform.position + new Vector3(47f, 0f, 84f);
			val4.rotation = Vector3.zero;
			val4.aspectRatio = 1f;
			val4.isometricAngle = 0f;
			val4.SetDimensions(num2, num3, 1f);
			val4.maxSlope = 55f;
			val4.maxStepHeight = 0.65f;
			val4.erodeIterations = 1;
			val4.neighbours = (NumNeighbours)1;
			val4.cutCorners = false;
			val4.collision.use2D = false;
			val4.collision.heightCheck = true;
			val4.collision.unwalkableWhenNoGround = true;
			val4.collision.fromHeight = Mathf.Max(64f, size.y + 16f);
			val4.collision.thickRaycast = false;
			val4.collision.collisionCheck = true;
			val4.collision.diameter = 0.7f;
			val4.collision.height = 1.6f;
			val4.collision.collisionOffset = 0.8f;
			int layer = ((Component)terrain).gameObject.layer;
			val4.collision.heightMask = LayerMask.op_Implicit(1073741824);
			val4.collision.mask = LayerMask.op_Implicit(-1073741825);
			try
			{
				((Component)terrain).gameObject.layer = 30;
				Physics.SyncTransforms();
				val.Scan((NavGraph)(object)val4);
			}
			finally
			{
				((Component)terrain).gameObject.layer = layer;
				Physics.SyncTransforms();
			}
			int num4 = 0;
			int num5 = 0;
			List<string> list = new List<string>();
			float num6 = 0f;
			float num7 = 0f;
			if ((Object)(object)mapRoot != (Object)null)
			{
				foreach (Transform componentsInChild in mapRoot.GetComponentsInChildren<Transform>(true))
				{
					if ((Object)(object)componentsInChild == (Object)null || (!((Object)componentsInChild).name.StartsWith("PVE_EnemySpawn_", StringComparison.OrdinalIgnoreCase) && !((Object)componentsInChild).name.StartsWith("PVE_HVTSpawn_", StringComparison.OrdinalIgnoreCase)))
					{
						continue;
					}
					if (!IsInsideForestPlayableBounds(componentsInChild.position, terrain, 2f))
					{
						string name = ((Object)componentsInChild).name;
						((Object)componentsInChild).name = "INVALID_OUTSIDE_PLAYABLE_" + name;
						num5++;
						list.Add(name + ":outsidePlayableWall");
						continue;
					}
					NNInfo nearest = val.GetNearest(componentsInChild.position, NNConstraint.Walkable);
					if (nearest.node == null)
					{
						num5++;
						list.Add(((Object)componentsInChild).name + ":noWalkableNode");
						continue;
					}
					Vector3 val5 = (Vector3)nearest.node.position;
					float num8 = Vector2.Distance(new Vector2(componentsInChild.position.x, componentsInChild.position.z), new Vector2(val5.x, val5.z));
					if (num8 > 16f)
					{
						num5++;
						list.Add(((Object)componentsInChild).name + ":" + num8.ToString("F2") + "m");
						continue;
					}
					num7 = Mathf.Max(num7, Mathf.Abs(componentsInChild.position.y - val5.y));
					componentsInChild.position = val5 + Vector3.up * 0.03f;
					num4++;
					num6 = Mathf.Max(num6, num8);
				}
				Physics.SyncTransforms();
			}
			int num9 = 0;
			int num10 = 0;
			if ((Object)(object)mapRoot != (Object)null)
			{
				foreach (Transform componentsInChild2 in mapRoot.GetComponentsInChildren<Transform>(true))
				{
					if (!((Object)(object)componentsInChild2 == (Object)null) && (((Object)componentsInChild2).name.StartsWith("PVE_EnemySpawn_", StringComparison.OrdinalIgnoreCase) || ((Object)componentsInChild2).name.StartsWith("PVE_HVTSpawn_", StringComparison.OrdinalIgnoreCase)))
					{
						num9++;
						if (val.IsPointOnNavmesh(componentsInChild2.position))
						{
							num10++;
						}
					}
				}
			}
			ManualLogSource obj8 = log;
			if (obj8 != null)
			{
				obj8.LogInfo((object)("Forest package navigation graph scanned: graph=" + ((NavGraph)val4).name + ", nodes=" + num2 + "x" + num3 + ", nodeSize=" + 1f.ToString("F2") + ", center=" + ((object)val4.center/*cast due to constrained. prefix*/).ToString() + ", snappedPveMarkers=" + num4 + ", rejectedPveMarkers=" + num5 + ", maximumHorizontalSnapDistance=" + num6.ToString("F2") + ", maximumVerticalCorrection=" + num7.ToString("F2") + ", playableBounds=" + 70f.ToString("F0") + "x" + 140f.ToString("F0") + ", pveMarkersOnGraph=" + num10 + "/" + num9 + ((list.Count == 0) ? "." : (", rejected=[" + string.Join(",", list) + "]."))));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj9 = log;
			if (obj9 != null)
			{
				obj9.LogError((object)("Forest navigation graph creation failed: " + ex.GetType().Name + ": " + ex.Message));
			}
			ReleaseStandaloneNavigationGraph("failed navigation graph creation");
		}
	}

	private void ReleaseStandaloneNavigationGraph(string reason)
	{
		if (standaloneNavigationGraph == null)
		{
			return;
		}
		try
		{
			AstarPath.FindAstarPath();
			AstarPath active = AstarPath.active;
			bool flag = (Object)(object)active != (Object)null && active.data != null && active.data.RemoveGraph(standaloneNavigationGraph);
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Forest package navigation graph released: reason=" + reason + ", removed=" + flag + "."));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("Forest package navigation graph release failed: reason=" + reason + ", error=" + ex.GetType().Name + ": " + ex.Message));
			}
		}
		finally
		{
			standaloneNavigationGraph = null;
		}
	}

	private void ReleaseStandaloneAstarHost(string reason)
	{
		if ((Object)(object)standaloneAstarHost == (Object)null)
		{
			return;
		}
		try
		{
			Object.Destroy((Object)(object)standaloneAstarHost);
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Forest package map-scoped AstarPath service released: reason=" + reason + "."));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("Forest package AstarPath service release failed: reason=" + reason + ", error=" + ex.GetType().Name + ": " + ex.Message));
			}
		}
		finally
		{
			standaloneAstarHost = null;
			standaloneRvoSimulator = null;
		}
	}

	private static Scene FindLoadedSceneByHandle(int handle)
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_001f: Unknown result type (might be due to invalid IL or missing references)
		for (int i = 0; i < SceneManager.sceneCount; i++)
		{
			Scene sceneAt = SceneManager.GetSceneAt(i);
			if (((Scene)(ref sceneAt)).handle == SceneHandle.op_Implicit(handle))
			{
				return sceneAt;
			}
		}
		return default(Scene);
	}

	private static bool HasExactSceneTransform(Scene scene, string exactName)
	{
		foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref scene)).GetRootGameObjects())
		{
			foreach (Transform componentsInChild in item.GetComponentsInChildren<Transform>(true))
			{
				if ((Object)(object)componentsInChild != (Object)null && string.Equals(((Object)componentsInChild).name, exactName, StringComparison.Ordinal))
				{
					return true;
				}
			}
		}
		return false;
	}

	private void LogStandaloneWorldContract(Scene scene, GameObject root)
	{
		//IL_0272: Unknown result type (might be due to invalid IL or missing references)
		//IL_0277: Unknown result type (might be due to invalid IL or missing references)
		//IL_0281: Unknown result type (might be due to invalid IL or missing references)
		//IL_0286: Unknown result type (might be due to invalid IL or missing references)
		//IL_028b: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a3: Unknown result type (might be due to invalid IL or missing references)
		Il2CppArrayBase<Renderer> componentsInChildren = root.GetComponentsInChildren<Renderer>(true);
		Renderer[] array = ((IEnumerable<Renderer>)componentsInChildren).Where((Renderer renderer) => (Object)(object)renderer != (Object)null && renderer.enabled && ((Component)renderer).gameObject.activeInHierarchy).ToArray();
		int num = Enumerable.Count(array, delegate(Renderer renderer)
		{
			Material sharedMaterial = renderer.sharedMaterial;
			string text2 = (((Object)(object)sharedMaterial == (Object)null || (Object)(object)sharedMaterial.shader == (Object)null) ? string.Empty : ((Object)sharedMaterial.shader).name);
			return text2.Equals("Standard", StringComparison.OrdinalIgnoreCase) || text2.Equals("Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase);
		});
		IEnumerable<string> values = from @group in (from renderer in array
				group renderer by (!((Object)(object)renderer.sharedMaterial == (Object)null) && !((Object)(object)renderer.sharedMaterial.shader == (Object)null)) ? ((Object)renderer.sharedMaterial.shader).name : "<null>" into @group
				orderby @group.Count() descending
				select @group).Take(12)
			select @group.Key + "=" + @group.Count();
		Collider[] array2 = ((IEnumerable<Collider>)root.GetComponentsInChildren<Collider>(true)).Where((Collider collider) => (Object)(object)collider != (Object)null && collider.enabled && ((Component)collider).gameObject.activeInHierarchy && !collider.isTrigger).ToArray();
		Terrain terrain = root.GetComponentInChildren<Terrain>(true);
		Il2CppArrayBase<Transform> componentsInChildren2 = root.GetComponentsInChildren<Transform>(true);
		Transform[] array3 = ((IEnumerable<Transform>)componentsInChildren2).Where((Transform marker) => (Object)(object)marker != (Object)null && ((Object)marker).name.StartsWith("PVE_EnemySpawn_", StringComparison.OrdinalIgnoreCase)).ToArray();
		Transform[] array4 = ((IEnumerable<Transform>)componentsInChildren2).Where((Transform marker) => (Object)(object)marker != (Object)null && ((Object)marker).name.StartsWith("PVE_HVTSpawn_", StringComparison.OrdinalIgnoreCase)).ToArray();
		Transform[] array5 = ((IEnumerable<Transform>)componentsInChildren2).Where((Transform marker) => (Object)(object)marker != (Object)null && ((Object)marker).name.StartsWith("INVALID_OUTSIDE_PLAYABLE_PVE_", StringComparison.OrdinalIgnoreCase)).ToArray();
		Transform[] array6 = array3.Concat(array4).Concat(array5).ToArray();
		Transform[] array7 = ((IEnumerable<Transform>)componentsInChildren2).Where((Transform candidate) => (Object)(object)candidate != (Object)null && ((Object)candidate).name.StartsWith("NATIVE_TREE_", StringComparison.OrdinalIgnoreCase) && (((Object)candidate).name.Contains("Pine_var10_LOD0", StringComparison.OrdinalIgnoreCase) || ((Object)candidate).name.Contains("Pine_var11_LOD0", StringComparison.OrdinalIgnoreCase))).ToArray();
		Transform[] array8 = ((IEnumerable<Transform>)componentsInChildren2).Where((Transform candidate) => (Object)(object)candidate != (Object)null && (((Object)candidate).name.StartsWith("NATIVE_TREE_", StringComparison.OrdinalIgnoreCase) || ((Object)candidate).name.StartsWith("NATIVE_PERIMETER_TREE_", StringComparison.OrdinalIgnoreCase)) && ((Object)candidate).name.Contains("pine_004_", StringComparison.OrdinalIgnoreCase)).ToArray();
		int num2 = Enumerable.Count(array7, (Transform candidate) => !((IEnumerable<MeshRenderer>)((Component)candidate).GetComponentsInChildren<MeshRenderer>(true)).Any((MeshRenderer renderer) => (Object)(object)renderer != (Object)null && ((Renderer)renderer).enabled && ((Component)renderer).gameObject.activeInHierarchy && ((Renderer)renderer).sharedMaterials != null && ((Il2CppArrayBase<Material>)(object)((Renderer)renderer).sharedMaterials).Length == 3 && (Object)(object)((Component)renderer).GetComponent<MeshFilter>() != (Object)null && (Object)(object)((Component)renderer).GetComponent<MeshFilter>().sharedMesh != (Object)null && ((Component)renderer).GetComponent<MeshFilter>().sharedMesh.subMeshCount == 3));
		int num3 = ((!((Object)(object)terrain == (Object)null)) ? Enumerable.Count(array6, (Transform marker) => IsInsideForestPlayableBounds(marker.position, terrain, 2f)) : 0);
		int num4 = 0;
		Transform[] array9 = array6;
		Ray val2 = default(Ray);
		RaycastHit val3 = default(RaycastHit);
		foreach (Transform val in array9)
		{
			((Ray)(ref val2))._002Ector(val.position + Vector3.up * 0.5f, Vector3.down);
			Collider[] array10 = array2;
			for (int num6 = 0; num6 < array10.Length; num6++)
			{
				if (array10[num6].Raycast(val2, ref val3, 1f))
				{
					num4++;
					break;
				}
			}
		}
		AstarPath.FindAstarPath();
		AstarPath astar = AstarPath.active;
		int num7 = ((!((Object)(object)astar == (Object)null) && astar.graphs != null) ? ((Il2CppArrayBase<NavGraph>)(object)astar.graphs).Length : 0);
		int num8 = ((!((Object)(object)astar == (Object)null)) ? Enumerable.Count(array6, (Transform marker) => astar.IsPointOnNavmesh(marker.position)) : 0);
		bool flag = array.Length >= 1000 && num == 0 && array2.Length != 0 && array3.Length == 32 && array4.Length == 4 && array5.Length == 0 && num3 == array6.Length && num4 == array6.Length && array7.Length == 36 && num2 == 0 && array8.Length == 0 && num7 > 0 && num8 == array6.Length;
		string text = "Forest package world contract: valid=" + flag + ", scene=" + ((Scene)(ref scene)).path + ", transforms=" + root.GetComponentsInChildren<Transform>(true).Length + ", renderers=" + componentsInChildren.Length + ", activeRenderers=" + array.Length + ", portableOrErrorShaderRenderers=" + num + ", activeColliders=" + array2.Length + ", groundedPveMarkers=" + num4 + "/" + array6.Length + ", pveMarkersInsidePlayableBounds=" + num3 + "/" + array6.Length + ", enemyMarkers=" + array3.Length + ", hvtMarkers=" + array4.Length + ", quarantinedPveMarkers=" + array5.Length + ", fullCrownPlayablePines=" + array7.Length + ", invalidFullCrownPines=" + num2 + ", legacyBarePines=" + array8.Length + ", astarGraphs=" + num7 + ", pveMarkersOnGraph=" + num8 + "/" + array6.Length + ", shaders=[" + string.Join(",", values) + "].";
		if (flag)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)text);
			}
		}
		else
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogError((object)text);
			}
		}
		if (array6.Length != 0 && num8 != array6.Length)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogError((object)"Forest PVE navigation contract is incomplete: authored enemy/HVT markers are grounded by physics but are not covered by a resident A* graph.");
			}
		}
		if (array6.Length != 0 && num3 != array6.Length)
		{
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogError((object)"Forest PVE containment contract failed: one or more enemy/HVT markers are outside the bullet-blocking playable wall clearance and were quarantined from the generic operation adapter.");
			}
		}
	}

	private static bool IsInsideForestPlayableBounds(Vector3 worldPosition, Terrain terrain, float clearance)
	{
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)terrain == (Object)null)
		{
			return false;
		}
		Vector3 position = ((Component)terrain).transform.position;
		float num = worldPosition.x - position.x + -47f;
		float num2 = worldPosition.z - position.z + -36f;
		if (num >= -35f + clearance && num <= 35f - clearance && num2 >= -22f + clearance)
		{
			return num2 <= 118f - clearance;
		}
		return false;
	}

	private void OnActiveSceneChanged(Scene previous, Scene current)
	{
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0018: Expected O, but got Unknown
		//IL_009e: Unknown result type (might be due to invalid IL or missing references)
		ManualLogSource val = log;
		if (val != null)
		{
			bool flag = default(bool);
			BepInExInfoLogInterpolatedStringHandler val2 = new BepInExInfoLogInterpolatedStringHandler(48, 4, ref flag);
			if (flag)
			{
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("Active scene changed: previous=");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<string>(((Scene)(ref previous)).name);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(" (");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(((Scene)(ref previous)).buildIndex);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("), current=");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<string>(((Scene)(ref current)).name);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(" (");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(((Scene)(ref current)).buildIndex);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(").");
			}
			val.LogInfo(val2);
		}
		if (IsForestTemplateScene(current) && ShouldUseForestForCurrentOperation())
		{
			PrimeOfficeSpawnAnchorsBeforeMapLoad(current);
		}
		ObserveActiveScene();
	}

	private void PrepareGameModeSpawnPath(string source, Scene preferredScene)
	{
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_0144: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		//IL_009e: Unknown result type (might be due to invalid IL or missing references)
		Scene scene = ((((Scene)(ref preferredScene)).IsValid() && ((Scene)(ref preferredScene)).isLoaded) ? preferredScene : FindLoadedTemplateScene());
		if (!IsForestTemplateScene(scene) || !ShouldUseForestForCurrentOperation())
		{
			return;
		}
		PrimeOfficeSpawnAnchorsBeforeMapLoad(scene);
		int num = ++gameModeSpawnHandoffCount;
		if ((Object)(object)mapRoot == (Object)null && IsStandaloneForestScene(scene))
		{
			mapRoot = ((IEnumerable<GameObject>)((Scene)(ref scene)).GetRootGameObjects()).FirstOrDefault((GameObject root) => (Object)(object)root != (Object)null && string.Equals(((Object)root).name, "MOD_UkrainianForest_Runtime", StringComparison.Ordinal));
			if ((Object)(object)mapRoot != (Object)null)
			{
				mapDestinationScene = scene;
			}
		}
		if (!((Object)(object)mapRoot != (Object)null) || !((Scene)(ref mapDestinationScene)).IsValid() || !((Scene)(ref mapDestinationScene)).isLoaded || !(((Scene)(ref mapDestinationScene)).handle == ((Scene)(ref scene)).handle) || !HasReadyStandaloneTerrain(mapRoot.transform))
		{
			if (num <= 8)
			{
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogInfo((object)("Game-mode spawn handoff prepared pre-map Office anchors: source=" + source + ", anchors=" + preMapOfficeSpawnAnchorCount + "."));
				}
			}
			return;
		}
		TransferSpawns(scene, mapRoot.transform, logResult: false);
		spawnSafetyFramesRemaining = Math.Max(spawnSafetyFramesRemaining, 18000);
		int num2 = GroundAirbornePlayerControllers(mapRoot.transform);
		if (num <= 12 || num2 > 0)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogInfo((object)("Game-mode spawn handoff applied: source=" + source + ", anchors=" + preMapOfficeSpawnAnchorCount + ", groundedExistingPlayers=" + num2 + ", mapReady=true."));
			}
		}
	}

	private bool AllowInfiltrationServerAllPlayersLoadedInstance()
	{
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		if (releasingForestPveAllPlayersLoaded)
		{
			return true;
		}
		if (!ShouldUseForestForCurrentOperation() || !IsPveModeEnabled())
		{
			return true;
		}
		if (!IsForestTemplateScene(FindLoadedTemplateScene()))
		{
			return true;
		}
		if (!forestGameplayReady || (Object)(object)mapRoot == (Object)null)
		{
			if (!deferredForestPveAllPlayersLoaded)
			{
				deferredForestPveAllPlayersLoaded = true;
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogInfo((object)"Forest PvE deferred InfiltrationManager.Server_AllPlayersLoaded until the replacement terrain and RaidManager points are ready.");
				}
			}
			return false;
		}
		PrepareNativeRaidManagerForForest(mapRoot.transform, requestSpawn: false);
		return true;
	}

	private bool AllowNativeRaidSpawnInstance()
	{
		if (!ShouldUseForestForCurrentOperation() || !IsPveModeEnabled())
		{
			return true;
		}
		if (nativeRaidForestSpawnInvocation)
		{
			return true;
		}
		suppressedNativeRaidSpawnCalls++;
		if (suppressedNativeRaidSpawnCalls <= 6)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Forest PvE suppressed a Georgia RaidManager population call until the grounded north-Forest points are released; call=" + suppressedNativeRaidSpawnCalls + "."));
			}
		}
		return false;
	}

	private void ReleaseDeferredForestPveAllPlayersLoaded()
	{
		if (!deferredForestPveAllPlayersLoaded || releasingForestPveAllPlayersLoaded || !forestGameplayReady || (Object)(object)mapRoot == (Object)null)
		{
			return;
		}
		Type type = ResolveLoadedTypeByExactName("InfiltrationManager");
		object obj = ((type == null) ? null : ReadReflectedMember(type, null, "instance"));
		MethodInfo methodInfo = ((type == null) ? null : AccessTools.Method(type, "Server_AllPlayersLoaded", Type.EmptyTypes, (Type[])null));
		if (obj == null || methodInfo == null)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)"Forest PvE could not release the deferred all-loaded transition because the live InfiltrationManager instance was unavailable.");
			}
			return;
		}
		try
		{
			if (PrepareNativeRaidManagerForForest(mapRoot.transform, requestSpawn: false))
			{
				releasingForestPveAllPlayersLoaded = true;
				deferredForestPveAllPlayersLoaded = false;
				methodInfo.Invoke(obj, null);
				ManualLogSource obj3 = log;
				if (obj3 != null)
				{
					obj3.LogInfo((object)"Forest PvE released the deferred native all-loaded transition after the replacement world and RaidManager points were ready.");
				}
			}
		}
		catch (Exception ex)
		{
			deferredForestPveAllPlayersLoaded = true;
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogError((object)("Forest PvE failed to release InfiltrationManager.Server_AllPlayersLoaded: " + ex.GetType().Name + ": " + ex.Message));
			}
		}
		finally
		{
			releasingForestPveAllPlayersLoaded = false;
		}
	}

	private unsafe void GroundLateNetworkPlayerObjectInstance(object networkOwner)
	{
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_00eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0110: Unknown result type (might be due to invalid IL or missing references)
		//IL_0115: Unknown result type (might be due to invalid IL or missing references)
		//IL_0119: Unknown result type (might be due to invalid IL or missing references)
		//IL_011e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0090: Unknown result type (might be due to invalid IL or missing references)
		//IL_0097: Unknown result type (might be due to invalid IL or missing references)
		//IL_013c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0141: Unknown result type (might be due to invalid IL or missing references)
		//IL_0143: Unknown result type (might be due to invalid IL or missing references)
		//IL_014a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0159: Unknown result type (might be due to invalid IL or missing references)
		//IL_0160: Unknown result type (might be due to invalid IL or missing references)
		//IL_0177: Unknown result type (might be due to invalid IL or missing references)
		//IL_0179: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_01eb: Unknown result type (might be due to invalid IL or missing references)
		if (networkOwner == null || !IsOwnedNetworkPlayerObject(networkOwner))
		{
			return;
		}
		GameObject val = ExtractGameObject(ReadReflectedMember(networkOwner.GetType(), networkOwner, "PlayerSpawnedObject") ?? networkOwner);
		if ((Object)(object)val == (Object)null || !val.activeInHierarchy)
		{
			return;
		}
		Scene scene = FindLoadedTemplateScene();
		if (!IsForestTemplateScene(scene) || !ShouldUseForestForCurrentOperation())
		{
			return;
		}
		bool flag = IsStandaloneForestScene(scene);
		bool flag2 = applied && (Object)(object)mapRoot != (Object)null && ((Scene)(ref mapDestinationScene)).IsValid() && ((Scene)(ref mapDestinationScene)).isLoaded && ((Scene)(ref mapDestinationScene)).handle == ((Scene)(ref scene)).handle && HasReadyStandaloneTerrain(mapRoot.transform);
		Transform val2 = null;
		Vector3 position;
		Quaternion rotation;
		if (!flag2)
		{
			if (flag)
			{
				return;
			}
			PrimeOfficeSpawnAnchorsBeforeMapLoad(scene);
			GetPreMapFfaSpawnPose(5, out position, out rotation);
		}
		else
		{
			val2 = FindClosestSpawnMarker(CollectSpawnSafetyMarkers(mapRoot.transform), val.transform.position, null);
			if ((Object)(object)val2 == (Object)null)
			{
				return;
			}
			position = GetGroundedSpawnPosition(mapRoot.transform, val2);
			rotation = val2.rotation;
			spawnSafetyFramesRemaining = Math.Max(spawnSafetyFramesRemaining, 18000);
		}
		Vector3 position2 = val.transform.position;
		if (position2.y >= position.y - 1.5f && position2.y <= position.y + 8f)
		{
			return;
		}
		try
		{
			val.transform.SetPositionAndRotation(position, rotation);
			ClearPlayerFallVelocity(val.transform);
			Physics.SyncTransforms();
			int num = NotifySmoothSyncOwnedTeleport(val.transform);
			BeginSpawnGroundHold(val.transform, position, rotation);
			ManualLogSource obj = log;
			if (obj != null)
			{
				string[] obj2 = new string[11]
				{
					"Late network-player spawn guard moved owned root from=", null, null, null, null, null, null, null, null, null,
					null
				};
				Vector3 val3 = position2;
				obj2[1] = ((object)(*(Vector3*)(&val3))/*cast due to constrained. prefix*/).ToString();
				obj2[2] = ", to=";
				val3 = position;
				obj2[3] = ((object)(*(Vector3*)(&val3))/*cast due to constrained. prefix*/).ToString();
				obj2[4] = ", marker=";
				obj2[5] = (((Object)(object)val2 == (Object)null) ? "pre-map fallback" : ((Object)val2).name);
				obj2[6] = ", forestReady=";
				obj2[7] = flag2.ToString();
				obj2[8] = ", smoothSyncTeleports=";
				obj2[9] = num.ToString();
				obj2[10] = ".";
				obj.LogInfo((object)string.Concat(obj2));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)("Late network-player spawn guard could not ground the owned root: " + ex.Message));
			}
		}
	}

	private static bool IsOwnedNetworkPlayerObject(object candidate)
	{
		Type type = candidate.GetType();
		string[] array = new string[2] { "isOwned", "hasAuthority" };
		foreach (string memberName in array)
		{
			object obj = ReadReflectedMember(type, candidate, memberName);
			if (obj is bool)
			{
				return (bool)obj;
			}
		}
		return false;
	}

	private static bool IsForestTemplateScene(Scene scene)
	{
		if (((Scene)(ref scene)).IsValid())
		{
			if (((Scene)(ref scene)).buildIndex != 30 && ((Scene)(ref scene)).buildIndex != 14 && !((Scene)(ref scene)).name.Equals("Georgia 1 Day", StringComparison.OrdinalIgnoreCase) && !((Scene)(ref scene)).name.Contains("PVP_Office", StringComparison.OrdinalIgnoreCase))
			{
				if (((Scene)(ref scene)).name.Contains("PVP", StringComparison.OrdinalIgnoreCase))
				{
					return ((Scene)(ref scene)).name.Contains("Office", StringComparison.OrdinalIgnoreCase);
				}
				return false;
			}
			return true;
		}
		return false;
	}

	private static bool IsForestHostOperationSceneName(string sceneName)
	{
		if (!string.IsNullOrWhiteSpace(sceneName))
		{
			if (!sceneName.Equals("Georgia 1 Day", StringComparison.OrdinalIgnoreCase) && !sceneName.Equals("PVP_Office", StringComparison.OrdinalIgnoreCase))
			{
				if (sceneName.Contains("PVP", StringComparison.OrdinalIgnoreCase))
				{
					return sceneName.Contains("Office", StringComparison.OrdinalIgnoreCase);
				}
				return false;
			}
			return true;
		}
		return false;
	}

	private void PrimeOfficeSpawnAnchorsBeforeMapLoad(Scene scene)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		if (!IsForestTemplateScene(scene) || preMapOfficeSpawnAnchorsPrimed)
		{
			return;
		}
		try
		{
			List<Vector3> list = CollectPreMapSpawnPositions();
			EnsurePreMapSpawnSupport(scene, list);
			int num = 0;
			num += PrimeOfficeTeamSpawnAnchors(scene, "Team 1 Spawns", 0);
			num += PrimeOfficeTeamSpawnAnchors(scene, "Team 2 Spawns", 2);
			num += PrimeOfficeFfaSpawnAnchors(scene);
			if (num > 0)
			{
				Physics.SyncTransforms();
				preMapOfficeSpawnAnchorsPrimed = true;
				preMapOfficeSpawnAnchorCount = num;
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogInfo((object)("Pre-map spawn handoff primed " + num + " Office anchors onto grounded forest coordinates; temporary invisible support pads=" + list.Count + "."));
				}
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("Pre-map Office spawn handoff could not prime: " + ex.Message));
			}
		}
	}

	private static List<Vector3> CollectPreMapSpawnPositions()
	{
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		List<Vector3> list = new List<Vector3>(44);
		Quaternion rotation;
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 5; j++)
			{
				GetPreMapTeamSpawnPose(i, j, out var position, out rotation);
				list.Add(position);
			}
		}
		for (int k = 0; k < 24; k++)
		{
			GetPreMapFfaSpawnPoseFromOrdinal(k, out var position2, out rotation);
			list.Add(position2);
		}
		return list;
	}

	private void EnsurePreMapSpawnSupport(Scene scene, List<Vector3> supportPositions)
	{
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_001f: Expected O, but got Unknown
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)preMapSpawnSupportRoot != (Object)null))
		{
			preMapSpawnSupportRoot = new GameObject("MOD_PreMapSpawnSupport");
			SceneManager.MoveGameObjectToScene(preMapSpawnSupportRoot, scene);
			for (int i = 0; i < supportPositions.Count; i++)
			{
				GameObject val = new GameObject("MOD_PreMapSpawnPad_" + i.ToString("00"));
				val.transform.SetParent(preMapSpawnSupportRoot.transform, false);
				val.transform.position = supportPositions[i];
				BoxCollider obj = val.AddComponent<BoxCollider>();
				obj.center = new Vector3(0f, -0.15f, 0f);
				obj.size = new Vector3(5.6f, 0.24f, 5.6f);
			}
		}
	}

	private void ReleasePreMapSpawnSupport()
	{
		if ((Object)(object)preMapSpawnSupportRoot != (Object)null)
		{
			Object.Destroy((Object)(object)preMapSpawnSupportRoot);
		}
		preMapSpawnSupportRoot = null;
	}

	private static int PrimeOfficeTeamSpawnAnchors(Scene scene, string rootName, int cluster)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00be: Unknown result type (might be due to invalid IL or missing references)
		Transform val = FindTransform(scene, rootName);
		if ((Object)(object)val == (Object)null)
		{
			return 0;
		}
		List<Transform> list = new List<Transform>(10);
		foreach (Transform componentsInChild in ((Component)val).GetComponentsInChildren<Transform>(true))
		{
			if ((Object)(object)componentsInChild.parent == (Object)(object)val && ((Object)componentsInChild).name.StartsWith("Spawn Point", StringComparison.OrdinalIgnoreCase))
			{
				list.Add(componentsInChild);
			}
		}
		list.Sort((Transform a, Transform b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
		int num = 0;
		for (int num2 = 0; num2 < list.Count && num2 < 10; num2++)
		{
			GetPreMapTeamSpawnPose(cluster + ((num2 >= 5) ? 1 : 0), num2 % 5, out var position, out var rotation);
			list[num2].SetPositionAndRotation(position, rotation);
			num++;
		}
		return num;
	}

	private static int PrimeOfficeFfaSpawnAnchors(Scene scene)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_0062: Unknown result type (might be due to invalid IL or missing references)
		Transform val = FindTransform(scene, "FFA GAME MODE");
		if ((Object)(object)val == (Object)null)
		{
			return 0;
		}
		int num = 0;
		foreach (Transform componentsInChild in ((Component)val).GetComponentsInChildren<Transform>(true))
		{
			if (!((Object)(object)componentsInChild.parent != (Object)(object)val))
			{
				int preMapFfaOrdinal = GetPreMapFfaOrdinal(GetFfaSpawnIndex(((Object)componentsInChild).name));
				if (preMapFfaOrdinal >= 0)
				{
					GetPreMapFfaSpawnPoseFromOrdinal(preMapFfaOrdinal, out var position, out var rotation);
					componentsInChild.SetPositionAndRotation(position, rotation);
					num++;
				}
			}
		}
		return num;
	}

	private static int GetPreMapFfaOrdinal(int spawnIndex)
	{
		if (spawnIndex >= 0 && spawnIndex <= 19)
		{
			return spawnIndex;
		}
		if (spawnIndex < 22 || spawnIndex > 25)
		{
			return -1;
		}
		return spawnIndex - 2;
	}

	private static void GetPreMapTeamSpawnPose(int cluster, int slot, out Vector3 position, out Quaternion rotation)
	{
		//IL_0080: Unknown result type (might be due to invalid IL or missing references)
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_0098: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00be: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f9: Unknown result type (might be due to invalid IL or missing references)
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		//IL_010f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
		float num = 0f;
		float num2 = 7f;
		float num3 = 0f;
		switch (cluster)
		{
		case 1:
			num = -7f;
			num2 = 12f;
			num3 = 8f;
			break;
		case 2:
			num2 = 89f;
			num3 = 180f;
			break;
		case 3:
			num = 7f;
			num2 = 84f;
			num3 = 188f;
			break;
		}
		Vector2 val = (Vector2)(slot switch
		{
			1 => new Vector2(-2.6f, 1.2f), 
			2 => new Vector2(2.6f, 1.2f), 
			3 => new Vector2(-1.8f, -1.6f), 
			4 => new Vector2(1.8f, -1.6f), 
			_ => Vector2.zero, 
		});
		float num4 = num + val.x;
		float num5 = num2 + val.y;
		position = new Vector3(num4, PreMapForestHeightAt(num4, num5) + 0.03f, num5);
		rotation = Quaternion.Euler(0f, num3, 0f);
	}

	private static void GetPreMapFfaSpawnPose(int spawnIndex, out Vector3 position, out Quaternion rotation)
	{
		int preMapFfaOrdinal = GetPreMapFfaOrdinal(spawnIndex);
		if (preMapFfaOrdinal < 0)
		{
			preMapFfaOrdinal = GetPreMapFfaOrdinal(5);
		}
		GetPreMapFfaSpawnPoseFromOrdinal(preMapFfaOrdinal, out position, out rotation);
	}

	private static void GetPreMapFfaSpawnPoseFromOrdinal(int ordinal, out Vector3 position, out Quaternion rotation)
	{
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Unknown result type (might be due to invalid IL or missing references)
		ordinal = Mathf.Clamp(ordinal, 0, 23);
		int num = ordinal / 2;
		float num2 = Mathf.Lerp(6f, 90f, (float)num / 11f);
		float num3 = PreMapLaneCenterAt(num2) + ((ordinal % 2 == 0) ? (-2.1f) : 2.1f);
		position = new Vector3(num3, PreMapForestHeightAt(num3, num2) + 0.03f, num2);
		rotation = Quaternion.Euler(0f, (ordinal % 2 == 0) ? 0f : 180f, 0f);
	}

	private static float PreMapLaneCenterAt(float z)
	{
		return 2.4f * Mathf.Sin(z * 0.11f) + 0.9f * Mathf.Sin(z * 0.24f);
	}

	private static float PreMapForestHeightAt(float x, float z)
	{
		float num = Mathf.Sin(z * 0.14f + x * 0.08f) * 0.72f + Mathf.Sin(x * 0.31f - z * 0.075f) * 0.42f + Mathf.Cos(z * 0.23f) * 0.24f;
		float num2 = PreMapGaussian(x + 8f, z - 23f, 8f, 13f) * 3.2f + PreMapGaussian(x - 7f, z - 47f, 9f, 16f) * 3.8f + PreMapGaussian(x + 9f, z - 72f, 8f, 14f) * 3.3f;
		float num3 = Mathf.Clamp01((Mathf.Abs(x) - 13f) / 4f);
		float num4 = num + num2 + num3 * num3 * 0.85f;
		float num5 = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.8f, 8f, Mathf.Abs(x - PreMapLaneCenterAt(z))));
		float num6 = Mathf.Lerp(num4, num4 * 0.22f, num5);
		float num7 = Mathf.Max(1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 14f, z)), 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3f, 14f, 96f - z)));
		return Mathf.Clamp(Mathf.Lerp(num6, 0f, num7 * 0.95f), -0.8f, 6.5f);
	}

	private static float PreMapGaussian(float x, float z, float radiusX, float radiusZ)
	{
		return Mathf.Exp((0f - (x * x / (radiusX * radiusX) + z * z / (radiusZ * radiusZ))) * 2.1f);
	}

	private void ApplyMap(Scene scene)
	{
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Expected O, but got Unknown
		//IL_008f: Unknown result type (might be due to invalid IL or missing references)
		if (!((Scene)(ref scene)).IsValid() || !((Scene)(ref scene)).isLoaded)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)"Forest map apply skipped because the target scene is invalid or unloaded.");
			}
			return;
		}
		applied = true;
		mapLoadInProgress = true;
		mapDestinationScene = scene;
		ManualLogSource obj2 = log;
		bool flag = default(bool);
		BepInExInfoLogInterpolatedStringHandler val = new BepInExInfoLogInterpolatedStringHandler(48, 3, ref flag);
		if (flag)
		{
			((BepInExLogInterpolatedStringHandler)val).AppendLiteral("Forest map target scene: name=");
			((BepInExLogInterpolatedStringHandler)val).AppendFormatted<string>(((Scene)(ref scene)).name);
			((BepInExLogInterpolatedStringHandler)val).AppendLiteral(", index=");
			((BepInExLogInterpolatedStringHandler)val).AppendFormatted<int>(((Scene)(ref scene)).buildIndex);
			((BepInExLogInterpolatedStringHandler)val).AppendLiteral(", handle=");
			((BepInExLogInterpolatedStringHandler)val).AppendFormatted<SceneHandle>(((Scene)(ref scene)).handle);
			((BepInExLogInterpolatedStringHandler)val).AppendLiteral(".");
		}
		obj2.LogInfo(val);
		if (!File.Exists(BundlePath))
		{
			log.LogError((object)("Forest bundle is missing: " + BundlePath));
			applied = false;
			mapLoadInProgress = false;
			return;
		}
		if (TryAdoptForestPrefabPrefetch())
		{
			PollMapLoad();
			return;
		}
		bundle = NativeAssetBundleLoader.LoadFromFile(BundlePath, out var diagnostic);
		log.LogInfo((object)("Forest raw bundle load: " + (string.IsNullOrWhiteSpace(diagnostic) ? "native MethodInfo path" : diagnostic)));
		if ((Object)(object)bundle == (Object)null)
		{
			log.LogError((object)("Forest raw AssetBundle load failed: " + diagnostic));
			FailMapLoad();
			return;
		}
		string text = FindForestPrefabName(bundle);
		if (text == null)
		{
			log.LogError((object)"Forest bundle has no UkrainianForestMap prefab.");
			FailMapLoad();
			return;
		}
		if (forcedSceneIndex >= 0)
		{
			string diagnostic2;
			GameObject val2 = NativeAssetBundleLoader.LoadGameObject(bundle, text, out diagnostic2);
			log.LogInfo((object)("Private force-scene prefab probe: " + (string.IsNullOrWhiteSpace(diagnostic2) ? "completed" : diagnostic2)));
			if ((Object)(object)val2 == (Object)null)
			{
				log.LogError((object)("Private force-scene prefab probe failed: " + diagnostic2));
				FailMapLoad();
			}
			else
			{
				ApplyLoadedPrefab(val2);
			}
			return;
		}
		prefabLoadRequest = NativeAssetBundleLoader.LoadGameObjectAsync(bundle, text, out var diagnostic3);
		log.LogInfo((object)("Forest prefab load started: " + (string.IsNullOrWhiteSpace(diagnostic3) ? "native async path" : diagnostic3)));
		if (prefabLoadRequest == null)
		{
			log.LogError((object)("Forest prefab load could not start: " + diagnostic3));
			FailMapLoad();
		}
		else
		{
			prefabLoadStartedAt = Time.realtimeSinceStartup;
			prefabLoadStallLogged = false;
		}
	}

	private void PollMapLoad()
	{
		//IL_025f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0265: Expected O, but got Unknown
		//IL_01ac: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b3: Expected O, but got Unknown
		//IL_0160: Unknown result type (might be due to invalid IL or missing references)
		//IL_0167: Expected O, but got Unknown
		if (!mapLoadInProgress)
		{
			return;
		}
		if (bundleLoadRequest != null)
		{
			if (!((AsyncOperation)bundleLoadRequest).isDone)
			{
				return;
			}
			bundle = bundleLoadRequest.assetBundle;
			bundleLoadRequest = null;
			if ((Object)(object)bundle == (Object)null)
			{
				log.LogError((object)"Forest AssetBundle request completed with a null bundle.");
				FailMapLoad();
				return;
			}
			log.LogInfo((object)"Forest bundle request completed.");
			string text = FindForestPrefabName(bundle);
			if (text == null)
			{
				log.LogError((object)"Forest bundle has no UkrainianForestMap prefab.");
				FailMapLoad();
				return;
			}
			prefabLoadRequest = NativeAssetBundleLoader.LoadGameObjectAsync(bundle, text, out var diagnostic);
			log.LogInfo((object)("Forest prefab load started: " + (string.IsNullOrWhiteSpace(diagnostic) ? "native async path" : diagnostic)));
			if (prefabLoadRequest == null)
			{
				log.LogError((object)("Forest prefab load could not start: " + diagnostic));
				FailMapLoad();
			}
		}
		else
		{
			if (prefabLoadRequest == null)
			{
				return;
			}
			if (!((AsyncOperation)prefabLoadRequest).isDone)
			{
				float num = ((prefabLoadStartedAt < 0f) ? 0f : Math.Max(0f, Time.realtimeSinceStartup - prefabLoadStartedAt));
				bool flag = default(bool);
				if (!prefabLoadStallLogged && num >= 5f)
				{
					prefabLoadStallLogged = true;
					ManualLogSource obj = log;
					BepInExWarningLogInterpolatedStringHandler val = new BepInExWarningLogInterpolatedStringHandler(113, 1, ref flag);
					if (flag)
					{
						((BepInExLogInterpolatedStringHandler)val).AppendLiteral("Forest prefab request is still pending after ");
						((BepInExLogInterpolatedStringHandler)val).AppendFormatted<float>(num, "F1");
						((BepInExLogInterpolatedStringHandler)val).AppendLiteral("s; leaving Operator's scene activation unblocked while it completes.");
					}
					obj.LogWarning(val);
				}
				if (num >= 20f)
				{
					ManualLogSource obj2 = log;
					BepInExErrorLogInterpolatedStringHandler val2 = new BepInExErrorLogInterpolatedStringHandler(90, 1, ref flag);
					if (flag)
					{
						((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("Forest prefab request exceeded the ");
						((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<float>(20f, "F0");
						((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("s safety timeout; retaining the stock PVP Office scene.");
					}
					obj2.LogError(val2);
					FailMapLoad();
				}
				return;
			}
			Object asset = prefabLoadRequest.asset;
			prefabLoadRequest = null;
			prefabLoadStartedAt = -1f;
			prefabLoadStallLogged = false;
			if (asset == (Object)null)
			{
				log.LogError((object)"Forest prefab request completed with a null asset.");
				FailMapLoad();
				return;
			}
			IntPtr intPtr = IL2CPP.Il2CppObjectBaseToPtr((Il2CppObjectBase)(object)asset);
			if (intPtr == IntPtr.Zero)
			{
				log.LogError((object)"Forest prefab request returned an object with a null native pointer.");
				FailMapLoad();
			}
			else
			{
				GameObject prefab = new GameObject(intPtr);
				ApplyLoadedPrefab(prefab);
			}
		}
	}

	private void ObserveOperationPrefabPrefetch()
	{
		if (forcedSceneIndex >= 0 || applied || mapLoadInProgress || Time.frameCount < operationPrefetchNextProbeFrame)
		{
			return;
		}
		operationPrefetchNextProbeFrame = Time.frameCount + 15;
		if (!operationPrefetchOperationsTypeResolved)
		{
			operationPrefetchOperationsTypeResolved = true;
			operationPrefetchOperationsType = AccessTools.TypeByName("OperationsManager");
		}
		Type type = operationPrefetchOperationsType;
		if (type == null)
		{
			return;
		}
		object obj = ReadReflectedMember(type, null, "singleton");
		if (obj == null)
		{
			return;
		}
		object obj2 = ReadReflectedMember(obj.GetType(), obj, "currentScene");
		string text = (obj2 as string) ?? obj2?.ToString();
		if (!string.Equals(text, operationPrefetchLastSceneName, StringComparison.OrdinalIgnoreCase))
		{
			operationPrefetchLastSceneName = text;
			if (IsForestHostOperationSceneName(text) && ShouldUseForestForCurrentOperation())
			{
				QueueForestPrefabPrefetch(text, "OperationsManager.currentScene poll");
			}
		}
	}

	private void QueueForestPrefabPrefetch(string sceneName, string source)
	{
		if (forcedSceneIndex < 0 && IsForestHostOperationSceneName(sceneName) && ShouldUseForestForCurrentOperation() && !applied && !mapLoadInProgress && !forestPrefabPrefetchQueued && forestPrefabPrefetchRequest == null && !((Object)(object)forestPrefabPrefetchBundle != (Object)null))
		{
			forestPrefabPrefetchQueued = true;
			forestPrefabPrefetchSource = source;
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Forest prefab prefetch queued: source=" + source + ", scene=" + sceneName + "."));
			}
		}
	}

	private void ProcessForestPrefabPrefetch()
	{
		//IL_031c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0323: Expected O, but got Unknown
		//IL_02b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ba: Expected O, but got Unknown
		//IL_0261: Unknown result type (might be due to invalid IL or missing references)
		//IL_0268: Expected O, but got Unknown
		if (forestPrefabPrefetchQueued)
		{
			forestPrefabPrefetchQueued = false;
			if (applied || mapLoadInProgress || forestPrefabPrefetchRequest != null || (Object)(object)forestPrefabPrefetchBundle != (Object)null)
			{
				return;
			}
			if (!File.Exists(BundlePath))
			{
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogWarning((object)("Forest prefab prefetch skipped because the bundle is missing: " + BundlePath));
				}
				forestPrefabPrefetchSource = null;
				return;
			}
			string diagnostic;
			AssetBundle val = NativeAssetBundleLoader.LoadFromFile(BundlePath, out diagnostic);
			if ((Object)(object)val == (Object)null)
			{
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogWarning((object)("Forest prefab prefetch could not open the bundle: " + diagnostic));
				}
				forestPrefabPrefetchSource = null;
				return;
			}
			string text = FindForestPrefabName(val);
			if (text == null)
			{
				ManualLogSource obj3 = log;
				if (obj3 != null)
				{
					obj3.LogWarning((object)"Forest prefab prefetch found no UkrainianForestMap prefab.");
				}
				try
				{
					val.Unload(false);
				}
				catch (Exception ex)
				{
					ManualLogSource obj4 = log;
					if (obj4 != null)
					{
						obj4.LogWarning((object)("Forest prefetch bundle unload warning: " + ex.Message));
					}
				}
				forestPrefabPrefetchSource = null;
				return;
			}
			string diagnostic2;
			AssetBundleRequest val2 = NativeAssetBundleLoader.LoadGameObjectAsync(val, text, out diagnostic2);
			if (val2 == null)
			{
				ManualLogSource obj5 = log;
				if (obj5 != null)
				{
					obj5.LogWarning((object)("Forest prefab prefetch could not start: " + diagnostic2));
				}
				try
				{
					val.Unload(false);
				}
				catch (Exception ex2)
				{
					ManualLogSource obj6 = log;
					if (obj6 != null)
					{
						obj6.LogWarning((object)("Forest prefetch bundle unload warning: " + ex2.Message));
					}
				}
				forestPrefabPrefetchSource = null;
				return;
			}
			forestPrefabPrefetchBundle = val;
			forestPrefabPrefetchRequest = val2;
			forestPrefabPrefetchStartedAt = Time.realtimeSinceStartup;
			forestPrefabPrefetchStallLogged = false;
			forestPrefabPrefetchReadyLogged = false;
			ManualLogSource obj7 = log;
			if (obj7 != null)
			{
				obj7.LogInfo((object)("Forest prefab prefetch started: source=" + (string.IsNullOrWhiteSpace(forestPrefabPrefetchSource) ? "unknown" : forestPrefabPrefetchSource) + ", " + (string.IsNullOrWhiteSpace(diagnostic2) ? "native async path" : diagnostic2) + "."));
			}
		}
		if (forestPrefabPrefetchRequest == null)
		{
			return;
		}
		float num = ((forestPrefabPrefetchStartedAt < 0f) ? 0f : Math.Max(0f, Time.realtimeSinceStartup - forestPrefabPrefetchStartedAt));
		bool flag = default(bool);
		if (!((AsyncOperation)forestPrefabPrefetchRequest).isDone)
		{
			ManualLogSource val3;
			if (!forestPrefabPrefetchStallLogged && num >= 5f)
			{
				forestPrefabPrefetchStallLogged = true;
				val3 = log;
				if (val3 != null)
				{
					BepInExInfoLogInterpolatedStringHandler val4 = new BepInExInfoLogInterpolatedStringHandler(91, 1, ref flag);
					if (flag)
					{
						((BepInExLogInterpolatedStringHandler)val4).AppendLiteral("Forest prefab prefetch is still pending after ");
						((BepInExLogInterpolatedStringHandler)val4).AppendFormatted<float>(num, "F1");
						((BepInExLogInterpolatedStringHandler)val4).AppendLiteral("s; PVP Office activation remains independent.");
					}
					val3.LogInfo(val4);
				}
			}
			if (!(num >= 20f))
			{
				return;
			}
			val3 = log;
			if (val3 != null)
			{
				BepInExWarningLogInterpolatedStringHandler val5 = new BepInExWarningLogInterpolatedStringHandler(97, 1, ref flag);
				if (flag)
				{
					((BepInExLogInterpolatedStringHandler)val5).AppendLiteral("Forest prefab prefetch exceeded the ");
					((BepInExLogInterpolatedStringHandler)val5).AppendFormatted<float>(20f, "F0");
					((BepInExLogInterpolatedStringHandler)val5).AppendLiteral("s safety timeout; a later PVP Office load may retry normally.");
				}
				val3.LogWarning(val5);
			}
			CancelForestPrefabPrefetch("prefetch safety timeout");
		}
		else
		{
			if (forestPrefabPrefetchReadyLogged)
			{
				return;
			}
			forestPrefabPrefetchReadyLogged = true;
			ManualLogSource val3 = log;
			if (val3 != null)
			{
				BepInExInfoLogInterpolatedStringHandler val4 = new BepInExInfoLogInterpolatedStringHandler(58, 1, ref flag);
				if (flag)
				{
					((BepInExLogInterpolatedStringHandler)val4).AppendLiteral("Forest prefab prefetch ready after ");
					((BepInExLogInterpolatedStringHandler)val4).AppendFormatted<float>(num, "F1");
					((BepInExLogInterpolatedStringHandler)val4).AppendLiteral("s; awaiting PVP Office.");
				}
				val3.LogInfo(val4);
			}
		}
	}

	private bool TryAdoptForestPrefabPrefetch()
	{
		//IL_00cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d2: Expected O, but got Unknown
		if ((Object)(object)forestPrefabPrefetchBundle == (Object)null || forestPrefabPrefetchRequest == null)
		{
			return false;
		}
		float num = ((forestPrefabPrefetchStartedAt < 0f) ? 0f : Math.Max(0f, Time.realtimeSinceStartup - forestPrefabPrefetchStartedAt));
		string text = (string.IsNullOrWhiteSpace(forestPrefabPrefetchSource) ? "unknown" : forestPrefabPrefetchSource);
		bundle = forestPrefabPrefetchBundle;
		prefabLoadRequest = forestPrefabPrefetchRequest;
		forestPrefabPrefetchBundle = null;
		forestPrefabPrefetchRequest = null;
		forestPrefabPrefetchQueued = false;
		forestPrefabPrefetchSource = null;
		forestPrefabPrefetchStartedAt = -1f;
		forestPrefabPrefetchStallLogged = false;
		forestPrefabPrefetchReadyLogged = false;
		prefabLoadStartedAt = Time.realtimeSinceStartup;
		prefabLoadStallLogged = false;
		ManualLogSource val = log;
		if (val != null)
		{
			bool flag = default(bool);
			BepInExInfoLogInterpolatedStringHandler val2 = new BepInExInfoLogInterpolatedStringHandler(72, 3, ref flag);
			if (flag)
			{
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("Forest prefab prefetch adopted by PVP Office: source=");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<string>(text);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", elapsed=");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<float>(num, "F1");
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("s, done=");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<bool>(((AsyncOperation)prefabLoadRequest).isDone);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(".");
			}
			val.LogInfo(val2);
		}
		return true;
	}

	private void CancelForestPrefabPrefetch(string reason)
	{
		AssetBundle val = forestPrefabPrefetchBundle;
		bool flag = forestPrefabPrefetchQueued || forestPrefabPrefetchRequest != null || (Object)(object)val != (Object)null;
		forestPrefabPrefetchQueued = false;
		forestPrefabPrefetchRequest = null;
		forestPrefabPrefetchBundle = null;
		forestPrefabPrefetchSource = null;
		forestPrefabPrefetchStartedAt = -1f;
		forestPrefabPrefetchStallLogged = false;
		forestPrefabPrefetchReadyLogged = false;
		if ((Object)(object)val != (Object)null)
		{
			try
			{
				val.Unload(false);
			}
			catch (Exception ex)
			{
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogWarning((object)("Forest prefetch bundle unload warning: " + ex.Message));
				}
			}
		}
		if (flag)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogInfo((object)("Forest prefab prefetch cancelled: " + reason + "."));
			}
		}
	}

	private string FindForestPrefabName(AssetBundle sourceBundle)
	{
		if ((Object)(object)sourceBundle == (Object)null)
		{
			return null;
		}
		return "assets/maps/ukrainianforest/ukrainianforestmap.prefab";
	}

	private void ApplyLoadedPrefab(GameObject prefab)
	{
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0083: Unknown result type (might be due to invalid IL or missing references)
		//IL_0097: Unknown result type (might be due to invalid IL or missing references)
		//IL_009c: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00db: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0127: Unknown result type (might be due to invalid IL or missing references)
		//IL_019b: Unknown result type (might be due to invalid IL or missing references)
		//IL_018e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0194: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_035a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0360: Expected O, but got Unknown
		if ((Object)(object)prefab == (Object)null)
		{
			log.LogError((object)"Forest prefab was null before instantiation.");
			FailMapLoad();
			return;
		}
		mapRoot = Object.Instantiate<GameObject>(prefab);
		if ((Object)(object)mapRoot == (Object)null)
		{
			log.LogError((object)"Forest prefab instantiated as null.");
			FailMapLoad();
			return;
		}
		mapLoadInProgress = false;
		forestGameplayReady = false;
		((Object)mapRoot).name = "MOD_UkrainianForest_Runtime";
		privateBoulderViewsCaptured = false;
		privateSandbagGroundViewsCaptured = false;
		Scene val = mapDestinationScene;
		if (!((Scene)(ref val)).IsValid() || !((Scene)(ref val)).isLoaded)
		{
			val = FindLoadedTemplateScene();
		}
		if (!((Scene)(ref val)).IsValid() || !((Scene)(ref val)).isLoaded)
		{
			log.LogError((object)"Forest prefab completed but no loaded PVP destination scene exists.");
			FailMapLoad();
			return;
		}
		mapDestinationScene = val;
		Scene sourceScene = mapRoot.scene;
		if (((Scene)(ref sourceScene)).handle != ((Scene)(ref val)).handle)
		{
			SceneManager.MoveGameObjectToScene(mapRoot, val);
		}
		try
		{
			if (!RebuildAndBindRuntimeTerrain(mapRoot))
			{
				mapRoot.SetActive(false);
				FailMapLoad();
				return;
			}
			LogMapPlacementDiagnostics(mapRoot, val);
			PositionPrivateOverviewCamera(mapRoot);
			RepairBundleMaterials(mapRoot);
			RepairNativeTerrainMaterials(mapRoot);
			if (IsFoliageContractAuditEnabled())
			{
				foliageContractAuditPass = 0;
				foliageContractAuditNextFrame = Time.frameCount + 1;
			}
			bool num = (Object)(object)mapRoot.transform.Find("NATIVE_DIRECT_FOLIAGE") != (Object)null;
			if (!num)
			{
				sourceScene = default(Scene);
				ApplyNativeGroundMaterial(sourceScene);
			}
			TransferSpawns(val, mapRoot.transform);
			ForcePlayableFoliageHighestDetail(mapRoot.transform);
			ConfigureForestVegetationVisionBlockers(mapRoot.transform);
			ConfigureNativeTerrainBrgGrassAudit(mapRoot.transform);
			BatchDirectGroundCover(mapRoot.transform);
			spawnSafetyFramesRemaining = 18000;
			spawnSafetyLocalRootDiagnostics = 0;
			nativeLocalSpawnMoveRequested = false;
			pveSetupQueued = IsPveModeEnabled();
			pveSetupAttempted = false;
			pveFallbackSpawnAttempted = false;
			pveSetupNextFrame = Time.frameCount + 300;
			pveSpawnVerificationFrame = -1;
			pveEnemyCount = 0;
			pveEnemySpawnMarkers.Clear();
			nativeRaidPveConfigured = false;
			nativeRaidPveSpawnRequested = false;
			nativeRaidDonorCleanupRequested = false;
			nativeRaidForestSpawnInvocation = false;
			suppressedNativeRaidSpawnCalls = 0;
			int num2 = GroundAirbornePlayerControllers(mapRoot.transform);
			ReleasePreMapSpawnSupport();
			if (num2 > 0)
			{
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogInfo((object)("Forest terrain handoff grounded pre-map local players=" + num2 + "."));
				}
			}
			DisableTemplateStaticGeometry(val, mapRoot.transform);
			DisableTemplateBoundaryRedirectors(val, mapRoot.transform);
			ConfigureCollisionOnlyForestBoundaries(mapRoot.transform);
			ConfigureOutdoorLighting(mapRoot.transform, val);
			if (IsForestTerrainSurfaceAuditEnabled())
			{
				terrainSurfaceAuditNextFrame = Time.frameCount + 180;
			}
			QueueAstarRefresh(mapRoot.transform);
			forestGameplayReady = true;
			if (IsPveModeEnabled())
			{
				PrepareNativeRaidManagerForForest(mapRoot.transform, requestSpawn: false);
				ReleaseDeferredForestPveAllPlayersLoaded();
			}
			ManualLogSource obj2 = log;
			bool flag = default(bool);
			BepInExInfoLogInterpolatedStringHandler val2 = new BepInExInfoLogInterpolatedStringHandler(63, 2, ref flag);
			if (flag)
			{
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("Ukrainian forest hilly terrain applied: renderers=");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(mapRoot.GetComponentsInChildren<Renderer>(true).Length);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", colliders=");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(mapRoot.GetComponentsInChildren<Collider>(true).Length);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(".");
			}
			obj2.LogInfo(val2);
			if (num)
			{
				if (IsDirectNativeMaterialTemplateRebindEnabled())
				{
					BeginDirectNativeMaterialRebind();
					log.LogInfo((object)"Direct native foliage bundle detected: queued private native-material-template experiment.");
				}
				else
				{
					log.LogInfo((object)"Direct native foliage bundle detected: using original game meshes/textures with audited per-material BotD profiles; no reference map is loaded into the playable scene.");
				}
			}
			else if (IsNativeDressingEnabled())
			{
				QueueNativeForestLoad();
			}
			else
			{
				log.LogInfo((object)"Native forest dressing is disabled by disable_native_dressing.flag or OPERATOR_UKRAINIAN_FOREST_NATIVE_DRESSING=0.");
			}
			CapturePrivateReviewCameraNow();
		}
		catch (Exception ex)
		{
			log.LogError((object)("Forest post-load setup failed; the stock PVP scene remains available: " + ex));
		}
	}

	private bool ConfigureForestVegetationVisionBlockers(Transform forestRoot)
	{
		//IL_00f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fb: Expected O, but got Unknown
		if ((Object)(object)forestRoot == (Object)null)
		{
			return false;
		}
		int num = LayerMask.NameToLayer("AI_VisionBlock");
		if (num < 0)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)"Forest vegetation sight cover was not enabled because OPERATOR exposes no AI_VisionBlock layer.");
			}
			return false;
		}
		int num2 = 0;
		int num3 = 0;
		foreach (Transform componentsInChild in ((Component)forestRoot).GetComponentsInChildren<Transform>(true))
		{
			if ((Object)(object)componentsInChild == (Object)null || !((Object)componentsInChild).name.Equals("AI Collider", StringComparison.OrdinalIgnoreCase) || ((Component)componentsInChild).gameObject.layer != num)
			{
				continue;
			}
			CapsuleCollider component = ((Component)componentsInChild).GetComponent<CapsuleCollider>();
			if (!((Object)(object)component == (Object)null))
			{
				num2++;
				((Collider)component).isTrigger = true;
				((Collider)component).enabled = true;
				((Component)componentsInChild).gameObject.SetActive(true);
				if (((Component)componentsInChild).gameObject.activeInHierarchy)
				{
					num3++;
				}
			}
		}
		if (num2 > 0)
		{
			Physics.SyncTransforms();
			ManualLogSource val = log;
			if (val != null)
			{
				bool flag = default(bool);
				BepInExInfoLogInterpolatedStringHandler val2 = new BepInExInfoLogInterpolatedStringHandler(109, 4, ref flag);
				if (flag)
				{
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("Forest vegetation sight cover enabled: authored=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(num2);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", activeInForestHierarchy=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(num3);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", expected=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(183);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", layer=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(num);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(":AI_VisionBlock.");
				}
				val.LogInfo(val2);
			}
			if (num2 == 183)
			{
				return num3 == num2;
			}
			return false;
		}
		ManualLogSource obj2 = log;
		if (obj2 != null)
		{
			obj2.LogWarning((object)"Forest vegetation contains no authored AI Collider children to enable.");
		}
		return false;
	}

	private void LogMapPlacementDiagnostics(GameObject root, Scene destination)
	{
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_0262: Unknown result type (might be due to invalid IL or missing references)
		//IL_0269: Expected O, but got Unknown
		//IL_0221: Unknown result type (might be due to invalid IL or missing references)
		//IL_0284: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d1: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			Il2CppArrayBase<Renderer> componentsInChildren = root.GetComponentsInChildren<Renderer>(true);
			Bounds val = default(Bounds);
			((Bounds)(ref val))._002Ector(root.transform.position, Vector3.zero);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				((Bounds)(ref val)).Encapsulate(componentsInChildren[i].bounds);
			}
			Camera main = Camera.main;
			string text = (((Object)(object)main == (Object)null) ? "<none>" : $"{((Object)main).name} pos={((Component)main).transform.position} forward={((Component)main).transform.forward} cullingMask={main.cullingMask}");
			string text2 = ((componentsInChildren.Length == 0) ? "<none>" : $"{((Object)((Component)componentsInChildren[0]).gameObject).name},enabled={componentsInChildren[0].enabled},active={((Component)componentsInChildren[0]).gameObject.activeInHierarchy},layer={((Component)componentsInChildren[0]).gameObject.layer},material={(((Object)(object)componentsInChildren[0].sharedMaterial == (Object)null) ? "<null>" : ((Object)componentsInChildren[0].sharedMaterial).name)}");
			List<string> list = new List<string>(8);
			foreach (Transform componentsInChild in root.GetComponentsInChildren<Transform>(true))
			{
				if (!((Object)(object)componentsInChild == (Object)(object)root.transform) && componentsInChild.childCount == 0)
				{
					if (list.Count >= 8)
					{
						break;
					}
					list.Add($"{((Object)componentsInChild).name}@{componentsInChild.position}");
				}
			}
			ManualLogSource val2 = log;
			if (val2 != null)
			{
				bool flag = default(bool);
				BepInExInfoLogInterpolatedStringHandler val3 = new BepInExInfoLogInterpolatedStringHandler(116, 8, ref flag);
				if (flag)
				{
					((BepInExLogInterpolatedStringHandler)val3).AppendLiteral("Forest placement: rootPos=");
					((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<Vector3>(root.transform.position);
					((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", active=");
					((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<bool>(root.activeInHierarchy);
					((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", boundsCenter=");
					((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<Vector3>(((Bounds)(ref val)).center);
					((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", boundsSize=");
					((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<Vector3>(((Bounds)(ref val)).size);
					((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", destination=");
					((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<string>(((Scene)(ref destination)).name);
					((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", camera=");
					((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<string>(text);
					((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", firstRenderer=");
					((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<string>(text2);
					((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", leafSample=");
					((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<string>(string.Join(";", list));
					((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(".");
				}
				val2.LogInfo(val3);
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)("Forest placement diagnostics failed: " + ex.Message));
			}
		}
	}

	private void PositionPrivateOverviewCamera(GameObject root)
	{
		//IL_0097: Unknown result type (might be due to invalid IL or missing references)
		//IL_009c: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0081: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0118: Unknown result type (might be due to invalid IL or missing references)
		//IL_011f: Expected O, but got Unknown
		//IL_016d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0356: Unknown result type (might be due to invalid IL or missing references)
		//IL_0423: Unknown result type (might be due to invalid IL or missing references)
		if (forcedSceneIndex < 0)
		{
			return;
		}
		try
		{
			bool flag = IsPrivateTreeCloseupReviewEnabled();
			bool flag2 = privateGroundReviewFrames >= 0;
			bool flag3 = string.Equals(Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_GROUND_VIEW"), "1", StringComparison.OrdinalIgnoreCase);
			if (!flag || !TryGetPrivateTreeCloseupPose(root, out var position, out var target, out var treeName))
			{
				treeName = string.Empty;
				position = root.transform.TransformPoint(flag3 ? new Vector3(0f, 2.35f, 13f) : (flag2 ? new Vector3(0f, 26f, -58f) : new Vector3(0f, 44f, -22f)));
				target = root.transform.TransformPoint(flag3 ? new Vector3(0.7f, 3f, 37f) : (flag2 ? new Vector3(1.5f, 2.5f, 34f) : new Vector3(0f, 4f, 52f)));
			}
			SetLayerRecursively(root.transform, 30);
			if ((Object)(object)privateReviewCamera == (Object)null)
			{
				GameObject val = new GameObject("MOD_PrivateForestReviewCamera");
				val.transform.SetParent(root.transform, false);
				privateReviewCamera = val.AddComponent<Camera>();
				val.AddComponent<HDAdditionalCameraData>();
				privateReviewCamera.clearFlags = (CameraClearFlags)2;
				privateReviewCamera.backgroundColor = new Color(0.19f, 0.31f, 0.43f, 1f);
				privateReviewCamera.fieldOfView = 58f;
				privateReviewCamera.nearClipPlane = 0.1f;
				privateReviewCamera.farClipPlane = 500f;
				privateReviewCamera.depth = 100f;
				privateReviewCamera.cullingMask = 1073741824;
			}
			privateReviewCamera.fieldOfView = (flag ? 46f : 58f);
			((Component)privateReviewCamera).transform.position = position;
			((Component)privateReviewCamera).transform.LookAt(target);
			((Behaviour)privateReviewCamera).enabled = true;
			privateProbeCamera = privateReviewCamera;
			Il2CppReferenceArray<Camera> allCameras = Camera.allCameras;
			foreach (Camera item in (Il2CppArrayBase<Camera>)(object)allCameras)
			{
				if ((Object)(object)item != (Object)null && (Object)(object)item != (Object)(object)privateReviewCamera)
				{
					((Behaviour)item).enabled = false;
				}
			}
			int num = 0;
			foreach (Canvas item2 in Resources.FindObjectsOfTypeAll<Canvas>())
			{
				if (!((Object)(object)item2 == (Object)null) && ((Behaviour)item2).enabled)
				{
					((Behaviour)item2).enabled = false;
					num++;
				}
			}
			if (privateOverviewCameraEnabled)
			{
				return;
			}
			privateOverviewCameraEnabled = true;
			RequestPrivateProbeScreenshot();
			List<string> list = new List<string>(((Il2CppArrayBase<Camera>)(object)allCameras).Length + 1);
			foreach (Camera item3 in (Il2CppArrayBase<Camera>)(object)allCameras)
			{
				if ((Object)(object)item3 != (Object)null)
				{
					list.Add($"{((Object)item3).name}:enabled={((Behaviour)item3).enabled}:pos={((Component)item3).transform.position}:depth={item3.depth}:target={(((Object)(object)item3.targetTexture == (Object)null) ? "screen" : "texture")}");
				}
			}
			list.Add($"{((Object)privateReviewCamera).name}:enabled={((Behaviour)privateReviewCamera).enabled}:pos={((Component)privateReviewCamera).transform.position}:depth={privateReviewCamera.depth}:target={(((Object)(object)privateReviewCamera.targetTexture == (Object)null) ? "screen" : "texture")}");
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)((flag ? ("Private LOD0 tree close-up camera positioned for visual validation; tree=" + treeName) : "Private overview camera positioned over the forest blockout for visual validation") + "; hiddenCanvases=" + num + ": " + string.Join(";", list)));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("Private overview camera positioning failed: " + ex.Message));
			}
		}
	}

	private bool IsPrivateTreeCloseupReviewEnabled()
	{
		if (forcedSceneIndex >= 0)
		{
			return File.Exists(Path.Combine(ModDirectory, "qa_tree_closeup.flag"));
		}
		return false;
	}

	private bool IsPrivateBoulderViewsEnabled()
	{
		if (forcedSceneIndex >= 0)
		{
			if (!string.Equals(Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_BOULDER_VIEWS"), "1", StringComparison.OrdinalIgnoreCase))
			{
				return File.Exists(Path.Combine(ModDirectory, "qa_boulder_views.flag"));
			}
			return true;
		}
		return false;
	}

	private bool IsPrivateSandbagGroundViewsEnabled()
	{
		if (forcedSceneIndex >= 0)
		{
			if (!string.Equals(Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_SANDBAG_GROUND"), "1", StringComparison.OrdinalIgnoreCase))
			{
				return File.Exists(Path.Combine(ModDirectory, "qa_sandbag_ground.flag"));
			}
			return true;
		}
		return false;
	}

	private static bool TryGetPrivateTreeCloseupPose(GameObject root, out Vector3 position, out Vector3 target, out string treeName)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0140: Unknown result type (might be due to invalid IL or missing references)
		//IL_0145: Unknown result type (might be due to invalid IL or missing references)
		//IL_011e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0110: Unknown result type (might be due to invalid IL or missing references)
		//IL_0115: Unknown result type (might be due to invalid IL or missing references)
		//IL_0153: Unknown result type (might be due to invalid IL or missing references)
		//IL_017a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0186: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_0205: Unknown result type (might be due to invalid IL or missing references)
		//IL_020a: Unknown result type (might be due to invalid IL or missing references)
		//IL_020f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0215: Unknown result type (might be due to invalid IL or missing references)
		//IL_0217: Unknown result type (might be due to invalid IL or missing references)
		//IL_0224: Unknown result type (might be due to invalid IL or missing references)
		//IL_0229: Unknown result type (might be due to invalid IL or missing references)
		//IL_022e: Unknown result type (might be due to invalid IL or missing references)
		position = Vector3.zero;
		target = Vector3.forward;
		treeName = string.Empty;
		if ((Object)(object)root == (Object)null)
		{
			return false;
		}
		Transform val = root.transform.Find("NATIVE_DIRECT_FOLIAGE");
		if ((Object)(object)val == (Object)null)
		{
			return false;
		}
		Transform val2 = null;
		for (int i = 0; i < val.childCount; i++)
		{
			Transform child = val.GetChild(i);
			if ((Object)(object)child != (Object)null && ((Object)child).name.StartsWith("NATIVE_TREE_000", StringComparison.OrdinalIgnoreCase))
			{
				val2 = child;
				break;
			}
		}
		if ((Object)(object)val2 == (Object)null)
		{
			for (int j = 0; j < val.childCount; j++)
			{
				Transform child2 = val.GetChild(j);
				if ((Object)(object)child2 != (Object)null && ((Object)child2).name.StartsWith("NATIVE_TREE_", StringComparison.OrdinalIgnoreCase))
				{
					val2 = child2;
					break;
				}
			}
		}
		if ((Object)(object)val2 == (Object)null)
		{
			return false;
		}
		bool flag = false;
		Bounds val3 = default(Bounds);
		foreach (Renderer componentsInChild in ((Component)val2).GetComponentsInChildren<Renderer>(true))
		{
			if (!((Object)(object)componentsInChild == (Object)null))
			{
				if (!flag)
				{
					val3 = componentsInChild.bounds;
					flag = true;
				}
				else
				{
					((Bounds)(ref val3)).Encapsulate(componentsInChild.bounds);
				}
			}
		}
		Vector3 position2 = val2.position;
		float num = (flag ? Mathf.Clamp(((Bounds)(ref val3)).size.y, 12f, 28f) : 20f);
		float num2 = (flag ? Mathf.Clamp(Mathf.Max(((Bounds)(ref val3)).extents.x, ((Bounds)(ref val3)).extents.z), 5.5f, 11f) : 8f);
		Vector3 val4 = ((position2.x <= root.transform.position.x) ? Vector3.right : Vector3.left);
		float num3 = Mathf.Clamp(num2 * 1.9f, 13.5f, 19f);
		position = position2 + val4 * num3 + new Vector3(0f, num * 0.3f, -5.5f);
		target = position2 + Vector3.up * (num * 0.52f);
		treeName = ((Object)val2).name;
		return true;
	}

	private static void SetLayerRecursively(Transform root, int layer)
	{
		if ((Object)(object)root == (Object)null)
		{
			return;
		}
		((Component)root).gameObject.layer = layer;
		foreach (Transform componentsInChild in ((Component)root).GetComponentsInChildren<Transform>(true))
		{
			if ((Object)(object)componentsInChild != (Object)null)
			{
				((Component)componentsInChild).gameObject.layer = layer;
			}
		}
	}

	private bool IsOfficialForestReferenceProbeEnabled()
	{
		if (forcedSceneIndex >= 0)
		{
			if (!string.Equals(Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_OFFICIAL_REFERENCE"), "1", StringComparison.OrdinalIgnoreCase))
			{
				return File.Exists(Path.Combine(ModDirectory, "qa_official_reference.flag"));
			}
			return true;
		}
		return false;
	}

	private bool IsOfficialForestMaterialAuditEnabled()
	{
		if (forcedSceneIndex >= 0)
		{
			if (!string.Equals(Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_OFFICIAL_MATERIAL_AUDIT"), "1", StringComparison.OrdinalIgnoreCase))
			{
				return File.Exists(Path.Combine(ModDirectory, "qa_official_material_audit.flag"));
			}
			return true;
		}
		return false;
	}

	private bool IsOfficialForestEnvironmentAuditEnabled()
	{
		if (forcedSceneIndex >= 0)
		{
			if (!string.Equals(Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_QA_OFFICIAL_ENVIRONMENT_AUDIT"), "1", StringComparison.OrdinalIgnoreCase))
			{
				return File.Exists(Path.Combine(ModDirectory, "qa_official_environment_audit.flag"));
			}
			return true;
		}
		return false;
	}

	private bool IsForestTerrainSurfaceAuditEnabled()
	{
		if (!string.Equals(Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_TERRAIN_SURFACE_AUDIT"), "1", StringComparison.OrdinalIgnoreCase))
		{
			return File.Exists(Path.Combine(ModDirectory, "terrain_surface_audit.flag"));
		}
		return true;
	}

	private void LogOfficialForestMaterialAudit(Scene sourceScene)
	{
		//IL_026d: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			List<string> list = new List<string>();
			foreach (Material item in Resources.FindObjectsOfTypeAll<Material>())
			{
				if (!((Object)(object)item == (Object)null) && IsOfficialForestMaterialName(((Object)item).name))
				{
					Shader shader = item.shader;
					string text = (((Object)(object)shader == (Object)null) ? "<null>" : ((Object)shader).name);
					bool flag = (Object)(object)shader != (Object)null && (Object)(object)Shader.Find(text) != (Object)null;
					list.Add(((Object)item).name + " | shader=" + text + " | shaderFindable=" + flag + " | " + DescribeAuditTexture(item, "_BaseColorMap") + " | " + DescribeAuditTexture(item, "_NormalMap") + " | " + DescribeAuditTexture(item, "_MaskMap") + " | " + DescribeAuditFloat(item, "_NormalScale") + " | " + DescribeAuditFloat(item, "_AlphaCutoff") + " | " + DescribeAuditFloat(item, "_Alpha_Cutoff_Far") + " | " + DescribeAuditFloat(item, "_Alpha_Cutoff_Far_Distance") + " | " + DescribeAuditFloat(item, "_TransmissionEnable") + " | " + DescribeAuditFloat(item, "_ANIM") + " | " + DescribeAuditFloat(item, "_WIND_BRANCH1") + " | " + DescribeAuditFloat(item, "_TreeAO"));
				}
			}
			list.Sort(StringComparer.OrdinalIgnoreCase);
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Official forest material audit: scene=" + ((Scene)(ref sourceScene)).name + ", matched=" + list.Count + "."));
			}
			foreach (string item2 in list)
			{
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogInfo((object)("Official material: " + item2));
				}
			}
			LogTerrainSurfaceAudit(sourceScene, null, "official-source");
		}
		catch (Exception ex)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)("Official forest material audit failed: " + ex));
			}
		}
	}

	private static bool IsOfficialForestMaterialName(string name)
	{
		return ContainsAny(name ?? string.Empty, "Oak_White", "Bark_Mat", "Bark_2_Mat", "branches_BakedWind", "Bush_Barberry", "Juniper_Bush", "MixedGrass", "FlatRock_01", "SandBag");
	}

	private static string DescribeAuditTexture(Material material, string property)
	{
		try
		{
			if ((Object)(object)material == (Object)null || !material.HasProperty(property))
			{
				return property + "=<absent>";
			}
			Texture texture = material.GetTexture(property);
			return property + "=" + (((Object)(object)texture == (Object)null) ? "<null>" : ((Object)texture).name);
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
			return ((Object)(object)material != (Object)null && material.HasProperty(property)) ? (property + "=" + material.GetFloat(property).ToString("F3")) : (property + "=<absent>");
		}
		catch
		{
			return property + "=<unreadable>";
		}
	}

	private void ProcessForestTerrainSurfaceAudit()
	{
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		if (!IsForestTerrainSurfaceAuditEnabled())
		{
			terrainSurfaceAuditNextFrame = 0;
		}
		else if (!((Object)(object)mapRoot == (Object)null) && terrainSurfaceAuditNextFrame > 0 && Time.frameCount >= terrainSurfaceAuditNextFrame)
		{
			terrainSurfaceAuditNextFrame = 0;
			LogTerrainSurfaceAudit(mapDestinationScene, mapRoot.transform, "custom-settled");
		}
	}

	private void LogTerrainSurfaceAudit(Scene scene, Transform preferredRoot, string scope)
	{
		//IL_024e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0253: Unknown result type (might be due to invalid IL or missing references)
		//IL_033f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0344: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			List<Terrain> list = new List<Terrain>();
			if ((Object)(object)preferredRoot != (Object)null)
			{
				foreach (Terrain componentsInChild in ((Component)preferredRoot).GetComponentsInChildren<Terrain>(true))
				{
					if ((Object)(object)componentsInChild != (Object)null)
					{
						list.Add(componentsInChild);
					}
				}
			}
			else if (((Scene)(ref scene)).IsValid() && ((Scene)(ref scene)).isLoaded)
			{
				foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref scene)).GetRootGameObjects())
				{
					foreach (Terrain componentsInChild2 in item.GetComponentsInChildren<Terrain>(true))
					{
						if ((Object)(object)componentsInChild2 != (Object)null)
						{
							list.Add(componentsInChild2);
						}
					}
				}
			}
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Terrain surface audit: scope=" + scope + ", scene=" + (((Scene)(ref scene)).IsValid() ? ((Scene)(ref scene)).name : "<invalid>") + ", terrains=" + list.Count + ", InTerraGlobals=[" + DescribeInTerraGlobalState() + "]."));
			}
			Texture2D val = null;
			if ((Object)(object)preferredRoot != (Object)null && (Object)(object)bundle != (Object)null)
			{
				val = NativeAssetBundleLoader.LoadTexture2D(bundle, "assets/maps/ukrainianforest/terrain/runtimepayload/ukrainianforest_expandedsurfaceweights_rgb.png", out var _);
			}
			foreach (Terrain item2 in list)
			{
				TerrainData terrainData = item2.terrainData;
				Material materialTemplate = item2.materialTemplate;
				Transform val2 = ((Component)item2).transform.Find("NATIVE_Ground_HillyTerrain_RenderFallback");
				Il2CppReferenceArray<TerrainLayer> val3 = (((Object)(object)terrainData == (Object)null) ? null : terrainData.terrainLayers);
				List<string> list2 = new List<string>();
				if (val3 != null)
				{
					for (int i = 0; i < ((Il2CppArrayBase<TerrainLayer>)(object)val3).Length; i++)
					{
						list2.Add(DescribeTerrainLayerForAudit(((Il2CppArrayBase<TerrainLayer>)(object)val3)[i], i));
					}
				}
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogInfo((object)("Terrain surface audit terrain: root=" + GetTransformHierarchyPath(((Component)item2).transform) + ", enabled=" + ((Behaviour)item2).enabled + ", materialType=" + ((object)item2.materialType/*cast due to constrained. prefix*/).ToString() + ", drawInstanced=" + item2.drawInstanced + ", drawTreesAndFoliage=" + item2.drawTreesAndFoliage + ", heightmapPixelError=" + item2.heightmapPixelError.ToString("F3") + ", basemapDistance=" + item2.basemapDistance.ToString("F3") + ", fallback=" + (((Object)(object)val2 == (Object)null) ? "<absent>" : ("active=" + ((Component)val2).gameObject.activeSelf + ",enabled=" + DescribeFallbackRendererEnabled(val2))) + ", size=" + (((Object)(object)terrainData == (Object)null) ? "<null>" : ((object)terrainData.size/*cast due to constrained. prefix*/).ToString()) + ", heightmap=" + ((!((Object)(object)terrainData == (Object)null)) ? terrainData.heightmapResolution : 0) + ", alphamap=" + ((!((Object)(object)terrainData == (Object)null)) ? terrainData.alphamapResolution : 0) + ", layerCount=" + (((Il2CppArrayBase<TerrainLayer>)(object)val3)?.Length ?? 0) + ", maskBackedHeightBlend=" + HasCompleteTerrainLayerMaskContract(terrainData) + ", material=[" + DescribeTerrainMaterialForAudit(materialTemplate) + "], layers=[" + string.Join("; ", list2) + "]."));
				}
				if ((Object)(object)val != (Object)null && (Object)(object)terrainData != (Object)null)
				{
					ManualLogSource obj3 = log;
					if (obj3 != null)
					{
						obj3.LogInfo((object)("Terrain surface audit weights: core=" + DescribeTerrainWeightPayloadSample(item2, val, 0f, 48f) + ", westWall=" + DescribeTerrainWeightPayloadSample(item2, val, -34f, 48f) + ", eastWall=" + DescribeTerrainWeightPayloadSample(item2, val, 34f, 48f) + ", southWall=" + DescribeTerrainWeightPayloadSample(item2, val, 0f, -21f) + ", northWall=" + DescribeTerrainWeightPayloadSample(item2, val, 0f, 117f) + ", westApron=" + DescribeTerrainWeightPayloadSample(item2, val, -46.9f, 48f) + ", eastApron=" + DescribeTerrainWeightPayloadSample(item2, val, 46.9f, 48f) + ", southApron=" + DescribeTerrainWeightPayloadSample(item2, val, 0f, -35.9f) + ", northApron=" + DescribeTerrainWeightPayloadSample(item2, val, 0f, 131.9f) + "."));
					}
				}
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogWarning((object)("Terrain surface audit failed: " + ex.GetType().Name + ": " + ex.Message));
			}
		}
	}

	private static string DescribeFallbackRendererEnabled(Transform fallback)
	{
		if ((Object)(object)fallback == (Object)null)
		{
			return "<absent>";
		}
		Renderer component = ((Component)fallback).GetComponent<Renderer>();
		if (!((Object)(object)component == (Object)null))
		{
			return component.enabled.ToString();
		}
		return "<no-renderer>";
	}

	private static string DescribeTerrainLayerForAudit(TerrainLayer layer, int index)
	{
		//IL_009a: Unknown result type (might be due to invalid IL or missing references)
		//IL_009f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c0: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)layer == (Object)null)
		{
			return "layer" + index + "=<null>";
		}
		return "layer" + index + "=" + ((Object)layer).name + "{diffuse=" + DescribeTerrainTexture((Texture)(object)layer.diffuseTexture) + ",normal=" + DescribeTerrainTexture((Texture)(object)layer.normalMapTexture) + ",mask=" + DescribeTerrainTexture((Texture)(object)layer.maskMapTexture) + ",tile=" + ((object)layer.tileSize/*cast due to constrained. prefix*/).ToString() + ",offset=" + ((object)layer.tileOffset/*cast due to constrained. prefix*/).ToString() + ",normalScale=" + layer.normalScale.ToString("F3") + ",metallic=" + layer.metallic.ToString("F3") + ",smoothness=" + layer.smoothness.ToString("F3") + "}";
	}

	private static string DescribeTerrainTexture(Texture texture)
	{
		if (!((Object)(object)texture == (Object)null))
		{
			return ((Object)texture).name;
		}
		return "<null>";
	}

	private static string DescribeTerrainMaterialForAudit(Material material)
	{
		if ((Object)(object)material == (Object)null)
		{
			return "<null>";
		}
		List<string> list = new List<string>
		{
			"name=" + ((Object)material).name,
			"shader=" + (((Object)(object)material.shader == (Object)null) ? "<null>" : ((Object)material.shader).name),
			"queue=" + material.renderQueue
		};
		string[] array = new string[22]
		{
			"_Smoothness", "_SmoothnessRemapMin", "_SmoothnessRemapMax", "_Metallic", "_MetallicRemapMin", "_MetallicRemapMax", "_ReceivesSSR", "_GlossyReflections", "_SpecularHighlights", "_EnableHeightBlend",
			"_HeightmapBlending", "_HeightTransition", "_Distance_HeightTransition", "_EnableInstancedPerPixelNormal", "_NormalScale", "_TerrainColorTintStrenght", "_TerrainNormalTintStrenght", "_MipMapLevel", "_Terrain_Parallax", "_TessellationFactor",
			"_TessellationFactorMinDistance", "_TessellationFactorMaxDistance"
		};
		foreach (string property in array)
		{
			list.Add(DescribeAuditFloat(material, property));
		}
		array = new string[4] { "_TerrainColorTintTexture", "_TerrainNormalTintTexture", "_TrackDetailTexture", "_TrackDetailNormalTexture" };
		foreach (string property2 in array)
		{
			list.Add(DescribeAuditTexture(material, property2));
		}
		array = new string[4] { "_TERRAIN_DISTANCEBLEND", "_TERRAIN_BLEND_HEIGHT", "_TERRAIN_INSTANCED_PERPIXEL_NORMAL", "_TESSELLATION_PHONG" };
		foreach (string text in array)
		{
			list.Add(text + "=" + material.IsKeywordEnabled(text));
		}
		list.Add("surfaceInputs=[" + DescribeTerrainMaterialSurfaceInputsForAudit(material) + "]");
		list.Add("surfaceKeywords=[" + DescribeTerrainMaterialSurfaceKeywordsForAudit(material) + "]");
		return string.Join(", ", list);
	}

	private static string DescribeTerrainMaterialSurfaceInputsForAudit(Material material)
	{
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)material == (Object)null || (Object)(object)material.shader == (Object)null)
		{
			return "<unavailable>";
		}
		List<string> list = new List<string>();
		try
		{
			Shader shader = material.shader;
			for (int i = 0; i < shader.GetPropertyCount(); i++)
			{
				string propertyName = shader.GetPropertyName(i);
				if (IsTerrainSurfaceAuditPropertyName(propertyName))
				{
					list.Add(DescribeTerrainMaterialSurfaceInputForAudit(material, propertyName, ((object)shader.GetPropertyType(i)/*cast due to constrained. prefix*/).ToString()));
				}
			}
		}
		catch (Exception ex)
		{
			list.Add("<enumeration-failed:" + ex.GetType().Name + ">");
		}
		if (list.Count != 0)
		{
			return string.Join("; ", list);
		}
		return "<none>";
	}

	private static string DescribeTerrainMaterialSurfaceInputForAudit(Material material, string property, string propertyType)
	{
		//IL_0086: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cc: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			return propertyType switch
			{
				"Texture" => property + ":" + propertyType + "=" + DescribeTerrainTexture(material.GetTexture(property)), 
				"Color" => property + ":" + propertyType + "=" + ((object)material.GetColor(property)/*cast due to constrained. prefix*/).ToString(), 
				"Vector" => property + ":" + propertyType + "=" + ((object)material.GetVector(property)/*cast due to constrained. prefix*/).ToString(), 
				_ => property + ":" + propertyType + "=" + material.GetFloat(property).ToString("F3"), 
			};
		}
		catch
		{
			return property + ":" + propertyType + "=<unreadable>";
		}
	}

	private static string DescribeTerrainMaterialSurfaceKeywordsForAudit(Material material)
	{
		if ((Object)(object)material == (Object)null)
		{
			return "<unavailable>";
		}
		try
		{
			Il2CppStringArray shaderKeywords = material.shaderKeywords;
			if (shaderKeywords == null || ((Il2CppArrayBase<string>)(object)shaderKeywords).Length == 0)
			{
				return "<none>";
			}
			List<string> list = new List<string>();
			foreach (string item in (Il2CppArrayBase<string>)(object)shaderKeywords)
			{
				if (IsTerrainSurfaceAuditPropertyName(item))
				{
					list.Add(item);
				}
			}
			return (list.Count == 0) ? "<none>" : string.Join("; ", list);
		}
		catch
		{
			return "<unreadable>";
		}
	}

	private static bool IsTerrainSurfaceAuditPropertyName(string value)
	{
		return ContainsAny(value ?? string.Empty, "smooth", "rough", "gloss", "spec", "metal", "ssr", "reflect", "wet", "puddle", "rain", "mask", "height", "blend", "normal", "tess", "terrain", "layer", "parallax", "ao");
	}

	private static string DescribeInTerraGlobalState()
	{
		List<string> list = new List<string>();
		string[] array = new string[3] { "_InTerra_GlobalWetness", "_InTerra_GlobalPuddles", "_InTerra_GlobalRaindropRipples" };
		foreach (string text in array)
		{
			try
			{
				list.Add(text + "=" + Shader.GetGlobalFloat(text).ToString("F3"));
			}
			catch
			{
				list.Add(text + "=<unreadable>");
			}
		}
		return string.Join(", ", list);
	}

	private static string DescribeTerrainWeightPayloadSample(Terrain terrain, Texture2D payload, float worldX, float worldZ)
	{
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		//IL_0074: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0090: Unknown result type (might be due to invalid IL or missing references)
		//IL_0092: Unknown result type (might be due to invalid IL or missing references)
		//IL_0099: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0135: Unknown result type (might be due to invalid IL or missing references)
		//IL_0158: Unknown result type (might be due to invalid IL or missing references)
		//IL_017c: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)terrain == (Object)null || (Object)(object)terrain.terrainData == (Object)null || (Object)(object)payload == (Object)null)
		{
			return "<unavailable>";
		}
		Vector3 position = ((Component)terrain).transform.position;
		Vector3 size = terrain.terrainData.size;
		if (size.x <= 0f || size.z <= 0f)
		{
			return "<invalid-terrain-size>";
		}
		float num = Mathf.Clamp01((worldX - position.x) / size.x);
		float num2 = Mathf.Clamp01((worldZ - position.z) / size.z);
		Color pixelBilinear = payload.GetPixelBilinear(num, num2);
		float num3 = pixelBilinear.r + pixelBilinear.g + pixelBilinear.b;
		if (num3 <= 1E-05f)
		{
			return "(" + worldX.ToString("F1") + "," + worldZ.ToString("F1") + ")=<empty>";
		}
		return "(" + worldX.ToString("F1") + "," + worldZ.ToString("F1") + ")=g" + (pixelBilinear.r / num3).ToString("F3") + "/d" + (pixelBilinear.g / num3).ToString("F3") + "/r" + (pixelBilinear.b / num3).ToString("F3");
	}

	private void LogOfficialForestEnvironmentAudit(Scene sourceScene)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		//IL_020a: Unknown result type (might be due to invalid IL or missing references)
		//IL_020f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0213: Unknown result type (might be due to invalid IL or missing references)
		//IL_021a: Unknown result type (might be due to invalid IL or missing references)
		//IL_026f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0274: Unknown result type (might be due to invalid IL or missing references)
		//IL_0295: Unknown result type (might be due to invalid IL or missing references)
		//IL_029a: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_02dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0383: Unknown result type (might be due to invalid IL or missing references)
		//IL_0388: Unknown result type (might be due to invalid IL or missing references)
		//IL_03a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_042e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0433: Unknown result type (might be due to invalid IL or missing references)
		//IL_0437: Unknown result type (might be due to invalid IL or missing references)
		//IL_043e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0458: Unknown result type (might be due to invalid IL or missing references)
		//IL_045e: Invalid comparison between Unknown and I4
		//IL_048b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0490: Unknown result type (might be due to invalid IL or missing references)
		//IL_04cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_04d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_04ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_04f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0524: Unknown result type (might be due to invalid IL or missing references)
		//IL_0529: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			LogOfficialLightingOwnershipAudit(sourceScene);
			int num = 0;
			Scene scene;
			foreach (Volume item in Resources.FindObjectsOfTypeAll<Volume>())
			{
				if ((Object)(object)item == (Object)null || (Object)(object)((Component)item).gameObject == (Object)null)
				{
					continue;
				}
				scene = ((Component)item).gameObject.scene;
				if (((Scene)(ref scene)).handle != ((Scene)(ref sourceScene)).handle)
				{
					continue;
				}
				num++;
				VolumeProfile val = item.sharedProfile ?? item.profile;
				List<string> list = new List<string>();
				if ((Object)(object)val != (Object)null && val.components != null)
				{
					Enumerator<VolumeComponent> enumerator2 = val.components.GetEnumerator();
					while (enumerator2.MoveNext())
					{
						VolumeComponent current2 = enumerator2.Current;
						if (!((Object)(object)current2 == (Object)null))
						{
							list.Add(DescribeOfficialVolumeComponent(current2));
						}
					}
				}
				list.Sort(StringComparer.OrdinalIgnoreCase);
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogInfo((object)("Official environment volume: name=" + ((Object)item).name + ", global=" + item.isGlobal + ", priority=" + item.priority.ToString("F3") + ", weight=" + item.weight.ToString("F3") + ", profile=" + (((Object)(object)val == (Object)null) ? "<null>" : ((Object)val).name) + ", components=[" + string.Join("; ", list) + "]."));
				}
			}
			int num2 = 0;
			foreach (LocalVolumetricFog item2 in Resources.FindObjectsOfTypeAll<LocalVolumetricFog>())
			{
				if ((Object)(object)item2 == (Object)null || (Object)(object)((Component)item2).gameObject == (Object)null)
				{
					continue;
				}
				scene = ((Component)item2).gameObject.scene;
				if (!(((Scene)(ref scene)).handle != ((Scene)(ref sourceScene)).handle))
				{
					num2++;
					LocalVolumetricFogArtistParameters parameters = item2.parameters;
					ManualLogSource obj2 = log;
					if (obj2 != null)
					{
						obj2.LogInfo((object)("Official local volumetric fog: name=" + ((Object)item2).name + ", position=" + ((object)((Component)item2).transform.position/*cast due to constrained. prefix*/).ToString() + ", scale=" + ((object)((Component)item2).transform.lossyScale/*cast due to constrained. prefix*/).ToString() + ", size=" + ((object)parameters.size/*cast due to constrained. prefix*/).ToString() + ", albedo=" + ((object)parameters.albedo/*cast due to constrained. prefix*/).ToString() + ", meanFreePath=" + parameters.meanFreePath.ToString("F3") + ", anisotropy=" + parameters.anisotropy.ToString("F3") + ", distanceFade=" + parameters.distanceFadeStart.ToString("F3") + "->" + parameters.distanceFadeEnd.ToString("F3") + ", positiveFade=" + ((object)parameters.positiveFade/*cast due to constrained. prefix*/).ToString() + ", negativeFade=" + ((object)parameters.negativeFade/*cast due to constrained. prefix*/).ToString() + "."));
					}
				}
			}
			List<string> list2 = new List<string>();
			foreach (Light item3 in Resources.FindObjectsOfTypeAll<Light>())
			{
				if ((Object)(object)item3 == (Object)null || (Object)(object)((Component)item3).gameObject == (Object)null)
				{
					continue;
				}
				scene = ((Component)item3).gameObject.scene;
				if (!(((Scene)(ref scene)).handle != ((Scene)(ref sourceScene)).handle))
				{
					HDAdditionalLightData component = ((Component)item3).GetComponent<HDAdditionalLightData>();
					if ((int)item3.type == 1 || !((Object)(object)component == (Object)null))
					{
						list2.Add(((Object)item3).name + " type=" + ((object)item3.type/*cast due to constrained. prefix*/).ToString() + " intensity=" + item3.intensity.ToString("F3") + " color=" + ((object)item3.color/*cast due to constrained. prefix*/).ToString() + " shadows=" + ((object)item3.shadows/*cast due to constrained. prefix*/).ToString() + (((Object)(object)component == (Object)null) ? string.Empty : (" hdUnit=" + ((object)component.lightUnit/*cast due to constrained. prefix*/).ToString() + " hdIntensity=" + component.intensity.ToString("F3") + " hdVolumetricDimmer=" + component.volumetricDimmer.ToString("F3") + " hdAngularDiameter=" + component.angularDiameter.ToString("F3"))));
					}
				}
			}
			list2.Sort(StringComparer.OrdinalIgnoreCase);
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogInfo((object)("Official environment audit complete: scene=" + ((Scene)(ref sourceScene)).name + ", volumes=" + num + ", localVolumetricFog=" + num2 + ", directionalOrHdLights=" + list2.Count + "."));
			}
			foreach (string item4 in list2)
			{
				ManualLogSource obj4 = log;
				if (obj4 != null)
				{
					obj4.LogInfo((object)("Official environment light: " + item4 + "."));
				}
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj5 = log;
			if (obj5 != null)
			{
				obj5.LogWarning((object)("Official forest environment audit failed: " + ex));
			}
		}
	}

	private void LogOfficialLightingOwnershipAudit(Scene sourceScene)
	{
		//IL_0046: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_0386: Unknown result type (might be due to invalid IL or missing references)
		//IL_038c: Invalid comparison between Unknown and I4
		//IL_03bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0439: Unknown result type (might be due to invalid IL or missing references)
		//IL_043e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0442: Unknown result type (might be due to invalid IL or missing references)
		//IL_0447: Unknown result type (might be due to invalid IL or missing references)
		//IL_04bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_04c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0518: Unknown result type (might be due to invalid IL or missing references)
		//IL_051d: Unknown result type (might be due to invalid IL or missing references)
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		foreach (Component item in Resources.FindObjectsOfTypeAll<Component>())
		{
			if ((Object)(object)item == (Object)null || (Object)(object)item.gameObject == (Object)null)
			{
				continue;
			}
			Scene scene = item.gameObject.scene;
			if (!(((Scene)(ref scene)).handle != ((Scene)(ref sourceScene)).handle))
			{
				string text = ((object)item).GetType().FullName ?? ((object)item).GetType().Name ?? string.Empty;
				string text2 = ((Object)item.gameObject).name ?? string.Empty;
				if (text.IndexOf("VectorTimeOfDay", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("SunSettings", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("StaticLightingSky", StringComparison.OrdinalIgnoreCase) >= 0 || text2.Equals("Nice Sun", StringComparison.OrdinalIgnoreCase))
				{
					list.Add("type=" + text + ", object=" + text2 + ", active=" + item.gameObject.activeInHierarchy + ", hierarchy=" + GetTransformHierarchyPath(item.transform));
				}
				if (text.IndexOf("Weather", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Rain", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("Sandstorm", StringComparison.OrdinalIgnoreCase) >= 0 || text2.IndexOf("Weather", StringComparison.OrdinalIgnoreCase) >= 0 || text2.IndexOf("Rain", StringComparison.OrdinalIgnoreCase) >= 0 || text2.IndexOf("Sandstorm", StringComparison.OrdinalIgnoreCase) >= 0 || text2.IndexOf("DustStorm", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					list2.Add("type=" + text + ", object=" + text2 + ", active=" + item.gameObject.activeInHierarchy + ", hierarchy=" + GetTransformHierarchyPath(item.transform));
				}
			}
		}
		list.Sort(StringComparer.OrdinalIgnoreCase);
		list2.Sort(StringComparer.OrdinalIgnoreCase);
		ManualLogSource obj = log;
		if (obj != null)
		{
			obj.LogInfo((object)("Official lighting-owner audit: scene=" + ((Scene)(ref sourceScene)).name + ", controllers=" + list.Count + ", weatherOnlyCandidates=" + list2.Count + "."));
		}
		foreach (string item2 in list)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogInfo((object)("Official lighting-owner component: " + item2 + "."));
			}
		}
		foreach (string item3 in list2)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogInfo((object)("Official weather/non-solar component: " + item3 + "."));
			}
		}
		foreach (GameObject item4 in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref sourceScene)).GetRootGameObjects())
		{
			foreach (Light componentsInChild in item4.GetComponentsInChildren<Light>(true))
			{
				if (!((Object)(object)componentsInChild == (Object)null) && (int)componentsInChild.type == 1 && string.Equals(((Object)((Component)componentsInChild).gameObject).name, "Nice Sun", StringComparison.OrdinalIgnoreCase))
				{
					HDAdditionalLightData component = ((Component)componentsInChild).GetComponent<HDAdditionalLightData>();
					float num = Mathf.Asin(Mathf.Clamp(0f - ((Component)componentsInChild).transform.forward.y, -1f, 1f)) * 57.29578f;
					ManualLogSource obj4 = log;
					if (obj4 != null)
					{
						string[] obj5 = new string[19]
						{
							"Official static sun audit: object=",
							((Object)((Component)componentsInChild).gameObject).name,
							", hierarchy=",
							GetTransformHierarchyPath(((Component)componentsInChild).transform),
							", rotation=",
							null,
							null,
							null,
							null,
							null,
							null,
							null,
							null,
							null,
							null,
							null,
							null,
							null,
							null
						};
						Quaternion rotation = ((Component)componentsInChild).transform.rotation;
						obj5[5] = ((object)((Quaternion)(ref rotation)).eulerAngles/*cast due to constrained. prefix*/).ToString();
						obj5[6] = ", solarElevation=";
						obj5[7] = num.ToString("F3");
						obj5[8] = ", intensity=";
						obj5[9] = componentsInChild.intensity.ToString("F3");
						obj5[10] = ", colorTemperature=";
						obj5[11] = componentsInChild.colorTemperature.ToString("F1");
						obj5[12] = ", shadows=";
						obj5[13] = ((object)componentsInChild.shadows/*cast due to constrained. prefix*/).ToString();
						obj5[14] = ", components=[";
						obj5[15] = DescribeNativeLightComponentChain(((Component)componentsInChild).gameObject);
						obj5[16] = "]";
						obj5[17] = (((Object)(object)component == (Object)null) ? string.Empty : (", hdUnit=" + ((object)component.lightUnit/*cast due to constrained. prefix*/).ToString() + ", hdIntensity=" + component.intensity.ToString("F3") + ", hdVolumetricDimmer=" + component.volumetricDimmer.ToString("F3") + ", hdAngularDiameter=" + component.angularDiameter.ToString("F3")));
						obj5[18] = ".";
						obj4.LogInfo((object)string.Concat(obj5));
					}
				}
			}
		}
	}

	private static string GetTransformHierarchyPath(Transform transform)
	{
		if ((Object)(object)transform == (Object)null)
		{
			return "<null>";
		}
		List<string> list = new List<string>();
		Transform val = transform;
		while ((Object)(object)val != (Object)null)
		{
			list.Add(((Object)val).name ?? "<unnamed>");
			val = val.parent;
		}
		list.Reverse();
		return string.Join("/", list);
	}

	private static string DescribeOfficialVolumeComponent(VolumeComponent component)
	{
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_010e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0113: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			string text = DescribeOfficialVolumeParameters(component);
			Exposure val = ((Il2CppObjectBase)component).TryCast<Exposure>();
			if ((Object)(object)val != (Object)null)
			{
				return "Exposure(active=" + ((VolumeComponent)val).active + ", mode=" + ((object)((VolumeParameter<ExposureMode>)(object)val.mode).value/*cast due to constrained. prefix*/).ToString() + ", fixed=" + ((VolumeParameter<float>)(object)val.fixedExposure).value.ToString("F3") + ", compensation=" + ((VolumeParameter<float>)(object)val.compensation).value.ToString("F3") + ", parameters=[" + text + "])";
			}
			Tonemapping val2 = ((Il2CppObjectBase)component).TryCast<Tonemapping>();
			if ((Object)(object)val2 != (Object)null)
			{
				return "Tonemapping(active=" + ((VolumeComponent)val2).active + ", mode=" + ((object)((VolumeParameter<TonemappingMode>)(object)val2.mode).value/*cast due to constrained. prefix*/).ToString() + ", fullACES=" + ((VolumeParameter<bool>)(object)val2.useFullACES).value + ", parameters=[" + text + "])";
			}
			Bloom val3 = ((Il2CppObjectBase)component).TryCast<Bloom>();
			if ((Object)(object)val3 != (Object)null)
			{
				return "Bloom(active=" + ((VolumeComponent)val3).active + ", intensity=" + ((VolumeParameter<float>)(object)val3.intensity).value.ToString("F3") + ", threshold=" + ((VolumeParameter<float>)(object)val3.threshold).value.ToString("F3") + ", scatter=" + ((VolumeParameter<float>)(object)val3.scatter).value.ToString("F3") + ", parameters=[" + text + "])";
			}
			ScreenSpaceLensFlare val4 = ((Il2CppObjectBase)component).TryCast<ScreenSpaceLensFlare>();
			if ((Object)(object)val4 != (Object)null)
			{
				return "ScreenSpaceLensFlare(active=" + ((VolumeComponent)val4).active + ", intensity=" + ((VolumeParameter<float>)(object)val4.intensity).value.ToString("F3") + ", bloomMip=" + ((VolumeParameter<int>)(object)val4.bloomMip).value.ToString("F3") + ", parameters=[" + text + "])";
			}
			ColorAdjustments val5 = ((Il2CppObjectBase)component).TryCast<ColorAdjustments>();
			if ((Object)(object)val5 != (Object)null)
			{
				return "ColorAdjustments(active=" + ((VolumeComponent)val5).active + ", postExposure=" + ((VolumeParameter<float>)(object)val5.postExposure).value.ToString("F3") + ", contrast=" + ((VolumeParameter<float>)(object)val5.contrast).value.ToString("F3") + ", saturation=" + ((VolumeParameter<float>)(object)val5.saturation).value.ToString("F3") + ", parameters=[" + text + "])";
			}
			WhiteBalance val6 = ((Il2CppObjectBase)component).TryCast<WhiteBalance>();
			if ((Object)(object)val6 != (Object)null)
			{
				return "WhiteBalance(active=" + ((VolumeComponent)val6).active + ", temperature=" + ((VolumeParameter<float>)(object)val6.temperature).value.ToString("F3") + ", tint=" + ((VolumeParameter<float>)(object)val6.tint).value.ToString("F3") + ", parameters=[" + text + "])";
			}
			return ((object)component).GetType().Name + "(active=" + component.active + ", parameters=[" + text + "])";
		}
		catch
		{
			return ((object)component).GetType().Name + "(unreadable)";
		}
	}

	private static string DescribeOfficialVolumeParameters(VolumeComponent component)
	{
		if ((Object)(object)component == (Object)null)
		{
			return "<null>";
		}
		try
		{
			List<string> list = new List<string>();
			FieldInfo[] fields = ((object)component).GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (FieldInfo fieldInfo in fields)
			{
				if (fieldInfo == null || fieldInfo.IsStatic)
				{
					continue;
				}
				VolumeParameter val = null;
				try
				{
					object? value = fieldInfo.GetValue(component);
					val = (VolumeParameter)((value is VolumeParameter) ? value : null);
				}
				catch
				{
				}
				if (val != null)
				{
					object obj2 = null;
					try
					{
						PropertyInfo property = ((object)val).GetType().GetProperty("value", BindingFlags.Instance | BindingFlags.Public);
						obj2 = ((property == null) ? null : property.GetValue(val, null));
					}
					catch
					{
						obj2 = "<unreadable>";
					}
					list.Add(fieldInfo.Name + "={override=" + val.overrideState + ", value=" + DescribeOfficialVolumeParameterValue(obj2) + "}");
				}
			}
			list.Sort(StringComparer.Ordinal);
			return (list.Count == 0) ? "<no-readable-parameters>" : string.Join(", ", list);
		}
		catch
		{
			return "<parameter-audit-failed>";
		}
	}

	private static string DescribeOfficialVolumeParameterValue(object value)
	{
		if (value == null)
		{
			return "<null>";
		}
		try
		{
			Object val = (Object)((value is Object) ? value : null);
			if (val != null)
			{
				return (val == (Object)null) ? "<destroyed>" : (((object)val).GetType().Name + ":" + (val.name ?? "<unnamed>"));
			}
			string text = value.ToString() ?? "<null>";
			return (text.Length <= 160) ? text : (text.Substring(0, 157) + "...");
		}
		catch
		{
			return "<unreadable>";
		}
	}

	private unsafe void CaptureOfficialForestReference(Scene sourceScene)
	{
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0591: Unknown result type (might be due to invalid IL or missing references)
		//IL_0599: Unknown result type (might be due to invalid IL or missing references)
		//IL_05c6: Unknown result type (might be due to invalid IL or missing references)
		//IL_05d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0138: Unknown result type (might be due to invalid IL or missing references)
		//IL_017c: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ec: Expected O, but got Unknown
		//IL_01ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_0196: Unknown result type (might be due to invalid IL or missing references)
		//IL_019b: Unknown result type (might be due to invalid IL or missing references)
		//IL_019e: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_021d: Unknown result type (might be due to invalid IL or missing references)
		//IL_025e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0263: Unknown result type (might be due to invalid IL or missing references)
		//IL_0267: Unknown result type (might be due to invalid IL or missing references)
		//IL_026c: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_027a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0286: Unknown result type (might be due to invalid IL or missing references)
		//IL_02dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_02eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f0: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0300: Unknown result type (might be due to invalid IL or missing references)
		//IL_031f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0324: Unknown result type (might be due to invalid IL or missing references)
		//IL_0329: Unknown result type (might be due to invalid IL or missing references)
		//IL_036e: Unknown result type (might be due to invalid IL or missing references)
		//IL_037c: Unknown result type (might be due to invalid IL or missing references)
		//IL_038d: Unknown result type (might be due to invalid IL or missing references)
		//IL_039e: Unknown result type (might be due to invalid IL or missing references)
		//IL_03be: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0339: Unknown result type (might be due to invalid IL or missing references)
		//IL_0345: Unknown result type (might be due to invalid IL or missing references)
		//IL_03e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_03f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_0408: Unknown result type (might be due to invalid IL or missing references)
		//IL_040d: Unknown result type (might be due to invalid IL or missing references)
		//IL_041a: Expected O, but got Unknown
		//IL_0447: Unknown result type (might be due to invalid IL or missing references)
		//IL_044e: Expected O, but got Unknown
		//IL_046a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0514: Unknown result type (might be due to invalid IL or missing references)
		//IL_0516: Unknown result type (might be due to invalid IL or missing references)
		if (!IsOfficialForestReferenceProbeEnabled())
		{
			return;
		}
		GameObject val = null;
		Camera val2 = null;
		bool flag = false;
		RenderTexture targetTexture = null;
		CameraClearFlags clearFlags = (CameraClearFlags)1;
		Color backgroundColor = Color.black;
		float fieldOfView = 60f;
		float nearClipPlane = 0.3f;
		float farClipPlane = 1000f;
		int cullingMask = -1;
		Vector3 position = default(Vector3);
		Quaternion rotation = Quaternion.identity;
		RenderTexture val3 = null;
		Texture2D val4 = null;
		RenderTexture active = RenderTexture.active;
		try
		{
			GameObject val5 = FindRoot(sourceScene, "TREES_GENERATED");
			Bounds selectedBounds = default(Bounds);
			int selectedRendererCount = 0;
			string selectedMaterials = string.Empty;
			Transform val6 = null;
			bool flag2 = false;
			if ((Object)(object)val5 != (Object)null)
			{
				val6 = FindOfficialForestReferenceTree(val5.transform, out selectedBounds, out selectedRendererCount, out selectedMaterials);
			}
			if ((Object)(object)val6 == (Object)null && (Object)(object)val5 != (Object)null)
			{
				val6 = FindOfficialForestReferenceBatchedTree(val5.transform, out selectedBounds, out selectedMaterials);
				flag2 = (Object)(object)val6 != (Object)null;
			}
			Terrain selectedTerrain = null;
			string text;
			if ((Object)(object)val6 != (Object)null)
			{
				if (!flag2)
				{
					foreach (LODGroup componentsInChild in ((Component)val6).GetComponentsInChildren<LODGroup>(true))
					{
						if ((Object)(object)componentsInChild != (Object)null)
						{
							componentsInChild.ForceLOD(0);
						}
					}
				}
				text = (flag2 ? ("BRG " + ((Object)val6).name) : ((Object)val6).name);
			}
			else
			{
				if (!TryFindOfficialForestReferenceTerrain(sourceScene, out selectedTerrain, out selectedBounds))
				{
					ManualLogSource obj = log;
					if (obj != null)
					{
						obj.LogWarning((object)"Official forest reference probe found no ordinary tree renderer and no usable source terrain. The official map may be using a BRG-only terrain setup.");
					}
					return;
				}
				selectedRendererCount = 0;
				selectedMaterials = "native BRG foliage (terrain-framed capture)";
				text = "BRG foliage near " + ((Object)selectedTerrain).name;
			}
			val2 = FindOfficialForestReferenceCamera(sourceScene);
			if ((Object)(object)val2 != (Object)null)
			{
				flag = true;
				targetTexture = val2.targetTexture;
				clearFlags = val2.clearFlags;
				backgroundColor = val2.backgroundColor;
				fieldOfView = val2.fieldOfView;
				nearClipPlane = val2.nearClipPlane;
				farClipPlane = val2.farClipPlane;
				cullingMask = val2.cullingMask;
				position = ((Component)val2).transform.position;
				rotation = ((Component)val2).transform.rotation;
			}
			else
			{
				val = new GameObject("MOD_OfficialForestReferenceCamera");
				SceneManager.MoveGameObjectToScene(val, sourceScene);
				val2 = val.AddComponent<Camera>();
				val.AddComponent<HDAdditionalCameraData>();
			}
			val2.clearFlags = (CameraClearFlags)2;
			val2.backgroundColor = new Color(0.19f, 0.31f, 0.43f, 1f);
			val2.fieldOfView = 58f;
			val2.nearClipPlane = 0.1f;
			val2.farClipPlane = 500f;
			val2.cullingMask = -1;
			Vector3 val7 = new Vector3(0.73f, 0f, -0.68f);
			Vector3 normalized = ((Vector3)(ref val7)).normalized;
			float num = (((Object)(object)val6 != (Object)null) ? Mathf.Max(8f, Mathf.Max(((Bounds)(ref selectedBounds)).size.x, ((Bounds)(ref selectedBounds)).size.z) * 1.35f) : Mathf.Clamp(Mathf.Max(((Bounds)(ref selectedBounds)).size.x, ((Bounds)(ref selectedBounds)).size.z) * 0.055f, 30f, 65f));
			Vector3 val8 = ((Bounds)(ref selectedBounds)).center - normalized * num;
			Vector3 val9 = ((Bounds)(ref selectedBounds)).center + Vector3.up * Mathf.Clamp(((Bounds)(ref selectedBounds)).size.y * 0.13f, 1.5f, 4.5f);
			if ((Object)(object)val6 != (Object)null)
			{
				val8.y = ((Bounds)(ref selectedBounds)).min.y + Mathf.Clamp(((Bounds)(ref selectedBounds)).size.y * 0.16f, 1.8f, 3.2f);
			}
			else
			{
				float num2 = selectedTerrain.SampleHeight(val8) + ((Component)selectedTerrain).transform.position.y;
				float num3 = selectedTerrain.SampleHeight(((Bounds)(ref selectedBounds)).center) + ((Component)selectedTerrain).transform.position.y;
				val8.y = num2 + 2f;
				((Vector3)(ref val9))._002Ector(((Bounds)(ref selectedBounds)).center.x, num3 + 4f, ((Bounds)(ref selectedBounds)).center.z);
			}
			((Component)val2).transform.position = val8;
			((Component)val2).transform.LookAt(val9);
			val3 = new RenderTexture(1280, 720, 24, (RenderTextureFormat)0)
			{
				name = "MOD_OfficialForestReferenceCapture"
			};
			val3.Create();
			val2.targetTexture = val3;
			val2.Render();
			RenderTexture.active = val3;
			val4 = new Texture2D(((Texture)val3).width, ((Texture)val3).height, (TextureFormat)3, false);
			val4.ReadPixels(new Rect(0f, 0f, (float)((Texture)val3).width, (float)((Texture)val3).height), 0, 0);
			val4.Apply();
			string text2 = Path.Combine(ModDirectory, "private_official_forest_reference.png");
			File.WriteAllBytes(text2, Il2CppArrayBase<byte>.op_Implicit((Il2CppArrayBase<byte>)(object)ImageConversion.EncodeToPNG(val4)));
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				string[] obj3 = new string[15]
				{
					"Official forest reference screenshot saved: ",
					text2,
					"; target=",
					text,
					"; residentCamera=",
					flag.ToString(),
					"; camera=",
					((Object)val2).name,
					"; renderers=",
					selectedRendererCount.ToString(),
					"; bounds=",
					null,
					null,
					null,
					null
				};
				Bounds val10 = selectedBounds;
				obj3[11] = ((object)(*(Bounds*)(&val10))/*cast due to constrained. prefix*/).ToString();
				obj3[12] = "; materials=";
				obj3[13] = selectedMaterials;
				obj3[14] = ".";
				obj2.LogInfo((object)string.Concat(obj3));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogWarning((object)("Official forest reference probe failed: " + ex.Message));
			}
		}
		finally
		{
			RenderTexture.active = active;
			if (flag && (Object)(object)val2 != (Object)null)
			{
				val2.targetTexture = targetTexture;
				val2.clearFlags = clearFlags;
				val2.backgroundColor = backgroundColor;
				val2.fieldOfView = fieldOfView;
				val2.nearClipPlane = nearClipPlane;
				val2.farClipPlane = farClipPlane;
				val2.cullingMask = cullingMask;
				((Component)val2).transform.position = position;
				((Component)val2).transform.rotation = rotation;
			}
			if ((Object)(object)val4 != (Object)null)
			{
				Object.Destroy((Object)(object)val4);
			}
			if ((Object)(object)val3 != (Object)null)
			{
				Object.Destroy((Object)(object)val3);
			}
			if ((Object)(object)val != (Object)null)
			{
				Object.Destroy((Object)(object)val);
			}
		}
	}

	private static Camera FindOfficialForestReferenceCamera(Scene sourceScene)
	{
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		Camera main = Camera.main;
		if (IsUsableOfficialReferenceCamera(main))
		{
			return main;
		}
		Camera val = null;
		Camera val2 = null;
		foreach (Camera item in Resources.FindObjectsOfTypeAll<Camera>())
		{
			if (IsUsableOfficialReferenceCamera(item))
			{
				Scene scene = ((Component)item).gameObject.scene;
				if (((Scene)(ref scene)).handle == ((Scene)(ref sourceScene)).handle)
				{
					val = item;
				}
				if ((Object)(object)val2 == (Object)null)
				{
					val2 = item;
				}
			}
		}
		return val ?? val2;
	}

	private static bool IsUsableOfficialReferenceCamera(Camera candidate)
	{
		if ((Object)(object)candidate == (Object)null || (Object)(object)((Component)candidate).gameObject == (Object)null || !((Behaviour)candidate).enabled || !((Component)candidate).gameObject.activeInHierarchy || (Object)(object)candidate.targetTexture != (Object)null)
		{
			return false;
		}
		return !ContainsAny(((Object)candidate).name ?? string.Empty, "Preview", "Reflection", "Scope", "UI", "MOD_");
	}

	private static Transform FindOfficialForestReferenceTree(Transform sourceRoot, out Bounds selectedBounds, out int selectedRendererCount, out string selectedMaterials)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0161: Unknown result type (might be due to invalid IL or missing references)
		//IL_0177: Unknown result type (might be due to invalid IL or missing references)
		//IL_0204: Unknown result type (might be due to invalid IL or missing references)
		//IL_0228: Unknown result type (might be due to invalid IL or missing references)
		//IL_022a: Unknown result type (might be due to invalid IL or missing references)
		selectedBounds = default(Bounds);
		selectedRendererCount = 0;
		selectedMaterials = string.Empty;
		Transform result = null;
		int num = int.MinValue;
		int num2 = 0;
		foreach (Transform componentsInChild in ((Component)sourceRoot).GetComponentsInChildren<Transform>(true))
		{
			if ((Object)(object)componentsInChild == (Object)(object)sourceRoot || num2++ >= 4096)
			{
				break;
			}
			if ((Object)(object)((Component)componentsInChild).GetComponent<LODGroup>() == (Object)null)
			{
				continue;
			}
			Il2CppArrayBase<Renderer> componentsInChildren = ((Component)componentsInChild).GetComponentsInChildren<Renderer>(true);
			if (componentsInChildren.Length == 0 || componentsInChildren.Length > 32)
			{
				continue;
			}
			bool flag = false;
			Bounds val = default(Bounds);
			string text = ((Object)componentsInChild).name ?? string.Empty;
			List<string> list = new List<string>();
			foreach (Renderer item in componentsInChildren)
			{
				if ((Object)(object)item == (Object)null)
				{
					continue;
				}
				if (!flag)
				{
					val = item.bounds;
					flag = true;
				}
				else
				{
					((Bounds)(ref val)).Encapsulate(item.bounds);
				}
				Material sharedMaterial = item.sharedMaterial;
				if ((Object)(object)sharedMaterial != (Object)null)
				{
					text = text + " " + ((Object)sharedMaterial).name;
					if (list.Count < 4 && !list.Contains(((Object)sharedMaterial).name))
					{
						list.Add(((Object)sharedMaterial).name);
					}
				}
			}
			if (flag && !(((Bounds)(ref val)).size.y < 4f) && !(((Bounds)(ref val)).size.y > 45f))
			{
				int num3 = 0;
				if (ContainsAny(text, "Oak", "White"))
				{
					num3 += 10000;
				}
				if (ContainsAny(text, "Tree", "Pine", "Birch", "Fir", "Spruce", "Cedar"))
				{
					num3 += 1500;
				}
				num3 += Mathf.RoundToInt(((Bounds)(ref val)).size.y * 10f);
				if (num3 > num)
				{
					num = num3;
					result = componentsInChild;
					selectedBounds = val;
					selectedRendererCount = componentsInChildren.Length;
					selectedMaterials = string.Join(",", list);
				}
			}
		}
		return result;
	}

	private static Transform FindOfficialForestReferenceBatchedTree(Transform sourceRoot, out Bounds selectedBounds, out string selectedDescription)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ef: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fe: Unknown result type (might be due to invalid IL or missing references)
		//IL_0203: Unknown result type (might be due to invalid IL or missing references)
		//IL_0217: Unknown result type (might be due to invalid IL or missing references)
		//IL_021c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0221: Unknown result type (might be due to invalid IL or missing references)
		//IL_00df: Unknown result type (might be due to invalid IL or missing references)
		//IL_00eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fa: Unknown result type (might be due to invalid IL or missing references)
		//IL_0188: Unknown result type (might be due to invalid IL or missing references)
		//IL_018d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0197: Unknown result type (might be due to invalid IL or missing references)
		//IL_019c: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ba: Unknown result type (might be due to invalid IL or missing references)
		selectedBounds = default(Bounds);
		selectedDescription = string.Empty;
		if ((Object)(object)sourceRoot == (Object)null)
		{
			return null;
		}
		Transform val = null;
		int num = int.MinValue;
		Transform val2 = null;
		int num2 = int.MinValue;
		for (int i = 0; i < sourceRoot.childCount; i++)
		{
			Transform child = sourceRoot.GetChild(i);
			if ((Object)(object)child == (Object)null)
			{
				continue;
			}
			string value = ((Object)child).name ?? string.Empty;
			if (child.childCount <= 32)
			{
				int num3 = 0;
				if (ContainsAny(value, "Oak", "White"))
				{
					num3 += 10000;
				}
				if (ContainsAny(value, "Tree", "Pine", "Birch", "Fir", "Spruce", "Cedar"))
				{
					num3 += 1500;
				}
				Vector2 val3 = new Vector2(child.position.x, child.position.z);
				float magnitude = ((Vector2)(ref val3)).magnitude;
				num3 -= Mathf.RoundToInt(magnitude * 0.01f);
				if ((Object)(object)val2 == (Object)null || num3 > num2)
				{
					val2 = child;
					num2 = num3;
				}
				if (ContainsAny(value, "Oak", "White", "Tree", "Pine", "Birch", "Fir", "Spruce", "Cedar") && num3 > num)
				{
					num = num3;
					val = child;
					selectedBounds = new Bounds(child.position + Vector3.up * 4.5f, new Vector3(8.5f, 9f, 8.5f));
					selectedDescription = "native BRG direct tree instance; renderers are intentionally not resident";
				}
			}
		}
		if ((Object)(object)val == (Object)null && (Object)(object)val2 != (Object)null)
		{
			val = val2;
			selectedBounds = new Bounds(val2.position + Vector3.up * 4.5f, new Vector3(8.5f, 9f, 8.5f));
			selectedDescription = "native BRG direct vegetation fallback; renderers are intentionally not resident";
		}
		return val;
	}

	private static bool TryFindOfficialForestReferenceTerrain(Scene sourceScene, out Terrain selectedTerrain, out Bounds selectedBounds)
	{
		//IL_0004: Unknown result type (might be due to invalid IL or missing references)
		//IL_005b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0080: Unknown result type (might be due to invalid IL or missing references)
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_0086: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ea: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ef: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fa: Unknown result type (might be due to invalid IL or missing references)
		selectedTerrain = null;
		selectedBounds = default(Bounds);
		float num = 0f;
		foreach (Terrain item in Resources.FindObjectsOfTypeAll<Terrain>())
		{
			if ((Object)(object)item == (Object)null || (Object)(object)((Component)item).gameObject == (Object)null || (Object)(object)item.terrainData == (Object)null)
			{
				continue;
			}
			Scene scene = ((Component)item).gameObject.scene;
			if (((Scene)(ref scene)).handle != ((Scene)(ref sourceScene)).handle)
			{
				continue;
			}
			Vector3 size = item.terrainData.size;
			if (!(size.x < 20f) && !(size.z < 20f))
			{
				float num2 = size.x * size.z;
				if (!(num2 <= num))
				{
					num = num2;
					selectedTerrain = item;
					selectedBounds = new Bounds(((Component)item).transform.position + new Vector3(size.x * 0.5f, size.y * 0.5f, size.z * 0.5f), size);
				}
			}
		}
		return (Object)(object)selectedTerrain != (Object)null;
	}

	private void FailMapLoad()
	{
		//IL_00b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		CancelForestPrefabPrefetch("map load failure");
		CancelNativeForestBuild(unloadSourceScene: true);
		nativeForestRequestQueued = false;
		nativeForestRequestDelayFrames = 0;
		directNativeMaterialRebindPending = false;
		directNativeMaterialSourceLoading = false;
		directNativeMaterialLightingSettleFrames = 0;
		directNativeMaterialSourceIndex = 0;
		directNativeMaterialSourceDelayFrames = 0;
		if (((Scene)(ref mapDestinationScene)).IsValid())
		{
			mapLoadFailedSceneHandle = SceneHandle.op_Implicit(((Scene)(ref mapDestinationScene)).handle);
		}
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
		mapDestinationScene = default(Scene);
		mapApplyQueued = false;
		queuedMapDestinationScene = default(Scene);
		mapApplyQueuedAtFrame = -1;
		bundleLoadRequest = null;
		prefabLoadRequest = null;
		prefabLoadStartedAt = -1f;
		prefabLoadStallLogged = false;
		pendingAstarMap = null;
		astarRetryFrames = 0;
		astarInitialDelayFrames = 0;
		ReleaseRuntimeForestTerrainData();
		if ((Object)(object)bundle != (Object)null)
		{
			try
			{
				bundle.Unload(false);
			}
			catch (Exception ex)
			{
				log.LogWarning((object)("Forest bundle failure unload warning: " + ex.Message));
			}
			bundle = null;
		}
	}

	private void ReleaseRuntimeForestTerrainData()
	{
		if ((Object)(object)runtimeForestTerrainData == (Object)null)
		{
			return;
		}
		try
		{
			Object.Destroy((Object)(object)runtimeForestTerrainData);
		}
		catch (Exception ex)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)("Runtime TerrainData release warning: " + ex.Message));
			}
		}
		runtimeForestTerrainData = null;
	}

	private bool IsNativeDressingEnabled()
	{
		string environmentVariable = Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_NATIVE_DRESSING");
		if (string.Equals(environmentVariable, "0", StringComparison.OrdinalIgnoreCase) || string.Equals(environmentVariable, "false", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		return !File.Exists(Path.Combine(ModDirectory, "disable_native_dressing.flag"));
	}

	private bool IsDirectNativeMaterialTemplateRebindEnabled()
	{
		if (!string.Equals(Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_NATIVE_MATERIAL_TEMPLATES"), "1", StringComparison.OrdinalIgnoreCase))
		{
			return File.Exists(Path.Combine(ModDirectory, "native_material_templates.flag"));
		}
		return true;
	}

	private bool IsNativeTerrainBrgGrassAuditEnabled()
	{
		return File.Exists(Path.Combine(ModDirectory, "native_brg_grass_audit.flag"));
	}

	private bool IsFoliageContractAuditEnabled()
	{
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
			for (int i = 0; i < 100; i++)
			{
				if (File.Exists(Path.Combine(ModDirectory, "force_scene_" + i + ".flag")))
				{
					return i;
				}
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)("Could not inspect force-scene flags: " + ex.Message));
			}
		}
		return -1;
	}

	private void RequestNativeScene(string sceneName, ref bool requested)
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		if (requested)
		{
			return;
		}
		Scene sceneByName = SceneManager.GetSceneByName(sceneName);
		if (((Scene)(ref sceneByName)).isLoaded)
		{
			return;
		}
		requested = true;
		try
		{
			AsyncOperation val = SceneManager.LoadSceneAsync(sceneName, (LoadSceneMode)1);
			if (sceneName.Equals("Afghanistan V2 Day", StringComparison.OrdinalIgnoreCase))
			{
				forestLoadOperation = val;
			}
			else
			{
				trenchLoadOperation = val;
			}
			if (val == null)
			{
				requested = false;
				log.LogError((object)("Unity returned a null load operation for native source scene: " + sceneName));
			}
			else
			{
				log.LogInfo((object)("Requested native source scene: " + sceneName));
			}
		}
		catch (Exception ex)
		{
			log.LogError((object)("Could not request native source scene " + sceneName + ": " + ex));
		}
	}

	private void BeginDirectNativeMaterialRebind()
	{
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)mapRoot == (Object)null || directNativeMaterialRebindPending)
		{
			return;
		}
		if (RebindDirectMaterialsFromResidentAssets(default(Scene), out var templateCount, out var replacementCount, out var replacementNames) > 0)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Direct native material rebind from resident assets: templates=" + templateCount + ", replacements=" + replacementCount + ", materials=" + replacementNames + "."));
			}
		}
		directNativeMaterialRebindPending = true;
		directNativeMaterialSourceLoading = false;
		directNativeMaterialSourceIndex = 0;
		directNativeMaterialSourceDelayFrames = 0;
	}

	private void ProcessDirectNativeMaterialRebind()
	{
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0061: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		if (!directNativeMaterialRebindPending || directNativeMaterialSourceLoading || (Object)(object)mapRoot == (Object)null)
		{
			return;
		}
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
		string text = DirectNativeMaterialSourceScenes[directNativeMaterialSourceIndex];
		Scene sceneByName = SceneManager.GetSceneByName(text);
		if (((Scene)(ref sceneByName)).IsValid() && ((Scene)(ref sceneByName)).isLoaded)
		{
			CompleteDirectNativeMaterialSource(sceneByName, unloadWhenComplete: false);
			return;
		}
		try
		{
			if (SceneManager.LoadSceneAsync(text, (LoadSceneMode)1) == null)
			{
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogWarning((object)("Could not request native material source scene " + text + "; continuing with the exact-profile fallback."));
				}
				directNativeMaterialSourceIndex++;
			}
			else
			{
				directNativeMaterialSourceLoading = true;
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogInfo((object)("Requested native material source scene: " + text + "."));
				}
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)("Could not request native material source scene " + text + ": " + ex.Message));
			}
			directNativeMaterialSourceIndex++;
		}
	}

	private bool TryProcessDirectNativeMaterialSource(Scene scene)
	{
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		if (!directNativeMaterialRebindPending || !((Scene)(ref scene)).IsValid() || directNativeMaterialSourceIndex < 0 || directNativeMaterialSourceIndex >= DirectNativeMaterialSourceScenes.Length)
		{
			return false;
		}
		if (!((Scene)(ref scene)).name.Equals(DirectNativeMaterialSourceScenes[directNativeMaterialSourceIndex], StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		directNativeMaterialSourceLoading = false;
		CompleteDirectNativeMaterialSource(scene, unloadWhenComplete: true);
		return true;
	}

	private void CompleteDirectNativeMaterialSource(Scene sourceScene, bool unloadWhenComplete)
	{
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e8: Unknown result type (might be due to invalid IL or missing references)
		string text = ((directNativeMaterialSourceIndex >= 0 && directNativeMaterialSourceIndex < DirectNativeMaterialSourceScenes.Length) ? DirectNativeMaterialSourceScenes[directNativeMaterialSourceIndex] : ((Scene)(ref sourceScene)).name);
		SuppressNativeMaterialSourcePresentation(sourceScene);
		RebindDirectMaterialsFromResidentAssets(sourceScene, out var templateCount, out var replacementCount, out var replacementNames);
		ManualLogSource obj = log;
		if (obj != null)
		{
			obj.LogInfo((object)("Native material source processed: scene=" + text + ", usableTemplates=" + templateCount + ", replacements=" + replacementCount + ", materials=" + replacementNames + "."));
		}
		directNativeMaterialSourceIndex++;
		directNativeMaterialSourceLoading = false;
		bool flag = unloadWhenComplete && ((Scene)(ref sourceScene)).IsValid() && ((Scene)(ref sourceScene)).isLoaded && (!((Scene)(ref mapDestinationScene)).IsValid() || ((Scene)(ref sourceScene)).handle != ((Scene)(ref mapDestinationScene)).handle);
		if (flag)
		{
			UnloadSourceScene(sourceScene);
		}
		if (directNativeMaterialSourceIndex >= DirectNativeMaterialSourceScenes.Length)
		{
			FinishDirectNativeMaterialRebind(!flag);
		}
	}

	private static bool IsDirectNativeMaterialSourceScene(string sceneName)
	{
		if (string.IsNullOrWhiteSpace(sceneName))
		{
			return false;
		}
		string[] directNativeMaterialSourceScenes = DirectNativeMaterialSourceScenes;
		foreach (string value in directNativeMaterialSourceScenes)
		{
			if (sceneName.Equals(value, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}

	private void FinishDirectNativeMaterialRebind(bool captureReview = true)
	{
		if (directNativeMaterialRebindPending)
		{
			directNativeMaterialRebindPending = false;
			directNativeMaterialSourceLoading = false;
			if (captureReview)
			{
				CapturePrivateReviewCameraNow();
			}
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)"Direct native material-template rebind complete; source scenes were released and the high-detail map remains active.");
			}
		}
	}

	private int RebindDirectMaterialsFromResidentAssets(Scene preferredSourceScene, out int templateCount, out int replacementCount, out string replacementNames)
	{
		//IL_0189: Unknown result type (might be due to invalid IL or missing references)
		//IL_05e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_05eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0604: Expected O, but got Unknown
		//IL_034a: Unknown result type (might be due to invalid IL or missing references)
		//IL_034f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0353: Unknown result type (might be due to invalid IL or missing references)
		//IL_0358: Unknown result type (might be due to invalid IL or missing references)
		templateCount = 0;
		replacementCount = 0;
		replacementNames = "<none>";
		if ((Object)(object)mapRoot == (Object)null)
		{
			return 0;
		}
		Il2CppArrayBase<Renderer> componentsInChildren = mapRoot.GetComponentsInChildren<Renderer>(true);
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (Renderer item2 in componentsInChildren)
		{
			if ((Object)(object)item2 == (Object)null)
			{
				continue;
			}
			foreach (Material item3 in (Il2CppArrayBase<Material>)(object)item2.sharedMaterials)
			{
				string originalNativeMaterialName = GetOriginalNativeMaterialName(((Object)(object)item3 == (Object)null) ? null : ((Object)item3).name);
				if (!string.IsNullOrEmpty(originalNativeMaterialName))
				{
					hashSet.Add(originalNativeMaterialName);
				}
			}
		}
		if (hashSet.Count == 0)
		{
			return 0;
		}
		Dictionary<string, List<Material>> dictionary = new Dictionary<string, List<Material>>(StringComparer.OrdinalIgnoreCase);
		HashSet<int> hashSet2 = new HashSet<int>();
		foreach (Renderer item4 in componentsInChildren)
		{
			if ((Object)(object)item4 == (Object)null)
			{
				continue;
			}
			foreach (Material item5 in (Il2CppArrayBase<Material>)(object)item4.sharedMaterials)
			{
				if ((Object)(object)item5 != (Object)null)
				{
					hashSet2.Add(((Object)item5).GetInstanceID());
				}
			}
		}
		int num = 0;
		List<string> list = new List<string>();
		if (((Scene)(ref preferredSourceScene)).IsValid() && ((Scene)(ref preferredSourceScene)).isLoaded)
		{
			if (IsDirectNativeMaterialTemplateRebindEnabled())
			{
				LogNativeTerrainVegetationSource(preferredSourceScene);
			}
			try
			{
				foreach (GameObject item6 in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref preferredSourceScene)).GetRootGameObjects())
				{
					foreach (Renderer componentsInChild in item6.GetComponentsInChildren<Renderer>(true))
					{
						if ((Object)(object)componentsInChild == (Object)null)
						{
							continue;
						}
						foreach (Material item7 in (Il2CppArrayBase<Material>)(object)componentsInChild.sharedMaterials)
						{
							if ((Object)(object)item7 != (Object)null && ((Object)item7).name.Equals("MixedGrass afghan", StringComparison.OrdinalIgnoreCase) && list.Count < 12)
							{
								Mesh val = null;
								SkinnedMeshRenderer val2 = (SkinnedMeshRenderer)(object)((componentsInChild is SkinnedMeshRenderer) ? componentsInChild : null);
								if (val2 != null)
								{
									val = val2.sharedMesh;
								}
								else
								{
									MeshFilter component = ((Component)componentsInChild).GetComponent<MeshFilter>();
									if ((Object)(object)component != (Object)null)
									{
										val = component.sharedMesh;
									}
								}
								List<string> list2 = new List<string>();
								foreach (Component component2 in ((Component)componentsInChild).GetComponents<Component>())
								{
									if (!((Object)(object)component2 == (Object)null))
									{
										string item = ((object)component2).GetType().FullName ?? ((object)component2).GetType().Name;
										if (!list2.Contains(item))
										{
											list2.Add(item);
										}
									}
								}
								string[] obj = new string[10]
								{
									"object=",
									((Object)((Component)componentsInChild).gameObject).name,
									",renderer=",
									((object)componentsInChild).GetType().FullName,
									",mesh=",
									((Object)(object)val == (Object)null) ? "<none>" : (((Object)val).name + "/v" + val.vertexCount),
									",bounds=",
									null,
									null,
									null
								};
								Bounds bounds = componentsInChild.bounds;
								obj[7] = ((object)((Bounds)(ref bounds)).size/*cast due to constrained. prefix*/).ToString();
								obj[8] = ",components=";
								obj[9] = string.Join(",", list2);
								list.Add(string.Concat(obj));
							}
							if (IsUsableNativeMaterialTemplate(item7, hashSet, hashSet2))
							{
								AddNativeMaterialTemplate(dictionary, item7);
								num++;
							}
						}
					}
				}
			}
			catch (Exception ex)
			{
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogWarning((object)("Could not enumerate native source-scene material templates: " + ex.Message));
				}
			}
		}
		try
		{
			foreach (Material item8 in Resources.FindObjectsOfTypeAll<Material>())
			{
				if (IsUsableNativeMaterialTemplate(item8, hashSet, hashSet2))
				{
					AddNativeMaterialTemplate(dictionary, item8);
				}
			}
		}
		catch (Exception ex2)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)("Could not enumerate resident OPERATOR material templates: " + ex2.Message));
			}
			return 0;
		}
		templateCount = dictionary.Count;
		if (templateCount == 0)
		{
			return 0;
		}
		Dictionary<int, Material> dictionary2 = new Dictionary<int, Material>();
		HashSet<string> hashSet3 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		List<string> list3 = new List<string>();
		foreach (Renderer item9 in componentsInChildren)
		{
			if ((Object)(object)item9 == (Object)null)
			{
				continue;
			}
			Il2CppReferenceArray<Material> sharedMaterials = item9.sharedMaterials;
			bool flag = false;
			for (int i = 0; i < ((Il2CppArrayBase<Material>)(object)sharedMaterials).Length; i++)
			{
				Material val3 = ((Il2CppArrayBase<Material>)(object)sharedMaterials)[i];
				string originalNativeMaterialName2 = GetOriginalNativeMaterialName(((Object)(object)val3 == (Object)null) ? null : ((Object)val3).name);
				if (string.IsNullOrEmpty(originalNativeMaterialName2) || !dictionary.TryGetValue(originalNativeMaterialName2, out var value))
				{
					continue;
				}
				Material val4 = null;
				foreach (Material item10 in value)
				{
					if (NativeMaterialTemplateMatches(val3, item10))
					{
						val4 = item10;
						break;
					}
				}
				if ((Object)(object)val4 == (Object)null)
				{
					continue;
				}
				int instanceID = ((Object)val4).GetInstanceID();
				if (!dictionary2.TryGetValue(instanceID, out var value2) || (Object)(object)value2 == (Object)null)
				{
					if (list3.Count < 6)
					{
						list3.Add(originalNativeMaterialName2 + "[fallback=" + DescribeNativeMaterialContract(val3) + ",source=" + DescribeNativeMaterialContract(val4) + "]");
					}
					value2 = (dictionary2[instanceID] = new Material(val4)
					{
						name = "MOD_NATIVE_TEMPLATE_" + ((Object)val4).name
					});
				}
				if (!((Object)(object)((Il2CppArrayBase<Material>)(object)sharedMaterials)[i] == (Object)(object)value2))
				{
					((Il2CppArrayBase<Material>)(object)sharedMaterials)[i] = value2;
					flag = true;
					replacementCount++;
					hashSet3.Add(((Object)val4).name);
				}
			}
			if (flag)
			{
				item9.sharedMaterials = sharedMaterials;
			}
		}
		replacementNames = ((hashSet3.Count == 0) ? "<none>" : string.Join(",", hashSet3));
		if (list3.Count > 0)
		{
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogInfo((object)("Exact native material contract audit: " + string.Join("; ", list3)));
			}
		}
		if (((Scene)(ref preferredSourceScene)).IsValid() && ((Scene)(ref preferredSourceScene)).isLoaded)
		{
			if (list.Count > 0)
			{
				ManualLogSource obj5 = log;
				if (obj5 != null)
				{
					obj5.LogInfo((object)("Native MixedGrass renderer/mesh audit: " + string.Join("; ", list)));
				}
			}
			ManualLogSource obj6 = log;
			if (obj6 != null)
			{
				obj6.LogInfo((object)("Exact native material source candidates: scene=" + ((Scene)(ref preferredSourceScene)).name + ", rendererSlots=" + num + ", uniqueTemplates=" + templateCount + "."));
			}
		}
		return replacementCount;
	}

	private void LogNativeTerrainVegetationSource(Scene sourceScene)
	{
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_0545: Unknown result type (might be due to invalid IL or missing references)
		//IL_054a: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			List<string> list = new List<string>();
			foreach (Terrain item in Resources.FindObjectsOfTypeAll<Terrain>())
			{
				if ((Object)(object)item == (Object)null || (Object)(object)((Component)item).gameObject == (Object)null)
				{
					continue;
				}
				Scene scene = ((Component)item).gameObject.scene;
				if (((Scene)(ref scene)).handle != ((Scene)(ref sourceScene)).handle)
				{
					continue;
				}
				TerrainData terrainData = item.terrainData;
				if ((Object)(object)terrainData == (Object)null)
				{
					list.Add(((Object)item).name + "[terrainData=<null>]");
					continue;
				}
				List<string> list2 = new List<string>();
				List<string> list3 = new List<string>();
				foreach (Component component2 in ((Component)item).GetComponents<Component>())
				{
					if (!((Object)(object)component2 == (Object)null))
					{
						string text = ((object)component2).GetType().FullName ?? ((object)component2).GetType().Name;
						if (!list2.Contains(text))
						{
							list2.Add(text);
						}
						if (string.Equals(text, "BRGInstancedRenderer.TerrainBRGRegisterer", StringComparison.Ordinal))
						{
							list3.Add(DescribeTerrainBrgRegistererContract(component2));
						}
					}
				}
				Il2CppReferenceArray<DetailPrototype> detailPrototypes = terrainData.detailPrototypes;
				List<string> list4 = new List<string>();
				int num = 0;
				while (detailPrototypes != null && num < ((Il2CppArrayBase<DetailPrototype>)(object)detailPrototypes).Length)
				{
					DetailPrototype val = ((Il2CppArrayBase<DetailPrototype>)(object)detailPrototypes)[num];
					if (val != null)
					{
						GameObject prototype = val.prototype;
						Texture2D prototypeTexture = val.prototypeTexture;
						object obj = (((Object)(object)prototype == (Object)null) ? ((object)Array.Empty<Renderer>()) : ((object)Il2CppArrayBase<Renderer>.op_Implicit(prototype.GetComponentsInChildren<Renderer>(true))));
						List<string> list5 = new List<string>();
						Renderer[] array = (Renderer[])obj;
						foreach (Renderer val2 in array)
						{
							if ((Object)(object)val2 == (Object)null || list5.Count >= 4)
							{
								continue;
							}
							SkinnedMeshRenderer val3 = (SkinnedMeshRenderer)(object)((val2 is SkinnedMeshRenderer) ? val2 : null);
							object obj2;
							if (val3 == null)
							{
								MeshFilter component = ((Component)val2).GetComponent<MeshFilter>();
								obj2 = ((component != null) ? component.sharedMesh : null);
							}
							else
							{
								obj2 = val3.sharedMesh;
							}
							Mesh val4 = (Mesh)obj2;
							List<string> list6 = new List<string>();
							foreach (Material item2 in (Il2CppArrayBase<Material>)(object)val2.sharedMaterials)
							{
								if ((Object)(object)item2 != (Object)null && list6.Count < 3)
								{
									list6.Add(((Object)item2).name);
								}
							}
							list5.Add(((Object)((Component)val2).gameObject).name + "/" + ((object)val2).GetType().Name + ":mesh=" + (((Object)(object)val4 == (Object)null) ? "<none>" : (((Object)val4).name + "/v" + val4.vertexCount)) + ",materials=" + ((list6.Count == 0) ? "<none>" : string.Join(",", list6)));
						}
						list4.Add(num + ":prefab=" + (((Object)(object)prototype == (Object)null) ? "<null>" : ((Object)prototype).name) + ",texture=" + (((Object)(object)prototypeTexture == (Object)null) ? "<null>" : ((Object)prototypeTexture).name) + ",meshMode=" + val.usePrototypeMesh + ",size=" + val.minWidth.ToString("F2") + ".." + val.maxWidth.ToString("F2") + "x" + val.minHeight.ToString("F2") + ".." + val.maxHeight.ToString("F2") + ",align=" + val.alignToGround.ToString("F2") + ",jitter=" + val.positionJitter.ToString("F2") + ",renderers=" + ((list5.Count == 0) ? "<none>" : string.Join("|", list5)));
					}
					num++;
				}
				Il2CppReferenceArray<TreePrototype> treePrototypes = terrainData.treePrototypes;
				List<string> list7 = new List<string>();
				int num2 = 0;
				while (treePrototypes != null && num2 < ((Il2CppArrayBase<TreePrototype>)(object)treePrototypes).Length)
				{
					TreePrototype val5 = ((Il2CppArrayBase<TreePrototype>)(object)treePrototypes)[num2];
					if (val5 != null)
					{
						GameObject prefab = val5.prefab;
						list7.Add(num2 + ":prefab=" + (((Object)(object)prefab == (Object)null) ? "<null>" : ((Object)prefab).name) + ",bend=" + val5.bendFactor.ToString("F2") + ",navMeshLod=" + val5.navMeshLod);
					}
					num2++;
				}
				list.Add(((Object)item).name + "[size=" + ((object)terrainData.size/*cast due to constrained. prefix*/).ToString() + ",detail=" + terrainData.detailWidth + "x" + terrainData.detailHeight + ",detailResolution=" + terrainData.detailResolution + "/" + terrainData.detailResolutionPerPatch + ",detailPrototypes=" + (((Il2CppArrayBase<DetailPrototype>)(object)detailPrototypes)?.Length ?? 0) + ",treePrototypes=" + (((Il2CppArrayBase<TreePrototype>)(object)treePrototypes)?.Length ?? 0) + ",treeInstances=" + terrainData.treeInstanceCount + ",components=" + string.Join(",", list2) + ",terrainBrg=" + ((list3.Count == 0) ? "<none>" : string.Join("|", list3)) + ",detailClosure=" + ((list4.Count == 0) ? "<none>" : string.Join(";", list4)) + ",treeClosure=" + ((list7.Count == 0) ? "<none>" : string.Join(";", list7)) + "]");
			}
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogInfo((object)("Native terrain vegetation audit: scene=" + ((Scene)(ref sourceScene)).name + ",terrains=" + list.Count + ",entries=" + ((list.Count == 0) ? "<none>" : string.Join(" || ", list)) + "."));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogWarning((object)("Native terrain vegetation audit failed for " + ((Scene)(ref sourceScene)).name + ": " + ex.Message));
			}
		}
	}

	private static string DescribeTerrainBrgRegistererContract(Component registerer)
	{
		if ((Object)(object)registerer == (Object)null)
		{
			return "<null>";
		}
		Type type = ((object)registerer).GetType();
		string[] obj = new string[19]
		{
			"disableBuiltInRendering", "snapCrossfadeOnStart", "detailChunkSize", "preservePrototypeLayers", "useStreaming", "useUnityTransforms", "_detailDistance", "_detailResolution", "_detailResolutionPerPatch", "_detailsInitialized",
			"_cachedRelevantLayerCount", "_useCoverageMode", "_totalLoadedDetailInstances", "_patchCount", "_patchWorldSize", "_patchWorldSizeZ", "treeChunkSize", "_treesRegistered", "_totalTreeInstances"
		};
		List<string> list = new List<string>(obj.Length);
		string[] array = obj;
		foreach (string text in array)
		{
			list.Add(text + "=" + DescribeBrgAuditValue(ReadReflectedMember(type, registerer, text)));
		}
		return type.FullName + "{" + string.Join(",", list) + "}";
	}

	private static string DescribeBrgAuditValue(object value)
	{
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_0059: Unknown result type (might be due to invalid IL or missing references)
		if (value == null)
		{
			return "<unreadable>";
		}
		if (value is float num)
		{
			return num.ToString("0.###", CultureInfo.InvariantCulture);
		}
		if (value is double num2)
		{
			return num2.ToString("0.###", CultureInfo.InvariantCulture);
		}
		if (value is Vector3 val)
		{
			return "(" + val.x.ToString("0.###", CultureInfo.InvariantCulture) + "," + val.y.ToString("0.###", CultureInfo.InvariantCulture) + "," + val.z.ToString("0.###", CultureInfo.InvariantCulture) + ")";
		}
		return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "<unreadable>";
	}

	private static bool IsUsableNativeMaterialTemplate(Material material, HashSet<string> requiredNames, HashSet<int> mapMaterialIds)
	{
		if ((Object)(object)material != (Object)null && (Object)(object)material.shader != (Object)null && !mapMaterialIds.Contains(((Object)material).GetInstanceID()) && requiredNames.Contains(((Object)material).name))
		{
			return !((Object)material).name.StartsWith("MOD_", StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private static void AddNativeMaterialTemplate(Dictionary<string, List<Material>> templates, Material material)
	{
		if (!templates.TryGetValue(((Object)material).name, out var value))
		{
			value = new List<Material>(2);
			templates[((Object)material).name] = value;
		}
		foreach (Material item in value)
		{
			if ((Object)(object)item == (Object)(object)material)
			{
				return;
			}
		}
		value.Add(material);
	}

	private static string DescribeNativeMaterialContract(Material material)
	{
		if ((Object)(object)material == (Object)null)
		{
			return "<null>";
		}
		string[] obj = new string[17]
		{
			"_AlphaCutoff", "_AlphaCutoffEnable", "_Alpha_Cutoff_Far", "_Alpha_Cutoff_Far_Distance", "_SurfaceType", "_BlendMode", "_ZWrite", "_CullMode", "_CullModeForward", "_DoubleSidedEnable",
			"_DoubleSidedNormalMode", "_MaterialTypeMask", "_RenderQueueType", "_UseShadowThreshold", "_SupportDecals", "_Colour_Brightness", "_TransmissionEnable"
		};
		List<string> list = new List<string>(obj.Length + 6);
		string[] array = obj;
		foreach (string text in array)
		{
			if (material.HasProperty(text))
			{
				list.Add(text + "=" + material.GetFloat(text).ToString("0.###"));
			}
		}
		list.Add("queue=" + material.renderQueue);
		list.Add("tag=" + material.GetTag("RenderType", false, "<none>"));
		list.Add("alphaTest=" + material.IsKeywordEnabled("_ALPHATEST_ON"));
		list.Add("doubleSided=" + material.IsKeywordEnabled("_DOUBLESIDED_ON"));
		return string.Join(",", list);
	}

	private void SuppressNativeMaterialSourcePresentation(Scene sourceScene)
	{
		if (!((Scene)(ref sourceScene)).IsValid() || !((Scene)(ref sourceScene)).isLoaded)
		{
			return;
		}
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		try
		{
			foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref sourceScene)).GetRootGameObjects())
			{
				foreach (Volume componentsInChild in item.GetComponentsInChildren<Volume>(true))
				{
					if (!((Object)(object)componentsInChild == (Object)null) && ((Behaviour)componentsInChild).enabled)
					{
						((Behaviour)componentsInChild).enabled = false;
						num++;
					}
				}
				foreach (Light componentsInChild2 in item.GetComponentsInChildren<Light>(true))
				{
					if (!((Object)(object)componentsInChild2 == (Object)null) && ((Behaviour)componentsInChild2).enabled)
					{
						((Behaviour)componentsInChild2).enabled = false;
						num2++;
					}
				}
				foreach (Camera componentsInChild3 in item.GetComponentsInChildren<Camera>(true))
				{
					if (!((Object)(object)componentsInChild3 == (Object)null) && ((Behaviour)componentsInChild3).enabled)
					{
						((Behaviour)componentsInChild3).enabled = false;
						num3++;
					}
				}
				foreach (ReflectionProbe componentsInChild4 in item.GetComponentsInChildren<ReflectionProbe>(true))
				{
					if (!((Object)(object)componentsInChild4 == (Object)null) && ((Behaviour)componentsInChild4).enabled)
					{
						((Behaviour)componentsInChild4).enabled = false;
						num4++;
					}
				}
			}
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Native material source presentation suppressed before unload: scene=" + ((Scene)(ref sourceScene)).name + ", volumes=" + num + ", lights=" + num2 + ", cameras=" + num3 + ", reflectionProbes=" + num4 + "."));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("Could not suppress native material source presentation: " + ex.Message));
			}
		}
	}

	private static string GetOriginalNativeMaterialName(string materialName)
	{
		if (string.IsNullOrEmpty(materialName))
		{
			return null;
		}
		string text = materialName;
		if (text.StartsWith("MOD_NATIVE_TEMPLATE_", StringComparison.OrdinalIgnoreCase))
		{
			return text.Substring("MOD_NATIVE_TEMPLATE_".Length);
		}
		if (text.StartsWith("MOD_NATIVE_LIBRARY_", StringComparison.OrdinalIgnoreCase))
		{
			return text.Substring("MOD_NATIVE_LIBRARY_".Length);
		}
		if (text.StartsWith("MOD_", StringComparison.OrdinalIgnoreCase))
		{
			text = text.Substring("MOD_".Length);
		}
		if (!text.StartsWith("NATIVE_PROXY_", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		return text.Substring("NATIVE_PROXY_".Length);
	}

	private static bool NativeMaterialTemplateMatches(Material source, Material template)
	{
		if ((Object)(object)source == (Object)null || (Object)(object)template == (Object)null || (Object)(object)template.shader == (Object)null)
		{
			return false;
		}
		Texture val = FindFirstMaterialTexture(source, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap");
		Texture val2 = FindFirstMaterialTexture(template, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap");
		if ((Object)(object)val != (Object)null && (Object)(object)val2 != (Object)null)
		{
			return ((Object)val).name.Equals(((Object)val2).name, StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	private void QueueNativeForestLoad()
	{
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Expected O, but got Unknown
		if (!forestRequested && !forestDressed && !nativeForestRequestQueued)
		{
			nativeForestRequestQueued = true;
			nativeForestRequestDelayFrames = ((forcedSceneIndex < 0) ? 120 : 0);
			ManualLogSource obj = log;
			bool flag = default(bool);
			BepInExInfoLogInterpolatedStringHandler val = new BepInExInfoLogInterpolatedStringHandler(100, 1, ref flag);
			if (flag)
			{
				((BepInExLogInterpolatedStringHandler)val).AppendLiteral("Native Afghanistan forest queued after ");
				((BepInExLogInterpolatedStringHandler)val).AppendFormatted<int>(nativeForestRequestDelayFrames);
				((BepInExLogInterpolatedStringHandler)val).AppendLiteral(" rendered frames so PVP Office can finish initializing first.");
			}
			obj.LogInfo(val);
		}
	}

	private void ProcessNativeForestLoad()
	{
		//IL_004a: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		if (!nativeForestRequestQueued)
		{
			return;
		}
		if ((Object)(object)mapRoot == (Object)null)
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
		Scene sceneByName = SceneManager.GetSceneByName("Afghanistan V2 Day");
		if (((Scene)(ref sceneByName)).IsValid() && ((Scene)(ref sceneByName)).isLoaded)
		{
			if (!forestDressed)
			{
				DressNativeForest(sceneByName);
			}
		}
		else
		{
			RequestNativeScene("Afghanistan V2 Day", ref forestRequested);
		}
	}

	private void DressNativeForest(Scene sourceScene)
	{
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		//IL_001f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		//IL_0216: Unknown result type (might be due to invalid IL or missing references)
		//IL_021c: Unknown result type (might be due to invalid IL or missing references)
		//IL_020e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0103: Unknown result type (might be due to invalid IL or missing references)
		//IL_0241: Unknown result type (might be due to invalid IL or missing references)
		//IL_024b: Expected O, but got Unknown
		//IL_0268: Unknown result type (might be due to invalid IL or missing references)
		//IL_0269: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e9: Expected O, but got Unknown
		//IL_0184: Unknown result type (might be due to invalid IL or missing references)
		//IL_0189: Unknown result type (might be due to invalid IL or missing references)
		//IL_018e: Unknown result type (might be due to invalid IL or missing references)
		//IL_019f: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c2: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)mapRoot == (Object)null)
		{
			log.LogWarning((object)"Native forest finished after the destination map was unloaded; discarding source scene.");
			UnloadSourceScene(sourceScene);
			return;
		}
		GameObject val = FindRoot(sourceScene, "TREES_GENERATED");
		if ((Object)(object)val == (Object)null)
		{
			log.LogError((object)"Native forest scene did not expose TREES_GENERATED.");
			UnloadSourceScene(sourceScene);
			return;
		}
		CollectNativeFoliageSources(val.transform);
		CollectNativeSandbagSources(sourceScene);
		if (nativeTreeSources.Count == 0)
		{
			log.LogError((object)"Native forest scene exposed no cloneable tree sources.");
			UnloadSourceScene(sourceScene);
			return;
		}
		if (nativeUnderstorySources.Count == 0)
		{
			nativeUnderstorySources.AddRange(nativeTreeSources);
		}
		nativeFoliagePlacements.Clear();
		nativeFoliageUsesManualLayout = TryLoadManualNativeForestLayout(nativeFoliagePlacements, out var detail);
		if (!nativeFoliageUsesManualLayout)
		{
			Transform val2 = mapRoot.transform.Find("NATIVE_FOREST_SLOTS");
			if ((Object)(object)val2 == (Object)null)
			{
				log.LogError((object)"Hilly forest bundle has no NATIVE_FOREST_SLOTS root.");
				UnloadSourceScene(sourceScene);
				return;
			}
			foreach (Transform componentsInChild in ((Component)val2).GetComponentsInChildren<Transform>(true))
			{
				if (!((Object)(object)componentsInChild == (Object)(object)val2))
				{
					bool num = ((Object)componentsInChild).name.StartsWith("NATIVE_TREE_SLOT_", StringComparison.OrdinalIgnoreCase);
					bool flag = ((Object)componentsInChild).name.StartsWith("NATIVE_UNDERSTORY_SLOT_", StringComparison.OrdinalIgnoreCase);
					if (num || flag)
					{
						nativeFoliagePlacements.Add(new NativeFoliagePlacement
						{
							Kind = (flag ? NativePlacementKind.Understory : NativePlacementKind.Tree),
							LocalPosition = mapRoot.transform.InverseTransformPoint(componentsInChild.position),
							LocalRotation = Quaternion.Inverse(mapRoot.transform.rotation) * componentsInChild.rotation,
							LocalScale = componentsInChild.localScale,
							SourceKey = null
						});
					}
				}
			}
			detail = "generated bundle placement slots";
		}
		if (nativeFoliagePlacements.Count == 0)
		{
			log.LogError((object)"Hilly forest has no native foliage placements. Add trees in the Unity authoring scene or rebuild the bundle slots.");
			UnloadSourceScene(sourceScene);
			return;
		}
		ApplyNativeGroundMaterial(sourceScene);
		HideNativeSourceScene(sourceScene);
		if ((Object)(object)nativeFoliageRoot != (Object)null)
		{
			Object.Destroy((Object)(object)nativeFoliageRoot);
		}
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
		bool num2 = nativeFoliagePlacements.Exists((NativeFoliagePlacement placement) => placement.Kind == NativePlacementKind.Sandbag);
		ManualLogSource obj = log;
		bool flag2 = default(bool);
		BepInExInfoLogInterpolatedStringHandler val3 = new BepInExInfoLogInterpolatedStringHandler(134, 6, ref flag2);
		if (flag2)
		{
			((BepInExLogInterpolatedStringHandler)val3).AppendLiteral("Native forest source prepared: treeSources=");
			((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(nativeTreeSources.Count);
			((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", understorySources=");
			((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(nativeUnderstorySources.Count);
			((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", sandbagSources=");
			((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(nativeSandbagSources.Count);
			((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", placements=");
			((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(nativeFoliagePlacements.Count);
			((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", layout=");
			((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<string>(detail);
			((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(". Streaming ");
			((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(12);
			((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(" instances per tick.");
		}
		obj.LogInfo(val3);
		if (num2 && nativeSandbagSources.Count == 0)
		{
			nativeFoliageWaitingForSandbags = true;
			log.LogInfo((object)"Manual layout contains sandbags; requesting TrenchMap to obtain complete installed-game sandbag prefabs before placement streaming begins.");
			RequestNativeScene("TrenchMap", ref trenchRequested);
		}
		else
		{
			BeginNativeFoliageBuild();
		}
	}

	private void CollectNativeFoliageSources(Transform sourceRoot)
	{
		nativeTreeSources.Clear();
		nativeUnderstorySources.Clear();
		nativeTreeSourcesByKey.Clear();
		nativeUnderstorySourcesByKey.Clear();
		HashSet<string> knownNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		int num = 0;
		for (int i = 0; i < sourceRoot.childCount; i++)
		{
			if (num++ >= 2048)
			{
				break;
			}
			if (nativeTreeSources.Count >= 96 && nativeUnderstorySources.Count >= 48)
			{
				break;
			}
			TryAddNativeFoliageSource(sourceRoot.GetChild(i), knownNames);
		}
		if (nativeTreeSources.Count < 8)
		{
			foreach (Transform componentsInChild in ((Component)sourceRoot).GetComponentsInChildren<Transform>(true))
			{
				if (num++ >= 4096)
				{
					break;
				}
				if ((Object)(object)componentsInChild != (Object)(object)sourceRoot)
				{
					TryAddNativeFoliageSource(componentsInChild, knownNames);
				}
				if (nativeTreeSources.Count >= 96 && nativeUnderstorySources.Count >= 48)
				{
					break;
				}
			}
		}
		if (nativeTreeSources.Count == 0 && nativeUnderstorySources.Count > 0)
		{
			log.LogWarning((object)"Native foliage scan found only short understory candidates; refusing to substitute them for full-height trees.");
		}
	}

	private void CollectNativeSandbagSources(Scene sourceScene)
	{
		nativeSandbagSources.Clear();
		nativeSandbagSourcesByKey.Clear();
		HashSet<string> knownKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		int num = 0;
		foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref sourceScene)).GetRootGameObjects())
		{
			foreach (Transform componentsInChild in item.GetComponentsInChildren<Transform>(true))
			{
				if (num++ >= 12288 || nativeSandbagSources.Count >= 24)
				{
					break;
				}
				MeshFilter val = (((Object)(object)componentsInChild == (Object)null) ? null : ((Component)componentsInChild).GetComponent<MeshFilter>());
				Mesh val2 = (((Object)(object)val == (Object)null) ? null : val.sharedMesh);
				if (!((Object)(object)val2 == (Object)null) && ContainsAny((((Object)componentsInChild).name ?? string.Empty) + " " + (((Object)val2).name ?? string.Empty), "Sandbag", "SandBag"))
				{
					TryAddNativeSandbagSource(FindNativeSandbagAssemblyRoot(componentsInChild), knownKeys);
				}
			}
			if (num >= 12288 || nativeSandbagSources.Count >= 24)
			{
				break;
			}
		}
		if (nativeSandbagSources.Count > 0)
		{
			log.LogInfo((object)("Native sandbag source scan: sources=" + nativeSandbagSources.Count + "."));
		}
	}

	private static Transform FindNativeSandbagAssemblyRoot(Transform candidate)
	{
		Transform val = candidate;
		int num = 0;
		while ((Object)(object)val != (Object)null && num < 6)
		{
			if ((Object)(object)((Component)val).GetComponent<LODGroup>() != (Object)null)
			{
				return val;
			}
			val = val.parent;
			num++;
		}
		return candidate;
	}

	private void TryAddNativeSandbagSource(Transform candidate, HashSet<string> knownKeys)
	{
		if ((Object)(object)candidate == (Object)null || (Object)(object)((Component)candidate).gameObject == (Object)null)
		{
			return;
		}
		Il2CppArrayBase<Renderer> componentsInChildren = ((Component)candidate).GetComponentsInChildren<Renderer>(true);
		if (componentsInChildren.Length == 0 || componentsInChildren.Length > 32)
		{
			return;
		}
		string text = BuildNativeFoliageSourceKey(((Component)candidate).gameObject);
		if (string.IsNullOrWhiteSpace(text) || !knownKeys.Add(text))
		{
			return;
		}
		bool flag = false;
		foreach (Renderer item in componentsInChildren)
		{
			if (!((Object)(object)item == (Object)null))
			{
				MeshFilter component = ((Component)item).GetComponent<MeshFilter>();
				Mesh val = (((Object)(object)component == (Object)null) ? null : component.sharedMesh);
				if ((Object)(object)val != (Object)null && ContainsAny(((Object)val).name, "Sandbag", "SandBag"))
				{
					flag = true;
					break;
				}
			}
		}
		if (flag)
		{
			nativeSandbagSources.Add(((Component)candidate).gameObject);
			RegisterNativeFoliageSource(nativeSandbagSourcesByKey, text, ((Component)candidate).gameObject);
		}
	}

	private void BeginNativeFoliageBuild()
	{
		nativeFoliageWaitingForSandbags = false;
		if (nativeFoliagePlacements.Count == 0)
		{
			nativeFoliageBuildInProgress = false;
		}
		else
		{
			nativeFoliageBuildInProgress = true;
		}
	}

	private void TryAddNativeFoliageSource(Transform candidate, HashSet<string> knownNames)
	{
		//IL_00ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_0142: Unknown result type (might be due to invalid IL or missing references)
		//IL_0121: Unknown result type (might be due to invalid IL or missing references)
		//IL_0111: Unknown result type (might be due to invalid IL or missing references)
		//IL_0116: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)candidate == (Object)null || (Object)(object)((Component)candidate).gameObject == (Object)null)
		{
			return;
		}
		string text = ((Object)candidate).name ?? string.Empty;
		bool flag = ContainsAny(text, "Tree", "Poplar", "Pine", "Oak", "Birch", "Fir", "Spruce", "Cedar");
		bool flag2 = ContainsAny(text, "Bush", "Barberry", "Shrub", "Plant", "Foliage", "Grass", "Fern");
		if ((!flag && !flag2) || candidate.childCount > 32)
		{
			return;
		}
		Il2CppArrayBase<Renderer> componentsInChildren = ((Component)candidate).GetComponentsInChildren<Renderer>(true);
		int length = componentsInChildren.Length;
		if (length == 0 || length > 32)
		{
			return;
		}
		bool flag3 = false;
		Bounds val = default(Bounds);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			Renderer val2 = componentsInChildren[i];
			if (!((Object)(object)val2 == (Object)null))
			{
				if (!flag3)
				{
					val = val2.bounds;
					flag3 = true;
				}
				else
				{
					((Bounds)(ref val)).Encapsulate(val2.bounds);
				}
			}
		}
		if (!flag3)
		{
			return;
		}
		float y = ((Bounds)(ref val)).size.y;
		string text2 = BuildNativeFoliageSourceKey(((Component)candidate).gameObject);
		string item = (string.IsNullOrWhiteSpace(text2) ? (text + ":" + length + ":" + Mathf.RoundToInt(y * 10f)) : text2);
		if (!knownNames.Add(item))
		{
			return;
		}
		if (flag && y >= 4f)
		{
			if (nativeTreeSources.Count < 128)
			{
				nativeTreeSources.Add(((Component)candidate).gameObject);
				RegisterNativeFoliageSource(nativeTreeSourcesByKey, text2, ((Component)candidate).gameObject);
			}
		}
		else if (flag2 && y <= 4.5f && nativeUnderstorySources.Count < 64)
		{
			nativeUnderstorySources.Add(((Component)candidate).gameObject);
			RegisterNativeFoliageSource(nativeUnderstorySourcesByKey, text2, ((Component)candidate).gameObject);
		}
	}

	private bool TryLoadManualNativeForestLayout(List<NativeFoliagePlacement> target, out string detail)
	{
		//IL_01b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01db: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fb: Unknown result type (might be due to invalid IL or missing references)
		detail = "no manual layout file";
		string path = Path.Combine(ModDirectory, "native_forest_layout.json");
		if (!File.Exists(path))
		{
			return false;
		}
		try
		{
			ForestLayoutDocument forestLayoutDocument = JsonSerializer.Deserialize<ForestLayoutDocument>(File.ReadAllText(path), new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			});
			if (forestLayoutDocument == null || forestLayoutDocument.version != 1 || forestLayoutDocument.placements == null)
			{
				log.LogWarning((object)"Manual forest layout is invalid or uses an unsupported version; retaining the generated bundle slots.");
				return false;
			}
			int num = 0;
			ForestLayoutEntry[] placements = forestLayoutDocument.placements;
			foreach (ForestLayoutEntry forestLayoutEntry in placements)
			{
				if (forestLayoutEntry == null || string.IsNullOrWhiteSpace(forestLayoutEntry.sourceKey) || !IsFinite(forestLayoutEntry.positionX) || !IsFinite(forestLayoutEntry.positionY) || !IsFinite(forestLayoutEntry.positionZ) || !IsFinite(forestLayoutEntry.rotationX) || !IsFinite(forestLayoutEntry.rotationY) || !IsFinite(forestLayoutEntry.rotationZ) || !IsFinite(forestLayoutEntry.scaleX) || !IsFinite(forestLayoutEntry.scaleY) || !IsFinite(forestLayoutEntry.scaleZ) || forestLayoutEntry.scaleX <= 0.01f || forestLayoutEntry.scaleY <= 0.01f || forestLayoutEntry.scaleZ <= 0.01f || forestLayoutEntry.scaleX > 10f || forestLayoutEntry.scaleY > 10f || forestLayoutEntry.scaleZ > 10f)
				{
					num++;
					continue;
				}
				target.Add(new NativeFoliagePlacement
				{
					Kind = ParseNativePlacementKind(forestLayoutEntry.placementKind, forestLayoutEntry.isUnderstory),
					LocalPosition = new Vector3(forestLayoutEntry.positionX, forestLayoutEntry.positionY, forestLayoutEntry.positionZ),
					LocalRotation = Quaternion.Euler(forestLayoutEntry.rotationX, forestLayoutEntry.rotationY, forestLayoutEntry.rotationZ),
					LocalScale = new Vector3(forestLayoutEntry.scaleX, forestLayoutEntry.scaleY, forestLayoutEntry.scaleZ),
					SourceKey = forestLayoutEntry.sourceKey.Trim()
				});
			}
			if (target.Count == 0)
			{
				log.LogWarning((object)"Manual forest layout contained no usable placements; retaining the generated bundle slots.");
				return false;
			}
			detail = "manual Unity layout " + Path.GetFileName(path) + " (accepted=" + target.Count + ", skipped=" + num + ")";
			return true;
		}
		catch (Exception ex)
		{
			target.Clear();
			log.LogWarning((object)("Could not read manual forest layout; retaining the generated bundle slots: " + ex.Message));
			return false;
		}
	}

	private GameObject ResolveNativeFoliageSource(NativeFoliagePlacement placement, List<GameObject> fallbackSources, int placementIndex)
	{
		if (!string.IsNullOrWhiteSpace(placement.SourceKey))
		{
			if (((placement.Kind == NativePlacementKind.Sandbag) ? nativeSandbagSourcesByKey : ((placement.Kind == NativePlacementKind.Understory) ? nativeUnderstorySourcesByKey : nativeTreeSourcesByKey)).TryGetValue(placement.SourceKey, out var value) && (Object)(object)value != (Object)null)
			{
				nativeFoliageMatchedManualSources++;
				return value;
			}
			nativeFoliageMissingManualSources++;
		}
		int index = (int)((uint)(placementIndex * 1103515245 + 12345) % (uint)fallbackSources.Count);
		return fallbackSources[index];
	}

	private static NativePlacementKind ParseNativePlacementKind(string value, bool isUnderstory)
	{
		if (string.Equals(value, "sandbag", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "sandbags", StringComparison.OrdinalIgnoreCase))
		{
			return NativePlacementKind.Sandbag;
		}
		if (string.Equals(value, "understory", StringComparison.OrdinalIgnoreCase) || isUnderstory)
		{
			return NativePlacementKind.Understory;
		}
		return NativePlacementKind.Tree;
	}

	private static void RegisterNativeFoliageSource(Dictionary<string, GameObject> target, string sourceKey, GameObject source)
	{
		if (!string.IsNullOrWhiteSpace(sourceKey) && !((Object)(object)source == (Object)null) && !target.ContainsKey(sourceKey))
		{
			target.Add(sourceKey, source);
		}
	}

	private static string BuildNativeFoliageSourceKey(GameObject source)
	{
		if ((Object)(object)source == (Object)null)
		{
			return null;
		}
		List<string> list = new List<string>();
		foreach (Renderer componentsInChild in source.GetComponentsInChildren<Renderer>(true))
		{
			if (!((Object)(object)componentsInChild == (Object)null))
			{
				MeshFilter component = ((Component)componentsInChild).GetComponent<MeshFilter>();
				Mesh val = (((Object)(object)component == (Object)null) ? null : component.sharedMesh);
				SkinnedMeshRenderer val2 = (SkinnedMeshRenderer)(object)((componentsInChild is SkinnedMeshRenderer) ? componentsInChild : null);
				if ((Object)(object)val == (Object)null && (Object)(object)val2 != (Object)null)
				{
					val = val2.sharedMesh;
				}
				string text = NormalizeNativeFoliageToken(((Object)(object)val == (Object)null) ? ((Object)componentsInChild).name : ((Object)val).name);
				if (!string.IsNullOrWhiteSpace(text))
				{
					list.Add(text);
				}
			}
		}
		if (list.Count == 0)
		{
			return null;
		}
		list.Sort(StringComparer.Ordinal);
		return "opmesh-v1-" + Fnv1a32(string.Join("|", list)).ToString("X8");
	}

	private static uint Fnv1a32(string value)
	{
		uint num = 2166136261u;
		foreach (char c in value)
		{
			num ^= c;
			num *= 16777619;
		}
		return num;
	}

	private static string NormalizeNativeFoliageToken(string value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return string.Empty;
		}
		char[] array = new char[value.Length];
		int length = 0;
		foreach (char c in value)
		{
			if (char.IsLetterOrDigit(c))
			{
				array[length++] = char.ToLowerInvariant(c);
			}
		}
		return new string(array, 0, length);
	}

	private static bool IsFinite(float value)
	{
		if (!float.IsNaN(value))
		{
			return !float.IsInfinity(value);
		}
		return false;
	}

	private void ApplyNativeGroundMaterial(Scene sourceScene)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		Material val = FindNativeSurfaceMaterial(sourceScene, NativeSurfaceKind.Grass);
		Material val2 = FindNativeSurfaceMaterial(sourceScene, NativeSurfaceKind.Dirt);
		Material val3 = FindNativeSurfaceMaterial(sourceScene, NativeSurfaceKind.Rock);
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		foreach (Renderer componentsInChild in mapRoot.GetComponentsInChildren<Renderer>(true))
		{
			if ((Object)(object)componentsInChild == (Object)null)
			{
				continue;
			}
			string text = ((Object)((Component)componentsInChild).gameObject).name ?? string.Empty;
			if (text.Contains("NATIVE_Ground_HillyTerrain", StringComparison.OrdinalIgnoreCase))
			{
				if (!((Object)(object)val == (Object)null))
				{
					componentsInChild.sharedMaterial = val;
					num++;
				}
			}
			else if (text.Contains("NATIVE_Ground_DirtPatches", StringComparison.OrdinalIgnoreCase))
			{
				if (!((Object)(object)val2 == (Object)null))
				{
					componentsInChild.sharedMaterial = val2;
					num2++;
				}
			}
			else if (text.Contains("NATIVE_Ground_RockPatches", StringComparison.OrdinalIgnoreCase) && !((Object)(object)val3 == (Object)null))
			{
				componentsInChild.sharedMaterial = val3;
				num3++;
			}
		}
		log.LogInfo((object)("Native forest surface materials applied: grass=" + DescribeNativeSurfaceMaterial(val) + " (renderers=" + num + "), dirt=" + DescribeNativeSurfaceMaterial(val2) + " (renderers=" + num2 + "), rock=" + DescribeNativeSurfaceMaterial(val3) + " (renderers=" + num3 + ")."));
	}

	private static Material FindNativeSurfaceMaterial(Scene sourceScene, NativeSurfaceKind kind)
	{
		Material best = null;
		int bestScore = int.MinValue;
		if (((Scene)(ref sourceScene)).IsValid() && ((Scene)(ref sourceScene)).isLoaded)
		{
			foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref sourceScene)).GetRootGameObjects())
			{
				foreach (Terrain componentsInChild in item.GetComponentsInChildren<Terrain>(true))
				{
					if ((Object)(object)componentsInChild != (Object)null && (Object)(object)componentsInChild.materialTemplate != (Object)null)
					{
						ConsiderNativeSurfaceMaterial(((Object)((Component)componentsInChild).gameObject).name, componentsInChild.materialTemplate, (kind == NativeSurfaceKind.Grass) ? 10000 : 800, kind, ref best, ref bestScore);
					}
				}
				foreach (Renderer componentsInChild2 in item.GetComponentsInChildren<Renderer>(true))
				{
					if (!((Object)(object)componentsInChild2 == (Object)null) && !((Object)(object)componentsInChild2.sharedMaterial == (Object)null))
					{
						Material sharedMaterial = componentsInChild2.sharedMaterial;
						ConsiderNativeSurfaceMaterial((((Object)((Component)componentsInChild2).gameObject).name ?? string.Empty) + " " + (((Object)sharedMaterial).name ?? string.Empty), sharedMaterial, 0, kind, ref best, ref bestScore);
					}
				}
			}
		}
		try
		{
			foreach (Material item2 in Resources.FindObjectsOfTypeAll<Material>())
			{
				if (!((Object)(object)item2 == (Object)null))
				{
					ConsiderNativeSurfaceMaterial(((Object)item2).name ?? string.Empty, item2, 0, kind, ref best, ref bestScore);
				}
			}
		}
		catch
		{
		}
		if (bestScore <= 0)
		{
			return null;
		}
		return best;
	}

	private static void ConsiderNativeSurfaceMaterial(string identity, Material material, int terrainBonus, NativeSurfaceKind kind, ref Material best, ref int bestScore)
	{
		if ((Object)(object)material == (Object)null)
		{
			return;
		}
		string text = ((Object)material).name ?? string.Empty;
		string value = (identity ?? string.Empty) + " " + text + " " + (((Object)(object)material.shader == (Object)null) ? string.Empty : ((Object)material.shader).name);
		int num = terrainBonus;
		if (ContainsAny(value, "Road", "Asphalt", "Tarmac", "Pavement", "Concrete", "Track", "Sidewalk", "Impact", "Decal", "Dust", "Smoke"))
		{
			num -= 5000;
		}
		if (ContainsAny(value, "Tree", "Bush", "Leaf", "Bark", "Foliage", "Trunk"))
		{
			num -= 2000;
		}
		switch (kind)
		{
		case NativeSurfaceKind.Grass:
			if (text.Equals("Floor_Grass", StringComparison.OrdinalIgnoreCase))
			{
				num += 20000;
			}
			if (ContainsAny(value, "Grass", "Forest", "Meadow", "GroundCover"))
			{
				num += 1200;
			}
			if (ContainsAny(value, "Terrain", "Landscape", "Heightmap"))
			{
				num += 700;
			}
			if (ContainsAny(value, "Ground"))
			{
				num += 90;
			}
			break;
		case NativeSurfaceKind.Dirt:
			if (text.Equals("DirtRocks", StringComparison.OrdinalIgnoreCase))
			{
				num += 20000;
			}
			if (ContainsAny(value, "Dirt", "Mud", "Soil", "Earth", "Gravel", "Land"))
			{
				num += 1200;
			}
			if (ContainsAny(value, "Terrain", "Ground"))
			{
				num += 160;
			}
			break;
		case NativeSurfaceKind.Rock:
			if (text.Equals("Floor_Rock_Gray", StringComparison.OrdinalIgnoreCase))
			{
				num += 20000;
			}
			if (ContainsAny(value, "Rock", "Stone", "Granite", "Cliff", "Boulder"))
			{
				num += 1200;
			}
			if (ContainsAny(value, "Terrain", "Ground"))
			{
				num += 120;
			}
			break;
		}
		if (num > bestScore)
		{
			best = material;
			bestScore = num;
		}
	}

	private static string DescribeNativeSurfaceMaterial(Material material)
	{
		if (!((Object)(object)material == (Object)null))
		{
			return ((Object)material).name + "/" + (((Object)(object)material.shader == (Object)null) ? "<null shader>" : ((Object)material.shader).name);
		}
		return "<bundle fallback>";
	}

	private static void HideNativeSourceScene(Scene sourceScene)
	{
		foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref sourceScene)).GetRootGameObjects())
		{
			if ((Object)(object)item != (Object)null)
			{
				item.SetActive(false);
			}
		}
	}

	private void BuildNativeFoliageBatch()
	{
		//IL_023f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0244: Unknown result type (might be due to invalid IL or missing references)
		//IL_024b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0252: Unknown result type (might be due to invalid IL or missing references)
		//IL_0257: Unknown result type (might be due to invalid IL or missing references)
		//IL_025e: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f8: Expected O, but got Unknown
		//IL_0410: Unknown result type (might be due to invalid IL or missing references)
		//IL_042a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0431: Unknown result type (might be due to invalid IL or missing references)
		//IL_043e: Unknown result type (might be due to invalid IL or missing references)
		//IL_018b: Unknown result type (might be due to invalid IL or missing references)
		//IL_019e: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_013d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0142: Unknown result type (might be due to invalid IL or missing references)
		//IL_0146: Unknown result type (might be due to invalid IL or missing references)
		//IL_0151: Unknown result type (might be due to invalid IL or missing references)
		//IL_0160: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fa: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ff: Unknown result type (might be due to invalid IL or missing references)
		if (!nativeFoliageBuildInProgress)
		{
			return;
		}
		if ((Object)(object)mapRoot == (Object)null || (Object)(object)nativeFoliageRoot == (Object)null)
		{
			CancelNativeForestBuild(unloadSourceScene: true);
			return;
		}
		int num = Math.Min(nativeFoliageSlotIndex + 12, nativeFoliagePlacements.Count);
		while (nativeFoliageSlotIndex < num)
		{
			int num2 = nativeFoliageSlotIndex++;
			NativeFoliagePlacement nativeFoliagePlacement = nativeFoliagePlacements[num2];
			bool flag = nativeFoliagePlacement.Kind == NativePlacementKind.Understory;
			bool flag2 = nativeFoliagePlacement.Kind == NativePlacementKind.Sandbag;
			List<GameObject> list = (flag2 ? nativeSandbagSources : (flag ? nativeUnderstorySources : nativeTreeSources));
			if (!flag2 && list.Count == 0)
			{
				list = nativeTreeSources;
			}
			if (list.Count == 0)
			{
				continue;
			}
			GameObject val = ResolveNativeFoliageSource(nativeFoliagePlacement, list, num2);
			if ((Object)(object)val == (Object)null)
			{
				continue;
			}
			GameObject val2 = Object.Instantiate<GameObject>(val);
			if ((Object)(object)val2 == (Object)null)
			{
				continue;
			}
			((Object)val2).name = (flag2 ? "NATIVE_Sandbag_" : (flag ? "NATIVE_Understory_" : "NATIVE_ForestTree_")) + num2.ToString("0000");
			if (((Scene)(ref mapDestinationScene)).IsValid())
			{
				Scene scene = val2.scene;
				if (((Scene)(ref scene)).handle != ((Scene)(ref mapDestinationScene)).handle)
				{
					SceneManager.MoveGameObjectToScene(val2, mapDestinationScene);
				}
			}
			val2.transform.SetParent(nativeFoliageRoot.transform, false);
			val2.transform.localPosition = nativeFoliagePlacement.LocalPosition;
			val2.transform.localRotation = nativeFoliagePlacement.LocalRotation;
			val2.transform.localScale = Vector3.Scale(val2.transform.localScale, nativeFoliagePlacement.LocalScale);
			PrepareNativeFoliageClone(val2, !flag2 && !flag, flag2);
			val2.SetActive(true);
			if (!AlignNativeFoliageCloneToGround(val2, mapRoot.transform.TransformPoint(nativeFoliagePlacement.LocalPosition).y))
			{
				Object.Destroy((Object)(object)val2);
			}
		}
		if (nativeFoliageSlotIndex >= nativeFoliagePlacements.Count)
		{
			nativeFoliageBuildInProgress = false;
			Scene sourceScene = nativeFoliageSourceScene;
			nativeFoliageSourceScene = default(Scene);
			Scene sourceScene2 = nativeSandbagSourceScene;
			nativeSandbagSourceScene = default(Scene);
			int num3 = nativeTreeSources.Count + nativeUnderstorySources.Count + nativeSandbagSources.Count;
			int count = nativeFoliagePlacements.Count;
			nativeTreeSources.Clear();
			nativeUnderstorySources.Clear();
			nativeTreeSourcesByKey.Clear();
			nativeUnderstorySourcesByKey.Clear();
			nativeSandbagSources.Clear();
			nativeSandbagSourcesByKey.Clear();
			nativeFoliagePlacements.Clear();
			ManualLogSource obj = log;
			bool flag3 = default(bool);
			BepInExInfoLogInterpolatedStringHandler val3 = new BepInExInfoLogInterpolatedStringHandler(203, 9, ref flag3);
			if (flag3)
			{
				((BepInExLogInterpolatedStringHandler)val3).AppendLiteral("Native forest dressing complete: sourcePalette=");
				((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(num3);
				((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", instances=");
				((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(count);
				((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", layout=");
				((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<string>(nativeFoliageUsesManualLayout ? "manual" : "generated");
				((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", matchedManualSources=");
				((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(nativeFoliageMatchedManualSources);
				((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", missingManualSources=");
				((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(nativeFoliageMissingManualSources);
				((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", trunkColliders=");
				((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(nativeFoliageColliders);
				((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", groundAligned=");
				((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(nativeFoliageGroundAligned);
				((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", rejectedByGroundAlignment=");
				((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<int>(nativeFoliageRejectedByGroundAlignment);
				((BepInExLogInterpolatedStringHandler)val3).AppendLiteral(", largestGroundCorrection=");
				((BepInExLogInterpolatedStringHandler)val3).AppendFormatted<float>(nativeFoliageLargestGroundCorrection, "F2");
				((BepInExLogInterpolatedStringHandler)val3).AppendLiteral("m.");
			}
			obj.LogInfo(val3);
			if (((Scene)(ref sourceScene)).IsValid() && ((Scene)(ref sourceScene)).isLoaded)
			{
				UnloadSourceScene(sourceScene);
			}
			if (((Scene)(ref sourceScene2)).IsValid() && ((Scene)(ref sourceScene2)).isLoaded && ((Scene)(ref sourceScene2)).handle != ((Scene)(ref sourceScene)).handle)
			{
				UnloadSourceScene(sourceScene2);
			}
		}
	}

	private bool AlignNativeFoliageCloneToGround(GameObject clone, float groundY)
	{
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c6: Unknown result type (might be due to invalid IL or missing references)
		bool flag = false;
		float num = float.MaxValue;
		foreach (Renderer componentsInChild in clone.GetComponentsInChildren<Renderer>(true))
		{
			if (!((Object)(object)componentsInChild == (Object)null))
			{
				flag = true;
				float val = num;
				Bounds bounds = componentsInChild.bounds;
				num = Math.Min(val, ((Bounds)(ref bounds)).min.y);
			}
		}
		if (!flag || float.IsNaN(num) || float.IsInfinity(num))
		{
			nativeFoliageRejectedByGroundAlignment++;
			return false;
		}
		float num2 = groundY - num;
		if (float.IsNaN(num2) || float.IsInfinity(num2) || Math.Abs(num2) > 8f)
		{
			nativeFoliageRejectedByGroundAlignment++;
			return false;
		}
		Transform transform = clone.transform;
		transform.position += Vector3.up * num2;
		nativeFoliageGroundAligned++;
		nativeFoliageLargestGroundCorrection = Math.Max(nativeFoliageLargestGroundCorrection, Math.Abs(num2));
		return true;
	}

	private void PrepareNativeFoliageClone(GameObject clone, bool addTreeCollision, bool addSandbagCollision)
	{
		//IL_0176: Unknown result type (might be due to invalid IL or missing references)
		foreach (Renderer componentsInChild in clone.GetComponentsInChildren<Renderer>(true))
		{
			if (!((Object)(object)componentsInChild == (Object)null))
			{
				componentsInChild.lightmapIndex = -1;
				componentsInChild.realtimeLightmapIndex = -1;
			}
		}
		foreach (MonoBehaviour componentsInChild2 in clone.GetComponentsInChildren<MonoBehaviour>(true))
		{
			if ((Object)(object)componentsInChild2 != (Object)null)
			{
				((Behaviour)componentsInChild2).enabled = false;
			}
		}
		foreach (Light componentsInChild3 in clone.GetComponentsInChildren<Light>(true))
		{
			if ((Object)(object)componentsInChild3 != (Object)null)
			{
				((Behaviour)componentsInChild3).enabled = false;
			}
		}
		foreach (AudioSource componentsInChild4 in clone.GetComponentsInChildren<AudioSource>(true))
		{
			if ((Object)(object)componentsInChild4 != (Object)null)
			{
				((Behaviour)componentsInChild4).enabled = false;
			}
		}
		foreach (Collider componentsInChild5 in clone.GetComponentsInChildren<Collider>(true))
		{
			if ((Object)(object)componentsInChild5 != (Object)null)
			{
				componentsInChild5.enabled = false;
			}
		}
		if (!addTreeCollision && !addSandbagCollision)
		{
			return;
		}
		if (addTreeCollision)
		{
			CapsuleCollider val = clone.GetComponent<CapsuleCollider>();
			if ((Object)(object)val == (Object)null)
			{
				val = clone.AddComponent<CapsuleCollider>();
			}
			val.center = new Vector3(0f, 2.4f, 0f);
			val.radius = 0.34f;
			val.height = 4.8f;
			((Collider)val).enabled = true;
			nativeFoliageColliders++;
		}
		if (addSandbagCollision)
		{
			AddNativeSandbagCollider(clone);
		}
	}

	private void AddNativeSandbagCollider(GameObject clone)
	{
		//IL_0004: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_008a: Unknown result type (might be due to invalid IL or missing references)
		//IL_009c: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00be: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		bool flag = false;
		Bounds val = default(Bounds);
		foreach (Renderer componentsInChild in clone.GetComponentsInChildren<Renderer>(true))
		{
			if (!((Object)(object)componentsInChild == (Object)null))
			{
				if (!flag)
				{
					val = componentsInChild.bounds;
					flag = true;
				}
				else
				{
					((Bounds)(ref val)).Encapsulate(componentsInChild.bounds);
				}
			}
		}
		if (flag)
		{
			BoxCollider val2 = clone.GetComponent<BoxCollider>();
			if ((Object)(object)val2 == (Object)null)
			{
				val2 = clone.AddComponent<BoxCollider>();
			}
			val2.center = clone.transform.InverseTransformPoint(((Bounds)(ref val)).center);
			Vector3 val3 = clone.transform.InverseTransformVector(((Bounds)(ref val)).size);
			val2.size = new Vector3(Math.Abs(val3.x), Math.Abs(val3.y), Math.Abs(val3.z));
			((Collider)val2).enabled = true;
			nativeFoliageColliders++;
		}
	}

	private void CancelNativeForestBuild(bool unloadSourceScene)
	{
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fe: Unknown result type (might be due to invalid IL or missing references)
		//IL_0105: Unknown result type (might be due to invalid IL or missing references)
		//IL_0112: Unknown result type (might be due to invalid IL or missing references)
		nativeFoliageBuildInProgress = false;
		Scene sourceScene = nativeFoliageSourceScene;
		nativeFoliageSourceScene = default(Scene);
		Scene sourceScene2 = nativeSandbagSourceScene;
		nativeSandbagSourceScene = default(Scene);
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
		if (unloadSourceScene && ((Scene)(ref sourceScene)).IsValid() && ((Scene)(ref sourceScene)).isLoaded)
		{
			UnloadSourceScene(sourceScene);
		}
		if (unloadSourceScene && ((Scene)(ref sourceScene2)).IsValid() && ((Scene)(ref sourceScene2)).isLoaded && ((Scene)(ref sourceScene2)).handle != ((Scene)(ref sourceScene)).handle)
		{
			UnloadSourceScene(sourceScene2);
		}
	}

	private void DressNativeTrenches(Scene sourceScene)
	{
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ac: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)mapRoot == (Object)null || !nativeFoliageWaitingForSandbags)
		{
			log.LogInfo((object)"TrenchMap source finished without a pending manual sandbag request; discarding source scene.");
			UnloadSourceScene(sourceScene);
			return;
		}
		CollectNativeSandbagSources(sourceScene);
		nativeFoliageWaitingForSandbags = false;
		trenchRequested = false;
		if (nativeSandbagSources.Count == 0)
		{
			int num = nativeFoliagePlacements.RemoveAll((NativeFoliagePlacement placement) => placement.Kind == NativePlacementKind.Sandbag);
			log.LogWarning((object)("TrenchMap exposed no complete native sandbag source; skipped " + num + " manual sandbag placements instead of substituting tree or bush assets."));
			UnloadSourceScene(sourceScene);
		}
		else
		{
			HideNativeSourceScene(sourceScene);
			nativeSandbagSourceScene = sourceScene;
			log.LogInfo((object)("TrenchMap supplied complete native sandbag sources=" + nativeSandbagSources.Count + "."));
		}
		BeginNativeFoliageBuild();
	}

	private static void DisableNonVisualComponents(GameObject root)
	{
		foreach (Renderer componentsInChild in root.GetComponentsInChildren<Renderer>(true))
		{
			if (!((Object)(object)componentsInChild == (Object)null))
			{
				componentsInChild.lightmapIndex = -1;
				componentsInChild.realtimeLightmapIndex = -1;
			}
		}
		foreach (MonoBehaviour componentsInChild2 in root.GetComponentsInChildren<MonoBehaviour>(true))
		{
			if ((Object)(object)componentsInChild2 != (Object)null)
			{
				((Behaviour)componentsInChild2).enabled = false;
			}
		}
		foreach (Collider componentsInChild3 in root.GetComponentsInChildren<Collider>(true))
		{
			if ((Object)(object)componentsInChild3 != (Object)null)
			{
				componentsInChild3.enabled = false;
			}
		}
	}

	private void UnloadSourceScene(Scene sourceScene)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			SceneManager.UnloadSceneAsync(sourceScene);
		}
		catch (Exception ex)
		{
			log.LogWarning((object)("Could not unload native source scene " + ((Scene)(ref sourceScene)).name + ": " + ex.Message));
		}
	}

	private unsafe void RepairBundleMaterials(GameObject instance)
	{
		//IL_0381: Unknown result type (might be due to invalid IL or missing references)
		//IL_0388: Expected O, but got Unknown
		//IL_0168: Unknown result type (might be due to invalid IL or missing references)
		//IL_015f: Unknown result type (might be due to invalid IL or missing references)
		//IL_016f: Expected O, but got Unknown
		//IL_019c: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01af: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0204: Unknown result type (might be due to invalid IL or missing references)
		//IL_0206: Unknown result type (might be due to invalid IL or missing references)
		//IL_0220: Unknown result type (might be due to invalid IL or missing references)
		//IL_0222: Unknown result type (might be due to invalid IL or missing references)
		Shader val = Shader.Find("HDRP/Lit") ?? FindSceneShader(instance.transform) ?? Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		int num5 = 0;
		int num6 = 0;
		string text = null;
		string text2 = null;
		Dictionary<int, Material> dictionary = new Dictionary<int, Material>();
		List<string> list = new List<string>();
		foreach (Renderer componentsInChild in instance.GetComponentsInChildren<Renderer>(true))
		{
			if (IsNativeMaterialLibraryRenderer(componentsInChild))
			{
				continue;
			}
			Il2CppReferenceArray<Material> sharedMaterials = componentsInChild.sharedMaterials;
			for (int i = 0; i < ((Il2CppArrayBase<Material>)(object)sharedMaterials).Length; i++)
			{
				Material val2 = ((Il2CppArrayBase<Material>)(object)sharedMaterials)[i];
				if ((Object)(object)val2 == (Object)null)
				{
					continue;
				}
				int instanceID = ((Object)val2).GetInstanceID();
				if (!dictionary.TryGetValue(instanceID, out var value) || (Object)(object)value == (Object)null)
				{
					num2++;
					if ((Object)(object)FindFirstMaterialTexture(val2, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap") != (Object)null)
					{
						num3++;
					}
					if (IsFoliageMaterial(val2))
					{
						num5++;
					}
					Shader val3 = (((Object)(object)val2.shader == (Object)null) ? null : Shader.Find(((Object)val2.shader).name));
					Shader obj = FindNativeMaterialShader(val2);
					Shader val4 = obj ?? val ?? val3;
					value = (((Object)(object)val4 == (Object)null) ? new Material(val2) : new Material(val4));
					if ((Object)(object)obj != (Object)null)
					{
						num6++;
					}
					CopyBundleMaterialProperties(val2, value);
					if (list.Count < 16)
					{
						Color val5 = ReadMaterialColor(val2, "_Color", Color.magenta);
						Color val6 = ReadMaterialColor(value, "_BaseColor", Color.magenta);
						string[] obj2 = new string[8]
						{
							((Object)val2).name,
							"[sourceShader=",
							((Object)(object)val2.shader == (Object)null) ? "<null>" : ((Object)val2.shader).name,
							",sourceTint=",
							null,
							null,
							null,
							null
						};
						Color val7 = val5;
						obj2[4] = ((object)(*(Color*)(&val7))/*cast due to constrained. prefix*/).ToString();
						obj2[5] = ",repairedTint=";
						val7 = val6;
						obj2[6] = ((object)(*(Color*)(&val7))/*cast due to constrained. prefix*/).ToString();
						obj2[7] = "]";
						list.Add(string.Concat(obj2));
					}
					if ((Object)(object)FindFirstMaterialTexture(value, "_BaseColorMap", "_BaseMap", "_MainTex") != (Object)null)
					{
						num4++;
					}
					((Object)value).name = "MOD_" + ((Object)val2).name;
					dictionary[instanceID] = value;
				}
				if (num == 0)
				{
					text = (((Object)(object)val2.shader == (Object)null) ? "<null>" : ((Object)val2.shader).name);
					text2 = (((Object)(object)value.shader == (Object)null) ? "<null>" : ((Object)value.shader).name);
				}
				num++;
				((Il2CppArrayBase<Material>)(object)sharedMaterials)[i] = value;
			}
			componentsInChild.sharedMaterials = sharedMaterials;
		}
		int templateCount;
		string reboundNames;
		int num7 = ApplyBundledNativeMaterialLibrary(instance, out templateCount, out reboundNames);
		if (list.Count > 0)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogInfo((object)("First-pass material binding audit: " + string.Join("; ", list)));
			}
		}
		ManualLogSource val8 = log;
		if (val8 != null)
		{
			bool flag = default(bool);
			BepInExInfoLogInterpolatedStringHandler val9 = new BepInExInfoLogInterpolatedStringHandler(240, 12, ref flag);
			if (flag)
			{
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral("Forest material repair: materials=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<int>(num);
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(", unique=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<int>(num2);
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(", sourceBaseTextures=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<int>(num3);
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(", repairedBaseTextures=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<int>(num4);
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(", foliageSources=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<int>(num5);
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(", nativeShaderMaterials=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<int>(num6);
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(", libraryTemplates=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<int>(templateCount);
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(", libraryRebound=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<int>(num7);
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(", libraryMaterials=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<string>(reboundNames);
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(", fallbackShader=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<string>(((Object)(object)val == (Object)null) ? "<null>" : ((Object)val).name);
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(", firstSourceShader=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<string>(text ?? "<none>");
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(", firstFinalShader=");
				((BepInExLogInterpolatedStringHandler)val9).AppendFormatted<string>(text2 ?? "<none>");
				((BepInExLogInterpolatedStringHandler)val9).AppendLiteral(".");
			}
			val8.LogInfo(val9);
		}
	}

	private bool RebuildAndBindRuntimeTerrain(GameObject instance)
	{
		//IL_0231: Unknown result type (might be due to invalid IL or missing references)
		//IL_0236: Unknown result type (might be due to invalid IL or missing references)
		//IL_0241: Unknown result type (might be due to invalid IL or missing references)
		//IL_024c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0257: Unknown result type (might be due to invalid IL or missing references)
		//IL_0262: Unknown result type (might be due to invalid IL or missing references)
		//IL_0272: Unknown result type (might be due to invalid IL or missing references)
		//IL_027e: Expected O, but got Unknown
		//IL_034c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0378: Unknown result type (might be due to invalid IL or missing references)
		//IL_03a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ea: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0407: Unknown result type (might be due to invalid IL or missing references)
		//IL_040c: Unknown result type (might be due to invalid IL or missing references)
		//IL_041b: Unknown result type (might be due to invalid IL or missing references)
		//IL_054f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0612: Unknown result type (might be due to invalid IL or missing references)
		//IL_0617: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)instance == (Object)null || (Object)(object)bundle == (Object)null)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogError((object)"Runtime TerrainData reconstruction requires both a map instance and loaded AssetBundle.");
			}
			return false;
		}
		Transform val = instance.transform.Find("NATIVE_Ground_HillyTerrain");
		if ((Object)(object)val == (Object)null)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogError((object)"Runtime TerrainData reconstruction could not find NATIVE_Ground_HillyTerrain.");
			}
			return false;
		}
		try
		{
			ReleaseRuntimeForestTerrainData();
			Texture2D val2 = LoadRequiredForestTerrainTexture("assets/maps/ukrainianforest/terrain/runtimepayload/ukrainianforest_expandedheight_rg16.png", requireReadable: true);
			Texture2D val3 = LoadRequiredForestTerrainTexture("assets/maps/ukrainianforest/terrain/runtimepayload/ukrainianforest_expandedsurfaceweights_rgb.png", requireReadable: true);
			if ((Object)(object)val2 == (Object)null || (Object)(object)val3 == (Object)null)
			{
				return false;
			}
			if (((Texture)val2).width != 1025 || ((Texture)val2).height != 1025 || ((Texture)val3).width != 1024 || ((Texture)val3).height != 1024)
			{
				ManualLogSource obj3 = log;
				if (obj3 != null)
				{
					obj3.LogError((object)("Runtime TerrainData payload dimensions do not match the authored contract. height=" + ((Texture)val2).width + "x" + ((Texture)val2).height + ", weights=" + ((Texture)val3).width + "x" + ((Texture)val3).height + "."));
				}
				return false;
			}
			Texture2D val4 = LoadRequiredForestTerrainTexture("assets/operatornativeassets/texture2d/floor_grass_basecolor.png", requireReadable: false);
			Texture2D val5 = LoadRequiredForestTerrainTexture("assets/operatornativeassets/texture2d/dirt_0.png", requireReadable: false);
			Texture2D val6 = LoadRequiredForestTerrainTexture("assets/operatornativeassets/texture2d/floor_rock_gray_basecolor.png", requireReadable: false);
			Texture2D val7 = LoadRequiredForestTerrainTexture("assets/operatornativeassets/texture2d/floor_grass_normal.png", requireReadable: false);
			Texture2D val8 = LoadRequiredForestTerrainTexture("assets/operatornativeassets/texture2d/floor_rock_gray_normal.png", requireReadable: false);
			Texture2D val9 = LoadRequiredForestTerrainTexture("assets/operatornativeassets/texture2d/grassgreen_qheqg2_maskmap.png", requireReadable: false);
			Texture2D val10 = LoadRequiredForestTerrainTexture("assets/operatornativeassets/texture2d/aset_rock_granite_m_rgasy_maskmap.png", requireReadable: false);
			Texture2D val11 = LoadRequiredForestTerrainTexture("assets/operatornativeassets/texture2d/aset_rock_granite_m_rgasy_maskmap.png", requireReadable: false);
			if ((Object)(object)val4 == (Object)null || (Object)(object)val5 == (Object)null || (Object)(object)val6 == (Object)null || (Object)(object)val7 == (Object)null || (Object)(object)val8 == (Object)null || (Object)(object)val9 == (Object)null || (Object)(object)val10 == (Object)null || (Object)(object)val11 == (Object)null)
			{
				return false;
			}
			TerrainData val12 = new TerrainData
			{
				name = "MOD_UkrainianForest_RuntimeTerrainData",
				heightmapResolution = 1025,
				alphamapResolution = 1024,
				baseMapResolution = 2048,
				size = new Vector3(94f, 32f, 168f)
			};
			val12.SetDetailResolution(512, 16);
			Il2CppStructArray<Color32> pixels = val2.GetPixels32();
			Il2CppStructArray<float> val13 = AllocateIl2CppFloatArray(1025, 1025);
			Span<float> span = val13.AsSpan();
			for (int i = 0; i < 1025; i++)
			{
				for (int j = 0; j < 1025; j++)
				{
					Color32 val14 = ((Il2CppArrayBase<Color32>)(object)pixels)[i * 1025 + j];
					span[i * 1025 + j] = (float)((val14.r << 8) | val14.g) / 65535f;
				}
			}
			val12.SetHeights(0, 0, (Il2CppObjectBase)(object)val13);
			Il2CppReferenceArray<TerrainLayer> val15 = new Il2CppReferenceArray<TerrainLayer>(3L);
			((Il2CppArrayBase<TerrainLayer>)(object)val15)[0] = CreateRuntimeTerrainLayer("MOD_UkrainianForest_Grass", val4, val7, val9, new Vector2(4.88f, 5.78f), 0.82f);
			((Il2CppArrayBase<TerrainLayer>)(object)val15)[1] = CreateRuntimeTerrainLayer("MOD_UkrainianForest_Dirt", val5, val7, val10, new Vector2(5.95f, 4.74f), 0.58f);
			((Il2CppArrayBase<TerrainLayer>)(object)val15)[2] = CreateRuntimeTerrainLayer("MOD_UkrainianForest_Rock", val6, val8, val11, new Vector2(4.25f, 5.21f), 0.86f);
			val12.terrainLayers = val15;
			Il2CppStructArray<Color32> pixels2 = val3.GetPixels32();
			Il2CppStructArray<float> val16 = AllocateIl2CppFloatArray(1024, 1024, 3);
			Span<float> span2 = val16.AsSpan();
			for (int k = 0; k < 1024; k++)
			{
				for (int l = 0; l < 1024; l++)
				{
					Color32 val17 = ((Il2CppArrayBase<Color32>)(object)pixels2)[k * 1024 + l];
					float num = (float)(int)val17.r / 255f;
					float num2 = (float)(int)val17.g / 255f;
					float num3 = (float)(int)val17.b / 255f;
					float num4 = num + num2 + num3;
					if (num4 <= 1E-05f)
					{
						num = 1f;
						num2 = 0f;
						num3 = 0f;
					}
					else
					{
						num /= num4;
						num2 /= num4;
						num3 /= num4;
					}
					int num5 = (k * 1024 + l) * 3;
					span2[num5] = num;
					span2[num5 + 1] = num2;
					span2[num5 + 2] = num3;
				}
			}
			val12.SetAlphamaps(0, 0, (Il2CppObjectBase)(object)val16);
			val12.wavingGrassStrength = 0.12f;
			val12.wavingGrassAmount = 0.18f;
			val12.wavingGrassSpeed = 0.55f;
			Terrain val18 = ((Component)val).GetComponent<Terrain>();
			if ((Object)(object)val18 == (Object)null)
			{
				val18 = ((Component)val).gameObject.AddComponent<Terrain>();
			}
			TerrainCollider val19 = ((Component)val).GetComponent<TerrainCollider>();
			if ((Object)(object)val19 == (Object)null)
			{
				val19 = ((Component)val).gameObject.AddComponent<TerrainCollider>();
			}
			val.position = new Vector3(-47f, -2f, -36f);
			val18.terrainData = val12;
			val19.terrainData = val12;
			val18.materialType = (MaterialType)3;
			val18.drawInstanced = true;
			val18.drawTreesAndFoliage = false;
			val18.heightmapPixelError = 5f;
			val18.basemapDistance = 1000f;
			val18.treeDistance = 5000f;
			val18.treeBillboardDistance = 50f;
			val18.detailObjectDistance = 200f;
			val18.detailObjectDensity = 1f;
			val18.Flush();
			Physics.SyncTransforms();
			runtimeForestTerrainData = val12;
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogInfo((object)("Runtime TerrainData reconstructed and bound before spawn handoff: root=" + ((Object)val).name + ", size=" + ((object)val12.size/*cast due to constrained. prefix*/).ToString() + ", heightmap=" + val12.heightmapResolution + ", alphamap=" + val12.alphamapResolution + ", layers=" + ((Il2CppArrayBase<TerrainLayer>)(object)val12.terrainLayers).Length + ", colliderBound=" + ((Object)(object)val19.terrainData == (Object)(object)val12) + "."));
			}
			return true;
		}
		catch (Exception ex)
		{
			ManualLogSource obj5 = log;
			if (obj5 != null)
			{
				obj5.LogError((object)("Runtime TerrainData reconstruction failed: " + ex));
			}
			ReleaseRuntimeForestTerrainData();
			return false;
		}
	}

	private Texture2D LoadRequiredForestTerrainTexture(string assetName, bool requireReadable)
	{
		string diagnostic;
		Texture2D val = NativeAssetBundleLoader.LoadTexture2D(bundle, assetName, out diagnostic);
		if ((Object)(object)val == (Object)null)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogError((object)("Required runtime terrain texture could not be loaded: " + assetName + "; " + diagnostic));
			}
			return null;
		}
		if (requireReadable && !((Texture)val).isReadable)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogError((object)("Required numerical terrain payload is not readable: " + assetName + "."));
			}
			return null;
		}
		return val;
	}

	private Texture3D LoadPvpMapTonemapLut()
	{
		//IL_018d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0192: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)pvpMapTonemapLut != (Object)null)
		{
			return pvpMapTonemapLut;
		}
		if (pvpMapTonemapLutLoadAttempted)
		{
			return null;
		}
		pvpMapTonemapLutLoadAttempted = true;
		string diagnostic;
		Texture3D val = NativeAssetBundleLoader.LoadTexture3D(bundle, "assets/operatornativeassets/texture3d/pvpmap_agx_powerful_lut.asset", out diagnostic);
		if ((Object)(object)val == (Object)null)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)("PVP-map external tonemap LUT could not be loaded; HDRP will use the explicit non-parity ACES fallback. asset=assets/operatornativeassets/texture3d/pvpmap_agx_powerful_lut.asset; " + diagnostic));
			}
			return null;
		}
		if (((Texture)val).width != 32 || ((Texture)val).height != 32 || val.depth != 32)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("PVP-map external tonemap LUT has an unexpected shape: " + ((Texture)val).width + "x" + ((Texture)val).height + "x" + val.depth + "; expected " + 32 + "^3. HDRP will use the explicit non-parity ACES fallback."));
			}
			return null;
		}
		pvpMapTonemapLut = val;
		ManualLogSource obj3 = log;
		if (obj3 != null)
		{
			obj3.LogInfo((object)("Loaded exact PVP-map external tonemap LUT: name=" + ((Object)val).name + ", size=" + ((Texture)val).width + "x" + ((Texture)val).height + "x" + val.depth + ", format=" + ((object)val.format/*cast due to constrained. prefix*/).ToString() + ", mips=" + ((Texture)val).mipmapCount + "."));
		}
		return pvpMapTonemapLut;
	}

	private static TerrainLayer CreateRuntimeTerrainLayer(string name, Texture2D diffuse, Texture2D normal, Texture2D mask, Vector2 tileSize, float normalScale)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Expected O, but got Unknown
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

	private unsafe static Il2CppStructArray<float> AllocateIl2CppFloatArray(params int[] dimensions)
	{
		if (dimensions == null || dimensions.Length < 2 || dimensions.Length > 3)
		{
			throw new ArgumentOutOfRangeException("dimensions", "Terrain payload arrays must be rank 2 or 3.");
		}
		ulong[] array = new ulong[dimensions.Length];
		ulong[] array2 = new ulong[dimensions.Length];
		for (int i = 0; i < dimensions.Length; i++)
		{
			if (dimensions[i] <= 0)
			{
				throw new ArgumentOutOfRangeException("dimensions", "Terrain payload dimensions must be positive.");
			}
			array[i] = (ulong)dimensions[i];
		}
		IntPtr intPtr = IL2CPP.il2cpp_array_class_get(IL2CPP.il2cpp_class_get_element_class(((Il2CppObjectBase)new Il2CppStructArray<float>(1L)).ObjectClass), (uint)dimensions.Length);
		if (intPtr == IntPtr.Zero)
		{
			throw new InvalidOperationException("Could not resolve the IL2CPP float[,,] array class for terrain reconstruction.");
		}
		IntPtr intPtr2;
		fixed (ulong* ptr = array)
		{
			fixed (ulong* ptr2 = array2)
			{
				intPtr2 = IL2CPP.il2cpp_array_new_full(intPtr, ref *ptr, ref *ptr2);
			}
		}
		if (intPtr2 == IntPtr.Zero)
		{
			throw new InvalidOperationException("IL2CPP failed to allocate a native terrain payload array.");
		}
		return new Il2CppStructArray<float>(intPtr2);
	}

	private unsafe static Il2CppStructArray<int> AllocateIl2CppIntArray(params int[] dimensions)
	{
		if (dimensions == null || dimensions.Length != 2)
		{
			throw new ArgumentOutOfRangeException("dimensions", "Terrain detail arrays must be rank 2.");
		}
		ulong[] array = new ulong[dimensions.Length];
		ulong[] array2 = new ulong[dimensions.Length];
		for (int i = 0; i < dimensions.Length; i++)
		{
			if (dimensions[i] <= 0)
			{
				throw new ArgumentOutOfRangeException("dimensions", "Terrain detail dimensions must be positive.");
			}
			array[i] = (ulong)dimensions[i];
		}
		IntPtr intPtr = IL2CPP.il2cpp_array_class_get(IL2CPP.il2cpp_class_get_element_class(((Il2CppObjectBase)new Il2CppStructArray<int>(1L)).ObjectClass), (uint)dimensions.Length);
		if (intPtr == IntPtr.Zero)
		{
			throw new InvalidOperationException("Could not resolve the IL2CPP int[,] array class for TerrainData details.");
		}
		IntPtr intPtr2;
		fixed (ulong* ptr = array)
		{
			fixed (ulong* ptr2 = array2)
			{
				intPtr2 = IL2CPP.il2cpp_array_new_full(intPtr, ref *ptr, ref *ptr2);
			}
		}
		if (intPtr2 == IntPtr.Zero)
		{
			throw new InvalidOperationException("IL2CPP failed to allocate a native terrain detail array.");
		}
		return new Il2CppStructArray<int>(intPtr2);
	}

	private static Component GetOrAddComponentByManagedType(GameObject gameObject, Type componentType, out bool added)
	{
		added = false;
		if ((Object)(object)gameObject == (Object)null)
		{
			throw new ArgumentNullException("gameObject");
		}
		if (componentType == null)
		{
			throw new ArgumentNullException("componentType");
		}
		MethodInfo methodInfo = null;
		MethodInfo methodInfo2 = null;
		MethodInfo[] methods = typeof(GameObject).GetMethods(BindingFlags.Instance | BindingFlags.Public);
		foreach (MethodInfo methodInfo3 in methods)
		{
			if (!methodInfo3.IsGenericMethodDefinition || methodInfo3.GetGenericArguments().Length != 1 || methodInfo3.GetParameters().Length != 0)
			{
				continue;
			}
			if (methodInfo3.Name == "GetComponent")
			{
				if ((object)methodInfo == null)
				{
					methodInfo = methodInfo3;
				}
			}
			else if (methodInfo3.Name == "AddComponent" && (object)methodInfo2 == null)
			{
				methodInfo2 = methodInfo3;
			}
		}
		if (methodInfo == null || methodInfo2 == null)
		{
			throw new MissingMethodException("Generated GameObject generic component APIs are unavailable.");
		}
		object? obj = methodInfo.MakeGenericMethod(componentType).Invoke(gameObject, null);
		Component val = (Component)((obj is Component) ? obj : null);
		if ((Object)(object)val != (Object)null)
		{
			return val;
		}
		object? obj2 = methodInfo2.MakeGenericMethod(componentType).Invoke(gameObject, null);
		object? obj3 = ((obj2 is Component) ? obj2 : null);
		if ((Object)obj3 == (Object)null)
		{
			throw new InvalidOperationException("Unity returned no component from AddComponent<" + componentType.FullName + ">().");
		}
		added = true;
		return (Component)obj3;
	}

	private void ConfigureNativeTerrainBrgGrassAudit(Transform map)
	{
		//IL_0181: Unknown result type (might be due to invalid IL or missing references)
		//IL_0192: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0226: Unknown result type (might be due to invalid IL or missing references)
		//IL_022b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0233: Unknown result type (might be due to invalid IL or missing references)
		//IL_023a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0245: Unknown result type (might be due to invalid IL or missing references)
		//IL_0250: Unknown result type (might be due to invalid IL or missing references)
		//IL_025b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0266: Unknown result type (might be due to invalid IL or missing references)
		//IL_0271: Unknown result type (might be due to invalid IL or missing references)
		//IL_027c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0287: Unknown result type (might be due to invalid IL or missing references)
		//IL_029c: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_02cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_02da: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e1: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0304: Expected O, but got Unknown
		//IL_03bb: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_03cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_03f2: Unknown result type (might be due to invalid IL or missing references)
		if (!IsNativeTerrainBrgGrassAuditEnabled() || (Object)(object)map == (Object)null)
		{
			return;
		}
		Transform val = map.Find("NATIVE_Ground_HillyTerrain");
		Terrain val2 = (((Object)(object)val == (Object)null) ? null : ((Component)val).GetComponent<Terrain>());
		TerrainData val3 = (((Object)(object)val2 == (Object)null) ? null : val2.terrainData);
		Transform val4 = map.Find("NATIVE_DIRECT_FOLIAGE");
		if ((Object)(object)val2 == (Object)null || (Object)(object)val3 == (Object)null || (Object)(object)val4 == (Object)null)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)"Native TerrainBRG grass audit was requested but the terrain/detail source root is unavailable.");
			}
			return;
		}
		List<Transform> list = new List<Transform>();
		foreach (Transform componentsInChild in ((Component)val4).GetComponentsInChildren<Transform>(true))
		{
			if (!((Object)(object)componentsInChild == (Object)null) && !((Object)(object)componentsInChild == (Object)(object)val4) && ((Object)componentsInChild).name.StartsWith("NATIVE_GRASS_", StringComparison.OrdinalIgnoreCase))
			{
				list.Add(componentsInChild);
			}
		}
		if (list.Count == 0)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)"Native TerrainBRG grass audit found no complete NATIVE_GRASS roots; leaving the direct grass route unchanged.");
			}
			return;
		}
		Type type = AccessTools.TypeByName("BRGInstancedRenderer.TerrainBRGRegisterer");
		if (type == null)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)"Native TerrainBRG grass audit could not resolve BRGInstancedRenderer.TerrainBRGRegisterer in this game build.");
			}
			return;
		}
		GameObject val5 = null;
		Component val6 = null;
		bool added = false;
		try
		{
			val5 = Object.Instantiate<GameObject>(((Component)list[0]).gameObject);
			((Object)val5).name = "MOD_BRGTerrainDetailPrototype_Grass";
			val5.transform.SetParent(val, false);
			val5.transform.localPosition = new Vector3(0f, -1000f, 0f);
			val5.transform.localRotation = Quaternion.identity;
			val5.transform.localScale = Vector3.one;
			foreach (Collider componentsInChild2 in val5.GetComponentsInChildren<Collider>(true))
			{
				componentsInChild2.enabled = false;
			}
			foreach (LODGroup componentsInChild3 in val5.GetComponentsInChildren<LODGroup>(true))
			{
				componentsInChild3.animateCrossFading = false;
				componentsInChild3.ForceLOD(0);
			}
			val5.SetActive(false);
			DetailPrototype val7 = new DetailPrototype
			{
				prototype = val5,
				prototypeTexture = null,
				minWidth = 0.36f,
				maxWidth = 0.62f,
				minHeight = 0.36f,
				maxHeight = 0.62f,
				noiseSeed = 1063308182,
				noiseSpread = 4.5f,
				density = 0.5f,
				healthyColor = new Color(0.2627451f, 83f / 85f, 14f / 85f, 1f),
				dryColor = new Color(41f / 51f, 0.7372549f, 0.101960786f, 1f),
				renderMode = (DetailRenderMode)1,
				usePrototypeMesh = true,
				useInstancing = true,
				useDensityScaling = true,
				alignToGround = 1f,
				positionJitter = 0f,
				targetCoverage = 1f
			};
			Il2CppReferenceArray<DetailPrototype> val8 = new Il2CppReferenceArray<DetailPrototype>(1L);
			((Il2CppArrayBase<DetailPrototype>)(object)val8)[0] = val7;
			val3.detailPrototypes = val8;
			int detailWidth = val3.detailWidth;
			int detailHeight = val3.detailHeight;
			if (detailWidth < 2 || detailHeight < 2)
			{
				throw new InvalidOperationException("Runtime TerrainData has an invalid detail resolution " + detailWidth + "x" + detailHeight + ".");
			}
			Il2CppStructArray<int> val9 = AllocateIl2CppIntArray(detailHeight, detailWidth);
			Span<int> span = val9.AsSpan();
			int num = 0;
			int val10 = 0;
			foreach (Transform item in list)
			{
				Vector3 val11 = ((Component)val2).transform.InverseTransformPoint(item.position);
				int num2 = Mathf.Clamp(Mathf.FloorToInt(val11.x / val3.size.x * (float)detailWidth), 0, detailWidth - 1);
				int index = Mathf.Clamp(Mathf.FloorToInt(val11.z / val3.size.z * (float)detailHeight), 0, detailHeight - 1) * detailWidth + num2;
				if (span[index] == 0)
				{
					num++;
				}
				span[index] = Math.Min(16, span[index] + 1);
				val10 = Math.Max(val10, span[index]);
			}
			val3.SetDetailLayer(0, 0, 0, (Il2CppObjectBase)(object)val9);
			val3.RefreshPrototypes();
			val2.detailObjectDistance = 200f;
			val2.detailObjectDensity = 1f;
			val2.drawTreesAndFoliage = false;
			val6 = GetOrAddComponentByManagedType(((Component)val2).gameObject, type, out added);
			if ((Object)(object)val6 == (Object)null)
			{
				throw new InvalidOperationException("Unity did not create the TerrainBRGRegisterer component.");
			}
			Behaviour val12 = (Behaviour)(object)((val6 is Behaviour) ? val6 : null);
			if (val12 != null)
			{
				val12.enabled = false;
			}
			bool flag = TryWriteReflectedMember(type, val6, "_terrain", val2);
			bool flag2 = TryWriteReflectedMember(type, val6, "_terrainData", val3);
			bool flag3 = TryWriteReflectedMember(type, val6, "disableBuiltInRendering", true);
			if (!flag || !flag2 || !flag3)
			{
				throw new InvalidOperationException("TerrainBRGRegisterer did not expose its required terrain/data/disableBuiltInRendering members. terrain=" + flag + ", data=" + flag2 + ", builtIn=" + flag3 + ".");
			}
			Behaviour val13 = (Behaviour)(object)((val6 is Behaviour) ? val6 : null);
			if (val13 != null)
			{
				val13.enabled = true;
			}
			MethodInfo methodInfo = AccessTools.Method(type, "Refresh", Type.EmptyTypes, (Type[])null);
			if (methodInfo == null)
			{
				throw new MissingMethodException(type.FullName, "Refresh");
			}
			methodInfo.Invoke(val6, null);
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogInfo((object)("Native TerrainBRG grass audit configured: directGrassRoots=" + list.Count + ", detailResolution=" + detailWidth + "x" + detailHeight + ", populatedCells=" + num + ", maxCellDensity=" + val10 + ", prototype=" + ((Object)val5).name + ", directGrassRetained=true pending player-camera BRG proof."));
			}
		}
		catch (Exception ex)
		{
			if (added && (Object)(object)val6 != (Object)null)
			{
				Object.Destroy((Object)(object)val6);
			}
			if ((Object)(object)val5 != (Object)null)
			{
				Object.Destroy((Object)(object)val5);
			}
			ManualLogSource obj5 = log;
			if (obj5 != null)
			{
				obj5.LogWarning((object)("Native TerrainBRG grass audit failed safely; direct grass remains authoritative. " + ex.Message));
			}
		}
	}

	private void RepairNativeTerrainMaterials(GameObject instance)
	{
		//IL_014a: Unknown result type (might be due to invalid IL or missing references)
		//IL_014f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0168: Expected O, but got Unknown
		//IL_00db: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f9: Expected O, but got Unknown
		//IL_0385: Unknown result type (might be due to invalid IL or missing references)
		//IL_038a: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f8: Unknown result type (might be due to invalid IL or missing references)
		//IL_02fd: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)instance == (Object)null)
		{
			return;
		}
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		foreach (Terrain componentsInChild in instance.GetComponentsInChildren<Terrain>(true))
		{
			if ((Object)(object)componentsInChild == (Object)null || (Object)(object)componentsInChild.terrainData == (Object)null)
			{
				continue;
			}
			num++;
			Shader val = FindInstalledTerrainShader();
			Transform val2 = ((Component)componentsInChild).transform.Find("NATIVE_Ground_HillyTerrain_RenderFallback");
			if ((Object)(object)val == (Object)null)
			{
				if ((Object)(object)val2 != (Object)null)
				{
					((Component)val2).gameObject.SetActive(true);
					num3++;
				}
				((Behaviour)componentsInChild).enabled = false;
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogError((object)("Native Terrain renderer disabled because neither installed InTerra nor HDRP/TerrainLit was found; enabled the same-height render fallback while retaining TerrainCollider. root=" + ((Object)componentsInChild).name + "."));
				}
				continue;
			}
			Material materialTemplate = componentsInChild.materialTemplate;
			Material val3 = null;
			if ((Object)(object)materialTemplate != (Object)null)
			{
				try
				{
					val3 = new Material(materialTemplate)
					{
						name = "MOD_NATIVE_TERRAIN_TEMPLATE_" + ((Object)componentsInChild).name
					};
					val3.shader = val;
				}
				catch (Exception ex)
				{
					ManualLogSource obj2 = log;
					if (obj2 != null)
					{
						obj2.LogWarning((object)("Native Terrain template clone failed; falling back to a resident shader material: " + ex.Message));
					}
					if ((Object)(object)val3 != (Object)null)
					{
						Object.Destroy((Object)(object)val3);
					}
					val3 = null;
				}
			}
			if ((Object)(object)val3 == (Object)null)
			{
				val3 = new Material(val)
				{
					name = "MOD_NATIVE_TERRAIN_TEMPLATE_" + ((Object)componentsInChild).name
				};
			}
			bool flag = HasCompleteTerrainLayerMaskContract(componentsInChild.terrainData);
			ConfigureNativeTerrainMaterialState(val3, flag);
			componentsInChild.materialType = (MaterialType)3;
			componentsInChild.materialTemplate = val3;
			componentsInChild.drawInstanced = true;
			componentsInChild.heightmapPixelError = 5f;
			componentsInChild.basemapDistance = 1000f;
			componentsInChild.treeDistance = 5000f;
			componentsInChild.treeBillboardDistance = 50f;
			componentsInChild.detailObjectDistance = 200f;
			componentsInChild.detailObjectDensity = 1f;
			componentsInChild.drawTreesAndFoliage = false;
			((Behaviour)componentsInChild).enabled = true;
			componentsInChild.Flush();
			if ((Object)(object)val2 != (Object)null)
			{
				((Component)val2).gameObject.SetActive(false);
			}
			num2++;
			Il2CppReferenceArray<TerrainLayer> terrainLayers = componentsInChild.terrainData.terrainLayers;
			List<string> list = new List<string>();
			if (terrainLayers != null)
			{
				foreach (TerrainLayer item in (Il2CppArrayBase<TerrainLayer>)(object)terrainLayers)
				{
					if (!((Object)(object)item == (Object)null))
					{
						list.Add(((Object)item).name + "[diffuse=" + (((Object)(object)item.diffuseTexture == (Object)null) ? "<null>" : ((Object)item.diffuseTexture).name) + ",normal=" + (((Object)(object)item.normalMapTexture == (Object)null) ? "<null>" : ((Object)item.normalMapTexture).name) + ",mask=" + (((Object)(object)item.maskMapTexture == (Object)null) ? "<null>" : ((Object)item.maskMapTexture).name) + ",tile=" + ((object)item.tileSize/*cast due to constrained. prefix*/).ToString() + "]");
					}
				}
			}
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogInfo((object)("Native Terrain material rehydrated: root=" + ((Object)componentsInChild).name + ", shader=" + ((Object)val).name + ", size=" + ((object)componentsInChild.terrainData.size/*cast due to constrained. prefix*/).ToString() + ", heightmap=" + componentsInChild.terrainData.heightmapResolution + ", alphamap=" + componentsInChild.terrainData.alphamapResolution + ", heightBlend=" + (flag ? "mask-backed" : "disabled-no-layer-masks") + ", layers=[" + string.Join("; ", list) + "]."));
			}
		}
		if (num > 0)
		{
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogInfo((object)("Native Terrain material pass complete: terrains=" + num + ", rehydrated=" + num2 + ", fallbackActivated=" + num3 + "."));
			}
		}
	}

	private static Shader FindInstalledTerrainShader()
	{
		Shader val = Shader.Find("InTerra/HDRP Tessellation/Terrain (Lit with Features) 2023.1 or Heigher") ?? Shader.Find("InTerra/HDRP/Terrain (Lit with Features) 2023.1 or Heigher") ?? Shader.Find("HDRP/TerrainLit");
		if ((Object)(object)val != (Object)null)
		{
			return val;
		}
		try
		{
			foreach (Shader item in Resources.FindObjectsOfTypeAll<Shader>())
			{
				if (!((Object)(object)item == (Object)null) && !string.IsNullOrEmpty(((Object)item).name) && (((Object)item).name.Equals("InTerra/HDRP Tessellation/Terrain (Lit with Features) 2023.1 or Heigher", StringComparison.OrdinalIgnoreCase) || ((Object)item).name.Equals("InTerra/HDRP/Terrain (Lit with Features) 2023.1 or Heigher", StringComparison.OrdinalIgnoreCase) || ((Object)item).name.Equals("HDRP/TerrainLit", StringComparison.OrdinalIgnoreCase)))
				{
					return item;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static bool HasCompleteTerrainLayerMaskContract(TerrainData terrainData)
	{
		if ((Object)(object)terrainData == (Object)null || terrainData.terrainLayers == null || ((Il2CppArrayBase<TerrainLayer>)(object)terrainData.terrainLayers).Length == 0)
		{
			return false;
		}
		foreach (TerrainLayer item in (Il2CppArrayBase<TerrainLayer>)(object)terrainData.terrainLayers)
		{
			if ((Object)(object)item == (Object)null || (Object)(object)item.maskMapTexture == (Object)null)
			{
				return false;
			}
		}
		return true;
	}

	private static void ConfigureNativeTerrainMaterialState(Material material, bool enableMaskBackedHeightBlend)
	{
		if (!((Object)(object)material == (Object)null))
		{
			enableMaskBackedHeightBlend = false;
			if (material.HasProperty("_EnableHeightBlend"))
			{
				material.SetFloat("_EnableHeightBlend", 0f);
			}
			if (material.HasProperty("_HeightmapBlending"))
			{
				material.SetFloat("_HeightmapBlending", 0f);
			}
			SetMaterialKeyword(material, "_TERRAIN_BLEND_HEIGHT", enabled: false);
			if (material.HasProperty("_EnableInstancedPerPixelNormal"))
			{
				material.SetFloat("_EnableInstancedPerPixelNormal", 1f);
			}
			if (material.HasProperty("_Smoothness"))
			{
				material.SetFloat("_Smoothness", 0f);
			}
			if (material.HasProperty("_SmoothnessRemapMin"))
			{
				material.SetFloat("_SmoothnessRemapMin", 0f);
			}
			if (material.HasProperty("_SmoothnessRemapMax"))
			{
				material.SetFloat("_SmoothnessRemapMax", 0f);
			}
			if (material.HasProperty("_Metallic"))
			{
				material.SetFloat("_Metallic", 0f);
			}
			if (material.HasProperty("_MetallicRemapMin"))
			{
				material.SetFloat("_MetallicRemapMin", 0f);
			}
			if (material.HasProperty("_MetallicRemapMax"))
			{
				material.SetFloat("_MetallicRemapMax", 0f);
			}
			if (material.HasProperty("_ReceivesSSR"))
			{
				material.SetFloat("_ReceivesSSR", 0f);
			}
			if (material.HasProperty("_GlossyReflections"))
			{
				material.SetFloat("_GlossyReflections", 0f);
			}
			if (material.HasProperty("_SpecularHighlights"))
			{
				material.SetFloat("_SpecularHighlights", 0f);
			}
			if (material.HasProperty("_HeightTransition"))
			{
				material.SetFloat("_HeightTransition", 30f);
			}
			if (material.HasProperty("_Distance_HeightTransition"))
			{
				material.SetFloat("_Distance_HeightTransition", 29.4f);
			}
			if (material.HasProperty("_MipMapLevel"))
			{
				material.SetFloat("_MipMapLevel", -5f);
			}
			if (material.HasProperty("_TerrainColorTintStrenght"))
			{
				material.SetFloat("_TerrainColorTintStrenght", 0f);
			}
			if (material.HasProperty("_TerrainNormalTintStrenght"))
			{
				material.SetFloat("_TerrainNormalTintStrenght", 0f);
			}
			material.EnableKeyword("_TERRAIN_DISTANCEBLEND");
			material.EnableKeyword("_TERRAIN_INSTANCED_PERPIXEL_NORMAL");
			if ((Object)(object)material.shader != (Object)null && ((Object)material.shader).name.IndexOf("Tessellation", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				material.EnableKeyword("_TESSELLATION_PHONG");
			}
			material.renderQueue = 2225;
		}
	}

	private static bool IsNativeMaterialLibraryRenderer(Renderer renderer)
	{
		Transform val = (((Object)(object)renderer == (Object)null) ? null : ((Component)renderer).transform);
		while ((Object)(object)val != (Object)null)
		{
			if (((Object)val).name.Equals("NATIVE_MATERIAL_LIBRARY", StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
			val = val.parent;
		}
		return false;
	}

	private static bool IsCompleteRawPineMaterialName(string materialName)
	{
		if (!materialName.Equals("Pine_Needle", StringComparison.OrdinalIgnoreCase) && !materialName.Equals("pine_bark", StringComparison.OrdinalIgnoreCase))
		{
			return materialName.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private static string GetCompleteRawPineMaterialAssetName(string materialName)
	{
		if (materialName.Equals("Pine_Needle", StringComparison.OrdinalIgnoreCase))
		{
			return "assets/operatornativeassets/ukrainianpinecandidate/source/pine_needle.raw.yaml";
		}
		if (materialName.Equals("pine_bark", StringComparison.OrdinalIgnoreCase))
		{
			return "assets/operatornativeassets/ukrainianpinecandidate/source/pine_bark.raw.yaml";
		}
		if (materialName.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase))
		{
			return "assets/operatornativeassets/ukrainianpinecandidate/source/trunk_pine_var4.raw.yaml";
		}
		return null;
	}

	private void ApplyBundledRawPineMaterialState(string materialName, Material destination)
	{
		//IL_0205: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)destination == (Object)null || !IsCompleteRawPineMaterialName(materialName))
		{
			return;
		}
		string completeRawPineMaterialAssetName = GetCompleteRawPineMaterialAssetName(materialName);
		if (string.IsNullOrEmpty(completeRawPineMaterialAssetName))
		{
			LogRawPineMaterialLoadFailureOnce(materialName, "raw material asset name is unavailable");
			return;
		}
		if (!rawNativeMaterialStates.TryGetValue(materialName, out var value))
		{
			try
			{
				TextAsset val = LoadVerifiedRawPineMaterialAsset(completeRawPineMaterialAssetName);
				if ((Object)(object)val == (Object)null || string.IsNullOrWhiteSpace(val.text))
				{
					LogRawPineMaterialLoadFailureOnce(materialName, "TextAsset is absent or empty: " + completeRawPineMaterialAssetName);
					return;
				}
				value = ParseRawNativeMaterialState(val.text, completeRawPineMaterialAssetName);
				if (!value.Name.Equals(materialName, StringComparison.OrdinalIgnoreCase) || value.Floats.Count == 0 || value.Vectors.Count == 0 || value.ValidKeywords.Count == 0 || value.RenderQueue < 0)
				{
					LogRawPineMaterialLoadFailureOnce(materialName, "raw state is incomplete or names a different material: " + completeRawPineMaterialAssetName);
					return;
				}
				rawNativeMaterialStates[materialName] = value;
			}
			catch (Exception ex)
			{
				LogRawPineMaterialLoadFailureOnce(materialName, "could not load or parse " + completeRawPineMaterialAssetName + ": " + ex.Message);
				return;
			}
		}
		try
		{
			Il2CppStringArray shaderKeywords = destination.shaderKeywords;
			if (shaderKeywords != null)
			{
				foreach (string item in (Il2CppArrayBase<string>)(object)shaderKeywords)
				{
					if (!string.IsNullOrEmpty(item))
					{
						destination.DisableKeyword(item);
					}
				}
			}
			foreach (string invalidKeyword in value.InvalidKeywords)
			{
				destination.DisableKeyword(invalidKeyword);
			}
			int num = 0;
			foreach (KeyValuePair<string, float> @float in value.Floats)
			{
				try
				{
					destination.SetFloat(@float.Key, @float.Value);
					num++;
				}
				catch
				{
				}
			}
			int num2 = 0;
			foreach (KeyValuePair<string, Vector4> vector in value.Vectors)
			{
				try
				{
					destination.SetVector(vector.Key, vector.Value);
					num2++;
				}
				catch
				{
				}
			}
			foreach (string validKeyword in value.ValidKeywords)
			{
				destination.EnableKeyword(validKeyword);
			}
			foreach (KeyValuePair<string, string> tag in value.Tags)
			{
				destination.SetOverrideTag(tag.Key, tag.Value);
			}
			foreach (string disabledPass in value.DisabledPasses)
			{
				destination.SetShaderPassEnabled(disabledPass, false);
			}
			destination.renderQueue = value.RenderQueue;
			completeRawPineMaterialInstanceIds.Add(((Object)destination).GetInstanceID());
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogInfo((object)("Complete raw pine material state applied: material=" + materialName + ", asset=" + completeRawPineMaterialAssetName + ", floats=" + num + "/" + value.Floats.Count + ", vectors=" + num2 + "/" + value.Vectors.Count + ", validKeywords=" + value.ValidKeywords.Count + ", invalidKeywords=" + value.InvalidKeywords.Count + ", tags=" + value.Tags.Count + ", disabledPasses=" + value.DisabledPasses.Count + ", renderQueue=" + value.RenderQueue + "."));
			}
		}
		catch (Exception ex2)
		{
			LogRawPineMaterialLoadFailureOnce(materialName, "could not apply complete raw state: " + ex2.Message);
		}
	}

	private TextAsset LoadVerifiedRawPineMaterialAsset(string assetName)
	{
		if (string.IsNullOrWhiteSpace(assetName))
		{
			return null;
		}
		if ((Object)(object)bundle != (Object)null)
		{
			try
			{
				TextAsset val = bundle.LoadAsset<TextAsset>(assetName);
				if ((Object)(object)val != (Object)null)
				{
					return val;
				}
			}
			catch
			{
			}
		}
		TextAsset obj2 = CerberusNativeTabFix.LoadVerifiedMapDependencyAsset<TextAsset>("community.ukrainian-forest.ukrainian-forest", assetName);
		if ((Object)(object)obj2 != (Object)null)
		{
			ManualLogSource obj3 = log;
			if (obj3 == null)
			{
				return obj2;
			}
			obj3.LogInfo((object)("Borrowed verified Forest dependency asset from Modded Operations: " + assetName + "."));
		}
		return obj2;
	}

	private void LogRawPineMaterialLoadFailureOnce(string materialName, string reason)
	{
		if (rawNativeMaterialLoadFailures.Add(materialName ?? "<null>"))
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogError((object)("Complete raw pine material state FAILED for " + materialName + ": " + reason + ". The pine visual contract is not valid."));
			}
		}
	}

	private static RawNativeMaterialState ParseRawNativeMaterialState(string yaml, string assetName)
	{
		//IL_02a6: Unknown result type (might be due to invalid IL or missing references)
		if (string.IsNullOrWhiteSpace(yaml))
		{
			throw new InvalidDataException("Raw material YAML is empty.");
		}
		RawNativeMaterialState rawNativeMaterialState = new RawNativeMaterialState
		{
			AssetName = (assetName ?? string.Empty)
		};
		RawMaterialYamlSection rawMaterialYamlSection = RawMaterialYamlSection.None;
		string[] array = yaml.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i].Trim();
			if (text.Length == 0 || text.StartsWith("%", StringComparison.Ordinal) || text.StartsWith("---", StringComparison.Ordinal))
			{
				continue;
			}
			if (text.Equals("m_ValidKeywords:", StringComparison.Ordinal))
			{
				rawMaterialYamlSection = RawMaterialYamlSection.ValidKeywords;
				continue;
			}
			if (text.Equals("m_InvalidKeywords:", StringComparison.Ordinal))
			{
				rawMaterialYamlSection = RawMaterialYamlSection.InvalidKeywords;
				continue;
			}
			if (text.Equals("stringTagMap:", StringComparison.Ordinal))
			{
				rawMaterialYamlSection = RawMaterialYamlSection.Tags;
				continue;
			}
			if (text.Equals("disabledShaderPasses:", StringComparison.Ordinal))
			{
				rawMaterialYamlSection = RawMaterialYamlSection.DisabledPasses;
				continue;
			}
			if (text.Equals("m_Floats:", StringComparison.Ordinal))
			{
				rawMaterialYamlSection = RawMaterialYamlSection.Floats;
				continue;
			}
			if (text.Equals("m_Colors:", StringComparison.Ordinal))
			{
				rawMaterialYamlSection = RawMaterialYamlSection.Vectors;
				continue;
			}
			if (text.StartsWith("m_BuildTextureStacks:", StringComparison.Ordinal))
			{
				rawMaterialYamlSection = RawMaterialYamlSection.None;
				continue;
			}
			if (text.StartsWith("m_Name:", StringComparison.Ordinal))
			{
				rawNativeMaterialState.Name = ValueAfterFirstColon(text);
				rawMaterialYamlSection = RawMaterialYamlSection.None;
				continue;
			}
			if (text.StartsWith("m_CustomRenderQueue:", StringComparison.Ordinal))
			{
				if (!int.TryParse(ValueAfterFirstColon(text), NumberStyles.Integer, CultureInfo.InvariantCulture, out rawNativeMaterialState.RenderQueue))
				{
					throw new InvalidDataException("Invalid m_CustomRenderQueue in " + assetName + ".");
				}
				rawMaterialYamlSection = RawMaterialYamlSection.None;
				continue;
			}
			switch (rawMaterialYamlSection)
			{
			case RawMaterialYamlSection.ValidKeywords:
			case RawMaterialYamlSection.InvalidKeywords:
			case RawMaterialYamlSection.DisabledPasses:
			{
				if (!text.StartsWith("- ", StringComparison.Ordinal))
				{
					rawMaterialYamlSection = RawMaterialYamlSection.None;
					break;
				}
				string text2 = text.Substring(2).Trim();
				if (text2.Length != 0)
				{
					switch (rawMaterialYamlSection)
					{
					case RawMaterialYamlSection.ValidKeywords:
						rawNativeMaterialState.ValidKeywords.Add(text2);
						break;
					case RawMaterialYamlSection.InvalidKeywords:
						rawNativeMaterialState.InvalidKeywords.Add(text2);
						break;
					default:
						rawNativeMaterialState.DisabledPasses.Add(text2);
						break;
					}
				}
				break;
			}
			case RawMaterialYamlSection.Tags:
				if (!(text == "{}"))
				{
					if (!TrySplitYamlPair(text, out var key2, out var pairValue2))
					{
						rawMaterialYamlSection = RawMaterialYamlSection.None;
					}
					else
					{
						rawNativeMaterialState.Tags[key2] = pairValue2;
					}
				}
				break;
			case RawMaterialYamlSection.Floats:
			{
				if (!TrySplitYamlPair(text, out var key3, out var pairValue3) || !float.TryParse(pairValue3, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
				{
					rawMaterialYamlSection = RawMaterialYamlSection.None;
				}
				else
				{
					rawNativeMaterialState.Floats[key3] = result;
				}
				break;
			}
			case RawMaterialYamlSection.Vectors:
			{
				if (!TrySplitYamlPair(text, out var key, out var pairValue) || !TryParseYamlVector(pairValue, out var vector))
				{
					rawMaterialYamlSection = RawMaterialYamlSection.None;
				}
				else
				{
					rawNativeMaterialState.Vectors[key] = vector;
				}
				break;
			}
			}
		}
		return rawNativeMaterialState;
	}

	private static string ValueAfterFirstColon(string value)
	{
		int num = value.IndexOf(':');
		if (num >= 0)
		{
			return value.Substring(num + 1).Trim().Trim('"');
		}
		return string.Empty;
	}

	private static bool TrySplitYamlPair(string value, out string key, out string pairValue)
	{
		key = string.Empty;
		pairValue = string.Empty;
		int num = value.IndexOf(':');
		if (num <= 0)
		{
			return false;
		}
		key = value.Substring(0, num).Trim();
		pairValue = value.Substring(num + 1).Trim();
		return key.Length > 0;
	}

	private static bool TryParseYamlVector(string value, out Vector4 vector)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e9: Unknown result type (might be due to invalid IL or missing references)
		vector = Vector4.zero;
		string text = value.Trim();
		if (!text.StartsWith("{", StringComparison.Ordinal) || !text.EndsWith("}", StringComparison.Ordinal))
		{
			return false;
		}
		text = text.Substring(1, text.Length - 2);
		Dictionary<string, float> dictionary = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
		string[] array = text.Split(',');
		for (int i = 0; i < array.Length; i++)
		{
			if (!TrySplitYamlPair(array[i].Trim(), out var key, out var pairValue) || !float.TryParse(pairValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
			{
				return false;
			}
			dictionary[key] = result;
		}
		if (!dictionary.TryGetValue("r", out var value2) || !dictionary.TryGetValue("g", out var value3) || !dictionary.TryGetValue("b", out var value4) || !dictionary.TryGetValue("a", out var value5))
		{
			return false;
		}
		vector = new Vector4(value2, value3, value4, value5);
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
		if (!((Object)(object)destination == (Object)null) && materialName.Equals("Pine_Needle", StringComparison.OrdinalIgnoreCase))
		{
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
			SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", enabled: false);
		}
	}

	private int ApplyBundledNativeMaterialLibrary(GameObject instance, out int templateCount, out string reboundNames)
	{
		//IL_00b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00be: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d7: Expected O, but got Unknown
		//IL_024b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0250: Unknown result type (might be due to invalid IL or missing references)
		//IL_0255: Unknown result type (might be due to invalid IL or missing references)
		//IL_0271: Unknown result type (might be due to invalid IL or missing references)
		//IL_028f: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ab: Unknown result type (might be due to invalid IL or missing references)
		templateCount = 0;
		reboundNames = "<none>";
		if ((Object)(object)instance == (Object)null)
		{
			return 0;
		}
		Transform val = instance.transform.Find("NATIVE_MATERIAL_LIBRARY");
		if ((Object)(object)val == (Object)null)
		{
			return 0;
		}
		Dictionary<string, Material> dictionary = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
		foreach (Renderer componentsInChild in ((Component)val).GetComponentsInChildren<Renderer>(true))
		{
			foreach (Material item in (Il2CppArrayBase<Material>)(object)componentsInChild.sharedMaterials)
			{
				if ((Object)(object)item == (Object)null || string.IsNullOrEmpty(((Object)item).name) || dictionary.ContainsKey(((Object)item).name))
				{
					continue;
				}
				Shader val2 = FindNativeMaterialShader(item);
				if ((Object)(object)val2 == (Object)null)
				{
					continue;
				}
				try
				{
					Material val3 = new Material(val2)
					{
						name = "MOD_NATIVE_LIBRARY_" + ((Object)item).name
					};
					if ((Object)(object)item.shader != (Object)null && !((Object)item.shader).name.Equals("Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase))
					{
						val3.CopyPropertiesFromMaterial(item);
					}
					val3.shader = val2;
					dictionary[((Object)item).name] = val3;
				}
				catch (Exception ex)
				{
					ManualLogSource obj = log;
					if (obj != null)
					{
						obj.LogWarning((object)("Could not clone bundled native material " + ((Object)item).name + ": " + ex.Message));
					}
				}
			}
		}
		templateCount = dictionary.Count;
		if (templateCount == 0)
		{
			return 0;
		}
		int num = 0;
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		HashSet<string> hashSet2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		List<string> list = new List<string>();
		foreach (Renderer componentsInChild2 in instance.GetComponentsInChildren<Renderer>(true))
		{
			if (IsNativeMaterialLibraryRenderer(componentsInChild2))
			{
				continue;
			}
			Il2CppReferenceArray<Material> sharedMaterials = componentsInChild2.sharedMaterials;
			bool flag = false;
			for (int i = 0; i < ((Il2CppArrayBase<Material>)(object)sharedMaterials).Length; i++)
			{
				string originalNativeMaterialName = GetOriginalNativeMaterialName(((Object)(object)((Il2CppArrayBase<Material>)(object)sharedMaterials)[i] == (Object)null) ? null : ((Object)((Il2CppArrayBase<Material>)(object)sharedMaterials)[i]).name);
				if (string.IsNullOrEmpty(originalNativeMaterialName) || !dictionary.TryGetValue(originalNativeMaterialName, out var value))
				{
					continue;
				}
				if (hashSet2.Add(originalNativeMaterialName))
				{
					Color val4 = ReadMaterialColor(value, "_BaseColor", Color.white);
					CopyBundleMaterialProperties(((Il2CppArrayBase<Material>)(object)sharedMaterials)[i], value);
					if (IsFoliageMaterial(value) && IsMeaningfulNativeFoliageTint(val4))
					{
						if (value.HasProperty("_BaseColor"))
						{
							value.SetColor("_BaseColor", val4);
						}
						if (value.HasProperty("_Color"))
						{
							value.SetColor("_Color", val4);
						}
					}
					if (list.Count < 16)
					{
						list.Add(DescribeBundledNativeMaterialBinding(originalNativeMaterialName, value));
					}
				}
				((Il2CppArrayBase<Material>)(object)sharedMaterials)[i] = value;
				flag = true;
				num++;
				hashSet.Add(originalNativeMaterialName);
			}
			if (flag)
			{
				componentsInChild2.sharedMaterials = sharedMaterials;
			}
		}
		reboundNames = ((hashSet.Count == 0) ? "<none>" : string.Join(",", hashSet));
		if (list.Count > 0)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogInfo((object)("Native material library binding audit: " + string.Join("; ", list)));
			}
		}
		return num;
	}

	private static bool IsMeaningfulNativeFoliageTint(Color color)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		if (color.r >= 0f && color.g >= 0f && color.b >= 0f && color.a > 0f)
		{
			if (!(Math.Abs(color.r - 1f) > 0.015f) && !(Math.Abs(color.g - 1f) > 0.015f))
			{
				return Math.Abs(color.b - 1f) > 0.015f;
			}
			return true;
		}
		return false;
	}

	private unsafe static string DescribeBundledNativeMaterialBinding(string sourceName, Material material)
	{
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_009f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_017d: Unknown result type (might be due to invalid IL or missing references)
		//IL_017e: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)material == (Object)null)
		{
			return sourceName + "=<null>";
		}
		Texture val = FindFirstMaterialTexture(material, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap");
		Texture val2 = FindFirstMaterialTexture(material, "_NormalMap", "_BumpMap", "Normal_vegetation");
		Texture val3 = FindFirstMaterialTexture(material, "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
		Color val4 = (material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : ReadMaterialColor(material, "_Color", Color.white));
		float num = (material.HasProperty("_AlphaCutoff") ? material.GetFloat("_AlphaCutoff") : (-1f));
		string[] obj = new string[20]
		{
			sourceName,
			"[shader=",
			((Object)(object)material.shader == (Object)null) ? "<null>" : ((Object)material.shader).name,
			",base=",
			((Object)(object)val == (Object)null) ? "<null>" : ((Object)val).name,
			",normal=",
			((Object)(object)val2 == (Object)null) ? "<null>" : ((Object)val2).name,
			",mask=",
			((Object)(object)val3 == (Object)null) ? "<null>" : ((Object)val3).name,
			",tint=",
			null,
			null,
			null,
			null,
			null,
			null,
			null,
			null,
			null,
			null
		};
		Color val5 = val4;
		obj[10] = ((object)(*(Color*)(&val5))/*cast due to constrained. prefix*/).ToString();
		obj[11] = ",cutoff=";
		obj[12] = num.ToString("0.###");
		obj[13] = ",queue=";
		obj[14] = material.renderQueue.ToString();
		obj[15] = ",alphaTest=";
		obj[16] = material.IsKeywordEnabled("_ALPHATEST_ON").ToString();
		obj[17] = ",doubleSided=";
		obj[18] = material.IsKeywordEnabled("_DOUBLESIDED_ON").ToString();
		obj[19] = "]";
		return string.Concat(obj);
	}

	private void ProcessFoliageContractAudit()
	{
		if (!IsFoliageContractAuditEnabled())
		{
			foliageContractAuditNextFrame = 0;
			foliageContractAuditPass = 0;
		}
		else if (!((Object)(object)mapRoot == (Object)null) && foliageContractAuditNextFrame > 0 && Time.frameCount >= foliageContractAuditNextFrame)
		{
			string phase = ((foliageContractAuditPass == 0) ? "frame+1" : ((foliageContractAuditPass == 1) ? "frame+180" : "frame+900"));
			LogFoliageContractAudit(phase);
			foliageContractAuditPass++;
			if (foliageContractAuditPass == 1)
			{
				foliageContractAuditNextFrame = Time.frameCount + 180;
			}
			else if (foliageContractAuditPass == 2)
			{
				foliageContractAuditNextFrame = Time.frameCount + 720;
			}
			else
			{
				foliageContractAuditNextFrame = 0;
			}
		}
	}

	private void LogFoliageContractAudit(string phase)
	{
		if ((Object)(object)mapRoot == (Object)null)
		{
			return;
		}
		try
		{
			Dictionary<string, Material> dictionary = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
			Dictionary<string, Material> dictionary2 = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
			foreach (Renderer componentsInChild in mapRoot.GetComponentsInChildren<Renderer>(true))
			{
				if ((Object)(object)componentsInChild == (Object)null)
				{
					continue;
				}
				bool flag = IsNativeMaterialLibraryRenderer(componentsInChild);
				foreach (Material item in (Il2CppArrayBase<Material>)(object)componentsInChild.sharedMaterials)
				{
					if ((Object)(object)item == (Object)null)
					{
						continue;
					}
					string text = (flag ? ((Object)item).name : (GetOriginalNativeMaterialName(((Object)item).name) ?? ((Object)item).name));
					if (string.IsNullOrEmpty(text) || (!IsFoliageMaterial(item) && !ContainsAny(text, "Oak", "Bush", "Grass", "Juniper", "Barberry", "Leaf", "Branch", "Bark", "Trunk", "Stump")))
					{
						continue;
					}
					if (flag)
					{
						if (!dictionary.ContainsKey(text))
						{
							dictionary[text] = item;
						}
					}
					else if (!dictionary2.ContainsKey(text))
					{
						dictionary2[text] = item;
					}
				}
			}
			List<string> list = new List<string>(dictionary2.Keys);
			list.Sort(StringComparer.OrdinalIgnoreCase);
			List<string> list2 = new List<string>();
			foreach (string item2 in list)
			{
				dictionary.TryGetValue(item2, out var value);
				dictionary2.TryGetValue(item2, out var value2);
				list2.Add(item2 + "{raw=" + DescribeFoliageRuntimeMaterial(value) + ",live=" + DescribeFoliageRuntimeMaterial(value2) + "}");
			}
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Foliage contract audit: phase=" + phase + ", liveMaterials=" + dictionary2.Count + ", rawLibraryMaterials=" + dictionary.Count + ", entries=" + ((list2.Count == 0) ? "<none>" : string.Join("; ", list2)) + "."));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("Foliage contract audit failed: " + ex.GetType().Name + ": " + ex.Message));
			}
		}
	}

	private static string DescribeFoliageRuntimeMaterial(Material material)
	{
		//IL_038e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0393: Unknown result type (might be due to invalid IL or missing references)
		//IL_0372: Unknown result type (might be due to invalid IL or missing references)
		//IL_0377: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)material == (Object)null)
		{
			return "<null>";
		}
		string[] obj = new string[36]
		{
			"_AlphaCutoff", "_Alpha_Cutoff_Far", "_AlphaCutoffEnable", "_DoubleSidedEnable", "_DoubleSidedNormalMode", "_MaterialTypeMask", "_SurfaceType", "_BlendMode", "_ZWrite", "_CullMode",
			"_CullModeForward", "_ZTestGBuffer", "_ZTestTransparent", "_RenderQueueType", "_TransparentDepthPrepassEnable", "_TransparentWritingMotionVec", "_NormalMapKwToggle", "_ExtraMapKwToggle", "_NormalScale", "_Colour_Brightness",
			"_TransmissionEnable", "_TransmissionScale", "_DiffusionProfile", "_Thickness", "_SubsurfaceMask", "_TransmissionMask", "_Smoothness", "_MetallicRemapMax", "_SmoothnessRemapMax", "_ANIM",
			"Vector1_DDCDCAD2", "Vector1_16F2F1E4", "Vector1_813F3AD6", "_Wetness_sm", "_Vertex_AO_sm", "_cutoff"
		};
		List<string> list = new List<string>(obj.Length);
		string[] array = obj;
		foreach (string text in array)
		{
			list.Add(text + "=" + (material.HasProperty(text) ? material.GetFloat(text).ToString("0.###") : "<absent>"));
		}
		Texture texture = FindFirstMaterialTexture(material, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap");
		Texture texture2 = FindFirstMaterialTexture(material, "_NormalMap", "_BumpMap", "Normal_vegetation");
		Texture texture3 = FindFirstMaterialTexture(material, "_MaskMap", "_MetallicGlossMap", "mask_vegetation");
		string[] obj2 = new string[9] { "_ALPHATEST_ON", "_DOUBLESIDED_ON", "_NORMALMAPSPACE_TANGENT_SPACE", "_ANIM_PROCEDURAL_BRANCH", "_ANIM_SINGLE_PIVOT_COLOR", "_ANIM_HIERARCHY_PIVOT", "_MATERIAL_FEATURE_TRANSMISSION", "_DISABLE_DECALS", "_USE_VERTEX_COLOR_AO_G" };
		List<string> list2 = new List<string>(obj2.Length);
		array = obj2;
		foreach (string text2 in array)
		{
			list2.Add(text2 + "=" + material.IsKeywordEnabled(text2));
		}
		return "id=" + ((Object)material).GetInstanceID() + ",shader=" + (((Object)(object)material.shader == (Object)null) ? "<null>" : ((Object)material.shader).name) + ",base=" + DescribeFoliageAuditTexture(texture) + ",normal=" + DescribeFoliageAuditTexture(texture2) + ",mask=" + DescribeFoliageAuditTexture(texture3) + ",tint=" + (material.HasProperty("_Color") ? ((object)material.GetColor("_Color")/*cast due to constrained. prefix*/).ToString() : (material.HasProperty("_BaseColor") ? ((object)material.GetColor("_BaseColor")/*cast due to constrained. prefix*/).ToString() : "<absent>")) + ",queue=" + material.renderQueue + ",passes=[MOTIONVECTORS=" + material.GetShaderPassEnabled("MOTIONVECTORS") + ",TransparentDepthPrepass=" + material.GetShaderPassEnabled("TransparentDepthPrepass") + ",TransparentDepthPostpass=" + material.GetShaderPassEnabled("TransparentDepthPostpass") + ",TransparentBackface=" + material.GetShaderPassEnabled("TransparentBackface") + "],keywords=[" + string.Join(",", list2) + "],values=[" + string.Join(",", list) + "]";
	}

	private static string DescribeFoliageAuditTexture(Texture texture)
	{
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)texture == (Object)null)
		{
			return "<null>";
		}
		string text = ((Object)texture).name + "#" + ((Object)texture).GetInstanceID() + "/" + texture.width + "x" + texture.height;
		Texture2D val = (Texture2D)(object)((texture is Texture2D) ? texture : null);
		if (val != null)
		{
			text = text + "/" + ((object)val.format/*cast due to constrained. prefix*/).ToString() + "/mips=" + ((Texture)val).mipmapCount;
		}
		return text;
	}

	private static Shader FindNativeMaterialShader(Material source)
	{
		string nativeMaterialProfileName = GetNativeMaterialProfileName(source);
		if (nativeMaterialProfileName.Equals("pine_bark", StringComparison.OrdinalIgnoreCase) || nativeMaterialProfileName.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase))
		{
			return Shader.Find("Shader Graphs/SeedMesh_Tree_Bark") ?? Shader.Find("Shader Graphs/BotD_Graph_Lit");
		}
		if (ContainsAny(nativeMaterialProfileName, "SandBag", "Floor_Rock", "Beach Boulder", "Huge Layered Boulder"))
		{
			return Shader.Find("HDRP/Lit") ?? Shader.Find("Shader Graphs/BotD_Graph_Lit");
		}
		if (nativeMaterialProfileName.Contains("Aset_rock_granite", StringComparison.OrdinalIgnoreCase))
		{
			return Shader.Find("MilkShaders/Lit-Template") ?? Shader.Find("HDRP/Lit") ?? Shader.Find("Shader Graphs/BotD_Graph_Lit");
		}
		if (IsOctahedralImpostorMaterial(source))
		{
			return Shader.Find("Shader Graphs/Book Of The Dead HemiOctahedral Impostor") ?? Shader.Find("Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff");
		}
		return Shader.Find(IsFoliageMaterial(source) ? "Shader Graphs/BotD_Graph_Lit_TranslucentAlphaCutoff" : "Shader Graphs/BotD_Graph_Lit");
	}

	private void CopyBundleMaterialProperties(Material source, Material destination)
	{
		//IL_049a: Unknown result type (might be due to invalid IL or missing references)
		//IL_049f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0488: Unknown result type (might be due to invalid IL or missing references)
		//IL_048d: Unknown result type (might be due to invalid IL or missing references)
		//IL_04a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_04a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_04b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_04ea: Unknown result type (might be due to invalid IL or missing references)
		//IL_04c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0504: Unknown result type (might be due to invalid IL or missing references)
		//IL_04d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_04d5: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)source == (Object)null || (Object)(object)destination == (Object)null)
		{
			return;
		}
		string nativeMaterialProfileName = GetNativeMaterialProfileName(source);
		bool flag = nativeMaterialProfileName.Equals("pine_bark", StringComparison.OrdinalIgnoreCase) || nativeMaterialProfileName.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase);
		if (completeRawPineMaterialInstanceIds.Contains(((Object)destination).GetInstanceID()) && IsCompleteRawPineMaterialName(nativeMaterialProfileName))
		{
			CopyCompleteRawPineProxyTextures(source, destination);
			ApplyCompleteRawPineTransportOverrides(nativeMaterialProfileName, destination);
			return;
		}
		bool flag2 = IsScotsPineBranchMaterial(nativeMaterialProfileName);
		bool flag3 = IsScotsPineTrunkMaterial(nativeMaterialProfileName);
		CopyMaterialColor(source, destination, "_BaseColor", "_BaseColor", "_Color");
		if (!source.HasProperty("_BaseColor"))
		{
			CopyMaterialColor(source, destination, "_Color", "_BaseColor", "_Color");
		}
		CopyMaterialFloat(source, destination, "_Smoothness", "_Smoothness");
		CopyMaterialFloat(source, destination, "_Glossiness", "_Smoothness");
		CopyMaterialFloat(source, destination, "_Metallic", "_Metallic");
		CopyMaterialFloat(source, destination, "_Roughness", "_Roughness");
		CopyMaterialFloat(source, destination, "_NormalScale", "_NormalScale", "_BumpScale");
		CopyMaterialFloat(source, destination, "_BumpScale", "_NormalScale", "_BumpScale");
		CopyMaterialTexture(source, destination, "_BaseColorMap", "_BaseColorMap", "_BaseMap", "_MainTex");
		CopyMaterialTexture(source, destination, "_BaseMap", "_BaseColorMap", "_BaseMap", "_MainTex");
		CopyMaterialTexture(source, destination, "_MainTex", "_BaseColorMap", "_BaseMap", "_MainTex");
		CopyMaterialTexture(source, destination, "_AlbedoMap", "_BaseColorMap", "_BaseMap", "_MainTex");
		if (flag)
		{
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
		if (flag2)
		{
			CopyMaterialTexture(source, destination, "_EmissionMap", "_ThicknessMap");
		}
		else
		{
			CopyMaterialTexture(source, destination, "_EmissionMap", "_EmissionMap");
		}
		if (flag3)
		{
			CopyMaterialTexture(source, destination, "_ParallaxMap", "_HeightMap");
		}
		if ((Object)(object)FindFirstMaterialTexture(source, "_BaseColorMap", "_BaseMap", "_MainTex", "_AlbedoMap") != (Object)null)
		{
			Color val = (source.HasProperty("_BaseColor") ? ReadMaterialColor(source, "_BaseColor", Color.white) : ReadMaterialColor(source, "_Color", Color.white));
			if (val.r < 0.01f && val.g < 0.01f && val.b < 0.01f)
			{
				val = Color.white;
			}
			if (destination.HasProperty("_BaseColor"))
			{
				destination.SetColor("_BaseColor", val);
			}
			if (destination.HasProperty("_Color"))
			{
				destination.SetColor("_Color", val);
			}
		}
		if ((Object)(object)FindFirstMaterialTexture(source, "_NormalMap", "_BumpMap", "_BentNormalMap") != (Object)null)
		{
			destination.EnableKeyword("_NORMALMAP");
			destination.EnableKeyword("_NORMALMAPSPACE_TANGENT_SPACE");
			if (destination.HasProperty("_EnableNormalMap"))
			{
				destination.SetFloat("_EnableNormalMap", 1f);
			}
			if (destination.HasProperty("_NormalScale") && destination.GetFloat("_NormalScale") <= 0f)
			{
				destination.SetFloat("_NormalScale", 0.82f);
			}
			if (destination.HasProperty("_BumpScale") && destination.GetFloat("_BumpScale") <= 0f)
			{
				destination.SetFloat("_BumpScale", 0.82f);
			}
		}
		bool flag4 = IsOctahedralImpostorMaterial(source);
		if ((source.HasProperty("_AlphaCutoffEnable") && source.GetFloat("_AlphaCutoffEnable") > 0.5f) || IsFoliageMaterial(source) || flag4)
		{
			CopyMaterialFloat(source, destination, "_AlphaCutoff", "_AlphaCutoff");
			CopyMaterialFloat(source, destination, "_Cutoff", "_AlphaCutoff");
			if (destination.HasProperty("_AlphaCutoffEnable"))
			{
				destination.SetFloat("_AlphaCutoffEnable", 1f);
			}
			if (destination.HasProperty("_AlphaCutoff"))
			{
				float num = (source.HasProperty("_AlphaCutoff") ? source.GetFloat("_AlphaCutoff") : 0f);
				if (num <= 0f && source.HasProperty("_Cutoff"))
				{
					num = source.GetFloat("_Cutoff");
				}
				destination.SetFloat("_AlphaCutoff", (num > 0f) ? num : 0.38f);
			}
			if (flag4)
			{
				ApplyNativeImpostorMaterialState(source, destination);
			}
			else
			{
				ApplyNativeFoliageMaterialState(source, destination);
			}
			destination.renderQueue = GetNativeFoliageRenderQueue(source);
			SetMaterialKeyword(destination, "_DOUBLESIDED_ON", !flag4);
			destination.EnableKeyword("_ALPHATEST_ON");
		}
		else if (IsOpaqueNativePlantMaterial(nativeMaterialProfileName))
		{
			ApplyNativeOpaquePlantMaterialState(source, destination);
		}
		else if (IsNativeHdrpLitOpaquePropMaterial(nativeMaterialProfileName))
		{
			ApplyNativeHdrpLitOpaquePropMaterialState(source, destination);
		}
		else if (nativeMaterialProfileName.Contains("ForestTerrain", StringComparison.OrdinalIgnoreCase))
		{
			if (destination.HasProperty("_Smoothness"))
			{
				destination.SetFloat("_Smoothness", 0f);
			}
			if (destination.HasProperty("_SmoothnessRemapMin"))
			{
				destination.SetFloat("_SmoothnessRemapMin", 0f);
			}
			if (destination.HasProperty("_SmoothnessRemapMax"))
			{
				destination.SetFloat("_SmoothnessRemapMax", 0f);
			}
			if (destination.HasProperty("_Metallic"))
			{
				destination.SetFloat("_Metallic", 0f);
			}
			if (destination.HasProperty("_MetallicRemapMin"))
			{
				destination.SetFloat("_MetallicRemapMin", 0f);
			}
			if (destination.HasProperty("_MetallicRemapMax"))
			{
				destination.SetFloat("_MetallicRemapMax", 0f);
			}
			if (destination.HasProperty("_ReceivesSSR"))
			{
				destination.SetFloat("_ReceivesSSR", 0f);
			}
			if (destination.HasProperty("_GlossyReflections"))
			{
				destination.SetFloat("_GlossyReflections", 0f);
			}
			if (destination.HasProperty("_SpecularHighlights"))
			{
				destination.SetFloat("_SpecularHighlights", 0f);
			}
		}
	}

	private static bool IsFoliageMaterial(Material material)
	{
		string nativeMaterialProfileName = GetNativeMaterialProfileName(material);
		if (IsOctahedralImpostorMaterial(material) || IsOpaqueNativePlantMaterial(nativeMaterialProfileName))
		{
			return false;
		}
		return ContainsAny(nativeMaterialProfileName, "Tree", "Pine", "Oak", "Bush", "Leaf", "Grass", "Meadow", "Foliage", "Juniper", "Barberry", "Branch", "Billboard", "BakedWind");
	}

	private static bool IsOctahedralImpostorMaterial(Material material)
	{
		return GetNativeMaterialProfileName(material).Contains("Octahedral Impostor", StringComparison.OrdinalIgnoreCase);
	}

	private static string GetNativeMaterialProfileName(Material material)
	{
		string text = (((Object)(object)material == (Object)null) ? string.Empty : (((Object)material).name ?? string.Empty));
		string originalNativeMaterialName = GetOriginalNativeMaterialName(text);
		if (!string.IsNullOrEmpty(originalNativeMaterialName))
		{
			return originalNativeMaterialName;
		}
		if (text.StartsWith("MOD_", StringComparison.OrdinalIgnoreCase))
		{
			text = text.Substring("MOD_".Length);
		}
		return text;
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
		return ContainsAny(name ?? string.Empty, "Beach Boulder", "Huge Layered Boulder", "SandBag", "M_Sandbag");
	}

	private static void ApplyNativeHdrpLitOpaquePropMaterialState(Material source, Material destination)
	{
		//IL_0245: Unknown result type (might be due to invalid IL or missing references)
		//IL_0706: Unknown result type (might be due to invalid IL or missing references)
		//IL_06eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0734: Unknown result type (might be due to invalid IL or missing references)
		//IL_0719: Unknown result type (might be due to invalid IL or missing references)
		//IL_0744: Unknown result type (might be due to invalid IL or missing references)
		//IL_0768: Unknown result type (might be due to invalid IL or missing references)
		//IL_078c: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)source == (Object)null) && !((Object)(object)destination == (Object)null))
		{
			string nativeMaterialProfileName = GetNativeMaterialProfileName(source);
			bool flag = nativeMaterialProfileName.Contains("Beach Boulder_wc0medv", StringComparison.OrdinalIgnoreCase);
			bool flag2 = nativeMaterialProfileName.Contains("Beach Boulder_wdpmegm", StringComparison.OrdinalIgnoreCase);
			bool flag3 = nativeMaterialProfileName.Contains("Huge Layered Boulder_ujomfhrfa", StringComparison.OrdinalIgnoreCase);
			bool flag4 = ContainsAny(nativeMaterialProfileName, "SandBag", "M_Sandbag");
			float value = (flag ? 0.79315704f : (flag2 ? 0.32141f : (flag3 ? 0.48280334f : 0f)));
			float value2 = (flag ? 0.844479f : (flag2 ? 0.38828412f : (flag3 ? 0.5846854f : 1f)));
			float value3 = (flag3 ? 0f : 1f);
			float value4 = (flag ? 0.07516849f : (flag3 ? 0.06748864f : 0f));
			float value5 = (flag ? 0.15500262f : (flag3 ? 0.64438677f : 1f));
			float value6 = (flag3 ? 0.056f : 0.5f);
			float value7 = (flag3 ? 0.29591176f : 0f);
			float value8 = (flag ? 0.19202381f : (flag2 ? 0.07030946f : (flag3 ? 0.31960726f : 0.237f)));
			float value9 = (flag4 ? 0f : 2f);
			bool flag5 = !flag4;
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
			SetMaterialFloat(destination, "_AORemapMin", value);
			SetMaterialFloat(destination, "_AORemapMax", value2);
			SetMaterialFloat(destination, "_Metallic", value3);
			SetMaterialFloat(destination, "_MetallicRemapMin", value4);
			SetMaterialFloat(destination, "_MetallicRemapMax", value5);
			SetMaterialFloat(destination, "_Smoothness", value6);
			SetMaterialFloat(destination, "_SmoothnessRemapMin", value7);
			SetMaterialFloat(destination, "_SmoothnessRemapMax", value8);
			SetMaterialFloat(destination, "_GlossMapScale", flag4 ? 0.237f : 1f);
			SetMaterialFloat(destination, "_SpecularOcclusionMode", 1f);
			SetMaterialFloat(destination, "_SpecularAAScreenSpaceVariance", 0.1f);
			SetMaterialFloat(destination, "_SpecularAAThreshold", 0.2f);
			SetMaterialFloat(destination, "_EnergyConservingSpecularColor", 1f);
			SetMaterialFloat(destination, "_Ior", 1.5f);
			SetMaterialFloat(destination, "_DisplacementMode", value9);
			SetMaterialFloat(destination, "_DisplacementLockObjectScale", flag5 ? 1f : 0f);
			SetMaterialFloat(destination, "_DisplacementLockTilingScale", flag5 ? 1f : 0f);
			SetMaterialFloat(destination, "_HeightAmplitude", flag4 ? 0.02f : 0f);
			SetMaterialFloat(destination, "_HeightCenter", flag4 ? 0.5f : 1f);
			SetMaterialFloat(destination, "_HeightMin", -1f);
			SetMaterialFloat(destination, "_HeightMax", 1f);
			SetMaterialFloat(destination, "_HeightTessAmplitude", 2f);
			SetMaterialFloat(destination, "_HeightTessCenter", 0.5f);
			SetMaterialFloat(destination, "_HeightPoMAmplitude", flag4 ? 2f : 0f);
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
			SetMaterialColor(destination, "_BaseColor", (Color)(flag4 ? new Color(0.6320754f, 0.6320754f, 0.6320754f, 1f) : Color.white));
			SetMaterialColor(destination, "_Color", (Color)(flag4 ? new Color(0.6320754f, 0.6320754f, 0.6320754f, 1f) : Color.white));
			SetMaterialColor(destination, "_EmissionColor", Color.white);
			SetMaterialColor(destination, "_EmissiveColor", new Color(0f, 0f, 0f, 1f));
			SetMaterialColor(destination, "_EmissiveColorLDR", new Color(0f, 0f, 0f, 1f));
			SetMaterialKeyword(destination, "_ALPHATEST_ON", enabled: false);
			SetMaterialKeyword(destination, "_DOUBLESIDED_ON", enabled: false);
			SetMaterialKeyword(destination, "_MASKMAP", enabled: true);
			SetMaterialKeyword(destination, "_NORMALMAP", enabled: true);
			SetMaterialKeyword(destination, "_NORMALMAP_TANGENT_SPACE", enabled: true);
			SetMaterialKeyword(destination, "_DISABLE_SSR_TRANSPARENT", enabled: true);
			SetMaterialKeyword(destination, "_DISPLACEMENT_LOCK_TILING_SCALE", flag5);
			SetMaterialKeyword(destination, "_HEIGHTMAP", flag5);
			SetMaterialKeyword(destination, "_PIXEL_DISPLACEMENT", flag5);
			SetMaterialKeyword(destination, "_PIXEL_DISPLACEMENT_LOCK_OBJECT_SCALE", flag5);
			destination.renderQueue = 2225;
			destination.SetOverrideTag("RenderType", "Opaque");
			destination.SetShaderPassEnabled("TransparentDepthPrepass", false);
			destination.SetShaderPassEnabled("TransparentDepthPostpass", false);
			destination.SetShaderPassEnabled("TransparentBackface", false);
			destination.SetShaderPassEnabled("RayTracingPrepass", false);
			destination.SetShaderPassEnabled("MOTIONVECTORS", false);
			destination.SetShaderPassEnabled("DistortionVectors", false);
		}
	}

	private static int GetNativeFoliageRenderQueue(Material source)
	{
		if (!ContainsAny(GetNativeMaterialProfileName(source), "Grass", "Meadow", "Pine_Needle"))
		{
			return 2475;
		}
		return 2450;
	}

	private static void ApplyNativeFoliageMaterialState(Material source, Material destination)
	{
		//IL_0608: Unknown result type (might be due to invalid IL or missing references)
		//IL_05ed: Unknown result type (might be due to invalid IL or missing references)
		string nativeMaterialProfileName = GetNativeMaterialProfileName(source);
		bool flag = ContainsAny(nativeMaterialProfileName, "Billboard", "Impostor");
		bool flag2 = ContainsAny(nativeMaterialProfileName, "Grass", "Meadow");
		bool flag3 = nativeMaterialProfileName.Contains("Barberry", StringComparison.OrdinalIgnoreCase);
		bool flag4 = nativeMaterialProfileName.Contains("Juniper", StringComparison.OrdinalIgnoreCase);
		bool flag5 = nativeMaterialProfileName.Contains("Oak_White", StringComparison.OrdinalIgnoreCase);
		bool flag6 = nativeMaterialProfileName.Contains("branches", StringComparison.OrdinalIgnoreCase);
		bool flag7 = nativeMaterialProfileName.Equals("Pine_Needle", StringComparison.OrdinalIgnoreCase);
		float num = ReadProxyCutoff(source, 0.38f);
		float value = num;
		float value2 = 1f;
		float value3 = 0f;
		float value4 = 0f;
		float value5 = 0f;
		float num2 = 0f;
		float value6 = 0f;
		bool flag8 = false;
		float value7 = 0f;
		float num3 = 3f;
		float value8 = 1f;
		float value9 = 0f;
		float value10 = 0f;
		float value11 = 0f;
		float value12 = 2.6486764f;
		float value13 = 2.9353838f;
		float value14 = 1f;
		float value15 = (flag ? 1f : 2f);
		float value16 = (flag2 ? 3f : 0f);
		float value17 = 0f;
		float value18 = ((flag3 || flag5) ? 34f : 32f);
		float value19 = (flag2 ? 0f : 1f);
		float value20 = (flag2 ? 1f : 0f);
		float value21 = (flag2 ? 1f : 0f);
		if (flag2)
		{
			num = 0.5f;
			value = 0.5f;
			value2 = 1f;
			value3 = 1f;
			value4 = 0.5f;
			value5 = 0.576f;
			value7 = 0.195f;
			value15 = 3f;
			value9 = 0.93f;
			value10 = 1f;
			value11 = 1f;
		}
		else if (flag3)
		{
			num = 0.15f;
			value = 0.15f;
			value3 = 1f;
			value4 = 0.5f;
			num2 = 0.75f;
			value6 = 0.85f;
			flag8 = true;
			value8 = 1f;
			value14 = 5f;
		}
		else if (flag4)
		{
			num = 0.569f;
			value = 0.5f;
			value2 = 2.5f;
			value4 = 0.2f;
			value5 = 1f;
			value6 = 0.3f;
			flag8 = true;
			num3 = 1f;
			value17 = 1f;
			value9 = 1.5f;
			value10 = 1f;
			value12 = 3.28339f;
			value13 = 3.8956573f;
		}
		else if (flag5)
		{
			num = 0.178f;
			value = 0.245f;
			value3 = 0.409f;
			value4 = 0.43f;
			value6 = 1f;
			flag8 = true;
			value8 = 4f;
		}
		else if (flag7)
		{
			num = 0.6f;
			value = 0.5f;
			value3 = 1f;
			value4 = 0.696f;
			value5 = 0.5f;
			value6 = 0.3f;
			flag8 = true;
			value9 = 1f;
			value10 = 1f;
			value12 = 2.1780818f;
			value13 = 2.1780818f;
			value16 = 1f;
			value19 = 0f;
			value20 = 1f;
			value21 = 0f;
			num3 = 0f;
		}
		else if (flag6)
		{
			bool num4 = nativeMaterialProfileName.Contains("25m", StringComparison.OrdinalIgnoreCase);
			num = (num4 ? 0.5f : 0.35f);
			value = 0.5f;
			value2 = (num4 ? 1f : 5f);
			value3 = (num4 ? 1f : 0f);
			num3 = (IsScotsPineBranchMaterial(nativeMaterialProfileName) ? 0f : 2f);
			value6 = 1f;
			value17 = 1f;
			if (num4)
			{
				value9 = 1f;
				value10 = 1f;
				value12 = 3.28339f;
				value13 = 3.8956573f;
				flag8 = false;
			}
		}
		SetMaterialFloat(destination, "_CullModeForward", 0f);
		SetMaterialFloat(destination, "_CullMode", 0f);
		SetMaterialFloat(destination, "_DoubleSidedEnable", 1f);
		SetMaterialFloat(destination, "_DoubleSidedGIMode", value16);
		SetMaterialFloat(destination, "_ZWrite", 1f);
		SetMaterialFloat(destination, "_SurfaceType", 0f);
		SetMaterialFloat(destination, "_BlendMode", 0f);
		SetMaterialFloat(destination, "_SrcBlend", 1f);
		SetMaterialFloat(destination, "_DstBlend", 0f);
		SetMaterialFloat(destination, "_AlphaSrcBlend", 1f);
		SetMaterialFloat(destination, "_AlphaDstBlend", 0f);
		SetMaterialFloat(destination, "_RenderQueueType", 1f);
		SetMaterialFloat(destination, "_MaterialTypeMask", value18);
		SetMaterialFloat(destination, "_ZTestDepthEqualForOpaque", 3f);
		SetMaterialFloat(destination, "_ZTestGBuffer", 3f);
		SetMaterialFloat(destination, "_ZTestTransparent", 4f);
		SetMaterialFloat(destination, "_TransparentCullMode", 2f);
		SetMaterialFloat(destination, "_OpaqueCullMode", 2f);
		SetMaterialFloat(destination, "_UseShadowThreshold", 0f);
		SetMaterialFloat(destination, "_SupportDecals", value19);
		SetMaterialFloat(destination, "_TransparentDepthPrepassEnable", value20);
		SetMaterialFloat(destination, "_TransparentDepthPostpassEnable", 0f);
		SetMaterialFloat(destination, "_TransparentWritingMotionVec", value21);
		SetMaterialFloat(destination, "_EnableFogOnTransparent", 1f);
		SetMaterialFloat(destination, "_EnableBlendModePreserveSpecularLighting", 1f);
		SetMaterialFloat(destination, "_ReceivesSSR", 1f);
		SetMaterialFloat(destination, "_ReceivesSSRTransparent", 0f);
		SetMaterialFloat(destination, "_ExcludeFromTUAndAA", 0f);
		SetMaterialFloat(destination, "_AlphaCutoffEnable", 1f);
		SetMaterialFloat(destination, "_AlphaCutoff", num);
		SetMaterialFloat(destination, "_Alpha_Cutoff_Far", value);
		SetMaterialFloat(destination, "_Alpha_Cutoff_Far_Distance", 15f);
		SetMaterialFloat(destination, "_AlphaCutoffShadow", 0.5f);
		SetMaterialFloat(destination, "_AlphaCutoffPrepass", 0.5f);
		SetMaterialFloat(destination, "_AlphaCutoffPostpass", 0.5f);
		SetMaterialFloat(destination, "_DoubleSidedNormalMode", value15);
		SetMaterialVector(destination, "_DoubleSidedConstants", flag ? new Vector4(1f, 1f, -1f, 0f) : new Vector4(1f, 1f, 1f, 0f));
		SetMaterialFloat(destination, "_CullModeNormalFlip", value17);
		SetMaterialFloat(destination, "_AORemapMin", flag ? 1f : num2);
		SetMaterialFloat(destination, "_AORemapMax", 1f);
		SetMaterialFloat(destination, "_MetallicRemapMin", 0f);
		SetMaterialFloat(destination, "_ANIM", num3);
		SetMaterialFloat(destination, "_TransmissionEnable", 1f);
		SetMaterialFloat(destination, "_TransmissionScale", value8);
		SetMaterialFloat(destination, "_TransmissionMask", value11);
		SetMaterialFloat(destination, "_SubsurfaceMask", value10);
		SetMaterialFloat(destination, "_Thickness", value9);
		SetMaterialFloat(destination, "_DiffusionProfile", value12);
		SetMaterialFloat(destination, "_DiffusionProfileHash", value13);
		SetMaterialFloat(destination, "_NormalScale", value2);
		SetMaterialFloat(destination, "_NormalMapKwToggle", flag2 ? 0f : 1f);
		SetMaterialFloat(destination, "_ExtraMapKwToggle", ((Object)(object)FindFirstMaterialTexture(source, "_MaskMap", "_MetallicGlossMap") == (Object)null) ? 0f : 1f);
		SetMaterialFloat(destination, "_NatureRendererInstancing", (flag3 || flag5) ? 1f : 0f);
		SetMaterialFloat(destination, "_TreeAO", 1f);
		SetMaterialFloat(destination, "_Vertex_AO_Strength", value6);
		SetMaterialFloat(destination, "_USE_VERTEX_COLOR_AO_G", flag8 ? 1f : 0f);
		SetMaterialFloat(destination, "_Colour_Brightness", value7);
		SetMaterialFloat(destination, "_MaterialID", value14);
		SetMaterialFloat(destination, "_MetallicRemapMax", value3);
		SetMaterialFloat(destination, "_SmoothnessRemapMax", value4);
		SetMaterialFloat(destination, "_Smoothness", value5);
		ApplyNativeFoliageColourProfile(nativeMaterialProfileName, destination);
		SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", num3 == 3f);
		SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", num3 == 1f);
		SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", num3 == 2f);
		destination.EnableKeyword("_NORMALMAPSPACE_TANGENT_SPACE");
		SetMaterialKeyword(destination, "_USE_VERTEX_COLOR_AO_G", flag8);
		SetMaterialKeyword(destination, "_MATERIAL_FEATURE_TRANSMISSION", flag3);
		SetMaterialKeyword(destination, "_DISABLE_DECALS", flag2);
		destination.EnableKeyword("_DETAILMODE_OFF");
		destination.EnableKeyword("_DISABLE_SSR_TRANSPARENT");
		destination.SetOverrideTag("RenderType", "TransparentCutout");
		destination.SetOverrideTag("MotionVector", "User");
		SetNativeFoliageShaderPasses(destination);
		if (flag5)
		{
			ApplyNativeOakLeafMaterialState(nativeMaterialProfileName, destination);
		}
		else if (flag7)
		{
			ApplyNativePineNeedleMaterialState(destination);
		}
		else if (IsScotsPineBranchMaterial(nativeMaterialProfileName))
		{
			ApplyNativeScotsPineBranchMaterialState(destination);
		}
	}

	private static void ApplyNativeOakLeafMaterialState(string materialName, Material destination)
	{
		if (!((Object)(object)destination == (Object)null))
		{
			bool flag = (materialName ?? string.Empty).Contains("Field_4", StringComparison.OrdinalIgnoreCase);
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
			SetMaterialFloat(destination, "_WindElasticityLvlB", flag ? 0.044f : 0.1f);
			SetMaterialFloat(destination, "_WindFakeSingleObjectPivot", 0f);
			SetMaterialFloat(destination, "_WindFlutterElasticity", flag ? 0.201f : 0.304f);
			SetMaterialFloat(destination, "_WindFlutterPeriodScale", flag ? 3f : 0.47f);
			SetMaterialFloat(destination, "_WindFlutterPhase", flag ? 150f : 23.9f);
			SetMaterialFloat(destination, "_WindFlutterScale", flag ? 0.5f : 0.197f);
			SetMaterialFloat(destination, "_WindRangeLvl0", 5.88f);
			SetMaterialFloat(destination, "_WindRangeLvl1", 0.99f);
			SetMaterialFloat(destination, "_WindRangeLvlB", flag ? 26.5f : 23.9f);
		}
	}

	private static void ApplyNativePineNeedleMaterialState(Material destination)
	{
		if (!((Object)(object)destination == (Object)null))
		{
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
	}

	private static void ApplyNativeScotsPineBranchMaterialState(Material destination)
	{
		if (!((Object)(object)destination == (Object)null))
		{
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
			SetMaterialFloat(destination, "_ANIM", 0f);
			SetMaterialKeyword(destination, "_ALPHATEST_ON", enabled: true);
			SetMaterialKeyword(destination, "_DOUBLESIDED_ON", enabled: true);
			SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", enabled: false);
			SetMaterialKeyword(destination, "_USE_VERTEX_COLOR_AO_G", enabled: false);
			SetMaterialKeyword(destination, "_USETREEOCCLUSION", enabled: true);
		}
	}

	private static void ApplyNativeOpaquePlantMaterialState(Material source, Material destination)
	{
		//IL_01b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0570: Unknown result type (might be due to invalid IL or missing references)
		//IL_0555: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)source == (Object)null) && !((Object)(object)destination == (Object)null))
		{
			string nativeMaterialProfileName = GetNativeMaterialProfileName(source);
			if (IsScotsPineTrunkMaterial(nativeMaterialProfileName))
			{
				ApplyNativeScotsPineTrunkMaterialState(destination);
				return;
			}
			if (nativeMaterialProfileName.Equals("pine_bark", StringComparison.OrdinalIgnoreCase) || nativeMaterialProfileName.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase))
			{
				ApplyNativePineOpaquePlantMaterialState(nativeMaterialProfileName, destination);
				return;
			}
			bool flag = nativeMaterialProfileName.Contains("Bark_2", StringComparison.OrdinalIgnoreCase);
			float value = (flag ? 0.532f : 0.601f);
			float value2 = (flag ? 0.138f : 0.283f);
			float value3 = (flag ? 0.69f : 1f);
			float value4 = (flag ? 0.372f : 0.2f);
			float value5 = (flag ? 23.4f : 0.4f);
			float value6 = (flag ? 0.5f : 0.026f);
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
			SetMaterialFloat(destination, "_MetallicRemapMax", value);
			SetMaterialFloat(destination, "_SmoothnessRemapMin", 0f);
			SetMaterialFloat(destination, "_SmoothnessRemapMax", value2);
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
			SetMaterialFloat(destination, "_Vertex_AO_Strength", value3);
			SetMaterialFloat(destination, "_USE_VERTEX_COLOR_AO_G", 1f);
			SetMaterialFloat(destination, "_TransmissionEnable", 1f);
			SetMaterialFloat(destination, "_TransmissionScale", 0f);
			SetMaterialFloat(destination, "_Thickness", 0f);
			SetMaterialFloat(destination, "_ANIM", 2f);
			SetMaterialFloat(destination, "_WindElasticityLvl0", 0.096f);
			SetMaterialFloat(destination, "_WindElasticityLvl1", 0.06f);
			SetMaterialFloat(destination, "_WindElasticityLvlB", value4);
			SetMaterialFloat(destination, "_WindFakeSingleObjectPivot", flag ? 1f : 0f);
			SetMaterialFloat(destination, "_WindFlutterElasticity", 0.5f);
			SetMaterialFloat(destination, "_WindFlutterPeriodScale", 0.823f);
			SetMaterialFloat(destination, "_WindFlutterPhase", 21.2f);
			SetMaterialFloat(destination, "_WindFlutterScale", value6);
			SetMaterialFloat(destination, "_WindRangeLvl0", 1.5f);
			SetMaterialFloat(destination, "_WindRangeLvl1", 0.6f);
			SetMaterialFloat(destination, "_WindRangeLvlB", value5);
			SetMaterialColor(destination, "_Bark_Color_Tint", flag ? new Color(0.8867924f, 0.8867924f, 0.8867924f, 1f) : new Color(0.8862745f, 0.8862745f, 0.8862745f, 1f));
			destination.renderQueue = 2225;
			destination.DisableKeyword("_ALPHATEST_ON");
			SetMaterialKeyword(destination, "_DOUBLESIDED_ON", enabled: true);
			SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", enabled: true);
			SetMaterialKeyword(destination, "_NORMALMAPSPACE_TANGENT_SPACE", enabled: true);
			SetMaterialKeyword(destination, "_USE_VERTEX_COLOR_AO_G", enabled: true);
			SetMaterialKeyword(destination, "_MATERIAL_FEATURE_TRANSMISSION", enabled: false);
			SetMaterialKeyword(destination, "_DETAILMODE_OFF", enabled: true);
			SetMaterialKeyword(destination, "_DISABLE_SSR_TRANSPARENT", enabled: true);
			destination.SetOverrideTag("MotionVector", "User");
			SetNativeFoliageShaderPasses(destination);
		}
	}

	private static void ApplyNativeScotsPineTrunkMaterialState(Material destination)
	{
		//IL_0104: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)destination == (Object)null))
		{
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
			SetMaterialKeyword(destination, "_ALPHATEST_ON", enabled: false);
			SetMaterialKeyword(destination, "_DOUBLESIDED_ON", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", enabled: false);
			SetMaterialKeyword(destination, "_NORMALMAPSPACE_TANGENT_SPACE", enabled: true);
			SetMaterialKeyword(destination, "_USE_VERTEX_COLOR_AO_G", enabled: false);
			SetMaterialKeyword(destination, "_DETAILMODE_OFF", enabled: true);
			SetMaterialKeyword(destination, "_DISABLE_SSR_TRANSPARENT", enabled: true);
			SetNativeFoliageShaderPasses(destination);
		}
	}

	private static void ApplyNativePineOpaquePlantMaterialState(string materialName, Material destination)
	{
		//IL_012f: Unknown result type (might be due to invalid IL or missing references)
		//IL_04cb: Unknown result type (might be due to invalid IL or missing references)
		//IL_04db: Unknown result type (might be due to invalid IL or missing references)
		//IL_04ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0523: Unknown result type (might be due to invalid IL or missing references)
		//IL_055f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0544: Unknown result type (might be due to invalid IL or missing references)
		//IL_0564: Unknown result type (might be due to invalid IL or missing references)
		//IL_0575: Unknown result type (might be due to invalid IL or missing references)
		//IL_056e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0581: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)destination == (Object)null))
		{
			bool flag = materialName.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase);
			SetMaterialFloat(destination, "_SurfaceType", 0f);
			SetMaterialFloat(destination, "_BlendMode", 0f);
			SetMaterialFloat(destination, "_ZWrite", 1f);
			SetMaterialFloat(destination, "_SrcBlend", 1f);
			SetMaterialFloat(destination, "_DstBlend", 0f);
			SetMaterialFloat(destination, "_AlphaSrcBlend", 1f);
			SetMaterialFloat(destination, "_AlphaDstBlend", 0f);
			SetMaterialFloat(destination, "_CullMode", flag ? 0f : 2f);
			SetMaterialFloat(destination, "_CullModeForward", flag ? 0f : 2f);
			SetMaterialFloat(destination, "_OpaqueCullMode", 2f);
			SetMaterialFloat(destination, "_TransparentCullMode", 2f);
			SetMaterialFloat(destination, "_DoubleSidedEnable", flag ? 1f : 0f);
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
			SetMaterialFloat(destination, "_NormalScale", flag ? 0.8f : 1f);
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
			SetMaterialFloat(destination, "Vector1_DDCDCAD2", flag ? 0f : 1f);
			SetMaterialFloat(destination, "Vector1_16F2F1E4", flag ? 0f : 0.186f);
			SetMaterialFloat(destination, "Vector1_813F3AD6", flag ? 0f : (-1f));
			SetMaterialFloat(destination, "_Wetness_sm", 0f);
			SetMaterialFloat(destination, "_Vertex_AO_sm", 0f);
			SetMaterialFloat(destination, "_cutoff", 0.25f);
			SetMaterialFloat(destination, "_TransmissionEnable", 1f);
			SetMaterialFloat(destination, "_SubsurfaceMask", 1f);
			SetMaterialFloat(destination, "_Thickness", 1f);
			SetMaterialFloat(destination, "_DiffusionProfile", 0f);
			SetMaterialFloat(destination, "_Diffusion_Profile", 0f);
			SetMaterialFloat(destination, "_DiffusionProfileHash", flag ? 0f : 3.5648174f);
			SetMaterialFloat(destination, "_SupportDecals", flag ? 1f : 0f);
			SetMaterialFloat(destination, "_ReceivesSSR", flag ? 1f : 0f);
			SetMaterialFloat(destination, "_ReceivesSSRTransparent", 0f);
			SetMaterialFloat(destination, "_TransparentDepthPrepassEnable", 0f);
			SetMaterialFloat(destination, "_TransparentDepthPostpassEnable", 0f);
			SetMaterialFloat(destination, "_TransparentWritingMotionVec", 0f);
			SetMaterialFloat(destination, "_DisplacementMode", flag ? 3f : 0f);
			SetMaterialFloat(destination, "_HeightAmplitude", flag ? 0.08f : 0.02f);
			SetMaterialFloat(destination, "_HeightCenter", flag ? 0f : 0.5f);
			SetMaterialFloat(destination, "_HeightMin", flag ? 0f : (-1f));
			SetMaterialFloat(destination, "_HeightMax", flag ? 8f : 1f);
			SetMaterialVector(destination, "_Tilling", new Vector4(1f, 1f, 0f, 0f));
			SetMaterialVector(destination, "_Offset", Vector4.zero);
			SetMaterialVector(destination, "_Covering_Tiling", new Vector4(1f, 1f, 0f, 0f));
			SetMaterialColor(destination, "_Covering_Color", new Color(1f, 1f, 1f, 0f));
			Color val = (flag ? new Color(0.8867924f, 0.8575115f, 0.8575115f, 1f) : new Color(1f, 0.9103774f, 0.9103774f, 1f));
			SetMaterialColor(destination, "_BaseColor", flag ? val : Color.white);
			SetMaterialColor(destination, "_Color", val);
			destination.renderQueue = (flag ? 2225 : 2000);
			destination.SetOverrideTag("RenderType", string.Empty);
			destination.SetOverrideTag("MotionVector", "User");
			destination.DisableKeyword("_ALPHATEST_ON");
			SetMaterialKeyword(destination, "_DOUBLESIDED_ON", flag);
			SetMaterialKeyword(destination, "_ASSET_TYPE_COMMON", enabled: true);
			SetMaterialKeyword(destination, "_COVERING_POSITION_OBJECT_UV0", enabled: true);
			SetMaterialKeyword(destination, "_UV_SET_UV0", enabled: true);
			SetMaterialKeyword(destination, "_NORMALMAPSPACE_TANGENT_SPACE", enabled: false);
			SetMaterialKeyword(destination, "_USE_VERTEX_COLOR_AO_G", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_PROCEDURAL_BRANCH", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_SINGLE_PIVOT_COLOR", enabled: false);
			SetMaterialKeyword(destination, "_ANIM_HIERARCHY_PIVOT", enabled: false);
			SetMaterialKeyword(destination, "_DETAILMODE_OFF", enabled: false);
			SetMaterialKeyword(destination, "_DISABLE_DECALS", !flag);
			SetMaterialKeyword(destination, "_DISABLE_SSR", !flag);
			SetMaterialKeyword(destination, "_DISABLE_SSR_TRANSPARENT", enabled: true);
			SetNativeFoliageShaderPasses(destination);
		}
	}

	private static void ApplyNativeFoliageColourProfile(string materialName, Material destination)
	{
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_018e: Unknown result type (might be due to invalid IL or missing references)
		//IL_019a: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_01de: Unknown result type (might be due to invalid IL or missing references)
		//IL_0202: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_023c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0248: Unknown result type (might be due to invalid IL or missing references)
		//IL_0254: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0108: Unknown result type (might be due to invalid IL or missing references)
		//IL_012c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0150: Unknown result type (might be due to invalid IL or missing references)
		//IL_0288: Unknown result type (might be due to invalid IL or missing references)
		//IL_0295: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e2: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)destination == (Object)null))
		{
			if (ContainsAny(materialName, "Grass", "Meadow"))
			{
				Color value = default(Color);
				((Color)(ref value))._002Ector(0.6392157f, 32f / 51f, 0.47843137f, 1f);
				SetMaterialColor(destination, "_BaseColor", value);
				SetMaterialColor(destination, "_Color", value);
				SetMaterialColor(destination, "_Color_Boost", new Color(0.57123655f, 0.6392157f, 0.47843137f, 1f));
			}
			else if (materialName.IndexOf("Barberry", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				Color value2 = ((materialName.IndexOf("Desktop_3", StringComparison.OrdinalIgnoreCase) >= 0) ? new Color(0.694105f, 38f / 51f, 0.49803922f, 1f) : new Color(0.63048244f, 0.7433963f, 0.49793524f, 1f));
				SetMaterialColor(destination, "_BaseColor", value2);
				SetMaterialColor(destination, "_Color", value2);
				SetMaterialColor(destination, "_Leaf_Color_Gradient", new Color(0.5693546f, 0.7283019f, 0.5098113f, 1f));
				SetMaterialColor(destination, "_Leaf_Color_Tint", new Color(0.8692243f, 0.93962264f, 0.71446776f, 1f));
				SetMaterialColor(destination, "_HueVariationColor", new Color(1f, 0.74288446f, 0f, 0.20784314f));
			}
			else if (materialName.IndexOf("Oak_White", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				Color value3 = default(Color);
				((Color)(ref value3))._002Ector(0.7404413f, 0.83396226f, 0.4830687f, 1f);
				SetMaterialColor(destination, "_BaseColor", value3);
				SetMaterialColor(destination, "_Color", value3);
				SetMaterialColor(destination, "_Leaf_Color_Gradient", new Color(0.56123555f, 0.6037736f, 0.5268779f, 1f));
				SetMaterialColor(destination, "_Leaf_Color_Tint", new Color(0.809573f, 93f / 106f, 0.7738964f, 1f));
				SetMaterialColor(destination, "_HueVariationColor", new Color(1f, 76f / 85f, 0f, 0.5803922f));
			}
			else if (materialName.Equals("Pine_Needle", StringComparison.OrdinalIgnoreCase))
			{
				Color value4 = default(Color);
				((Color)(ref value4))._002Ector(0.7929441f, 93f / 106f, 0.6994037f, 1f);
				SetMaterialColor(destination, "_BaseColor", value4);
				SetMaterialColor(destination, "_Color", value4);
				SetMaterialColor(destination, "_Color_Boost", Color.white);
			}
			else if (IsScotsPineBranchMaterial(materialName))
			{
				Color value5 = default(Color);
				((Color)(ref value5))._002Ector(0.8784314f, 1f, 66f / 85f, 1f);
				SetMaterialColor(destination, "_BaseColor", value5);
				SetMaterialColor(destination, "_Color", value5);
				SetMaterialColor(destination, "_Color_Boost", Color.white);
			}
			else if (materialName.IndexOf("Juniper", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				SetMaterialColor(destination, "_BaseColor", Color.white);
				SetMaterialColor(destination, "_Color", Color.white);
				SetMaterialColor(destination, "_Color_Boost", Color.white);
			}
		}
	}

	private static void ApplyNativeImpostorMaterialState(Material source, Material destination)
	{
		float value = ReadProxyCutoff(source, 0.2f);
		SetMaterialFloat(destination, "_AlphaCutoffEnable", 1f);
		SetMaterialFloat(destination, "_AlphaCutoff", value);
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
		if (!((Object)(object)material == (Object)null))
		{
			material.SetShaderPassEnabled("MOTIONVECTORS", false);
			material.SetShaderPassEnabled("TransparentDepthPostpass", false);
			material.SetShaderPassEnabled("TransparentBackface", false);
			material.SetShaderPassEnabled("RayTracingPrepass", false);
			material.SetShaderPassEnabled("TransparentDepthPrepass", false);
		}
	}

	private static float ReadProxyCutoff(Material material, float fallback)
	{
		if ((Object)(object)material == (Object)null)
		{
			return fallback;
		}
		try
		{
			if (material.HasProperty("_AlphaCutoff") && material.GetFloat("_AlphaCutoff") > 0f)
			{
				return material.GetFloat("_AlphaCutoff");
			}
			if (material.HasProperty("_Cutoff") && material.GetFloat("_Cutoff") > 0f)
			{
				return material.GetFloat("_Cutoff");
			}
		}
		catch
		{
		}
		return fallback;
	}

	private static void SetMaterialKeyword(Material material, string keyword, bool enabled)
	{
		if (!((Object)(object)material == (Object)null) && !string.IsNullOrEmpty(keyword))
		{
			if (enabled)
			{
				material.EnableKeyword(keyword);
			}
			else
			{
				material.DisableKeyword(keyword);
			}
		}
	}

	private static void SetMaterialFloat(Material material, string property, float value)
	{
		if ((Object)(object)material != (Object)null && material.HasProperty(property))
		{
			material.SetFloat(property, value);
		}
	}

	private static void SetMaterialColor(Material material, string property, Color value)
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)material != (Object)null && material.HasProperty(property))
		{
			material.SetColor(property, value);
		}
	}

	private static void SetMaterialFloatEvenIfHidden(Material material, string property, float value)
	{
		if ((Object)(object)material == (Object)null || string.IsNullOrEmpty(property))
		{
			return;
		}
		try
		{
			material.SetFloat(property, value);
		}
		catch
		{
		}
	}

	private static void SetMaterialVector(Material material, string property, Vector4 value)
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)material != (Object)null && material.HasProperty(property))
		{
			material.SetVector(property, value);
		}
	}

	private static Color ReadMaterialColor(Material material, string property, Color fallback)
	{
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			return ((Object)(object)material != (Object)null && material.HasProperty(property)) ? material.GetColor(property) : fallback;
		}
		catch
		{
			return fallback;
		}
	}

	private static void CopyMaterialColor(Material source, Material destination, string sourceProperty, params string[] destinationProperties)
	{
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)source == (Object)null || !source.HasProperty(sourceProperty))
		{
			return;
		}
		Color color;
		try
		{
			color = source.GetColor(sourceProperty);
		}
		catch
		{
			return;
		}
		foreach (string text in destinationProperties)
		{
			if (destination.HasProperty(text))
			{
				destination.SetColor(text, color);
			}
		}
	}

	private static void CopyMaterialFloat(Material source, Material destination, string sourceProperty, params string[] destinationProperties)
	{
		float num;
		try
		{
			num = source.GetFloat(sourceProperty);
		}
		catch
		{
			return;
		}
		foreach (string text in destinationProperties)
		{
			if (destination.HasProperty(text))
			{
				destination.SetFloat(text, num);
			}
		}
	}

	private static void CopyMaterialTexture(Material source, Material destination, string sourceProperty, params string[] destinationProperties)
	{
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_004a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		Texture texture;
		Vector2 textureScale;
		Vector2 textureOffset;
		try
		{
			texture = source.GetTexture(sourceProperty);
			textureScale = source.GetTextureScale(sourceProperty);
			textureOffset = source.GetTextureOffset(sourceProperty);
		}
		catch
		{
			return;
		}
		if ((Object)(object)texture == (Object)null)
		{
			return;
		}
		foreach (string text in destinationProperties)
		{
			if (destination.HasProperty(text))
			{
				destination.SetTexture(text, texture);
				destination.SetTextureScale(text, textureScale);
				destination.SetTextureOffset(text, textureOffset);
			}
		}
	}

	private static Texture FindFirstMaterialTexture(Material material, params string[] properties)
	{
		if ((Object)(object)material == (Object)null)
		{
			return null;
		}
		foreach (string text in properties)
		{
			try
			{
				Texture texture = material.GetTexture(text);
				if ((Object)(object)texture != (Object)null)
				{
					return texture;
				}
			}
			catch
			{
			}
		}
		return null;
	}

	private static Shader FindSceneShader(Transform replacementRoot)
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			Scene scene = ((Component)replacementRoot).gameObject.scene;
			foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref scene)).GetRootGameObjects())
			{
				if ((Object)(object)item == (Object)(object)((Component)replacementRoot).gameObject)
				{
					continue;
				}
				foreach (Renderer componentsInChild in item.GetComponentsInChildren<Renderer>(true))
				{
					Material val = (((Object)(object)componentsInChild == (Object)null) ? null : componentsInChild.sharedMaterial);
					if ((Object)(object)val != (Object)null && (Object)(object)val.shader != (Object)null)
					{
						return val.shader;
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private void ForcePlayableFoliageHighestDetail(Transform map)
	{
		Transform val = (((Object)(object)map == (Object)null) ? null : map.Find("NATIVE_DIRECT_FOLIAGE"));
		Transform val2 = (((Object)(object)map == (Object)null) ? null : map.Find("NATIVE_PERIMETER_FOREST"));
		if ((Object)(object)val == (Object)null && (Object)(object)val2 == (Object)null)
		{
			return;
		}
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		Transform[] array = (Transform[])(object)new Transform[2] { val, val2 };
		foreach (Transform val3 in array)
		{
			if ((Object)(object)val3 == (Object)null)
			{
				continue;
			}
			bool flag = (Object)(object)val3 == (Object)(object)val2;
			foreach (Transform componentsInChild in ((Component)val3).GetComponentsInChildren<Transform>(true))
			{
				bool flag2 = !flag && (Object)(object)componentsInChild.parent == (Object)(object)val;
				bool flag3 = flag && (Object)(object)componentsInChild.parent == (Object)(object)val2;
				if (!flag2 && !flag3)
				{
					continue;
				}
				if (flag3)
				{
					num3++;
				}
				else
				{
					num2++;
				}
				foreach (LODGroup componentsInChild2 in ((Component)componentsInChild).GetComponentsInChildren<LODGroup>(true))
				{
					if (!((Object)(object)componentsInChild2 == (Object)null))
					{
						componentsInChild2.ForceLOD(-1);
						num++;
					}
				}
			}
		}
		ManualLogSource obj = log;
		if (obj != null)
		{
			obj.LogInfo((object)("Native forest content restored to authored LOD/culling: directRoots=" + num2 + ", perimeterRoots=" + num3 + ", LODGroups=" + num + "."));
		}
	}

	private void BatchDirectGroundCover(Transform map)
	{
		//IL_01ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f2: Expected O, but got Unknown
		if ((Object)(object)map == (Object)null)
		{
			return;
		}
		Transform val = map.Find("NATIVE_GROUND_COVER_BATCH") ?? map.Find("NATIVE_DIRECT_FOLIAGE/NATIVE_GROUND_COVER_BATCH");
		if ((Object)(object)val != (Object)null)
		{
			bool flag = File.Exists(Path.Combine(ModDirectory, "disable_static_grass_batch.flag"));
			((Component)val).gameObject.SetActive(!flag);
			Transform val2 = map.Find("NATIVE_DIRECT_FOLIAGE");
			if ((Object)(object)val2 != (Object)null)
			{
				foreach (Transform componentsInChild in ((Component)val2).GetComponentsInChildren<Transform>(true))
				{
					if ((Object)(object)componentsInChild == (Object)null || (Object)(object)componentsInChild.parent != (Object)(object)val2 || !((Object)componentsInChild).name.StartsWith("NATIVE_GRASS_", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					foreach (Renderer componentsInChild2 in ((Component)componentsInChild).GetComponentsInChildren<Renderer>(true))
					{
						componentsInChild2.enabled = flag;
					}
				}
			}
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Native ground cover uses build-time spatial batches; renderer submissions are reduced without changing native mesh/material/texture fidelity. " + (flag ? "disable_static_grass_batch.flag enabled the serialized source clumps for comparison." : "Source clump renderers remain serialized but disabled.")));
			}
		}
		else
		{
			if (File.Exists(Path.Combine(ModDirectory, "disable_static_grass_batch.flag")))
			{
				return;
			}
			Transform val3 = map.Find("NATIVE_DIRECT_FOLIAGE");
			if ((Object)(object)val3 == (Object)null || (Object)(object)map.Find("NATIVE_STATIC_GROUND_COVER") != (Object)null)
			{
				return;
			}
			List<Transform> list = new List<Transform>();
			foreach (Transform componentsInChild3 in ((Component)val3).GetComponentsInChildren<Transform>(true))
			{
				if ((Object)(object)componentsInChild3 != (Object)null && (Object)(object)componentsInChild3.parent == (Object)(object)val3 && ((Object)componentsInChild3).name.StartsWith("NATIVE_GRASS_", StringComparison.OrdinalIgnoreCase))
				{
					list.Add(componentsInChild3);
				}
			}
			if (list.Count == 0)
			{
				return;
			}
			GameObject val4 = new GameObject("NATIVE_STATIC_GROUND_COVER");
			val4.transform.SetParent(map, false);
			int num = 0;
			try
			{
				foreach (Transform item in list)
				{
					item.SetParent(val4.transform, true);
					((Component)item).gameObject.isStatic = true;
					foreach (Renderer componentsInChild4 in ((Component)item).GetComponentsInChildren<Renderer>(true))
					{
						if (!((Object)(object)componentsInChild4 == (Object)null))
						{
							((Component)componentsInChild4).gameObject.isStatic = true;
							num++;
						}
					}
				}
				val4.isStatic = true;
				StaticBatchingUtility.Combine(val4);
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogInfo((object)("Native ground cover static batch applied: roots=" + list.Count + ", renderers=" + num + ", material/mesh/LOD0 content unchanged. Create disable_static_grass_batch.flag to bypass this optimization."));
				}
			}
			catch (Exception ex)
			{
				foreach (Transform item2 in list)
				{
					if ((Object)(object)item2 != (Object)null)
					{
						item2.SetParent(val3, true);
					}
				}
				Object.Destroy((Object)(object)val4);
				ManualLogSource obj3 = log;
				if (obj3 != null)
				{
					obj3.LogWarning((object)("Native ground-cover static batching failed; original direct grass remains active. " + ex.Message));
				}
			}
		}
	}

	private void ConfigureOutdoorLighting(Transform map, Scene scene)
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		//IL_0247: Unknown result type (might be due to invalid IL or missing references)
		//IL_024c: Unknown result type (might be due to invalid IL or missing references)
		RemovePreviousForestLightingArtifacts(map);
		Light nativeSun;
		HDAdditionalLightData nativeSunData;
		int num = TrySetForestTimeOfDay(scene, out nativeSun, out nativeSunData);
		string text = (((Object)(object)nativeSun == (Object)null) ? null : "OPERATOR VectorTimeOfDay");
		string componentChain = string.Empty;
		if ((Object)(object)nativeSun == (Object)null && TryFindOfficialStaticSun(scene, out nativeSun, out nativeSunData, out componentChain))
		{
			text = "OPERATOR static Nice Sun";
		}
		bool flag = (Object)(object)nativeSun != (Object)null && num == 0 && ApplyOfficialHighDayStaticSunProfile(scene, nativeSun, nativeSunData);
		foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref scene)).GetRootGameObjects())
		{
			if ((Object)(object)item == (Object)(object)((Component)map).gameObject)
			{
				continue;
			}
			foreach (Light componentsInChild in item.GetComponentsInChildren<Light>(true))
			{
				if (!((Object)(object)componentsInChild == (Object)null) && !((Object)(object)componentsInChild == (Object)(object)nativeSun) && !((Object)componentsInChild).name.Contains("Flashlight", StringComparison.OrdinalIgnoreCase))
				{
					((Behaviour)componentsInChild).enabled = false;
				}
			}
			foreach (Volume componentsInChild2 in item.GetComponentsInChildren<Volume>(true))
			{
				if ((Object)(object)componentsInChild2 != (Object)null)
				{
					((Behaviour)componentsInChild2).enabled = false;
				}
			}
		}
		ConfigureForestOutdoorEnvironment(map);
		if ((Object)(object)nativeSun != (Object)null)
		{
			((Behaviour)nativeSun).enabled = true;
			if ((Object)(object)nativeSunData != (Object)null)
			{
				((Behaviour)nativeSunData).enabled = true;
			}
			if (moddedOperationTimeHours < 6f && num == 0 && flag)
			{
				CreateOfficialNightAmbient(map);
			}
			RenderSettings.sun = nativeSun;
			string text2 = ((moddedOperationTimeHours < 6f) ? "02:00" : "11:00");
			string text3 = ((num > 0) ? ("requestedTime=" + text2 + " applied by the active VectorTimeOfDay owner") : (flag ? ("requestedTime=" + text2 + " represented by the audited static vanilla wooded-map day / PVP-map night light profile") : ("requestedTime=" + text2 + " deferred because this official map uses a scene-authored static solar rig")));
			ManualLogSource obj = log;
			if (obj != null)
			{
				string[] obj2 = new string[16]
				{
					"Forest outdoor lighting configured: owner=",
					text,
					", ",
					text3,
					", sun=",
					((Object)nativeSun).name,
					", scene=",
					null,
					null,
					null,
					null,
					null,
					null,
					null,
					null,
					null
				};
				Scene scene2 = ((Component)nativeSun).gameObject.scene;
				obj2[7] = ((Scene)(ref scene2)).name;
				obj2[8] = ", hdrpData=";
				obj2[9] = ((Object)(object)nativeSunData != (Object)null).ToString();
				obj2[10] = ", nativeTimeControllers=";
				obj2[11] = num.ToString();
				obj2[12] = ", staticSunProfile=";
				obj2[13] = flag.ToString();
				obj2[14] = (string.IsNullOrEmpty(componentChain) ? string.Empty : (", components=[" + componentChain + "]"));
				obj2[15] = ".";
				obj.LogInfo((object)string.Concat(obj2));
			}
		}
		else
		{
			Light sun = CreateFallbackForestSun(map);
			if (moddedOperationTimeHours < 6f)
			{
				CreateOfficialNightAmbient(map);
			}
			RenderSettings.sun = sun;
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)("Forest outdoor lighting fallback active: neither target-scene VectorTimeOfDay/SunLight nor official Nice Sun was available; created one non-parity MOD_UkrainianForest_FallbackSun from the official PVP Woods Warehouse/Nice Sun high-day Lux/rotation sample, elevation=" + 12.88f + "."));
			}
		}
	}

	private static void RemovePreviousForestLightingArtifacts(Transform map)
	{
		if ((Object)(object)map == (Object)null)
		{
			return;
		}
		for (int num = map.childCount - 1; num >= 0; num--)
		{
			Transform child = map.GetChild(num);
			if (!((Object)(object)child == (Object)null))
			{
				string a = ((Object)child).name ?? string.Empty;
				if (string.Equals(a, "MOD_UkrainianForest_Sun", StringComparison.Ordinal) || string.Equals(a, "MOD_UkrainianForest_SkyFill", StringComparison.Ordinal) || string.Equals(a, "MOD_UkrainianForest_FallbackSun", StringComparison.Ordinal) || string.Equals(a, "MOD_UkrainianForest_NightAmbient", StringComparison.Ordinal) || string.Equals(a, "MOD_UkrainianForest_OutdoorEnvironment", StringComparison.Ordinal))
				{
					((Component)child).gameObject.SetActive(false);
					Object.Destroy((Object)(object)((Component)child).gameObject);
				}
			}
		}
	}

	private Light CreateFallbackForestSun(Transform map)
	{
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Expected O, but got Unknown
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		bool flag = moddedOperationTimeHours < 6f;
		GameObject val = new GameObject("MOD_UkrainianForest_FallbackSun");
		val.transform.SetParent(map, false);
		val.transform.rotation = (flag ? OfficialNightMoonRotation : OfficialHighDaySunRotation);
		Light obj = val.AddComponent<Light>();
		obj.type = (LightType)1;
		obj.color = Color.white;
		obj.useColorTemperature = true;
		obj.colorTemperature = (flag ? 9754f : 5500f);
		obj.intensity = (flag ? 40f : 30000f);
		obj.bounceIntensity = (flag ? 1f : 5f);
		obj.shadows = (LightShadows)2;
		obj.shadowResolution = (LightShadowResolution)3;
		obj.shadowStrength = 1f;
		obj.shadowBias = 0.05f;
		obj.shadowNormalBias = 0.4f;
		HDAdditionalLightData obj2 = val.AddComponent<HDAdditionalLightData>();
		obj2.lightUnit = (LightUnit)2;
		obj2.intensity = (flag ? 40f : 30000f);
		obj2.volumetricDimmer = 1f;
		obj2.angularDiameter = 0.5f;
		return obj;
	}

	private bool ApplyOfficialHighDayStaticSunProfile(Scene targetScene, Light nativeSun, HDAdditionalLightData nativeSunData)
	{
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_0079: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)nativeSun == (Object)null) && !((Object)(object)((Component)nativeSun).gameObject == (Object)null) && IsForestTemplateScene(targetScene))
		{
			Scene scene = ((Component)nativeSun).gameObject.scene;
			if (!(((Scene)(ref scene)).handle != ((Scene)(ref targetScene)).handle) && string.Equals(((Object)((Component)nativeSun).gameObject).name, "Nice Sun", StringComparison.OrdinalIgnoreCase))
			{
				try
				{
					bool flag = moddedOperationTimeHours < 6f;
					((Component)nativeSun).transform.rotation = (flag ? OfficialNightMoonRotation : OfficialHighDaySunRotation);
					nativeSun.color = Color.white;
					nativeSun.useColorTemperature = true;
					nativeSun.colorTemperature = (flag ? 9754f : 5500f);
					nativeSun.intensity = (flag ? 40f : 30000f);
					nativeSun.bounceIntensity = (flag ? 1f : 5f);
					nativeSun.shadows = (LightShadows)2;
					nativeSun.shadowStrength = 1f;
					nativeSun.shadowBias = 0.05f;
					nativeSun.shadowNormalBias = 0.4f;
					nativeSun.shadowNearPlane = 0.2f;
					if ((Object)(object)nativeSunData != (Object)null)
					{
						nativeSunData.lightUnit = (LightUnit)2;
						nativeSunData.intensity = (flag ? 40f : 30000f);
					}
					RefreshOfficialStaticSunShadowContracts(((Component)nativeSun).gameObject);
					return true;
				}
				catch (Exception ex)
				{
					ManualLogSource obj = log;
					if (obj != null)
					{
						obj.LogWarning((object)("Could not apply the official static vanilla sun profile: " + ex.Message));
					}
					return false;
				}
			}
		}
		return false;
	}

	private Light CreateOfficialNightAmbient(Transform map)
	{
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_005b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0061: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Unknown result type (might be due to invalid IL or missing references)
		//IL_007a: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)map == (Object)null)
		{
			return null;
		}
		Transform val = map.Find("MOD_UkrainianForest_NightAmbient");
		if ((Object)(object)val != (Object)null)
		{
			Light component = ((Component)val).GetComponent<Light>();
			if ((Object)(object)component != (Object)null)
			{
				((Behaviour)component).enabled = true;
				return component;
			}
			Object.Destroy((Object)(object)((Component)val).gameObject);
		}
		GameObject val2 = new GameObject("MOD_UkrainianForest_NightAmbient");
		val2.transform.SetParent(map, false);
		val2.transform.rotation = OfficialNightAmbientRotation;
		Light val3 = val2.AddComponent<Light>();
		val3.type = (LightType)1;
		val3.color = Color.white;
		val3.useColorTemperature = true;
		val3.colorTemperature = 6570f;
		val3.intensity = 3500f;
		val3.bounceIntensity = 1f;
		val3.shadows = (LightShadows)0;
		val3.shadowStrength = 0f;
		HDAdditionalLightData obj = val2.AddComponent<HDAdditionalLightData>();
		obj.lightUnit = (LightUnit)2;
		obj.intensity = 3500f;
		obj.volumetricDimmer = 1f;
		ManualLogSource obj2 = log;
		if (obj2 != null)
		{
			obj2.LogInfo((object)("Forest official static night ambient created: lux=" + 3500f + ", temperature=" + 6570f + "."));
		}
		return val3;
	}

	private void RefreshOfficialStaticSunShadowContracts(GameObject sunRoot)
	{
		if ((Object)(object)sunRoot == (Object)null)
		{
			return;
		}
		int num = 0;
		try
		{
			foreach (Component component in sunRoot.GetComponents<Component>())
			{
				if ((Object)(object)component == (Object)null)
				{
					continue;
				}
				Type type = ((object)component).GetType();
				string text = (type.Name.Equals("OnDemandShadowMapUpdate", StringComparison.Ordinal) ? "UpdateShadowMap" : (type.Name.Equals("DirectionalLightResolution", StringComparison.Ordinal) ? "SetShadowResolution" : null));
				if (text != null)
				{
					MethodInfo methodInfo = AccessTools.Method(type, text, Type.EmptyTypes, (Type[])null);
					if (!(methodInfo == null))
					{
						methodInfo.Invoke(component, null);
						num++;
					}
				}
			}
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Official static Nice Sun shadow contracts refreshed: components=" + num + "."));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("Could not refresh the official static Nice Sun shadow contract: " + ex.Message));
			}
		}
	}

	private void ConfigureForestOutdoorEnvironment(Transform map)
	{
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0103: Unknown result type (might be due to invalid IL or missing references)
		//IL_0127: Unknown result type (might be due to invalid IL or missing references)
		//IL_014a: Unknown result type (might be due to invalid IL or missing references)
		//IL_04a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_04ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_04fb: Unknown result type (might be due to invalid IL or missing references)
		//IL_0529: Unknown result type (might be due to invalid IL or missing references)
		//IL_054c: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)map == (Object)null)
		{
			return;
		}
		try
		{
			Texture3D val = LoadPvpMapTonemapLut();
			bool flag = moddedOperationTimeHours < 6f;
			GameObject val2 = new GameObject("MOD_UkrainianForest_OutdoorEnvironment");
			val2.transform.SetParent(map, false);
			Volume obj = val2.AddComponent<Volume>();
			obj.isGlobal = true;
			obj.priority = 500000f;
			obj.weight = 1f;
			VolumeProfile val3 = ScriptableObject.CreateInstance<VolumeProfile>();
			((Object)val3).name = "MOD_UkrainianForest_OutdoorEnvironment_Profile";
			obj.sharedProfile = val3;
			VisualEnvironment obj2 = val3.Add<VisualEnvironment>(true);
			((VolumeParameter<int>)(object)obj2.skyType).Override(4);
			((VolumeParameter<SkyAmbientMode>)(object)obj2.skyAmbientMode).Override((SkyAmbientMode)1);
			((VolumeParameter<RenderingSpace>)(object)obj2.renderingSpace).Override((RenderingSpace)0);
			((VolumeParameter<float>)(object)obj2.windOrientation).Override(18f);
			((VolumeParameter<float>)(object)obj2.windSpeed).Override(14f);
			PhysicallyBasedSky obj3 = val3.Add<PhysicallyBasedSky>(true);
			((VolumeParameter<PhysicallyBasedSkyModel>)(object)obj3.type).Override((PhysicallyBasedSkyModel)0);
			((VolumeParameter<bool>)(object)obj3.atmosphericScattering).Override(true);
			((VolumeParameter<float>)(object)obj3.aerosolDensity).Override(0.18f);
			((VolumeParameter<Color>)(object)obj3.groundTint).Override(new Color(0.13f, 0.105f, 0.075f, 1f));
			((VolumeParameter<Color>)(object)obj3.horizonTint).Override(new Color(0.96f, 0.98f, 1f, 1f));
			((VolumeParameter<Color>)(object)obj3.zenithTint).Override(new Color(0.84f, 0.91f, 1f, 1f));
			Exposure obj4 = val3.Add<Exposure>(false);
			((VolumeParameter<ExposureMode>)(object)obj4.mode).Override((ExposureMode)4);
			((VolumeParameter<MeteringMode>)(object)obj4.meteringMode).Override((MeteringMode)2);
			((VolumeParameter<float>)(object)obj4.fixedExposure).Override(flag ? 8.32f : 10f);
			((VolumeParameter<float>)(object)obj4.compensation).Override(flag ? (-1.35f) : 0f);
			((VolumeParameter<float>)(object)obj4.limitMin).Override(flag ? 11.660274f : 8.5f);
			((VolumeParameter<float>)(object)obj4.limitMax).Override(flag ? 12.358905f : 11f);
			((VolumeParameter<float>)(object)obj4.adaptationSpeedDarkToLight).Override(flag ? 3f : 0.5f);
			((VolumeParameter<float>)(object)obj4.adaptationSpeedLightToDark).Override(flag ? 3f : 0.5f);
			Tonemapping val4 = val3.Add<Tonemapping>(false);
			if ((Object)(object)val != (Object)null)
			{
				((VolumeParameter<TonemappingMode>)(object)val4.mode).Override((TonemappingMode)4);
				((VolumeParameter<bool>)(object)val4.useFullACES).Override(flag);
				((VolumeParameter<Texture>)(object)val4.lutTexture).Override((Texture)(object)val);
			}
			else
			{
				((VolumeParameter<TonemappingMode>)(object)val4.mode).Override((TonemappingMode)2);
				((VolumeParameter<bool>)(object)val4.useFullACES).Override(flag);
			}
			Bloom val5 = val3.Add<Bloom>(false);
			((VolumeParameter<int>)(object)((VolumeComponentWithQuality)val5).quality).Override(3);
			((VolumeParameter<float>)(object)val5.intensity).Override(flag ? 0.359f : 0.03f);
			((VolumeParameter<float>)(object)val5.threshold).Override(0.9f);
			((VolumeParameter<float>)(object)val5.scatter).Override(flag ? 0.866f : 0.893f);
			((VolumeParameter<bool>)(object)val5.anamorphic).Override(flag);
			if (flag)
			{
				((VolumeParameter<BloomResolution>)(object)val5.m_Resolution).Override((BloomResolution)2);
				((VolumeParameter<bool>)(object)val5.m_HighQualityPrefiltering).Override(false);
				((VolumeParameter<bool>)(object)val5.m_HighQualityFiltering).Override(false);
			}
			ScreenSpaceLensFlare val6 = val3.Add<ScreenSpaceLensFlare>(false);
			((VolumeParameter<float>)(object)val6.intensity).Override(flag ? 1f : 0.5f);
			((VolumeParameter<float>)(object)val6.streaksIntensity).Override(flag ? 1f : 1.55f);
			((VolumeParameter<float>)(object)val6.streaksLength).Override(flag ? 0.091f : 0.022f);
			if (!flag)
			{
				((VolumeParameter<float>)(object)val6.streaksOrientation).Override(0f);
				((VolumeParameter<float>)(object)val6.chromaticAbberationIntensity).Override(0.6f);
			}
			ColorAdjustments obj5 = val3.Add<ColorAdjustments>(false);
			((VolumeParameter<float>)(object)obj5.postExposure).Override(flag ? (-1.05f) : (-0.3f));
			((VolumeParameter<float>)(object)obj5.contrast).Override(30f);
			((VolumeParameter<float>)(object)obj5.hueShift).Override(0f);
			((VolumeParameter<float>)(object)obj5.saturation).Override(flag ? (-22f) : (-15f));
			WhiteBalance obj6 = val3.Add<WhiteBalance>(false);
			((VolumeParameter<float>)(object)obj6.temperature).Override(flag ? 10f : (-3.6f));
			((VolumeParameter<float>)(object)obj6.tint).Override(flag ? 10f : (-8.6f));
			if (flag)
			{
				IndirectLightingController obj7 = val3.Add<IndirectLightingController>(false);
				((VolumeParameter<float>)(object)obj7.indirectDiffuseLightingMultiplier).Override(2f);
				((VolumeParameter<float>)(object)obj7.reflectionLightingMultiplier).Override(1f);
				((VolumeParameter<float>)(object)obj7.reflectionProbeIntensityMultiplier).Override(1f);
			}
			HDShadowSettings val7 = val3.Add<HDShadowSettings>(false);
			((VolumeParameter<float>)(object)val7.maxShadowDistance).Override(flag ? 200f : 125f);
			if (flag)
			{
				((VolumeParameter<float>)(object)val7.cascadeShadowSplit0).Override(0.05f);
			}
			LiftGammaGain obj8 = val3.Add<LiftGammaGain>(false);
			((VolumeParameter<Vector4>)(object)obj8.lift).Override(new Vector4(1f, 1f, 1f, flag ? 0.018338092f : 0.00827304f));
			((VolumeParameter<Vector4>)(object)obj8.gamma).Override(new Vector4(1f, 1f, 1f, flag ? (-0.11919764f) : (-0.09100296f)));
			((VolumeParameter<Vector4>)(object)obj8.gain).Override(new Vector4(1f, 1f, 1f, flag ? 0.045845274f : 0.09100296f));
			if (flag)
			{
				ShadowsMidtonesHighlights obj9 = val3.Add<ShadowsMidtonesHighlights>(false);
				((VolumeParameter<Vector4>)(object)obj9.shadows).Override(new Vector4(0.95f, 0.99583334f, 1f, 0f));
				((VolumeParameter<Vector4>)(object)obj9.midtones).Override(new Vector4(0.95f, 0.9841667f, 1f, 0f));
			}
			ManualLogSource obj10 = log;
			if (obj10 != null)
			{
				obj10.LogInfo((object)("Forest HDRP vanilla " + (flag ? "PVP-map night" : "PVP Woods Warehouse day") + " profile configured: lut=" + (((Object)(object)val != (Object)null) ? ((Object)val).name : "<ACES fallback>") + (flag ? ", bloom=High/.900/.359/.866/anamorphic/Half, lensFlare=1/streaks1/.091, color=-1.05/30/-22, whiteBalance=10/10, exposureLimits=11.660274-12.358905, indirectDiffuse=2, shadowDistance=200." : ", bloom=High/.900/.030/.893, lensFlare=.5/streaks1.55/.022, color=-.3/30/-15, whiteBalance=-3.6/-8.6, exposureLimits=8.5-11, shadowDistance=125.")));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj11 = log;
			if (obj11 != null)
			{
				obj11.LogWarning((object)("Could not create the forest HDRP outdoor environment: " + ex.Message));
			}
		}
	}

	private int TrySetForestTimeOfDay(Scene targetScene, out Light nativeSun, out HDAdditionalLightData nativeSunData)
	{
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_009e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_00be: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e1: Unknown result type (might be due to invalid IL or missing references)
		nativeSun = null;
		nativeSunData = null;
		try
		{
			Type type = AccessTools.TypeByName("VectorTimeOfDay");
			object obj = ((type == null) ? null : ReadReflectedMember(type, null, "singleton"));
			Component val = (Component)((obj is Component) ? obj : null);
			if (val != null && TryApplyForestTimeOfDay(val, targetScene, moddedOperationTimeHours, out nativeSun, out nativeSunData))
			{
				return 1;
			}
			foreach (Component item in Resources.FindObjectsOfTypeAll<Component>())
			{
				if ((Object)(object)item == (Object)null || !string.Equals(((object)item).GetType().Name, "VectorTimeOfDay", StringComparison.Ordinal) || (Object)(object)item.gameObject == (Object)null)
				{
					continue;
				}
				Scene scene = item.gameObject.scene;
				if (((Scene)(ref scene)).IsValid())
				{
					scene = item.gameObject.scene;
					if (!(((Scene)(ref scene)).handle != ((Scene)(ref targetScene)).handle) && item.gameObject.activeInHierarchy && TryApplyForestTimeOfDay(item, targetScene, moddedOperationTimeHours, out nativeSun, out nativeSunData))
					{
						return 1;
					}
				}
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("Forest time-of-day controller probe failed: " + ex.Message));
			}
		}
		return 0;
	}

	private static bool TryApplyForestTimeOfDay(Component controller, Scene targetScene, float timeOfDayHours, out Light nativeSun, out HDAdditionalLightData nativeSunData)
	{
		//IL_004c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_005b: Unknown result type (might be due to invalid IL or missing references)
		nativeSun = null;
		nativeSunData = null;
		if ((Object)(object)controller == (Object)null)
		{
			return false;
		}
		Type type = ((object)controller).GetType();
		object obj = ReadReflectedMember(type, controller, "SunLight");
		nativeSun = (Light)((obj is Light) ? obj : null);
		if (!((Object)(object)nativeSun == (Object)null) && !((Object)(object)((Component)nativeSun).gameObject == (Object)null))
		{
			Scene scene = ((Component)nativeSun).gameObject.scene;
			if (!(((Scene)(ref scene)).handle != ((Scene)(ref targetScene)).handle))
			{
				MethodInfo methodInfo = AccessTools.Method(type, "SetTimeOfDay", new Type[1] { typeof(float) }, (Type[])null);
				if (methodInfo == null)
				{
					nativeSun = null;
					return false;
				}
				methodInfo.Invoke(controller, new object[1] { timeOfDayHours });
				object obj2 = ReadReflectedMember(type, controller, "SunData");
				nativeSunData = (HDAdditionalLightData)((obj2 is HDAdditionalLightData) ? obj2 : null);
				if ((Object)(object)nativeSunData == (Object)null && (Object)(object)nativeSun != (Object)null)
				{
					nativeSunData = ((Component)nativeSun).GetComponent<HDAdditionalLightData>();
				}
				return true;
			}
		}
		nativeSun = null;
		return false;
	}

	private static bool TryFindOfficialStaticSun(Scene targetScene, out Light nativeSun, out HDAdditionalLightData nativeSunData, out string componentChain)
	{
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		//IL_006c: Invalid comparison between Unknown and I4
		nativeSun = null;
		nativeSunData = null;
		componentChain = string.Empty;
		if (!((Scene)(ref targetScene)).IsValid() || !((Scene)(ref targetScene)).isLoaded)
		{
			return false;
		}
		foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref targetScene)).GetRootGameObjects())
		{
			foreach (Light componentsInChild in item.GetComponentsInChildren<Light>(true))
			{
				if (!((Object)(object)componentsInChild == (Object)null) && !((Object)(object)((Component)componentsInChild).gameObject == (Object)null) && (int)componentsInChild.type == 1 && string.Equals(((Object)((Component)componentsInChild).gameObject).name, "Nice Sun", StringComparison.OrdinalIgnoreCase))
				{
					nativeSun = componentsInChild;
					nativeSunData = ((Component)componentsInChild).GetComponent<HDAdditionalLightData>();
					componentChain = DescribeNativeLightComponentChain(((Component)componentsInChild).gameObject);
					return true;
				}
			}
		}
		return false;
	}

	private static string DescribeNativeLightComponentChain(GameObject root)
	{
		if ((Object)(object)root == (Object)null)
		{
			return string.Empty;
		}
		List<string> list = new List<string>();
		foreach (Component component in root.GetComponents<Component>())
		{
			if (!((Object)(object)component == (Object)null))
			{
				string text = ((object)component).GetType().FullName ?? ((object)component).GetType().Name;
				if (!string.IsNullOrEmpty(text))
				{
					list.Add(text);
				}
			}
		}
		list.Sort(StringComparer.Ordinal);
		return string.Join("; ", list);
	}

	private bool IsAstarRefreshEnabled()
	{
		string environmentVariable = Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_REFRESH_ASTAR");
		if (string.Equals(environmentVariable, "1", StringComparison.OrdinalIgnoreCase) || string.Equals(environmentVariable, "true", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		return File.Exists(Path.Combine(ModDirectory, "experimental_refresh_astar.flag"));
	}

	private bool IsPveModeEnabled()
	{
		if (moddedOperationPending)
		{
			return moddedOperationPve;
		}
		string environmentVariable = Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_PVE");
		if (!string.Equals(environmentVariable, "1", StringComparison.OrdinalIgnoreCase) && !string.Equals(environmentVariable, "true", StringComparison.OrdinalIgnoreCase))
		{
			return File.Exists(Path.Combine(ModDirectory, "pve_mode.flag"));
		}
		return true;
	}

	private void RefreshAstarNavigation(Transform map)
	{
		//IL_009c: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ef: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0101: Unknown result type (might be due to invalid IL or missing references)
		//IL_0104: Unknown result type (might be due to invalid IL or missing references)
		//IL_0149: Unknown result type (might be due to invalid IL or missing references)
		//IL_0194: Unknown result type (might be due to invalid IL or missing references)
		//IL_019b: Expected O, but got Unknown
		//IL_01c6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e0: Unknown result type (might be due to invalid IL or missing references)
		if (!IsAstarRefreshEnabled())
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)"A* refresh disabled; set OPERATOR_UKRAINIAN_FOREST_REFRESH_ASTAR=1 only for the navigation experiment.");
			}
			return;
		}
		try
		{
			AstarPath.FindAstarPath();
			AstarPath active = AstarPath.active;
			if ((Object)(object)active == (Object)null)
			{
				ScheduleAstarRetry(map, "AstarPath.active is null");
				return;
			}
			if (active.graphs == null || ((Il2CppArrayBase<NavGraph>)(object)active.graphs).Length == 0)
			{
				ScheduleAstarRetry(map, "AstarPath.active has no graphs yet");
				return;
			}
			Il2CppArrayBase<Collider> componentsInChildren = ((Component)map).GetComponentsInChildren<Collider>(true);
			if (componentsInChildren.Length == 0)
			{
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogWarning((object)"A* refresh requested but the map has no colliders.");
				}
				return;
			}
			Bounds bounds = componentsInChildren[0].bounds;
			for (int i = 1; i < componentsInChildren.Length; i++)
			{
				((Bounds)(ref bounds)).Encapsulate(componentsInChildren[i].bounds);
			}
			((Bounds)(ref bounds)).Expand(2f);
			int num = ((active.graphs != null) ? ((Il2CppArrayBase<NavGraph>)(object)active.graphs).Length : 0);
			active.UpdateGraphs(bounds);
			active.FlushGraphUpdates();
			Vector3 position = map.position;
			bool flag = active.IsPointOnNavmesh(position);
			int num2 = 0;
			int num3 = 0;
			foreach (Transform componentsInChild in ((Component)map).GetComponentsInChildren<Transform>(true))
			{
				if (((Object)componentsInChild).name.Contains("_Spawn_", StringComparison.OrdinalIgnoreCase))
				{
					num2++;
					if (active.IsPointOnNavmesh(componentsInChild.position))
					{
						num3++;
					}
				}
			}
			pendingAstarMap = null;
			astarRetryFrames = 0;
			ManualLogSource val = log;
			if (val != null)
			{
				bool flag2 = default(bool);
				BepInExInfoLogInterpolatedStringHandler val2 = new BepInExInfoLogInterpolatedStringHandler(98, 6, ref flag2);
				if (flag2)
				{
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("A* refresh completed: graphs=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(num);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", boundsCenter=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<Vector3>(((Bounds)(ref bounds)).center);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", boundsSize=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<Vector3>(((Bounds)(ref bounds)).size);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", centerOnNavmesh=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<bool>(flag);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", spawnPointsOnGraph=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(num3);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("/");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(num2);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(".");
				}
				val.LogInfo(val2);
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)("A* refresh failed: " + ex.GetType().Name + ": " + ex.Message));
			}
		}
	}

	private void ScheduleAstarRetry(Transform map, string reason)
	{
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Expected O, but got Unknown
		pendingAstarMap = map;
		astarInitialDelayFrames = 0;
		astarRetryFrames = Math.Max(astarRetryFrames, 300);
		ManualLogSource val = log;
		if (val != null)
		{
			bool flag = default(bool);
			BepInExWarningLogInterpolatedStringHandler val2 = new BepInExWarningLogInterpolatedStringHandler(59, 2, ref flag);
			if (flag)
			{
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("A* refresh deferred: ");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<string>(reason);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("; retrying for up to ");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(astarRetryFrames);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(" rendered frames.");
			}
			val.LogWarning(val2);
		}
	}

	private void QueueAstarRefresh(Transform map)
	{
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Expected O, but got Unknown
		if (!IsAstarRefreshEnabled())
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)"A* refresh disabled; set OPERATOR_UKRAINIAN_FOREST_REFRESH_ASTAR=1 only for the navigation experiment.");
			}
			return;
		}
		pendingAstarMap = map;
		astarInitialDelayFrames = Math.Max(astarInitialDelayFrames, 180);
		astarRetryFrames = Math.Max(astarRetryFrames, 300);
		ManualLogSource val = log;
		if (val != null)
		{
			bool flag = default(bool);
			BepInExInfoLogInterpolatedStringHandler val2 = new BepInExInfoLogInterpolatedStringHandler(80, 1, ref flag);
			if (flag)
			{
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("A* refresh queued after ");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(astarInitialDelayFrames);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(" rendered frames so it cannot hold PVP scene activation.");
			}
			val.LogInfo(val2);
		}
	}

	private void ProcessPveMode()
	{
		if (!IsPveModeEnabled() || !pveSetupQueued || (Object)(object)mapRoot == (Object)null)
		{
			return;
		}
		if (!pveSetupAttempted)
		{
			if (Time.frameCount >= pveSetupNextFrame)
			{
				pveSetupAttempted = true;
				pveSpawnVerificationFrame = Time.frameCount + 180;
				ConfigureNativePveMode(mapRoot.transform);
			}
		}
		else
		{
			if (Time.frameCount < pveSpawnVerificationFrame)
			{
				return;
			}
			int num = ReadNativeEnemyCount();
			int num2 = Math.Max(1, Math.Min(10, pveEnemySpawnMarkers.Count));
			if (num >= num2)
			{
				pveEnemyCount = num;
				pveSetupQueued = false;
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogInfo((object)("Native forest PvE verified server-owned RaidManager AI count=" + num + ", expectedMinimum=" + num2 + "."));
				}
			}
			else if (!pveFallbackSpawnAttempted && num == 0)
			{
				pveFallbackSpawnAttempted = true;
				pveSpawnVerificationFrame = Time.frameCount + 180;
				if (PrepareNativeRaidManagerForForest(mapRoot.transform, requestSpawn: true, forceSpawnRequest: true))
				{
					ManualLogSource obj2 = log;
					if (obj2 != null)
					{
						obj2.LogWarning((object)("Forest PvE saw only " + num + " live AI after the first native window; reissued the shipped RaidManager respawn path once."));
					}
					return;
				}
				pveSetupQueued = false;
				ManualLogSource obj3 = log;
				if (obj3 != null)
				{
					obj3.LogError((object)"Forest PvE could not reissue the native RaidManager spawn path; no legacy WaveSurvival or BotSpawner component was created.");
				}
			}
			else if (num > 0)
			{
				pveEnemyCount = num;
				pveSetupQueued = false;
				ManualLogSource obj4 = log;
				if (obj4 != null)
				{
					obj4.LogError((object)("Forest PvE native population registered only " + num + " AI (expected at least " + num2 + "); refusing to duplicate a partially live server-owned population."));
				}
			}
			else
			{
				pveEnemyCount = num;
				pveSetupQueued = false;
				ManualLogSource obj5 = log;
				if (obj5 != null)
				{
					obj5.LogError((object)("Forest PvE RaidManager verification failed after one bounded retry: liveAI=" + num + ", expectedMinimum=" + num2 + "."));
				}
			}
		}
	}

	private void ConfigureNativePveMode(Transform map)
	{
		if ((Object)(object)map == (Object)null)
		{
			return;
		}
		if (!PrepareNativeRaidManagerForForest(map, requestSpawn: false))
		{
			pveSetupAttempted = false;
			pveSetupNextFrame = Time.frameCount + 60;
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)"Forest PvE has not yet bound the shipped RaidManager; retrying after its native singleton initializes.");
			}
			return;
		}
		ReleaseDeferredForestPveAllPlayersLoaded();
		int num = ReadNativeEnemyCount();
		if (num > 0)
		{
			if (!nativeRaidDonorCleanupRequested)
			{
				nativeRaidDonorCleanupRequested = true;
				if (!TryDestroyNativeDonorAi())
				{
					pveSetupQueued = false;
					ManualLogSource obj2 = log;
					if (obj2 != null)
					{
						obj2.LogError((object)("Forest PvE found " + num + " donor-scene AI but could not invoke GameManager's native cleanup; refusing to add a duplicate Forest population."));
					}
					return;
				}
				pveSetupAttempted = false;
				pveSetupNextFrame = Time.frameCount + 60;
				ManualLogSource obj3 = log;
				if (obj3 != null)
				{
					obj3.LogWarning((object)("Forest PvE removed a premature Georgia-space AI batch (count=" + num + ") and will release one grounded north-Forest batch after native unregister completes."));
				}
			}
			else
			{
				pveSetupQueued = false;
				ManualLogSource obj4 = log;
				if (obj4 != null)
				{
					obj4.LogError((object)("Forest PvE donor cleanup did not unregister all AI after the bounded wait; remaining=" + num + ". No duplicate population was spawned."));
				}
			}
		}
		else if (!PrepareNativeRaidManagerForForest(map, requestSpawn: true))
		{
			pveSetupAttempted = false;
			pveSetupNextFrame = Time.frameCount + 60;
			ManualLogSource obj5 = log;
			if (obj5 != null)
			{
				obj5.LogWarning((object)"Forest PvE configured native spawn points but the server respawn request was not ready; retrying.");
			}
		}
	}

	private bool TryDestroyNativeDonorAi()
	{
		try
		{
			Type type = ResolveGameManagerInteropType();
			object obj = ((type == null) ? null : ReadReflectedMember(type, null, "instance"));
			if (type == null || obj == null)
			{
				return false;
			}
			MethodInfo methodInfo = AccessTools.Method(type, "DebugDestroyAllAiNonCheat", Type.EmptyTypes, (Type[])null) ?? AccessTools.Method(type, "DebugDestroyAllAi", Type.EmptyTypes, (Type[])null);
			if (methodInfo == null)
			{
				return false;
			}
			methodInfo.Invoke(obj, null);
			return true;
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogError((object)("Forest PvE native donor cleanup failed: " + ex.GetType().Name + ": " + ex.Message));
			}
			return false;
		}
	}

	private bool PrepareNativeRaidManagerForForest(Transform map, bool requestSpawn, bool forceSpawnRequest = false)
	{
		if ((Object)(object)map == (Object)null || !forestGameplayReady || !IsPveModeEnabled() || !ShouldUseForestForCurrentOperation())
		{
			return false;
		}
		Type type = ResolveLoadedTypeByExactName("RaidManager");
		object obj = ((type == null) ? null : ReadReflectedMember(type, null, "singleton"));
		if (type == null || obj == null)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)"Forest PvE is waiting for the Georgia RaidManager singleton.");
			}
			return false;
		}
		if (!nativeRaidPveConfigured)
		{
			BuildPveEnemySpawnMarkers(map, type, obj);
			if (pveEnemySpawnMarkers.Count == 0)
			{
				ManualLogSource obj3 = log;
				if (obj3 != null)
				{
					obj3.LogError((object)"Forest PvE found RaidManager but no authored botSpawnPoints/BotSpawnDetails objects to transfer.");
				}
				return false;
			}
			int val = new Random(0x5F3759DF ^ ((Object)map).GetInstanceID()).Next(10, 16);
			pveEnemyCount = Math.Min(val, pveEnemySpawnMarkers.Count);
			ConfigureOperationsManagerForPve();
			Type type2 = ResolveGameManagerInteropType();
			object obj4 = ((type2 == null) ? null : ReadReflectedMember(type2, null, "instance"));
			if (obj4 == null)
			{
				ManualLogSource obj5 = log;
				if (obj5 != null)
				{
					obj5.LogWarning((object)"Forest PvE is waiting for GameManager.instance before configuring bot counts.");
				}
				return false;
			}
			List<object> donorPoints = ReadReflectedListItems(ReadReflectedMember(type, obj, "hvtSpawnPoints"));
			int num = RepositionNativeRaidSpawnObjects(map, donorPoints, hvt: true);
			TryWriteReflectedMember(type2, obj4, "botAmount", pveEnemyCount);
			TryWriteReflectedMember(type2, obj4, "botHVTAmount", (num > 0) ? 1 : 0);
			TryWriteReflectedMember(type2, obj4, "RandomSpawns", true);
			TryWriteReflectedMember(type, obj, "spawnVehicleAI", false);
			TryWriteReflectedMember(type, obj, "hasIEDs", false);
			TryWriteReflectedMember(type, obj, "hasReinforcements", false);
			TryWriteReflectedMember(type, obj, "timedBackup", false);
			nativeRaidPveConfigured = true;
			ManualLogSource obj6 = log;
			if (obj6 != null)
			{
				obj6.LogInfo((object)("Forest PvE transferred Georgia RaidManager authored spawn objects: standard=" + pveEnemySpawnMarkers.Count + ", hvt=" + num + ", requestedStandardAI=" + pveEnemyCount + "."));
			}
		}
		if (!requestSpawn)
		{
			return true;
		}
		if (nativeRaidPveSpawnRequested && !forceSpawnRequest)
		{
			return true;
		}
		return RequestNativeRaidManagerSpawn(type, obj);
	}

	private bool RequestNativeRaidManagerSpawn(Type raidType, object raid)
	{
		if (raidType == null || raid == null)
		{
			return false;
		}
		object obj = ReadReflectedMember(raid.GetType(), raid, "isServer");
		if (obj is bool && !(bool)obj)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)"Forest PvE refused to spawn AI from a non-server RaidManager instance.");
			}
			return false;
		}
		try
		{
			MethodInfo methodInfo = AccessTools.Method(raidType, "ServerSpawnAI", new Type[1] { typeof(bool) }, (Type[])null);
			if (methodInfo == null)
			{
				return false;
			}
			Type type = ResolveGameManagerInteropType();
			object obj3 = ((type == null) ? null : ReadReflectedMember(type, null, "instance"));
			object obj4 = ((obj3 == null) ? ((object)0) : ReadReflectedMember(type, obj3, "botHVTAmount"));
			nativeRaidForestSpawnInvocation = true;
			methodInfo.Invoke(raid, new object[1] { false });
			if (obj4 is int num && num > 0)
			{
				AccessTools.Method(raidType, "ServerSpawnHVTs", Type.EmptyTypes, (Type[])null)?.Invoke(raid, null);
			}
			nativeRaidPveSpawnRequested = true;
			ManualLogSource obj5 = log;
			if (obj5 != null)
			{
				obj5.LogInfo((object)("Forest PvE released exactly one shipped server-owned RaidManager population batch; standardTarget=" + pveEnemyCount + ", hvtTarget=" + obj4?.ToString() + "."));
			}
			return true;
		}
		catch (Exception ex)
		{
			ManualLogSource obj6 = log;
			if (obj6 != null)
			{
				obj6.LogError((object)("Forest PvE RaidManager spawn request failed: " + ex.GetType().Name + ": " + ex.Message));
			}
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
			Type type = AccessTools.TypeByName("OperationsManager");
			object obj = ((type == null) ? null : ReadReflectedMember(type, null, "singleton"));
			if (type == null || obj == null)
			{
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogWarning((object)"Native forest PvE could not resolve OperationsManager.singleton; RaidManager setup will be retried without changing a vanilla operation.");
				}
				return;
			}
			Type type2 = AccessTools.TypeByName("OperationsManager+GameMode");
			object obj3 = null;
			if (type2 != null && type2.IsEnum)
			{
				obj3 = Enum.Parse(type2, "StandardPVE", ignoreCase: true);
			}
			if (obj3 != null)
			{
				TryWriteReflectedMember(type, obj, "CurrentGameMode", obj3);
				TryWriteReflectedMember(type, obj, "NetworkCurrentGameMode", obj3);
			}
			TryWriteReflectedMember(type, obj, "IsPVP", false);
			TryWriteReflectedMember(type, obj, "HVTSpawnIsRandom", true);
			AccessTools.Method(type, "AssignTeamsPVE", Type.EmptyTypes, (Type[])null)?.Invoke(obj, null);
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogInfo((object)"Native forest PvE set OperationsManager to StandardPVE and assigned all joined operators to the PvE team.");
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj5 = log;
			if (obj5 != null)
			{
				obj5.LogWarning((object)("Native forest PvE OperationsManager setup failed: " + ex.GetType().Name + ": " + ex.Message));
			}
		}
	}

	private void BuildPveEnemySpawnMarkers(Transform map, Type raidType, object raid)
	{
		pveEnemySpawnMarkers.Clear();
		if (!((Object)(object)map == (Object)null) && !(raidType == null) && raid != null)
		{
			List<object> donorPoints = ReadReflectedListItems(ReadReflectedMember(raidType, raid, "botSpawnPoints"));
			RepositionNativeRaidSpawnObjects(map, donorPoints, hvt: false);
		}
	}

	private int RepositionNativeRaidSpawnObjects(Transform map, List<object> donorPoints, bool hvt)
	{
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_0059: Unknown result type (might be due to invalid IL or missing references)
		//IL_006a: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0087: Unknown result type (might be due to invalid IL or missing references)
		//IL_008c: Unknown result type (might be due to invalid IL or missing references)
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_0145: Unknown result type (might be due to invalid IL or missing references)
		//IL_0174: Unknown result type (might be due to invalid IL or missing references)
		//IL_0186: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c9: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)map == (Object)null || donorPoints == null || donorPoints.Count == 0)
		{
			return 0;
		}
		Vector2[] array = (Vector2[])(object)new Vector2[4]
		{
			new Vector2(-31f, 107f),
			new Vector2(-18f, 123f),
			new Vector2(18f, 123f),
			new Vector2(31f, 107f)
		};
		Vector2[] array2 = (Vector2[])(object)new Vector2[2]
		{
			new Vector2(-28f, 125f),
			new Vector2(28f, 125f)
		};
		Random random = new Random(hvt ? 1243070191 : 1908473838);
		int num = 0;
		for (int i = 0; i < donorPoints.Count; i++)
		{
			GameObject val = ExtractGameObject(donorPoints[i]);
			if (!((Object)(object)val == (Object)null))
			{
				Vector2[] array3 = (hvt ? array2 : array);
				Vector2 val2 = array3[i % array3.Length];
				int val3 = i / array3.Length;
				float num2 = (float)(random.NextDouble() * Math.PI * 2.0);
				float num3 = 1.5f + (float)Math.Min(val3, 5) * 1.15f + (float)random.NextDouble() * 1.25f;
				float num4 = val2.x + Mathf.Cos(num2) * num3;
				float num5 = val2.y + Mathf.Sin(num2) * num3;
				val.transform.position = new Vector3(num4, map.position.y + 40f, num5);
				val.transform.rotation = Quaternion.Euler(0f, (float)i * 137f % 360f, 0f);
				val.transform.position = GetGroundedSpawnPosition(map, val.transform);
				val.SetActive(true);
				if (!hvt)
				{
					pveEnemySpawnMarkers.Add(val.transform);
				}
				num++;
			}
		}
		Physics.SyncTransforms();
		return num;
	}

	private int ReadNativeEnemyCount()
	{
		try
		{
			Type type = ResolveGameManagerInteropType();
			object obj = ((type == null) ? null : ReadReflectedMember(type, null, "instance"));
			object obj2 = ((obj == null) ? null : ReadReflectedMember(type, obj, "allAI"));
			if (obj2 == null)
			{
				return 0;
			}
			return (ReadReflectedMember(obj2.GetType(), obj2, "Count") is int num) ? num : 0;
		}
		catch
		{
			return 0;
		}
	}

	private void OnFrameRendering()
	{
		if (HasAlreadyProcessedUnityFrame(ref lastFrameRenderingFrame))
		{
			return;
		}
		ObserveActiveScene();
		ObserveOperationPrefabPrefetch();
		ProcessForestPrefabPrefetch();
		ProcessQueuedMapApply();
		ProcessPreMapSpawnSafety();
		PollMapLoad();
		TryLoadPrivateForceScene();
		if ((Object)(object)mapRoot != (Object)null)
		{
			PositionPrivateOverviewCamera(mapRoot);
			ProcessSpawnSafetyRepair();
			ProcessPveMode();
			if (privateGroundReviewFrames > 0 && --privateGroundReviewFrames == 0)
			{
				CapturePrivateGroundReviewCamera();
			}
			if (directNativeMaterialLightingSettleFrames > 0 && --directNativeMaterialLightingSettleFrames == 0)
			{
				CapturePrivateReviewCameraNow();
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogInfo((object)"Native material source lighting settle complete; captured the restored PVP HDRP review.");
				}
			}
			ProcessDirectNativeMaterialRebind();
			ProcessNativeForestLoad();
			BuildNativeFoliageBatch();
			ProcessFoliageContractAudit();
			ProcessForestTerrainSurfaceAudit();
		}
		if ((Object)(object)pendingAstarMap == (Object)null || astarRetryFrames <= 0)
		{
			return;
		}
		if (astarInitialDelayFrames > 0)
		{
			astarInitialDelayFrames--;
			return;
		}
		astarRetryFrames--;
		if (astarRetryFrames == 0)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)"A* refresh retry window expired; map is playable only for modes that do not require bot navigation.");
			}
			pendingAstarMap = null;
		}
		else if ((Object)(object)AstarPath.active != (Object)null && AstarPath.active.graphs != null && ((Il2CppArrayBase<NavGraph>)(object)AstarPath.active.graphs).Length > 0)
		{
			RefreshAstarNavigation(pendingAstarMap);
		}
	}

	private void RequestPrivateProbeScreenshot()
	{
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Expected O, but got Unknown
		if (!string.Equals(Environment.GetEnvironmentVariable("OPERATOR_UKRAINIAN_FOREST_OFFSCREEN_CAPTURE"), "1", StringComparison.OrdinalIgnoreCase) || forcedSceneIndex < 0 || (Object)(object)privateProbeCamera == (Object)null)
		{
			return;
		}
		try
		{
			privateProbeRenderTarget = new RenderTexture(1280, 720, 24, (RenderTextureFormat)0)
			{
				name = "MOD_PrivateForestProbeCapture"
			};
			privateProbeRenderTarget.Create();
			privateProbeCamera.targetTexture = privateProbeRenderTarget;
			privateProbeRenderCapturePending = true;
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)"Private in-engine forest probe off-screen capture armed.");
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("Private in-engine forest off-screen capture setup failed: " + ex.Message));
			}
		}
	}

	private void CapturePrivateReviewCameraNow()
	{
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Expected O, but got Unknown
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Expected O, but got Unknown
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		if (forcedSceneIndex < 0 || (Object)(object)privateReviewCamera == (Object)null)
		{
			return;
		}
		RenderTexture val = null;
		Texture2D val2 = null;
		RenderTexture targetTexture = privateReviewCamera.targetTexture;
		RenderTexture active = RenderTexture.active;
		try
		{
			val = new RenderTexture(1280, 720, 24, (RenderTextureFormat)0)
			{
				name = "MOD_PrivateForestReviewCapture"
			};
			val.Create();
			privateReviewCamera.targetTexture = val;
			privateReviewCamera.Render();
			RenderTexture.active = val;
			val2 = new Texture2D(((Texture)val).width, ((Texture)val).height, (TextureFormat)3, false);
			val2.ReadPixels(new Rect(0f, 0f, (float)((Texture)val).width, (float)((Texture)val).height), 0, 0);
			val2.Apply();
			string text = Path.Combine(ModDirectory, IsPrivateTreeCloseupReviewEnabled() ? "private_tree_review.png" : "private_forest_review.png");
			File.WriteAllBytes(text, Il2CppArrayBase<byte>.op_Implicit((Il2CppArrayBase<byte>)(object)ImageConversion.EncodeToPNG(val2)));
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Private HDRP forest review camera screenshot saved: " + text));
			}
			Object.Destroy((Object)(object)val2);
			val2 = null;
			privateGroundReviewFrames = 30;
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogInfo((object)"Private HDRP ground review scheduled after 30 settled render frames.");
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)("Private HDRP forest review camera capture failed: " + ex.Message));
			}
		}
		finally
		{
			RenderTexture.active = active;
			if ((Object)(object)privateReviewCamera != (Object)null)
			{
				privateReviewCamera.targetTexture = targetTexture;
			}
			if ((Object)(object)val2 != (Object)null)
			{
				Object.Destroy((Object)(object)val2);
			}
			if ((Object)(object)val != (Object)null)
			{
				Object.Destroy((Object)(object)val);
			}
		}
	}

	private void CapturePrivateGroundReviewCamera()
	{
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Expected O, but got Unknown
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Expected O, but got Unknown
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		if (forcedSceneIndex < 0 || (Object)(object)privateReviewCamera == (Object)null)
		{
			return;
		}
		RenderTexture val = null;
		Texture2D val2 = null;
		RenderTexture targetTexture = privateReviewCamera.targetTexture;
		RenderTexture active = RenderTexture.active;
		try
		{
			val = new RenderTexture(1280, 720, 24, (RenderTextureFormat)0)
			{
				name = "MOD_PrivateForestGroundReviewCapture"
			};
			val.Create();
			privateReviewCamera.targetTexture = val;
			privateReviewCamera.Render();
			RenderTexture.active = val;
			val2 = new Texture2D(((Texture)val).width, ((Texture)val).height, (TextureFormat)3, false);
			val2.ReadPixels(new Rect(0f, 0f, (float)((Texture)val).width, (float)((Texture)val).height), 0, 0);
			val2.Apply();
			string text = Path.Combine(ModDirectory, IsPrivateTreeCloseupReviewEnabled() ? "private_tree_settled_review.png" : "private_forest_ground_review.png");
			File.WriteAllBytes(text, Il2CppArrayBase<byte>.op_Implicit((Il2CppArrayBase<byte>)(object)ImageConversion.EncodeToPNG(val2)));
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Private HDRP forest settled ground-review screenshot saved: " + text));
			}
			CapturePrivateBoulderMultiAngleReview();
			CapturePrivateSandbagGroundReview();
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("Private HDRP forest settled ground-review capture failed: " + ex.Message));
			}
		}
		finally
		{
			privateGroundReviewFrames = -1;
			RenderTexture.active = active;
			if ((Object)(object)privateReviewCamera != (Object)null)
			{
				privateReviewCamera.targetTexture = targetTexture;
			}
			if ((Object)(object)val2 != (Object)null)
			{
				Object.Destroy((Object)(object)val2);
			}
			if ((Object)(object)val != (Object)null)
			{
				Object.Destroy((Object)(object)val);
			}
		}
	}

	private unsafe void CapturePrivateBoulderMultiAngleReview()
	{
		//IL_0526: Unknown result type (might be due to invalid IL or missing references)
		//IL_0537: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_011b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0120: Unknown result type (might be due to invalid IL or missing references)
		//IL_0205: Unknown result type (might be due to invalid IL or missing references)
		//IL_0211: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0272: Unknown result type (might be due to invalid IL or missing references)
		//IL_0277: Unknown result type (might be due to invalid IL or missing references)
		//IL_027b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0280: Unknown result type (might be due to invalid IL or missing references)
		//IL_0285: Unknown result type (might be due to invalid IL or missing references)
		//IL_028b: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_02e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_02fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0319: Unknown result type (might be due to invalid IL or missing references)
		//IL_031e: Unknown result type (might be due to invalid IL or missing references)
		//IL_032b: Expected O, but got Unknown
		//IL_0362: Unknown result type (might be due to invalid IL or missing references)
		//IL_0369: Expected O, but got Unknown
		//IL_0385: Unknown result type (might be due to invalid IL or missing references)
		if (privateBoulderViewsCaptured || forcedSceneIndex < 0 || (Object)(object)privateReviewCamera == (Object)null || (Object)(object)mapRoot == (Object)null || !IsPrivateBoulderViewsEnabled())
		{
			return;
		}
		List<Renderer> list = new List<Renderer>();
		foreach (Renderer componentsInChild in mapRoot.GetComponentsInChildren<Renderer>(true))
		{
			if ((Object)(object)componentsInChild != (Object)null && ((Object)((Component)componentsInChild).gameObject).name.StartsWith("NATIVE_BOULDER_", StringComparison.OrdinalIgnoreCase))
			{
				list.Add(componentsInChild);
			}
		}
		if (list.Count == 0)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)"Boulder multi-angle QA requested, but no direct boulder renderers were found.");
			}
			return;
		}
		privateBoulderViewsCaptured = true;
		Vector3 position = ((Component)privateReviewCamera).transform.position;
		Quaternion rotation = ((Component)privateReviewCamera).transform.rotation;
		RenderTexture targetTexture = privateReviewCamera.targetTexture;
		int cullingMask = privateReviewCamera.cullingMask;
		RenderTexture active = RenderTexture.active;
		int num = 0;
		try
		{
			Vector3 val3 = default(Vector3);
			for (int i = 0; i < Math.Min(3, list.Count); i++)
			{
				Renderer val = list[i];
				Bounds bounds = val.bounds;
				int layer = ((Component)val).gameObject.layer;
				((Component)val).gameObject.layer = 29;
				privateReviewCamera.cullingMask = 536870912;
				Material sharedMaterial = val.sharedMaterial;
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					string[] obj3 = new string[8]
					{
						"Boulder QA isolated target=",
						((Object)((Component)val).gameObject).name,
						", material=",
						((Object)(object)sharedMaterial == (Object)null) ? "<null>" : ((Object)sharedMaterial).name,
						", shader=",
						((Object)(object)sharedMaterial == (Object)null || (Object)(object)sharedMaterial.shader == (Object)null) ? "<null>" : ((Object)sharedMaterial.shader).name,
						", bounds=",
						null
					};
					Bounds val2 = bounds;
					obj3[7] = ((object)(*(Bounds*)(&val2))/*cast due to constrained. prefix*/).ToString();
					obj2.LogInfo((object)string.Concat(obj3));
				}
				float num2 = Mathf.Clamp(Mathf.Max(((Bounds)(ref bounds)).extents.x, ((Bounds)(ref bounds)).extents.z) * 3.8f, 3f, 15f);
				try
				{
					for (int j = 0; j < 3; j++)
					{
						float num3 = ((float)j * 120f + 25f) * ((float)Math.PI / 180f);
						((Vector3)(ref val3))._002Ector(Mathf.Sin(num3), 0f, Mathf.Cos(num3));
						Vector3 position2 = ((Bounds)(ref bounds)).center + val3 * num2;
						position2.y = ((Bounds)(ref bounds)).center.y + Mathf.Clamp(num2 * 0.42f, 1.2f, 5.5f);
						((Component)privateReviewCamera).transform.position = position2;
						((Component)privateReviewCamera).transform.LookAt(((Bounds)(ref bounds)).center + Vector3.up * Mathf.Max(0.35f, ((Bounds)(ref bounds)).extents.y * 0.15f));
						RenderTexture val4 = null;
						Texture2D val5 = null;
						try
						{
							val4 = new RenderTexture(960, 720, 24, (RenderTextureFormat)0)
							{
								name = "MOD_PrivateBoulderMultiAngleCapture"
							};
							val4.Create();
							privateReviewCamera.targetTexture = val4;
							privateReviewCamera.Render();
							RenderTexture.active = val4;
							val5 = new Texture2D(((Texture)val4).width, ((Texture)val4).height, (TextureFormat)3, false);
							val5.ReadPixels(new Rect(0f, 0f, (float)((Texture)val4).width, (float)((Texture)val4).height), 0, 0);
							val5.Apply();
							string path = "private_boulder_" + i.ToString("00") + "_view_" + j.ToString("00") + ".png";
							File.WriteAllBytes(Path.Combine(ModDirectory, path), Il2CppArrayBase<byte>.op_Implicit((Il2CppArrayBase<byte>)(object)ImageConversion.EncodeToPNG(val5)));
							num++;
						}
						finally
						{
							RenderTexture.active = active;
							privateReviewCamera.targetTexture = targetTexture;
							if ((Object)(object)val5 != (Object)null)
							{
								Object.Destroy((Object)(object)val5);
							}
							if ((Object)(object)val4 != (Object)null)
							{
								Object.Destroy((Object)(object)val4);
							}
						}
					}
				}
				finally
				{
					((Component)val).gameObject.layer = layer;
					privateReviewCamera.cullingMask = cullingMask;
				}
			}
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogInfo((object)("Boulder multi-angle QA saved " + num + " captures for " + Math.Min(3, list.Count) + " complete LOD0 boulder variants."));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj5 = log;
			if (obj5 != null)
			{
				obj5.LogWarning((object)("Boulder multi-angle QA capture failed: " + ex.Message));
			}
		}
		finally
		{
			RenderTexture.active = active;
			if ((Object)(object)privateReviewCamera != (Object)null)
			{
				privateReviewCamera.targetTexture = targetTexture;
				((Component)privateReviewCamera).transform.position = position;
				((Component)privateReviewCamera).transform.rotation = rotation;
				privateReviewCamera.cullingMask = cullingMask;
			}
		}
	}

	private void CapturePrivateSandbagGroundReview()
	{
		//IL_0406: Unknown result type (might be due to invalid IL or missing references)
		//IL_0417: Unknown result type (might be due to invalid IL or missing references)
		//IL_0134: Unknown result type (might be due to invalid IL or missing references)
		//IL_0139: Unknown result type (might be due to invalid IL or missing references)
		//IL_0145: Unknown result type (might be due to invalid IL or missing references)
		//IL_014a: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0201: Unknown result type (might be due to invalid IL or missing references)
		//IL_0206: Unknown result type (might be due to invalid IL or missing references)
		//IL_020b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0218: Unknown result type (might be due to invalid IL or missing references)
		//IL_022c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0231: Unknown result type (might be due to invalid IL or missing references)
		//IL_023b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0240: Unknown result type (might be due to invalid IL or missing references)
		//IL_025d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0262: Unknown result type (might be due to invalid IL or missing references)
		//IL_026f: Expected O, but got Unknown
		//IL_02a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ad: Expected O, but got Unknown
		//IL_02c9: Unknown result type (might be due to invalid IL or missing references)
		if (privateSandbagGroundViewsCaptured || forcedSceneIndex < 0 || (Object)(object)privateReviewCamera == (Object)null || (Object)(object)mapRoot == (Object)null || !IsPrivateSandbagGroundViewsEnabled())
		{
			return;
		}
		List<Renderer> list = new List<Renderer>();
		foreach (Renderer componentsInChild in mapRoot.GetComponentsInChildren<Renderer>(true))
		{
			if ((Object)(object)componentsInChild != (Object)null && ((Object)((Component)componentsInChild).gameObject).name.StartsWith("NATIVE_SANDBAG_", StringComparison.OrdinalIgnoreCase))
			{
				list.Add(componentsInChild);
			}
		}
		Transform val = mapRoot.transform.Find("NATIVE_Ground_HillyTerrain");
		Renderer val2 = (((Object)(object)val == (Object)null) ? null : ((Component)val).GetComponentInChildren<Renderer>(true));
		if (list.Count == 0 || (Object)(object)val2 == (Object)null)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)("Sandbag ground QA requested, but required renderer was missing. sandbags=" + list.Count + ", ground=" + (((Object)(object)val2 == (Object)null) ? "<null>" : ((Object)((Component)val2).gameObject).name)));
			}
			return;
		}
		privateSandbagGroundViewsCaptured = true;
		Vector3 position = ((Component)privateReviewCamera).transform.position;
		Quaternion rotation = ((Component)privateReviewCamera).transform.rotation;
		RenderTexture targetTexture = privateReviewCamera.targetTexture;
		int cullingMask = privateReviewCamera.cullingMask;
		RenderTexture active = RenderTexture.active;
		int layer = ((Component)val2).gameObject.layer;
		int num = 0;
		try
		{
			((Component)val2).gameObject.layer = 29;
			privateReviewCamera.cullingMask = 536870912;
			for (int i = 0; i < list.Count; i++)
			{
				Renderer val3 = list[i];
				int layer2 = ((Component)val3).gameObject.layer;
				((Component)val3).gameObject.layer = 29;
				try
				{
					Bounds bounds = val3.bounds;
					Vector3 forward = ((Component)val3).transform.forward;
					Vector3 position2 = ((Bounds)(ref bounds)).center + forward * 5.2f + Vector3.up * 1.8f;
					((Component)privateReviewCamera).transform.position = position2;
					((Component)privateReviewCamera).transform.LookAt(((Bounds)(ref bounds)).center + Vector3.up * 0.32f);
					RenderTexture val4 = null;
					Texture2D val5 = null;
					try
					{
						val4 = new RenderTexture(960, 720, 24, (RenderTextureFormat)0)
						{
							name = "MOD_PrivateSandbagGroundCapture"
						};
						val4.Create();
						privateReviewCamera.targetTexture = val4;
						privateReviewCamera.Render();
						RenderTexture.active = val4;
						val5 = new Texture2D(((Texture)val4).width, ((Texture)val4).height, (TextureFormat)3, false);
						val5.ReadPixels(new Rect(0f, 0f, (float)((Texture)val4).width, (float)((Texture)val4).height), 0, 0);
						val5.Apply();
						string path = "private_sandbag_" + i.ToString("00") + "_ground.png";
						File.WriteAllBytes(Path.Combine(ModDirectory, path), Il2CppArrayBase<byte>.op_Implicit((Il2CppArrayBase<byte>)(object)ImageConversion.EncodeToPNG(val5)));
						num++;
					}
					finally
					{
						RenderTexture.active = active;
						privateReviewCamera.targetTexture = targetTexture;
						if ((Object)(object)val5 != (Object)null)
						{
							Object.Destroy((Object)(object)val5);
						}
						if ((Object)(object)val4 != (Object)null)
						{
							Object.Destroy((Object)(object)val4);
						}
					}
				}
				finally
				{
					((Component)val3).gameObject.layer = layer2;
				}
			}
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogInfo((object)("Sandbag ground QA saved " + num + " close-range terrain-contact captures."));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)("Sandbag ground QA capture failed: " + ex.Message));
			}
		}
		finally
		{
			RenderTexture.active = active;
			((Component)val2).gameObject.layer = layer;
			if ((Object)(object)privateReviewCamera != (Object)null)
			{
				privateReviewCamera.targetTexture = targetTexture;
				((Component)privateReviewCamera).transform.position = position;
				((Component)privateReviewCamera).transform.rotation = rotation;
				privateReviewCamera.cullingMask = cullingMask;
			}
		}
	}

	private void OnEndFrameRendering()
	{
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_004f: Expected O, but got Unknown
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		if (!privateProbeRenderCapturePending || (Object)(object)privateProbeRenderTarget == (Object)null)
		{
			return;
		}
		privateProbeRenderCapturePending = false;
		Texture2D val = null;
		RenderTexture active = RenderTexture.active;
		try
		{
			RenderTexture.active = privateProbeRenderTarget;
			val = new Texture2D(((Texture)privateProbeRenderTarget).width, ((Texture)privateProbeRenderTarget).height, (TextureFormat)3, false);
			val.ReadPixels(new Rect(0f, 0f, (float)((Texture)privateProbeRenderTarget).width, (float)((Texture)privateProbeRenderTarget).height), 0, 0);
			val.Apply();
			string text = Path.Combine(ModDirectory, "private_forest_probe.png");
			File.WriteAllBytes(text, Il2CppArrayBase<byte>.op_Implicit((Il2CppArrayBase<byte>)(object)ImageConversion.EncodeToPNG(val)));
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Private in-engine forest probe screenshot saved: " + text));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogWarning((object)("Private in-engine forest off-screen capture failed: " + ex.Message));
			}
		}
		finally
		{
			RenderTexture.active = active;
			if ((Object)(object)privateProbeCamera != (Object)null)
			{
				privateProbeCamera.targetTexture = null;
			}
			if ((Object)(object)val != (Object)null)
			{
				Object.Destroy((Object)(object)val);
			}
			if ((Object)(object)privateProbeRenderTarget != (Object)null)
			{
				Object.Destroy((Object)(object)privateProbeRenderTarget);
			}
			privateProbeRenderTarget = null;
		}
	}

	private void ProcessModdedCerberusUi()
	{
		//IL_008f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0094: Unknown result type (might be due to invalid IL or missing references)
		//IL_0103: Unknown result type (might be due to invalid IL or missing references)
		//IL_010a: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)mapRoot != (Object)null || Time.frameCount < moddedUiNextProbeFrame)
		{
			return;
		}
		moddedUiNextProbeFrame = Time.frameCount + 120;
		Type type = ResolveMissionLaptopType();
		if (type == null)
		{
			LogModdedUiProbeDiagnostic("MissionLaptop type was not found in the loaded interop assemblies.", warning: true);
			return;
		}
		List<Component> list = FindMissionLaptopComponents(type);
		HashSet<int> hashSet = new HashSet<int>();
		foreach (Component item in list)
		{
			if ((Object)(object)item == (Object)null || (Object)(object)item.gameObject == (Object)null)
			{
				continue;
			}
			Scene scene = item.gameObject.scene;
			if (((Scene)(ref scene)).IsValid() && ((Scene)(ref scene)).isLoaded)
			{
				int instanceID = ((Object)item).GetInstanceID();
				hashSet.Add(instanceID);
				moddedUiStates.TryGetValue(instanceID, out var value);
				LogModdedCerberusCandidate(item, value);
				Transform val = ResolveModdedCerberusContentParent(item);
				if ((value == null || !((Object)(object)value.LaptopObject == (Object)(object)item.gameObject) || !(SceneHandle.op_Implicit(value.SceneHandle) == ((Scene)(ref scene)).handle) || !((Object)(object)value.Root != (Object)null) || !((Object)(object)value.ContentParent == (Object)(object)val) || !((Object)(object)value.Root.transform.parent == (Object)(object)val)) && value != null)
				{
					DestroyModdedCerberusUiState(value, "owner or hierarchy changed");
					moddedUiStates.Remove(instanceID);
					value = null;
				}
				if (value == null && (Object)(object)val != (Object)null)
				{
					BuildModdedCerberusUi(item, val);
				}
			}
		}
		foreach (int item2 in new List<int>(moddedUiStates.Keys))
		{
			if (!hashSet.Contains(item2))
			{
				DestroyModdedCerberusUiState(moddedUiStates[item2], "MissionLaptop no longer loaded");
				moddedUiStates.Remove(item2);
				moddedUiCandidateDiagnostics.Remove(item2);
			}
		}
		LogModdedUiProbeDiagnostic("MissionLaptop probe type=" + (type.FullName ?? type.Name) + ", matchingComponents=" + list.Count + ", attachedPages=" + moddedUiStates.Count + ".", moddedUiStates.Count == 0);
	}

	private static Transform ResolveModdedCerberusContentParent(Component laptop)
	{
		if ((Object)(object)laptop == (Object)null || (Object)(object)laptop.gameObject == (Object)null)
		{
			return null;
		}
		Type type = ((object)laptop).GetType();
		object obj = ReadReflectedMember(type, laptop, "ActiveOperationsTab");
		GameObject val = (GameObject)((obj is GameObject) ? obj : null);
		if ((Object)(object)val != (Object)null && (Object)(object)val.transform.parent != (Object)null)
		{
			return val.transform.parent;
		}
		GameObject val2 = ExtractGameObject(ReadReflectedMember(type, laptop, "osCanvas"));
		if ((Object)(object)val2 != (Object)null)
		{
			return val2.transform;
		}
		GameObject val3 = ExtractGameObject(ReadReflectedMember(type, laptop, "CerebusWindow"));
		if (!((Object)(object)val3 == (Object)null))
		{
			return val3.transform;
		}
		return laptop.gameObject.transform;
	}

	private static List<Component> FindMissionLaptopComponents(Type laptopType)
	{
		List<Component> list = new List<Component>(4);
		if (laptopType == null)
		{
			return list;
		}
		try
		{
			MethodInfo methodInfo = null;
			MethodInfo[] methods = typeof(Resources).GetMethods(BindingFlags.Static | BindingFlags.Public);
			foreach (MethodInfo methodInfo2 in methods)
			{
				if (methodInfo2.Name == "FindObjectsOfTypeAll" && methodInfo2.IsGenericMethodDefinition && methodInfo2.GetGenericArguments().Length == 1 && methodInfo2.GetParameters().Length == 0)
				{
					methodInfo = methodInfo2;
					break;
				}
			}
			if (methodInfo == null)
			{
				return list;
			}
			if (!(methodInfo.MakeGenericMethod(laptopType).Invoke(null, null) is IEnumerable enumerable))
			{
				return list;
			}
			foreach (object item in enumerable)
			{
				Component val = (Component)((item is Component) ? item : null);
				if (val != null && !list.Contains(val))
				{
					list.Add(val);
					continue;
				}
				Component existingComponentByManagedType = GetExistingComponentByManagedType(ExtractGameObject(item), laptopType);
				if ((Object)(object)existingComponentByManagedType != (Object)null && !list.Contains(existingComponentByManagedType))
				{
					list.Add(existingComponentByManagedType);
				}
			}
		}
		catch
		{
		}
		return list;
	}

	private static Component GetExistingComponentByManagedType(GameObject gameObject, Type componentType)
	{
		if ((Object)(object)gameObject == (Object)null || componentType == null)
		{
			return null;
		}
		MethodInfo methodInfo = null;
		MethodInfo[] methods = typeof(GameObject).GetMethods(BindingFlags.Instance | BindingFlags.Public);
		foreach (MethodInfo methodInfo2 in methods)
		{
			if (methodInfo2.Name == "GetComponent" && methodInfo2.IsGenericMethodDefinition && methodInfo2.GetGenericArguments().Length == 1 && methodInfo2.GetParameters().Length == 0)
			{
				methodInfo = methodInfo2;
				break;
			}
		}
		object? obj = methodInfo?.MakeGenericMethod(componentType).Invoke(gameObject, null);
		return (Component)((obj is Component) ? obj : null);
	}

	private static Type ResolveMissionLaptopType()
	{
		return ResolveLoadedTypeByExactName("MissionLaptop", "Il2Cpp.MissionLaptop");
	}

	private static Type ResolveLoadedTypeByExactName(params string[] typeNames)
	{
		if (typeNames == null || typeNames.Length == 0)
		{
			return null;
		}
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			foreach (string text in typeNames)
			{
				if (string.IsNullOrEmpty(text))
				{
					continue;
				}
				try
				{
					Type type = assembly.GetType(text, throwOnError: false, ignoreCase: false);
					if (type != null)
					{
						return type;
					}
				}
				catch
				{
				}
			}
		}
		return null;
	}

	private void LogModdedUiProbeDiagnostic(string message, bool warning)
	{
		if (string.Equals(moddedUiLastProbeDiagnostic, message, StringComparison.Ordinal))
		{
			return;
		}
		moddedUiLastProbeDiagnostic = message;
		if (warning)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)("Cerberus Modded Ops UI probe: " + message));
			}
		}
		else
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogInfo((object)("Cerberus Modded Ops UI probe: " + message));
			}
		}
	}

	private void LogModdedCerberusCandidate(Component laptop, ModdedCerberusUiState state)
	{
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e2: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)laptop == (Object)null || (Object)(object)laptop.gameObject == (Object)null)
		{
			return;
		}
		Type type = ((object)laptop).GetType();
		Scene scene = laptop.gameObject.scene;
		GameObject gameObject = ExtractGameObject(ReadReflectedMember(type, laptop, "osCanvas"));
		GameObject gameObject2 = ExtractGameObject(ReadReflectedMember(type, laptop, "CerebusWindow"));
		object obj = ReadReflectedMember(type, laptop, "uiRaycaster");
		Behaviour val = (Behaviour)((obj is Behaviour) ? obj : null);
		GameObject gameObject3 = ExtractGameObject(val);
		object obj2 = ReadReflectedMember(type, laptop, "ActiveOperationsTab");
		GameObject gameObject4 = (GameObject)((obj2 is GameObject) ? obj2 : null);
		GameObject val2 = state?.Root;
		string text = "id=" + ((Object)laptop).GetInstanceID() + ", path=" + GetTransformHierarchyPath(laptop.transform) + ", scene=" + ((Scene)(ref scene)).name + "#" + ((object)((Scene)(ref scene)).handle/*cast due to constrained. prefix*/).ToString() + ", loaded=" + ((Scene)(ref scene)).isLoaded + ", laptop=" + DescribeUiObjectActivity(laptop.gameObject) + ", osCanvas=" + DescribeUiObjectActivity(gameObject) + ", CerebusWindow=" + DescribeUiObjectActivity(gameObject2) + ", uiRaycaster=" + (((Object)(object)val == (Object)null) ? "null" : ("enabled=" + val.enabled + ", owner=" + DescribeUiObjectActivity(gameObject3))) + ", ActiveOperationsTab=" + DescribeUiObjectActivity(gameObject4) + ", pageParent=" + (((Object)(object)val2 == (Object)null || (Object)(object)val2.transform.parent == (Object)null) ? "null" : GetTransformHierarchyPath(val2.transform.parent)) + ", page=" + DescribeUiObjectActivity(val2);
		int instanceID = ((Object)laptop).GetInstanceID();
		if (!moddedUiCandidateDiagnostics.TryGetValue(instanceID, out var value) || !string.Equals(value, text, StringComparison.Ordinal))
		{
			moddedUiCandidateDiagnostics[instanceID] = text;
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogInfo((object)("Cerberus MissionLaptop candidate: " + text + "."));
			}
		}
	}

	private static string DescribeUiObjectActivity(GameObject gameObject)
	{
		if (!((Object)(object)gameObject == (Object)null))
		{
			return "activeSelf=" + gameObject.activeSelf + ", activeInHierarchy=" + gameObject.activeInHierarchy + ", path=" + GetTransformHierarchyPath(gameObject.transform);
		}
		return "null";
	}

	private void RemoveModdedCerberusUiForScene(int sceneHandle)
	{
		foreach (int item in new List<int>(moddedUiStates.Keys))
		{
			ModdedCerberusUiState moddedCerberusUiState = moddedUiStates[item];
			if (moddedCerberusUiState != null && moddedCerberusUiState.SceneHandle == sceneHandle)
			{
				DestroyModdedCerberusUiState(moddedCerberusUiState, "scene unloaded");
				moddedUiStates.Remove(item);
				moddedUiCandidateDiagnostics.Remove(item);
			}
		}
	}

	private void DestroyModdedCerberusUiState(ModdedCerberusUiState state, string reason)
	{
		if (state != null)
		{
			if ((Object)(object)state.Tab != (Object)null && ((Object)state.Tab).name == "MODDED_OPS_TAB")
			{
				Object.Destroy((Object)(object)state.Tab);
			}
			if ((Object)(object)state.Root != (Object)null)
			{
				Object.Destroy((Object)(object)state.Root);
			}
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Cerberus Modded Ops UI state removed: laptopId=" + state.LaptopInstanceId + ", sceneHandle=" + state.SceneHandle + ", reason=" + reason + "."));
			}
		}
	}

	private void BuildModdedCerberusUi(Component laptop, Transform parent)
	{
		//IL_0079: Unknown result type (might be due to invalid IL or missing references)
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_0100: Unknown result type (might be due to invalid IL or missing references)
		//IL_0225: Unknown result type (might be due to invalid IL or missing references)
		//IL_0234: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)laptop == (Object)null || (Object)(object)laptop.gameObject == (Object)null || (Object)(object)parent == (Object)null)
		{
			return;
		}
		ModdedCerberusUiState state = null;
		try
		{
			Type type = ((object)laptop).GetType();
			GameObject val = ExtractGameObject(ReadReflectedMember(type, laptop, "osCanvas"));
			object obj = ReadReflectedMember(type, laptop, "ActiveOperationsTab");
			GameObject val2 = (GameObject)((obj is GameObject) ? obj : null);
			ModdedCerberusUiState obj2 = new ModdedCerberusUiState
			{
				LaptopInstanceId = ((Object)laptop).GetInstanceID()
			};
			Scene scene = laptop.gameObject.scene;
			obj2.SceneHandle = SceneHandle.op_Implicit(((Scene)(ref scene)).handle);
			obj2.Laptop = laptop;
			obj2.LaptopObject = laptop.gameObject;
			obj2.ContentParent = parent;
			state = obj2;
			state.Root = CreateUiObject("MOD_UkrainianForest_Cerberus", parent);
			SetFullStretch(state.Root.GetComponent<RectTransform>());
			Image obj3 = state.Root.AddComponent<Image>();
			((Graphic)obj3).color = new Color(0.015f, 0.022f, 0.028f, 0.985f);
			((Graphic)obj3).raycastTarget = true;
			state.Home = CreateUiObject("MODDED_HOME", state.Root.transform);
			SetFullStretch(state.Home.GetComponent<RectTransform>());
			BuildModdedHomePage(state, state.Home.transform);
			state.Briefing = CreateUiObject("MODDED_BRIEFING", state.Root.transform);
			SetFullStretch(state.Briefing.GetComponent<RectTransform>());
			BuildModdedBriefingPage(state, state.Briefing.transform);
			state.Briefing.SetActive(false);
			state.Root.SetActive(false);
			state.TabButton = TryCloneNativeCerberusTabButton(state, type, laptop);
			if ((Object)(object)state.TabButton == (Object)null)
			{
				state.TabButton = CreateUiButton(parent, "MODDED_OPS_TAB_BUTTON", "MODDED OPERATIONS", new Vector2(0.68f, 0.86f), new Vector2(0.96f, 0.97f), delegate
				{
					ShowModdedCerberusHome(state);
				});
			}
			LogModdedUiProbeDiagnostic("attached to " + ((Object)parent).name + "; osCanvas=" + ((Object)(object)val != (Object)null) + ", nativeActiveTab=" + ((Object)(object)val2 != (Object)null) + ", nativePanelButton=" + ((Object)(object)state.TabButton != (Object)null && ((Object)((Component)state.TabButton).gameObject).name == "MODDED_OPS_TAB") + ", laptopId=" + state.LaptopInstanceId + ".", warning: false);
			AddNativeTabHideListener(val2, state);
			object obj4 = ReadReflectedMember(type, laptop, "SimulationOperationsTab");
			AddNativeTabHideListener((GameObject)((obj4 is GameObject) ? obj4 : null), state);
			moddedUiStates[state.LaptopInstanceId] = state;
			ManualLogSource obj5 = log;
			if (obj5 != null)
			{
				obj5.LogInfo((object)("Cerberus Modded Ops UI attached: laptopId=" + state.LaptopInstanceId + ", owner=" + GetTransformHierarchyPath(laptop.transform) + ", pageParent=" + GetTransformHierarchyPath(parent) + ", Ukraine Forest PvP/PvE with day/night mission briefing."));
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj6 = log;
			if (obj6 != null)
			{
				obj6.LogWarning((object)("Cerberus Modded Ops UI could not be attached: " + ex.GetType().Name + ": " + ex.Message));
			}
			DestroyModdedCerberusUiState(state, "construction failed");
		}
	}

	private Button TryCloneNativeCerberusTabButton(ModdedCerberusUiState state, Type laptopType, Component laptop)
	{
		try
		{
			object obj = ReadReflectedMember(laptopType, laptop, "cerberusWindowPanelManager");
			if (obj == null)
			{
				ManualLogSource obj2 = log;
				if (obj2 != null)
				{
					obj2.LogWarning((object)"Native Cerberus PanelButton clone skipped: cerberusWindowPanelManager was null.");
				}
				return null;
			}
			object obj3 = ReadReflectedMember(obj.GetType(), obj, "panels");
			List<object> list = ReadReflectedListItems(obj3);
			if (list.Count == 0)
			{
				ManualLogSource obj4 = log;
				if (obj4 != null)
				{
					obj4.LogWarning((object)("Native Cerberus PanelButton clone skipped: WindowPanelManager.panels was empty or could not be read (type=" + ((obj3 == null) ? "null" : obj3.GetType().FullName) + ")."));
				}
				return null;
			}
			GameObject val = ExtractGameObject(obj);
			ManualLogSource obj5 = log;
			if (obj5 != null)
			{
				obj5.LogInfo((object)("Cerberus native panel list discovered: count=" + list.Count + ", manager=" + (((Object)(object)val == (Object)null) ? obj.GetType().Name : ((Object)val).name) + "."));
			}
			Type type = ResolveLoadedTypeByExactName("Michsky.DreamOS.PanelButton");
			Type type2 = ResolveLoadedTypeByExactName("Michsky.DreamOS.WindowPanelManager/PanelItem", "Michsky.DreamOS.WindowPanelManager+PanelItem");
			GameObject val2 = null;
			List<GameObject> list2 = new List<GameObject>(list.Count);
			foreach (object item in list)
			{
				if (item == null)
				{
					continue;
				}
				Type type3 = type2 ?? item.GetType();
				GameObject val3 = ExtractGameObject(ReadReflectedMember(type3, item, "panelButton"));
				ManualLogSource obj6 = log;
				if (obj6 != null)
				{
					obj6.LogInfo((object)("Cerberus native panel probe: valueType=" + item.GetType().FullName + ", contractType=" + type3.FullName + ", buttonResolved=" + ((Object)(object)val3 != (Object)null) + "."));
				}
				if (!((Object)(object)val3 == (Object)null) && !((Object)(object)val3.transform.parent == (Object)null))
				{
					string text = Convert.ToString(ReadReflectedMember(type3, item, "panelName"));
					ManualLogSource obj7 = log;
					if (obj7 != null)
					{
						obj7.LogInfo((object)("Cerberus native panel item: name='" + text + "', button='" + ((Object)val3).name + "', parent='" + ((Object)val3.transform.parent).name + "'."));
					}
					list2.Add(val3);
					if (text.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("simulation", StringComparison.OrdinalIgnoreCase) >= 0 || ((Object)val3).name.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0 || ((Object)val3).name.IndexOf("simulation", StringComparison.OrdinalIgnoreCase) >= 0)
					{
						AddNativeTabHideListener(val3, state);
					}
					if ((Object)(object)val2 == (Object)null && (text.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0 || ((Object)val3).name.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0))
					{
						val2 = val3;
					}
				}
			}
			foreach (GameObject item2 in list2)
			{
				if ((Object)(object)item2 == (Object)null || (Object)(object)item2.transform.parent == (Object)null || (!((Object)(object)item2 == (Object)(object)val2) && (Object)(object)val2 != (Object)null))
				{
					continue;
				}
				GameObject val4 = Object.Instantiate<GameObject>(item2, item2.transform.parent);
				if ((Object)(object)val4 == (Object)null)
				{
					continue;
				}
				((Object)val4).name = "MODDED_OPS_TAB";
				val4.SetActive(true);
				foreach (TMP_Text componentsInChild in val4.GetComponentsInChildren<TMP_Text>(true))
				{
					componentsInChild.text = "MODDED OPERATIONS";
				}
				Component val5 = ((type == null) ? null : GetExistingComponentByManagedType(val4, type));
				if ((Object)(object)val5 != (Object)null)
				{
					TryWriteReflectedMember(((object)val5).GetType(), val5, "buttonText", "MODDED OPERATIONS");
					TryWriteReflectedMember(((object)val5).GetType(), val5, "useLocalization", false);
					TryWriteReflectedMember(((object)val5).GetType(), val5, "useCustomText", true);
					object obj8 = ReadReflectedMember(((object)val5).GetType(), val5, "onClick");
					object obj9 = ((obj8 is UnityEvent) ? obj8 : null);
					if (obj9 != null)
					{
						((UnityEventBase)obj9).RemoveAllListeners();
					}
					if (obj9 != null)
					{
						((UnityEvent)obj9).AddListener(ToUnityAction(delegate
						{
							ShowModdedCerberusHome(state);
						}));
					}
				}
				object obj11;
				if (!((Object)(object)val5 == (Object)null))
				{
					object obj10 = ReadReflectedMember(((object)val5).GetType(), val5, "targetButton");
					obj11 = ((obj10 is Button) ? obj10 : null);
				}
				else
				{
					obj11 = null;
				}
				Button val6 = (Button)obj11;
				if ((Object)(object)val6 == (Object)null)
				{
					val6 = val4.GetComponentInChildren<Button>(true);
				}
				if ((Object)(object)val6 == (Object)null)
				{
					Object.Destroy((Object)(object)val4);
					continue;
				}
				((UnityEventBase)val6.onClick).RemoveAllListeners();
				((UnityEvent)val6.onClick).AddListener(ToUnityAction(delegate
				{
					ShowModdedCerberusHome(state);
				}));
				((Selectable)val6).interactable = true;
				if ((Object)(object)val5 != (Object)null)
				{
					TryWriteReflectedMember(((object)val5).GetType(), val5, "isInteractable", true);
					TryInvokeReflectedMethod(((object)val5).GetType(), val5, "UpdateUI");
				}
				if ((Object)(object)val2 != (Object)null && (Object)(object)val2.transform.parent == (Object)(object)val4.transform.parent)
				{
					val4.transform.SetSiblingIndex(val2.transform.GetSiblingIndex());
				}
				state.Tab = val4;
				ManualLogSource obj12 = log;
				if (obj12 != null)
				{
					obj12.LogInfo((object)("Cerberus Modded Ops cloned native DreamOS PanelButton for laptopId=" + state.LaptopInstanceId + " and inserted immediately before Active Operations."));
				}
				return val6;
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj13 = log;
			if (obj13 != null)
			{
				obj13.LogWarning((object)("Native Cerberus PanelButton clone failed: " + ex.GetType().Name + ": " + ex.Message));
			}
		}
		return null;
	}

	private static List<object> ReadReflectedListItems(object list)
	{
		List<object> list2 = new List<object>();
		if (list == null)
		{
			return list2;
		}
		try
		{
			if (list is IEnumerable enumerable)
			{
				foreach (object item in enumerable)
				{
					if (item != null)
					{
						list2.Add(item);
					}
				}
				if (list2.Count > 0)
				{
					return list2;
				}
			}
		}
		catch
		{
		}
		try
		{
			Type type = list.GetType();
			if (!(ReadReflectedMember(type, list, "Count") is int num) || num <= 0)
			{
				return list2;
			}
			MethodInfo methodInfo = type.GetProperty("Item", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetGetMethod(nonPublic: true) ?? AccessTools.Method(type, "get_Item", new Type[1] { typeof(int) }, (Type[])null);
			if (methodInfo == null)
			{
				return list2;
			}
			for (int i = 0; i < num; i++)
			{
				object obj2 = methodInfo.Invoke(list, new object[1] { i });
				if (obj2 != null)
				{
					list2.Add(obj2);
				}
			}
		}
		catch
		{
		}
		return list2;
	}

	private void BuildModdedHomePage(ModdedCerberusUiState state, Transform parent)
	{
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_0094: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_0104: Unknown result type (might be due to invalid IL or missing references)
		//IL_0113: Unknown result type (might be due to invalid IL or missing references)
		//IL_0152: Unknown result type (might be due to invalid IL or missing references)
		//IL_0161: Unknown result type (might be due to invalid IL or missing references)
		//IL_0170: Unknown result type (might be due to invalid IL or missing references)
		CreateUiText(parent, "MODDED_HEADER", "MODDED OPERATIONS", 28f, Color.white, new Vector2(0.06f, 0.84f), new Vector2(0.94f, 0.97f), (TextAlignmentOptions)513);
		CreateUiText(parent, "MODDED_SUBHEADER", "UKRAINE FOREST // SELECT OPERATION", 13f, new Color(0.62f, 0.75f, 0.82f, 1f), new Vector2(0.06f, 0.77f), new Vector2(0.94f, 0.85f), (TextAlignmentOptions)513);
		state.PvpButton = CreateUiButton(parent, "UKRAINE_FOREST_PVP", "UKRAINE FOREST PVP", new Vector2(0.08f, 0.48f), new Vector2(0.48f, 0.69f), delegate
		{
			ShowModdedBriefing(state, pve: false);
		});
		state.PveButton = CreateUiButton(parent, "UKRAINE_FOREST_PVE", "UKRAINE FOREST PVE", new Vector2(0.52f, 0.48f), new Vector2(0.92f, 0.69f), delegate
		{
			ShowModdedBriefing(state, pve: true);
		});
		((TMP_Text)CreateUiText(parent, "MODDED_NOTE", "Both variants are included in this Modded Operations page. Each player must have the same forest mod installed for a networked operation.", 12f, new Color(0.64f, 0.69f, 0.72f, 1f), new Vector2(0.08f, 0.2f), new Vector2(0.92f, 0.39f), (TextAlignmentOptions)514)).enableWordWrapping = true;
	}

	private void BuildModdedBriefingPage(ModdedCerberusUiState state, Transform parent)
	{
		//IL_0024: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Unknown result type (might be due to invalid IL or missing references)
		//IL_007c: Unknown result type (might be due to invalid IL or missing references)
		//IL_008b: Unknown result type (might be due to invalid IL or missing references)
		//IL_009a: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_011d: Unknown result type (might be due to invalid IL or missing references)
		//IL_017b: Unknown result type (might be due to invalid IL or missing references)
		//IL_018a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0199: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_0200: Unknown result type (might be due to invalid IL or missing references)
		//IL_022b: Unknown result type (might be due to invalid IL or missing references)
		//IL_023a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0270: Unknown result type (might be due to invalid IL or missing references)
		//IL_027f: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b5: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02fa: Unknown result type (might be due to invalid IL or missing references)
		//IL_0309: Unknown result type (might be due to invalid IL or missing references)
		//IL_034e: Unknown result type (might be due to invalid IL or missing references)
		//IL_035d: Unknown result type (might be due to invalid IL or missing references)
		//IL_036c: Unknown result type (might be due to invalid IL or missing references)
		CreateUiText(parent, "MODDED_BRIEFING_HEADER", "SITUATION REPORT", 24f, Color.white, new Vector2(0.05f, 0.89f), new Vector2(0.95f, 0.98f), (TextAlignmentOptions)513);
		state.VariantText = CreateUiText(parent, "MODDED_VARIANT", "UKRAINE FOREST PVP", 16f, new Color(0.72f, 0.88f, 0.94f, 1f), new Vector2(0.05f, 0.82f), new Vector2(0.55f, 0.9f), (TextAlignmentOptions)513);
		GameObject val = CreateUiObject("MODDED_PREVIEW", parent);
		SetAnchoredRect(val.GetComponent<RectTransform>(), new Vector2(0.05f, 0.43f), new Vector2(0.43f, 0.8f), Vector2.zero, Vector2.zero);
		state.PreviewImage = val.AddComponent<Image>();
		((Graphic)state.PreviewImage).color = new Color(0.1f, 0.16f, 0.12f, 1f);
		LoadModdedPreviewImage();
		if ((Object)(object)moddedUiPreviewSprite != (Object)null)
		{
			state.PreviewImage.sprite = moddedUiPreviewSprite;
		}
		state.BriefingText = CreateUiText(parent, "MODDED_SITREP", string.Empty, 13f, new Color(0.86f, 0.9f, 0.91f, 1f), new Vector2(0.47f, 0.45f), new Vector2(0.95f, 0.8f), (TextAlignmentOptions)257);
		((TMP_Text)state.BriefingText).enableWordWrapping = true;
		CreateUiText(parent, "MODDED_TIME_LABEL", "MAP TIME", 12f, new Color(0.62f, 0.75f, 0.82f, 1f), new Vector2(0.05f, 0.32f), new Vector2(0.3f, 0.4f), (TextAlignmentOptions)513);
		state.DayButton = CreateUiButton(parent, "MODDED_DAY", "DAY 1100", new Vector2(0.05f, 0.22f), new Vector2(0.27f, 0.32f), delegate
		{
			SetModdedMissionTime(state, night: false);
		});
		state.NightButton = CreateUiButton(parent, "MODDED_NIGHT", "NIGHT 0200", new Vector2(0.29f, 0.22f), new Vector2(0.51f, 0.32f), delegate
		{
			SetModdedMissionTime(state, night: true);
		});
		state.LaunchButton = CreateUiButton(parent, "MODDED_LAUNCH", "START OPERATION", new Vector2(0.64f, 0.22f), new Vector2(0.95f, 0.32f), delegate
		{
			LaunchModdedOperation(state);
		});
		state.BackButton = CreateUiButton(parent, "MODDED_BACK", "BACK", new Vector2(0.05f, 0.08f), new Vector2(0.22f, 0.17f), delegate
		{
			ShowModdedCerberusHome(state);
		});
		state.StatusText = CreateUiText(parent, "MODDED_STATUS", string.Empty, 11f, new Color(0.95f, 0.76f, 0.45f, 1f), new Vector2(0.25f, 0.08f), new Vector2(0.95f, 0.17f), (TextAlignmentOptions)513);
	}

	private void AddNativeTabHideListener(GameObject tab, ModdedCerberusUiState state)
	{
		if ((Object)(object)tab == (Object)null || state == null)
		{
			return;
		}
		Button componentInChildren = tab.GetComponentInChildren<Button>(true);
		if (componentInChildren != null)
		{
			((UnityEvent)componentInChildren.onClick).AddListener(ToUnityAction(delegate
			{
				HideModdedCerberusUi(state);
			}));
		}
	}

	private static bool IsModdedCerberusUiStateUsable(ModdedCerberusUiState state)
	{
		if (state != null && (Object)(object)state.Laptop != (Object)null && (Object)(object)state.LaptopObject != (Object)null && (Object)(object)state.ContentParent != (Object)null && (Object)(object)state.Root != (Object)null)
		{
			return (Object)(object)state.Root.transform.parent == (Object)(object)state.ContentParent;
		}
		return false;
	}

	private void ShowModdedCerberusHome(ModdedCerberusUiState state)
	{
		if (IsModdedCerberusUiStateUsable(state))
		{
			state.Root.SetActive(true);
			GameObject home = state.Home;
			if (home != null)
			{
				home.SetActive(true);
			}
			GameObject briefing = state.Briefing;
			if (briefing != null)
			{
				briefing.SetActive(false);
			}
			SetNativeCerberusListsActive(state, active: false);
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Cerberus Modded Ops home opened: laptopId=" + state.LaptopInstanceId + ", frame=" + Time.frameCount + ", pageActiveSelf=" + state.Root.activeSelf + ", pageActiveInHierarchy=" + state.Root.activeInHierarchy + "."));
			}
		}
	}

	private void ShowModdedBriefing(ModdedCerberusUiState state, bool pve)
	{
		if (IsModdedCerberusUiStateUsable(state))
		{
			state.Pve = pve;
			state.Night = false;
			state.Root.SetActive(true);
			GameObject home = state.Home;
			if (home != null)
			{
				home.SetActive(false);
			}
			GameObject briefing = state.Briefing;
			if (briefing != null)
			{
				briefing.SetActive(true);
			}
			SetNativeCerberusListsActive(state, active: false);
			if ((Object)(object)state.VariantText != (Object)null)
			{
				((TMP_Text)state.VariantText).text = (pve ? "UKRAINE FOREST PVE" : "UKRAINE FOREST PVP");
			}
			if ((Object)(object)state.BriefingText != (Object)null)
			{
				((TMP_Text)state.BriefingText).text = (pve ? "SITREP // Forest pursuit\n\nOperators deploy together on the southern edge of a dense Ukrainian forest. Ten to fifteen hostile contacts are seeded in playable northern pockets, then search south in small groups. Hold the team together, clear the forest, and reach the extraction route.\n\nAll players use one cooperative team. Enemy navigation is bounded to the bullet-blocking playable volume." : "SITREP // Forest contact\n\nTwo teams enter opposite sides of the Ukrainian forest. Grounded team markers are distributed through the playable area for a fair PvP fight, with no Office-map trigger or fallback spawn. Use the terrain, tree lines, and dirt lanes to break contact.\n\nAll players must run the same mod build for synchronized operation metadata and map geometry.");
			}
			SetModdedMissionTime(state, night: false);
			if ((Object)(object)state.StatusText != (Object)null)
			{
				((TMP_Text)state.StatusText).text = "Select a time of day, then start the operation.";
			}
		}
	}

	private static void SetModdedMissionTime(ModdedCerberusUiState state, bool night)
	{
		if (IsModdedCerberusUiStateUsable(state))
		{
			state.Night = night;
			if ((Object)(object)state.DayButton != (Object)null)
			{
				SetUiButtonTint(state.DayButton, !night);
			}
			if ((Object)(object)state.NightButton != (Object)null)
			{
				SetUiButtonTint(state.NightButton, night);
			}
			if ((Object)(object)state.StatusText != (Object)null)
			{
				((TMP_Text)state.StatusText).text = (night ? "NIGHT 0200 selected." : "DAY 1100 selected.");
			}
		}
	}

	private static void HideModdedCerberusUi(ModdedCerberusUiState state)
	{
		if (IsModdedCerberusUiStateUsable(state))
		{
			state.Root.SetActive(false);
			SetNativeCerberusListsActive(state, active: true);
		}
	}

	private static void SetNativeCerberusListsActive(ModdedCerberusUiState state, bool active)
	{
		if (state != null && !((Object)(object)state.Laptop == (Object)null))
		{
			Type type = ((object)state.Laptop).GetType();
			SetLaptopMemberActive(type, state.Laptop, "ActiveOperationsList", active);
			SetLaptopMemberActive(type, state.Laptop, "SimulationOperationList", active);
			if (active)
			{
				SetLaptopMemberActive(type, state.Laptop, "TargetPackageParent", active: true);
				SetLaptopMemberActive(type, state.Laptop, "opBoardParent", active: true);
			}
		}
	}

	private static void SetLaptopMemberActive(Type type, object owner, string memberName, bool active)
	{
		GameObject val = ExtractGameObject(ReadReflectedMember(type, owner, memberName));
		if ((Object)(object)val != (Object)null)
		{
			val.SetActive(active);
		}
	}

	private void LaunchModdedOperation(ModdedCerberusUiState state)
	{
		if (!IsModdedCerberusUiStateUsable(state))
		{
			return;
		}
		moddedOperationPve = state.Pve;
		moddedOperationTimeHours = (state.Night ? 2f : 11f);
		moddedOperationPending = true;
		moddedOperationRequestFrame = Time.frameCount;
		if ((Object)(object)state.StatusText != (Object)null)
		{
			((TMP_Text)state.StatusText).text = "Preparing " + (moddedOperationPve ? "PVE" : "PVP") + " forest operation...";
		}
		try
		{
			Type type = AccessTools.TypeByName("OperationsManager");
			object obj = ((type == null) ? null : ReadReflectedMember(type, null, "singleton"));
			if (type == null || obj == null)
			{
				if ((Object)(object)state.StatusText != (Object)null)
				{
					((TMP_Text)state.StatusText).text = "OperationsManager is not ready. Open the laptop after the lobby has initialized.";
				}
				return;
			}
			Type type2 = AccessTools.TypeByName("OperationsManager+GameMode") ?? AccessTools.TypeByName("OperationsManager/GameMode");
			if (type2 == null)
			{
				throw new TypeLoadException("OperationsManager.GameMode");
			}
			string value = (moddedOperationPve ? "StandardPVE" : "StandardPVP");
			object obj2 = Enum.Parse(type2, value, ignoreCase: true);
			string moddedForestHostSceneName = GetModdedForestHostSceneName(moddedOperationPve);
			PrepareNativeModdedOperationLaunch(type, obj, obj2, moddedForestHostSceneName);
			MethodInfo methodInfo = AccessTools.Method(type, "DebugStartOperation", new Type[3]
			{
				typeof(string),
				typeof(string),
				type2
			}, (Type[])null);
			if (methodInfo == null)
			{
				throw new MissingMethodException("OperationsManager.DebugStartOperation");
			}
			methodInfo.Invoke(obj, new object[3]
			{
				moddedForestHostSceneName,
				string.Empty,
				obj2
			});
			if ((Object)(object)state.StatusText != (Object)null)
			{
				((TMP_Text)state.StatusText).text = "Operation sent. Waiting for the forest scene to load...";
			}
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogInfo((object)("Cerberus Modded Ops launched " + (moddedOperationPve ? "Ukraine Forest PvE" : "Ukraine Forest PvP") + " at " + (state.Night ? "0200" : "1100") + " from laptopId=" + state.LaptopInstanceId + "."));
			}
		}
		catch (Exception ex)
		{
			if ((Object)(object)state.StatusText != (Object)null)
			{
				((TMP_Text)state.StatusText).text = "Operation launch failed: " + ex.GetType().Name;
			}
			ManualLogSource obj4 = log;
			if (obj4 != null)
			{
				obj4.LogWarning((object)("Cerberus Modded Ops launch failed: " + ex.GetType().Name + ": " + ex.Message));
			}
		}
	}

	private static string GetModdedForestHostSceneName(bool pve)
	{
		if (!pve)
		{
			return "PVP_Office";
		}
		return "Georgia 1 Day";
	}

	private void PrepareNativeModdedOperationLaunch(Type operationsType, object singleton, object modeValue, string hostSceneName)
	{
		TryWriteReflectedMember(operationsType, singleton, "currentScene", hostSceneName);
		TryWriteReflectedMember(operationsType, singleton, "InfiltrationName", string.Empty);
		TryWriteReflectedMember(operationsType, singleton, "activeAchievementName", "UKRAINE_FOREST");
		TryWriteReflectedMember(operationsType, singleton, "CurrentGameMode", modeValue);
		TryWriteReflectedMember(operationsType, singleton, "NetworkCurrentGameMode", modeValue);
	}

	private void LoadModdedPreviewImage()
	{
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Expected O, but got Unknown
		//IL_0097: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a6: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)moddedUiPreviewSprite != (Object)null)
		{
			return;
		}
		string path = Path.Combine(ModDirectory, "ukraine_forest_preview.png");
		if (!File.Exists(path))
		{
			return;
		}
		try
		{
			byte[] array = File.ReadAllBytes(path);
			moddedUiPreviewTexture = new Texture2D(2, 2, (TextureFormat)4, false, true)
			{
				name = "MOD_UkrainianForest_Preview"
			};
			if (ImageConversion.LoadImage(moddedUiPreviewTexture, Il2CppStructArray<byte>.op_Implicit(array), false))
			{
				((Texture)moddedUiPreviewTexture).wrapMode = (TextureWrapMode)1;
				moddedUiPreviewSprite = Sprite.Create(moddedUiPreviewTexture, new Rect(0f, 0f, (float)((Texture)moddedUiPreviewTexture).width, (float)((Texture)moddedUiPreviewTexture).height), new Vector2(0.5f, 0.5f), 100f);
			}
		}
		catch (Exception ex)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)("Forest Cerberus preview image could not be loaded: " + ex.Message));
			}
		}
	}

	private static GameObject CreateUiObject(string name, Transform parent)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_001b: Expected O, but got Unknown
		GameObject val = new GameObject(name);
		val.AddComponent<RectTransform>();
		val.transform.SetParent(parent, false);
		return val;
	}

	private static void SetFullStretch(RectTransform rect)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)rect == (Object)null))
		{
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.offsetMin = Vector2.zero;
			rect.offsetMax = Vector2.zero;
			((Transform)rect).localScale = Vector3.one;
		}
	}

	private static void SetAnchoredRect(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)rect == (Object)null))
		{
			rect.anchorMin = min;
			rect.anchorMax = max;
			rect.offsetMin = offsetMin;
			rect.offsetMax = offsetMax;
			((Transform)rect).localScale = Vector3.one;
		}
	}

	private static TextMeshProUGUI CreateUiText(Transform parent, string name, string text, float size, Color color, Vector2 min, Vector2 max, TextAlignmentOptions alignment)
	{
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		GameObject obj = CreateUiObject(name, parent);
		SetAnchoredRect(obj.GetComponent<RectTransform>(), min, max, Vector2.zero, Vector2.zero);
		TextMeshProUGUI val = obj.AddComponent<TextMeshProUGUI>();
		((TMP_Text)val).text = text;
		((TMP_Text)val).fontSize = size;
		((Graphic)val).color = color;
		((TMP_Text)val).alignment = alignment;
		((Graphic)val).raycastTarget = false;
		((TMP_Text)val).enableWordWrapping = true;
		if ((Object)(object)TMP_Settings.defaultFontAsset != (Object)null)
		{
			((TMP_Text)val).font = TMP_Settings.defaultFontAsset;
		}
		return val;
	}

	private static Button CreateUiButton(Transform parent, string name, string text, Vector2 min, Vector2 max, Action action)
	{
		//IL_000d: Unknown result type (might be due to invalid IL or missing references)
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_007a: Unknown result type (might be due to invalid IL or missing references)
		//IL_007f: Unknown result type (might be due to invalid IL or missing references)
		GameObject obj = CreateUiObject(name, parent);
		SetAnchoredRect(obj.GetComponent<RectTransform>(), min, max, Vector2.zero, Vector2.zero);
		Image val = obj.AddComponent<Image>();
		((Graphic)val).color = new Color(0.1f, 0.22f, 0.27f, 1f);
		Button val2 = obj.AddComponent<Button>();
		((Selectable)val2).targetGraphic = (Graphic)(object)val;
		((UnityEvent)val2.onClick).AddListener(ToUnityAction(action));
		((TMP_Text)CreateUiText(obj.transform, "LABEL", text, 12f, Color.white, Vector2.zero, Vector2.one, (TextAlignmentOptions)514)).enableWordWrapping = false;
		return val2;
	}

	private static UnityAction ToUnityAction(Action action)
	{
		return DelegateSupport.ConvertDelegate<UnityAction>((Delegate)action);
	}

	private static void SetUiButtonTint(Button button, bool selected)
	{
		//IL_0052: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)button == (Object)null))
		{
			Graphic targetGraphic = ((Selectable)button).targetGraphic;
			Image val = (Image)(object)((targetGraphic is Image) ? targetGraphic : null);
			if ((Object)(object)val != (Object)null)
			{
				((Graphic)val).color = (selected ? new Color(0.16f, 0.46f, 0.34f, 1f) : new Color(0.1f, 0.22f, 0.27f, 1f));
			}
		}
	}

	private bool ShouldUseForestForCurrentOperation()
	{
		if (forcedSceneIndex >= 0)
		{
			return true;
		}
		if (moddedOperationPending)
		{
			return true;
		}
		Type type = AccessTools.TypeByName("OperationsManager");
		object obj = ((type == null) ? null : ReadReflectedMember(type, null, "singleton"));
		if (obj == null || type == null)
		{
			return false;
		}
		string[] array = new string[4] { "operationMapID", "currentScene", "InfiltrationName", "activeAchievementName" };
		foreach (string memberName in array)
		{
			object obj2 = ReadReflectedMember(type, obj, memberName);
			if (obj2 != null && obj2.ToString().IndexOf("UKRAINE_FOREST", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				return true;
			}
		}
		object obj3 = ReadReflectedMember(type, obj, "currentOpInfo");
		if (obj3 != null)
		{
			return obj3.ToString().IndexOf("Ukraine Forest", StringComparison.OrdinalIgnoreCase) >= 0;
		}
		return false;
	}

	private void ObserveActiveScene()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00da: Unknown result type (might be due to invalid IL or missing references)
		//IL_00df: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0063: Expected O, but got Unknown
		//IL_00bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0102: Unknown result type (might be due to invalid IL or missing references)
		Scene activeScene = SceneManager.GetActiveScene();
		if (!((Scene)(ref activeScene)).IsValid())
		{
			return;
		}
		if (((Scene)(ref activeScene)).handle != SceneHandle.op_Implicit(lastObservedSceneHandle))
		{
			lastObservedSceneHandle = SceneHandle.op_Implicit(((Scene)(ref activeScene)).handle);
			lastObservedSceneName = ((Scene)(ref activeScene)).name;
			ManualLogSource val = log;
			if (val != null)
			{
				bool flag = default(bool);
				BepInExInfoLogInterpolatedStringHandler val2 = new BepInExInfoLogInterpolatedStringHandler(55, 4, ref flag);
				if (flag)
				{
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("Active scene observed: name=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<string>(((Scene)(ref activeScene)).name);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", index=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(((Scene)(ref activeScene)).buildIndex);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", loaded=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<bool>(((Scene)(ref activeScene)).isLoaded);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", handle=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<SceneHandle>(((Scene)(ref activeScene)).handle);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(".");
				}
				val.LogInfo(val2);
			}
		}
		Scene scene = FindLoadedTemplateScene();
		if (!applied && !mapLoadInProgress && ((Scene)(ref scene)).IsValid() && ShouldUseForestForCurrentOperation())
		{
			QueueMapApply(scene);
		}
	}

	private void QueueMapApply(Scene scene)
	{
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_0077: Unknown result type (might be due to invalid IL or missing references)
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a3: Expected O, but got Unknown
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		if (mapApplyQueued || applied || mapLoadInProgress || !((Scene)(ref scene)).IsValid() || !((Scene)(ref scene)).isLoaded || ((Scene)(ref scene)).handle == SceneHandle.op_Implicit(mapLoadFailedSceneHandle))
		{
			return;
		}
		if (forcedSceneIndex >= 0)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)"Private force-scene test detected; applying the isolated visual probe immediately.");
			}
			ApplyMap(scene);
		}
		else
		{
			if (!ShouldUseForestForCurrentOperation())
			{
				return;
			}
			queuedMapDestinationScene = scene;
			mapApplyQueued = true;
			mapApplyQueuedAtFrame = Time.frameCount;
			ManualLogSource val = log;
			if (val != null)
			{
				bool flag = default(bool);
				BepInExInfoLogInterpolatedStringHandler val2 = new BepInExInfoLogInterpolatedStringHandler(80, 1, ref flag);
				if (flag)
				{
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("Loaded PVP Office detected; queuing Ukrainian forest map after ");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(8);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(" rendered frames.");
				}
				val.LogInfo(val2);
			}
		}
	}

	private void ProcessQueuedMapApply()
	{
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		//IL_001f: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		if (!mapApplyQueued || Time.frameCount - mapApplyQueuedAtFrame < 8)
		{
			return;
		}
		Scene scene = queuedMapDestinationScene;
		mapApplyQueued = false;
		queuedMapDestinationScene = default(Scene);
		mapApplyQueuedAtFrame = -1;
		if (!((Scene)(ref scene)).IsValid() || !((Scene)(ref scene)).isLoaded)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogWarning((object)"Queued Ukrainian forest map load was discarded because PVP Office unloaded before activation completed.");
			}
		}
		else if (!(((Scene)(ref scene)).handle == SceneHandle.op_Implicit(mapLoadFailedSceneHandle)))
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogInfo((object)"PVP Office activation settled; beginning Ukrainian forest bundle load.");
			}
			ApplyMap(scene);
		}
	}

	private Scene FindLoadedTemplateScene()
	{
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		//IL_0146: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		int sceneCount = SceneManager.sceneCount;
		List<string> list = new List<string>(sceneCount);
		Scene result = default(Scene);
		for (int i = 0; i < sceneCount; i++)
		{
			try
			{
				Scene sceneAt = SceneManager.GetSceneAt(i);
				list.Add($"{((Scene)(ref sceneAt)).handle}:{((Scene)(ref sceneAt)).name}:{((Scene)(ref sceneAt)).buildIndex}:{((Scene)(ref sceneAt)).isLoaded}");
				if (((Scene)(ref sceneAt)).IsValid() && ((Scene)(ref sceneAt)).isLoaded && IsForestTemplateScene(sceneAt))
				{
					result = sceneAt;
				}
			}
			catch (Exception ex)
			{
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogWarning((object)("Loaded-scene enumeration warning: " + ex.Message));
				}
			}
		}
		string a = string.Join("|", list);
		if (!string.Equals(a, lastLoadedSceneSignature, StringComparison.Ordinal))
		{
			lastLoadedSceneSignature = a;
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				obj2.LogInfo((object)("Loaded scene set: " + ((list.Count == 0) ? "<none>" : string.Join("; ", list))));
			}
		}
		return result;
	}

	private void TransferSpawns(Scene scene, Transform map, bool logResult = true)
	{
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_004a: Expected O, but got Unknown
		Physics.SyncTransforms();
		int num = TransferTeamSpawns(scene, map, "Team 1 Spawns", "Team1");
		int num2 = TransferTeamSpawns(scene, map, "Team 2 Spawns", "Team2");
		int num3 = TransferFfaSpawns(scene, map);
		if (!logResult)
		{
			return;
		}
		ManualLogSource val = log;
		if (val != null)
		{
			bool flag = default(bool);
			BepInExInfoLogInterpolatedStringHandler val2 = new BepInExInfoLogInterpolatedStringHandler(50, 4, ref flag);
			if (flag)
			{
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("Grounded spawn remap: team1=");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(num);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("/10, team2=");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(num2);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("/10, ffa=");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(num3);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("/");
				((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(24);
				((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(".");
			}
			val.LogInfo(val2);
		}
	}

	private static int TransferTeamSpawns(Scene scene, Transform map, string templateRootName, string prefix)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ea: Unknown result type (might be due to invalid IL or missing references)
		Transform val = FindTransform(scene, templateRootName);
		if ((Object)(object)val == (Object)null)
		{
			return 0;
		}
		List<Transform> list = new List<Transform>(10);
		foreach (Transform componentsInChild in ((Component)val).GetComponentsInChildren<Transform>(true))
		{
			if ((Object)(object)componentsInChild.parent == (Object)(object)val && ((Object)componentsInChild).name.StartsWith("Spawn Point", StringComparison.OrdinalIgnoreCase))
			{
				list.Add(componentsInChild);
			}
		}
		list.Sort((Transform a, Transform b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
		int num = 0;
		for (int num2 = 0; num2 < list.Count && num2 < 10; num2++)
		{
			Transform val2 = FindMarker(map, prefix + ((num2 < 5) ? "_Spawn_" : "_Backup_Spawn_") + (num2 % 5).ToString("00"));
			if (!((Object)(object)val2 == (Object)null))
			{
				list[num2].SetPositionAndRotation(GetGroundedSpawnPosition(map, val2), val2.rotation);
				num++;
			}
		}
		return num;
	}

	private static int TransferFfaSpawns(Scene scene, Transform map)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ec: Unknown result type (might be due to invalid IL or missing references)
		Transform val = FindTransform(scene, "FFA GAME MODE");
		if ((Object)(object)val == (Object)null)
		{
			return 0;
		}
		List<Transform> list = new List<Transform>(26);
		foreach (Transform componentsInChild in ((Component)val).GetComponentsInChildren<Transform>(true))
		{
			if (!((Object)(object)componentsInChild.parent != (Object)(object)val) && GetFfaSpawnIndex(((Object)componentsInChild).name) >= 0)
			{
				list.Add(componentsInChild);
			}
		}
		list.Sort((Transform a, Transform b) => GetFfaSpawnIndex(((Object)a).name).CompareTo(GetFfaSpawnIndex(((Object)b).name)));
		int num = 0;
		foreach (Transform item in list)
		{
			Transform val2 = FindMarker(map, "FFA_Spawn_" + GetFfaSpawnIndex(((Object)item).name).ToString("00"));
			if (!((Object)(object)val2 == (Object)null))
			{
				item.SetPositionAndRotation(GetGroundedSpawnPosition(map, val2), val2.rotation);
				num++;
			}
		}
		return num;
	}

	private static int GetFfaSpawnIndex(string name)
	{
		if (string.Equals(name, "spawn", StringComparison.OrdinalIgnoreCase))
		{
			return 0;
		}
		if (!name.StartsWith("spawn_", StringComparison.OrdinalIgnoreCase) || !int.TryParse(name.Substring("spawn_".Length), out var result) || result < 0 || result > 25)
		{
			return -1;
		}
		return result;
	}

	private static Transform FindMarker(Transform map, string markerName)
	{
		if ((Object)(object)map == (Object)null)
		{
			return null;
		}
		if (((Object)map).name.Equals(markerName, StringComparison.OrdinalIgnoreCase))
		{
			return map;
		}
		foreach (Transform componentsInChild in ((Component)map).GetComponentsInChildren<Transform>(true))
		{
			if (((Object)componentsInChild).name.Equals(markerName, StringComparison.OrdinalIgnoreCase))
			{
				return componentsInChild;
			}
		}
		return null;
	}

	private unsafe void ProcessPreMapSpawnSafety()
	{
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_008c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0091: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_009a: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0111: Unknown result type (might be due to invalid IL or missing references)
		//IL_0113: Unknown result type (might be due to invalid IL or missing references)
		//IL_012d: Unknown result type (might be due to invalid IL or missing references)
		//IL_012e: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)mapRoot != (Object)null || Time.frameCount < preMapSpawnSafetyNextFrame)
		{
			return;
		}
		Scene scene = FindLoadedTemplateScene();
		if (!IsForestTemplateScene(scene) || !ShouldUseForestForCurrentOperation())
		{
			return;
		}
		PrimeOfficeSpawnAnchorsBeforeMapLoad(scene);
		preMapSpawnSafetyNextFrame = Time.frameCount + 5;
		GetPreMapFfaSpawnPose(5, out var position, out var rotation);
		foreach (GameObject gameManagerLocalPlayer in GetGameManagerLocalPlayers())
		{
			if ((Object)(object)gameManagerLocalPlayer == (Object)null || !gameManagerLocalPlayer.activeInHierarchy)
			{
				continue;
			}
			Vector3 position2 = gameManagerLocalPlayer.transform.position;
			if (Mathf.Abs(position2.y - position.y) <= 8f)
			{
				continue;
			}
			try
			{
				gameManagerLocalPlayer.transform.SetPositionAndRotation(position, rotation);
				ClearPlayerFallVelocity(gameManagerLocalPlayer.transform);
				Physics.SyncTransforms();
				int num = NotifySmoothSyncOwnedTeleport(gameManagerLocalPlayer.transform);
				if (++preMapSkyRootRedirectCount <= 4)
				{
					ManualLogSource obj = log;
					if (obj != null)
					{
						string[] obj2 = new string[7] { "Pre-map sky-spawn guard moved local root from=", null, null, null, null, null, null };
						Vector3 val = position2;
						obj2[1] = ((object)(*(Vector3*)(&val))/*cast due to constrained. prefix*/).ToString();
						obj2[2] = ", to=";
						val = position;
						obj2[3] = ((object)(*(Vector3*)(&val))/*cast due to constrained. prefix*/).ToString();
						obj2[4] = ", smoothSyncTeleports=";
						obj2[5] = num.ToString();
						obj2[6] = ".";
						obj.LogInfo((object)string.Concat(obj2));
					}
				}
			}
			catch (Exception ex)
			{
				ManualLogSource obj3 = log;
				if (obj3 != null)
				{
					obj3.LogWarning((object)("Pre-map sky-spawn guard could not move the local root: " + ex.Message));
				}
			}
		}
	}

	private static Vector3 GetGroundedSpawnPosition(Transform map, Transform marker)
	{
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_005f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_0066: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		//IL_007f: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0093: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f8: Unknown result type (might be due to invalid IL or missing references)
		//IL_010b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0110: Unknown result type (might be due to invalid IL or missing references)
		//IL_011a: Unknown result type (might be due to invalid IL or missing references)
		//IL_011f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0124: Unknown result type (might be due to invalid IL or missing references)
		//IL_0140: Unknown result type (might be due to invalid IL or missing references)
		//IL_0146: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)map == (Object)null || (Object)(object)marker == (Object)null)
		{
			if (!((Object)(object)marker == (Object)null))
			{
				return marker.position;
			}
			return Vector3.zero;
		}
		Transform val = map.Find("NATIVE_Ground_HillyTerrain");
		Terrain val2 = (((Object)(object)val == (Object)null) ? null : ((Component)val).GetComponent<Terrain>());
		if ((Object)(object)val2 != (Object)null && (Object)(object)val2.terrainData != (Object)null)
		{
			Vector3 position = marker.position;
			float num = val2.SampleHeight(position) + ((Component)val2).transform.position.y;
			return new Vector3(position.x, num + 0.03f, position.z);
		}
		Collider val3 = (((Object)(object)val == (Object)null) ? null : ((Component)val).GetComponent<Collider>());
		if ((Object)(object)val3 == (Object)null)
		{
			return marker.position;
		}
		foreach (RaycastHit item in (Il2CppArrayBase<RaycastHit>)(object)Physics.RaycastAll(marker.position + Vector3.up * 12f, Vector3.down, 28f, -5, (QueryTriggerInteraction)1))
		{
			RaycastHit current = item;
			if ((Object)(object)((RaycastHit)(ref current)).collider == (Object)(object)val3)
			{
				return ((RaycastHit)(ref current)).point + Vector3.up * 0.03f;
			}
		}
		return marker.position;
	}

	private static bool HasReadyStandaloneTerrain(Transform map)
	{
		if ((Object)(object)map == (Object)null)
		{
			return false;
		}
		Transform val = map.Find("NATIVE_Ground_HillyTerrain");
		Terrain val2 = (((Object)(object)val == (Object)null) ? null : ((Component)val).GetComponent<Terrain>());
		TerrainCollider val3 = (((Object)(object)val == (Object)null) ? null : ((Component)val).GetComponent<TerrainCollider>());
		if ((Object)(object)val2 != (Object)null && (Object)(object)val3 != (Object)null && (Object)(object)val2.terrainData != (Object)null)
		{
			return (Object)(object)val3.terrainData == (Object)(object)val2.terrainData;
		}
		return false;
	}

	private unsafe void RewritePlayerSpawnPosition(ref Vector3 position, ref Quaternion rotation)
	{
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0091: Unknown result type (might be due to invalid IL or missing references)
		//IL_0096: Unknown result type (might be due to invalid IL or missing references)
		//IL_0130: Unknown result type (might be due to invalid IL or missing references)
		//IL_014d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0152: Unknown result type (might be due to invalid IL or missing references)
		//IL_0155: Unknown result type (might be due to invalid IL or missing references)
		//IL_0157: Unknown result type (might be due to invalid IL or missing references)
		//IL_015e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0163: Unknown result type (might be due to invalid IL or missing references)
		//IL_011e: Unknown result type (might be due to invalid IL or missing references)
		//IL_01df: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e1: Unknown result type (might be due to invalid IL or missing references)
		if (!applied || (Object)(object)mapRoot == (Object)null || !((Scene)(ref mapDestinationScene)).IsValid() || !((Scene)(ref mapDestinationScene)).isLoaded)
		{
			if (!ShouldUseForestForCurrentOperation() || !(position.y > 32f))
			{
				return;
			}
			Scene scene = FindLoadedTemplateScene();
			if (!IsForestTemplateScene(scene))
			{
				return;
			}
			PrimeOfficeSpawnAnchorsBeforeMapLoad(scene);
			GetPreMapFfaSpawnPose(5, out position, out rotation);
			if (++preMapSkyRootRedirectCount <= 4)
			{
				ManualLogSource obj = log;
				if (obj != null)
				{
					Vector3 val = position;
					obj.LogInfo((object)("Pre-map MovePlayerToSpawn redirect replaced Office100 with=" + ((object)(*(Vector3*)(&val))/*cast due to constrained. prefix*/).ToString() + "."));
				}
			}
			return;
		}
		Transform transform = mapRoot.transform;
		List<Transform> list = CollectForestSpawnMarkers(transform);
		if (list.Count == 0)
		{
			return;
		}
		bool flag = position.y > 32f;
		Transform val2 = null;
		if (IsPveModeEnabled())
		{
			val2 = FindMarker(transform, "Team1_Spawn_00");
		}
		else if (flag)
		{
			string requiredPrefix = ((position.x + position.z >= 0f) ? "Team1_" : "Team2_");
			val2 = FindClosestSpawnMarker(list, position, requiredPrefix);
		}
		if (val2 == null)
		{
			val2 = FindClosestSpawnMarker(list, position, null);
		}
		if ((Object)(object)val2 == (Object)null)
		{
			return;
		}
		Physics.SyncTransforms();
		Vector3 val3 = (position = GetGroundedSpawnPosition(transform, val2));
		rotation = val2.rotation;
		spawnSafetyFramesRemaining = Math.Max(spawnSafetyFramesRemaining, 18000);
		redirectedSpawnCount++;
		if (redirectedSpawnCount <= 8)
		{
			ManualLogSource obj2 = log;
			if (obj2 != null)
			{
				string[] obj3 = new string[9]
				{
					"Spawn redirect: sourceY=",
					flag ? "Office100" : "live",
					", marker=",
					((Object)val2).name,
					", destination=",
					null,
					null,
					null,
					null
				};
				Vector3 val = val3;
				obj3[5] = ((object)(*(Vector3*)(&val))/*cast due to constrained. prefix*/).ToString();
				obj3[6] = ", redirectCount=";
				obj3[7] = redirectedSpawnCount.ToString();
				obj3[8] = ".";
				obj2.LogInfo((object)string.Concat(obj3));
			}
		}
	}

	private void RewriteSelectedSpawnTransform(ref Transform selectedSpawn)
	{
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_0141: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0154: Unknown result type (might be due to invalid IL or missing references)
		//IL_010f: Unknown result type (might be due to invalid IL or missing references)
		//IL_011b: Unknown result type (might be due to invalid IL or missing references)
		if (!applied || (Object)(object)mapRoot == (Object)null || !((Scene)(ref mapDestinationScene)).IsValid() || !((Scene)(ref mapDestinationScene)).isLoaded)
		{
			Scene scene = FindLoadedTemplateScene();
			if (IsForestTemplateScene(scene) && ShouldUseForestForCurrentOperation())
			{
				PrimeOfficeSpawnAnchorsBeforeMapLoad(scene);
			}
			return;
		}
		Transform transform = mapRoot.transform;
		if ((Object)(object)selectedSpawn != (Object)null && IsTransformInside(selectedSpawn, transform))
		{
			return;
		}
		List<Transform> list = CollectForestSpawnMarkers(transform);
		if (list.Count == 0)
		{
			return;
		}
		Transform val = null;
		if ((Object)(object)selectedSpawn != (Object)null)
		{
			if (IsPveModeEnabled())
			{
				val = FindMarker(transform, "Team1_Spawn_00");
			}
			int ffaSpawnIndex = GetFfaSpawnIndex(((Object)selectedSpawn).name);
			if (ffaSpawnIndex >= 0)
			{
				val = FindMarker(transform, "FFA_Spawn_" + ffaSpawnIndex.ToString("00"));
			}
			string text = DetectSelectedSpawnTeam(selectedSpawn);
			if (val == null)
			{
				val = FindExactTeamSpawnMarker(selectedSpawn, transform);
			}
			if ((Object)(object)val == (Object)null && string.IsNullOrEmpty(text) && selectedSpawn.position.y > 32f)
			{
				text = ((selectedSpawn.position.x + selectedSpawn.position.z >= 0f) ? "Team1_" : "Team2_");
			}
			if (val == null)
			{
				val = FindClosestSpawnMarker(list, selectedSpawn.position, text);
			}
			if (val == null)
			{
				val = FindClosestSpawnMarker(list, selectedSpawn.position, null);
			}
		}
		if (IsPveModeEnabled() && val == null)
		{
			val = FindMarker(transform, "Team1_Spawn_00");
		}
		if (val == null)
		{
			val = FindMarker(transform, "FFA_Spawn_00");
		}
		if (val == null)
		{
			val = list[0];
		}
		if ((Object)(object)val == (Object)null)
		{
			return;
		}
		selectedSpawn = val;
		spawnSafetyFramesRemaining = Math.Max(spawnSafetyFramesRemaining, 18000);
		if (redirectedSpawnCount < 8)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Spawn selector redirect: marker=" + ((Object)val).name + "."));
			}
		}
	}

	private static string DetectSelectedSpawnTeam(Transform selectedSpawn)
	{
		Transform val = selectedSpawn;
		while ((Object)(object)val != (Object)null)
		{
			if (ContainsAny(((Object)val).name, "Team 1", "Team1"))
			{
				return "Team1_";
			}
			if (ContainsAny(((Object)val).name, "Team 2", "Team2"))
			{
				return "Team2_";
			}
			val = val.parent;
		}
		return null;
	}

	private static Transform FindExactTeamSpawnMarker(Transform selectedSpawn, Transform map)
	{
		if ((Object)(object)selectedSpawn == (Object)null || (Object)(object)map == (Object)null)
		{
			return null;
		}
		string text = null;
		Transform val = null;
		Transform parent = selectedSpawn.parent;
		while ((Object)(object)parent != (Object)null && (Object)(object)parent != (Object)(object)map.parent)
		{
			if (((Object)parent).name.IndexOf("Team 1 Spawns", StringComparison.OrdinalIgnoreCase) >= 0 || ((Object)parent).name.IndexOf("Team1 Spawns", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				text = "Team1";
				val = parent;
				break;
			}
			if (((Object)parent).name.IndexOf("Team 2 Spawns", StringComparison.OrdinalIgnoreCase) >= 0 || ((Object)parent).name.IndexOf("Team2 Spawns", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				text = "Team2";
				val = parent;
				break;
			}
			parent = parent.parent;
		}
		if ((Object)(object)val == (Object)null || string.IsNullOrEmpty(text))
		{
			return null;
		}
		List<Transform> list = new List<Transform>(10);
		foreach (Transform componentsInChild in ((Component)val).GetComponentsInChildren<Transform>(true))
		{
			if ((Object)(object)componentsInChild.parent == (Object)(object)val && ((Object)componentsInChild).name.StartsWith("Spawn Point", StringComparison.OrdinalIgnoreCase))
			{
				list.Add(componentsInChild);
			}
		}
		list.Sort((Transform a, Transform b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
		int num = list.IndexOf(selectedSpawn);
		if (num < 0 || num >= 10)
		{
			return null;
		}
		string markerName = text + ((num < 5) ? "_Spawn_" : "_Backup_Spawn_") + (num % 5).ToString("00");
		return FindMarker(map, markerName);
	}

	private static bool IsTransformInside(Transform child, Transform possibleAncestor)
	{
		Transform val = child;
		while ((Object)(object)val != (Object)null)
		{
			if ((Object)(object)val == (Object)(object)possibleAncestor)
			{
				return true;
			}
			val = val.parent;
		}
		return false;
	}

	private static List<Transform> CollectForestSpawnMarkers(Transform map)
	{
		List<Transform> list = new List<Transform>(46);
		if ((Object)(object)map == (Object)null)
		{
			return list;
		}
		foreach (Transform componentsInChild in ((Component)map).GetComponentsInChildren<Transform>(true))
		{
			if (((Object)componentsInChild).name.StartsWith("FFA_Spawn_", StringComparison.OrdinalIgnoreCase) || ((Object)componentsInChild).name.StartsWith("Team1_", StringComparison.OrdinalIgnoreCase) || ((Object)componentsInChild).name.StartsWith("Team2_", StringComparison.OrdinalIgnoreCase))
			{
				list.Add(componentsInChild);
			}
		}
		return list;
	}

	private static Transform FindClosestSpawnMarker(List<Transform> candidates, Vector3 origin, string requiredPrefix)
	{
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_004e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		Transform result = null;
		float num = float.MaxValue;
		foreach (Transform candidate in candidates)
		{
			if (!((Object)(object)candidate == (Object)null) && (string.IsNullOrEmpty(requiredPrefix) || ((Object)candidate).name.StartsWith(requiredPrefix, StringComparison.OrdinalIgnoreCase)))
			{
				Vector3 val = candidate.position - origin;
				float num2 = val.x * val.x + val.z * val.z;
				if (!(num2 >= num))
				{
					num = num2;
					result = candidate;
				}
			}
		}
		return result;
	}

	private void ProcessSpawnSafetyRepair()
	{
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		if (spawnSafetyFramesRemaining <= 0 || (Object)(object)mapRoot == (Object)null || !((Scene)(ref mapDestinationScene)).IsValid() || !((Scene)(ref mapDestinationScene)).isLoaded)
		{
			return;
		}
		MaintainSpawnGroundHold();
		spawnSafetyFramesRemaining--;
		if (spawnSafetyFramesRemaining % 45 != 0)
		{
			return;
		}
		TransferSpawns(mapDestinationScene, mapRoot.transform, logResult: false);
		int num = GroundAirbornePlayerControllers(mapRoot.transform);
		if (num > 0)
		{
			ManualLogSource obj = log;
			if (obj != null)
			{
				obj.LogInfo((object)("Spawn safety repair grounded airborne player controllers=" + num + "."));
			}
		}
	}

	private int GroundAirbornePlayerControllers(Transform map)
	{
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_0087: Unknown result type (might be due to invalid IL or missing references)
		List<Transform> list = CollectSpawnSafetyMarkers(map);
		if (list.Count == 0)
		{
			return 0;
		}
		int num = 0;
		HashSet<int> processed = new HashSet<int>();
		List<GameObject> gameManagerLocalPlayers = GetGameManagerLocalPlayers();
		foreach (GameObject item in gameManagerLocalPlayers)
		{
			if (spawnSafetyLocalRootDiagnostics++ < 3)
			{
				ManualLogSource obj = log;
				if (obj != null)
				{
					obj.LogInfo((object)("Spawn safety discovered GameManager local root=" + ((Object)item).name + ", position=" + ((object)item.transform.position/*cast due to constrained. prefix*/).ToString() + ", controllers=" + item.GetComponentsInChildren<CharacterController>(true).Length + "."));
				}
			}
			num += TryGroundAirborneLocalPlayerRoot(item, list, map);
			foreach (CharacterController componentsInChild in item.GetComponentsInChildren<CharacterController>(true))
			{
				num += TryGroundAirbornePlayerController(componentsInChild, list, map, knownLocalPlayer: true, processed);
			}
			CharacterController componentInParent = item.GetComponentInParent<CharacterController>();
			num += TryGroundAirbornePlayerController(componentInParent, list, map, knownLocalPlayer: true, processed);
		}
		if (gameManagerLocalPlayers.Count != 0 && lastSpawnSafetyGlobalControllerScanFrame >= 0 && Time.frameCount - lastSpawnSafetyGlobalControllerScanFrame < 180)
		{
			return num;
		}
		lastSpawnSafetyGlobalControllerScanFrame = Time.frameCount;
		foreach (CharacterController item2 in Resources.FindObjectsOfTypeAll<CharacterController>())
		{
			if (!((Object)(object)item2 == (Object)null) && LooksLikePlayer(((Component)item2).transform))
			{
				num += TryGroundAirbornePlayerController(item2, list, map, knownLocalPlayer: false, processed);
			}
		}
		return num;
	}

	private List<Transform> CollectSpawnSafetyMarkers(Transform map)
	{
		List<Transform> list = CollectForestSpawnMarkers(map);
		if (!IsPveModeEnabled())
		{
			return list;
		}
		return list.Where((Transform marker) => (Object)(object)marker != (Object)null && ((Object)marker).name.StartsWith("Team1_", StringComparison.OrdinalIgnoreCase)).ToList();
	}

	private unsafe int TryGroundAirborneLocalPlayerRoot(GameObject localPlayer, List<Transform> candidates, Transform map)
	{
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_004a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0050: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		//IL_009f: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c5: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0086: Unknown result type (might be due to invalid IL or missing references)
		//IL_0088: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f2: Unknown result type (might be due to invalid IL or missing references)
		//IL_010c: Unknown result type (might be due to invalid IL or missing references)
		//IL_010d: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)localPlayer == (Object)null || !localPlayer.activeInHierarchy)
		{
			return 0;
		}
		Transform transform = localPlayer.transform;
		Vector3 position = transform.position;
		Transform val = FindClosestSpawnMarker(candidates, position, null);
		if ((Object)(object)val == (Object)null)
		{
			return 0;
		}
		Vector3 groundedSpawnPosition = GetGroundedSpawnPosition(map, val);
		if (!(position.y > 48f) && !(position.y > groundedSpawnPosition.y + 32f) && !(position.y < groundedSpawnPosition.y - 2f))
		{
			return 0;
		}
		try
		{
			bool flag = false;
			if (!nativeLocalSpawnMoveRequested)
			{
				flag = (nativeLocalSpawnMoveRequested = TryStartNativeLocalPlayerMove(groundedSpawnPosition, val.rotation));
			}
			transform.SetPositionAndRotation(groundedSpawnPosition, val.rotation);
			ClearPlayerFallVelocity(transform);
			Physics.SyncTransforms();
			int num = NotifySmoothSyncOwnedTeleport(transform);
			spawnGroundHoldController = null;
			BeginSpawnGroundHold(transform, groundedSpawnPosition, val.rotation);
			ManualLogSource obj = log;
			if (obj != null)
			{
				string[] obj2 = new string[11]
				{
					"Spawn safety repair moved GameManager local root from=", null, null, null, null, null, null, null, null, null,
					null
				};
				Vector3 val2 = position;
				obj2[1] = ((object)(*(Vector3*)(&val2))/*cast due to constrained. prefix*/).ToString();
				obj2[2] = ", to=";
				val2 = groundedSpawnPosition;
				obj2[3] = ((object)(*(Vector3*)(&val2))/*cast due to constrained. prefix*/).ToString();
				obj2[4] = ", marker=";
				obj2[5] = ((Object)val).name;
				obj2[6] = ", nativeMoveStarted=";
				obj2[7] = flag.ToString();
				obj2[8] = ", smoothSyncTeleports=";
				obj2[9] = num.ToString();
				obj2[10] = ".";
				obj.LogInfo((object)string.Concat(obj2));
			}
			return 1;
		}
		catch (Exception ex)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)("Spawn safety repair could not move the GameManager local root: " + ex.Message));
			}
			return 0;
		}
	}

	private bool TryStartNativeLocalPlayerMove(Vector3 target, Quaternion rotation)
	{
		//IL_007d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0086: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			Type type = ResolveGameManagerInteropType();
			object obj = ((type == null) ? null : ReadReflectedMember(type, null, "instance"));
			MethodInfo methodInfo = ((type == null) ? null : AccessTools.Method(type, "MovePlayerToSpawn", new Type[2]
			{
				typeof(Vector3),
				typeof(Quaternion)
			}, (Type[])null));
			if (obj != null && !(methodInfo == null))
			{
				MonoBehaviour val = (MonoBehaviour)((obj is MonoBehaviour) ? obj : null);
				if (val != null)
				{
					object? obj2 = methodInfo.Invoke(obj, new object[2] { target, rotation });
					IEnumerator val2 = (IEnumerator)((obj2 is IEnumerator) ? obj2 : null);
					if (val2 == null)
					{
						return false;
					}
					val.StartCoroutine(val2);
					return true;
				}
			}
			return false;
		}
		catch (Exception ex)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)("Spawn safety could not start GameManager.MovePlayerToSpawn: " + ex.Message));
			}
			return false;
		}
	}

	private unsafe int TryGroundAirbornePlayerController(CharacterController controller, List<Transform> candidates, Transform map, bool knownLocalPlayer, HashSet<int> processed)
	{
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_0038: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_0052: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		//IL_0087: Unknown result type (might be due to invalid IL or missing references)
		//IL_0089: Unknown result type (might be due to invalid IL or missing references)
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0062: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0096: Unknown result type (might be due to invalid IL or missing references)
		//IL_009c: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e0: Unknown result type (might be due to invalid IL or missing references)
		//IL_010c: Unknown result type (might be due to invalid IL or missing references)
		//IL_010f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0154: Unknown result type (might be due to invalid IL or missing references)
		//IL_0155: Unknown result type (might be due to invalid IL or missing references)
		//IL_016f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0171: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)controller == (Object)null || !((Component)controller).gameObject.activeInHierarchy)
		{
			return 0;
		}
		int instanceID = ((Object)controller).GetInstanceID();
		if (!processed.Add(instanceID))
		{
			return 0;
		}
		Vector3 position = ((Component)controller).transform.position;
		Transform val = FindClosestSpawnMarker(candidates, position, null);
		if ((Object)(object)val == (Object)null)
		{
			return 0;
		}
		Vector3 val2 = val.position - position;
		if (!knownLocalPlayer && val2.x * val2.x + val2.z * val2.z > 4900f)
		{
			return 0;
		}
		Vector3 groundedSpawnPosition = GetGroundedSpawnPosition(map, val);
		if (!(position.y > 48f) && !(position.y > groundedSpawnPosition.y + 32f) && !(position.y < groundedSpawnPosition.y - 2f))
		{
			return 0;
		}
		try
		{
			bool enabled = ((Collider)controller).enabled;
			((Collider)controller).enabled = false;
			((Component)controller).transform.SetPositionAndRotation(groundedSpawnPosition, val.rotation);
			((Collider)controller).enabled = enabled;
			ClearPlayerFallVelocity(controller);
			Physics.SyncTransforms();
			int num = NotifySmoothSyncOwnedTeleport(((Component)controller).transform);
			BeginSpawnGroundHold(controller, groundedSpawnPosition, val.rotation);
			ManualLogSource obj = log;
			if (obj != null)
			{
				string[] obj2 = new string[11]
				{
					"Spawn safety repair moved ",
					knownLocalPlayer ? "GameManager.myPlayer" : "candidate player",
					" from=",
					null,
					null,
					null,
					null,
					null,
					null,
					null,
					null
				};
				Vector3 val3 = position;
				obj2[3] = ((object)(*(Vector3*)(&val3))/*cast due to constrained. prefix*/).ToString();
				obj2[4] = ", to=";
				val3 = groundedSpawnPosition;
				obj2[5] = ((object)(*(Vector3*)(&val3))/*cast due to constrained. prefix*/).ToString();
				obj2[6] = ", marker=";
				obj2[7] = ((Object)val).name;
				obj2[8] = ", smoothSyncTeleports=";
				obj2[9] = num.ToString();
				obj2[10] = ".";
				obj.LogInfo((object)string.Concat(obj2));
			}
			return 1;
		}
		catch (Exception ex)
		{
			ManualLogSource obj3 = log;
			if (obj3 != null)
			{
				obj3.LogWarning((object)("Spawn safety repair could not move a player controller: " + ex.Message));
			}
			return 0;
		}
	}

	private void BeginSpawnGroundHold(CharacterController controller, Vector3 target, Quaternion rotation)
	{
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)controller == (Object)null))
		{
			spawnGroundHoldController = controller;
			BeginSpawnGroundHold(((Component)controller).transform, target, rotation);
		}
	}

	private void BeginSpawnGroundHold(Transform playerTransform, Vector3 target, Quaternion rotation)
	{
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_001a: Unknown result type (might be due to invalid IL or missing references)
		if (!((Object)(object)playerTransform == (Object)null))
		{
			spawnGroundHoldTransform = playerTransform;
			spawnGroundHoldPosition = target;
			spawnGroundHoldRotation = rotation;
			spawnGroundHoldFrames = 60;
		}
	}

	private void MaintainSpawnGroundHold()
	{
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0043: Unknown result type (might be due to invalid IL or missing references)
		//IL_0048: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		//IL_007c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0082: Unknown result type (might be due to invalid IL or missing references)
		if (spawnGroundHoldFrames <= 0 || (Object)(object)spawnGroundHoldTransform == (Object)null)
		{
			spawnGroundHoldController = null;
			spawnGroundHoldTransform = null;
			spawnGroundHoldFrames = 0;
			return;
		}
		try
		{
			CharacterController val = spawnGroundHoldController;
			Transform val2 = spawnGroundHoldTransform;
			Vector3 val3 = val2.position - spawnGroundHoldPosition;
			if (((Vector3)(ref val3)).sqrMagnitude > 0.0001f)
			{
				bool num = (Object)(object)val != (Object)null;
				bool enabled = num && ((Collider)val).enabled;
				if (num)
				{
					((Collider)val).enabled = false;
				}
				val2.SetPositionAndRotation(spawnGroundHoldPosition, spawnGroundHoldRotation);
				if (num)
				{
					((Collider)val).enabled = enabled;
				}
			}
			ClearPlayerFallVelocity(val2);
			if (spawnGroundHoldFrames == 1)
			{
				NotifySmoothSyncOwnedTeleport(val2);
			}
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
		ClearPlayerFallVelocity(((Object)(object)controller == (Object)null) ? null : ((Component)controller).transform);
	}

	private static void ClearPlayerFallVelocity(Transform playerTransform)
	{
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		if ((Object)(object)playerTransform == (Object)null)
		{
			return;
		}
		try
		{
			Rigidbody val = ((Component)playerTransform).GetComponentInParent<Rigidbody>() ?? ((Component)playerTransform).GetComponentInChildren<Rigidbody>(true);
			if (!((Object)(object)val == (Object)null))
			{
				val.linearVelocity = Vector3.zero;
				val.angularVelocity = Vector3.zero;
			}
		}
		catch
		{
		}
	}

	private static bool HasSupportingGround(CharacterController controller, Vector3 current)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_0035: Unknown result type (might be due to invalid IL or missing references)
		foreach (RaycastHit item in (Il2CppArrayBase<RaycastHit>)(object)Physics.RaycastAll(current + Vector3.up * 0.25f, Vector3.down, 4.5f, -5, (QueryTriggerInteraction)1))
		{
			RaycastHit current2 = item;
			if (!((Object)(object)((RaycastHit)(ref current2)).collider == (Object)null) && !((Object)(object)((RaycastHit)(ref current2)).collider == (Object)(object)controller) && !IsTransformInside(((Component)((RaycastHit)(ref current2)).collider).transform, ((Component)controller).transform))
			{
				return true;
			}
		}
		return false;
	}

	private static int NotifySmoothSyncOwnedTeleport(Transform playerTransform)
	{
		if ((Object)(object)playerTransform == (Object)null)
		{
			return 0;
		}
		Transform root = playerTransform.root;
		if ((Object)(object)root == (Object)null)
		{
			return 0;
		}
		int num = 0;
		foreach (Component componentsInChild in ((Component)root).GetComponentsInChildren<Component>(true))
		{
			if ((Object)(object)componentsInChild == (Object)null)
			{
				continue;
			}
			Type type = ((object)componentsInChild).GetType();
			if (!string.Equals(type.FullName, "Smooth.SmoothSyncMirror", StringComparison.Ordinal))
			{
				continue;
			}
			try
			{
				MethodInfo methodInfo = AccessTools.Method(type, "teleportOwnedObjectFromOwner", Type.EmptyTypes, (Type[])null);
				if (!(methodInfo == null))
				{
					methodInfo.Invoke(componentsInChild, null);
					num++;
				}
			}
			catch
			{
			}
		}
		return num;
	}

	private static List<GameObject> GetGameManagerLocalPlayers()
	{
		List<GameObject> list = new List<GameObject>();
		try
		{
			Type type = ResolveGameManagerInteropType();
			if (type == null)
			{
				return list;
			}
			object obj = ReadReflectedMember(type, null, "instance");
			if (obj == null)
			{
				return list;
			}
			string[] array = new string[3] { "myPlayer", "myPlayerNetworking", "myPlayerController" };
			foreach (string memberName in array)
			{
				GameObject root = ExtractGameObject(ReadReflectedMember(type, obj, memberName));
				if (!((Object)(object)root == (Object)null) && !list.Exists((GameObject existing) => (Object)(object)existing == (Object)(object)root))
				{
					list.Add(root);
				}
			}
		}
		catch
		{
		}
		return list;
	}

	private static Type ResolveGameManagerInteropType()
	{
		if (gameManagerInteropTypeResolved)
		{
			return gameManagerInteropType;
		}
		gameManagerInteropTypeResolved = true;
		gameManagerInteropType = ResolveLoadedTypeByExactName("GameManager");
		return gameManagerInteropType;
	}

	private static object ReadReflectedMember(Type type, object owner, string memberName)
	{
		if (type == null || string.IsNullOrEmpty(memberName))
		{
			return null;
		}
		try
		{
			PropertyInfo propertyInfo = AccessTools.Property(type, memberName);
			if (propertyInfo != null)
			{
				return propertyInfo.GetValue(owner);
			}
			FieldInfo fieldInfo = AccessTools.Field(type, memberName);
			if (fieldInfo != null)
			{
				return fieldInfo.GetValue(owner);
			}
			return AccessTools.Method(type, "get_" + memberName, Type.EmptyTypes, (Type[])null)?.Invoke(owner, null);
		}
		catch
		{
			return null;
		}
	}

	private static bool TryInvokeReflectedMethod(Type type, object owner, string methodName)
	{
		if (type == null || string.IsNullOrEmpty(methodName))
		{
			return false;
		}
		try
		{
			MethodInfo methodInfo = AccessTools.Method(type, methodName, Type.EmptyTypes, (Type[])null);
			if (methodInfo == null)
			{
				return false;
			}
			methodInfo.Invoke(owner, null);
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
		{
			return false;
		}
		try
		{
			PropertyInfo propertyInfo = AccessTools.Property(type, memberName);
			if (propertyInfo != null && propertyInfo.CanWrite)
			{
				propertyInfo.SetValue(owner, value);
				return true;
			}
			FieldInfo fieldInfo = AccessTools.Field(type, memberName);
			if (fieldInfo != null)
			{
				fieldInfo.SetValue(owner, value);
				return true;
			}
			foreach (MethodInfo declaredMethod in AccessTools.GetDeclaredMethods(type))
			{
				if (string.Equals(declaredMethod.Name, "set_" + memberName, StringComparison.Ordinal) && declaredMethod.GetParameters().Length == 1)
				{
					declaredMethod.Invoke(owner, new object[1] { value });
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static GameObject ExtractGameObject(object candidate)
	{
		if (candidate == null)
		{
			return null;
		}
		GameObject val = (GameObject)((candidate is GameObject) ? candidate : null);
		if (val != null)
		{
			return val;
		}
		Component val2 = (Component)((candidate is Component) ? candidate : null);
		if (val2 != null)
		{
			return val2.gameObject;
		}
		Transform val3 = (Transform)((candidate is Transform) ? candidate : null);
		if (val3 != null)
		{
			return ((Component)val3).gameObject;
		}
		try
		{
			object? obj = AccessTools.Property(candidate.GetType(), "gameObject")?.GetValue(candidate);
			return (GameObject)((obj is GameObject) ? obj : null);
		}
		catch
		{
			return null;
		}
	}

	private static bool LooksLikePlayer(Transform transform)
	{
		Transform val = transform;
		while ((Object)(object)val != (Object)null)
		{
			if (ContainsAny(((Object)val).name, "Player", "Operator", "Character", "CMF", "Master", "Networking", "Walker"))
			{
				return true;
			}
			val = val.parent;
		}
		return false;
	}

	private void DisableTemplateStaticGeometry(Scene scene, Transform replacementRoot)
	{
		//IL_0189: Unknown result type (might be due to invalid IL or missing references)
		//IL_0190: Expected O, but got Unknown
		bool flag2 = default(bool);
		foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref scene)).GetRootGameObjects())
		{
			if ((Object)(object)item == (Object)(object)((Component)replacementRoot).gameObject)
			{
				continue;
			}
			bool flag = ContainsAny(((Object)item).name, "Spawn", "Cinemachine", "Player", "Weapon", "Camera", "Network", "Trigger", "UI", "Canvas", "Hitbox", "Audio", "Manager", "Controller", "Astar", "NavMesh");
			int num = 0;
			int num2 = 0;
			foreach (Renderer componentsInChild in item.GetComponentsInChildren<Renderer>(true))
			{
				if (!flag || LooksLikeTemplateStatic(((Object)((Component)componentsInChild).gameObject).name))
				{
					if (componentsInChild.enabled)
					{
						num++;
					}
					componentsInChild.enabled = false;
				}
			}
			foreach (Collider componentsInChild2 in item.GetComponentsInChildren<Collider>(true))
			{
				if (!flag || LooksLikeTemplateStatic(((Object)((Component)componentsInChild2).gameObject).name))
				{
					if (componentsInChild2.enabled)
					{
						num2++;
					}
					componentsInChild2.enabled = false;
				}
			}
			ManualLogSource val = log;
			if (val != null)
			{
				BepInExInfoLogInterpolatedStringHandler val2 = new BepInExInfoLogInterpolatedStringHandler(82, 4, ref flag2);
				if (flag2)
				{
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral("Template cleanup root=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<string>(((Object)item).name);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", keepGameplayRoot=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<bool>(flag);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", disabledRenderers=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(num);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(", disabledColliders=");
					((BepInExLogInterpolatedStringHandler)val2).AppendFormatted<int>(num2);
					((BepInExLogInterpolatedStringHandler)val2).AppendLiteral(".");
				}
				val.LogInfo(val2);
			}
		}
	}

	private void DisableTemplateBoundaryRedirectors(Scene scene, Transform replacementRoot)
	{
		if (!((Scene)(ref scene)).IsValid() || !((Scene)(ref scene)).isLoaded)
		{
			return;
		}
		int num = 0;
		foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref scene)).GetRootGameObjects())
		{
			if ((Object)(object)item == (Object)null || (Object)(object)item == (Object)(object)((Component)replacementRoot).gameObject)
			{
				continue;
			}
			foreach (Component componentsInChild in item.GetComponentsInChildren<Component>(true))
			{
				if ((Object)(object)componentsInChild == (Object)null || !ContainsAny((((Object)(object)componentsInChild.gameObject == (Object)null) ? string.Empty : ((Object)componentsInChild.gameObject).name) + " " + (((object)componentsInChild).GetType().FullName ?? ((object)componentsInChild).GetType().Name), "OutOfBounds", "Out Of Bounds", "KillZone", "KillVolume", "ReturnToSpawn", "Return Spawn", "RespawnZone", "RespawnVolume", "TeleportToSpawn", "Teleport To Spawn", "EdgeLimit", "MapLimit"))
				{
					continue;
				}
				Collider val = (Collider)(object)((componentsInChild is Collider) ? componentsInChild : null);
				if (val != null)
				{
					if (val.enabled)
					{
						val.enabled = false;
						num++;
					}
					continue;
				}
				Behaviour val2 = (Behaviour)(object)((componentsInChild is Behaviour) ? componentsInChild : null);
				if (val2 != null && val2.enabled)
				{
					val2.enabled = false;
					num++;
				}
			}
		}
		ManualLogSource obj = log;
		if (obj != null)
		{
			obj.LogInfo((object)("Template boundary redirector cleanup disabled components=" + num + "."));
		}
	}

	private void ConfigureCollisionOnlyForestBoundaries(Transform forestRoot)
	{
		if ((Object)(object)forestRoot == (Object)null)
		{
			return;
		}
		int num = 0;
		int num2 = 0;
		foreach (Transform componentsInChild in ((Component)forestRoot).GetComponentsInChildren<Transform>(true))
		{
			if ((Object)(object)componentsInChild == (Object)null || !((Object)componentsInChild).name.StartsWith("COL_Boundary_", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			num++;
			foreach (Collider componentsInChild2 in ((Component)componentsInChild).GetComponentsInChildren<Collider>(true))
			{
				if (!((Object)(object)componentsInChild2 == (Object)null))
				{
					componentsInChild2.enabled = true;
					componentsInChild2.isTrigger = false;
					num2++;
				}
			}
		}
		ManualLogSource obj = log;
		if (obj != null)
		{
			obj.LogInfo((object)("Forest boundary contract: collisionOnly=true, triggerColliders=0, walls=" + num + ", colliders=" + num2 + ", spawnRedirect=false."));
		}
	}

	private static bool LooksLikeTemplateStatic(string name)
	{
		return !ContainsAny(name, "Spawn", "Cinemachine", "Player", "Weapon", "Camera", "Network", "Trigger", "UI", "Canvas", "Hitbox");
	}

	private static GameObject FindRoot(Scene scene, string name)
	{
		foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref scene)).GetRootGameObjects())
		{
			if (((Object)item).name.Equals(name, StringComparison.OrdinalIgnoreCase))
			{
				return item;
			}
		}
		return null;
	}

	private static GameObject FindFirstNamed(Scene scene, string name)
	{
		foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref scene)).GetRootGameObjects())
		{
			foreach (Transform componentsInChild in item.GetComponentsInChildren<Transform>(true))
			{
				if (((Object)componentsInChild).name.Equals(name, StringComparison.OrdinalIgnoreCase) && ((Component)componentsInChild).GetComponentsInChildren<Renderer>(true).Length > 0)
				{
					return ((Component)componentsInChild).gameObject;
				}
			}
		}
		return null;
	}

	private static Transform FindTransform(Scene scene, string name)
	{
		foreach (GameObject item in (Il2CppArrayBase<GameObject>)(object)((Scene)(ref scene)).GetRootGameObjects())
		{
			if (((Object)item).name.Equals(name, StringComparison.OrdinalIgnoreCase))
			{
				return item.transform;
			}
			foreach (Transform componentsInChild in item.GetComponentsInChildren<Transform>(true))
			{
				if (((Object)componentsInChild).name.Equals(name, StringComparison.OrdinalIgnoreCase))
				{
					return componentsInChild;
				}
			}
		}
		return null;
	}

	private static bool ContainsAny(string value, params string[] needles)
	{
		foreach (string value2 in needles)
		{
			if ((value ?? string.Empty).Contains(value2, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		return false;
	}
}
