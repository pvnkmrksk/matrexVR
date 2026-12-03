# MATREX VR 0.4.10

This patch targets a Windows shutdown issue. The 0.4.9 player could open Setup and publish live telemetry, then leave a process running after the operator quit. The intended shutdown sequence stops the tracking listeners and telemetry publisher before releasing their shared NetMQ resources.

The native acceptance check launches the extracted Windows player with its default graphics and telemetry settings, captures Setup, receives two advancing VR1 telemetry samples and waits for a clean process exit. The published 0.4.9 archives passed the Linux startup and exit check and timed out at exit on Windows Server 2022 and 2025. The 0.4.10 Windows result is pending. [0.4.9 test results](https://github.com/pvnkmrksk/matrexVR/actions/runs/47012213170)
