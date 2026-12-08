# Contrat — modèle de réverbération

Fonction pure `RacingGame.Audio.ReverbModel.Target(in AcousticSample a, float interior01, in ReverbTuning t) → ReverbParams`, lissage `ReverbSmoother`, application FMOD par un DSP `SFXREVERB`.

```csharp
public readonly record struct ReverbParams(float WetDb, float DecayMs, float EarlyDelayMs, float LateDelayMs,
    float HfDecayRatioPct, float DiffusionPct, float DensityPct, float HighCutHz, float EarlyLateMixPct);
public sealed record ReverbTuning(float WetMinDb = -30f, float WetMaxDb = -9f, float InteriorWetOffsetDb = -6f,
    float DecayMinMs = 300f, float DecayMaxMs = 1600f, float SmoothingSeconds = 0.5f)
{ public static ReverbTuning Load(string path, Action<string>? log); }  // content/audio/acoustics-tuning.json ; absent → défauts
```

## Formules

- `e = 1 − Open01` ; `hw = clamp((MeanHeight − 0,5)/3, 0, 1)` ; `near = clamp(1 − (MeanDist − 3)/27, 0, 1)` ; `wall = e·hw·(0,4 + 0,6·near)`.
- `cov = Cover01 · clamp(1 − (CoverHeight − 4)/16, 0,3, 1)` ; `amount = clamp(wall + 1,2·cov, 0, 1)`.
- `WetDb = amount ≤ 0,02 ? −80 : lerp(WetMinDb, WetMaxDb, amount) + interior01·InteriorWetOffsetDb`.
- `DecayMs = lerp(DecayMinMs, DecayMaxMs, clamp(0,5·wall + cov, 0, 1))`.
- `EarlyDelayMs = clamp(2·MeanDist/343·1000, 5, 100)` ; `LateDelayMs = clamp(0,6·EarlyDelayMs + 8, 8, 100)`.
- `HfDecayRatioPct = 50` ; `DiffusionPct = lerp(80, 100, cov)` ; `DensityPct = 90` ; `HighCutHz = lerp(8000, 3500, interior01)` ; `EarlyLateMixPct = lerp(70, 40, cov)`.

## Cas de référence (défauts, ε = 0,05)

| Cas | Open, Dist, H, Cover, CoverH, intérieur | WetDb | DecayMs | Early | Late |
|---|---|---|---|---|---|
| Champ ouvert | 1, 40, 0, 0, 0, 0 | −80 | 300 | 100 | 68 |
| Mur seul | 0,8125, 5, 4, 0, 0, 0 | −26,24 | 416,5 | 29,15 | 25,49 |
| Canyon | 0,25, 8, 6, 0, 0, 0 | −16,00 | 733,3 | 46,65 | 35,99 |
| Canyon, intérieur | 0,25, 8, 6, 0, 0, 1 | −22,00 | 733,3 | 46,65 | 35,99 (HighCut 3 500) |
| Sous un pont | 0,5, 6, 5, 1, 6, 0 | −9,00 | 1 600 | 34,99 | 28,99 |

## Lissage et application

- `ReverbSmoother.Step(in ReverbParams target, float dt, float tau)` : un pôle `y += (1 − e^(−dt/τ))·(x − y)` par champ ; `WetDb` lissé en amplitude (`10^(dB/20)`, −80 dB = 1e-4) ; `Reset(target)` saute à la cible (nouvelle tentative).
- `AudioRuntime.Update` : `Sample(listener.PositionMeters)` sur `AcousticField` (propriété `AudioRuntime.AcousticField`, nulle → ouvert), `interior01` = gain de vue d'habitacle, cible lissée, `_backend.SetReverb(in params, enabled: Settings.ReverbEnabled)`.
- `FmodCoreAudioBackend.SetReverb` : DSP `SFXREVERB` créé au démarrage, inséré dans le master à l'index 1 (avant le limiteur en HEAD ; en HEAD sans Studio). `DRYLEVEL` 0 dB, `HFREFERENCE` 5 000 Hz, `LOWSHELFGAIN` 0. Paramètre réécrit seulement s'il change de plus de 0,5 % ; `setBypass(true)` si désactivé ou `WetDb < −60`.
