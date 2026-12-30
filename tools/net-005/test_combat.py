import contextlib
import importlib.util
import io
from pathlib import Path
import unittest
from unittest.mock import Mock


spec = importlib.util.spec_from_file_location("combat", Path(__file__).with_name("run-live.py"))
combat = importlib.util.module_from_spec(spec)
spec.loader.exec_module(combat)


def peer(lines):
    player = Mock(lines=lines)
    player.has.side_effect = lambda text: any(line.startswith(text) for line in player.lines)
    return player


class CombatEvidenceTests(unittest.TestCase):
    def setUp(self):
        self.server = peer(["admission=accepted"] * 2)
        self.clients = [peer(["confirmed=0 dead=1 replies=10"]), peer(["confirmed=1 dead=1 replies=2"])]
        shots = [(0, 1, "Miss", 100, 108, 3, 2), (0, 2, "Blocked", 120, 123, 2, 2),
                 (0, 3, "Hit", 140, 146, 1, 1), (0, 4, "Killed", 160, 166, 0, 0),
                 (1, 1, "Dead", 180, 180, 0, 0), (0, 5, "Empty", 182, 182, 0, 0)]
        for slot, number, outcome, start, end, ammo, health in shots:
            data = f"id={number} result={outcome} start={start} end={end}"
            line = f"slot={slot} {data} ammo={ammo} health={health} deaths={int(health == 0)}"
            self.server.lines.extend([line] * 2)
            self.clients[slot].lines.append(
                f"client={slot} {data} effects={number} frame=1 cleared=1 cancelled={int(end == start)}")

    def test_interleaved_retries_and_swapped_clients_pass(self):
        combat.verify(self.server, self.clients[::-1])
        for player in [self.server] + self.clients:
            for line in player.lines:
                tag = "NET001" if line.startswith("admission=") else "NET005"
                self.assertTrue(combat.Player.evidence.fullmatch(f"ZONE {tag} {line}"))
                self.assertFalse(combat.Player.evidence.fullmatch(f"ZONE {tag} {line} private"))

    def test_diagnostics_survive_failure_without_printing_private_text(self):
        check = ("check=NotCancelled slot=0 id=5 actualId=5 expected=Empty actual=Empty count=1"
                 " responseMs=230 resumeMs=55 ageMs=285 frames=3 active=0 cancelled=0")
        for label, markers in (
                ("clientA", [check, "phase=First id=5"]),
                ("clientA", ["retry=5 count=2 same=0 effects=5", "phase=Retry id=5"]),
                ("server", ["serverCheck=Authority tick=1900"])):
            with self.subTest(label=label, markers=markers):
                player = object.__new__(combat.Player)
                player.label, player.lines, player.error = label, [], False
                expected = markers + ["failed=InvalidOperationException"]
                data = "".join(f"ZONE NET005 {line}\nZONE NET005 {line} private\n" for line in expected)
                player.proc = Mock(stdout=io.BytesIO(data.encode()))
                player.reader = Mock()
                player.reader.is_alive.return_value = False
                with contextlib.redirect_stdout(io.StringIO()) as output:
                    player.read()
                self.assertEqual(expected, player.lines)
                self.assertFalse(player.error)
                self.assertNotIn("private", output.getvalue())
                with self.assertRaises(SystemExit):
                    player.finish()
                for line in markers:
                    self.assertFalse(combat.allowed(label != "server", line))

    def test_unknown_diagnostic_values_are_filtered(self):
        for line in ("phase=private id=5", "serverCheck=private tick=1900",
                     "retry=5 count=1 same=0 effects=12345678901"):
            self.assertFalse(combat.Player.evidence.fullmatch("ZONE NET005 " + line))

    def test_missing_retry(self):
        self.server.lines.pop()
        with self.assertRaises(SystemExit):
            combat.verify(self.server, self.clients)

    def test_diagnostics_must_agree_with_final_report(self):
        check = ("check=OK slot=1 id=1 actualId=1 expected=Dead actual=Dead count=1"
                 " responseMs=135 resumeMs=0 ageMs=136 frames=81 active=1 cancelled=1")
        target = self.clients[1].lines
        target.append(check)
        combat.verify(self.server, self.clients)
        for field in ("check=NoFrame", "slot=0", "actualId=2", "actual=Empty", "expected=Empty",
                      "count=2", "frames=0", "active=0", "cancelled=0"):
            with self.subTest(field=field), self.assertRaises(SystemExit):
                key = field.split("=")[0]
                target[-1] = " ".join(field if pair.startswith(key + "=") else pair for pair in check.split())
                combat.verify(self.server, self.clients)
        target[-1] = check
        target.append(check)
        with self.assertRaises(SystemExit):
            combat.verify(self.server, self.clients)

    def test_failure_markers_cannot_coexist_with_success(self):
        for player, marker in ((self.server, "serverCheck=Authority tick=182"),
                               (self.clients[0], "phase=First id=5"),
                               (self.clients[0], "retry=5 count=2 same=0 effects=5"),
                               (self.clients[1], "failed=InvalidOperationException")):
            player.lines.append(marker)
            with self.subTest(marker=marker), self.assertRaises(SystemExit):
                combat.verify(self.server, self.clients)
            player.lines.pop()

    def test_retry_cannot_deal_more_damage_or_consume_ammo(self):
        for field in ("health=1", "ammo=1"):
            with self.subTest(field=field), self.assertRaises(SystemExit):
                self.server.lines[7] = self.server.lines[6].replace(field, field.replace("1", "0"))
                combat.verify(self.server, self.clients)

    def test_wrong_flight_even_with_matching_client(self):
        self.server.lines = [line.replace("end=108", "end=100") for line in self.server.lines]
        self.clients[0].lines[1] = self.clients[0].lines[1].replace("end=108", "end=100")
        with self.assertRaises(SystemExit):
            combat.verify(self.server, self.clients)

    def test_prediction_or_confirmation_mismatch(self):
        source = self.clients[0].lines[1]
        for field in ("effects=1", "frame=1", "cleared=1", "end=108", "client=0"):
            with self.subTest(field=field), self.assertRaises(SystemExit):
                self.clients[0].lines[1] = source.replace(field, field.split("=")[0] + "=9")
                combat.verify(self.server, self.clients)

    def test_rejection_must_correct_a_visible_effect(self):
        for field in ("cancelled", "frame"):
            for client in self.clients:
                previous = client.lines[-1]
                client.lines[-1] = previous.replace(field + "=1", field + "=0")
                with self.subTest(field=field), self.assertRaises(SystemExit):
                    combat.verify(self.server, self.clients)
                client.lines[-1] = previous

    def test_live_target_invalid_reply_cannot_replace_dead(self):
        self.server.lines = [line.replace("result=Dead", "result=Invalid") for line in self.server.lines]
        with self.assertRaises(SystemExit):
            combat.verify(self.server, self.clients)

    def test_client_filter_suppresses_server_evidence_before_printing(self):
        client = object.__new__(combat.Player)
        client.label = "clientA"
        client.error = False
        self.assertFalse(client.accept_marker("ZONE NET005 " + self.server.lines[2]))
        self.assertTrue(client.error)

    def test_server_state_in_client_output_is_rejected(self):
        self.clients[0].lines.append(self.server.lines[2])
        with self.assertRaises(SystemExit):
            combat.verify(self.server, self.clients)

    def test_client_output_on_server_is_rejected(self):
        self.server.lines.append(self.clients[1].lines[0])
        with self.assertRaises(SystemExit):
            combat.verify(self.server, self.clients)

    def test_overlapping_fire_and_early_death_are_rejected(self):
        for old, new in (("start=140 end=146", "start=160 end=166"),
                         ("start=180 end=180", "start=160 end=160")):
            with self.subTest(old=old):
                for peer in [self.server] + self.clients:
                    peer.lines = [line.replace(old, new) for line in peer.lines]
                with self.assertRaises(SystemExit):
                    combat.verify(self.server, self.clients)
                self.setUp()

    def test_target_must_confirm_death(self):
        self.clients[1].lines.pop(0)
        with self.assertRaises(SystemExit):
            combat.verify(self.server, self.clients)
