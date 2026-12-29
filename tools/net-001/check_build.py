"""Verify the NET-001 binding in a Unity 6000.7.1f1 Mono development build."""
from pathlib import Path
import sys


def verify(build, log):
    data = build / "Zone_Data"
    scene = data / ("level1" if build.name == "LinuxServer" else "level2")
    if "missing or no valid script" in log.read_text(errors="replace"):
        raise ValueError("Unity reported a missing script in the player")
    if not (data / "Managed/Net001.Probe.dll").is_file():
        raise ValueError("Missing NET-001 assembly")
    if b"NET001 counter" not in scene.read_bytes():
        raise ValueError("Missing counter in the packaged scene")
    # A compiled DLL and the named object can both survive loss of the MonoScript.
    # Match the three adjacent serialized strings in this pinned Unity version.
    names = (b"SessionCounter", b"Net001", b"Net001.Probe")
    binding = b"".join(len(s).to_bytes(4, "little") + s + b"\0" * (-len(s) % 4) for s in names)
    if binding not in (data / "globalgamemanagers.assets").read_bytes():
        raise ValueError("Missing SessionCounter registration in the packaged player")


if __name__ == "__main__":
    try:
        verify(Path(sys.argv[1]), Path(sys.argv[2]))
    except (OSError, ValueError) as error:
        sys.exit(f"NET-001 build rejected: {error}")
    print("NET-001 packaged scene and script registration verified")
