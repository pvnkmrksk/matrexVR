#!/usr/bin/env bash
set -eu

folder=$(cd -- "$(dirname -- "$0")" && pwd -P)
if [ "${1:-}" = "--show-paths" ]; then
    printf 'Player: %s\nConfig: %s\nRunData: %s\nCache: %s\nPreferences: %s\n' \
        "$folder/MATREX VR.x86_64" "$folder/Config" "$folder/RunData" "$folder/Cache" "$folder/Preferences"
    exit 0
fi

cd -- "$folder"
# Use the portable preference/cache folders when the extracted build is writable.
# The runtime resolves Config and RunData and honors any explicit CLI overrides.
if mkdir -p -- "$folder/Preferences" "$folder/Cache" 2>/dev/null && [ -w "$folder/Preferences" ] && [ -w "$folder/Cache" ]; then
    export XDG_CONFIG_HOME="$folder/Preferences"
    export XDG_CACHE_HOME="$folder/Cache"
fi
exec "$folder/MATREX VR.x86_64" "$@" -configure
