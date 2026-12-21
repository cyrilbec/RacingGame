# Chantier « multijoueur unifié, plan 2 : directeur de course complet » — index

Orchestrateur : Haiku, thinking low

Objectif : des courses en tours avec départ arrêté à 5 feux, classement en direct et final, drapeaux et pénalités, affichés dans le HUD des deux clients ; le fantôme du meilleur tour en contre-la-montre ; les mesures 4 et 5 de la fiche. La partie libre reste identique au bit près ([cadrage](../../etudes/cadrage-multijoueur-unifie.md), [contexte](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 137-multijoueur-directeur

## Règles communes

- Branche `feature/multijoueur-directeur`, empilée sur `feature/multijoueur-unifie` (plan 1, non fusionné) : la revue compare à cette branche.
- Avec 0 tour (partie libre), la simulation est identique au bit près : `CourseConforme` et `Determinisme` passent sans régénération.
- Aucune allocation ni verrou dans le pas, ni allocation par `Tick` (hors fichier du fantôme). La course vit dans le serveur, reçue par la connexion ; les clients ne font que dessiner `FrameView`.
- Les tests des contrats et `CourseTroisToursScenarios` (après le prompt 04) sont intouchables : un écart est un `Bloqué (échec : …)`.
- Validation : à chaque prompt, ses tests avec `-Only` puis `-Palier unit,architecture`. Paliers entiers `reference` et `e2e` à la finalisation.

## Contrats figés

- [contrat-mesures.md](contrat-mesures.md) : coût du rollback, rapport de déterminisme entre machines.
- [contrat-directeur.md](contrat-directeur.md) : format, phases, feux, retenue des IA, progression, classement, arrivée, pénalités, drapeaux, message de classement.
- [contrat-affichage.md](contrat-affichage.md) : statut de course dans la session, textes du HUD, `FrameView.Race`, disposition des clients.
- [contrat-fantome.md](contrat-fantome.md) : trace, fichier, lecture, `FrameView.Ghost`, rendu translucide.

## Acquis

- Prompt 01 : c ≈ 88-130 µs/pas (restauration comprise), Dimm = 3 à 4 pas ; état de session ≈ 27 Mo contre 8 Ko pour le solveur seul, donc le rollback UDP doit restaurer le solveur seul ou étaler (k(100) = 11 lots).
- Prompt 01 : `dotnet run --project src/RacingGame.DevTools -c Release -- --determinism-report <fichier>` (≈ 1 min 45 s) ; comparer hors `env.*` ; Linux x64 à mesurer avant le plan 4.
- Prompt 02 : `new RaceDirector(new RaceFormat(laps), course, rate)` ; `Director.Gate` (RaceStartGate, null en partie libre) lue par `StartGateDriver` ; pas relatif s = step - premier pas + 1 ; `FirstLightStep` = 2 x Hz, `StartStep` = 7 x Hz ; `RaceDirector()` sans argument = partie libre (AddOpponent, bancs).
- Prompt 02 : les tests du directeur construisent un StageCourse par réflexion sur son constructeur interne (circuit circulaire de 64 points, rayon 90 m = bouclé).
- Prompt 03 : le serveur appelle `Director.Observe(participant, Vector2)` avant `OnStep` (joueur = dernier `CarStateMessage`) ; le suivi est dans `RaceTracker` (tableaux préalloués, marques de 50 m, tri par insertion). `Director.Standings` (`StandingsPool`) est créé au premier pas et la session rend les créneaux (prompt 05).
- Prompt 03 : pour le prompt 04, `AddWarning` et `AddPenaltyMs` existent déjà sur le directeur ; `LocalFlags` est à 0 et `RaceFlags` est défini dans Standings.cs. Le banc de test est `tests/RacingGame.Race.Tests/RaceRig.cs` (circuit bouclé de 200 points, `Step` et `StepRaw` sans allocation).

- Prompt 04 : `Director.Observe(i, pos, vitesse, partHorsPiste)` ; longueur d'un tour = `RaceDirector.LapLength` (Finish − Start si les repères coïncident, sinon `Road.Length`) ; le scénario `CourseTroisToursScenarios.Run` (prise sur la connexion `Tap`, pilote du joueur retenu jusqu'à `Gate.Released`) est la référence, aucun seuil à changer.
- Prompt 04 : la course de trois tours dure environ 7 min de temps réel pour la suite `CourseTroisTours` (≈ 3 min), et un fil de simulation sans allocation exige un stockage de référence préalloué dans `StageTiming`.
- Prompt 05 : `PublishedStep.Race` (`RaceStatus`, `Initial`, `SameAs`) est tenu par `RaceStatusTracker` (`RemoteCarSet.Race`, rendu des créneaux, `Discard` et `Reset` dans `ResetCars`). Les événements du joueur donnent les marques « Last… », et `LightsOut` donne `GreenStep`.
- Prompt 05 : `RaceHudComposer(opponents, stepsPerSecond).Compose(status, standingsEnabled)` expose des propriétés (`Position`, `Lap`, `GapAhead`, `Penalty`, `Banner`, `BannerColor`, `Lights*`, `Standings*`, `StandingsLine(i)`, `StandingsHighlight`), à copier dans `view.Race` au prompt 06. `HudPublisher` l'appelle déjà et expose `RaceHud` et `StandingsVisible`.
- Prompt 06 : `FrameView.Race` (`RaceHudView`, `RaceStandingLines`), version 27 ; Godot `MinimalHud.Race.cs`, Unreal `RacingHud.cpp` ; `hote-reference.txt` régénéré.
- Prompt 06 : 7 tests Unreal (CameraAnchors, Wipers, Rubber, TireShape, Water, Cockpit, SimulatedControls) échouent déjà sur `main` (2d12eebd) : préexistants, hors plan.
- Prompt 07 : `GhostLap` (feature `ghost`, tampons 2×54 000 `GhostSample`, trace à 1/60 s) et `GhostFile` (`.rgghost` v1 sous `<userdata>/ghosts/`, écriture hors thread de simulation) ; pose lue via `GhostLap.Pose` et `Visible` pour le prompt 08.
- Prompt 07 : actif seulement avec `Options.Ghost`, sans adversaire, sans tour de course ni rejeu ; un tour plus lent que le fichier chargé ne le remplace pas. Le README de l'hôte reste à mettre à jour (prompt 10 : `session.ghost`).
- Prompt 08 : `FrameView.Ghost` et rendu translucide Godot et Unreal (commit 5aaaa8ab) ; Unreal compilé et testé après fermeture d'un éditeur d'un autre projet qui bloquait la compilation (Live Coding).
- Prompt 08 : échecs Godot préexistants sur `main` (2d12eebd) : stage-materials road_atlanta et sebring, sebring-stage-test, godot replay et replay-cli ; Unreal : les 7 échecs connus.
- Prompt 09 : `LocalRaceComposer` ne construit le directeur de course qu'avec `RaceLaps` > 0 (sinon `new RaceDirector()`), et `RaceHudComposer` n'existe qu'en course hors rejeu ; `HudPublisher.RaceHud` est null sinon.
- Prompt 09 : revue du diff de formules, datation, déterminisme et frontière : aucun écart de calcul ; le seul défaut client était le bandeau Godot ré-affiché (corrigé).

## Prompts

- [Prompt 01 — Mesures 4 et 5](prompt-01.md) — Fait
- [Prompt 02 — Format, phases, feux et retenue des IA](prompt-02.md) — Fait
- [Prompt 03 — Progression, tours, arrivée et classement](prompt-03.md) — Fait
- [Prompt 04 — Pénalités, drapeaux et course de trois tours](prompt-04.md) — Fait
- [Prompt 05 — Statut de course dans la session et textes du HUD](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Affichage de la course dans les deux clients](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Fantôme : trace, fichier et lecture dans l'hôte](prompt-07.md) — À faire — dépend de 06
- [Prompt 08 — Fantôme : rendu translucide dans les deux clients](prompt-08.md) — Fait — dépend de 07 — essai en jeu
- [Prompt 09 — Revue](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — À faire — dépend de 09 — essai en jeu

## Critère de sortie

Repris de [contexte.md](contexte.md), « Critère de sortie du plan » : partie libre identique au bit près ; course headless de 3 tours avec 8 IA complète et cohérente ; 0 allocation, banc sans `AVERT` ; essai en jeu de la course et du fantôme dans les deux clients.
