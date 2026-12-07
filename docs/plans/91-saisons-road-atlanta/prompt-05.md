# Prompt 05 — Modèles de saison et de climat

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-climat.md](contrat-climat.md), [contrat-phenologie.md](contrat-phenologie.md).

- Objectif : `ClimateModel` et `SeasonModel` (`src/RacingGame.Frontend/Sky/`), lecture de `phenology.json` et des blocs `climate`, `phenology`, `grassGreen01` de `site.json` (sur le modèle de `SiteData.Load`).
- Ne pas modifier `ClimateScenarios.cs` ni `SeasonScenarios.cs`, ni leurs attentes ; cas faux = `Bloqué (échec : <cas>)`.
- Aucune allocation par appel après le chargement.
- Scénarios d'itération : `RG_ONLY=ciel :`.
- Critère de sortie : tous les contrôles « ciel : » verts.
