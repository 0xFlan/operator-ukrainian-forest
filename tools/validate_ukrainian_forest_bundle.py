from __future__ import annotations

import hashlib
import json
import re
import sys
from pathlib import Path

import UnityPy


ROOT = Path(__file__).resolve().parents[1]
BUNDLE = ROOT / "source" / "runtime_bundle_project" / "Builds" / "operator_ukrainian_forest"
PREFAB = ROOT / "source" / "runtime_bundle_project" / "Assets" / "Maps" / "UkrainianForest" / "UkrainianForestMap.prefab"
STANDALONE_SCENE = ROOT / "source" / "runtime_bundle_project" / "Assets" / "Maps" / "UkrainianForest" / "Scenes" / "UkrainianForest.unity"
BUILD_NOTES = ROOT / "source" / "runtime_bundle_project" / "Builds" / "operator_ukrainian_forest.build.txt"
# The Office-derived core remains 34x96m. Players may walk within the 70x140m
# boundary hills before the invisible wall. A larger native TerrainData apron
# continues the same terrain layers beyond that wall before exterior rendering
# begins, so the player never sees an abrupt material-system handoff.
TERRAIN_VERIFY_REPORT = BUNDLE.with_name(BUNDLE.name + ".terrain-verify.txt")
EXPECTED_CORE_WIDTH_METERS = 34
EXPECTED_CORE_LENGTH_METERS = 96
EXPECTED_COLLISION_WIDTH_METERS = 70
EXPECTED_COLLISION_LENGTH_METERS = 140
EXPECTED_NATIVE_TERRAIN_WIDTH_METERS = 94
EXPECTED_NATIVE_TERRAIN_LENGTH_METERS = 168
EXPECTED_TERRAIN_VISUAL_APRON_X_METERS = 12
EXPECTED_TERRAIN_VISUAL_APRON_Z_METERS = 14
EXPECTED_HEIGHTMAP_RESOLUTION = 1025
EXPECTED_ALPHAMAP_RESOLUTION = 1024
EXPECTED_DIRECT_TREES = 96
EXPECTED_DIRECT_BUSHES = 118
EXPECTED_DIRECT_GRASS = 3600
EXPECTED_DIRECT_ROCKS = 20
EXPECTED_DIRECT_BOULDERS = 14
EXPECTED_DIRECT_SANDBAGS = 3
EXPECTED_PERIMETER_TREES = 180
EXPECTED_PERIMETER_BUSHES = 156
EXPECTED_PVE_ENEMY_CANDIDATES = 240
EXPECTED_PVE_HVT_CANDIDATES = 4
EXPECTED_PVE_MIN_ENEMIES = 10
EXPECTED_PVE_MAX_ENEMIES = 60
EXPECTED_PVE_MINIMUM_PLANAR_SEPARATION_METERS = 2.0
EXPECTED_SURFACE_RENDERERS = ("NATIVE_Ground_HillyTerrain", "NATIVE_Exterior_ForestedFoothills")
EXPECTED_RENDER_TERRAIN_TEXTURE_DIMENSIONS = {
    "UkrainianForest_ExpandedTerrainBlend": (2048, 4096),
    "UkrainianForest_ExpandedTerrainNormal": (2048, 4096),
    "UkrainianForest_ExteriorTerrainBlend": (2048, 4096),
    "UkrainianForest_ExteriorTerrainNormal": (2048, 4096),
}
# These are numerical data textures, not artwork: deliberately linear,
# readable, uncompressed and mip-less so runtime TerrainData reconstruction
# cannot lose a height or TerrainLayer weight sample.
EXPECTED_RUNTIME_TERRAIN_PAYLOADS = {
    "UkrainianForest_ExpandedHeight_RG16": (1025, 1025),
    "UkrainianForest_ExpandedSurfaceWeights_RGB": (1024, 1024),
}
REQUIRED_NATIVE_TERRAIN_LAYER_TEXTURES = {
    "Floor_Grass_BaseColor": (1024, 1024, True),
    "Dirt_0": (512, 512, True),
    "Floor_Rock_Gray_BaseColor": (1024, 1024, True),
    "Floor_Grass_Normal": (1024, 1024, False),
    "Floor_Rock_Gray_Normal": (1024, 1024, False),
}
NATIVE_MATERIAL_DIRECTORY = ROOT / "source" / "runtime_bundle_project" / "Assets" / "OperatorNativeAssets" / "Material"
PINE_MATERIAL_DIRECTORY = ROOT / "source" / "runtime_bundle_project" / "Assets" / "OperatorNativeAssets" / "UkrainianPineCandidate" / "Materials"
PINE_NEEDLE_TEXTURE_META = ROOT / "source" / "runtime_bundle_project" / "Assets" / "OperatorNativeAssets" / "UkrainianPineCandidate" / "Source" / "Pine_leaves_4K.png.meta"
PINE_RAW_MATERIAL_SOURCE_DIRECTORY = ROOT / "source" / "runtime_bundle_project" / "Assets" / "OperatorNativeAssets" / "UkrainianPineCandidate" / "Source"
RUNTIME_PROXY_DIRECTORY = ROOT / "source" / "runtime_bundle_project" / "Assets" / "Maps" / "UkrainianForest" / "Materials" / "RuntimeSafeNative"
_RUNTIME_SOURCE_CANDIDATES = (
    ROOT
    / "_public_release"
    / "operator-ukrainian-forest"
    / "source"
    / "runtime"
    / "OperatorUkrainianForestPlugin.cs",
    ROOT / "source" / "runtime" / "OperatorUkrainianForestPlugin.cs",
)
RUNTIME_SOURCE = next(
    (path for path in _RUNTIME_SOURCE_CANDIDATES if path.is_file()),
    _RUNTIME_SOURCE_CANDIDATES[-1],
)
PACKAGE_MANIFEST = ROOT / "source" / "operator_map_packages" / "community.ukrainian-forest" / "operator-map-package.json"
_MODDED_OPERATIONS_SOURCE_CANDIDATES = (
    ROOT
    / "_public_release"
    / "operator-modded-operations"
    / "src"
    / "OperatorModdedOperations"
    / "CerberusNativeTabFix.cs",
    ROOT / "source" / "runtime_native_tab_fix" / "CerberusNativeTabFix.cs",
    ROOT.parent
    / "operator-modded-operations"
    / "src"
    / "OperatorModdedOperations"
    / "CerberusNativeTabFix.cs",
)
MODDED_OPERATIONS_SOURCE = next(
    (path for path in _MODDED_OPERATIONS_SOURCE_CANDIDATES if path.is_file()),
    _MODDED_OPERATIONS_SOURCE_CANDIDATES[0],
)
BUILDER_SOURCE = ROOT / "source" / "runtime_bundle_project" / "Assets" / "Editor" / "BuildHillyUkrainianForestBundle.cs"
NATIVE_ASSET_LOADER_SOURCE = ROOT / "source" / "runtime" / "NativeAssetBundleLoader.cs"
PVP_MAP_VOLUME_AUDIT_TOOL = ROOT / "tools" / "audit_pvp_map_volume_profile.py"
# Exact external LUT referenced by the installed PVP-map Global Volume
# Profile (`AgX - Powerful`, sharedassets3 path 1776).  It is a real 32^3
# linear RGBAHalf Texture3D, not a generated color-grade substitute.
EXPECTED_PVP_MAP_TONEMAP_LUT = {
    "name": "PVPMap_AgX_Powerful_LUT",
    "width": 32,
    "height": 32,
    "depth": 32,
    # Unity serializes the Texture3D as GraphicsFormat
    # R16G16B16A16_SFloat (48) even though the builder creates it from
    # TextureFormat.RGBAHalf.  Validate the serialized bundle value.
    "format": 48,
    "mipCount": 1,
    "colorSpace": 0,
}
# These are the exact direct-playable foliage assets. Each original source
# material has an authored normal map; the Standard bundle proxy must retain
# it in _BumpMap so the runtime BotD shader repair can bind it to _NormalMap.
REQUIRED_NORMAL_PROXY_SOURCES = {
    "Oak_White_Desktop_Forest_Mat": NATIVE_MATERIAL_DIRECTORY / "Oak_White_Desktop_Forest_Mat.mat",
    "Oak_White_Desktop_Field_4_Mat": NATIVE_MATERIAL_DIRECTORY / "Oak_White_Desktop_Field_4_Mat.mat",
    "Oak_White_Desktop_Field_5_Mat": NATIVE_MATERIAL_DIRECTORY / "Oak_White_Desktop_Field_5_Mat.mat",
    "Bush_Barberry_Desktop_2_Mat": NATIVE_MATERIAL_DIRECTORY / "Bush_Barberry_Desktop_2_Mat.mat",
    "Bush_Barberry_Desktop_3_Mat": NATIVE_MATERIAL_DIRECTORY / "Bush_Barberry_Desktop_3_Mat.mat",
    "Juniper_Bush_01_Low_BakedWind": NATIVE_MATERIAL_DIRECTORY / "Juniper_Bush_01_Low_BakedWind.mat",
    "MixedGrass afghan": NATIVE_MATERIAL_DIRECTORY / "MixedGrass afghan.mat",
    "Pine_Needle": PINE_MATERIAL_DIRECTORY / "Pine_Needle.mat",
    "pine_bark": PINE_MATERIAL_DIRECTORY / "pine_bark.mat",
    "Trunk_pine_var4": PINE_MATERIAL_DIRECTORY / "Trunk_pine_var4.mat",
}
REQUIRED_NATIVE_NORMAL_ASSETS = (
    "oak_white_desktop_forest_normal.png",
    "oak_white_desktop_field_4_normal.png",
    "oak_white_desktop_field_5_normal.png",
    "bush_barberry_desktop_2_normal.png",
    "juniper_bush_01_normal.png",
    "mixedgrass_nm.png",
)
# Player-camera QA rejected the legacy pine_004 transport as visually bare.
# These exact complete native LOD0 families and their full material/texture
# closure are now the only approved playable/perimeter conifers.
REQUIRED_FULL_CROWN_PINE_TEXTURES = {
    "Pine_leaves_4K": (4096, 4096),
    "Pine_Leaves_normal": (2048, 2048),
    "Pine_Leaves_Mask": (1024, 1024),
    "Texture_Bark_pine_BaseColor1": (1024, 2048),
    "Texture_Bark_pine_Normal": (1024, 2048),
    "Texture_Bark_pine_MaskMap": (1024, 2048),
    "Trunk_var_4_basecolor": (4096, 4096),
    "Trunk_var_4_normal": (4096, 4096),
    "Trunk_var_4_Mask": (4096, 4096),
}
REQUIRED_COMPLETE_PINE_MESHES = {
    "Pine_var10_LOD0": {"vertices": 22963, "indices": 101838, "submeshes": 3, "minimum_height": 16.8},
    "Pine_var11_LOD0": {"vertices": 23151, "indices": 104028, "submeshes": 3, "minimum_height": 14.2},
}
REQUIRED_PINE_MATERIALS = (
    "NATIVE_PROXY_Pine_Needle",
    "NATIVE_PROXY_pine_bark",
    "NATIVE_PROXY_Trunk_pine_var4",
)
REQUIRED_PINE_RAW_MATERIAL_STATES = {
    "Pine_Needle": {
        "asset": "assets/operatornativeassets/ukrainianpinecandidate/source/pine_needle.raw.yaml",
        "file": PINE_RAW_MATERIAL_SOURCE_DIRECTORY / "Pine_Needle.raw.yaml",
        "fragments": ("m_Name: Pine_Needle", "_ALPHATEST_ON", "_BaseColorMap", "_AlphaCutoff: 0.6"),
    },
    "pine_bark": {
        "asset": "assets/operatornativeassets/ukrainianpinecandidate/source/pine_bark.raw.yaml",
        "file": PINE_RAW_MATERIAL_SOURCE_DIRECTORY / "pine_bark.raw.yaml",
        "fragments": ("m_Name: pine_bark", "_COVERING_POSITION_OBJECT_UV0", "_Covering_sm: 0", "_Tilling: {r: 1, g: 1"),
    },
    "Trunk_pine_var4": {
        "asset": "assets/operatornativeassets/ukrainianpinecandidate/source/trunk_pine_var4.raw.yaml",
        "file": PINE_RAW_MATERIAL_SOURCE_DIRECTORY / "Trunk_pine_var4.raw.yaml",
        "fragments": ("m_Name: Trunk_pine_var4", "_DOUBLESIDED_ON", "_Covering_sm: 0", "_T_Snow_sm: 0"),
    },
}
EXPECTED_FULL_CROWN_PINE_RENDERER_MATERIALS = [
    "NATIVE_PROXY_Pine_Needle",
    "NATIVE_PROXY_pine_bark",
    "NATIVE_PROXY_Trunk_pine_var4",
]
REQUIRED_PINE_MATERIAL_RUNTIME_SOURCE_FRAGMENTS = (
    'PineNeedleRawMaterialAssetName =',
    'NativeSeedMeshTreeBarkShaderName = "Shader Graphs/SeedMesh_Tree_Bark"',
    '"assets/operatornativeassets/ukrainianpinecandidate/source/pine_needle.raw.yaml"',
    '"assets/operatornativeassets/ukrainianpinecandidate/source/pine_bark.raw.yaml"',
    '"assets/operatornativeassets/ukrainianpinecandidate/source/trunk_pine_var4.raw.yaml"',
    'var transportedPineOpaque =',
    'sourceProfileName.Equals("pine_bark", StringComparison.OrdinalIgnoreCase)',
    'sourceProfileName.Equals("Trunk_pine_var4", StringComparison.OrdinalIgnoreCase)',
    'return Shader.Find(NativeSeedMeshTreeBarkShaderName)',
    'CopyMaterialTexture(source, destination, "_NormalMap", "_NormalMap", "_BumpMap", "Normal_vegetation");',
    'CopyMaterialTexture(source, destination, "_MaskMap", "_MaskMap", "_MetallicGlossMap", "mask_vegetation");',
    'SetMaterialFloat(destination, "Normal_intensity_vegetation", 1f);',
    'SetMaterialFloat(destination, "Wind_vegetation_sm", 1f);',
    'SetMaterialFloat(destination, "_Wind_Multiply_sm", 1f);',
    'SetMaterialFloat(destination, "Vector1_DDCDCAD2", trunk ? 0f : 1f);',
    'SetMaterialFloat(destination, "Vector1_16F2F1E4", trunk ? 0f : 0.186f);',
    'SetMaterialFloat(destination, "Vector1_813F3AD6", trunk ? 0f : -1f);',
    'SetMaterialFloat(destination, "_Wetness_sm", 0f);',
    'SetMaterialFloat(destination, "_Vertex_AO_sm", 0f);',
    'SetMaterialFloat(destination, "_cutoff", 0.25f);',
    'SetMaterialKeyword(destination, "_ASSET_TYPE_COMMON", true);',
    'SetMaterialKeyword(destination, "_COVERING_POSITION_OBJECT_UV0", true);',
    'SetMaterialKeyword(destination, "_UV_SET_UV0", true);',
    'SetMaterialKeyword(destination, "_NORMALMAPSPACE_TANGENT_SPACE", false);',
)
FORBIDDEN_PINE_MATERIAL_RUNTIME_SOURCE_FRAGMENTS = (
    'ApplyBundledRawPineMaterialState(raw.name, live);',
)
REQUIRED_PINE_MATERIAL_BUILDER_SOURCE_FRAGMENTS = (
    'PineNeedleBaseColorFileName = "Pine_leaves_4K.png"',
    "PineNeedleAlphaCoverageReference = 0.6f",
    "importer.mipMapsPreserveCoverage = true;",
    "importer.alphaTestReferenceValue = PineNeedleAlphaCoverageReference;",
    'NativeAssetRoot + "/UkrainianPineCandidate/Materials/Pine_Needle.mat"',
    'NativeAssetRoot + "/UkrainianPineCandidate/Materials/pine_bark.mat"',
    'NativeAssetRoot + "/UkrainianPineCandidate/Materials/Trunk_pine_var4.mat"',
    'NativeAssetRoot + "/UkrainianPineCandidate/Source/Pine_Needle.raw.yaml"',
    'NativeAssetRoot + "/UkrainianPineCandidate/Source/pine_bark.raw.yaml"',
    'NativeAssetRoot + "/UkrainianPineCandidate/Source/Trunk_pine_var4.raw.yaml"',
    'AssetDatabase.LoadAssetAtPath<TextAsset>(rawMaterialStatePath)',
    'assetNames.Add(rawMaterialStatePath);',
    'name.IndexOf("Bark", StringComparison.OrdinalIgnoreCase) >= 0',
    'name.IndexOf("Trunk", StringComparison.OrdinalIgnoreCase) >= 0',
)
# OPERATOR's own barberry prefabs carry dormant CapsuleCollider children on
# layer 18. EyesAI includes that named layer in its LOS mask. The Forest
# runtime restores the authored triggers so vegetation supplies sight cover
# without adding player/character collision or touching a vanilla scene.
REQUIRED_FOREST_VEGETATION_SIGHT_SOURCE_FRAGMENTS = (
    "ConfigureForestVegetationVisionBlockers(mapRoot.transform);",
    "ForestPlayableBarberrySightBlockers = 79",
    "ForestPerimeterBarberrySightBlockers = 104",
    'LayerMask.NameToLayer("AI_VisionBlock")',
    '!node.name.Equals("AI Collider", StringComparison.OrdinalIgnoreCase)',
    "collider.isTrigger = true;",
    "node.gameObject.SetActive(true);",
    "Forest vegetation sight cover enabled:",
    "ForestExpectedVegetationSightBlockers",
)
REQUIRED_PVE_AI_PROFILE_FRAMEWORK_SOURCE_FRAGMENTS = (
    "operation.Operation.PveAiProfile",
    "ConfigureStandaloneBotDetails(details, pveAiProfile);",
    "details.DetectionRange = profile?.DetectionRangeMeters ?? 72f;",
    "details.FOV = profile?.FieldOfViewDegrees ?? 105f;",
    "details.maxEffectiveRange = profile?.MaximumEffectiveRangeMeters ?? 90f;",
    "details.WanderDistance = profile?.WanderDistanceMeters ?? 18;",
    "details.useComms = profile?.UseComms ?? true;",
    "details.DoesCounterSuppression = profile?.CounterSuppression ?? true;",
    "FormatPveAiProfile(pveAiProfile)",
)
# Static guard for the concrete OPERATOR spawn path. The scene callback must
# run before GameManager consumes PVP Office's cached marker positions, and
# the PvpGameode/FFA round paths must reapply the same grounded contract for
# first spawn and respawn. This proves the hooks are present in source; a
# normal PVP session remains required to prove their live execution.
REQUIRED_SPAWN_HANDOFF_SOURCE_FRAGMENTS = (
    "GameManagerSceneLoadedPrefix",
    "GameModeSpawnPrefix",
    '"PvpGameode"] = new[]',
    '"Server_AllPlayersLoaded", "StartNewRound", "WaitForStartRound",',
    '"FFA"] = new[]',
    '"SpawnSinglePlayer", "RespawnTimer"',
    'PrepareGameModeSpawnPath("GameManager.OnSceneLoaded", scene)',
    'PrepareGameModeSpawnPath("PvpGameode/FFA spawn phase", default)',
    "Game-mode spawn handoff applied: source=",
    'ResolveLoadedTypeByExactName("PlayerMaster")',
    '"SetPlayerSpawnedObject", "RPCSpawnPlayer", "OnPlayerObjectSet"',
    'AccessTools.Method(playerMasterType, playerMasterMethodName)',
    'ResolveLoadedTypeByExactName("PlayerNetworking")',
    'AccessTools.Method(playerNetworkingType, "OnStartClient", Type.EmptyTypes)',
    "NetworkPlayerObjectReadyPostfix",
    "GroundLateNetworkPlayerObjectInstance(networkOwner)",
    "IsOwnedNetworkPlayerObject(networkOwner)",
    "Late network-player spawn guard moved owned root",
    "ResetStandalonePlayerHandoffState(clearDestinationScene: false);",
    "ResetStandalonePlayerHandoffState(clearDestinationScene: true);",
    "HasReadyStandaloneTerrain(mapRoot.transform)",
    "if (standaloneTemplate)",
    "Never move its player to the donor Office fallback",
    "current.y < target.y - 2f",
    "ResolveGameManagerInteropType()",
    "gameManagerInteropTypeResolved",
    'gameManagerInteropType = ResolveLoadedTypeByExactName("GameManager");',
)
# The standalone framework must use the same one-based team IDs as the shipped
# PvpGameode lists and PlayerMaster.TeamIdentifier. A 0/1 mapping sends Team 1
# to the opposing side and gives Team 2 no native SpawnPoint match.
REQUIRED_STANDALONE_TEAM_SPAWN_SOURCE_FRAGMENTS = (
    "spawn.Team = teamTwo ? 2 : 1;",
    "pvpTeamId = player.MyTeamIdentifier?.TeamID ?? 0;",
    "if (pvpTeamId != 1 && pvpTeamId != 2)",
    "PvpMarkerMatchesTeam(assigned, pvpTeamId)",
    "markers.Where(marker => PvpMarkerMatchesTeam(marker, pvpTeamId))",
)
# The standalone StandardPVP owner must preserve the shipped PvpGameode state
# machine. A plain GameMode plus correct positions does not own the retail
# round clock, team caches, score SyncVars, freeze/respawn sequence, or result
# presentation. These fragments are release-critical static evidence; the
# two-peer physical gate remains separate.
REQUIRED_NATIVE_PVP_OWNER_SOURCE_FRAGMENTS = (
    "StandalonePvpGameMode : PvpGameode",
    "base.OnStartClient();",
    "base.Server_AllPlayersLoaded();",
    "pvp.Team1SpawnPoints = team1;",
    "pvp.Team2SpawnPoints = team2;",
    "pvp.MaxRounds = 13;",
    "pvp.RoundsToWin = 7;",
    "pvp.RoundTime = 120;",
    "ConfigureStandalonePvpPresentation(operation, bootstrapRoot, pvp);",
    "pvp.bluforSpawn = CreatePvpClipArray(silence, 3);",
    "pvp.opforRoundDraw = CreatePvpClipArray(silence, 1);",
    'pvp.FadeOut = "FadeOut";',
    'pvp.FadeIn = "FadeIn";',
    "PvpGameode.instance = pvp;",
    "operation.NativePvpLifecycleActive = nativePvpLifecycle;",
    "if (!operation.NativePvpLifecycleActive)",
    "if (gameMode != null && PvpGameode.instance == gameMode)",
)
# The large map prefab must begin its non-blocking native request when the
# OperationsManager singleton publishes PVP Office, before that scene becomes
# player-visible. Direct Harmony prefixes on operation methods are excluded:
# they caused a native UnityPlayer access violation during menu startup. The
# request is adopted only once the real Office scene is live. Static checks
# protect that narrow presentation/performance boundary; a normal PVP session
# remains required to prove the log sequence and rendered result.
REQUIRED_OPERATION_PREFETCH_SOURCE_FRAGMENTS = (
    "ObserveOperationPrefabPrefetch()",
    'operationPrefetchOperationsType = AccessTools.TypeByName("OperationsManager");',
    'ReadReflectedMember(operationsType, null, "singleton")',
    'ReadReflectedMember(singleton.GetType(), singleton, "currentScene")',
    'QueueForestPrefabPrefetch(sceneName, "OperationsManager.currentScene poll")',
    "StartOperation/CMD/Debug Harmony prefixes produced a native",
    "ProcessForestPrefabPrefetch();",
    "TryAdoptForestPrefabPrefetch()",
    "Forest prefab prefetch started:",
    "Forest prefab prefetch adopted by PVP Office:",
    'CancelForestPrefabPrefetch("prefetch safety timeout")',
)
FORBIDDEN_OPERATION_PREFETCH_SOURCE_FRAGMENTS = (
    "OperationStartPrefix",
    "QueueOperationForestPrefabPrefetch",
    "harmony.Patch(operationMethod, prefix: new HarmonyMethod(operationPrefetchPrefix));",
)
FORBIDDEN_MAP_LOCAL_CERBERUS_CALLS = (
    "ProcessModdedCerberusUi();",
)
# A forest map must use the target map's actual solar-owner path: an active
# VectorTimeOfDay/SunLight when that controller owns the target scene, or the
# existing static Nice Sun HDRP root when the scene is static. The PVP Office
# static path uses the exact high-day PVP Woods Warehouse record and the exact
# PVP-map night moon/ambient records when 0200 is selected. These source checks make
# that ownership contract regressible; live capture still verifies the
# rendered result after a normal game load.
REQUIRED_NATIVE_LIGHTING_SOURCE_FRAGMENTS = (
    'OfficialStaticSunName = "Nice Sun"',
    'OfficialHighDaySunSourceScene = "PVP Woods Warehouse"',
    'OfficialHighDaySunElevationDegrees = 12.88f',
    'OfficialHighDaySunLux = 30000f',
    'OfficialHighDaySunColorTemperatureKelvin = 5500f',
    'OfficialHighDaySunBounceIntensity = 5f',
    '0.115319036f, 0.019461127f, 0.118037127f, 0.986098409f',
    'OfficialNightMoonLux = 40f',
    'OfficialNightAmbientLux = 3500f',
    'OfficialNightMoonRotation = new Quaternion(',
    'OfficialNightAmbientRotation = new Quaternion(',
    'AccessTools.TypeByName("VectorTimeOfDay")',
    'ReadReflectedMember(timeOfDayType, null, "singleton")',
    'ReadReflectedMember(controllerType, controller, "SunLight")',
    'ReadReflectedMember(controllerType, controller, "SunData")',
    "nativeSun.gameObject.scene.handle != targetScene.handle",
    "TryFindOfficialStaticSun(scene, out nativeSun, out nativeSunData, out componentChain)",
    'var owner = nativeSun == null ? null : "OPERATOR VectorTimeOfDay";',
    'owner = "OPERATOR static Nice Sun"',
    'ApplyOfficialHighDayStaticSunProfile(scene, nativeSun, nativeSunData)',
    'CreateOfficialNightAmbient(map)',
    'requestedClock = moddedOperationTimeHours < 6f ? "02:00" : "11:00"',
    'RefreshOfficialStaticSunShadowContracts(nativeSun.gameObject)',
    "RenderSettings.sun = nativeSun;",
    'new GameObject("MOD_UkrainianForest_FallbackSun")',
    'SuppressNativeMaterialSourcePresentation(sourceScene);',
)
REQUIRED_PVP_MAP_VOLUME_SOURCE_FRAGMENTS = (
    'ForestPvpMapTonemapLutAssetName = "assets/operatornativeassets/texture3d/pvpmap_agx_powerful_lut.asset"',
    "LoadPvpMapTonemapLut()",
    "NativeAssetBundleLoader.LoadTexture3D(bundle, ForestPvpMapTonemapLutAssetName",
    "tonemapping.lutTexture.Override(pvpMapTonemapLut);",
    "tonemapping.useFullACES.Override(night);",
    "exposure.meteringMode.Override(MeteringMode.CenterWeighted);",
    "exposure.fixedExposure.Override(night ? 8.32f : 10f);",
    "exposure.compensation.Override(night ? -1.35f : 0f);",
    "exposure.limitMin.Override(night ? 11.660274f : 8.5f);",
    "exposure.limitMax.Override(night ? 12.358905f : 11f);",
    "exposure.adaptationSpeedDarkToLight.Override(night ? 3f : 0.5f);",
    "exposure.adaptationSpeedLightToDark.Override(night ? 3f : 0.5f);",
    "bloom.intensity.Override(night ? 0.359f : 0.03f);",
    "bloom.threshold.Override(0.900f);",
    "bloom.scatter.Override(night ? 0.866f : 0.893f);",
    "bloom.quality.Override(3);",
    "bloom.anamorphic.Override(night);",
    "bloom.m_Resolution.Override(BloomResolution.Half);",
    "bloom.m_HighQualityPrefiltering.Override(false);",
    "bloom.m_HighQualityFiltering.Override(false);",
    "lensFlare.intensity.Override(night ? 1f : 0.5f);",
    "lensFlare.streaksIntensity.Override(night ? 1f : 1.55f);",
    "lensFlare.streaksLength.Override(night ? 0.091f : 0.022f);",
    "lensFlare.chromaticAbberationIntensity.Override(0.6f);",
    "colorAdjustments.postExposure.Override(night ? -1.05f : -0.3f);",
    "colorAdjustments.contrast.Override(30f);",
    "colorAdjustments.saturation.Override(night ? -22f : -15f);",
    "whiteBalance.temperature.Override(night ? 10f : -3.6f);",
    "whiteBalance.tint.Override(night ? 10f : -8.6f);",
    "indirect.indirectDiffuseLightingMultiplier.Override(2f);",
    "var shadowSettings = profile.Add<HDShadowSettings>(false);",
    "shadowSettings.maxShadowDistance.Override(night ? 200f : 125f);",
    "shadowSettings.cascadeShadowSplit0.Override(0.05f);",
    "var liftGammaGain = profile.Add<LiftGammaGain>(false);",
    "liftGammaGain.lift.Override(new Vector4(1f, 1f, 1f, night ? 0.018338092f : 0.00827304f));",
    "liftGammaGain.gamma.Override(new Vector4(1f, 1f, 1f, night ? -0.11919764f : -0.09100296f));",
    "liftGammaGain.gain.Override(new Vector4(1f, 1f, 1f, night ? 0.045845274f : 0.09100296f));",
    "var shadowsMidtonesHighlights = profile.Add<ShadowsMidtonesHighlights>(false);",
    "shadowsMidtonesHighlights.shadows.Override(new Vector4(0.95f, 0.99583334f, 1f, 0f));",
    "shadowsMidtonesHighlights.midtones.Override(new Vector4(0.95f, 0.98416668f, 1f, 0f));",
    'Forest HDRP vanilla " + (night ? "PVP-map night" : "PVP Woods Warehouse day") + " profile configured:',
)
REQUIRED_PVP_MAP_VOLUME_AUDIT_RUNTIME_FRAGMENTS = (
    "var profile = volume.sharedProfile ?? volume.profile;",
    "DescribeOfficialVolumeParameters(component)",
    'values.Add(field.Name + "={override=" + parameter.overrideState +',
)
REQUIRED_PVP_MAP_VOLUME_AUDIT_TOOL_FRAGMENTS = (
    "PVP_PROFILE_PATH_ID = 425",
    "LUT_PATH_ID = 1776",
    "EXPECTED_COMPONENTS",
    'EXPECTED_PROFILE_NAME = "PVP map volume"',
    "payloadSha256",
    "parse_volume_profile_component_ptrs",
    "parse_exposure_direct_controls",
    "EXPECTED_EXPOSURE_DIRECT_CONTROLS",
    "parse_flat_volume_component",
    "EXPECTED_GLOBAL_ILLUMINATION_SCALAR_CONTROLS",
    "EXPECTED_SCREEN_SPACE_REFLECTION_SCALAR_CONTROLS",
    "EXPECTED_PROBE_VOLUMES_OPTIONS_CONTROLS",
    "EXPECTED_TONEMAPPING_CONTROLS",
    "EXPECTED_BLOOM_CONTROLS",
    "EXPECTED_SCREEN_SPACE_LENS_FLARE_CONTROLS",
    "EXPECTED_HD_SHADOW_SETTINGS_CONTROLS",
    "EXPECTED_COLOR_ADJUSTMENTS_CONTROLS",
    "EXPECTED_INDIRECT_LIGHTING_CONTROLS",
    "EXPECTED_LIFT_GAMMA_GAIN_CONTROLS",
    "EXPECTED_WHITE_BALANCE_CONTROLS",
    "EXPECTED_SHADOWS_MIDTONES_HIGHLIGHTS_CONTROLS",
    "read_external_texture_payload",
    'report["pass"] = not errors',
)
REQUIRED_TEXTURE3D_LOADER_SOURCE_FRAGMENTS = (
    "public static Texture3D LoadTexture3D",
    "Il2CppType.Of<Texture3D>()",
    "return new Texture3D(assetPointer);",
)
FORBIDDEN_DUPLICATE_LIGHT_CONSTRUCTIONS = (
    'new GameObject("MOD_UkrainianForest_Sun")',
    'new GameObject("MOD_UkrainianForest_SkyFill")',
)
REQUIRED_RUNTIME_TERRAIN_SOURCE_FRAGMENTS = (
    "RebuildAndBindRuntimeTerrain(mapRoot)",
    "ForestTerrainHeightPayloadAssetName",
    "ForestTerrainWeightsPayloadAssetName",
    "LoadRequiredForestTerrainTexture",
    "AllocateIl2CppFloatArray",
    "data.SetHeights(0, 0, heights);",
    "data.SetAlphamaps(0, 0, alphamaps);",
    "terrainCollider.terrainData = data;",
    "ground.GetComponent<Terrain>();",
    "if (terrain == null)",
    "ForestTerrainSurfaceSmoothness = 0f",
    "ForestTerrainMinimumX = -47f",
    "ForestTerrainMinimumZ = -36f",
    "ForestTerrainWidth = 94f",
    "ForestTerrainLength = 168f",
    "ForestTerrainHeightmapResolution = 1025",
    '"_SmoothnessRemapMax")) material.SetFloat("_SmoothnessRemapMax", ForestTerrainSurfaceSmoothness);',
    '"_ReceivesSSR")) material.SetFloat("_ReceivesSSR", 0f);',
    '"_GlossyReflections")) material.SetFloat("_GlossyReflections", 0f);',
    '"_SpecularHighlights")) material.SetFloat("_SpecularHighlights", 0f);',
    "enableMaskBackedHeightBlend = false;",
    'SetMaterialKeyword(material, "_TERRAIN_BLEND_HEIGHT", false);',
    'ForestTerrainHeightmapPixelError = 5f',
    'ForestTerrainBasemapDistance = 1000f',
    'IsForestTerrainSurfaceAuditEnabled()',
    '"_InTerra_GlobalWetness"',
    'sourceProfileName.Contains("ForestTerrain", StringComparison.OrdinalIgnoreCase)',
    "ConfigureNativeTerrainMaterialState(material, maskBackedHeightBlend);",
    "BatchDirectGroundCover(mapRoot.transform);",
    "var prebatched = map.Find(\"NATIVE_GROUND_COVER_BATCH\") ??",
    "StaticBatchingUtility.Combine(batchRoot);",
    "DisableTemplateBoundaryRedirectors(destination, mapRoot.transform);",
    "ConfigureCollisionOnlyForestBoundaries(mapRoot.transform);",
    "var clearlyInvalidVerticalSpawn = current.y > 48f ||",
    "if (!clearlyInvalidVerticalSpawn)",
    "collider.isTrigger = false;",
)

