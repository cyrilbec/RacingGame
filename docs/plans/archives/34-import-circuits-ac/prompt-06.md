# Prompt 06 — Commande unique d'import

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-commande.md](contrat-commande.md), [contrat-rapport.md](contrat-rapport.md).

- Objectif : écrire `tools/assetto_corsa/import-ac-track.ps1` selon la section « Commande unique » du contrat. PowerShell 5.1 (pas de `&&`, `??`, ternaire), UTF-8 avec BOM, messages en français.
- Fichiers de départ : `tools/verify.ps1` (`Measure-Step` et `Invoke-Checked` : reprendre le style, ne pas importer le fichier) ; `tools/sync-assets.ps1` (~l.65-68 pour le calcul du magasin). Ne rien lire d'autre.
- Essai sur le mini-mod : `python -I -c "import sys; sys.path.insert(0, 'tools/assetto_corsa'); import ac_track_fixture as f, pathlib; print(f.build_mod(pathlib.Path(r'<tmp>')))"`, puis `./tools/assetto_corsa/import-ac-track.ps1 -Track <dossier rendu> -Id essai_ring -SkipMaps`. Code 0, résumé lisible, `essai_ring.glb` relié depuis le magasin. Vérifier aussi qu'un second lancement sans `-Force` est refusé (code 1).
- Nettoyage obligatoire : supprimer `src/RacingGame.Client/stages/essai_ring` dans le worktree et dans le magasin de ressources (`<magasin>/src/RacingGame.Client/stages/essai_ring`), ainsi que `artifacts/ac-import/essai_ring`. `git status --short` ne montre que le script.
- Les cartes (étape 4) ne s'essaient pas sur le mini-mod (anneau trop simple pour le tour IA) : elles le seront au prompt 07.
- Validation : `./tools/verify-quick.ps1 -HeadlessOnly`.
- Critère de sortie : essai réussi, refus sans `-Force` vérifié, arbre propre.
