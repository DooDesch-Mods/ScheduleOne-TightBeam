"""
In-game check of what one player sees of another player's light: phone, Flashlight item, cone in the air, fault.
Drives two running test slots in one lobby, both ways. Prints PASS or FAIL per check; exit code 1 on any FAIL.
Pictures of the watched player go to --out.

Needs a Debug build of TightBeam in both slots and the client joined:

    pwsh -File Workspace/tools/session/duo.ps1 -Build TightBeam -Join
    python TightBeam/tests/coop.py --host mptest --client mptest2 --out <folder>
"""
import argparse
import os
import re
import shutil
import sys
import time

from check import Run

DOER = (106.5, 1.5, 48.5)      # sidewalk, looking at a brick wall
WATCHER = (110.5, 1.5, 50.0)


def seen(r):
    """The other player's light as drawn here, as numbers plus the device name; empty without an answer."""
    line = next((l for l in r.cmd("tbremote", wait=0.4) if "[Debug] tbremote:" in l and "source=" in l), None)
    if not line:
        return {}
    out = {k: float(v) for k, v in re.findall(r"(\w+)=(-?[0-9.]+)(?=\s|$)", line)}
    out["source"] = re.search(r"source=(\w+)", line).group(1)
    return out


def wait_for(r, test, seconds=8.0):
    last, end = {}, time.time() + seconds
    while time.time() < end:
        last = seen(r)
        if last and test(last):
            return True, last
    return False, last


def view():
    """A free camera behind the watched player: a beam out of view is not drawn at all."""
    x, y, z = DOER
    return {"eye": [x + 2.6, y + 0.9, z + 2.2], "target": [x - 0.4, y + 0.1, z - 2.5], "hideHud": True}


def picture(r, out, name):
    answer = r.g.world("camera_shot", {**view(), "keep": True}, 15000)
    path = next((v for v in (answer or {}).get("result", {}).values() if isinstance(v, str) and v.lower().endswith((".png", ".jpg"))), None)
    if not path:
        print("no picture %s: %s" % (name, answer))
        return
    shutil.copy(path, os.path.join(out, name + os.path.splitext(path)[1]))


def place(r, spot, yaw):
    r.g.world("teleport", {"x": spot[0], "y": spot[1], "z": spot[2], "yaw": yaw}, 8000)


def pair(name, doer, viewer, out):
    place(doer, DOER, 180)
    place(viewer, WATCHER, 180)
    time.sleep(2.0)
    print("places: doer %s, viewer %s" % tuple(p.g.world("player_position", {}, 5000)["result"]["position"] for p in (doer, viewer)), flush=True)
    viewer.g.world("camera_set", view(), 8000)
    viewer.cmd("tboff")
    doer.cmd("tbitem 0", wait=1.0)
    doer.cmd("tbfocus 0.6")
    doer.cmd("tbon", wait=1.0)
    ok, v = wait_for(viewer, lambda s: s["drawn"] == 1 and s["source"] == "Phone" and s["light"] > 0)
    viewer.check(name + ": the phone's beam is seen", ok, v)
    viewer.check(name + ": with the focus its owner set", v.get("posted") == 1 and v.get("angle", 0) > 43, v)
    viewer.check(name + ": with its lens pattern and a cone in the air", v.get("pattern") == 1 and v.get("cone") == 1, v)
    picture(viewer, out, name + "-phone")
    phone_light = v.get("light", 0)
    was = [v.get(k, 1) for k in "rgb"]
    doer.cmd("tbcolor 1 0.3 0.2")
    ok, v = wait_for(viewer, lambda s: s["r"] > 0.95 and s["b"] < 0.25)
    viewer.check(name + ": a new colour is seen", ok, v)
    doer.cmd("tbcolor %.2f %.2f %.2f" % tuple(was))
    doer.cmd("tbfocus 0.1")
    ok, v = wait_for(viewer, lambda s: s["angle"] < 25)
    viewer.check(name + ": and a narrower focus", ok, v)
    doer.cmd("tbfocus 0.6")

    doer.cmd("tbfault cut 0")
    ok, v = wait_for(viewer, lambda s: s["light"] < 0.05 * phone_light)
    viewer.check(name + ": the beam is seen failing", ok, v)
    doer.cmd("tbfault restrike")
    ok, v = wait_for(viewer, lambda s: s["light"] > 0.95 * phone_light)
    viewer.check(name + ": and coming back", ok, v)

    doer.cmd("tbitem 1", wait=1.0)
    ok, v = wait_for(viewer, lambda s: s["source"] == "Torch" and s["drawn"] == 1 and s["light"] > 0)
    viewer.check(name + ": the Flashlight item's beam is seen", ok, v)
    viewer.check(name + ": it is stronger than the phone, with pattern and cone",
                 v.get("light", 0) > 1.5 * phone_light and v.get("pattern") == 1 and v.get("cone") == 1, v)
    picture(viewer, out, name + "-torch")
    doer.cmd("tbkey", wait=0.9)
    ok, v = wait_for(viewer, lambda s: s["drawn"] == 0)
    viewer.check(name + ": switching the item off is seen", ok, v)
    doer.cmd("tbitem 0", wait=1.0)
    ok, v = wait_for(viewer, lambda s: s["source"] == "Phone" and s["drawn"] == 1)
    viewer.check(name + ": putting it away shows the phone's beam again", ok, v)
    doer.cmd("tboff")
    ok, v = wait_for(viewer, lambda s: s["drawn"] == 0)
    viewer.check(name + ": the phone's beam is seen going off", ok, v)
    viewer.g.world("camera_release", {}, 8000)


def finish_intro(r, seconds=240):
    """A player without a character stands in the intro, away from where the others see them."""
    end = time.time() + seconds
    while time.time() < end:
        if any("tbintro: finished" in l for l in r.cmd("tbintro", wait=2.0)):
            time.sleep(3)
            return True
    return False


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--host", required=True)
    ap.add_argument("--client", required=True)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    host, client = Run(a.host), Run(a.client)
    host.cmd("setpoliceignoreplayers true")
    host.g.world("set_time", {"time": 2330}, 8000)
    client.check("the client has a character", finish_intro(client), "")
    pair("client seen by host", client, host, a.out)
    pair("host seen by client", host, client, a.out)
    for run in (host, client):
        s, _ = run.status()
        run.check("no contained failures", s.get("failures", "").startswith("no contained"), s.get("failures"))
    return max(host.summary(), client.summary())


if __name__ == "__main__":
    sys.exit(main())
