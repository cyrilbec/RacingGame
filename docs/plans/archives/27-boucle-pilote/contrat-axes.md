# Contrat — axes rapides

Lu par les prompts 01 à 04. Un prompt peut ajouter un membre, pas en renommer.

## Mesure (prompt 01)

- Scénario `boucle pilote : retard des axes par l'image`, dans `src/RacingGame.Physics.Headless/PilotLoopScenarios.cs`, enregistré avec `RunIsolated` dans `Program.cs`.
- **Montage :**
  - `RealtimePhysicsLoop` à 1 000 Hz.
  - Solveur factice `IVehicleSimulation` qui note, à chaque `Step`, `Stopwatch.GetTimestamp()` et `command.SteeringWheelAngleRad` dans des tableaux préalloués.
  - `ConfiguredDriver`, construit par son constructeur interne avec rapport 12, angle de roue max 0,52 rad, plage 900°.
  - Un thread « image » appelle `Capture` toutes les 16,667 ms, avec `Steering = 0,05 · s(t)`, où `s(t) = (t mod 1 s) / 1 s`.
- **Calcul du retard d'un pas :**
  1. Axe vu : `axe = angle / (π · 900 / 360)`.
  2. Instant d'entrée : `t_in = axe / 0,05` (s, modulo 1 s).
  3. `retard = t_pas − t_in`.
  4. Mesure sur 3 s après 0,5 s de chauffe ; on écarte les pas où `s` repasse de 1 à 0.
- **Rapport** : p50, p99 et maximum en ms, imprimés.
- **Contrôles :**
  - p50 ≥ 4 ms : l'image quantifie bien le retard.
  - Thread image bloqué 100 ms à t = 2 s : retard maximum ≥ 100 ms.

## Types (prompt 02, `RacingGame.Session.Driving`)

```csharp
[Flags] public enum FastAxisMask : byte { None = 0, Steering = 1, Throttle = 2, Brake = 4, Clutch = 8 }
public readonly record struct FastAxes(long Timestamp, long Generation, FastAxisMask Valid,
    float Steering, float Throttle, float Brake, float Clutch);
public sealed class FastAxisChannel   // un écrivain (worker), un lecteur (thread de simulation)
{
    public bool Publish(in FastAxes axes);   // TripleBuffer<FastAxes>.TryPublish
    public bool TryRead(out FastAxes axes);  // consomme : false si rien de neuf
}
```

## Canaux compilés (prompt 02, `RacingGame.Controls`)

```csharp
public sealed record FastAxisBinding(string InstanceId, int AxisCode, AxisCalibration Calibration);
public sealed record FastAxisMap(long Generation, FastAxisBinding? Steering, FastAxisBinding? Throttle,
    FastAxisBinding? Brake, FastAxisBinding? Clutch)
{
    public static FastAxisMap Compile(ControlProfile profile, IReadOnlyList<ControlDevice> devices, long generation);
}
```

- `Compile` lit `binding.Axis` des actions `Steering`, `Throttle`, `Brake` et `Clutch`. Il résout le périphérique comme `BindingResolver` (`DeviceMatcher.Resolve(binding.Device, devices)`) et garde `device.Identity.InstanceId`.
- Une action sans axe ou un périphérique introuvable donne `null`.
- Valeur publiée : `Calibration.Normalize(raw)`, identique au bit au chemin de l'image.

## Lecture (prompt 03, `ConfiguredDriver`)

- `public void AttachFastAxes(FastAxisChannel? channel)` : appelé à la composition ; `null` désactive le chemin rapide.
- `public const double FastAxisMaxAgeSeconds = 0.02`.
- **Dans `GetCommand`, sous le verrou existant, après le contrôle `_controls.Enabled` et avant les rampes :**
  1. `TryRead` ; en cas de succès, garder la valeur dans `_fastAxes`.
  2. La valeur sert seulement si `Generation == _capturedGeneration` et si son âge (`Stopwatch.GetTimestamp() − Timestamp`) est ≤ 20 ms.
  3. Pour chaque axe X présent dans `Valid` et dont `_controls.DigitalX` est faux, X remplace la valeur capturée, dans une copie locale ; `_controls` n'est pas réécrit.
  4. Le frein à main garde le chemin de l'image.
- Aucune allocation. Le rejeu enregistre les `DriverInputs` produits : le déterminisme ne change pas.

## Production (prompt 04)

- `DirectInputWheelService.SetFastAxes(FastAxisMap? map, FastAxisChannel? channel)` : écriture `Volatile`, depuis le thread principal.
- Le worker résout les `InstanceId` en `Controller` dans 4 emplacements préalloués quand la carte change.
- À chaque `Poll` lisible, il publie `FastAxes(now, map.Generation, …)` : 0 allocation par cycle.
- `ControlsService` possède un `FastAxisChannel`.
  - Il le remet au `ConfiguredDriver` dans `Attach` (`ControlsService.cs:144-148`).
  - Il recompile la carte et appelle `SetFastAxes` à chaque `Invalidate` (`:458`), à chaque changement de profil et de périphériques.
