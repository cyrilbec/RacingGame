# Contrat — directeur de course

Lu par les prompts 02, 03 et 04. Tout vit dans `src/RacingGame.Race.Server` (logique) et `src/RacingGame.Race.Protocol` (messages). Notations : Hz = `SimulationRate.FrequencyHz` ; un pas s ; L = `StageCourse.Road.Length` (m) ; s₀ = `StageCourse.StartStation` (m).

## Format et composition (prompt 02)

- `RaceFormat(int Laps)` (Race.Protocol), `Laps` de 0 à 50, borné à la construction. 0 = **partie libre**.
- Chemin de l'option : `session.raceLaps` (`OptionCatalog.Session.cs`, entier 0 à 50, pas 1, `InRequest = true`, libellé « Tours de course (0 = libre) ») → `SessionRequest.RaceLaps` → `HostOptionsMapping` → `HostOptions.RaceLaps` → `SessionCompositionRequest.RaceLaps` → `RaceCompositionContext.RaceLaps` (défaut 0) → `LocalRaceComposer.Attach` → `new RaceDirector(new RaceFormat(laps), course, rate)`.
- **Circuit obligatoire** : longueur d'un tour L = `FinishStation` − `StartStation` quand les repères de départ et d'arrivée coïncident (moins de 1 m, même direction : Sebring, dont le tracé déborde de 35 m), sinon `Road.Length` si `Road.IsLoop` ; ni l'un ni l'autre : le directeur force `Laps` = 0.
- **Partie libre** : le directeur se comporte exactement comme aujourd'hui (`Started` au premier pas, rien d'autre), aucun `StartGateDriver` n'est composé et aucun `StandingsMessage` n'est émis. Les bits de la simulation et `hote-reference.txt` hors champs nouveaux sont inchangés.

## Phases et feux (prompt 02)

`enum RacePhase : byte { Free = 0, Grid = 1, Lights = 2, Racing = 3, Finishing = 4, Finished = 5 }`.

- Après `Reset`, au premier pas (s = 1) : `Grid`. G = 2 × Hz.
- Feu k (1 à 5) allumé au pas Lₖ = G + (k − 1) × Hz ; phase `Lights` à partir de L₁.
- Extinction (départ) au pas S = G + 5 × Hz ; phase `Racing` à partir de S.
- Cas : Hz = 1 000 → L₁ = 2 000, L₅ = 6 000, S = 7 000. Hz = 400 → L₁ = 800, L₃ = 1 600, S = 2 800.
- `Finishing` au pas du damier (voir « Arrivée ») ; `Finished` quand toutes les voitures ont fini, ou 120 × Hz pas après le damier.
- `Started` reste émis au premier pas, dans les deux modes.

## Retenue des IA (prompt 02)

- `RaceStartGate` (classe, champ `bool Released`) appartient au directeur ; il passe à vrai pendant `OnStep(S)`.
- `StartGateDriver : IDriverCommandSource` enveloppe le pilote de chaque IA en course (jamais en partie libre). Il transmet `UsesTarmacAssist`, `ReadsSharedTrackState`, `Reset` et `SteeringLockExcessRadians`. `GetCommand` rend `inner.GetCommand(...)` si `Released`, sinon une commande de retenue : `default(DriverInputs)` avec `Brake = 1`, sans appeler `inner`.
- Ordre de `RaceServer.AdvanceStep` inchangé (`ai.Advance`, puis `Director.OnStep`) : une IA accélère au plus tôt au pas S + 1.

## Événements (prompt 02, complétés aux prompts 03 et 04)

