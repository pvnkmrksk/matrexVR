#!/usr/bin/env bash
# The normal click target invokes this through the native launch executable.
set -u
folder=$(cd -- "$(dirname -- "$0")" && pwd -P) || exit 126
player="$folder/MATREX VR.player"
cd -- "$folder" || exit 126

# Use portable preference and replay-cache folders beside the player when writable
# unless the caller explicitly supplied XDG locations.
if [[ -z "${XDG_CONFIG_HOME:-}" ]] && mkdir -p -- "$folder/Preferences" 2>/dev/null && [[ -w "$folder/Preferences" ]]; then
    export XDG_CONFIG_HOME="$folder/Preferences"
fi
if [[ -z "${XDG_CACHE_HOME:-}" ]] && mkdir -p -- "$folder/Cache" 2>/dev/null && [[ -w "$folder/Cache" ]]; then
    export XDG_CACHE_HOME="$folder/Cache"
fi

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
reader=
cleanup() { rm -rf -- "$probe"; }
stop() {
    if [[ -n "$child" ]]; then
        kill -TERM "$child" 2>/dev/null || true
        wait "$child" 2>/dev/null || true
    fi
    if [[ -n "$reader" ]]; then
        wait "$reader" 2>/dev/null || true
    fi
    exit 143
}
trap cleanup EXIT
trap stop HUP INT TERM

# Unity tries its graphics preference first. Some drivers fail during its
# automatic probe or device creation. Force each bundled renderer at most once.
# Stream console output live instead of buffering multi-hour sessions in /tmp.
for renderer in '' -force-glcore -force-vulkan; do
    rm -f -- "$probe/pipe" "$probe/duplicate"
    if mkfifo "$probe/pipe" 2>/dev/null; then
        (
            while IFS= read -r line || [[ -n "$line" ]]; do
                printf '%s\n' "$line" >&2
                if [[ ! -f "$probe/ready" && ! -f "$probe/duplicate" && "$line" == *"Player is already running"* ]]; then
                    : > "$probe/duplicate"
                fi
            done < "$probe/pipe"
        ) &
        reader=$!
        exec 3>"$probe/pipe"
        MATREX_LINUX_STARTUP_READY="$probe/ready" "$player" "$@" ${renderer:+"$renderer"} >&3 2>&3 3>&- &
        child=$!
        exec 3>&-
        rc=0
        wait "$child" || rc=$?
        child=
        wait "$reader" 2>/dev/null || true
        reader=
    else
        MATREX_LINUX_STARTUP_READY="$probe/ready" "$player" "$@" ${renderer:+"$renderer"} &
        child=$!
        rc=0
        wait "$child" || rc=$?
        child=
    fi
    if [[ -f "$probe/ready" || -f "$probe/duplicate" ]]; then
        exit "$rc"
    fi
    if [[ "$renderer" != -force-vulkan ]]; then
        printf '%s\n' 'MATREX VR: player exited during startup. Trying another bundled renderer.' >&2
    fi
done
printf '%s\n' 'MATREX VR: startup failed with both bundled renderers. See the Unity Player.log.' >&2
if [[ "$rc" == 0 ]]; then exit 1; fi
exit "$rc"
