"""
In-game check of TightBeam: drives a running test game over the ScheduleMCP bridge (Workspace/tools/bridge/s1.py),
runs the Debug console words and reads their log lines. Prints PASS or FAIL per check; exit code 1 on any FAIL.

Needs a Debug build of TightBeam in the slot and a loaded save.

    python TightBeam/tests/check.py --slot mptest
"""
import argparse
import glob
import os
import re
import sys
import time


def _workspace_bridge():
    folder = os.path.dirname(os.path.abspath(__file__))
    for _ in range(6):
        candidate = os.path.join(folder, "Workspace", "tools", "bridge")
        if os.path.isfile(os.path.join(candidate, "s1.py")):
            return candidate
        folder = os.path.dirname(folder)
    raise SystemExit("[check] Workspace/tools/bridge/s1.py not found above " + os.path.dirname(os.path.abspath(__file__)))


sys.path.insert(0, _workspace_bridge())
from s1 import Game  # noqa: E402


class Run:
    def __init__(self, slot):
        for stream in (sys.stdout, sys.stderr):
            stream.reconfigure(encoding="utf-8", errors="replace")
        self.g = Game(slot)
        self.results = []

    def check(self, name, ok, detail=""):
        verdict = "PASS" if ok else "FAIL"
        self.results.append((name, verdict, detail))
        print("%s  %s%s" % (verdict, name, ("  - " + str(detail)) if detail else ""), flush=True)
        return ok

    def summary(self):
        fails = [r for r in self.results if r[1] == "FAIL"]
        print("\n===== %d PASS, %d FAIL" % (len(self.results) - len(fails), len(fails)))
        for name, _, detail in fails:
            print("FAIL  %s  - %s" % (name, detail))
        return 1 if fails else 0

    def log_path(self):
        found = glob.glob(os.path.join(self.g.root, "MelonLoader", "Logs", "*.log"))
        found += glob.glob(os.path.join(self.g.root, "MelonLoader", "Latest.log"))
        return max(found, key=os.path.getmtime) if found else None

    def cmd(self, command, wait=0.8):
        """Run a console word and return the log lines written while it ran."""
        path = self.log_path()
        offset = os.path.getsize(path) if path else 0
        self.g.run(command, settle_ms=int(wait * 1000), max_wait_ms=int(wait * 1000) + 8000)
        now = self.log_path()
        if not now:
            return []
        if now != path:
            offset = 0
        with open(now, "r", encoding="utf-8", errors="replace") as handle:
            handle.seek(offset)
            return handle.read().splitlines()

    def status(self):
        """tbstatus as a dict of key=value pairs plus the failures text."""
        lines = [l for l in self.cmd("tbstatus") if "[Debug] tbstatus:" in l]
        values = {}
        for line in lines:
            body = line.split("[Debug] tbstatus:", 1)[1]
            if body.strip().startswith("failures:"):
                values["failures"] = body.split("failures:", 1)[1].strip()
                continue
            for key, value in re.findall(r"([a-z]+)=(\S+)", body):
                values[key] = value
        return values, lines


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--slot", required=True)
    a = ap.parse_args()
    r = Run(a.slot)

    help_lines = [l for l in r.cmd("tbhelp") if "[Debug]" in l]
    r.check("tbhelp lists the six words", sum(1 for w in ("tbhelp", "tbstatus", "tbon", "tboff", "tbfocus", "tbfx")
                                                if any(w in l for l in help_lines)) == 6, "%d lines" % len(help_lines))

    s, lines = r.status()
    r.check("tbstatus answers", len(lines) == 4, "%d lines" % len(lines))
    r.check("hotbar guard patched once", s.get("prefixes") == "1", "prefixes=%s" % s.get("prefixes"))
    r.check("mod enabled", s.get("enabled") == "True", "enabled=%s" % s.get("enabled"))

    r.cmd("tbon", wait=1.5)
    s, _ = r.status()
    r.check("tbon switches the flashlight on", s.get("on") == "True", "on=%s" % s.get("on"))
    r.check("beam rig exists while on", s.get("rig") == "True", "rig=%s" % s.get("rig"))

    r.cmd("tbfocus 0", wait=2.5)
    narrow, _ = r.status()
    r.cmd("tbfocus 1", wait=2.5)
    wide, _ = r.status()
    try:
        na, wa = float(narrow["angle"]), float(wide["angle"])
        nr, wr = float(narrow["range"]), float(wide["range"])
        r.check("focus 1 gives a wider cone than focus 0", wa > na, "angle %.1f -> %.1f" % (na, wa))
        r.check("focus 0 throws farther than focus 1", nr > wr, "range %.1f -> %.1f" % (nr, wr))
    except (KeyError, ValueError) as e:
        r.check("focus values readable", False, "%s: narrow=%s wide=%s" % (e, narrow, wide))

    # Focus scroll step logic, driven with synthetic notches through the real UpdateFocusScroll (tbscroll).
    def scroll(args):
        out = r.cmd("tbscroll " + args, wait=0.6)
        line = next((l for l in out if "[Debug] tbscroll" in l and "before=" in l), None)
        if not line:
            return None, next((l for l in out if "tbscroll" in l), "no tbscroll line")
        vals = {k: float(v) for k, v in re.findall(r"(\w+)=(-?[0-9.]+)", line)}
        return vals, line.split("tbscroll", 1)[1].strip()

    for delta in ("1", "120"):
        for fps in ("30", "60", "144", "240"):
            v, d = scroll("one %s %s" % (delta, fps))
            r.check("one notch (delta %s, %s fps) moves focus by exactly one step" % (delta, fps),
                    v is not None and abs(v["change"] - v["sensitivity"]) < 0.002, d)
    v, d = scroll("one -1 60")
    r.check("one notch down moves focus down by one step",
            v is not None and abs(v["change"] + v["sensitivity"]) < 0.002, d)
    v, d = scroll("burst 5 3")
    r.check("slow notches add up one step each",
            v is not None and abs(v["change"] - 5 * v["sensitivity"]) < 0.005, d)
    v, d = scroll("held 1 6")
    r.check("held scrolling stays smooth (no jump to the extreme)",
            v is not None and 0.2 < v["change"] < 0.7 and v["after"] < 0.99, d)
    v, d = scroll("flick")
    r.check("a fast flick slides instead of jumping to the extreme",
            v is not None and v["change"] > 0.2 and v["after"] < 0.99, d)
    v, d = scroll("clamp")
    r.check("focus clamps at the maximum", v is not None and 0.999 <= v["after"] <= 1.0, d)

    # Real wheels: one notch split over several frames adds up to exactly one step.
    for frames, delta in ((2, "0.5"), (4, "0.25"), (8, "0.125"), (4, "30")):
        v, d = scroll("wheel %d %s 144 1 0.3" % (frames, delta))
        r.check("one notch split over %d frames (delta %s) moves focus by one step" % (frames, delta),
                v is not None and abs(v["change"] - v["sensitivity"]) < 0.002, d)
    # Normal and fast scrolling with every wheel shape: never end to end within one second, never more than one
    # step per frame (tbscroll matrix runs 320 cases: 1-8 frames per notch, delta 0.1-120, 30-240 fps, 8-30 notches/s).
    out = r.cmd("tbscroll matrix", wait=1.5)
    line = next((l for l in out if "[Debug] tbscroll matrix:" in l), None)
    vals = {k: float(v) for k, v in re.findall(r"(\w+)=(-?[0-9.]+)", line)} if line else {}
    first_fail = next((l.split("tbscroll", 1)[1].strip() for l in out if "matrix case FAIL" in l), "")
    r.check("no wheel shape reaches the far end within one second",
            line is not None and vals.get("cases", 0) > 0 and vals.get("fails", 1) == 0,
            (line.split("tbscroll", 1)[1].strip() if line else "no matrix line") + ("  first: " + first_fail if first_fail else ""))
    r.check("no frame moves focus by more than one step",
            line is not None and vals.get("maxFrameStep", 1) <= vals.get("sensitivity", 0) + 0.0005,
            "maxFrameStep=%s sensitivity=%s" % (vals.get("maxFrameStep"), vals.get("sensitivity")))

    # Burst shapes recorded from a real wheel (70 fps frames, 120 raw per notch). A flick is 12+ notches in 0.1 s and
    # goes to the end it points at, in both directions; a normal swipe never does and never moves more than one step
    # per frame. Every run starts at the opposite end, so reaching the far end means end to end.
    def real(args):
        out = r.cmd("tbscroll real " + args, wait=0.6)
        line = next((l for l in out if "[Debug] tbscroll real:" in l), None)
        if not line:
            return None, next((l for l in out if "tbscroll" in l), "no tbscroll real line")
        return {k: float(v) for k, v in re.findall(r"(\w+)=(-?[0-9.]+)", line)}, line.split("tbscroll", 1)[1].strip()

    for notches, rate in ((13, 225), (13, 194), (15, 180), (12, 293), (20, 208), (34, 225), (38, 255), (51, 255)):
        for direction in ("1", "-1"):
            v, d = real("%d %d %s" % (notches, rate, direction))
            r.check("flick of %d notches at %d/s (direction %s) reaches the end" % (notches, rate, direction),
                    v is not None and v["reachedEnd"] == 1 and v["tEnd"] < 0.35, d)
    for notches, rate in ((1, 1), (5, 22), (9, 16), (8, 38), (8, 81), (6, 71), (12, 71), (14, 23), (13, 81),
                          (12, 90)):
        for direction in ("1", "-1"):
            v, d = real("%d %d %s" % (notches, rate, direction))
            r.check("normal swipe of %d notches at %d/s (direction %s) does not jump end to end" % (notches, rate, direction),
                    v is not None and v["reachedEnd"] == 0 and v["maxFrameStep"] <= v["sensitivity"] + 0.0005, d)
    v, d = scroll("afterflick")
    r.check("stepping works again right after a flick",
            v is not None and abs(v["change"] + v["sensitivity"]) < 0.002 and v["top"] > 0.999, d)

    # The real input path: wheel events queued into the game's input system (tbwheel), read back through
    # GameInput.MouseScrollDelta and the per-frame focus update, with the modifier held by the debug run.
    def wheel(args, wait):
        out = r.cmd("tbwheel " + args, wait=wait)
        line = next((l for l in out if "[Debug] tbwheel: before=" in l), None)
        if not line:
            return None, next((l for l in out if "tbwheel" in l), "no tbwheel result line")
        return {k: float(v) for k, v in re.findall(r"(\w+)=(-?[0-9.]+)", line)}, line.split("tbwheel:", 1)[1].strip()

    v, d = wheel("1 1 120 1", 2.5)
    r.check("real wheel event: one notch of 120 moves focus by one step",
            v is not None and v["gameFrames"] >= 1 and abs(v["steps"] - 1) < 0.03, d)
    v, d = wheel("1 1 0.25 4", 2.5)
    r.check("real wheel events: one notch split into 4 x 0.25 moves focus by one step",
            v is not None and v["gameFrames"] >= 4 and abs(v["steps"] - 1) < 0.03, d)
    v, d = wheel("8 12 120 1", 3.5)
    r.check("real wheel events: 8 notches at 12/s move focus by 8 steps",
            v is not None and abs(v["steps"] - 8) < 0.1, d)
    v, d = wheel("12 25 120 1", 3.5)
    r.check("real wheel events: 12 fast notches (25/s) stay under the far end",
            v is not None and v["after"] < 0.999 and v["change"] <= 0.8 + 0.16 + 0.01, d)

    for fx in ("blink", "flicker", "pulse", "stop"):
        out = r.cmd("tbfx " + fx, wait=1.0)
        r.check("tbfx %s starts" % fx, any("[Debug] tbfx %s: started" % fx in l for l in out),
                next((l for l in out if "tbfx" in l), "no line"))
        errors = [l for l in out if re.search(r"\[ERROR\]|Exception", l)]
        r.check("tbfx %s logs no error" % fx, not errors, errors[0] if errors else "")

    # What another mod reads, and the electrical faults. Values are shares of the resting intensity.
    def values(out, word):
        line = next((l for l in out if "[Debug] " + word in l and "=" in l), None)
        if not line:
            return {}, "no %s line" % word
        body = line.split("[Debug] ", 1)[1]
        return {k: float(v) for k, v in re.findall(r"(\w+)=(-?[0-9.]+)", body)}, body

    v, d = values(r.cmd("tbpose"), "tbpose")
    r.check("pose readable while on", v.get("read") == 1 and abs(v.get("dirlen", 0) - 1) < 0.01 and v.get("intensity", 0) > 0, d)
    v, d = values(r.cmd("tbfault sag 1", wait=3.0), "tbfault sag:")
    r.check("sag drops the beam and brings it back", bool(v) and v["min"] < 0.35 and v["max"] <= 1.01 and v["last"] > 0.98, d)
    v, d = values(r.cmd("tbfault surge 1", wait=3.5), "tbfault surge:")
    r.check("surge flares, flickers and settles", bool(v) and v["max"] > 1.4 and v["min"] < 0.9 and v["last"] > 0.98, d)
    v, d = values(r.cmd("tbfault cut 2", wait=4.2), "tbfault cut:")
    r.check("cut goes dark for its time and strikes again", bool(v) and 1.7 < v["dark"] < 2.6 and v["last"] > 0.98 and v["cut"] == 0, d)
    v, d = values(r.cmd("tbfault cut 0", wait=2.0), "tbfault cut:")
    r.check("cut without an end stays dark", bool(v) and v["last"] < 0.02 and v["cut"] == 1, d)
    v, d = values(r.cmd("tbpose"), "tbpose")
    r.check("pose answers with intensity 0 while cut", v.get("read") == 1 and v.get("intensity") == 0 and v.get("cut") == 1, d)
    v, d = values(r.cmd("tbfault restrike", wait=2.2), "tbfault restrike:")
    r.check("restrike ends the cut", bool(v) and v["last"] > 0.98 and v["cut"] == 0, d)
    # Hitting the device ends a cut without an end. The key press goes through the game's own input system.
    r.cmd("tbfault cut 0", wait=1.5)
    presses, last = 0, {}
    while presses < 6:
        last, d = values(r.cmd("tbkey", wait=0.7), "tbkey:")
        presses += 1
        if not last or last.get("cut") == 0:
            break
    r.check("2 to 4 presses of the lamp key bring a cut beam back", last.get("cut") == 0 and 2 <= presses <= 4, "presses=%d %s" % (presses, d))
    time.sleep(1.0)
    s, _ = r.status()
    r.check("hitting never switches the lamp off", s.get("on") == "True", "on=%s" % s.get("on"))
    v, d = values(r.cmd("tbkey", wait=0.7), "tbkey:")
    r.check("without a fault the lamp key switches off", v.get("on") == 0, d)
    v, d = values(r.cmd("tbkey", wait=0.7), "tbkey:")
    r.check("and on again", v.get("on") == 1, d)
    r.cmd("tbfault cut 0", wait=1.5)
    v, d = values(r.cmd("tbkey 7", wait=2.5), "tbkey:")
    r.check("hammering the key ends the cut and leaves the lamp on", v.get("cut") == 0 and v.get("on") == 1, d)
    time.sleep(1.0)

    # Another mod that switches the phone through the game's method must reach the phone, not the hit or the item.
    v, d = values(r.cmd("tbother", wait=1.0), "tbother:")
    r.check("another mod can still switch the phone lamp", v.get("cutflip") == 1 and v.get("itemsame") == 1, d)

    # The devices.
    r.cmd("tbitem 0", wait=1.5)
    lamp = lambda: values(r.cmd("tblamp"), "tblamp:")
    text = lambda d: re.search(r"source=(\w+)", d).group(1) if "source=" in d else "?"
    v, d = lamp()
    r.check("with free hands the phone is held up, with its lens pattern", text(d) == "Phone" and v.get("raised", 0) > 0.95 and v.get("pattern") == 1, d)
    r.check("the air carries light", v.get("air", 0) >= 1, d)
    with open(r.log_path(), "r", encoding="utf-8", errors="replace") as handle:
        broken = [l.strip() for l in handle if "TightBeam" in l and ("does not run" in l or "missing in the effects bundle" in l)]
    r.check("every beam effect is in the bundle and runs", not broken, broken)
    r.cmd("give flashlight 1", wait=1.5)
    r.cmd("tbitem 1", wait=1.5)
    v, d = lamp()
    r.check("the Flashlight item takes over", text(d) == "Torch" and v.get("on") == 1 and v.get("raised") == 0 and v.get("power") == 1, d)
    v, d = values(r.cmd("tbkey", wait=0.9), "tbkey:")
    v, d = lamp()
    r.check("the lamp key switches the item off", text(d) == "Torch" and v.get("on") == 0 and v.get("light") == 0, d)
    r.cmd("tbkey", wait=0.9)
    v, d = lamp()
    r.check("and on again with its light", v.get("on") == 1 and v.get("light", 0) > 0, d)
    r.cmd("tbitem 0", wait=1.5)
    v, d = lamp()
    r.check("putting the item away brings the phone back in its own state", text(d) == "Phone" and v.get("on") == 1, d)
    r.cmd("tbair 1", wait=0.6)
    thick, d = lamp()
    r.cmd("tbair 0", wait=0.6)
    r.check("a mod can thicken the air", thick.get("air", 0) >= v.get("air", 9) + 2.9, d)
    out = r.cmd("tbnoise 1", wait=6.0)
    bursts = sum(1 for l in out if "sound crackle" in l)
    out = r.cmd("tbnoise 0", wait=4.0)
    r.check("interference crackles and stops", bursts >= 3 and sum(1 for l in out if "sound crackle" in l) <= 1, "%d bursts in 6 s" % bursts)

    v, d = values(r.cmd("tbwire"), "tbwire")
    r.check("co-op notice carries faults and stays readable for older and newer versions",
            v.get("full") == 1 and v.get("old") == 1 and v.get("future") == 1 and v.get("chars", 999) <= v.get("limit", 0), d)

    # The game's own flashlight light must never be lit while TightBeam runs, not even in the frame the lamp
    # switches on. 10 on/off cycles of 20 frames each, sampled after TightBeam's LateUpdate.
    out = r.cmd("tbflashprobe 10", wait=15.0)
    probe = next((l for l in out if "[Debug] tbflashprobe: PASS" in l or "[Debug] tbflashprobe: FAIL" in l), None)
    r.check("no vanilla flashlight frame on toggle", probe is not None and "PASS" in probe,
            probe.split("tbflashprobe:", 1)[1].strip() if probe else "no result line within 15 s")

    time.sleep(1.0)
    r.cmd("tboff", wait=1.5)
    s, _ = r.status()
    r.check("tboff switches the flashlight off", s.get("on") == "False", "on=%s" % s.get("on"))
    v, d = values(r.cmd("tbpose"), "tbpose")
    r.check("pose not readable while off", v.get("read") == 0, d)
    r.check("no contained failures", s.get("failures") == "no contained failures", s.get("failures"))

    sys.exit(r.summary())


if __name__ == "__main__":
    main()
