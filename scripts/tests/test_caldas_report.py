"""Offline fixtures for the Caldas log reader. GPL-3.0-or-later."""
from pathlib import Path
from tempfile import TemporaryDirectory
import contextlib
import io
import runpy
import unittest

report = runpy.run_path(str(Path(__file__).resolve().parents[1] / "performance-report.py"))


class ReportTest(unittest.TestCase):
    def setUp(self):
        tmp = TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)

    def session(self, name, build, fps=30, n=10, size="1120x624", batch=1):
        p = self.root / f"{name}-play.log"
        tag = build if build in ("0.8.0", "0.8.1") else "0.7.3-8ae22b0-" + build
        window = "Caldas window: frames=123 list_ms=3.120 prep_ms=7.100 pso_ms=0.210 (per frame, overlapping CPU times)\n"
        line = f"host: {fps}.0 fps, 33.3 ms/frame (1.0 ms preparing), 6000 draws/frame; dropped per frame: 0 without a host pipeline\n"
        p.write_text(
            f"CALDAS_BATCH_STATE={batch}\nVODKA-BUILD-ID:caldas-{tag};\n"
            f'DLSS: feature made render={size} output=1920x1080 perf_quality=1 preset="M"\n'
            "hitch: frame interval exceeded threshold dt_ms=100.0 draws=6000\n"
            "hitch: frame interval exceeded threshold dt_ms=200.0 draws=1\n"
            + line.replace("6000", "2999") + ((window if build == "r1-perf2" else "") + line) * n,
            encoding="utf-8-sig",
        )
        return report["read"](p)

    def result(self):
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            report["main"](self.root)
        return buf.getvalue()

    def test_previous_caldas_version(self):
        self.session(1, "0.8.0", 33, batch=0)
        self.session(2, "0.8.1", 33, batch=0)
        self.assertIn("Caldas 0.8.1 OFF - Caldas 0.8.0 OFF", self.result())

    def test_select_latest_valid_per_version(self):
        self.session(1, "r1")
        self.session(2, "r1-perf1", 31)
        self.session(3, "r1-perf2", 28)
        row = self.session(4, "r1-perf2", 33)
        self.assertEqual(row[5:10], (10, 0, 0, 1, 1))
        self.assertEqual(row[11][0]["list_ms"], 3.12)
        self.assertIsNone(self.session(5, "r2"))
        self.assertIsNone(self.session(6, "r1-perf2", n=0))
        self.session(7, "r1-perf2", 60, batch=0)
        self.session(8, "0.8.1", 33)
        out = self.result()
        self.assertIn("6000-7999 draws/frame    +3.00 FPS", out)
        self.assertIn("6000-7999 draws/frame    +2.00 FPS", out)
        self.assertIn("Performance 2 OFF", out)
        self.assertIn("Caldas 0.8.1 ON - R1 Performance 2 ON", out)
        self.assertNotIn("3-play.log", out)

    def test_direct_mode_compares_with_previous_and_batched(self):
        self.session(1, "r1-perf2", 31)
        self.session(2, "0.8.1", 33)
        self.session(3, "0.8.1", 34, batch=0)
        out = self.result()
        self.assertIn("Caldas 0.8.1 OFF - R1 Performance 2 ON", out)
        self.assertIn("Caldas 0.8.1 OFF - Caldas 0.8.1 ON", out)

    def test_weighted_windows_ignore_loading_and_menus(self):
        self.session(1, "0.8.1")
        p = self.root / "1-play.log"
        s = p.read_text(encoding="utf-8-sig").splitlines()
        sample = s[-1]
        lines = s[:2] + ["2026-12-15T00:00:00.000000Z " + s[2]]
        for sec, frames, span, draws in [(1, 200, 5, 6000), (6, 100, 5, 6000),
                                         (11, 300, 5, 1), (17, 180, 6, 8000)]:
            lines += [f"times between presents over {frames} frames: total interval {span*1000000} us",
                      f"2026-12-15T00:00:{sec:02}.000000Z " + sample.replace("6000", str(draws))]
        p.write_text("\n".join(lines + ["card_mb=5000", "card_mb=4700"]), encoding="utf-8")
        self.assertEqual(report["read"](p)[12:], (280, 11000000, 5000))
        self.assertIn("25.45 FPS", self.result())

    def test_suppress_deltas_for_different_dlss_or_short_runs(self):
        self.session(1, "r1")
        self.session(2, "0.8.1", 33, n=9)
        self.assertIn("Too few", self.result())
        self.session(3, "0.8.1", 33, size="640x360")
        self.assertIn("DLSS differs", self.result())
        self.assertNotIn("+3.00 FPS", self.result())


if __name__ == "__main__":
    unittest.main()
