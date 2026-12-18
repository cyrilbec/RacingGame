# Prompt 01 — Mesurer les deux directions

Modèle : Haiku, thinking low

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

- Objectif et périmètre : Relever R98, MzRatio et lâchers pour les deux voitures avant et après le premier réglage de frottement. Distinguer vitesse inaccessible et échec. Conserver les chiffres dans les fiches.
- Fichiers de départ : `src/RacingGame.Harness/FfbTextureReport.cs` (`FfbPhysicsScenarios.TextureReport`).
- Scénarios d’itération : `./tools/test.ps1 -Palier reference -Only Ffb`. Ne pas modifier les scénarios ni leurs seuils. Un seuil faux = Bloqué (échec à détailler).
- Critère de sortie : Deux séries comparables, ou cause documentée pour chaque manque.
