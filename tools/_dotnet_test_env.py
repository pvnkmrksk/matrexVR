"""Shared .NET SDK and Newtonsoft.Json.dll discovery across MATREX git worktrees."""
from pathlib import Path
import shutil
import subprocess


def find_dotnet():
    dotnet = shutil.which("dotnet")
    if dotnet:
        return dotnet
    fallback = Path("/usr/local/share/dotnet/dotnet")
    return str(fallback) if fallback.is_file() else None


def find_newtonsoft(repo: Path):
    candidates = [repo / "Library/PackageCache"]
    try:
        common = Path(
            subprocess.check_output(
                ["git", "-C", str(repo), "rev-parse", "--path-format=absolute", "--git-common-dir"],
                text=True,
                stderr=subprocess.DEVNULL,
            ).strip()
        ).parent
        candidates.append(common / "Library/PackageCache")
    except Exception:
        pass
    for cache in candidates:
        if cache.is_dir():
            dll = next(iter(cache.glob("com.unity.nuget.newtonsoft-json@*/Runtime/Newtonsoft.Json.dll")), None)
            if dll and dll.is_file():
                return dll
    return None
