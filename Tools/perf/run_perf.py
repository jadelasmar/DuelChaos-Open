#!/usr/bin/env python3
"""Runs the PerfRun benchmark (Assets/Scripts/View/Board/PerfRun.cs) on a phone over adb and prints a table.

The Dev APK must be installed on the phone (an Android Dev APK build). Examples:
  python Tools/perf/run_perf.py --list
  python Tools/perf/run_perf.py frames                # every frame-time scenario and variant, 30 s each
  python Tools/perf/run_perf.py frames --only duel-idle:default
  python Tools/perf/run_perf.py battery --minutes 15  # unplugged, over wireless adb: drain and heat of the main scenarios
Results go to Logs/perf/<timestamp>/results.json (Logs/ is not in git). Budgets: Docs/project-status.md, "Performance".
Standard library only.
"""
import argparse
import json
import os
import re
import subprocess
import sys
import time
from datetime import datetime

PACKAGE = "com.elbrownstudios.duelchaos"
ADB = os.environ.get("ADB") or "C:/Program Files/Unity/Hub/Editor/6000.5.10f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe"

FRAME_RUNS = [  # (scenario, variant)
    ("menu-idle", "default"),
    ("duel-idle", "default"), ("duel-idle", "bloom-off"), ("duel-idle", "saver"),
    ("duel-fx", "default"), ("duel-fx", "bloom-off"), ("duel-fx", "reduce-fx"), ("duel-fx", "saver"),
    ("builder-scroll", "default"),
]
BATTERY_RUNS = [("menu-idle", "default"), ("duel-idle", "default"), ("duel-idle", "saver"), ("duel-fx", "default")]


def adb(serial, *args, check=True):
    cmd = [ADB] + (["-s", serial] if serial else []) + list(args)
    out = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if check and out.returncode != 0:
        sys.exit(f"adb failed: {' '.join(args)}\n{out.stderr.strip()}")
    return out.stdout


def device_serial(wanted):
    lines = [l.split() for l in adb(None, "devices").splitlines()[1:] if l.strip()]
    ready = [l[0] for l in lines if len(l) > 1 and l[1] == "device"]
    if wanted:
        if wanted not in ready:
            sys.exit(f"device {wanted} is not connected (adb devices: {ready or 'none'})")
        return wanted
    if len(ready) != 1:
        sys.exit(f"need exactly one connected device, found: {ready or 'none'}. Use --serial.")
    return ready[0]


def launcher_activity(serial):
    out = adb(serial, "shell", "cmd", "package", "resolve-activity", "--brief", PACKAGE).strip().splitlines()
    if not out or "/" not in out[-1]:
        sys.exit(f"{PACKAGE} is not installed on the device (build and install the Android Dev APK first)")
    return out[-1].strip()


def battery(serial):
    text = adb(serial, "shell", "dumpsys", "battery")
    field = lambda name: (re.search(rf"^\s*{name}:\s*(\S+)", text, re.M) or [None, None])[1]
    return {
        "level": int(field("level") or -1),
        "chargeCounterUah": int(field("Charge counter") or -1),
        "temperatureC": int(field("temperature") or 0) / 10.0,
        "usbPowered": field("USB powered") == "true",
        "acPowered": field("AC powered") == "true",
        "wirelessPowered": field("Wireless powered") == "true",
    }


def thermal_status(serial):
    text = adb(serial, "shell", "dumpsys", "thermalservice", check=False)
    m = re.search(r"Thermal Status:\s*(\d+)", text)
    return int(m.group(1)) if m else None


def run_one(serial, activity, scenario, variant, seconds, stay_minutes=None):
    adb(serial, "shell", "am", "force-stop", PACKAGE)
    adb(serial, "logcat", "-c")
    args = f"-perfrun {scenario}:{variant} -perfseconds {seconds}"
    adb(serial, "shell", "am", "start", "-n", activity, "-e", "unity", f'"{args}"')
    deadline = time.time() + seconds + 90
    result = None
    while time.time() < deadline and result is None:
        time.sleep(5)
        log = adb(serial, "logcat", "-d", "-s", "Unity:I", check=False)
        for line in log.splitlines():
            if "PERFRESULT" in line:
                try:
                    result = json.loads(line.split("PERFRESULT", 1)[1].strip())
                except ValueError:
                    pass
    adb(serial, "shell", "am", "force-stop", PACKAGE, check=False)
    return result


