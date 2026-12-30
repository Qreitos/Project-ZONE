"""Prepare a private network trial copy. Never edit either prerequisite worktree."""
from pathlib import Path
import json
import shutil
import sys

root = Path(__file__).resolve().parents[2]
fixtures = {"net004": "Pickup", "net005": "Combat", "net006": "Extraction", "net007": "Profiling"}
if len(sys.argv) > 3 or (len(sys.argv) == 3 and sys.argv[2] not in ("net003", *fixtures)):
    sys.exit("Expected net003, net004, net005, net006 or net007")
task = sys.argv[2] if len(sys.argv) > 2 else "net003"
location = "NET-003/stability" if task == "net003" else "NET-" + task[3:]
game = root / "artifacts" / location / "verified/isolated"
controls = Path(sys.argv[1]).resolve() / "game"
assets = game / "Assets"
if not (assets / "Net001/Session.cs").is_file() or game.resolve() != game:
    sys.exit(f"Expected a disposable NET-001 project at {game}")
# Refresh the probe while retaining the scene's existing Unity metadata.
shutil.copytree(root / "tools/net-001/Probe", assets / "Net001", dirs_exist_ok=True)
for folder in ("Scripts", "Tests"):
    source = controls / "Assets/_Game" / folder
    shutil.copytree(source, assets / "_Game" / folder, dirs_exist_ok=True)

# Expose the hidden motor state to Fusion rollback only in this test project.
motor = assets / "_Game/Scripts/UnityShared/CharacterMotor.cs"
source = motor.read_text()
changes = {
    "private float verticalSpeed;": """private float verticalSpeed;
        public float FallSpeed => verticalSpeed;
        public bool Grounded { get; private set; }

        public void Restore(Vector3 position, Stance posture, float fall, bool grounded)
        {
            if (body.transform.position != position || State.Posture != posture)
            {
                body.enabled = false;
                body.transform.position = position;
                if (State.Posture != posture) State.TogglePosture(posture, _ => true);
                Resize();
                body.enabled = true;
            }
            verticalSpeed = fall;
            Grounded = grounded;
        }""",
    "if (body.isGrounded &&": "if (Grounded &&",
    "body.Move(velocity * seconds);":
        "Grounded = (body.Move(velocity * seconds) & CollisionFlags.Below) != 0;",
}
for before, after in changes.items():
    if source.count(before) != 1:
        sys.exit("Unexpected NET-002 motor revision")
    source = source.replace(before, after)
motor.write_text(source)
lobby = assets / "_Game/Scripts/Client/LobbyView.cs"
source = lobby.read_text()
anchor = "if (!Debug.isDebugBuild)"
if source.count(anchor) != 1:
    sys.exit("Unexpected NET-002 lobby revision")
flag = "-" + task
lobby.write_text(source.replace(anchor, f"""if (!Debug.isDebugBuild ||
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "{flag}") >= 0)"""))
config = assets / "Photon/Fusion/Resources/NetworkProjectConfig.fusion"
settings = json.loads(config.read_text())
assemblies = settings["AssembliesToWeave"]
if "Net001.Probe" not in assemblies:
    sys.exit("Missing NET-001 weaver settings")
if "Net003.Probe" not in assemblies:
    assemblies.append("Net003.Probe")
    config.write_text(json.dumps(settings, indent=4) + "\n")
shutil.copytree(Path(__file__).parent / "Probe", assets / "Net003", dirs_exist_ok=True)
if task != "net003":
    name = fixtures[task]
    for folder, target in (("Probe", name), ("Tests", "Tests/" + name)):
        shutil.copytree(root / "tools" / location.lower() / folder, assets / "Net003" / target, dirs_exist_ok=True)
