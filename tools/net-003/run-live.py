"""Start NET-003 on Fedora with a second local or separately supervised Windows client."""
import argparse
import os
from pathlib import Path
import re
import resource
import subprocess as sp
import threading
import time
import uuid

root = Path(__file__).resolve().parents[2] / "artifacts/NET-003/stability/verified/artifacts/BOOT-004/Builds"
interval = r"-?[0-9]{1,10}(?:\.\.-?[0-9]{1,10})?"
ranges = rf"(?:none|{interval}(?:,{interval}){{0,31}}(?:,more)?)"
marker = re.compile(
    r"ZONE (?:NET001 admission=(?:accepted|refused)|NET003 (?:ready=(?:Server|Client) rate=30"
    r"|passed=(?:Server|Client)|failed=[A-Za-z]+Exception"
    r"|slot=[01] accepted=\d+ blocked=\d+ invalid=\d+ missing=\d+"
    r"|input=[01] firstAccepted=-?[0-9]{1,10} reused=[0-9]{1,10} repeated=" + ranges +
    r"|input=[01] commands=[0-9]{1,10} created=" + ranges +
    r"|trial=[01] injected=" + ranges + r" stepMm=-?[0-9]{1,10}(?:,-?[0-9]{1,10}){4} contacts=" + ranges +
    r"|proxy=[01] forwardHits=[0-9]{1,10} replayHits=[0-9]{1,10}"
    r"|trace=[01] beforeFirst=[0-9]{1,10} gaps=[0-9]{1,10} longest=[0-9]{1,10} absent=" + ranges + " stops=" + ranges +
    r"|trace=[01] startup=[0-9]{1,10} gap=[0-9]{1,10} stop=[0-9]{1,10} mixed=[0-9]{1,10}"
    r" clean=[0-9]{1,10} unknown=[0-9]{1,10} peakTick=-?[0-9]{1,10} adjusted=" + ranges +
    r"|slot=[01] predicted=\d+ presented=\d+ lead=\d+ replayed=\d+ corrections=\d+ maxMm=\d+"
    r" converged=\d+ smooth=\d+ samples=\d+ minMs=\d+ maxMs=\d+ delayErrors=\d+"
    r" visible=\d+ blended=\d+))")
signals = ("InvalidAuthentication", "AuthenticationTicketExpired", "InvalidRegion",
           "MaxCcuReached", "ExceptionOnConnect", "ConnectionTimeout", "GameNotFound",
           "GameIsFull", "OperationNotAllowedInCurrentState", "InvalidOperationException",
           "NullReferenceException", "SocketException", "ConnectionRefused", "ConnectionFailed",
           "TimeoutException", "ArgumentException", "AssertionException", "FileNotFoundException",
           "Scene load failed", "Failed to load scene", "MissingReferenceException", "DisconnectByServerLogic")
processes = []


def prompt(windows=False, task="NET-003"):
    clients = "klientov na Fedore a Windows" if windows else "dva klienty na Fedore"
    msg = (f"Vlož testovacie App ID pre Fusion 2. {task} spustí samostatný server "
           f"a {clients} v regióne eu. Vstup sa neukladá.")
    for attempt in range(3):
        response = sp.run(["zenity", "--entry", "--hide-text", f"--title=Project ZONE · {task}",
                           "--text=" + msg, "--ok-label=Spustiť test", "--cancel-label=Zrušiť",
                           "--width=470", "--timeout=420"], stdout=sp.PIPE, stderr=sp.DEVNULL)
        if response.returncode:
            raise SystemExit("Local input closed or unavailable (code %d)" % response.returncode)
        value = response.stdout.decode(errors="replace").strip()
        if re.fullmatch(r"[a-fA-F0-9]{8}(?:-[a-fA-F0-9]{4}){3}-[a-fA-F0-9]{12}", value) and uuid.UUID(value).int:
            return str(uuid.UUID(value))
        msg = "Neplatný formát. Vlož iba Fusion AppID s pomlčkami a bez zátvoriek."
    raise SystemExit("No valid input")