def verdict(r):
    """The budgets of Docs/project-status.md, 'Performance'. Returns a list of failed budgets."""
    if "frames" not in r:
        return [r.get("note") or "no data"]
    fps = r.get("targetFps") or 60
    if fps <= 0:
        fps = 60
    interval = 1000.0 / fps
    bad = []
    s, v = r["scenario"], r["variant"]
    if s in ("duel-idle", "menu-idle"):
        if r["avgMs"] > interval * 1.05:
            bad.append(f"avg {r['avgMs']} ms over {interval:.1f}")
        if s == "duel-idle" and r["p99Ms"] > interval * 1.5:
            bad.append(f"p99 {r['p99Ms']} ms over {interval * 1.5:.1f}")
        if r["gcBytesPerFrame"] > 1:
            bad.append(f"GC {r['gcBytesPerFrame']} B/frame (must be 0)")
    else:
        if r["p99Ms"] > 33.4:
            bad.append(f"p99 {r['p99Ms']} ms over 33.4")
        if r["hitches"] > 0.01 * r["frames"]:
            bad.append(f"{r['hitches']} hitches over 1%")
    return bad


def table(rows):
    print("| scenario | variant | fps | avg ms | p95 | p99 | worst | hitches | GC B/f | cpu | gpu | result |")
    print("|---|---|---|---|---|---|---|---|---|---|---|---|")
    for r in rows:
        if "frames" not in r:
            print(f"| {r['scenario']} | {r['variant']} | | | | | | | | | | {r.get('note', 'no data')} |")
            continue
        bad = verdict(r)
        print(f"| {r['scenario']} | {r['variant']} | {r['targetFps']} | {r['avgMs']} | {r['p95Ms']} | {r['p99Ms']} | {r['worstMs']} | {r['hitches']} | "
              f"{r['gcBytesPerFrame']} | {r['cpuMs']} | {r['gpuMs']} | {'PASS' if not bad else 'FAIL: ' + '; '.join(bad)} |")


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("mode", nargs="?", choices=["frames", "battery"], default="frames")
    p.add_argument("--serial")
    p.add_argument("--seconds", type=int, default=30, help="recording time of a frame run")
    p.add_argument("--minutes", type=int, default=15, help="length of a battery run")
    p.add_argument("--only", help="scenario:variant, for example duel-idle:default")
    p.add_argument("--list", action="store_true")
    a = p.parse_args()
    if a.list:
        print("frames :", ", ".join(f"{s}:{v}" for s, v in FRAME_RUNS))
        print("battery:", ", ".join(f"{s}:{v}" for s, v in BATTERY_RUNS))
        return
    serial = device_serial(a.serial)
    activity = launcher_activity(serial)
    runs = BATTERY_RUNS if a.mode == "battery" else FRAME_RUNS
    if a.only:
        runs = [tuple(a.only.split(":", 1))]
    out_dir = os.path.join("Logs", "perf", datetime.now().strftime("%Y%m%d-%H%M%S"))
    os.makedirs(out_dir, exist_ok=True)
    model = adb(serial, "shell", "getprop", "ro.product.model").strip()
    print(f"device {model} ({serial}), {a.mode}, results in {out_dir}")
    rows = []
    for scenario, variant in runs:
        extra = {}
        if a.mode == "battery":
            before = battery(serial)
            if before["usbPowered"] or before["acPowered"] or before["wirelessPowered"]:
                sys.exit("the phone is charging: unplug it and use wireless debugging (adb pair / adb connect), or the drain is hidden")
            extra["batteryBefore"], extra["thermalBefore"] = before, thermal_status(serial)
            seconds = a.minutes * 60
        else:
            seconds = a.seconds
        print(f"running {scenario}:{variant} for {seconds} s ...", flush=True)
        result = run_one(serial, activity, scenario, variant, seconds) or {"scenario": scenario, "variant": variant, "note": "no PERFRESULT (the app did not finish)"}
        if a.mode == "battery":
            after = battery(serial)
            extra["batteryAfter"], extra["thermalAfter"] = after, thermal_status(serial)
            drain = extra["batteryBefore"]["chargeCounterUah"] - after["chargeCounterUah"]
            extra["drainMah"] = round(drain / 1000.0, 1)
            extra["drainMahPerHour"] = round(drain / 1000.0 * 3600.0 / seconds, 1)
            extra["heatC"] = round(after["temperatureC"] - extra["batteryBefore"]["temperatureC"], 1)
            thermal = max(extra["thermalBefore"] or 0, extra["thermalAfter"] or 0)
            extra["throttled"] = thermal >= 2
            print(f"  drain {extra['drainMah']} mAh ({extra['drainMahPerHour']} mAh/h), heat {extra['heatC']} C, thermal status {thermal}"
                  + ("  <- THROTTLED, do not trust this run" if extra["throttled"] else ""))
        result.update(extra)
        rows.append(result)
        with open(os.path.join(out_dir, "results.json"), "w", encoding="utf-8") as f:
            json.dump({"device": model, "mode": a.mode, "runs": rows}, f, indent=2)
    print()
    table(rows)


if __name__ == "__main__":
    main()
