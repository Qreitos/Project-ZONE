"""Package the private NET-003 Windows player and its console using the pinned Unity build."""
from hashlib import sha256
from pathlib import Path
import subprocess as sp
from zipfile import ZipFile, ZIP_DEFLATED

scripts = Path(__file__).resolve().parent
root = scripts.parents[2] / "artifacts/NET-003/stability"
windows = root / "windows"
builds = Path("artifacts/BOOT-004/Builds")
client = windows / builds / "WindowsClient"


def check_player(folder):
    data = folder / "Zone_Data"
    scene = (data / ("level1" if folder.name == "LinuxServer" else "level2")).read_bytes()
    for name in (b"NET003 player 0", b"NET003 player 1", b"NET003 boundary"):
        if scene.count(name) != 1:
            raise ValueError(f"{folder.name}: incomplete movement scene")
    # Unity 6000.7.1f1 serializes these three aligned strings in the script record.
    names = (b"MotorAvatar", b"Net003", b"Net003.Probe")
    entry = b"".join(len(n).to_bytes(4, "little") + n + b"\0" * (-len(n) % 4) for n in names)
    if entry not in (data / "globalgamemanagers.assets").read_bytes():
        raise ValueError(f"{folder.name}: missing MotorAvatar registration")
    if not (data / "Managed/Net003.Probe.dll").is_file():
        raise ValueError(f"{folder.name}: missing probe")
    print(folder.name, "scene and registration OK")


def compile_launcher():
    # Generate only the build-specific fingerprints, never include credentials.
    api = Path.home() / "Unity/Hub/Editor/6000.7.1f1/Editor/Data/MonoBleedingEdge/lib/mono/4.5-api"
    args = ["mcs", "-noconfig", "-nostdlib", "-warnaserror",
            *(f"-r:{api}/{lib}.dll" for lib in ("mscorlib", "System", "System.Core"))]
    files = ("Zone.exe", "Zone_Data/Managed/Net003.Probe.dll", "Zone_Data/level2",
             "Zone_Data/globalgamemanagers.assets")
    checks = [f'Check("{p}", "{sha256((client / p).read_bytes()).hexdigest()}");' for p in files]
    generated = windows / "BuildFiles.cs"
    generated.write_text("partial class MovementConsole { static void CheckBuild() {\n" +
                         "\n".join(checks) + "\n} }\n")
    args.extend([str(scripts / "MovementConsole.cs"), str(generated)])
    test = windows / "ConsoleTests.exe"
    sp.run([*args, "-main:ConsoleTests", "-out:" + str(test), str(scripts / "ConsoleTests.cs")], check=True)
    sp.run(["mono", str(test)], check=True)
    launcher = windows / "NET-003-Start.exe"
    sp.run([*args, "-out:" + str(launcher)], check=True)
    return launcher


def main():
    log = (windows / "Logs/WindowsClient.log").read_text(errors="replace")
    if "ZONE result=Succeeded target=StandaloneWindows64 development=True errors=0" not in log or \
            "missing or no valid script" in log:
        raise SystemExit("Unverified build or missing script")
    for folder in (client, root / "verified" / builds / "LinuxClient", root / "verified" / builds / "LinuxServer"):
        check_player(folder)
    launcher = compile_launcher()
    files = {f.relative_to(client).as_posix(): f for f in client.rglob("*")
             if f.is_file() and f.suffix != ".pdb" and
             "Zone_BackUpThisFolder_ButDontShipItWithYourGame" not in f.parts}
    if any(f.is_symlink() or f.suffix in (".log", ".cs", ".unitypackage", ".key", ".pem") for f in files.values()):
        raise SystemExit("Unexpected build content")
    files[launcher.name] = launcher
    archive = windows / "NET-003-Windows.zip"
    with ZipFile(archive, "x", ZIP_DEFLATED, compresslevel=5) as z:
        for name, file in sorted(files.items()):
            z.write(file, "NET-003/" + name)
    with ZipFile(archive) as z:
        if z.testzip() or any(z.read("NET-003/" + n) != f.read_bytes() for n, f in files.items()):
            raise SystemExit("Invalid archive")
    digest = sha256(archive.read_bytes()).hexdigest()
    archive.with_suffix(".zip.sha256").write_text(f"{digest}  {archive.name}\n")
    print(archive.name, len(files), archive.stat().st_size, digest)


if __name__ == "__main__":
    main()
