# Prompt 02 — Scénarios de l'horloge, de l'éphéméride et de l'éclairage du ciel

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-ephemeride.md](contrat-ephemeride.md), [contrat-eclairage-ciel.md](contrat-eclairage-ciel.md).

- Objectif : écrire les scénarios headless **avant** le code, avec les cas de référence des deux contrats ; ils échouent tant que les prompts 03 et 04 ne sont pas faits.
- À écrire : `src/RacingGame.Physics.Headless/SkyEphemerisScenarios.cs` (contrôle « ciel : éphéméride »), `SiteClockScenarios.cs` (« ciel : horloge du site »), `SkyLightScenarios.cs` (« ciel : éclairage »), enregistrés dans `Program.cs` sur le modèle de la ligne 329 (`FrontendWeatherScenarios`). Une ligne par contrôle dans `src/RacingGame.Physics.Headless/README.md` (section voisine de « Météo », ~l.150).
- Signatures : créer dans `src/RacingGame.Frontend/Sky/` les types et méthodes du contrat avec un corps `throw new NotImplementedException()` pour que la solution compile.
- Chaque cas cite sa source dans un commentaire d'une ligne (Meeus, numéro d'exemple ; ou « contrat-eclairage-ciel »).
- Scénarios d'itération : `RG_ONLY=ciel :`. Attendu en fin de prompt : compilation verte, trois contrôles en échec par `NotImplementedException`.
- Critère de sortie : chaque ligne des tableaux de cas de référence des deux contrats est vérifiée par une assertion.
