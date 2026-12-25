# Chantier « IA de course, plan 2 : perception et évitement » — contexte

Conception du plan : faits établis, constats et décisions. Aucun prompt ne lit ce fichier. Le cadrage fait foi : [cadrage-ia-course.md](../../etudes/cadrage-ia-course.md), décidé le 2026-12-21 (plan 2 sur 3). Les acquis du plan 141 sont dans son archive (`docs/plans/archives/141-ia-rythme/index.md`).

## Plan empilé (2026-12-21)

Le plan 141 (rythme) est terminé mais pas fusionné : il attend l'essai en jeu de l'utilisateur. Sur demande explicite, ce plan s'écrit quand même, sur la branche `feature/ia-perception` partie de `feature/ia-course`.
- Fusion : `feature/ia-course` d'abord, puis cette branche. Les revues comparent à `feature/ia-course` tant que le plan 141 n'est pas fusionné, à `origin/main` ensuite.
- Les symboles du plan 141 (`AiDriver.Style`, `AiRoster`, `AiLineSource`, `CarWorld`, `OpponentCadenceSource`, `IaRythmeScenarios`) existent déjà sur la branche. Ils ont été vérifiés par recherche dans `src/` le 2026-12-21.

## Faits établis (2026-12-21)

- **Aucune perception.** `AiDriver.GetCommand` ne lit que `DriverObservation.Kinematics` ; `CarWorld.StepOpponent` construit cette observation à partir de la seule voiture. Les IA ne se voient pas entre elles et ne voient pas les humains.
- **Compteur de contacts existant.**
  - `CarWorld.ContactCount` : nombre de paires en contact fermant résolues par `ResolveContacts`, cumulé à chaque pas depuis `Reset`. Il ne compte que les paires IA contre IA.
  - `PhysicsSession.CarContactCount` : `CarWorld.ContactCount` plus les contacts avec les « fantômes » ; c'est le compteur utilisé par `PelotonScenarios`, `ParticipantsScenarios` et `VerificationToursScenarios`.
  - Aucun compteur ne donne l'identité des paires, ni des épisodes : le plan définit son propre comptage par épisodes (`contrat-scenarios.md`).
- **Les IA tournent dans le monde des IA du serveur.** `AiWorld.Advance` avance `CarWorld` (pilotes en grappes sur des fils de travail, voir `CarWorld.Workers.cs`), puis résout les contacts. Les humains ne sont connus que de `RaceServer` : `OnCarState` garde le dernier `CarStateMessage` de chacun (`_state`), avec `Header.EmitStep`. L'âge d'un humain est donc le pas du serveur moins `EmitStep`.
- **Un pilote ne lit rien d'autre que son observation.** Une vue partagée doit donc lui être liée comme l'eau l'a été au plan 141 (`BindTrackState`), et écrite par le thread du serveur avant `CarWorld.Advance`, jamais pendant : les fils de travail la lisent sans verrou.
- **Repère des décalages.** Les décalages d'une ligne de `DrivableCorridor` (`Point`, `LowerOffset`, `UpperOffset`) sont positifs à **droite** ; `RoadFrame.AtOffset` et `AiDriver.OffLineMeters` sont positifs à **gauche**. Une erreur de signe ici envoie les voitures dans le mur : le plan fixe un repère unique (route) et le teste.
- **Grille de départ de la production.** `GridSpawns.Behind` (rangées de 2 voitures à 8 m, colonnes à ±2 m) : c'est elle que le jeu utilise, et le scénario de course s'en sert.
- **Banc.** `AdversairesScenarios.CircuitLoad` (31 adversaires, dispositions « réparti », « peloton », « course », 1 000 et 2 000 Hz) porte la mesure de coût et l'exigence de 0 octet ; elle est appelée par `RealtimeAdversaireTests` du projet `RacingGame.Bench`. Elle compose des `AiDriver` sans style : le plan ajoute une disposition avec la grille d'IA complète.

## Décisions prises sans l'utilisateur (à valider)

