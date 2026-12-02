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
    rg -i 'initialize engine|loading in singleinstance|already running|vulkan|opengl|error|exception|Controller|Setup|desktop|SIGSEGV|GLX' "$p" | head -65 || true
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

probe previous-direct "$previous"
probe current-direct "$current"
probe current-no-display "$current" env -u DISPLAY -u WAYLAND_DISPLAY
probe current-file-trace "$current" strace -f -e trace=%file,flock,fcntl,bind,connect -o "$root/file.trace"
echo '::group::Startup lock and platform clues'
rg -i '/tmp/|lock|/.X11-unix|wayland|Player.log' "$root/file.trace" | rg -v 'clone|F_GETFL' | head -70 || true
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
