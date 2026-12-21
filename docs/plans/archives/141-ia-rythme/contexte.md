# Chantier « IA de course, plan 1 : rythme » — contexte

Conception du plan : faits établis, constats et décisions. Aucun prompt ne lit ce fichier. Le cadrage fait foi : [cadrage-ia-course.md](../../etudes/cadrage-ia-course.md), décidé le 2026-12-21. Il donne l'option B, le découpage en 3 plans et l'état existant.

## Faits établis (2026-12-21)

- **IA locales immobiles dans le jeu livré.** `GameHost.AiOpponentFactory` rend `ParkedDriver` quand `HostOptions.OpponentCapability` est nul, et seul `RacingGame.Harness` la renseigne. Vérifié par recherche dans `src/`, harnais exclu.
- **Format inadapté.** `OptimalTrajectory` sert la méthode `Trajectory` (vitesses cibles et anticipation) et n'a pas de `SpeedScale`. Le résultat de la méthode `Learning` (`OptimalLapResult` : `LineOffsets`, `SpeedScale`, `Pace`, `CorridorOptions`) n'a aucun format de fichier : d'où `LearnedLine`.
- **Modèle différent.** `LapSimulation.Run` roule avec le modèle du joueur, à la fréquence de `PhysicsSession` et avec toute la brosse. En course, une IA roule avec le modèle des adversaires (`PhysicsModelRevision.OpponentHz` = 550 Hz, `OpponentElementCount` = 10). Une vitesse apprise sur le premier modèle peut ne pas tenir sur le second.
- **Budget en temps.** `OptimalLapOptions.MaxSeconds` (120 s par défaut) rend la recherche dépendante de la machine si ce budget est atteint.
- **Aspiration.** La physique la modélise déjà (`AeroWakeField`) : c'est au plan 3 de l'exploiter.

## Décisions

- **Modèle d'apprentissage (2026-12-21).** Les lignes s'apprennent et se valident sur le modèle des adversaires (`LapRunOptions.OpponentModel`), celui qu'elles conduiront en course. Le prompt 01 mesure l'écart avec le modèle du joueur.
- **Marge par validation (2026-12-21).** L'outil valide chaque ligne sur 5 tours lancés. En cas d'échec, il retire 1 % de rythme, jusqu'à 3 fois. Le fichier garde le rythme validé : c'est la marge du niveau 100.
- **Niveaux (2026-12-21).**
  - Écart visé : niveau 0 = +10 %, niveau 100 = 0 %, puis personnalité de 0 à +0,8 % et variation d'un tour à l'autre.
  - La conversion écart → rythme utilise la sensibilité S mesurée au prompt 01 (r(f) ≈ 1 + S·(1 − f)).
- **Personnalités (2026-12-21).** Elles sont tirées par SplitMix64, sans fonction transcendante ni état partagé : identiques d'une machine à l'autre. Graine fixe 1 dans le launcher, réglable sur le serveur dédié.
- **Fraîcheur des fichiers (2026-12-21).** Un fichier périmé passe au repli avec un `AVERT` à l'exécution. Le test de fraîcheur avertit sans échouer, parce que les calibrages de véhicules sont fréquents.
- **Essai en jeu.** Sans perception (plan 2), 8 IA de rythmes différents se touchent : l'essai du rythme se fait avec 1 IA, et celui de la variété avec 8, contacts attendus.
- **Plans suivants.** Ce plan prépare la place d'un planificateur tactique. `DriverPersonality.Aggression` est tiré dès maintenant, inutilisé jusqu'aux plans 2 et 3, pour que les personnalités ne changent pas d'un plan à l'autre.
