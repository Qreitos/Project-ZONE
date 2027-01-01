import importlib.util
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

spec = importlib.util.spec_from_file_location("profiling", Path(__file__).with_name("run-live.py"))
trial = importlib.util.module_from_spec(spec)
spec.loader.exec_module(trial)


def chunks(name, samples):
    return [name + "=" + ";".join(samples[i:i + 16]) for i in range(0, len(samples), 16)]


class EvidenceTests(unittest.TestCase):
    def setUp(self):
        self.profile = (100, 10, 0)
        self.server = [
            "ready=Server rate=30 delay=100 jitter=10 loss=0 buffer=0",
            "admission=accepted", "admission=accepted",
            "ticks=240 elapsedUs=8000000 updates=500 maxBatch=2 cpuMs=124 allocated=12345678 gc=0 "
            "p50Us=24 p95Us=30 p99Us=50 maxUs=123",
            "bytesIn=8000 bytesOut=12345 packetsIn=485 packetsOut=480 gameQueue=3 reliableQueue=0",
            *[f"rtt={i} windowGaps=2 p50Us=120000 p95Us=121000 p99Us=130000 maxUs=134000" for i in range(2)],
            *[f"slot={i} accepted=311 blocked=5 invalid=0 missing=12 beforeFirst=8 gaps=4 reused=3 longestReuse=2"
              for i in range(2)],
            *[f"fusion={i} first=0 observed=" + "1" * 38 + "00" + "1" * 200 +
              " missing=" + "0" * 38 + "11" + "0" * 200 for i in range(2)],
            *chunks("simulated", [f"{i},{i*33+1000},{i*33+1001}," + ("2,2" if i in (38, 39) else "0,0")
                                  for i in range(240)]),
            "passed=Server"]
        self.clients = [[
            "ready=Client rate=30 delay=100 jitter=10 loss=0 buffer=0",
            f"client={i} received=239 duplicates=0 reordered=1 pairs=236 jitterUs=3600",
            "commands=330 readbackFailures=0 predicted=306 presented=405 replayed=562 corrections=6 maxMm=55 "
            "converged=53 smooth=234 delayErrors=0 blended=405",
            "adjusted=6 startup=0 gap=1 stop=5 mixed=0 clean=0 unknown=0",
            "lastMm=42 ageTicks=55 acrossGap=0 historyMisses=0 lastOffset=30 matches=30 "
            "furtherCorrections=0 misses=0 firstMatch=1 trailingMatches=30",
            f"cpuSlot={i} elapsedUs=8000000 cpuUs=12000000 frames=400 createdCount=240 replayCount=480",
            *chunks("created", [f"{tick},{tick*33+930},5" for tick in range(330)]),
            "passed=Client"] for i in (1, 0)]

    def verify(self):
        return trial.verify(self.server, self.clients, self.profile)

    def test_client_cpu_rates_use_local_windows_and_weighted_totals(self):
        self.clients[0][5] = "cpuSlot=1 elapsedUs=9000000 cpuUs=5000000 frames=450 createdCount=260 replayCount=0"
        result = self.verify()
        a, b = [p["clientCpu"] for p in result["players"]]
        self.assertEqual(1500, a["cpuMsPerSecond"])
        self.assertEqual(30000, a["cpuUsPerFrame"])
        self.assertEqual(2, a["replaysPerCommand"])
        self.assertEqual(0, b["replaysPerCommand"])
        self.assertEqual(555.556, b["cpuMsPerSecond"])
        self.assertEqual(dict(cpuMsPerSecond=1000, cpuUsPerFrame=20000, framesPerSecond=50,
                              replaysPerCommand=0.96), trial.buffer_summary([result])["clientCpu"])

    def test_client_cpu_rejects_misaligned_short_or_inconsistent_windows(self):
        original = self.clients[0][5]
        for key, bad in (("cpuSlot=1", "cpuSlot=0"), ("elapsedUs=8000000", "elapsedUs=7999999"),
                         ("elapsedUs=8000000", "elapsedUs=50000001"), ("cpuUs=12000000", "cpuUs=0"),
                         ("frames=400", "frames=0"), ("createdCount=240", "createdCount=0"),
                         ("createdCount=240", "createdCount=331"), ("replayCount=480", "replayCount=563")):
            with self.subTest(bad=bad):
                self.clients[0][5] = original.replace(key, bad)
                with self.assertRaisesRegex(SystemExit, "Invalid client CPU window"):
                    self.verify()

    def test_zero_session_replays_still_fails_movement_with_consistent_cpu_window(self):
        lines = self.clients[0]
        lines[2] = lines[2].replace("replayed=562", "replayed=0")
        lines[5] = lines[5].replace("replayCount=480", "replayCount=0")
        with self.assertRaises(trial.MovementRegression) as failure:
            self.verify()
        player = failure.exception.result["players"][1]
        self.assertEqual(0, player["clientCpu"]["replaysPerCommand"])
        self.assertFalse(player["session"]["clientPassed"])

    def test_requires_matching_buffer_on_every_process(self):
        for lines in (self.server, *self.clients):
            original = lines[0]
            for suffix in ("", " buffer=1", " buffer=2"):
                lines[0] = original.removesuffix(" buffer=0") + suffix
                with self.assertRaisesRegex(SystemExit, "Incomplete"):
                    self.verify()
            lines[0] = original

    def test_buffer_summary_handles_missing_medians_and_disagreements(self):
        result = self.verify()
        a, b = [p["inputWindow"] for p in result["players"]]
        a["availableMedianMs"] = None
        b["gaps"][0]["missingCallback"] = False
        b["gaps"][1].update(reused=False, runnerInput="valid")
        summary = trial.buffer_summary([result])
        self.assertEqual((1, 70), (summary["availableMedians"], summary["medianOfAvailableMediansMs"]))
        self.assertEqual((4, 3, 1, 2), tuple(summary[k] for k in ("gaps", "reused", "neutral", "corroborated")))
        b["availableMedianMs"] = None
        self.assertIsNone(trial.buffer_summary([result])["medianOfAvailableMediansMs"])

    def test_buffer_pairs_separate_runs_and_keep_regressions(self):
        def replay(app, profile, buffer, fps):
            self.assertEqual(0, fps)
            self.assertEqual((100, 0, 3), profile)
            self.server[0] = trial.ready("Server", profile, buffer)
            clients = [lines.copy() for lines in self.clients]
            for lines in clients:
                lines[0] = trial.ready("Client", profile, buffer)
                if buffer:
                    lines[2] = lines[2].replace("replayed=562", "replayed=777")
            if regression and run.call_count == 2:
                clients[0][2] = clients[0][2].replace("converged=53", "converged=0")
            return trial.verify(self.server, clients, profile, buffer)

        for regression in (False, True):
            with (tempfile.TemporaryDirectory() as directory,
                  patch.object(trial, "output", Path(directory)),
                  patch.object(trial, "run", side_effect=replay) as run,
                  patch.object(trial.movement, "prompt", return_value="synthetic-input") as prompt,
                  patch.object(trial.movement, "stop_players") as stop,
                  patch.object(trial.os, "umask"), patch.object(trial.resource, "setrlimit"),
                  patch("sys.argv", ["run-live.py", "--compare-buffer"]), patch("builtins.print")):
                if regression:
                    with self.assertRaisesRegex(SystemExit, "failed profiles 02-buffer1-100-00-3"):
                        trial.main()
                else:
                    trial.main()
                prompt.assert_called_once()
                self.assertEqual(6, stop.call_count)
                folder, = Path(directory).glob("run.*")
                runs = sorted(folder.glob("*-buffer*.json"))
                self.assertEqual([0, 1, 1, 0, 0, 1], [json.loads(p.read_text())["bufferTicks"] for p in runs])
                summary = json.loads((folder / "buffer.json").read_text())
                self.assertEqual(1440, summary["default"]["playerTicks"])
                self.assertEqual(12, summary["extraTick"]["gaps"])
                self.assertEqual(1980, summary["extraTick"]["sessionCommands"])
                self.assertEqual(562 * 6, summary["default"]["sessionReplayed"])
                self.assertEqual(777 * 6, summary["extraTick"]["sessionReplayed"])
                self.assertEqual(["02-buffer1-100-00-3"] if regression else [], summary["failedProfiles"])
                self.assertEqual(regression, runs[1].name.endswith(".failed.json"))

    def test_buffer_baseline_pairs_profiles_and_checks_each_variant_independently(self):
        def replay(app, profile, buffer, fps):
            self.assertEqual(0, fps)
            server = self.server.copy()
            clients = [lines.copy() for lines in self.clients]
            server[0] = trial.ready("Server", profile, buffer)
            for lines in clients:
                lines[0] = trial.ready("Client", profile, buffer)
            if profile == (150, 0, 0):
                for slot in (0, 1):
                    if failure == (buffer, slot):
                        continue
                    server[5 + slot] = server[5 + slot].replace("120000 p95Us=121000", "122000 p95Us=124000")
            elif buffer:
                server[5] = server[5].replace("120000 p95Us=121000", "119800 p95Us=121300")
            if failure == "movement" and run.call_count == 3:
                clients[0][2] = clients[0][2].replace("converged=53", "converged=0")
            return trial.verify(server, clients, profile, buffer)

        for failure, message in ((None, None), ((0, 0), "delay effect unconfirmed default"),
                                 ((0, 1), "delay effect unconfirmed default"),
                                 ((1, 0), "delay effect unconfirmed extraTick"),
                                 ((1, 1), "delay effect unconfirmed extraTick"),
                                 ("movement", "failed profiles 03-buffer1-050-00-0")):
            with (self.subTest(failure=failure), tempfile.TemporaryDirectory() as directory,
                  patch.object(trial, "output", Path(directory)),
                  patch.object(trial, "run", side_effect=replay) as run,
                  patch.object(trial.movement, "prompt", return_value="synthetic-input") as prompt,
                  patch.object(trial.movement, "stop_players") as stop,
                  patch.object(trial.os, "umask"), patch.object(trial.resource, "setrlimit"),
                  patch("sys.argv", ["run-live.py", "--buffer-baseline"]), patch("builtins.print") as log):
                if message:
                    with self.assertRaisesRegex(SystemExit, message):
                        trial.main()
                else:
                    trial.main()
                self.assertEqual(message is None, any(c.args[0] == "NET007 verified" for c in log.call_args_list))
                prompt.assert_called_once()
                self.assertEqual(16, stop.call_count)
                folder, = Path(directory).glob("run.*")
                runs = [json.loads(p.read_text()) for p in sorted(folder.glob("*-buffer*.json"))]
                self.assertEqual([0, 1, 1, 0] * 4, [r["bufferTicks"] for r in runs])
                self.assertEqual([p for p in trial.baseline for _ in range(2)],
                                 [(r["delayMs"], r["jitterMs"], r["lossPercent"]) for r in runs])
                summary = json.loads((folder / "buffer-baseline.json").read_text())
                self.assertEqual(8, len(summary["pairs"]))
                self.assertEqual([dict(p50Us=-200, p95Us=300), dict(p50Us=0, p95Us=0)],
                                 summary["pairs"][0]["extraMinusDefaultRttBySlot"])
                self.assertEqual(480, summary["pairs"][0]["default"]["playerTicks"])
                self.assertEqual(["03-buffer1-050-00-0"] if failure == "movement" else [], summary["failedProfiles"])
                self.assertEqual(failure == "movement", (folder / "03-buffer1-050-00-0.failed.json").exists())
                for i, variant in enumerate(("default", "extraTick")):
                    self.assertEqual([failure != (i, slot) for slot in (0, 1)],
                                     [r["separated"] for r in summary["delayChecks"][variant]])

    def test_frame_limits_reach_only_clients_and_require_both_reports(self):
        with patch.object(trial, "Player") as player, patch.object(trial, "verify"):
            player.return_value.finish.return_value = 0
            trial.run("synthetic-input", self.profile, 0, 30)
            server, *clients = player.call_args_list
            self.assertNotIn("NET007_FPS", server.args[1])
            self.assertNotIn("NET007_FPS", server.kwargs)
            self.assertEqual(["30", "30"], [c.kwargs["NET007_FPS"] for c in clients])
        for lines in self.clients:
            lines[0] += " fps=30"
            self.assertTrue(trial.markers.fullmatch("ZONE NET007 " + lines[0]))
        for lines in self.clients:
            lines[0] = lines[0].replace("fps=30", "fps=60")
            with self.assertRaisesRegex(SystemExit, "Incomplete client session"):
                trial.verify(self.server, self.clients, self.profile, 0, 30)
            lines[0] = lines[0].replace("fps=60", "fps=30")
        self.server[0] += " fps=30"
        with self.assertRaisesRegex(SystemExit, "Incomplete server session"):
            trial.verify(self.server, self.clients, self.profile, 0, 30)

    def test_frame_comparison_retains_all_profiles_and_gates_each_slot(self):
        def replay(app, profile, buffer, fps):
            server = self.server.copy()
            clients = [lines.copy() for lines in self.clients]
            server[0] = trial.ready("Server", profile, buffer)
            for lines in clients:
                lines[0] = trial.ready("Client", profile, buffer, fps)
                lines[5] = lines[5].replace("frames=400", f"frames={8 * fps}")
            if profile == (150, 0, 0):
                for i in (5, 6):
                    server[i] = server[i].replace("120000 p95Us=121000", "122000 p95Us=124000")
                if failure == "delay" and fps == 60 and buffer == 1:
                    server[6] = self.server[6]
            if run.call_count == 3:
                if failure == "movement":
                    clients[0][2] = clients[0][2].replace("converged=53", "converged=0")
                if failure == "fps":
                    clients[0][5] = clients[0][5].replace("frames=480", "frames=240")
            return trial.verify(server, clients, profile, buffer, fps)

        for failure, message in ((None, None), ("delay", "delay effect unconfirmed extraTick fps=60"),
                                 ("fps", "FPS effect unconfirmed"), ("movement", "failed profiles 03-fps60")):
            with (self.subTest(failure=failure), tempfile.TemporaryDirectory() as directory,
                  patch.object(trial, "output", Path(directory)),
                  patch.object(trial, "run", side_effect=replay) as run,
                  patch.object(trial.movement, "prompt", return_value="synthetic-input") as prompt,
                  patch.object(trial.movement, "stop_players") as stop,
                  patch.object(trial.os, "umask"), patch.object(trial.resource, "setrlimit"),
                  patch("sys.argv", ["run-live.py", "--buffer-fps"]), patch("builtins.print") as log):
                if message:
                    with self.assertRaisesRegex(SystemExit, message):
                        trial.main()
                else:
                    trial.main()
                prompt.assert_called_once()
                self.assertEqual(32, stop.call_count)
                self.assertFalse(any(c.args[0] == "NET007 verified" for c in log.call_args_list))
                self.assertEqual(message is None, any(str(c.args[0]).startswith("NET007 recorded 32 sessions")
                                                      for c in log.call_args_list))
                folder, = Path(directory).glob("run.*")
                runs = [json.loads(p.read_text()) for p in sorted(folder.glob("*-fps*-buffer*.json"))]
                self.assertEqual([30, 30, 60, 60, 60, 60, 30, 30] * 4, [r["targetFps"] for r in runs])
                self.assertEqual([0, 1, 0, 1, 1, 0, 1, 0] * 4, [r["bufferTicks"] for r in runs])
                summary = json.loads((folder / "buffer-fps.json").read_text())
                self.assertEqual(32, len(summary["frameChecks"]))
                self.assertEqual(failure != "fps", summary["frameChecks"][1]["separated"])
                self.assertEqual(["03-fps60-buffer0-000-00-0"] if failure == "movement" else [],
                                 summary["failedProfiles"])
                for fps in ("30", "60"):
                    group = summary["byTargetFps"][fps]
                    self.assertEqual(8, len(group["pairs"]))
                    self.assertEqual(int(fps), group["pairs"][1]["default"]["clientCpu"]["framesPerSecond"])

    def test_higher_frame_rate_does_not_confirm_either_target(self):
        groups = {}
        for fps, frames in ((30, 239), (60, 240)):
            players = [dict(clientCpu=dict(frames=frames, elapsedUs=8000000)),
                       dict(clientCpu=dict(frames=8 * fps, elapsedUs=8000001))]
            groups[fps] = {b: {p: dict(players=players) for p in trial.baseline} for b in (0, 1)}
        first, second = trial.frame_comparison(groups)[:2]
        self.assertTrue(first["separated"])
        self.assertEqual((-0.125, -30), (first["delta30"], first["delta60"]))
        for check in (first, second):
            self.assertFalse(check["reached30"])
            self.assertFalse(check["reached60"])
        self.assertEqual(60, second["fps60"])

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
        self.assertEqual(30, result["players"][1]["followUp"]["matches"])
        evidence = result["players"][1]["inputWindow"]
        self.assertEqual(70, evidence["availableMedianMs"])
        self.assertEqual(2, evidence["longestGap"])
        self.assertEqual([38, 39], [gap["offset"] for gap in evidence["gaps"]])
        self.assertEqual(2, evidence["fusion"]["missingCallbacks"])
        self.assertEqual(238, evidence["fusion"]["valid"])
        self.assertTrue(all(g["missingCallback"] and g["runnerInput"] == "unavailable" for g in evidence["gaps"]))
        self.assertNotIn("1000,1001", json.dumps(result))
        self.clients.reverse()
        self.assertEqual(result, self.verify())

    def test_preserves_disagreement_and_does_not_infer_late_arrival(self):
        gaps = [{"offset": 1}, {"offset": 2}]
        line = "fusion=0 first=4294967295 observed=012" + "1" * 237 + " missing=101" + "0" * 237
        summary = trial.fusion_evidence(line, 0, 4294967295, gaps)
        self.assertEqual([0], summary["callbackWithoutGap"])
        self.assertEqual([0], summary["unavailableWithoutGap"])
        self.assertEqual([2], summary["invalidOffsets"])
        self.assertEqual("valid", gaps[0]["runnerInput"])
        self.assertFalse(gaps[0]["missingCallback"])
        self.assertEqual("invalid", gaps[1]["runnerInput"])
        self.assertTrue(gaps[1]["missingCallback"])

    def test_fusion_trace_must_match_slot_start_and_complete_window(self):
        original = self.server[9]
        for line in (self.server[10], original.replace("first=0", "first=1"), original[:-1],
                     original + "0", original.replace("observed=1", "observed=3", 1)):
            self.server[9] = line
            with self.assertRaisesRegex(SystemExit, "Misaligned Fusion trace"):
                self.verify()
        self.server[9] = original
        self.clients[0][2] = self.clients[0][2].replace("readbackFailures=0", "readbackFailures=1")
        with self.assertRaises(trial.MovementRegression) as failure:
            self.verify()
        self.assertFalse(failure.exception.result["players"][1]["session"]["clientPassed"])
        self.clients[0][2] = self.clients[0][2].replace("readbackFailures=1", "readbackFailures=331")
        with self.assertRaisesRegex(SystemExit, "Invalid input readback count"):
            self.verify()

    def test_timing_separates_late_missing_and_early_commands_across_rollover(self):
        simulation = [((i - 1) % 2**32, 100 + i * 33, 101 + i * 33, state, 0)
                      for i, state in enumerate([2, 1, 1, 0, 1])]
        commands = [(2**32 - 1, 80, 3), (2**32 - 1, 115, 2), (0, 133, 2),
                    (1, 168, 1), (2, 170, 3)]
        evidence = trial.input_evidence(simulation, commands, 0, dict(gaps=4, reused=1, longestReuse=1), 4)
        self.assertEqual(3, evidence["longestGap"])
        self.assertEqual(29, evidence["availableMedianMs"])
        self.assertEqual(["before", "overlap", "after", "unobserved"],
                         [gap["creation"] for gap in evidence["gaps"]])
        self.assertEqual([20, 0, -2, None], [gap.get("marginMs") for gap in evidence["gaps"]])
        self.assertTrue(evidence["gaps"][0]["reused"])

    def test_rejects_truncated_or_inconsistent_timing(self):
        for original, replacement in (("0,1000,1001", "1,1000,1001"), ("0,1000,1001", "0,1002,1001"),
                                      ("0,930,5", "1,930,5"), ("0,930,5", "0,1002,5"),
                                      ("38,2254,2255,2,2", "38,2254,2255,0,2"),
                                      ("0,930,5", "4294967296,930,5"), ("0,930,5;", "")):
            with self.subTest(replacement=replacement):
                server = [line.replace(original, replacement) for line in self.server]
                clients = [[line.replace(original, replacement) for line in lines] for lines in self.clients]
                with self.assertRaises(SystemExit) as failure:
                    trial.verify(server, clients, self.profile)
                self.assertNotIsInstance(failure.exception, trial.MovementRegression)

    def test_timing_markers_are_consumed_without_echoing_timestamps(self):
        player = trial.Player.__new__(trial.Player)
        player.lines, player.error = [], False
        self.assertFalse(player.accept_marker("ZONE NET007 created=1,12345,3"))
        self.assertEqual(["created=1,12345,3"], player.lines)
        self.assertFalse(player.error)
        self.assertFalse(player.accept_marker("ZONE NET007 created=1,1234567890123,3"))
        self.assertTrue(player.error)

    def test_long_reuse_must_agree_with_session_and_still_fails_movement(self):
        self.server = [line.replace("windowGaps=2", "windowGaps=3")
                       .replace("40,2320,2321,0,0", "40,2320,2321,2,2") for line in self.server]
        with self.assertRaisesRegex(SystemExit, "Inconsistent input timeline"):
            self.verify()
        self.server = [line.replace("longestReuse=2", "longestReuse=3") for line in self.server]
        with self.assertRaises(trial.MovementRegression):
            self.verify()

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

    def test_follow_up_must_be_consistent_and_cannot_rescue_failed_cutoff(self):
        lines = self.clients[0]
        original = lines[4]
        for field, value in (("lastMm=42", "lastMm=56"), ("ageTicks=55", "ageTicks=500"),
                             ("acrossGap=0", "acrossGap=2"), ("lastOffset=30", "lastOffset=31"),
                             ("matches=30", "matches=29"), ("misses=0", "misses=1"),
                             ("firstMatch=1", "firstMatch=2"), ("trailingMatches=30", "trailingMatches=1")):
            with self.subTest(field=field):
                lines[4] = original.replace(field, value)
                with self.assertRaises(SystemExit) as failure:
                    self.verify()
                self.assertNotIsInstance(failure.exception, trial.MovementRegression)
        lines[2] = lines[2].replace("converged=53", "converged=0")
        lines[4] = original.replace("ageTicks=55", "ageTicks=0")
        with self.assertRaises(trial.MovementRegression) as failure:
            self.verify()
        player = failure.exception.result["players"][1]
        self.assertEqual(30, player["followUp"]["matches"])
        self.assertFalse(player["session"]["clientPassed"])

    def test_repeat_preserves_failed_attempt_and_does_not_overwrite_results(self):
        good = self.verify()
        self.clients[0][2] = self.clients[0][2].replace("converged=53", "converged=0")
        with self.assertRaises(trial.MovementRegression) as failure:
            self.verify()
        with (tempfile.TemporaryDirectory() as directory,
              patch.object(trial, "output", Path(directory)),
              patch.object(trial, "run", side_effect=[good, failure.exception, good]),
              patch.object(trial.movement, "prompt", return_value="synthetic-input") as prompt,
              patch.object(trial.movement, "stop_players") as stop,
              patch.object(trial.os, "umask"), patch.object(trial.resource, "setrlimit"),
              patch("sys.argv", ["run-live.py", "--profile", "100", "10", "0", "--repeat", "3"]),
              patch("builtins.print")):
            with self.assertRaisesRegex(SystemExit, "failed profiles 02-100-10-0"):
                trial.main()
            prompt.assert_called_once()
            self.assertEqual(3, stop.call_count)
            self.assertEqual(["01-100-10-0.json", "02-100-10-0.failed.json", "03-100-10-0.json"],
                             sorted(path.name for path in Path(directory).glob("run.*/*.json")))

    def test_follow_up_must_leave_room_for_observations_before_and_after_first_match(self):
        for first, last, trailing, valid in (
                (2, 2, 0, False), (2, 2, 1, True), (1, 2, 1, False),
                (1, 2, 0, True), (2, 4, 1, False), (2, 4, 0, True)):
            with self.subTest(first=first, last=last, trailing=trailing):
                self.clients[0][4] = (
                    f"lastMm=42 ageTicks=55 acrossGap=0 historyMisses=0 lastOffset={last} matches=1 "
                    f"furtherCorrections=1 misses=0 firstMatch={first} trailingMatches={trailing}")
                if valid:
                    self.verify()
                else:
                    with self.assertRaisesRegex(SystemExit, "Inconsistent follow-up"):
                        self.verify()

    def test_repeat_rejects_unbounded_or_ambiguous_runs_before_prompt(self):
        for args in (["--repeat", "3"], ["--matrix", "--repeat", "2"], ["--compare-buffer", "--repeat", "2"],
                     ["--buffer-baseline", "--repeat", "2"], ["--buffer-fps", "--repeat", "2"],
                     ["--profile", "100", "0", "0", "--repeat", "0"],
                     ["--profile", "100", "0", "0", "--repeat", "11"]):
            with patch("sys.argv", ["run-live.py", *args]), patch.object(trial.movement, "prompt") as prompt:
                with self.assertRaises(SystemExit):
                    trial.main()
                prompt.assert_not_called()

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
        def replay(app, profile, buffer, fps):
            self.assertEqual(0, fps)
            self.assertEqual(0, buffer)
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
