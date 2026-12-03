# Prompt 04 — Catalogue d'options

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md).

- Objectif et périmètre : implémenter `OptionCatalog` hors partie (`Open`, `Descriptors`, `GetState`, `Set`, `Reload`, `Revision`, `Flush`, `IsReadOnly`) et `GameHost.Options` (options `Immediate` appliquées à la session par le chemin des touches cockpit). Façade mince sur la source de chaque option (colonne « Source ») ; aucune règle nouvelle, aucune borne recopiée.
  - Table statique de descripteurs par groupe (un fichier par groupe si la limite de 500 lignes l'impose) ; lecture et écriture par délégués vers la source.
  - Choix dépendants (`session.compound`, `car.*` par véhicule, `session.rubber` par spéciale) recalculés quand `session.vehicle` ou `session.stage` change ; listes en cache entre deux changements.
  - Le verrou de `Open(…, owner: true)` est pris au prompt 05 ; ici `owner` est conservé sans effet.
  - `render.quality` : créer `HostRenderQuality`, `HostSettings.DefaultRenderQuality`, `RenderQuality`, `SetRenderQuality`, `ImportRenderQuality` (`render-settings.json`, modèle `ImportSimulation` ~149) ; `LegacySettingsImporter` importe `render_quality.cfg` par `ImportRenderQuality` (~16, ~53-65) ; `RenderQualitySettings` lit `HostSettings.RenderQuality`, `--quality` restant prioritaire. Résultat attendu : qualité choisie avant ce prompt conservée.
- Fichiers de départ : `src/RacingGame.Host/Options/` (surface du prompt 02), sources de la colonne « Source » du contrat, `src/RacingGame.Host/HostSettings.cs` (~81), `src/RacingGame.Host/GameHost.cs`, `src/RacingGame.Client/Assembly/RenderQualitySettings.cs`, `src/RacingGame.Client/Assembly/LegacySettingsImporter.cs`.
- Ne pas modifier `OptionsScenarios.cs` ni ses valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=options : catalogue|options : écriture|options : équivalence|frontend : réglages|frontière` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : `catalogue` et `équivalence magasins` verts ; `écriture` vert sauf le cas `IsReadOnly` (prompt 05) ; `requête`, `verrou`, `lancement` encore rouges.
