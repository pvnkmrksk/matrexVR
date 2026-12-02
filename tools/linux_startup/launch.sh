#!/usr/bin/env bash
# The normal click target invokes this through the native launch executable.
set -u
folder=$(cd -- "$(dirname -- "$0")" && pwd -P) || exit 126
player="$folder/MATREX VR.player"

# Explicit diagnostic and headless launches keep Unity's original arguments.
for arg in "$@"; do
    case "$arg" in
        -force-*|-batchmode|-nographics|-logFile) exec "$player" "$@" ;;
    esac
done
if [[ -z "${DISPLAY:-}${WAYLAND_DISPLAY:-}" ]]; then
    exec "$player" "$@"
fi

probe=$(mktemp -d "${TMPDIR:-/tmp}/matrex-startup.XXXXXXXX") || exec "$player" "$@"
child=
cleanup() { rm -rf -- "$probe"; }
stop() {
    if [[ -n "$child" ]]; then
        kill -TERM "$child" 2>/dev/null || true
        wait "$child" 2>/dev/null || true
    fi
    exit 143
}
trap cleanup EXIT
trap stop HUP INT TERM

# Unity tries its graphics preference first. Some drivers fail during its
# automatic probe or device creation. Force each bundled renderer at most once.
# Only retry if the first scene never loaded. An experiment runs at most once.
for renderer in '' -force-glcore -force-vulkan; do
    MATREX_LINUX_STARTUP_READY="$probe/ready" "$player" "$@" ${renderer:+"$renderer"} >"$probe/console" 2>&1 &
    child=$!
    rc=0
    wait "$child" || rc=$?
    child=
    cat "$probe/console" >&2
    if [[ -f "$probe/ready" ]] || grep -Fq 'Player is already running' "$probe/console"; then
        exit "$rc"
    fi
    if [[ "$renderer" != -force-vulkan ]]; then
        printf '%s\n' 'MATREX VR: player exited during startup. Trying another bundled renderer.' >&2
    fi
done
printf '%s\n' 'MATREX VR: startup failed with both bundled renderers. See the Unity Player.log.' >&2
if [[ "$rc" == 0 ]]; then exit 1; fi
exit "$rc"
