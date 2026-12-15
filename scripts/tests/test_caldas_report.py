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
        window = "Caldas window: frames=123 list_ms=3.120 prep_ms=7.100 pso_ms=0.210 (per frame, overlapping CPU times)\n"
        line = f"host: {fps}.0 fps, 33.3 ms/frame (1.0 ms preparing), 6000 draws/frame; dropped per frame: 0 without a host pipeline\n"
        p.write_text(
            f"CALDAS_BATCH_STATE={batch}\nVODKA-BUILD-ID:caldas-0.7.3-8ae22b0-{build};\n"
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
        out = self.result()
        self.assertIn("6000-7999 draws/frame    +3.00 FPS", out)
        self.assertIn("6000-7999 draws/frame    +2.00 FPS", out)
        self.assertIn("Performance 2 OFF", out)
        self.assertNotIn("3-play.log", out)

    def test_suppress_deltas_for_different_dlss_or_short_runs(self):
        self.session(1, "r1")
        self.session(2, "r1-perf2", 33, n=9)
        self.assertIn("Too few", self.result())
        self.session(3, "r1-perf2", 33, size="640x360")
        self.assertIn("DLSS differs", self.result())
        self.assertNotIn("+3.00 FPS", self.result())


if __name__ == "__main__":
    unittest.main()
