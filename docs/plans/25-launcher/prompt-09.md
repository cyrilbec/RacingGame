# Prompt 09 — Export Godot : données hors paquet

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-session.md](contrat-session.md).

- Objectif et périmètre : un jeu exporté lit ses données dans `content/` à côté de l'exécutable. `export_presets.cfg` : `include_filter` (~12) vaut aujourd'hui `assets/sky/*,vehicles/*/vehicle.json,vehicles/*/audio/*,stages/*.json,stages/*.bin,stages/*.tscn` ; retirer les données (`vehicles/*/vehicle.json`, `vehicles/*/audio/*`, `stages/*.json`, `stages/*.bin` ; `*` couvre les sous-dossiers `stages/<id>/`), garder le reste. Les `.glb` et textures sont des ressources importées, exportées par Godot sans filtre. Script `tools/export-godot.ps1` : `--export-release "Windows Desktop" <sortie>` avec la console Godot par défaut, puis copie des données dans `<sortie>/content/` en gardant l'arborescence ; code de retour non nul si un fichier attendu manque.
  - Résultat attendu : `<sortie>/RacingGame.exe` démarre, menu de départ peuplé (Imola et Sebring), spéciale jouable.
- Fichiers de départ : `src/RacingGame.Client/export_presets.cfg` (~12), `tools/verify-quick.ps1` (recherche de la console Godot), `tools/README.md`.
- Modèles d'export Godot absents : `Bloqué (modèles d'export absents)` avec la commande d'installation ; ne pas contourner.
- Scénarios d'itération : `RG_ONLY=options : contenu` ; fin de prompt : mêmes scénarios ; lancer le script une fois.
- Critère de sortie : export produit, `content/` complet, exécutable lancé une fois (menu affiché) ; `tools/README.md` cite le script.
