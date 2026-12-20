# Contrat — monde des voitures, serveur local et session

Lu par les prompts 03, 04, 05 et 06. Un prompt peut ajouter un membre, mais pas en renommer.

## `RacingGame.Session.Race.CarWorld` (prompt 03 : extraction pure)

Classe publique scellée, `IDisposable`, dans `src/RacingGame.Session/Race/` (plusieurs fichiers partiels de 500 lignes au plus). Elle reprend tels quels :
- tout `OpponentWorkers.cs` : workers, grappes, journaux d'eau, `ParallelOpponentSteps` et `SerialOpponentSteps` ;
- dans `PhysicsSession` : la liste des adversaires et leurs pilotes, `_opponentCount`, `_scheduler` (`OpponentScheduler`), `StepOpponent`, `AdvanceOpponents`, la publication des `OpponentState` et `RefreshScheduledOpponents`.

| Membre | Contrat |
|---|---|
| `const int MaxCars = 31` | `PhysicsSession.MaxOpponents` le cite. |
| `int Count` | Nombre de voitures. |
| `void Add(IVehicleSimulation solver, IDriverCommandSource driver, in VehicleSpawn spawn)` | Corps de l'actuel `PhysicsSession.AddOpponent`. |
| `void ConfigureWorkers(int count)`, `static int DefaultWorkers(int cars)` | Repris de `ConfigureOpponentWorkers` et `DefaultOpponentWorkers`. |
| `void ConfigureTrack(TrackWaterState? water, TrackRubberState? rubber)` | Les états de piste sont partagés, non possédés. |
| `void Advance(long nextTick)` | L'actuel `AdvanceOpponents(nextTick)`. |
| `IChassisCollisionBody? Body(int i)`, `Vector3 BoundCenter(int i)`, `float BoundRadius(int i)` | Entrées de `CarContactSolver`. |
| `int ResolveContacts()` | Prompt 05 : paires IA contre IA seulement, rend le nombre de paires. |
| `void FillStates(Span<OpponentState> destination)` | Écrit exactement les `OpponentState` publiés aujourd'hui. |
| `void Reset(…)` | Le remplacement des adversaires que fait aujourd'hui `PhysicsSession.Reset`. |
| `SaveSolvers`, `LoadSolvers`, `SaveScheduler`, `LoadScheduler`, et leurs tailles | Permettent à `PhysicsSession.SaveState` de garder **le même agencement d'octets** qu'aujourd'hui. |

- **Prompt 03** : `PhysicsSession` possède un `CarWorld` et lui délègue. Son API publique ne change pas, et `ResolveCarContacts` reste symétrique sur le joueur et les corps du monde. Tous les tests existants passent sans modification.

## Côté session (prompt 04)

- `PhysicsSession.ConfigureRace(IRaceConnection connection, ILocalRaceServer? localServer)` : appelé avant la boucle. Sans appel, la session est solo et pure : c'est ce qu'utilisent les tests unitaires.
- **Ordre dans `AdvanceCore`** (nextTick = s) :
  1. `connection.Drain(s, sink)` ;
  2. les étapes existantes jusqu'au pas du joueur compris ;
  3. au prompt 05 : `PredictTo(s)`, contacts entre le joueur et les fantômes, puis `ContactMessage` ;
  4. `Post(CarStateMessage)` du joueur, émis au pas s ;
  5. `localServer?.AdvanceStep(s)` ;
  6. les étapes existantes qui suivaient les adversaires (faune, essuie-glaces, télémétrie…).
- `RemoteCarSet` (Session, `Race/`) : 31 emplacements préalloués, indexés par `ParticipantId.Value` − 1. Chacun contient un `RemoteCarBody`, le dernier `OpponentState` (`RaceStateCodec`) et un drapeau de présence. `PublishedStep.Opponents` et `OpponentCount` sont remplis à partir de ces emplacements, sans prédiction.
- `PhysicsSession.AddOpponent` et la possession d'un `CarWorld` sont **retirés** : les adversaires n'existent plus que dans le serveur.

## Serveur (prompt 04, `RacingGame.Race.Server`)

- `AiWorld` : possède un `CarWorld`. Il reçoit `OpponentRequest` et une fabrique de pilotes. Il expose `Advance(long step)` (puis `ResolveContacts` au prompt 05) et `PostStates(IRaceConnection server, long step)`, qui envoie un `CarStateMessage` par IA à chaque pas (`StateIntervalSteps` = 1 en mémoire).
- `RaceDirector` minimal : participants (au plus 32), `Joined` à l'arrivée, `Started` au premier pas. Le classement est reporté au plan 2.
- `RaceServer : ILocalRaceServer, IDisposable` : `RaceServer(IRaceConnection endpoint, AiWorld? ai, RaceDirector director)`. Dans `AdvanceStep(s)` :
  1. `Drain(s, this)` ;
  2. `ai?.Advance(s)` ;
  3. `PostStates` ;
  4. au prompt 06 : `FlushTrackEffects(s)`.
- `LocalRaceComposer.Attach(RaceCompositionContext context)` rend un `RaceAttachment`. Il crée `InMemoryRaceLink`, `AiWorld`, `RaceDirector` et `RaceServer`, et envoie les `CarDescriptionMessage` des IA.
- Le serveur avance aussi sans IA : c'est le contre-la-montre, qui passe par un seul chemin.

## Composition (prompt 04, Session)

- `OpponentSolverFactory.Create(…)` (public) : le corps actuel de la création d'un adversaire dans `SessionComposer`. Il reprend le même `SimulationSetup` : terrain, gomme et eau partagés, `AdvancesTrackState` = faux, `BrushElements` = `PhysicsModelRevision.OpponentElementCount` et les dommages.
- `RaceCompositionContext` : la fréquence (`SimulationRate`), `StageSetup`, la gomme, l'eau, les `OpponentRequest`, la fabrique de pilotes, le nombre de workers et `LatencyBatches`.
- `RaceAttachment(IRaceConnection Connection, ILocalRaceServer? LocalServer, IDisposable? Owner)`.
- `SessionCompositionRequest.Race` : `Func<RaceCompositionContext, RaceAttachment>?`.
  - S'il est renseigné, `SessionComposer.Compose` appelle `ConfigureRace`.
  - S'il est nul alors qu'il y a des adversaires, `Compose` lève `InvalidOperationException`.
  - L'hôte (`GameHost.Compose`) passe toujours `LocalRaceComposer.Attach`, avec ou sans adversaires.
- `ComposedSession` garde `RaceAttachment.Owner` et le libère avec la session.
