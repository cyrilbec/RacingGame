# Prompt 06 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

- Objectif et périmètre : Lire git diff main...HEAD. Contrôler signes, unités, déterminisme et indépendance du solveur par rapport au matériel. Corriger ou signaler les erreurs. Scénarios intouchables.
- Fichiers de départ : `src/RacingGame.Harness/FfbReferenceScenarios.cs` (`ReleasedWheel`).
- Scénarios d’itération : `./tools/test.ps1 -Palier reference -Only Ffb`. Ne pas modifier les scénarios ni leurs seuils. Un seuil faux = Bloqué (échec à détailler).
- Critère de sortie : Chaque modification a une mesure avant/après et une provenance.
