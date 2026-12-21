# Contrat — transport simulé, banc à deux clients et horloge

Unités : temps vrai en microsecondes (`long`), pas en `long`, latences en millisecondes (`double`). Aucune allocation après la construction ; aucun verrou ; un seul thread par participant.

## 1. Conditions et aléa (`src/RacingGame.Race.Protocol/NetworkConditions.cs`, `DeterministicRandom.cs`)

```
public readonly record struct NetworkConditions(double LatencyMs, double JitterMs, double LossRate, int StateRateHz, ulong Seed)
{
    public static NetworkConditions None => default;                       // transport InMemoryRaceLink, rien de simulé
    public static NetworkConditions Reference => new(100, 20, 0.02, 60, 0x5EED_2026UL);
    public bool IsNone => LatencyMs <= 0 && JitterMs <= 0 && LossRate <= 0 && StateRateHz <= 0;
}
```

`DeterministicRandom` : SplitMix64, `struct` mutable, `ulong NextUInt64()`, `double NextDouble()` = `(NextUInt64() >> 11) * 2^-53` dans [0, 1). Cas de référence : graine 0 → premier `NextUInt64()` = `0xE220A8397B1DCDAF` ; graine 1 → `0x910A2DEC89025CC1`. Graine d'un sens : `Seed ^ (0x9E3779B97F4A7C15 * (ulong)(1 + 2·From + 512·To))` avec `From`, `To` les valeurs d'identifiant de l'émetteur et du destinataire (serveur = 255).

## 2. Transport simulé (`src/RacingGame.Race.Protocol/SimulatedNetwork.cs`, parties au besoin)

```
public interface IParticipantClock { long NowMicros { get; } }
public sealed class ManualClock : IParticipantClock { public long NowMicros { get; set; } }

public sealed class SimulatedNetwork
{
    public const int MaxClients = 8;
    public SimulatedNetwork(NetworkConditions conditions, SimulationRate rate, int capacityPerDirection = 8192);
    public IRaceConnection Server(IParticipantClock clock);                // une fois
    public IRaceConnection Connect(ParticipantId id, IParticipantClock clock); // au plus MaxClients, id distincts
    public bool Bypass { get; set; }          // vrai : délai nul, aucune perte, Drain livre tout (remise à zéro, Republish)
    public long Lost { get; }                 // états perdus
    public long Retransmitted { get; }        // messages fiables retardés par une perte
    public long Decimated { get; }            // états non transmis par la limite StateRateHz
    public long Stale { get; }                // états livrés plus vieux que le dernier livré pour la même voiture, ignorés
}
```

Règles :

1. **Envoi** : à `Post`, `send = clock.NowMicros` de l'émetteur. Le client poste toujours vers le serveur. Le serveur poste vers `To` : un client précis, ou `Broadcast` = une copie par client connecté, chaque copie avec ses propres tirages (pertes et gigue indépendantes).
2. **Délai** d'un message : `d = LatencyMs + JitterMs·(2u − 1)` ms, `u = NextDouble()` du sens ; `deliver = send + max(round(d·1000), periodMicros)` avec `periodMicros = 1e6 / rate.FrequencyHz` arrondi.
3. **Canaux** : `CarStateMessage` est **non fiable** ; tous les autres types sont **fiables**.
   - Non fiable : si `NextDouble() < LossRate`, le message est perdu (`Lost++`).
   - Fiable : tant que `NextDouble() < LossRate` (au plus 5 fois), `deliver += round((2·LatencyMs + JitterMs·(2u − 1))·1000)` et `Retransmitted++` (une retransmission après un aller-retour). Ordre conservé par sens et par destinataire : `deliver = max(deliver, dernierDeliverFiable)`.
4. **Limite des états** : par sens, destinataire et voiture, un `CarStateMessage` n'est transmis que si `EmitStep − dernierTransmis ≥ max(1, round(Hz / StateRateHz))` (`Decimated++` sinon, ni perte ni tirage). `StateRateHz ≤ 0` : tous transmis.
5. **Livraison** : `Drain(step, sink)` livre, par ordre croissant de `(deliver, ordre d'émission)`, les messages dont `deliver ≤ clock.NowMicros` du destinataire ; l'argument `step` sert seulement à remplir `Header.DeliverAtStep` par `EmitStep + round(délai·Hz/1e6)` à l'envoi. À la livraison, un état dont `EmitStep ≤` dernier `EmitStep` livré pour la même voiture est ignoré (`Stale++`).
6. **Stockage** : un tas binaire préalloué de clés `(deliver, séquence, type, créneau)` par sens et destinataire, et une réserve de créneaux par type de message (pile de créneaux libres). Plein : `Dropped++`, comme `InMemoryRaceLink`.
7. **`Bypass`** : délai nul, aucune perte ni limite, `Drain` livre tout ce qui attend quel que soit `NowMicros`.

