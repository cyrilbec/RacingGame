# Contrat — vue de course

Lu par les prompts 02, 03 et 05. Un prompt peut ajouter un membre, jamais en renommer un.

## 1. Repère et conventions

- **Repère de la route.** Station = mètres le long de `StageSetup.Course.Road` (`RoadAlignment.Project(...).Station`). Décalage latéral `LateralMeters` = `RoadProjection.Offset`, **positif à gauche**, comme `RoadFrame.AtOffset(leftMeters)`. Le prompt 02 écrit un test de signe : `road.Project(road.At(s).AtOffset(+2))` donne un décalage de +2 m à 0,01 m près. Si le signe est inverse, le constructeur de la vue le nie, et le test garde la convention.
- **Vitesses.** `SpeedAlongMps` = produit scalaire de la vitesse horizontale avec `RoadFrame.Forward` à la station de la voiture. `SpeedLateralMps` = produit scalaire avec la gauche de la route, (−Forward.Y, Forward.X).
- **Anneau.** Sur un circuit fermé (`IsLoop`), les stations sont dans [0, L[ et l'écart entre deux voitures est pris modulo L dans ]−L/2, L/2]. Sur un parcours ouvert, c'est la différence simple.
- **Indices.** L'indice d'une voiture est son `ParticipantId.Value` (0 à 31) : le premier humain est 0, les IA du monde des IA sont `index + 1`, les autres humains au-dessus (voir `RaceServer.HumanId`).

## 2. `RaceView` (`src/RacingGame.Session/Race/RaceView.cs`, espace de noms `RacingGame.Session.Race`)

```csharp
public readonly record struct RaceViewCar(
    bool Present, bool IsHuman, float StationMeters, float LateralMeters,
    float SpeedAlongMps, float SpeedLateralMps, float HalfLengthMeters, float HalfWidthMeters,
    float AgeSeconds, float SigmaMeters);

public sealed class RaceView
{
    public const int Capacity = 32;                       // ParticipantId.MaxParticipants
    public RaceView(float lengthMeters, bool isLoop);
    public float LengthMeters { get; }
    public bool IsLoop { get; }
    public int Count { get; }                             // voitures présentes après Seal
    public long BuiltAtStep { get; set; }                 // pas du serveur de la dernière construction, -1 avant la première
    public ref readonly RaceViewCar Car(int id);          // Present = false pour un indice vide
    public void Clear();                                  // toutes les voitures absentes, Count = 0
    public void Set(int id, in RaceViewCar car);          // écrit une voiture (Present forcé à vrai)
    public void Seal();                                   // range l'anneau par station croissante (tri par insertion, ex æquo par indice)
    public int RankOf(int id);                            // rang dans l'anneau, -1 si absente
    public int IdAtRank(int rank);                        // rank dans [0, Count[
    public float GapAhead(int fromId, int toId);          // écart de station to - from, modulo L sur un circuit fermé
}
```

- **Mémoire.** Tableaux de 32 alloués à la construction ; ni `Set`, ni `Seal`, ni les lectures n'allouent. Le tri par insertion conserve l'ordre précédent comme point de départ (presque trié).
- **Écriture.** Par le thread du serveur, avant `CarWorld.Advance` ; lecture seule pendant le pas, par n'importe quel fil de travail, sans verrou.
- **Voisinage.** `IdAtRank((rank + k) mod Count)` donne le k-ième voisin devant, `IdAtRank((rank − k) mod Count)` derrière.

## 3. Branchement dans les pilotes

- `IDriverCommandSource` reçoit deux méthodes par défaut (comme `BindTrackState`) :
  - `bool UsesRaceView => false;`
  - `void BindRaceView(RaceView? view, int participantId) { }`
- `StartGateDriver` (Race.Server) et `OpponentCadenceSource` (AI) les transmettent à leur pilote intérieur. Toute autre enveloppe qui transmet `BindTrackState` fait de même (recherche : `void BindTrackState`).
- `CarWorld` reçoit `public void UseRaceView(RaceView? view, int firstParticipantId = 1)` :
  - elle appelle `BindRaceView(view, firstParticipantId + i)` sur chaque source déjà ajoutée ;
  - une source ajoutée ensuite la reçoit à l'ajout (comme l'eau) ;
  - `public bool WantsRaceView` est vrai si une source a `UsesRaceView` vrai (recalculé à chaque ajout et à `UseRaceView`) ;
  - sans `UseRaceView`, rien ne change : égalité au bit.
- `AiDriver` n'est pas modifié par ce contrat (voir `contrat-planificateur.md`, § 4).

## 4. `RaceViewBuilder` (`src/RacingGame.Race.Server/RaceViewBuilder.cs`)

```csharp
public sealed class RaceViewBuilder
{
    public RaceViewBuilder(RaceView view, RoadAlignment road, int stepsPerBuild, float stepSeconds);
    public RaceView View { get; }
    public int StepsPerBuild { get; }
    public void SetExtent(int id, in CarDescription description);  // demi-longueur et demi-largeur de la voiture
    public bool Due(long step);                                      // step % StepsPerBuild == 0
    public void Begin(long step);                                    // view.Clear()
    public void AddAi(int id, in VehicleState state);                // âge 0, incertitude 0
    public void AddHuman(int id, in CarStateMessage message);        // âge = max(0, step de Begin − Header.EmitStep) × stepSeconds
    public void End();                                               // view.Seal(), view.BuiltAtStep = step de Begin
    public void Build(long step, CarWorld ai, ReadOnlySpan<CarStateMessage> humanStates, ReadOnlySpan<bool> humanActive);
    public static void Predict(Vector2 position, Vector2 velocity, float yawRateRadPerSec, float seconds,
                               out Vector2 predictedPosition, out Vector2 predictedVelocity);
    public static float SigmaOf(float ageSeconds, float speedMps);
}
```

- **`Build`.** Sans effet si `!Due(step)` ou si `!ai.WantsRaceView`. Sinon : `Begin(step)` ; `AddAi(i + 1, ai.Result(i).State)` pour chaque IA ; `AddHuman(id, humanStates[id])` pour chaque indice dont `humanActive[id]` est vrai ; `End()`. Les cinq méthodes pures (`Due`, `Begin`, `AddAi`, `AddHuman`, `End`) sont celles que les tests appellent : aucun `CarWorld` n'est nécessaire.
- **Humain** (`AddHuman`).
  - `ageSeconds = max(0, step − Header.EmitStep) × stepSeconds`, `step` étant celui de `Begin`.
  - `used = min(ageSeconds, 0,5)`. `Predict` avance la position et la vitesse sur `used` (arc à vitesse et vitesse de lacet constantes, formule ci-dessous), puis la pose prédite est projetée sur la route.
  - `SigmaMeters = SigmaOf(ageSeconds, speed)`.
- **`Predict`** avec V = |vitesse horizontale|, θ₀ = atan2(vy, vx), ω = vitesse de lacet, τ = `seconds` :
  - si |ω τ| < 1e-4 : position += vitesse × τ, vitesse inchangée ;
  - sinon : Δx = (V/ω)(sin(θ₀ + ωτ) − sin θ₀), Δy = (V/ω)(cos θ₀ − cos(θ₀ + ωτ)), vitesse = V(cos(θ₀ + ωτ), sin(θ₀ + ωτ)).
- **`SigmaOf`** = min(5, 0,1 + 4 × min(age, 0,5)² + speed × max(age − 0,5, 0)), en mètres.
- **Étendue.** Pour chaque sphère `s` de `CarDescription` (`SphereCount`, `GetSphere(i)`) : demi-longueur = max(|centre.X| + rayon), demi-largeur = max(|centre.Y| + rayon). Valeurs par défaut avant `SetExtent` : 2,3 m et 1,0 m.

## 5. Valeurs de référence (prompts 02 et 03)

**`Predict` et `SigmaOf`** (arguments avec le point décimal ; résultats à 1e-3 près) :

| Appel | Résultat |
|---|---|
| `Predict(p=(0,0), v=(50,0), ω=0, τ=0.1)` | position (5.000 ; 0.000), vitesse (50 ; 0) |
| `Predict(p=(0,0), v=(50,0), ω=0.2, τ=0.1)` | position (4.9997 ; 0.0500), vitesse (49.990 ; 0.9999) |
| `Predict(p=(10,5), v=(0,−20), ω=0, τ=0.5)` | position (10 ; −5), vitesse (0 ; −20) |
| `SigmaOf(age=0, v=50)` | 0.100 |
| `SigmaOf(0.1, 50)` | 0.140 |
| `SigmaOf(0.5, 50)` | 1.100 |
| `SigmaOf(2, 50)` | 5.000 (plafond) |

**Anneau de `RaceView`** (circuit fermé de 1 000 m, stations posées avec `Set` : id 3 en 900, id 1 en 10, id 2 en 500, id 4 en 10) :
- ordre après `Seal` : ids 1, 4, 2, 3 (ex æquo par indice) ; `Count` = 4 ; `RankOf(3)` = 3 ; `IdAtRank(0)` = 1 ; `RankOf(9)` = −1 ;
- `GapAhead(3, 1)` = 110 ; `GapAhead(1, 3)` = −110 ; `GapAhead(2, 1)` = −490 ; `GapAhead(1, 2)` = 490 ; `GapAhead(1, 4)` = 0 ; avec deux autres voitures aux stations 0 et 500, `GapAhead` vaut +500 dans les deux sens (bornes : ]−L/2, L/2]) ;
- parcours ouvert de 1 000 m, mêmes stations : `GapAhead(3, 1)` = −890 ;
- après `Clear` : `Count` = 0 et `Car(i).Present` faux pour tout `i`.

