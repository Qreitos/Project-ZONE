#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
fail() { echo "$1" >&2; exit 1; }

[[ -z ${CI:-} && $EUID != 0 ]] || fail "Local rootless verification only"
jdk=${JAVA_HOME:-$(dirname "$(dirname "$(readlink -f "$(command -v javac)")")")}
[[ $("$jdk/bin/javac" -version) == "javac 25."* ]] || fail "Expected JDK 25"
"$jdk/bin/java" -version 2>&1 | grep -Eq 'version "25[.]' || fail "Expected Java 25"
unset CONTAINER_HOST CONTAINER_CONNECTION
exec python3 -I scripts/verify_podman.py "$jdk" "$@"
