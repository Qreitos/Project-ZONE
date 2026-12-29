"""Reject incomplete or inconsistent evidence, even if all players exit successfully."""
import importlib.util
from pathlib import Path
import unittest
from unittest.mock import Mock


spec = importlib.util.spec_from_file_location("pickup", Path(__file__).with_name("run-live.py"))
pickup = importlib.util.module_from_spec(spec)
spec.loader.exec_module(pickup)


class EvidenceTests(unittest.TestCase):
    def setUp(self):
        self.server = Mock(lines=["admission=accepted"] * 2 + [
            "decision=0 op=1 result=OutOfRange tick=15 version=0",
            "decision=1 op=2 result=Granted tick=45 version=1",
            "decision=0 op=2 result=Stale tick=45 version=1"])
        self.server.has.side_effect = lambda key: key in self.server.lines
        self.clients = [Mock(lines=[f"slot={i} result={result} tick=45 version=1 seen=1 hidden=1 replies=2"])
                        for i, result in enumerate(("Stale", "Granted"))]

    def test_accepts_matching_evidence_with_second_slot_winning(self):
        pickup.verify(self.server, self.clients, 1)
        for line in self.server.lines[2:] + [client.lines[0] for client in self.clients]:
            self.assertTrue(pickup.Player.evidence.fullmatch("ZONE NET004 " + line))
            self.assertFalse(pickup.Player.evidence.fullmatch("ZONE NET004 " + line + " private"))

    def test_wrong_arrival_order(self):
        with self.assertRaises(SystemExit):
            pickup.verify(self.server, self.clients, 0)

    def test_missing_distant_attempt(self):
        self.server.lines.pop(2)
        with self.assertRaises(SystemExit):
            pickup.verify(self.server, self.clients, 1)

    def test_split_ticks(self):
        self.server.lines[-1] = self.server.lines[-1].replace("45", "46")
        with self.assertRaises(SystemExit):
            pickup.verify(self.server, self.clients, 1)

    def test_duplicate_grant(self):
        self.server.lines[-1] = self.server.lines[-1].replace("Stale", "Granted")
        with self.assertRaises(SystemExit):
            pickup.verify(self.server, self.clients, 1)

    def test_missing_or_duplicate_client(self):
        for reports in (self.clients[:1], self.clients[:1] * 2):
            with self.assertRaises(SystemExit):
                pickup.verify(self.server, reports, 1)

    def test_incomplete_replication_or_retry(self):
        for field in ("version=1", "seen=1", "hidden=1", "replies=2", "tick=45"):
            with self.subTest(field=field), self.assertRaises(SystemExit):
                changed = self.clients[1].lines[0].replace(field, "")
                pickup.verify(self.server, [self.clients[0], Mock(lines=[changed])], 1)
