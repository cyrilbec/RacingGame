# Prompt 06 — Revue du pipeline

Modèle : Sonnet, thinking high (revue : courses de données, repli, zéro allocation)

Contrats à lire : [contrat-conception.md](contrat-conception.md) (sections D et E), [contrat-preuves.md](contrat-preuves.md) (critères 5 à 7).

- Objectif : relire le diff du pipeline et corriger ou signaler les défauts de la liste de revue. Les tests de `PresentationParalleleTests.cs` et leurs seuils sont intouchables.
- Fichiers de départ : `git diff <synchro>..HEAD` (hash dans `artifacts/perf-presentation/synchro.md`) limité à `src/RacingGame.Host/` ; `src/RacingGame.Host/Presentation/PresentationPipeline.cs`, `src/RacingGame.Host/Presentation/PipelinedBlocks.cs`, `src/RacingGame.Host/GameHost.Pipeline.cs`, `src/RacingGame.Host/GameHost.Tick.cs`, `src/RacingGame.Host/Presentation/BackgroundWorker.cs`.
- Étapes :
  1. Passer en revue les 8 points de la section E, un par un, avec la preuve (nom du symbole ou résultat de `rg`) dans une note `artifacts/perf-presentation/revue.md` ; revérifier par `rg` les critères B1 à B4 de chaque module marqué `Worker` (surtout l'usage de la classe hors de son fichier).
  2. Corriger chaque défaut par le plus petit changement ; défaut qui impose de retirer un module de la liste Worker : le remettre `Main`, adapter la liste et la constante de `PresentationParalleleTests.cs` (seule modification de test admise, et la dire).
  3. Si le code a changé : `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants à ignorer).
- Compte rendu : points conformes, défauts corrigés (fichier, raison), défauts signalés non corrigés, modules retirés.
- Critère de sortie : les 8 points sont conformes ou le défaut restant est signalé en tête du compte rendu ; critères 5 à 7 toujours remplis. Commit des corrections éventuelles.
