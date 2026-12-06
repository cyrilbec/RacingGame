# Prompt 06 — Météo de présentation

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-socle.md](contrat-socle.md), [contrat-vues.md](contrat-vues.md), [contrat-cas.md](contrat-cas.md).

- Objectif : `WeatherFxPublisher` remplit `FrameView.WeatherFx` : dérive et couverture lissée des nuages, mirage, quantité de pluie, durée et longueur des traînées, vitesse de l'air à la caméra (dérivée de la pose de caméra publiée, rejet des sauts comme le code d'origine). Godot applique et supprime ses calculs.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Gameplay/CloudField.cs` (16-25, 56-85), `RacingGameRoot.Presentation.cs` (48-61 vitesse caméra, 66-82 `HeatHaze01`), `Gameplay/RainParticles.cs` (14-16, 133-160 ; laisser `ShelterUnderpasses` 112-121 au client, plan 71) ; `src/RacingGame.Host/WeatherPublisher.cs` (`Fill` ~50) pour les entrées.
- Ne pas modifier `FrontierePresentationScenarios.cs` ; une valeur attendue fausse = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=équivalence météo|meteo publiee|champs consommés|client factice` ; build du client Godot.
- Critère de sortie : scénarios verts, 0 octet par `Tick`. Essai en jeu à lister : nuages qui défilent, mirage par temps chaud, pluie à 30 et 200 km/h.
