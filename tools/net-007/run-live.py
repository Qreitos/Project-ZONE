"""Measure isolated 30 Hz Fusion sessions on Fedora. Persist numeric evidence only."""
import argparse
import importlib.util
import itertools
import json
import os
from pathlib import Path
import re
import resource
import tempfile
import uuid

root = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("movement", root / "tools/net-003/run-live.py")
movement = importlib.util.module_from_spec(spec)
spec.loader.exec_module(movement)
output = root / "artifacts/NET-007"
baseline = ((0, 0, 0), (50, 0, 0), (100, 0, 0), (150, 0, 0),
            (100, 10, 0), (100, 30, 0), (100, 0, 1), (100, 0, 3))
matrix = tuple(itertools.product((0, 50, 100, 150, 200), (0, 10, 30), (0, 1, 3, 5)))
window = 240
ranks = "p50Us p95Us p99Us maxUs"
schemas = {
    "ticks": "ticks elapsedUs updates maxBatch cpuMs allocated gc " + ranks,
    "bytesIn": "bytesIn bytesOut packetsIn packetsOut gameQueue reliableQueue",
    "rtt": "rtt windowGaps " + ranks,
    "slot": "slot accepted blocked invalid missing beforeFirst gaps reused longestReuse",
    "client": "client received duplicates reordered pairs jitterUs",
    "commands": "commands predicted presented replayed corrections maxMm converged smooth delayErrors blended",
    "adjusted": "adjusted startup gap stop mixed clean unknown",
}
number = r"[0-9]{1,15}"
fields = {key: re.compile(" ".join(name + "=" + number for name in schema.split()))
          for key, schema in schemas.items()}
markers = re.compile(
    r"ZONE (?:NET001 admission=(?:accepted|refused)|NET007 (?:ready=(?:Server|Client) rate=30"
    r" delay=[0-9]{1,3} jitter=[0-9]{1,2} loss=[0-9]|passed=(?:Server|Client)"
    r"|failed=[A-Za-z]+Exception|" + "|".join(f.pattern for f in fields.values()) + "))")


class Player(movement.Player):
    builds = output / "verified/artifacts/BOOT-004/Builds"
    launch_flags = ("-net007",)
    evidence = markers

    def accept_marker(self, line):
        match = super().accept_marker(line)
        if not match and line.startswith(("ZONE NET007 ", "ZONE NET001 admission=")):
            self.error = True
        return match


def require(ok, message):
    if not ok:
        raise SystemExit(message)


def parse(line, name):
    require(fields[name].fullmatch(line), "Malformed " + name)
    return {key: int(value) for key, value in (pair.split("=") for pair in line.split())}


def ready(role, profile):
    delay, jitter, loss = profile
    return f"ready={role} rate=30 delay={delay} jitter={jitter} loss={loss}"


def distribution(values):
    samples = [values[key] for key in ranks.split()]
    require(samples == sorted(samples) and samples[1] > 0, "Invalid distribution")


class MovementRegression(SystemExit):
    def __init__(self, result):
        self.result = result
        super().__init__("NET007 movement regression")


def check_finished(inputs, movement_stats):
    # A probe that printed passed could only have observed both avatars past
    # the minimum accepted input count. MotorAvatar records errors above 1 mm.
    require(inputs["accepted"] >= window, "Premature completion")
    count, maximum = movement_stats["corrections"], movement_stats["maxMm"]
    require((count == 0 and maximum == 0) or (count > 0 and maximum > 1),
            "Inconsistent maximum correction")


