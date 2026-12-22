"""Run with the original local Fusion package, without starting Unity."""
from hashlib import sha256
from io import BytesIO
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
