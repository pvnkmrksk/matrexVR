#!/usr/bin/env python3
"""Automated repository hygiene, asset, scene, MCP parity, and extension contract gate.

Run `python3 tools/validate_extension_contracts.py` before committing custom experiments,
new parameters, satellite terrains, MCP changes, or documentation updates.
"""
from __future__ import annotations

import argparse
import importlib.util
import json
from pathlib import Path
import re
import sys
from urllib.parse import unquote, urlsplit

MAX_FILE_BYTES = 95 * 1024 * 1024
IGNORED_TOP_DIRS = {
    ".git",
    "Library",
    "Temp",
    "Obj",
    "Logs",
    "UserSettings",
    ".local",
    ".integration",
    ".release-work",
    "Preview",
    "Builds",
    "RWT_Cache",
    "__pycache__",
    ".pytest_cache",
}
REQUIRED_SCHEMAS = {
    "system",
    "sequence",
    "choice",
    "swarm",
    "kannadi",
    "optomotor",
    "rugosity",
    "dynamic-choice",
}
REQUIRED_AGENT_DOCS = [
    "AGENTS.md",
    "docs/agents/README.md",
    "docs/agents/custom-experiments.md",
    "docs/agents/mcp.md",
    "docs/agents/documentation.md",
    "docs/agents/runtime.md",
    "docs/agents/experiments.md",
    "docs/agents/release.md",
]
DATED_DUMP_RE = re.compile(r"20\d{6}")
GUID_RE = re.compile(r"guid:\s*([0-9a-f]{32})")
BUILD_SCENE_RE = re.compile(r"-\s+enabled:\s*(\d+)\s+path:\s*([^\n]+?)\s+guid:\s*([0-9a-f]{32})")
CONTROL_METHODS_RE = re.compile(r"ControlMethods\s*=\s*\{([^}]+)\}")
MD_LINK_RE = re.compile(r"!?\[[^\]]*\]\(([^)]+)\)")
HTML_ATTR_LINK_RE = re.compile(r'(?:href|src)=["\']([^"\']+)["\']')
INLINE_CODE_RE = re.compile(r"`[^`]*`")


def _strip_markdown_code(text: str) -> str:
    cleaned: list[str] = []
    in_fence = False
    fence_marker = ""
    for line in text.splitlines():
        stripped = line.lstrip()
        if stripped.startswith("```") or stripped.startswith("~~~"):
            marker = stripped[:3]
            if not in_fence:
                in_fence = True
                fence_marker = marker
            elif marker == fence_marker:
                in_fence = False
            cleaned.append("")
            continue
        if in_fence:
            cleaned.append("")
        else:
            cleaned.append(INLINE_CODE_RE.sub("", line))
    return "\n".join(cleaned)


def _check_markdown_relative_links(doc_path: Path, root: Path, errors: list[str]) -> None:
    rel = doc_path.relative_to(root).as_posix()
    scannable = _strip_markdown_code(doc_path.read_text(encoding="utf-8", errors="replace"))
    targets = MD_LINK_RE.findall(scannable) + HTML_ATTR_LINK_RE.findall(scannable)
    for raw_target in targets:
        cleaned_target = raw_target.strip()
        if not cleaned_target:
            continue
        target_str = cleaned_target.split()[0].strip("<>")
        if not target_str or target_str.startswith("#"):
            continue
        parsed = urlsplit(target_str)
        if parsed.scheme or parsed.netloc or not parsed.path:
            continue
        resolved = (doc_path.parent / unquote(parsed.path)).resolve()
        if not resolved.exists():
            errors.append(f"Broken relative link in {rel}: {raw_target}")


def _iter_repo_paths(root: Path):
    stack = [root]
    while stack:
        current = stack.pop()
        for entry in sorted(current.iterdir()):
            rel = entry.relative_to(root)
            if rel.parts[0] in IGNORED_TOP_DIRS or entry.name == ".DS_Store":
                continue
            if entry.is_symlink():
                continue
            yield entry
            if entry.is_dir() and entry.name != "__pycache__":
                stack.append(entry)