# Static guard for the forest-authored tree grounding fix. The builder reads
# only LOD0 bark/trunk submesh indices and vertices. Narrow pines use one sixth
# of the complete rendered trunk. Broad-crown oaks use one sixth of the shipped
# oriented main-stem capsule length because their bark submesh also contains
# high spreading branches. For broad-crown oaks, the child X/Z stores the
# lowest bounded terrain contact across the lower LOD0 root footprint. This
# prevents a centre-only sample from floating the downhill roots. The builder
# stores that family-aware datum in a renderer-free child and keeps the
# complete-renderer height as a separate gate. The runtime consumes the child
# after TerrainData bind and uses index-based Transform traversal for repeat
# launches.
REQUIRED_TREE_GROUNDING_SOURCE_FRAGMENTS = (
    "AlignStandaloneAuthoredTreesToTerrain(terrain);",
    "AuthoredTreeTrunkGroundDatumName =",
    '"NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH"',
    "AuthoredTreeBuriedTrunkFraction = 1f / 6f",
    "AuthoredTreeMinimumAboveGroundFraction = 0.75f",
    "AuthoredTreeMaximumGroundCorrection = 12.0f",
    "var treeRoot = foliageRoot.GetChild(childIndex);",
    "terrain.SampleHeight(trunkGroundDatum.position)",
    "var correction = groundY - trunkGroundDatum.position.y;",
    "aboveGroundFraction < AuthoredTreeMinimumAboveGroundFraction",
    "Forest authored family-aware one-sixth main-trunk grounding applied after TerrainData bind:",
)
REQUIRED_TREE_AUTHORING_SOURCE_FRAGMENTS = (
    "CompleteTreeTrunkGroundDatumName =",
    '"NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH"',
    "CompleteTreeBuriedTrunkFraction = 1f / 6f",
    "CompleteTreeMinimumAboveGroundFraction = 0.75f",
    "new TreeGroundingRequest(instance, HeightAtExterior(x, z))",
    "HeightAt(position.x, position.y)))",
    "FindCompleteTreeSurfaceContact(",
    "BroadCrownOakMinimumRootContactRadius = 0.60f",
    "BroadCrownOakMaximumRootContactRadius = 2.00f",
    "AlignCompleteTreeRootContactToSurface(request.Instance, surfaceContact);",
    "TryGetCompleteTreeTrunkBounds(instance, out var trunkMinimumY, out var trunkMaximumY)",
    "TryGetTreeGroundingReferenceSpan(",
    'BroadCrownOakNameToken = "Oak_White_Desktop_"',
    'groundingReferenceRule = "native-oak-main-stem-length-from-oriented-capsule"',
    "BroadCrownOakAdditionalTerrainEmbed = 0.25f",
    "oakAdditionalEmbed / groundingReferenceSpan",
    "mesh.GetIndices(slot)",
    "IsCompleteTreeTrunkMaterial(materials[slot])",
    'name.Contains("pine_bark")',
    'name.Contains("trunk_pine")',
    'name.Contains("bark_mat")',
    'name.Contains("bark_2_mat")',
    "trunkMinimumY + groundingReferenceSpan * CompleteTreeBuriedTrunkFraction",
    "aboveGroundFraction < CompleteTreeMinimumAboveGroundFraction",
    "var pendingTreeGrounding = new List<TreeGroundingRequest>();",
    "foreach (var request in pendingTreeGrounding)",
    "Callers synchronize the complete placement batch",
    "instance.transform.position += Vector3.up * correction;",
    "SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null",
    "Run Unity batch mode without -nographics.",
    "var minimumVisiblePixels = snapshot.width * snapshot.height / 20;",
)

