# Chantier « IA de course, plan 1 : rythme » — index

Orchestrateur : Haiku, thinking low

Objectif : des IA rapides et variées dans le jeu et sur le serveur dédié. Elles suivent des lignes apprises sur le modèle des adversaires (20 couples livrés, repli calculé et mis en cache sinon), avec un niveau de 0 à 100 et des personnalités déterministes, y compris sous la pluie. Les IA locales, aujourd'hui immobiles, sont branchées ([cadrage](../../etudes/cadrage-ia-course.md), [contexte](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 141-ia-rythme

## Règles communes

- Branche `feature/ia-course`, partie d'`origin/main` ; la revue compare à `origin/main`.
- Sans adversaire, et pour tout `AiDriver` sans style ni `BindsWetGrip`, la sortie reste identique au bit près : `Determinisme`, `CourseConforme`, `HoteReference` et `AiOptimalReplay` passent sans régénération.
- Aucune allocation, aucune entrée-sortie et aucun aléa partagé dans le pas. Les lignes se résolvent à la composition.
- Les scénarios de `contrat-scenarios.md` et leurs seuils sont intouchables : un écart est un `Bloqué (échec : …)`.
- Validation : à chaque prompt, ses tests avec `-Only`, puis `-Palier unit,architecture`. `reference` complet et bancs à la finalisation.

## Critère de sortie et essai en jeu

- Scénarios S1 à S10, U1 à U4 et lignes apprises : voir `contrat-scenarios.md`. Banc sans `AVERT` avec 31 IA.
- **Essai en jeu, rythme**, à Sebring en Porsche 992 GT3 Cup, sur le sec, avec 1 IA :
  - au niveau 100, l'IA tourne nettement plus vite qu'aujourd'hui et près des meilleurs tours de l'utilisateur ;
  - aux niveaux 80 et 50, elle est plus lente, dans l'ordre.
- **Essai en jeu, variété et pluie** : 8 IA au niveau 80, sur le sec puis sous la pluie.
  - Les IA roulent, ne forment pas un train identique et ralentissent sous la pluie.
  - Les contacts entre IA sont attendus : la perception arrive au plan 2.

## Contrats figés

- [contrat-ligne.md](contrat-ligne.md) : modèle des adversaires et relais, format `LearnedLine`, capacité commune, outil `--ai-lines`, résolution et repli.
- [contrat-pilotes.md](contrat-pilotes.md) : `AiRandom`, `DriverPersonality`, `AiLevel`, `DriverStyle` dans `AiDriver`, `AiRoster`, pluie, options.
- [contrat-scenarios.md](contrat-scenarios.md) : scénarios S1 à S10 et U1 à U4, avec leurs seuils.

## Acquis

