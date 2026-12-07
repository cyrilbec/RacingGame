# Prompt 03 — Météo en facteurs et télémétrie tenue par l'hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-meteo-telemetrie.md](contrat-meteo-telemetrie.md).

- Objectif : appliquer les sections « Vue » et « Télémétrie » du contrat au contrat d'hôte, à l'hôte, à l'adaptateur natif et au client Godot. Unreal est fait au prompt 04, mais ce prompt adapte `RacingViewReadout.cpp` aux nouveaux noms pour qu'Unreal compile.
- Fichiers de départ : `src/RacingGame.Frontend/Weather/WeatherLookModel.cs` (`Compute` ~48-62) ; `src/RacingGame.Host/WeatherPublisher.cs` (`SetBase` ~42, `Fill` ~69-86, `LookAt` ~58, `ToView` ~141) ; `GameHost.Tick.cs` ~70 ; `GameHost.Presentation.cs` ~13-44 ; `GameHost.Compose.cs` ~248 ; `HostCommands.cs` ~19 ; `src/RacingGame.Host.Contract/FrameView.Camera.cs` ~47-65, `FrameView.cs` ~168, `IGameSession.cs` ~75, ~185, `PresentationData.cs` ~7 ; `src/RacingGame.Host.Native/Exports.Client.cs` ~92-103 ; Godot `Assembly/WeatherLook.cs` (~26-89), `RacingGameRoot.cs` ~168 et ~292, `Track/WetTrackVerifier.cs` ~52-56, `Gameplay/FfbTelemetryHud.cs`.
- Après le changement du contrat : régénérer les en-têtes (`dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`) et mettre `rg_host.h` en accord avec les exports (`RG1003`/`RG1004`).
- Tests : mettre à jour avec les valeurs du contrat (cas g = 0,5) `FrontendWeatherScenarios.cs`, `HoteCalculeScenarios.Equivalence.cs` (`VerifyWeatherLook` ~202), `FrontiereMeteoScenarios.cs` ; retirer les appels à `SetWeatherBase` (`FrontiereClientSessions.cs` ~164, `FrontiereClientSessionsEtats.cs` ~56, `NativeHostScenarios.Commandes.cs` ~31) ; dans « couverture du contrat », retirer les deux dérogations du prompt 03 (les exports n'existent plus).
- Comportement attendu dans Godot : rendu identique, puisque la base est la même scène ; la télémétrie s'ouvre et se ferme par la même touche.
- Scénarios d'itération : `RG_ONLY=météo|frontière|natif|contrat d'hôte|hôte`.
- Critère de sortie : les scénarios passent ; le client Godot compile (`dotnet build` du projet client) ; `docs/contrat-client.md` est à jour (vue 16, export retiré).
