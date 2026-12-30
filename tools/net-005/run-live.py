"""Run a private combat probe and cross-check each response against the server."""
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
outcome = r"(?:Miss|Blocked|Hit|Killed|Dead|Empty|Invalid|Conflict|Cooldown)"
receipt = (rf"id=[1-5] result={outcome}"
           r" start=-?\d{1,10} end=-?\d{1,10}")


class Player(movement.Player):
    builds = root / "artifacts/NET-005/verified/artifacts/BOOT-004/Builds"
    launch_flags = ("-net005",)
    evidence = re.compile(
        r"ZONE (?:NET001 admission=(?:accepted|refused)|NET005 (?:ready=(?:Server|Client) rate=30"
        r"|passed=(?:Server|Client)|failed=[A-Za-z]+Exception"
        r"|check=(?:OK|Count|Result|Id|StillActive|NoFrame|NotCancelled) slot=[01] id=[1-5]"
        r" actualId=-?[0-9]{1,10}"
        rf" expected={outcome} actual=(?:Flying|{outcome})"
        r" count=[0-9]{1,10} responseMs=-?[0-9]{1,10} resumeMs=-?[0-9]{1,10}"
        r" ageMs=-?[0-9]{1,10} frames=[0-9]{1,10} active=[01] cancelled=[01]"
        r"|retry=[1-5] count=[0-9]{1,10} same=[01] effects=[0-9]{1,10}"
        r"|phase=(?:Setup|Aim|Predict|First|Retry|Death|Complete|Shutdown) id=[0-5]"
        r"|serverCheck=(?:Authority|MotorTick|Peers|Evidence|Burst) tick=-?[0-9]{1,10}"
        rf"|slot=[01] {receipt} ammo=[0-4] health=[0-2] deaths=[01]"
        rf"|client=[01] {receipt} effects=[1-5] frame=[01] cleared=1 cancelled=[01]"
        r"|confirmed=[01] dead=1 replies=(?:2|10)))")

    def accept_marker(self, line):
        if not super().accept_marker(line):
            return False
        if not allowed(self.label == "server", line.split(" ", 2)[2]):
            self.error = True
            return False
        return True


def allowed(server, line):
    forbidden = (("client=", "confirmed=", "check=", "phase=", "retry=") if server
                 else ("slot=", "admission=", "serverCheck="))
    return not line.startswith(forbidden)


def rows(player, prefix):
    return [dict(pair.split("=") for pair in line.split())
            for line in player.lines if line.startswith(prefix)]


def verify(server, clients):
    for player in [server, *clients]:
        if not all(allowed(player is server, line) for line in player.lines):
            raise SystemExit("Evidence from wrong role")
        if any(line.startswith(("failed=", "serverCheck=", "phase=", "retry=")) for line in player.lines):
            raise SystemExit("Failure reported during trial")
    if server.lines.count("admission=accepted") != 2 or server.has("admission=refused"):
        raise SystemExit("Unexpected admissions")
    if len(clients) != 2 or len(rows(server, "slot=")) != 12:
        raise SystemExit("Incomplete trial")
    # Expected outcome, flight ticks, remaining rounds, health and deaths in this fixed scene.
    scenarios = [[("Miss", 8, 3, 2, 0), ("Blocked", 3, 2, 2, 0), ("Hit", 6, 1, 1, 0),
                  ("Killed", 6, 0, 0, 1), ("Empty", 0, 0, 0, 1)], [("Dead", 0, 0, 0, 1)]]
    previous_start = death_tick = None
    for slot, cases in enumerate(scenarios):
        peers = [p for p in clients if p.has(f"confirmed={slot} dead=1 replies={2 * len(cases)}")]
        if len(peers) != 1 or len(rows(peers[0], "confirmed=")) != 1:
            raise SystemExit("Missing or duplicated death confirmation")
        local = rows(peers[0], "client=")
        # The original Windows build only emits the final report for each shot.
        checks = rows(peers[0], "check=")
        if checks and len(checks) != len(cases):
            raise SystemExit("Missing or duplicated first reply")
        decisions = rows(server, f"slot={slot} ")
        if len(decisions) != 2 * len(cases) or len(local) != len(cases):
            raise SystemExit("Missing or duplicated shot evidence")
        for index, (result, flight, ammo, health, deaths) in enumerate(cases):
            first, replay = decisions[index * 2:index * 2 + 2]
            report = local[index]
            if first != replay or first["id"] != str(index + 1) or first["result"] != result:
                raise SystemExit("Unexpected or non-idempotent outcome")
            if (int(first["end"]) - int(first["start"])) & 0xffffffff != flight or \
                    tuple(int(first[k]) for k in ("ammo", "health", "deaths")) != (ammo, health, deaths):
                raise SystemExit("Unexpected flight or server state")
            start = int(first["start"])
            if flight:
                if previous_start is not None and not 10 <= (start - previous_start) & 0xffffffff < 2**31:
                    raise SystemExit("Overlapping or reordered shots")
                previous_start = start
                if result == "Killed":
                    death_tick = int(first["end"])
            elif death_tick is None or (start - death_tick) & 0xffffffff >= 2**31:
                raise SystemExit("Premature rejection")
            if report["client"] != str(slot) or any(
                    first[k] != report[k] for k in ("id", "result", "start", "end")):
                raise SystemExit("Client and server disagree")
            if report["effects"] != first["id"] or report["cleared"] != "1" or \
                    report["frame"] != "1" or (not flight and report["cancelled"] != "1"):
                raise SystemExit("Missing or duplicated prediction")
            if checks:
                check = checks[index]
                expected = dict(check="OK", slot=str(slot), id=first["id"], actualId=first["id"],
                                expected=result, actual=result, count="1", cancelled=report["cancelled"])
                if not expected.items() <= check.items() or int(check["frames"]) < 1 or \
                        (check["cancelled"] == "1" and check["active"] != "1"):
                    raise SystemExit("First reply and final report disagree")


def run(app):
    a, b, room = (str(uuid.uuid4()) for _ in range(3))
    common = dict(PHOTON_FUSION_APP_ID=app, NET001_ROOM=room)
    server = Player("server", common, False, NET001_TICKET_A=a, NET001_TICKET_B=b)
    server.wait_for("ready=Server rate=30")
    clients = []
    for label, ticket in (("clientA", a), ("clientB", b)):
        client = Player(label, common, False, NET001_TICKET=ticket)
        clients.append(client)
        client.wait_for("ready=Client rate=30")
    for player in clients + [server]:
        role = "Server" if player is server else "Client"
        if player.finish() != 0 or not player.has("passed=" + role):
            raise SystemExit(player.label + " incomplete")
    verify(server, clients)
    print("NET005 verified")


if __name__ == "__main__":
    os.umask(0o077)
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
    try:
        run(movement.prompt(task="NET-005"))
    finally:
        movement.stop_players()
