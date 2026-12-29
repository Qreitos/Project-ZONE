"""Check the launcher's evidence and handling of synthetic environment values."""
import contextlib
import importlib.util
import io
import os
from pathlib import Path
import unittest
from unittest.mock import Mock, patch


spec = importlib.util.spec_from_file_location("live", Path(__file__).with_name("run-live.py"))
live = importlib.util.module_from_spec(spec)
spec.loader.exec_module(live)


class LaunchTests(unittest.TestCase):
    def setUp(self):
        live.processes.clear()
        self.output = io.StringIO()

    def test_synthetic_session_is_isolated_and_logs_only_markers(self):
        with patch.dict(os.environ, {"NET001_TICKET_A": "inherited", "PHOTON_OTHER": "private"}), \
                patch.object(live.sp, "Popen") as start, contextlib.redirect_stdout(self.output):
            start.return_value.stdout = io.BytesIO(
                b"private\nZONE NET003 passed=Client private\nZONE NET003 ready=Client rate=30\n")
            start.return_value.wait.return_value = 0
            player = live.Player("clientA", {"PHOTON_FUSION_APP_ID": "local"}, False,
                                 NET001_TICKET="first")
            self.assertEqual(0, player.finish())
            args, kwargs = start.call_args
            env = kwargs["env"]
            self.assertNotIn("NET001_TICKET_A", env)
            self.assertNotIn("PHOTON_OTHER", env)
            self.assertEqual("first", env["NET001_TICKET"])
            self.assertNotIn("local", args[0])
            self.assertNotIn("first", args[0])
            self.assertNotIn("private", self.output.getvalue())
            self.assertEqual(["ready=Client rate=30"], player.lines)

    def test_controlled_trial_is_isolated_and_filters_contact_evidence(self):
        for conflict in ("manual", "windows", "windows_first"):
            with self.assertRaisesRegex(SystemExit, "two automated Linux"):
                live.run("synthetic", controlled=True, **{conflict: True})
        line = "ZONE NET003 trial=1 injected=42..45 stepMm=67,67,0,0,67 contacts=84..102,108"
        with patch.object(live.sp, "Popen") as start, contextlib.redirect_stdout(self.output):
            start.return_value.stdout = io.BytesIO((line + " private\n" + line + "\n").encode())
            start.return_value.wait.return_value = 0
            server = live.Player("server", {}, False, controlled=True)
            self.assertEqual(0, server.finish())
            self.assertIn("-controlledMovement", start.call_args.args[0])
            self.assertEqual([line.split(" ", 2)[2]], server.lines)
        self.assertFalse(live.marker.fullmatch(line.replace("67,67,", "67,")))
        proxy = "ZONE NET003 proxy=0 forwardHits=6 replayHits=41"
        self.assertTrue(live.marker.fullmatch(proxy))
        self.assertFalse(live.marker.fullmatch(proxy + " private"))

    def test_unity_exception_fails_even_on_zero_exit(self):
        with patch.object(live.sp, "Popen") as start, contextlib.redirect_stdout(self.output):
            start.return_value.stdout = io.BytesIO(
                b"NullReferenceException: private\nZONE NET003 passed=Client\n")
            start.return_value.wait.return_value = 0
            player = live.Player("clientA", {}, False)
            with self.assertRaises(SystemExit):
                player.finish()
            self.assertNotIn("private", self.output.getvalue())

    def test_duplicate_slot_cannot_pass(self):
        with patch.object(live, "Player") as factory:
            player = factory.return_value
            player.lines = ["admission=accepted"] * 2
            player.has.side_effect = lambda text: text not in ("admission=refused", "slot=1 predicted=")
            player.finish.return_value = 0
            with self.assertRaisesRegex(SystemExit, "Incomplete movement evidence"):
                live.run("synthetic")

    def test_windows_run_needs_distinct_external_evidence(self):
        server, linux = Mock(), Mock()
        server.lines = ["admission=accepted"] * 2 + [
            "trace=0 beforeFirst=7 gaps=0 longest=0 absent=none stops=90..94",
            "input=0 firstAccepted=10 reused=0 repeated=none"]
        linux.lines = ["input=0 commands=100 created=10..109"]
        server.has.side_effect = lambda text: text != "admission=refused"
        linux.has.side_effect = lambda text: text in (
            "slot=0 predicted=", "trace=0 startup=", "input=0 commands=", "passed=Client")
        server.finish.return_value = linux.finish.return_value = 0
        with patch.object(live, "Player", side_effect=[server, linux]) as start, \
                patch.object(live, "pair_windows") as pair, contextlib.redirect_stdout(self.output):
            live.run("private", windows=True)
            self.assertEqual(2, start.call_count)
            (host, client, room, ticket, manual), _ = pair.call_args
            self.assertIs(host, server)
            self.assertIs(client, linux)
            self.assertFalse(manual)
            self.assertEqual(room, start.call_args_list[0].args[1]["NET001_ROOM"])
            self.assertEqual(ticket, start.call_args_list[0].kwargs["NET001_TICKET_B"])
            self.assertNotEqual(ticket, start.call_args_list[1].kwargs["NET001_TICKET"])
            self.assertNotIn(ticket, self.output.getvalue())
            self.assertNotIn(room, self.output.getvalue())
            self.assertIn("slot=1", self.output.getvalue())
            self.assertIn("trace=1", self.output.getvalue())
            self.assertIn("input=1", self.output.getvalue())
            linux.has.side_effect = lambda text: text in ("slot=0 predicted=", "trace=0 startup=", "passed=Client")
            start.side_effect = [server, linux]
            with self.assertRaisesRegex(SystemExit, "Incomplete input evidence"):
                live.run("private", windows=True)

    def test_input_comparison_handles_wrap_missing_and_truncation(self):
        server, client = Mock(), Mock()
        server.lines = [
            "trace=1 beforeFirst=2 gaps=3 longest=3 absent=2147483647..-2147483647 stops=none",
            "input=1 firstAccepted=2147483646 reused=2 repeated=2147483647..-2147483648"]
        client.lines = ["input=1 commands=4 created=2147483645..-2147483648"]
        self.assertEqual("slot=1 createdBeforeFirst=1 createdInGaps=2 notCreatedInGaps=1 reused=2 neutral=1",
                         live.compare_inputs(server, client, 1))
        client.lines[0] += ",more"
        self.assertEqual("slot=1 comparison=truncated", live.compare_inputs(server, client, 1))
        with self.assertRaises(SystemExit):
            live.tick_set("0..999999999")
        client.lines = ["input=1 commands=1 created=2147483647"]
        server.lines[1] = "input=1 firstAccepted=2147483646 reused=1 repeated=1"
        with self.assertRaisesRegex(SystemExit, "Inconsistent"):
            live.compare_inputs(server, client, 1)

    def test_trial_separates_contact_forced_gap_and_natural_gap(self):
        server, client = Mock(), Mock()
        server.lines = ["trace=0 absent=21..24,99", "input=0 repeated=21..22,99",
                        "trial=0 injected=21..24 stepMm=67,67,0,0,67 contacts=55..70"]
        client.lines = ["input=0 created=10..200", "trace=0 adjusted=23..24,60..63,98",
                        "proxy=0 forwardHits=0 replayHits=0"]
        for forward, replay in ((0, 0), (0, 12), (14, 0)):
            client.lines[2] = f"proxy=0 forwardHits={forward} replayHits={replay}"
            with self.assertRaisesRegex(SystemExit, "Missing predicted"):
                live.compare_trial(server, client, 0)
        client.lines[2] = "proxy=0 forwardHits=6 replayHits=41"
        self.assertEqual("slot=0 contactTicks=16 correctionsOnContact=4 correctionsOnRepeat=0 "
                         "correctionsOnNeutral=2 otherGaps=1", live.compare_trial(server, client, 0))
        client.lines[1] += ",more"
        self.assertIn("truncated", live.compare_trial(server, client, 0))
        client.lines[:2] = ["input=0 created=23..200", "trace=0 adjusted=60..63"]
        with self.assertRaisesRegex(SystemExit, "Inconsistent"):
            live.compare_trial(server, client, 0)

    def test_windows_first_pairs_before_local_process_and_requires_trace(self):
        server, linux = Mock(), Mock()
        server.lines = ["admission=accepted"] * 2
        server.has.side_effect = lambda text: text != "admission=refused"
        linux.has.side_effect = lambda text: text in ("slot=1 predicted=", "passed=Client")
        server.finish.return_value = linux.finish.return_value = 0
        with patch.object(live, "Player", side_effect=[server, linux]) as start, \
                patch.object(live, "pair_windows") as pair, contextlib.redirect_stdout(self.output):
            def before_linux(host, local, room, ticket, manual):
                self.assertEqual(1, start.call_count)
                self.assertIsNone(local)
                self.assertEqual(ticket, start.call_args.kwargs["NET001_TICKET_B"])
            pair.side_effect = before_linux
            with self.assertRaisesRegex(SystemExit, "Incomplete diagnostic evidence"):
                live.run("synthetic", windows_first=True)
            pair.assert_called_once()

    def test_windows_first_waits_only_for_first_admission(self):
        server = Mock()
        server.lines.count.side_effect = [0, 0, 1]
        server.proc.poll.return_value = None
        server.has.return_value = False
        with patch.object(live.sp, "Popen") as start, patch.object(live.time, "sleep") as pause, \
                contextlib.redirect_stdout(self.output):
            start.return_value.__enter__.return_value.poll.return_value = None
            live.pair_windows(server, None, str(live.uuid.uuid4()), str(live.uuid.uuid4()), False)
            pause.assert_called_once()

    def test_only_bounded_numeric_traces_pass_filter(self):
        for line in ("ZONE NET003 input=0 firstAccepted=100 reused=2 repeated=103..104",
                     "ZONE NET003 input=1 commands=42 created=99..140"):
            self.assertTrue(live.marker.fullmatch(line))
            self.assertFalse(live.marker.fullmatch(line + " private"))
        prefix = "ZONE NET003 trace=1 startup=1 gap=2 stop=3 mixed=0 clean=0 unknown=0 peakTick=-3 adjusted="
        self.assertTrue(live.marker.fullmatch(prefix + "-3..-1,15,20..21"))
        self.assertTrue(live.marker.fullmatch(prefix + "none"))
        self.assertFalse(live.marker.fullmatch(prefix.replace("-3", "1" * 11) + "none"))
        self.assertTrue(live.marker.fullmatch("ZONE NET003 trace=0 beforeFirst=12 gaps=0 longest=0 absent=none stops=3..7"))
        for value in ("private", "1 private", "1,2,", "1" * 11, "1," * 32 + "1"):
            self.assertFalse(live.marker.fullmatch(prefix + value))

    def test_pairing_does_not_disclose_identifiers_in_command_line(self):
        room, ticket = str(live.uuid.uuid4()), str(live.uuid.uuid4())
        server = Mock()
        server.lines.count.side_effect = [1, 2]
        with patch.object(live.sp, "Popen") as start, contextlib.redirect_stdout(self.output):
            live.pair_windows(server, Mock(), room, ticket, False)
            window = start.return_value.__enter__.return_value
            display = window.stdin.write.call_args.args[0].decode().replace(" ", "")
            for value in (room, ticket):
                compact = value.replace("-", "").upper()
                self.assertIn(compact, display)
                self.assertNotIn(compact, str(start.call_args).upper().replace(" ", ""))
                self.assertNotIn(value, str(start.call_args))
                self.assertNotIn(value, self.output.getvalue())

    def test_cancelled_pairing_cannot_pass(self):
        server, local = Mock(), Mock()
        server.lines = ["admission=accepted"]
        with patch.object(live.sp, "Popen") as start, contextlib.redirect_stdout(self.output):
            start.return_value.__enter__.return_value.poll.return_value = 1
            with self.assertRaisesRegex(SystemExit, "cancelled"):
                live.pair_windows(server, local, str(live.uuid.uuid4()), str(live.uuid.uuid4()), True)


if __name__ == "__main__":
    unittest.main()
