"""Read local Caldas engine samples. Python 3.10+, GPL-3.0-or-later."""
from pathlib import Path
from statistics import median
import os
import re
import sys

BUILD = re.compile(r"VODKA-BUILD-ID:caldas-0\.7\.3-8ae22b0-r1(?:-perf([12]))?;")
SAMPLE = re.compile(r"host: (\d+(?:\.\d+)?) fps, (\d+(?:\.\d+)?) ms/frame .*? (\d+) draws/frame; dropped per frame: (\d+) without a host pipeline")
DLSS = re.compile(r'DLSS: feature made render=(\S+) output=(\S+) perf_quality=(\d+) preset="(.*?)"')
HITCH = re.compile(r"hitch: frame interval exceeded threshold .*? draws=(\d+)\b")
MIN_DRAWS = 3000
WINDOW = re.compile(r"Caldas window: frames=(\d+) (.+?) \(per frame,")
SERIES = ("R1", "R1 Performance 1 ON", "R1 Performance 2 ON")
BANDS = [(3000, 6000), (6000, 8000), (8000, 10**9)]


def read(path):
    version, batch = None, "?"
    rows, modes, hitches = [], set(), 0
    timing, window, long_hitches = [], None, 0
    with path.open(encoding="utf-8-sig", errors="replace") as log:
        for line in log:
            if line.startswith("CALDAS_BATCH_STATE="):
                batch = {"1": "ON", "0": "OFF"}.get(line.strip().split("=")[1], "?")
            if "VODKA-BUILD-ID:" in line:
                m = BUILD.search(line)
                if not m:
                    return None
                version = f"R1 Performance {m[1]} {batch}" if m[1] else "R1"
            elif m := WINDOW.search(line):
                window = {k: float(v) for k, v in re.findall(r"(\w+_ms)=(\d+\.\d+)", m[2])}
            elif m := SAMPLE.search(line):
                if int(m[3]) >= MIN_DRAWS:
                    rows.append((float(m[1]), float(m[2]), int(m[3]), int(m[4])))
                    if window:
                        timing.append(window)
                window = None
            elif m := DLSS.search(line):
                modes.add(m.groups())
            elif m := HITCH.search(line):
                if int(m[1]) >= MIN_DRAWS:
                    hitches += 1
                    dt = re.search(r"dt_ms=(\d+(?:\.\d+)?)", line)
                    long_hitches += int(bool(dt) and float(dt[1]) >= 100)
    if not version or not rows:
        return None
    fps, ms, draws, drops = zip(*rows)
    bands = [[f for f, _, d, _ in rows if lo <= d < hi] for lo, hi in BANDS]
    return (version, modes, median(fps), median(ms), median(draws), len(rows),
            sum(f >= 60 for f in fps), sum(d > 0 for d in drops), hitches,
            long_hitches, bands, timing)


def main(folder):
    print("Engine FPS / FPS do motor   |   >= 3000 draws/frame   |   before FG / antes de FG")
    found = {}
    for path in sorted(folder.glob("*-play.log"), reverse=True):
        try:
            result = read(path)
        except OSError:
            continue
        if not result or result[0] in found:
            continue
        label, modes, fps, ms, draws, n, target, drops, hitches, long_hitches, bands, timing = result
        found[label] = result
        print(f"\n{label}    {path.name}")
        print(f"Median / Mediana    {fps:.2f} FPS    {ms:.2f} ms    {draws:.0f} draws/frame")
        print(f"Samples / Amostras >= 60 FPS    {target}/{n}")
        print(f"Samples with pipeline drops / Amostras com falhas de pipeline    {drops}/{n}")
        print(f"Logged hitches / Pausas registadas    {hitches}    >=100 ms    {long_hitches}")
        for (lo, hi), band in zip(BANDS, bands):
            if band:
                label_range = f"{lo}-{hi-1}" if hi < 10**9 else f"{lo}+"
                print(f"  {label_range} draws/frame    {median(band):.2f} FPS    n={len(band)}")
        if timing:
            print("  CPU ms/frame (overlap / com sobreposição)")
            for key in timing[0]:
                print(f"    {key}    {median(w[key] for w in timing if key in w):.3f}")
        for render, output, quality, preset in sorted(modes):
            print(f"DLSS    {render} -> {output}    quality {quality}    preset {preset}")
    if SERIES[-1] not in found:
        print("\nPlay Performance 2 first. / Testa primeiro a Performance 2.")
        return
    b = found[SERIES[-1]]
    for baseline in SERIES[:-1]:
        if baseline not in found:
            continue
        a = found[baseline]
        print(f"\n{b[0]} - {a[0]}")
        if len(a[1]) != 1 or a[1] != b[1]:
            print("DLSS differs or is unknown. / DLSS diferente ou por confirmar.")
        elif min(a[5], b[5]) < 10:
            print("Too few samples. / Poucas amostras.")
        else:
            print(f"{b[2]-a[2]:+.2f} FPS    {b[3]-a[3]:+.2f} ms")
            for (lo, hi), band_a, band_b in zip(BANDS, a[10], b[10]):
                if min(len(band_a), len(band_b)) >= 5:
                    label_range = f"{lo}-{hi-1}" if hi < 10**9 else f"{lo}+"
                    print(f"  {label_range} draws/frame    {median(band_b) - median(band_a):+.2f} FPS")
            print("Check route and settings. / Confirma o percurso e as definições.")


if __name__ == "__main__":
    local = Path(os.environ.get("LOCALAPPDATA", Path.home() / "AppData/Local"))
    main(Path(sys.argv[1]) if len(sys.argv) > 1 else local / "CaldasLauncher/logs")
