"""Supervise the NET-004 dedicated server and two automated Fedora clients."""
import importlib.util
import os
from pathlib import Path
import re
import resource
import uuid

root = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("movement", root / "tools/net-003/run-live.py")
movement = importlib.util.module_from_spec(spec)
spec.loader.exec_module(movement)


class Player(movement.Player):
    builds = root / "artifacts/NET-004/verified/artifacts/BOOT-004/Builds"
    launch_flags = ("-net004",)
    evidence = re.compile(
        r"ZONE (?:NET001 admission=(?:accepted|refused)|NET004 (?:ready=(?:Server|Client) rate=30"
        r"|passed=(?:Server|Client)|failed=[A-Za-z]+Exception"
        r"|decision=[01] op=[12] result=(?:Granted|Stale|OutOfRange|Unknown) tick=-?\d{1,10} version=[01]"
        r"|slot=[01] result=(?:Granted|Stale) tick=-?\d{1,10} version=1 seen=1 hidden=1 replies=2))")


class ReversePlayer(Player):
    launch_flags = ("-net004", "-reversePickup")


def verify(server, clients, first_slot):
    if server.lines.count("admission=accepted") != 2 or server.has("admission=refused"):
        raise SystemExit("Unexpected admissions")
    decisions = [line for line in server.lines if line.startswith("decision=")]
    if len(decisions) != 3 or not re.fullmatch(
            r"decision=0 op=1 result=OutOfRange tick=-?\d{1,10} version=0", decisions[0]):
        raise SystemExit("Missing isolated out-of-range rejection")
    race = [dict(pair.split("=") for pair in line.split()) for line in decisions[1:]]
    if race[0]["decision"] != str(first_slot):
        raise SystemExit("Unexpected first request")
    if {r["decision"] for r in race} != {"0", "1"} or len({r["tick"] for r in race}) != 1 or \
            [r["result"] for r in race] != ["Granted", "Stale"] or \
            any(r["op"] != "2" or r["version"] != "1" for r in race):
        raise SystemExit("Expected one grant and one rejection in the same tick")
    reports = [[line for line in client.lines if line.startswith("slot=")] for client in clients]
    expected = {f'slot={r["decision"]} result={r["result"]} tick={r["tick"]} version=1 seen=1 hidden=1 replies=2'
                for r in race}
    if len(reports) != 2 or any(len(lines) != 1 for lines in reports) or \
            {lines[0] for lines in reports} != expected:
        raise SystemExit("Client evidence does not match server decisions")


def run(app, first_slot):
    player_type = Player if first_slot == 0 else ReversePlayer
    a, b, room = (str(uuid.uuid4()) for _ in range(3))
    common = dict(PHOTON_FUSION_APP_ID=app, NET001_ROOM=room)
    server = player_type("server", common, False, NET001_TICKET_A=a, NET001_TICKET_B=b)
    server.wait_for("ready=Server rate=30")
    clients = []
    for label, ticket in (("clientA", a), ("clientB", b)):
        client = player_type(label, common, False, NET001_TICKET=ticket)
        clients.append(client)
        client.wait_for("ready=Client rate=30")
    for player in clients + [server]:
        role = "Server" if player is server else "Client"
        if player.finish() != 0 or not player.has("passed=" + role):
            raise SystemExit(player.label + " incomplete")
    verify(server, clients, first_slot)


if __name__ == "__main__":
    os.umask(0o077)
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
    try:
        app = movement.prompt(task="NET-004")
        for slot in (0, 1):
            print("NET004 first slot", slot, flush=True)
            run(app, slot)
        print("NET004 verified")
    finally:
        movement.stop_players()
