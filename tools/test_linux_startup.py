#!/usr/bin/env python3
"""Exercise the packaged launcher with a disposable engine probe."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

LAUNCHER = Path(__file__).with_name("linux_startup") / "launch.sh"
PLAYER = r'''#!/usr/bin/env bash
printf '%s\n' "$*" >> "$TEST_ATTEMPTS"
case "$TEST_MODE" in
    healthy) printf OpenGLCore > "$MATREX_LINUX_STARTUP_READY"; exit 0 ;;
    after-scene) printf Vulkan > "$MATREX_LINUX_STARTUP_READY"; exit 7 ;;
    duplicate) echo 'Player is already running'; exit 0 ;;
    fallback)
        if [[ "$*" != *-force-glcore ]]; then exit 134; fi
        printf OpenGLCore > "$MATREX_LINUX_STARTUP_READY"
        ;;
    failure) exit 0 ;;
    explicit) [[ -z "${MATREX_LINUX_STARTUP_READY:-}" ]] && exit 5 ;;
esac
'''


class LinuxStartupTests(unittest.TestCase):
    def run_launcher(self, mode, *arguments, display=":9"):
        with tempfile.TemporaryDirectory(prefix="MATREX test ") as root:
            directory = Path(root)
            shutil.copyfile(LAUNCHER, directory / ".matrex-startup")
            engine = directory / "MATREX VR.player"
            engine.write_text(PLAYER)
            engine.chmod(0o755)
            attempts = directory / "attempts"
            environment = dict(os.environ, TEST_MODE=mode, TEST_ATTEMPTS=str(attempts), DISPLAY=display,
                               WAYLAND_DISPLAY="", TMPDIR=str(directory))
            result = subprocess.run(["bash", directory / ".matrex-startup", *arguments],
                                    env=environment, capture_output=True, text=True, timeout=5)
            self.assertEqual(list(directory.glob("matrex-startup.*")), [])
            return result.returncode, attempts.read_text().splitlines()

    def test_graphics_failure_retries_without_user_arguments(self):
        self.assertEqual(self.run_launcher("fallback"), (0, ["", "-force-glcore"]))

    def test_launch_or_shutdown_only_happens_once(self):
        self.assertEqual(self.run_launcher("healthy"), (0, [""]))
        self.assertEqual(self.run_launcher("after-scene"), (7, [""]))
        self.assertEqual(self.run_launcher("duplicate"), (0, [""]))

    def test_retry_finishes_with_an_error_if_all_attempts_fail(self):
        self.assertEqual(self.run_launcher("failure"), (1, ["", "-force-glcore", "-force-vulkan"]))

    def test_advanced_and_nongraphical_launches_keep_the_original_arguments(self):
        self.assertEqual(self.run_launcher("explicit", "-force-vulkan"), (5, ["-force-vulkan"]))
        self.assertEqual(self.run_launcher("explicit", display=""), (5, [""]))


if __name__ == "__main__":
    unittest.main()
