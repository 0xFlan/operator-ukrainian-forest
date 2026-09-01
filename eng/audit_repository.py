from __future__ import annotations

import json
import re
import sys
from pathlib import Path
from urllib.parse import unquote


ROOT = Path(__file__).resolve().parents[1]
TEXT_SUFFIXES = {".cs", ".csproj", ".json", ".md", ".py", ".ps1", ".txt", ".yaml", ".yml"}
FORBIDDEN_BINARY_SUFFIXES = {".dll", ".pdb", ".zip"}
PRIVATE_PATTERNS = {
    "operating-system account path": re.compile(r"(?i)[A-Z]:[\\/]Users[\\/](?!<)"),
    "private author-workspace path": re.compile(r"(?i)D:[\\/]Operator_GroceryStore_Mod"),
    "private picture path": re.compile(r"(?i)OneDrive[\\/]Pictures"),
}
LINK_PATTERN = re.compile(r"(?<!!)\[[^\]]+\]\((?P<target>[^)]+)\)")


def repository_files() -> list[Path]:
    return [
        path
        for path in ROOT.rglob("*")
        if path.is_file()
        and ".git" not in path.parts
        and "bin" not in path.parts
        and "obj" not in path.parts
        and "Library" not in path.parts
        and "Temp" not in path.parts
        and "Logs" not in path.parts
        and "__pycache__" not in path.parts
    ]


def required_paths() -> tuple[str, ...]:
    common = ("README.md", "LICENSE", "CHANGELOG.md", "SECURITY.md")
    if ROOT.name == "operator-modded-operations":
        return common + (
            "src/OperatorModdedOperations/CerberusNativeTabFix.cs",
            "src/OperatorModdedOperations/NativeBundleAssetLoader.cs",
            "src/OperatorModdedOperations/OperatorModdedOperations.csproj",
            "decompiled/README.md",
            "decompiled/release-0.3.19/CerberusNativeTabFix.cs",
            "packaging/README-PACKAGE-PLACEHOLDER.md",
            "MODDED_OPERATIONS_TECHNICAL_BIBLE.md",
        )
    if ROOT.name == "operator-ukrainian-forest":
        return common + (
            "source/runtime/OperatorUkrainianForestPlugin.cs",
            "source/runtime/NativeAssetBundleLoader.cs",
            "source/runtime/OperatorUkrainianForest.csproj",
            "source/runtime_bundle_project/Assets/Editor/BuildHillyUkrainianForestBundle.cs",
            "source/runtime_bundle_project/Packages/manifest.json",
            "source/runtime_bundle_project/Packages/packages-lock.json",
            "source/runtime_bundle_project/ProjectSettings/ProjectVersion.txt",
            "tools/validate_ukrainian_forest_bundle.py",
            "tools/audit_pvp_map_volume_profile.py",
            "schemas/operator-map-package-v2.schema.json",
            "decompiled/README.md",
            "decompiled/release-0.4.19/OperatorUkrainianForest/OperatorUkrainianForestPlugin.cs",
            "packaging/README-PACKAGE-PLACEHOLDER.md",
            "UKRAINIAN_FOREST_TECHNICAL_BIBLE.md",
        )
    return common


def check_markdown_links(path: Path, text: str, errors: list[str]) -> None:
    for match in LINK_PATTERN.finditer(text):
        target = match.group("target").strip().strip("<>")
        if target.startswith(("http://", "https://", "mailto:", "#", "<")):
            continue
        relative = unquote(target.split("#", 1)[0])
        if not relative:
            continue
        destination = (path.parent / relative).resolve()
        if not destination.exists():
            errors.append(f"broken Markdown link: {path.relative_to(ROOT)} -> {target}")


