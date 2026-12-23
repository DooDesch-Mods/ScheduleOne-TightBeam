"""
Takes one picture of every look of the beam in a running test game, for judging by eye. Night, HUD as the player sees it.

    python TightBeam/tests/look.py --slot mptest6 --out <folder> [--at X Y Z YAW] [--only phone,torch]

Needs a Debug build of TightBeam, a loaded save and a slot started with session.ps1 -Full.
"""
import argparse
import os
import shutil
import subprocess
import sys

from check import _workspace_bridge

S1 = os.path.join(_workspace_bridge(), "s1.py")

# name, console words before the picture
SHOTS = [
    ("0-off", ["tbitem 0", "tboff"]),
    ("1-phone", ["tbon", "tbfocus 0.5"]),
    ("2-phone-narrow", ["tbfocus 0"]),
    ("3-phone-wide", ["tbfocus 1"]),
    ("4-phone-haze", ["tbfocus 0.5", "tbair 1"]),
    ("5-phone-cut", ["tbair 0", "tbfault cut 0"]),
    ("6-torch", ["tbfault restrike", "give flashlight 1", "tbitem 1", "tbfocus 0.5"]),
    ("7-torch-narrow", ["tbfocus 0"]),
    ("8-torch-haze", ["tbfocus 0.3", "tbair 1"]),
    ("9-torch-off", ["tbair 0", "tbkey"]),
]


def s1(slot, *words):
    p = subprocess.run([sys.executable, S1, "--slot", slot, *words], capture_output=True, text=True, encoding="utf-8", errors="replace")
    if p.returncode:
        print("FAIL  %s  - %s" % (" ".join(words), (p.stdout + p.stderr).strip()[-300:]))
    return p.returncode, p.stdout.strip()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--slot", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--at", nargs=4, default=None, metavar=("X", "Y", "Z", "YAW"))
    ap.add_argument("--only", default="")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    failed = s1(a.slot, "time", "2330")[0]
    if a.at:
        failed |= s1(a.slot, "tp", *a.at[:3], "--yaw", a.at[3])[0]
    only = [o for o in a.only.split(",") if o]
    for name, words in SHOTS:
        for w in words:
            failed |= s1(a.slot, "run", *w.split(), "--settle-ms", "900")[0]
        if only and not any(o in name for o in only):
            continue
        code, out = s1(a.slot, "shot")
        path = next((l.strip() for l in out.splitlines() if l.strip().lower().endswith((".png", ".jpg"))), None)
        if code or not path or not os.path.isfile(path):
            failed = 1
            print("FAIL  %s  - no picture: %s" % (name, out[-200:]))
            continue
        to = os.path.join(a.out, name + os.path.splitext(path)[1])
        shutil.copyfile(path, to)
        print("PASS  " + to)
    s1(a.slot, "run", "tbitem", "0")
    s1(a.slot, "run", "tbkey")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
