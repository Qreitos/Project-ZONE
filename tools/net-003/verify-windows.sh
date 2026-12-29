#!/usr/bin/env bash
# Build the Windows client against a separate copy of the tested Fedora scene.
set -euo pipefail
umask 077
cd "$(dirname "$0")/../.."
source_dir="$PWD/artifacts/NET-003/stability/verified/isolated"
out="$PWD/artifacts/NET-003/stability/windows"
project="$out/isolated"
editor="${UNITY_EDITOR:-$HOME/Unity/Hub/Editor/6000.7.1f1/Editor/Unity}"
test -x "$editor"
test -f "$source_dir/Assets/Net003/MotorAvatar.cs"
test ! -e "$source_dir/Temp/UnityLockfile"
test ! -e "$project/Temp/UnityLockfile"
sha256sum --check artifacts/NET-003/stability/verified/prepared
mkdir -p "$out/Logs" "$out/TestResults"
run_editor() {
    local name=$1
    shift
    echo "Unity $name"
    timeout 1000 "$editor" -batchmode -quit -nographics -projectPath "$project" \
        -activeBuildProfile Assets/Settings/BuildProfiles/WindowsClientDevelopment.asset "$@" \
        -logFile "$out/Logs/$name.log" >"$out/Logs/$name.stdout" 2>&1
}
if [[ ! -e "$project" ]]; then
    cp -a --reflink=auto "$source_dir" "$project"
    run_editor profile
fi
cmp "$source_dir/Assets/_Game/Scenes/Expedition_City.unity" "$project/Assets/_Game/Scenes/Expedition_City.unity"
for file in tools/net-003/Probe/*.cs; do
    cmp "$file" "$project/Assets/Net003/${file##*/}"
    cmp "$file" "$source_dir/Assets/Net003/${file##*/}"
done
cp tools/net-003/Windows/CheckBindings.cs "$project/Assets/Net003/"
run_editor bindings -executeMethod Net003.CheckBindings.ValidateBinding
grep '^ZONE NET003 both avatars verified' "$out/Logs/bindings.log"
run_editor WindowsClient -executeMethod Game.Editor.DevelopmentBuild.BuildWindowsClient
grep '^ZONE result=Succeeded' "$out/Logs/WindowsClient.log"
if grep -F 'missing or no valid script' "$out/Logs/WindowsClient.log"; then exit 2; fi
echo "Run python3 -B tools/net-003/Windows/package.py to check and package this build."