- Prompt 01 : l'IA à freinage 100 % de la capacité mesurée décroche à Sebring (nœuds 545-546, 793 : pneus avant saturés au freinage). Correction : `brakeFraction` (`AiDriver`, `SpeedProfile.Compute/Fill`, `OptimalLapOptions.BrakeFraction`), valeur `SpeedProfile.RobustBrakeFraction` = 0,85 ; `OptimalLapSearch` et `LearnedLine.CreateDriver` doivent la passer. `CorridorOptions.KeepPinches` (mur des stands, nœud 1110) est optionnel ; défauts identiques au bit.
- Prompt 01 : recherche Learning valide à Sebring seulement avec `BrakeFraction` 0,85 et `StartPace` 0,6 (ligne centrée, `KeepPinches` désactivé) : 149,834 s en 137 s (17 itérations). Sur 10 tours, modèle des adversaires 149,2 s, joueur 149,3 s ; 5 tours sur 10 sortent des limites côté adversaires, donc la validation à 1 % par essai reste nécessaire. S = 0,722.
- Prompt 01 : repli 8,72 s (capacité 1,61 s + `LineOptimizer` 7,12 s) ; pluie 50 mm/h : 264,0 s sans perte. Rapport `docs/mesures/ia-rythme-sebring.md`, outils `--ai-rhythm-report` et `--ai-rhythm-diagnostic`, test `IaSebringTests` (palier reference).
- Prompt 02 : le cœur de `--ai-lines` est `RacingGame.Harness.AiLineGenerator.Generate(...)` (public, sans E/S, rend `Outcome(Line, Reason, Search)`) ; `DevTools.AiLinesTool` ne fait que les E/S (graphe RG0001). `DriverCapabilityProbe.Measure(in specs)` est public dans `Race.Server` ; `LearnedLineFile.Serialize` donne le texte exact de `Save`.
- Prompt 02 : Sebring (Cup) : 2 itérations ne donnent aucun fichier, 6 donnent 171,2 s en 139 s, 17 donnent 149,834 s en 214 s (validation min 151,127 s, marge 2,0 %). Prévoir au moins 17 itérations par couple.
- Prompt 03 : 10 couples sur 20 ont une ligne apprise (30 itérations, 2 591 s) ; Sebring Cup 149,834 s (validation min 151,127 s, rythme 0,588, marge 2,0 %). Sans fichier, donc repli à l'exécution : Imola (pas de `stage.json`, 4 couples), Daytona sauf GT3 R, Sebring IndyCar (aucun tour valide), Road Atlanta Mercedes et Cup (validation hors limites). Détail : `docs/mesures/ia-lignes.md` ; test `LignesApprisesTests`.
- Prompt 04 : `AiRandom`, `DriverPersonality`, `AiLevel` (S = 1,0 provisoire, à remplacer par 0,722), `DriverStyle`, `AiDriver.Style` (non lu) ; scénarios `Harness/IaRythmeScenarios.cs` (`Load`, `Stint`, `MeasureGetCommandAllocations`), `IaRythmeTests` (S1 à S6) et `StyleTests` (U1 à U4, verts).
- Prompt 04 : S1 = 151,147 s (seuil 152,64 s), S4 10 tours sans perte, S5 et S6 (0 octet) passent ; S2 (étalement 0 %) et S3 (T50 = T80 = T100 = 151,209 s) échouent tant que `AiDriver` ignore `Style`. S6 à revérifier au prompt 05.
- Prompt 05 : `AiLevel.LapTimeSensitivity` = 0,722 ; `AiDriver.Style` branché (zones de freinage sur le profil de base, `LapFactor` par tour, erreur ×1,03 tirée à l'entrée de zone, `IsWet` via `WetGripField.MeanGrip`) ; sans style, calcul identique au bit.
- Prompt 05 (T_ref 151,127 s) : S1 max 1,0072 ; S2 étalement 0,720 % ; S3 T50 158,821 s, T80 153,996 s, T100 151,209 s (écarts 5,03 % et 1,84 %) ; S4 10 tours sans perte (3 hors limites) ; S5 identiques ; S6 0 octet. `IaRythme` 6/6.
- Prompt 06 : `AiLineSource` (contenu, cache, repli 0,6 × `LineOptimizer` à 0,9) et `AiRoster` dans `Race.Server`, branchés dans `GameHost.AiOpponentFactory` (sans `OpponentCapability`) et `DedicatedServer.Create` ; options `HostOptions.AiLevel` (80) et `AiLineCacheDirectory`. S9 `LesIaRoulent` et S10 `AiLineSourceTests` verts (repli ovale environ 1,7 s) ; `Race.Tests` référence désormais `RacingGame.Harness`.
- Prompt 06 : les tests multijoueur (`HebergerRejoindre`, `EnvoiReplay`) et `OptionsScenarios` roulent maintenant avec de vraies IA locales : paliers reference et e2e à revérifier à la revue.
- Prompt 07 : `IDriverCommandSource.BindTrackState(TrackWaterState?)` (méthode par défaut) appelée par `CarWorld.ConfigureTrack` et `Add` ; `StartGateDriver` et `OpponentCadenceSource` la transmettent ; `AiDriver.BindsWetGrip` crée le `WetGripField` au premier bind avec eau. S8 : sec 151,209 s, pluie 50 mm/h 266,120 s (×1,760), sans perte ; `IaRythme` 7/7.
- Prompt 07 : non vérifié : `AiRoster` ne pose pas encore `BindsWetGrip = true`, et aucune course à plusieurs IA mouillées via `ConfigureTrack` n'est testée : à traiter par la revue (prompt 09) et l'essai en jeu sous la pluie.
- Prompt 08 : `session.aiLevel` (launcher, 0 à 100, 80 par défaut, visible si adversaires > 0 et hors « rejoindre ») vers `HostOptions.AiLevel` ; clés `aiLevel`, `aiSeed`, `aiCache` de `server.json` passées à `AiRoster` et `AiLineSource` par `DedicatedServer.Create`. `AiRoster` pose désormais `BindsWetGrip = true` (écart du prompt 06 corrigé).
- Prompt 09 : revue : corrigés avec tests (`AiLineSource` signale tout fichier de contenu refusé et transforme une `IOException` d'empreinte en avertissement et repli ; le style lit l'eau au Reset). Eau des IA via `SessionComposer`, `ConfigureTrack` et `AiRoster`, et freinage robuste partout, couverts par `AiRosterTests`, `StyleMouilleTests` et `LearnedLineTests`.
- Prompt 09 : reference (`HebergerRejoindre`, `EnvoiReplay`, `CourseConforme`, `HoteReference`, `Determinisme`) 22/22, e2e 1/1, `IaRythme` 7/7. Ouverts : `LineOptimizer` et la théorie d'`OptimalLapSearch` gardent un freinage à 1 (sans effet sur la ligne livrée) ; l'écriture du cache n'est pas atomique entre processus (lecture partielle, donc recalcul).
- Prompt 10 : reference 240/242 (2 ignorés préexistants, 951 s), e2e 56/61 (5 ignorés), unit,architecture sans échec ; banc `RealtimeAdversaire` 16/16 et `RealtimeBench` 21/21 sans `AVERT` ; docs mises à jour, plan archivé.

## Prompts

- [Prompt 01 — Mesure du rythme et relais sur le modèle des adversaires](prompt-01.md) — Fait
- [Prompt 02 — Format de ligne apprise, capacité commune et outil de génération](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Génération des 20 lignes apprises](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Scénarios du rythme et squelette du style](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Style branché dans `AiDriver` : niveau, régularité, erreurs](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Résolution des lignes, grille d'IA, IA branchées dans le jeu et le serveur dédié](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Pluie : eau liée aux pilotes des adversaires](prompt-07.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 08 — Options : niveau des IA dans le launcher et le serveur dédié](prompt-08.md) — Fait — dépend de 06
- [Prompt 09 — Revue](prompt-09.md) — Fait — dépend de 07, 08
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 09
