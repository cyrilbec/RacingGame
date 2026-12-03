# Prompt 06 — Catalogue d'options

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md).

- Objectif et périmètre : implémenter `OptionCatalog` (`Open`, `Descriptors`, `GetState`, `Set`, `Reload`, `Revision`, `Flush`, `IsReadOnly`, `IsOwner`, `TryTakeOwnership`, `ReleaseOwnership` ; verrou réel au prompt 07, ici propriétaire par défaut) et `GameHost.Options` avec `ApplyImmediate()` (chemin des touches cockpit et des réglages FFB). Façade mince sur la source de chaque option ; aucune règle nouvelle, aucune borne recopiée.
  - Table statique de descripteurs par groupe (un fichier par groupe si la limite de 500 lignes l'impose) ; lecture et écriture par délégués vers la source. Groupe `ffb` : sur le profil de commandes actif, par les membres de `ControlsService` cités (`SetGain`, `SetFeedbackProcessor`, `SetFeedbackSettings`, `SetForceFeedbackRate`) ou leur magasin hors partie.
  - Choix dépendants (`session.compound`, `car.*`, `session.rubber`) recalculés quand `session.vehicle` ou `session.stage` change ; listes en cache.
  - `render.quality` et `render.display` : `HostRenderQuality`, `HostDisplayMode`, membres de `HostSettings` (`render-settings.json`, modèle `ImportSimulation` ~149) ; `LegacySettingsImporter` importe `render_quality.cfg` par `ImportRenderQuality` ; `RenderQualitySettings` lit `HostSettings.RenderQuality`, `--quality` prioritaire. Qualité choisie avant ce prompt conservée.
- Fichiers de départ : `src/RacingGame.Host/Options/` (surface du prompt 03), sources de la colonne « Source » du contrat, `HostSettings.cs` (~81), `GameHost.cs`, `ControlsService.cs` (~137, ~325-353), `src/RacingGame.Client/Assembly/RenderQualitySettings.cs`, `LegacySettingsImporter.cs`.
- Ne pas modifier les fichiers de scénarios ni leurs valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=options : catalogue|options : écriture|options : équivalence|frontend : réglages|frontière` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : `catalogue` et `équivalence magasins` verts ; `écriture` vert sauf le cas du verrou (prompt 07).
