import importlib.util
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

spec = importlib.util.spec_from_file_location("profiling", Path(__file__).with_name("run-live.py"))
trial = importlib.util.module_from_spec(spec)
spec.loader.exec_module(trial)


class EvidenceTests(unittest.TestCase):
    def setUp(self):
        self.profile = (100, 10, 0)
        self.server = [
            "ready=Server rate=30 delay=100 jitter=10 loss=0",
            "admission=accepted", "admission=accepted",
            "ticks=240 elapsedUs=8000000 updates=500 maxBatch=2 cpuMs=124 allocated=12345678 gc=0 "
            "p50Us=24 p95Us=30 p99Us=50 maxUs=123",
            "bytesIn=8000 bytesOut=12345 packetsIn=485 packetsOut=480 gameQueue=3 reliableQueue=0",
            *[f"rtt={i} windowGaps=2 p50Us=120000 p95Us=121000 p99Us=130000 maxUs=134000" for i in range(2)],
            *[f"slot={i} accepted=311 blocked=5 invalid=0 missing=12 beforeFirst=8 gaps=4 reused=3 longestReuse=2"
              for i in range(2)],
            "passed=Server"]
        self.clients = [[
            "ready=Client rate=30 delay=100 jitter=10 loss=0",
            f"client={i} received=239 duplicates=0 reordered=1 pairs=236 jitterUs=3600",
            "commands=330 predicted=306 presented=405 replayed=562 corrections=6 maxMm=55 "
            "converged=53 smooth=234 delayErrors=0 blended=405",
            "adjusted=6 startup=0 gap=1 stop=5 mixed=0 clean=0 unknown=0",
            "passed=Client"] for i in (1, 0)]

    def verify(self):
        return trial.verify(self.server, self.clients, self.profile)

    def test_verifies_both_orders_and_separates_delivery_from_gaps(self):
        for line in self.server + self.clients[0]:
            prefix = "ZONE NET001 " if line.startswith("admission") else "ZONE NET007 "
            self.assertTrue(trial.markers.fullmatch(prefix + line))
        result = self.verify()
        self.assertEqual(0, result["lossPercent"])
        self.assertEqual(1000, result["traffic"]["bytesPerSecondIn"])
        self.assertEqual(3, result["traffic"]["gameQueue"])
        self.assertIsNone(result["traffic"]["reliableQueue"])
        self.assertEqual(323, result["players"][1]["session"]["serverTicks"])
        self.assertEqual(1, result["players"][0]["pulses"]["undelivered"])
        self.assertEqual(2, result["players"][1]["rtt"]["windowGaps"])
        self.clients.reverse()
        self.assertEqual(result, self.verify())

    def test_requires_observed_delay_separation_for_both_players(self):
        def select(profile):
            self.profile = profile
            self.server[0] = trial.ready("Server", profile)
            for lines in self.clients:
                lines[0] = trial.ready("Client", profile)

        select((0, 0, 0))
        results = {(0, 0, 0): self.verify()}
        self.assertIsNone(trial.delay_comparison(results))
        select((150, 0, 0))
        results[150, 0, 0] = self.verify()
        self.assertFalse(any(row["separated"] for row in trial.delay_comparison(results)))
        for i in range(2):
            self.server[5 + i] = (f"rtt={i} windowGaps=2 p50Us=122000 p95Us=124000 "
                                  "p99Us=130000 maxUs=134000")
            results[150, 0, 0] = self.verify()
            self.assertEqual(i + 1, sum(row["separated"] for row in trial.delay_comparison(results)))

    def test_fails_closed_on_missing_duplicate_or_wrong_role(self):
        for lines in (self.server, *self.clients):
            for i, original in enumerate(lines):
                lines.pop(i)
                with self.assertRaises(SystemExit):
                    self.verify()
                lines.insert(i, original)
        self.clients[1] = self.clients[0]
        with self.assertRaises(SystemExit):
            self.verify()

    def test_rejects_bad_conditions_counters_and_regressions(self):
        for original, bad in [
                ("jitter=10", "jitter=30"), ("ticks=240", "ticks=239"), ("p99Us=50", "p99Us=29"),
                ("updates=500", "updates=10"), ("bytesIn=8000", "bytesIn=0"), ("slot=1", "slot=0"),
                ("windowGaps=2", "windowGaps=6"), ("accepted=311", "accepted=239"), ("accepted=311", "accepted=312"),
                ("blocked=5", "blocked=3"), ("invalid=0", "invalid=1"), ("missing=12", "missing=4"),
                ("longestReuse=2", "longestReuse=3"), ("received=239", "received=241"),
                ("pairs=236", "pairs=0"), ("reordered=1", "reordered=5"), ("converged=53", "converged=0"),
                ("replayed=562", "replayed=0"), ("blended=405", "blended=1"),
                ("delayErrors=0", "delayErrors=1"), ("gap=1", "gap=0"), ("adjusted=6", "adjusted=7")]:
            with self.subTest(field=original):
                lines = next(group for group in (self.server, self.clients[0]) if original in " ".join(group))
                index = next(i for i, line in enumerate(lines) if original in line)
                saved = lines[index]
                lines[index] = saved.replace(original, bad)
                with self.assertRaises(SystemExit):
                    self.verify()
                lines[index] = saved

    def test_never_echoes_arbitrary_marker_data(self):
        player = trial.Player.__new__(trial.Player)
        player.error = False
        for line in ("ZONE NET007 commands=1 unexpected", "ZONE NET007 passed=Client extra",
                     "ZONE NET007 failed=Exception with details", "ZONE NET007 " + self.server[3] + " detail"):
            self.assertFalse(player.accept_marker(line))
        self.assertTrue(player.error)

    def test_inconsistent_metrics_cannot_be_saved_as_failed_movement(self):
        for field, replacement in (("accepted=311", "accepted=239"), ("maxMm=55", "maxMm=1")):
            with self.subTest(field=field):
                server = [line.replace(field, replacement) for line in self.server]
                clients = [[line.replace(field, replacement) for line in lines] for lines in self.clients]
                with self.assertRaises(SystemExit) as failure:
                    trial.verify(server, clients, self.profile)
                self.assertNotIsInstance(failure.exception, trial.MovementRegression)

    def test_baseline_and_extended_profiles_are_distinct(self):
        self.assertEqual(60, len(set(trial.matrix)))
        self.assertEqual((0, 0, 0), trial.baseline[0])
        self.assertEqual(8, len(set(trial.baseline)))
        self.assertTrue(set(trial.baseline) < set(trial.matrix))

    def test_suite_retains_evidence_but_fails_if_delay_has_no_effect(self):
        self.run_suite(False)

    def test_zero_convergence_fails_suite_even_when_later_profiles_pass(self):
        self.run_suite(True)

    def run_suite(self, regression):
        def replay(app, profile):
            server = self.server.copy()
            clients = [lines.copy() for lines in self.clients]
            server[0] = trial.ready("Server", profile)
            for lines in clients:
                lines[0] = trial.ready("Client", profile)
            if regression and profile == (100, 0, 0):
                clients[0][2] = clients[0][2].replace("converged=53", "converged=0")
            if regression and profile == (150, 0, 0):
                for i in (5, 6):
                    server[i] = server[i].replace("120000 p95Us=121000", "122000 p95Us=124000")
            return trial.verify(server, clients, profile)

        with (tempfile.TemporaryDirectory() as directory,
              patch.object(trial, "output", Path(directory)),
              patch.object(trial, "run", side_effect=replay),
              patch.object(trial.movement, "prompt", return_value="synthetic-input"),
              patch.object(trial.movement, "stop_players") as stop,
              patch.object(trial.os, "umask"), patch.object(trial.resource, "setrlimit"),
              patch("sys.argv", ["run-live.py"]), patch("builtins.print")):
            message = "failed profiles 100-00-0" if regression else "delay effect unconfirmed"
            with self.assertRaisesRegex(SystemExit, message):
                trial.main()
            self.assertEqual(len(trial.baseline), stop.call_count)
            folder, = Path(directory).glob("run.*")
            files = list(folder.glob("*.json"))
            self.assertEqual(len(trial.baseline) + 1, len(files))
            for path in files:
                self.assertNotIn("synthetic-input", path.read_text())
            checks = json.loads((folder / "delay.json").read_text())
            self.assertEqual([regression, regression], [row["separated"] for row in checks])
            if regression:
                failed, = folder.glob("*.failed.json")
                session = json.loads(failed.read_text())["players"][1]["session"]
                self.assertFalse(session["clientPassed"])
                self.assertEqual(0, session["movement"]["converged"])
                self.assertTrue((folder / "100-00-3.json").is_file())
