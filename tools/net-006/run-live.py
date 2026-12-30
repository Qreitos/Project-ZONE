"""Supervise two clients and cross-check each extraction receipt against the Linux server."""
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
tick = r"-?[0-9]{1,10}"
receipt = rf"[01] op=[12] result=(?:Dead|OutOfRange|Extracted) tick={tick}"
final = rf"death={tick} exit={tick}"


class Player(movement.Player):
    builds = root / "artifacts/NET-006/verified/artifacts/BOOT-004/Builds"
    launch_flags = ("-net006",)
    evidence = re.compile(
        r"ZONE (?:NET001 admission=(?:accepted|refused)|NET006 (?:ready=(?:Server|Client) rate=30"
        r"|passed=(?:Server|Client)|failed=[A-Za-z]+Exception"
        r"|phase=(?:Setup|Approach|Hazard|OutOfRange|Dead|Extracted|Confirm|Shutdown)"
        rf"|error=(?:Peers|Authority|Motor|Outcome) tick={tick}"
        rf"|decision={receipt} inside=[01]|ended=[01] state=(?:Dead|Extracted) tick={tick}"
        rf"|closed=2 {final} connected=0|reply={receipt}|confirmed=[01] {final} replies=[24]))")

    def accept_marker(self, line):
        if not super().accept_marker(line):
            return False
        forbidden = (("reply=", "confirmed=", "phase=", "ready=Client", "passed=Client")
                     if self.label == "server" else
                     ("admission=", "decision=", "ended=", "closed=", "error=", "ready=Server", "passed=Server"))
        if line.split(" ", 2)[2].startswith(forbidden):
            self.error = True
            return False
        return True


def verify(server, clients):
    def first_tick(prefix):
        for line in server.lines:
            if line.startswith(prefix):
                match = re.search(rf" tick=({tick})(?: |$)", line)
                if match and -2**31 <= int(match[1]) < 2**31:
                    return int(match[1])
        raise SystemExit("Missing or invalid " + prefix)

    outside = first_tick("decision=0 ")
    death = first_tick("ended=1 ")
    exit_tick = first_tick("ended=0 ")
    denied = first_tick("decision=1 ")
    if not (0 < (death - outside) & 0xffffffff < 2**31 and
            0 < (exit_tick - death) & 0xffffffff < 2**31 and
            (denied - death) & 0xffffffff < 2**31):
        raise SystemExit("Unexpected event order")

    distant = f"0 op=1 result=OutOfRange tick={outside}"
    success = f"0 op=2 result=Extracted tick={exit_tick}"
    dead = f"1 op=1 result=Dead tick={denied}"
    summary = f"death={death} exit={exit_tick}"
    reports = []
    for slot, replies in enumerate(([distant, distant, success, success], [dead, dead])):
        reports.append(["ready=Client rate=30", *["reply=" + row for row in replies],
                        f"confirmed={slot} {summary} replies={len(replies)}", "passed=Client"])
    if sorted(p.lines for p in clients) != sorted(reports):
        raise SystemExit("Client evidence does not match server")

    # The dead player's requests may interleave with the survivor's retries.
    rejection = f"decision={dead} inside=0"
    if server.lines[5:-2].count(rejection) != 2:
        raise SystemExit("Missing or premature dead player rejection")
    remaining = [line for line in server.lines if line != rejection]
    if len(server.lines) != 13 or remaining != [
            "ready=Server rate=30", "admission=accepted", "admission=accepted",
            f"decision={distant} inside=0", f"ended=1 state=Dead tick={death}",
            f"decision={distant} inside=1", f"decision={success} inside=1",
            f"ended=0 state=Extracted tick={exit_tick}", f"decision={success} inside=1",
            f"closed=2 {summary} connected=0", "passed=Server"]:
        raise SystemExit("Inconsistent server decisions, terminal states or shutdown")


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
    print("NET006 verified")


if __name__ == "__main__":
    os.umask(0o077)
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
    try:
        run(movement.prompt(task="NET-006"))
    finally:
        movement.stop_players()
