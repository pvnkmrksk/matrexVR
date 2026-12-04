#!/usr/bin/env bash
set -euo pipefail

root="$RUNNER_TEMP/players"
previous="$root/MATREX-VR-0.4.6-Linux"
current="$root/MATREX-VR-0.4.7-Linux"
player='MATREX VR.x86_64'
instance_config='MATREX VR_Data/boot.config'

cmp "$previous/$player" "$current/$player"
cmp "$previous/UnityPlayer.so" "$current/UnityPlayer.so"
echo 'Previous and current native Unity player bytes match'

profile() {
  export XDG_CONFIG_HOME="$root/$1-config"
  export XDG_CACHE_HOME="$root/$1-cache"
  mkdir -p "$XDG_CONFIG_HOME" "$XDG_CACHE_HOME"
}

show_log() {
  local p
  p=$(find "$XDG_CONFIG_HOME" -name Player.log -print -quit)
  if [[ -f "$p" ]]; then
    grep -Ei 'initialize engine|loading in singleinstance|already running|vulkan|opengl|error|exception|Controller|Setup|desktop|SIGSEGV|GLX' "$p" | head -65 || true
    echo 'Player.log tail:'
    tail -18 "$p"
  else
    echo 'No Player.log created'
  fi
}

probe() {
  local name=$1 folder=$2 rc=0
  shift 2
  echo "::group::$name"
  profile "$name"
  (cd "$folder" && timeout --kill-after=3 12 "$@" "./$player") > "$root/$name.console" 2>&1 || rc=$?
  echo "Exit $rc (124 means the player was still running after 12 seconds)"
  tail -12 "$root/$name.console"
  show_log
  echo '::endgroup::'
}

visible_launch() {
  local name=$1 folder=$2 entry=$3
  echo "::group::$name"
  profile "$name"
  (cd "$folder" && exec "./$entry") > "$root/$name.console" 2>&1 &
  local pid=$! window=''
  for i in {1..36}; do
    if ! kill -0 "$pid" 2>/dev/null; then break; fi
    window=$(xdotool search --onlyvisible --pid "$pid" 2>/dev/null | head -1 || true)
    if [[ -n "$window" ]]; then break; fi
    sleep .5
  done
  if [[ -n "$window" ]]; then
    echo "Visible window: $(xdotool getwindowname "$window")"
    sleep 3
  else
    echo 'No visible window'
  fi
  tail -6 "$root/$name.console"
  show_log
  if [[ "$entry" != "$player" ]]; then
    echo 'Portable player log:'
    find "$folder/Preferences" -name Player.log -exec tail -20 '{}' ';'
  fi
  kill "$pid" 2>/dev/null || true
  wait "$pid" 2>/dev/null || true
  echo '::endgroup::'
  [[ -n "$window" ]]
}

visible_launch previous-direct "$previous" "$player"
visible_launch current-direct "$current" "$player"
visible_launch current-packaged-launcher "$current" 'Open MATREX VR.sh'
mv "$current/$player" "$current/MATREX VR.player"
(cd "$current" && timeout --kill-after=2 10 './MATREX VR.player') > "$root/renamed.console" 2>&1 || renamed_rc=$?
echo "Renamed engine exit ${renamed_rc:-0}"
tail -10 "$root/renamed.console"
find "$current/Preferences" -name Player.log -exec tail -12 '{}' ';'
mv "$current/MATREX VR.player" "$current/$player"
probe current-no-display "$current" env -u DISPLAY -u WAYLAND_DISPLAY
probe current-file-trace "$current" strace -f -e trace=%file,flock,fcntl,bind,connect -o "$root/file.trace"
echo '::group::Startup lock and platform clues'
grep -Ei 'unity.lock|F_SETLK|/.X11-unix|wayland|Player.log' "$root/file.trace" | head -80 || true
echo '::endgroup::'

echo '::group::Existing instance acknowledgement'
profile duplicate
(cd "$current" && exec "./$player") > "$root/owner.console" 2>&1 &
owner=$!
trap 'kill "$owner" 2>/dev/null || true' EXIT
for i in {1..20}; do
  if ! kill -0 "$owner" 2>/dev/null || xdotool search --onlyvisible --pid "$owner" >/dev/null 2>&1; then break; fi
  sleep .5
done
if kill -0 "$owner" 2>/dev/null; then
  rc=0
  (cd "$current" && timeout --kill-after=2 5 "./$player") > "$root/duplicate.console" 2>&1 || rc=$?
  echo "Second launch exit $rc"
  tail -8 "$root/duplicate.console"
  show_log
else
  echo 'No first instance remained alive'
  tail -8 "$root/owner.console"
  show_log
fi
kill "$owner" 2>/dev/null || true
wait "$owner" 2>/dev/null || true
trap - EXIT
echo '::endgroup::'

sed -i '/^single-instance=/d' "$current/$instance_config"
probe current-without-unity-single-instance "$current"