def check_file_sizes_and_gitignore(root: Path) -> list[str]:
    errors: list[str] = []
    gitignore = root / ".gitignore"
    if not gitignore.is_file():
        errors.append("Missing root .gitignore.")
    else:
        ig_text = gitignore.read_text(encoding="utf-8", errors="replace")
        for token in ("RWT_Cache", "RealWorldTerrainPrefs.xml", "Builds"):
            if token not in ig_text:
                errors.append(f".gitignore must exclude '{token}'.")

    for path in _iter_repo_paths(root):
        if path.is_file():
            size = path.stat().st_size
            if size > MAX_FILE_BYTES:
                mib = size / (1024 * 1024)
                errors.append(
                    f"{path.relative_to(root).as_posix()} is {mib:.2f} MiB (exceeds 95 MiB repository limit)."
                )
    return errors


def check_meta_pairing(root: Path) -> list[str]:
    errors: list[str] = []
    assets = root / "Assets"
    if not assets.is_dir():
        return ["Missing Assets/ directory."]

    for path in assets.rglob("*"):
        if path.name.startswith(".") or "__pycache__" in path.parts:
            continue
        rel_assets = path.relative_to(assets).as_posix()
        if path.suffix == ".meta":
            target = path.with_suffix("")
            if not target.exists():
                errors.append(f"Orphan .meta file without asset: {path.relative_to(root).as_posix()}")
        else:
            # Respect .gitignore conventions: *.json.meta and Assets/Infinity* are git-ignored by default.
            if path.suffix.lower() == ".json" or rel_assets.startswith("Infinity"):
                continue
            meta = Path(str(path) + ".meta")
            if not meta.is_file():
                errors.append(f"Asset missing paired .meta file: {path.relative_to(root).as_posix()}")

    for path in _iter_repo_paths(root):
        rel = path.relative_to(root)
        if rel.parts[0] != "Assets" and path.is_file() and path.suffix == ".meta":
            errors.append(f"Unexpected .meta file outside Assets/: {rel.as_posix()}")
    return errors


def check_scripts_hygiene(root: Path) -> list[str]:
    errors: list[str] = []
    scripts_dir = root / "Assets/Scripts"
    if not scripts_dir.is_dir():
        return ["Missing Assets/Scripts/ directory."]

    for subdir in scripts_dir.rglob("*"):
        if subdir.is_dir() and subdir.name == "Editor":
            errors.append(
                f"Editor subdirectory inside Assets/Scripts/ is prohibited ({subdir.relative_to(root).as_posix()}); place Editor scripts in Assets/Editor/."
            )

    for cs_path in sorted(scripts_dir.rglob("*.cs")):
        text = cs_path.read_text(encoding="utf-8", errors="replace").lstrip("\ufeff").strip()
        rel = cs_path.relative_to(root).as_posix()
        if not text:
            errors.append(f"Empty script in Assets/Scripts/: {rel}")
            continue
        non_comment = [
            line.strip()
            for line in text.splitlines()
            if line.strip() and not line.strip().startswith("//")
        ]
        if not non_comment:
            errors.append(f"Commented-out dead script in Assets/Scripts/: {rel}")
            continue
        if non_comment[0].startswith("#if UNITY_EDITOR"):
            errors.append(
                f"Whole-file #if UNITY_EDITOR script in {rel}; move Editor tools/validators to Assets/Editor/ or Python generators to tools/."
            )
        if "[MenuItem(" in text:
            errors.append(
                f"[MenuItem] attribute found in runtime script {rel}; Editor menu tools belong in Assets/Editor/."
            )
    return errors


