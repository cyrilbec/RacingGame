# Prompt 02 — Scénarios de la nuit

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-nuit-modele.md](contrat-nuit-modele.md).

- Objectif : scénarios écrits avant le code, avec tous les cas de référence du contrat ; ils échouent tant que le prompt 03 n'est pas fait.
- À écrire : `src/RacingGame.Physics.Headless/NightSkyScenarios.cs` (contrôle « ciel : nuit »), enregistré dans `Program.cs` comme les contrôles « ciel : » du plan 87 ; une ligne dans `src/RacingGame.Physics.Headless/README.md`. Signatures de `NightSkyModel` créées avec `throw new NotImplementedException()`.
- Seul changement permis aux scénarios du plan 87 : le cas « e = −20 » de `SkyLightScenarios.cs` (contrat, dernière ligne).
- Scénarios d'itération : `RG_ONLY=ciel :` ; attendu : compilation verte, « ciel : nuit » et « ciel : éclairage » en échec.
- Critère de sortie : chaque ligne du tableau de cas est une assertion.
