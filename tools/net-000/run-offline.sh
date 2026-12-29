#!/usr/bin/env bash
# Only the disposable project gets the SDKs and probe. No Photon room or microphone.
set -euo pipefail
umask 077
root=$(git rev-parse --show-toplevel)
sdk=$(realpath "${1:?Pass the path to the Fusion 2.1.4 build 2500 unitypackage}")
editor="${UNITY_EDITOR:-$HOME/Unity/Hub/Editor/6000.7.1f1/Editor/Unity}"
shift
targets=(LinuxClient LinuxServer WindowsClient)
compatibility=0
import_only=0
session=0
for option in "$@"; do
  case "$option" in
    --import-only)
      if (( $# != 1 )); then
        echo "--import-only takes no other options" >&2
        exit 1
      fi
      import_only=1 ;;
    --net-001) session=1 ;;
    --tests-only) targets=() ;;
    --unity-67-compat) compatibility=1 ;;
    *) echo "Unknown option" >&2; exit 1 ;;
  esac
done
if (( session && !compatibility )); then
  echo "--net-001 requires the isolated --unity-67-compat setup" >&2
  exit 1
fi
test -x "$editor"
test -f "$sdk"
if (( compatibility || import_only )); then
  if ! version=$(timeout 15 "$editor" -version) || [[ $version != 6000.7.1f1 ]]; then
    echo "This check requires Unity 6000.7.1f1" >&2
    exit 1
  fi
fi
cd "$root"
mkdir -p artifacts/NET-000
out=$(mktemp -d "$root/artifacts/NET-000/run.XXXXXXXX")
echo "NET-000 output $out"
cp -- "$sdk" "$out/Fusion-Original.unitypackage"
sdk="$out/Fusion-Original.unitypackage"
test "$(sha256sum < "$sdk" | cut -d' ' -f1)" = fa390a5b1e976d926906bff4c03077dd1fdbb9ba69d6fe9d8333a2b2211174eb
git archive a7f9d6c2129e7e0f395fb65f9d1030b9f9b71824 -- game | tar -xf - -C "$out"
project="$out/game"
mkdir "$out/Logs" "$out/TestResults"
unset PHOTON_FUSION_APP_ID PHOTON_VOICE_APP_ID NET000_ROOM
unset NET001_ROOM NET001_TICKET NET001_TICKET_A NET001_TICKET_B
logs=()

check_logs() {
  local issues=0 log stdout pattern
  for log in "$@"; do
    stdout="${log%.log}.stdout"
    if [[ ! -s "$log" || ! -r "$log" || ! -f "$stdout" || ! -r "$stdout" ]]; then
      echo "Missing or unreadable logs for $log" >&2
      exit 1
    fi
    pattern='has not been weaved|LayerCollisionMatrixGUI2D.Draw|Exception:'
    pattern+='|Asset file already exists at|Failed to load a newly created asset|^Aborting batchmode'
    pattern+='|No script asset for '
    if grep -F 'Error: write EPIPE' "$log" "$stdout" >/dev/null; then
      if grep -F 'Error: write EPIPE' "$stdout" >/dev/null ||
          ! awk '/Shut down UDS service system complete/ {stopped=1}
                 /Error: write EPIPE/ && !stopped {exit 1}' "$log"; then
        echo "EPIPE outside confirmed shutdown in $log or $stdout" >&2
        issues=2
      else
        echo "UPM EPIPE after UDS shutdown in $log" >&2
      fi
    fi
    if grep -E "$pattern" "$log" "$stdout" >/dev/null; then
      echo "Review SDK or runtime errors in $log and $stdout" >&2
      issues=2
    else
      test "$?" -eq 1
    fi
  done
  return "$issues"
}

run_editor() {
  local name=$1
  shift
  echo "Unity $name"
  logs+=("$out/Logs/$name.log")
  timeout 900 "$editor" -batchmode -projectPath "$project" "$@" \
    -logFile "$out/Logs/$name.log" >"$out/Logs/$name.stdout" 2>&1
}

if (( compatibility )); then
  grep -Fxq 'm_EditorVersion: 6000.7.1f1' "$project/ProjectSettings/ProjectVersion.txt"
  python3 tools/net-000/prepare_editor.py "$sdk" "$out/Fusion-Editor-Local.unitypackage"
  sdk="$out/Fusion-Editor-Local.unitypackage"
  echo "NET-000 local editor compatibility mode"
  # The Fusion weaver runs before the first Editor asset callback. Supply
  # its settings with the original Resources folder GUID before compilation.
  python3 - "$sdk" "$project" <<'CONFIG'
import json
from pathlib import Path
import sys
import tarfile

folder = Path("Assets/Photon/Fusion/Resources")
resources = Path(sys.argv[2]) / folder
with tarfile.open(sys.argv[1]) as archive:
    dirs = [m.name for m in archive if m.name.endswith("/pathname")
            and archive.extractfile(m).read() == folder.as_posix().encode()]
    if len(dirs) != 1:
        sys.exit("Missing or duplicate Fusion Resources folder")
    meta = archive.extractfile(dirs[0].removesuffix("pathname") + "asset.meta").read()
