# Prompt 11 — Suppression de l'ancienne suite

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-projets.md](contrat-projets.md).

- **Condition** : `RG_LIST=1` (suite et `--bench`) ne liste plus que les libellés `retire:gel` de l'inventaire. S'il en reste d'autres, rendre `Bloqué (libellés restants : …)` sans rien supprimer.
- **Objectif** : supprimer `src/RacingGame.Physics.Headless`, `tools/rg-only-*`, `tools/headless-proof.ps1`, `tools/compare-headless.ps1` ; créer `tools/test-passes.ps1` ; mettre à jour tous les appelants. Étapes 1 à 6 de « Suppression de l'ancienne suite » du contrat.
- Fichiers de départ : `src/RacingGame.Physics.Headless/` (données `testdata/`, `targets/`, `replays/`, `variants/`), `RacingGame.sln`, `src/ProjectGraph.props`, `src/GardeFous.targets`, `src/determinisme-adaptateurs.txt`, `src/RacingGame.Analyzers/SimpleRulesAnalyzer.cs` (`SimpleRulesAnalyzer`, règle RG2001), `tests/RacingGame.Analyzers.Tests/SimpleRulesAnalyzerTests.cs`, `tools/test.ps1`, `tools/verify.ps1`, `tools/verify-quick.ps1`, `tools/plan-finish.ps1`, `tools/headless-proof.ps1` (passes et burners : modèle de `test-passes.ps1`). Le sous-agent complète par le grep du contrat, rien d'autre.
- **Points fins** : les garde-fous MSBuild (RG0008 exemption, sonde, `ProjectGraph.props`) se vérifient par le build de `RacingGame.sln` et par `./tools/test.ps1 -Palier architecture -Only Gardes` si un test porte ce nom ; l'exemption RG2001 de Headless disparaît et son test est ajusté (message d'erreur), sans autre changement de règle ; si l'écriture sous `.claude/skills/` est refusée, le dire dans le compte rendu (`Bloqué` pour ce seul fichier) et finir le reste.
- **Ne pas** : modifier un test, un seuil ou une référence ; supprimer `verify*.ps1`.
- **Contrôles** : ceux de l'étape 6 du contrat, plus `./tools/test.ps1 -Palier reference -Only Invariants` et `-Palier e2e -Only Socle` ; `tools/test-passes.ps1 -Palier unit -Passes 1` (une passe d'essai, avec `-Only Socle` si le script le permet) ; chaque appelant de l'étape 5 lancé une fois ou lu.
- **Critère de sortie** : commit `chore(plan 127): suppression de l'ancienne suite headless`. Acquis : appelants mis à jour (liste), données déplacées (dossier → destination), signature de `tools/test-passes.ps1`.
