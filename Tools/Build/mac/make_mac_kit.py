"""Builds the Mac kit for one edition: everything needed to notarize the Mac build and upload Windows + macOS to
Steam from a Mac (run-on-mac.sh, notarize-mac.sh, the entitlements, both builds and their edition.json markers).
  --edition full  Builds/LegitEnough + Builds/LegitEnoughMac          -> Builds/LegitEnough-Full-MacKit-<version>.zip
  --edition demo  Builds/LegitEnoughDemo + Builds/LegitEnoughDemoMac  -> Builds/LegitEnough-Demo-MacKit-<version>.zip

Both editions build identical files, so each build folder must carry the edition.json its build script wrote (next to
the .exe or the .app). The kit refuses builds whose markers don't name this edition and platform, disagree on the
version, or don't match the app's own version. It also runs Tools/Build/verify-edition.ps1 on both folders, which
reads the built game assembly itself; that needs Windows PowerShell and the Unity editor's Cecil, so it happens here,
and run-on-mac.sh checks only the markers again on the Mac.
The zip entries carry Unix permissions (scripts and Mach-O binaries 755), so they stay executable when the
zip is opened on the Mac, and entry names use forward slashes, which macOS needs.
Usage:  python Tools/Build/mac/make_mac_kit.py --edition full|demo [--builds <folder holding the build folders>]
"""
import argparse
import json
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
BUILDS = ROOT / "Builds"
VERIFY = ROOT / "Tools" / "Build" / "verify-edition.ps1"
EDITIONS = {
    "full": dict(name="Legit Enough", app=5394180, win="LegitEnough", mac="LegitEnoughMac", kit="Full",
                 branch='your password-protected beta branch ("default" only at release)'),
    "demo": dict(name="Legit Enough Demo", app=5493490, win="LegitEnoughDemo", mac="LegitEnoughDemoMac", kit="Demo",
                 branch='"default"'),
}
MACHO = {b"\xca\xfe\xba\xbe", b"\xcf\xfa\xed\xfe", b"\xce\xfa\xed\xfe", b"\xfe\xed\xfa\xcf", b"\xfe\xed\xfa\xce"}
SKIP_WIN = re.compile(r"\.pdb$|_BurstDebugInformation_DoNotShip|_BackUpThisFolder_ButDontShipItWithYourGame|(^|/)steam_appid\.txt$")


def add(z, src, name, mode, data=None):
    info = zipfile.ZipInfo.from_file(src, name)
    info.create_system = 3  # Unix, so external_attr is read as permissions
    info.external_attr = (0o100000 | mode) << 16
    info.compress_type = zipfile.ZIP_DEFLATED
    data = src.read_bytes() if data is None else data
    if name.endswith(".sh"):
        data = data.replace(b"\r\n", b"\n")
    z.writestr(info, data)


def add_tree(z, folder, prefix, skip=None):
    machos = 0
    for f in sorted(folder.rglob("*")):
        rel = f.relative_to(folder).as_posix()
        if not f.is_file() or (skip and skip.search(rel)):
            continue
        with f.open("rb") as h:
            macho = h.read(4) in MACHO
        machos += macho
        add(z, f, f"{prefix}/{rel}", 0o755 if macho else 0o644)
    return machos


def marker(folder, edition, platform):
    """The folder's edition.json, refused unless it names this edition, its app and the platform."""
    path = folder / "edition.json"
    if not path.exists():
        sys.exit(f"No edition.json in {folder}, so nothing proves which edition it is. Rebuild it with the current build scripts.")
    m = json.loads(path.read_text(encoding="utf-8-sig"))
    want = (edition, str(EDITIONS[edition]["app"]), platform)
    have = (m.get("edition"), str(m.get("appId")), m.get("platform"))
    if have != want:
        sys.exit(f"{path} says edition {have[0]!r}, app {have[1]}, platform {have[2]!r}, but this kit is {want[0]!r}, app {want[1]}, {want[2]!r}.")
    return m


def verify(folder, edition):
    """verify-edition.ps1 reads the built game assembly itself, so a hand-edited marker can't pass."""
    ps = shutil.which("powershell")
    if not ps or not VERIFY.exists():
        sys.exit(f"Can't run {VERIFY.name} (it needs Windows PowerShell), so the builds can't be verified. Make the kit on the Windows PC.")
    code = subprocess.run([ps, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(VERIFY), "-Path", str(folder), "-Expect", edition]).returncode
    if code != 0:
        sys.exit(f"{VERIFY.name} refused {folder} (exit {code}). No kit was made.")


def main():
    ap = argparse.ArgumentParser(description="Build the Mac kit for one edition.")
    ap.add_argument("--edition", required=True, choices=sorted(EDITIONS))
    ap.add_argument("--builds", type=Path, default=BUILDS, help="the folder holding the build folders (default: the project's Builds)")
    args = ap.parse_args()
    edition, builds = args.edition, args.builds
    e = EDITIONS[edition]
    win, mac = builds / e["win"], builds / e["mac"]
    app = mac / "Legit Enough.app"
    if not (app / "Contents" / "MacOS" / "Legit Enough").exists():
        sys.exit(f"No Mac build at {app}. Build the {edition} edition for Mac first.")
    if not (win / "Legit Enough.exe").exists():
        sys.exit(f"No Windows build at {win}. Build the {edition} edition first.")
    win_m, mac_m = marker(win, edition, "windows"), marker(mac, edition, "macos")
    version = str(win_m.get("version"))
    if str(mac_m.get("version")) != version:
        sys.exit(f"Windows is version {version} but macOS is {mac_m.get('version')}. Build both from the same version.")
    plist = (app / "Contents" / "Info.plist").read_text(encoding="utf-8")
    app_version = re.search(r"<key>CFBundleShortVersionString</key>\s*<string>([^<]+)</string>", plist).group(1)
    if app_version != version:
        sys.exit(f"Legit Enough.app is version {app_version}, but its edition.json says {version}.")
    verify(win, edition)
    verify(mac, edition)

    top = f"LegitEnough-{e['kit']}-MacKit-{version}"
    out = builds / f"{top}.zip"
    readme = (HERE / "README-mac-kit.txt").read_text(encoding="utf-8")
    for key, value in (("{NAME}", e["name"]), ("{VERSION}", version), ("{APPID}", str(e["app"])), ("{BRANCH}", e["branch"])):
        readme = readme.replace(key, value)
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        add(z, HERE / "README-mac-kit.txt", f"{top}/README.txt", 0o644, readme.encode("utf-8"))
        add(z, HERE / "run-on-mac.sh", f"{top}/run-on-mac.sh", 0o755)
        add(z, HERE / "notarize-mac.sh", f"{top}/notarize-mac.sh", 0o755)
        add(z, HERE / "LegitEnough.entitlements", f"{top}/LegitEnough.entitlements", 0o644)
        machos = add_tree(z, app, f"{top}/{e['mac']}/Legit Enough.app")
        add(z, mac / "edition.json", f"{top}/{e['mac']}/edition.json", 0o644)
        add_tree(z, win, f"{top}/{e['win']}", SKIP_WIN)
    print(f"Built {out} ({out.stat().st_size / 1e6:.1f} MB, {e['name']} {version}, "
          f"Windows build {win_m.get('buildNumber')} + macOS build {mac_m.get('buildNumber')}, {machos} Mach-O files marked executable)")


if __name__ == "__main__":
    main()
