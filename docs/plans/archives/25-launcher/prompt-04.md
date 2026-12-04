# Prompt 04 — Catalogue : partie, météo, rendu, simulation

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : ossature du catalogue et ses quatre groupes sans profil ni véhicule.
  - `HostUserData.Open`, `Options`, `Reload`, `Flush`, `Dispose` : un `ControlsService` interne sans boucle, créé comme `GameHost.Compose` (~28-44) ; `Controls` reste à faire (prompt 10), `IsReadOnly` rend faux (prompt 06).
  - `OptionCatalog` : table statique de descripteurs, un fichier par groupe (500 lignes au plus), lecture et écriture par délégués vers la source de la colonne « Source » ; `GetState`, `Set` (règles du contrat), `Revision`, `Reload`, `Flush`. Façade mince : aucune règle nouvelle, aucune borne recopiée.
  - Groupes `session`, `weather`, `render`, `simulation` complets. Choix dépendants (`session.compound`, `session.fuel`, `session.rubber`) recalculés quand `session.vehicle` ou `session.stage` change ; listes en cache. Écriture de `session-request.json` : prompt 06 (ici, valeurs tenues en mémoire et dans les magasins météo et gomme).
  - `render.quality`, `render.display` : `HostRenderQuality`, `HostDisplayMode`, membres de `HostSettings` (`render-settings.json`, modèle `ImportSimulation` ~149) ; `LegacySettingsImporter` importe `render_quality.cfg` par `ImportRenderQuality` ; `RenderQualitySettings` lit `HostSettings.RenderQuality`, `--quality` prioritaire. Qualité choisie avant ce prompt conservée.
  - `simulation.rate` : lecture publique à créer sur `simulation-settings.json` ; écriture par le chemin de `SetSimulationRate` (~129).
- Fichiers de départ : `src/RacingGame.Host/Options/` et `Session/HostUserData.cs` (surfaces du prompt 01), `HostSettings.cs` (~81-149), `HostSettings.Catalogs.cs` (~14-38), `GameHost.Compose.cs` (~28-44), `ControlsService.cs` (~125-143), `src/RacingGame.Client/Assembly/RenderQualitySettings.cs` (~6, ~30-36), `LegacySettingsImporter.cs` (~42-65), `Vehicle/VehicleSelectionMenu.cs` (~135, ~197-212 : carburant en litres).
- Scénarios : valeurs et seuils intouchables (attendu faux = `Bloqué (échec : …)`) ; mécanique corrigeable (règle commune).
- Scénarios d'itération : `RG_ONLY=options : écriture|frontend : réglages|frontière|architecture` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : « options : écriture » vert (hors « écriture du profil », prompt 05).