def check_docs_hygiene(root: Path) -> list[str]:
    errors: list[str] = []
    docs_dir = root / "docs"
    if not docs_dir.is_dir():
        return ["Missing docs/ directory."]

    reference_corpus_parts: list[str] = []
    for candidate in [
        root / "README.md",
        root / "AGENTS.md",
        *sorted(docs_dir.rglob("*.md")),
        *(sorted((root / "tools").rglob("*.py")) if (root / "tools").is_dir() else []),
        *(sorted((root / "Assets/Editor").rglob("*.cs")) if (root / "Assets/Editor").is_dir() else []),
    ]:
        if candidate.is_file() and not candidate.is_relative_to(docs_dir / "site"):
            reference_corpus_parts.append(candidate.read_text(encoding="utf-8", errors="replace"))
    corpus = "\n".join(reference_corpus_parts)

    for json_file in sorted(docs_dir.glob("*.json")):
        _parse_strict_json(json_file, root, errors)
        if DATED_DUMP_RE.search(json_file.name) and json_file.name not in corpus:
            errors.append(
                f"Unreferenced dated JSON dump in docs/ root: {json_file.relative_to(root).as_posix()} (keep temporary validation logs in .local/)."
            )

    markdown_docs = [
        root / "README.md",
        root / "AGENTS.md",
        *(p for p in sorted(docs_dir.rglob("*.md")) if not p.is_relative_to(docs_dir / "site")),
    ]
    seen_docs: set[Path] = set()
    for md_path in markdown_docs:
        if md_path in seen_docs or not md_path.is_file():
            continue
        seen_docs.add(md_path)
        _check_markdown_relative_links(md_path, root, errors)
    return errors


def check_build_scenes(root: Path) -> list[str]:
    errors: list[str] = []
    ebs_path = root / "ProjectSettings/EditorBuildSettings.asset"
    if not ebs_path.is_file():
        return ["Missing ProjectSettings/EditorBuildSettings.asset."]

    text = ebs_path.read_text(encoding="utf-8", errors="replace")
    seen_paths: set[str] = set()
    matches = BUILD_SCENE_RE.findall(text)
    if not matches:
        errors.append("No scenes parsed from ProjectSettings/EditorBuildSettings.asset.")
        return errors

    for _enabled, raw_path, guid in matches:
        scene_rel = raw_path.strip()
        if scene_rel in seen_paths:
            errors.append(f"Duplicate scene entry in EditorBuildSettings.asset: {scene_rel}")
        seen_paths.add(scene_rel)
        scene_file = root / scene_rel
        if not scene_file.is_file():
            errors.append(f"Scene in EditorBuildSettings.asset does not exist: {scene_rel}")
            continue
        meta_file = Path(str(scene_file) + ".meta")
        if meta_file.is_file():
            m = GUID_RE.search(meta_file.read_text(encoding="utf-8", errors="replace"))
            if m and m.group(1) != guid:
                errors.append(
                    f"GUID mismatch in EditorBuildSettings.asset for {scene_rel}: expected {m.group(1)}, found {guid}"
                )
    return errors


def _parse_strict_json(path: Path, root: Path, errors: list[str]):
    try:
        raw = path.read_text(encoding="utf-8")
        return json.loads(
            raw,
            parse_constant=lambda c: (_ for _ in ()).throw(ValueError(f"Non-standard JSON constant {c}")),
        )
    except Exception as exc:
        errors.append(f"Invalid JSON in {path.relative_to(root).as_posix()}: {exc}")
        return None


def check_schemas_and_templates(root: Path) -> list[str]:
    errors: list[str] = []
    schemas_path = root / "Assets/Resources/ConfigurationUI/schemas.json"
    if not schemas_path.is_file():
        errors.append("Missing Assets/Resources/ConfigurationUI/schemas.json.")
    else:
        schemas = _parse_strict_json(schemas_path, root, errors)
        if isinstance(schemas, dict):
            missing = sorted(REQUIRED_SCHEMAS - set(schemas.keys()))
            if missing:
                errors.append(f"schemas.json missing required schema families: {missing}")

    choice_assets = root / "Assets/Resources/ConfigurationUI/choice-assets.json"
    if not choice_assets.is_file():
        errors.append("Missing Assets/Resources/ConfigurationUI/choice-assets.json.")
    else:
        _parse_strict_json(choice_assets, root, errors)

    for folder_rel in ("Assets/StreamingAssets/Templates", "Assets/StreamingAssets/Examples"):
        folder = root / folder_rel
        if not folder.is_dir():
            errors.append(f"Missing {folder_rel}/ directory.")
            continue
        for json_path in sorted(folder.rglob("*.json")):
            _parse_strict_json(json_path, root, errors)
    return errors


