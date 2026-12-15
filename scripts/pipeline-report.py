"""Summarize Caldas play logs locally without starting a game or reading saves."""
import argparse
import json
from pathlib import Path
import re
from statistics import median


def summarize(lines):
    holds = []
    rates = []
    missing = []
    schedule = None
    bg = None
    for line in lines:
        if "creations in earlier runs are queued" in line:
            fields = dict(re.findall(r"(\w+)=([a-z0-9]+)", line))
            schedule = fields.get("caldas_priority")
            if "background_remaining" in fields:
                bg = int(fields["background_remaining"])
        if "render phases ready" in line or "render phases are built" in line:
            ms = re.search(r"\bms=(\d+)", line)
            if ms:
                holds.append(int(ms[1]))
        match = re.search(r"host: ([0-9.]+) fps, .*? ([0-9]+) draws/frame; dropped per frame: (\d+) without a host pipeline", line)
        if match and int(match[2]) >= 3000:
            rates.append(float(match[1]))
            missing.append(int(match[3]))
    return {
        "priority_at_listing": {"true": True, "false": False}.get(schedule),
        "background_at_listing": bg,
        "phase_waits_ms": holds,
        "busy_samples": len(rates),
        "median_render_fps": round(median(rates), 2) if rates else None,
        "samples_with_missing_pipeline_draws": sum(n > 0 for n in missing) if missing else None,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("logs", nargs="+", type=Path, help="Local Caldas *-play.log files in comparison order")
    args = parser.parse_args()
    reports = []
    for path in args.logs:
        with path.open(encoding="utf-8-sig", errors="replace") as stream:
            reports.append(summarize(stream))
    print(json.dumps(reports, indent=2))


if __name__ == "__main__":
    main()