# Static guard for standalone operation lifecycle ownership. The framework
# must restore GameManager globals before the package scene is destroyed,
# bound failed spawn retries, use Pnext index zero, and use the exact shipped
# level-7 night exposure/white-phosphor route.
REQUIRED_STANDALONE_LIFECYCLE_SOURCE_FRAGMENTS = (
    "RestoreStandalonePlayerSpawnContract(operation);",
    "operation.OwnedSpawnPoints",
    "GameManager.instance.PnextSpawnIndex = 0;",
    "operation.PlayerSpawnRequestCounts[playerId] = requestCount + 1;",
    "int maximumRequests = spawnOwned && NetworkServer.active ? 2 : 3;",
    "operation.CompletedPlayerSpawnIds.Add(playerId);",
    "player.SpawnPlayer();",
    "Time.frameCount >= lastRequestFrame + 300;",
    'return "owned-host-generated-server-recovery";',
    "InvokeGeneratedServerPlayerSpawnBody(player);",
    "StandalonePveGameModeAssetId = 0x4D4F5001",
    "StandalonePvpGameModeAssetId = 0x4D4F5002",
    "prefabs.Remove(operation.BootstrapAssetId);",
    "NetworkClient.UnregisterSpawnHandler(operation.BootstrapAssetId);",
    "TryAdoptNetworkSpawnedGameMode(operation, gameMode)",
    "NetworkServer.Spawn(",
    "GameManager.instance.SetNVGColor(0);",
    "exposure.limitMin.Override(night ? 5.0652819f : 8.5f);",
    "exposure.limitMax.Override(night ? 9.3485708f : 11f);",
    "sun.colorTemperature = night ? 9754f : (arcticOvercast ? 6500f : 5500f);",
    "sun.intensity = night ? 40f : (arcticOvercast ? 65000f : 30000f);",
    "sun.bounceIntensity = night ? 1f : (arcticOvercast ? 2f : 5f);",
    "bloom.intensity.Override(night ? 0.3f : 0.03f);",
    "lensFlare.intensity.Override(night ? 1f : 0.5f);",
    'night ? "PVP-map night" : "PVP Woods Warehouse day"',
    "tonemapping.mode.Override(TonemappingMode.ACES);",
    "tonemapping.mode.Override(TonemappingMode.External);",
    'ground.Find("NATIVE_Ground_HillyTerrain_RenderFallback")',
    "renderFallback.gameObject.SetActive(false);",
)
REQUIRED_PLAYABLE_PVE_RUNTIME_SOURCE_FRAGMENTS = (
    "ForestPlayableBoundaryWidth = ForestPlayableMaximumX - ForestPlayableMinimumX",
    "ForestPlayableBoundaryLength = ForestPlayableMaximumZ - ForestPlayableMinimumZ",
    "ForestPveMarkerBoundaryClearance = 2f",
    "graph.SetDimensions(width, depth, nodeSize);",
    "IsInsideForestPlayableBounds(",
    'marker.name = "INVALID_OUTSIDE_PLAYABLE_" + originalName;',
    "pveMarkersInsidePlayableBounds",
    "fullCrownPlayablePines.Length != 36",
    "legacyBarePines.Length != 0",
    "ForestEnemyMarkerCount = 240",
    "ForestEnemyMarkerMinimumPlanarSeparation = 2f",
    "TryValidateOrdinaryEnemyMarkerSpacing",
    "TryResolveWalkableMarkerPosition",
    "reservedEnemyPositions",
    "reassignedEnemyMarkerCount",
    "postSnapEnemyMinimumPlanarSeparation",
)
REQUIRED_TERRAIN_SEAM_BUILDER_SOURCE_FRAGMENTS = (
    "TerrainVisualApronX = 12f",
    "TerrainVisualApronZ = 14f",
    "NativeTerrainWidth = NativeTerrainMaxX - NativeTerrainMinX",
    "NativeTerrainLength = NativeTerrainMaxZ - NativeTerrainMinZ",
    "TerrainHeightmapResolution = 1025",
    "TerrainHeightmapPixelError = 5f",
    "TerrainBasemapDistance = 1000f",
    "IsInsideNativeTerrainRenderFootprint(worldX, worldZ)",
    "ground.transform.localPosition = new Vector3(NativeTerrainMinX, TerrainHeightBaseY, NativeTerrainMinZ)",
    "GetSurfaceBlendWeights(float x, float z, bool exterior = false)",
    "GroundCoverBatchColumns = 6",
    "GroundCoverBatchRows = 12",
    "BuildDirectGroundCoverBatches(parent);",
    "VerifyBuiltBundleTerrainContract();",
)
REQUIRED_PLAYABLE_PVE_BUILDER_SOURCE_FRAGMENTS = (
    "PveMarkerBoundaryClearance = 2f",
    "PveEnemySelectableMaximum = 60",
    "PveEnemyMarkerColumns = 20",
    "PveEnemyMarkerRows = 12",
    "PveEnemyMarkerMinimumPlanarSeparation = 2f",
    "AddStandalonePveEnemyMarkerSet(mapRoot)",
    "ValidatePveEnemyMarkerSet(mapRoot.transform)",
    "new Vector2(20f, 109f)",
    "IsInsidePveMarkerFootprint(x, z)",
    "FullCrownPine10PrefabPath",
    "FullCrownPine11PrefabPath",
    "DirectBarberryVisionBlockerCount = 79",
    "PerimeterBarberryVisionBlockerCount = 104",
    "ExpectedNativeVegetationVisionBlockerCount",
    '"nativeBarberryVisionBlockers="',
)
# TerrainBRG is the official terrain vegetation route, but this project keeps
# its first detail-prototype conversion behind an explicit private flag until
# it has passed a normal player-camera test.  Validate the staged path without
# mistaking its source presence for a shipped visual/interaction success.
REQUIRED_TERRAIN_BRG_AUDIT_SOURCE_FRAGMENTS = (
    "ConfigureNativeTerrainBrgGrassAudit(mapRoot.transform);",
    "IsNativeTerrainBrgGrassAuditEnabled()",
    '"native_brg_grass_audit.flag"',
    "BRGInstancedRenderer.TerrainBRGRegisterer",
    "terrainData.detailPrototypes = detailPrototypes;",
    "terrainData.SetDetailLayer(0, 0, 0, density);",
    "terrainData.RefreshPrototypes();",
    "terrain.detailObjectDistance = 200f;",
    "GetOrAddComponentByManagedType(terrain.gameObject, registererType, out addedRegisterer)",
    "directGrassRetained=true pending player-camera BRG proof.",
    "DescribeTerrainBrgRegistererContract(component)",
    '"disableBuiltInRendering", "snapCrossfadeOnStart", "detailChunkSize",',
    '"preservePrototypeLayers", "useStreaming", "useUnityTransforms",',
    "_detailsInitialized",
    "_treesRegistered",
)
EXPECTED_PLAYABLE_TREE_MIX = {
    "Pine_var10_LOD0": 24,
    "Pine_var11_LOD0": 12,
    "Oak_White_Desktop_Forest": 24,
    "Oak_White_Desktop_Field_4": 24,
    "Oak_White_Desktop_Field_5": 12,
}
EXPECTED_PERIMETER_TREE_MIX = {
    "Pine_var10_LOD0": 30,
    "Pine_var11_LOD0": 30,
    "Oak_White_Desktop_Forest": 60,
    "Oak_White_Desktop_Field_4": 30,
    "Oak_White_Desktop_Field_5": 30,
}
FORBIDDEN_VISUALLY_BARE_PINE_NAME = "pine_004_"
# A boulder must be a complete native LOD0 mesh with the material authored for
# that mesh. The wc0medv beach family was deliberately removed after an
# isolated three-angle player capture exposed its bright lower-pad artifact.
# The two remaining families are complete in those same close-range captures.
REQUIRED_COMPLETE_BOULDER_MESHES = {
    "Aset_nature_rock_M_wdpmegm_00_LOD0": {"vertices": 5000, "indices": 29000, "minimum_extent": 0.25},
    "Aset_rock_rough_XL_ujomfhrfa_LOD0": {"vertices": 10000, "indices": 54000, "minimum_extent": 3.50},
}
REQUIRED_COMPLETE_BOULDER_MATERIALS = (
    "Beach Boulder_wdpmegm",
    "Huge Layered Boulder_ujomfhrfa",
    "NATIVE_PROXY_Beach Boulder_wdpmegm",
    "NATIVE_PROXY_Huge Layered Boulder_ujomfhrfa",
)
REQUIRED_COMPLETE_BOULDER_TEXTURES = (
    "Albedo_4K__wdpmegm", "Masks_4K__wdpmegm", "Normal_4K_LOD0_wdpmegm", "Displacement_4K__wdpmegm",
    "Albedo_4K__ujomfhrfa", "Masks_4K__ujomfhrfa", "Normal_4K_LOD0_ujomfhrfa", "Displacement_4K__ujomfhrfa",
)
EXPECTED_BOULDER_PROXY_BY_SLOT = (
    "NATIVE_PROXY_Beach Boulder_wdpmegm",
    "NATIVE_PROXY_Huge Layered Boulder_ujomfhrfa",
)
EXPECTED_SMALL_ROCK_PROXY = "NATIVE_PROXY_Beach Boulder_wdpmegm"


