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
            "decompiled/release-0.4.17/OperatorUkrainianForest/OperatorUkrainianForestPlugin.cs",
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
