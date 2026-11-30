# Prompt 04 — Catalogue d'options

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md).

- Objectif et périmètre : implémenter `OptionCatalog` hors partie (`Open`, `Descriptors`, `GetState`, `Set`, `Reload`, `Revision`, `Flush`, `IsReadOnly`) et `GameHost.Options` (options `Immediate` appliquées à la session par le chemin des touches cockpit). Façade mince sur la source de chaque option (colonne « Source ») ; aucune règle nouvelle, aucune borne recopiée.
  - Table statique de descripteurs par groupe (un fichier par groupe si la limite de 500 lignes l'impose) ; lecture et écriture par délégués vers la source.
  - Choix dépendants (`session.compound`, `car.*` par véhicule, `session.rubber` par spéciale) recalculés quand `session.vehicle` ou `session.stage` change ; listes en cache entre deux changements.
  - Le verrou de `Open(…, owner: true)` est pris au prompt 05 ; ici `owner` est conservé sans effet.
- Fichiers de départ : `src/RacingGame.Host/Options/` (surface du prompt 02), sources de la colonne « Source » du contrat, `src/RacingGame.Host/GameHost.cs`.
- Ne pas modifier `OptionsScenarios.cs` ni ses valeurs ; un attendu faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=options : catalogue|options : écriture|options : équivalence|frontière` ; fin de prompt : headless complet.
- Critère de sortie : `catalogue` et `équivalence magasins` verts ; `écriture` vert sauf le cas `IsReadOnly` (prompt 05) ; `requête`, `verrou`, `lancement` encore rouges.
