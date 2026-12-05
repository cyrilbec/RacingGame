# Prompt 04 — Vibreurs à dents sur tout le tour

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-lot.md](contrat-lot.md).

- Objectif : nouveau format de lot (contrat), puis vibreurs à dents, image et physique, des stations 0 à 5844.
- Fichiers de départ : `tools/content/trackside/` (`lots/sebring.json`, `build_kerbs.py` ~15-60, `kerb_teeth_mesh.py` ~1-30, `place_objects.py` ~22-40 et ~271-312, `build_trackside.py`), `src/RacingGame.Physics.Headless/KerbTeethScenarios.cs` (~53), `JsonContextScenarios.cs` (~29).
- Le résultat des objets (lot 980-1220) reste identique : `trackside.json` inchangé.
- Contrôles du relevé : surface à dents attendue 120 à 230 m² ; écart GLB / `terrain.bin` p95 ≤ 15 mm ; coude entre points < 3° (relâcher le pas ou couper la bande sinon). Hors bornes : `Bloqué` avec les chiffres.
- Étendre « dents : sebring » à toutes les bandes. `json` en échec sur la seule ligne `stage:sebring` : la recaler avec l'empreinte observée. Ne modifier aucun seuil.
- Scénarios d'itération : `RG_ONLY=dents :|json` ; tests Python de `tools/content/trackside/` ; chaîne deux fois (même taille).
- Critère de sortie : planche `sf-p04` sans trou ni scintillement ; bandes, longueur, surface, triangles dans « Acquis ».
