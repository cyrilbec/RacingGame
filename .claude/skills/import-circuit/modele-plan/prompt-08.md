# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md).

Précondition : le plan `finition-{ID}` (étape 3b du skill) est terminé ; sinon `Bloqué (information manquante : phase de finition non faite)`.

Aucune fonctionnalité nouvelle. Correction délicate : la demander à un sous-agent `sonnet`.

1. Documentation : `content/stages/README.md` (section du circuit, commande `-Recipe {ID}`, nombre de circuits), `README.md` racine et toute liste citant les circuits (chercher `long_beach`). `python -I tools/check_docs.py` : aucune erreur nouvelle.
2. `validate-ac-track.ps1 -Stage {ID} -Godot -Capture -Recipes` une dernière fois.
3. Écrire `artifacts/ac-validation/{ID}/essai-final.md` : commandes (`dotnet build RacingGame.sln -c Debug`, puis `Godot_exe\Godot_v4.7.2-stable_mono_win64.exe --path src\clients\RacingGame.Client.Godot`, chemins absolus du worktree) ; essai de 15 minutes (sélecteur, départ, tour sec complet, passages et chrono, vibreurs, herbe et graviers, stands, murs, tour sous la pluie, adversaires, fluidité) ; vues à regarder ; dérogations ; défauts parqués ; chantiers de finition faits, omis ou parqués et `gpu_ms` en Haut ; décisions et retour arrière ; layouts non importés ; non vérifié (suite headless complète, Unreal, volant réel, plein écran) ; droits du mod à vérifier ; réponse attendue : `/import-circuit --retour {ID} réussi` ou la liste des défauts.
4. `git mv docs/plans/{PLAN} docs/plans/<plan finition-{ID}> docs/plans/archives/`, liens corrigés, commit. Ni fusion, ni push, ni rangement.

Réussi si : portes vertes ou dérogées, `essai-final.md` écrit, plan archivé.
