"""Build a portable release using Python 3.10+ and the standard library."""

import hashlib
import re
import sys
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parents[1]
FILES = (
    "src/README.txt",
    "src/Setup.vbs",
    "src/app/Setup.cmd",
    "src/app/setup/Setup.xaml",
    "src/app/setup/ReplaySetup.cs",
    "src/app/config.lua",
    "src/replay-notify.lua",
    "src/app/runtime/replay-toast.vbs",
    "src/app/runtime/replay-worker.ps1",
    "src/app/runtime/ReplayOverlay.cs",
    "src/app/assets/TaskCompletedSound.wav",
    "licenses/NOTICE.txt",
    "licenses/ShareX-GPL-3.0.txt",
    "LICENSE",
    "VERSION",
)


def build(output: Path) -> str:
    version = (ROOT / "VERSION").read_text(encoding="ascii").strip()
    if not re.fullmatch(r"(?:0|[1-9]\d*)(?:\.(?:0|[1-9]\d*)){2}", version):
        raise ValueError("VERSION must contain MAJOR.MINOR.PATCH")
    output.mkdir(parents=True, exist_ok=True)
    archive = output / "OBS-Replay-Helper.zip"
    payload = {}
    for name in FILES:
        path = ROOT / name
        if path.resolve() != path or not path.is_file():
            raise ValueError(f"Missing file or unexpected link: {name}")
        data = path.read_bytes()
        if name.endswith(".wav"):
            if hashlib.sha256(data).hexdigest() != (
                "e1586f8e5f93bd62c56dc4b0615cb3a344be2c68ab03dc9246ae827dea2ead9a"
            ):
                raise ValueError("Sound changed; check attribution and update the digest")
        elif name.startswith("src/"):
            text = data.decode("utf-8")
            if re.search(r"(?i)\b[a-z]:[\\/]", text):
                raise ValueError(f"Absolute path in {name}")
            data = text.replace("\r\n", "\n").replace("\n", "\r\n").encode()
        elif not name.startswith("licenses/ShareX-"):
            data = data.replace(b"\r\n", b"\n")
        relative = name[4:] if name.startswith("src/") else "app/" + name
        payload["OBS Replay Helper/" + relative] = data

    with ZipFile(archive, "x") as package:
        for name, data in payload.items():
            entry = ZipInfo(name)
            entry.create_system = 0
            package.writestr(entry, data, compress_type=ZIP_DEFLATED)
    with ZipFile(archive) as package:
        if package.namelist() != list(payload) or any(
            package.read(name) != data for name, data in payload.items()
        ):
            raise ValueError("ZIP verification failed")

    digest = hashlib.sha256(archive.read_bytes()).hexdigest()
    notes = f"""Download **OBS-Replay-Helper.zip** under Assets and extract the entire folder.

1. Run **Setup.vbs** to prepare a new replay profile, or configure Replay Buffer in OBS.
2. In OBS, open **Tools > Scripts**, click **+**, and select `replay-notify.lua`.
3. Click **Start Replay Buffer** before playing.

[Setup and configuration](https://github.com/masterus808/obs-replay-helper/tree/v{version}#setup)

**ZIP SHA-256**: `{digest}`
"""
    (output / "notes.md").write_text(notes, encoding="utf-8")
    return f"v{version}"


if __name__ == "__main__":
    print(build(Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "dist"))
