# Prompt 06 — Réglages en JSON et migration des .cfg

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-contenu.md](contrat-contenu.md).

- Objectif et périmètre : section « Réglages JSON » du contrat. Créer les trois types dans `src/RacingGame.Frontend/Settings/`, le `FrontendJsonContext`, et la classe client `LegacySettingsImporter` (`src/RacingGame.Client/Assembly/LegacySettingsImporter.cs`), appelée au démarrage avant toute lecture de réglage. Rendre `AtomicJsonFile` public.
- Fichiers de départ : `src/RacingGame.Client/Gameplay/SimulationConfiguration.cs`, `src/RacingGame.Client/Track/WeatherMenuSettings.cs`, `src/RacingGame.Client/Track/RubberLevelSettings.cs` (champs, défauts, bornes, clés `ConfigFile`) ; `src/RacingGame.Controls/AtomicJsonFile.cs` ; appelants trouvés par grep des trois noms de classe dans `src/RacingGame.Client`.
- Tests d'abord : scénario « frontend : réglages » du contrat (`src/RacingGame.Physics.Headless/FrontendSettingsScenarios.cs`), enregistré dans `Program.cs`.
- Après le prompt, `ConfigFile` n'apparaît plus que dans `LegacySettingsImporter.cs` (grep).
- Scénarios d'itération : `RG_ONLY=frontend : réglages` ; fin de prompt : headless complet.
- Critère de sortie : scénario vert ; grep `ConfigFile` conforme ; la migration lit l'ancien format avec les mêmes clés que le code supprimé. — essai en jeu au prompt 16 : réglages météo, gomme et fréquence conservés au premier lancement.
