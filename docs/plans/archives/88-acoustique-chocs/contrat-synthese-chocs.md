# Contrat — synthèse des chocs et du frottement (couche Core)

Nouvelles classes de `src/RacingGame.Audio`, sur le modèle de `CabinVibrationSynth` (rendu bloc par bloc appelé depuis `FmodCoreAudioBackend.ProcessDsp`, ~l.399) : forme de l'API de rendu identique à la sienne. Callback DSP : aucune allocation, aucun verrou, aucune exception. Modèle : modes amortis + bruit filtré (van den Doel, Kry, Pai 2001 ; Cook 2002).

```csharp
public enum ImpactMaterial : byte { None, Concrete, Armco, Tyres, Fence, Building, Grandstand, Ground }
public readonly record struct ImpactTrigger(ImpactCause Cause, ImpactMaterial Material, float Strength01, float Gain, uint Seed);
public sealed class ImpactSynth   // VoiceCount = 12, QueueCapacity = 32
{
    public bool TryEnqueue(in ImpactTrigger trigger); // thread principal, SPSC sans allocation ; file pleine → false
    public float Interior01 { get; set; }             // écrit par Volatile, lu dans le callback
    public int ActiveVoices { get; }
    public void Reset();
}
public sealed class ScrapeSynth
{
    public void SetTarget(bool active, float slideSpeedMps, float normalForceNewtons, ImpactMaterial material, float gain); // Volatile ; non fini → 0
    public float Interior01 { get; set; }
    public void Reset();
}
```

## ImpactSynth

Voix : `y = Σk ak·A·e^(−t/τk')·sin(2π fk' t) + an·A·e^(−t/τn')·bp(bruit)`. Bruit blanc xorshift32 amorcé par `Seed` ; `bp` = passe-haut un pôle à `fBas` puis passe-bas un pôle à `fHaut`. `A = Gain · Strength^0,8`, `τ' = τ·(1 + 0,5·Strength)`, `f' = f·(1 − 0,1·Strength)`. Fin de voix quand toutes les enveloppes < 1e-4. File pleine de voix : remplacer celle dont la plus grande enveloppe est la plus faible. Sortie × `OutputGain = 0,5`.

| Profil | Modes (f Hz, τ s, a) | Bruit (fBas–fHaut Hz, τn s, an) |
|---|---|---|
| Thump (BumpStop, Landing) | (55, .09, 1) (110, .05, .5) (240, .025, .25) | 150–1200, .012, .3 |
| KerbSlap (KerbStrike) | (70, .05, .6) (160, .03, .3) | 300–2500, .02, .7 |
| Concrete (aussi None, Building, Grandstand) | (90, .06, 1) (180, .04, .5) (420, .02, .3) | 200–4000, .03, .7 |
| Armco | (320, .35, .8) (870, .25, .5) (1730, .18, .35) | 500–6000, .02, .5 |
| Tyres | (70, .08, 1) (140, .05, .4) (260, .03, .15) | 100–800, .04, .4 |
| Fence | (600, .15, .4) (1400, .10, .3) (3100, .07, .2) | 1000–8000, .05, .6 |
| Ground | (60, .05, .5) | 200–3000, .08, .9 |
| Caisse (ajoutée × 0,6 à Body et Ground) | (180, .03, .5) (520, .02, .4) (1400, .012, .3) | aucun |

Gain de vue : Thump et KerbSlap × (0,5 + 0,5·Interior01) ; Body et Ground × (1 − 0,2·Interior01) puis passe-bas un pôle à 2 500 Hz mélangé par `Interior01` (`y = lerp(y, lp(y), Interior01)`).

## ScrapeSynth

`Acible = active ? gain · min(sqrt(F/5000), 1,5) · min(v/10, 1)^0,7 : 0`, lissée (montée τ 0,02 s, descente τ 0,08 s). Bruit blanc → passe-bande biquad (Q 1,2) centré `fc = clamp(400 + 60·v, 400, 3000) × kMat` (Concrete 1 ; Armco 1,6 ; Tyres 0,4 ; Fence 2 ; Ground 0,6 ; autres 1), coefficients recalculés une fois par bloc. Grain : `m = 0,6 + 0,4·tanh(4·lp(bruit2))`, `lp` un pôle à `clamp(2·v, 5, 80)` Hz. Armco : résonateur supplémentaire 870 Hz, Q 8, gain 0,3. Vue intérieure : même passe-bas 2 500 Hz que ci-dessus. Sortie × 0,5.

## Branchement (prompt 06)

- `AudioDiscreteEvent` : propriétés init `ImpactMaterial Material` et `float Gain = 1`. `AudioRuntime` les remplit : `Material` par `IImpactMaterialLookup.MaterialAt(Detail.ContactPointMeters)` (interface publique de `RacingGame.Audio`, propriété `AudioRuntime.MaterialLookup`, nulle → `Concrete`, `Ground` pour la cause Ground) ; `Gain = Settings.ImpactGain`. Événement filtré par `WheelImpactsEnabled` / `BodyImpactsEnabled` avant `_backend.Play`.
- `IAudioBackend.SetScrape(in ChassisScrapeState state, ImpactMaterial material, float gain)` : appelé à chaque `Update` (gain 0 si `BodyImpactsEnabled` est faux). `NullAudioBackend` l'ignore, `RecordingAudioBackend` l'enregistre.
- `FmodCoreAudioBackend` : `ImpactSynth` et `ScrapeSynth` créés comme `RainAudioSynth` (~l.97), poignées dans `Context`, rendus dans `ProcessDsp`, ajoutés aux deux canaux ; `Play` met en file un `ImpactTrigger(cause, material, strength, gain, seed = (uint)(tick·2654435761) ^ wheel)` ; `Interior01` = gain de vue d'habitacle déjà reçu par `SetCabinVibration`.
