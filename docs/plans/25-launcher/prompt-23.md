# Prompt 23 — Contenu commun dans content/

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-rangement.md](contrat-rangement.md).

- Objectif et périmètre : section « Contenu » du contrat : commit de `git mv` pur ; `tools/content/link-content.ps1` (ou, si « Acquis » du prompt 01 dit « jonction refusée », copie par `sync-assets.ps1` vers le projet Godot, ignorée par git) ; puis commit des corrections de chemins (liste du contrat), vérifié par `rg` sur `RacingGame.Client/vehicles`, `RacingGame.Client/stages`, `RacingGame.Client/surfaces`, `RacingGame.Client\\vehicles` (aucun résultat hors `docs/`, traité au prompt 27).
  - `HostPaths.ResolveContentRoot` : en développement `<racine>/content` (racine trouvée par `RacingGame.sln`) ; Godot et Unreal pointent dessus ; le launcher passe ce dossier dans `{content}`.
  - Résultat attendu : rien ne change en jeu ; headless, Godot et Unreal lisent `content/`.
- Fichiers de départ : ceux de la liste du contrat.
- Scénarios d'itération : `RG_ONLY=options : contenu|architecture|frontière` ; fin de prompt : headless complet (`--vehicles content/vehicles`), build du client, `tools/verify_vehicle.gd` sur un véhicule, `./tools/unreal/import-content.ps1` si Unreal est présent.
- Critère de sortie : aucune donnée de jeu sous `src/` hors jonctions ; contrôles verts.
