"""Local rootless verification. Never run from CI or change the user's Docker configuration."""
import fcntl
import hashlib
import io
import json
import os
from pathlib import Path
import re
import signal
import stat
import subprocess
import sys
import tempfile
import time
import uuid
import zipfile


def verified_socket():
    uid = os.geteuid()
    runtime = Path(f"/run/user/{uid}")
    socket = runtime / "podman/podman.sock"
    if uid == 0 or os.getenv("CI") or os.getenv("XDG_RUNTIME_DIR") != str(runtime):
        raise RuntimeError("Expected local user runtime directory")
    for path in (runtime, socket.parent, socket):
        info = path.lstat()
        if path.resolve() != path or info.st_uid != uid:
            raise RuntimeError("Unsafe Podman socket path")
        if path == socket:
            if (not stat.S_ISSOCK(info.st_mode) or info.st_gid != os.getegid()
                    or stat.S_IMODE(info.st_mode) not in (0o600, 0o660)):
                raise RuntimeError("Unsafe Podman socket permissions")
        elif not stat.S_ISDIR(info.st_mode) or info.st_mode & (0o077 if path == runtime else 0o022):
            raise RuntimeError("Unsafe Podman runtime directory")
    for candidate in (Path("/var/run/docker.sock"), runtime / "docker.sock"):
        if os.access(candidate, os.W_OK):
            raise RuntimeError("Docker fallback is accessible")

    def api(endpoint):
        return subprocess.check_output(["curl", "-q", "-fsS", "--noproxy", "*", "--max-time", "5",
                                        "--unix-socket", str(socket), "http://localhost/" + endpoint])

    host = json.loads(api("v5.0.0/libpod/info"))["host"]
    version = json.loads(api("version"))
    if (api("_ping").strip() != b"OK" or host["security"]["rootless"] is not True
            or host["remoteSocket"]["path"] != f"unix://{socket}"
            or not any(c["Name"] == "Podman Engine" for c in version["Components"])):
        raise RuntimeError("Unverified Podman API")
    print("Rootless Podman", version["Version"], "API", version["ApiVersion"], flush=True)
    return socket, info.st_ino


def group_exists(pid):
    try:
        os.killpg(pid, 0)
        return True
    except ProcessLookupError:
        return False


def stop_group(process, grace):
    # The Maven leader can exit before the forked JVMs do.
    for sig, duration in ((signal.SIGTERM, grace), (signal.SIGKILL, 5)):
        process.poll()
        if not group_exists(process.pid):
            return
        try:
            os.killpg(process.pid, sig)
        except ProcessLookupError:
            return
        deadline = time.monotonic() + duration
        while time.monotonic() < deadline:
            process.poll()
            if not group_exists(process.pid):
                return
            time.sleep(0.05)
    raise RuntimeError("Maven process group did not terminate")


def supervise(command, env, log, interrupted, timeout=900, grace=20, cwd=None):
    deadline = time.monotonic() + timeout
    process = subprocess.Popen(command, env=env, cwd=cwd, stdout=log, stderr=subprocess.STDOUT,
                               start_new_session=True)
    try:
        while process.poll() is None:
            if interrupted:
                return 128 + interrupted[0]
            if time.monotonic() >= deadline:
                return 124
            time.sleep(0.1)
        return process.returncode if process.returncode >= 0 else 128 - process.returncode
    finally:
        stop_group(process, grace)
        process.wait()


def cleanup(socket, inode, run):
    def podman(*args):
        if socket.lstat().st_ino != inode:
            raise RuntimeError("Podman socket changed")
        return subprocess.check_output(["podman", "--remote", "--url", f"unix://{socket}", *args],
                                       timeout=15, text=True).strip()

    selector = ["--filter", f"label=zone.run={run}"]
    errors = []
    for cid in podman("ps", "-aq", "--no-trunc", *selector).split():
        try:
            if not re.fullmatch("[a-f0-9]{64}", cid):
                raise RuntimeError("Unexpected container ID")
            labels = json.loads(podman("inspect", "--type", "container", "--format",
                                       "{{json .Config.Labels}}", cid))
            if labels.get("zone.run") != run or labels.get("org.testcontainers") != "true":
                raise RuntimeError("Container ownership not confirmed")
            podman("rm", "-f", "-v", cid)
        except (OSError, ValueError, RuntimeError, subprocess.SubprocessError) as error:
            errors.append(str(error))
    # No named volumes or networks are created by this workflow. Never delete them.
    for args in (("ps", "-aq"), ("volume", "ls", "-q"), ("network", "ls", "-q")):
        if podman(*args, *selector):
            errors.append(f"Remaining resources: {args[0]}")
    if errors:
        raise RuntimeError(", ".join(errors))


