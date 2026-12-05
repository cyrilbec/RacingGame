# Contrat — déroulé d'un arbre

Lu par les prompts 02 à 05. `<id>` : l'essence du prompt.

## Photos

Dossier `C:\Projets\RacingGame-ressources\references\arbres\<id>\` (hors dépôt, fourni par l'utilisateur). Vide ou absent : s'arrêter avec `Bloqué (information manquante : déposer les photos de <id> dans ce dossier)`, sans rien modifier. Les lire toutes, puis écrire en tête du module `species/<id>.py` 5 lignes de morphologie : port, tronc, charpente, feuille, écorce.

## Construction

1. Au début, dans le worktree : `git merge main`.
2. Écrire le module et ce qui manque au socle.
3. `./tools/content/blender/vegetation/build-vegetation.ps1 -Species <id>`.
4. Juger la planche `artifacts/vegetation/<id>-planche.png` contre les photos. 3 itérations au plus, 3 défauts notés à chacune. Aucune capture en jeu.
5. `dotnet build RacingGame.sln -c Debug`, import Godot (`Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe --headless --path src/clients/RacingGame.Client.Godot --import`), relancer le lanceur s'il signale une texture sans `.import`, réimporter.
6. `./tools/godot/verify-vegetation.ps1` : les 4 circuits réussissent.
7. Ligne de l'essence dans le tableau de `tools/content/blender/vegetation/README.md`.
8. Commit sur la branche, chemins explicites (modules, `species.json`, README, PNG et `.import` de l'essence).

## Livraison dans `main` (demande de l'utilisateur)

Dans `C:\Projets\RacingGame`, seulement si les étapes ci-dessus ont réussi :

1. Exiger la branche `main` et `git status --short` vide, puis `git pull --ff-only racinggame-github main`. Sinon : `Bloqué (échec : dépôt principal occupé)`, sans rien forcer.
2. `git merge --no-ff feature/arbres-hd`.
3. Copier les `<id>_v0.glb` à `_v2.glb` du worktree vers `content/vegetation/<id>/`.
4. `./tools/content/sync-assets.ps1 -Check` : exactement ces 3 fichiers en `DIFFERE`. Tout autre écart : s'arrêter. Puis `./tools/content/sync-assets.ps1 -Collect`.
5. `dotnet build RacingGame.sln -c Debug`, import Godot (commande ci-dessus), puis `git push racinggame-github main`.

## Compte rendu

En plus de la forme du lancement : chemin absolu de la planche, triangles par niveau, `heightM` et `crownRadiusM` des variantes, résultat des contrôles, livraison faite ou non.