class Player:
    builds = root
    launch_flags = ("-net003",)
    evidence = marker

    def __init__(self, label, common, manual, controlled=False, **private):
        self.label = label
        self.lines = []
        self.error = False
        is_server = label == "server"
        exe = self.builds / ("LinuxServer" if is_server else "LinuxClient") / "Zone.x86_64"
        flags = ["-batchmode", "-nographics"] if is_server else [
            "-screen-fullscreen", "0", "-screen-width", "800", "-screen-height", "450"]
        env = {k:v for k,v in os.environ.items() if not k.startswith(("NET00", "PHOTON_"))}
        mode = ["-manualMovement"] if manual else []
        if controlled:
            mode = ["-controlledMovement"]
        self.proc = sp.Popen([str(exe), *self.launch_flags, *mode, *flags, "-logFile", "-"],
                             env={**env, **common, **private}, stdout=sp.PIPE, stderr=sp.STDOUT,
                             stdin=sp.DEVNULL, cwd=exe.parent)
        processes.append(self)
        self.reader = threading.Thread(target=self.read, daemon=True)
        self.reader.start()

    def accept_marker(self, line):
        return self.evidence.fullmatch(line)

    def read(self):
        seen = set()
        for raw in self.proc.stdout:
            line = raw.decode(errors="replace").strip()
            if self.accept_marker(line):
                self.lines.append(line.split(" ", 2)[2])
                print(self.label, line, flush=True)
            else:
                if "Exception:" in line or "Assertion failed" in line:
                    self.error = True
                for signal in signals:
                    if signal in line and signal not in seen:
                        seen.add(signal)
                        print(self.label, "diagnostic", signal, flush=True)

    def has(self, prefix):
        return any(line.startswith(prefix) for line in self.lines)

    def wait_for(self, prefix, timeout=85):
        end = time.monotonic() + timeout
        while not self.has(prefix):
            if self.proc.poll() is not None or time.monotonic() >= end:
                raise SystemExit(self.label + " missing " + prefix)
            time.sleep(.1)

    def finish(self, timeout=145):
        try:
            code = self.proc.wait(timeout=timeout)
        except sp.TimeoutExpired:
            raise SystemExit(self.label + " timeout") from None
        self.reader.join(3)
        if self.reader.is_alive() or self.error or self.has("failed="):
            raise SystemExit(self.label + " runtime failure or incomplete output")
        print(self.label, "exit", code, flush=True)
        return code


def pair_windows(server, local, room, ticket, manual):
    prior = 0 if local is None else 1
    if server.lines.count("admission=accepted") != prior:
        raise SystemExit("Unexpected admissions before Windows")

    def groups(value):
        digits = uuid.UUID(value).hex.upper()
        return "  ".join(digits[i:i + 4] for i in range(0, 32, 4))

    mode = "Ručná skúška" if manual else "Automatická skúška"
    text = (mode + " NET-003\n\n1. Miestnosť\n" + groups(room) +
            "\n\n2. Lístok Windows\n" + groups(ticket) +
            "\n\nLen pre konzolu Windows. Každý riadok potvrď Enterom.\n"
            "Okno sa zatvorí po prijatí klienta Windows.")
    print("Čakám na Windows", flush=True)
    with sp.Popen(["zenity", "--text-info", "--title=Project ZONE · NET-003", "--font=Monospace 14",
                   "--width=780", "--height=420", "--ok-label=Skryť", "--cancel-label=Zrušiť"],
                  stdin=sp.PIPE, stdout=sp.DEVNULL, stderr=sp.DEVNULL) as window:
        try:
            window.stdin.write(text.encode("utf-8"))
            window.stdin.close()
            deadline = time.monotonic() + 150
            while server.lines.count("admission=accepted") <= prior:
                if window.poll() not in (None, 0) or time.monotonic() >= deadline:
                    raise SystemExit("Pairing cancelled or timed out")
                if (local is not None and local.proc.poll() is not None) or \
                        server.proc.poll() is not None or server.has("admission=refused"):
                    raise SystemExit("Session ended or admission refused")
                time.sleep(.1)
        finally:
            if window.poll() is None:
                window.terminate()


def tick_set(encoded):
    """Decode bounded probe ranges, including signed 32-bit tick rollover."""
    if encoded == "none":
        return set()
    ticks = set()
    for interval_text in encoded.split(","):
        if interval_text == "more":
            return None
        endpoints = [int(value) for value in interval_text.split("..")]
        span = (endpoints[-1] - endpoints[0]) & 0xffffffff
        if span > 8192:
            raise SystemExit("Unexpected tick span")
        ticks.update((endpoints[0] + offset) & 0xffffffff for offset in range(span + 1))
    return ticks


def fields(player, prefix):
    matching = [line for line in player.lines if line.startswith(prefix)]
    if len(matching) != 1:
        raise SystemExit("Ambiguous input evidence")
    return dict(pair.split("=") for pair in matching[0].split())


def compare_trial(server, client, slot):
    proxy = fields(client, f"proxy={slot} ")
    if min(int(proxy["forwardHits"]), int(proxy["replayHits"])) == 0:
        raise SystemExit("Missing predicted contacts during forward simulation or replay")
    trial = fields(server, f"trial={slot} ")
    injected = tick_set(trial["injected"])
    contacts = tick_set(trial["contacts"])
    adjusted = tick_set(fields(client, f"trace={slot} ")["adjusted"])
    repeated = tick_set(fields(server, f"input={slot} ")["repeated"])
    missing = tick_set(fields(server, f"trace={slot} ")["absent"])
    created = tick_set(fields(client, f"input={slot} ")["created"])
    if injected is None or len(injected) != 4 or contacts == set():
        raise SystemExit("Incomplete controlled trial")
    if None in (contacts, adjusted, repeated, missing, created):
        return f"slot={slot} trialComparison=truncated"
    if not injected <= (missing & created) or len(injected & repeated) != 2:
        raise SystemExit("Inconsistent controlled trial")
    return (f"slot={slot} contactTicks={len(contacts)} correctionsOnContact={len(contacts & adjusted)} "
            f"correctionsOnRepeat={len(injected & repeated & adjusted)} "
            f"correctionsOnNeutral={len((injected - repeated) & adjusted)} "
            f"otherGaps={len(missing - injected)}")


