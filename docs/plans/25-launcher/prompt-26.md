# Prompt 26 — Export Godot : données hors paquet

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-rangement.md](contrat-rangement.md), [contrat-session.md](contrat-session.md).

- Objectif et périmètre : section « Export Godot » du contrat : `export_presets.cfg` sans les données, script `tools/godot/export-godot.ps1`, jeu exporté qui lit `content/` à côté de l'exécutable (`HostPaths.ResolveContentRoot`) ; profil Godot du launcher capable de pointer sur un exécutable exporté (`Arguments` sans `--path`).
  - Résultat attendu : `<sortie>/RacingGame.exe -- --session x.json` démarre la spéciale ; lancé depuis le launcher, Échap fonctionne.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/export_presets.cfg` (~12), `tools/verify-quick.ps1` (recherche de la console Godot), `tools/README.md`.
- Modèles d'export Godot absents : `Bloqué (modèles d'export absents)` avec la commande d'installation ; ne pas contourner.
- Scénarios d'itération : `RG_ONLY=options : contenu` ; fin de prompt : mêmes scénarios ; script lancé une fois.
- Critère de sortie : export produit, `content/` complet, exécutable lancé une fois depuis le launcher ; `tools/README.md` cite le script.
