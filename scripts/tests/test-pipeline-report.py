"""Tests for the read-only local pipeline report. Run with Python 3."""
import runpy
import unittest
from pathlib import Path

summarize = runpy.run_path(str(Path(__file__).resolve().parents[1] / "pipeline-report.py"))["summarize"]


class Report(unittest.TestCase):
    def test_idle_only_is_not_a_benchmark(self):
        r = summarize(["host: 60.0 fps, ... 9 draws/frame; dropped per frame: 0 without a host pipeline"])
        self.assertIsNone(r["median_render_fps"])
        self.assertIsNone(r["samples_with_missing_pipeline_draws"])
        self.assertIsNone(r["priority_at_listing"])
        self.assertEqual(r["phase_waits_ms"], [])

    def test_measures_only_valid_phase_and_render_lines(self):
        r = summarize([
            "creations in earlier runs are queued caldas_priority=true background_remaining=333 ms=999",
            "render phases ready, foreground queue drained queued_at_its_start=12 ms=4321",
            "render phases are built, it was held until every queued pipeline was made ms=11",
            "host: 29.5 fps, ... 3000 draws/frame; dropped per frame: 0 without a host pipeline",
            "host: 30.5 fps, ... 8100 draws/frame; dropped per frame: 42 without a host pipeline",
        ])
        self.assertTrue(r["priority_at_listing"])
        self.assertEqual(r["background_at_listing"], 333)
        self.assertEqual(r["phase_waits_ms"], [4321, 11])
        self.assertEqual(r["busy_samples"], 2)
        self.assertEqual(r["median_render_fps"], 30.0)
        self.assertEqual(r["samples_with_missing_pipeline_draws"], 1)


if __name__ == "__main__":
    unittest.main()