def check_outputs(log, audit, target, successful):
    fingerprints = {p.name for p in audit.iterdir()}
    if successful and len(fingerprints) < 2:
        raise RuntimeError("Missing test credential fingerprints")
    if successful and not (target / "quarkus-app/quarkus/generated-bytecode.jar").is_file():
        raise RuntimeError("Missing packaged bytecode")
    count = 0

    def scan(name, data):
        nonlocal count
        count += 1
        for value in re.findall(rb"[a-f0-9]{8}-(?:[a-f0-9]{4}-){3}[a-f0-9]{12}", data):
            if hashlib.sha256(value).hexdigest() in fingerprints:
                raise RuntimeError("Credential leak detected. Build output withheld.")
        if name.lower().endswith((".jar", ".zip")) or data.startswith(b"PK\x03\x04"):
            with zipfile.ZipFile(io.BytesIO(data)) as archive:
                for entry in archive.infolist():
                    if not entry.is_dir():
                        scan(entry.filename, archive.read(entry))

    scan(log.name, log.read_bytes())
    for path in target.rglob("*"):
        if path.is_file():
            scan(path.name, path.read_bytes())
    print(f"Credential audit: {len(fingerprints)} fingerprints, {count} outputs", flush=True)


def verify(jdk, diagnostic=False):
    # The shell launcher enters backend/ first. Its inode survives Maven clean.
    checkout = os.open(".", os.O_RDONLY | os.O_DIRECTORY)
    try:
        try:
            fcntl.flock(checkout, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            print("Verification already running in this checkout", file=sys.stderr)
            return 1
        return verify_locked(jdk, diagnostic)
    finally:
        os.close(checkout)


def verify_locked(jdk, diagnostic):
    socket, inode = verified_socket()
    interrupted = []
    for sig in (signal.SIGTERM, signal.SIGINT, signal.SIGHUP):
        signal.signal(sig, lambda number, frame: interrupted.append(number))
    run = str(uuid.uuid4())
    print("ZONE test run", run, flush=True)
    repo = Path.home() / ".m2"
    rc = 1
    try:
        with tempfile.TemporaryDirectory(prefix="zone-", dir="/tmp") as directory:
            home = Path(directory)
            audit = home / "audit"
            audit.mkdir()
            log = home / "build.log"
            env = dict(HOME=directory, PATH=f"{jdk}/bin:{os.environ['PATH']}", JAVA_HOME=jdk,
                       JAVA_TOOL_OPTIONS=f"-Duser.home={home} -Djava.io.tmpdir={home}",
                       MAVEN_USER_HOME=str(repo), DOCKER_HOST=f"unix://{socket}",
                       TESTCONTAINERS_RYUK_DISABLED="true", ZONE_TEST_RUN=run,
                       ZONE_TEST_AUDIT=str(audit), ZONE_PODMAN_INODE=str(inode))
            # Quarkus records settings from $PWD/config in the generated runtime defaults.
            # Build from an empty directory, keeping Maven's project and target in the checkout.
            build_dir = home / "build"
            build_dir.mkdir()
            command = [str(Path("mvnw").resolve()), "-f", str(Path("pom.xml").resolve()),
                       "-B", "-ntp", f"-Dmaven.repo.local={repo}/repository"]
            if diagnostic:
                command.append('-Dquarkus.log.category."org.testcontainers".level=DEBUG')
            try:
                with log.open("wb") as stream:
                    rc = supervise(command + ["clean", "verify"], env, stream, interrupted, cwd=build_dir)
                check_outputs(log, audit, Path("target"), rc == 0)
                sys.stdout.buffer.write(log.read_bytes())
            except Exception as error:
                print("Verification error:", error, file=sys.stderr)
                rc = rc or 1
            finally:
                try:
                    cleanup(socket, inode, run)
                except Exception as error:
                    print("Cleanup failed for", run, error, file=sys.stderr)
                    rc = rc or 1
    except OSError as error:
        print("Temporary directory error:", error, file=sys.stderr)
        rc = rc or 1
    return 128 + interrupted[0] if interrupted else rc


if __name__ == "__main__":
    if sys.argv[2:] not in ([], ["--diagnostic"]):
        sys.exit("Usage: verify-podman.sh [--diagnostic]")
    os.umask(0o077)
    sys.exit(verify(sys.argv[1], bool(sys.argv[2:])))
