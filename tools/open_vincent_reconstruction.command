#!/bin/sh
set -eu
bundle=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
player=${MATREX_PLAYER:-"$bundle/../swarm-barrage-preview/player-compact/MATREX VR.app/Contents/MacOS/MATREX VR"}
if [ ! -x "$player" ]; then
    printf '%s\n' 'Set MATREX_PLAYER to the executable inside a MATREX build with focal-relative Choice fields.' >&2
    exit 1
fi
exec "$player" -screen-quality 'Very High' -NSAppSleepDisabled YES -configure \
    --config-dir "$bundle/config" --data-dir "$bundle/RunData" --control-dir "$bundle/Control"