def main() -> int:
    errors: list[str] = []
    files = repository_files()

    for relative in required_paths():
        if not (ROOT / relative).is_file():
            errors.append(f"missing required source/publication file: {relative}")

    if ROOT.name == "operator-ukrainian-forest":
        authored = (ROOT / "source/runtime/OperatorUkrainianForestPlugin.cs").read_text(
            encoding="utf-8", errors="replace"
        )
        builder = (
            ROOT
            / "source/runtime_bundle_project/Assets/Editor/BuildHillyUkrainianForestBundle.cs"
        ).read_text(encoding="utf-8", errors="replace")
        decompiled = (
            ROOT
            / "decompiled/release-0.4.19/OperatorUkrainianForest/OperatorUkrainianForestPlugin.cs"
        ).read_text(encoding="utf-8", errors="replace")
        decompiled_readme = (ROOT / "decompiled/README.md").read_text(
            encoding="utf-8", errors="replace"
        )
        manifest = json.loads(
            (
                ROOT
                / "source/operator_map_packages/community.ukrainian-forest/operator-map-package.json"
            ).read_text(encoding="utf-8")
        )
        schema = json.loads(
            (ROOT / "schemas/operator-map-package-v2.schema.json").read_text(
                encoding="utf-8"
            )
        )

        for fragment in (
            'public const string PluginVersion = "0.4.23";',
            '[BepInDependency("operator.modded-operations", "0.3.33")]',
            "ConfigureForestVegetationVisionBlockers(mapRoot.transform)",
            "graph.SetDimensions(width, depth, nodeSize);",
            "ForestEnemyMarkerCount = 240",
            "ForestEnemyMarkerMinimumPlanarSeparation = 2f",
            "TryValidateOrdinaryEnemyMarkerSpacing",
            "TryResolveWalkableMarkerPosition",
            "reservedEnemyPositions",
            "reassignedEnemyMarkerCount",
            "postSnapEnemyMinimumPlanarSeparation",
        ):
            if fragment not in authored:
                errors.append(f"current authored Forest contract is missing: {fragment}")
        for fragment in (
            '[BepInPlugin("operator.ukrainianforest", "Operator Ukrainian Forest", "0.4.19")]',
            'public const string PluginVersion = "0.4.19";',
            "ConfigureForestVegetationVisionBlockers(mapRoot.transform)",
            ".SetDimensions(num2, num3, 1f);",
        ):
            if fragment not in decompiled:
                errors.append(f"current decompiled Forest contract is missing: {fragment}")
        for fragment in (
            'PveExfilMarkerName = "PVE_ExfilZone_00"',
            "PveExfilX = 0f",
            "PveExfilZ = 7f",
            "PveExfilCenterX = 1.3259258f",
            "PveExfilSizeX = 25.236944f",
            "HeightAtExterior(PveExfilX, PveExfilZ) + PveMarkerGroundOffset",
        ):
            if fragment not in builder:
                errors.append(f"current Forest extraction authoring contract is missing: {fragment}")
        for fragment in (
            "PveEnemySelectableMinimum = 10",
            "PveEnemySelectableMaximum = 60",
            "PveEnemyMarkerColumns = 20",
            "PveEnemyMarkerRows = 12",
            "PveEnemyMarkerMinimumPlanarSeparation = 2f",
            "AddStandalonePveEnemyMarkerSet(mapRoot)",
            "ValidatePveEnemyMarkerSet(mapRoot.transform)",
            'AddInactiveContractMarker(metadata.transform, "PVE_ENEMY_RANGE_10_60")',
            "spawnMarkers=289; team=20; ffa=24; pveEnemy=240; pveEnemySelectable=10-60; absoluteEnemyCap=60",
        ):
            if fragment not in builder:
                errors.append(f"current Forest 60-enemy authoring contract is missing: {fragment}")
        for fragment in (
            "version: 0.4.19",
            "bytes: 298496",
            "SHA-256: 85FC1478A8E04FDA37CB2CBAD08D26231F3C4ECABD6A5F19899484948A763E74",
            "decompiler: ILSpy command-line tool 10.1.1.8388",
            "output: decompiled/release-0.4.19",
        ):
            if fragment not in decompiled_readme:
                errors.append(f"decompiled Forest release identity is missing: {fragment}")

        if manifest.get("version") != "0.3.26":
            errors.append("current Forest package version is not 0.3.26")
        companion = manifest.get("maps", [{}])[0].get("runtimeCompanion", {})
        expected_companion = {
            "pluginGuid": "operator.ukrainianforest",
            "pluginVersion": "0.4.23",
            "sha256": "4bf99e412bcc2650846c21038abd53a0339dbb898f7c1cbcfdefd48570b3e585",
            "melonLoaderSha256": "60fb13f69d232aacd7008a3602cf07e5f9310a3a90687cc0de898e1a4009cc61",
            "runtimeContentId": "21ed37c821547d245c96c1095cd8215ac01d28336862410c8a2b0ffd6997794d",
            "readyMarkerName": "MODDED_OPERATIONS_RUNTIME_CONTRACT_READY",
            "failureMarkerName": "MODDED_OPERATIONS_RUNTIME_CONTRACT_FAILED",
        }
        if companion != expected_companion:
            errors.append("current Forest runtime companion identity is wrong")
        pve_operations = [
            operation
            for operation in manifest.get("maps", [{}])[0].get("operations", [])
            if operation.get("operationId") == "community.ukrainian-forest.pve"
        ]
        if len(pve_operations) != 1:
            errors.append("current Forest package must contain exactly one canonical PVE operation")
        elif (
            pve_operations[0].get("minEnemies") != 10
            or pve_operations[0].get("maxEnemies") != 60
        ):
            errors.append("current Forest package PVE range is not exactly 10 through 60")
        operation_properties = schema.get("$defs", {}).get("operation", {}).get(
            "properties", {}
        )
        if operation_properties.get("maxEnemies", {}).get("maximum") != 100:
            errors.append("schema absolute maxEnemies cap is not exactly 100")
        expected_files = {
            "content/operator_ukrainian_forest": (
                631340591,
                "64de83050b9239043fc2c230ba832474fbaa33b5d991855616ae777814ad63a0",
            ),
            "content/operator_ukrainian_forest_scene": (
                17633893,
                "04dc5ac36ef3f0b1d1f1588050102201d1bc6736595e7ac684b45a07070a6f98",
            ),
        }
        actual_files = {
            entry.get("path"): (entry.get("bytes"), entry.get("sha256"))
            for entry in manifest.get("files", [])
        }
        for path, identity in expected_files.items():
            if actual_files.get(path) != identity:
                errors.append(f"current Forest bundle identity is wrong: {path}")

    for path in files:
        relative = path.relative_to(ROOT)
        if path.suffix.lower() in FORBIDDEN_BINARY_SUFFIXES:
            errors.append(f"binary release artifact is in Git source tree: {relative}")
        if path.stat().st_size >= 90 * 1024 * 1024:
            errors.append(f"file exceeds normal Git blob limit policy: {relative}")
        if path.suffix.lower() not in TEXT_SUFFIXES:
            continue
        text = path.read_text(encoding="utf-8", errors="replace")
        for label, pattern in PRIVATE_PATTERNS.items():
            if pattern.search(text):
                errors.append(f"{label}: {relative}")
        if path.suffix.lower() == ".md":
            check_markdown_links(path, text, errors)
        if path.suffix.lower() == ".json":
            try:
                json.loads(text)
            except json.JSONDecodeError as exc:
                errors.append(f"invalid JSON: {relative}:{exc.lineno}:{exc.colno}: {exc.msg}")

    if errors:
        print("repository audit failed:")
        for error in errors:
            print(f"- {error}")
        return 1

    print(
        f"repository audit passed: root={ROOT.name}; files={len(files)}; "
        f"required={len(required_paths())}"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
