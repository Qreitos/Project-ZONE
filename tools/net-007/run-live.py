"""Measure isolated 30 Hz Fusion sessions on Fedora. Persist numeric evidence only."""
import argparse
import importlib.util
import itertools
import json
import os
from pathlib import Path
import re
import resource
from statistics import median
import time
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
    "cpuSlot": "cpuSlot elapsedUs cpuUs frames createdCount replayCount",
    "commands": ("commands readbackFailures predicted presented replayed corrections maxMm "
                 "converged smooth delayErrors blended"),
    "adjusted": "adjusted startup gap stop mixed clean unknown",
    "lastMm": ("lastMm ageTicks acrossGap historyMisses lastOffset matches furtherCorrections "
               "misses firstMatch trailingMatches"),
}
number = r"[0-9]{1,15}"
fields = {key: re.compile(" ".join(name + "=" + number for name in schema.split()))
          for key, schema in schemas.items()}
samples = {
    "created": r"[0-9]{1,10},[0-9]{1,6},-?[0-9]{1,10}",
    "simulated": r"[0-9]{1,10},[0-9]{1,6},[0-9]{1,6},[012],[012]",
}
chunks = {name: re.compile(rf"{name}={row}(?:;{row}){{0,15}}") for name, row in samples.items()}
fusion = re.compile(rf"fusion=([01]) first=([0-9]{{1,10}}) observed=([012]{{{window}}}) missing=([01]{{{window}}})")
markers = re.compile(
    r"ZONE (?:NET001 admission=(?:accepted|refused)|NET007 (?:ready=(?:Server|Client) rate=30"
    r" delay=[0-9]{1,3} jitter=[0-9]{1,2} loss=[0-9] buffer=[01](?: fps=(?:30|60))?|passed=(?:Server|Client)"
    r"|failed=[A-Za-z]+Exception|" + "|".join(f.pattern for f in (*fields.values(), *chunks.values(), fusion)) + "))")


class Player(movement.Player):
    builds = output / "verified/artifacts/BOOT-004/Builds"
    launch_flags = ("-net007",)
    evidence = markers

    def accept_marker(self, line):
        match = super().accept_marker(line)
        if match and line.startswith(("ZONE NET007 created=", "ZONE NET007 simulated=", "ZONE NET007 fusion=")):
            # Keep the detailed trace in memory and print only the usual summaries.
            self.lines.append(line.split(" ", 2)[2])
            return False
        if not match and line.startswith(("ZONE NET007 ", "ZONE NET001 admission=")):
            self.error = True
        return match


def require(ok, message):
    if not ok:
        raise SystemExit(message)


def parse(line, name):
    require(fields[name].fullmatch(line), "Malformed " + name)
    return {key: int(value) for key, value in (pair.split("=") for pair in line.split())}


def ready(role, profile, buffer=0, fps=0):
    delay, jitter, loss = profile
    limit = f" fps={fps}" if fps else ""
    return f"ready={role} rate=30 delay={delay} jitter={jitter} loss={loss} buffer={buffer}{limit}"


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


def check_follow_up(row, movement_stats, ticks):
    last = row["lastMm"]
    require(row["acrossGap"] in (0, 1) and row["ageTicks"] <= ticks and
            ((movement_stats["corrections"] > 0 and 1 < last <= movement_stats["maxMm"]) or
             (not movement_stats["corrections"] and
              last == row["ageTicks"] == row["acrossGap"] == row["historyMisses"] == 0)),
            "Inconsistent last correction")
    matches = row["matches"]
    other = row["furtherCorrections"] + row["misses"]
    first, end, trailing = row["firstMatch"], row["lastOffset"], row["trailingMatches"]
    require(matches + other <= end <= 30 and (end == 0) == (matches + other == 0) and
            trailing <= matches, "Inconsistent follow-up counts")
    if matches == 0:
        require(first == 0, "Inconsistent follow-up without matches")
    elif trailing == matches:
        # Every non-match precedes the first match. A lone match must be last.
        require(other < first <= end - matches + 1 and (matches > 1 or first == end),
                "Inconsistent follow-up ending")
    else:
        # At least one non-match must fit after the first match.
        require(other > 0 and 1 <= first <= end - matches, "Inconsistent follow-up order")


