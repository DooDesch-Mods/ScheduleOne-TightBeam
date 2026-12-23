"""
Films the beam with the game's sound: the phone, a fault with hits, the Flashlight item. One mp4 per take plus all.mp4.

    pwsh -File Workspace/tools/session/session.ps1 -Build TightBeam -NoApp -Full -Check TightBeam/tests/clip.py
    python TightBeam/tests/clip.py --slot mptest6 --out <folder> [--only phone,fault,torch]

Under -Check the slot comes from S1_SLOT and the folder from CLIP_OUT. Needs a Debug build and a loaded save.
"""
import argparse
import os
import re
import subprocess
import sys
import time

from check import _workspace_bridge

TOOLS = os.path.dirname(_workspace_bridge())
FILM = os.path.join(TOOLS, "film", "film.py")
AT = "!tp -67 -1.4 -37.8 --yaw "   # sidewalk by the canal, across from a wall

# name, seconds, commands before the camera rolls, (second, command) while it does
TAKES = [
    ("phone", 14,
     ["!time 2330", "tbitem 0", "tbon", "tbair 0", "tbnoise 0", "tbfocus 0.35", AT + "205", "tboff"],
     [(1.0, "tbkey"), (2.6, "tbwalk 0 18 2.2"), (5.4, "tbfocus 0"), (6.8, "tbfocus 0.9"), (8.2, "tbfocus 0.35"), (9.2, "tbwalk 2.4 30 4")]),
    ("fault", 13,
     ["!time 2330", "tbitem 0", "tbon", "tbair 0.6", "tbfocus 0.35", AT + "240"],
     [(1.0, "tbnoise 0.8"), (3.6, "tbnoise 0"), (4.2, "tbfault cut 0"), (6.4, "tbkey cut"), (7.5, "tbkey cut"), (8.6, "tbkey cut"), (9.7, "tbkey cut")]),
    ("torch", 13,
     ["!time 2330", "tbnoise 0", "give flashlight 1", "tbitem 1", "tbon", "tbair 0.3", "tbfocus 0.35", AT + "240", "tboff"],
     [(1.0, "tbkey"), (2.6, "tbwalk 0 -18 2"), (5.0, "tbfocus 0"), (6.4, "tbfocus 0.5"), (7.4, "tbwalk 2.4 25 3.4"), (11.4, "tbkey")]),
]


def film(slot, out, name, seconds, pre, at):
    cmd = [sys.executable, FILM, "--slot", slot, "--out", out, "--name", name, "--seconds", str(seconds)]
    for p in pre:
        cmd += ["--pre", p]
    for second, p in at:
        cmd += ["--at", str(second), p]
    done = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    log = os.path.join(out, name + ".log.txt")
    text = open(log, encoding="utf-8", errors="replace").read() if os.path.exists(log) else done.stdout + done.stderr
    peak = re.search(r"peak (\d+)[,.](\d+)", text)
    return done.returncode, float(peak.group(1) + "." + peak.group(2)) if peak else 0.0, text


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--slot", default=os.environ.get("S1_SLOT"))
    ap.add_argument("--out", default=os.environ.get("CLIP_OUT"))
    ap.add_argument("--only", default="")
    a = ap.parse_args()
    if not a.slot or not a.out:
        sys.exit("FAIL  no slot or folder: give --slot and --out, or set S1_SLOT and CLIP_OUT")
    os.makedirs(a.out, exist_ok=True)
    size = subprocess.run(["pwsh", "-NoProfile", "-File", os.path.join(TOOLS, "film", "window-size.ps1"), "-Slot", a.slot, "-Width", "1920", "-Height", "1080"],
                          capture_output=True, text=True)
    print((size.stdout + size.stderr).strip())
    failed = size.returncode != 0

    # A game that has just started can stay silent for a while; the takes wait until it is heard.
    for n in range(12):
        code, peak, _ = film(a.slot, a.out, "probe", 3, ["tbon"], [(0.8, "tbkey")])
        print("probe %d: peak %.3f" % (n, peak), flush=True)
        if peak > 0:
            break
        time.sleep(8)

    done = []
    for name, seconds, pre, at in TAKES:
        if a.only and name not in a.only.split(","):
            continue
        code, peak, text = film(a.slot, a.out, name, seconds, pre, at)
        ok = code == 0 and peak > 0
        failed |= not ok
        done.append(os.path.join(a.out, name + ".mp4"))
        print("%s  %s  - exit %d, sound peak %.3f" % ("PASS" if ok else "FAIL", name, code, peak), flush=True)
        if code:
            print(text[-600:])
    if len(done) == len(TAKES):
        graph = "".join("[%d:v][%d:a]" % (i, i) for i in range(len(done))) + "concat=n=%d:v=1:a=1" % len(done)
        cmd = ["ffmpeg", "-y", "-v", "error"]
        for d in done:
            cmd += ["-i", d]
        failed |= subprocess.run(cmd + ["-filter_complex", graph, "-c:v", "libx264", "-crf", "20", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k",
                                        os.path.join(a.out, "all.mp4")]).returncode != 0
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
