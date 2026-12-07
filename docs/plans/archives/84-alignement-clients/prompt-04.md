# Prompt 04 — Unreal : météo, télémétrie, écoute audio, relevé à l'écran

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-meteo-telemetrie.md](contrat-meteo-telemetrie.md).

- Objectif :
  - **Météo** : relever la base sèche sur les composants créés (`RacingEnvironment.cpp`, soleil ~44, SkyLight ~57, brouillard ~64, atmosphère ~54) et appliquer à chaque image les facteurs de `view.weather.look` selon la correspondance du contrat (`Tick` ~202-285, `RacingWeather::Apply` ~26-37).
  - **Télémétrie** : afficher le panneau selon `view.telemetry_panel_visible` (`RacingHud.cpp` ~834-838) ; retirer `bTelemetryPanelVisible` et sa bascule (`RacingHostSubsystem.cpp` ~263, `.h` ~72, ~101).
  - **Écoute audio** : appeler `rg_host_set_viewer` avant chaque `rg_host_tick` avec la pose de la caméra active (`PlayerCameraManager`), dans le repère Unreal comme `SetAnchors` (`RacingCarPawn.cpp` ~1044). Lier l'export dans `RacingHostApi.h/.cpp` et ajouter une enveloppe au sous-système.
  - **Relevé à l'écran** : les champs de `NotRead["Unreal"]` notés « prompt 04 » s'affichent dans le panneau de télémétrie de `RacingHud`, comme le relevé de Godot (`Gameplay/FfbTelemetryHud.cs` `PresentReadout`). `RacingViewReadout.cpp` peut rester, mais il ne compte pas comme lecture.
- Retirer les entrées « prompt 04 » de `NotRead["Unreal"]` et de `Derogation["Unreal"]`.
- Scénarios d'itération : `RG_ONLY=frontière : champs consommés|frontière : couverture du contrat|frontière : client Unreal`.
- Critère de sortie : les scénarios passent ; `./tools/unreal/build.ps1` réussit (Unreal absent : `AVERT` signalé). Essai en jeu à lister : ciel couvert qui assombrit, panneau de télémétrie par la touche.
