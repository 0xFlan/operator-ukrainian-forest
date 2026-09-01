from __future__ import annotations

import json
import re
import unittest
from pathlib import Path


REPOSITORY_ROOT = Path(__file__).resolve().parents[1]
RUNTIME_PATH = REPOSITORY_ROOT / "source" / "runtime" / "OperatorUkrainianForestPlugin.cs"
MANIFEST_PATH = (
    REPOSITORY_ROOT
    / "source"
    / "operator_map_packages"
    / "community.ukrainian-forest"
    / "operator-map-package.json"
)
EXACT_SCENE_PATH = "Assets/Maps/UkrainianForest/Scenes/UkrainianForest.unity"
READY_MARKER = "MODDED_OPERATIONS_RUNTIME_CONTRACT_READY"
FAILURE_MARKER = "MODDED_OPERATIONS_RUNTIME_CONTRACT_FAILED"


def find_matching_brace(source: str, opening: int) -> int:
    depth = 0
    index = opening
    state = "code"
    while index < len(source):
        current = source[index]
        following = source[index + 1] if index + 1 < len(source) else ""
        if state == "line-comment":
            if current in "\r\n":
                state = "code"
        elif state == "block-comment":
            if current == "*" and following == "/":
                state = "code"
                index += 1
        elif state == "string":
            if current == "\\":
                index += 1
            elif current == '"':
                state = "code"
        elif state == "character":
            if current == "\\":
                index += 1
            elif current == "'":
                state = "code"
        else:
            if current == "/" and following == "/":
                state = "line-comment"
                index += 1
            elif current == "/" and following == "*":
                state = "block-comment"
                index += 1
            elif current == '"':
                state = "string"
            elif current == "'":
                state = "character"
            elif current == "{":
                depth += 1
            elif current == "}":
                depth -= 1
                if depth == 0:
                    return index
        index += 1
    raise AssertionError("C# method body has no matching closing brace.")


def extract_method(source: str, name: str) -> str:
    declaration = re.search(
        rf"\bprivate\s+(?:static\s+)?[\w:.,<>\[\]\s]+?\s+{re.escape(name)}\s*\(",
        source,
    )
    if declaration is None:
        raise AssertionError(f"Could not find private method {name}.")
    opening = source.find("{", declaration.end())
    if opening < 0:
        raise AssertionError(f"Could not find opening brace for {name}.")
    closing = find_matching_brace(source, opening)
    return source[declaration.start() : closing + 1]


class StandaloneRuntimeReadinessTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.runtime = RUNTIME_PATH.read_text(encoding="utf-8")
        cls.manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
        cls.map = cls.manifest["maps"][0]

    def test_manifest_and_companion_use_the_exact_same_scene_and_markers(self) -> None:
        companion = self.map["runtimeCompanion"]
        self.assertEqual(EXACT_SCENE_PATH, self.map["scenePath"])
        self.assertEqual(READY_MARKER, companion["readyMarkerName"])
        self.assertEqual(FAILURE_MARKER, companion["failureMarkerName"])
        self.assertIn(f'private const string StandaloneScenePath = "{EXACT_SCENE_PATH}";', self.runtime)
        self.assertIn(f'"{READY_MARKER}";', self.runtime)
        self.assertIn(f'"{FAILURE_MARKER}";', self.runtime)

        exact_scene = extract_method(self.runtime, "IsExactStandaloneForestScene")
        self.assertIn("scene.path", exact_scene)
        self.assertIn("StandaloneScenePath", exact_scene)
        self.assertNotIn("scene.name", exact_scene)

    def test_navigation_and_world_results_gate_ready_publication(self) -> None:
        prepare = extract_method(self.runtime, "PrepareStandalonePackageScene")
        navigation = prepare.index("var navigationResult = EnsureStandaloneNavigationGraph(terrain)")
        navigation_failure = prepare.index("if (!navigationResult.Succeeded)", navigation)
        world = prepare.index("var worldResult = ValidateStandaloneWorldContract", navigation_failure)
        world_failure = prepare.index("if (!worldResult.Succeeded)", world)
        applied = prepare.index("applied = true", world_failure)
        ready = prepare.index("ready: true", applied)
        self.assertLess(navigation, navigation_failure)
        self.assertLess(navigation_failure, world)
        self.assertLess(world, world_failure)
        self.assertLess(world_failure, applied)
        self.assertLess(applied, ready)
        self.assertIn(
            "private StandaloneValidationResult EnsureStandaloneNavigationGraph",
            self.runtime,
        )
        self.assertIn(
            "private StandaloneValidationResult ValidateStandaloneWorldContract",
            self.runtime,
        )
        self.assertNotIn("LogStandaloneWorldContract", self.runtime)

    def test_all_exact_scene_rejections_publish_failure(self) -> None:
        process = extract_method(self.runtime, "ProcessStandalonePackageScene")
        prepare = extract_method(self.runtime, "PrepareStandalonePackageScene")
        reject = extract_method(self.runtime, "RejectStandalonePackageScene")
        generation = extract_method(self.runtime, "BeginStandaloneSceneGeneration")
        legacy_failure = extract_method(self.runtime, "FailMapLoad")
        self.assertIn("catch (Exception ex)", process)
        self.assertIn("RejectStandalonePackageScene", process)
        self.assertGreaterEqual(prepare.count("RejectStandalonePackageScene"), 7)
        self.assertIn("ready: false", reject)
        self.assertIn("RuntimeFailureMarkerName", reject)
        self.assertIn("inheritedFailures.Count != 0", generation)
        self.assertIn("RejectStandalonePackageScene", generation)
        self.assertIn("IsExactStandaloneForestScene(failureScene)", legacy_failure)
        self.assertIn("ready: false", legacy_failure)

    def test_terminal_marker_is_exactly_one_and_failure_wins(self) -> None:
        publish = extract_method(
            self.runtime,
            "TryPublishStandaloneRuntimeContractMarker",
        )
        self.assertIn("IsExactStandaloneForestScene(scene)", publish)
        self.assertIn("var failureWins = ready && failureMarkers.Count != 0", publish)
        self.assertIn("readyMarkers.Concat(failureMarkers)", publish)
        self.assertIn("SceneManager.MoveGameObjectToScene(marker, scene)", publish)
        self.assertIn("finalReadyCount == 1 && finalFailureCount == 0", publish)
        self.assertIn("finalReadyCount == 0 && finalFailureCount == 1", publish)
        self.assertIn("if (failureWins)", publish)

    def test_inactive_authored_pve_markers_remain_navigation_eligible(self) -> None:
        markers = extract_method(self.runtime, "GetAuthoredPveMarkers")
        navigation = extract_method(self.runtime, "EnsureStandaloneNavigationGraph")
        world = extract_method(self.runtime, "EvaluateStandaloneWorldContract")
        self.assertIn("GetComponentsInChildren<Transform>(true)", markers)
        self.assertNotIn("activeInHierarchy", markers)
        self.assertIn("var authoredPveMarkers = GetAuthoredPveMarkers(mapRoot)", navigation)
        self.assertIn("astar.IsPointOnNavmesh(marker.position)", navigation)
        self.assertIn("rejectedMarkerCount != 0", navigation)
        self.assertIn("ownedGraphCount != 1", navigation)
        self.assertIn("standaloneRvoSimulator.isActiveAndEnabled", navigation)
        self.assertIn("var authoredPveMarkers = GetAuthoredPveMarkers(root)", world)
        self.assertIn("pveMarkersOnGraph != allPveMarkers.Length", world)

    def test_ordinary_enemy_capacity_and_post_snap_spacing_fail_closed(self) -> None:
        operation = next(
            operation
            for operation in self.map["operations"]
            if operation["operationId"] == "community.ukrainian-forest.pve"
        )
        self.assertEqual(10, operation["minEnemies"])
        self.assertEqual(60, operation["maxEnemies"])
        self.assertIn("private const int ForestEnemyMarkerCount = 240;", self.runtime)
        self.assertIn(
            "private const float ForestEnemyMarkerMinimumPlanarSeparation = 2f;",
            self.runtime,
        )

        spacing = extract_method(
            self.runtime,
            "TryValidateOrdinaryEnemyMarkerSpacing",
        )
        self.assertIn("StringComparer.OrdinalIgnoreCase", spacing)
        self.assertIn("duplicateNames=", spacing)
        self.assertIn("duplicatePosition=", spacing)
        self.assertIn("ForestEnemyMarkerMinimumPlanarSeparation", spacing)

        navigation = extract_method(self.runtime, "EnsureStandaloneNavigationGraph")
        world = extract_method(self.runtime, "EvaluateStandaloneWorldContract")
        for method in (navigation, world):
            self.assertIn("TryValidateOrdinaryEnemyMarkerSpacing", method)
            self.assertIn("postSnapEnemyMinimumPlanarSeparation", method)
            self.assertIn("enemyMarkerSpacing=", method)
        self.assertNotIn("PVE_HVTSpawn_", spacing)

    def test_legacy_prefab_path_cannot_publish_ready_for_exact_scene(self) -> None:
        legacy = extract_method(self.runtime, "ApplyLoadedPrefab")
        guard = legacy.index("if (!IsExactStandaloneForestScene(mapDestinationScene))")
        publish = legacy.index(
            "PublishRuntimeContractMarker(mapRoot, RuntimeReadyMarkerName)",
            guard,
        )
        self.assertLess(guard, publish)

    def test_exact_package_scene_has_one_network_and_population_owner(self) -> None:
        prepare = extract_method(self.runtime, "PrepareStandalonePackageScene")
        self.assertNotIn("GroundAirbornePlayerControllers", prepare)
        self.assertNotIn("PrepareNativeRaidManagerForForest", prepare)
        self.assertNotIn("ReleaseDeferredForestPveAllPlayersLoaded", prepare)

        owner = extract_method(self.runtime, "IsFrameworkOwnedStandaloneGeneration")
        self.assertIn("standaloneSceneHandle == 0", owner)
        self.assertIn("IsExactStandaloneForestScene", owner)

        for method_name in (
            "PrepareGameModeSpawnPath",
            "ProcessPreMapSpawnSafety",
            "RewritePlayerSpawnPosition",
            "RewriteSelectedSpawnTransform",
            "ProcessSpawnSafetyRepair",
            "ProcessPveMode",
        ):
            method = extract_method(self.runtime, method_name)
            self.assertIn("IsFrameworkOwnedStandaloneGeneration()", method)

        for method_name in (
            "AllowInfiltrationServerAllPlayersLoadedInstance",
            "AllowNativeRaidSpawnInstance",
        ):
            method = extract_method(self.runtime, method_name)
            self.assertIn("IsFrameworkOwnedStandaloneGeneration()", method)
            self.assertIn("return true;", method)


if __name__ == "__main__":
    unittest.main()
