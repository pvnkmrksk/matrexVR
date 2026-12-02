#!/usr/bin/env bash
# Test-only bridge for the published 0.4.7 engine, which predates the ready marker.
# Report ready only after the actual player configures its desktop window.
set -u
real="$(dirname -- "$0")/MATREX VR.real"
if [[ -z "${MATREX_LINUX_STARTUP_READY:-}" ]]; then exec "$real" "$@"; fi
log="${MATREX_LINUX_STARTUP_READY%/*}/engine.log"
"$real" "$@" -logFile "$log" &
pid=$!
trap 'kill -TERM "$pid" 2>/dev/null || true' TERM INT HUP
until ! kill -0 "$pid" 2>/dev/null; do
    if grep -Fq '[DesktopDisplay] Native fullscreen' "$log" 2>/dev/null; then
        if grep -Fq 'OPENGL LOG: Creating OpenGL' "$log"; then
            printf OpenGLCore > "$MATREX_LINUX_STARTUP_READY"
        else
            printf Vulkan > "$MATREX_LINUX_STARTUP_READY"
        fi
        break
    fi
    sleep .1
done
wait "$pid"
