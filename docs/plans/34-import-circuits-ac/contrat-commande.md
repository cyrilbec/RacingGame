# Contrat — commande unique et rangement des ressources

Lu par les prompts 05, 06, 07 et 08.

## Rangement (prompt 05)

- Ressources d'un circuit importé hors git : `src/RacingGame.Client/stages/*/*.glb` (déjà ignoré par `*.glb`) et `src/RacingGame.Client/stages/*/materials/*.png`, `*.jpg` (à ajouter à `.gitignore`, sous le commentaire « Ressources lourdes »). Les `.import` de Godot et `materials.json` restent suivis.
- `tools/sync-assets.ps1` : ces textures deviennent des candidats de `-Collect` et sont reliées comme les `.glb` (même magasin, même chemin relatif). Règle par chemin, pas par extension globale : une image ailleurs dans `src/` n'est pas concernée.
- Magasin : `<parent du dépôt principal>/<nom du dépôt principal>-ressources`, calculé comme `sync-assets.ps1` (~l.65-68, `git rev-parse --git-common-dir`).

## `tools/assetto_corsa/import-ac-track.ps1` (prompt 06)

Paramètres : `-Track <dossier>` (obligatoire), `-Layout`, `-Id`, `-Name`, `-Mode` (`auto`), `-Axis`, `-SurfaceMap`, `-MaxTexture` (0 = taille d'origine), `-SkipMaps`, `-Force`, `-ImportGodot`. Lancé depuis n'importe où : tous les chemins partent de `git rev-parse --show-toplevel`.

Étapes, chacune chronométrée (`<étape> : <n> s`), arrêt au premier échec avec code 1 et message nommant l'étape :

1. **Identifiant** : `-Id`, sinon nom du dossier en minuscules, `[^a-z0-9_-]+` → `_`, `_` retirés aux bouts (règle de `import_ac_track.py` ~l.489). Refus si `stages/<id>/stage.json` existe sans `-Force`.
2. **Import** : `python -I tools/assetto_corsa/import_ac_track.py <Track> --id <id> --max-texture <n> --report artifacts/ac-import/<id>/report.json` (+ options transmises si fournies). Sortie complète dans `artifacts/ac-import/<id>/import.log`, seules les lignes `AVERTISSEMENT` affichées.
3. **Headless** : `dotnet build src/RacingGame.Physics.Headless -c Release -v q -nologo`, puis `$h` = `dotnet src/RacingGame.Physics.Headless/bin/Release/net10.0/RacingGame.Physics.Headless.dll --vehicles src/RacingGame.Client/vehicles --stages src/RacingGame.Client/stages`.
4. **Cartes** (sauf `-SkipMaps`) : `$h --build-drainage-map --stage <id>`, puis `$h --build-rubber-map --stage <id>`. Échec : message proposant `-SkipMaps`.
5. **Contrôle** : `$h --stage <id>`, code de retour 0 exigé.
6. **Rangement** : chaque fichier de `stages/<id>/*.glb` et `stages/<id>/materials/*.png|*.jpg` est copié dans le magasin au même chemin relatif (dossiers créés), supprimé localement, puis `tools/sync-assets.ps1` (sans argument) recrée les liens. Vérifier ensuite que chaque fichier existe à son chemin d'origine.
7. **Godot** (si `-ImportGodot`) : `$env:RACINGGAME_GODOT`, sinon `Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe`, avec `--headless --path src/RacingGame.Client --import` ; lignes `ERROR` affichées (10 au plus).
8. **Résumé** (15 lignes au plus), lu dans `report.json` : id, layout, mode, longueur de route, faces par matériau, nombre de boîtes, nombre d'avertissements et les 5 premiers, tailles (GLB, `terrain.bin`, `materials/` cumulé) en Mio, durée de chaque étape, chemin du rapport, rappel « essai en jeu avant livraison ».

Code de retour 0 seulement si toutes les étapes demandées ont réussi.