def material_texture_guid(text: str, *properties: str) -> str | None:
    for property_name in properties:
        match = re.search(
            rf"(?ms)^\s*(?:-\s+)?{re.escape(property_name)}:\s*\n\s*m_Texture:\s*\{{[^}}]*\bguid:\s*([0-9a-fA-F]{{32}})",
            text,
        )
        if match:
            return match.group(1).lower()
    return None


def extract_csharp_method(text: str, signature: str) -> str | None:
    start = text.find(signature)
    if start < 0:
        return None
    opening = text.find("{", start + len(signature))
    if opening < 0:
        return None
    depth = 0
    for index in range(opening, len(text)):
        character = text[index]
        if character == "{":
            depth += 1
        elif character == "}":
            depth -= 1
            if depth == 0:
                return text[start : index + 1]
    return None


def main() -> int:
    errors: list[str] = []
    for path in (BUNDLE, PREFAB, STANDALONE_SCENE, BUILD_NOTES, TERRAIN_VERIFY_REPORT, PACKAGE_MANIFEST):
        if not path.is_file():
            errors.append(f"missing: {path}")

    prefab_text = PREFAB.read_text(encoding="utf-8", errors="replace") if PREFAB.is_file() else ""
    standalone_scene_text = STANDALONE_SCENE.read_text(encoding="utf-8", errors="replace") if STANDALONE_SCENE.is_file() else ""
    build_notes_text = BUILD_NOTES.read_text(encoding="utf-8", errors="replace") if BUILD_NOTES.is_file() else ""
    expected_core_layout = (
        f"layout={EXPECTED_CORE_WIDTH_METERS}m wide x {EXPECTED_CORE_LENGTH_METERS}m long "
        "dense woodland core with a narrow winding footpath"
    )
    if expected_core_layout not in build_notes_text:
        errors.append(
            "build notes do not declare the required Office-PvP-derived "
            f"{EXPECTED_CORE_WIDTH_METERS}m x {EXPECTED_CORE_LENGTH_METERS}m core"
        )
    expected_accessible_layout = (
        f"{EXPECTED_COLLISION_WIDTH_METERS}m wide x {EXPECTED_COLLISION_LENGTH_METERS}m long "
        "player-accessible hilly boundary"
    )
    if expected_accessible_layout not in build_notes_text:
        errors.append(
            "build notes do not declare the expanded walkable foothill footprint "
            f"{EXPECTED_COLLISION_WIDTH_METERS}m x {EXPECTED_COLLISION_LENGTH_METERS}m"
        )
    expected_native_terrain_layout = (
        f"{EXPECTED_NATIVE_TERRAIN_WIDTH_METERS}m wide x {EXPECTED_NATIVE_TERRAIN_LENGTH_METERS}m long "
        "native TerrainData visual apron"
    )
    if expected_native_terrain_layout not in build_notes_text:
        errors.append(
            "build notes do not declare the native TerrainData visual apron "
            f"{EXPECTED_NATIVE_TERRAIN_WIDTH_METERS}m x {EXPECTED_NATIVE_TERRAIN_LENGTH_METERS}m"
        )
    if "lossless runtime TerrainData reconstruction from 1025 RG16 height and 1024 RGB surface-weight payloads before spawn transfer" not in build_notes_text:
        errors.append("build notes do not declare the lossless runtime TerrainData reconstruction contract")
    if "continuous native OPERATOR grass, dirt, rock, and normal layers" not in build_notes_text:
        errors.append("build notes do not declare native grass/dirt/rock TerrainLayer rendering")
    if "mask-backed zero-metallic matte response, ordinary alphamap gradient, and SSR disabled" not in build_notes_text:
        errors.append("build notes do not declare the matte ordinary-alphamap native terrain material contract")
    if "render-only 26m/30m forested visual buffer beyond the native TerrainData apron" not in build_notes_text:
        errors.append("build notes do not declare the exterior buffer beyond the native TerrainData apron")
    if "nativeTextureDetail=4K native ceiling; maximum-quality compression; trilinear filtering; 16x anisotropic filtering" not in build_notes_text:
        errors.append("build notes do not declare maximum-detail native texture import settings")
    if "nativeBoulders=14; isolated-visual-QA-passed complete LOD0 Beach Boulder wdpmegm and Huge Layered Boulder ujomfhrfa assets" not in build_notes_text:
        errors.append("build notes do not declare the isolated-visual-QA-passed native LOD0 boulder families")
    if "nativeTreesMixed=96 complete LOD0 native families; deterministic stratified irregular field mixes" not in build_notes_text:
        errors.append("build notes do not declare the complete-LOD0 mixed irregular forest field")
    if "full-crown Pine_var10_LOD0" not in build_notes_text or "player-camera-rejected pine_004 excluded" not in build_notes_text:
        errors.append("build notes do not declare the full-crown pine substitution and rejected pine_004 exclusion")
    if "pineMaterialState=complete Pine_Needle.raw.yaml, pine_bark.raw.yaml, and Trunk_pine_var4.raw.yaml forensic TextAssets" not in build_notes_text:
        errors.append("build notes do not declare the complete pine forensic records and active runtime reconstruction contract")
    if "receives a 0.25m additional embed proven necessary by the player camera" not in build_notes_text:
        errors.append("build notes do not declare the oak-only 0.25m player-camera grounding correction")
    if "spawnMarkers=289; team=20; ffa=24; pveEnemy=240; pveEnemySelectable=10-60; absoluteEnemyCap=60; pveHvt=4; pveExfil=1" not in build_notes_text:
        errors.append("build notes do not declare the exact 240-candidate / 60-selectable PVE marker contract")
    if "every ordinary PVE enemy candidate is terrain-grounded and separated by at least 2m" not in build_notes_text:
        errors.append("build notes do not declare the ordinary PVE marker grounding/separation contract")
    if "the 240-candidate pool does not prove that 60 points survive live A* validation" not in build_notes_text:
        errors.append("build notes do not retain the live A* capacity proof gate")
    if "the Team 1/PVE insertion area is also the locked StandardPVE extraction area and uses the current-build level16 BoxCollider contract with a 15-second native timer" not in build_notes_text:
        errors.append("build notes do not declare the PVE extraction native-timer contract")
    if "nativeGroundCover=3600 complete native Grass 3 clumps; deterministic clustered grass/dirt/rock density; 0.36-0.62 source scale; spatialBatches=72 6x12 material-preserving culling cells" not in build_notes_text:
        errors.append("build notes do not declare the denser clustered native ground-cover contract")
    if "nativeRocks=20 complete small Beach Boulder wdpmegm LOD0 instances; open granite mesh excluded" not in build_notes_text:
        errors.append("build notes do not declare the closed small-rock replacement contract")
    if "no terrain support pads; full mesh-bounds natural-grade" not in build_notes_text:
        errors.append("build notes do not declare the no-sandbag-shelf grounding contract")
    if "dayLighting=exact level11 PVP Woods Warehouse Nice Sun and active Global Volume Profile 1 controls; 30000 lux; 5500K; bloom .03; screen-space lens flare .5; external AgX - Powerful 32x32x32 RGBAHalf LUT from PVP map; night remains a separate audited PVP-map branch" not in build_notes_text:
        errors.append("build notes do not declare the exact PVP Woods day profile, PVP-map LUT, and separate night branch")
    native_normal_bindings: dict[str, dict[str, str | None]] = {}
    pine_needle_import_contract: dict[str, bool] = {}
    pine_raw_material_source_checks: dict[str, dict[str, bool]] = {}
    spawn_handoff_source_checks: dict[str, bool] = {}
    standalone_team_spawn_source_checks: dict[str, bool] = {}
    native_pvp_owner_source_checks: dict[str, bool] = {}
    operation_prefetch_source_checks: dict[str, bool] = {}
    native_lighting_source_checks: dict[str, bool] = {}
    pvp_map_volume_source_checks: dict[str, bool] = {}
    pvp_map_volume_audit_source_checks: dict[str, bool] = {}
    texture3d_loader_source_checks: dict[str, bool] = {}
    runtime_terrain_source_checks: dict[str, bool] = {}
    tree_grounding_source_checks: dict[str, bool] = {}
    tree_authoring_source_checks: dict[str, bool] = {}
    pine_material_runtime_source_checks: dict[str, bool] = {}
    pine_material_builder_source_checks: dict[str, bool] = {}
    standalone_lifecycle_source_checks: dict[str, bool] = {}
    playable_pve_runtime_source_checks: dict[str, bool] = {}
    terrain_seam_builder_source_checks: dict[str, bool] = {}
    playable_pve_builder_source_checks: dict[str, bool] = {}
    terrain_brg_audit_source_checks: dict[str, bool] = {}
    vegetation_sight_source_checks: dict[str, bool] = {}
    pve_ai_profile_source_checks: dict[str, bool] = {}
    pve_ai_profile_manifest_checks: dict[str, bool] = {}
    terrain_roundtrip_report: dict[str, str] = {}
    if TERRAIN_VERIFY_REPORT.is_file():
        for raw_line in TERRAIN_VERIFY_REPORT.read_text(encoding="utf-8", errors="replace").splitlines():
            if "=" not in raw_line:
                continue
            key, value = raw_line.split("=", 1)
            terrain_roundtrip_report[key.strip()] = value.strip()
        expected_roundtrip_values = {
            "status": "pass",
            "dynamicTerrainRebuild": "true",
            "terrainSize": f"{EXPECTED_NATIVE_TERRAIN_WIDTH_METERS}x{EXPECTED_NATIVE_TERRAIN_LENGTH_METERS}",
            "playerAccessibleBoundary": f"{EXPECTED_COLLISION_WIDTH_METERS}x{EXPECTED_COLLISION_LENGTH_METERS}",
            "terrainVisualApron": f"{EXPECTED_TERRAIN_VISUAL_APRON_X_METERS}x{EXPECTED_TERRAIN_VISUAL_APRON_Z_METERS}",
            "heightmapResolution": str(EXPECTED_HEIGHTMAP_RESOLUTION),
            "alphamapResolution": str(EXPECTED_ALPHAMAP_RESOLUTION),
            "terrainLayers": "3",
            "terrainCollider": "true",
            "fallbackInactive": "true",
        }
        for key, expected_value in expected_roundtrip_values.items():
            actual_value = terrain_roundtrip_report.get(key)
            if actual_value != expected_value:
                errors.append(
                    "Unity terrain round-trip report mismatch: "
                    f"{key}={actual_value!r}, expected {expected_value!r}"
                )
    normal_proxy_sources = REQUIRED_NORMAL_PROXY_SOURCES
    for raw_stem, raw_path in normal_proxy_sources.items():
        if not raw_path.is_file():
            errors.append(f"missing native source material for normal-map validation: {raw_path.name}")
            continue
        raw_text = raw_path.read_text(encoding="utf-8", errors="replace")
        raw_normal_guid = material_texture_guid(raw_text, "_NormalMap", "_BumpMap", "_NormalMapOS")
        proxy_matches = list(RUNTIME_PROXY_DIRECTORY.glob(f"NATIVE_PROXY_{raw_stem.replace(' ', '_')}_*.mat"))
        if len(proxy_matches) != 1:
            errors.append(f"expected one runtime proxy for {raw_stem}, found {len(proxy_matches)}")
            continue
        proxy_text = proxy_matches[0].read_text(encoding="utf-8", errors="replace")
        proxy_normal_guid = material_texture_guid(proxy_text, "_BumpMap", "_NormalMap")
        native_normal_bindings[raw_stem] = {
            "source": raw_normal_guid,
            "proxy": proxy_normal_guid,
        }
        if raw_normal_guid is None:
            errors.append(f"native source material has no normal map: {raw_stem}")
        elif proxy_normal_guid != raw_normal_guid:
            errors.append(
                f"runtime proxy loses or changes {raw_stem} normal-map binding: "
                f"source={raw_normal_guid}, proxy={proxy_normal_guid}"
            )
    if not PINE_NEEDLE_TEXTURE_META.is_file():
        errors.append(f"missing pine needle TextureImporter metadata: {PINE_NEEDLE_TEXTURE_META}")
    else:
        pine_meta_text = PINE_NEEDLE_TEXTURE_META.read_text(encoding="utf-8", errors="replace")
        for fragment in (
            "mipMapsPreserveCoverage: 1",
            "alphaTestReferenceValue: 0.6",
            "enableMipMap: 1",
            "streamingMipmaps: 0",
            "aniso: 16",
        ):
            present = fragment in pine_meta_text
            pine_needle_import_contract[fragment] = present
            if not present:
                errors.append(f"pine needle TextureImporter no longer contains: {fragment}")
    for material_name, requirement in REQUIRED_PINE_RAW_MATERIAL_STATES.items():
        raw_path = requirement["file"]
        material_checks: dict[str, bool] = {}
        pine_raw_material_source_checks[material_name] = material_checks
        if not raw_path.is_file():
            errors.append(f"missing authoritative raw pine material state: {raw_path}")
            continue
        raw_text = raw_path.read_text(encoding="utf-8", errors="replace")
        for fragment in requirement["fragments"]:
            present = fragment in raw_text
            material_checks[fragment] = present
            if not present:
                errors.append(
                    f"raw pine material state {raw_path.name} no longer contains: {fragment}"
                )
    runtime_source_text = RUNTIME_SOURCE.read_text(encoding="utf-8", errors="replace") if RUNTIME_SOURCE.is_file() else ""
    modded_operations_source_text = (
        MODDED_OPERATIONS_SOURCE.read_text(encoding="utf-8", errors="replace")
        if MODDED_OPERATIONS_SOURCE.is_file()
        else ""
    )
    if not modded_operations_source_text:
        errors.append(f"missing Modded Operations source: {MODDED_OPERATIONS_SOURCE}")
    else:
        for fragment in REQUIRED_STANDALONE_TEAM_SPAWN_SOURCE_FRAGMENTS:
            present = fragment in modded_operations_source_text
            standalone_team_spawn_source_checks[fragment] = present
            if not present:
                errors.append(
                    "Modded Operations no longer contains the shipped one-based PVP team-spawn contract: "
                    f"{fragment}"
                )
        for fragment in REQUIRED_NATIVE_PVP_OWNER_SOURCE_FRAGMENTS:
            present = fragment in modded_operations_source_text
            native_pvp_owner_source_checks[fragment] = present
            if not present:
                errors.append(
                    "Modded Operations no longer contains the shipped native PvpGameode owner contract: "
                    f"{fragment}"
                )
        for fragment in REQUIRED_STANDALONE_LIFECYCLE_SOURCE_FRAGMENTS:
            present = fragment in modded_operations_source_text
            standalone_lifecycle_source_checks[fragment] = present
            if not present:
                errors.append(
                    "Modded Operations no longer contains the required restart/spawn/night contract: "
                    f"{fragment}"
                )
        for fragment in REQUIRED_PVE_AI_PROFILE_FRAMEWORK_SOURCE_FRAGMENTS:
            present = fragment in modded_operations_source_text
            pve_ai_profile_source_checks[fragment] = present
            if not present:
                errors.append(
                    "Modded Operations no longer consumes the package-owned fixed PVE AI profile: "
                    f"{fragment}"
                )
    if not runtime_source_text:
        errors.append(f"missing Forest runtime source: {RUNTIME_SOURCE}")
    else:
        for fragment in REQUIRED_FOREST_VEGETATION_SIGHT_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            vegetation_sight_source_checks[fragment] = present
            if not present:
                errors.append(
                    "runtime no longer contains required Forest vegetation sight-cover fragment: "
                    f"{fragment}"
                )
        standalone_method = extract_csharp_method(
            runtime_source_text,
            "private void PrepareStandalonePackageScene(Scene scene)",
        )
        scoped_call = (
            standalone_method is not None
            and "ConfigureForestVegetationVisionBlockers(mapRoot.transform)" in standalone_method
        )
        before_ready = (
            scoped_call
            and standalone_method.index("ConfigureForestVegetationVisionBlockers(mapRoot.transform)")
            < standalone_method.index("applied = true;")
        )
        vegetation_sight_source_checks["standaloneMethodCall"] = scoped_call
        vegetation_sight_source_checks["standaloneCallBeforeApplied"] = before_ready
        if not scoped_call or not before_ready:
            errors.append(
                "PrepareStandalonePackageScene must activate Forest AI vegetation sight blockers before applied=true"
            )
        for fragment in REQUIRED_SPAWN_HANDOFF_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            spawn_handoff_source_checks[fragment] = present
            if not present:
                errors.append(f"runtime no longer contains required PVP/FFA spawn-handoff source fragment: {fragment}")
        for fragment in REQUIRED_OPERATION_PREFETCH_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            operation_prefetch_source_checks[fragment] = present
            if not present:
                errors.append(
                    "runtime no longer contains required operation-prefetch source fragment: "
                    f"{fragment}"
                )
        for fragment in FORBIDDEN_OPERATION_PREFETCH_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            operation_prefetch_source_checks[f"forbidden:{fragment}"] = not present
            if present:
                errors.append(
                    "runtime still contains crash-prone operation-prefetch Harmony fragment: "
                    f"{fragment}"
                )
        for fragment in FORBIDDEN_MAP_LOCAL_CERBERUS_CALLS:
            present = fragment in runtime_source_text
            operation_prefetch_source_checks[f"forbidden-map-local-cerberus:{fragment}"] = not present
            if present:
                errors.append(
                    "Forest runtime still invokes a map-local Cerberus or launch owner: "
                    f"{fragment}"
                )
        for fragment in REQUIRED_NATIVE_LIGHTING_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            native_lighting_source_checks[fragment] = present
            if not present:
                errors.append(f"runtime no longer contains required native single-sun lighting source fragment: {fragment}")
        for fragment in REQUIRED_PVP_MAP_VOLUME_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            pvp_map_volume_source_checks[fragment] = present
            if not present:
                errors.append(f"runtime no longer contains required decoded PVP-map VolumeProfile source fragment: {fragment}")
        for fragment in REQUIRED_PVP_MAP_VOLUME_AUDIT_RUNTIME_FRAGMENTS:
            present = fragment in runtime_source_text
            pvp_map_volume_audit_source_checks[f"runtime:{fragment}"] = present
            if not present:
                errors.append(
                    "runtime no longer contains required read-only PVP-map Volume override-audit fragment: "
                    f"{fragment}"
                )
        for construction in FORBIDDEN_DUPLICATE_LIGHT_CONSTRUCTIONS:
            present = construction in runtime_source_text
            native_lighting_source_checks[f"forbidden:{construction}"] = not present
            if present:
                errors.append(f"runtime still constructs a duplicate directional-light artifact: {construction}")
        for fragment in REQUIRED_RUNTIME_TERRAIN_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            runtime_terrain_source_checks[fragment] = present
            if not present:
                errors.append(
                    "runtime no longer contains required TerrainData reconstruction source fragment: "
                    f"{fragment}"
                )
        for fragment in REQUIRED_TREE_GROUNDING_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            tree_grounding_source_checks[fragment] = present
            if not present:
                errors.append(
                    "runtime no longer contains required trunk-root tree grounding fragment: "
                    f"{fragment}"
                )
        for fragment in REQUIRED_PINE_MATERIAL_RUNTIME_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            pine_material_runtime_source_checks[fragment] = present
            if not present:
                errors.append(
                    "runtime no longer contains required Pine_var10/11 native material binding fragment: "
                    f"{fragment}"
                )
        for fragment in FORBIDDEN_PINE_MATERIAL_RUNTIME_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            pine_material_runtime_source_checks["forbidden:" + fragment] = not present
            if present:
                errors.append(
                    "runtime contains rejected Pine_var10/11 native material binding fragment: "
                    f"{fragment}"
                )
        for fragment in REQUIRED_PLAYABLE_PVE_RUNTIME_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            playable_pve_runtime_source_checks[fragment] = present
            if not present:
                errors.append(
                    "runtime no longer contains required playable PVE containment/navigation fragment: "
                    f"{fragment}"
                )
        for fragment in REQUIRED_TERRAIN_BRG_AUDIT_SOURCE_FRAGMENTS:
            present = fragment in runtime_source_text
            terrain_brg_audit_source_checks[fragment] = present
            if not present:
                errors.append(
                    "runtime no longer contains required opt-in TerrainBRG grass-audit source fragment: "
                    f"{fragment}"
                )
    if PACKAGE_MANIFEST.is_file():
        manifest = json.loads(PACKAGE_MANIFEST.read_text(encoding="utf-8"))
        operations = [
            operation
            for map_definition in manifest.get("maps", [])
            for operation in map_definition.get("operations", [])
        ]
        pve_operations = [operation for operation in operations if operation.get("mode") == "pve"]
        pvp_operations = [operation for operation in operations if operation.get("mode") == "pvp"]
        expected_profile = {
            "id": "dense-forest-balanced-v1",
            "detectionRangeMeters": 45.0,
            "fieldOfViewDegrees": 90.0,
            "maximumEffectiveRangeMeters": -1.0,
            "wanderDistanceMeters": 38,
            "useComms": True,
            "counterSuppression": False,
        }
        pve_ai_profile_manifest_checks = {
            "schemaVersion2": manifest.get("schemaVersion") == 2,
            "schemaUriV2": manifest.get("$schema") == "https://operator-mod-api.dev/schemas/operator-map-package-v2.json",
            "onePveOperation": len(pve_operations) == 1,
            "enemyRange10Through100": len(pve_operations) == 1
            and pve_operations[0].get("minEnemies") == EXPECTED_PVE_MIN_ENEMIES
            and pve_operations[0].get("maxEnemies") == EXPECTED_PVE_MAX_ENEMIES,
            "forestBalancedProfile": len(pve_operations) == 1 and pve_operations[0].get("pveAiProfile") == expected_profile,
            "pvpOmitsProfile": all("pveAiProfile" not in operation for operation in pvp_operations),
        }
        for check, passed in pve_ai_profile_manifest_checks.items():
            if not passed:
                errors.append(f"Forest fixed PVE AI profile manifest contract failed: {check}")
    builder_source_text = BUILDER_SOURCE.read_text(encoding="utf-8", errors="replace") if BUILDER_SOURCE.is_file() else ""
    if not builder_source_text:
        errors.append(f"missing Unity terrain builder source for seam validation: {BUILDER_SOURCE}")
    else:
        for fragment in REQUIRED_TERRAIN_SEAM_BUILDER_SOURCE_FRAGMENTS:
            present = fragment in builder_source_text
            terrain_seam_builder_source_checks[fragment] = present
            if not present:
                errors.append(
                    "Unity terrain builder no longer contains required native-apron seam fragment: "
                    f"{fragment}"
                )
        for fragment in REQUIRED_PLAYABLE_PVE_BUILDER_SOURCE_FRAGMENTS:
            present = fragment in builder_source_text
            playable_pve_builder_source_checks[fragment] = present
            if not present:
                errors.append(
                    "Unity builder no longer contains required playable PVE marker/full-crown pine fragment: "
                    f"{fragment}"
                )
        for fragment in REQUIRED_TREE_AUTHORING_SOURCE_FRAGMENTS:
            present = fragment in builder_source_text
            tree_authoring_source_checks[fragment] = present
            if not present:
                errors.append(
                    "Unity builder no longer contains required trunk-root tree authoring fragment: "
                    f"{fragment}"
                )
        for fragment in REQUIRED_PINE_MATERIAL_BUILDER_SOURCE_FRAGMENTS:
            present = fragment in builder_source_text
            pine_material_builder_source_checks[fragment] = present
            if not present:
                errors.append(
                    "Unity builder no longer contains required Pine_var10/11 proxy or alpha-coverage fragment: "
                    f"{fragment}"
                )
    pvp_map_volume_audit_tool_text = (
        PVP_MAP_VOLUME_AUDIT_TOOL.read_text(encoding="utf-8", errors="replace")
        if PVP_MAP_VOLUME_AUDIT_TOOL.is_file()
        else ""
    )
    if not pvp_map_volume_audit_tool_text:
        errors.append(f"missing read-only PVP-map Volume source-audit tool: {PVP_MAP_VOLUME_AUDIT_TOOL}")
    else:
        for fragment in REQUIRED_PVP_MAP_VOLUME_AUDIT_TOOL_FRAGMENTS:
            present = fragment in pvp_map_volume_audit_tool_text
            pvp_map_volume_audit_source_checks[f"tool:{fragment}"] = present
            if not present:
                errors.append(
                    "PVP-map Volume source-audit tool no longer contains required provenance fragment: "
                    f"{fragment}"
                )
    native_asset_loader_text = (
        NATIVE_ASSET_LOADER_SOURCE.read_text(encoding="utf-8", errors="replace")
        if NATIVE_ASSET_LOADER_SOURCE.is_file()
        else ""
    )
    if not native_asset_loader_text:
        errors.append(f"missing native AssetBundle loader source for Texture3D validation: {NATIVE_ASSET_LOADER_SOURCE}")
    else:
        for fragment in REQUIRED_TEXTURE3D_LOADER_SOURCE_FRAGMENTS:
            present = fragment in native_asset_loader_text
            texture3d_loader_source_checks[fragment] = present
            if not present:
                errors.append(f"native AssetBundle loader no longer contains required Texture3D fragment: {fragment}")
    marker_names = [f"Team1_Spawn_{i:02d}" for i in range(5)]
    marker_names += [f"Team1_Backup_Spawn_{i:02d}" for i in range(5)]
    marker_names += [f"Team2_Spawn_{i:02d}" for i in range(5)]
    marker_names += [f"Team2_Backup_Spawn_{i:02d}" for i in range(5)]
    marker_names += [f"FFA_Spawn_{i:02d}" for i in list(range(20)) + [22, 23, 24, 25]]
    missing_markers = [name for name in marker_names if name not in prefab_text]
    errors.extend(f"missing prefab marker: {name}" for name in missing_markers)
    pve_marker_names = [
        f"PVE_EnemySpawn_{i:03d}"
        for i in range(EXPECTED_PVE_ENEMY_CANDIDATES)
    ]
    pve_marker_names += [
        f"PVE_HVTSpawn_{i:02d}"
        for i in range(EXPECTED_PVE_HVT_CANDIDATES)
    ]
    missing_pve_markers = [name for name in pve_marker_names if name not in standalone_scene_text]
    errors.extend(f"missing standalone-scene PVE marker: {name}" for name in missing_pve_markers)
    if "m_Name: PVE_ENEMY_RANGE_10_60" not in standalone_scene_text:
        errors.append("standalone scene does not declare the package-owned 10-60 PVE enemy range")
    for obsolete_range in ("PVE_ENEMY_RANGE_10_15", "PVE_ENEMY_RANGE_20_30", "PVE_ENEMY_RANGE_10_100"):
        if f"m_Name: {obsolete_range}" in standalone_scene_text:
            errors.append(f"standalone scene still declares the obsolete {obsolete_range} contract")
    # PrefabUtility serializes names of nested native prefab instances as
    # `m_Modifications` values, whereas generated rock/sandbag objects retain
    # normal GameObject `m_Name` fields.
    direct_tree_count = len(re.findall(r"(?m)^\s*value: NATIVE_TREE_", prefab_text))
    direct_tree_names = re.findall(r"(?m)^\s*value: (NATIVE_TREE_[^\r\n]+)", prefab_text)
    direct_bush_count = len(re.findall(r"(?m)^\s*value: NATIVE_BUSH_", prefab_text))
    direct_grass_count = len(re.findall(r"(?m)^\s*value: NATIVE_GRASS_", prefab_text))
    direct_rock_count = prefab_text.count("m_Name: NATIVE_ROCK_")
    direct_boulder_count = prefab_text.count("m_Name: NATIVE_BOULDER_")
    direct_sandbag_count = prefab_text.count("m_Name: NATIVE_SANDBAG_")
    perimeter_tree_count = len(re.findall(r"(?m)^\s*value: NATIVE_PERIMETER_TREE_", prefab_text))
    perimeter_tree_names = re.findall(r"(?m)^\s*value: (NATIVE_PERIMETER_TREE_[^\r\n]+)", prefab_text)
    perimeter_bush_count = len(re.findall(r"(?m)^\s*value: NATIVE_PERIMETER_BUSH_", prefab_text))
    tree_trunk_ground_datum_count = prefab_text.count(
        "m_Name: NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH"
    )
    legacy_tree_trunk_ground_datum_count = prefab_text.count(
        "m_Name: NATIVE_TRUNK_GROUND_DATUM_25_PERCENT"
    )
    expected_tree_trunk_ground_datum_count = (
        EXPECTED_DIRECT_TREES + EXPECTED_PERIMETER_TREES
    )
    if tree_trunk_ground_datum_count != expected_tree_trunk_ground_datum_count:
        errors.append(
            "family-aware one-sixth trunk datum count is "
            f"{tree_trunk_ground_datum_count}, expected "
            f"{expected_tree_trunk_ground_datum_count}"
        )
    if legacy_tree_trunk_ground_datum_count != 0:
        errors.append(
            "legacy 25-percent trunk datum count is "
            f"{legacy_tree_trunk_ground_datum_count}, expected 0"
        )
    missing_surface_renderers = [name for name in EXPECTED_SURFACE_RENDERERS if f"m_Name: {name}" not in prefab_text]
    errors.extend(f"missing native surface renderer root: {name}" for name in missing_surface_renderers)
    if "m_Name: NATIVE_DIRECT_FOLIAGE" not in prefab_text:
        errors.append("missing direct native foliage root")
    expected_direct_counts = {
        "full native trees": (direct_tree_count, EXPECTED_DIRECT_TREES),
        "native bushes": (direct_bush_count, EXPECTED_DIRECT_BUSHES),
        "native grass clumps": (direct_grass_count, EXPECTED_DIRECT_GRASS),
        "native rocks": (direct_rock_count, EXPECTED_DIRECT_ROCKS),
        "native boulders": (direct_boulder_count, EXPECTED_DIRECT_BOULDERS),
        "native sandbags": (direct_sandbag_count, EXPECTED_DIRECT_SANDBAGS),
        "perimeter native trees": (perimeter_tree_count, EXPECTED_PERIMETER_TREES),
        "perimeter native bushes": (perimeter_bush_count, EXPECTED_PERIMETER_BUSHES),
    }
    for label, (actual, expected) in expected_direct_counts.items():
        if actual != expected:
            errors.append(f"{label} count is {actual}, expected {expected}")
    playable_tree_mix = {
        tree_name: sum(tree_name in name for name in direct_tree_names)
        for tree_name in EXPECTED_PLAYABLE_TREE_MIX
    }
    unverified_playable_trees = [
        name for name in direct_tree_names
        if not any(tree_name in name for tree_name in EXPECTED_PLAYABLE_TREE_MIX)
    ]
    visually_bare_pine_roots = [
        name for name in direct_tree_names + perimeter_tree_names
        if FORBIDDEN_VISUALLY_BARE_PINE_NAME in name.lower()
    ]
    if visually_bare_pine_roots:
        errors.append(
            "playable forest still instantiates the player-camera-rejected pine_004 family: "
            + ", ".join(visually_bare_pine_roots[:3])
        )
    perimeter_tree_mix = {
        tree_name: sum(tree_name in name for name in perimeter_tree_names)
        for tree_name in EXPECTED_PERIMETER_TREE_MIX
    }
    unverified_perimeter_trees = [
        name for name in perimeter_tree_names
        if not any(tree_name in name for tree_name in EXPECTED_PERIMETER_TREE_MIX)
    ]
    if unverified_perimeter_trees:
        errors.append(
            "perimeter tree instances include a prefab outside the audited complete-LOD0 set: "
            + ", ".join(unverified_perimeter_trees[:3])
        )
    for tree_name, expected_count in EXPECTED_PERIMETER_TREE_MIX.items():
        actual_count = perimeter_tree_mix[tree_name]
        if actual_count != expected_count:
            errors.append(
                f"perimeter complete-LOD0 tree mix is wrong for {tree_name}: "
                f"{actual_count}, expected {expected_count}"
            )
    if unverified_playable_trees:
        errors.append(
            "playable tree instances include a prefab outside the audited complete-LOD0 tree set: "
            + ", ".join(unverified_playable_trees[:3])
        )
    for tree_name, expected_count in EXPECTED_PLAYABLE_TREE_MIX.items():
        actual_count = playable_tree_mix[tree_name]
        if actual_count != expected_count:
            errors.append(
                f"playable complete-LOD0 tree mix is wrong for {tree_name}: "
                f"{actual_count}, expected {expected_count}"
            )

    terrain_material_text = (
        ROOT
        / "source"
        / "runtime_bundle_project"
        / "Assets"
        / "Maps"
        / "UkrainianForest"
        / "Materials"
        / "ForestTerrain_NativeBlend.mat"
    )
    if not terrain_material_text.is_file():
        errors.append("missing smooth native terrain blend material")
    else:
        terrain_text = terrain_material_text.read_text(encoding="utf-8", errors="replace")
        if not re.search(
            r"(?ms)^\s*- (_BaseColorMap|_BaseMap|_MainTex):\s*\n\s*m_Texture: \{fileID: (?!0[,}])",
            terrain_text,
        ):
            errors.append("smooth terrain blend has no base-color texture binding")
        if not re.search(
            r"(?ms)^\s*- (_NormalMap|_BumpMap):\s*\n\s*m_Texture: \{fileID: (?!0[,}])",
            terrain_text,
        ):
            errors.append("smooth terrain blend has no native normal-map texture binding")

    exterior_material_text = (
        ROOT
        / "source"
        / "runtime_bundle_project"
        / "Assets"
        / "Maps"
        / "UkrainianForest"
        / "Materials"
        / "ForestTerrain_ExteriorNativeBlend.mat"
    )
    if not exterior_material_text.is_file():
        errors.append("missing exterior forested-foothills terrain material")
    else:
        exterior_text = exterior_material_text.read_text(encoding="utf-8", errors="replace")
        if not re.search(
            r"(?ms)^\s*- (_BaseColorMap|_BaseMap|_MainTex):\s*\n\s*m_Texture: \{fileID: (?!0[,}])",
            exterior_text,
        ):
            errors.append("exterior terrain blend has no base-color texture binding")
        if not re.search(
            r"(?ms)^\s*- (_NormalMap|_BumpMap):\s*\n\s*m_Texture: \{fileID: (?!0[,}])",
            exterior_text,
        ):
            errors.append("exterior terrain blend has no native normal-map texture binding")

    asset_names: list[str] = []
    mesh_renderer_count = 0
    null_material_renderer_count = 0
    terrain_texture_details: dict[str, dict[str, int | bool]] = {}
    runtime_terrain_payload_details: dict[str, dict[str, int | bool]] = {}
    native_terrain_layer_texture_details: dict[str, dict[str, int | bool]] = {}
    boulder_mesh_details: dict[str, dict[str, int | list[float]]] = {}
    pine_mesh_details: dict[str, dict[str, int | list[float]]] = {}
    pine_texture_details: dict[str, dict[str, int | bool]] = {}
    pvp_map_tonemap_lut_details: dict[str, int | bool] = {}
    bundled_material_names: list[str] = []
    bundled_texture_names: list[str] = []
    bundled_pine_raw_material_states: dict[str, str] = {}
    boulder_renderer_materials: dict[str, list[str]] = {}
    rock_renderer_materials: dict[str, list[str]] = {}
    full_crown_pine_renderer_materials: dict[str, list[str]] = {}
    bundled_texture_count = 0
    streaming_texture_names: list[str] = []
    no_mipmap_texture_names: list[str] = []
    if BUNDLE.is_file():
        try:
            env = UnityPy.load(str(BUNDLE))
            for obj in env.objects:
                if obj.type.name == "AssetBundle":
                    data = obj.read()
                    asset_names = [str(item[0]) if isinstance(item, tuple) else str(item) for item in data.m_Container]
                    break
            for obj in env.objects:
                if obj.type.name != "TextAsset":
                    continue
                try:
                    text_asset = obj.read()
                    payload = getattr(text_asset, "script", None)
                    if payload is None:
                        payload = getattr(text_asset, "m_Script", b"")
                    if isinstance(payload, bytes):
                        payload_text = payload.decode("utf-8", errors="replace")
                    else:
                        payload_text = str(payload)
                    for material_name in REQUIRED_PINE_RAW_MATERIAL_STATES:
                        if f"m_Name: {material_name}" in payload_text:
                            bundled_pine_raw_material_states[material_name] = payload_text
                except Exception as exc:
                    errors.append(
                        f"could not inspect bundled pine raw TextAsset: {type(exc).__name__}: {exc}"
                    )
            for obj in env.objects:
                if obj.type.name != "MeshRenderer":
                    continue
                mesh_renderer_count += 1
                data = obj.read_typetree()
                materials = data.get("m_Materials", [])
                if not materials or any(int(item.get("m_PathID", 0)) == 0 for item in materials if isinstance(item, dict)):
                    null_material_renderer_count += 1
                try:
                    renderer = obj.read()
                    renderer_name = str(renderer.m_GameObject.read().m_Name)
                    if renderer_name.startswith("NATIVE_BOULDER_"):
                        material_names: list[str] = []
                        for material_pointer in renderer.m_Materials:
                            try:
                                material_names.append(str(material_pointer.read().m_Name))
                            except Exception:
                                material_names.append("<unresolved>")
                        boulder_renderer_materials[renderer_name] = material_names
                    if renderer_name.startswith("NATIVE_ROCK_"):
                        material_names = []
                        for material_pointer in renderer.m_Materials:
                            try:
                                material_names.append(str(material_pointer.read().m_Name))
                            except Exception:
                                material_names.append("<unresolved>")
                        rock_renderer_materials[renderer_name] = material_names
                    if ((renderer_name.startswith("NATIVE_TREE_") or
                         renderer_name.startswith("NATIVE_PERIMETER_TREE_")) and
                            ("Pine_var10_LOD0" in renderer_name or
                             "Pine_var11_LOD0" in renderer_name)):
                        material_names = []
                        for material_pointer in renderer.m_Materials:
                            try:
                                material_names.append(str(material_pointer.read().m_Name))
                            except Exception:
                                material_names.append("<unresolved>")
                        full_crown_pine_renderer_materials[renderer_name] = material_names
                except Exception as exc:
                    errors.append(f"could not inspect direct boulder renderer material association: {type(exc).__name__}: {exc}")
            for obj in env.objects:
                if obj.type.name != "Mesh":
                    continue
                mesh = obj.read()
                mesh_name = str(mesh.m_Name)
                submeshes = list(mesh.m_SubMeshes)
                vertex_count = int(mesh.m_VertexData.m_VertexCount)
                index_count = sum(int(submesh.indexCount) for submesh in submeshes)
                extents = mesh.m_LocalAABB.m_Extent
                extent_values = [float(extents.x), float(extents.y), float(extents.z)]
                if mesh_name in REQUIRED_COMPLETE_BOULDER_MESHES:
                    boulder_mesh_details[mesh_name] = {
                        "vertexCount": vertex_count,
                        "submeshCount": len(submeshes),
                        "indexCount": index_count,
                        "extents": extent_values,
                    }
                    requirements = REQUIRED_COMPLETE_BOULDER_MESHES[mesh_name]
                    if vertex_count < requirements["vertices"] or index_count < requirements["indices"] or len(submeshes) < 1:
                        errors.append(
                            f"complete boulder mesh is incomplete: {mesh_name}; vertices={vertex_count}, "
                            f"indices={index_count}, submeshes={len(submeshes)}"
                        )
                    if min(extent_values) < requirements["minimum_extent"]:
                        errors.append(
                            f"complete boulder mesh has an unexpectedly flat/open bound: {mesh_name}; extents={extent_values}"
                        )
                if mesh_name not in REQUIRED_COMPLETE_PINE_MESHES:
                    continue
                pine_mesh_details[mesh_name] = {
                    "vertexCount": vertex_count,
                    "submeshCount": len(submeshes),
                    "indexCount": index_count,
                    "extents": extent_values,
                }
                requirements = REQUIRED_COMPLETE_PINE_MESHES[mesh_name]
                if (vertex_count != requirements["vertices"] or
                        index_count != requirements["indices"] or
                        len(submeshes) != requirements["submeshes"]):
                    errors.append(
                        f"targeted pine is not its exact complete LOD0 mesh: {mesh_name}; vertices={vertex_count}, "
                        f"indices={index_count}, submeshes={len(submeshes)}"
                    )
                if extent_values[1] * 2 < requirements["minimum_height"]:
                    errors.append(
                        f"targeted pine has an unexpectedly short LOD0 bound: {mesh_name}; extents={extent_values}"
                    )
            for obj in env.objects:
                if obj.type.name != "Material":
                    continue
                try:
                    bundled_material_names.append(str(obj.read().m_Name))
                except Exception:
                    continue
            for obj in env.objects:
                if obj.type.name != "Texture2D":
                    continue
                data = obj.read_typetree()
                name = str(data.get("m_Name", ""))
                bundled_texture_count += 1
                bundled_texture_names.append(name)
                if bool(data.get("m_StreamingMipmaps", False)):
                    streaming_texture_names.append(name)
                # Runtime height/surface payloads are numerical textures and
                # must stay mip-less. Every visual map still requires a full
                # mip chain so player texture quality can govern its detail.
                if (int(data.get("m_MipCount", 0)) <= 1 and
                        name not in EXPECTED_RUNTIME_TERRAIN_PAYLOADS):
                    no_mipmap_texture_names.append(name)
                width = int(data.get("m_Width", 0))
                height = int(data.get("m_Height", 0))
                mip_count = int(data.get("m_MipCount", 0))
                streaming = bool(data.get("m_StreamingMipmaps", False))
                readable = bool(data.get("m_IsReadable", False))
                color_space = int(data.get("m_ColorSpace", -1))
                if name in EXPECTED_RUNTIME_TERRAIN_PAYLOADS:
                    runtime_terrain_payload_details[name] = {
                        "width": width,
                        "height": height,
                        "mipCount": mip_count,
                        "streamingMipmaps": streaming,
                        "readable": readable,
                        "colorSpace": color_space,
                    }
                    expected_width, expected_height = EXPECTED_RUNTIME_TERRAIN_PAYLOADS[name]
                    if (width, height) != (expected_width, expected_height):
                        errors.append(
                            f"runtime TerrainData payload has wrong dimensions: {name} is {width}x{height}, "
                            f"expected {expected_width}x{expected_height}"
                        )
                    if mip_count != 1 or streaming or not readable or color_space != 0:
                        errors.append(
                            f"runtime TerrainData payload violates the lossless linear-data contract: {name}; "
                            f"mips={mip_count}, streaming={streaming}, readable={readable}, colorSpace={color_space}"
                        )
                    continue
                if name in REQUIRED_NATIVE_TERRAIN_LAYER_TEXTURES:
                    native_terrain_layer_texture_details[name] = {
                        "width": width,
                        "height": height,
                        "mipCount": mip_count,
                        "streamingMipmaps": streaming,
                        "colorSpace": color_space,
                    }
                    expected_width, expected_height, expected_srgb = REQUIRED_NATIVE_TERRAIN_LAYER_TEXTURES[name]
                    if (width, height) != (expected_width, expected_height):
                        errors.append(
                            f"native TerrainLayer texture dimensions changed: {name} is {width}x{height}, "
                            f"expected {expected_width}x{expected_height}"
                        )
                    if mip_count <= 1 or streaming or bool(color_space) != expected_srgb:
                        errors.append(
                            f"native TerrainLayer texture violates its fidelity contract: {name}; "
                            f"mips={mip_count}, streaming={streaming}, colorSpace={color_space}"
                        )
                    continue
                if name not in EXPECTED_RENDER_TERRAIN_TEXTURE_DIMENSIONS:
                    if name in REQUIRED_FULL_CROWN_PINE_TEXTURES:
                        pine_texture_details[name] = {
                            "width": width,
                            "height": height,
                            "mipCount": mip_count,
                            "streamingMipmaps": streaming,
                        }
                    continue
                terrain_texture_details[name] = {
                    "width": width,
                    "height": height,
                    "mipCount": mip_count,
                    "streamingMipmaps": streaming,
                }
                if (width, height) != EXPECTED_RENDER_TERRAIN_TEXTURE_DIMENSIONS[name]:
                    errors.append(
                        f"{name} is {width}x{height}, expected maximum-detail "
                        f"{EXPECTED_RENDER_TERRAIN_TEXTURE_DIMENSIONS[name][0]}x{EXPECTED_RENDER_TERRAIN_TEXTURE_DIMENSIONS[name][1]}"
                    )
                if streaming:
                    errors.append(f"{name} has streaming mipmaps enabled; this can lower terrain detail at runtime")
            for obj in env.objects:
                if obj.type.name != "Texture3D":
                    continue
                data = obj.read_typetree()
                name = str(data.get("m_Name", ""))
                if name != EXPECTED_PVP_MAP_TONEMAP_LUT["name"]:
                    continue
                width = int(data.get("m_Width", 0))
                height = int(data.get("m_Height", 0))
                depth = int(data.get("m_Depth", 0))
                # Unity serializes this field as m_TextureFormat in this
                # build; retain m_Format as a compatibility fallback for a
                # future UnityPy type-tree spelling change.
                texture_format = int(data.get("m_TextureFormat", data.get("m_Format", -1)))
                mip_count = int(data.get("m_MipCount", 0))
                color_space = int(data.get("m_ColorSpace", -1))
                readable = bool(data.get("m_IsReadable", False))
                pvp_map_tonemap_lut_details = {
                    "width": width,
                    "height": height,
                    "depth": depth,
                    "format": texture_format,
                    "mipCount": mip_count,
                    "colorSpace": color_space,
                    "readable": readable,
                }
                for key in ("width", "height", "depth", "format", "mipCount", "colorSpace"):
                    if pvp_map_tonemap_lut_details[key] != EXPECTED_PVP_MAP_TONEMAP_LUT[key]:
                        errors.append(
                            "PVP-map external tonemap LUT violates its exact native contract: "
                            f"{key}={pvp_map_tonemap_lut_details[key]!r}, "
                            f"expected {EXPECTED_PVP_MAP_TONEMAP_LUT[key]!r}"
                        )
                break
            for name in EXPECTED_RENDER_TERRAIN_TEXTURE_DIMENSIONS:
                if name not in terrain_texture_details:
                    errors.append(f"missing high-detail terrain texture in bundle: {name}")
            for name in EXPECTED_RUNTIME_TERRAIN_PAYLOADS:
                if name not in runtime_terrain_payload_details:
                    errors.append(f"missing lossless runtime TerrainData payload in bundle: {name}")
            for name in REQUIRED_NATIVE_TERRAIN_LAYER_TEXTURES:
                if name not in native_terrain_layer_texture_details:
                    errors.append(f"missing native TerrainLayer texture in bundle: {name}")
            if not pvp_map_tonemap_lut_details:
                errors.append("bundle is missing the exact PVP-map AgX - Powerful external Texture3D LUT")
            for mesh_name in REQUIRED_COMPLETE_BOULDER_MESHES:
                if mesh_name not in boulder_mesh_details:
                    errors.append(f"bundle is missing complete required native LOD0 boulder mesh: {mesh_name}")
            for mesh_name in REQUIRED_COMPLETE_PINE_MESHES:
                if mesh_name not in pine_mesh_details:
                    errors.append(f"bundle is missing the audited exact native LOD0 pine mesh: {mesh_name}")
            for material_name in REQUIRED_COMPLETE_BOULDER_MATERIALS:
                if material_name not in bundled_material_names:
                    errors.append(f"bundle is missing complete boulder material closure member: {material_name}")
            for texture_name in REQUIRED_COMPLETE_BOULDER_TEXTURES:
                if texture_name not in bundled_texture_names:
                    errors.append(f"bundle is missing complete boulder texture closure member: {texture_name}")
            for material_name in REQUIRED_PINE_MATERIALS:
                if material_name not in bundled_material_names:
                    errors.append(f"bundle is missing native pine material closure member: {material_name}")
            for renderer_name, actual_materials in full_crown_pine_renderer_materials.items():
                if actual_materials != EXPECTED_FULL_CROWN_PINE_RENDERER_MATERIALS:
                    errors.append(
                        f"{renderer_name} does not retain the complete full-crown pine material order; "
                        f"expected={EXPECTED_FULL_CROWN_PINE_RENDERER_MATERIALS}, actual={actual_materials}"
                    )
            if len(full_crown_pine_renderer_materials) != 96:
                errors.append(
                    "bundle does not contain the expected mixed-canopy full-crown pine renderer population: "
                    f"{len(full_crown_pine_renderer_materials)}, expected 96 (36 playable + 60 perimeter)"
                )
            for index in range(EXPECTED_DIRECT_BOULDERS):
                boulder_name = f"NATIVE_BOULDER_{index:03d}"
                expected_proxy = EXPECTED_BOULDER_PROXY_BY_SLOT[index % len(EXPECTED_BOULDER_PROXY_BY_SLOT)]
                actual_materials = boulder_renderer_materials.get(boulder_name)
                if actual_materials != [expected_proxy]:
                    errors.append(
                        f"{boulder_name} does not use its matched complete boulder proxy; "
                        f"expected={[expected_proxy]}, actual={actual_materials}"
                    )
            for index in range(EXPECTED_DIRECT_ROCKS):
                rock_name = f"NATIVE_ROCK_{index:03d}"
                actual_materials = rock_renderer_materials.get(rock_name)
                if actual_materials != [EXPECTED_SMALL_ROCK_PROXY]:
                    errors.append(
                        f"{rock_name} does not use the audited closed small-boulder proxy; "
                        f"expected={[EXPECTED_SMALL_ROCK_PROXY]}, actual={actual_materials}"
                    )
            normalized_asset_names = {name.lower() for name in asset_names}
            for material_name, requirement in REQUIRED_PINE_RAW_MATERIAL_STATES.items():
                required_asset_name = requirement["asset"].lower()
                if required_asset_name not in normalized_asset_names:
                    errors.append(
                        f"bundle is missing required raw pine material asset: {required_asset_name}"
                    )
                bundled_text = bundled_pine_raw_material_states.get(material_name)
                if bundled_text is None:
                    errors.append(
                        f"bundle has no readable raw pine material TextAsset for: {material_name}"
                    )
                    continue
                for fragment in requirement["fragments"]:
                    if fragment not in bundled_text:
                        errors.append(
                            f"bundled raw pine material {material_name} no longer contains: {fragment}"
                        )
            for asset_name in REQUIRED_NATIVE_NORMAL_ASSETS:
                if not any(name.endswith(asset_name) for name in normalized_asset_names):
                    errors.append(f"bundle is missing required native normal-map asset: {asset_name}")
            for texture_name, expected_dimensions in REQUIRED_FULL_CROWN_PINE_TEXTURES.items():
                texture = pine_texture_details.get(texture_name)
                if texture is None:
                    errors.append(f"bundle is missing required full-crown pine texture closure member: {texture_name}")
                    continue
                if (texture["width"], texture["height"]) != expected_dimensions:
                    errors.append(
                        f"full-crown pine texture dimensions changed: {texture_name} is "
                        f"{texture['width']}x{texture['height']}, expected "
                        f"{expected_dimensions[0]}x{expected_dimensions[1]}"
                    )
                if texture["mipCount"] <= 1 or texture["streamingMipmaps"]:
                    errors.append(
                        f"full-crown pine texture violates filtered native-detail contract: {texture_name}; "
                        f"mips={texture['mipCount']}, streaming={texture['streamingMipmaps']}"
                    )
            if streaming_texture_names:
                errors.append(
                    "bundled textures have streaming mipmaps enabled, which can lower in-map detail: "
                    + ", ".join(streaming_texture_names[:5])
                )
            if no_mipmap_texture_names:
                errors.append(
                    "bundled textures are missing mip chains required for filtered high-detail rendering: "
                    + ", ".join(no_mipmap_texture_names[:5])
                )
            if null_material_renderer_count:
                errors.append(f"{null_material_renderer_count} of {mesh_renderer_count} MeshRenderers have null material references")
        except Exception as exc:
            errors.append(f"UnityPy bundle parse failed: {type(exc).__name__}: {exc}")

    report = {
        "bundle": str(BUNDLE),
        "sha256": hashlib.sha256(BUNDLE.read_bytes()).hexdigest() if BUNDLE.is_file() else None,
        "bytes": BUNDLE.stat().st_size if BUNDLE.is_file() else 0,
        "assetNames": asset_names,
        "prefabMarkerCount": len(marker_names) - len(missing_markers),
        "expectedPrefabMarkerCount": len(marker_names),
        "standaloneScenePveMarkerCount": len(pve_marker_names) - len(missing_pve_markers),
        "expectedStandaloneScenePveMarkerCount": len(pve_marker_names),
        "expectedOfficeCoreMeters": [EXPECTED_CORE_WIDTH_METERS, EXPECTED_CORE_LENGTH_METERS],
        "expectedCollisionTerrainMeters": [EXPECTED_COLLISION_WIDTH_METERS, EXPECTED_COLLISION_LENGTH_METERS],
        "expectedNativeTerrainVisualApronMeters": [EXPECTED_NATIVE_TERRAIN_WIDTH_METERS, EXPECTED_NATIVE_TERRAIN_LENGTH_METERS],
        "expectedTerrainVisualApronBeyondWallMeters": [EXPECTED_TERRAIN_VISUAL_APRON_X_METERS, EXPECTED_TERRAIN_VISUAL_APRON_Z_METERS],
        "terrainRoundTripReport": terrain_roundtrip_report,
        "directFoliageCounts": {
            "trees": direct_tree_count,
            "bushes": direct_bush_count,
            "grass": direct_grass_count,
            "rocks": direct_rock_count,
            "boulders": direct_boulder_count,
            "sandbags": direct_sandbag_count,
            "perimeterTrees": perimeter_tree_count,
            "perimeterBushes": perimeter_bush_count,
        },
        "expectedDirectFoliageCounts": {
            "trees": EXPECTED_DIRECT_TREES,
            "bushes": EXPECTED_DIRECT_BUSHES,
            "grass": EXPECTED_DIRECT_GRASS,
            "rocks": EXPECTED_DIRECT_ROCKS,
            "boulders": EXPECTED_DIRECT_BOULDERS,
            "sandbags": EXPECTED_DIRECT_SANDBAGS,
            "perimeterTrees": EXPECTED_PERIMETER_TREES,
            "perimeterBushes": EXPECTED_PERIMETER_BUSHES,
        },
        "treeTrunkGroundDatum": {
            "name": "NATIVE_TRUNK_GROUND_DATUM_ONE_SIXTH",
            "count": tree_trunk_ground_datum_count,
            "expected": expected_tree_trunk_ground_datum_count,
            "legacy25PercentCount": legacy_tree_trunk_ground_datum_count,
            "buriedMainTrunkFraction": 1 / 6,
            "pineReference": "full-rendered-bark-trunk",
            "oakReference": "native-oak-main-stem-length-from-oriented-capsule",
            "oakAdditionalTerrainEmbedMeters": 0.25,
        },
        "surfaceRendererNames": list(EXPECTED_SURFACE_RENDERERS),
        "surfaceRendererCount": len(EXPECTED_SURFACE_RENDERERS) - len(missing_surface_renderers),
        "expectedSurfaceRendererCount": len(EXPECTED_SURFACE_RENDERERS),
        "meshRendererCount": mesh_renderer_count,
        "nullMaterialRendererCount": null_material_renderer_count,
        "bundledTextureCount": bundled_texture_count,
        "bundledBoulderMeshDetails": boulder_mesh_details,
        "bundledPineMeshDetails": pine_mesh_details,
        "bundledBoulderMaterialNames": [
            name for name in bundled_material_names if name in REQUIRED_COMPLETE_BOULDER_MATERIALS
        ],
        "bundledBoulderTextureNames": [
            name for name in bundled_texture_names if name in REQUIRED_COMPLETE_BOULDER_TEXTURES
        ],
        "boulderRendererMaterials": boulder_renderer_materials,
        "rockRendererMaterials": rock_renderer_materials,
        "streamingTextureNames": streaming_texture_names,
        "texturesWithoutMipmaps": no_mipmap_texture_names,
        "terrainTextureDetails": terrain_texture_details,
        "runtimeTerrainPayloadDetails": runtime_terrain_payload_details,
        "nativeTerrainLayerTextureDetails": native_terrain_layer_texture_details,
        "pineTextureDetails": pine_texture_details,
        "pineRawMaterialSourceChecks": pine_raw_material_source_checks,
        "bundledPineRawMaterialStates": {
            material_name: {
                "bytes": len(text.encode("utf-8")),
                "sha256": hashlib.sha256(text.encode("utf-8")).hexdigest(),
            }
            for material_name, text in bundled_pine_raw_material_states.items()
        },
        "pvpMapTonemapLutDetails": pvp_map_tonemap_lut_details,
        "expectedPvpMapTonemapLut": EXPECTED_PVP_MAP_TONEMAP_LUT,
        "expectedRenderTerrainTextureDimensions": EXPECTED_RENDER_TERRAIN_TEXTURE_DIMENSIONS,
        "expectedRuntimeTerrainPayloads": EXPECTED_RUNTIME_TERRAIN_PAYLOADS,
        "expectedNativeTerrainLayerTextures": REQUIRED_NATIVE_TERRAIN_LAYER_TEXTURES,
        "playableCompleteLod0TreeMix": playable_tree_mix,
        "perimeterCompleteLod0TreeMix": perimeter_tree_mix,
        "playableTreesOutsideAuditedLod0Set": unverified_playable_trees,
        "perimeterTreesOutsideAuditedLod0Set": unverified_perimeter_trees,
        "playableRejectedBarePineRoots": visually_bare_pine_roots,
        "fullCrownPineRendererMaterials": full_crown_pine_renderer_materials,
        "nativeNormalBindings": native_normal_bindings,
        "forestVegetationSightRuntimeSourceChecks": vegetation_sight_source_checks,
        "pveAiProfileFrameworkSourceChecks": pve_ai_profile_source_checks,
        "pveAiProfileManifestChecks": pve_ai_profile_manifest_checks,
        "playablePveRuntimeSourceChecks": playable_pve_runtime_source_checks,
        "playablePveBuilderSourceChecks": playable_pve_builder_source_checks,
        "spawnHandoffRuntimeSourceChecks": spawn_handoff_source_checks,
        "standaloneTeamSpawnFrameworkSourceChecks": standalone_team_spawn_source_checks,
        "nativePvpOwnerFrameworkSourceChecks": native_pvp_owner_source_checks,
        "standaloneLifecycleFrameworkSourceChecks": standalone_lifecycle_source_checks,
        "operationPrefetchRuntimeSourceChecks": operation_prefetch_source_checks,
        "nativeTimeOfDayLightingSourceChecks": native_lighting_source_checks,
        "pvpMapVolumeSourceChecks": pvp_map_volume_source_checks,
        "pvpMapVolumeAuditSourceChecks": pvp_map_volume_audit_source_checks,
        "texture3dLoaderSourceChecks": texture3d_loader_source_checks,
        "runtimeTerrainReconstructionSourceChecks": runtime_terrain_source_checks,
        "treeGroundingRuntimeSourceChecks": tree_grounding_source_checks,
        "treeGroundingBuilderSourceChecks": tree_authoring_source_checks,
        "pineMaterialRuntimeSourceChecks": pine_material_runtime_source_checks,
        "pineMaterialBuilderSourceChecks": pine_material_builder_source_checks,
        "pineNeedleTextureImporterChecks": pine_needle_import_contract,
        "terrainSeamBuilderSourceChecks": terrain_seam_builder_source_checks,
        "nativeTerrainBrgGrassAuditSourceChecks": terrain_brg_audit_source_checks,
        "errors": errors,
        "pass": not errors and any(name.lower().endswith("ukrainianforestmap.prefab") for name in asset_names),
    }
    serialized_report = json.dumps(report, indent=2)
    if len(sys.argv) == 3 and sys.argv[1] == "--output":
        output_path = Path(sys.argv[2])
        output_path.parent.mkdir(parents=True, exist_ok=True)
        output_path.write_text(serialized_report + "\n", encoding="utf-8")
    elif len(sys.argv) != 1:
        raise SystemExit("usage: validate_ukrainian_forest_bundle.py [--output <report.json>]")
    print(serialized_report)
    return 0 if report["pass"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