`RaceEventKind` reçoit, sans changer les valeurs existantes : `LightOn = 4` (Value = k), `LightsOut = 5`, `LapCompleted = 6` (Subject, Value = tours finis), `Chequered = 7` (Subject = leader), `Finished = 8` (Subject, Value = ordre d'arrivée, 1 = premier), `Warning = 9` (Subject, Value = avertissements cumulés), `FalseStart = 10` (Subject, Value = pénalité totale en ms), `TrackLimitsPenalty = 11` (Subject, Value = pénalité totale en ms), `RaceOver = 12`. Tous sont émis du serveur vers `Broadcast`, datés au pas où ils se produisent.

## Progression et tours (prompt 03)

Pour chaque participant i (0 = joueur, 1 à n = IA) :

- **Source de la pose** : IA : l'état qu'`AiWorld.PostStates` publie au pas ; joueur : le dernier `CarStateMessage` reçu (L lots de retard, accepté). Station s = `Road.Project(new Vector2(x, y)).Station`, vitesse v = |`LinearVelocityMps`|.
- wrapHalf(d) = d − L × round(d / L) (dans [−L/2, L/2]) ; wrapPos(d) = d − L × floor(d / L) (dans [0, L)).
- Au `Reset` : Pᵢ = wrapHalf(s − s₀), sᵢ,préc = s.
- À chaque pas : Pᵢ += wrapHalf(s − sᵢ,préc) ; sᵢ,préc = s.
- Tours finis : Cᵢ = max(Cᵢ, floor(Pᵢ / L)) si Pᵢ ≥ 0. Chaque hausse de Cᵢ émet `LapCompleted` (en course seulement).
- **Cas** (L = 1 000, s₀ = 100) : départ à s = 60 → P = −40, C = 0. s = 99,9 → P = −0,1. s = 100,1 → P = 0,1, C = 0, aucun événement. Un tour plus tard, s = 99,9 → P = 999,9 ; s = 100,2 → P = 1 000,2, C = 1, `LapCompleted(1)`. Recul à s = 99,8 → P = 999,8, C reste 1 ; retour à s = 100,3 → aucun nouvel événement.
- wrapHalf : s₀ = 900, s = 100 → d = −800 → 200.

## Repères et écarts (prompt 03)

- Repères tous les M = 50 m de progression : tₘ,ᵢ = premier pas où Pᵢ ≥ m × M, pour m = 0 … Mmax − 1, Mmax = ceil(N × L / M) + 2. Tableau `long[32 × Mmax]` alloué à la configuration, rempli de −1, jamais dans le pas.
- Écart de i à la voiture j qui le précède au classement : m = floor(Pᵢ / M). Si Pⱼ − Pᵢ ≥ L : écart en tours = floor((Pⱼ − Pᵢ) / L), en ms = 0. Sinon, si m ≥ 0 et tₘ,ⱼ ≥ 0 : écart en ms = (tₘ,ᵢ − tₘ,ⱼ) × 1 000 / Hz. Sinon 0.
- Même règle pour l'écart au leader. Voitures arrivées : écart au leader = (pas d'arrivée de i − pas d'arrivée du leader) × 1 000 / Hz.
- **Cas** : Hz = 1 000, A atteint le repère 4 au pas 10 000, B au pas 11 250 → écart de B à A = 1 250 ms.

## Classement (prompt 03)

- En `Grid` et `Lights` : par Pᵢ décroissant.
- En `Racing` et `Finishing` : d'abord les voitures arrivées, par pas d'arrivée croissant ; puis les autres, par Pᵢ décroissant ; égalité : identifiant croissant.
- **Classement final** (à `Finished`, `RaceOver` émis) : arrivées d'abord, par tours finis décroissants puis par (pas d'arrivée / Hz + pénalités en s) croissant ; puis les non-arrivées, par Pᵢ décroissant.
- Tri sans allocation : tri par insertion sur un tableau d'indices préalloué (32 au plus).

## Arrivée (prompt 03)

- Damier : le premier pas où un participant atteint Cᵢ ≥ N. Il est le leader ; `Chequered` puis `Finished(1)` pour lui ; phase `Finishing`.
- Après le damier, chaque voiture finit au premier pas où Cᵢ augmente ; `Finished(ordre)`.
- Une voiture arrivée ne compte plus ni tours, ni avertissements, ni drapeaux.

## Pénalités (prompt 04)

- **Départ anticipé** : en `Grid` et `Lights`, si la distance horizontale entre la pose et celle du `Reset` dépasse 0,5 m, une fois par voiture : pénalité += 5 000 ms, `FalseStart(total)`.
- **Limites de piste** : en `Racing` et `Finishing`, voiture non arrivée. Hors piste si `OffRoadShare01` ≥ 0,999 (IA : `OpponentState.OffRoadShare01` ; joueur : `CarAppearance.OffRoadShare01`). Une sortie commence au premier pas hors piste et finit au premier pas sur la piste ; si elle a duré au moins round(0,2 × Hz) pas, avertissements += 1 et `Warning(total)`. Quand le total est multiple de 3 : pénalité += 5 000 ms, `TrackLimitsPenalty(total ms)`.
- **Cas** (Hz = 1 000) : 150 pas hors piste → rien ; 200 pas → `Warning(1)` au pas du retour ; troisième sortie de 200 pas → `Warning(3)` puis `TrackLimitsPenalty(5000)` au même pas.
- Les pénalités ne changent pas le classement en direct ; elles entrent dans le classement final.

