# Prompt 29 — Hôtel de l'épingle : pose et abords

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-hotel.md](contrat-hotel.md), [contrat-lot.md](contrat-lot.md), [contrat-budget.md](contrat-budget.md).

- Objectif : remplacer le bâtiment par `hotel_t7` (générateur, clé `buildings`, `lodMeters` dans `TracksideField`), écrire `hotel_t7.points.json`, soigner les abords : palmiers (`washingtonia`, `sabal`) ajoutés à `vegetation.json` sans changer les existants, sol de la terrasse et de l'entrée.
- Fichiers de départ : `tools/content/trackside/build_trackside.py`, `glb_edit.py`, `src/clients/RacingGame.Client.Godot/Track/TracksideField.cs` (constantes ~16, `TryAttach` ~35), `tools/godot/verify_trackside.gd`.
- Pas de trou ni de scintillement au pied du bâtiment ; pluie : aucun éclat anormal sur les vitres.
- Contrôles : test Python (retrait réversible sur GLB synthétique) ; chaîne deux fois (mêmes octets) ; `verify_trackside.gd` ; `verify-vegetation.ps1` ; `git diff --stat` sans `obstacles.json` ni `terrain.bin` ; `RG_ONLY=frontière|architecture`.
- Appliquer la porte qualité du contrat.
- Critère de sortie : planche `sf-p29` (vue `hotel`) ; décision de la porte, triangles retirés et `gpu_ms` dans « Acquis ».
