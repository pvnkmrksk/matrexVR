#!/usr/bin/env python3
"""Unit tests for tools/validate_extension_contracts.py."""
from __future__ import annotations

from pathlib import Path
import shutil
import tempfile
import unittest

import validate_extension_contracts as harness

REPO_ROOT = Path(__file__).resolve().parents[1]


class ExtensionContractValidatorTests(unittest.TestCase):
    def _make_minimal_repo(self, root: Path) -> None:
        (root / ".gitignore").write_text("Library/\nBuilds/\nRWT_Cache/\nRealWorldTerrainPrefs.xml\n", encoding="utf-8")
        for folder in (
            "Assets/Scripts",
            "Assets/Scenes",
            "Assets/Resources/ConfigurationUI",
            "Assets/StreamingAssets/Templates",
            "Assets/StreamingAssets/Examples",
            "ProjectSettings",
            "tools",
            "docs/agents",
        ):
            (root / folder).mkdir(parents=True, exist_ok=True)

        # Pair every directory and file inside Assets/ with a .meta file
        scene = root / "Assets/Scenes/Choice.unity"
        scene.write_text("%YAML 1.1\n", encoding="utf-8")
        guid = "0094462a0c85490ae978b6f0ae21f1fc"
        (root / "Assets/Scenes/Choice.unity.meta").write_text(f"fileFormatVersion: 2\nguid: {guid}\n", encoding="utf-8")

        runtime_cs = root / "Assets/Scripts/SampleRuntime.cs"
        runtime_cs.write_text("public sealed class SampleRuntime {}\n", encoding="utf-8")

        schemas = {name: {"type": "object", "properties": {}} for name in harness.REQUIRED_SCHEMAS}
        (root / "Assets/Resources/ConfigurationUI/schemas.json").write_text(
            __import__("json").dumps(schemas), encoding="utf-8"
        )
        (root / "Assets/Resources/ConfigurationUI/choice-assets.json").write_text(
            '{"schemaVersion":1,"scenes":{}}', encoding="utf-8"
        )
        (root / "Assets/StreamingAssets/Templates/choice.template.json").write_text("{}", encoding="utf-8")
        (root / "Assets/StreamingAssets/Examples/sample.example.json").write_text("{}", encoding="utf-8")

        for item in list((root / "Assets").rglob("*")):
            if item.suffix == ".meta":
                continue
            meta = Path(str(item) + ".meta")
            if not meta.exists():
                meta.write_text("fileFormatVersion: 2\nguid: 11111111111111111111111111111111\n", encoding="utf-8")

        (root / "ProjectSettings/EditorBuildSettings.asset").write_text(
            f"m_Scenes:\n  - enabled: 1\n    path: Assets/Scenes/Choice.unity\n    guid: {guid}\n",
            encoding="utf-8",
        )
        shutil.copy2(REPO_ROOT / "tools/matrex_control_mcp.py", root / "tools/matrex_control_mcp.py")
        (root / "tools/matrex_control_mcp.py.lock").write_text("version = 1\n", encoding="utf-8")
        shutil.copy2(
            REPO_ROOT / "Assets/Scripts/ExperimentControlEndpoint.Extended.cs",
            root / "Assets/Scripts/ExperimentControlEndpoint.Extended.cs",
        )
        (root / "Assets/Scripts/ExperimentControlEndpoint.Extended.cs.meta").write_text(
            "fileFormatVersion: 2\nguid: 22222222222222222222222222222222\n", encoding="utf-8"
        )
        import importlib.util

        spec = importlib.util.spec_from_file_location("_mcp", root / "tools/matrex_control_mcp.py")
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        tool_list = " ".join(entry[0] for entry in mod.TOOLS)
        (root / "docs/ai-control.md").write_text(f"# MCP\n\n{tool_list}\n", encoding="utf-8")
        (root / "README.md").write_text("# MATREX VR\n", encoding="utf-8")
        for rel in harness.REQUIRED_AGENT_DOCS:
            (root / rel).write_text("# Guide\n", encoding="utf-8")

    def test_synthetic_clean_repo_passes(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self._make_minimal_repo(root)
            self.assertEqual([], harness.validate_repository(root))

    def test_catches_orphan_and_outside_meta_files(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self._make_minimal_repo(root)
            (root / "Assets/Scripts/Ghost.cs.meta").write_text("guid: deadbeef\n", encoding="utf-8")
            (root / "docs/stray.meta").write_text("guid: deadbeef\n", encoding="utf-8")
            errors = harness.check_meta_pairing(root)
            self.assertEqual(2, len(errors), errors)

    def test_catches_editor_scratch_script_in_assets_scripts(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self._make_minimal_repo(root)
            bad = root / "Assets/Scripts/BuildScratchDesign.cs"
            bad.write_text("#if UNITY_EDITOR\npublic class BuildScratchDesign {}\n#endif\n", encoding="utf-8")
            (root / "Assets/Scripts/BuildScratchDesign.cs.meta").write_text("guid: 33333333333333333333333333333333\n", encoding="utf-8")
            errors = harness.check_scripts_hygiene(root)
            self.assertTrue(any("BuildScratchDesign.cs" in e for e in errors), errors)

    def test_catches_unreferenced_docs_json_dump(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self._make_minimal_repo(root)
            (root / "docs/debug-dump-20261205.json").write_text("{}", encoding="utf-8")
            errors = harness.check_docs_hygiene(root)
            self.assertTrue(any("debug-dump-20261205.json" in e for e in errors), errors)

    def test_catches_duplicate_build_scene(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self._make_minimal_repo(root)
            guid = "0094462a0c85490ae978b6f0ae21f1fc"
            (root / "ProjectSettings/EditorBuildSettings.asset").write_text(
                f"m_Scenes:\n  - enabled: 1\n    path: Assets/Scenes/Choice.unity\n    guid: {guid}\n"
                f"  - enabled: 0\n    path: Assets/Scenes/Choice.unity\n    guid: {guid}\n",
                encoding="utf-8",
            )
            errors = harness.check_build_scenes(root)
            self.assertTrue(any("Duplicate scene entry" in e for e in errors), errors)

    def test_catches_mcp_doc_mismatch(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self._make_minimal_repo(root)
            (root / "docs/ai-control.md").write_text("# Incomplete MCP docs\n", encoding="utf-8")
            errors = harness.check_mcp_parity(root)
            self.assertTrue(any("missing from docs/ai-control.md" in e for e in errors), errors)

    def test_catches_broken_relative_markdown_and_html_links_across_docs(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            self._make_minimal_repo(root)
            (root / "docs/custom-guide.md").write_text(
                "# Guide\n\n"
                "```markdown\n[fenced example](does-not-exist-in-fence.md)\n```\n\n"
                "See `[inline](ignored.md)` and [broken](missing-target.md).\n",
                encoding="utf-8",
            )
            (root / "README.md").write_text(
                '# MATREX VR\n<img src="docs/missing-diagram.png" alt="missing" />\n',
                encoding="utf-8",
            )
            errors = harness.check_docs_hygiene(root)
            self.assertEqual(2, len(errors), errors)
            self.assertTrue(any("docs/custom-guide.md: missing-target.md" in e for e in errors), errors)
            self.assertTrue(any("README.md: docs/missing-diagram.png" in e for e in errors), errors)


if __name__ == "__main__":
    unittest.main()