**`RaceViewBuilder`** (route droite de 4 000 m : `SyntheticStage.Build([SyntheticStage.Segment.Straight(4000f)], loop: false, SurfaceMaterialId.Asphalt, halfWidth: 800f)` ; les positions se posent par `road.At(s).AtOffset(lateral)`, jamais par coordonnées écrites en dur ; 1 000 Hz, `stepSeconds` 0.001) :
- test de signe : `road.Project(road.At(500).AtOffset(2f))` donne `Offset` +2 à 0.01 près (sinon la négation du § 1) ;
- IA (`AddAi(1, …)`) en station 500, décalage +2, vitesse 40 × Forward + 1 × Left : station 500 ± 0.05, décalage +2 ± 0.01, `SpeedAlongMps` 40 ± 0.01, `SpeedLateralMps` 1 ± 0.01, âge 0, incertitude 0, `IsHuman` faux ;
- humain (`AddHuman(0, …)`) en station 500, décalage −1.5, vitesse 50 × Forward, lacet 0, `Begin(1000)` et `EmitStep` 900 : âge 0.1, station 505 ± 0.05, décalage −1.5 ± 0.01, incertitude 0.140 ± 0.001, `IsHuman` vrai ;
- même humain avec `EmitStep` −1 000 (âge 2 s) : âge 2.0, station 525 ± 0.05 (extrapolation plafonnée à 0.5 s), incertitude 5.000 ;
- `EmitStep` postérieur à `Begin` : âge 0 ;
- étendue : `SetExtent` avec trois sphères de rayon 0.8 centrées en (1.5, 0, 0.4), (−1.5, 0, 0.4) et (0, 0.2, 0.4) : demi-longueur 2.3, demi-largeur 1.0 ;
- `Due` : vrai pour `step % StepsPerBuild == 0` seulement.

