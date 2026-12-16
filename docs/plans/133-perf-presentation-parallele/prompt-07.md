# Prompt 07 — Mesure A/B et banc de cadence

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-preuves.md](contrat-preuves.md) (critères 8 et 9), [contrat-conception.md](contrat-conception.md) (section A).

- Objectif : mesurer le gain réel du pipeline dans le jeu, vérifier que la cadence temps réel n'est pas touchée, et livrer le réglage activé ou, faute de gain, désactivé par défaut.
- Fichiers de départ : `tools/godot/perf-ablation.ps1` (`-Set`, `-MainThread`), `src/RacingGame.Host/Options/RenderSettingTable.cs` (`RenderSettingTable.Effective`), `artifacts/perf-presentation/mesure.md` (valeur de `G`).
- Étapes (exclusif machine : `qwinsta` montre `>console`, aucun autre Godot ouvert, jamais en fermer un ; attente bornée de 10 min en arrière-plan, sinon `Bloqué (échec : machine occupée)`) :
  1. Compiler (`dotnet build RacingGame.sln -c Debug`). Lancer dans l'ordre A B A B : `./tools/godot/perf-ablation.ps1 -MainThread -Seconds 40 -NoBuild -Set presentation_threading=0`, puis `=1`, puis `=0`, puis `=1`. Relever pour chaque passage médiane de `FIL process`, médiane et p99 de `FIL image`, `FIL pas physiques par image` ; médiane des deux passages par réglage.
  2. Banc (critère 9) : le même `./tools/test.ps1 -Palier bench -Only "Fréquences temps réel par défaut|temps réel : pire cas du retard"` d'abord sur le commit de synchro (`artifacts/perf-presentation/synchro.md`) dans un worktree jetable (`git worktree add --detach E:\Projets\RacingGame-base133 <synchro>`, compilation, banc, `git worktree remove` ; jamais `git stash`), puis sur HEAD ; un `AVERT` : second passage au repos ; comparer fréquences (`~`, 1 %) et pire retard.
  3. Appliquer la règle du critère 8. Faute de gain, ou `AVERT` de cadence confirmé : `RenderSettingTable.Effective` rend 0 pour `PresentationThreading` dans tous les préréglages, `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants à ignorer), commit (`feat(rendu): présentation parallèle désactivée par défaut, gain non confirmé`). Sinon aucun changement de code.
  4. Écrire `artifacts/perf-presentation/final.md` (tableau A/B, banc, décision) et compléter la section « perf-presentation-parallele » de `E:\Projets\RacingGame\artifacts\campagne\perf-affichage\mesures.md`.
- Compte rendu : médianes `process` et `image` avec 0 et avec 1, p99, pas physiques par image, banc (`AVERT` ou non), décision (activé ou désactivé par défaut), lignes « Acquis ».
- Critère de sortie : critères 8 et 9 remplis ; `Fait` dans les deux décisions.