def timeline(lines, name, count):
    require(len(lines) == (count + 15) // 16, "Incomplete " + name + " timeline")
    rows = []
    for line in lines:
        require(chunks[name].fullmatch(line), "Malformed " + name + " timeline")
        for sample in line.split("=")[1].split(";"):
            row = tuple(map(int, sample.split(",")))
            require(row[0] < 2**32 and row[1] <= 300000 and (not rows or row[1] >= rows[-1][1]),
                    "Invalid input tick or clock")
            rows.append(row)
    require(len(rows) == count, "Inconsistent " + name + " count")
    return rows


def input_evidence(simulation, commands, slot, inputs, expected_gaps):
    # Fusion can request the same tick again. Use the first creation, not the retry.
    first = {}
    for tick, made, lead in commands:
        require(-2**31 <= lead < 2**31, "Invalid command lead")
        first.setdefault(tick, (made, lead))
    gaps, available = [], []
    longest = streak = reuse_streak = max_reuse = 0
    for offset, (tick, start, end, a, b) in enumerate(simulation):
        require(tick == (simulation[0][0] + offset) % 2**32 and start <= end <= 300000 and
                (not offset or start >= simulation[offset - 1][2]), "Invalid server timeline")
        state = (a, b)[slot]
        reuse_streak = reuse_streak + 1 if state == 2 else 0
        max_reuse = max(max_reuse, reuse_streak)
        command = first.get(tick)
        if state == 0:
            require(command is not None and command[0] <= end, "Unmatched server input")
            available.append(start - command[0])
            streak = 0
            continue
        streak += 1
        longest = max(longest, streak)
        gap = dict(offset=offset, reused=state == 2, creation="unobserved")
        if command is not None:
            made, lead = command
            gap.update(creation="before" if made < start else "after" if made > end else "overlap",
                       marginMs=start - made, leadTicks=lead)
        gaps.append(gap)
    reused = sum(gap["reused"] for gap in gaps)
    require(len(gaps) == expected_gaps and max_reuse <= inputs["longestReuse"] and reused <= inputs["reused"] and
            len(gaps) - reused <= inputs["gaps"] - inputs["reused"], "Inconsistent input timeline")
    return dict(longestGap=longest, availableMedianMs=median(available) if available else None,
                gaps=gaps)


def fusion_evidence(line, slot, first_tick, gaps):
    match = fusion.fullmatch(line)
    require(match and int(match[1]) == slot and int(match[2]) == first_tick, "Misaligned Fusion trace")
    observed, missing = match[3], match[4]
    offsets = {gap["offset"] for gap in gaps}
    for gap in gaps:
        index = gap["offset"]
        gap["runnerInput"] = ("unavailable", "valid", "invalid")[int(observed[index])]
        gap["missingCallback"] = missing[index] == "1"
    # The callback reports the runner tick at invocation. Do not shift it to fit the motor trace.
    return dict(valid=observed.count("1"), unavailable=observed.count("0"), invalid=observed.count("2"),
                missingCallbacks=missing.count("1"),
                callbackWithoutGap=[i for i, flag in enumerate(missing) if flag == "1" and i not in offsets],
                unavailableWithoutGap=[i for i, flag in enumerate(observed) if flag == "0" and i not in offsets],
                invalidOffsets=[i for i, flag in enumerate(observed) if flag == "2"])


def client_rates(samples):
    elapsed, cpu, frames, created, replayed = (
        sum(row[key] for row in samples)
        for key in ("elapsedUs", "cpuUs", "frames", "createdCount", "replayCount"))
    # Sum client-seconds, not server time. A multithreaded process can use more than one core.
    return dict(cpuMsPerSecond=round(cpu * 1000 / elapsed, 3),
                cpuUsPerFrame=round(cpu / frames, 3),
                framesPerSecond=round(frames * 1000000 / elapsed, 3),
                replaysPerCommand=round(replayed / created, 4))


def verify(server, clients, profile, buffer=0, fps=0):
    require(len(server) > 12 and server[:3] == [ready("Server", profile, buffer)] + ["admission=accepted"] * 2
            and server[-1] == "passed=Server", "Incomplete server session")
    timing = parse(server[3], "ticks")
    traffic = parse(server[4], "bytesIn")
    simulation = timeline(server[11:-1], "simulated", window)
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
        require(len(lines) > 7 and lines[0] == ready("Client", profile, buffer, fps) and
                lines[-1] == "passed=Client", "Incomplete client session")
        pulse = parse(lines[1], "client")
        movement_stats = parse(lines[2], "commands")
        corrections = parse(lines[3], "adjusted")
        follow_up = parse(lines[4], "lastMm")
        cpu = parse(lines[5], "cpuSlot")
        commands = timeline(lines[6:-1], "created", movement_stats["commands"])
        slot = pulse["client"]
        require(slot in (0, 1) and slot not in slots, "Unexpected input authority")
        require(cpu["cpuSlot"] == slot and 8000000 <= cpu["elapsedUs"] <= 50000000 and
                cpu["cpuUs"] > 0 and cpu["frames"] > 0 and
                0 < cpu["createdCount"] <= movement_stats["commands"] and
                cpu["replayCount"] <= movement_stats["replayed"], "Invalid client CPU window")
        cpu.update(client_rates([cpu]))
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
        require(movement_stats["readbackFailures"] <= movement_stats["commands"], "Invalid input readback count")
        server_ok = inputs["blocked"] == 5 and inputs["invalid"] == 0 and inputs["longestReuse"] <= 2
        client_ok = (all(movement_stats[k] > 0 for k in (
            "commands", "predicted", "presented", "replayed", "corrections", "converged", "smooth")) and
            movement_stats["readbackFailures"] == 0 and movement_stats["delayErrors"] == 0 and
            movement_stats["blended"] >= 2 and
            movement_stats["maxMm"] > 1)
        # Both avatars start counting on assignment. This includes warm-up and drain.
        ticks = inputs["accepted"] + inputs["missing"] + inputs["invalid"]
        check_follow_up(follow_up, movement_stats, ticks)
        evidence = input_evidence(simulation, commands, slot, inputs, rtt["windowGaps"])
        evidence["fusion"] = fusion_evidence(server[9 + slot], slot, simulation[0][0], evidence["gaps"])
        slots[slot] = dict(rtt=rtt, pulses=pulse, clientCpu=cpu, followUp=follow_up, inputWindow=evidence, session=dict(
            serverTicks=ticks, inputs=inputs, movement=movement_stats, trace=corrections,
            serverPassed=server_ok, clientPassed=client_ok))
    require(slots[0]["session"]["serverTicks"] == slots[1]["session"]["serverTicks"],
            "Inconsistent session lengths")
    result = dict(delayMs=profile[0], jitterMs=profile[1], lossPercent=profile[2], bufferTicks=buffer,
                  timing=timing, traffic=traffic, players=[slots[0], slots[1]])
    if fps:
        result["targetFps"] = fps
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


def buffer_summary(results):
    players = [player for result in results for player in result["players"]]
    windows = [p["inputWindow"] for p in players]
    margins = [w["availableMedianMs"] for w in windows if w["availableMedianMs"] is not None]
    gaps = [gap for w in windows for gap in w["gaps"]]
    reused = sum(gap["reused"] for gap in gaps)
    moves = [p["session"]["movement"] for p in players]
    return dict(playerTicks=window * len(players), gaps=len(gaps), reused=reused, neutral=len(gaps) - reused,
                clientCpu=client_rates([p["clientCpu"] for p in players]),
                longestGap=max(w["longestGap"] for w in windows),
                corroborated=sum(g["missingCallback"] and g["runnerInput"] == "unavailable" for g in gaps),
                availableMedians=len(margins), medianOfAvailableMediansMs=median(margins) if margins else None,
                sessionCommands=sum(m["commands"] for m in moves), sessionReplayed=sum(m["replayed"] for m in moves),
                sessionCorrections=sum(m["corrections"] for m in moves))


def paired_baseline(results):
    pairs = []
    for profile in baseline:
        original, extra = (results[ticks][profile] for ticks in (0, 1))
        deltas = [{key: b["rtt"][key] - a["rtt"][key] for key in ("p50Us", "p95Us")}
                  for a, b in zip(original["players"], extra["players"])]
        pairs.append(dict(delayMs=profile[0], jitterMs=profile[1], lossPercent=profile[2],
                          default=buffer_summary([original]), extraTick=buffer_summary([extra]),
                          extraMinusDefaultRttBySlot=deltas))
    return dict(pairs=pairs, delayChecks=dict(default=delay_comparison(results[0]),
                                             extraTick=delay_comparison(results[1])))


def frame_comparison(groups):
    checks = []
    for profile in baseline:
        for ticks in (0, 1):
            low, high = (groups[fps][ticks][profile]["players"] for fps in (30, 60))
            for slot, (a, b) in enumerate(zip(low, high)):
                x, y = a["clientCpu"], b["clientCpu"]
                fps30, fps60 = (c["frames"] * 1000000 / c["elapsedUs"] for c in (x, y))
                checks.append(dict(delayMs=profile[0], jitterMs=profile[1], lossPercent=profile[2],
                                   bufferTicks=ticks, slot=slot, fps30=round(fps30, 3), fps60=round(fps60, 3),
                                   delta30=round(fps30 - 30, 5), delta60=round(fps60 - 60, 5),
                                   reached30=fps30 >= 30, reached60=fps60 >= 60,
                                   separated=fps60 > fps30))
    return checks


def run(app, profile, buffer, fps=0):
    a, b, room = (str(uuid.uuid4()) for _ in range(3))
    delay, jitter, loss = map(str, profile)
    common = dict(PHOTON_FUSION_APP_ID=app, NET001_ROOM=room, NET007_DELAY=delay,
                  NET007_ORIGIN_MS=str(time.time_ns() // 1000000),
                  NET007_JITTER=jitter, NET007_LOSS=loss, NET007_BUFFER=str(buffer))
    server = Player("server", common, False, NET001_TICKET_A=a, NET001_TICKET_B=b)
    server.wait_for(ready("Server", profile, buffer))
    clients = []
    client_options = dict(NET007_FPS=str(fps)) if fps else {}
    for label, ticket in (("clientA", a), ("clientB", b)):
        client = Player(label, common, False, NET001_TICKET=ticket, **client_options)
        clients.append(client)
        client.wait_for(ready("Client", profile, buffer, fps))
    for player in clients + [server]:
        require(player.finish() == 0, player.label + " incomplete")
    return verify(server.lines, [p.lines for p in clients], profile, buffer, fps)


def main():
    parser = argparse.ArgumentParser()
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--profile", nargs=3, type=int, metavar=("DELAY_MS", "JITTER_MS", "LOSS_PERCENT"))
    group.add_argument("--matrix", action="store_true", help="Run all 60 symmetric profiles")
    group.add_argument("--compare-buffer", action="store_true",
                       help="Compare default and +1 input receive tick in three pairs at 100 ms / 0 ms / 3%%")
    group.add_argument("--buffer-baseline", action="store_true",
                       help="Compare default and +1 input receive tick for each of the eight baseline profiles")
    group.add_argument("--buffer-fps", action="store_true",
                       help="Compare both buffers with client limits of 30 and 60 FPS in 32 sessions")
    parser.add_argument("--repeat", type=int, default=1, help="Repeat one profile in independent sessions (1–10)")
    args = parser.parse_args()
    require(1 <= args.repeat <= 10 and (args.profile or args.repeat == 1),
            "Use --repeat 1..10 with --profile")
    profiles = matrix if args.matrix else baseline
    if args.profile:
        require(tuple(args.profile) in matrix, "Unknown profile")
        profiles = [tuple(args.profile)] * args.repeat
    limits = (30, 60) if args.buffer_fps else (0,)
    plan = [(profile, 0, 0) for profile in profiles]
    if args.compare_buffer:
        plan = [((100, 0, 3), ticks, 0) for ticks in (0, 1, 1, 0, 0, 1)]
    elif args.buffer_baseline or args.buffer_fps:
        plan = [(profile, ticks, fps) for i, profile in enumerate(baseline)
                for fps in (limits if i % 2 == 0 else reversed(limits))
                for ticks in ((0, 1) if i % 2 == 0 else (1, 0))]
    os.umask(0o077)
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
    app = movement.prompt(task="NET-007")
    folder = Path(tempfile.mkdtemp(prefix="run.", dir=output))
    print(folder)
    results = {}
    by_buffer = {0: [], 1: []}
    paired = {fps: {0: {}, 1: {}} for fps in limits}
    failures = []
    for i, (profile, buffer, fps) in enumerate(plan, 1):
        limit = f" fps={fps}" if fps else ""
        print(f"NET007 {i}/{len(plan)}", *profile, f"buffer={buffer}{limit}", flush=True)
        name = "%03d-%02d-%d" % profile
        if fps:
            name = f"{i:02d}-fps{fps}-buffer{buffer}-" + name
        elif args.compare_buffer or args.buffer_baseline:
            name = f"{i:02d}-buffer{buffer}-" + name
        elif args.repeat > 1:
            name = f"{i:02d}-" + name
        try:
            result = run(app, profile, buffer, fps)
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
        if args.compare_buffer:
            by_buffer[buffer].append(result)
        elif args.buffer_baseline or args.buffer_fps:
            paired[fps][buffer][profile] = result
        elif not args.profile:
            results[profile] = result
    if args.buffer_baseline or args.buffer_fps:
        groups = {fps: paired_baseline(data) for fps, data in paired.items()}
        if args.buffer_fps:
            summary = dict(byTargetFps=groups, frameChecks=frame_comparison(paired))
        else:
            summary = groups[0]
        summary["failedProfiles"] = failures
        filename = "buffer-fps.json" if args.buffer_fps else "buffer-baseline.json"
        (folder / filename).write_text(json.dumps(summary, indent=2) + "\n")
        require(not failures, "NET007 failed profiles " + ", ".join(failures))
        for fps, group_result in groups.items():
            for variant, checks in group_result["delayChecks"].items():
                require(checks and all(row["separated"] for row in checks),
                        "NET007 delay effect unconfirmed " + variant + (f" fps={fps}" if fps else ""))
        if args.buffer_fps:
            checks = summary["frameChecks"]
            require(all(row["separated"] for row in checks), "NET007 FPS effect unconfirmed")
            print(f"NET007 recorded {len(plan)} sessions, client limits confirmed, "
                  f"at or above 30 FPS={sum(row['reached30'] for row in checks)}/{len(checks)}, "
                  f"at or above 60 FPS={sum(row['reached60'] for row in checks)}/{len(checks)}")
            return
        print("NET007 verified", len(plan))
        return
    if args.compare_buffer:
        summary = dict(failedProfiles=failures, default=buffer_summary(by_buffer[0]),
                       extraTick=buffer_summary(by_buffer[1]))
        (folder / "buffer.json").write_text(json.dumps(summary, indent=2) + "\n")
        print("NET007 buffer", json.dumps(summary))
        require(not failures, "NET007 failed profiles " + ", ".join(failures))
        return
    comparison = delay_comparison(results)
    if comparison is None:
        print(f"NET007 recorded {len(profiles)} sessions, delay effect unverified")
    else:
        (folder / "delay.json").write_text(json.dumps(comparison, indent=2) + "\n")
        require(all(row["separated"] for row in comparison), "NET007 delay effect unconfirmed")
    require(not failures, "NET007 failed profiles " + ", ".join(failures))
    if comparison is None:
        return
    print("NET007 verified", len(profiles))


if __name__ == "__main__":
    main()