## 6. Où la vue est créée et construite

- **Création**, dans `LocalRaceComposer.ComposeAi` (appelée par `Attach`, `AttachSimulated`, `ComposeNetworkServer` et `NetworkRig`, donc aussi par le serveur dédié) : après la boucle d'ajout des IA et `ConfigureTrack`, si `ai.World.WantsRaceView`, créer `RaceView(road.Length, road.IsLoop)` (`road` = `RaceCompositionContext.Stage.Course.Road`) et un `RaceViewBuilder` avec `stepsPerBuild = max(rate.SubStepsPerBatch, rate.FrequencyHz / 100)` et `stepSeconds = rate.StepDeltaSeconds`, appeler `ai.World.UseRaceView(view)`, `SetExtent` pour chaque IA (`AiWorld.Description(int)` à ajouter, rend la `CarDescription` gardée par `Add`), et le ranger dans `AiWorld.ViewBuilder` (null sans `WantsRaceView`).
- **Construction**, dans `RaceServer.AdvanceStep`, juste avant `ai?.Advance(step)` : `ai?.ViewBuilder?.Build(step, ai.World, _state, active)`, où `active[id]` vaut `_seen[id] && _hasState[id] && !HasLeft(id) && IsHuman(id)` (tableau alloué une fois par `RaceServer`).
- **Humains décrits** : `RaceServer.OnCarDescription` appelle `ai?.ViewBuilder?.SetExtent(id, in message.Description)` pour un humain accepté.
