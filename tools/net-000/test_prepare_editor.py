"""Run with the original local Fusion package, without starting Unity."""
from hashlib import sha256
from io import BytesIO
import os
from pathlib import Path
import re
import subprocess
import sys
import tarfile
import tempfile
import unittest

import prepare_editor


def contents(data):
    entries = {}
    with tarfile.open(fileobj=BytesIO(data), mode="r:gz") as archive:
        for member in archive:
            if member.name in entries:
                raise ValueError("Duplicate archive entry")
            payload = archive.extractfile(member).read() if member.isfile() else b""
            entries[member.name] = (member.type, member.mode, sha256(payload).hexdigest())
    return entries


class OfflineScriptTest(unittest.TestCase):
    def test_shell_and_embedded_python_parse_before_import(self):
        script = Path(__file__).with_name("run-offline.sh")
        subprocess.run(["bash", "-n", script], check=True)
        # Bash checks heredoc delimiters but never parses the XML checker itself.
        blocks = re.findall(r"^ *python3 - [^\n]*<<'(\w+)'\n(.*?)^\1$",
                            script.read_text(), re.MULTILINE | re.DOTALL)
        self.assertTrue(any("ET.parse(" in body for _, body in blocks))
        for index, (_, body) in enumerate(blocks):
            compile(body, f"{script} block {index}", "exec")

    def test_import_only_stops_before_voice_and_checks_logs(self):
        script = Path(__file__).resolve().with_name("run-offline.sh")
        git_dir = subprocess.check_output(["git", "rev-parse", "--absolute-git-dir"],
                                          cwd=script.parent, text=True).strip()
        for mode, expected in (("clean", 0), ("exception", 2), ("log", 2), ("missing", 1),
                               ("invalid", 1), ("wrong_type", 1), ("empty", 1), ("nan", 1),
                               ("no_quit", 1), ("version_failed", 1), ("exit", 7)):
            with self.subTest(mode=mode), tempfile.TemporaryDirectory() as temp:
                root = Path(temp)
                editor = root / "fake editor"
                editor.write_text("""#!/usr/bin/env bash
set -eu
if [[ $1 == -version ]]; then
  echo 6000.7.1f1
  if [[ $MODE == version_failed ]]; then exit 9; fi
  exit 0
fi
[[ $2 == -projectPath && $6 == -importPackage && $7 == */Fusion-Original.unitypackage ]]
echo import >> calls
if [[ $MODE == exit ]]; then exit 7; fi
echo 'Unity Editor version: 6000.7.1f1 (fixture)' > "$9"
if [[ $MODE == exception ]]; then echo 'InvalidOperationException: fixture' >&2; fi
if [[ $MODE == log ]]; then echo 'InvalidOperationException: fixture' >> "$9"; fi
if [[ $MODE != no_quit ]]; then echo 'Batchmode quit successfully invoked' >> "$9"; fi
fusion="$3/Assets/Photon/Fusion"
mkdir -p "$fusion/Assemblies" "$fusion/Resources"
echo fixture > "$fusion/Assemblies/Fusion.Runtime.dll"
case "$MODE" in
  invalid) echo fixture ;;
  empty) echo '{"TypeId":"NetworkProjectConfig","AssembliesToWeave":[]}' ;;
  nan) echo '{"TypeId":"NetworkProjectConfig","AssembliesToWeave":["A"],"Value":NaN}' ;;
  wrong_type) echo '{"TypeId":"NetworkProjectConfig","AssembliesToWeave":"Assembly-CSharp"}' ;;
  *) echo '{"TypeId":"NetworkProjectConfig","AssembliesToWeave":["Assembly-CSharp"]}' ;;
esac > "$fusion/Resources/NetworkProjectConfig.fusion"
if [[ $MODE != missing ]]; then echo fixture > "$fusion/Resources/PhotonAppSettings.asset"; fi
""")
                editor.chmod(0o700)
                env = dict(os.environ, UNITY_EDITOR=str(editor), MODE=mode,
                           GIT_DIR=git_dir, GIT_WORK_TREE=str(root))
                result = subprocess.run(["bash", script, SDK.resolve(), "--import-only"],
                                        cwd=root, env=env, capture_output=True)
                self.assertEqual(result.returncode, expected, result.stderr)
                if mode == "version_failed":
                    self.assertFalse((root / "calls").exists())
                    self.assertFalse((root / "artifacts").exists())
                    continue
                self.assertEqual((root / "calls").read_text().splitlines(), ["import"])
                project, = (root / "artifacts/NET-000").glob("run.*/game")
                self.assertNotIn("com.photonengine.voice-fusion",
                                 (project / "Packages/manifest.json").read_text())
                config = project / "Assets/Photon/Fusion/Resources/NetworkProjectConfig.fusion"
                if config.exists():
                    self.assertNotIn("PhotonVoice.Fusion", config.read_text())
                self.assertFalse((project / "Assets/Net000").exists())

    def test_import_only_rejects_mixed_modes_before_editor(self):
        script = Path(__file__).resolve().with_name("run-offline.sh")
        for options in (["--import-only", "--tests-only"], ["--unity-67-compat", "--import-only"]):
            result = subprocess.run(["bash", script, SDK.resolve(), *options], cwd=script.parent,
                                    env=dict(os.environ, UNITY_EDITOR="/bin/false"), capture_output=True)
            self.assertEqual(result.returncode, 1)
            self.assertIn(b"--import-only takes no other options", result.stderr)


