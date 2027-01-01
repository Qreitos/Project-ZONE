#!/usr/bin/env bash
# Run against a private, closed NET-001 project. Optionally override the controls checkout.
set -euo pipefail
umask 077
task=net003
location=NET-003/stability
prepare=Net003.PrepareScene.Install
sources=(tools/net-003/Probe/PrepareScene.cs)
if [[ ${1:-} == --pickup ]]; then
    shift
    task=net004
    location=NET-004
    prepare=Net004.PreparePickup.Install
    sources+=(tools/net-004/Probe/PreparePickup.cs)
elif [[ ${1:-} == --combat ]]; then
    shift
    task=net005
    location=NET-005
    prepare=Net005.PrepareCombat.Install
    sources+=(tools/net-005/Probe/PrepareCombat.cs)
elif [[ ${1:-} == --extraction ]]; then
    shift
    task=net006
    location=NET-006
    prepare=Net006.PrepareExtraction.Install
    sources+=(tools/net-006/Probe/PrepareExtraction.cs tools/net-006/Probe/ExtractionTrial.cs)
elif [[ ${1:-} == --profile ]]; then
    shift
    task=net007
    location=NET-007
    prepare=Net007.PrepareProfile.Install
    sources+=(tools/net-007/Probe/PrepareProfile.cs)
fi
source_project=$(realpath "${1:?Expected NET-001 Unity project}")
controls=$(realpath "${2:-$(dirname "$0")/../..}")
cd "$(dirname "$0")/../.."
out="$PWD/artifacts/$location/verified"
project="$out/isolated"
profile=Assets/Settings/BuildProfiles
editor="${UNITY_EDITOR:-$HOME/Unity/Hub/Editor/6000.7.1f1/Editor/Unity}"
test -x "$editor"
test -f "$source_project/Assets/Net001/Session.cs"
test -f "$controls/game/Assets/_Game/Scripts/UnityShared/CharacterMotor.cs"
test ! -e "$source_project/Temp/UnityLockfile"
mkdir -p "$out/Logs" "$out/TestResults"
run_zone_editor() {
    local name=$1
    shift
    echo "Unity $name"
    timeout 1000 "$editor" -batchmode -projectPath "$project" "$@" \
        -logFile "$out/Logs/$name.log" >"$out/Logs/$name.stdout" 2>&1
}

if [[ ! -e "$project" ]]; then
    cp -a --reflink=auto "$source_project" "$project"
fi
test ! -e "$project/Temp/UnityLockfile"
if [[ -f "$out/prepared" ]] && ! sha256sum "${sources[@]}" | cmp -s - "$out/prepared"; then
    echo "Scene inputs changed. Use a fresh isolated copy." >&2
    exit 2
fi
python3 -B tools/net-003/prepare.py "$controls" "$task"
if [[ ! -f "$out/prepared" ]]; then
    run_zone_editor scene -quit -nographics -activeBuildProfile "$profile/LinuxClientDevelopment.asset" \
        -executeMethod "$prepare"
    grep "^ZONE ${task^^} scene prepared" "$out/Logs/scene.log"
    sha256sum "${sources[@]}" >"$out/prepared"
fi
sha256sum --check "$out/prepared"
for mode in EditMode PlayMode; do
  xml="$out/TestResults/$mode-$task.xml"
  run_zone_editor "$mode-$task" -force-vulkan -activeBuildProfile "$profile/LinuxClientDevelopment.asset" -runTests -testPlatform "$mode" -testResults "$xml"
  python3 -B - "$xml" "$task" <<'PY'
import sys,xml.etree.ElementTree as ET
root=ET.parse(sys.argv[1]).getroot()
cases=root.findall('.//test-case')
print(sys.argv[1],root.get('result'),len(cases))
assert root.get('result')=='Passed' and int(root.get('passed'))==int(root.get('total'))==len(cases)>0 and all(case.get('result')=='Passed' for case in cases)
if 'PlayMode' in sys.argv[1]:
    assert any(c.get('fullname', '').startswith('Net003.Tests.') for c in cases)
    if sys.argv[2] in ('net004', 'net005', 'net006', 'net007'):
        namespace = sys.argv[2].capitalize() + '.Tests.'
        assert any(c.get('fullname', '').startswith(namespace) for c in cases)
PY
done
for target in LinuxClient LinuxServer; do
  run_zone_editor "$target-final" -quit -nographics -activeBuildProfile "$profile/${target}Development.asset" -executeMethod "Game.Editor.DevelopmentBuild.Build$target"
  grep '^ZONE result=Succeeded' "$out/Logs/$target-final.log"
  flags=(-batchmode -nographics)
  if [[ $target == LinuxClient ]]; then flags=(-screen-fullscreen 0 -screen-width 1280 -screen-height 720); fi
  log="$out/Logs/$target-smoke.log"
  dir="$out/artifacts/BOOT-004/Builds/$target"
  test -s "$dir/Zone_Data/Managed/Game.Domain.dll"
  test -s "$dir/Zone_Data/Managed/Net003.Probe.dll"
  if [[ $task != net003 ]]; then
      components=(PickupItem PickupProbe PickupTrial)
      if [[ $task == net005 ]]; then components=(CombatRange CombatProbe ShotTrial); fi
      if [[ $task == net006 ]]; then components=(ExtractionGate ExtractionProbe ExtractionTrial); fi
      if [[ $task == net007 ]]; then components=(ProfileMeter ProfileProbe ServerProfile); fi
      probe="$dir/Zone_Data/Managed/Net003.Probe.dll"
      grep -aqF "${components[0]}" "$probe"
      grep -aqF "${components[1]}" "$probe"
      if [[ $target == LinuxServer ]]; then
          grep -aqF "${components[2]}" "$probe"
      elif grep -aqF "${components[2]}" "$probe"; then
          echo "Unexpected server logic in client" >&2
          exit 2
      fi
  fi
  if [[ $target == LinuxServer ]]; then
      test ! -f "$dir/Zone_Data/Managed/Game.Client.dll"
  else
      test -s "$dir/Zone_Data/Managed/Game.Client.dll"
      test ! -f "$dir/Zone_Data/Managed/Game.Server.dll"
  fi
  timeout 110 "$dir/Zone.x86_64" -zoneSmoke "${flags[@]}" -logFile "$log" >"$log.stdout" 2>&1
  grep '^ZONE smoke=True' "$log"
  if grep -Eq 'Exception:|NullReferenceException|MissingReferenceException' "$log"; then exit 2; fi
done
