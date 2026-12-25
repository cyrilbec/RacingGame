"""Tests du serveur de l'apprentissage : python -I tools/ai_learning/test_learning.py"""
import json
import os
import sys
import tempfile
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import learning  # noqa: E402

NOW = 1_000_000


def trial(score, lost=None, zone=-1):
    return {"score": score, "lost": lost, "lossZone": zone, "contacts": 0, "offences": 0, "lap": 1, "zoneCost": [1, 2], "x": [1], "y": [1], "speed": [1]}


GENERATION = {"schema": 1, "step": 2, "attempt": 0, "generation": 0, "generations": 40, "laps": 3, "lineSpreadMeters": 0.2, "speedSpread": 0.015, "brakeSpread": 0.06,
              "bestScore": 80.5, "winners": [0, -1], "trials": [trial(80.5), trial(None, "spin", 1)]}


class ViewTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.tree, self.web, self.courses = self.root / "copie", self.root / "web", self.root / "traces"
        self.write(self.web / "index.html", "page")
        self.write(self.root / "secret.txt", "secret")
        self.traced = self.tree / "artifacts" / learning.OBSERVED / "ovale-auto"
        self.write(self.traced / "journal.txt", "départ\n")
        self.write(self.traced / "e2-a0-g000.json", json.dumps(GENERATION))
        self.old = self.tree / "artifacts" / learning.DELIVERED / "ovale-auto"
        self.write(self.old / "state.json", json.dumps({"journal": ["ancien"], "preFine": None, "tuning": {"offsetsMeters": [1]}}))
        self.library = learning.Library([self.tree], {"ovale": "Ovale"}, {"auto": "Auto"}, self.courses)
        self.first, self.second = f"copie~{learning.OBSERVED}~ovale-auto", f"copie~{learning.DELIVERED}~ovale-auto"

    def write(self, path, text, age=0):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")
        os.utime(path, (NOW - age, NOW - age))

    def test_sessions_say_what_is_recorded_and_live(self):
        found = {item["id"]: (item["recorded"], item["live"]) for item in self.library.sessions(NOW + 10)}
        self.assertEqual(found, {self.first: (True, True), self.second: (False, True)})
        self.assertFalse(any(item["live"] for item in self.library.sessions(NOW + learning.LIVE_SECONDS + 1)))
        self.write(self.traced / "journal.txt", "départ\nfin : Refined\n")
        self.assertFalse(next(item for item in self.library.sessions(NOW + 10) if item["id"] == self.first)["live"])

    def test_unknown_pairs_and_other_files_are_ignored(self):
        self.write(self.tree / "artifacts" / learning.DELIVERED / "inconnu-auto" / "state.json", "{}")
        self.write(self.tree / "artifacts" / learning.DELIVERED / "sebring.log", "")
        self.assertEqual(len(self.library.sessions(NOW)), 2)

    def test_session_summarises_generations(self):
        session = self.library.session(self.first)
        self.assertEqual(session["journal"], ["départ"])
        self.assertEqual((session["generations"][0]["scores"], session["generations"][0]["losses"]), ([80.5, None], [[1, "spin"]]))
        self.assertNotIn("trials", session["generations"][0])

    def test_state_of_a_running_computation_is_never_opened(self):
        # Contenu illisible : l'ouvrir lèverait une erreur.
        self.write(self.old / "state.json", "{", age=0)
        self.assertTrue(self.library.session(self.second, now=NOW + 10)["busy"])
        self.write(self.old / "state.json", json.dumps({"journal": ["ancien"], "preFine": None, "tuning": None}), age=1)
        self.assertEqual(self.library.session(self.second, now=NOW + learning.LIVE_SECONDS + 1)["journal"], ["ancien"])

    def test_course_comes_from_the_pair_then_from_the_kept_ones(self):
        self.assertEqual(self.library.without_course(), sorted({self.traced.parent, self.old.parent}))
        kept = self.courses / "ovale-auto" / "course.json"
        self.write(kept, "{}")
        self.assertEqual(self.library.file(self.second, "course.json"), kept)
        self.write(self.traced / "course.json", "{}")
        self.assertEqual(self.library.file(self.first, "course.json"), self.traced / "course.json")
        self.assertEqual(self.library.without_course(), [])

    def test_only_the_page_and_the_records_are_served(self):
        def body(path):
            found = learning.respond(path, self.library, self.web)
            return found and found[1]

        self.assertEqual(body("/"), b"page")
        self.assertEqual(json.loads(body(f"/api/file/{self.first}/e2-a0-g000.json")), GENERATION)
        for path in (f"/api/file/{self.second}/state.json", "/../secret.txt", "/%2e%2e/secret.txt", "/api/file/inconnu/course.json", "/api", "/api/session"):
            self.assertIsNone(body(path), path)


if __name__ == "__main__":
    unittest.main()