class EditorCompatibilityTest(unittest.TestCase):
    def test_only_editor_source_changes(self):
        raw = SDK.read_bytes()
        self.assertEqual(sha256(raw).hexdigest(), prepare_editor.PACKAGE)
        original = contents(raw)
        with tempfile.TemporaryDirectory() as temp:
            copy = Path(temp) / "copy.unitypackage"
            prepare_editor.prepare(SDK, copy)
            result = contents(copy.read_bytes())
            self.assertEqual(original.keys(), result.keys())
            changed = [name for name in original if original[name] != result[name]]
            self.assertEqual(len(changed), 1)
            target = changed[0]
            self.assertEqual(original[target][2], prepare_editor.EDITOR)
            with tarfile.open(copy) as archive:
                source = archive.extractfile(target).read().decode()
                # Never include the third-party source in assertion diagnostics.
                for anchor in ("typeof(UnityEngine.Object), InternalGetValueFuncType",
                               "_Draw.DynamicInvoke(label, null, getter, setter)",
                               "OnPostprocessAllAssets",
                               "NetworkProjectConfigUtilities.EnsureNetworkProjectConfigAssetExists();",
                               "PhotonAppSettingsEditor.EnsurePhotonAppSettingsAssetExists();"):
                    self.assertTrue(anchor in source, f"Missing editor binding: {anchor}")
                for method in ("EnsureNetworkProjectConfigAssetExists", "EnsurePhotonAppSettingsAssetExists"):
                    self.assertTrue(f"public static void {method}()" in source, method)
                    early = rf"\[InitializeOnLoadMethod\]\s+public static void {method}\("
                    self.assertFalse(bool(re.search(early, source)), method)
        self.assertEqual(sha256(SDK.read_bytes()).hexdigest(), prepare_editor.PACKAGE)

    def test_wrong_package_never_creates_output(self):
        with tempfile.TemporaryDirectory() as temp:
            source, dest = Path(temp) / "other", Path(temp) / "copy"
            source.write_bytes(b"different version")
            with self.assertRaises(ValueError):
                prepare_editor.prepare(source, dest)
            self.assertFalse(dest.exists())

    def test_existing_file_is_preserved(self):
        with tempfile.TemporaryDirectory() as temp:
            dest = Path(temp) / "existing"
            dest.write_bytes(b"untouched")
            with self.assertRaises(FileExistsError):
                prepare_editor.prepare(SDK, dest)
            self.assertEqual(dest.read_bytes(), b"untouched")

    def test_editor_and_anchors_are_pinned(self):
        with self.assertRaises(ValueError):
            prepare_editor.adapt_editor(b"other editor version")
        for text in ("missing", "twice twice"):
            with self.assertRaises(ValueError):
                prepare_editor.change_once(text, "twice", "modified")


if __name__ == "__main__":
    SDK = Path(sys.argv.pop(1))
    unittest.main()
