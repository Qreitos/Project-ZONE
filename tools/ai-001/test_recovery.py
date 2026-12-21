"""AI-001: recovery drill for a fixed synthetic text fixture, never a project backup tool."""
import hashlib
import json
import os
from pathlib import Path
import stat
import subprocess
import sys
import tempfile
from textwrap import dedent
import unittest
import uuid


ASSET = "Assets/Example.prefab"
META = ASSET + ".meta"
FILES = (".gitignore", "notes.txt", "old.txt", "new.txt", "run.sh", ASSET, META,
         "limit.py", "test_limit.py")
GUID = "0123456789abcdef0123456789abcdef"


def git(root, *args):
    # Do not inherit the caller's Git index, object directory, filters or hooks.
    env = {"PATH": os.environ["PATH"], "HOME": str(root), "GIT_CONFIG_NOSYSTEM": "1",
           "GIT_CONFIG_GLOBAL": os.devnull, "GIT_OPTIONAL_LOCKS": "0", "LC_ALL": "C"}
    return subprocess.check_output(["git", "-C", str(root), *args], env=env)


def create(root):
    root.mkdir(mode=0o700)
    git(root, "init", "-q", "--template=", "-b", "fixture")
    (root / "Assets").mkdir()


def seed(root):
    create(root)
    (root / ".gitignore").write_text(".env\noutput/\n")
    (root / "notes.txt").write_text("staged note\n")
    (root / "old.txt").write_text("removed in working copy\n")
    (root / "run.sh").write_text("#!/bin/sh\nexit 0\n")
    (root / "run.sh").chmod(0o755)
    (root / ASSET).write_text("name: Sample\n")
    (root / META).write_text(f"fileFormatVersion: 2\nguid: {GUID}\n")
    (root / "limit.py").write_text("def can_add(current, added, limit):\n    raise NotImplementedError\n")
    (root / "test_limit.py").write_text(dedent("""\
        import unittest
        from limit import can_add


        class LimitTest(unittest.TestCase):
            def test_limit(self):
                cases = [(0, 0, 0, True), (0, 1, 0, False), (3, 1, 5, True),
                         (3, 2, 5, True), (3, 3, 5, False), (5, 0, 5, True), (6, 0, 5, False)]
                for current, added, limit, expected in cases:
                    with self.subTest(current=current, added=added, limit=limit):
                        self.assertIs(can_add(current, added, limit), expected)
        """))
    git(root, "add", "--", *[name for name in FILES if name != "new.txt"])
    (root / "notes.txt").write_text("staged note\nworking note\n")
    (root / "new.txt").write_text("untracked note\n")
    (root / "old.txt").unlink()
    (root / ASSET).write_text("name: Updated\n")
    marker = uuid.uuid4().hex
    (root / ".env").write_text(marker)
    (root / "output").mkdir()
    (root / "output/result.txt").write_text(marker)
    return marker


def capture(root):
    index = {}
    for entry in git(root, "ls-files", "--stage").decode().splitlines():
        details, name = entry.split("\t")
        mode, _, stage = details.split()
        if name not in FILES or stage != "0" or mode not in ("100644", "100755"):
            raise ValueError("Unexpected index entry")
        index[name] = [int(mode[-3:], 8), git(root, "show", ":" + name).decode()]
    work = {}
    for name in FILES:
        path = root / name
        if path.is_symlink() or path.resolve() != root.resolve() / name:
            raise ValueError("Unexpected link")
        if path.exists():
            work[name] = [stat.S_IMODE(path.stat().st_mode), path.read_text()]
    return json.dumps({"index": index, "work": work}, sort_keys=True).encode()


def restore(data, expected_digest, target):
    if hashlib.sha256(data).hexdigest() != expected_digest:
        raise ValueError("Checkpoint mismatch")
    state = json.loads(data)
    if (set(state["index"]) != set(FILES) - {"new.txt"}
            or set(state["work"]) != set(FILES) - {"old.txt"}):
        raise ValueError("Incomplete fixture")
    create(target)  # Exclusive creation also rejects an existing empty directory.
    for layer in ("index", "work"):
        for name, (mode, content) in state[layer].items():
            path = target / name
            path.write_text(content)
            path.chmod(mode)
        if layer == "index":
            git(target, "add", "--", *state[layer])
            (target / "old.txt").unlink()


def fingerprint(root):
    return {name: (stat.S_IMODE((root / name).stat().st_mode),
                   hashlib.sha256((root / name).read_bytes()).hexdigest())
            for name in FILES if (root / name).is_file()}


class RecoveryTest(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(prefix="zone-ai001-")
        self.addCleanup(temp.cleanup)
        self.base = Path(temp.name)
        self.source = self.base / "original"
        self.marker = seed(self.source)
        self.data = capture(self.source)
        self.digest = hashlib.sha256(self.data).hexdigest()
        self.target = self.base / "restored"

    def test_round_trip(self):
        self.assertNotIn(self.marker.encode(), self.data)
        restore(self.data, self.digest, self.target)
        for args in (("status", "--porcelain=v1", "-uall"), ("diff", "--cached", "--binary"),
                     ("diff", "--binary"), ("ls-files", "--stage")):
            before = git(self.source, *args)
            self.assertTrue(before)
            self.assertEqual(before, git(self.target, *args))
        self.assertEqual(fingerprint(self.source), fingerprint(self.target))
        self.assertEqual(capture(self.target), self.data)
        self.assertNotEqual(git(self.target, "show", ":notes.txt"), (self.target / "notes.txt").read_bytes())
        self.assertIn(GUID, (self.target / META).read_text())
        self.assertTrue(os.access(self.target / "run.sh", os.X_OK))
        self.assertFalse((self.target / ".env").exists())
        self.assertFalse((self.target / "output").exists())

    def test_rejects_corruption_and_missing_metadata(self):
        changed = bytes([self.data[0] ^ 1]) + self.data[1:]
        with self.assertRaisesRegex(ValueError, "mismatch"):
            restore(changed, self.digest, self.target)
        state = json.loads(self.data)
        del state["work"][META]
        partial = json.dumps(state).encode()
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            restore(partial, hashlib.sha256(partial).hexdigest(), self.target)
        self.assertFalse(self.target.exists())
        self.assertEqual(capture(self.source), self.data)

    def test_refuses_existing_destination(self):
        with self.assertRaises(FileExistsError):
            restore(self.data, self.digest, self.source)
        self.assertEqual(capture(self.source), self.data)
        self.assertEqual((self.source / ".env").read_text(), self.marker)

    def test_retry_uses_the_same_regression_cases(self):
        baseline = fingerprint(self.source)
        for name, operator in (("rejected", "<"), ("corrected", "<=")):
            attempt = self.base / name
            restore(self.data, self.digest, attempt)
            (attempt / "limit.py").write_text(
                f"def can_add(current, added, limit):\n    return current + added {operator} limit\n")
            result = subprocess.run(
                [sys.executable, "-B", "-m", "unittest", "-v", "test_limit"],
                cwd=attempt, capture_output=True, text=True, timeout=15)
            if name == "rejected":
                self.assertEqual(result.returncode, 1)
                self.assertIn("failures=3", result.stderr)
            else:
                self.assertEqual(result.returncode, 0, result.stderr)
            changed = fingerprint(attempt)
            self.assertEqual(changed.keys(), baseline.keys())
            self.assertEqual({p for p in changed if changed[p] != baseline[p]}, {"limit.py"})
            self.assertEqual(git(self.source, "ls-files", "--stage"), git(attempt, "ls-files", "--stage"))
        self.assertEqual(capture(self.source), self.data)


if __name__ == "__main__":
    unittest.main()
