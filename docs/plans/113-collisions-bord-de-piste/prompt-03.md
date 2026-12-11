# Prompt 03 — Option launcher « physique du bord de piste »

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-option.md](contrat-option.md), [contrat-scenarios.md](contrat-scenarios.md).

- Objectif : ajouter l'option du contrat de bout en bout, puis le scénario `OptionCoupee` (ligne prompt 03 du contrat de scénarios) dans `BordDePisteScenarios.cs`.
- Fichiers de départ : `src/RacingGame.Host/Options/OptionCatalog.Simulation.cs` (~6-17, `simulation.rate`), `OptionCatalog.Controls.cs:~38` (modèle `controls.inputHud`), `src/RacingGame.Frontend/Settings/SimulationSettings.cs:~13-24`, `src/RacingGame.Host/ControlsService.cs:~96-97, ~138-141`, `src/RacingGame.Session/StagePackage.cs:~100, ~145`, `src/RacingGame.Session/Hosting/SessionComposer.cs:~62-63`, `src/RacingGame.Physics.Headless/OptionsScenarios.cs:~21-43` (`Groups`, `ExpectedIds`). Procédure : `docs/ARCHITECTURE.md`, section « Ajouter une option » (~163).
- Suivre le chemin par lequel la configuration atteint `StagePackage` depuis l'hôte ; ne pas lire `simulation-settings.json` dans la couche session.
- Ne pas modifier les scénarios du prompt 02 ni leurs seuils.
- Scénarios d'itération : `RG_ONLY=bord de piste|options :|architecture`.
- Critère de sortie : `OptionCoupee` et `OptionsScenarios` passent ; Acquis : chemin exact (type et membre) qui porte l'option jusqu'au chargement.
