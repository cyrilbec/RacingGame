# Contrat — mesure des fréquences

- `RateCounter` (`RacingGame.Session`, internal sealed) : `Tick()` (Interlocked, sans allocation, appelable depuis tout thread) ; `Read(long nowTimestamp)` → Hz sur fenêtre ≥ 1 s, appelée par le seul lecteur (HUD).
- `FrequencySnapshot` (readonly record struct) : `Name`, `TargetHz`, `MeasuredHz`, `Health` (Ok ≥ 98 % de la cible, Warn ≥ 90 %, Bad en dessous ; cible 0 = informatif).
- `FrequencyRegistry` : `Register(name, targetHz)` → `RateCounter` (au démarrage seulement) ; `Snapshot(Span<FrequencySnapshot>)` sans allocation.

| Composant | Compteur posé dans | Cible |
|---|---|---|
| Physique (pas) | `RealtimePhysicsLoop`, via `RealtimeLoopMetrics.AchievedHz` | `RequestedHz` |
| Lots publiés | idem, `AchievedBatchHz` | fréquence de lot |
| FFB envoyé | `ForceFeedbackRuntime.Tick` | fréquence FFB effective |
| Sondage entrées | worker de `DirectInputWheelService` | fréquence de sondage |
| Rendu | `_Process` du client | rafraîchissement écran (informatif) |
| Audio Studio | `AudioRuntime.Update` | informatif |
| Callback DSP | backend FMOD (blocs/s) | échantillonnage / taille de bloc |
