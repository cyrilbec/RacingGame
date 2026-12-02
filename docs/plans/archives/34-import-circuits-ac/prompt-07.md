# Prompt 07 — Conversion de Sebring

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-commande.md](contrat-commande.md).

- Objectif : livrer le package `sebring` avec la commande unique.
- Commande : `./tools/assetto_corsa/import-ac-track.ps1 -Track C:\Projets\RacingGame-ressources\ac_tracks\rt_sebring -Layout raceday -Id sebring -Name "Sebring International Raceway"` (sans `-MaxTexture` : textures en taille d'origine, aucune réduction autorisée), plus `-SkipMaps` seulement si l'« Acquis » du prompt 04 le demande (alors construire quand même la carte de drainage : `--build-drainage-map --stage sebring` en headless, comme à l'étape 4 du contrat).
- Échec d'une étape : `Bloqué (échec : <étape>, <message>)`, sans contournement.
- Contrôles : `git status --short` ne montre que `src/RacingGame.Client/stages/sebring/` avec `stage.json`, `route.json`, `terrain.bin`, `obstacles.json`, `attribution.json`, `rubber.bin`, `water.bin`, `materials.json` (si présent) ; aucun `.glb`, `.png`, `.jpg`. `stage.json` contient les blocs `rubber` et `water`. `terrain.bin` > 50 Mio : le signaler dans les « Acquis » (décision à l'utilisateur), sans rien changer.
- Validation : `./tools/verify-quick.ps1 -HeadlessOnly` (les trois contrôles génériques de `verify.ps1` couvrent maintenant Sebring).
- Critère de sortie : commit des fichiers listés ; « Acquis » : longueur de route, nombre d'avertissements, tailles GLB et `terrain.bin`, durée totale de la commande.