def check_mcp_parity(root: Path) -> list[str]:
    errors: list[str] = []
    mcp_py = root / "tools/matrex_control_mcp.py"
    mcp_lock = root / "tools/matrex_control_mcp.py.lock"
    endpoint_ext = root / "Assets/Scripts/ExperimentControlEndpoint.Extended.cs"
    ai_doc = root / "docs/ai-control.md"

    for required in (mcp_py, mcp_lock, endpoint_ext, ai_doc):
        if not required.is_file():
            errors.append(f"Missing MCP contract file: {required.relative_to(root).as_posix()}")
    if errors:
        return errors

    spec = importlib.util.spec_from_file_location("_matrex_mcp_check", mcp_py)
    module = importlib.util.module_from_spec(spec)
    assert spec and spec.loader
    spec.loader.exec_module(module)
    tools = getattr(module, "TOOLS", [])
    tool_names = [entry[0] for entry in tools]
    py_methods = [entry[1] for entry in tools]
    if len(tool_names) != len(set(tool_names)):
        errors.append("Duplicate MCP tool names in tools/matrex_control_mcp.py.")
    if len(py_methods) != len(set(py_methods)):
        errors.append("Duplicate control method mappings in tools/matrex_control_mcp.py.")

    ext_text = endpoint_ext.read_text(encoding="utf-8", errors="replace")
    m = CONTROL_METHODS_RE.search(ext_text)
    if not m:
        errors.append("Could not locate ControlMethods array in ExperimentControlEndpoint.Extended.cs.")
    else:
        cs_methods = re.findall(r'"([^"]+)"', m.group(1))
        if set(py_methods) != set(cs_methods):
            only_py = sorted(set(py_methods) - set(cs_methods))
            only_cs = sorted(set(cs_methods) - set(py_methods))
            errors.append(
                f"MCP Python/C# method mismatch: only_in_python={only_py}, only_in_csharp={only_cs}"
            )

    doc_text = ai_doc.read_text(encoding="utf-8", errors="replace")
    undocumented = sorted(name for name in tool_names if name not in doc_text)
    if undocumented:
        errors.append(f"MCP tools missing from docs/ai-control.md: {undocumented}")
    return errors


def check_agent_harness_docs(root: Path) -> list[str]:
    errors: list[str] = []
    for rel in REQUIRED_AGENT_DOCS:
        doc_path = root / rel
        if not doc_path.is_file():
            errors.append(f"Missing required agent harness guide: {rel}")
            continue
        _check_markdown_relative_links(doc_path, root, errors)
    return errors


def validate_repository(root: Path) -> list[str]:
    root = root.resolve()
    errors: list[str] = []
    errors.extend(check_file_sizes_and_gitignore(root))
    errors.extend(check_meta_pairing(root))
    errors.extend(check_scripts_hygiene(root))
    errors.extend(check_docs_hygiene(root))
    errors.extend(check_build_scenes(root))
    errors.extend(check_schemas_and_templates(root))
    errors.extend(check_mcp_parity(root))
    errors.extend(check_agent_harness_docs(root))
    seen_errors: list[str] = []
    for err in errors:
        if err not in seen_errors:
            seen_errors.append(err)
    return seen_errors


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--root",
        type=Path,
        default=Path(__file__).resolve().parents[1],
        help="Repository root to validate (defaults to parent of tools/).",
    )
    args = parser.parse_args(argv)
    errors = validate_repository(args.root)
    if errors:
        for err in errors:
            print(f"FAIL: {err}", file=sys.stderr)
        print(f"\n{len(errors)} extension contract error(s) found.", file=sys.stderr)
        return 1
    print(
        "PASS: Extension contracts verified (0 orphan/missing .meta files, 0 Editor scratch scripts in Assets/Scripts, "
        "0 unreferenced docs dumps, all files <= 95 MiB, unique valid EditorBuildSettings scenes, valid schemas/templates, "
        "1:1 MCP tool/C#/doc parity, and valid AGENTS.md harness links)."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
