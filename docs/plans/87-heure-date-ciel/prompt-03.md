# Prompt 03 — Horloge du site et éphéméride

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-ephemeride.md](contrat-ephemeride.md).

- Objectif : remplacer les `NotImplementedException` de `SiteData`, `SiteClock`, `SolarEphemeris`, `LunarEphemeris`, `SkyGeometry` (`src/RacingGame.Frontend/Sky/`) par les algorithmes du contrat.
- Ne pas modifier `SkyEphemerisScenarios.cs` ni `SiteClockScenarios.cs`, ni leurs tolérances ; un cas qui paraît faux = `Bloqué (échec : <cas>, valeur obtenue, source)`.
- `SiteData.Load` : sur le modèle de `Placement` (`src/RacingGame.Frontend/Scene/Placement.cs` l.27, `SceneJson.Open`).
- Termes lunaires : recopier les lignes des tables 47.A et 47.B retenues dans des tableaux `static readonly` (pas d'allocation par appel).
- Scénarios d'itération : `RG_ONLY=ciel : éphéméride|ciel : horloge`.
- Critère de sortie : ces deux contrôles verts.