- **D1. Repère unique : la route.** Station (m le long de `StageSetup.Course.Road`) et décalage latéral positif à gauche. Chaque pilote convertit sa ligne dans ce repère à la construction (tableaux alloués une fois).
- **D2. Cadence.** La vue est reconstruite toutes les `max(SubStepsPerBatch, Hz / 100)` pas (10 ms à 1 000 Hz, 10 ms à 2 000 Hz), par le thread du serveur, avant `CarWorld.Advance`. Le planificateur de chaque pilote décide toutes les 50 ms, avec un déphasage de 3 ms par participant. Si le banc donne un `AVERT`, le prompt 08 allonge ces périodes avant tout autre remède.
- **D3. Voisinage borné.** Une voiture ne regarde que 6 voisins au plus de chaque côté dans l'ordre de l'anneau des stations, à moins de 120 m.
- **D4. Humains.** Extrapolation à vitesse et vitesse de lacet constantes sur l'âge de l'échantillon, plafonnée à 0,5 s ; l'incertitude de position élargit la marge latérale (formule dans `contrat-vue.md`). Les IA ont un âge nul.
- **D5. Périmètre tactique.**
  - Le plan 2 suit (plafond de vitesse de suivi) et évite : décalage latéral pour contourner une voiture lente ou arrêtée, et pour laisser la place à une voiture à côté.
  - Il ne dépasse pas une voiture qui roule à un rythme comparable : choix du côté, aspiration, freinage retardé, défense et drapeaux sont au plan 3.
- **D6. Agressivité.** `DriverPersonality.Aggression` (tirée dès le plan 141) ne sert ici qu'à la distance de suivi : 0,45 s à 0 et 0,25 s à 1.
- **D7. Interrupteur.** `AiRoster` reçoit un paramètre `avoidance` (vrai par défaut), sans option du launcher ni du serveur dédié. Sans lui, les pilotes restent ceux du plan 141 au bit près.
- **D8. Mesure avant seuils.** Le prompt 01 mesure les contacts et les pertes de contrôle avec les IA du plan 141, puis fixe les seuils par les formules de `contrat-scenarios.md`.
- **D9. Le « joueur » des scénarios est une voiture pilotée par un `AiDriver` sans perception, placée en pole.** Il joue le rôle d'un humain : les IA doivent l'éviter sans qu'il les évite. Il passe par le même chemin que les humains du serveur (état reçu, âge, extrapolation).
- **D10. Coût des courses.** Une course de 16 IA sur 5 tours à Sebring simule environ 750 s avec 17 voitures : la mesurer au prompt 01 avant de fixer le palier. Les prompts itèrent sur le premier tour (`-Only PremierVirage`), la course complète n'est lancée qu'à la revue et à la finalisation, en arrière-plan.

## Pré-mortem : causes et contre-mesures

| Cause d'une déception | Contre-mesure |
|---|---|
| Les IA s'évitent mal : zigzag, ou arrêt derrière une voiture à l'arrêt, ou contact au premier virage. | Scénarios de course (`contrat-scenarios.md`) avec seuils tirés de la mesure du prompt 01 ; essai en jeu à 8 à 16 IA. |
| Les IA ralentissent trop en peloton. | Seuil de rythme : médiane des tours 2 à 5 au plus 5 % au-dessus de celle des relais seuls. |
| L'humain en réseau est vu avec retard : une IA le heurte. | Âge de l'échantillon et extrapolation dans la vue ; incertitude ajoutée à la marge ; scénario à 100 ms et tests numériques de l'extrapolation. |
| La vue coûte trop cher avec 31 IA. | Construction toutes les 10 ms, voisinage borné, ordre par tri par insertion ; banc 1 000 et 2 000 Hz sans `AVERT` ; 0 octet dans le pas. |
| Les scénarios existants changent. | Sans `Tactics`, aucune vue n'est construite (`CarWorld.WantsRaceView` faux) et `AiDriver` suit le même chemin de calcul : égalité au bit, vérifiée par `Determinisme`, `CourseConforme`, `HoteReference`, `AiOptimalReplay` et `IaRythme`. |
| Un décalage latéral envoie la voiture dans le mur ou hors piste. | Limites du couloir converties dans le repère de la route, avec une marge de 0,5 m ; test de signe ; décalage plafonné à 3 m. |
| Une propriété prévue pour un prompt ultérieur manque à l'objet qui la porte (cas de `BindsWetGrip`, plan 141). | La vue est créée dans `LocalRaceComposer.ComposeAi`, que tous les chemins appellent (dont `NetworkRig`), et non chemin par chemin ; le prompt 05 rappelle en outre la pose de `Tactics` dans `AiRoster`. |
