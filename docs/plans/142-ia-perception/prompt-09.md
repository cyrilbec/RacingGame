# Prompt 09 — Revue

Modèle : Sonnet, thinking high (revue)

Contrats à lire : [contrat-vue.md](contrat-vue.md), [contrat-planificateur.md](contrat-planificateur.md), [contrat-scenarios.md](contrat-scenarios.md).

- **Objectif.** Relire `git diff feature/ia-course...HEAD` (code seulement, sans `docs/` ni `content/`) et corriger ce qui suit, ou le signaler :
  - signes : gauche et droite entre `DrivableCorridor` (droite positive) et la route (gauche positive), décalage appliqué par `AiDriver`, `GapAhead` modulo ;
  - fils : la vue n'est écrite que par le thread du serveur, avant `CarWorld.Advance` ; aucun fil de travail ne l'écrit ;
  - allocations dans le pas (`Decide`, `Seal`, `Build`, `AiDriver.GetCommand`) et égalité au bit sans `Tactics` ;
  - cas limites : une seule voiture, `selfId` absent, âge négatif ou énorme d'un humain, vitesse nulle, plafond 0 avec la retenue du départ (`StartGateDriver`) et la récupération d'`AiDriver` (`UpdateRecovery`) ;
  - déterminisme : ordre des ex æquo, minuteur déphasé par indice ;
  - textes et XML-docs des types publics.
- **Règles.** Les scénarios et leurs seuils sont intouchables. Une correction de code s'accompagne d'un test qui échoue avant et réussit après.
- **Scénarios d'itération.**
  - `./tools/test.ps1 -Palier unit -Only RaceView`, `-Only TacticalPlanner` ;
  - `-Palier reference -Only PremierVirage`, `-Only HumainCentMs`, `-Only IaRythme` ;
  - `-Only CourseSeizeIa`, une fois, en arrière-plan ;
  - `-Palier unit,architecture`.
- **Critère de sortie.** Corrections commitées, ou « aucune ». Le compte rendu liste les points relevés et ce qui reste ouvert.
