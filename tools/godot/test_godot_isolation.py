"""Tout script qui détourne APPDATA pour lancer Godot détourne aussi le dossier de réglages du jeu.

.NET ignore APPDATA : sans RACINGGAME_USERDATA, l'outil lit et écrit les réglages réels de l'utilisateur et échoue si une
autre partie tourne.

Lancer : python -I -m unittest discover -s tools/godot -p "test_*.py"
"""
import re
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parent.parent
REDIRECTS = re.compile(r"(?m)^\s*\$env:APPDATA\s*=\s*(\(|\$run\b|\$Job\.)")
ISOLATES = re.compile(r"(?m)^\s*\$env:RACINGGAME_USERDATA\s*=\s*(\(|\$\w+Data\b|Join-Path)")
RESTORES = re.compile(r"(?m)^\s*\$env:RACINGGAME_USERDATA\s*=\s*\$previousUserData\b")


class IsolationCase(unittest.TestCase):
    def test_scripts_redirecting_appdata_isolate_user_settings(self):
        scripts = {path.relative_to(TOOLS).as_posix(): path.read_text("utf-8-sig", errors="replace")
                   for path in TOOLS.rglob("*.ps1")}
        redirecting = {name: text for name, text in scripts.items() if REDIRECTS.search(text)}
        self.assertIn("godot/capture-track-render.ps1", redirecting)
        self.assertEqual(sorted(name for name, text in redirecting.items()
                                if not (ISOLATES.search(text) and RESTORES.search(text))), [])


if __name__ == "__main__":
    unittest.main()