resources.mkdir(parents=True)
resources.with_suffix(".meta").write_bytes(meta)
settings = {
    "Version": 1, "TypeId": "NetworkProjectConfig",
    "AssembliesToWeave": ["Assembly-CSharp", "Assembly-CSharp-firstpass", "PhotonVoice.Fusion"],
    "UseSerializableDictionary": True, "NullChecksForNetworkedProperties": True,
}
(resources / "NetworkProjectConfig.fusion").write_text(json.dumps(settings, indent=4) + "\n")
CONFIG
fi
run_editor import-fusion -nographics -quit -importPackage "$sdk"
if (( import_only )); then
  # The Editor may exit successfully even if SDK initialization threw exceptions.
  check_logs "${logs[@]}"
  grep -Eq '^Unity Editor version: +6000\.7\.1f1 ' "$out/Logs/import-fusion.log"
  grep -Fq 'Batchmode quit successfully invoked' "$out/Logs/import-fusion.log"
elif (( compatibility )); then
  grep -Eq '^Unity Editor version: +6000\.7\.1f1 ' "$out/Logs/import-fusion.log"
  grep -Fq 'ZONE NET000 Fusion settings checked after import' "$out/Logs/import-fusion.log"
fi
test -s "$project/Assets/Photon/Fusion/Resources/PhotonAppSettings.asset"
test -s "$project/Assets/Photon/Fusion/Assemblies/Fusion.Runtime.dll"
python3 - "$project" "$import_only" "$session" <<'PY'
import json
from pathlib import Path
import sys


def reject_constant(value):
    sys.exit(f"Non-standard JSON constant: {value}")


project = Path(sys.argv[1])
config = project / "Assets/Photon/Fusion/Resources/NetworkProjectConfig.fusion"
settings = json.loads(config.read_text(encoding="utf-8-sig"), parse_constant=reject_constant)
if not isinstance(settings, dict) or settings.get("TypeId") != "NetworkProjectConfig":
    sys.exit("Unexpected Fusion configuration type")
assemblies = settings.get("AssembliesToWeave")
if not isinstance(assemblies, list) or not assemblies or not all(
        isinstance(name, str) and name.strip() for name in assemblies):
    sys.exit("Invalid Fusion AssembliesToWeave")
if sys.argv[2] == "1":
    sys.exit(0)

# Configure the weaver before Unity compiles Voice for the first time.
required = ["PhotonVoice.Fusion"]
if sys.argv[3] == "1":
    required.append("Net001.Probe")
if any(name not in assemblies for name in required):
    assemblies.extend(name for name in required if name not in assemblies)
    config.write_text(json.dumps(settings, indent=4) + "\n")

path = project / "Packages/manifest.json"
manifest = json.loads(path.read_text())
manifest["dependencies"]["com.photonengine.voice-fusion"] = (
    "https://github.com/Photon-Server/Photon-UPM.git#1b93daae7984009cedc51f761a198d145fcf44ad")
path.write_text(json.dumps(manifest, indent=2) + "\n")
PY
if (( import_only )); then
  echo "Original Fusion import passed. Voice, tests and builds were not run."
  exit 0
fi

profiles=Assets/Settings/BuildProfiles
for mode in EditMode PlayMode; do
  if [[ $mode == PlayMode ]]; then
    cp -R tools/net-000/Probe "$project/Assets/Net000"
    if (( session )); then
      cp -R tools/net-001/Probe "$project/Assets/Net001"
      run_editor prepare-session -quit -nographics -activeBuildProfile "$profiles/LinuxClientDevelopment.asset" \
        -executeMethod Net001.PrepareScene.Install
      grep -q '^ZONE NET001 scene prepared' "$out/Logs/prepare-session.log"
    fi
  fi
  xml="$out/TestResults/$mode.xml"
  run_editor "$mode" -force-vulkan -activeBuildProfile "$profiles/LinuxClientDevelopment.asset" \
    -runTests -testPlatform "$mode" -testResults "$xml"
  python3 - "$mode" "$xml" "$session" <<'PY'
import sys
import xml.etree.ElementTree as ET

mode, path, session = sys.argv[1:]
root = ET.parse(path).getroot()
cases = root.findall(".//test-case")
print(mode, len(cases), root.get("result"))
if (not cases or root.get("result") != "Passed" or int(root.get("total")) != len(cases)
        or any(case.get("result") != "Passed" for case in cases)):
    sys.exit("Incomplete Unity test run")
if mode == "EditMode":
    required = {
        "Game.Tests.EditMode.ApplicationStartupTests": [
            "StartupLoadsRequestedScene", "StartupRejectsMissingDependencies"],
        "Game.Tests.EditMode.FoundationConfigurationTests": [
            "ProfilesRenderingAndSerializationAreValid", "QualityLevelsUseAssignedForwardPipelines",
            "ReferencesAreAcyclicAndRolesAreIsolated", "RuntimeReferencesAndRoleConstraintsAreValid",
            *[f'ProfileHasExpectedTargetScenesDefinesAndQuality("{name}Development")'
              for name in ("LinuxClient", "WindowsClient", "LinuxServer")]],
    }