def verify(server, clients, profile):
    require(len(server) == 10 and server[:3] == [ready("Server", profile)] + ["admission=accepted"] * 2
            and server[-1] == "passed=Server", "Incomplete server session")
    timing = parse(server[3], "ticks")
    traffic = parse(server[4], "bytesIn")
    distribution(timing)
    require(timing["ticks"] == window and timing["elapsedUs"] > 0 and
            0 < timing["maxBatch"] <= window <= timing["maxBatch"] * timing["updates"] and
            timing["allocated"] > 0 and timing["cpuMs"] > 0, "Incomplete server measurements")
    for direction in ("In", "Out"):
        size = traffic["bytes" + direction]
        require(size >= traffic["packets" + direction] > 0, "Missing Fusion traffic")
        traffic["bytesPerSecond" + direction] = round(size * 1000000 / timing["elapsedUs"])
    # Sparse Fusion snapshots can omit an idle counter. Only a positive peak
    # proves that a queue was observable through this version of the SDK.
    for queue in ("gameQueue", "reliableQueue"):
        if traffic[queue] == 0:
            traffic[queue] = None
    require(len(clients) == 2, "Expected two clients")
    slots = {}
    for lines in clients:
        require(len(lines) == 5 and lines[0] == ready("Client", profile) and
                lines[-1] == "passed=Client", "Incomplete client session")
        pulse = parse(lines[1], "client")
        movement_stats = parse(lines[2], "commands")
        corrections = parse(lines[3], "adjusted")
        slot = pulse["client"]
        require(slot in (0, 1) and slot not in slots, "Unexpected input authority")
        rtt = parse(server[5 + slot], "rtt")
        inputs = parse(server[7 + slot], "slot")
        distribution(rtt)
        require(slot == rtt["rtt"] == inputs["slot"] and
                rtt["windowGaps"] <= min(window, inputs["gaps"]), "Invalid slot measurements")
        require(inputs["missing"] == inputs["beforeFirst"] + inputs["gaps"] and
                inputs["longestReuse"] <= inputs["reused"] <= inputs["gaps"], "Invalid input counts")
        require(0 < pulse["pairs"] < pulse["received"] <= window and
                pulse["pairs"] + pulse["reordered"] < pulse["received"], "Invalid pulse observations")
        pulse["undelivered"] = window - pulse["received"]
        require(movement_stats["corrections"] == corrections["adjusted"] and
            sum(value for key, value in corrections.items() if key != "adjusted") == corrections["adjusted"],
            "Inconsistent corrections")
        check_finished(inputs, movement_stats)
        server_ok = inputs["blocked"] == 5 and inputs["invalid"] == 0 and inputs["longestReuse"] <= 2
        client_ok = (all(movement_stats[k] > 0 for k in (
            "commands", "predicted", "presented", "replayed", "corrections", "converged", "smooth")) and
            movement_stats["delayErrors"] == 0 and movement_stats["blended"] >= 2 and
            movement_stats["maxMm"] > 1)
        # Both avatars start counting on assignment. This includes warm-up and drain.
        ticks = inputs["accepted"] + inputs["missing"] + inputs["invalid"]
        slots[slot] = dict(rtt=rtt, pulses=pulse, session=dict(
            serverTicks=ticks, inputs=inputs, movement=movement_stats, trace=corrections,
            serverPassed=server_ok, clientPassed=client_ok))
    require(slots[0]["session"]["serverTicks"] == slots[1]["session"]["serverTicks"],
            "Inconsistent session lengths")
    result = dict(delayMs=profile[0], jitterMs=profile[1], lossPercent=profile[2],
                  timing=timing, traffic=traffic, players=[slots[0], slots[1]])
    if not all(p["session"]["serverPassed"] and p["session"]["clientPassed"] for p in slots.values()):
        raise MovementRegression(result)
    return result


def delay_comparison(results):
    control = results.get((0, 0, 0))
    delayed = results.get((150, 0, 0))
    if not control or not delayed:
        return None
    # Require the median under load to clear the baseline p95 for both slots.
    # This is an evidence check, not a gameplay latency target.
    return [dict(controlP95Us=a["rtt"]["p95Us"], delayedP50Us=b["rtt"]["p50Us"],
                 separated=b["rtt"]["p50Us"] > a["rtt"]["p95Us"])
            for a, b in zip(control["players"], delayed["players"])]


def run(app, profile):
    a, b, room = (str(uuid.uuid4()) for _ in range(3))
    delay, jitter, loss = map(str, profile)
    common = dict(PHOTON_FUSION_APP_ID=app, NET001_ROOM=room, NET007_DELAY=delay,
                  NET007_JITTER=jitter, NET007_LOSS=loss)
    server = Player("server", common, False, NET001_TICKET_A=a, NET001_TICKET_B=b)
    server.wait_for(ready("Server", profile))
    clients = []
    for label, ticket in (("clientA", a), ("clientB", b)):
        client = Player(label, common, False, NET001_TICKET=ticket)
        clients.append(client)
        client.wait_for(ready("Client", profile))
    for player in clients + [server]:
        require(player.finish() == 0, player.label + " incomplete")
    return verify(server.lines, [p.lines for p in clients], profile)


def main():
    parser = argparse.ArgumentParser()
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--profile", nargs=3, type=int, metavar=("DELAY_MS", "JITTER_MS", "LOSS_PERCENT"))
    group.add_argument("--matrix", action="store_true", help="Run all 60 symmetric profiles")
    args = parser.parse_args()
    profiles = matrix if args.matrix else baseline
    if args.profile:
        require(tuple(args.profile) in matrix, "Unknown profile")
        profiles = [tuple(args.profile)]
    os.umask(0o077)
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
    app = movement.prompt(task="NET-007")
    folder = Path(tempfile.mkdtemp(prefix="run.", dir=output))
    print(folder)
    results = {}
    failures = []
    for i, profile in enumerate(profiles, 1):
        print(f"NET007 {i}/{len(profiles)}", *profile, flush=True)
        name = "%03d-%02d-%d" % profile
        try:
            result = run(app, profile)
        except MovementRegression as failure:
            # Only structurally complete, isolated runs can be kept for comparison.
            result = failure.result
            failures.append(name)
            print("NET007 movement regression", name, flush=True)
            name += ".failed"
        finally:
            movement.stop_players()
            movement.processes.clear()
        (folder / (name + ".json")).write_text(json.dumps(result, indent=2) + "\n")
        results[profile] = result
    comparison = delay_comparison(results)
    if comparison is None:
        print("NET007 single profile recorded, delay effect unverified")
    else:
        (folder / "delay.json").write_text(json.dumps(comparison, indent=2) + "\n")
        require(all(row["separated"] for row in comparison), "NET007 delay effect unconfirmed")
    require(not failures, "NET007 failed profiles " + ", ".join(failures))
    if comparison is None:
        return
    print("NET007 verified", len(profiles))


if __name__ == "__main__":
    main()
