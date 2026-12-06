# Prompt 03 — Options météo du vent

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-vent.md](contrat-vent.md).

- Objectif : section « Options » : trois options, persistance dans `weather-settings.json` (fichier ancien → défauts), `HostConditions` porte le vent et le transmet à `ReplayConditions.Wind` ; requête de session du launcher.
- Fichiers de départ : `Host/Options/OptionCatalog.Weather.cs`, `Host/HostSettings.cs` (`HostConditions` ~l.28, `WeatherSettingsView`), `SessionRequest` dans `src/RacingGame.Host`, `Physics.Headless/OptionsScenarios.cs`. Ajouter les membres en propriétés `init` avec défaut, sans casser les constructeurs.
- Une partie rejouée garde le vent de l'en-tête, pas celui des réglages.
- Scénario `host : gamehost` : s'il compare l'hôte à `SessionComposer`, donner à la composition de référence le même `WindSettings` ; ne changer aucun seuil.
- Scénarios d'itération : `RG_ONLY=options :|gamehost|vent :|frontière|architecture`.
- Critère de sortie : verts ; les trois options apparaissent dans le catalogue avec leurs défauts.
