#!/usr/bin/env bash
set -euo pipefail

root="$RUNNER_TEMP/players"
package="$root/MATREX-VR-0.4.7-Linux"
launcher="$package/MATREX VR.x86_64"
mv "$launcher" "$package/MATREX VR.real"
cc -Os -Wall -Wextra -Werror -static -fno-pie -no-pie -s tools/linux_startup/launch.c -o "$launcher"
install -m 644 tools/linux_startup/launch.sh "$package/.matrex-startup"
install -m 755 tools/linux-startup-check/readiness-probe.sh "$package/MATREX VR.player"
[[ -x "$launcher" ]]
file "$launcher"
! ldd "$launcher" 2>&1 | grep -q '=>'
cd "$RUNNER_TEMP"
ulimit -c 0
pid=
cleanup() {
  if [[ -n "$pid" ]]; then kill "$pid" 2>/dev/null || true; fi
}
trap cleanup EXIT

begin() {
  local scenario=$1 ready=
  shift
  export XDG_CONFIG_HOME="$root/$scenario-prefs"
  export XDG_CACHE_HOME="$root/$scenario-cache"
  export TMPDIR="$root/$scenario-temp"
  mkdir -p "$XDG_CONFIG_HOME" "$XDG_CACHE_HOME" "$TMPDIR"
  env "$@" "$launcher" >"$root/$scenario.console" 2>&1 &
  pid=$!
  for _ in {1..100}; do
    if ! kill -0 "$pid" 2>/dev/null; then break; fi
    ready=$(find "$TMPDIR" -name ready -print -quit)
    if [[ -f "$ready" ]]; then
      printf '%s reached Setup with ' "$scenario"
      cat "$ready"
      echo
      return 0
    fi
    sleep .25
  done
  tail -40 "$root/$scenario.console"
  find "$XDG_CONFIG_HOME" -name Player.log -exec tail -40 '{}' ';'
  return 1
}

quit_setup() {
  local window=
  for _ in {1..20}; do
    window=$(xdotool search --onlyvisible --name '^MATREX VR$' | head -1 || true)
    if [[ -n "$window" ]]; then break; fi
    sleep .25
  done
  [[ -n "$window" ]]
  xdotool windowfocus "$window"
  xdotool key Escape
  for _ in {1..32}; do
    if ! kill -0 "$pid" 2>/dev/null; then break; fi
    sleep .25
  done
  if kill -0 "$pid" 2>/dev/null; then
    echo 'Setup did not exit after Escape'
    return 1
  fi
  wait "$pid"
  pid=
}

begin first-click
timeout 8 "$launcher" >"$root/duplicate.console" 2>&1
grep -Fq 'Player is already running' "$root/duplicate.console"
! grep -Fq 'Trying another' "$root/duplicate.console"
quit_setup
! grep -Fq 'Trying another' "$root/first-click.console"

# A loadable Vulkan driver that exits during its initial handshake. The exact
# Unity binary then has to reach the real setup using the alternate renderer.
cat > "$root/failing-driver.c" <<'DRIVER'
#include <unistd.h>
int vk_icdNegotiateLoaderICDInterfaceVersion(unsigned *version) {
    (void)version;
    _exit(86);
}
void *vk_icdGetInstanceProcAddr(void *instance, const char *name) {
    (void)instance;
    (void)name;
    _exit(86);
}
DRIVER
cc -fPIC -shared "$root/failing-driver.c" -o "$root/failing-driver.so"
printf '{"file_format_version":"1.0.0","ICD":{"library_path":"%s","api_version":"1.1.0"}}\n' "$root/failing-driver.so" > "$root/failing-driver.json"
begin automatic-recovery VK_DRIVER_FILES="$root/failing-driver.json" VK_ICD_FILENAMES="$root/failing-driver.json"
ready=$(find "$TMPDIR" -name ready -print -quit)
grep -Fx OpenGLCore "$ready"
grep -Fq 'Trying another bundled renderer' "$root/automatic-recovery.console"
quit_setup
grep -Fc 'Trying another bundled renderer' "$root/automatic-recovery.console"
[[ "$(grep -Fc 'Trying another bundled renderer' "$root/automatic-recovery.console")" = 1 ]]
# Unity's normal single-instance lock was created by these test launches.
rm -f -- "$package/unity.lock"
echo 'Normal launch, duplicate click, normal quit and one automatic renderer retry passed'
