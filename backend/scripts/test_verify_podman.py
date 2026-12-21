"""Regression tests using only synthetic processes and simulated Podman responses."""
from contextlib import chdir
import hashlib
import io
import os
from pathlib import Path
import signal
import subprocess
import sys
import tempfile
import threading
import unittest
from unittest.mock import patch
import zipfile

import verify_podman as launcher


class LauncherTest(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.socket = self.root / "socket"
        self.socket.touch()
        self.inode = self.socket.stat().st_ino

    def test_signals_and_timeout(self):
        # The grandchild ignores TERM. Its parent reaps it on termination.
        child = """
import signal, subprocess, sys
p = subprocess.Popen([sys.executable, "-c",
    "import signal,sys; signal.signal(signal.SIGTERM,signal.SIG_IGN); print('ready',flush=True); signal.pause()"],
    stdout=subprocess.PIPE)
def stop(*args):
    p.kill()
    p.wait()
    sys.exit(0)
signal.signal(signal.SIGTERM, stop)
p.stdout.readline()
print(p.pid, flush=True)
signal.pause()
"""
        for sig in (signal.SIGTERM, signal.SIGINT, signal.SIGHUP, None):
            with self.subTest(signal=sig):
                command = [sys.executable, "-c", child]
                log = self.root / "log"
                interrupted = []
                if sig:
                    old = signal.signal(sig, lambda number, frame: interrupted.append(number))
                    timer = threading.Timer(0.5, os.kill, args=(os.getpid(), sig))
                    timer.start()
                try:
                    with log.open("wb") as stream:
                        rc = launcher.supervise(command, {}, stream, interrupted, timeout=2, grace=1)
                    self.assertEqual(128 + sig if sig else 124, rc)
                    with self.assertRaises(ProcessLookupError):
                        os.kill(int(log.read_text()), 0)
                finally:
                    if sig:
                        timer.cancel()
                        timer.join()
                        signal.signal(sig, old)

    def test_cleanup_failure_retains_build_result_and_removes_home(self):
        for result in (0, 7, 124):
            homes = []

            def build(command, env, log, interrupted, cwd):
                home = Path(env["HOME"])
                homes.append(home)
                self.assertEqual(list(cwd.iterdir()), [])
                self.assertEqual(cwd.parent, home)
                self.assertTrue(Path(command[command.index("-f") + 1]).is_absolute())
                (home / "zone-test.properties").write_text("synthetic")
                return result

            with self.subTest(result=result), \
                    patch.object(launcher, "verified_socket", return_value=(self.socket, self.inode)), \
                    patch.object(launcher, "supervise", side_effect=build), \
                    patch.object(launcher, "check_outputs"), \
                    patch.object(subprocess, "check_output", side_effect=subprocess.CalledProcessError(1, "podman")), \
                    patch.object(signal, "signal"):
                self.assertEqual(result or 1, launcher.verify("/synthetic"))
                self.assertFalse(homes[0].exists())

    def test_timeout_kills_unresponsive_process(self):
        command = [sys.executable, "-c", "import signal; signal.signal(signal.SIGTERM,signal.SIG_IGN); signal.pause()"]
        with (self.root / "log").open("wb") as stream:
            self.assertEqual(124, launcher.supervise(command, {}, stream, [], timeout=0.5, grace=0.2))

    def test_concurrent_launcher_cannot_start_second_build(self):
        # A separate process attempts entry while the first launcher is running Maven.
        contender = """
import sys
sys.path.insert(0, sys.argv[1])
import verify_podman
verify_podman.verify_locked = lambda *args: 0
sys.exit(verify_podman.verify('/synthetic'))
"""
        def launch():
            return subprocess.run([sys.executable, "-IB", "-c", contender, str(Path(launcher.__file__).parent)],
                                  capture_output=True, timeout=10)

        def build(command, *args, **kwargs):
            self.assertEqual(command[-2:], ["clean", "verify"])
            second = launch()
            self.assertEqual(1, second.returncode)
            self.assertIn(b"already running", second.stderr)
            return 0

        with chdir(self.root), patch.object(launcher, "verified_socket", return_value=(self.socket, self.inode)), \
                patch.object(launcher, "supervise", side_effect=build) as maven, \
                patch.object(launcher, "check_outputs"), patch.object(launcher, "cleanup"), patch.object(signal, "signal"):
            self.assertEqual(0, launcher.verify("/synthetic"))
            maven.assert_called_once()
            self.assertEqual(0, launch().returncode)

    def test_cleanup_checks_ownership_and_leftovers(self):
        cid = "a" * 64
        for labels, remaining, removed in [('{"zone.run":"other"}', "", False),
                                            ('{"zone.run":"ours","org.testcontainers":"true"}', cid, True)]:
            responses = [cid, labels] + ([""] if removed else []) + [remaining, "", ""]
            with patch.object(subprocess, "check_output", side_effect=responses) as podman:
                with self.assertRaises(RuntimeError):
                    launcher.cleanup(self.socket, self.inode, "ours")
                self.assertEqual(removed, any("rm" in call.args[0] for call in podman.call_args_list))
                self.assertFalse(any("prune" in call.args[0] for call in podman.call_args_list))

    def test_rejects_wrong_runtime_directory(self):
        with patch.dict(os.environ, XDG_RUNTIME_DIR=str(self.root)):
            with self.assertRaises(RuntimeError):
                launcher.verified_socket()

    def test_detects_credential_in_each_output(self):
        audit = self.root / "audit"
        audit.mkdir()
        marker = b"00000000-1111-2222-3333-444444444444"
        (audit / hashlib.sha256(marker).hexdigest()).touch()
        log = self.root / "build.log"
        for name in ("build.log", "surefire-reports/test.xml", "failsafe-reports/test.xml", "quarkus.log"):
            log.touch()
            path = self.root / name
            path.parent.mkdir(exist_ok=True)
            path.write_bytes(marker)
            with self.assertRaisesRegex(RuntimeError, "Credential leak"):
                launcher.check_outputs(log, audit, self.root, False)
            path.unlink()

    def test_detects_credential_in_nested_jar(self):
        audit = self.root / "audit"
        audit.mkdir()
        marker = b"00000000-1111-2222-3333-444444444444"
        (audit / hashlib.sha256(marker).hexdigest()).touch()
        log = self.root / "build.log"
        log.touch()
        inner = io.BytesIO()
        with zipfile.ZipFile(inner, "w", zipfile.ZIP_DEFLATED) as archive:
            archive.writestr("RunTimeConfigCustomizer.class", marker)
        outer = self.root / "app.jar"
        with zipfile.ZipFile(outer, "w", zipfile.ZIP_DEFLATED) as archive:
            archive.writestr("lib/generated-bytecode.jar", inner.getvalue())
        self.assertNotIn(marker, outer.read_bytes())
        with self.assertRaisesRegex(RuntimeError, "Credential leak"):
            launcher.check_outputs(log, audit, self.root, False)


if __name__ == "__main__":
    unittest.main()
