import importlib.util
from pathlib import Path
from types import SimpleNamespace
import unittest

spec = importlib.util.spec_from_file_location("extraction", Path(__file__).with_name("run-live.py"))
extraction = importlib.util.module_from_spec(spec)
spec.loader.exec_module(extraction)


class EvidenceTests(unittest.TestCase):
    def setUp(self):
        distant = "0 op=1 result=OutOfRange tick=10"
        dead = "1 op=1 result=Dead tick=30"
        success = "0 op=2 result=Extracted tick=55"
        self.server = SimpleNamespace(lines=[
            "ready=Server rate=30", "admission=accepted", "admission=accepted",
            f"decision={distant} inside=0", "ended=1 state=Dead tick=25",
            f"decision={dead} inside=0", f"decision={distant} inside=1",
            f"decision={success} inside=1", "ended=0 state=Extracted tick=55",
            f"decision={dead} inside=0", f"decision={success} inside=1",
            "closed=2 death=25 exit=55 connected=0", "passed=Server"])
        self.clients = [
            SimpleNamespace(lines=["ready=Client rate=30", f"reply={distant}", f"reply={distant}",
                                   f"reply={success}", f"reply={success}",
                                   "confirmed=0 death=25 exit=55 replies=4", "passed=Client"]),
            SimpleNamespace(lines=["ready=Client rate=30", f"reply={dead}", f"reply={dead}",
                                   "confirmed=1 death=25 exit=55 replies=2", "passed=Client"])]

    def test_interleaved_replies_and_swapped_clients(self):
        extraction.verify(self.server, self.clients[::-1])
        for player in [self.server, *self.clients]:
            for line in player.lines:
                tag = "NET001" if line.startswith("admission=") else "NET006"
                marker = f"ZONE {tag} {line}"
                self.assertTrue(extraction.Player.evidence.fullmatch(marker))
                self.assertFalse(extraction.Player.evidence.fullmatch(marker + " private"))

    def test_wrong_role_is_filtered_before_printing(self):
        for label, marker in (("clientA", self.server.lines[3]), ("server", self.clients[0].lines[1])):
            player = object.__new__(extraction.Player)
            player.label = label
            self.assertFalse(player.accept_marker("ZONE NET006 " + marker))
            self.assertTrue(player.error)

    def test_each_record_is_required_exactly_once_per_delivery(self):
        for player in [self.server, *self.clients]:
            for i, line in enumerate(player.lines):
                with self.subTest(line=line):
                    player.lines.pop(i)
                    with self.assertRaises(SystemExit):
                        extraction.verify(self.server, self.clients)
                    player.lines.insert(i, line)
                    player.lines.insert(i, line)
                    with self.assertRaises(SystemExit):
                        extraction.verify(self.server, self.clients)
                    player.lines.pop(i)

    def test_disagreeing_tick_wrong_zone_or_connection_rejected(self):
        for player, index, before, after in (
                (self.server, 6, "tick=10", "tick=41"),
                (self.server, 6, "inside=1", "inside=0"),
                (self.server, 7, "inside=1", "inside=0"),
                (self.server, 11, "connected=0", "connected=1"),
                (self.clients[0], 5, "death=25", "death=26"),
                (self.clients[1], 2, "Dead", "Extracted")):
            with self.subTest(index=index, before=before):
                original = player.lines[index]
                player.lines[index] = original.replace(before, after)
                with self.assertRaises(SystemExit):
                    extraction.verify(self.server, self.clients)
                player.lines[index] = original

    def test_cannot_use_one_players_confirmation_twice(self):
        with self.assertRaises(SystemExit):
            extraction.verify(self.server, self.clients[:1] * 2)

    def test_even_matching_reports_cannot_claim_extraction_before_death(self):
        for player in [self.server, *self.clients]:
            player.lines = [line.replace("55", "20") for line in player.lines]
        with self.assertRaises(SystemExit):
            extraction.verify(self.server, self.clients)

    def test_tick_wrap_preserves_order(self):
        for player in [self.server, *self.clients]:
            player.lines = [line.replace("tick=10", "tick=2147483640").replace("=25", "=-2147483641")
                            .replace("tick=30", "tick=-2147483636")
                            .replace("=55", "=-2147483611") for line in player.lines]
        extraction.verify(self.server, self.clients)