else:
    required = {
        "Game.Tests.PlayMode.SceneSmokeTests": [
            "ReloadKeepsOriginalClientAndPresentation", "LoaderRejectsConcurrentTransition",
            "ClientLoadsLobbyAndOpensSharedCity"],
        "Net000.Tests.EditorImportTests": [
            "FusionSettingsAreImportedAndLayerMatrixIsBound", "VoiceIntegrationAndNetworkObjectWereWeaved"],
        "Net000.Tests.InspectorTests": [
            "FusionMenusSelectImportedSettings", "FusionMatrixDrawerTogglesAndRestoresPair",
            "FusionUnityInternalMatrixDrawCompletesRepaint"],
        "Net000.Tests.FusionTests": [
            "MapIdentityDoesNotDependOnBuildIndex", "SinglePlayerRunnerActuallyAdvancesAtConfiguredRate",
            "SyntheticAdmissionRejectsWrongBindingsAndExpiry", "SyntheticConcurrentAttemptsAndReconnectKeepOneLoadout"],
        "Net000.Tests.VoiceRoutingTests": [
            "CodecRoundTripsTwoSecondsOfSyntheticAudio", "LocalBoundaryUsesThreeDimensionsAndNoRadio",
            "LocalWinsOverlapAndRadioRechecksRangeAndFrequency", "DisablingEitherRadioPreservesLocalSpeech",
            "NoiseEventNeedsNoListener", "ClientTargetsCannotOverrideExpeditionOrLifeState",
            "OldStreamLosesBothDirectionsAfterReconnect", "ReleasingEitherPttStopsNewFrames",
            "AuthorizationCannotReleaseEarlierUnauthorizedFrames",
            "DelayedFrameRequiresOriginalAndCurrentListenerAuthorization"],
    }
    if session == "1":
        required["Net001.Tests.SessionTests"] = [
            "FindsInactiveSceneCounterBeforeClientSpawn",
            "ServerUsesPathAndPrivateRoom", "ClientCanOnlyJoinAndCarriesOneTicket",
            "FusionCallbackRefusesInvalidAndReplayedRequests",
            "LiveStartRequiresConfiguration", "SingleDoesNotReadCredentialsAndCounterIsWeaved",
            "RefusesInvalidExpiredAndReplayedTickets", "ConcurrentAdmissionConsumesEachTicketOnce"]
missing = {f"{cls}.{name}" for cls, names in required.items() for name in names}
missing.difference_update(case.get("fullname") for case in cases)
if missing:
    sys.exit(f"Missing {mode} tests: {sorted(missing)}")
PY
done

for target in "${targets[@]}"; do
  if (( session )) && [[ $target == WindowsClient ]]; then
    run_editor "$target-profile" -quit -nographics -activeBuildProfile "$profiles/${target}Development.asset"
    run_editor "$target-binding" -quit -nographics -activeBuildProfile "$profiles/${target}Development.asset" \
      -executeMethod Net001.PrepareScene.ValidateBinding
    grep -q '^ZONE NET001 scene binding verified' "$out/Logs/$target-binding.log"
  fi
  run_editor "$target" -quit -nographics -activeBuildProfile "$profiles/${target}Development.asset" \
    -executeMethod "Game.Editor.DevelopmentBuild.Build$target"
  grep '^ZONE result=Succeeded' "$out/Logs/$target.log"
  if (( session )); then
    python3 -B tools/net-001/check_build.py "$out/artifacts/BOOT-004/Builds/$target" "$out/Logs/$target.log"
  fi
  if [[ $target == WindowsClient ]]; then continue; fi
  flags=(-batchmode -nographics)
  if [[ $target == LinuxClient ]]; then flags=(-screen-fullscreen 0 -screen-width 1280 -screen-height 720); fi
  log="$out/Logs/$target-runtime.log"
  logs+=("$log")
  timeout 155 "$out/artifacts/BOOT-004/Builds/$target/Zone.x86_64" -net000 "${flags[@]}" \
    -logFile "$log" >"$out/Logs/$target-runtime.stdout" 2>&1
  grep '^ZONE NET000' "$log"
  grep -q '^ZONE NET000 passed' "$log"
  if (( session )); then
    log="$out/Logs/$target-session.log"
    logs+=("$log")
    timeout 155 "$out/artifacts/BOOT-004/Builds/$target/Zone.x86_64" -net001-offline "${flags[@]}" \
      -logFile "$log" >"$out/Logs/$target-session.stdout" 2>&1
    grep '^ZONE NET001' "$log"
    grep -q '^ZONE NET001 counterSpawned=Single' "$log"
    grep -q '^ZONE NET001 passed=Single' "$log"
  fi
done

check_logs "${logs[@]}"
