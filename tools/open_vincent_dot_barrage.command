#!/bin/sh
set -eu
bundle=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
player=${MATREX_PLAYER:-"$bundle/../MATREX VR.app/Contents/MacOS/MATREX VR"}
if [ ! -x "$player" ]; then
    printf '%s\n' 'Set MATREX_PLAYER to the executable inside the MATREX build with the phased Choice replay fix.' >&2
    exit 1
fi
exec "$player" -screen-quality 'Very High' -NSAppSleepDisabled YES -configure \
    --config-dir "$bundle/config" --data-dir "$bundle/RunData" --control-dir "$bundle/Control"
