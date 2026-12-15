"""Read local Caldas engine samples. Python 3.10+, GPL-3.0-or-later."""
from pathlib import Path
from statistics import median
import os
import re
import sys

BUILD = re.compile(r"VODKA-BUILD-ID:caldas-0\.7\.3-8ae22b0-r1(-perf1)?;")
SAMPLE = re.compile(r"host: (\d+(?:\.\d+)?) fps, (\d+(?:\.\d+)?) ms/frame .*? (\d+) draws/frame; dropped per frame: (\d+) without a host pipeline")
DLSS = re.compile(r'DLSS: feature made render=(\S+) output=(\S+) perf_quality=(\d+) preset="(.*?)"')
HITCH = re.compile(r"hitch: frame interval exceeded threshold .*? draws=(\d+)\b")
MIN_DRAWS = 3000


def read(path):
    version, batch = None, "?"
    rows, modes, hitches = [], set(), 0
    with path.open(encoding="utf-8-sig", errors="replace") as log:
        for line in log:
            if line.startswith("CALDAS_BATCH_STATE="):
                batch = {"1": "ON", "0": "OFF"}.get(line.strip().split("=")[1], "?")
            if "VODKA-BUILD-ID:" in line:
                m = BUILD.search(line)
                if not m:
                    return None
                version = "R1 Performance " + batch if m[1] else "R1"
            elif m := SAMPLE.search(line):
                if int(m[3]) >= MIN_DRAWS:
                    rows.append((float(m[1]), float(m[2]), int(m[3]), int(m[4])))
            elif m := DLSS.search(line):
                modes.add(m.groups())
            elif m := HITCH.search(line):
                hitches += int(int(m[1]) >= MIN_DRAWS)
    if not version or not rows:
        return None
    fps, ms, draws, drops = zip(*rows)
    return version, modes, median(fps), median(ms), median(draws), len(rows), sum(f >= 60 for f in fps), sum(d > 0 for d in drops), hitches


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
        label, modes, fps, ms, draws, n, target, drops, hitches = result
        found[label] = result
        print(f"\n{label}    {path.name}")
        print(f"Median / Mediana    {fps:.2f} FPS    {ms:.2f} ms    {draws:.0f} draws/frame")
        print(f"Samples / Amostras >= 60 FPS    {target}/{n}")
        print(f"Samples with pipeline drops / Amostras com falhas de pipeline    {drops}/{n}")
        print(f"Logged hitches / Pausas registadas    {hitches}")
        for render, output, quality, preset in sorted(modes):
            print(f"DLSS    {render} -> {output}    quality {quality}    preset {preset}")
    if "R1" not in found or "R1 Performance ON" not in found:
        print("\nPlay both builds on the same route. / Testa ambas no mesmo percurso.")
        return
    a, b = found["R1"], found["R1 Performance ON"]
    if len(a[1]) != 1 or a[1] != b[1]:
        print("\nDLSS differs or is unknown. / DLSS diferente ou por confirmar.")
    elif min(a[5], b[5]) < 10:
        print("\nToo few samples. / Poucas amostras.")
    else:
        print(f"\nR1 Performance ON - R1    {b[2]-a[2]:+.2f} FPS    {b[3]-a[3]:+.2f} ms")
        print("Check route and settings. / Confirma o percurso e as definições.")


if __name__ == "__main__":
    local = Path(os.environ.get("LOCALAPPDATA", Path.home() / "AppData/Local"))
    main(Path(sys.argv[1]) if len(sys.argv) > 1 else local / "CaldasLauncher/logs")