## Drapeaux (prompt 04)

Calculés pour le seul participant 0 (le joueur), en `Racing` et `Finishing`, tant qu'il n'est pas arrivé. Masque `RaceFlags : byte { None = 0, Green = 1, Yellow = 2, Blue = 4, Chequered = 8 }`.

- **Vert** : de S à S + 3 × Hz − 1.
- **Jaune** : il existe j ≠ 0, non arrivée, avec v < 8 m/s depuis au moins 2 × Hz pas consécutifs (compteur par voiture, remis à 0 dès que v ≥ 8), et 0 < wrapPos(sⱼ − s_joueur) ≤ 300 m (devant le joueur).
- **Bleu** : il existe j ≠ 0 avec Pⱼ − P_joueur > L / 2 et 0 < wrapPos(s_joueur − sⱼ) ≤ max(30, vⱼ × 1 s) (une voiture qui a au moins un demi-tour d'avance arrive derrière).
- **Damier** : du pas du damier jusqu'à l'arrivée du joueur.

## Message de classement (prompt 03)

- `StandingsEntry` (struct, `Pack = 4`) : `byte Participant, Position` (1 = premier), `short LapsCompleted`, `byte Finished`, `byte Warnings`, `short GapAheadLaps`, `int GapAheadMs`, `short GapLeaderLaps`, `int GapLeaderMs`, `int PenaltyMs`, `float LapProgress01` (wrapPos(s − s₀) / L).
- `StandingsTable` : `RacePhase Phase`, `byte LightsOn` (0 à 5), `byte LocalFlags` (`RaceFlags` du joueur), `short TotalLaps`, `byte Count`, `long Step`, `long ChequeredStep` (−1 avant), et `StandingsEntries Entries` (`[InlineArray(32)]`), triées par position.
- `StandingsPool` (comme `TrackEffectsPool` : emprunt, rendu, compte des pertes) et `StandingsMessage(MessageHeader Header, long Step, int Slot) : IRaceMessage`. `IRaceConnection.Post(in StandingsMessage)`, `IRaceMessageSink.OnStandings(in StandingsMessage)` (implémentation vide par défaut dans les sinks qui l'ignorent), nouveau `Kind` dans `InMemoryRaceLink`.
- Émis en course seulement, à chaque pas s tel que s % (Hz / 10) == 0, et au pas de chaque événement de phase (feu, extinction, damier, arrivée, `RaceOver`).
- Le serveur garde le pool ; la session rend le créneau après copie (prompt 05), comme `TrackEffectsApplier` le fait des effets.

## Tests (écrits avec le code de chaque prompt, dans `tests/RacingGame.Race.Tests`)

- `RaceDirectorPhaseTests` (prompt 02) : pas des feux et du départ à 1 000 et 400 Hz ; `StartGateDriver` rend la retenue avant S et le pilote après ; partie libre sans retenue.
- `RaceProgressTests`, `RaceStandingsTests` (prompt 03) : tous les cas numériques ci-dessus, classement final avec pénalités.
- `RacePenaltyTests`, `RaceFlagTests` (prompt 04) : cas des limites de piste et du départ anticipé ; jaune à 299 et non à 301 m ; bleu.
- `CourseTroisToursScenarios` (Harness, prompt 04) et son test de référence `tests/RacingGame.Reference.Tests/Multijoueur/CourseTroisToursTests.cs` : Sebring, 8 IA, 3 tours, 1 000 Hz, joueur piloté par `AiDriver`. Vérifie : aucune IA ne dépasse 0,01 m de sa pose de grille avant S + 1 ; toutes les voitures arrivent ; `Finished` émis une fois par voiture ; classement final trié selon la règle ; 0 octet alloué entre S et la fin.
- **Partie libre identique** (tous les prompts du serveur) : `-Palier reference -Only CourseConforme` et `-Only Determinisme` passent sans régénération de référence ; leurs courses sont en partie libre.
