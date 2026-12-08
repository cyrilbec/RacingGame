# Prompt 08 — Scénarios de course IA (écrits d'abord)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-trafic.md](contrat-trafic.md).

- Objectif : écrire les scénarios qui jugent le comportement en course, avec leurs seuils ; ils échouent tant que les prompts 09 et 10 ne sont pas faits (attendu). Aucun code de production.
- Fichiers de départ : `src/RacingGame.Physics.Headless/CourseScenarios.cs` (prompts 06-07, mise en course), `AdversairesScenarios.cs` (« grille IA »), données `content/stages/sebring/ai/mercedes_amg_gt3.json`. Nouveau fichier `src/RacingGame.Physics.Headless/CourseIaScenarios.cs`. Contact « provoqué » : relevé par paire dans `CarContactSolver` (exposer en `internal` un journal de contacts par pas si absent) ; l'initiateur est la voiture dont la vitesse relative projetée sur la normale de contact est la plus grande vers l'autre, ou celle qui change de couloir latéralement vers l'autre.
- Scénarios (Mercedes, Sebring, `RaceSettings` graine 7) :
  - « course IA : départ sans contact provoqué » : 12 IA de forces 0,80 à 1,00, joueur IA force 0,90 en place 6 ; 400 premiers mètres : aucun contact initié par une IA.
  - « course IA : suivi » : 2 IA, la seconde plus rapide (1,00 contre 0,80), dépassement interdit (couloir étroit simulé : couloir réduit à 3 m) : écart temporel jamais < 0,25 s, aucun contact.
  - « course IA : dépassement d'un plus lent » : 1,00 derrière 0,80 sur 3 tours : au moins un dépassement, aucun contact provoqué par le dépasseur.
  - « course IA : défense » : 0,95 devant 1,00 : au plus un changement de couloir défensif par ligne droite.
  - « course IA : course complète » : 12 IA, 3 tours : toutes classées (arrivée ou abandon), ordre final corrélé à la force (Spearman ≥ 0,6), aucun abandon par contact provoqué.
  - « course IA : déterminisme » : « course complète » en séquentiel puis avec 4 travailleurs : classement et temps identiques au bit près.
- Scénarios d'itération : `RG_ONLY=course IA` (échecs attendus, vérifier qu'ils échouent pour la bonne raison et non par exception).
- Critère de sortie : scénarios compilés et enregistrés ; leurs échecs actuels listés dans « Acquis ».