def compare_inputs(server, client, slot):
    trace = fields(server, f"trace={slot} ")
    source = fields(client, f"input={slot} ")
    consumed = fields(server, f"input={slot} ")
    made = tick_set(source["created"])
    missing = tick_set(trace["absent"])
    repeated = tick_set(consumed["repeated"])
    if made is None or missing is None or repeated is None:
        return f"slot={slot} comparison=truncated"
    if len(missing) != int(trace["gaps"]) or len(repeated) != int(consumed["reused"]) or not repeated <= missing:
        raise SystemExit("Inconsistent gap evidence")
    first = int(consumed["firstAccepted"])
    startup = int(trace["beforeFirst"])
    if startup > 8192:
        raise SystemExit("Unexpected startup span")
    before = {(first - i) & 0xffffffff for i in range(1, startup + 1)}
    return (f"slot={slot} createdBeforeFirst={len(before & made)} "
            f"createdInGaps={len(missing & made)} notCreatedInGaps={len(missing - made)} "
            f"reused={len(repeated)} neutral={len(missing - repeated)}")


def run(app, manual=False, windows=False, windows_first=False, controlled=False):
    windows = windows or windows_first
    if controlled and (manual or windows):
        raise SystemExit("Controlled trial requires two automated Linux clients")
    a, b, room = (str(uuid.uuid4()) for _ in range(3))
    common = dict(PHOTON_FUSION_APP_ID=app, NET001_ROOM=room)
    server = Player("server", common, manual, controlled=controlled, NET001_TICKET_A=a, NET001_TICKET_B=b)
    server.wait_for("ready=Server rate=30")
    if windows_first:
        pair_windows(server, None, room, b, manual)
    first = Player("clientA", common, manual, controlled=controlled, NET001_TICKET=a)
    first.wait_for("ready=Client rate=30")
    clients = [first]
    if windows and not windows_first:
        pair_windows(server, first, room, b, manual)
    elif not windows:
        second = Player("clientB", common, manual, controlled=controlled, NET001_TICKET=b)
        second.wait_for("ready=Client rate=30")
        clients.append(second)
    for player in clients + [server]:
        role = "Server" if player is server else "Client"
        if player.finish() != 0 or not player.has("passed=" + role):
            raise SystemExit(player.label + " incomplete")
    if server.lines.count("admission=accepted") != 2 or server.has("admission=refused"):
        raise SystemExit("Unexpected admission count")
    slots = ("slot=0 ", "slot=1 ")
    for slot in slots:
        count = sum(p.has(slot + "predicted=") for p in clients)
        if not server.has(slot + "accepted=") or count > 1 or (not windows and count != 1):
            raise SystemExit("Incomplete movement evidence")
        trace = "trace=" + slot[5:]
        if not server.has(trace + "beforeFirst=") or any(
                p.has(slot + "predicted=") and not p.has(trace + "startup=") for p in clients):
            raise SystemExit("Incomplete diagnostic evidence")
        inputs = "input=" + slot[5:]
        if not server.has(inputs + "firstAccepted=") or any(
                p.has(slot + "predicted=") and not p.has(inputs + "commands=") for p in clients):
            raise SystemExit("Incomplete input evidence")
    for index, slot in enumerate(slots):
        if controlled and not server.has(f"trial={index} injected="):
            raise SystemExit("Missing controlled trial evidence")
        for client in clients:
            if client.has(slot + "predicted="):
                print("NET003", compare_inputs(server, client, index))
                if controlled:
                    print("NET003", compare_trial(server, client, index))
    if windows:
        remaining = [slot for slot in slots if not first.has(slot + "predicted=")]
        if len(remaining) != 1:
            raise SystemExit("Missing or ambiguous Linux slot")
        expected = remaining[0].strip()
        print("Fedora OK. Na dokončenie treba z Windows riadky", expected,
              expected.replace("slot=", "trace="), expected.replace("slot=", "input="),
              "a passed=Client rate=30 exit=0.")


def stop_players():
    for player in reversed(processes):
        if player.proc.poll() is None:
            player.proc.terminate()
            try:
                player.proc.wait(8)
            except sp.TimeoutExpired:
                player.proc.kill()
                player.proc.wait()


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    order = parser.add_mutually_exclusive_group()
    order.add_argument("--windows", action="store_true")
    order.add_argument("--windows-first", action="store_true")
    order.add_argument("--controlled", action="store_true")
    parser.add_argument("--manual", action="store_true")
    args = parser.parse_args()
    if args.controlled and args.manual:
        parser.error("--controlled requires automated movement")
    os.umask(0o077)
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
    try:
        app = prompt(args.windows or args.windows_first)
        run(app, manual=args.manual, windows=args.windows, windows_first=args.windows_first, controlled=args.controlled)
    finally:
        stop_players()