Cas de référence (`tests/RacingGame.Race.Tests/SimulatedNetworkTests.cs`) :
- `NetworkConditions(10, 0, 0, 0, 1)` à 1 000 Hz : un message posté à `NowMicros` = 0 n'est pas livré à 9 999 µs, l'est à 10 000 µs.
- `Reference`, 100 000 états postés à 1 000 Hz sans limite (`StateRateHz` = 0) : taux de perte dans [1,9 %, 2,1 %] ; délais dans [80 000, 120 000] µs ; moyenne à 100 000 ± 300 µs.
- Fiable, `Reference`, 10 000 événements : tous livrés, dans l'ordre d'émission ; `Retransmitted` dans [150, 250].
- `StateRateHz` = 60 à 1 000 Hz : 1 état sur 17 transmis par voiture.
- Deux réseaux de même graine et mêmes envois : même suite `(type, EmitStep, deliver)` livrée ; graine différente : suite différente.
- 0 octet alloué sur 10 000 envois et livraisons après une première passe (`GC.GetAllocatedBytesForCurrentThread`).
- `Broadcast` à deux clients : chaque client reçoit sa copie ; pertes indépendantes (les deux suites de pertes diffèrent).

## 3. Serveur autonome et participants humains multiples (prompt 02)

- **Identifiants** : les IA gardent 1 à N (ordre de la grille). Le premier humain a 0 ; les humains suivants prennent le plus petit identifiant libre au-dessus de N. Au plus 32 participants. `ParticipantId.Local` (0) reste le joueur du solo.
- **Le client se présente** : en mode distant (`ConfigureRace(connection, null)`), la session poste `CarDescriptionMessage` de sa voiture à chaque `Reset`, avec `Car = connection.Local`, et poste ses états avec `Car = connection.Local` (jamais 0 en dur).
- **Le serveur relaie** :
  - `OnCarDescription` d'un humain : `Director.Join` à la première description, puis reposte la description en `Broadcast` ;
  - `OnCarState` d'un humain : le directeur observe ce participant (au lieu du seul joueur 0), puis le serveur reposte l'état en `Broadcast` (même `Car`, `EmitStep` d'origine conservé) ;
  - `OnContact` : cible IA → `ApplyContact` comme aujourd'hui ; cible humaine → reposte vers la cible (prompt 08).
- **Côté client**, `RemoteCarSet` ignore tout message dont `Car` = son propre identifiant. Table de correspondance identifiant → créneau (32 entrées), créneaux attribués par identifiant croissant hors identifiant local ; `CollectOpponents` publie dans cet ordre. En solo, l'ordre reste celui d'aujourd'hui (IA 1 à N).
- **Serveur avancé seul** : `RaceServer.AdvanceStep(step)` appelé par le banc à la cadence du serveur, sans session. Aucune dépendance à `PhysicsSession` côté serveur.

## 4. Banc à deux clients (`src/RacingGame.Harness/NetworkRig.cs`, parties au besoin)

```
public sealed class NetworkRig : IDisposable
{
    public NetworkRig(NetworkRigSetup setup);
    public void RunFor(double trueSeconds);
    public RigParticipant Server { get; }
    public IReadOnlyList<RigClient> Clients { get; }
}
public sealed record NetworkRigSetup(string? StageId, string VehicleId, int Hz, int AiCount, int HumanCount, NetworkConditions Conditions, double[] ClientDriftPpm,
    Func<int, VehicleSpawn>? HumanSpawn = null, Func<int, IDriverCommandSource>? HumanDriver = null);
```

`StageId` null : le terrain plat de `ContactAsymetriqueScenarios` (prompt 08). `HumanSpawn` et `HumanDriver` (indice de l'humain) remplacent la grille et l'`AiDriver` par défaut.

- **Horloge vraie** : `t` en µs. Le serveur fait son pas k à `t = k·periodMicros` (sans dérive). Le client i fait son pas suivant à `t_prev + periodMicros / ((1 + drift_i·1e-6)·(1 + rate_i))`, `rate_i` = correction de cadence du client (0 tant que l'horloge n'est pas branchée, prompt 03). Événements traités par `t` croissant ; à égalité, le serveur d'abord, puis les clients par identifiant croissant.
- Avant chaque action d'un participant, le banc fixe son `ManualClock.NowMicros = t`.
- **Pilotes** : chaque joueur humain est piloté par la même fabrique d'IA que les adversaires (`AiDriver`, `OpponentPace` 0,8), sans commande manuelle. Piste sèche, gomme désactivée.
- **Pas de départ** : sans horloge branchée, chaque client prend `StepOffset` = pas du serveur à sa connexion (voir § 5) ; avec l'horloge (prompt 03), l'offset vient de la synchronisation initiale.
- Circuit par défaut des scénarios du banc : l'ovale synthétique des scénarios d'IA (`AiDriverScenarios`) ; Sebring pour la prédiction (prompt 04).

Scénario `DeuxClientsScenarios.SansDefaut` (`src/RacingGame.Harness/DeuxClientsScenarios.cs`, test `tests/RacingGame.Reference.Tests/Multijoueur/DeuxClientsTests.cs`) : ovale, 4 IA, 2 humains, conditions `NetworkConditions(1, 0, 0, 0, 1)`, dérives nulles, 30 s vraies :
- chaque client voit 5 voitures distantes ;
- pour l'autre humain, chaque état reçu est identique au bit près à l'état publié par son client au même `EmitStep` ;
- `Dropped` = 0 partout ; aucune exception ;
- 0 octet alloué par pas, serveur et clients, après 5 s.

## 5. Horloge (`src/RacingGame.Race.Protocol/ClockSync.cs`, message `ClockMessage`)

```
public enum ClockKind : byte { Ping = 1, Pong = 2 }
public readonly record struct ClockMessage(MessageHeader Header, ClockKind Kind, long ClientStep, long ServerStep) : IRaceMessage;
```

- `IRaceConnection` gagne `void Post(in ClockMessage message)` et `IRaceMessageSink` gagne `void OnClock(in ClockMessage message) { }` (méthode par défaut). `InMemoryRaceLink` et `ReplayRaceConnection` les ignorent sans erreur. `ClockMessage` est fiable dans `SimulatedNetwork`.
- **Client** : tous les `Hz/10` pas locaux, `Ping(ClientStep = pas local)`. **Serveur** : à la livraison d'un `Ping`, `Pong(ClientStep = écho, ServerStep = pas courant du serveur)`, immédiatement, vers l'émetteur.
- À la livraison d'un `Pong` au pas local `r` : `rtt = r − ClientStep` ; `offset_k = ServerStep + rtt/2 − r` (`double`, en pas). Anneau des 32 derniers `(rtt, offset)` ; estimation `ô` = moyenne des offsets des 4 plus petits `rtt` de l'anneau (à égalité de `rtt`, les plus récents).
- **Synchronisation initiale** : après 20 `Pong` (2 s), `StepOffset = round(ô)` (`long`), fixé une fois ; `Synchronized = true`. Avant, le client ne poste ni état ni contact.
- **Régulation** : `e = ô − StepOffset` (pas). `I += e·Δt` (Δt en s depuis le `Pong` précédent), borné à `|Ki·I| ≤ 0,005`. `Rate = clamp(Kp·e + Ki·I, −0,005, +0,005)`, `Kp = 0,0001` (par pas d'erreur), `Ki = Kp / 20` (par s). `Rate > 0` = le client accélère. Le client ne saute jamais de pas : seule sa cadence change.
- **Décalage des pas** (`ClockedConnection`, décorateur de `IRaceConnection` côté client) : à l'envoi, `EmitStep += StepOffset`, et `ContactStep += StepOffset` ; à la réception, `EmitStep`, `ContactStep`, `FlushStep` −= `StepOffset` (copies des structures, sans allocation) ; `ServerStep` d'un `Pong` reste dans le domaine du serveur. La session ne voit que des pas locaux.
- Révision du 2026-12-20 (prompt 03 bloqué à 23-24 pas avec la première version : un seul échantillon, synchronisation sur 4 `Pong`, gain trop fort qui saturait à 0,5 %) : pings à 10 Hz, moyenne des 4 meilleurs, synchronisation à 20 `Pong`, `Kp` divisé par 5 ; seuil porté de 5 à 8 pas. Simulation de contrôle hors dépôt (mêmes délais, 30 min, ±200 ppm, 3 graines) : 3 à 5 pas, `|Rate|` ≤ 0,0015.
- Production : `Rate` devient `RealtimePhysicsLoop.TimeScale = 1 + Rate` chez un client distant au plan 4 ; non branché ici.

Scénario `HorlogeScenarios.Derive` (`src/RacingGame.Harness/HorlogeScenarios.cs`, test `tests/RacingGame.Reference.Tests/Multijoueur/HorlogeTests.cs`) : sans physique (compteurs de pas et `ClockSync` seuls), 1 000 Hz, `Reference`, deux clients à +200 et −200 ppm, 30 min vraies :
- après 10 s : `|pasServeurVrai(t) − (pasLocal + StepOffset)| ≤ 8` à chaque pas de chaque client ;
- `|Rate| ≤ 0,005` à chaque instant ;
- les pas locaux se suivent sans trou ;
- même résultat au bit près sur deux exécutions.

Cas unitaires (`tests/RacingGame.Race.Tests/ClockSyncTests.cs`) : `Pong(ClientStep 100, ServerStep 5 000)` reçu au pas 300 → `rtt` = 200, `offset` = 4 800 ; anneau dont les 4 plus petits `rtt` (150, 151, 152, 153) ont les offsets 4 790, 4 792, 4 788, 4 790 → `ô` = 4 790 ; `e` = 10 pas et `I` = 0 → `Rate` = 0,001 ; `e` = 100 pas → `Rate` = 0,005 (borné).
