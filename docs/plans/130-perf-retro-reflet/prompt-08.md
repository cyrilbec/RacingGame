# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md).

- Objectif : documentation générale, contrôle d'ensemble, archivage. Aucune nouvelle fonctionnalité.
- Fichiers de départ : `docs/ARCHITECTURE.md` (« Frontière client »), `src/clients/RacingGame.Client.Godot/Track/README.md`, `src/clients/RacingGame.Client.Unreal/README.md`, `docs/portage-moteur.md`, `tools/README.md`, `tests/godot/README.md`.
- Documentation (sections ciblées, état actuel sans historique ni numéro de plan) : les rétroviseurs des deux clients suivent `FrameView.RenderSchedule.MirrorsDue`, la sonde de Godot `ProbeDue`, `MirrorContent` et `MirrorShadows` sont décidés par l'hôte et lus par les clients, `SceneConstants.SmallSceneryMeters` sert au masque ; options `-Probe` et ablations de `perf-ablation.ps1` ; test `verify_mirror_schedule.gd`. Compléter seulement ce qui manque après les prompts 03 à 06.
- Contrôle : `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants), `./tools/test.ps1 -Palier docs`, `python -I tools/check_plans.py`, `python -I tools/check_docs.py`. Pas de `verify.ps1`, de `verify-quick.ps1` ni de suite headless complète : le dire dans le compte rendu. Une correction de code délicate : `Bloqué (échec : …)`, sans la tenter.
- Vérifier chaque ligne du tableau de `contrat-preuves.md` (preuves 1 à 14) : sortie attendue présente dans l'index (Acquis) ou dans les comptes rendus, sinon `Bloqué`. Preuve 13 : `git diff --name-only campagne/perf-affichage...HEAD`. Reporter l'essai final (section du contrat) dans l'index sous « Essai en jeu ».
- Archivage selon `docs/plans/README.md` (« Fin de prompt et fin de plan ») : tous les prompts `Fait`, `git mv` du dossier vers `docs/plans/archives/`, liens corrigés, commit.
