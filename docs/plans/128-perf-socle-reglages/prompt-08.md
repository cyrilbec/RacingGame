# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md).

- Objectif : documentation générale, contrôle d'ensemble, archivage. Aucune nouvelle fonctionnalité.
- Fichiers de départ : `docs/ARCHITECTURE.md` (sections « Frontière client » et « Règles »), `docs/contrat-client.md`, `src/RacingGame.Host/README.md`, `src/clients/RacingGame.Client.Unreal/README.md`, `tools/README.md`.
- Documentation (sections ciblées, état actuel sans historique ni numéro de plan) : les préréglages de rendu sont décidés par l'hôte et lus par `rg_host_render_setting_effective` ; `FrameView.RenderSchedule` décide quand rafraîchir rétroviseurs et sonde ; les clients n'ont plus de table de préréglage pour les réglages concernés ; `SceneConstants.SmallSceneryMeters`. Vérifier que le tableau d'API du README de l'hôte, la liste des exports du README Unreal et l'entrée de `perf-unreal.ps1` dans `tools/README.md` sont présents (compléter sinon).
- Contrôle : `./tools/test.ps1 -Palier unit,architecture`, `./tools/test.ps1 -Palier docs`, `python -I tools/check_plans.py`. Pas de `verify.ps1`, de `verify-quick.ps1` ni de suite headless complète : le dire dans le compte rendu. Une correction de code délicate : `Bloqué (échec : …)`, sans la tenter.
- Vérifier chaque ligne du tableau de `contrat-preuves.md` (preuves 1 à 11) : présence de la sortie attendue dans les comptes rendus de l'index, sinon `Bloqué`. Reporter l'essai final (section du contrat) dans l'index sous « Essai en jeu ».
- Archivage selon `docs/plans/README.md` (« Fin de prompt et fin de plan ») : tous les prompts `Fait`, `git mv` du dossier vers `docs/plans/archives/`, liens corrigés, commit.
